using System;
using System.Collections.Generic;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    public enum NeighborhoodStage { New, Declining, Stable, UpAndComing, Gentrifying, Affluent }
    public enum ProtestDemand { Freeze, Support, Homes }
    public enum ProtestAnswer { None, Freeze, Homes, Support, Refuse }

    // What a neighborhood is and has become, judged at every monthly close.
    [Serializable] public struct NeighborhoodLife {
        public NeighborhoodStage stage,next;
        public int held,since;               // Months the next stage has lasted, and the day this one began.
        public int identity,nextIdentity,heldIdentity,changed,was;
        public int anger,rise,lost;          // 0 to 100, rent growth ahead of pay in points, households displaced in 90 days.
        public int freeze,support,quiet;     // Each lasts until this day. Nobody marches again before the last one.
    }
    // Tenants who left because of the rent, by the month they left in.
    [Serializable] public struct Displacement { public int day,zone,moved,evicted,left; public int Total=>moved+evicted+left; }
    [Serializable] public struct Protest {
        public int zone,start,size,peak,ended,answered,homes;
        public long address;
        public ProtestDemand demand;
        public ProtestAnswer answer;
        public bool Active=>start>0&&ended==0;
    }
    public sealed partial class CityState {
        // By neighborhood number. All four are replaced, never edited, because
        // saves read them from another thread.
        public NeighborhoodLife[] NeighborhoodLives;
        public Displacement[] Displacements;
        public Protest[] Protests;
        public int[] ProtestAnswers; // Neighborhood and answer, until the next day starts.
    }

    // All that a conversation or a building project needs to know about a place.
    internal struct NeighborhoodStory {
        internal string name,stage,identity,demand; // Null until known, and no demand without a protest.
        internal int zone,protesters,opposition,rise,displaced;
        internal ProtestAnswer answer;
    }

    public sealed partial class CitySim
    {
        internal const int Relief=360; // Days that a freeze or rent support lasts.
        const int Crowd=20;            // Fewer households than this have no stage and no protest.

        NeighborhoodLife Life(int zone)=>State.NeighborhoodLives is {} all&&(uint)zone<all.Length?all[zone]:default;
        internal NeighborhoodLife LifeOf(int zone)=>Life(zone);
        internal bool ProtestIn(int zone,out Protest protest){
            foreach(var p in State.Protests??Array.Empty<Protest>())if(p.zone==zone&&p.Active){protest=p;return true;}
            protest=default;return false;
        }
        // How hard residents near a lot would fight a building project, 0 to 100.
        internal int Opposition(int lot)=>OppositionIn(NeighborhoodOf(lot));
        internal int OppositionIn(int zone)=>Clamp(Life(zone).anger/2+(ProtestIn(zone,out var p)?25+Min(25,Turnout(p)*2):0),0,100);
        internal NeighborhoodStory StoryOf(int lot)=>StoryIn(NeighborhoodOf(lot));
        internal NeighborhoodStory StoryIn(int zone){
            var life=Life(zone);
            bool protest=ProtestIn(zone,out var p);
            return new NeighborhoodStory{zone=zone,name=NeighborhoodName(zone),stage=life.stage==NeighborhoodStage.New?null:StageName(life.stage),identity=life.identity==0?null:IdentityText(life.identity),
                demand=protest?DemandText(p.demand):null,protesters=p.size,answer=p.answer,opposition=OppositionIn(zone),
                rise=life.rise,displaced=DisplacedFrom(zone,360).Total};
        }
        // Percent of the residents who march.
        int Turnout(in Protest p)=>Neighborhood(p.zone,out var now)?p.size*100/Max(1,now.people):0;

        // ---- Displacement ----------------------------------------------
        readonly SortedDictionary<int,Displacement> leaving=new();
        internal void Displaced(int zone,int moved=0,int evicted=0,int left=0){
            leaving.TryGetValue(zone,out var d);
            d.moved+=moved;d.evicted+=evicted;d.left+=left;leaving[zone]=d;
        }
        internal void PostDisplaced(int day){
            if(leaving.Count==0)return;
            int close=(day+29)/30*30;
            var next=new List<Displacement>();
            foreach(var d in State.Displacements??Array.Empty<Displacement>()){
                if(d.day<=close-MonthlyFor)continue;
                var sum=d;
                if(d.day==close&&leaving.TryGetValue(d.zone,out var more)){
                    sum.moved+=more.moved;sum.evicted+=more.evicted;sum.left+=more.left;leaving.Remove(d.zone);
                }
                next.Add(sum);
            }
            foreach(var (zone,d) in leaving){var add=d;add.day=close;add.zone=zone;next.Add(add);}
            leaving.Clear();
            State.Displacements=next.ToArray();
        }
        internal Displacement DisplacedFrom(int zone,int days){
            var sum=new Displacement{zone=zone};
            var log=State.Displacements;
            for(int i=(log?.Length??0)-1;i>=0&&log[i].day>State.Day-days;i--)if(log[i].zone==zone){
                sum.moved+=log[i].moved;sum.evicted+=log[i].evicted;sum.left+=log[i].left;
            }
            return sum;
        }

        // ---- The monthly review ----------------------------------------
        NeighborhoodPoint[] Average(int from,int to,int zones){
            var log=State.Neighborhoods;
            var sum=new NeighborhoodPoint[zones];
            for(int i=First(log,from),end=First(log,to+1);i<end;i++){
                var p=log[i];
                if(p.zone>=zones)continue;
                ref var s=ref sum[p.zone];
                s.day++;s.people+=p.people;s.homes+=p.homes;s.households+=p.households;s.income+=p.income;s.rent+=p.rent;s.burdened+=p.burdened;
            }
            for(int z=0;z<zones;z++)if(sum[z].day>0){
                ref var s=ref sum[z];int n=s.day;
                s.people/=n;s.homes/=n;s.households/=n;s.income/=n;s.rent/=n;s.burdened/=n;
            }
            return sum;
        }
        // Runs after RecordNeighborhoods, with this month's rents and moves known.
        internal void ReviewNeighborhoods(int day){
            var log=State.Neighborhoods;
            if(log==null||log.Length==0)return;
            int zones=Homes.Zones,start=Max(log[0].day,day-360);
            PostDisplaced(day);
            var lives=new NeighborhoodLife[zones];
            if(State.NeighborhoodLives is {} old)Array.Copy(old,lives,Min(old.Length,zones));
            var now=Average(day-60,day,zones);
            // A shorter record says nothing about a trend.
            var past=day-start<150?new NeighborhoodPoint[zones]:Average(start,start+60,zones);
            var who=Identities(zones);
            var lost=new int[zones];
            foreach(var d in State.Displacements??Array.Empty<Displacement>())if(d.day>day-90&&d.zone<zones)lost[d.zone]+=d.Total;
            long rents=0,pay=0,homes=0,families=0;
            foreach(var p in now){rents+=(long)p.rent*p.homes;homes+=p.homes;pay+=(long)p.income*p.households;families+=p.households;}
            int cityRent=(int)(rents/Max(1,homes)),cityPay=(int)(pay/Max(1,families));
            for(int z=1;z<zones;z++){
                ref var life=ref lives[z];
                var a=past[z];var b=now[z];
                if(b.households<Crowd){life=new NeighborhoodLife{freeze=life.freeze,support=life.support};continue;}
                // A place that is still filling up has no past to compare with.
                if(a.households*10L<b.households*7L)a=default;
                int rent=HousingJob.PercentChange(b.rent,a.rent),income=HousingJob.PercentChange(b.income,a.income);
                life.lost=lost[z];life.rise=a.day==0?0:rent-Max(0,income);
                int squeezed=100*b.burdened/b.households-(a.day==0?100*b.burdened/b.households:100*a.burdened/Max(1,a.households));
                // Hardship turns into anger where rents ran ahead of pay. Poverty
                // alone, or a wave of layoffs, sends nobody into the street.
                int cause=life.freeze>day?0:Clamp(life.rise,0,6);
                life.anger=Clamp(3*Max(0,cause==0?0:life.rise-2)+(lost[z]*800/b.households+2*Max(0,squeezed))*cause/6,0,100);
                var stage=a.day==0?life.stage:Judge(life.stage,rent,life.rise,
                    a.people>0?HousingJob.PercentChange(b.people,a.people):0,b.rent*100/Max(1,cityRent),b.income*100/Max(1,cityPay));
                if(stage==life.stage)life.held=0;
                else{
                    life.held=stage==life.next?life.held+1:1;life.next=stage;
                    // One odd month changes nothing.
                    if(life.held>=(life.stage==NeighborhoodStage.New?1:3)){
                        bool first=life.stage==NeighborhoodStage.New;
                        life.stage=stage;life.since=day;life.held=0;
                        if(!first)StageStory(z,life,rent,income,day);
                    }
                }
                if(life.identity==0){life.identity=who[z];life.changed=day;}
                else if(who[z]==life.identity)life.heldIdentity=0;
                else{
                    life.heldIdentity=who[z]==life.nextIdentity?life.heldIdentity+1:1;life.nextIdentity=who[z];
                    if(life.heldIdentity>=4){life.was=life.identity;life.identity=who[z];life.changed=day;life.heldIdentity=0;}
                }
            }
            State.NeighborhoodLives=lives;
            March(day,lives,now);
        }
        // The current stage needs less evidence to stay than to begin.
        static NeighborhoodStage Judge(NeighborhoodStage now,int rent,int rise,int people,int rentLevel,int payLevel){
            int Keep(NeighborhoodStage s,int points)=>now==s?points:0;
            int g=Keep(NeighborhoodStage.Gentrifying,3),u=Keep(NeighborhoodStage.UpAndComing,2),d=Keep(NeighborhoodStage.Declining,2),a=Keep(NeighborhoodStage.Affluent,6);
            if(rent>=10-g&&rise>=6-g)return NeighborhoodStage.Gentrifying;
            if(rentLevel>=112-a&&payLevel>=110-a)return NeighborhoodStage.Affluent;
            if(rent>=5-u&&rise>=2-u)return NeighborhoodStage.UpAndComing;
            if(rent<=-5+d||people<=-12+2*d&&rent<=0)return NeighborhoodStage.Declining;
            return NeighborhoodStage.Stable;
        }

        // ---- Identity --------------------------------------------------
        // Four digits: who lives here, their pay, the work nearby and the homes
        // with their rents. Zero means unknown.
        int[] Identities(int zones){
            var homes=Homes;
            var sum=new (long families,long members,long workers,long earned,long idle)[zones];
            var jobs=new int[zones,3];var houses=new long[zones];var units=new long[zones];var rents=new long[zones];
            long allRent=0,allUnits=0;
            foreach(long key in homes.Addresses(0)){
                var q=homes.QuoteAt(key);int z=homes.MarketZone(key);
                ref var s=ref sum[z];
                homes.Range(key,out int first,out int count);
                for(int i=first;i<first+count;i++){
                    var h=homes.At(i);
                    s.families++;s.members+=h.Members;s.workers+=h.Workers;s.earned+=h.Earnings;if(h.Workers==0)s.idle++;
                }
                units[z]+=q.Units;rents[z]+=(long)q.Rent*q.Units;allRent+=(long)q.Rent*q.Units;allUnits+=q.Units;
                if(q.Form/8==1)houses[z]+=q.Units;
            }
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);var firm=Report(lot);
                if(!Catalog.Business(firm.Kind)||firm.Bankrupt)continue;
                jobs[NeighborhoodOf(lot),firm.Kind==Kind.Shops?0:firm.Kind==Kind.Offices?1:2]+=firm.Crew.Hired;
            }
            var result=new int[zones];
            long paid=0,hands=0;foreach(var s in sum){paid+=s.earned;hands+=s.workers;}
            for(int z=1;z<zones;z++){
                var s=sum[z];
                if(s.families==0)continue;
                int who=s.idle*100>=s.families*45?3:s.members*10>=s.families*26?1:2;
                // Pay per worker against the rest of the city.
                long wage=s.earned*100/Max(1,s.workers)*hands/Max(1,paid);
                int pay=wage<88?1:wage<=112?2:3;
                int total=jobs[z,0]+jobs[z,1]+jobs[z,2],best=0;
                for(int k=1;k<3;k++)if(jobs[z,k]>jobs[z,best])best=k;
                int work=total*8<s.workers?4:best+1;
                long level=rents[z]*100/Max(1,units[z])*allUnits/Max(1,allRent);
                int rent=level<90?1:level<=112?2:3,home=houses[z]*2>units[z]?1:2;
                result[z]=who+10*pay+100*work+1000*(rent+3*(home-1));
            }
            return result;
        }
        internal static string IdentityText(int code){
            if(code==0)return "Too new to have a character";
            int who=code%10,pay=code/10%10,work=code/100%10,rest=code/1000%10-1;
            string people=who==3?"Many out of work or retired":(pay==1?"Low-paid ":pay==2?"Working ":"Well-paid ")+(who==1?"families":"singles and couples");
            return people+(rest>=3?" in flats":" in houses")+", "+(work==1?"shop jobs":work==2?"office jobs":work==3?"factory jobs":"few jobs nearby")+", "+
                (rest%3==0?"low":rest%3==1?"average":"high")+" rents";
        }
        internal static string StageName(NeighborhoodStage s)=>s==NeighborhoodStage.UpAndComing?"Up and coming":s.ToString();
        internal static string DemandText(ProtestDemand d)=>d==ProtestDemand.Freeze?"Freeze our rents":d==ProtestDemand.Support?"Help us pay the rent":"Give us homes we can keep";

        // ---- Protests --------------------------------------------------
        readonly List<(string title,string body,int lot)> press=new();
        internal void PublishPress(){
            foreach(var (title,body,lot) in press)CivicLife.Add(ref State.civic.paper,State.Day,title,body,lot);
            press.Clear();
        }
        // At most two neighborhood stories a month.
        void Tell(string title,string body,long address=0){
            if(press.Count<2)press.Add((title,body,address<0?(int)(-1-address):-1));
        }
        void StageStory(int zone,in NeighborhoodLife life,int rent,int income,int day){
            string name=NeighborhoodName(zone);
            int gone=0;foreach(var d in State.Displacements??Array.Empty<Displacement>())if(d.zone==zone&&d.day>day-360)gone+=d.Total;
            if(life.stage==NeighborhoodStage.Gentrifying)Tell(name+" is gentrifying",$"Rents up {rent}% in a year, incomes {income:+0;−0;0}%   ·   {gone:N0} households priced out");
            else if(life.stage==NeighborhoodStage.Affluent)Tell(name+" is now one of the city’s dear addresses",$"{IdentityText(life.identity)}   ·   {gone:N0} households priced out in a year");
            else if(life.stage==NeighborhoodStage.Declining)Tell(name+" is in decline",$"Rents {rent:+0;−0;0}% in a year");
        }
        void March(int day,NeighborhoodLife[] lives,NeighborhoodPoint[] now){
            lock(press){
                var next=new List<Protest>();
                foreach(var was in State.Protests??Array.Empty<Protest>()){
                    var p=was;
                    if(p.Active){
                        ref var life=ref lives[p.zone];
                        // An answered crowd goes home. Without an answer it follows
                        // the cause. After a refusal it holds out for half a year.
                        int target=p.answer==ProtestAnswer.None||p.answer==ProtestAnswer.Refuse?Marchers(life,now[p.zone]):0;
                        p.size=p.answer==ProtestAnswer.Refuse?day-p.answered<180?Max(p.size,target*3/2):p.size*2/3:
                            p.answer==ProtestAnswer.None?(p.size+target+1)/2:p.size/3;
                        p.peak=Max(p.peak,p.size);
                        if(p.size<Smallest(now[p.zone])){
                            p.ended=day;life.quiet=day+(p.answer==ProtestAnswer.Refuse?360:180);
                            Tell("Protest in "+NeighborhoodName(p.zone)+" ends",$"{p.peak:N0} marched at its height   ·   "+AnswerText(p.answer),p.address);
                        }
                    }
                    if(p.Active||day-p.ended<MonthlyFor)next.Add(p);
                }
                for(int z=1;z<lives.Length;z++){
                    ref var life=ref lives[z];
                    if(life.anger<40||day<life.quiet||now[z].households<Crowd*2||next.Exists(p=>p.zone==z&&p.Active))continue;
                    int size=Marchers(life,now[z]);
                    if(size<Smallest(now[z]))continue;
                    var gone=default(Displacement);
                    foreach(var d in State.Displacements??Array.Empty<Displacement>())if(d.zone==z&&d.day>day-90){gone.moved+=d.moved;gone.evicted+=d.evicted;gone.left+=d.left;}
                    bool rents=3*Max(0,life.rise-2)*now[z].households>=life.lost*800;
                    var start=new Protest{zone=z,start=day,size=size,peak=size,address=Gathering(z),
                        demand=rents&&life.freeze<=day?ProtestDemand.Freeze:gone.evicted*2>gone.Total&&life.support<=day?ProtestDemand.Support:ProtestDemand.Homes};
                    next.Add(start);
                    Tell($"{size:N0} march in {NeighborhoodName(z)}",$"“{DemandText(start.demand)}”   ·   {life.lost:N0} households priced out in three months",start.address);
                }
                State.Protests=next.ToArray();
            }
        }
        static int Smallest(in NeighborhoodPoint p)=>Max(8,p.people/100);
        static int Marchers(in NeighborhoodLife life,in NeighborhoodPoint p)=>(int)((long)p.people*Max(0,life.anger-20)/400);
        // They meet where rents rose most for the most tenants.
        long Gathering(int zone){
            long best=0,most=-1;
            foreach(long key in Homes.Addresses(0)){
                if(Homes.MarketZone(key)!=zone)continue;
                var q=Homes.QuoteAt(key);
                long score=(long)q.Households*(10+Max(0,q.RentGrowth));
                if(q.Households>0&&score>most){most=score;best=key;}
            }
            return best;
        }
        internal static string AnswerText(ProtestAnswer a)=>a==ProtestAnswer.Freeze?"City froze rents":a==ProtestAnswer.Homes?"City bought homes":
            a==ProtestAnswer.Support?"City helps with rent":a==ProtestAnswer.Refuse?"City refused":"City gave no answer";

        // What each answer would cost now.
        internal struct AnswerCase { internal int homes,helped,help,tenants; internal long price; }
        internal AnswerCase AnswersFor(int zone){
            var c=new AnswerCase();
            foreach(var (_,_,price) in Book.AtRisk(zone)){c.homes++;c.price+=price;}
            var job=new HousingJob{HousingAid=State.HousingAid};
            long sum=0;
            for(int i=0;i<Homes.Households;i++){
                if(Homes.MarketZone(Homes.AddressOf(i))!=zone)continue;
                var h=Homes.At(i);
                if(h.Owner||h.Homeless)continue;
                c.tenants++;
                int before=h.Aid;h.Support=true;job.Reassess(ref h);
                if(h.Aid>before){c.helped++;sum+=h.Aid-before;}
            }
            c.help=(int)((sum+249)/250);
            return c;
        }
        // Null when the answer stands. It takes effect when the next day starts.
        internal string Answer(int zone,ProtestAnswer answer){
            if(!ProtestIn(zone,out var p)||p.answer!=ProtestAnswer.None)return "No protest waits for an answer here.";
            if(answer==ProtestAnswer.Homes){
                var c=AnswersFor(zone);
                if(c.homes==0)return "No landlord here has a tenanted home to sell.";
                if(State.Money<c.price)return "The city cannot pay for these homes.";
            }
            lock(press){
                var orders=new List<int>();
                var old=State.ProtestAnswers;
                for(int i=0;i+1<(old?.Length??0);i+=2)if(old[i]!=zone){orders.Add(old[i]);orders.Add(old[i+1]);}
                if(answer!=ProtestAnswer.None){orders.Add(zone);orders.Add((int)answer);}
                State.ProtestAnswers=orders.ToArray();
            }
            return null;
        }
        internal ProtestAnswer Pending(int zone){
            var orders=State.ProtestAnswers;
            for(int i=0;i+1<(orders?.Length??0);i+=2)if(orders[i]==zone)return (ProtestAnswer)orders[i+1];
            return ProtestAnswer.None;
        }
        internal void ApplyAnswers(int day){
            int[] orders;
            lock(press){orders=State.ProtestAnswers;State.ProtestAnswers=null;}
            if(orders==null||orders.Length==0||State.NeighborhoodLives==null)return;
            var protests=(Protest[])State.Protests.Clone();var lives=(NeighborhoodLife[])State.NeighborhoodLives.Clone();
            for(int i=0;i+1<orders.Length;i+=2){
                int zone=orders[i],k=Array.FindIndex(protests,p=>p.zone==zone&&p.Active);
                if(k<0||zone>=lives.Length)continue;
                ref var p=ref protests[k];
                p.answer=(ProtestAnswer)orders[i+1];p.answered=day;
                if(p.answer==ProtestAnswer.Freeze)lives[zone].freeze=day+Relief;
                else if(p.answer==ProtestAnswer.Support){lives[zone].support=day+Relief;Book.Support(zone);}
                else if(p.answer==ProtestAnswer.Homes)p.homes=Book.BuyHomes(zone,day);
                else{p.size=p.size*3/2;p.peak=Max(p.peak,p.size);}
            }
            State.Protests=protests;State.NeighborhoodLives=lives;
            Mark(day);
        }

        // ---- What builders, landlords and residents notice -------------
        NativeArray<byte> unrest; // Points of mood each protest costs, by lot.
        bool marked;
        internal int UnrestAt(int lot)=>marked?unrest[lot]:0;
        internal bool Frozen(int zone,int day)=>Life(zone).freeze>day;
        internal bool Supported(int zone,int day)=>Life(zone).support>day;
        // From the day after the review, so that a save on that day agrees.
        internal bool Rising(int zone,int day)=>Life(zone) is {stage:NeighborhoodStage.Gentrifying} life&&life.since<day;
        // Writes the state above into the arrays that the day's jobs read, and
        // returns a key that changes with it.
        int Mark(int day){
            if(!unrest.IsCreated)unrest=new NativeArray<byte>(map.Length,Allocator.Persistent);
            var lives=State.NeighborhoodLives;
            bool any=false;int key=17;
            var cost=new byte[lives?.Length??0];
            for(int z=0;z<cost.Length;z++){
                if(ProtestIn(z,out var p))cost[z]=(byte)(p.answer>ProtestAnswer.None&&p.answer<ProtestAnswer.Refuse?0:Clamp((p.answer==ProtestAnswer.Refuse?8:3)+Turnout(p),4,20));
                any|=cost[z]>0||lives[z].freeze>day||lives[z].support>day||Rising(z,day);
                key=key*31+cost[z];
            }
            if(!any&&!marked)return key;
            for(int i=0;i<unrest.Length;i++)unrest[i]=0;
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i),z=NeighborhoodOf(lot);
                if((uint)z>=cost.Length)continue;
                unrest[lot]=cost[z];
                if(map[lot].kind!=Kind.Homes||!propertyQuotes.IsCreated)continue;
                var q=propertyQuotes[lot];q.Frozen=lives[z].freeze>day;q.Support=lives[z].support>day;q.Rising=Rising(z,day);propertyQuotes[lot]=q;
            }
            marked=any;
            return key;
        }
    }

    internal sealed partial class HousingBook
    {
        // Company flats whose tenants are closest to losing them.
        internal List<(int i,long flat,int price)> AtRisk(int zone){
            var list=new List<(int burden,int i,long flat,int price)>();
            int families=0;
            for(int i=0;i<Market.Households;i++){
                long address=Market.AddressOf(i);
                if(Market.MarketZone(address)!=zone||Kept(address))continue;
                var h=Market.At(i);families++;
                if(h.Owner||h.Homeless||h.Unit==0||h.ExtraUnits>0||h.Burden<=25&&h.Arrears==0)continue;
                long flat=Flat.Key(address,h.Unit-1);
                int owner=Landlord(flat);
                if(owner<0&&owner!=Authority&&!Market.BusyFlat(flat))list.Add((h.Burden+(h.Arrears>0?100:0),i,flat,h.Price));
            }
            list.Sort((a,b)=>a.burden!=b.burden?b.burden.CompareTo(a.burden):a.flat.CompareTo(b.flat));
            var result=new List<(int,long,int)>();
            for(int k=0;k<Min(list.Count,Clamp(families/10,4,80));k++)result.Add((list[k].i,list[k].flat,list[k].price));
            return result;
        }
        // The treasury pays the owners. The families stay, at a social rent.
        internal int BuyHomes(int zone,int day){
            var list=AtRisk(zone);
            foreach(var (i,flat,price) in list){
                Grant(-1,price);Org(Authority).cash+=price;
                Sell(flat,price,Authority,default,day);
                var h=Market.At(i);
                h.AgreedRent=h.Rent=SocialRent(h.AgreedRent,h.NetIncome);h.Secure=true;
                Touch(i,h);
            }
            return list.Count;
        }
        internal void Support(int zone){
            for(int i=0;i<Market.Households;i++){
                if(Market.MarketZone(Market.AddressOf(i))!=zone)continue;
                var h=Market.At(i);h.Support=true;Touch(i,h);
            }
        }
    }
}
