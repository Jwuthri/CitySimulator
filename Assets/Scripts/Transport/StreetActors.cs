using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    internal enum ResponseKind : byte { None, Police, Fire, Medical }
    internal enum StreetKind : byte { None, Walker, Driver, Bus, Passenger, Boat, Parked, Train }
    internal struct StreetActor
    {
        public StreetKind Kind;
        public StreetActivity Activity;
        public int Partner;
        internal Vector3 PassingShift;
        internal bool TableService;
        public string ActivityName=>Activity==StreetActivity.Construction&&!GardenStop?(Returning?"Returning from site":"Walking to site"):Activity switch {
            StreetActivity.Escort=>Kind==StreetKind.Driver?(Returning?(Partner>0?"Driving child home":"Returning from drop-off"):Partner>0?"Driving to school":"School pickup"):GardenStop?"School drop-off":Returning?"Returning from school":Bicycle?"Cycling to school together":"Walking child to school",
            StreetActivity.LockingBike=>"At the bike rack",StreetActivity.Validate=>"Validating transit pass",StreetActivity.Coffee=>"Coffee break",StreetActivity.Pupil=>Bicycle?"Cycling with family":"Walking with family",StreetActivity.Ordering=>"Ordering food",StreetActivity.Eating=>"Eating at a café",
            StreetActivity.Paying=>"Paying the bill",StreetActivity.TakingOrder=>"Taking an order",
            StreetActivity.Clearing=>"Settling the bill",StreetActivity.Takeaway=>"Collecting a meal",
            StreetActivity.Serving=>"Serving a meal",StreetActivity.ClinicQueue=>"Waiting for check-in",
            StreetActivity.FoodTruck=>"Food truck", StreetActivity.MovingVan=>"Moving van", StreetActivity.Removal=>Returning?"Moving out":"Moving in", StreetActivity.Refit=>"Renovation crew",
            StreetActivity.Handshake=>"Shaking hands",StreetActivity.Embrace=>"Sharing a hug",
            StreetActivity.FoodQueue=>"Waiting for takeaway",
            StreetActivity.Label=>"Reading a label",StreetActivity.Menu=>"Checking prices",StreetActivity.Inspecting=>"Choosing fresh produce",StreetActivity.Shopping=>"Browsing shops", StreetActivity.Cafe=>"At a café",
            StreetActivity.Evacuating=>"Evacuating",StreetActivity.Sheltering=>"Arriving at temporary housing",
            StreetActivity.Listening=>"Listening to performer", StreetActivity.Applauding=>"Applauding",
            StreetActivity.Park=>"Park visit", StreetActivity.School=>"School break",
            StreetActivity.Swing=>"On the swing",StreetActivity.WatchingSwing=>"Watching the swing",
            StreetActivity.Friends=>"Meeting a friend",StreetActivity.Couple=>"Out together",
            StreetActivity.Photograph=>"Taking a photo",StreetActivity.Stretch=>"Warming up",
            StreetActivity.Stroll=>"Walking near home",StreetActivity.BreakWalk=>"Walking on a work break",
            StreetActivity.FamilyWalk=>Stroller?(Style==6?"In a stroller":"Pushing a stroller"):"Family walk",StreetActivity.Hopscotch=>"Playing hopscotch",StreetActivity.Play=>"Playing catch",StreetActivity.Supervising=>"Watching a child",
            StreetActivity.Cashier=>"Handing over a purchase",StreetActivity.Checkout=>"Collecting a purchase",
            StreetActivity.Greeting=>"Greeting a friend",StreetActivity.Watch=>"Checking the time",
            StreetActivity.Phone=>"Checking phone",StreetActivity.Reading=>"Reading the paper",
            StreetActivity.Break=>"Work break",StreetActivity.Balcony=>"On the balcony",
            StreetActivity.Garden=>"In the courtyard",StreetActivity.Receiving=>"Unloading stock",
            StreetActivity.Sanitation=>"Collecting waste",StreetActivity.Construction=>"Site duty",
            StreetActivity.Sweeping=>"Street cleaning",StreetActivity.Visiting=>"Sightseeing",
            StreetActivity.Running=>"Park exercise",StreetActivity.Conversation=>"Chatting",
            StreetActivity.WalkingDog=>"Walking the dog",_=>"On foot"
        };
        public float StationDistance;
        internal Vector3 ShelterOffset;
        public bool Patrol,FireRun,RearOpen;
        public void FamilyOffset(WalkField field=null){
            // Both partners choose the same formation. Fall into single file
            // at a tight entrance, then shorten the offset if necessary.
            Vector3 right=new Vector3(Forward.z,0,-Forward.x);
            float step=Style==6?.409f:-.409f;
            if(field==null){Position+=(Stroller?Forward:right)*step;return;}
            for(int i=0;i<4;i++){
                var shift=(i==0&&!Stroller?right:Forward)*step;
                if(field.Check(Position,Position+shift)&&field.Check(Position,Position-shift)&&
                    field.Dry(Position+shift)&&field.Dry(Position-shift)){
                    Position+=shift;return;
                }
                if(i>0||Stroller)step*=.5f;
            }
        }
        public bool Plow,Stroller,Scooter,Bicycle,Taxi,Ambulance,Outing,Shopping,Returning,GardenSeat,GardenStop;
        public ResponseKind Response;
        public int Incident,ResponseBase,orderId,routeVersion,callDestination;
        public readonly bool Urgent=>Ambulance||!Patrol&&Response!=ResponseKind.None;
        public readonly bool Heavy=>Ambulance||Response==ResponseKind.Fire;
        public int TaxiNumber;
        public bool TaxiEmpty;
        public float TaxiPickup,TaxiDispatch;
        public int CollectionDepot,FreightFrom, FreightTo, FreightCases, FreightArrival;
        public bool Collecting;
        public bool Freight=>!Collecting&&FreightCases>0;
        public float ResumeMinute;
        public readonly bool AtEntrance=>ResumeMinute>0;
        public int Key, Id, Home, Slot, Style, Model, Line, Load, Tile;
        public int Network,VehicleIndex,SeatNumber;
        public RidePhase Phase;
        public ParkingPhase Parking;
        public float DoorFraction,Sill,Pitch,Roll,Heave,PickupProgress;
        public bool RearDoor,Boot;
        public byte Special;
        public readonly bool CargoCycle=>Bicycle&&!Scooter&&Style<6&&Activity==StreetActivity.None&&Geo.Hash((uint)Id+347)%8==0;
        public int Owner;
        public readonly int CarOwner=>Owner>0?Owner:Id;
        public int Bay,ParkingLot,VisitLot;
        public float Lean,Speed,RouteMeter,Grade,Steering;
        public TrafficHold Hold;
        internal sbyte Indicator;
        public bool Braking,Passing,ReturningToLane,Diverted;
        public readonly bool Through=>Kind==StreetKind.Driver && Id< -10000;
        public string TrafficStatus=>Hold switch {
            TrafficHold.Marshal=>"Waiting for traffic control",
            TrafficHold.Response=>"Yielding to emergency vehicle",
            TrafficHold.Signal=>Person?"Waiting for walk signal":"Traffic light",
            TrafficHold.Crossing=>Person?"Waiting for traffic":"Pedestrian crossing",
            TrafficHold.Queue=>"Traffic ahead",
            TrafficHold.Sign=>"Giving way",
            TrafficHold.Junction=>"Junction blocked",
            _=>ReturningToLane?"Merging back":Passing?"Overtaking":Diverted?"Taking a detour":"Road clear"
        };
        public Vector3 Position, Forward;
        public readonly bool Person=>Kind==StreetKind.Walker || Kind==StreetKind.Passenger;
        public bool Vehicle=>Kind==StreetKind.Driver||Kind==StreetKind.Parked;
        public bool Movable=>Kind==StreetKind.Driver||Kind==StreetKind.Walker||Kind==StreetKind.Passenger||Kind==StreetKind.Bus;
        public readonly float Height=>Person?(Style==6?1.35f:1.8f):Kind==StreetKind.Train?3.53f:Kind==StreetKind.Bus?3.1f:Kind==StreetKind.Boat?5f:Model>=6?2.32f:1.54f;
        public Vector3 Center=>Position+Vector3.up*(Height*.5f);
        public int Portrait{get{if(Special>0)return 8+ImportedFleet.Count+Special-1;int id=ImportedFleet.Select(this);return id>=0?8+id:Model;}}
        public string VehicleName=>Special==1?"Motor scooter":Special==2?"Commuter motorcycle":Special==3?(Plow?"Snowplough":"Street sweeper"):Response==ResponseKind.Fire?"Fire engine":Response==ResponseKind.Police?"Police cruiser":Ambulance?"Ambulance":Portrait>=8&&Portrait<8+ImportedFleet.Count?ImportedFleet.Names[Portrait-8].Replace('_',' '):StreetVehicles.Name(Model);
        public string Caption=>Patrol?"Police patrol":Activity!=StreetActivity.None?ActivityName:Collecting?"Waste collection":Response==ResponseKind.Fire?"Fire engine":Response==ResponseKind.Police?"Police cruiser":Freight?"Delivery truck":Scooter?"E-scooter rider":CargoCycle?"Cargo cyclist":Bicycle?"Cyclist":Taxi?"Taxi":Outing?(Shopping?"Shopper":"Park visitor"):Ambulance?"Ambulance":Kind==StreetKind.Walker?"Pedestrian":Kind==StreetKind.Passenger?"Transit rider":
            Kind==StreetKind.Bus?"Bus "+(Line+1):Kind==StreetKind.Boat?"Harbor tour":
            Kind==StreetKind.Parked?"Parked car":VehicleName;
        public static int Look(Citizen c)=>c.Age<18?6:c.Age>=65?7:(int)(Geo.Hash((uint)c.Id)%6);
        public bool Hit(Ray ray,float spread,out float distance)
        {
            var forward=Forward;
            var right=new Vector3(forward.z,0,-forward.x);
            Vector3 Local(Vector3 v)=>new Vector3(Vector3.Dot(v,right),v.y,Vector3.Dot(v,forward));
            Vector3 origin=Local(ray.origin-Center);
            var local=new Ray(origin,Local(ray.direction));
            float w=Person?.61f:Kind==StreetKind.Train?3:Kind==StreetKind.Bus?2.58f:Kind==StreetKind.Boat?4.8f:Model>=6?2.11f:1.93f;
            float l=Bicycle?1.77f:Person?.66f:Kind==StreetKind.Train?10.7f:Kind==StreetKind.Bus?10.4f:Kind==StreetKind.Boat?13:Model>=6?5.4f:Model==0?3.9f:4.57f;
            var box=new Bounds(Vector3.zero,new Vector3(w+spread,Height+spread,l+spread));
            return box.IntersectRay(local,out distance);
        }
    }

    // Same positions as the submitted meshes, retained for one input frame.
    // A press latches the identity even if the subject moves before release.
    internal sealed class StreetIndex
    {
        public StreetActor[] Items;
        internal StreetIndex(int size=2240){Items=new StreetActor[size];}
        public int Count;
        internal TrafficProximity Traffic;
        public void Add(StreetActor item){if(Count==Items.Length)System.Array.Resize(ref Items,Items.Length*2);Items[Count++]=item;}
        public bool Locate(ref StreetActor target){
            for(int i=0;i<Count;i++){
                ref StreetActor a=ref Items[i];
                if(a.Kind==target.Kind&&a.Key==target.Key&&a.Id==target.Id){target=a;return true;}
            }
            return false;
        }
        public bool Pick(Ray ray,out StreetActor target,out float distance)
        {
            target=default;distance=float.MaxValue;
            float score=float.MaxValue;
            for(int i=0;i<Count;i++){
                ref StreetActor a=ref Items[i];
                var local=ray;local.origin-=Vector3.up*CityGrade.Rise(a.Center);
                var to=a.Center-local.origin;
                float depth=Vector3.Dot(to,ray.direction);
                if(depth<0)continue;
                float tolerance=Min(a.Person?1.04f:1.35f,depth*.011f);
                if(a.Kind==StreetKind.Train)tolerance=0;
                if((to-ray.direction*depth).sqrMagnitude>(a.Person?4f:a.Vehicle?16f:100f))continue;
                bool precise=a.Hit(local,0,out float hit);
                if(!precise&&!a.Hit(local,tolerance,out hit))continue;
                float rank=hit+(precise?0:Min(3,depth*.045f));
                if(rank>=score)continue;
                score=rank;target=a;distance=hit;
            }
            return target.Kind!=StreetKind.None;
        }
    }

}
