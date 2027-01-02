using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool brushNext;
        Tile placement;
        bool Placing=>Editing && placement.kind!=Kind.Empty;
        Tile DesignTile=>Placing?placement:tiles[selected];

        CurveParcel pendingParcel;
        CurveParcel DraftParcel=>Placing?pendingParcel:
            DesignTile.parcel.Active?ParcelBook.For(tiles).sites[selected]:null;
        (Vector3 focus,float angle,float tilt,float distance) prePaintView;
        void BeginPlan(CurveParcel shape=null){
            planSource=pinnedFacility;
            prePaintView=(goal,goalAngle,goalTilt,goalDistance);
            var p=shape??(straightSurvey?frontParcels[0]:null);
            var t=paintingRow?reviewTiles[rowIndex]:p==null?Choice():FreePlan(p,Choice());
            var box=p==null?(paintingRow?reviewBoxes[rowIndex]:previewLot):Footprint.At(p.address,t);
            if(!paintingRow&&p==null&&copiedPaint.Custom&&box.Width==copiedSize.x&&box.Depth==copiedSize.y&&t.rules.Allows(copiedPaint))
                t.wings=copiedPaint;
            bool incompatible=copiedPaint.Custom&&!t.wings.Same(copiedPaint);
            switchingBlockSite=true;
            try{PickTool(0);}finally{switchingBlockSite=false;}
            noticeEnd=0;
            pendingParcel=p;placement=t;draft=box;selected=box.Address;panel=Panel.Renovate;
            draftLayout=t.layout;draftTurns=t.turns;draftWings=t.wings;
            improve=grow=false;
            StartDesigner();
            if(incompatible)WingNote("Copied plan does not fit. Using a fresh layout.");
        }
        void FinishPlan(bool confirm){
            var t=Proposal(draft,out int cost,out string error);
            if(confirm && error!=null){Notify(error);return;}
            var p=pendingParcel;
            if(returnBlockSite!=null){returnBlockSite(confirm?p:null,t);return;}
            pendingParcel=null;
            if(paintingRow){
                if(confirm){RememberStreet();reviewTiles[rowIndex]=t;drawnSites.Add(selected);}
                bool compact=dockBrush>=0;
                paintingRow=false;PickTool(compact?beforeBrush.kind:(int)t.kind);
                if(compact){rowLots=beforeBrush.row;followRoad=beforeBrush.follow;paintLots=beforeBrush.fill;freeShape=beforeBrush.draw;}
                else{paintLots=reviewFill;rowLots=!reviewFill;followRoad=reviewFollow;zoneAdvanced=true;}
                (goal,goalAngle,goalTilt,goalDistance)=prePaintView;
                reviewingRow=true;ReviewQuote();return;
            }
            PickTool(Catalog.Depot(t)?12:(int)t.kind);
            placeDepot=Catalog.Depot(t);
            if(p!=null&&p.painted)freeShape=brushNext=true;
            if(!confirm){
                (goal,goalAngle,goalTilt,goalDistance)=prePaintView;
                if(p!=null&&p.free&&p.painted){corners.Clear();corners.AddRange(p.ring);Preview();}
                return;
            }
            pinnedFacility=planSource;
            if(p==null){BuildSite(draft,t,cost);return;}
            var edit=new Edit{price=cost,added=new[]{p}};
            int id=p.address;
            edit.ids.Add(id);edit.before.Add(tiles[id]);
            t.land=tiles[id].land;t.metroMask=tiles[id].metroMask;
            if(Zoned(t.kind))t.level=0;
            else t.build=Catalog.Duration(t);
            sim.TrackQueue(pinnedFacility,id,t,ServiceGroup(t,draft),(int)(localTime*60),cost);
            tiles[id]=t;ParcelBook.For(tiles).Add(tiles,p);
            if(Zoned(t.kind))TrackBlock(edit);
            if(remedyLot>=0&&t.kind==remedyKind)TrackResponse(id);
            wallet.Money-=cost;Record(edit);ApplyEdit(edit);PlayBuild();
            if(remedyLot>=0)ReturnToIssue();
        }
    }

    public sealed partial class HarborView
    {
        // Empty sites have no district geometry to hide. Batch a whole drag in
        // one transient mesh and never put a preview in the simulation map.
        internal bool zoneBuildings;
        Mesh planMesh;
        MeshRenderer planRenderer;
        internal void HidePlan(){
            ClearSurveyPlants();
            if(planRenderer){
                planRenderer.enabled=false;
                planRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(botanicalPreview)botanicalPreview.enabled=false;
            if(brushPreview)brushPreview.enabled=false;
        }
        void EnsurePlan(){
            if(!planMesh){
                planMesh=new Mesh{name="Lot preview"};
                planMesh.MarkDynamic();statics.Add(planMesh);
                planRenderer=Materialize(planMesh,material,"Lot preview").GetComponent<MeshRenderer>();
                planRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        internal void ShowPlan(Footprint box,Tile t,Material ink,bool editing=false,List<int> row=null,List<Curves.Front> front=null,int through=-1,FrontageStudy study=null,IList<CurveParcel> parcels=null,bool clearing=false,List<Footprint> plots=null,IList<Tile> models=null,bool buildings=false,HashSet<int> outlines=null,HashSet<int> pending=null,bool fine=false,bool editFootprint=false){
            EnsurePlan();
            ClearSurveyPlants();
            if(botanicalPreview)botanicalPreview.enabled=false;
            bool live=(models==null?zoneBuildings:buildings)&&Zoned(t.kind)&&!editing&&!clearing&&study==null;
            buildings|=live;
            bool paper=!buildings&&!editing&&!clearing&&Zoned(t.kind);
            bool useInk=!buildings&&(paper||plots!=null||parcels!=null||t.wings.Custom||front!=null||study!=null);
            planRenderer.shadowCastingMode=live?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;
            var finish=live&&urbanSurfaces&&!pilotOnly?urbanSurfaces:material;
            planRenderer.sharedMaterial=useInk?ink:finish;
            var g=studyGeo;
            g.Clear();g.urbanSurfaces=live&&urbanSurfaces&&finish==urbanSurfaces;
            g.low=live?(parcels?.Count??row?.Count??1)>4:t.wings.Custom || row!=null;
            int count=study==null&&parcels==null?(row?.Count??1):0;
            if(live)BeginPreviewPlants(g,g.low?2:1);
            int proposalIndex=0;
            if(parcels!=null)foreach(var p in parcels){
                int id=p.address;
                var plan=models!=null?models[proposalIndex++]:clearing?map[id]:t.parcel.Active?t:p.DistrictModel(map,t);
                g.origin=p.fit.Center+Vector3.up*(live?.035f:.23f);g.yaw=p.fit.yaw;
                var lot=new Lot(g,StyleSeed(id%N,id/N),Architecture.ModelLevel(plan),plan.design,plan.income);
                if(outlines?.Contains(id)==true){
                    lot.ParcelGround(p,plan,true);
                    if(pending?.Contains(id)==true)lot.ReviewDots(plan,p.fit.Width,p.fit.Depth,p);
                    continue;
                }
                if(buildings){
                    plan.level=Mathf.Max(1,plan.level);plan.build=0;
                    lot.ParcelGround(p,plan);lot.ParcelBuilding(plan,p.fit.Width,p.fit.Depth,p);continue;
                }
                lot.ParcelGround(p,plan,true,clearing);
                if(!clearing&&!editFootprint&&p.Envelope(plan) is BlockEnvelope form)lot.BlockBuilding(form,plan,true);
                else if(!clearing)lot.Plan(plan.wings,p.fit.Width,p.fit.Depth,editing,true,p,plan.kind,fine);
            }
            if(study!=null){
                g.origin=Vector3.zero;g.yaw=0;
                var points=study.ring;
                var tint=Geo.C(0xffca78);
                for(int j=0;j<points.Count&&points.Count>1;j++){
                    var a=FrontageStudy.Position(points[j]);
                    var b=FrontageStudy.Position(points[(j+1)%points.Count]);
                    var delta=b-a;
                    int steps=Mathf.Max(1,Mathf.RoundToInt(delta.magnitude/4));
                    for(int i=0;i<steps;i++)
                        g.Box(a+delta*((i+.5f)/steps),new Vector3(.53f,.14f,delta.magnitude*.73f/steps),tint,
                            Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
                }
                g.Box(FrontageStudy.Position(study.door),new Vector3(1.2f,.2f,1.2f),Geo.C(0xfff4da));
            }
            for(int n=0;n<count;n++){
                if(row!=null){
                    int address=row[n];
                    if(models!=null)t=models[n];
                    box=plots!=null?plots[n]:new Footprint(address%N-(t.Width-1)/2,address/N-(t.Depth-1)/2,t.Width,t.Depth);
                    if(plots!=null)t=box.SizeTile(t,address);
                }
                int id=box.Address,seed=StyleSeed(id%N,id/N);
                int yaw=LotFacing(id,box.SizeTile(t,id));
                g.origin=box.Center+Vector3.up*(live?.035f:.18f);g.yaw=yaw;
                if(outlines?.Contains(id)==true){
                    g.Box(Vector3.zero,new Vector3(box.Width*16-.4f,.09f,box.Depth*16-.4f),Geo.C(0x486e61));
                    if(pending?.Contains(id)==true){
                        bool turn=yaw%180!=0;
                        new Lot(g,seed,1,t.design).ReviewDots(t,(turn?box.Depth:box.Width)*16,(turn?box.Width:box.Depth)*16,null);
                    }
                    continue;
                }
                if(buildings){
                    var opening=box.SizeTile(t,id);opening.level=Mathf.Max(1,opening.level);opening.build=0;
                    Architecture.Draw(g,opening,seed,map);
                }
                else if(!t.wings.Custom&&!paper)Architecture.Draw(g,t,seed,map);
                else if(t.parcel.Active)new Lot(g,seed,1).Plan(t.wings,t.parcel.Width,t.parcel.Depth,editing,fine:fine);
                else new Lot(g,seed,1).Plan(WingPlan.From(t),yaw%180==0?box.Width*16:box.Depth*16,
                    yaw%180==0?box.Depth*16:box.Width*16,editing,kind:t.kind,fine:fine);
            }
            if(!buildings&&!paper&&(front!=null||plots!=null)){
                g.origin=Vector3.zero;g.yaw=0;
                for(int i=0;i<row.Count;i++){
                    int address=row[i];
                    var plot=plots!=null?plots[i]:new Footprint(address%N-(t.Width-1)/2,address/N-(t.Depth-1)/2,t.Width,t.Depth);
                    var center=plot.Center+Vector3.up*.34f;
                    for(int side=-1;side<=1;side+=2){
                        g.Box(center+Vector3.right*(side*(plot.Width*8-.26f)),new Vector3(.41f,.12f,plot.Depth*16-.3f),Geo.C(0x80f2d1));
                        g.Box(center+Vector3.forward*(side*(plot.Depth*8-.26f)),new Vector3(plot.Width*16-.3f,.12f,.41f),Geo.C(0x80f2d1));
                    }
                }
                // The dashed gold curb is a guide. The solid outlines are the purchase.
                for(int j=1;j<=through;j++){
                    var a=front[j-1].edge;var b=front[j].edge;
                    var delta=b-a;
                    g.Box((a+b)*.5f+Vector3.up*.33f,new Vector3(.39f,.16f,delta.magnitude*.73f),Geo.C(0xffc878),
                        Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
                }
            }
            if(live){g.plants=null;UploadPreviewPlants();}
            if(useInk)g.PreparePlanInk();
            g.Write(planMesh);planRenderer.enabled=true;
        }
    }

    public sealed partial class Geo
    {
        // The district material stores glow in alpha. GuideInk needs opacity
        // instead, including on the parking lines shared with the built model.
        internal void PreparePlanInk(){
            for(int i=0;i<colors.Count;i++){
                var c=colors[i];
                if(c.a==0){c.a=255;colors[i]=c;}
            }
        }
    }

    internal readonly partial struct Lot
    {
        // The plan is drawn over the map in unlit ink. Keep the surface dark,
        // and use a small frontage tab for the use of each lot in a mixed batch.
        static readonly Color32 SurveyLot=C(0x436d54,242),SurveyOutline=C(0x0d1523);
        static Color32 PlanRoof(Kind kind)=>kind switch{
            Kind.Homes=>C(0xf0ebda),Kind.Shops=>C(0xf2ad65),
            Kind.Offices=>C(0xb6a2ea),Kind.Industry=>C(0xd58165),_=>C(0xfffcf1)
        };
        static Color32 PlanEntry(Kind kind)=>kind switch{
            Kind.Homes=>C(0x65bc9c),Kind.Shops=>C(0x639dda),
            Kind.Offices=>C(0xc2adff),Kind.Industry=>C(0xf6be70),_=>C(0xfffcf1)
        };
        internal void ReviewDots(Tile t,float width,float depth,CurveParcel parcel){
            var mesh=g;
            void Edge(Vector2 a,Vector2 b){
                int n=Mathf.Max(1,Mathf.RoundToInt(Vector2.Distance(a,b)/2.4f));
                for(int i=0;i<n;i++){
                    var pt=Vector2.Lerp(a,b,i/(float)n);
                    mesh.Box(new Vector3(pt.x,.27f,pt.y),new Vector3(.88f,.08f,.88f),C(0xffc15e));
                }
            }
            if(parcel?.Envelope(t) is BlockEnvelope block){
                foreach(var wall in block.walls)Edge(wall.a,wall.b);
                return;
            }
            var wings=WingPlan.From(t);
            var grid=SiteGrid.Start(wings,width,depth);
            for(int i=0;i<wings.Count;i++){
                var w=wings[i];
                for(int z=w.z;z<w.Back;z++)for(int x=w.x;x<w.Right;x++)grid[x,z]=SiteUse.Building;
            }
            var patches=new SitePatches(grid,width,depth);
            while(patches.Next(SiteUse.Building,out var r)){
                var a=new Vector2(r.xMin,r.yMax);var b=new Vector2(r.xMax,r.yMin);
                Edge(r.min,a);Edge(a,r.max);Edge(r.max,b);Edge(b,r.min);
            }
        }
        internal void Plan(WingPlan plan,float width,float depth,bool editing,bool irregular=false,CurveParcel parcel=null,Kind kind=Kind.Empty,bool fine=false){
            bool survey=!editing&&Grid.Zoned(kind);
            var grid=SiteGrid.Start(plan,width,depth);
            if(!irregular){
                Top(0,0,0,width-.10f,depth-.10f,survey?SurveyLot:C(0x7af0c8));
                if(!survey)Top(0,.025f,0,width-.64f,depth-.64f,C(0x25554e));
            }
            if(!survey&&parcel?.painted!=true)Top(0,.05f,0,width-1,depth-1,C(0x98bd78));
            var areas=new SitePatches(grid,width,depth);
            while(areas.Next(SiteUse.Parking,out var park))MotorCourt(park,grid.parkingAngle);
            areas=new SitePatches(grid,width,depth);
            while(areas.Next(SiteUse.Paving,out var path))
                Top(path.center.x,.08f,path.center.y,path.width,path.height,C(0xe8c496));
            // Merge the wings and brush extensions before drawing their shared perimeter.
            for(int i=0;i<plan.Count;i++){
                var w=plan[i];
                for(int z=w.z;z<w.Back;z++)for(int x=w.x;x<w.Right;x++)grid[x,z]=SiteUse.Building;
            }
            for(int pass=0;pass<2;pass++){
                areas=new SitePatches(grid,width,depth);
                float border=pass==0?(survey?.63f:.36f):0;
                while(areas.Next(SiteUse.Building,out var r))
                    Top(r.center.x,.11f+pass*.03f,r.center.y,r.width+border,r.height+border,pass==0?(survey?SurveyOutline:C(0x243844)):survey?PlanRoof(kind):C(0xfffcf1));
            }
            var door=plan.Entrance(width,depth);
            if(door.width>0)Top(door.center.x,.17f,door.yMin,Mathf.Min(4,door.width*.7f),survey?1.25f:.68f,survey?PlanEntry(kind):C(0x13756a));
            float dx=(width-2)/16,dz=(depth-2)/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(parcel?.painted==true){
                    if(!parcel.Editable(x,z))continue;
                    if(grid[x,z]==SiteUse.Grass)Top((x-7.5f)*dx,.05f,(z-7.5f)*dz,dx,dz,survey?SurveyLot:C(0x98bd78));
                }
                bool shrub=grid.At(x,z)==PlantChoice.Shrub;
                bool garden=grid.At(x,z)==PlantChoice.Auto&&irregular&&GardenTree(plan,seed,x,z,dx,dz);
                if(grid[x,z]!=SiteUse.Grass || !shrub&&!HasTree(plan,seed,x,z,dx,dz,irregular))continue;
                var point=V((x-7.5f)*dx,.15f,(z-7.5f)*dz);
                float radius=garden?Mathf.Min(dx*1.6f,1.6f):Mathf.Min(dx,dz)*.4f;
                if(shrub)radius*=.68f;
                g.Cylinder(point,radius,.01f,shrub?C(0x65852f):C(0x407756));
                g.Cylinder(point+V(-.09f,.02f,.09f),radius*.72f,.01f,C(0x6da358));
            }
            if(!editing)return;
            if(fine)for(int k=1;k<32;k+=2){
                float halfLine=Mathf.Min(dx,dz)*.029f;
                Top(dx*(k-16)*.5f,.19f,0,halfLine,depth-2,C(0x183e35,48));
                Top(0,.19f,dz*(k-16)*.5f,width-2,halfLine,C(0x183e35,48));
            }
            for(int k=1;k<16;k++){
                float line=Mathf.Max(dx,dz)*.038f;
                var color=C(0x183e35,k%4==0?(byte)82:(byte)46);
                Top(dx*(k-8),.19f,0,line,depth-2,color);
                Top(0,.19f,dz*(k-8),width-2,line,color);
            }
        }
    }
}
