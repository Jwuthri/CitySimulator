using System;

namespace Haven
{
    public sealed partial class CityState
    {
        // Sorted stable IDs. Replace the array on every write because a save
        // may still be serializing a shallow copy of the previous state.
        public int parisCareDay;
        public int[] parisCarePatients;
    }

    public sealed partial class CitySim
    {
        const int ParisCareRadius=32; // 512 m on the central grid.

        // A home is a local exposure proxy. Never infer a patient's identity
        // from a real call, or create a second visit in the clinic scheduler.
        int ParisPatient(int road,bool child,uint seed,int[] treated){
            int x=road%size,z=road/size,best=0,nearest=int.MaxValue;
            uint tie=0;
            var roster=ScheduledRoster;
            var rescue=State.civic.rescue;
            for(int r=1;r<=ParisCareRadius&&r*r<=nearest;r++){
                for(int dz=-r;dz<=r;dz++){
                    if((uint)(z+dz)>=size)continue;
                    int step=Math.Abs(dz)==r?1:2*r;
                    for(int dx=-r;dx<=r;dx+=step){
                        if((uint)(x+dx)>=size)continue;
                        int d=dx*dx+dz*dz;
                        if(d>nearest||d>ParisCareRadius*ParisCareRadius)continue;
                        int home=road+dx+dz*size;
                        ref readonly var tile=ref Tiles[home];
                        if(tile.kind!=Kind.Homes||tile.lotParent!=0||tile.people<=0)continue;
                        int first=sites[home].Start;
                        if(first<0||first>living-tile.people)continue;
                        for(int i=first;i<first+tile.people;i++){
                            ref readonly var c=ref roster[i];
                            if(c.Home!=home||c.Id<=0||c.Id>=GuestBase||(c.Age<18)!=child||
                               c.Health<=1||c.ClinicAddress!=0||c.RecoveryDay||c.RegionalJob!=0||
                               rescue.Today(State.Day)&&rescue.resident==c.Id||
                               Array.BinarySearch(treated,c.Id)>=0||ParisFatalPending(c.Id))continue;
                            uint rank=Geo.Hash(seed^(uint)c.Id);
                            if(d==nearest&&(rank>tie||rank==tie&&c.Id>=best))continue;
                            best=c.Id;tie=rank;nearest=d;
                        }
                    }
                }
            }
            return best;
        }

        // Game balance in health points, independent of the mortality draw.
        // Delay includes queueing, scene work and transport to the ED.
        static int ParisCareLoss(bool critical,bool aed,int delay,bool missed,uint seed){
            int injury=(critical?15:8)+(int)(Geo.Hash(seed^0x75ee1u)%5);
            int late=Math.Max(0,Math.Clamp(delay,0,180)-(critical?20:35));
            int waiting=Math.Min(24,late/(critical?3:6));
            int treatment=missed?-8:critical?8:5;
            return injury+waiting-treatment-(critical&&aed?4:0);
        }

        // Invoke once on admission or timeout after the main thread has
        // joined the population jobs. Never retain a slot across a move.
        internal int ParisTreat(int road,bool child,bool critical,bool aed,int delay,bool missed,uint seed,
            out int before,out int after){
            before=after=0;
            if(dayQueued||mobility==null||(uint)road>=Tiles.Length||Tiles[road].kind!=Kind.Road||
               !residents.IsCreated||!socialIndex.IsCreated)return 0;
            int[] treated=State.parisCareDay==State.Day&&State.parisCarePatients!=null?
                State.parisCarePatients:Array.Empty<int>();
            int id=ParisPatient(road,child,seed,treated);
            if(id==0||!socialIndex.TryGetValue(id,out int i)||(uint)i>=living)return 0;
            var c=residents[i];
            if(c.Id!=id)return 0;
            int insert=~Array.BinarySearch(treated,id);
            var next=new int[treated.Length+1];
            Array.Copy(treated,next,insert);
            Array.Copy(treated,insert,next,insert+1,treated.Length-insert);
            next[insert]=id;
            before=c.Health;
            after=Math.Max(1,before-ParisCareLoss(critical,aed,delay,missed,seed));
            c.Health=after;
            c.Happiness=c.MoodScore;
            residents[i]=c;
            State.parisCareDay=State.Day;
            State.parisCarePatients=next;
            return id;
        }

        internal void CheckParisCare(Action<bool,string> check){
            const uint seed=75132;
            int early=ParisCareLoss(true,false,30,false,seed);
            check(early<ParisCareLoss(true,false,75,false,seed)&&early<ParisCareLoss(true,false,30,true,seed),
                "earlier admission preserves health");
            check(ParisCareLoss(true,true,30,false,seed)<early&&
                ParisCareLoss(false,true,30,false,seed)==ParisCareLoss(false,false,30,false,seed),
                "AED benefit limited to critical cases");
            var prior=State.parisCarePatients;
            check(ParisTreat(-1,false,true,false,60,true,seed,out _,out _)==0&&prior==State.parisCarePatients,
                "no patient assigned off map");
            foreach(bool child in new[]{false,true}){
                int id=0;
                for(int i=0;i<living&&id==0;i++){
                    var c=residents[i];
                    if((c.Age<18)!=child)continue;
                    int road=Frontage(c.Home);
                    if(road<0)continue;
                    prior=State.parisCarePatients;
                    id=ParisTreat(road,child,true,true,45,false,seed,out int before,out int after);
                    if(id==0)continue;
                    check(TryCitizen(id,out var patient)&&patient.Id==id&&(patient.Age<18)==child&&
                          patient.ClinicAddress==0&&!patient.RecoveryDay&&after<before&&after>=1&&
                          new CitizenRecord(patient).Health==after&&patient.Happiness==patient.MoodScore,
                          "Paris patient age, health and save record");
                    check(prior!=State.parisCarePatients&&Array.BinarySearch(State.parisCarePatients,id)>=0&&
                          ParisPatient(road,child,seed,State.parisCarePatients)!=id,
                          "one health charge per resident per day");
                }
                check(id>0,child?"mapped child patient":"mapped adult patient");
            }
        }
    }
}
