using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        bool fittingGap;
        int[] savedGround;
        int[] GroundMarks(Tile t){
            var original=reviewSites[rowIndex]==null?default:RefitTitle(reviewSites[rowIndex],rowIndex).wings.site;
            var marks=new System.Collections.Generic.List<int>();
            var grid=t.wings.site;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                var plant=grid.At(x,z);
                if(plant!=PlantChoice.Auto||t.retainShell&&grid[x,z]==SiteUse.Paving&&original[x,z]!=SiteUse.Paving)
                    marks.Add(x+16*z+256*(int)plant+1024*grid.Variety(x,z));
            }
            return marks.ToArray();
        }
        bool Stamp(int i,int[] marks,bool mirror,out Tile t){
            t=reviewTiles[i];var p=reviewSites[i];
            if(p==null||p.Envelope(t) is not BlockEnvelope shell)return false;
            float dx=(p.fit.Width-2)/16,dz=(p.fit.Depth-2)/16;
            foreach(int code in marks){
                int x=code&15,z=code>>4&15;if(mirror)x=15-x;
                var pos=new Vector2((x-7.5f)*dx,(z-7.5f)*dz);
                var plant=(PlantChoice)(code>>8&3);
                if(!p.Editable(x,z)||!shell.Plantable(pos)||t.wings.site[x,z]!=SiteUse.Grass)return false;
                if(plant==PlantChoice.Auto){
                    if(shell.Clearance(pos)<.5f*Sqrt(dx*dx+dz*dz))return false;
                    t.wings.site[x,z]=SiteUse.Paving;t.retainShell=true;
                }else{
                    if(plant==PlantChoice.Tree&&(code>>10)!=0&&shell.Clearance(pos)<Clamp(Min(dx,dz)*.5f,.6f,1.4f))return false;
                    t.wings.site.PlantAt(x,z,plant,code>>10);
                }
            }
            return true;
        }
        void CopyGround(bool mirror){
            var marks=GroundMarks(reviewTiles[rowIndex]);
            if(marks.Length==0)marks=savedGround;
            if(marks==null||marks.Length==0){Notify("Paint a yard first");return;}
            var accepted=new System.Collections.Generic.List<(int i,Tile t)>();
            for(int i=0;i<reviewTiles.Count;i++){
                if(drawnSites.Contains(RowId(i)))continue;
                if(Stamp(i,marks,mirror,out var t))accepted.Add((i,t));
            }
            if(accepted.Count==0){Notify("No compatible unpainted yards");return;}
            RememberStreet();
            foreach(var item in accepted){reviewTiles[item.i]=item.t;drawnSites.Add(RowId(item.i));}
            Notify($"{accepted.Count} yards updated · Undo to revert");ReviewQuote();
        }
        // Explicit review edits never change the quick placement quote.
        bool SpreadGap(int index){
            if(gridReview||!seamUnlocked)return false;
            var g=heldGaps[index];var delta=g.b-g.a;
            int b=reviewSites.FindIndex(p=>p.RectangleShape&&p.ring[1]==g.a*100);
            if(b<1)return false;
            var step=Vector2Int.RoundToInt(((Vector2)delta).normalized);
            int first=b;
            bool Mutable(int i){
                var p=reviewSites[i];
                return p.RectangleShape&&step*p.FrontMetres*100==p.ring[1]-p.ring[0]&&
                    !FixedTitle(i)&&reviewTiles[i].blockForm==0;
            }
            if(!Mutable(b))return false;
            while(first>0&&b-first<5&&Mutable(first-1)&&reviewSites[first-1].ring[1]==reviewSites[first].ring[0]&&
                  reviewSites[first-1].ring[2]==reviewSites[first].ring[3])first--;
            // Try the widest unlocked group first. Never move a purchased or painted lot.
            for(;first<b;first++){
                int count=b-first+1;
                var replacements=new CurveParcel[count];
                bool ok=true;
                for(int j=0;j<count&&ok;j++){
                    var old=reviewSites[first+j];
                    var ring=(Vector2Int[])old.ring.Clone();
                    var left=step*(RoundToInt(delta.magnitude*j/count)*100);
                    var right=step*(RoundToInt(delta.magnitude*(j+1)/count)*100);
                    ring[0]+=left;ring[3]+=left;ring[1]+=right;ring[2]+=right;
                    var p=new CurveParcel{ring=ring,streetLot=true,free=true};
                    if(p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)||!p.cells.Contains(old.address)||
                       ParcelConflict(tiles,ParcelBook.For(tiles),p)!=null){ok=false;break;}
                    for(int k=0;k<reviewSites.Count;k++)if((k<first||k>b)&&p.Overlaps(reviewSites[k]))ok=false;
                    foreach(int id in p.cells)if(metro.Overhead(id)||rail.Overhead(id)||tiles[id].metroStop)ok=false;
                    p.Assign(old.address);
                    if(BoundaryIssue(p,RefitTitle(p,first+j))!=null)ok=false;
                    replacements[j]=p;
                }
                if(!ok)continue;
                RememberStreet();heldGaps.RemoveAt(index);
                for(int j=0;j<count;j++){
                    var p=replacements[j];var t=RefitTitle(p,first+j);
                    reviewSites[first+j]=p;reviewTiles[first+j]=t;
                }
                break;
            }
            if(first==b)return false;
            rowIndex=b;ReviewQuote();return true;
        }
        void ContinueStreet(){
            var gap=heldGaps[heldGaps.Count-1];
            var back=Vector2Int.RoundToInt(((Vector2)gap.depth).normalized);
            var start=gap.a+back*6;var end=gap.b+back*6;
            int kind=tool;var config=CurrentCode();
            ApplyRow();if(reviewingRow)return;
            PickTool(kind);UsePreset(config);
            anchor=Index(RoundToInt(start.x/(float)Size),RoundToInt(start.y/(float)Size));
            hover=Index(RoundToInt(end.x/(float)Size),RoundToInt(end.y/(float)Size));
            if((uint)anchor>=Count||(uint)hover>=Count){Cancel();return;}
            frontPress=new Vector3(start.x,0,start.y);frontCursor=new Vector3(end.x,0,end.y);
            Preview();
            if(brush.Count>0&&problem==null)HoldRow();
            else{Notify(problem??"No remaining frontage");Cancel();}
        }
        void FitBend(int index){
            if(!seamUnlocked){Notify("Unlock widths first or leave this space open");return;}
            var gap=heldBends[index];
            if(reviewSites.Count>=FollowLimit){Notify("Start the next row at the gold edge");return;}
            string failure=null;
            fittingGap=true;
            try{
                int depth=RoundToInt(Vector3.Distance(gap.points[0],gap.points[^1]));
                for(int d=depth;d>=12;d--){
                    var p=gap.run.Slice(tiles,gap.edge,reviewFill?Mathf.Min(gap.run.Length,gap.edge+gap.length):gap.run.target,d*100);
                    if(p==null){failure??="Bend too tight";continue;}
                    string error=AllocateParcel(p,ParcelBook.For(tiles));
                    if(error!=null){failure??=error;continue;}
                    var t=p.DistrictModel(tiles,rowBase);
                    if(!t.wings.Valid()||!t.rules.Allows(t.wings)||
                       PolicyIssue(p.address,p,t,p.street,p.fit.yaw)!=null||
                       new ParkingLot(p.address,t,p.street,p.fit.yaw,p,entranceOnly:true).fromStreet==null){
                        failure??="Check entrance and zoning limits";continue;
                    }
                    RememberStreet();heldBends.RemoveAt(index);
                    rowIndex=reviewSites.Count;reviewSites.Add(p);reviewTiles.Add(t);ReviewQuote();return;
                }
            }finally{fittingGap=false;}
            Notify(failure??"Too shallow for a lot");
        }
        void FitGap(int index){
            var gap=heldGaps[index];
            if(gridReview||reviewSites.Count>=FollowLimit){Notify("Start a new row at the gold edge");return;}
            int w=RoundToInt((gap.b-gap.a).magnitude),d=RoundToInt(gap.depth.magnitude);
            if(!seamUnlocked&&MetreSize&&(w!=fixedMetres[tool].x||d!=fixedMetres[tool].y)){
                Notify("Unlock fixed widths to fit the gap");return;
            }
            var along=Vector2Int.RoundToInt(((Vector2)(gap.b-gap.a)).normalized);
            var back=Vector2Int.RoundToInt(((Vector2)gap.depth).normalized);
            if(w>96||d<12){Notify("Start a new row in the open frontage");return;}
            CurveParcel site=null;
            fittingGap=true;
            try{
                for(int depth=d;depth>=(seamUnlocked?12:d);depth--){
                    var p=CurveParcel.Rectangle(gap.a,along,back,w,depth,0);
                    if(EndFits(p,rowBase)){site=p;break;}
                    if(seamUnlocked&&depth==d)site=FitBoundary(rowBase,gap.a,along,back,w,depth,0);
                    if(site!=null)break;
                }
            }finally{fittingGap=false;}
            if(site==null){Notify("No safe entrance or address. Try sharing the adjoining terrace.");return;}
            RememberStreet();heldGaps.RemoveAt(index);
            int after=reviewSites.FindIndex(p=>p.free&&p.ring[1]==gap.a*100);
            rowIndex=after<0?reviewSites.Count:after+1;
            reviewSites.Insert(rowIndex,site);reviewTiles.Insert(rowIndex,site.DistrictModel(tiles,rowBase));
            ReviewQuote();
        }
        bool ShareTerrace(){
            int i=rowIndex;
            var source=reviewTiles[i];
            if(gridReview||source.kind!=Kind.Homes||!seamUnlocked)return false;
            var a=reviewSites[i];
            if(!a.RectangleShape||a.FrontMetres>16||FixedTitle(i))return false;
            var b=i+1<reviewSites.Count?reviewSites[i+1]:null;
            int gap=heldGaps.FindIndex(g=>g.a*100==a.ring[1]&&(g.b-g.a).magnitude>=8);
            var ring=(Vector2Int[])a.ring.Clone();
            if(gap>=0){
                var delta=heldGaps[gap].b-heldGaps[gap].a;
                if(delta.magnitude>16||Vector2.Dot(delta,ring[1]-ring[0])<=0)return false;
                ring[1]+=delta*100;ring[2]+=delta*100;
            }else{
                if(b==null||!b.RectangleShape||b.FrontMetres>16||a.ring[1]!=b.ring[0]||a.ring[2]!=b.ring[3]||
                    FixedTitle(i+1))return false;
                var otherPlan=reviewTiles[i+1];
                if(otherPlan.kind!=source.kind||otherPlan.design!=source.design||!otherPlan.rules.Equals(source.rules)||
                    !otherPlan.district.Equals(source.district)||!otherPlan.style.Equals(source.style))return false;
                ring[1]=b.ring[1];ring[2]=b.ring[2];
            }
            var joint=new CurveParcel{free=true,streetLot=true,ring=ring};
            if(joint.SurveyShape()!=null||!joint.RectangleShape||!Curves.AttachShape(tiles,joint)||
                !joint.cells.Contains(a.address)||ParcelConflict(tiles,ParcelBook.For(tiles),joint)!=null)return false;
            foreach(var other in reviewSites)if(other!=a&&(gap>=0||other!=b)&&joint.Overlaps(other))return false;
            foreach(int id in joint.cells)if(metro.Overhead(id)||rail.Overhead(id)||tiles[id].metroStop)return false;
            joint.Assign(a.address);
            var t=RefitTitle(joint,i);t.blockForm=4;
            if(t.rules.parking!=0||joint.Envelope(t)==null||PolicyIssue(a.address,joint,t,joint.street,joint.fit.yaw)!=null||
                new ParkingLot(a.address,t,joint.street,joint.fit.yaw,joint,entranceOnly:true).fromStreet==null)return false;
            RememberStreet();
            if(gap>=0)heldGaps.RemoveAt(gap);
            else{reviewSites.RemoveAt(i+1);reviewTiles.RemoveAt(i+1);}
            reviewSites[i]=joint;reviewTiles[i]=t;streetStudy=true;ReviewQuote();return true;
        }
        static readonly string[] Forms={"Auto","Bar","L plan","Court","Shared"};
        bool ChooseForm(byte form){
            var p=reviewSites[rowIndex];var t=reviewTiles[rowIndex];
            if(p==null||t.blockForm==4||form>3||drawnSites.Contains(p.address))return false;
            t.blockForm=form;
            var shell=p.Envelope(t);
            if(form!=0&&(shell==null||form==2&&!shell.ell||form==3&&!shell.court))return false;
            if(new ParkingLot(p.address,t,p.street,p.fit.yaw,p,entranceOnly:true).fromStreet==null)return false;
            RememberStreet();reviewTiles[rowIndex]=t;streetStudy=true;ReviewQuote();return true;
        }
    }
}
