using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class ProjectChecks
    {
        static void Check(bool condition,string test){
            if(!condition)throw new InvalidOperationException("Project check failed for "+test);
        }
        static void Planting()
        {
            var g=new Geo();
            var mesh=new Mesh();
            int peak=0;
            try{
                for(int seed=-64;seed<64;seed++){
                    float height=3+(seed&7);
                    var p=new Vector3(2,.14f,-1);
                    g.Clear();g.low=false;g.Tree(p,height,seed);
                    g.Write(mesh);
                    var bounds=mesh.bounds;
                    peak=Math.Max(peak,g.Count);
                    Check(Mathf.Abs(bounds.min.y-p.y)<.001f,"tree root at ground level");
                    Check(Mathf.Abs(bounds.max.y-p.y-height)<.001f,"tree crown height");
                    foreach(var normal in mesh.normals)
                        Check(normal.sqrMagnitude>.95f && normal.sqrMagnitude<1.01f,"foliage normals");
                    g.Clear();g.low=true;g.Tree(p,height,seed);
                    Check(g.Count<=60 && Mathf.Abs(g.TopSince(0)-bounds.max.y)<.001f,"distant tree form");
                }
                g.CheckPlantBatch(mesh);
            }finally{UnityEngine.Object.DestroyImmediate(mesh);}
            Debug.Log($"Haven planting checks passed. 128 tree seeds at both detail levels, {peak} vertices at most close up.");
        }
        static void OfficeMarket(){
            const int n=16,home=7*n+4,shop=home+1,office=home+2,next=home+4;
            var lots=new Tile[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[shop+2*n].kind=Kind.Water;
            lots[shop]=new Tile{kind=Kind.Shops,design=1,level=1};
            lots[next]=new Tile{kind=Kind.Offices,income=3};
            using var city=new CitySim(lots,n);
            var start=city.Stats;
            lots[office]=new Tile{kind=Kind.Offices,level=2,design=2,income=3};
            city.Refresh();
            var built=city.Stats;
            Check(built.OfficeJobs==Catalog.JobCapacity(lots[office]) && built.Jobs==start.Jobs+built.OfficeJobs,"office jobs counted once");
            Check(built.Demand.Offices.y<start.Demand.Offices.y && built.Demand.Offices.x==start.Demand.Offices.x &&
                built.CommercialDemand==start.CommercialDemand && built.IndustrialDemand==start.IndustrialDemand,"independent market supply");
            city.WaitingOn(next,out int local);
            Check(local==built.Demand.Offices.y,$"permit uses advanced office demand ({local} vs {built.Demand.Offices.y})");
            city.SetTax(4,40);
            Check(city.Stats.CommercialDemand==built.CommercialDemand && city.Stats.OfficeDemand<built.OfficeDemand,"office tax isolation");
            city.SetTax(0,40);
            Check(city.Stats.Demand.Homes.x<city.Stats.Demand.Homes.y,"income-specific housing demand");
            var previous=city.CaptureState();
            lots[office].kind=Kind.Shops;lots[office].lotWidth=2;
            lots[office+1]=new Tile{kind=Kind.Shops,lotParent=office+1};
            using var restored=new CitySim(lots,n,previous);
            Check(lots[office].kind==Kind.Offices && lots[office+1].kind==Kind.Offices &&
                lots[shop].kind==Kind.Shops && restored.Stats.OfficeJobs>0,"legacy office address and footprint");
            Debug.Log("Haven office market checks passed. Separate jobs, permits, supply, taxes and legacy lots.");
        }
        static void ServiceCoverage(){
            const int n=16,home=7*n+4,first=home+1;
            var lots=new Tile[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[first+2*n].kind=Kind.Water;
            for(int j=0;j<3;j++)
                lots[first+j]=new Tile{kind=(Kind)((int)Kind.Waste+j),level=1,design=1};
            using var city=new CitySim(lots,n);
            for(int j=0;j<3;j++){
                int id=first+j;
                Check(lots[id].coverage[j]==80 && lots[home].coverage[j]==80,"staffed "+lots[id].kind);
                lots[id].serviceCut=100;
                city.Refresh();
                Check(lots[id].jobs==0 && lots[home].coverage[j]==0,"closed "+lots[id].kind);
                lots[id].serviceCut=0;
                city.Refresh();
            }
            lots[first+3]=lots[first];
            city.Refresh();
            Check(lots[first].coverage.x+lots[first+3].coverage.x==80,"no duplicate collection");
            lots[8*n+5]=default;lots[8*n+6]=default;
            city.Refresh();
            Check(lots[home].coverage.z==0,"fire coverage needs a shared road network");
        }

        public static void Run()
        {
            Planting();Geo.CheckKitPlacement();
            Check(Resources.Load<Texture2DArray>("Eastbank/fabric")?.depth==4,"Mapped wall and roof scans");
            var states=Resources.Load<UnityEngine.Experimental.Rendering.GraphicsStateCollection>("ShaderStates");
            Check(states&&states.variantCount>0,"recorded shader states");
            OfficeMarket();
            ServiceCoverage();
            var mesh=new Geo();
            int choices=0;
            for(int k=2;k<=(int)Kind.Fire;k++)
            for(int design=Zoned((Kind)k)?0:1;design<=Catalog.LastDesign((Kind)k);design++)
            for(int tier=0;tier<=(Zoned((Kind)k)?3:0);tier++){
                if(k==(int)Kind.Parking || k>(int)Kind.Offices && !Catalog.Response((Kind)k) || !Catalog.Offered((Kind)k,design))continue;
                var t=new Tile{kind=(Kind)k,design=design,income=tier,level=1};
                choices++;
                int seen=0;
                for(t.build=Catalog.Duration(t);t.build>=0;t.build--){
                    seen|=1<<Catalog.Stage(t);
                    mesh.Clear();Architecture.Draw(mesh,t,293);
                    Check(mesh.Count>0&&mesh.TopSince(0)>0,"stage geometry");
                }
                Check(seen==31,$"visible phases {k} / {design} / {tier}");
            }
            var map=new Tile[Count];
            int lot=Index(10,13);
            map[lot]=new Tile{kind=Kind.Homes,design=2,income=3};
            var building=new List<int>();
            var waiting=new List<int>();
            var issues=new List<(int lot,BuildingIssue issue,int amount)>();
            using(var sim=new CitySim(map,N)){
                sim.ReadProjects(building,waiting);
                Check(waiting.Count==1&&waiting[0]==lot&&building.Count==0,"isolated project");
                sim.ReadProblems(issues);
                Check(issues.Count==0,"vacant land has no roof marker");
                Check(sim.WaitingOn(lot,out _)==Permit.Road,"missing street");
                for(int x=6;x<15;x++)map[Index(x,12)]=new Tile{kind=Kind.Road,level=1};
                map[Index(9,4)]=new Tile{kind=Kind.Road,level=1};
                map[Index(9,5)]=new Tile{kind=Kind.Power,level=1};
                map[Index(9,3)]=new Tile{kind=Kind.Water,level=1};
                sim.Refresh();
                Check(sim.WaitingOn(lot,out _)==Permit.Both&&sim.Stats.PowerCapacity>0&&sim.Stats.WaterCapacity>0,"isolated district");
                map[Index(7,13)]=new Tile{kind=Kind.Power,level=1};
                sim.Refresh();
                Check(sim.WaitingOn(lot,out _)==Permit.Water,"missing water");
                map[Index(8,13)]=new Tile{kind=Kind.Water,level=1};
                sim.Refresh();
                Check(sim.WaitingOn(lot,out _)==Permit.Review,"new lot");
                for(int day=0;day<100&&map[lot].level==0;day++)sim.Step();
                sim.ReadProjects(building,waiting);
                Check(waiting.Count==0&&building.Count==1&&building[0]==lot,"active project");
                sim.ReadProblems(issues);
                Check(!issues.Exists(p=>p.lot==lot),"unfinished building has no marker");
                int isolated=Index(9,5);
                Check(issues.Contains((isolated,BuildingIssue.Staff,sim.Report(isolated).Crew.Vacancies)),"vacancies on an isolated grid");
                // Planning approval comes first and takes two to eight days.
                int duration=map[lot].build,approval=duration-Catalog.Duration(map[lot]);
                Check(approval>=2&&approval<=8,"planning approval");
                for(int n=duration;n>0;n--){
                    Check(map[lot].build==n&&map[lot].people==0,"no early residents");
                    sim.Step();
                }
                sim.ReadProjects(building,waiting);
                Check(building.Count==0&&waiting.Count==0&&map[lot].people>0,"completion");
                sim.ReadProblems(issues,new Dictionary<int,int>{{lot,2}});
                Check(issues.Contains((lot,BuildingIssue.Parking,2)),"missed parking at destination");
                int plant=Index(7,13),water=Index(8,13);
                map[plant]=default;
                sim.Refresh();sim.ReadProblems(issues);
                Check(issues.Contains((lot,BuildingIssue.Power,0)),"outage despite power in another district");
                map[water]=default;
                sim.Refresh();sim.ReadProblems(issues);
                Check(issues.Contains((lot,BuildingIssue.Both,0)),"combined outage");
                map[plant]=new Tile{kind=Kind.Power,level=1};
                int school=Index(10,11);
                map[school]=new Tile{kind=Kind.School,level=1};
                sim.Refresh();sim.ReadProblems(issues);
                Check(issues.Contains((lot,BuildingIssue.Water,0)),"only water still missing");
                Check(sim.SetHiring(school,true),"hold school vacancies");
                map[water]=new Tile{kind=Kind.Water,level=1};
                map[lot].level=5;map[lot].people=100;
                sim.Refresh();sim.ReadProblems(issues);
                int seeking=sim.Stats.Adults-sim.Stats.Employed;
                Check(seeking>0&&issues.Contains((lot,BuildingIssue.Jobs,seeking)),"outage clears, count only jobless adults");
                int unplaced=sim.Report(school).TurnedAway;
                Check(unplaced>0&&issues.Contains((school,BuildingIssue.School,unplaced)),"school capacity follows staffing");
                Check(sim.SetHiring(school,false),"resume school hiring");
                sim.ReadProblems(issues);
                Check(!issues.Exists(p=>p.lot==school),"staffed school with spare seats");
                for(int x=6;x<15;x++)map[Index(x,12)]=default;
                sim.Refresh();sim.ReadProblems(issues);
                Check(issues.Contains((lot,BuildingIssue.Road,0))&&issues.FindAll(p=>p.lot==lot).Count==1,"street loss takes priority");
            }
            bool previous=Bay.Delta;
            try{
                Bay.Delta=true;
                var district=DenseScenario.Create(out var routes,out int center);
                using var city=new CitySim(district,N,new CityState{Filters=true});
                using var buses=new BusNetwork(city,null,false,routes);
                city.Refresh();
                Check(city.Stats.Population==100000&&center==DenseScenario.Center,"Eastbank census");
                int largest=0;
                foreach(var t in DenseScenario.Create(out _,out _,5000000))if(t.kind==Kind.Homes)largest+=t.people;
                Check(largest==5000000,"Eastbank holds five million");
                for(int i=0;i<routes.Length;i++)Check(routes[i].Active,"Eastbank route "+i);
                Debug.Log($"Haven Eastbank {city.Stats.Population} residents, {city.Stats.Jobs} jobs, {city.Stats.BusRiders} bus riders, {city.Stats.Disconnected} disconnected");
            }finally{Bay.Delta=previous;}
            Debug.Log($"Haven project checks passed. Verified all {choices} choices, isolated utilities, permit delays and occupancy.");
        }
    }
}
