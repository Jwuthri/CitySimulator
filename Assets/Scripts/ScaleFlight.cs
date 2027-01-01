using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    // Wall-clock slices of one accelerated live midnight. Enabled only by
    // the dense player test. Keep logging and validation outside the samples.
    static class MidnightProbe
    {
        internal static bool Active,Daylight;
        // Join every simulation stage to attribute its cost. Benchmarks only.
        internal static bool Stages;
        internal static Unity.Jobs.JobHandle Lap(Unity.Jobs.JobHandle work,string part){
            if(Stages){work.Complete();Mark(part);}
            return work;
        }
        static double prior,slowestPoll,slowestReplay;
        internal static double lastPoll,lastReplay;
        internal static void Frame(double start,double pollEnd){
            if(!Active)return;
            lastPoll=(pollEnd-start)*1000;
            lastReplay=(Time.realtimeSinceStartupAsDouble-pollEnd)*1000;
            slowestPoll=Math.Max(slowestPoll,lastPoll);
            slowestReplay=Math.Max(slowestReplay,lastReplay);
        }
        static readonly System.Text.StringBuilder parts=new System.Text.StringBuilder();
        internal static void Begin(){
            parts.Clear();Active=true;slowestPoll=slowestReplay=0;prior=Time.realtimeSinceStartupAsDouble;
        }
        internal static void Mark(string part){
            if(!Active)return;
            double now=Time.realtimeSinceStartupAsDouble;
            parts.Append($" {part}={(now-prior)*1000:F1}");prior=now;
        }
        // These are subdivisions of accountsWait. Only the main thread
        // formats them, after joining the completed simulation worker.
        internal static void Worker(long ledger,long visits){
            if(!Active)return;
            double ms=1000.0/System.Diagnostics.Stopwatch.Frequency;
            parts.Append($" housingWork={ledger*ms:F1} visitWork={visits*ms:F1}");
        }
        internal static string End(){
            Active=false;
            if(slowestPoll>0)parts.Append($" pollMax={slowestPoll:F1} replayMax={slowestReplay:F1}");
            return parts.ToString();
        }
    }

    public sealed partial class CitySim
    {
        // A destructive fixture, only on an unsaved, newly generated scale city.
        internal void AuditLodging(){
            var people=new System.Collections.Generic.List<Evacuation>();
            int affected=0;
            for(int j=0;j<BuildingCount&&affected<180;j++){
                int id=BuildingId(j);
                if(Tiles[id].kind!=Kind.Homes||Tiles[id].people==0)continue;
                var q=Property(id);
                if(q.Households==0)continue;
                var t=Tiles[id];t.condition.damage=50;Tiles[id]=map[id]=t;
                affected++;
                for(int k=0;k<q.Households;k++){
                    var h=households[q.Start+k];
                    people.Add(new Evacuation{home=id,household=h.Id,shelter=true,host=id,members=h.Members});
                }
            }
            if(affected!=180)throw new InvalidOperationException("Not enough occupied homes");
            State.evacuees=people.ToArray();
            var beds=new int[Tiles.Length];
            for(int pass=0;pass<2;pass++){
                var before=State.evacuees;
                for(int i=0;i<Tiles.Length;i++)beds[i]=Tiles[i].condition.guestBeds;
                var clock=System.Diagnostics.Stopwatch.StartNew();
                CheckLodging(true,true);
                long plain=clock.ElapsedMilliseconds;
                var expected=State.evacuees;
                var held=new int[Tiles.Length];
                for(int i=0;i<Tiles.Length;i++){
                    held[i]=Tiles[i].condition.guestBeds;
                    if(held[i]==beds[i])continue;
                    var t=Tiles[i];t.condition.guestBeds=beds[i];Tiles[i]=map[i]=t;
                }
                State.evacuees=before;
                clock.Restart();
                int batches=1;
                using(var sliced=LodgingPass(true))while(sliced.MoveNext())batches++;
                long fast=clock.ElapsedMilliseconds;
                if(expected.Length!=State.evacuees.Length)throw new InvalidOperationException("Missing evacuees");
                for(int i=0;i<expected.Length;i++)
                    if(!expected[i].Equals(State.evacuees[i]))throw new InvalidOperationException("Different host at "+i);
                for(int i=0;i<Tiles.Length;i++)
                    if(Tiles[i].condition.guestBeds!=held[i])throw new InvalidOperationException("Guest bed count at "+i);
                Debug.Log($"Lodging pass={pass} displaced={State.displacedPeople} families={expected.Length} sheltered={State.sheltered} referenceMs={plain} indexedMs={fast} batches={batches}");
                // Some buildings are repaired. The rest can take the beds
                // their former neighbors release during the very same pass.
                if(pass==0)foreach(var stay in expected)if((stay.home&1)==0){
                    var t=Tiles[stay.home];t.condition.damage=0;Tiles[stay.home]=map[stay.home]=t;
                }
            }
        }

        internal void AuditGrowth(bool final=false){
            var labor=Stats.Labor;
            var pipeline=Pipeline;
            if(Stats.wasteDemand!=pipeline.demand||Stats.wasteCapacity!=pipeline.capacity)
                throw new InvalidOperationException("Utility warning differs from construction survey");
            Debug.Log($"Labor day={State.Day} seekers={labor.Seekers} resting={labor.Resting} distant={labor.OutOfReach} openings={labor.Open} trained={labor.Grades.y} senior={labor.Grades.z} wages={labor.Wages}");
            Debug.Log($"Competition day={State.Day} exits={competitiveExits} displaced={competitiveLayoffs}");
            int homes=0,lowMood=0,pressure=0,unserved=0,closed=0,open=0,loss=0;
            long stressSum=0,moodSum=0;
            var groups=new[]{Kind.Shops,Kind.Industry,Kind.Offices};
            int suspended=0,viable=0,popular=0,unpopular=0;
            int retailRentLoss=0,retailOperatingLoss=0,retailVacant=0;
            long retailRent=0;
            int idleSpace=0,viableSpace=0,repeatPosts=0,underused=0,staffed=0;
            var jobs=new int[3];var filled=new int[3];var shut=new int[3];var sales=new long[3];var bills=new long[3];var costs=new long[3];
            for(int j=0;j<BuildingCount;j++){
                int i=BuildingId(j);ref var t=ref Tiles[i];
                if(t.kind==Kind.Homes){
                    int cap=Catalog.Capacity(t);
                    homes+=cap;
                    moodSum+=sites[i].BaseMood*(long)cap;stressSum+=stress[i]*(long)cap;
                    int baseFill=Math.Clamp(sites[i].BaseMood+25,0,100);
                    lowMood+=cap*(100-baseFill)/100;
                    pressure+=cap*(baseFill-Math.Clamp(sites[i].BaseMood+25-stress[i],0,100))/100;
                    if(!t.power||!t.water||!t.connected)unserved+=cap;
                }
                var r=Report(i);
                int g=Array.IndexOf(groups,r.Kind);
                if(g<0)continue;
                if(Catalog.Business(t.kind)){
                    idleSpace+=t.condition.closed;
                    if(!r.Bankrupt&&r.LastMonth.Profit>0&&r.Crew.Vacancies==0)viableSpace+=t.condition.closed;
                }
                if(r.Bankrupt&&r.FailedAgain)repeatPosts+=r.Crew.Positions;
                if(!r.Bankrupt&&r.Crew.Vacancies==0){
                    staffed+=r.Crew.Positions;
                    if(r.Demand<r.ServiceLimit&&r.Today.Profit<0)underused+=r.Crew.Positions;
                }
                int held=t.condition.suspended;
                suspended+=held;
                if(r.LastMonth.Profit>0&&!r.Bankrupt)viable+=held;
                if(r.Appeal>=20)popular+=held;
                if(r.Appeal<=-20)unpopular+=held;
                jobs[g]+=r.Crew.Positions;filled[g]+=r.Crew.Hired;
                if(r.Bankrupt){shut[g]+=r.Crew.Positions;closed++;continue;}
                if(r.Kind==Kind.Shops){
                    retailRent+=r.Rent;retailVacant+=r.Crew.Vacancies;
                    if(r.LastMonth.Profit<0){
                        if(r.LastMonth.Profit+(long)r.Rent*r.LastMonth.Days>0)retailRentLoss+=r.Crew.Hired;
                        else retailOperatingLoss+=r.Crew.Hired;
                    }
                }
                open++;if(r.Today.Profit<0)loss++;
                sales[g]+=r.Today.Revenue;bills[g]+=r.GoodsBill;costs[g]+=r.DailyCosts;
            }
            Debug.Log($"Retail day={State.Day} rent={retailRent} workersInRentLoss={retailRentLoss} workersInOperatingLoss={retailOperatingLoss} vacancies={retailVacant}");
            Debug.Log($"Premises day={State.Day} withdrawn={idleSpace} profitableFull={viableSpace} repeatFailure={repeatPosts} staffed={staffed} lossWithSpareCapacity={underused}");
            int waiting=0,patients=0,visits=0,carry=0,delayed=0;
            int overdue=0,routine=0,urgent=0,critical=0,unstaffed=0,maxWait=0;
            var backlog=new System.Collections.Generic.Dictionary<int,int>();
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(c.ClinicAddress>0){
                    visits++;
                    if(c.Visit.Call<0)carry++;
                    if(c.Visit.Start==Visit.Pending){
                        delayed++;
                        if(c.Visit.Call<0){
                            if(c.Visit.Call<=-1440)overdue++;
                            maxWait=Math.Max(maxWait,-c.Visit.Call);
                            if(c.Visit.Emergency)critical++;
                            else if(c.Visit.Priority==Acuity.Urgent)urgent++;
                            else routine++;
                            if(Tiles[c.ClinicLot].jobs==0)unstaffed++;
                            backlog.TryGetValue(c.ClinicLot,out int size);
                            backlog[c.ClinicLot]=size+1;
                        }
                    }
                }
                if(!c.SeekingWork)continue;
                if(c.Career.SearchDay>State.Day)waiting++;
                else if(c.ClinicAddress>0)patients++;
            }
            int worst=-1,worstSize=0;
            foreach(var pair in backlog)if(pair.Value>worstSize){worst=pair.Key;worstSize=pair.Value;}
            Debug.Log($"Care day={State.Day} routine={routine} urgent={urgent} critical={critical} overdue={overdue} oldestMin={maxWait} unstaffed={unstaffed} clinics={backlog.Count} worst={worst} size={worstSize} staff={(worst>=0?Tiles[worst].jobs:0)}");
            Debug.Log($"Finances day={State.Day} treasury={State.Money} reserve={State.Reserve} debt={State.Debt} rent={Market.AverageRent} price={Market.AveragePrice} income={Market.AverageIncome} savings={Market.AverageSavings} equity={Market.AverageEquity} burdened={Market.Burdened} households={Market.Households} homeless={Market.Homeless}");
            if(final||State.Day%30==0){
                int rent=0,arrears=0,insufficient=0,deposit=0,unplaced=0;
                foreach(ref readonly var h in Ledger){
                    if(!h.Homeless)continue;
                    rent++;
                    if(h.Unit<=0)unplaced++;
                    else if(h.Arrears>0)arrears++;
                    else if(5L*(h.NetIncome-h.Essentials-h.Transport)<2L*h.Rent)insufficient++;
                    else deposit++;
                }
                Debug.Log($"Lease audit day={State.Day} temporary={rent} noUnit={unplaced} arrears={arrears} lowBudget={insufficient} other={deposit}");
            }
            var market=Stats.Groups;
            Debug.Log($"Market day={State.Day} groups={market.Count} residents={market.People} low={market.Residents.x} middle={market.Residents.y} high={market.Residents.z} spending={market.Spending}%");
            Debug.Log($"Hiring day={State.Day} suspended={suspended} profitable={viable} highAppeal={popular} lowAppeal={unpopular}");
            Debug.Log($"Economy day={State.Day} pop={Stats.Population} employed={Stats.Employed} jobless={Stats.seekingToday} jobs={Stats.Jobs} homes={homes} unserved={unserved} mood={moodSum/(double)Math.Max(1,homes):F1} stress={stressSum/(double)Math.Max(1,homes):F1} moodGap={lowMood} stressGap={pressure} firms={open} losses={loss} shut={closed} frozen={State.frozenJobs} orders={State.economy.Orders} searchWait={waiting} clinic={patients} visits={visits} carry={carry} pending={delayed}");
            for(int g=0;g<3;g++)Debug.Log($"Sector day={State.Day} kind={groups[g]} posts={jobs[g]} filled={filled[g]} closed={shut[g]} sales={sales[g]} stock={bills[g]} costs={costs[g]} profit={sales[g]-bills[g]-costs[g]}");
        }
    }
    public sealed partial class Mayor
    {
        static int ScaleTarget
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                return Array.IndexOf(args,"-haven5000")>=0?5000000:
                       Array.IndexOf(args,"-haven1000")>=0?1000000:
                       Array.IndexOf(args,"-haven500")>=0?500000:
                       Array.IndexOf(args,"-haven250")>=0?250000:0;
            }
        }

        IEnumerator ScaleFlight()
        {
            var run=RunScale(ScaleTarget);
            while(true){
                try{if(!run.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);Application.Quit(1);break;}
                yield return run.Current;
            }
        }

        // Recount actual individuals at each address independently of the
        // ledger. Keep these scans and ticket checks outside the timed samples.
        void CheckScaleCensus()
        {
            var ids=new bool[wallet.NextCitizen];
            int people=0,workers=0,students=0;
            for(int i=0;i<tiles.Length;i++){
                var t=tiles[i];
                if(t.kind!=Kind.Homes||t.lotParent!=0)continue;
                for(int slot=0;slot<t.people;slot++){
                    if(!sim.TryResident(i,slot,out var c)||c.Home!=i||c.Id<=0||c.Id>=ids.Length||ids[c.Id])
                        throw new InvalidOperationException($"Invalid resident at {i}, slot {slot}");
                    ids[c.Id]=true;
                    people++;
                    if(c.Work>=0)workers++;
                    if(c.School>=0)students++;
                }
            }
            var s=sim.Stats;
            if(people!=s.Population||people!=s.Children+s.Adults+s.Seniors||workers!=s.Employed||students!=s.Students)
                throw new InvalidOperationException($"Census mismatch at day {wallet.Day}, residents {people}, workers {workers}, students {students}");
        }

        // Slow, independent resident-by-resident reference. Never include
        // this verification pass in the month-end or frame timings.
        void CheckMonthlyRolls(){
            var v=wallet.civic;
            var stats=sim.Stats;
            var wards=new int[4];var votes=new int[4];
            int jobless=0,workers=0,total=0;
            // Rebuild penalties independently from damage on every title,
            // including workplaces without registered residents.
            var penalty=new int[4];
            for(int id=0;id<tiles.Length;id++){
                ref var site=ref tiles[id];
                if(site.lotParent!=0||site.condition.damage<=0||site.kind==Kind.Empty||site.kind==Kind.Road)continue;
                int district=(id%Grid.N>=v.centerX?1:0)+(id/Grid.N>=v.centerZ?2:0);
                penalty[district]=Math.Min(10,penalty[district]+CivicLife.FireConcern(site.condition));
            }
            TaxBands basis=default;
            for(int id=0;id<tiles.Length;id++){
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Homes||t.lotParent!=0||t.people==0)continue;
                int ward=(id%Grid.N>=v.centerX?1:0)+(id/Grid.N>=v.centerZ?2:0);
                int local=wallet.compact.WardEffect(wallet.Day,ward)+(stats.Happiness+t.mood)/2+(t.park?3:-3)
                    -penalty[ward]-sim.UnrestAt(id)-t.condition.damage/4-(t.power&&t.water?0:15);
                for(int i=0;i<t.people;i++){
                    if(!sim.TryResident(id,i,out var c))throw new InvalidOperationException("Missing voter");
                    if(c.SeekingWork)jobless++;
                    if(c.SeekingWork||c.HasJob)workers++;
                    wards[ward]++;
                    int vote=Math.Clamp(local-(c.SeekingWork?18:0)-(c.Commute>45?6:0),0,100);
                    votes[ward]+=vote;total+=vote;
                    basis[c.IncomeTier-1]+=Catalog.TaxYield(t);
                }
            }
            for(int w=0;w<4;w++)
                if(penalty[w]!=v.firePenalty[w]||wards[w]!=v.population[w]||votes[w]/Math.Max(1,wards[w])!=v.support[w])
                    throw new InvalidOperationException($"Ward poll mismatch {w} day={wallet.Day} fire={penalty[w]}/{v.firePenalty[w]} residents={wards[w]}/{v.population[w]} support={votes[w]/Math.Max(1,wards[w])}/{v.support[w]}");
            var tax=basis.Collect(wallet.Rates);
            if(total/stats.Population!=v.approval||v.unemployed!=jobless||v.workforce!=workers||
               tax.Low!=stats.Taxes.Low||tax.Middle!=stats.Taxes.Middle||tax.High!=stats.Taxes.High)
                throw new InvalidOperationException("Monthly tax or poll mismatch");
        }

        IEnumerator ScaleSaves(){
            if(!diagnostic)throw new InvalidOperationException("QA saves only");
            FinishSave();FinishMidnight();
            string prior=branch;
            branch="Scale"+Guid.NewGuid().ToString("N");
            string manual=FileName(),automatic=FileName(true);
            // Include resident identities and addresses, independently of account totals.
            long Roster(){
                long value=0;
                for(int i=0;i<tiles.Length;i++){
                    if(tiles[i].kind!=Kind.Homes||tiles[i].lotParent!=0)continue;
                    for(int j=0;j<tiles[i].people;j++){
                        if(!sim.TryResident(i,j,out var c))throw new InvalidOperationException("Missing resident");
                        value=unchecked(value*1000003+c.Id*31L+i);
                    }
                }
                return value;
            }
            // Loading must not appraise homes again in the middle of a month.
            long Homes(){
                long value=0;
                for(int i=0;i<tiles.Length;i++){
                    var p=sim.Property(i);
                    value=unchecked((value*1000003+p.Price)*1000003+p.Rent);
                }
                return value;
            }
            (int day,long cash,int pop,int jobs,long roster,long homes) Stamp()=>
                (wallet.Day,wallet.Money,sim.Stats.Population,sim.Stats.Employed,Roster(),Homes());
            var timer=new System.Diagnostics.Stopwatch();
            void Restore(string path,(int day,long cash,int pop,int jobs,long roster,long homes) stamp){
                if(!File.Exists(path+".preview"))throw new InvalidOperationException("Missing save card");
                timer.Restart();
                var restored=ReadSave(path);
                long decode=timer.ElapsedMilliseconds;
                MidnightProbe.Begin();
                Begin(false,restored);rate=0;
                long ms=timer.ElapsedMilliseconds;
                MidnightProbe.Mark("ready");
                Debug.Log("Restore work"+MidnightProbe.End());
                Debug.Log($"Restore stages decode={decode} ms rebuild={ms-decode} ms");
                view.CheckLoadedView();
                Debug.Log($"Restore camera ready day={wallet.Day} offscreen={view.PendingViewBlocks}");
                var actual=Stamp();
                Debug.Log($"Scale reload day={wallet.Day} bytes={new FileInfo(path).Length} ms={ms} pop={sim.Stats.Population} workers={sim.Stats.Employed} tickets={passengers.Count}");
                if(actual!=stamp)throw new InvalidOperationException($"Save state {actual} expected {stamp}");
                CheckScaleCensus();
                if(passengers.Count<=0||!CheckRideSeats())throw new InvalidOperationException("Restored seats");
            }
            try{
                var first=Stamp();
                timer.Restart();
                if(!Save(true,true)||saveCapture==null)throw new InvalidOperationException("Streamed autosave start");
                long start=timer.ElapsedMilliseconds,peak=start;
                int frames=0;
                while(midnightPending){
                    long before=timer.ElapsedMilliseconds;
                    yield return null;
                    frames++;peak=Math.Max(peak,timer.ElapsedMilliseconds-before);
                }
                Debug.Log($"Scale autosave capture main={start} ms total={timer.ElapsedMilliseconds} ms frames={frames} peak={peak} ms");
                localTime=23;rate=3;TickClock(1f/64,true);rate=0;
                do{yield return null;}while(midnightPending||saveTask!=null&&!saveTask.IsCompleted);
                FinishSave();
                Debug.Log($"Scale autosave complete ms={timer.ElapsedMilliseconds} writeMs={saveWriteMilliseconds}");
                var second=Stamp();
                if(second.day!=first.day+1)throw new InvalidOperationException("Autosave overlap");
                timer.Restart();
                if(!Save(false,true)||saveCapture==null)throw new InvalidOperationException("Streamed manual save");
                long foreground=timer.ElapsedMilliseconds;
                while(midnightPending||saveTask!=null&&!saveTask.IsCompleted)yield return null;
                FinishSave();
                if(lastAutomatic)throw new InvalidOperationException("Manual slot marked automatic");
                Debug.Log($"Scale manual save main={foreground} ms total={timer.ElapsedMilliseconds} ms writeMs={saveWriteMilliseconds}");
                Begin(false,Crossbay());rate=0;
                yield return null;
                if(sim.Stats.Population==second.pop)throw new InvalidOperationException("City switch");
                Restore(automatic,first);
                yield return null;
                Restore(manual,second);
                yield return null;
                fastDays=true;localTime=23;rate=3;TickClock(1f/64,true);rate=0;
                do{yield return null;}while(midnightPending);
                CheckScaleCensus();
                if(wallet.Day!=second.day+1||!CheckRideSeats())throw new InvalidOperationException("Restored clock");
                traffic.CheckVisitBatches();
                // Time completion separately from the first playable view.
                int outstanding=view.PendingViewBlocks;
                timer.Restart();
                view.Rebuild(true);
                view.CheckLoadedView();
                if(view.PendingViewBlocks!=0)throw new InvalidOperationException("Deferred district mesh");
                Debug.Log($"Restore offscreen completion blocks={outstanding} ms={timer.ElapsedMilliseconds}");
                Debug.Log($"Scale saves passed day={wallet.Day}");
            }finally{
                FinishSave();branch=prior;
                foreach(var path in new[]{manual,automatic})
                    foreach(var suffix in new[]{"",".preview",".tmp",".bak"})File.Delete(path+suffix);
            }
        }

        IEnumerator RunScale(int target)
        {
            rate=0;fastDays=false;quick=true;view.quality=false;QualitySettings.antiAliasing=2;
            var opening=sim.Stats;
            long openingMiB=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/(1024*1024);
            Debug.Log($"Scale ready {target} at {Time.realtimeSinceStartupAsDouble:F2} s since startup, {openingMiB} MiB Unity allocated");
            Debug.Log($"Scale start {opening.Population} residents, {opening.Employed} workers, {opening.BusRiders} bus commuters, {opening.MetroRiders} metro commuters, {sim.Market.Households} households, {opening.Unserved} unserved, {opening.Disconnected} isolated");
            if(opening.Population!=target||opening.Employed<=0||opening.BusRiders<=0||
               opening.MetroRiders<=0||sim.Market.Households<=0||opening.Unserved!=0||opening.Disconnected!=0)
                throw new InvalidOperationException($"Scale {target} opening city failed");
            CheckScaleCensus();

            bool monthly=Array.IndexOf(Environment.GetCommandLineArgs(),"-charterScale")>=0;
            if(monthly){
                sim.SignCharter();
                if(!sim.TryScheduled(0,out var person,out _))throw new InvalidOperationException("No family");
                sim.TrackLine(person);
            }
            var center=focus;
            rate=1;localTime=7.92f;
            tilt=43;angle=-27;distance=395;PlaceCamera();
            for(int i=0;i<40;i++)yield return null;
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"-lodgingQA")>=0){
                sim.AuditLodging();
                Debug.Log("Lodging checks passed");
                Application.Quit(0);yield break;
            }
            if(Array.IndexOf(args,"-standing")>=0){
                yield return Standing(target);
                Application.Quit();yield break;
            }
            int soak=Array.IndexOf(args,"-midnightDays");
            if(soak>=0){
                int days=int.Parse(args[soak+1]);
                if(days<1||!streamDays||!monthly)throw new InvalidOperationException("Soak needs charter and streaming");
                rate=0;fastDays=true;FinishMidnight();
                sim.AuditGrowth();
                int firstDay=wallet.Day,priorDays=streamedDays;
                var samplesMs=new System.Collections.Generic.List<double>();
                bool throughDay=Array.IndexOf(args,"-throughDay")>=0;
                var daylight=new System.Collections.Generic.List<double>();
                double max=0,elapsed=0;int over=0;
                for(int i=0;i<days;i++){
                    // One render between nights excludes logging and periodic
                    // full-census cross-checks from the interval distribution.
                    yield return null;
                    if(throughDay&&i>0){
                        // Let the player update streets, the sun, response
                        // routes and transit at seven times between nights.
                        cycle=true;
                        for(int j=0;j<7;j++){
                            MidnightProbe.Begin();MidnightProbe.Daylight=true;
                            double prior=Time.realtimeSinceStartupAsDouble;
                            rate=3;TickClock(1f/64,true);rate=0;
                            float pan=(i*7+j)*.018f;
                            focus=center+new Vector3(Mathf.Sin(pan)*215,0,Mathf.Cos(pan)*182);
                            angle=-27+33*Mathf.Sin(pan);PlaceCamera();MidnightProbe.Mark("clockCamera");
                            double step=0;
                            do{
                                yield return null;
                                double now=Time.realtimeSinceStartupAsDouble;
                                double interval=(now-prior)*1000;
                                daylight.Add(interval);step=Math.Max(step,interval);prior=now;
                            }while(midnightPending);
                            string details=MidnightProbe.End();MidnightProbe.Daylight=false;
                            if(step>33||i==1)Debug.Log($"Daylight day={wallet.Day} hour={cityHours} ms={step:F1}"+details);
                        }
                        if(cityHours!=23||midnightPending)throw new InvalidOperationException("Daylight clock drift");
                    }
                    int begin=wallet.Day,visible=replayedFrames;
                    double since=Time.realtimeSinceStartupAsDouble,peak=0;
                    int slow=0,intervalIndex=0,peakFrame=0,peakGC=0,slowGC=0;
                    double peakPoll=0,peakReplay=0;
                    MidnightProbe.Begin();
                    localTime=23;rate=3;TickClock(1f/64,true);rate=0;
                    do{
                        MidnightProbe.lastPoll=MidnightProbe.lastReplay=0;
                        int collections=GC.CollectionCount(0);
                        double a=Time.realtimeSinceStartupAsDouble;
                        yield return null;
                        double ms=(Time.realtimeSinceStartupAsDouble-a)*1000;
                        int collected=GC.CollectionCount(0)-collections;
                        intervalIndex++;
                        if(ms>peak){
                            peak=ms;peakFrame=intervalIndex;
                            peakGC=collected;
                            peakPoll=MidnightProbe.lastPoll;peakReplay=MidnightProbe.lastReplay;
                        }
                        samplesMs.Add(ms);
                        if(ms>=100){slow++;if(collected>0)slowGC++;}
                    }while(midnightPending);
                    MidnightProbe.Mark("draw");
                    string trace=MidnightProbe.End()+$" peakFrame={peakFrame} peakPoll={peakPoll:F1} peakReplay={peakReplay:F1} peakGC={peakGC} slowGC={slowGC}";
                    double duration=(Time.realtimeSinceStartupAsDouble-since)*1000;
                    elapsed+=duration;max=Math.Max(max,peak);over+=slow;
                    Debug.Log($"Night day={wallet.Day} peak={peak:F1} over={slow} frames={replayedFrames-visible} total={duration:F1} pop={sim.Stats.Population} jobs={sim.Stats.Employed} cash={wallet.Money} tickets={passengers.Count} missed={passengers.Unassigned}"+trace);
                    if(wallet.Day!=begin+1||cityHours!=2||midnightRequested||streamedDays-priorDays!=i+1||wallet.Insolvent)
                        throw new InvalidOperationException("Midnight clock or solvency failure");
                    if(wallet.Day<=5||wallet.Day%(days>365?30:5)==0||wallet.Day==31||i==days-1){
                        sim.AuditGrowth(i==days-1);
                        for(int k=0;k<passengers.lines.Length;k++){
                            var line=passengers.lines[k];
                            if(line==null)continue;
                            int missed=passengers.unassignedLine[k];
                            if(missed==0&&wallet.Day!=1)continue;
                            int outbound=0,returning=0,connections=0;
                            for(int t=0;t<passengers.Count;t++){
                                var trip=passengers.Get(t);
                                if(trip.network!=k||trip.seat>=0)continue;
                                if(trip.back)returning++;else outbound++;
                                if(trip.more||trip.second)connections++;
                            }
                            Debug.Log($"Capacity day={wallet.Day} line={k} fleet={line.fleet} seats={line.seats} missed={missed} outbound={outbound} return={returning} transfer={connections}");
                        }
                    }
                    if(wallet.Day%30==0){
                        CheckMonthlyRolls();
                        if(wallet.charter.Running&&wallet.charter.stamp!=wallet.Day)throw new InvalidOperationException("Skipped review");
                    }
                    if(wallet.Day%30==0||i==days-1){
                        CheckScaleCensus();
                        if(passengers.Count<=0||!CheckRideSeats())throw new InvalidOperationException("Overnight bookings");
                        Debug.Log($"Night verified day {wallet.Day} approval {wallet.civic.approval} memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MiB");
                    }
                }
                if(daylight.Count!=0){
                    daylight.Sort();int count=daylight.Count;
                    Debug.Log($"Night daylight samples {count} p95 {daylight[(int)Math.Ceiling(count*.95)-1]:F1} p99 {daylight[(int)Math.Ceiling(count*.99)-1]:F1} max {daylight[^1]:F1} over100 {daylight.FindAll(v=>v>=100).Count}");
                }
                samplesMs.Sort();int length=samplesMs.Count;
                Debug.Log($"Night summary start {firstDay} days {days} mean {elapsed/days:F1} ms intervals {length} p95 {samplesMs[(int)Math.Ceiling(length*.95)-1]:F1} p99 {samplesMs[(int)Math.Ceiling(length*.99)-1]:F1} max {max:F1} over100 {over}");
                if(Array.IndexOf(args,"-scaleSaves")>=0){
                    var check=ScaleSaves();
                    while(check.MoveNext())yield return check.Current;
                }
                Debug.Log("Scale finished");Application.Quit();yield break;
            }
            const int n=240;
            var frames=new float[n];
            double start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<n;i++){
                float u=(i+1)*Mathf.PI*2/n;
                focus=center+new Vector3(Mathf.Sin(u)*365,0,Mathf.Sin(2*u)*108);
                distance=395-315*Mathf.Sin(2*u);
                angle=-27+27*Mathf.Sin(u);
                PlaceCamera();yield return null;
                frames[i]=Time.unscaledDeltaTime*1000;
            }
            double fps=n/(Time.realtimeSinceStartupAsDouble-start);
            Array.Sort(frames);
            Debug.Log($"Scale camera {target} Fast {cam.pixelWidth}x{cam.pixelHeight} {fps:F1} FPS, p95 {frames[227]:F1} ms, p99 {frames[237]:F1} ms, max {frames[n-1]:F1} ms");

            rate=0;fastDays=true;
            FinishMidnight();
            const int samples=20,warmup=3;
            var times=new double[samples];
            int first=wallet.Day;
            for(int k=-warmup;k<samples;k++){
                start=Time.realtimeSinceStartupAsDouble;
                AdvanceCityDay();
                traffic.EnsureDay(FastRouteRevision);
                if(k>=0)times[k]=(Time.realtimeSinceStartupAsDouble-start)*1000;
                if(wallet.Day!=first+k+warmup+1)throw new InvalidOperationException("Scale day counter skipped");
                yield return null;
            }
            Array.Sort(times);
            long mib=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/(1024*1024);
            Debug.Log($"Scale days {target} synchronous {samples} days median {(times[9]+times[10])*.5:F2} ms, p95 {times[18]:F2} ms, max {times[19]:F2} ms, Unity allocated {mib} MiB, {sim.Stats.Population} residents, {sim.Stats.Employed} workers, {passengers.Count} tickets");
            CheckScaleCensus();
            if(sim.Stats.Population<target*8/10||passengers.Count<=0||!CheckRideSeats())
                throw new InvalidOperationException($"Scale {target} final city failed");
            if(monthly){
                while((wallet.Day+1)%30!=0){
                    int today=wallet.Day;
                    AdvanceCityDay();traffic.EnsureDay(FastRouteRevision);
                    if(wallet.Day!=today+1)throw new InvalidOperationException("Stalled before close");
                    yield return null;
                }
                start=Time.realtimeSinceStartupAsDouble;
                AdvanceCityDay();traffic.EnsureDay(FastRouteRevision);
                double close=(Time.realtimeSinceStartupAsDouble-start)*1000;
                if(wallet.charter.stamp!=wallet.Day||wallet.Day%30!=0||wallet.lineage?.Length!=1)
                    throw new InvalidOperationException("Missing charter or family close");
                CheckMonthlyRolls();CheckScaleCensus();
                Debug.Log($"Scale review {target} day {wallet.Day} {close:F2} ms, {sim.Stats.Population} residents, approval {wallet.civic.approval}%, exact ward and income totals, chapter {wallet.charter.chapter}");
            }
            // Also exercise the live clock. The synchronous samples above
            // report throughput, while this measures a rendered transition.
            if(streamDays){
                // Flush the frame with the independent recount before timing
                // render-to-render intervals across three live midnights.
                yield return null;
                int prior=streamedDays,replay=replayedFrames,day=wallet.Day;
                double worst=0;int stalls=0,intervals=0;
                start=Time.realtimeSinceStartupAsDouble;
                for(int i=1;i<=3;i++){
                    localTime=23;rate=3;
                    TickClock(1f/64,true);
                    rate=0;
                    do{
                        double frame=Time.realtimeSinceStartupAsDouble;
                        yield return null;
                        double ms=(Time.realtimeSinceStartupAsDouble-frame)*1000;
                        worst=Math.Max(worst,ms);intervals++;
                        if(ms>=100)stalls++;
                    }while(midnightPending);
                    if(wallet.Day!=day+i||cityHours!=2||midnightRequested)
                        throw new InvalidOperationException("Scale overnight clock drift");
                }
                if(streamedDays-prior!=3||!CheckRideSeats())throw new InvalidOperationException("Scale overnight reservations");
                Debug.Log($"Scale overnight {target} three midnights, {replayedFrames-replay} intermediate frames, {Time.realtimeSinceStartupAsDouble-start:F2} s including seat checks, max interval {worst:F1} ms, {stalls}/{intervals} over 100 ms");
                CheckScaleCensus();
            }
            Application.targetFrameRate=-1;
            yield return new WaitForSecondsRealtime(.25f);
            Debug.Log("Scale finished");
            Application.Quit();
        }
    }
}
