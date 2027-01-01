using System;
using UnityEditor;
using UnityEngine;

namespace Haven
{
    /// <summary>Runs without loading a scene. Also callable via -executeMethod Haven.SimulationChecks.Run.</summary>
    public static partial class SimulationChecks
    {
        [MenuItem("Tidehaven/Verify simulation")]
        public static void Run()
        {
            MarketGroupChecks.Run();
            ZoneTripChecks.Run();
            LaborChecks.Run();
            ZoneGrowthChecks.Run();
            NewBuildingChecks.Run();
            StabilityChecks.Run();
            RegionalEmployment();
            WorkforceChecks();
            ServiceBudgets();
            ServiceAccessChecks.RotatingOutages();
            ServiceAccessChecks.Vehicles();
            ServiceAccessChecks.Ambulances();
            ServiceAccessChecks.Schools();
            EmergencyDepartment();
            ClinicVisits();
            BridgeCoverage();
            FirstNeighborhood();
            FrontageChecks.Run();
            ReturnCommutes(28);
            ReturnCommutes(140, true);
            ResidentsAndBuses();
            Construction();
            MunicipalGrid();
            RailService();
            JointServices();
            Transfers();
            TransferChecks.Run();
            CommuteChecks.Run();
            MixedRetirement();
            StarterCity();
            if (System.IO.File.Exists(Region(5)) && System.IO.File.Exists(Region(9))) MappedRegions();
            Debug.Log("Haven simulation checks passed.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Haven simulation check failed. " + message);
        }

        static void ServiceBudgets()
        {
            const int n=16,home=7*n+5,school=home+1;
            var map=new Tile[n*n];
            for(int x=2;x<12;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,people=36,level=3};
            map[school]=new Tile{kind=Kind.School,level=1};
            map[home+2*n].kind=Kind.Power;
            map[school+2*n].kind=Kind.Water;
            var people=new CitizenRecord[36];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{Id=i+1,Home=home,
                Work=i<2?school:-1,BirthDay=-(i<2?30:10)*360,Health=92,Leisure=80};
            using var city=new CitySim(map,n,new CityState{Citizens=people});
            Check(city.Report(school).Enrollment==34 && map[school].jobs==2,"School enrollment");
            city.SetHiring(home+2*n,true);
            city.SetHiring(school+2*n,true);
            int Spending()=>city.Stats.Expenses-city.Market.Benefits;
            int overhead=Spending()-Catalog.Upkeep(map[school]);
            map[school].serviceCut=90;
            city.Refresh();
            var r=city.Report(school);
            Check(r.Crew.Positions==1 && r.Crew.Hired==1 && r.Enrollment==Catalog.PupilsPerTeacher &&
                r.TurnedAway==34-r.Enrollment,"Teacher limit and waiting pupils");
            Check(Spending()==overhead+Catalog.Upkeep(map[school]),"Staff cost after hiring");
            city.SetHiring(school,true);
            map[school].serviceCut=0;
            city.Refresh();
            Check(city.Report(school).Crew.Vacancies>0 && city.Report(school).Enrollment==r.Enrollment &&
                Catalog.Upkeep(map[school])<Catalog.FullUpkeep(map[school]),"Vacancies do not teach or draw wages");
            map[school].serviceCut=100;
            city.Refresh();
            Check(!map[home].education && map[school].jobs==0 && Spending()==overhead,"Closed school");
            map[school].serviceCut=0;
            city.Refresh();
            city.SetHiring(school,false);
            Check(city.Report(school).Enrollment==34,"School reopened");
        }

        static void RegionalEmployment()
        {
            const int n=16,home=7*n+5,shop=home+1;
            var map=new Tile[n*n];
            for(int x=2;x<12;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,mapped=true,people=2,level=4};
            map[shop]=new Tile{kind=Kind.Shops,mapped=true,level=1};
            map[home+2*n].kind=Kind.Power;
            map[shop+2*n].kind=Kind.Water;
            var people=new CitizenRecord[]{
                new CitizenRecord{Id=1,Home=home,Work=-1,ParisTrip=1,ParisTier=2,
                    BirthDay=-30*360,Health=90,Leisure=80,Career=new Career{Field=Kind.Shops,Practice=20}},
                new CitizenRecord{Id=2,Home=home,Work=shop,BirthDay=-30*360,Health=90,Leisure=80}};
            using var city=new CitySim(map,n,new CityState{Citizens=people});
            Check(city.Stats.Employed==2 && city.TryCitizen(1,out var rider) && rider.Salary>0 &&
                city.Report(shop).Crew.Vacancies>0,"Regional employment setup");
            var applicants=new System.Collections.Generic.List<Citizen>();
            city.Candidates(shop,false,applicants);
            var problems=new System.Collections.Generic.List<(int lot,BuildingIssue issue,int amount)>();
            city.ReadProblems(problems);
            Check(applicants.Count==0 && !problems.Exists(p=>p.lot==home && p.issue==BuildingIssue.Jobs),
                "Regional employee reported as a job seeker");
            Check(!city.Recruit(shop,1,-1) && city.Report(shop).Recruits==0,"False local hire of regional employee");
            city.Step();
            Check(city.TryCitizen(1,out rider) && rider.Career.Practice==21 && rider.ScheduledDays==2,
                "Regional work history missing");
        }

        static void WorkforceChecks()
        {
            const int n=16,home=7*n+5,work=home+1;
            var map=new Tile[n*n];
            for(int x=2;x<12;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,mapped=true,people=3,level=4};
            map[work]=new Tile{kind=Kind.Shops,mapped=true,level=1};
            map[home+2*n].kind=Kind.Power;
            map[work+2*n].kind=Kind.Water;
            var people=new CitizenRecord[3];
            for(int i=0;i<3;i++)people[i]=new CitizenRecord{Id=i+1,Home=home,Work=work,
                BirthDay=-28*360,Health=92,Leisure=80,Career=new Career{Field=Kind.Shops,
                Practice=i==0?29:200,Strain=i==2?55:0}};
            using var city=new CitySim(map,n,new CityState{Citizens=people});
            Citizen Get(int id){Check(city.TryCitizen(id,out var c),"Worker lookup");return c;}
            var a=Get(1);var b=Get(2);var c=Get(3);
            var report=city.Report(work);var crew=report.Crew;
            Check(c.Absent && c.Commute==0 && c.Productivity==0 && !c.Working(c.ShiftStart),"Rest shift");
            Check(a.Productivity<b.Productivity && b.Working(b.ShiftStart) && !b.Working(b.ShiftStart+480),"Training and shift boundaries");
            Check(crew.Output==a.Productivity+b.Productivity && crew.Absent==1 && crew.Hired==3 &&
                crew.Output+crew.TrainingLoss+crew.PayLoss+crew.MoraleLoss+crew.CourseLoss+crew.FatigueLoss+100*(crew.Vacancies+crew.Absent)==crew.Positions*100,"Efficiency balance");
            Check(report.Payroll==a.Salary+b.Salary+c.Salary && report.ServiceLimit==crew.Output*18/100,"Payroll and service limit");
            Check(city.TryHousehold(a,out var family) && family.Members==3 && family.Income==report.Payroll,
                "Household income and employer payroll are from different shifts");
            city.Refresh();Check(Get(1).Career.Practice==29 && Get(3).MissedDays==1,"Duplicate shift");
            city.Step();
            Check(Get(1).Qualified && Get(1).Salary>a.Salary && !Get(3).Absent && Get(3).MissedDays==1,"Training and recovery");
            Check(city.TryHousehold(Get(1),out family) && family.Income==city.Report(work).Payroll &&
                city.Stats.Happiness==(Get(1).Happiness+Get(2).Happiness+Get(3).Happiness)/3,
                "Daily payroll, household income or mood publication lagged a day");
            var checkpoint=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var copy=new CitySim((Tile[])map.Clone(),n,checkpoint);
            Check(copy.Report(work).Crew.Equals(city.Report(work).Crew),"Reloaded team");
            for(int i=0;i<30;i++){city.Step();copy.Step();}
            Check(Get(3).MissedDays==0 && copy.TryCitizen(3,out var replay) && replay.Career.Equals(Get(3).Career),"Absence rollover and replay");
            int practice=Get(1).Career.Practice;
            Check(city.SetContract(work,1,-30,3,true),"Edit contract");
            var cut=Get(1);
            Check(cut.ShiftStart==720 && cut.Career.Lessons==5 && cut.QuitRisk>0,"Shift and resignation risk");
            Check(city.SetContract(work,1,20,1,false),"Raise salary");
            var raised=Get(1);
            Check(raised.Satisfaction>cut.Satisfaction && raised.Productivity>cut.Productivity &&
                raised.Salary>cut.Salary && raised.ShiftStart==360,"Pay and morale");
            city.Step();
            Check(Get(1).Career.Practice==practice+6 && Get(1).Career.Lessons==4,"Paid training");
            Check(city.Dismiss(work,1) && Get(1).Work<0 && city.Report(work).ManualHiring,"Dismissal");
            city.Refresh();
            Check(city.Report(work).Dismissals==1 && !city.Recruit(work,1,-1),"Search delay");
            city.Step();city.Step();city.Step();
            Check(city.Recruit(work,1,Get(1).Work) && Get(1).Work==work,"Recruit into vacancy");
            Check(city.SetContract(work,1,10,2,true),"New contract");
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var loaded=new CitySim((Tile[])map.Clone(),n,saved);
            Check(loaded.TryCitizen(1,out var hire) && hire.Career.Equals(Get(1).Career) &&
                loaded.Report(work).ManualHiring && loaded.Report(work).Recruits==1,"Management save");
            Check(loaded.SetHiring(work,false) && !loaded.Report(work).ManualHiring,"Automatic recruitment");

            // Select a deterministic day with a resignation draw of zero.
            while(Unity.Mathematics.math.hash(new Unity.Mathematics.uint3(1u,(uint)saved.Day+1u,947u))%Citizen.QuitDrawRange!=0)saved.Day++;
            using var quitting=new CitySim((Tile[])map.Clone(),n,saved);
            Check(quitting.SetContract(work,1,-30,2,false) && quitting.TryCitizen(1,out var unhappy) &&
                unhappy.QuitRisk>0,"Resignation fixture");
            int exits=quitting.Report(work).Resignations;
            quitting.Step();
            quitting.Refresh();
            Check(quitting.TryCitizen(1,out var leaver) && leaver.Work<0 &&
                quitting.Report(work).Resignations==exits+1 && quitting.Report(work).Crew.Vacancies>0,"Resignation once");
        }

        static void EmergencyDepartment()
        {
            const int n=16, home=7*n+5, clinic=home+1;
            var map=new Tile[n*n];
            for(int x=2;x<12;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,people=8,level=4};
            map[clinic]=new Tile{kind=Kind.Clinic,design=1};
            map[home+2*n].kind=Kind.Power;
            map[clinic+2*n].kind=Kind.Water;
            var people=new CitizenRecord[8];
            for(int i=0;i<8;i++)people[i]=new CitizenRecord{Id=i+1,Home=home,Work=i<3?clinic:-1,
                BirthDay=i<3?-30*360:-70*360,Health=80,Leisure=80,
                Career=new Career{Field=Kind.Clinic,Practice=200}};
            Handover Case(int slot,Acuity level,int call,int start=Visit.Pending){
                var v=new Visit{Priority=level,Travel=5,Call=call,Dispatch=call,Arrival=call+5,
                    Start=start,Finish=start==Visit.Pending?Visit.Pending:start+30,Leave=start==Visit.Pending?Visit.Pending:start+30};
                if(v.Emergency)v.Arrival=v.Dispatch=Visit.Pending;
                return new Handover{Slot=slot,Id=slot+1,Address=clinic+1,Visit=v};
            }
            var cases=new[]{Case(3,Acuity.Routine,-30,-5),Case(4,Acuity.Routine,-20),
                Case(5,Acuity.Critical,-8),Case(6,Acuity.Critical,-4),Case(7,Acuity.Urgent,-12)};
            using var sim=new CitySim(map,n,new CityState{Citizens=people,HospitalCases=cases});
            Citizen Person(int id){Check(sim.TryCitizen(id,out var person),"Missing emergency patient");return person;}
            Check(Person(1).Working(500)&&Person(2).Working(1439)&&Person(3).Working(0),"Shift continuity");
            var first=Person(6).Visit;var second=Person(7).Visit;
            Check(first.Dispatch==0 && first.Arrival==16 && second.Dispatch==26,"Ambulance turnaround");
            Check(first.Start==25 && second.Start==115 && Person(8).Visit.Start==205 && Person(5).Visit.Start==250,"Triage order");
            Check(first.Bed>0 && second.Bed>0 && first.Bed!=second.Bed && second.Leave>first.Leave,"Bed allocation");
            Check(second.Loss(120)>first.Loss(120) && second.Risk(80,120)>first.Risk(80,120),"Delay deterioration");
            Check(Person(6).RoadTrip(.05f,out int from,out int to,out _) && from==clinic && to==home,"Ambulance response route");
            sim.Refresh();
            Check(Person(7).Visit.Equals(second) && Person(7).Health==80,"Refresh changed care");
            // A bed-bound patient arrived first. Two equally urgent walk-ins
            // should proceed in ID order until a bed opens at minute 120.
            var blockedMap=(Tile[])map.Clone();
            blockedMap[home].people=10;
            var family=new CitizenRecord[10];
            people.CopyTo(family,0);
            for(int i=8;i<10;i++){family[i]=people[7];family[i].Id=i+1;}
            var blocked=new Handover[7];
            for(int i=0;i<4;i++){
                blocked[i]=Case(3+i,Acuity.Urgent,-100,-65);
                blocked[i].Visit.Bed=i+1;blocked[i].Visit.Ward=true;
                blocked[i].Visit.Leave=120+i;
            }
            blocked[4]=Case(7,Acuity.Urgent,-20);
            blocked[4].Visit.Ward=true;
            blocked[5]=Case(8,Acuity.Urgent,-10);
            blocked[6]=Case(9,Acuity.Urgent,-10);
            using(var crowded=new CitySim(blockedMap,n,new CityState{Citizens=family,HospitalCases=blocked})){
                Check(crowded.TryCitizen(8,out var ward)&&crowded.TryCitizen(9,out var a)&&crowded.TryCitizen(10,out var b)
                    && a.Visit.Start==0 && b.Visit.Start==a.Visit.Finish && ward.Visit.Start==120 && ward.Visit.Bed==1,
                    "Full ward blocked walk-ins or changed patient tie order");
            }
            sim.Step();
            Check(sim.Report(clinic).Yesterday.Starts==4,"Admissions history");
            Check(Person(5).Health<80,"Wait harm not applied");
        }

        static void ClinicVisits()
        {
            const int n = 16, home = 7*n+5, clinic = home+1;
            var map = new Tile[n*n];
            for (int x=2; x<12; x++) map[8*n+x].kind = Kind.Road;
            map[home] = new Tile { kind=Kind.Homes, people=192, level=5 };
            map[clinic] = new Tile { kind=Kind.Clinic, design=1 };
            map[home+n*2].kind = Kind.Power;
            map[clinic+n*2].kind = Kind.Water;
            var people = new CitizenRecord[192];
            for (int i=0; i<people.Length; i++)
                people[i] = new CitizenRecord { Id=i+1, Home=home, Work=i==0?clinic:-1, BirthDay=(i==0?-30:-70)*360 };
            // Overload a single shift deliberately. The test must remain
            // saturated even if the normal frequency of new cases changes.
            var queue=new Handover[36];
            for(int i=0;i<queue.Length;i++){
                queue[i]=new Handover{Slot=i+1,Id=i+2,Address=clinic+1,
                    Visit=new Visit{Priority=Acuity.Routine,Service=Department.General,
                        Call=-40+i,Dispatch=-40+i,Travel=5,Arrival=-35+i,
                        Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending}};
            }
            // One patient requests a new routine visit on day zero. Keep
            // yesterday's queue at the first clinic and route only that
            // new appointment to an equally accessible, staffed alternative.
            var network=(Tile[])map.Clone();
            const int extra=clinic+2;
            network[extra]=network[clinic];
            var roster=(CitizenRecord[])people.Clone();
            roster[37].Work=extra;roster[37].BirthDay=-30*360;
            int id=200;
            for(;;id++){
                uint draw=Unity.Mathematics.math.hash(new Unity.Mathematics.uint2((uint)id,7001u))%10000;
                if(draw>=55&&draw<190)break;
            }
            roster[38].Id=id;
            using(var district=new CitySim(network,n,new CityState{Citizens=roster,HospitalCases=queue})){
                Check(district.TryCitizen(id,out var walkIn)&&walkIn.ClinicLot==extra,"Relieve the overloaded clinic");
                Check(district.TryCitizen(2,out var queued)&&queued.ClinicLot==clinic,"Keep the existing queue");
            }
            using var sim = new CitySim(map,n,new CityState { Citizens=people,HospitalCases=queue });
            Check(map[clinic].jobs==1 && Catalog.Rooms(map[clinic])==2 && sim.TryWorker(clinic,0,out var worker)
                && worker.StartMinute==480 && worker.EndMinute==960,"Clinic shift");
            Check(sim.TryWorker(clinic,0,out var simWorker),"Assigned clinician");
            int treated=0,waiting=0,delayed=0;
            var busy=new bool[1600];
            for(int i=1;i<people.Length;i++){
                if(!sim.TryResident(home,i,out var c)||c.ClinicLot!=clinic)continue;
                var v=c.Visit;
                if(v.Start==Visit.Pending){waiting++;continue;}
                Check(v.Start>=v.Arrival && v.Start>=480 && v.Start<960 && v.Finish==v.Start+v.Duration+5*(Math.Max(0,90-simWorker.Productivity)/10),"Clinic timing");
                for(int m=v.Start;m<v.Finish;m++){
                    Check(!busy[m],"Double booking");
                    busy[m]=true;
                }
                if(v.Loss(1440)>0)delayed++;
                treated++;
            }
            Check(treated>0 && waiting>0 && delayed>0,"Clinic saturation");
            sim.Step();
            var snapshot=sim.CaptureState();
            Check(snapshot.HospitalCases.Length>0,"Midnight handover");
            using(var replay=new CitySim((Tile[])map.Clone(),n,snapshot)){
                foreach(var h in snapshot.HospitalCases)
                    Check(sim.TryCitizen(h.Id,out var a)&&replay.TryCitizen(h.Id,out var b)&&a.Visit.Equals(b.Visit),"Visit replay");
            }
            map[clinic+n*2]=default;
            sim.Refresh();
            Check(map[clinic].jobs==0 && !sim.TryWorker(clinic,0,out _),"Clinic outage");
            for(int i=0;i<map[home].people;i++)
                Check(sim.TryResident(home,i,out var c) && (c.ClinicLot!=clinic || c.CareStart<0 || c.CareStart==Visit.Pending),"Unstaffed treatment");
        }

        static void BridgeCoverage()
        {
            const int n = 13;
            int Index(int x, int y) => x + n * y;
            var map = new Tile[n * n];
            for (int x = 1; x < n - 1; x++) map[Index(x, 6)].kind = Kind.Road;
            int span = Index(6, 6), home = Index(9, 5);
            map[span] = new Tile { land = Land.Sea };
            map[Index(1, 5)].kind = Kind.Power;
            map[Index(2, 5)].kind = Kind.Water;
            map[Index(3, 5)].kind = Kind.Clinic;
            map[home] = new Tile { kind = Kind.Homes, level = 2 };
            using var sim = new CitySim(map, n);

            Check(map[home].connected && !map[home].power && !map[home].water, "The isolated street borrowed utility supply.");
            Check(!map[home].health, "Clinic service crossed disconnected road districts.");
            map[span].kind = Kind.Road;
            sim.Refresh();
            Check(map[home].power && map[home].water && map[home].health, "Bridge did not restore utilities and clinic access.");
            Check(sim.State.Day == 0, "An edit advanced time.");
            map[span].kind = Kind.Empty;
            sim.Refresh();
            Check(sim.Stats.Unserved == 1, "Removing a bridge failed to isolate demand.");
            for (int day = 0; day < 30; day++) sim.Step();
            Check(map[home].people == 0 && map[home].distress == 30, "Prolonged outages had no effect.");
        }

        static void FirstNeighborhood()
        {
            const int n = 24;
            var map = new Tile[n * n];
            for (int x = 1; x <= 20; x++)
            {
                map[5 * n + x].kind = Kind.Road;
                map[6 * n + x].kind = map[7 * n + x].kind = Kind.Homes;
                map[4 * n + x].kind = x < 12 ? Kind.Shops : Kind.Industry;
            }
            map[3 * n + 1].kind = Kind.Power;
            map[3 * n + 3].kind = Kind.Water;
            using var sim = new CitySim(map, n);
            Check(sim.Stats.Population == 0, "Empty zoning started occupied.");
            Check(sim.Frontage(6*n+5)==5*n+5&&sim.Frontage(7*n+5)<0&&
                sim.WaitingOn(7*n+5,out _)==Permit.Road,"A rear zone borrowed a neighbor's street");
            for (int day = 0; day < 30; day++) sim.Step();
            var s = sim.Stats;
            Check(s.Population > 0 && s.Employed > 0 && s.Net > 0, "First neighborhood failed to grow.");
            for(int x=1;x<=20;x++)Check(!map[7*n+x].connected&&map[7*n+x].level==0&&map[7*n+x].build==0,
                "A rear zone started building before it had a street");
            Check(s.PopulationChange == s.Population, "First monthly census is incorrect.");
            Check(s.Traffic > 0 && s.Pollution > 0, "Traffic or factory emissions missing.");
            sim.State.Tax = 20;
            sim.Refresh();
            Check(sim.Stats.Happiness < s.Happiness && sim.Stats.Income > s.Income, "Taxes did not affect residents and income.");
            sim.State.Tax = 10;
            sim.Refresh();

            var state = JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
            using var replay = new CitySim((Tile[])map.Clone(), n, state);
            for (int day = 0; day < 60; day++)
            {
                sim.Step();
                replay.Step();
                Check(sim.Stats.Employed <= sim.Stats.Jobs && sim.Stats.Employed <= sim.Stats.Adults, "Employment exceeds workforce or job supply.");
            }
            Check(sim.State.Money == replay.State.Money && sim.Stats.Equals(replay.Stats), "Reload changed the city economy.");
            for (int i = 0; i < map.Length; i++) Check(map[i].Equals(replay.Tiles[i]), "Reload changed parcel evolution.");
            var records = sim.CaptureState().Citizens;
            var restored = replay.CaptureState().Citizens;
            Check(records.Length == restored.Length && records.Length == sim.Stats.Population, "Roster and census disagree.");
            for (int i = 0; i < records.Length; i++) Check(records[i].Equals(restored[i]), "Reload changed a resident's history.");
        }

        static void ReturnCommutes(int n, bool uncached=false)
        {
            int a=10*n+3, b=a+20, home=a-n, work=b-n;
            var map=new Tile[n*n];
            // A separate grid puts this city beyond the 16,384-road cache limit.
            if(uncached)for(int i=18*n;i<map.Length;i++)map[i].kind=Kind.Road;
            for(int i=a;i<=b;i++)map[i].kind=Kind.Road;
            map[a+n+1].kind=Kind.Power;
            map[a+n+2].kind=Kind.Water;
            map[home]=new Tile{kind=Kind.Homes,level=4,people=108};
            map[work]=new Tile{kind=Kind.Shops,level=5};
            using var city=new CitySim(map,n,new CityState{Day=112});
            int Drivers(CitySim sim,string stage){
                int count=0,total=0;
                for(int j=0;j<sim.Tiles[home].people;j++){
                    if(!sim.TryResident(home,j,out var c)||c.Work!=work)continue;
                    total++;
                    if(c.MotorTrip)count++;
                }
                Debug.Log($"Round trip {n}x{n} {stage}  {count} motor commuters of {total}");
                Check(total>0,"The test workplace lost all staff.");
                return count;
            }
            Check(Drivers(city,"two-way")>0,"Two-way road had no drivers.");
            int middle=a+10;
            map[middle].design=Catalog.OneWay;
            map[middle].turns=5; // Eastbound only. Commute to work still possible.
            city.Refresh();
            Check(Drivers(city,"outbound only")==0,"Workers drove to a job they could not drive home from.");
            Check(map[home].water&&map[home].power&&map[work].water&&map[work].power,
                "One-way traffic separated the utility district.");
            for(int i=a;i<=b;i++)map[i+2*n].kind=Kind.Road;
            map[a+n].kind=map[b+n].kind=Kind.Road;
            city.Refresh();
            Check(Drivers(city,"return loop")>0,"A one-way street with a legal return was rejected.");
            if(!uncached){
                int slower=0;
                for(int j=0;j<map[home].people;j++)
                    if(city.TryResident(home,j,out var c)&&c.Work==work&&c.MotorTrip&&c.ReturnTime>c.Outbound)slower++;
                Check(slower>0&&map[middle+2*n].traffic>0,"Return detour missing from travel times or traffic.");
            }
            map[middle+2*n].design=Catalog.Pedestrian;
            city.Refresh();
            Check(Drivers(city,"pedestrian break")==0,"Drivers used a pedestrian-only return.");
            if(!uncached){
                city.Step();
                Check(Drivers(city,"following day")==0,"A new day lost the driving restriction.");
                using var replay=new CitySim((Tile[])map.Clone(),n,city.CaptureState());
                Check(Drivers(replay,"reloaded")==0,"Reload lost the driving restriction.");
            }
            map[middle].turns=15; // Westbound only
            city.Refresh();
            Check(Drivers(city,"inbound only")==0,"Workers drove against a one-way street.");
            map[middle]=new Tile{kind=Kind.Road};
            city.Refresh();
            // Residents settle into another routine during a closure. They
            // review it over the following days, not on the day of the repair.
            for(int day=0;day<8;day++)city.Step();
            Check(Drivers(city,"restored")>0,"Drivers did not resume after repair.");
        }

        static void ResidentsAndBuses()
        {
            const int n = 28;
            var map = new Tile[n * n];
            int home = 9 * n + 3, work = 9 * n + 23, start = home + n, end = work + n;
            for (int x = 1; x <= 25; x++) map[10 * n + x].kind = Kind.Road;
            map[11 * n + 2].kind = Kind.Power;
            map[11 * n + 4].kind = Kind.Water;
            map[home] = new Tile { kind = Kind.Homes, income = 1, level = 4, people = 108 };
            map[work] = new Tile { kind = Kind.Shops, level = 5 };
            using var sim = new CitySim(map, n, new CityState { Day = 112 });
            var initial = sim.Stats;
            Check(initial.Children + initial.Adults + initial.Seniors == 108, "Legacy save was not populated.");
            Check(initial.Employed == map[work].people + map[11*n+2].jobs + map[11*n+4].jobs && initial.Employed == initial.Adults, "Individual hiring failed.");
            Check(sim.TryResident(home, 0, out Citizen first) && first.Income == "Low", "Income tier was ignored.");
            var names = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 108; i++)
                Check(sim.TryResident(home, i, out Citizen person) && names.Add(person.Name), "Missing or duplicate resident.");
            int approach = map[start + 1].traffic;
            sim.Refresh();
            Check(sim.Stats.Traffic == initial.Traffic && map[start + 1].traffic == approach,
                "Car counts accumulated across a refresh.");
            map[start].busMask = map[end].busMask = 1;
            sim.StopOrder[start] = 0;
            sim.StopOrder[end] = 1;
            sim.State.BusCost = 250;
            sim.Refresh();
            int riders = sim.Stats.BusRiders;
            Check(riders > 0 && sim.BusTrips[1] == riders && sim.BusTrips[24] == riders, "Bus flows or return rides missing.");
            Check(map[start].riders == riders && map[end].riders == riders, "Stop counts disagree with schedules.");
            Check(sim.Stats.Drivers < initial.Drivers && sim.Stats.Traffic < initial.Traffic, "Bus line failed to relieve congestion.");
            Check(sim.Stats.Net == initial.Net - 250 + sim.State.BusFares, "Transit operating balance is incorrect.");
            Check(sim.TryWorker(work, 0, out Citizen worker), "Missing assigned employee.");
            int[] places={0,1,3,4,900},rows=new int[places.Length];
            int listed=sim.FindWorkers(work,places,rows);
            for(int i=0;i<places.Length;i++)
                Check(sim.TryWorker(work,places[i],out var one)==(i<listed)&&
                    (i>=listed||sim.TryScheduled(rows[i],out var same,out _)&&same.Id==one.Id),"Worker list differs from the roster at place "+places[i]);
            float departure = (worker.StartMinute - worker.Commute * .5f) / 60f;
            Check(worker.Trip(departure, out int from, out int to, out float progress) &&
                from == home && to == work && progress > .48f && progress < .52f, "Commute time does not match the itinerary.");
            for (int i = 0; i < 360; i++) sim.Step();
            Check(sim.TryCitizen(first.Id, out Citizen aged) && aged.Name == first.Name && aged.Age == first.Age + 1,
                "Resident identity or birthday changed incorrectly.");
            map[work] = default;
            sim.Refresh();
            Check(sim.Stats.Employed == map[11*n+2].jobs + map[11*n+4].jobs && sim.Stats.BusRiders == 0 && !sim.TryWorker(work,0,out _), "A demolished business retained workers.");
        }

        static void Construction()
        {
            const int n = 10;
            var map = new Tile[n * n];
            for (int i = 0; i < n; i++) map[4 * n + i].kind = Kind.Road;
            int power = 5 * n + 2, home = 5 * n + 4;
            map[power] = new Tile { kind = Kind.Power, design = 1, level = 1, build = 2 };
            map[power + 1].kind = Kind.Water;
            map[home] = new Tile { kind = Kind.Homes, design = 2, income = 3 };
            using var sim = new CitySim(map, n);
            sim.Step();
            Check(sim.Stats.PowerCapacity == 0 && map[power].build == 1, "Unfinished power plant supplied electricity.");
            sim.Step();
            Check(sim.Stats.PowerCapacity == Catalog.Supply(map[power]), "Completed power plant capacity mismatch.");
            for (int i = 0; i < 60 && map[home].level == 0; i++) sim.Step();
            // The builders wait for planning approval, then take the catalog duration.
            int approval = System.Array.Find(sim.CaptureState().HousingProjects, p => p.address == -1L-home).start - sim.State.Day;
            Check(approval >= 2 && approval <= 8 && map[home].build == Catalog.Duration(map[home]) + approval,
                $"Construction did not start at the catalog duration after {approval} days of planning.");
            int days = map[home].build;
            map[home-n] = default;
            sim.Refresh();
            sim.Step();
            Check(!map[home].connected && map[home].build == days, "Housing progressed after losing its street.");
            map[home-n].kind = Kind.Road;
            sim.Refresh();
            Check(sim.Frontage(home) == home-n, "Housing did not regain access after road repair.");
            while (map[home].build > 0)
            {
                Check(map[home].people == 0, "Unfinished housing is occupied.");
                sim.Step();
            }
            Check(sim.Stats.Homes == Catalog.Capacity(map[home]) && map[home].people > 0, "Completed homes failed to open.");
        }

        // Recount the published roster independently of the worker reductions.
        static void CheckDailyTotals(CitySim sim)
        {
            var s=sim.Stats;
            int mood=0, workers=0, students=0, riders=0, commute=0;
            var seats=new int[sim.Tiles.Length];
            for(int home=0;home<sim.Tiles.Length;home++){
                var tile=sim.Tiles[home];
                if(tile.kind!=Kind.Homes || tile.lotParent!=0 || tile.people==0)continue;
                int sum=0;
                for(int slot=0;slot<tile.people;slot++){
                    Check(sim.TryResident(home,slot,out var c) && c.Home==home,"Census home slot");
                    sum+=c.Happiness;
                    if(c.Work>=0){
                        workers++;
                        Check(c.Career.Field==c.Employer,"Contract assignment");
                        if(c.Employer==Kind.Clinic){
                            int seat=seats[c.Work]++;
                            Check(c.ClinicalRoom==seat/3 && c.Shift==(c.Career.Schedule==0?(seat+1)%3:c.Career.Schedule-1),
                                "Clinic assignment order");
                        }
                    }
                    if(c.School>=0){
                        students++;
                        Check(++seats[c.School]<=sim.Tiles[c.School].jobs*Catalog.PupilsPerTeacher,"School over capacity");
                    }
                    if(c.Work>=0||c.School>=0)commute+=c.Commute;
                    if(c.UsesTransit)riders++;
                }
                Check(tile.mood==sum/tile.people,"Residence mood lagged publication");
                mood+=sum;
            }
            Check(mood/Math.Max(1,s.Population)==s.Happiness && workers==s.Employed && students==s.Students
                && riders==s.TransitRiders && commute/Math.Max(1,workers+students)==s.AverageCommute,
                "Roster and city totals diverged");
        }

        static void StarterCity()
        {
            using var sim = new CitySim(Bay.Generate(true), Grid.N);
            var initial = sim.Stats;
            Check(initial.Population > 0 && initial.Jobs > 0, "Starter city was not populated.");
            Check(initial.Unserved == 0 && initial.Disconnected == 0, "Starter city has a broken connection.");
            int originalBenefits=sim.Market.Benefits;
            sim.State.Filters = sim.State.Outreach = sim.State.TransitPass = true;
            sim.Refresh();
            var funded = sim.Stats;
            Check(funded.Traffic < initial.Traffic && funded.Pollution < initial.Pollution, "Transit and filter policies had no effect.");
            Check(funded.HealthCoverage >= initial.HealthCoverage && funded.EducationCoverage >= initial.EducationCoverage, "Outreach reduced coverage.");
            // Free rides can reduce the travel shortfall used to calculate support.
            int supportChange=sim.Market.Benefits-originalBenefits;
            Check(funded.Expenses == initial.Expenses + funded.TransitCost + funded.FilterCost + funded.OutreachCost + supportChange &&
                funded.Net==funded.Income-funded.Expenses,"Policy budget mismatch.");
            sim.State.Filters = sim.State.Outreach = sim.State.TransitPass = false;
            sim.Refresh();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int day = 0; day < 30; day++) sim.Step();
            timer.Stop();
            var s = sim.Stats;
            Check(s.Population > initial.Population && s.Net > 0, "Starter city failed to grow profitably.");
            CheckDailyTotals(sim);
            sim.State.Money=int.MaxValue;
            int carry=sim.State.BalanceRemainder;
            sim.Step();
            int receipts=(carry+sim.Stats.Net)/30;
            Check(receipts>0 && sim.State.Reserve==receipts && sim.State.Money==int.MaxValue &&
                sim.State.Debt==0 && !sim.State.Insolvent,"Profitable city overflowed into emergency debt");
            Debug.Log($"Haven ECS, {Grid.Count} parcels. First 30 days in {timer.Elapsed.TotalMilliseconds:F1} ms. Residents {initial.Population} to {s.Population}, jobs {s.Jobs}, happiness {s.Happiness}%, monthly surplus {s.Net}.");
        }
    }
}
