using System;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    [Serializable] public struct CityStory {
        public int day,location;
        [NonSerialized] public int reviewKey;
        public string title,body;
    }
    [Serializable] public struct CivicLife {
        public int party,pledge,target,terms,wins,lastVote,due,approval,unemployed,workforce;
        public int[] support,population,firePenalty,fireAddress;
        internal static int FireConcern(in Viability site)=>site.damage<=0?0:
            site.daysLeft>0?1:site.damage>=55?4:site.damage>=30?3:2;
        public CityStory[] paper,album;
        public int centerX,centerZ,births,estates,evictions,priorPrice;
        public int tracked,child,second,home,employer,inheritance,grade,spouse;
        public string occupation,name;
        public int fireDay,fireLot,fireStreet,engine,minutes,nextSpread;
        public FireFront[] fronts;
        public FireOrder order;
        public FireRescue rescue;
        // Older dispatches have no crew snapshot. Keep their original deadline.
        int AttackMinutes=>order.id!=fireDay||order.lines==0?20:
            (order.Crew==2?14:20)+(hydrant?0:6)+(order.Crew==1&&rescue.Today(fireDay)?1:0);
        internal int FireEnd=>Min(1439,600+(engine<0?90:minutes+AttackMinutes));
        internal const float DeploySeconds=8,PackSeconds=12;
        internal float CrewSeconds(float minute)=>(minute-order.arrival)*60;
        internal float RemainingSeconds(float minute)=>(FireEnd-minute)*60;
        internal float Suppression(float minute){
            if(!order.OnScene)return 0;
            float work=CrewSeconds(minute)-DeploySeconds;
            float total=(FireEnd-order.arrival)*60-DeploySeconds-PackSeconds;
            if(rescue.Today(fireDay)&&rescue.arrival>0){
                // One line is down while its operator is carrying the resident.
                float interval=FireRescue.ClearLadder-FireRescue.Begin;
                work-=Clamp(rescue.Seconds(minute)-FireRescue.Begin,0,interval)/order.Crew;
                total-=interval/order.Crew;
            }
            return Clamp(work/Max(1,total),0,1);
        }
        internal string CrewStage(float minute)=>CrewSeconds(minute)<DeploySeconds?"Deploying hoses":
            rescue.Today(fireDay)&&rescue.arrival>0&&rescue.Seconds(minute)>=17&&rescue.Seconds(minute)<FireRescue.ClearLadder?
                rescue.Stage(minute):RemainingSeconds(minute)<=PackSeconds?"Packing up":
            $"{order.Crew} {(order.Crew==1?"hose":"hoses")}   ·   {(int)(Suppression(minute)*100)}% contained";
        public bool lost,hydrant;
        public int lossDay,loss,damagedBuildings,damagedSpace,worst;
        // Accumulate occupied resident-weeks. A new village no longer
        // takes as many losses as a metropolis. One response at a time.
        public int fireExposure,monthlyAudience,lastAudience,showMemory;
        internal bool FireDue(int day,int residents){
            if(day%7!=1||residents<=0)return false;
            fireExposure+=Min(2000,residents);
            int threshold=fireDay==0?2000:8000;
            if(fireExposure<threshold)return false;
            fireExposure-=threshold;
            return true;
        }
        internal bool PollDue(int day)=>support?.Length!=4||population?.Length!=4||day%30==0||due>0&&day>=due;
        internal bool Burning(int day,float minute)=>fireDay>0&&fireDay==day&&minute>=600&&minute<FireEnd&&lossDay!=day;
        internal static string Party(int id)=>id==0?"Civic Union":id==1?"Green Alliance":"Labour League";
        internal static string Ward(int i)=>i==0?"Southwest":i==1?"Southeast":i==2?"Northwest":"Northeast";
        internal static int Metric(int id,CityStats s)=>id==1?s.ParkCoverage:id==2?s.Employed:s.Happiness;
        internal static string Measure(int id)=>id==1?"park access":id==2?"filled jobs":"happiness";
        internal void Campaign(int id,CityStats s){
            party=id;pledge=id+1;
            int now=Metric(id,s);
            target=id==2?now+Max(5,now/20):Min(100,now+5);
        }
        internal static void Add(ref CityStory[] items,int day,string title,string body,int lot=-1){
            int keep=Min(items?.Length??0,47);
            var next=new CityStory[keep+1];
            if(keep>0)Array.Copy(items,0,next,1,keep);
            next[0]=new CityStory{day=day,title=title,body=body,location=lot+1};
            items=next;
        }
        internal void Election(int day,CityStats s,int rival=-1){
            bool kept=pledge>0&&Metric(party,s)>=target;
            lastVote=Clamp(approval+(pledge==0?0:kept?8:-10),0,100);
            terms++;lost=lastVote<=50;
            if(lost)party=rival<0?(party+1)%3:rival;
            else wins++;
            Add(ref paper,day,Party(party)+(lost?" takes city hall":" wins another term"),
                $"Incumbent vote {lastVote}%   ·   "+(pledge==0?"No pledge":kept?"Promise kept":"Promise missed"));
            pledge=0;due=day+360;
        }
    }
    public sealed partial class CityState { public CivicLife civic; }
    public sealed partial class CitySim
    {
        internal bool ChroniclePerson(int id,out Citizen c){
            if(TryCitizen(id,out c))return true;
            if(Region==null||id<=0)return false;
            int n=Region.PersonById(id);
            if(n<0)return false;
            c=Region.Occupant(n);return true;
        }
        internal void TrackLine(Citizen c){
            ref var v=ref State.civic;
            if(v.tracked!=c.Id){State.lineage=null;v.album=null;v.tracked=c.Id;v.name=null;v.showMemory=State.Day-30;}
            RecordLine(ref v);
        }
        void RecordLine(ref CivicLife v){
            if(v.tracked<=0)return;
            int day=State.Day;
            if(!ChroniclePerson(v.tracked,out var c)){
                CivicLife.Add(ref v.album,day,v.name+" left city records","Last known address",v.home);
                if(!ChroniclePerson(v.child,out c)&&!ChroniclePerson(v.second,out c)){
                    v.tracked=0;return;
                }
                v.tracked=c.Id;v.name=null;v.showMemory=State.Day-30;
            }
            var f=Family(c.Id);
            bool first=v.name==null;
            if(first||v.home!=c.Home||v.employer!=c.Work||v.occupation!=c.Occupation||v.grade!=c.Grade)
                CivicLife.Add(ref v.album,day,c.Name+(first?"   ·   Joined the chronicle":v.home!=c.Home?" moved home":" changed career"),
                    c.Occupation+"   ·   Age "+c.Age+"   ·   Grade "+c.Grade,c.Home);
            if(!first&&f.Spouse!=v.spouse&&f.Spouse>0)CivicLife.Add(ref v.album,day,c.Name+" married","Partner #"+f.Spouse,c.Home);
            if(!first&&(f.FirstChild!=v.child||f.SecondChild!=v.second)&&Max(f.FirstChild,f.SecondChild)>0)
                CivicLife.Add(ref v.album,day,"A new generation",c.Name+" welcomed a child",c.Home);
            if(f.Inherited>0&&(first||f.Inherited!=v.inheritance))
                CivicLife.Add(ref v.album,day,c.Name+" inherited $"+f.Inherited.ToString("N0"),"Estate of resident #"+f.Benefactor,c.Home);
            v.name=c.Name;v.occupation=c.Occupation;v.home=c.Home;v.employer=c.Work;v.grade=c.Grade;
            v.spouse=f.Spouse;v.inheritance=f.Inherited;v.child=f.FirstChild;v.second=f.SecondChild;
        }
        internal void CivicDay(){
            int day=State.Day;
            ref var v=ref State.civic;
            RecordLine(ref v);
            PublishCuts();PublishPress();
            if(v.fireDay>0||v.damagedBuildings>0)CountLosses(ref v);
            v.monthlyAudience+=operating.Listeners;
            if(v.tracked>0&&day-v.showMemory>=30&&ChroniclePerson(v.tracked,out var fan)&&fan.ShowBonus>0){
                v.showMemory=day;
                CivicLife.Add(ref v.album,day,fan.Name+" planned a park concert",
                    $"A local performance   ·   +{fan.ShowBonus} happiness",fan.ShowLot);
            }
            if(v.due==0)v.due=day+359;
            if(v.PollDue(day)){
                var vote=new int[4];var pop=new int[4];
                // Regional social updates can still change mood just before
                // publication. Read the final tile score, with one roll per home.
                int jobless=0,workers=0,n=BuildingCount;
                var rolls=homeRoll.AsSpan();
                var lots=buildings.AsSpan();
                if(v.centerX==0&&v.centerZ==0&&living>0){
                    long x=0,z=0;
                    for(int i=0;i<n;i++){
                        int home=lots[i],count=rolls[i].Count;
                        x+=(long)(home%size)*count;z+=(long)(home/size)*count;
                    }
                    v.centerX=(int)(x/living);v.centerZ=(int)(z/living);
                }
                // Residents also see fires at nearby workplaces. Repairs in
                // progress reassure the ward before the building reopens.
                var penalties=new int[4];var addresses=new int[4];
                if(v.damagedBuildings>0)for(int i=0;i<n;i++){
                    int site=lots[i];var condition=Tiles[site].condition;
                    if(condition.damage==0)continue;
                    int q=(site%size>=v.centerX?1:0)+(site/size>=v.centerZ?2:0);
                    int concern=CivicLife.FireConcern(condition);
                    penalties[q]=Min(10,penalties[q]+concern);
                    if(addresses[q]==0||concern>CivicLife.FireConcern(Tiles[addresses[q]-1].condition))addresses[q]=site+1;
                }
                v.firePenalty=penalties;v.fireAddress=addresses;
                for(int i=0;i<n;i++){
                    ref var roll=ref rolls[i];
                    if(roll.Count==0)continue;
                    int home=lots[i],q=(home%size>=v.centerX?1:0)+(home/size>=v.centerZ?2:0);
                    ref var t=ref Tiles[home];
                    int local=(operating.Happiness+t.mood)/2+(t.park?3:-3)-penalties[q]-UnrestAt(home)-t.condition.damage/4-(t.power&&t.water?0:15);
                    jobless+=roll.seeking+roll.both;
                    workers+=roll.employed+roll.seeking+roll.both;
                    pop[q]+=roll.Count;
                    vote[q]+=roll.Vote(local+State.compact.WardEffect(day,q));
                }
                long total=0;
                for(int i=0;i<4;i++){total+=vote[i];vote[i]/=Max(1,pop[i]);}
                v.support=vote;v.population=pop;v.unemployed=jobless;v.workforce=workers;
                v.approval=(int)(total/Max(1,living));
                if(day%30==0){
                    if(v.monthlyAudience>0&&(v.lastAudience==0||Abs(v.monthlyAudience-v.lastAudience)>v.lastAudience/5))
                        CivicLife.Add(ref v.paper,day,"Park concerts draw local crowds",
                            $"{v.monthlyAudience:N0} planned visits this month   ·   Previously {v.lastAudience:N0}");
                    v.lastAudience=v.monthlyAudience;v.monthlyAudience=0;
                    ref var economy=ref State.economy;
                    int old= economy.phase;
                    economy.Close(day,operating,Market,State.HousingRate,jobless,workers,v.damagedSpace);
                    if(old!=economy.phase)CivicLife.Add(ref v.paper,day,economy.Label+" begins",
                        $"Orders {economy.Orders}%   ·   Unemployment {economy.unemployment}%   ·   Vacancy {economy.vacancy}%");
                    int births=State.Milestones.Births-v.births,estates=State.Milestones.Estates-v.estates;
                    int evictions=State.HousingEvictions-v.evictions;
                    if(births>0||estates>0)CivicLife.Add(ref v.paper,day,"Family register",
                        $"{Max(0,births)} births and {Max(0,estates)} estates recorded since the previous poll.");
                    if(evictions>0)CivicLife.Add(ref v.paper,day,$"{evictions} new evictions",
                        $"{Market.Burdened:N0} households under housing cost pressure.");
                    if(v.priorPrice>0&&Market.AveragePrice>0){
                        int delta=(int)((Market.AveragePrice-v.priorPrice)*100L/v.priorPrice);
                        if(Abs(delta)>=2)CivicLife.Add(ref v.paper,day,"Home prices "+(delta>0?"rise ":"fall ")+Abs(delta)+"%",
                            $"Previous average ${v.priorPrice:N0}   ·   Now ${Market.AveragePrice:N0}");
                    }
                    CivicLife.Add(ref v.paper,day,$"City counts {operating.Population:N0} residents",
                    $"{jobless:N0} seeking work   ·   Average home ${Market.AveragePrice:N0}   ·   Approval {v.approval}%");
                }
                v.priorPrice=Market.AveragePrice;v.births=State.Milestones.Births;v.estates=State.Milestones.Estates;v.evictions=State.HousingEvictions;
                State.compact.Poll(v,operating);
                if(day>=v.due&&living>0)v.Election(day,operating,State.compact.Seats>0?State.compact.Opposition(v.party):-1);
            }
            if(BuildingCount>0&&v.FireDue(day,living)){
                for(int j=0;j<Min(128,BuildingCount);j++){
                    int id=BuildingId((int)(((long)day*7919+j)%BuildingCount));
                    var t=Tiles[id];
                    if(!Exposed(id,t)||Frontage(id)<0)continue;
                    t.condition.fireCall=day;Tiles[id]=map[id]=t;
                    v.hydrant=t.water&&networks[t.group].Supply>=networks[t.group].WaterLoad;
                    v.fronts=null;v.nextSpread=0;v.fireLot=id;v.fireDay=day;v.fireStreet=Frontage(id);v.engine=-1;v.minutes=0;
                    int group=VehicleGroup(v.fireStreet);
                    for(int i=0;i<BuildingCount&&group!=0;i++){
                        int b=BuildingId(i);
                        if(Tiles[b].kind!=Kind.Fire||!StaffedStation(b,600)||VehicleGroup(Frontage(b))!=group)continue;
                        int blocks=Abs(b%size-id%size)+Abs(b/size-id/size);
                        int eta=2+(blocks*(100+operating.Traffic)+599)/600;
                        if(v.engine<0||eta<v.minutes){v.engine=b;v.minutes=eta;}
                    }
                    break;
                }
            }

        }
    }
}
