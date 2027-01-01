using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Store each curb position once. Traffic and drawing must agree on
        // where the parked van is, including on the substeps of a long frame.
        struct CurbStop {
            internal StreetActor van;
            internal Vector3 door,rear;
            internal float elapsed;
            internal bool bay;
            internal int sign;
        }
        readonly CurbStop[] curbStops=new CurbStop[32];
        int curbCount;
        internal int PreparedStops=>curbCount;
        internal float CurbMinute=>hour*60;
        internal int MovingVans{get;private set;}
        internal int RepairVisits{get;private set;}
        internal int LaneStops{get;private set;}
        internal int ShopChanges{get;private set;}

        void RegisterStop(StreetActor van,Vector3 door,Vector3 rear,float elapsed,bool bay,int sign){
            if(curbCount>=curbStops.Length||InLoadingArea(van))return;
            for(int j=0;j<curbCount;j++)
                if((curbStops[j].van.Position-van.Position).sqrMagnitude<36)return;
            curbStops[curbCount++]=new CurbStop{van=van,door=door,rear=rear,elapsed=elapsed,bay=bay,sign=sign};
            if(!bay)LaneStops++;
        }

        bool IntersectsStop(in StreetActor car){
            for(int i=0;i<curbCount;i++){
                ref var stop=ref curbStops[i];
                if(stop.van.Id==car.Id||stop.bay)continue;
                var delta=car.Position-stop.van.Position;
                if(delta.sqrMagnitude>121||Abs(delta.y)>1.5f)continue;
                var heading=stop.van.Forward;
                var right=MappedStreets.Right(heading);
                float length=car.Kind==StreetKind.Bus?5.25f:car.Model>=6?2.72f:2.29f;
                float forward=Abs(Vector3.Dot(car.Forward,heading)),cross=Abs(Vector3.Dot(car.Forward,right));
                if(Abs(Vector3.Dot(delta,heading))<2.74f+length*forward+cross&&
                   Abs(Vector3.Dot(delta,right))<1.08f+length*cross+forward)return true;
            }
            return false;
        }

        // Imported addresses have no grid frontage. Pick the near side of a
        // measured surface street, honouring one-way and left traffic rules.
        bool AtlasStop(Vector3 entry,out Vector3 pos,out Vector3 heading,out Vector3 door,out int tile){
            pos=heading=door=default;tile=-1;
            if(!RealRegion.Active)return false;
            var map=MappedStreets.For(RealRegion.Current);
            int edge=map.Closest(entry,Vector3.zero,out float d);
            if(edge<0||!map.CanDrive(edge))return false;
            ref var span=ref map.spans[edge>>1];
            if(!span.sidewalk||span.underpass||span.length<8.2f)return false;
            d=Clamp(d,4.1f,span.length-4.1f);
            heading=map.Dir(edge);
            var center=map.Origin(edge)+heading*d;
            center.y=span.y;
            var side=MappedStreets.Right(heading)*map.side;
            if(Vector3.Dot(entry-center,side)<0){
                if(span.oneWay!=0)return false;
                heading=-heading;side=-side;
            }
            tile=MappedStreets.TileAt(center);
            ref var t=ref sim.Tiles[tile];
            if(t.busMask!=0||t.metroStop||t.Median!=0||t.design==5&&t.kind==Kind.Road||
               BusLanes!=null&&(BusLanes[tile*4]||BusLanes[tile*4+1]||BusLanes[tile*4+2]||BusLanes[tile*4+3]))return false;
            pos=center+side*(span.half-1.17f);
            // A mapped address may be a centroid deep inside a block.
            // Use its pavement entrance instead of walking through walls.
            door=center+side*(span.half+1.24f)+heading*2.3f;
            return (door-entry).sqrMagnitude<32*32&&sim.Geometry.Dry(door);
        }

        // Each site gets a stable slot at the start of the working day.
        void RepairRounds(Vector3 target,float minute){
            if(minute<480||minute>=613)return;
            int x=RoundToInt(target.x/Size),z=RoundToInt(target.z/Size);
            for(int j=Max(0,z-6);j<=Min(N-1,z+6);j++)
            for(int i=Max(0,x-6);i<=Min(N-1,x+6);i++){
                int lot=Index(i,j);
                ref var t=ref sim.Tiles[lot];
                if(t.condition.daysLeft<=0||lot==Draft||t.build>0||t.lotParent!=0||!Adaptable(t))continue;
                int start=480+(int)(Hash((uint)lot)%120);
                if(minute<start||minute>=start+14)continue;
                int road=Access!=null?Access(lot):sim.Frontage(lot);
                if(road>=0)ServiceStop(lot,road,sim.Geometry.Doorstep(lot,road),start,minute,14,2,-42000000-lot);
            }
        }

        internal static bool Adaptable(in Tile t)=>Zoned(t.kind)&&!Viability.Protected(t)&&
            !t.wings.Custom&&(t.parcel.Active||!Architecture.CustomModel(t))&&!Architecture.RegionalHome(t,Bay.World)&&Lot.StreetRenovation(t);

        internal static int ShopChange(in Operations shift,int day){
            if(shift.Bankrupt||shift.Home==0&&shift.Former!=0)return -1;
            int since=shift.Move==FirmMove.Reopened?Max(shift.Opened,shift.MoveDay):shift.Opened;
            return shift.Home!=0&&since>0&&day>=since&&day-since<7?1:0;
        }
        internal static float RenewalProgress(in Tile t){
            if(t.condition.daysLeft<=0)return 1;
            int days=t.condition.work==2?5:Viability.RepairDays(t.condition.damage);
            return Clamp01((days-t.condition.daysLeft)/(float)Max(1,days-1));
        }
        void ChangingFront(int lot,in Tile t,in Operations shift,bool shop,float minute){
            int status=shop?ShopChange(shift,sim.State.Day):0;
            bool work=t.condition.daysLeft>0;
            bool branded=shop&&shift.Home!=0&&status>=0;
            if(!work&&status==0&&!branded||(detail.origin-eye).sqrMagnitude>56*56||!Adaptable(t))return;
            if(branded&&!work){
                // A small double-sided projecting sign stays with the lease.
                // Branches use the same enamel, emblem and stripe pattern.
                uint brand=Hash((uint)shift.Brand);
                var color=C((brand%5) switch{0=>0x1c615c,1=>0x9e4534,2=>0x404965,3=>0x7d5742,_=>0x47583c});
                var iron=C(0x363636);var lettering=C(0xf2deaf,(byte)(lampsOn&&t.power?48:0));
                detail.Box(-1.21f,2.84f,-.42f,.049f,.048f,.84f,iron);
                detail.Box(-1.21f,2.52f,-.55f,.094f,.55f,.61f,color);
                detail.Box(-1.21f,2.32f,-.55f,.104f,.022f,.54f,lettering);
                for(int bar=-1;bar<=1;bar++){
                    float height=.084f+.052f*((brand>>(6+2*bar))&3);
                    detail.Box(-1.21f,2.394f+height*.5f,-.55f+bar*.113f,.106f,height,.071f,lettering);
                }
            }
            if(!work&&status==0)return;
            var trim=C(work?0xd18d33:status<0?0x933b38:(shift.Brand&1)==0?0x257f76:0x365283);
            var paper=C(0xf5eedb);
            if(status!=0)ShopChanges++;
            // Stand the letting board independently of the shop glazing.
            detail.Box(-1.44f,.54f,-.45f,.08f,1.02f,.08f,C(0x554c41));
            detail.Box(-1.44f,1.03f,-.45f,.862f,.573f,.08f,paper);
            detail.Box(-1.44f,1.162f,-.502f,.806f,.234f,.033f,trim);
            for(int i=0;i<3;i++)detail.Box(-1.44f,.988f-i*.068f,-.5f,.63f-.08f*i,.028f,.025f,trim);
            if(!work&&status>0){
                for(int i=-4;i<=4;i++){
                    float x=i*.33f,y=2.64f+.014f*i*i;
                    detail.Beam(new Vector3(x-.167f,y,0),new Vector3(x+.167f,y+.028f*i,0),.025f,trim);
                    detail.Quad(new Vector3(x-.13f,y,-.06f),new Vector3(x+.13f,y,-.06f),
                        new Vector3(x+.05f,y-.23f,-.11f),new Vector3(x-.05f,y-.23f,-.11f),i%2==0?trim:paper);
                }
            }
            if(!work)return;
            float completion=RenewalProgress(t);
            // Site protection comes down as work moves from boarding to
            // finishing. Remove the last pile of lumber before handover.
            int boards=CeilToInt((1-completion)*4);
            for(int i=0;i<boards;i++)detail.Box(1.51f,.19f+.135f*i,-.38f,.95f,.12f,.45f,C(i%2==1?0x987358:0xc59970));
            if(completion<.38f){
                for(int i=0;i<5;i++)
                    detail.Box(1.58f,1.16f+i*.24f,-.22f,.96f,.224f,.065f,C(i%2==0?0x997554:0xb58b61));
            }else{
                for(int i=0;i<(completion>.8f?1:2);i++){
                    float x=1.37f+i*.33f;
                    detail.Cylinder(new Vector3(x,.137f+.135f*boards,-.35f),.13f,.24f,paper,10);
                    detail.Cylinder(new Vector3(x,.337f+.135f*boards,-.35f),.139f,.045f,trim,10);
                }
            }
            if(minute<480||minute>=1020||Rain>.65f||!SpaceForPerson||RepairVisits>=6)return;
            var q=Quaternion.Euler(0,detail.yaw,0);
            var spot=detail.origin+q*new Vector3(1.04f,0,-.8f);
            if(!sim.Geometry.Dry(spot)||!sim.Geometry.Check(detail.origin,spot))return;
            float reach=1.24f+.185f*Sin(minute*185+lot);
            int prior=Street.Count,id=-43000000-lot;
            var hand=new StreetActor{Id=id,Key=id,Kind=StreetKind.Walker,Home=-1,Slot=-1,Tile=lot,
                VisitLot=lot,Position=spot,Forward=q*Vector3.forward,Network=-1,Line=-1,Style=lot%6,
                Activity=StreetActivity.Refit,PickupProgress=reach,GardenStop=true};
            Submit(hand,0,false,true);
            if(prior==Street.Count)return;
            RepairVisits++;ExtraPeople++;
            detail.Beam(new Vector3(1.23f,reach-.09f,-.48f),new Vector3(1.23f,reach+.28f,-.18f),.034f,C(0x494949));
            detail.Box(1.23f,reach+.28f,-.18f,.33f,.087f,.088f,paper);
        }
        struct LoadingPlace {
            internal int lot,road;
            internal Vector3 pos,heading,door,rear;
            internal bool bay;
        }
        bool MovingPlace(in MovingDay move,bool delivery,out LoadingPlace place){
            place=default;
            int lot=delivery?move.to:move.from;
            if(lot<0){
                var address=delivery?move.destination:move.origin;
                if(!AtlasStop(address,out var p,out var f,out var entry,out int cell))return false;
                var side=MappedStreets.Right(f)*MappedStreets.For(RealRegion.Current).side;
                place=new LoadingPlace{lot=cell,road=cell,pos=p,heading=f,door=entry,rear=p-f*3.06f+side*1.14f};
                return true;
            }
            if(lot==Draft||lot>=sim.Tiles.Length)return false;
            ref var home=ref sim.Tiles[lot];
            if(home.level==0||home.build!=0||home.kind!=Kind.Homes)return false;
            int road=Access!=null?Access(lot):sim.Frontage(lot);
            if(road<0)return false;
            var door=sim.Geometry.Doorstep(lot,road);
            int start=delivery?move.Arrival:move.Start;
            if(LoadingAt(lot,road,door,start,MovingDay.Duration,out place))return true;
            // A junction, protected lane or bend may have no safe stopping
            // point. Try a connected pavement on the same block instead.
            for(int dir=0;dir<4;dir++){
                if(!Curves.Connected(sim.Tiles,road,dir))continue;
                int next=Junction.Neighbour(road,dir);
                if((uint)next>=sim.Tiles.Length||sim.Tiles[next].kind!=Kind.Road)continue;
                if(!LoadingAt(lot,next,door,start,MovingDay.Duration,out var other))continue;
                if((other.rear-door).sqrMagnitude>32*32)continue;
                place=other;return true;
            }
            return false;
        }

        void ServiceStop(int lot,int road,Vector3 door,int start,float minute,int duration,int sign,int key){
            if(Parking==null||road<0||minute<start||minute>=start+duration)return;
            if(LoadingAt(lot,road,door,start,duration,out var place))
                ParkService(place,minute-start,duration,sign,key,default);
        }
        bool LoadingAt(int lot,int road,Vector3 door,int start,int duration,out LoadingPlace place){
            place=default;
            if(sim.Tiles[road].design==Catalog.Pedestrian)road=sim.LoadingPoint(road,out _);
            if(road<0||CurbWindow.Blocks(sim.Tiles,road,start,start+duration))return false;
            Vector3 inward=door-Curves.Center(sim.Tiles,road);inward.y=0;
            if(inward.sqrMagnitude<1||inward.sqrMagnitude>50*50)return false;
            // Use the street tangent for diagonal setbacks. The nearest
            // point on a walking route can be inside the road's outer edge.
            int orientation=Streets.CurbDirection(sim.Tiles,road);
            if(orientation>=0&&sim.Tiles[road].lanes==0){
                var normal=(orientation&1)==0?Vector3.right:Vector3.forward;
                inward=normal*Sign(Vector3.Dot(normal,inward));
                // Some driveways use a routing anchor in the carriageway
                // (Port Azure 25137 is only 2.69 m from the centreline).
                // Keep the lateral address, but carry boxes to the footway.
                float depth=Vector3.Dot(door-Curves.Center(sim.Tiles,road),inward);
                if(depth<6.72f){
                    var pavement=door+inward*(6.72f-depth);
                    if(!sim.Geometry.Dry(pavement))return false;
                    door=pavement;
                }
            }
            bool bay=Parking.LoadingSpace(road,start,door,out var pos,out var heading,duration);
            if(!bay){
                // Never set a furniture truck down in a junction, train
                // reservation, marked bus corridor or protected cycle lane.
                if(!Parking.CanStopAlongside(road)||
                   BusLanes!=null&&(BusLanes[road*4]||BusLanes[road*4+1]||BusLanes[road*4+2]||BusLanes[road*4+3])||sim.Tiles[road].design==Catalog.Pedestrian)return false;
                heading=Vector3.Cross(inward.normalized,Vector3.up);
                pos=Curves.Center(sim.Tiles,road)+inward.normalized*2.2f-heading*1.5f+Vector3.up*Streets.Surface;
            }
            Vector3 rear=pos-heading*3.06f+inward.normalized*1.14f;
            place=new LoadingPlace{lot=lot,road=road,pos=pos,heading=heading,door=door,rear=rear,bay=bay};
            return true;
        }
        void ParkService(in LoadingPlace place,float dt,int duration,int sign,int key,in MovingDay move){
            var van=new StreetActor{Id=key,Key=key,Kind=StreetKind.Driver,Model=6,Tile=place.lot,Home=-1,Slot=-1,Network=-1,
                Activity=sign==2?StreetActivity.Refit:StreetActivity.Removal,Returning=sign<0,
                FreightFrom=move.from,FreightTo=move.to,FreightArrival=move.Arrival,Load=move.members,
                DoorFraction=SmoothStep(0,1,Min(dt,duration-dt)/.15f)};
            van.Position=place.pos;van.Forward=place.heading;
            RegisterStop(van,place.door,place.rear,dt,place.bay,sign);
        }

        internal static float CarryProgress(float elapsed,float length,out bool outward){
            float travel=Max(1,length)/1.14f;
            float leg=travel+2.4f;
            float tick=Repeat(elapsed*60,2*leg);
            outward=tick<leg;
            float phase=Clamp01((Repeat(tick,leg)-1.2f)/travel);
            return outward?phase:1-phase;
        }

        readonly ParkingPath handPath=new ParkingPath();
        void Unload(CurbStop stop){
            var van=stop.van;
            float dt=stop.elapsed;
            if(occupancy>=DrawCapacity-4)return;
            int prior=Street.Count;
            // Curb stops have their own oriented footprint. The normal
            // 5.35 m admission radius also rejects the adjacent parked car.
            Submit(van,0,false,false);
            if(Street.Count==prior)return;
            if(stop.sign==1||stop.sign==-1)MovingVans++;
            if(van.Activity==StreetActivity.FoodTruck){
                MarketHatch(van,stop.door,dt);return;
            }
            if((stop.sign is 1 or -1)&&dt>=0&&(stop.door-eye).sqrMagnitude<45*45){
                var side=van.Forward;
                var staging=stop.door+side*1.02f;
                if(sim.Geometry.Dry(staging)&&sim.Geometry.Check(stop.door,staging)){
                    detail.origin=staging;
                    detail.yaw=Atan2(side.x,side.z)*Rad2Deg;
                    int count=1+FloorToInt((stop.sign<0?1-dt/MovingDay.Duration:dt/MovingDay.Duration)*2.99f);
                    for(int i=0;i<count;i++){
                        float z=i==1?.52f:0,y=i==2?.58f:.2f;
                        detail.Box(0,y,z,.57f,.377f,.47f,C(i==1?0xb98351:0xc99963));
                        detail.Box(0,y,z,.075f,.38f,.48f,C(0xe8cb90));
                    }
                }
            }
            if(!SpaceForPerson||dt<0||!sim.Geometry.Dry(stop.rear))return;
            var door=stop.door;var rear=stop.rear;
            Vector3 line=door-rear;line.y=0;
            if(line.sqrMagnitude<1)return;
            var forward=line.normalized;
            float length=line.magnitude;
            ParkingPath carry=null;
            if(!sim.Geometry.Check(rear,door)){
                if(!sim.Geometry.Interchange(courierPoints,rear,door,true)||!sim.Geometry.DryWalk(courierPoints))return;
                carry=handPath;carry.Reset();
                foreach(var point in courierPoints)carry.Add(point);
                if(carry.Length<=0)return;
                length=carry.Length;
            }
            if(stop.sign==0&&OnDuty(van.Tile,out var receiver,out int slot)){
                var waiting=door+Vector3.Cross(Vector3.up,forward)*.92f;
                if(sim.Geometry.Dry(waiting)&&sim.Geometry.Check(door,waiting))
                    PlacePerson(PersonAt(receiver,slot,van.Tile,StreetActivity.Receiving,waiting,(rear-waiting).normalized));
            }
            if(!SpaceForPerson)return;
            float progress=CarryProgress(dt,length,out bool outward);
            bool loaded=stop.sign<0?!outward:outward;
            var pos=carry?.Point(progress*length)??Vector3.Lerp(rear,door,progress);
            forward=(outward?1:-1)*(carry?.Direction(progress*length,.4f)??forward);
            int key=van.Id-20000000;
            var courier=new StreetActor{Id=key,Key=key,Kind=StreetKind.Walker,Home=-1,Slot=-1,
                Tile=van.Tile,VisitLot=van.Tile,Position=pos,Forward=forward,Network=-1,Line=-1,
                Style=(int)(Hash((uint)van.Id)%6),Activity=stop.sign==0?StreetActivity.Receiving:van.Activity,
                Returning=stop.sign<0,PickupProgress=loaded?1:0,Speed=progress>0&&progress<1?1.14f:0};
            prior=Street.Count;
            Submit(courier,progress*length*6.4f,false,true);
            if(Street.Count==prior)return;
            ExtraPeople++;
            if(!loaded)return;
            detail.origin=pos+forward*.39f;detail.yaw=Atan2(forward.x,forward.z)*Rad2Deg;
            // Carry a chair or a small drawer unit on alternating round trips.
            if(stop.sign==0&&TradeParcel(van))return;
            if((stop.sign is -1 or 1)&&CarryFurnishing(van.Id,dt,length))return;
            detail.Box(0,1,0,.54f,.42f,.41f,C(stop.sign==2?0x82766a:0xc98b56));
            detail.Box(0,1,0,.078f,.44f,.43f,C(0xf6d6a2));
            if(stop.sign!=0)detail.Box(.138f,1.046f,.21f,.146f,.084f,.01f,C(0xf1eee0));
        }
    }
}
