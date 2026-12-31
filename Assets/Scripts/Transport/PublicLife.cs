using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    internal enum StreetActivity : byte {
        None, Escort, Pupil, Ordering, Eating, Paying, TakingOrder, Clearing, Takeaway, Serving, ClinicQueue, Shopping, Cafe, Park, School, Break, Balcony, Garden, Receiving, Sanitation,
        Construction, Sweeping, Visiting, Running, Conversation, WalkingDog, Phone, Reading, Checkout, Cashier, FamilyWalk, Play, Hopscotch, Supervising, Listening, Applauding, Evacuating, Sheltering, Swing, WatchingSwing, Friends, Couple, Photograph, Stretch, Coffee, Validate, LockingBike, Watch, Greeting, Stroll, BreakWalk, FoodQueue, Handshake, Embrace
    }

    public sealed partial class Transit
    {
        // One compact linked list per destination, rebuilt on roster changes.
        // Keep indices, not copies of the population or an extra set of trips.
        struct Appointment {
            internal int person,previous;
            internal ushort start,end;
            internal StreetActivity activity;
            internal byte seat;
            internal ushort collect;
        }
        readonly List<Appointment> visits=new();
        readonly Dictionary<int,int> firstVisit=new(),firstListener=new();
        readonly List<int> gardenCandidates=new();
        readonly HashSet<int> onScreen=new();
        internal System.Func<int,int> Access;
        internal int ExtraPeople {get;private set;}
        int extraLimit;
        bool SpaceForPerson=>ExtraPeople<extraLimit&&occupancy<DrawCapacity-4&&Street.Count<DrawCapacity-4;
        void Reserve(int lot,int person,int start,int end,StreetActivity activity){
            start=Max(0,start);end=Min(1440,end);
            if(lot<0||end<=start)return;
            var index=activity==StreetActivity.Listening?firstListener:firstVisit;
            index.TryGetValue(lot,out int last);
            visits.Add(new Appointment{person=person,start=(ushort)start,end=(ushort)end,activity=activity,previous=last});
            index[lot]=visits.Count;
        }
        // Seat bookings depend on the visit interval, independent of who is
        // visible. An early departure never moves the other diner across the table.
        readonly List<(int lot,int start,int index)> tables=new();
        internal static float PickupRank(float remaining,int duration){
            float ahead=Max(0,Ceil(remaining)-1);
            return Min(duration-1,ahead+1-SmoothStep(0,1,Clamp01((Ceil(remaining)-remaining)/.017f)));
        }
        void AssignTables(){
            tables.Sort((a,b)=>a.lot!=b.lot?a.lot.CompareTo(b.lot):a.start!=b.start?a.start.CompareTo(b.start):a.index.CompareTo(b.index));
            int prior=-1,left=0,right=0,nextPickup=0;
            foreach(var request in tables){
                if(request.lot!=prior){prior=request.lot;left=right=nextPickup=0;}
                var visit=visits[request.index];
                if(left<=visit.start){left=visit.end;visit.seat=1;}
                else if(right<=visit.start){right=visit.end;visit.seat=2;}
                else{
                    // Two seats are occupied. Reserve a minute at the takeaway
                    // counter only if it fits entirely within the booked visit.
                    int finish=Max(nextPickup+1,visit.start+1);
                    if(finish<=visit.end){visit.collect=(ushort)finish;nextPickup=finish;}
                }
                visits[request.index]=visit;
            }
        }
        readonly List<int> duties=new();
        int preparedVisits=-1;
        // Called with exclusive access to the finished roster. Parking,
        // garden routing and event admission still finalize on the main thread.
        internal void PrepareVisits(List<Citizen> calls){
            CollectVisits();
            sim.Dispatched(calls,emergencyVisits);
            preparedVisits=sim.Revision+1;
        }
        void CollectVisits(){
            emergencyVisits.Clear();
            duties.Clear();
            visits.Clear();firstVisit.Clear();firstListener.Clear();gardenCandidates.Clear();tables.Clear();
            var plots=ParcelBook.For(sim.Tiles);
            int population=sim.Stats.Population;
            for(int i=0;i<population;i++){
                if(!sim.TryScheduled(i,out var c,out _))continue;
                if(c.Visit.Emergency&&c.Visit.Unit>0)emergencyVisits.Add(i);
                if(c.Duty.Valid)duties.Add(i);
                if(c.ShowBonus>0&&c.ParkPartner==0)Reserve(c.ShowLot,i,c.ShowStart,c.ListenEnd,StreetActivity.Listening);
                var shop=c.Shopping;var park=c.LeisureTrip;
                if(shop.Valid){
                    Reserve(shop.Lot,i,shop.Start,shop.End,StreetActivity.Shopping);
                    ref var store=ref sim.Tiles[shop.Lot];
                    if(CityPlaces.DiningLot(shop.Lot,store)||store.parcel.Active&&plots.sites.ContainsKey(shop.Lot))
                        tables.Add((shop.Lot,shop.Start,visits.Count-1));
                }
                if(park.Valid&&sim.Tiles[park.Lot].garden==0)Reserve(park.Lot,i,park.Start,park.End,StreetActivity.Park);
                int lot=c.Daytime;
                if((c.Park>=0&&lot==c.Park&&sim.Tiles[lot].garden!=0)||
                   (park.Valid&&sim.Tiles[park.Lot].garden!=0))gardenCandidates.Add(i);
                if(lot<0||lot==c.Home)continue;
                if(c.ClinicAddress>0){
                    var visit=c.Visit;
                    if(!visit.Inpatient&&visit.Arrival>=0&&visit.Arrival<1440)
                        Reserve(lot,i,visit.Arrival,Min(visit.Arrival+8,visit.Start),StreetActivity.ClinicQueue);
                    continue;
                }
                if(c.Absent)continue;
                if(c.Travel==TravelMode.Bicycle&&!c.Scooter&&(lot==c.Work||lot==c.School))
                    Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.LockingBike);
                if(lot==c.Work){

                    if(c.Employer==Kind.Clinic||c.Employer==Kind.Police||c.Employer==Kind.Fire)continue;
                    Reserve(lot,i,c.ShiftStart,c.ShiftStart+480,StreetActivity.Break);
                }else if(lot==c.School)Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.School);
                else if(lot==c.Park&&sim.Tiles[lot].garden==0)Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.Park);
            }
            // Prepend short handoffs so long school attendance lists cannot bury them.
            // Reserve the transport panel's featured trip last (head of the list).
            // This keeps its handoff visible even when several families arrive together.
            int featured=sim.Stats.SchoolEscorts>0?sim.Stats.sampleEscort:-1;
            for(int j=duties.Count-1;j>=-1;j--){
                int i=j<0?featured:duties[j];
                if(i<0||j>=0&&i==featured)continue;
                if(sim.TryScheduled(i,out var person,out _)){
                    var duty=person.Duty;
                    if(person.Pickup.Valid)Reserve(person.Pickup.Lot,i,person.Pickup.Start,person.Pickup.End,StreetActivity.Escort);
                    Reserve(duty.Lot,i,duty.Start,duty.End,person.SiteDuty?StreetActivity.Construction:StreetActivity.Escort);
                }
            }
            AssignTables();
        }
        void IndexVisits(){
            if(preparedVisits!=sim.Revision)CollectVisits();
            preparedVisits=-1;
            ScheduleGardens();
            foreach(var entry in sim.guests){
                var game=entry.Value.match;
                // Keep the rest of the spectator's stay inside the venue.
                Reserve(game.lot,entry.Key,game.arrive,Min((int)game.leave,game.arrive+6),StreetActivity.Visiting);
            }
        }
        bool Available(ref Citizen c,int lot){
            if(c.Id<=0||onScreen.Contains(c.Id)||c.match.Active(hour*60)||c.RecoveryDay||
                c.Destination(hour)!=lot||StreetTrip(ref c,hour,out _,out _,out _,out _))return false;
            return true;
        }
        StreetActor PersonAt(Citizen c,int slot,int lot,StreetActivity role,Vector3 p,Vector3 forward){
            return new StreetActor{Kind=StreetKind.Walker,Id=c.Id,Key=c.Id,Home=c.Home,Slot=slot,
                Style=StreetActor.Look(c),Tile=lot,VisitLot=lot,Position=p,Forward=forward,Network=-1,Line=-1,
                GardenStop=true,Activity=role};
        }
        bool PlacePerson(StreetActor a,float gait=0){
            if(!SpaceForPerson||a.Id<=0||onScreen.Contains(a.Id))return false;
            int before=Street.Count;
            Submit(a,gait,false,true);
            if(Street.Count==before)return false;
            onScreen.Add(a.Id);ExtraPeople++;return true;
        }
        bool OnDuty(int lot,out Citizen worker,out int slot){
            float minute=hour*60;
            firstVisit.TryGetValue(lot,out int cursor);
            for(int tries=0;cursor>0&&tries<64;tries++){
                var v=visits[cursor-1];cursor=v.previous;
                if(v.activity!=StreetActivity.Break||minute<v.start||minute>=v.end)continue;
                if(sim.TryScheduled(v.person,out worker,out slot)&&worker.Work==lot&&worker.Working((int)minute)
                    &&worker.Age>=18&&Available(ref worker,lot))return true;
            }
            worker=default;slot=-1;return false;
        }
        void ServiceCrews(){
            for(int i=0,n=Street.Count;i<n&&SpaceForPerson;i++){
                var truck=Street.Items[i];
                if(!truck.Collecting||truck.PickupProgress<=0||truck.Returning||truck.Speed>.2f||(eye-truck.Position).sqrMagnitude>52*52)continue;
                if(!OnDuty(truck.CollectionDepot,out var c,out int slot))continue;
                var f=truck.Forward;
                var right=new Vector3(f.z,0,-f.x);
                var bin=BinBase(truck.PickupProgress);
                var foot=truck.Position+f*bin.z+right*(bin.x+.61f);
                if(!sim.Geometry.Dry(foot))continue;
                var worker=PersonAt(c,slot,truck.FreightTo,StreetActivity.Sanitation,foot,-right);
                worker.PickupProgress=BinRise(truck.PickupProgress);
                PlacePerson(worker);
            }
        }

        // The general park queue is capped. Give the short performance slot its
        // own index so an all-day reservation cannot hide a listener.
        void DrawAudience(Vector3 target){
            int minute=FloorToInt(hour*60);
            if(minute<480||minute>=1140)return;
            foreach(var pair in firstListener){
                int lot=pair.Key;
                var center=Pos(lot%N,lot/N);
                if(lot==Draft||(target-center).sqrMagnitude>115*115||
                   !GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*32)))continue;
                ref var t=ref sim.Tiles[lot];
                if(!Citizen.HasPerformer(t))continue;
                var rotation=Quaternion.Euler(0,HarborView.SiteFacing(sim.Tiles,lot,t),0);
                var performer=center+rotation*new Vector3(2,.12f,-7.9f);
                int listeners=0,cursor=pair.Value;
                while(cursor!=0&&listeners<6&&SpaceForPerson){
                    var v=visits[cursor-1];cursor=v.previous;
                    if(minute<v.start||minute>=v.end||!sim.TryScheduled(v.person,out var c,out int slot)||
                       !c.Listening(minute)||c.ShowLot!=lot||!Available(ref c,lot))continue;
                    float arc=(listeners%2==0?-1:1)*(.32f+.46f*(listeners/2));
                    var spot=performer+rotation*new Vector3(2.15f*Sin(arc),0,-1.85f*Cos(arc));
                    if(!sim.Geometry.Dry(spot))continue;
                    bool applause=minute==c.ListenEnd-1;
                    var viewer=PersonAt(c,slot,lot,applause?StreetActivity.Applauding:StreetActivity.Listening,
                        spot,(performer-spot).normalized);
                    viewer.Position.y+=.045f*Abs(Sin((float)(CitySecond%3600)*(applause?7:3)+c.Id%9));
                    if(PlacePerson(viewer))listeners++;
                }
            }
        }

        readonly SocialTie[] localTies=new SocialTie[4];
        // Use the relationship index already built by the social simulation.
        // Camera visibility never creates a bond or moves another resident.
        bool ParkCompany(Citizen c,int slot,int lot,Vector3 first,Vector3 second){
            int count=sim.Relations(c.Id,localTies);
            for(int i=0;i<count;i++){
                var tie=localTies[i];
                if(!tie.Partner&&!tie.Married&&tie.Score<30)continue;
                if(!sim.ScheduledById(tie.Other,out var friend,out int member)||friend.Age<18||
                   friend.ParkPartner!=0||!Available(ref friend,lot)||friend.Listening((int)(hour*60)))continue;
                var role=tie.Partner||tie.Married?StreetActivity.Couple:StreetActivity.Friends;
                var direction=(second-first).normalized;
                var one=PersonAt(c,slot,lot,role,first,direction);
                var two=PersonAt(friend,member,lot,role,second,-direction);
                one.Partner=friend.Id;two.Partner=c.Id;
                float stroll=0;
                var visit=c.LeisureTrip;var other=friend.LeisureTrip;
                float after=(hour*60-Max(visit.Start,other.Start))*60;
                // Anchor the greeting to the later arrival, never to visibility.
                // Keep the underlying foot positions apart for path reservations.
                if(visit.Valid&&other.Valid&&visit.Lot==lot&&other.Lot==lot&&after>=0&&after<3.2f&&
                   !Blocked(first,false,true,false)&&!Blocked(second,false,true,false)){
                    one.Activity=two.Activity=role==StreetActivity.Couple?StreetActivity.Embrace:StreetActivity.Handshake;
                    float u=SmoothStep(0,1,Clamp01(Min(after,3.2f-after)/.68f));
                    one.PickupProgress=two.PickupProgress=u;
                    one.Position+=direction*(.161f*u);
                    two.Position-=direction*(.161f*u);
                    if(Blocked(one.Position,false,true,false)||Blocked(two.Position,false,true,false))continue;
                }else Promenade(ref one,ref two,out stroll);
                if(!PlacePerson(one,stroll))return false;
                int index=Street.Count-1;
                if(!PlacePerson(two,stroll)){Street.Items[index].Partner=0;Street.Items[index].Activity=StreetActivity.Park;}
                return true;
            }
            return false;
        }

        void DrawVisits(Vector3 target){
            if(hour<5||hour>23.75f||!SpaceForPerson||firstVisit.Count==0)return;
            float minute=hour*60;
            var geometry=sim.Geometry;
            var plots=ParcelBook.For(sim.Tiles);
            int cx=RoundToInt(target.x/Size),cz=RoundToInt(target.z/Size);
            int range=frameCost>.032f?6:10;
            // Expanding rings keep the nearest blocks first when the budget fills.
            for(int r=0;r<=range&&SpaceForPerson;r++)
            for(int k=0;k<(r==0?1:8*r);k++){
                int dx=k<2*r?k-r:k<4*r?r:k<6*r?5*r-k:-r;
                int dz=k<2*r?-r:k<4*r?k-3*r:k<6*r?r:7*r-k;
                int x=cx+dx,z=cz+dz;
                if((uint)x>=N||(uint)z>=N)continue;
                int lot=Index(x,z);
                if(lot==Draft||!firstVisit.TryGetValue(lot,out int cursor))continue;
                ref var t=ref sim.Tiles[lot];
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(Pos(x,z),Vector3.one*72)))continue;
                int shown=0,inspected=0,servers=0,station=0,handoffs=0,breakPartner=-1,breakPose=-1;
                bool ready=false,curbUsed=false,bikeHere=false;
                Vector3 entry=default,along=default,outward=default;
                float pavementInset=0;
                BlockEnvelope shell=null;
                while(cursor!=0&&shown<8&&SpaceForPerson&&inspected++<96){
                    var v=visits[cursor-1];cursor=v.previous;
                    if(minute<v.start||minute>=v.end)continue;
                    var role=v.activity;
                    if(role==StreetActivity.LockingBike&&(bikeHere||(eye-Pos(x,z)).sqrMagnitude>80*80))continue;
                    if(t.build>0||role==StreetActivity.Construction){
                        if(role==StreetActivity.Construction&&Rain<.75f&&sim.TryScheduled(v.person,out var worker,out int member)&&
                           worker.Working((int)minute)&&Available(ref worker,lot)){
                            int gate=Access!=null?Access(lot):sim.Frontage(lot);
                            if(gate>=0)WorkCrew(lot,worker,member,geometry.Doorstep(lot,gate));
                        }
                        continue;
                    }
                    if(role==StreetActivity.Break){
                        float elapsed=minute-v.start;
                        bool lunch=elapsed>=192&&elapsed<275;
                        if(Repeat(elapsed+v.person*7,120)>(lunch?47:12)||Rain>.48f)continue;
                    }
                    if(role==StreetActivity.School&&minute>v.start+10&&minute<v.end-10&&
                        (minute<720||minute>=770))continue;
                    if(!sim.TravelPlan(v.person,out var c,out int slot))continue;
                    if(role==StreetActivity.Visiting){
                        if(!c.match.Active(minute)||c.match.lot!=lot||onScreen.Contains(c.Id))continue;
                    }else if(!Available(ref c,lot))continue;
                    var outing=c.CurrentOuting(hour);
                    if(role==StreetActivity.Shopping&&(!outing.Shopping||outing.Lot!=lot))continue;
                    if(role==StreetActivity.Break&&!c.Working((int)minute))continue;
                    if(!ready){
                        int street=Access!=null?Access(lot):sim.Frontage(lot);
                        if(street<0)break;
                        entry=geometry.Doorstep(lot,street);
                        if((eye-entry).sqrMagnitude>175*175||!GeometryUtility.TestPlanesAABB(planes,new Bounds(entry,Vector3.one*23)))break;
                        outward=Curves.Center(sim.Tiles,street)-entry;outward.y=0;
                        if(outward.sqrMagnitude<.16f)break;
                        if(t.kind==Kind.School&&outward.sqrMagnitude<6.65f*6.65f)break;
                        // Keep stationary groups on the pavement when the
                        // service doorway is placed inside a reserved bay.
                        if(!sim.Tiles[street].mapped&&sim.Tiles[street].loadingMate!=0)
                            pavementInset=Max(0,7.4f-outward.magnitude);
                        outward.Normalize();
                        along=new Vector3(-outward.z,0,outward.x);
                        if(t.parcel.Active&&plots.sites.TryGetValue(lot,out var p))shell=p.Envelope(t);
                        ready=true;
                    }
                    if(role==StreetActivity.LockingBike){
                        if(!bikeHere&&CycleStop(c,slot,lot,entry,along,outward,minute)){
                            bikeHere=true;
                            if(onScreen.Contains(c.Id))shown++;
                        }
                        continue;
                    }
                    if(role==StreetActivity.Park&&c.ParkPartner!=0&&outing.Valid&&outing.Lot==lot){
                        if(c.ParkPartner<0||shown>6||ExtraPeople+2>extraLimit||station>=6)continue;
                        if(!sim.ScheduledById(c.ParkPartner,out var kid,out int childSlot)||kid.ParkPartner!=-c.Id||
                           !Available(ref kid,lot))continue;
                        var basePoint=entry+along*(station%4==0?1:-1)*(1.48f+station/4*1.55f);
                        var near=basePoint+outward*.17f;
                        var far=near+outward*1.36f;
                        bool smallPark=t.kind==Kind.Park&&!t.mapped&&!Architecture.CustomModel(t)&&
                            !t.parcel.Active&&t.walkEdges==0&&t.design<=1;
                        if(smallPark){
                            // Use the four paved approaches, outside the central fountain or playset.
                            var hub=Footprint.At(lot,t).Center+Vector3.up*.115f;
                            // Doorstep can be off-centre on an angled or curved road.
                            // The model's cross paths run exactly along the two lot axes.
                            var radial=entry-hub;
                            if(radial.sqrMagnitude<.25f)radial=outward;
                            var pathAxis=Abs(radial.x)>Abs(radial.z)?Vector3.right*Sign(radial.x):Vector3.forward*Sign(radial.z);
                            Vector3 axis=station==0?pathAxis:new Vector3(pathAxis.z,0,-pathAxis.x)*(station==2?1:-1);
                            near=hub+axis*4.85f;far=hub+axis*6.26f;
                        }
                        bool hop=station==0&&Rain<.25f&&smallPark&&t.design==1&&
                            Lot.Hash(StyleSeed(x,z),630)%4==3;
                        if(hop){
                            var q=Quaternion.Euler(0,HarborView.SiteFacing(sim.Tiles,lot,t),0);
                            var center=Footprint.At(lot,t).Center;
                            float beat=Repeat((float)(CitySecond%3600)*1.8f,10);
                            float step=PingPong(beat,5),jump=Repeat(step,1);
                            near=center+q*new Vector3(0,.1f+.68f*jump*(1-jump),-6.65f+.51f*step);
                            far=center+q*new Vector3(-.94f,.1f,-5.48f);
                        }
                        if(!geometry.Dry(far)||!geometry.Dry(near)||
                           !smallPark&&(!geometry.Check(entry,near)||!geometry.Check(near,far)))continue;
                        var facingChild=near-far;facingChild.y=0;facingChild.Normalize();
                        var adult=PersonAt(c,slot,lot,StreetActivity.Supervising,far,facingChild);
                        var child=PersonAt(kid,childSlot,lot,hop?StreetActivity.Hopscotch:StreetActivity.Play,near,-facingChild);
                        adult.Partner=kid.Id;child.Partner=c.Id;
                        if(!hop)adult.PickupProgress=child.PickupProgress=Vector3.Distance(near,far);
                        if(PlacePerson(adult)){shown++;station+=2;if(PlacePerson(child))shown++;}
                        continue;
                    }
                    if(role==StreetActivity.Escort){
                        if(!sim.TryResident(c.Home,c.Companion-1,out var pupil)||pupil.School!=lot)continue;
                        if(handoffs>=4||shown>6||ExtraPeople+2>extraLimit||!Available(ref pupil,lot))continue;
                        while(handoffs<4){
                            float sideSign=handoffs%2==0?1:-1;
                            var spot=entry+along*sideSign*(1.5f+handoffs/2*2.1f)+outward*.46f;
                            var guardian=PersonAt(c,slot,lot,role,spot,-along*sideSign);
                            guardian.Partner=pupil.Id;
                            guardian.PickupProgress=Max(0,(minute-v.start)*60);
                            var childSpot=spot-along*(sideSign*.9f);
                            handoffs++;
                            if(geometry.Dry(childSpot)&&geometry.Check(entry,childSpot)&&
                               !Blocked(childSpot,false,true,false)&&
                               geometry.Dry(spot)&&geometry.Check(entry,spot)&&PlacePerson(guardian)){
                                shown++;
                                var student=PersonAt(pupil,c.Companion-1,lot,StreetActivity.School,childSpot,along*sideSign);
                                student.Partner=c.Id;student.PickupProgress=guardian.PickupProgress;
                                if(PlacePerson(student))shown++;
                                if(c.CarEscort&&!curbUsed&&Street.Count<DrawCapacity-4){
                                    int curb=Access!=null?Access(lot):sim.Frontage(lot);
                                    if(curb>=0&&Parking.LoadingSpace(curb,v.start,entry,out var car,out var direction)&&
                                       !Blocked(car,true,true,false)){
                                        int key=-73000000-lot;
                                        float curbSide=Sign(Vector3.Dot(entry-car,new Vector3(direction.z,0,-direction.x)));
                                        float dwell=Min(minute-v.start,v.end-minute);
                                        float open=SmoothStep(0,1,Min(dwell,.19f-dwell)/.036f);
                                        Submit(new StreetActor{Kind=StreetKind.Parked,Key=key,Id=key,Owner=c.Id,
                                            RearDoor=true,DoorFraction=curbSide*open,Tile=curb,Home=-1,Slot=-1,
                                            VisitLot=lot,Model=StreetVehicles.PrivateModel(c.Id,c.IncomeTier),Position=car,Forward=direction,Network=-1,Line=-1},0,false,true);
                                        curbUsed=true;
                                    }
                                }
                                break;
                            }
                        }
                        continue;
                    }
                    if(role==StreetActivity.School&&c.Companion<0&&(minute<v.start+3||c.RidingToSchool&&minute>=v.end-3))continue;
                    if(role==StreetActivity.Shopping&&v.collect>0&&minute<v.collect&&
                       (shell?.hasCafe==true||CityPlaces.DiningLot(lot,t))&&
                       Rain<.51f&&Shutter(t,sim.Report(lot),hour)<.15f){
                        // At each service boundary everyone takes one step.
                        // No index depends on culling or the camera position.
                        float untilPickup=v.collect-minute;
                        if(untilPickup>4)continue;
                        float rank=PickupRank(untilPickup,v.collect-v.start);
                        var head=entry-along*1.35f+outward*(.56f-pavementInset);
                        var place=head-along*rank*.99f;
                        if(geometry.Dry(place)&&geometry.Check(entry,head)&&geometry.Check(head,place)){
                            var patron=PersonAt(c,slot,lot,untilPickup<.33f?StreetActivity.Takeaway:StreetActivity.FoodQueue,
                                place,Vector3.Lerp(-outward,along,Clamp01(rank)).normalized);
                            if(rank>0&&Repeat(untilPickup,1)>.983f){
                                patron.GardenStop=false;patron.Speed=1;
                            }
                            if(PlacePerson(patron,(4-rank)*6.4f))shown++;
                        }
                        continue;
                    }
                    if(role==StreetActivity.Shopping&&v.seat!=0&&Rain<.34f&&
                       (shell?.hasCafe==true||CityPlaces.DiningLot(lot,t))&&Shutter(t,sim.Report(lot),hour)<.15f){
                        bool terrace=shell?.hasCafe==true;
                        var rot=Quaternion.Euler(0,t.parcel.yaw,0);
                        float sign=v.seat==1?-1:1;
                        var table=terrace?t.parcel.Center+rot*new Vector3(shell.cafe.x,.072f,shell.cafe.y):entry+along*sign*1.3f;
                        var center=terrace?table+rot*Vector3.right*(.89f*sign):table+outward*1.12f;
                        var aisle=terrace?table+rot*Vector3.forward*.96f:table+outward*.19f;
                        float elapsed=minute-v.start,remaining=v.end-minute;
                        var order=elapsed<3?StreetActivity.Ordering:remaining<3?StreetActivity.Paying:
                            elapsed<6?StreetActivity.Cafe:terrace?StreetActivity.Eating:StreetActivity.Takeaway;
                        if(!terrace&&elapsed>=7&&remaining>=3)continue;
                        if(!terrace&&(!geometry.Dry(center)||!geometry.Check(entry,center)))continue;
                        var guest=PersonAt(c,slot,lot,order,center,terrace?rot*Vector3.left*sign:-outward);
                        guest.GardenSeat=terrace;
                        bool service=elapsed<3||elapsed>=5&&elapsed<7||remaining<3;
                        if(service&&servers==0&&shown<7&&ExtraPeople+2<=extraLimit&&geometry.Dry(aisle)&&geometry.Check(entry,aisle)&&
                           OnDuty(lot,out var staff,out int workerSlot)){
                            var task=elapsed<3?StreetActivity.TakingOrder:remaining<3?StreetActivity.Clearing:StreetActivity.Serving;
                            float serviceTime=elapsed<3?elapsed:remaining<3?3-remaining:elapsed-5;
                            float span=task==StreetActivity.Serving?2:3;
                            float dist=Vector3.Distance(aisle,entry);
                            float travel=Min(.48f,dist/72f);
                            float step=travel<.01f?1:Clamp01(Min(serviceTime,span-serviceTime)/travel);
                            var point=Vector3.Lerp(entry,aisle,step);
                            var look=step>=1?center-point:serviceTime<span*.5f?aisle-entry:entry-aisle;
                            look.y=0;
                            var server=PersonAt(staff,workerSlot,lot,task,point,look.normalized);
                            server.Partner=c.Id;server.GardenStop=step>=1;server.Speed=step>=1?0:dist/(travel*60);
                            if(PlacePerson(server,dist*step*6.4f)){guest.Partner=staff.Id;servers++;shown++;}
                        }
                        if(PlacePerson(guest)){shown++;continue;}
                    }
                    // A short collection at the shop door at the end of a real visit.
                    // Leave the central entrance and the dining stations free.
                    if(role==StreetActivity.Shopping&&v.seat==0&&(v.collect==0||!(shell?.hasCafe==true||CityPlaces.DiningLot(lot,t)))&&v.end-minute<3&&Rain<.35f&&
                       servers==0&&shown<7&&station==0&&ExtraPeople+2<=extraLimit&&
                       (eye-entry).sqrMagnitude<55*55&&shell?.hasCafe!=true&&!CityPlaces.DiningLot(lot,t)&&
                       Shutter(t,sim.Report(lot),hour)<.15f&&OnDuty(lot,out var clerk,out int clerkSlot)){
                        var till=entry+along*1.16f+outward*.33f;
                        var pickup=till+outward*.98f;
                        if(geometry.Dry(pickup)&&geometry.Dry(till)&&geometry.Check(entry,till)&&geometry.Check(till,pickup)&&
                           !Blocked(pickup,false,true,false)&&GeometryUtility.TestPlanesAABB(planes,new Bounds(pickup,Vector3.one*4))){
                            var seller=PersonAt(clerk,clerkSlot,lot,StreetActivity.Cashier,till,outward);
                            seller.Partner=c.Id;
                            seller.PickupProgress=InverseLerp(3,0,v.end-minute);
                            var customer=PersonAt(c,slot,lot,StreetActivity.Checkout,pickup,-outward);
                            customer.PickupProgress=seller.PickupProgress;
                            if(PlacePerson(seller)){
                                int idx=Street.Count-1;
                                servers++;shown++;station=2;
                                customer.Partner=clerk.Id;
                                if(PlacePerson(customer)){
                                    shown++;continue;
                                }
                                Street.Items[idx].Partner=0;
                            }
                        }
                    }
                    if(role==StreetActivity.Break&&t.kind==Kind.Waste){
                        if(shown>0||Rain>.3f)continue;
                        role=StreetActivity.Sweeping;
                    }
                    if(station>=8)break;
                    bool moving=role==StreetActivity.Park&&c.Age>=14&&c.Age<65;
                    float phase=Repeat((minute-v.start)*60+slot,8);
                    float progress=PingPong(phase,4);
                    float side=(station%4<2?1:-1);
                    float offset=side*(1.18f+(station/4*2+station%2)*1.07f);
                    // Stagger pairs along the frontage without changing places every frame.
                    float stagger=(Geo.Hash((uint)c.Id)%97)/97f;
                    var pos=entry+along*(offset+.21f*(stagger-.5f))+outward*(.22f+.69f*stagger);
                    if(role==StreetActivity.Break)pos-=outward*pavementInset;
                    var facing=station%2==0?along*side:-along*side;
                    facing=(facing+outward*(.48f-stagger)).normalized;
                    if(role==StreetActivity.Park&&station%2==0&&c.Age>=18&&c.ParkPartner==0&&
                       shown<=6&&ExtraPeople+2<=extraLimit&&Rain<.3f&&(pos-eye).sqrMagnitude<62*62){
                        var otherSpot=pos+along*(side*1.14f);
                        if(geometry.Dry(pos)&&geometry.Dry(otherSpot)&&geometry.Check(entry,pos)&&geometry.Check(pos,otherSpot)){
                            int before=Street.Count;
                            if(ParkCompany(c,slot,lot,pos,otherSpot)){
                                shown+=Street.Count-before;station+=2;continue;
                            }
                        }
                    }
                    if(role==StreetActivity.Park&&moving&&Rain<.2f&&(pos-eye).sqrMagnitude<48*48){
                        float seconds=(minute-v.start)*60;
                        if(c.Id%7==0&&Repeat(seconds,88)<16&&propBudget>0){
                            moving=false;role=StreetActivity.Photograph;facing=-outward;
                        }else if(seconds<35||v.end-minute<.5f){
                            moving=false;role=StreetActivity.Stretch;
                        }
                    }
                    if(role==StreetActivity.ClinicQueue){
                        if(Rain>.35f||station>=4)break;
                        pos=entry+along*(1.02f+station*.96f)+outward*.5f;
                        facing=-along;
                    }
                    float gait=0,speed=0;
                    bool loop=moving&&t.design==1&&!t.mapped&&!t.parcel.Active&&t.walkEdges==0&&
                        !Architecture.CustomModel(t)&&Lot.Hash(StyleSeed(x,z),630)%4==1;
                    if(loop){
                        // PocketGarden builds the promenade between radii 4.54 and 6.1 m.
                        // Arc length drives footfall so stride remains stable through turns.
                        float radius=station%2==0?4.98f:5.63f;
                        speed=2.18f+stagger*.62f;
                        float travel=(minute-v.start)*60*speed;
                        float angle=travel/radius+stagger*PI*2;
                        float sine=Sin(angle),cosine=Cos(angle);
                        pos=Footprint.At(lot,t).Center+new Vector3(radius*sine,.084f,radius*cosine);
                        facing=new Vector3(cosine,0,-sine);
                        gait=travel*6.4f;role=StreetActivity.Running;
                    }else if(moving){
                        var end=pos+along*side*4.8f;
                        if(geometry.Check(pos,end)){
                            pos=Vector3.Lerp(pos,end,progress*.25f);
                            facing=along*(phase<4?side:-side);gait=progress*7.68f;speed=1.2f;
                            role=StreetActivity.Running;
                        }else moving=false;
                    }
                    station++;
                    if(!geometry.Dry(pos)||(!loop&&!geometry.Check(entry,pos)))continue;
                    var visitor=PersonAt(c,slot,lot,role,pos,facing);
                    visitor.GardenStop=!moving;
                    visitor.Speed=speed;
                    // Pair opposite stations only after both workers pass the visibility
                    // and clearance checks. A skipped appointment cannot become a partner.
                    bool chatting=role==StreetActivity.Break&&station%2==0&&breakPartner>=0&&
                        (Street.Items[breakPartner].Position-pos).sqrMagnitude<3.5f;
                    if(chatting){
                        visitor.Activity=StreetActivity.Conversation;
                        visitor.Partner=Street.Items[breakPartner].Id;
                        visitor.Forward=(Street.Items[breakPartner].Position-pos).normalized;
                    }
                    int batch=TransitModels.Riders+visitor.Style;
                    int firstSlot=counts[batch];
                    if(PlacePerson(visitor,gait)){
                        shown++;
                        if(chatting){
                            ref var colleague=ref Street.Items[breakPartner];
                            colleague.Partner=c.Id;
                            colleague.Activity=StreetActivity.Conversation;
                            // The first worker has already been batched. Turn the actual
                            // instance and update its pose before the crowd is drawn.
                            if(breakPose>=0){
                                colleague.Forward=-visitor.Forward;
                                int slotId=TransitModels.Riders+colleague.Style;
                                ref var body=ref instances[slotId][breakPose];
                                float scale=body.m11;
                                body.m00=body.m22=scale*colleague.Forward.z;
                                body.m02=scale*colleague.Forward.x;body.m20=-body.m02;
                                var pose=new Vector4(0,0,0,-3);
                                Conversation(colleague.Id,c.Id,CitySecond,ref pose);
                                extraMotion[slotId-TransitModels.Riders][breakPose]=StreetModels.Dress(pose,colleague.Id);
                            }
                        }
                        breakPartner=role==StreetActivity.Break&&station%2==1&&
                            Street.Items[Street.Count-1].Activity==StreetActivity.Break?Street.Count-1:-1;
                        breakPose=breakPartner>=0&&firstSlot<counts[batch]&&(eye-pos).sqrMagnitude<42*42?firstSlot:-1;
                    }else breakPartner=-1;
                }
            }
        }
    }
}
