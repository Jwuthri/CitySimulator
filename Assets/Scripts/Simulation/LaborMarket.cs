using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // The working-age side of a household group, a zone or the whole city.
    // Rebuilt from today's schedules. Every adult is counted exactly once as
    // employed, seeking, or out of work without being able to start.
    [Serializable]
    public struct Labor
    {
        public int Adults, Employed, Seekers, Resting;
        public int OutOfReach; // Seekers who saw open posts today, all too far away for the pay.
        public int3 Grades;    // Trainees, trained and senior adults.
        public int4 Trades;    // Adults with a career in retail, industry, offices and public service.
        public long Wages;     // Monthly pay earned here, including regional jobs.
        internal long floor;
        public int Posts, Open; // Employers inside this zone. Zero for a household group.
        // Monthly pay that makes a job next door worth taking, in a group or zone.
        public int LowestPay=>Adults==0?0:(int)(floor/Adults);

        internal void Include(in Citizen c,int strength,int day){
            if(c.Age<18||c.Age>=65)return;
            Adults++;
            Grades[c.Grade]++;
            int trade=LaborRules.Trade(c.Career.Field);
            if(trade>=0)Trades[trade]++;
            floor+=c.BasePay*LaborRules.Reserve(strength)/100;
            if(c.HasJob){Employed++;Wages+=c.Salary;return;}
            if(day<c.Career.SearchDay||c.ClinicAddress>0){Resting++;return;}
            Seekers++;
            if(c.Career.Looked==day+1)OutOfReach++;
        }
        internal void Add(in Labor b){
            Adults+=b.Adults;Employed+=b.Employed;Seekers+=b.Seekers;Resting+=b.Resting;OutOfReach+=b.OutOfReach;
            Grades+=b.Grades;Trades+=b.Trades;Wages+=b.Wages;floor+=b.floor;
            Posts+=b.Posts;Open+=b.Open;
        }
    }

    public partial struct CityStats
    {
        public Labor Labor;
    }

    // What a trip and a job are worth, in percent of a home's normal pay.
    internal static class LaborRules
    {
        internal const int Levels=512;
        // The best raise, a trained clinician and a senior in their own trade.
        const int TopBonus=72;

        internal static int Trade(Kind field)=>field==Kind.Empty?-1:field==Kind.Shops?0:field==Kind.Industry?1:field==Kind.Offices?2:3;

        // Pay on offer above base pay, as JobChoice.Pay has it for one person.
        // Skilled people also hold out for their own trade.
        internal static int Bonus(Kind field,int grade,Kind trade,int raise)=>raise+
            (field==trade?grade*8:0)+(trade==Kind.Industry?5:trade==Kind.Clinic?(field==trade&&grade>0?25:5):0);

        // Households with money to spare turn down more. Tight ones cannot.
        internal static int Reserve(int strength)=>50+strength/20*5;
        // Someone who lost a job is choosy at first and settles for 25 points
        // less after each week of looking. For a first job people take what
        // they can get. Nobody goes below the floor, which is two hours each
        // way at base pay. Better pay still draws people from further.
        const int Floor=40;
        internal static int Reserve(int strength,in Career career,int day)=>career.SearchDay==0?Floor:
            math.max(Floor,Reserve(strength)-25*(math.max(0,day-career.SearchDay)/7));

        // Two minutes each way cost one percent of pay in time and fares, so
        // a level is a trip in minutes to the best possible job. Low is good.
        internal static int Level(int minutes,int bonus)=>minutes+2*(TopBonus-bonus);
        // At equal travel-adjusted pay, offer the post first to the group
        // with no alternative. Leave the daily rotation as the final tie break.
        internal static int Priority(int level,int choices)=>2*level+(choices>1?1:0);
        internal static int Limit(int reserve)=>2*(100-reserve+TopBonus);
    }

    // Open posts of one trade and raise in one zone.
    internal struct PostPool
    {
        public int Zone, Bonus, Raise, First, Lots, Posts, Next;
        public Kind Trade;
    }

    // Seekers from one zone who judge every post alike.
    internal struct SeekerBlock
    {
        public int Zone, Reserve, First, Count, Placed, Grade;
        public Kind Field;
        public bool More; // The shortlist left out further acceptable posts.
        public int Left=>Count-Placed;
    }

    // Residents whose day changes nobody else's. Most of the city keeps its
    // job and address, so their records are carried over in parallel. Everyone
    // marked Late goes through the serial pass, in the same stable order.
    [BurstCompile(CompileSynchronously=true)]
    internal struct RetainJob:IJobParallelFor
    {
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        internal const byte Late=1,Applicant=2,Clinician=4,Pupil=8,Fees=16,Browser=32;
        [ReadOnly] public NativeArray<Citizen> Old;
        [ReadOnly] public NativeArray<int> ParisDeaths;
        public ulong ParisMask;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> Buildings,HiringLimits,Raises,Offers;
        [NativeDisableParallelForRestriction] public NativeArray<Citizen> Plans;
        [NativeDisableParallelForRestriction] public NativeArray<int> Workplaces,Crews;
        [NativeDisableParallelForRestriction] public NativeArray<byte> Duties;
        public int OldCount,Day;
        public bool Stable,Advance,Keep;

        internal static int FirstResident(ReadOnlySpan<Citizen> people,int count,int home){
            int first=0;
            while(first<count){
                int mid=(first+count)>>1;
                if(people[mid].Home<home)first=mid+1;else count=mid;
            }
            return first;
        }

        public void Execute(int j){
            int home=Buildings[j];
            var building=Map[home];
            if(building.kind!=Kind.Homes||building.people==0)return;
            var plans=Plans.AsSpan();
            var old=Old.AsReadOnlySpan();
            var crews=Crews.AsSpan();
            int previous=FirstResident(old,OldCount,home),start=Sites[home].Start;
            for(int i=start;i<start+building.people;i++){
                Workplaces[i]=-1;
                if(previous>=OldCount||old[previous].Home!=home){
                    Duties[i]=Late;
                    continue;
                }
                ref var c=ref plans[i];
                c=old[previous++];
                bool settled=Settle(ref c,home,building.group);
                Workplaces[i]=c.Work;
                Duties[i]=settled?Duty(c,home,building,Map,Sites,Day,Advance,Keep):Late;
                // Counting is exact on any number of threads. Order matters
                // only for an overfull employer, whose crew goes serial.
                if(settled&&c.Work>=0)System.Threading.Interlocked.Increment(ref crews[c.Work]);
            }
        }

        bool Settle(ref Citizen c,int home,int group){
            // Only pending rescue outcomes must join the serial estate path.
            if((ParisMask&(1UL<<(c.Id&63)))!=0&&ParisDeaths.Contains(c.Id))return false;
            int days=Day-c.BirthDay;
            if(c.ClinicAddress>0 || Advance && (days==65*360 || c.PlansResignation(Day)))return false;
            if(Advance)c.Career.SettleDay(c,Reports);
            c.Age=math.max(0,days)/360;
            if(c.Age>=81)return false;
            if(c.Age>=65)c.ParisTrip=0;
            if(!Keep)c.RegionalJob=c.ParisTrip;
            if(c.RegionalJob!=0)c.Work=-1;
            if(!Keep && Offers.Length>0 && c.ParisTier==0 && c.Id%12==0 && Offers[home]!=0)return false;
            if(c.Work>=0){
                if(c.Work>=Map.Length || c.Age<18 || c.Age>=65 || HiringLimits[c.Work]<0 || !Stable && !Open(c.Work,group))return false;
                c.Career.CompanyRaise=Raises[c.Work];
            }
            else if(c.ParisTrip==0)c.Career.EndContract();
            c.lodging=c.evacuatingUntil=c.rescueUntil=0;
            c.School=-1;
            return true;
        }

        // Everything a contract needs apart from a free post.
        bool Open(int lot,int group){
            var t=Map[lot];
            return t.group==group && group!=0 && t.lotParent==0 && t.power && t.water && t.build==0 &&
                (Catalog.Business(t.kind)||Catalog.Mixed(t)||Catalog.Civic(t));
        }

        // What this person still needs today: a job, a school seat or a shift.
        internal static byte Duty(in Citizen c,int home,in Tile building,NativeArray<Tile> map,NativeArray<Site> sites,int day,bool advance,bool keep){
            if(c.Age>=6 && c.Age<18)return sites[home].SchoolId<0?(byte)0:
                Journey.HouseholdTier(c,building)>=2?(byte)(Pupil|Fees):Pupil;
            if(c.Work>=0){
                var place=map[c.Work];
                return place.kind==Kind.Clinic?Clinician:
                    advance && JobChoice.Looks(c,day) && (Catalog.Business(place.kind)||Catalog.Mixed(place))?Browser:(byte)0;
            }
            return !keep && c.SeekingWork && c.Career.Searching(day,advance) &&
                !(c.ClinicAddress>0 && (c.Visit.Call<0 || advance))?Applicant:(byte)0;
        }
    }

    // School seats are settled in resident order. The records follow in parallel.
    [BurstCompile(CompileSynchronously=true)]
    internal struct EnrollJob:IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<Citizen> Plans;
        [ReadOnly] public NativeArray<int> Workplaces;
        [ReadOnly] public NativeArray<byte> Duties;
        public void Execute(int i){
            if((Duties[i]&RetainJob.Pupil)!=0)Plans.AsSpan()[i].School=math.max(-1,Workplaces[i]);
        }
    }

    internal partial struct EmploymentJob
    {
        // A resident's employer, then a pupil's school once hiring is done.
        public NativeArray<int> Workplaces,Crews;
        public NativeArray<byte> Duties;
        [ReadOnly] public NativeArray<int> ZoneOf;
        [ReadOnly] public NativeArray<Zone> Zones;
        [ReadOnly] public NativeArray<ushort> Skim;
        [ReadOnly] public NativeArray<MarketGroup> Markets;
        public int Population;
        // Closest offers a block compares at a time.
        const int Shortlist=64;

        // The next resident with a certain duty, or -1. Skips eight at a time.
        int Next(int i,int end,byte duty){
            var words=Duties.GetSubArray(0,Duties.Length&~7).Reinterpret<ulong>(1);
            ulong mask=duty*0x0101010101010101UL;
            while(i<end){
                if((i&7)==0&&i+8<=end&&(words[i>>3]&mask)==0){i+=8;continue;}
                if((Duties[i]&duty)!=0)return i;
                i++;
            }
            return -1;
        }

        // Reopen the contracts of everyone who stays. Only employers with more
        // people than posts have to go through their crew one by one.
        void KeepCrews(){
            var late=new NativeArray<int>(Map.Length,Allocator.Temp);
            for(int i=Next(0,Population,RetainJob.Late);i>=0;i=Next(i+1,Population,RetainJob.Late))
                if((uint)Workplaces[i]<(uint)late.Length)late[Workplaces[i]]++;
            bool full=false;
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                if(Crews[lot]==0)continue;
                var t=Map[lot];
                if(Crews[lot]+late[lot]>HiringLimits[lot]-Catalog.FilledJobs(t)){full=true;late[lot]=-1;continue;}
                if(Catalog.Mixed(t)||Catalog.Civic(t))t.jobs+=Crews[lot];else t.people+=Crews[lot];
                Map[lot]=t;
            }
            for(int i=0;full&&i<Population;i++)
                if((uint)Workplaces[i]<(uint)late.Length&&late[Workplaces[i]]<0)Duties[i]=RetainJob.Late;
            late.Dispose();
        }

        // Every school's own catchment comes first, in resident order.
        void PlacePupils(){
            for(int j=0;j<Counters[4];j++)Employers[Buildings[j]]=0;
            int waiting=0;
            for(int j=0;j<Counters[4];j++){
                int home=Buildings[j];
                var t=Map[home];
                if(t.kind!=Kind.Homes||t.people==0||Sites[home].SchoolId<0)continue;
                int start=Sites[home].Start,school=Sites[home].SchoolId;
                int left=Map[school].jobs*Catalog.PupilsPerTeacher-Employers[school];
                bool fees=Catalog.Independent(Map[school]);
                for(int i=Next(start,start+t.people,RetainJob.Pupil);i>=0;i=Next(i+1,start+t.people,RetainJob.Pupil)){
                    if(left>0&&(!fees||(Duties[i]&RetainJob.Fees)!=0)){Workplaces[i]=school;Employers[school]++;left--;}
                    else {Workplaces[i]=~home;Pending[waiting++]=i;}
                }
            }
            var plans=Plans.AsSpan();
            for(int i=Next(0,Population,RetainJob.Clinician);i>=0;i=Next(i+1,Population,RetainJob.Clinician)){
                ref var c=ref plans[i];
                int seat=Employers[c.Work]++;
                c.Shift=c.Career.Schedule==0?(seat+1)%3:c.Career.Schedule-1;c.ClinicalRoom=seat/3;
            }
            if(waiting>0)PlaceWaitingPupils(waiting);
        }

        // Fill open posts from the whole street network, best pairs of zones
        // first. A pair is judged once for everyone in it, by pay, skills and
        // travel time. Posts and people are whole numbers all the way, and no
        // acceptable post stays open while someone who would take it is idle.
        void MatchZones(out NativeHashSet<int> stranded){
            stranded=new NativeHashSet<int>(16,Allocator.Temp);
            int pending=0;
            for(int i=Next(0,Population,RetainJob.Applicant);i>=0;i=Next(i+1,Population,RetainJob.Applicant))Pending[pending++]=i;
            if(pending==0)return;
            var blocks=new NativeList<SeekerBlock>(256,Allocator.Temp);
            var seekers=Seekers(pending,ref blocks);
            if(blocks.Length==0)return;
            var pools=new NativeList<PostPool>(256,Allocator.Temp);
            var rows=new NativeList<int3>(1024,Allocator.Temp);
            var order=new NativeList<int3>(1024,Allocator.Temp);
            var shortlist=new NativeList<int3>(Shortlist,Allocator.Temp);
            var starts=new NativeArray<int>(2*LaborRules.Levels+1,Allocator.Temp);
            var shares=Shares(blocks);
            // Rotate daily so that no neighborhood always chooses first.
            int first=(int)(math.hash(new uint2((uint)Day,611u))%(uint)blocks.Length);
            // When posts are nearly all needed, every firm gets a crew first.
            // Otherwise those near homes fill up and the far ones open with
            // nobody. With posts to spare, people simply take what they like.
            for(int round=0;round<2;round++){
                var posts=OpenPosts(ref pools,out var zonePools,shares,round==0);
                for(bool again=pools.Length>0;again;){
                    rows.Clear();
                    for(int n=0;n<blocks.Length;n++){
                        int b=first+n;if(b>=blocks.Length)b-=blocks.Length;
                        if(blocks[b].Left>0)Rank(b,ref blocks,pools,zonePools,starts,ref order,ref rows,ref shortlist);
                    }
                    Sort(rows,starts,ref order);
                    for(int n=0;n<order.Length;n++)Fill(order[n].y,order[n].z,ref blocks,ref pools,posts,seekers);
                    again=false;
                    for(int b=0;b<blocks.Length;b++)again|=blocks[b].Left>0&&blocks[b].More;
                }
            }
            Unplaced(blocks,pools,seekers,stranded);
        }

        // For each network, the crew and seekers there are for the posts of
        // firms that still have room.
        NativeHashMap<int,int2> Shares(in NativeList<SeekerBlock> blocks){
            var shares=new NativeHashMap<int,int2>(16,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Available(lot,t))continue;
                shares.TryGetValue(t.group,out var share);
                share.x+=Catalog.FilledJobs(t);share.y+=HiringLimits[lot];
                shares[t.group]=share;
            }
            for(int b=0;b<blocks.Length;b++){
                int group=Zones[blocks[b].Zone].Group;
                if(!shares.TryGetValue(group,out var share))continue;
                share.x+=blocks[b].Count;shares[group]=share;
            }
            return shares;
        }

        // Group vacancies by zone, trade and raise. Lots keep their address order
        // and the number of people they still take this round.
        NativeArray<int2> OpenPosts(ref NativeList<PostPool> pools,out NativeArray<int> zonePools,NativeHashMap<int,int2> shares,bool even){
            zonePools=new NativeArray<int>(Zones.Length,Allocator.Temp);
            pools.Clear();
            var lots=new NativeList<int3>(256,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Available(lot,t)||ZoneOf[lot]==0)continue;
                Kind trade=Catalog.Mixed(t)?Kind.Shops:t.kind;
                if(!Recruiting(lot,trade,out int raise))continue;
                int limit=HiringLimits[lot];
                if(even&&shares.TryGetValue(t.group,out var share)&&share.x<share.y)
                    limit=(int)((long)limit*share.x/share.y*share.x/share.y);
                int room=limit-Catalog.FilledJobs(t);
                if(room<=0)continue;
                int zone=ZoneOf[lot]-1,at=zonePools[zone];
                while(at!=0&&(pools[at-1].Trade!=trade||pools[at-1].Raise!=raise))at=pools[at-1].Next;
                if(at==0){
                    pools.Add(new PostPool{Zone=zone,Trade=trade,Raise=raise,Next=zonePools[zone]});
                    zonePools[zone]=at=pools.Length;
                }
                var p=pools[at-1];
                p.Lots++;p.Posts+=room;
                pools[at-1]=p;
                lots.Add(new int3(at-1,lot,room));
            }
            int first=0;
            for(int k=0;k<pools.Length;k++){
                var p=pools[k];p.First=first;first+=p.Lots;p.Lots=0;pools[k]=p;
            }
            var posts=new NativeArray<int2>(lots.Length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            for(int k=0;k<lots.Length;k++){
                var p=pools[lots[k].x];
                posts[p.First+p.Lots++]=lots[k].yz;
                pools[lots[k].x]=p;
            }
            return posts;
        }

        NativeArray<int> Seekers(int pending,ref NativeList<SeekerBlock> blocks){
            var plans=Plans.AsSpan();
            var keys=new NativeHashMap<int4,int>(256,Allocator.Temp);
            var found=new NativeList<int2>(256,Allocator.Temp);
            int home=-1,zone=-1,market=0;
            for(int j=0;j<pending;j++){
                int i=Pending[j];
                ref var c=ref plans[i];
                if(c.Home!=home){home=c.Home;zone=HomeZone(home);market=Sites[home].FirstMarket;}
                if(zone<0)continue;
                int slot=i-Sites[home].Start;
                while(market<Markets.Length&&Markets[market].Home==home&&Markets[market].First+Markets[market].Members<=slot)market++;
                bool known=market<Markets.Length&&Markets[market].Home==home&&Markets[market].First<=slot&&
                    Markets[market].First+Markets[market].Members<=Map[home].people;
                int reserve=LaborRules.Reserve(known?Markets[market].Strength:50,c.Career,Day);
                Kind field=c.Career.Field;
                int grade=field==Kind.Empty?0:c.Grade;
                var key=new int4(zone,(int)field,grade,reserve);
                if(!keys.TryGetValue(key,out int b)){
                    b=blocks.Length;keys.Add(key,b);
                    blocks.Add(new SeekerBlock{Zone=zone,Field=field,Grade=grade,Reserve=reserve});
                }
                var block=blocks[b];block.Count++;blocks[b]=block;
                found.Add(new int2(b,i));
            }
            int first=0;
            for(int b=0;b<blocks.Length;b++){
                var block=blocks[b];block.First=first;first+=block.Count;blocks[b]=block;
            }
            var next=new NativeArray<int>(blocks.Length,Allocator.Temp);
            var seekers=new NativeArray<int>(found.Length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            for(int k=0;k<found.Length;k++){
                int b=found[k].x;
                seekers[blocks[b].First+next[b]++]=found[k].y;
            }
            return seekers;
        }

        // A home under construction has no zone. Use the nearest on its street network.
        int HomeZone(int home){
            if(ZoneOf[home]>0)return ZoneOf[home]-1;
            int group=Map[home].group,best=-1,distance=int.MaxValue;
            for(int z=0;group!=0&&z<Zones.Length;z++){
                if(Zones[z].Group!=group)continue;
                int d=Journey.Blocks(home,Zones[z].Anchor,Size);
                if(d<distance){distance=d;best=z;}
            }
            return best;
        }

        // Shortlist the best open posts that are worth the trip.
        void Rank(int b,ref NativeList<SeekerBlock> blocks,in NativeList<PostPool> pools,NativeArray<int> zonePools,
            NativeArray<int> starts,ref NativeList<int3> found,ref NativeList<int3> rows,ref NativeList<int3> row){
            var block=blocks[b];
            int limit=LaborRules.Limit(block.Reserve);
            row.Clear();
            for(int z=0;z<zonePools.Length;z++){
                int minutes=zonePools[z]==0?0:Skim[block.Zone*Zones.Length+z];
                if(minutes==0||minutes>limit)continue;
                for(int at=zonePools[z];at!=0;at=pools[at-1].Next){
                    var p=pools[at-1];
                    if(p.Posts==0)continue;
                    int level=LaborRules.Level(minutes,LaborRules.Bonus(block.Field,block.Grade,p.Trade,p.Raise));
                    if(level<=limit)row.Add(new int3(level,b,at-1));
                }
            }
            block.More=row.Length>Shortlist;
            blocks[b]=block;
            // Only sort locally to truncate an oversized list. The global
            // stable sort already orders all the smaller lists.
            if(block.More)Sort(row,starts,ref found);
            for(int k=0;k<math.min(Shortlist,row.Length);k++){
                var item=block.More?found[k]:row[k];
                item.x=LaborRules.Priority(item.x,row.Length);
                rows.Add(item);
            }
        }

        // Stable counting sort by level.
        static void Sort(in NativeList<int3> rows,NativeArray<int> starts,ref NativeList<int3> result){
            for(int k=0;k<starts.Length;k++)starts[k]=0;
            for(int k=0;k<rows.Length;k++)starts[rows[k].x+1]++;
            for(int k=1;k<starts.Length;k++)starts[k]+=starts[k-1];
            result.ResizeUninitialized(rows.Length);
            for(int k=0;k<rows.Length;k++)result[starts[rows[k].x]++]=rows[k];
        }

        void Fill(int b,int k,ref NativeList<SeekerBlock> blocks,ref NativeList<PostPool> pools,NativeArray<int2> posts,NativeArray<int> seekers){
            var block=blocks[b];var pool=pools[k];
            int count=math.min(block.Left,pool.Posts);
            if(count<=0)return;
            var plans=Plans.AsSpan();
            int group=Zones[pool.Zone].Group;
            uint turn=math.hash(new uint2((uint)Day,(uint)block.First+947u))%(uint)block.Count;
            for(int n=0;n<count;n++){
                int i=seekers[block.First+(int)((turn+block.Placed)%block.Count)];
                ref var c=ref plans[i];
                int at=PickLot(c,pool,posts),work=posts[at].x;
                // The open list and these totals come from the same tiles, so this cannot fail.
                if(!Hire(work,group))break;
                block.Placed++;pool.Posts--;
                c.Work=work;
                Duties[i]=pool.Trade==Kind.Clinic?RetainJob.Clinician:(byte)0;
                c.Career.LayoffDay=c.Career.FormerJob=c.Career.Looked=0;
                c.Career.CompanyRaise=pool.Raise;
                if(posts[at].y>1)posts[at]=new int2(work,posts[at].y-1);
                else posts[at]=posts[pool.First+--pool.Lots];
            }
            blocks[b]=block;pools[k]=pool;
        }

        // Compare a few addresses in the chosen zone by personal taste.
        int PickLot(in Citizen c,in PostPool pool,NativeArray<int2> posts){
            int best=pool.First,cost=int.MaxValue;
            for(int k=0;k<math.min(8,pool.Lots);k++){
                uint draw=math.hash(new uint2((uint)c.Id,(uint)k+113u));
                int at=pool.First+(pool.Lots<=8?k:(int)(draw%(uint)pool.Lots));
                int value=JobChoice.Cost(c,posts[at].x,pool.Trade,pool.Raise,Journey.Distance(c.Home,posts[at].x,Size,Sites,Route));
                if(value<cost){cost=value;best=at;}
            }
            return best;
        }

        // Zero means no route or no advertised opening. Cache the closest
        // recruiting zone once per home zone for this round of browsing.
        internal static int NearbyZone(int home,NativeArray<int> advertised,NativeArray<ushort> minutes){
            int best=-1,shortest=int.MaxValue;
            for(int z=0;z<advertised.Length;z++){
                if(advertised[z]==0)continue;
                int trip=minutes[home*advertised.Length+z];
                if(trip>0&&trip<shortest){best=z;shortest=trip;}
            }
            return best;
        }

        // A few people in work compare a handful of the posts that are left.
        void ChangeJobs(NativeHashSet<int> stranded){
            int first=Next(0,Population,RetainJob.Browser);
            if(first<0)return;
            var advertised=new NativeArray<int>(Zones.Length,Allocator.Temp);
            var nearest=new NativeArray<int>(Zones.Length,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Available(lot,t))continue;
                Kind trade=Catalog.Mixed(t)?Kind.Shops:t.kind;
                if(!Recruiting(lot,trade,out int raise))continue;
                var net=Networks[t.group];
                int slot=net.EmployerStart+net.EmployerCount++;
                Employers[slot]=JobChoice.Pack(lot,trade,raise);
                int z=ZoneOf[lot]-1;
                if(z>=0&&stranded.Contains(t.group)){
                    int previous=advertised[z]-1;
                    if(previous<0||math.hash(new int2(lot,Day))<math.hash(new int2(JobChoice.Lot(Employers[previous]),Day)))
                        advertised[z]=slot+1;
                }
                Networks[t.group]=net;
            }
            var plans=Plans.AsSpan();
            var left=new NativeHashSet<int>(16,Allocator.Temp);
            for(int i=first;i>=0;i=Next(i+1,Population,RetainJob.Browser)){
                ref var c=ref plans[i];
                int group=Map[c.Home].group,old=c.Work;
                var net=Networks[group];
                if(net.EmployerCount==0)continue;
                int best=BestOffer(c,group,net,(uint)Day,old,out int cost,out int blocks);
                // In a large market a citywide sample rarely includes a
                // nearby job. Compare one local lead on the same terms.
                int home=ZoneOf[c.Home]-1;
                if(net.EmployerCount>8&&home>=0&&stranded.Contains(group)){
                    if(nearest[home]==0)nearest[home]=NearbyZone(home,advertised,Skim)+2;
                    int z=nearest[home]-2,slot=z<0?-1:advertised[z]-1;
                    // Engage swaps a filled slot with the last offer. Ignore
                    // a stale lead or one that now belongs to another zone.
                    if(slot>=net.EmployerStart&&slot<net.EmployerStart+net.EmployerCount){
                        int offer=Employers[slot],lot=JobChoice.Lot(offer);
                        if(lot!=old&&ZoneOf[lot]==z+1){
                            int distance=Journey.Distance(c.Home,lot,Size,Sites,Route);
                            int value=JobChoice.Cost(c,lot,JobChoice.Trade(offer),JobChoice.Raise(offer),distance);
                            if(value<cost){best=slot;cost=value;blocks=distance;}
                        }
                    }
                }
                if(best<0)continue;
                var place=Map[old];
                Kind trade=Catalog.Mixed(place)?Kind.Shops:place.kind;
                int pay=JobChoice.Pay(c,trade,c.Career.CompanyRaise);
                int current=Journey.Distance(c.Home,old,Size,Sites,Route);
                if(cost+JobChoice.ClearlyBetter>JobChoice.Cost(c,old,trade,c.Career.CompanyRaise,current))continue;
                int gain=JobChoice.Pay(c,JobChoice.Trade(Employers[best]),JobChoice.Raise(Employers[best]))-pay;
                if(!Engage(ref c,best,group,ref net))continue;
                Leave(old);
                if(Reports.TryGetValue(old,out var former)){former.Resignations++;Reports[old]=former;}
                c.Career.FormerJob=JobChoice.Reason(c,old,gain,current-blocks);
                Duties[i]=Map[c.Work].kind==Kind.Clinic?RetainJob.Clinician:(byte)0;
                left.Add(group);
            }
            // The posts they left are advertised tomorrow, also after a reload.
            if(left.Count>0)for(int i=Next(0,Population,RetainJob.Applicant);i>=0;i=Next(i+1,Population,RetainJob.Applicant)){
                ref var c=ref plans[i];
                if(c.Career.Looked!=Day+1&&left.Contains(Map[c.Home].group))c.Career.Looked=-Day-1;
            }
        }

        // Employers the player staffs by hand do not advertise.
        bool Recruiting(int lot,Kind trade,out int raise){
            raise=0;
            if(!Reports.TryGetValue(lot,out var employer)||employer.Kind!=trade)return true;
            // New owners reopen at base pay, before their report says so.
            if(!employer.Bankrupt&&Catalog.Business(trade))raise=employer.WagePremium;
            return !employer.ManualHiring;
        }

        // Posts stayed open and none was worth the trip. These people look again
        // tomorrow. Remembering that keeps a reloaded day identical.
        void Unplaced(in NativeList<SeekerBlock> blocks,in NativeList<PostPool> pools,NativeArray<int> seekers,NativeHashSet<int> stranded){
            var open=new NativeHashMap<int,int>(16,Allocator.Temp);
            for(int k=0;k<pools.Length;k++)if(pools[k].Posts>0)open[Zones[pools[k].Zone].Group]=1;
            var plans=Plans.AsSpan();
            for(int b=0;b<blocks.Length;b++){
                var block=blocks[b];
                if(block.Left==0||!open.ContainsKey(Zones[block.Zone].Group))continue;
                stranded.Add(Zones[block.Zone].Group);
                for(int n=0;n<block.Count;n++){
                    ref var c=ref plans[seekers[block.First+n]];
                    if(c.Work<0)c.Career.Looked=Day+1;
                }
            }
        }
    }

    // Sum the published schedules by household group and by residence.
    [BurstCompile(CompileSynchronously=true)]
    internal struct GroupLaborJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> Buildings;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<MarketGroup> Markets;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        // Every group belongs to one residence.
        [NativeDisableParallelForRestriction,WriteOnly] public NativeArray<Labor> Groups;
        [WriteOnly] public NativeArray<Labor> Homes;
        public int Day;

        public void Execute(int j){
            Labor home=default;
            int lot=Buildings[j];
            var t=Map[lot];
            if(t.kind==Kind.Homes&&t.people>0){
                var people=People.AsReadOnlySpan();
                int start=Sites[lot].Start,slot=0;
                for(int k=Sites[lot].FirstMarket;k<Markets.Length&&Markets[k].Home==lot;k++){
                    var g=Markets[k];
                    // A partial group has no valid income profile. The price
                    // and load paths already exclude it. Count its remaining
                    // residents at the neutral floor below until regrouping.
                    if(g.First+g.Members>t.people){Groups[k]=default;continue;}
                    // Newcomers form a group when their first accounts close.
                    for(;slot<math.min(g.First,t.people);slot++)home.Include(people[start+slot],50,Day);
                    Labor labor=default;
                    for(;slot<math.min(g.First+g.Members,t.people);slot++)labor.Include(people[start+slot],g.Strength,Day);
                    Groups[k]=labor;
                    home.Add(labor);
                }
                for(;slot<t.people;slot++)home.Include(people[start+slot],50,Day);
            }
            if(t.build==0&&t.power&&t.water&&t.group!=0&&(Catalog.Business(t.kind)||Catalog.Mixed(t)||Catalog.Civic(t))&&
                !(Reports.TryGetValue(lot,out var firm)&&firm.Bankrupt&&firm.ClosedUntil>Day&&!firm.Cleared)){
                home.Posts=Catalog.JobCapacity(t);
                home.Open=math.max(0,home.Posts-Catalog.FilledJobs(t));
            }
            Homes[j]=home;
        }
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct ZoneLaborJob:IJob
    {
        [ReadOnly] public NativeArray<int> Buildings,ZoneOf;
        [ReadOnly] public NativeArray<Labor> Homes;
        [ReadOnly] public NativeArray<Zone> Zones;
        [WriteOnly] public NativeArray<int2> Residences; // Job seekers and monthly pay at every home.
        public NativeList<Labor> Totals; // One for every zone, then the whole city.
        public int Count;

        public void Execute(){
            Totals.Clear();
            Totals.Resize(Zones.Length+1,NativeArrayOptions.ClearMemory);
            Labor city=default;
            for(int j=0;j<Count;j++){
                var h=Homes[j];
                Residences[Buildings[j]]=new int2(h.Seekers,(int)math.min(h.Wages,int.MaxValue));
                if(h.Adults+h.Posts==0)continue;
                city.Add(h);
                int zone=ZoneOf[Buildings[j]]-1;
                if(zone<0)continue;
                var total=Totals[zone];total.Add(h);Totals[zone]=total;
            }
            // Income groups are rated again tonight, so a reload would show
            // another city average. Only groups and zones keep it.
            city.floor=0;
            Totals[Zones.Length]=city;
        }
    }

    public sealed partial class CitySim
    {
        NativeArray<int> workplaces,crews;
        NativeArray<byte> duties;
        NativeArray<Labor> groupLabor,homeLabor;
        NativeList<Labor> zoneLabor;

        // A group whose homes were just demolished has nobody left to count.
        internal Labor GroupLabor(int group)=>map[markets[group].Home].kind==Kind.Homes&&map[markets[group].Home].people>0?groupLabor[group]:default;
        internal int GroupCount=>markets.Length;
        internal MarketGroup GroupAt(int i)=>markets[i];
        internal Labor ZoneLabor(int zone)=>zoneLabor[zone];

        static void Fit<T>(ref NativeArray<T> array,int count) where T:struct{
            if(array.IsCreated&&array.Length>=count)return;
            if(array.IsCreated)array.Dispose();
            array=new NativeArray<T>(math.max(256,count+count/8),Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
        }

        // Carry over everyone whose day needs no coordination, then hire.
        JobHandle ScheduleHiring(EmploymentJob hiring,int buildingCount,JobHandle after){
            Fit(ref workplaces,hiring.Population);
            Fit(ref duties,hiring.Population);
            if(!crews.IsCreated)crews=new NativeArray<int>(map.Length,Allocator.Persistent);
            hiring.Workplaces=workplaces;hiring.Crews=crews;hiring.Duties=duties;
            hiring.ZoneOf=zoneOf;hiring.Zones=zones.AsDeferredJobArray();hiring.Skim=skim.AsDeferredJobArray();
            hiring.Markets=markets.AsArray();
            ulong mask=0;
            foreach(var id in hiring.ParisDeaths)mask|=1UL<<(id&63);
            hiring.Opening=true;
            var open=MidnightProbe.Lap(hiring.Schedule(after),"openings");
            var retained=new RetainJob{
                ParisDeaths=hiring.ParisDeaths,ParisMask=mask,
                Reports=reports,Old=residents,Plans=plans,Map=map,Sites=sites,Buildings=buildings,HiringLimits=queue,Raises=employers,
                Offers=regionalOffers,Workplaces=workplaces,Crews=crews,Duties=duties,OldCount=living,Day=hiring.Day,
                Stable=hiring.Stable,Advance=hiring.Advance,Keep=hiring.Keep
            }.Schedule(buildingCount,16,open);
            retained=MidnightProbe.Lap(retained,"retain");
            hiring.Opening=false;
            var hired=hiring.Schedule(retained);
            return new EnrollJob{Plans=plans,Workplaces=workplaces,Duties=duties}.Schedule(hiring.Population,4096,hired);
        }

        JobHandle SumLabor(int day,int buildingCount,JobHandle after){
            Fit(ref groupLabor,markets.Length);
            Fit(ref homeLabor,buildingCount);
            if(!zoneLabor.IsCreated)zoneLabor=new NativeList<Labor>(Allocator.Persistent);
            var groups=new GroupLaborJob{Buildings=buildings,Map=map,Sites=sites,People=residents,Markets=markets.AsArray(),
                Reports=reports,Groups=groupLabor,Homes=homeLabor,Day=day}.Schedule(buildingCount,16,after);
            return new ZoneLaborJob{Buildings=buildings,ZoneOf=zoneOf,Homes=homeLabor,Zones=zones.AsDeferredJobArray(),
                Totals=zoneLabor,Residences=homeEconomy,Count=buildingCount}.Schedule(groups);
        }

        void PublishLabor(){
            var s=stats[0];s.Labor=zoneLabor[zoneLabor.Length-1];stats[0]=s;
        }

        void DisposeLabor(){
            if(workplaces.IsCreated){workplaces.Dispose();duties.Dispose();crews.Dispose();}
            if(groupLabor.IsCreated){groupLabor.Dispose();homeLabor.Dispose();zoneLabor.Dispose();}
        }
    }
}
