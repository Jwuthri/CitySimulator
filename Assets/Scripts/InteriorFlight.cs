using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
#if UNITY_EDITOR
        public static void VerifyCrossbay()
        {
            VerifySixWings();
            var data=Crossbay();
            using var citySim=new CitySim(data.tiles,Grid.N,data.state);
            using var bus=new BusNetwork(citySim,null,false,data.lines);
            using var tube=new MetroNetwork(citySim,null,false,data.subway);
            using var regional=new RailNetwork(citySim,null,false,data.railLines);
            citySim.Refresh();
            using var tickets=new Passengers(citySim,bus,tube,regional);
            tickets.Plan(1);
            tickets.VerifyDelayedCoach();
            int roundTrips=0;
            for(int i=0;citySim.TryScheduled(i,out var c,out _);i++){
                if(c.LegCount!=3)continue;
                if(tickets.Find(c,false,out var t,2)&&tickets.Find(c,true,out var r,2)&&
                    t.network==Passengers.M&&r.network==0)roundTrips++;
            }
            var s=citySim.Stats;
            Debug.Log($"Crossbay {s.Population} residents, {s.MultiTransferRiders} commuters with two changes, {roundTrips} booked round trips, {s.Unserved} unserved, {s.Disconnected} disconnected.");
            if(roundTrips==0||!bus.Lines[0].Active||!tube.Lines[0].Active||!regional.Lines[RailNetwork.Modes].Active)
                throw new System.InvalidOperationException("Crossbay connection failed");
            if(!Footprint.ValidMap(data.tiles))throw new System.InvalidOperationException("Invalid Crossbay lots");
            int plans=0,units=0,links=0,crowds=0;
            for(int i=0;i<data.tiles.Length;i++){
                var t=data.tiles[i];
                if(t.kind<Kind.Homes||t.kind==Kind.Park||t.lotParent!=0)continue;
                var plan=FloorPlan.Create(default,i,t,0,0,t.kind==Kind.Homes,map:data.tiles);
                var failure=plan.Check();
                if(failure!=null)throw new System.InvalidOperationException($"Floor plan at {i} failed. {failure}");
                plans++;
                for(int n=0;n<plan.WingCount;n++){
                    var from=plan.ForWing(n);
                    units+=from.Floors*from.Rooms.Length;
                    if(i%11==0||plan.WingCount>1){
                        string err=CrowdLayout.Exercise(from,0)??CrowdLayout.Exercise(from,from.Floors-1);
                        if(err!=null)throw new System.InvalidOperationException($"Crowd check failed at {i}, wing {n}. {err}");
                        crowds+=2;
                    }
                    if(plan.WingCount==1)continue;
                    for(int k=0;k<plan.WingCount;k++){
                        var to=plan.ForWing(k);
                        foreach(bool lift in new[]{true,false}){
                            var path=WingJourney.Between(from,from.Floors-1,0,to,to.Floors-1,to.Rooms.Length-1,lift);
                            string err=path.Check()??WingJourney.Street(to,true,lift).Check()??WingJourney.Street(from,false,lift).Check();
                            if(err!=null)throw new System.InvalidOperationException($"Wing check failed on {i} from {n} to {k} with lift {lift}. {err}");
                            links+=3;
                        }
                    }
                }
            }
            Debug.Log($"Crossbay checks passed. {plans} plans, {units} room assignments, {links} wing routes, {crowds} crowd floor checks, stairs and elevators.");
        }

        static void VerifySixWings()
        {
            var layout=new WingPlan();
            for(int k=0;k<6;k++)layout[k]=new BuildingWing(k%3*5,k/3*8,5,7,2+k);
            int count=0,assignments=0;
            foreach(int width in new[]{1,6})
            foreach(int facing in new[]{0,90,180,270}){
                var box=new Footprint(55,59,width,width);
                var tile=box.SizeTile(new Tile{kind=Kind.Homes,design=4,level=3,wings=layout},box.Address);
                var home=FloorPlan.Create(default,box.Address,tile,facing,0,true);
                var work=FloorPlan.Create(default,box.Address,tile,facing,0,false);
                if(!layout.Valid()||home.WingCount!=6)throw new System.InvalidOperationException("Missing authored wing");
                for(int i=0;i<6;i++)for(int k=0;k<6;k++){
                    var a=home.ForWing(i);var b=work.ForWing(k);
                    foreach(bool lift in new[]{true,false}){
                        var outTrip=WingJourney.Between(a,a.Floors-1,0,b,0,b.Rooms.Length-1,lift);
                        var back=WingJourney.Between(b,0,b.Rooms.Length-1,a,a.Floors-1,0,lift);
                        string error=outTrip.Check()??back.Check();
                        if(error!=null||Vector3.Distance(outTrip.Sample(1).WorldPosition,back.Sample(0).WorldPosition)>.01f)
                            throw new System.InvalidOperationException($"Six-wing journey {width} {facing} {i}/{k}. {error}");
                        count+=2;
                    }
                }
                int homes=0,shops=0;
                for(int id=1;id<=128;id++){
                    var person=new Citizen{Id=id,Home=box.Address,Work=box.Address};
                    var a=home.Assigned(person,id);
                    var b=home.Assigned(new Citizen{Id=1000+id,Home=box.Address},id);
                    var job=work.Assigned(person);
                    if(a.WingIndex!=b.WingIndex||a.TargetFloor!=b.TargetFloor||a.TargetRoom!=b.TargetRoom||
                        a.TargetFloor==0||job.TargetFloor!=0)
                        throw new System.InvalidOperationException("Household or shop assignment moved");
                    homes|=1<<a.WingIndex;shops|=1<<job.WingIndex;assignments++;
                }
                if(homes!=63||shops!=63)throw new System.InvalidOperationException("An occupied wing was unreachable");
            }
            Debug.Log($"Six-wing checks passed. {count} trips, {assignments} household and shop pairs across four rotations on small and large sites.");
        }
#endif
        IEnumerator InteriorFlight(System.Func<string,IEnumerator> photo,bool mapped)
        {
            float prev=localTime,light=clock;
            int speed=rate;rate=0;localTime=21.5f;clock=13;
            string prefix=mapped?"Mapped":"";
            try{
                int checks=0,rooms=0,last=-1,score=-100;
                Citizen target=default;int slot=0;
                for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                    if(last==c.Home||!ValidBuilding(c.Home)||c.Destination(localTime)!=c.Home||
                        c.Trip(localTime,out _,out _,out _))continue;
                    last=c.Home;
                    var p=PlanAt(c,c.Home,true);
                    if(checks<40){
                        string err=p.Check();
                        if(err!=null)Debug.LogError("Floor check failed at "+c.Home+" "+err);
                        checks++;rooms+=p.Rooms.Length*p.Floors;
                    }
                    if(!p.Lift||p.TargetFloor<2)continue;
                    int value=(p.Schematic?0:25)+(p.TargetFloor<=12?10:0)+(p.Mapped?10:0)-
                        Mathf.RoundToInt(Mathf.Abs(p.Width-16)+Mathf.Abs(p.Depth-20));
                    if(value>score){target=c;slot=member;score=value;}
                    if(checks>=40&&score>=24)break;
                }
                if(target.Id<=0){Debug.LogError("Tower sample failed "+city);yield break;}
                ShowPerson(target.Home,slot);
                yield return null;
                yield return Press(W-130,132);
                if(tourPlan==null||!floorActive||tourOwner!=target.Id||!wingJourney.UseLift){
                    Debug.LogError("Floor plan entry failed "+city);yield break;
                }
                tourRunning=false;
                int level=wingJourney.EndFloor,room=wingJourney.EndRoom;
                foreach(var phase in new[]{IndoorPhase.Lobby,IndoorPhase.LiftRide,IndoorPhase.Room,IndoorPhase.Stairs}){
                    if(phase==IndoorPhase.Stairs){
                        yield return Press(W-270,FloorTop+462);tourRunning=false;
                        if(wingJourney.UseLift)Debug.LogError("Switching to stairs failed");
                    }
                    tourProgress=phase==IndoorPhase.Room?1:wingJourney.At(phase,.63f);
                    SampleTour(tourProgress);
                    if(tourProgress<0||tourPose.Phase!=phase||tourOwner!=target.Id||!floorActive)
                        Debug.LogError("Follow inside failed "+phase+" "+tourPose.Phase);
                    yield return null;
                    yield return photo(prefix+(phase==IndoorPhase.LiftRide?"Elevator":phase==IndoorPhase.Room?"FloorPlan":phase==IndoorPhase.Stairs?"Stairwell":"Lobby"));
                }
                if(!mapped){
                    float start=Time.realtimeSinceStartup;
                    for(int frame=0;frame<150;frame++){
                        tourProgress=frame/149f;
                        SampleTour(tourProgress);
                        yield return null;
                    }
                    Debug.Log($"QA indoor stair route {150/(Time.realtimeSinceStartup-start):F1} FPS over 150 frames");
                }
                yield return Press(W-327,FloorTop+323);
                if((queuedWing!=null?queuedFloor:wingJourney.EndFloor)!=level-1||(queuedWing!=null?queuedRoom:wingJourney.EndRoom)!=room)Debug.LogError("Floor selector failed");
                EndPreview();
                InspectLot(target.Home);
                yield return null;
                yield return Press(W-130,132);
                if(!floorActive||tourPlan==null||tourHasPerson)Debug.LogError("Lot cutaway failed "+city);
                else {
                    yield return Press(W-190,FloorTop+544);
                    if(!tourHasPerson||tourPlan==null||tourPlan.Lot!=target.Home)Debug.LogError("Occupant search failed "+city);
                }
                Debug.Log($"QA {city} floors checked {checks} buildings, {rooms} rooms, followed resident {target.Id} to floor {level+1} via elevator and stairs");
            }finally{
                StopTour();Close();roomRequested=false;
                localTime=prev;clock=light;rate=speed;
            }
        }
    }
}
