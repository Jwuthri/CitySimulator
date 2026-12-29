using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class HarborView
    {
        internal void LanePlan(Tile road,List<int> stroke,Dictionary<int,Tile> proposed,bool reverse,Material ink){
            EnsurePlan();
            var g=studyGeo;
            g.Clear();g.urbanSurfaces=false;g.low=false;g.origin=Vector3.up*.224f;
            if(proposed==null)Curves.PreviewSection(g,road,road.curveA,reverse);
            else foreach(int id in stroke)if(proposed.TryGetValue(id,out var t)){
                int oldBay=Streets.CurbDirection(map,id);
                bool loss=oldBay>=0&&Streets.CurbDirection(map,id,t)<0;
                Curves.PreviewSection(g,t,id,loss:loss);
            }
            // Draw the proposed section in its own colours even while the
            // traffic heat map is painting the district underneath.
            g.PreparePlanInk();
            planRenderer.sharedMaterial=ink;
            g.Write(planMesh);planRenderer.enabled=true;
        }
    }

    public static partial class Curves
    {
        // Use the same cuts as the native Bezier strips. Right and left
        // follow the stroke even for an upgrade started at the opposite end.
        internal static bool LaneReverse(in Tile t,Vector3 direction)=>
            Vector3.Dot(Axes[t.turns&3]+Axes[t.turns>>2],direction)<0;
        static void LaneBands(Geo g,Cut a,Cut b,in Tile road,bool reversed,bool junction,int step){
            for(int k=0;k<4;k++){
                int slot=reversed?3-k:k,kind=LaneLayout.At(road.lanes,slot);
                float left=LaneLayout.Boundary(road,k),right=LaneLayout.Boundary(road,k+1);
                bool motor=kind==LaneLayout.Up||kind==LaneLayout.Down;
                if(motor||junction){
                    Streets.LaneStrip(g,a.Point(left,RoadY),b.Point(left,RoadY),
                        b.Point(right,RoadY),a.Point(right,RoadY),junction,junction,road.design);
                }else if(kind==LaneLayout.Bike){
                    Band(g,a,b,left,right,RoadY,CycleTracks.Green);
                    if(!g.low){
                        Band(g,a,b,left+.18f,left+.25f,PaintY,Mark);
                        Band(g,a,b,right-.25f,right-.18f,PaintY,Mark);
                    }
                }else if(kind==LaneLayout.Green)Band(g,a,b,left+.1f,right-.1f,.078f,C(0x73995f));
                else if(kind==LaneLayout.Park)Band(g,a,b,left,right,RoadY,C(0x697781));
                if(g.low||junction)continue;
                if(k!=0){
                    int prev=LaneLayout.At(road.lanes,reversed?slot+1:slot-1);
                    bool divider=motor&&(prev==LaneLayout.Up||prev==LaneLayout.Down);
                    if(!divider||(step&1)==0||prev!=kind)
                        Band(g,a,b,left-.057f,left+.057f,PaintY,divider&&prev!=kind?Median:Mark);
                }else Band(g,a,b,left-.02f,left+.09f,PaintY,Mark);
                if(k==3)Band(g,a,b,right-.09f,right+.02f,PaintY,Mark);
            }
        }
        // Paint flush with the asphalt. Repeated raised beams would look
        // like obstructions at pedestrian height.
        static void Marking(Geo g,float x,float z,float x1,float z1,float width=.132f){
            var a=new Vector3(x,.106f,z);var b=new Vector3(x1,.106f,z1);
            var r=Side((b-a).normalized)*(width*.5f);
            g.Quad(a-r,b-r,b+r,a+r,Mark);
        }
        static void CycleMark(Geo g){
            for(int side=-1;side<=1;side+=2){
                float x=side*.52f;
                for(int j=0;j<10;j++){
                    float a=j*PI*.2f,b=a+PI*.2f;
                    Marking(g,x+.32f*Cos(a),-.56f+.32f*Sin(a),x+.32f*Cos(b),-.56f+.32f*Sin(b),.072f);
                }
                Marking(g,0,1.38f,side*.52f,.88f);
            }
            Marking(g,-.52f,-.56f,0,-.56f,.08f);
            Marking(g,-.52f,-.56f,-.17f,-.1f,.08f);
            Marking(g,0,-.56f,-.21f,.05f,.08f);
            Marking(g,-.32f,.05f,-.06f,.05f,.08f);
            Marking(g,-.17f,-.1f,.35f,-.1f,.08f);
            Marking(g,0,-.56f,.35f,-.1f,.08f);
            Marking(g,.52f,-.56f,.27f,.21f,.08f);
            Marking(g,.27f,.21f,.5f,.21f,.08f);
        }
        static void LaneDetails(Geo g,in Tile t,bool reversed,float length,uint seed,bool clear,bool bay){
            if(length<4)return;
            float yaw=g.yaw;
            var origin=g.origin;
            for(int k=0;k<4;k++){
                int kind=LaneLayout.At(t.lanes,k);
                bool flip=kind==LaneLayout.Down||kind==LaneLayout.Bike&&k==0;
                float cx=LaneLayout.Middle(t,k)*(reversed?-1:1);
                g.origin=origin;g.yaw=yaw;
                g.origin=g.WorldPoint(new Vector3(cx,0,0));
                if(reversed!=flip)g.yaw+=180;
                if(kind==LaneLayout.Green&&clear&&length>=7){
                    MappedArt.TreeBed(g,new Vector3(0,.09f,0),4.38f,3.45f,seed+(uint)k);
                }else if(!g.low&&kind==LaneLayout.Park&&bay){
                    for(int j=-1;j<=1;j+=2)g.Box(0,.099f,j*4.96f,2.65f,.025f,.14f,Mark);
                    Marking(g,-.4f,-.86f,-.4f,.86f);
                    Marking(g,-.4f,.8f,.4f,.8f);
                    Marking(g,-.4f,0,.4f,0);
                    Marking(g,.4f,0,.4f,.8f);
                }else if(!g.low&&seed%3==0){
                    if(kind==LaneLayout.Bike)CycleMark(g);
                    else if(kind==LaneLayout.Up||kind==LaneLayout.Down){
                        Marking(g,0,-1.34f,0,1.26f,.17f);
                        for(int sign=-1;sign<=1;sign+=2)Marking(g,0,1.26f,sign*.55f,.5f,.16f);
                    }
                }
            }
            g.origin=origin;g.yaw=yaw;
        }
        static void SectionKerbs(Geo g,Cut a,Cut b,in Tile road,bool drive){
            if(g.low||road.corridor==0)return;
            for(int side=0;side<2;side++){
                int index=side*3;
                int slot=LaneLayout.At(road.lanes,index);
                float x=LaneLayout.Boundary(road,side==0?(slot==LaneLayout.Walk?1:0):(slot==LaneLayout.Walk?3:4));
                x+=side==0?-.11f:.11f;
                Band(g,a,b,x-.085f,x+.085f,drive?.081f:.117f,Kerb);
            }
        }
        internal static void LaneStreet(Geo g,Tile[] map,int id,int mask,int drives){
            ref var t=ref map[id];
            float saved=g.yaw;
            int dir=t.turns&3;
            bool straight=(mask&~(5<<(dir&1)))==0;
            if(!straight){
                // Keep elbow and junction interiors open for turning vehicles.
                // Carry the width of each approach to the stop line.
                g.yaw=0;
                g.Box(0,.052f,0,12,.05f,12,Streets.SurfaceColor(t.design));
                int crossings=!g.low&&Streets.Intersection(mask)?mask&~Junction.Interior(map,id,mask):0;
                for(int j=0;j<4;j++)if((mask&(1<<j))!=0){
                    g.yaw=j*90;
                    var other=map[id+Offsets[j]];
                    float side=other.lanes==0?3.6f:LaneLayout.Boundary(other,4);
                    g.Quad(new Vector3(-6,.079f,5.8f),new Vector3(-side,.079f,8),
                        new Vector3(side,.079f,8),new Vector3(6,.079f,5.8f),Streets.SurfaceColor(t.design));
                    if((crossings&(1<<j))!=0)
                        for(float u=.32f-side;u<side;u+=.68f)g.Box(u,.102f,6.93f,.36f,.017f,1.27f,Mark);
                }
            }else{
                g.yaw=dir*90;
                int n=g.low?1:8;
                var a=new Cut(Vector3.back*8,Vector3.forward);
                for(int j=0;j<n;j++){
                    var b=new Cut(Vector3.forward*(16f*(j+1)/n-8),Vector3.forward);
                    SectionKerbs(g,a,b,t,drives!=0);LaneBands(g,a,b,t,false,false,j);a=b;
                }
                LaneDetails(g,t,false,16,(uint)id,drives==0&&t.busMask==0&&!t.metroStop&&t.land==Land.Plain,
                    Streets.CurbDirection(map,id)>=0);
            }
            g.yaw=saved;
        }
        internal static void PreviewSection(Geo g,in Tile t,int id,bool? reversed=null,bool loss=false){
            bool curved=Curved(t);
            var arc=curved?new Arc(t):default;
            Vector3 dir=curved?arc.Tangent((t.curveFrom+t.curveTo)*.5f):Axes[t.turns&3];
            int count=curved?Clamp(CeilToInt((arc.Point(t.curveFrom)-arc.Point(t.curveTo)).magnitude/3f),2,250):6;
            var center=GridPoint(id);
            var start=curved?new Cut(arc,t.curveFrom):new Cut(center-dir*8,dir);
            var outline=C(loss?0xffbf46:0x71e5c0);
            bool flip=reversed??(curved&&LaneReverse(t,dir));
            for(int k=1;k<=count;k++){
                float u=(float)k/count;
                var end=curved?new Cut(arc,Lerp(t.curveFrom,t.curveTo,u)):new Cut(center+dir*(u*16-8),dir);
                float edge=t.RoadWidth*.5f;
                Band(g,start,end,-edge,edge,.056f,Walk);
                LaneBands(g,start,end,t,flip,false,k);
                Band(g,start,end,-edge,.32f-edge,.097f,outline);
                Band(g,start,end,edge-.32f,edge,.097f,outline);
                start=end;
            }
            var saved=g.origin;
            g.origin=saved+(curved?arc.Point((t.curveFrom+t.curveTo)*.5f):center);
            g.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
            LaneDetails(g,t,flip,curved?Length(t):16,0,false,!curved&&LaneLayout.Bay(t)>=0);
            g.origin=saved;g.yaw=0;
        }
        internal static void PavementAxis(in Tile t,float u,out Vector3 p,out Vector3 dir){
            var arc=new Arc(t);
            float f=Lerp(t.curveFrom,t.curveTo,u);
            p=arc.Point(f);dir=arc.Tangent(f);
        }
    }
}
