using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Bind visitors to the existing day roster. Nothing here creates
        // citizens, new trips, deliveries, stock or additional fares.
        readonly List<Delivery> unloading=new();
        readonly Geo detail=new();
        Mesh shopMotion;
        internal float Rain;
        // Only the door lighting and blinds follow the daylight preview.
        // All trips, visitors and door movement stay on simulation time.
        internal float FrontLightHour=10.5f;
        internal static float Shutter(Tile t,in Operations shift,float lightHour){
            if(!t.power||shift.Bankrupt||shift.lastShift<=shift.firstShift)return 1;
            float from=shift.firstShift*.25f,to=shift.lastShift*.25f;
            return Max(1-InverseLerp(from-.25f,from,lightHour),InverseLerp(to-.25f,to,lightHour));
        }
        readonly List<(int road,float end)> repairs=new();
        internal void MarkResurfaced(int road,float time){
            if(repairs.Count>=512)repairs.RemoveAt(0);
            repairs.Add((road,sim.State.Day*24+time+.75f));
        }
        void RepairMarkers(Vector3 target){
            float now=sim.State.Day*24+hour;
            int drawn=0;
            for(int j=repairs.Count-1;j>=0;j--){
                var (road,end)=repairs[j];
                if(now>=end||now<end-.75f||sim.Tiles[road].kind!=Kind.Road||sim.Tiles[road].age>1){
                    repairs.RemoveAt(j);continue;
                }
                var center=Pos(road%N,road/N);
                if(drawn>=12||(target-center).sqrMagnitude>95*95)continue;
                int dir=Streets.CurbDirection(sim.Tiles,road);
                if(dir<0||!GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*18)))continue;
                detail.origin=center;detail.yaw=90*dir;
                for(int i=-1;i<=1;i++){
                    var p=new Vector3(5.94f,.12f,i*3.8f);
                    detail.Box(p,new Vector3(.31f,.055f,.31f),C(0x343437));
                    detail.Cylinder(p,.143f,.47f,C(0xfe6425),7,.028f);
                    detail.Cylinder(p+Vector3.up*.23f,.094f,.067f,C(0xfff2df),7,.078f);
                }
                drawn++;
            }
        }
        void ScheduleFronts(){
            IndexVisits();unloading.Clear();
            for(int i=0;i<sim.DeliveryCount;i++){
                var d=sim.DeliveryAt(i);
                if(d.Cases>0)unloading.Add(d);
            }
            unloading.Sort((a,b)=>a.Arrival!=b.Arrival?a.Arrival.CompareTo(b.Arrival):a.Shop.CompareTo(b.Shop));
        }
        // Eight-metre bins cover the two-metre door sensor with at most four
        // lookups. Wrapped cells are safe because the final test is in world space.
        readonly int[] doorBins=new int[32*32];
        int[] nextWalker=new int[DrawCapacity];
        static int DoorBin(int x,int z)=>(x&31)+((z&31)<<5);
        void IndexWalkers(){
            System.Array.Clear(doorBins,0,doorBins.Length);
            if(nextWalker.Length<Street.Count)System.Array.Resize(ref nextWalker,Street.Items.Length);
            for(int i=0;i<Street.Count;i++){
                ref var a=ref Street.Items[i];
                if(!a.Person)continue;
                int bin=DoorBin(FloorToInt(a.Position.x/8),FloorToInt(a.Position.z/8));
                nextWalker[i]=doorBins[bin];doorBins[bin]=i+1;
            }
        }
        float DoorOpening(Vector3 door){
            float nearest=3.6f;
            int right=FloorToInt((door.x+2)/8),far=FloorToInt((door.z+2)/8);
            for(int z=FloorToInt((door.z-2)/8);z<=far;z++)
            for(int x=FloorToInt((door.x-2)/8);x<=right;x++)
            for(int k=doorBins[DoorBin(x,z)];k>0;k=nextWalker[k-1])
                nearest=Min(nearest,(Street.Items[k-1].Position-door).sqrMagnitude);
            return 1-InverseLerp(.7f,3.6f,nearest);
        }
        void Streetside(Camera camera,Vector3 target){
            detail.Clear();
            if(material==null)return;
            var plots=ParcelBook.For(sim.Tiles);
            float minute=hour*60;
            DrawSiteTrips(target);
            int added=0;
            bool Near(int lot)=>lot!=Draft&&plots.sites.ContainsKey(lot)&&
                (sim.Tiles[lot].parcel.Center-target).sqrMagnitude<145*145&&
                (sim.Tiles[lot].parcel.Center-eye).sqrMagnitude<205*205;
            int range=9,x0=RoundToInt(target.x/Size),z0=RoundToInt(target.z/Size);
            int left=Max(0,x0-range),right=Min(N-1,x0+range),near=Max(0,z0-range),far=Min(N-1,z0+range);
            int limit=frameCost>.032f?18:48;
            for(int z=near;z<=far&&added<limit;z++)
            for(int x=left;x<=right&&added<limit;x++){
                int lot=Index(x,z);
                ref var t=ref sim.Tiles[lot];
                if(t.build>0)continue;
                if(!Near(lot))continue;
                if(hour<6||hour>=22)continue;
                int companion=0;
                for(int seat=0;seat<2;seat++){
                    if(occupancy>=DrawCapacity-1||Street.Count>=DrawCapacity-1)break;
                    int slot=seat;
                    if(t.level<1||t.people<=seat)continue;
                    slot=(seat+FloorToInt(minute/42)*2)%t.people;
                    if(companion>0){
                        for(int k=0;k<Min(t.people,18);k++){
                            if(!sim.TryResident(lot,k,out var other)||other.Id!=companion)continue;
                            slot=k;break;
                        }
                    }
                    if(!sim.TryResident(lot,slot,out var c)||!Available(ref c,lot)||c.CurrentOuting(hour).Valid)continue;
                    var shape=plots.sites[lot].Envelope(t);
                    if(shape==null)continue;
                    var q=Quaternion.Euler(0,t.parcel.yaw,0);
                    var origin=t.parcel.Center;
                    Vector3 World(Vector2 p,float y)=>origin+q*new Vector3(p.x,y,p.y);
                    float shift=Repeat(minute+lot*7,42);
                    var a=new StreetActor{Kind=StreetKind.Walker,Id=c.Id,Key=c.Id,Home=c.Home,Slot=slot,
                        Tile=lot,VisitLot=lot,Style=StreetActor.Look(c),Network=-1,Line=-1,GardenStop=true};
                    float gait=0;
                    a.Activity=StreetActivity.Garden;
                    if(Rain<.35f&&shape.gardenRadius>2.7f&&(shift>=23||!shape.hasBalcony)){
                        float turn=minute*4+lot+seat*.49f;
                        float radius=Min(shape.gardenRadius*.77f,4.9f);
                        a.Position=World(shape.garden+new Vector2(Cos(turn),Sin(turn))*radius,.09f);
                        a.Forward=q*new Vector3(-Sin(turn),0,Cos(turn));
                        a.GardenStop=false;gait=Repeat(turn*radius,150)*5;
                    }else if(seat==0&&Rain<.7f&&shape.hasBalcony&&shift<23){
                        a.Activity=StreetActivity.Balcony;a.Position=World(shape.balcony,shape.balconyHeight);
                        a.Forward=q*new Vector3(shape.balconyNormal.x,0,shape.balconyNormal.y);
                    }else continue;
                    if(!PlacePerson(a,gait))continue;
                    added++;
                    if(seat==0&&a.Activity==StreetActivity.Garden){
                        var family=sim.Family(c.Id);
                        companion=c.Age<18?family.Parent:family.FirstChild!=0?family.FirstChild:family.Spouse;
                    }
                }
            }
            bool indexed=false;
            // Slide the two leaves apart when an approaching pedestrian
            // reaches the measured doorstep. Close shop shutters at night.
            for(int z=near;z<=far;z++)
            for(int x=left;x<=right;x++){
                int lot=Index(x,z);
                if(!Near(lot))continue;
                ref var t=ref sim.Tiles[lot];
                if(t.build!=0||t.level==0)continue;
                var shape=plots.sites[lot].Envelope(t);
                if(shape==null)continue;
                var rot=Quaternion.Euler(0,t.parcel.yaw,0);
                var door=t.parcel.Center+rot*new Vector3(shape.doorX,0,shape.doorZ);
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(door+Vector3.up*1.5f,Vector3.one*4)))continue;
                if(!indexed){IndexWalkers();indexed=true;}
                float open=DoorOpening(door);
                detail.origin=door;detail.yaw=t.parcel.yaw+shape.doorAngle;
                bool shop=t.kind==Kind.Shops||Catalog.Mixed(t);
                float blind=shop?Shutter(t,sim.Report(lot),FrontLightHour):0;
                bool lit=shop&&blind<.99f;
                for(int sign=-1;sign<=1;sign+=2){
                    float leaf=sign*(.4f+.59f*open);
                    detail.Box(leaf,1.19f,-.123f,.792f,2.32f,.047f,C(0x294252));
                    detail.Box(leaf,1.36f,-.16f,.69f,1.74f,.04f,C(lit?0x946f49:0x354857,(byte)(lit?104:0)));
                    detail.Box(leaf-sign*.28f,1.08f,-.202f,.045f,.49f,.057f,C(0xd8b879));
                }
                if(shop&&blind<.1f&&(eye-door).sqrMagnitude<52*52){
                    // A lit menu or shop-hours plaque stays fixed beside the sliding leaves.
                    int trim=shape.hasCafe?0xa15432:lot%3==0?0x47715e:lot%3==1?0x354f6a:0x805145;
                    detail.Box(1.62f,1.46f,-.107f,.423f,.634f,.065f,C(trim));
                    detail.Box(1.62f,1.46f,-.145f,.367f,.574f,.021f,C(0x1d2c31));
                    detail.Box(1.62f,1.68f,-.164f,.278f,.041f,.018f,C(0xecc996,64));
                    for(int i=0;i<4;i++){
                        float w=.17f+.031f*((lot+i*3)%4);
                        detail.Box(1.49f+w*.5f,1.56f-i*.085f,-.164f,w,.018f,.018f,C(0xebdfca));
                    }
                }
                if(blind>.01f&&open<.1f&&!Catalog.Mixed(t)){
                    detail.Box(0,2.47f-blind*1.21f,-.24f,1.83f,blind*2.42f,.061f,C(0x434c56));
                    for(float y=0;y<blind*2.39f;y+=.26f)detail.Box(0,2.44f-y,-.284f,1.82f,.034f,.04f,C(0x899095));
                }
            }
            RepairMarkers(target);
            int lo=0,hi=unloading.Count;
            while(lo<hi){
                int m=(lo+hi)/2;
                if(unloading[m].Arrival<=minute-4)lo=m+1;else hi=m;
            }
            for(int i=lo;i<unloading.Count&&unloading[i].Arrival<=minute;i++){
                var d=unloading[i];
                float dt=minute-d.Arrival;
                if(dt<0||dt>=4||!SpaceForPerson||d.Shop==Draft||d.Shop<0||
                   (Pos(d.Shop%N,d.Shop/N)-eye).sqrMagnitude>150*150)continue;
                ref var t=ref sim.Tiles[d.Shop];
                int access=Access!=null?Access(d.Shop):sim.Frontage(d.Shop);
                if(access<0||t.build!=0||!OnDuty(d.Shop,out var receiver,out int slot))continue;
                var door=sim.Geometry.Doorstep(d.Shop,access);
                if(sim.Tiles[access].design==Catalog.Pedestrian){
                    access=sim.LoadingPoint(access,out _);
                    if(access<0)continue;
                }
                var road=Curves.Center(sim.Tiles,access);
                var inward=door-road;inward.y=0;
                if(inward.sqrMagnitude<16)continue;
                var q=Quaternion.LookRotation(inward);
                bool bay=Parking.LoadingSpace(access,d.Arrival,door,out var van,out var heading);
                if(!bay){van=road+q*new Vector3(-1.5f,.1f,2.2f);heading=q*Vector3.right;}
                var rear=bay?van-heading*3.05f+q*Vector3.forward*.86f:van+q*Vector3.forward*1.21f;
                if(!sim.Geometry.Dry(rear)||!sim.Geometry.Check(rear,door))continue;
                int priorCount=Street.Count;
                Submit(new StreetActor{Id=-84000000-d.Shop,Key=-84000000-d.Shop,Kind=StreetKind.Driver,Model=6,
                    Position=van,Forward=heading,Tile=d.Shop,Home=-1,Slot=-1,Network=-1,
                    FreightFrom=d.Factory,FreightTo=d.Shop,FreightArrival=d.Arrival,FreightCases=d.Cases},0,false,true);
                if(Street.Count==priorCount)continue;
                float progress=PingPong(dt*4,1);
                // Keep the walking cycle proportional to the actual setback.
                float distance=Vector3.Distance(rear,door);
                var position=Vector3.Lerp(rear,door,progress);
                bool loaded=Repeat(dt*4,2)<1;
                var forward=(loaded?door-rear:rear-door).normalized;
                var courier=PersonAt(receiver,slot,d.Shop,StreetActivity.Receiving,position,forward);
                courier.GardenStop=false;
                courier.Speed=distance/15;
                if(!PlacePerson(courier,progress*distance*6.4f))continue;
                if(!loaded)continue;
                detail.origin=position+forward*.39f;detail.yaw=Atan2(forward.x,forward.z)*Rad2Deg;
                detail.Box(0,1,0,.54f,.42f,.41f,C(0xc98b56));
                detail.Box(0,1,0,.078f,.44f,.43f,C(0xf6d6a2));
            }
            if(detail.Count==0)return;
            if(!shopMotion){shopMotion=new Mesh{name="Street doors and freight"};shopMotion.MarkDynamic();}
            detail.Write(shopMotion);
            Graphics.RenderMesh(new RenderParams(material){camera=camera},shopMotion,0,Matrix4x4.identity);
        }
    }
}
