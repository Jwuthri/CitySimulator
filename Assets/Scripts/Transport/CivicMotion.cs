using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class Passengers
    {
        internal (int line,int minute,int waiting) YardStatus(int id,int minute){
            int next=1440,route=-1,queue=0;
            foreach(var a in buses.yardAssignments){
                if(a.yard!=id)continue;
                var p=lines[a.line];
                if(p==null||p.stops.Length==0||p.fleet<=0||p.period<=0)continue;
                queue+=p.waiting[0];
                int start=p.RunAt(0,minute);
                for(int i=start;i<=start+p.fleet;i++){
                    if(p.ScheduledRuns>0&&i>=p.firstRun+p.ScheduledRuns)break;
                    int coach=(i%p.fleet+p.fleet)%p.fleet;
                    if(coach<a.first||coach>=a.first+a.count)continue;
                    int departure=CeilToInt(p.Arrival(i,0)+p.dwell[0]);
                    if(departure<minute||departure>=next)continue;
                    route=a.line;next=departure;break;
                }
            }
            return (route,next,queue);
        }
    }
    public sealed partial class Transit
    {
        internal bool AnimateServices=true;
        internal int GateQueue(int id,int minute){
            if(Catalog.ReadyCapacity(sim.Tiles[id])<=0)return 0;
            int queue=0;
            for(int i=0;i<collections.Count;i++){
                if(collections[i].depot!=id)continue;
                float departure=360+i%8*7.2f;
                if(minute>=departure-10&&minute<departure)queue++;
            }
            return queue;
        }
        // Local coordinates are relative to the surveyed site, with the public
        // approach down the centre and the vehicle apron kept clear.
        void CivicActivity(int left,int right,int near,int far,int minute){
            var g=detail;
            var dark=C(0x273944);var bright=C(0xe8e6da);var steel=C(0x91a1a4);
            var green=C(0x39eca4,117);var amber=C(0xffb63c,116);var red=C(0xf14439,116);
            for(int z=near;z<=far;z++)for(int x=left;x<=right;x++){
                int id=Index(x,z);
                ref var t=ref sim.Tiles[id];
                if(id==Draft||t.lotParent!=0||t.build!=0||t.mapped||t.retainShell||t.district.historic||
                   t.wings.Custom||(!Catalog.ServiceSite(t.kind)&&!Catalog.Depot(t))||Bay.Protected(id))continue;
                int yaw=HarborView.SiteFacing(sim.Tiles,id,t);
                float w=t.SiteWidth(yaw),d=t.SiteDepth(yaw);
                Vector3 center=t.parcel.Active?t.parcel.Center:Footprint.At(id,t).Center;
                if(w<12||d<10||(center-eye).sqrMagnitude>200*200||
                    !GeometryUtility.TestPlanesAABB(planes,new Bounds(center,new Vector3(w+d,8,w+d))))continue;
                g.origin=center;g.yaw=yaw;
                float edge=w*.5f-1.42f,front=-d*.5f+1.15f;
                bool plant=t.kind==Kind.Power||t.kind==Kind.Water;
                bool school=t.kind==Kind.School,yard=t.kind==Kind.Waste,depot=Catalog.Depot(t);
                bool open=t.connected&&t.power&&t.water&&Catalog.Funding(t)>0;
                int count=0;
                if(plant)open=t.group!=0&&Catalog.Supply(t)>0;
                else if(yard){open=Catalog.ReadyCapacity(t)>0&&minute>=350&&minute<1080;count=GateQueue(id,minute);}
                else if(depot){
                    var board=passengers.YardStatus(id,minute);
                    open=board.line>=0&&board.minute-minute<=5;
                    count=board.waiting;
                }else if(school)open&=sim.PresentAt(id,minute)>0;
                else open=sim.StaffedStation(id,minute);
                var order=sim.State.civic.order;
                bool occupied=order.Active&&order.station==id;
                var lamp=!open?red:occupied||plant&&Catalog.Funding(t)<100?amber:green;
                float u=-edge;
                // Instrument plinth, hood and status strip.
                g.Box(u,.33f,front,1.87f,.38f,1.25f,steel);
                g.Box(u,.99f,front+.22f,1.66f,1.11f,.5f,dark);
                g.Box(u,1.55f,front+.18f,1.81f,.11f,.74f,bright);
                g.Box(u,1.35f,front-.05f,1.43f,.12f,.08f,lamp);
                if(plant){
                    float load=open?Catalog.Funding(t)*.01f:0;
                    float phase=AnimateServices?(float)(CitySecond%86400)*load*.3f:0;
                    for(int i=0;i<3;i++){
                        float a=u+(i-1)*.5f,h=.48f+.19f*load*Sin(phase+i*2.094f);
                        g.Cylinder(new Vector3(a,.51f,front-.31f),.177f,.33f,t.kind==Kind.Water?C(0x287da0):C(0xbb682c),10);
                        g.Cylinder(new Vector3(a,.55f,front-.31f),.088f,h,bright,8);
                        g.Box(a,.59f+h,front-.31f,.25f,.09f,.24f,steel);
                    }
                    for(int j=0;j<10;j++)g.Box(u+(j-4.5f)*.154f,1.68f,front,.13f,.15f,.11f,j<RoundToInt(load*10)?lamp:dark);
                    continue;
                }
                // Frontage rail and retracting leaf on the side path, outside the
                // public doorway. No moving arm crosses a vehicle path.
                var stripe=school?C(0xe6b344):yard?C(0x51a47d):t.kind==Kind.Fire||t.kind==Kind.Clinic?C(0xc83b32):C(0x296c9e);
                for(int sign=-1;sign<=1;sign+=2){
                    float post=edge+sign*.91f;
                    g.Box(post,.86f,front,.16f,1.47f,.16f,dark);
                    g.Box(post,1.6f,front,.2f,.18f,.2f,lamp);
                    g.Box(post,1.97f,front,.11f,.65f,.11f,steel);
                }
                g.Box(edge,2.32f,front,2.14f,.3f,.35f,stripe);
                // Metal threshold and side rails mark the pedestrian access.
                if(!depot&&!yard){
                    g.Box(edge,.104f,front,1.91f,.08f,2.09f,steel);
                    for(int sign=-1;sign<=1;sign+=2){
                        float rail=edge+.91f*sign;
                        g.Box(rail,.66f,front+.88f,.085f,1.1f,.085f,steel);
                        g.Box(rail,1.21f,front+.44f,.072f,.073f,.94f,bright);
                    }
                }
                for(int i=-1;i<=1;i++)g.Box(edge+i*.48f,2.32f,front-.187f,.26f,.09f,.04f,bright);
                if(school||yard||depot){
                    float span=open?.2f:1.65f;
                    g.Box(edge+.84f-span/2,1,front,span,.18f,.13f,bright);
                    for(float j=.12f;j<span;j+=.36f)g.Box(edge+.84f-j,1,front,.13f,.19f,.14f,stripe);
                }else{
                    g.Box(u,1.95f,front,.23f,.87f,.2f,dark);
                    g.Box(u,2.39f,front,1.42f,.55f,.21f,stripe);
                    if(t.kind==Kind.Clinic){
                        g.Box(u,2.39f,front-.12f,.44f,.12f,.04f,bright);
                        g.Box(u,2.39f,front-.13f,.12f,.43f,.04f,bright);
                    }else{
                        for(int j=-1;j<=1;j++){
                            var tip=new Vector3(u+.35f*j,2.49f,front-.14f);
                            var leg=new Vector3(.12f,-.18f,0);
                            g.Beam(tip,tip+leg,.067f,bright);
                            g.Beam(tip,tip+new Vector3(-leg.x,leg.y,0),.067f,bright);
                        }
                    }
                    // Emergency lane edges are paint, never colliders.
                    for(int side=-1;side<=1;side+=2)g.Box(-edge+2.55f+side*1.52f,.195f,front+.39f,.09f,.022f,2.6f,stripe);
                }
                if(yard||depot){
                    for(int j=0;j<7;j++)g.Box(u+(j-3)*.2f,1.03f,front-.08f,.13f,.25f,.12f,j<count?amber:steel);
                    if(yard){
                        float ratio=Catalog.Landfill(t)?Clamp01(t.refuse/(float)Catalog.Storage(t)):Clamp01(t.coverage.x/(float)Max(1,Catalog.ReadyCapacity(t)));
                        for(int j=0;j<3;j++){
                            float a=u+(j-1)*.59f;
                            g.Box(a,.76f,front-.36f,.57f,.49f,.54f,stripe);
                            if(ratio>0)g.Cylinder(new Vector3(a,1,front-.36f),.27f,ratio*(.38f+.11f*j),C(j==0?0x705039:0x998771),6,.09f);
                        }
                    }
                }
            }
            g.yaw=0;g.origin=Vector3.zero;
        }
    }
}
