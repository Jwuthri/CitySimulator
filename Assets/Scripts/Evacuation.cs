using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    [Serializable] public struct Evacuation
    {
        public int home,household,host,lead,members,day,minute,beds,slot,until;
        public bool shelter;
    }
    public sealed partial class CityState
    {
        public Evacuation[] evacuees;
        public int displacedPeople,sheltered;
    }
    public partial struct Citizen
    {
        // Home remains the legal lease, family and employment lookup key.
        internal int lodging,evacuatingUntil,rescueUntil;
        public int Overnight=>lodging==0?Home:lodging-1;
    }
    public sealed partial class CitySim
    {
        void ReserveBeds(int lot,int delta){
            var t=Tiles[lot];
            if(t.kind!=Kind.Homes)return;
            t.condition.guestBeds=Max(0,t.condition.guestBeds+delta);
            Tiles[lot]=map[lot]=t;stableParcels=false;
            if(lodgingPrepared){
                LodgingAvailable(lot,1,out int beds);
                // A release can make an earlier address eligible again.
                if(beds>freeBeds[lot]&&hostOrigin>=0)Array.Clear(firstDistance,0,firstDistance.Length);
                vacancyBands[Min(vacancyBands.Length-1,freeBeds[lot])]--;
                vacancyBands[Min(vacancyBands.Length-1,beds)]++;
                freeBeds[lot]=beds;
            }
        }
        bool LodgingAvailable(int id,int members,out int beds){
            beds=0;
            if((uint)id>=Tiles.Length)return false;
            var t=Tiles[id];
            if(t.kind!=Kind.Homes||t.lotParent!=0||t.level<1||t.build>0||!t.connected||
               !t.water||!t.power||t.condition.damage>0||t.condition.daysLeft>0)return false;
            int width=HousingJob.UnitSize(id,t);
            var q=Property(id);
            // The published quote may already exclude this reservation on
            // reload. Recompute the number of units from the live capacity.
            int capacity=Catalog.Capacity(t),spare=capacity-t.people;
            if(spare<members||width<members||(capacity+width-1)/width<=q.Households+q.ExtraUnits)return false;
            beds=Min(width,spare);
            return true;
        }
        // Every family leaving one building has the same distance ranking.
        // During that evacuation reservations can only take beds away. Scan
        // the city once, then recheck each vacancy before promising it.
        readonly List<(int distance,int order,int id)> lodgingOptions=new();
        int FindLodging(int home,bool rechecking=false){
            lodgingOptions.Clear();
            int refuge=-1,distance=int.MaxValue;
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                ref var t=ref Tiles[id];
                if(id==home||t.build!=0||t.lotParent!=0||!t.connected||!t.power||!t.water||t.condition.damage>0)continue;
                int d=Abs(id%size-home%size)+Abs(id/size-home/size);
                if(t.group!=Tiles[home].group)d+=size*2;
                if(t.kind==Kind.School||t.kind==Kind.Park){
                    if(d<distance){refuge=id;distance=d;}
                // During a recheck a later household can release its host.
                // Keep those addresses in rank order too. PlaceFamily always
                // checks live availability immediately before reserving.
                }else if(t.kind==Kind.Homes&&(rechecking&&t.condition.guestBeds>0||LodgingAvailable(id,1,out _)))
                    lodgingOptions.Add((d,i,id));
            }
            lodgingOptions.Sort();
            return refuge>=0?refuge:Frontage(home);
        }
        void PlaceFamily(ref Evacuation stay,int refuge){
            foreach(var option in lodgingOptions){
                if(!LodgingAvailable(option.id,stay.members,out int beds))continue;
                stay.host=option.id;stay.beds=beds;stay.shelter=false;
                ReserveBeds(stay.host,beds);
                return;
            }
            stay.shelter=true;stay.host=refuge;stay.beds=0;
        }
        // All rechecks share a single inventory. During this pass only
        // reservations can change, so a currently full host can become free
        // only if it already had guests when we built the inventory.
        bool lodgingPrepared;
        int[] freeBeds,firstHost,nextHost;
        int hostOrigin;
        readonly int[] firstDistance=new int[16],vacancyBands=new int[16];
        readonly List<int> hosts=new(),refuges=new();
        void PrepareLodging(){
            freeBeds??=new int[Tiles.Length];
            hosts.Clear();refuges.Clear();
            Array.Clear(vacancyBands,0,vacancyBands.Length);
            hostOrigin=-1;
            firstHost??=new int[4*size];
            for(int j=0;j<BuildingCount;j++){
                int id=BuildingId(j);
                ref var t=ref Tiles[id];
                if(t.build!=0||t.lotParent!=0||!t.connected||!t.power||!t.water||t.condition.damage>0)continue;
                if(t.kind==Kind.School||t.kind==Kind.Park)refuges.Add(id);
                else if(t.kind==Kind.Homes){
                    LodgingAvailable(id,1,out int beds);
                    if(beds==0&&t.condition.guestBeds==0)continue;
                    hosts.Add(id);freeBeds[id]=beds;
                    vacancyBands[Min(vacancyBands.Length-1,beds)]++;
                }
            }
            if(nextHost==null||nextHost.Length<hosts.Count)nextHost=new int[hosts.Count];
            lodgingPrepared=true;
        }

        int LodgingDistance(int home,int id)=>Abs(id%size-home%size)+Abs(id/size-home/size)
            +(Tiles[id].group==Tiles[home].group?0:2*size);

        int NearestRefuge(int home){
            int best=-1,distance=int.MaxValue;
            foreach(int id in refuges){
                int d=LodgingDistance(home,id);
                if(d<distance){best=id;distance=d;}
            }
            return best;
        }

        int NearestHost(int home,int members){
            // In an older city there may be many addresses with guests,
            // but none can fit another whole family. Skip ranking them.
            int band=Min(vacancyBands.Length-1,members);
            while(band<vacancyBands.Length&&vacancyBands[band]==0)band++;
            if(band==vacancyBands.Length)return -1;
            if(hostOrigin!=home){
                // Distances are integers below 4 * map width. Build one
                // chain per distance in reverse to keep building-order ties.
                Array.Fill(firstHost,-1);
                Array.Clear(firstDistance,0,firstDistance.Length);
                for(int i=hosts.Count-1;i>=0;i--){
                    int d=LodgingDistance(home,hosts[i]);
                    nextHost[i]=firstHost[d];firstHost[d]=i;
                }
                hostOrigin=home;
            }
            // For each household size, closer distances stay exhausted
            // until another family gives up a reservation.
            int start=members<firstDistance.Length?firstDistance[members]:0;
            for(int d=start;d<firstHost.Length;d++){
                for(int j=firstHost[d];j>=0;j=nextHost[j]){
                    int id=hosts[j];
                    if(freeBeds[id]<members)continue;
                    if(members<firstDistance.Length)firstDistance[members]=d;
                    return id;
                }
            }
            if(members<firstDistance.Length)firstDistance[members]=firstHost.Length;
            return -1;
        }

        void Evacuate(int home,int minute){
            var q=Property(home);
            if(q.Households==0)return;
            var list=new List<Evacuation>(State.evacuees??Array.Empty<Evacuation>());
            // A fire supersedes a precautionary shelter order at this address.
            list.RemoveAll(s=>s.home==home&&s.until>0);
            int people=0,refuge=FindLodging(home);
            for(int k=0;k<q.Households;k++){
                var h=households[q.Start+k];
                var stay=new Evacuation{home=home,household=h.Id,slot=h.FirstSlot,day=State.Day,minute=minute,
                    lead=residents[sites[home].Start+h.FirstSlot].Id,members=h.Members,host=-1};
                PlaceFamily(ref stay,refuge);
                list.Add(stay);people+=h.Members;
            }
            State.evacuees=list.ToArray();
            if(State.civic.tracked>0&&State.civic.home==home)
                CivicLife.Add(ref State.civic.album,State.Day,State.civic.name+" evacuated","Temporary housing arranged for the household",home);
            CivicLife.Add(ref State.civic.paper,State.Day,"Families leave a burning building",
                $"{people} residents   ·   {q.Households} households need temporary housing",home);
        }

        // Evacuate whole households without terminating a lease or using
        // a private bed already reserved for a fire victim.
        void OpenClimateShelters(){
            ref var p=ref State.compact;
            int target=p.displaced;
            p.displaced=0;
            if(target==0||BuildingCount==0)return;
            var stays=new List<Evacuation>(State.evacuees??Array.Empty<Evacuation>());
            int start=(int)(State.Day*7919L%BuildingCount);
            for(int j=0;j<BuildingCount&&p.displaced<target;j++){
                int home=BuildingId((start+j)%BuildingCount);
                ref var t=ref Tiles[home];
                if(t.kind!=Kind.Homes||t.people==0||t.condition.damage>0||t.condition.guestBeds>0)continue;
                var q=Property(home);
                for(int k=0;k<q.Households&&p.displaced<target;k++){
                    var h=households[q.Start+k];
                    stays.Add(new Evacuation{day=State.Day,until=p.recovery,home=home,host=-1,shelter=true,
                        household=h.Id,slot=h.FirstSlot,members=h.Members});
                    p.displaced+=h.Members;
                }
            }
            State.evacuees=stays.ToArray();
            CivicLife.Add(ref State.civic.paper,State.Day,"Emergency shelter register",
                $"{p.displaced:N0} residents assigned to temporary shelters through day {p.recovery}.");
        }

        // Recheck the current roster after repairs, moves, edits and reloads.
        // Assign whole households, never duplicate residents or transfer deeds.
        void CheckLodging(bool morning,bool reference=false){
            if(State.evacuees==null||State.evacuees.Length==0)return;
            using var pass=LodgingPass(morning,reference);
            while(pass.MoveNext()){}
        }

        // Preserve reservation order across frames. A batch boundary is
        // always between households, never between releasing and booking beds.
        IEnumerator<int> LodgingPass(bool morning,bool reference=false){
            var prior=State.evacuees;
            var next=new List<Evacuation>(prior.Length);
            int checkedHomes=0;
            long budget=System.Diagnostics.Stopwatch.Frequency/333;
            long deadline=System.Diagnostics.Stopwatch.GetTimestamp()+budget;
            int people=0,sheltered=0,back=0,address=-1;
            int rankedHome=-1,refuge=-1;
            foreach(var previous in prior){
                if((++checkedHomes&63)==0&&System.Diagnostics.Stopwatch.GetTimestamp()>=deadline){
                    yield return checkedHomes-1;
                    deadline=System.Diagnostics.Stopwatch.GetTimestamp()+budget;
                }
                var s=previous;
                var q=Property(s.home);
                Household h=default;bool found=false;
                // Verify the previous household slot before scanning a block.
                if(!reference&&s.slot>=0&&s.slot<Tiles[s.home].people){
                    int lo=q.Start,hi=lo+q.Households;
                    while(lo<hi){
                        int mid=(lo+hi)/2;
                        h=households[mid];
                        if(h.FirstSlot<s.slot)lo=mid+1;
                        else if(h.FirstSlot>s.slot)hi=mid;
                        else{found=h.Id==s.household;break;}
                    }
                }
                for(int j=0;!found&&j<q.Households;j++){
                    h=households[q.Start+j];
                    if(h.Id==s.household){found=true;break;}
                }
                bool climate=s.until>0&&State.Day<=s.until;
                bool unsafeHome=found&&(climate||Tiles[s.home].condition.damage>0);
                if(!s.shelter)ReserveBeds(s.host,-s.beds);
                if(!unsafeHome){
                    if(found){
                        back+=h.Members;address=s.home;
                        for(int k=0;k<h.Members;k++)
                            if(State.civic.tracked==residents[sites[s.home].Start+h.FirstSlot+k].Id)
                                CivicLife.Add(ref State.civic.album,State.Day,State.civic.name+" returned home",s.until>0?"Shelter order lifted":"Fire repairs completed",s.home);
                    }
                    continue;
                }
                s.slot=h.FirstSlot;s.members=h.Members;
                s.lead=residents[sites[s.home].Start+s.slot].Id;
                if(climate){
                    if(!lodgingPrepared)PrepareLodging();
                    if(rankedHome!=s.home){refuge=NearestRefuge(s.home);rankedHome=s.home;}
                    s.host=refuge>=0?refuge:Frontage(s.home);
                }else if(!s.shelter&&LodgingAvailable(s.host,s.members,out int beds)){
                    s.beds=beds;ReserveBeds(s.host,beds);
                }else if(!s.shelter||morning||s.host<0||Tiles[s.host].kind==Kind.Empty||
                    Tiles[s.host].kind!=Kind.Road&&(!Tiles[s.host].power||!Tiles[s.host].water)){
                    if(reference){
                        if(rankedHome!=s.home)refuge=FindLodging(s.home,true);
                        PlaceFamily(ref s,refuge);
                    }else{
                        if(!lodgingPrepared)PrepareLodging();
                        int host=NearestHost(s.home,s.members);
                        if(host>=0){
                            s.host=host;s.beds=freeBeds[host];s.shelter=false;
                            ReserveBeds(host,s.beds);
                        }else{
                            if(rankedHome!=s.home)refuge=NearestRefuge(s.home);
                            s.host=refuge>=0?refuge:Frontage(s.home);s.beds=0;s.shelter=true;
                        }
                    }
                    if(reference||s.shelter)rankedHome=s.home;
                }
                if(s.host<0)s.host=s.home;
                if(s.shelter)sheltered+=s.members;
                for(int i=0;i<h.Members;i++){
                    int index=sites[s.home].Start+s.slot+i;
                    var c=residents[index];
                    c.lodging=s.host+1;
                    c.evacuatingUntil=State.Day==s.day?s.minute+12:0;
                    var rescue=State.civic.rescue;
                    if(rescue.Today(State.Day)&&State.civic.engine>=0&&rescue.resident==c.Id)
                        c.rescueUntil=rescue.arrival>0?rescue.arrival*60+FireRescue.ReachGround:Visit.Pending;
                    residents[index]=c;
                    if(c.Id==State.civic.tracked&&(previous.host!=s.host||State.Day==s.day&&morning))
                        CivicLife.Add(ref State.civic.album,State.Day,c.Name+" found temporary lodging",s.shelter?"Municipal shelter":"A vacant home",s.host);
                }
                next.Add(s);people+=s.members;
            }
            lodgingPrepared=false;
            if(back>0)CivicLife.Add(ref State.civic.paper,State.Day,"Families return after repairs",
                back+" residents cleared to return home",address);
            State.displacedPeople=people;State.sheltered=sheltered;State.evacuees=next.ToArray();
        }
    }
}

namespace Haven
{
    public sealed partial class Transit
    {
        // Evacuation has two visible legs. People already at school, on a
        // shift or on the road go straight to their placement when free.
        void DrawEvacuations(UnityEngine.Vector3 target){
            var stays=sim.State.evacuees;
            var compact=sim.State.compact;
            if(stays==null||sim.State.civic.fireDay!=sim.State.Day&&
                (!compact.Active||compact.eventDay-compact.term!=sim.State.Day||hour>=.27f))return;
            float now=hour*60;
            foreach(var s in stays){
                float elapsed=now-s.minute;
                if(s.day!=sim.State.Day||elapsed<0||elapsed>=16)continue;
                bool leaving=elapsed<7;
                if(!leaving&&elapsed<12)continue;
                int lot=leaving?s.home:s.host;
                if(lot==Draft||sim.Tiles[lot].kind==Kind.Road)continue;
                int street=sim.Frontage(lot);
                if(street<0||(Grid.Pos(lot%Grid.N,lot/Grid.N)-target).sqrMagnitude>130*130)continue;
                var door=sim.Geometry.Doorstep(lot,street);
                var outwards=Curves.Center(sim.Tiles,street)-door;
                outwards.y=0;
                if(outwards.sqrMagnitude<.04f)continue;
                outwards.Normalize();
                var along=new UnityEngine.Vector3(outwards.z,0,-outwards.x);
                for(int j=0;j<s.members&&SpaceForPerson;j++){
                    int slot=s.slot+j;
                    var rescue=sim.State.civic.rescue;
                    if(!sim.TryResident(s.home,slot,out var c)||onScreen.Contains(c.Id)||c.Destination(hour)!=s.host||
                        rescue.Today(sim.State.Day)&&rescue.resident==c.Id&&(rescue.arrival>0||sim.State.civic.engine>=0)||
                        c.RegionalJob!=0||StreetTrip(ref c,hour,out _,out _,out _,out _))continue;
                    float t=UnityEngine.Mathf.Clamp01(((leaving?elapsed:elapsed-12)-j*.22f)/2.4f);
                    float offset=(slot%2==0?-1:1)*(1.1f+.95f*((slot/2)%6));
                    var point=door+outwards*(.85f+slot/12*.86f)+along*(offset*(leaving?t:1-t));
                    if(!sim.Geometry.Dry(point)||!sim.Geometry.Check(door,point))continue;
                    var face=along*(offset>0?1:-1)*(leaving?1:-1);
                    var a=PersonAt(c,slot,lot,leaving?StreetActivity.Evacuating:StreetActivity.Sheltering,point,face);
                    a.GardenStop=t>=1;
                    PlacePerson(a,t*4);
                }
            }
        }
    }
}
