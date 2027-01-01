using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    internal enum StreetActivity : byte {
        None, Escort, Pupil, Ordering, Eating, Paying, TakingOrder, Clearing, Takeaway, Serving, ClinicQueue, Shopping, Cafe, Park, School, Break, Balcony, Garden, Receiving, Sanitation,
        Construction, Sweeping, Visiting, Running, Conversation, WalkingDog, Phone, Reading, Checkout, Cashier, FamilyWalk, Play, Hopscotch, Supervising, Listening, Applauding, Evacuating, Sheltering, Swing, WatchingSwing, Friends, Couple, Photograph, Stretch, Coffee, Validate, LockingBike, Watch, Greeting, Stroll, BreakWalk, FoodQueue, Handshake, Embrace, Removal, Refit, MovingVan, FoodTruck, Inspecting, Label, Menu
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
        // Each contiguous roster range owns its lists. The high bits identify
        // the range, so linking two chains never requires copying appointments.
        const int VisitBits=26,VisitMask=(1<<VisitBits)-1;
        sealed class VisitBatch {
            internal readonly int offset;
            internal readonly List<Appointment> rows=new();
            internal readonly List<int> emergencies=new(),duties=new(),gardens=new();
            internal readonly List<(int lot,int start,int index)> tables=new();
            internal readonly Dictionary<int,int> listeners=new(),oldestListener=new();
            internal readonly List<int> destinations=new();
            internal int[] first,oldest;
            internal VisitBatch(int part){offset=part<<VisitBits;}
            internal void Reset(int lots){
                if(first==null||first.Length!=lots){first=new int[lots];oldest=new int[lots];}
                else System.Array.Clear(first,0,lots);
                rows.Clear();emergencies.Clear();duties.Clear();gardens.Clear();
                tables.Clear();listeners.Clear();oldestListener.Clear();destinations.Clear();
            }
            internal int Count=>destinations.Count;
            internal bool TryGetValue(int lot,out int index){
                index=first!=null&&(uint)lot<first.Length?first[lot]:0;
                return index!=0;
            }
            internal void Reserve(int lot,int person,int start,int end,StreetActivity activity){
                start=Max(0,start);end=Min(1440,end);
                if(lot<0||end<=start)return;
                if(rows.Count>=VisitMask)throw new System.InvalidOperationException("Street visit index overflow");
                int index=offset+rows.Count+1,last;
                if(activity==StreetActivity.Listening){
                    if(!listeners.TryGetValue(lot,out last))oldestListener[lot]=rows.Count;
                    listeners[lot]=index;
                }else{
                    last=first[lot];
                    if(last==0){destinations.Add(lot);oldest[lot]=rows.Count;}
                    first[lot]=index;
                }
                rows.Add(new Appointment{person=person,start=(ushort)start,end=(ushort)end,activity=activity,previous=last});
            }
            void Link(int slot,int previous){
                if(previous==0)return;
                var tail=rows[slot];tail.previous=previous;rows[slot]=tail;
            }
            internal void Append(VisitBatch next){
                foreach(int lot in next.destinations){
                    if(first[lot]==0)destinations.Add(lot);
                    else next.Link(next.oldest[lot],first[lot]);
                    first[lot]=next.first[lot];
                }
                foreach(var pair in next.listeners){
                    if(listeners.TryGetValue(pair.Key,out int prior))next.Link(next.oldestListener[pair.Key],prior);
                    listeners[pair.Key]=pair.Value;
                }
                duties.AddRange(next.duties);emergencies.AddRange(next.emergencies);
                gardens.AddRange(next.gardens);tables.AddRange(next.tables);
            }
        }
        sealed class VisitStore {
            internal readonly VisitBatch[] parts=new VisitBatch[8];
            internal VisitStore(){parts[0]=new VisitBatch(0);}
            internal Appointment this[int index] {
                get=>parts[index>>VisitBits].rows[index&VisitMask];
                set=>parts[index>>VisitBits].rows[index&VisitMask]=value;
            }
        }
        readonly VisitStore visits=new();
        VisitBatch firstVisit=>visits.parts[0];
        Dictionary<int,int> firstListener=>firstVisit.listeners;
        List<int> gardenCandidates=>firstVisit.gardens;
        readonly HashSet<int> onScreen=new();
        internal System.Func<int,int> Access;
        internal int ExtraPeople {get;private set;}
        int extraLimit;
        bool SpaceForPerson=>ExtraPeople<extraLimit&&occupancy<DrawCapacity-4&&Street.Count<DrawCapacity-4;
        // Seat bookings depend on the visit interval, independent of who is
        // visible. An early departure never moves the other diner across the table.
        internal static float PickupRank(float remaining,int duration){
            float ahead=Max(0,Ceil(remaining)-1);
            return Min(duration-1,ahead+1-SmoothStep(0,1,Clamp01((Ceil(remaining)-remaining)/.017f)));
        }
        static void AssignTables(VisitStore visits){
            var tables=visits.parts[0].tables;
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
        int preparedVisits=-1;
        // Called with exclusive access to the finished roster. Parking,
        // garden routing and event admission still finalize on the main thread.
        internal void PrepareVisits(List<Citizen> calls){
            CollectVisits();
            sim.Dispatched(calls,emergencyVisits);
            preparedVisits=sim.Revision+1;
        }
        void CollectVisits(){
            int count=Min(sim.ScheduledRoster.Length,sim.Stats.Population);
            int workers=Min(visits.parts.Length,Max(1,System.Environment.ProcessorCount-2),Max(1,count/150000));
            BuildVisits(visits,count,workers);
        }
        void BuildVisits(VisitStore store,int count,int workers){
            var plots=ParcelBook.For(sim.Tiles);
            var root=store.parts[0];
            if(workers==1)ScanVisits(root,plots,0,count);
            else{
                System.Threading.Tasks.Parallel.For(0,workers,k=>{
                    var part=store.parts[k]??=new VisitBatch(k);
                    ScanVisits(part,plots,(int)((long)count*k/workers),(int)((long)count*(k+1)/workers));
                });
                // Append in roster order, independent of worker completion.
                for(int k=1;k<workers;k++)root.Append(store.parts[k]);
            }
            var duties=root.duties;
            // Prepend short handoffs so long school attendance lists cannot bury them.
            // Reserve the transport panel's featured trip last (head of the list).
            // This keeps its handoff visible even when several families arrive together.
            int featured=sim.Stats.SchoolEscorts>0?sim.Stats.sampleEscort:-1;
            for(int j=duties.Count-1;j>=-1;j--){
                int i=j<0?featured:duties[j];
                if(i<0||j>=0&&i==featured)continue;
                if(sim.TryScheduled(i,out var person,out _)){
                    var duty=person.Duty;
                    if(person.Pickup.Valid)root.Reserve(person.Pickup.Lot,i,person.Pickup.Start,person.Pickup.End,StreetActivity.Escort);
                    root.Reserve(duty.Lot,i,duty.Start,duty.End,person.SiteDuty?StreetActivity.Construction:StreetActivity.Escort);
                }
            }
            AssignTables(store);
        }
        void ScanVisits(VisitBatch batch,ParcelBook plots,int begin,int end){
            batch.Reset(sim.Tiles.Length);
            var roster=sim.ScheduledRoster;
            for(int i=begin;i<end;i++){
                ref readonly var c=ref roster[i];
                if(c.Visit.Emergency&&c.Visit.Unit>0)batch.emergencies.Add(i);
                if(c.Duty.Valid)batch.duties.Add(i);
                if(c.ShowBonus>0&&c.ParkPartner==0)batch.Reserve(c.ShowLot,i,c.ShowStart,c.ListenEnd,StreetActivity.Listening);
                var shop=c.Shopping;var park=c.LeisureTrip;
                if(shop.Valid){
                    batch.Reserve(shop.Lot,i,shop.Start,shop.End,StreetActivity.Shopping);
                    ref var store=ref sim.Tiles[shop.Lot];
                    if(CityPlaces.DiningLot(shop.Lot,store)||store.parcel.Active&&plots.sites.ContainsKey(shop.Lot))
                        batch.tables.Add((shop.Lot,shop.Start,batch.offset+batch.rows.Count-1));
                }
                if(park.Valid&&sim.Tiles[park.Lot].garden==0)batch.Reserve(park.Lot,i,park.Start,park.End,StreetActivity.Park);
                int lot=c.Daytime;
                if((c.Park>=0&&lot==c.Park&&sim.Tiles[lot].garden!=0)||
                   (park.Valid&&sim.Tiles[park.Lot].garden!=0))batch.gardens.Add(i);
                if(lot<0||lot==c.Home)continue;
                if(c.ClinicAddress>0){
                    var visit=c.Visit;
                    if(!visit.Inpatient&&visit.Arrival>=0&&visit.Arrival<1440)
                        batch.Reserve(lot,i,visit.Arrival,Min(visit.Arrival+8,visit.Start),StreetActivity.ClinicQueue);
                    continue;
                }
                if(c.Absent)continue;
                if(c.Travel==TravelMode.Bicycle&&!c.Scooter&&(lot==c.Work||lot==c.School))
                    batch.Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.LockingBike);
                if(lot==c.Work){

                    if(c.Employer==Kind.Clinic||c.Employer==Kind.Police||c.Employer==Kind.Fire)continue;
                    batch.Reserve(lot,i,c.ShiftStart,c.ShiftStart+480,StreetActivity.Break);
                }else if(lot==c.School)batch.Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.School);
                else if(lot==c.Park&&sim.Tiles[lot].garden==0)batch.Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.Park);
            }
        }
        // Run outside timed frames. Compare the actual links and seat
        // assignments, including handoffs across roster partitions.
        internal void CheckVisitBatches(){
            int n=Min(sim.ScheduledRoster.Length,sim.Stats.Population);
            var serial=new VisitStore();var split=new VisitStore();
            BuildVisits(serial,n,1);BuildVisits(split,n,split.parts.Length);
            var a=serial.parts[0];var b=split.parts[0];
            bool Same(List<int> x,List<int> y)=>x.Count==y.Count&&System.Linq.Enumerable.SequenceEqual(x,y);
            if(!Same(a.duties,b.duties)||!Same(a.emergencies,b.emergencies)||!Same(a.gardens,b.gardens)||
                !Same(a.destinations,b.destinations)||a.listeners.Count!=b.listeners.Count)
                throw new System.InvalidOperationException("Visit roster differs");
            int checkedRows=0;
            void Compare(int left,int right){
                while(left!=0&&right!=0){
                    var x=serial[left-1];var y=split[right-1];
                    if(x.person!=y.person||x.start!=y.start||x.end!=y.end||x.activity!=y.activity||
                       x.seat!=y.seat||x.collect!=y.collect)throw new System.InvalidOperationException("Visit order differs");
                    left=x.previous;right=y.previous;checkedRows++;
                }
                if(left!=right)throw new System.InvalidOperationException("Visit chain length differs");
            }
            foreach(int lot in a.destinations)Compare(a.first[lot],b.first[lot]);
            foreach(var entry in a.listeners)Compare(entry.Value,b.listeners[entry.Key]);
            if(checkedRows!=a.rows.Count)throw new System.InvalidOperationException("Orphaned visit");
            Debug.Log($"Street visits matched serial order for {checkedRows} appointments across {n} residents");
        }
        void IndexVisits(){
            if(preparedVisits!=sim.Revision)CollectVisits();
            preparedVisits=-1;
            ScheduleGardens();
            foreach(var entry in sim.guests){
                var game=entry.Value.match;
                // Keep the rest of the spectator's stay inside the venue.
                firstVisit.Reserve(game.lot,entry.Key,game.arrive,Min((int)game.leave,game.arrive+6),StreetActivity.Visiting);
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
                bool narrow=false;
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
                        if(t.kind==Kind.Shops||Catalog.Mixed(t)){
                            if(!RetailEntry(lot,street,out entry,out outward,out narrow))break;
                        }else{
                            entry=geometry.Doorstep(lot,street);
                            outward=Curves.Center(sim.Tiles,street)-entry;outward.y=0;
                        }
                        if((eye-entry).sqrMagnitude>175*175||!GeometryUtility.TestPlanesAABB(planes,new Bounds(entry,Vector3.one*23)))break;
                        if(outward.sqrMagnitude<.16f)break;
                        if(t.kind==Kind.School&&outward.sqrMagnitude<6.65f*6.65f)break;
                        // Keep stationary groups on the pavement when the
                        // service doorway is placed inside a reserved bay.
                        if(narrow)pavementInset=.59f;
                        else if(!sim.Tiles[street].mapped&&sim.Tiles[street].loadingMate!=0)
                            pavementInset=Max(0,7.4f-Vector3.Distance(entry,Curves.Center(sim.Tiles,street)));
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
                        var face=narrow?along*sign:outward;
                        var center=terrace?table+rot*Vector3.right*(.89f*sign):table+face*1.12f;
                        // Leave room for the guest's chair and line the tray up with
                        // the place setting, including the opposite seat.
                        var plate=table+rot*new Vector3(sign*.28f,0,-sign*.14f);
                        var aisle=terrace?plate+rot*Vector3.forward*.68f:table+face*.19f;
                        float elapsed=minute-v.start,remaining=v.end-minute;
                        var order=elapsed<3?StreetActivity.Ordering:remaining<3?StreetActivity.Paying:
                            elapsed<6?StreetActivity.Cafe:terrace?StreetActivity.Eating:StreetActivity.Takeaway;
                        if(!terrace&&elapsed>=7&&remaining>=3)continue;
                        if(!terrace&&(!geometry.Dry(center)||!geometry.Check(entry,center)))continue;
                        var guest=PersonAt(c,slot,lot,order,center,terrace?rot*Vector3.left*sign:-face);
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
                            server.TableService=true;
                            server.Partner=c.Id;server.GardenStop=step>=1;server.Speed=step>=1?0:dist/Max(.01f,travel*60);
                            server.PickupProgress=Clamp01(serviceTime/span);
                            if(terrace&&task==StreetActivity.Serving&&step>=1)server.Forward=(plate-point).normalized;
                            if(staff.Id!=c.Id&&!Blocked(center,false,true,false)){
                                int guestIndex=Street.Count;
                                guest.Partner=staff.Id;
                                if(PlacePerson(guest)){
                                    shown++;
                                    if(PlacePerson(server,dist*step*6.4f)){servers++;shown++;Meals++;}
                                    else Street.Items[guestIndex].Partner=0;
                                    continue;
                                }
                                guest.Partner=0;
                            }
                        }
                        if(PlacePerson(guest)){shown++;continue;}
                    }
                    // A short collection at the shop door at the end of a real visit.
                    // Leave the central entrance and the dining stations free.
                    if(role==StreetActivity.Shopping&&v.end-minute<3&&Rain<.35f&&
                       servers==0&&shown<7&&station==0&&ExtraPeople+2<=extraLimit&&
                       (eye-entry).sqrMagnitude<55*55&&shell?.hasCafe!=true&&!CityPlaces.DiningLot(lot,t)&&
                       Shutter(t,sim.Report(lot),hour)<.15f&&OnDuty(lot,out var clerk,out int clerkSlot)){
                        var direction=narrow?along:outward;
                        var till=entry+along*1.16f+outward*(narrow?.1f:.33f);
                        var pickup=till+direction*.98f;
                        if(geometry.Dry(pickup)&&geometry.Dry(till)&&geometry.Check(entry,till)&&geometry.Check(till,pickup)&&
                           !Blocked(pickup,false,true,false)&&GeometryUtility.TestPlanesAABB(planes,new Bounds(pickup,Vector3.one*4))){
                            var seller=PersonAt(clerk,clerkSlot,lot,StreetActivity.Cashier,till,direction);
                            seller.Partner=c.Id;
                            seller.PickupProgress=InverseLerp(3,0,v.end-minute);
                            var customer=PersonAt(c,slot,lot,StreetActivity.Checkout,pickup,-direction);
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
                    if(role==StreetActivity.Shopping){
                        // Appointments without outdoor service continue indoors.
                        // A café seat assignment cannot block ordinary retail checkout.
                        if(station<4&&Shutter(t,sim.Report(lot),hour)<.15f&&
                           WindowVisit(c,slot,lot,entry,along,outward,(minute-v.start)*60,station,pavementInset)){
                            station++;shown++;
                        }
                        continue;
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
