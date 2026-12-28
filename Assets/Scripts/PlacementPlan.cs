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

        void BeginPlan(){
            var t=Choice();
            var box=previewLot;
            PickTool(0);
            noticeEnd=0;
            placement=t;draft=box;selected=box.Address;panel=Panel.Renovate;
            draftLayout=t.layout;draftTurns=t.turns;draftWings=t.wings;
            improve=grow=false;
            StartDesigner();
        }
        void FinishPlan(bool confirm){
            var t=Proposal(draft,out int cost,out string error);
            if(confirm && error!=null){Notify(error);return;}
            PickTool((int)t.kind);
            if(confirm)BuildSite(draft,t,cost);
        }
    }

    public sealed partial class HarborView
    {
        // Empty sites have no district geometry to hide. Batch a whole drag in
        // one transient mesh and never put a preview in the simulation map.
        Mesh planMesh;
        MeshRenderer planRenderer;
        internal void HidePlan(){
            if(planRenderer)planRenderer.enabled=false;
        }
        internal void ShowPlan(Footprint box,Tile t,Material ink,bool editing=false,List<int> row=null){
            if(!planMesh){
                planMesh=new Mesh{name="Lot preview"};
                planMesh.MarkDynamic();statics.Add(planMesh);
                planRenderer=Materialize(planMesh,material,"Lot preview").GetComponent<MeshRenderer>();
                planRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            planRenderer.sharedMaterial=t.wings.Custom?ink:material;
            var g=studyGeo;
            g.Clear();g.low=t.wings.Custom || row!=null;
            int count=row?.Count??1;
            for(int n=0;n<count;n++){
                if(row!=null){
                    int address=row[n];
                    box=new Footprint(address%N-(t.Width-1)/2,address/N-(t.Depth-1)/2,t.Width,t.Depth);
                }
                int id=box.Address,seed=StyleSeed(id%N,id/N);
                int yaw=LotFacing(id,box.SizeTile(t,id));
                g.origin=box.Center+Vector3.up*.18f;g.yaw=yaw;
                if(!t.wings.Custom)Architecture.Draw(g,t,seed);
                else new Lot(g,seed,1).Plan(t.wings,yaw%180==0?box.Width*16:box.Depth*16,
                    yaw%180==0?box.Depth*16:box.Width*16,editing);
            }
            if(t.wings.Custom)g.PreparePlanInk();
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
        internal void Plan(WingPlan plan,float width,float depth,bool editing){
            var grid=SiteGrid.Start(plan,width,depth);
            Top(0,0,0,width-.10f,depth-.10f,C(0x7af0c8));
            Top(0,.025f,0,width-.64f,depth-.64f,C(0x25554e));
            Top(0,.05f,0,width-1,depth-1,C(0x98bd78));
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
                float border=pass==0?.36f:0;
                while(areas.Next(SiteUse.Building,out var r))
                    Top(r.center.x,.11f+pass*.03f,r.center.y,r.width+border,r.height+border,pass==0?C(0x344854):C(0xfffcf1));
            }
            var door=plan.Entrance(width,depth);
            Top(door.center.x,.17f,door.yMin,Mathf.Min(4,door.width*.7f),.68f,C(0x13756a));
            float dx=(width-2)/16,dz=(depth-2)/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(grid[x,z]!=SiteUse.Grass || !YardTree(seed,x,z,dx,dz))continue;
                var point=V((x-7.5f)*dx,.15f,(z-7.5f)*dz);
                float radius=Mathf.Min(dx,dz)*.4f;
                g.Cylinder(point,radius,.01f,C(0x407756));
                g.Cylinder(point+V(-.09f,.02f,.09f),radius*.72f,.01f,C(0x6da358));
            }
            if(!editing)return;
            for(int k=1;k<16;k++){
                float line=Mathf.Max(dx,dz)*.038f;
                var color=C(0x183e35,k%4==0?(byte)82:(byte)46);
                Top(dx*(k-8),.19f,0,line,depth-2,color);
                Top(0,.19f,dz*(k-8),width-2,line,color);
            }
        }
    }
}
