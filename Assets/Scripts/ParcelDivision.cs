using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public static partial class Curves
    {
        // Keep the original alignment and survey resolution so both titles
        // can be verified against their road when the save is opened again.
        internal static CurveParcel SplitBend(Tile[] map,CurveParcel parent,int percent,bool right){
            if(parent.Last<8)return null;
            int seam=2*Clamp(RoundToInt(parent.Last*percent*.005f),2,parent.Last/2-2);
            int station=parent.from+RoundToInt((parent.to-parent.from)*(float)seam/parent.Last);
            var p=new CurveParcel{frontageWidth=parent.frontageWidth,a=parent.a,b=parent.b,c=parent.c,depth=parent.depth,side=parent.side,
                from=right?station:parent.from,to=right?parent.to:station};
            float mid=(p.from+p.to)*.5f/Stations;
            var pos=new Arc(p.a,p.c,p.b).Point(mid);
            int x=RoundToInt(pos.x/Size),z=RoundToInt(pos.z/Size);
            for(int j=Max(0,z-2);j<=Min(N-1,z+2);j++)
            for(int i=Max(0,x-2);i<=Min(N-1,x+2);i++){
                p.street=Index(i,j);
                var road=map[p.street];
                if(!p.Parent(road)||mid<road.curveFrom||mid>road.curveTo)continue;
                return Survey(p,right?parent.Last-seam:seam)?p:null;
            }
            return null;
        }
    }

    internal sealed partial class CurveParcel
    {
        // Require a single exit, so a notch cannot create an island.
        internal Vector2Int[] Divide(int percent,bool right){
            var result=new List<Vector2Int>();
            Vector2 axis=ring[1]-ring[0];
            float cut=axis.sqrMagnitude*percent*.01f;
            int crossings=0;
            for(int i=0;i<ring.Length;i++){
                var a=ring[i];var b=ring[(i+1)%ring.Length];
                float u=Vector2.Dot(a-ring[0],axis)-cut,v=Vector2.Dot(b-ring[0],axis)-cut;
                if((right?u>=0:u<=0))result.Add(a);
                if((u<0)!=(v<0))crossings++;
                if(u*v<0)result.Add(Vector2Int.RoundToInt(Vector2.Lerp(a,b,u/(u-v))));
            }
            if(crossings!=2)return null;
            return result.ToArray();
        }
    }

    public sealed partial class Mayor
    {
        struct ChildSite
        {
            internal Footprint box;
            internal CurveParcel shape;
            internal Tile plan;
            internal int group,available;
            internal int Id=>shape?.address??box.Address;
            internal Permit permit;
        }
        bool draggingDivision,acceptLoss;
        int splitKept,splitLoss,lossQuote;
        readonly List<(Vector3 point,bool kept)> splitMarks=new();
        // Project cell centres through the street-facing frames. Never duplicate
        // a tree at a seam or let a coarse grid swallow two independent marks.
        void TransferGround(Tile old,ref ChildSite a,ref ChildSite b,int source=-1){
            if(source<0)source=revisionId;
            splitKept=splitLoss=0;splitMarks.Clear();
            if(!old.wings.site.Active)return;
            int yaw=view.LotFacing(source,old);
            var origin=Footprint.At(source,old).Center;
            var rotation=Quaternion.Euler(0,yaw,0);
            int Put(ref ChildSite c,Vector3 point,SiteUse use,PlantChoice plant,int variety){
                int angle=view.LotFacing(c.Id,c.plan);
                var delta=Quaternion.Inverse(Quaternion.Euler(0,angle,0))*(point-Footprint.At(c.Id,c.plan).Center);
                float dx=(c.plan.SiteWidth(angle)-2)/16,dz=(c.plan.SiteDepth(angle)-2)/16;
                int u=FloorToInt(delta.x/dx+8),v=FloorToInt(delta.z/dz+8);
                if((uint)u>=16||(uint)v>=16||c.shape?.Editable(u,v)==false)return 0;
                ref var plan=ref c.plan.wings;
                var shell=c.shape?.Envelope(c.plan);
                if(plan.site[u,v]!=SiteUse.Grass||plan.site.At(u,v)!=PlantChoice.Auto)return -1;
                if(shell!=null){
                    if(use==SiteUse.Paving||!shell.Plantable(new Vector2((u-7.5f)*dx,(v-7.5f)*dz)))return -1;
                }else if(plan.Owner(u,v)>=0)return -1;
                plan.site[u,v]=use;plan.site.PlantAt(u,v,plant,variety);return 1;
            }
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                var use=old.wings.site[x,z];var plant=old.wings.site.At(x,z);
                if(use!=SiteUse.Paving&&(use!=SiteUse.Grass||plant==PlantChoice.Auto))continue;
                var point=origin+rotation*new Vector3((x-7.5f)*(old.SiteWidth(yaw)-2)/16,0,(z-7.5f)*(old.SiteDepth(yaw)-2)/16);
                int variety=old.wings.site.Variety(x,z);
                int result=Put(ref a,point,use,plant,variety);
                if(result==0)result=Put(ref b,point,use,plant,variety);
                splitMarks.Add((point,result>0));
                if(result>0)splitKept++;else splitLoss++;
            }
        }
        string SplitAccess(ChildSite c){
            int front=c.shape?.street??sim.SiteFront(c.box);
            var route=new ParkingLot(c.Id,c.plan,front,view.LotFacing(c.Id,c.plan),c.shape);
            if(route.fromStreet==null)return "Planting blocks access";
            return route.usable<c.plan.district.bays?"Planting blocks required bays":null;
        }
        string ChildPlan(Tile original,Tile draftPlan,CurveParcel parent,bool right,int avoid,out ChildSite child){
            child=default;draftPlan.blockForm=0;
            int source=revisionId;
            draftPlan.age=0;draftPlan.retainShell=false;
            draftPlan.siteScore=default;
            draftPlan.turns=0;
            if(parent==null){
                var box=Footprint.At(source,original);
                int front=tiles[source].kind==Kind.Empty?sim.SiteFront(box):sim.Frontage(source);
                if(front<0)return "Connect the parent to a street.";
                bool across=front/N<box.Z||front/N>box.North;
                int length=across?box.Width:box.Depth;
                if(length<2)return "Need two tiles of street frontage.";
                int cut=Clamp(RoundToInt(length*division*.01f),1,length-1);
                int start=right?cut:0,n=right?length-cut:cut;
                child.box=across?new Footprint(box.X+start,box.Z,n,box.Depth):new Footprint(box.X,box.Z+start,box.Width,n);
                var b=child.box;
                int edge=sim.SiteFront(b);
                if(edge<0||!((edge/N==b.Z-1||edge/N==b.North+1)&&edge%N>=b.X&&edge%N<=b.Right||
                    (edge%N==b.X-1||edge%N==b.Right+1)&&edge/N>=b.Z&&edge/N<=b.North))return "Both halves need direct street access.";
                draftPlan=b.SizeTile(draftPlan,b.Address);
                draftPlan.wings=draftPlan.rules.Layout(draftPlan.rules.minFloors,draftPlan.design,right);
                child.group=sim.SiteGroup(b);
            }else{
                var p=parent.free?new CurveParcel{free=true,ring=parent.Divide(division,right)}:
                    Curves.SplitBend(tiles,parent,division,right);
                if(p==null||p.free&&(p.ring==null||p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)))return "Move the split to leave two usable fronts.";
                var conflict=ParcelConflict(tiles,ParcelBook.For(tiles),p,replacing:parent);
                if(conflict!=null)return conflict;
                if(parent.painted&&!p.PrepareBrush())return "Leave room for both entrances.";
                int best=-1;float distance=float.MaxValue;
                foreach(int cell in p.cells){
                    if(cell==avoid||cell!=source&&tiles[cell].kind!=Kind.Empty||Bay.Protected(cell)||metro.Overhead(cell)||rail.Overhead(cell))continue;
                    float d=(p.frame-Pos(cell%N,cell/N)).sqrMagnitude;
                    if(d<distance){best=cell;distance=d;}
                }
                if(best<0)return "No free address for both lots.";
                p.Assign(best);
                child.shape=p;child.box=new Footprint(best%N,best/N,1,1);
                child.group=tiles[p.street].group;
                draftPlan=p.Plan(draftPlan);
                if(!p.FitsPlan(draftPlan.wings))return "Door outside the new frontage.";
            }
            var local=tiles[child.Id].district;
            if(local.Active||local.historic)draftPlan.district=local;
            child.plan=draftPlan;
            if(child.group==0||!draftPlan.wings.Valid()||!draftPlan.rules.Allows(draftPlan.wings))return "No viable plan on this half.";
            int street=child.shape?.street??sim.SiteFront(child.box);
            int yaw=view.LotFacing(child.Id,draftPlan);
            var issue=PolicyIssue(child.Id,child.shape,draftPlan,street,yaw);
            if(issue!=null)return issue;
            var route=new ParkingLot(child.Id,draftPlan,street,yaw,child.shape,entranceOnly:true);
            return route.fromStreet==null?"An entrance is blocked. Move the split.":null;
        }
        string DivideSite(Tile old,Tile t,out ChildSite a,out ChildSite b,out int cost){
            a=b=default;cost=0;
            if(!Catalog.ForSale(old)||t.kind!=old.kind)return "Only unsold land can be divided.";
            ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var parent);
            var error=ChildPlan(old,t,parent,false,-1,out a);
            if(error!=null)return "A · "+error;
            error=ChildPlan(old,t,parent,true,a.Id,out b);
            if(error!=null)return "B · "+error;
            if(parent!=null && (a.shape.Overlaps(b.shape)||Abs(a.shape.fit.area+b.shape.fit.area-parent.fit.area)>2))
                return "Choose a clean division inside the lot.";
            TransferGround(old,ref a,ref b);
            if(splitKept>0){
                var reason=SplitAccess(a)??SplitAccess(b);
                if(reason!=null)return reason;
            }
            int quote=System.HashCode.Combine(division,a.plan.wings.Key,b.plan.wings.Key,splitLoss);
            if(quote!=lossQuote){acceptLoss=false;lossQuote=quote;}
            bool shared=a.group==b.group;
            a.permit=sim.Replacement(revisionId,a.Id,a.group,a.plan,out a.available,shared?b.Id:-1,b.plan);
            b.permit=sim.Replacement(revisionId,b.Id,b.group,b.plan,out b.available,shared?a.Id:-1,a.plan);
            cost=Max(0,Catalog.Price(a.plan)+Catalog.Price(b.plan)-Catalog.Price(old));
            return null;
        }
        string SplitSheet(float x,float y,Tile old,Tile t,out int cost){
            var rail=R(x,y,306,30);
            if(Action(rail))draggingDivision=true;
            if(draggingDivision){
                division=Clamp(RoundToInt((mouseUI.x-x)*100/306),10,90);
                if(!Input.GetMouseButton(0))draggingDivision=false;
            }
            float at=306*division/100;
            Fill(R(x,y+10,306,9),Soft,4);Fill(R(x,y+10,at,9),Mint,4);Fill(R(x+at-5,y+3,10,23),Gold,5);
            var issue=DivideSite(old,t,out var a,out var b,out cost);
            if(issue!=null)return issue;
            void Result(ChildSite c,float top){
                int need=CitySim.OpeningSize(c.plan);
                Txt(R(x,top,310,25),$"{Location(c.Id)}   ·   {need} needed   ·   {c.available} available",14,
                    c.permit==Permit.Review?Mint:Gold,true);
            }
            Result(a,y+36);Result(b,y+64);
            int count=(a.permit==Permit.Review?1:0)+(b.permit==Permit.Review?1:0);
            var reason=a.permit==Permit.Review?b.permit:a.permit;
            string hint=reason==Permit.Size||reason==Permit.Review?"Drag to move division":PermitHint(reason);
            Txt(R(x,y+93,310,24),$"{count}/2 fit now   ·   "+hint,14,White,true);
            if(splitLoss>0){
                if(LotTab(R(x,y+120,308,29),$"{splitKept} kept · Allow clearing {splitLoss} cells",acceptLoss))acceptLoss=!acceptLoss;
            }else Txt(R(x,y+121,310,24),$"{splitKept} cells kept · New wings and parking",13,Mint);
            Vector3 from,to;
            if(a.shape!=null){
                int first=-1,last=-1;
                for(int k=0;k<a.shape.ring.Length;k++){
                    if(System.Array.IndexOf(b.shape.ring,a.shape.ring[k])<0)continue;
                    if(first<0)first=k;else last=k;
                }
                if(last<0)return "No shared boundary.";
                from=a.shape.Point(first);to=a.shape.Point(last);
            }else{
                bool across=a.box.X!=b.box.X;
                from=Pos(a.box.X,a.box.Z)-new Vector3(8,0,8);
                from+=across?Vector3.right*a.box.Width*Size:Vector3.forward*a.box.Depth*Size;
                to=from+(across?Vector3.forward*a.box.Depth:Vector3.right*a.box.Width)*Size;
            }
            if(Event.current.type==EventType.Repaint)foreach(var mark in splitMarks){
                var pixel=cam.WorldToScreenPoint(mark.point);
                if(pixel.z<=0)continue;
                var pos=UIPosition(pixel);
                if(pos.x>=x-22)continue;
                Fill(R(pos.x-4,pos.y-4,8,8),Ink,4);
                Fill(R(pos.x-3,pos.y-3,6,6),mark.kept?Mint:Rose,3);
            }
            if(Event.current.type==EventType.Repaint)DesignLine(UIPosition(cam.WorldToScreenPoint(from)),UIPosition(cam.WorldToScreenPoint(to)),4,Gold);
            return splitLoss>0&&!acceptLoss?"Pink marks will clear · Mint marks stay":null;
        }
        void CommitSplit(Tile old,Tile t){
            string issue=DivideSite(old,t,out var a,out var b,out int cost);
            if(splitLoss>0&&!acceptLoss&&issue==null)issue="Confirm clearing paint first";
            if(issue!=null||cost>wallet.Money){Notify(issue??"Insufficient funds");return;}
            var edit=new Edit{price=cost,divided=revisionId};var book=ParcelBook.For(tiles);
            void Remember(int i){if(!edit.ids.Contains(i)){edit.ids.Add(i);edit.before.Add(tiles[i]);}}
            var parent=Footprint.At(revisionId,old);
            for(int i=0;i<parent.Area;i++)Remember(parent.Cell(i));
            if(old.parcel.Active){
                Remember(a.Id);Remember(b.Id);
                edit.removed=new List<CurveParcel>{book.sites[revisionId]};
                edit.added=new[]{a.shape,b.shape};
                book.Remove(revisionId);
                tiles[revisionId]=new Tile{land=old.land,metroMask=old.metroMask};
            }
            foreach(var child in new[]{a,b}){
                child.box.Place(tiles,child.Id,child.plan);
                if(child.shape!=null)book.Add(tiles,child.shape);
            }
            revisionId=-1;wallet.Money-=cost;Record(edit);ApplyEdit(edit);Watch(a.Id,false);
        }
    }
}
