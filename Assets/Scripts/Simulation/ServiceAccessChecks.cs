#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Haven
{
    public static class ServiceAccessChecks
    {
        const int N=24, Home=9*N+10, Road=Home+N, Cut=Road+2;
        static void Check(bool ok,string why){
            if(!ok)throw new InvalidOperationException("Service access check failed. "+why);
        }
        static Tile[] Streets(int people){
            var map=new Tile[N*N];
            for(int i=3;i<=21;i++)map[10*N+i].kind=Kind.Road;
            map[Home]=new Tile{kind=Kind.Homes,level=4,people=people};
            map[Road+N-4].kind=Kind.Power;
            map[Road+N-3].kind=Kind.Water;
            return map;
        }
        static void Bypass(Tile[] map){
            for(int i=Cut-1;i<=Cut+1;i++)map[i+N].kind=Kind.Road;
        }

        public static void RotatingOutages(){
            const int clinic=Home+1,school=Home+2;
            foreach(bool power in new[]{true,false}){
                var map=new Tile[N*N];
                for(int x=4;x<20;x++)map[10*N+x]=new Tile{kind=Kind.Road,mapped=true};
                map[Home]=new Tile{kind=Kind.Homes,level=4,people=20,mapped=true};
                map[clinic]=new Tile{kind=Kind.Clinic,mapped=true};
                map[school]=new Tile{kind=Kind.School,mapped=true};
                int load=0;
                foreach(int id in new[]{Home,clinic,school})
                    load+=power?Catalog.PowerLoad(map[id]):Catalog.WaterLoad(map[id]);
                int supply=load*3/4;
                using var sim=new CitySim(map,N,new CityState{ImportedGrid=true,Money=1000000,
                    InheritedPower=power?supply:1000,InheritedWater=power?1000:supply});
                int clinicDays=0,schoolDays=0;
                bool care=false,education=false;
                for(int day=0;day<400;day++){
                    if(day>0)sim.Step();
                    bool clinicOpen=map[clinic].power&&map[clinic].water;
                    bool schoolOpen=map[school].power&&map[school].water;
                    if(day%4==0){care=clinicOpen;education=schoolOpen;}
                    Check(care==clinicOpen&&education==schoolOpen,"outage changed mid-rotation");
                    if(care)clinicDays++;
                    if(education)schoolDays++;
                    Check(map[Home].health==care && sim.Provider(Home,Kind.Clinic)==(care?clinic:-1) &&
                        sim.Stats.HealthCoverage==(care?100:0),"clinic outage coverage on day "+day);
                    Check(map[Home].education==education && sim.Provider(Home,Kind.School)==(education?school:-1) &&
                        sim.Stats.EducationCoverage==(education?100:0),"school outage coverage on day "+day);
                }
                int expected=4*(100*supply/load);
                Check(clinicDays==expected&&schoolDays==expected,
                    $"unbalanced outages ({power} power) {clinicDays}/{schoolDays} days, expected {expected}");
                sim.State.InheritedPower=sim.State.InheritedWater=1000;sim.Refresh();
                Check(map[Home].health&&map[Home].education,"coverage did not recover after utility repair");
            }
            Debug.Log("Rotating outage checks passed for schools and clinics.");
        }

        public static void Vehicles(){
            var map=Streets(80);
            int depot=Home+4;
            for(int i=0;i<3;i++)map[depot+i]=new Tile{kind=(Kind)((int)Kind.Waste+i),level=1};
            using var sim=new CitySim(map,N);
            var forecast=new int[map.Length];
            for(int minute=0;minute<1440;minute+=180)for(int i=1;i<3;i++){
                int crew=0;
                for(int slot=0;slot<map[Home].people;slot++)
                    if(sim.TryResident(Home,slot,out var c)&&c.Work==depot+i&&!c.Absent&&c.StartMinute<=minute&&minute<c.EndMinute)crew++;
                Check(sim.PresentAt(depot+i,minute)==crew,map[depot+i].kind+" crew at minute "+minute);
            }
            void Coverage(bool connected){
                for(int i=0;i<3;i++){
                    int id=depot+i;
                    sim.ProjectCoverage(id,map[id],forecast,false);
                    Check(map[id].jobs>0&&map[Home].power&&map[Home].water,"lost staff or mains");
                    Check((map[Home].coverage[i]>0)==connected&&map[Home].coverage[i]==map[id].coverage[i],
                        map[id].kind+" crossed a road closure or missed a reachable home");
                    Check(forecast[Home]==map[Home].coverage[i],"forecast differs from live coverage");
                }
                var study=new CollectionStudy(sim,N,false);
                study.groups.Add(map[Home].group);
                study.Collect();
                Check(study.Supply(Home)==map[Home].coverage.x,"street preview crossed a truck cut");
                if(!connected)Check(sim.PickupAt(Home,out _)==PickupLimit.Access,"missing truck access warning");
                Check((map[depot].collectionStop==Home+1)==connected,"wrong collection stop");
            }
            Coverage(true);
            map[Cut].design=Catalog.Pedestrian;
            sim.Refresh();
            Debug.Log($"Service access  pedestrian cut  {map[Home].coverage.x} waste, {map[Home].coverage.y} police, {map[Home].coverage.z} fire");
            Coverage(false);
            map[Home].refuse=14;sim.Refresh();
            sim.Step();
            Check(map[Home].refuse>14&&map[depot].cleared==0,"unreachable backlog collected");
            map[Cut].design=Catalog.OneWay;map[Cut].turns=5;
            sim.Refresh();Coverage(false);
            map[Cut].turns=15;sim.Refresh();Coverage(false);
            Bypass(map);sim.Refresh();Coverage(true);
            sim.Step();
            Check(map[Home].refuse==0&&map[depot].cleared>0,"backlog not cleared after repair");
            map[Road].design=Catalog.Pedestrian;
            sim.Refresh();Coverage(false);
        }

        public static void Ambulances(){
            const int clinic=Home+4,other=Home-6;
            var map=Streets(8);
            map[clinic]=map[other]=new Tile{kind=Kind.Clinic,level=1,design=1};
            var people=new CitizenRecord[8];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{Id=i+1,Home=Home,Work=i<3?clinic:i<6?other:-1,
                BirthDay=-(i<6?30:70)*360,Health=89,Leisure=80,Career=new Career{Field=Kind.Clinic,Practice=200}};
            var call=new Visit{Call=-8,Travel=6,Priority=Acuity.Critical,Service=Department.Trauma,
                Dispatch=Visit.Pending,Arrival=Visit.Pending,Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending};
            var walk=new Visit{Call=-4,Travel=9,Priority=Acuity.Routine,Dispatch=-4,
                Arrival=5,Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending};
            var cases=new[]{new Handover{Slot=6,Id=7,Address=clinic+1,Visit=call},
                new Handover{Slot=7,Id=8,Address=clinic+1,Visit=walk}};
            using var sim=new CitySim(map,N,new CityState{Citizens=people,HospitalCases=cases});
            Citizen Patient(){
                Check(sim.TryCitizen(7,out var p)&&p.Visit.Call==-8&&p.Visit.Emergency,"lost overnight call");
                return p;
            }
            Check(Patient().ClinicLot==clinic&&Patient().Visit.Unit>0,"no ambulance on open street");
            map[Cut].design=Catalog.Pedestrian;sim.Refresh();
            var rerouted=Patient();
            Debug.Log($"Service access  ambulance dispatched from {rerouted.ClinicLot}, reachable clinic {other}");
            Check(rerouted.ClinicLot==other&&rerouted.Visit.Unit>0&&rerouted.Visit.Start<1440,"did not transfer to reachable clinic");
            map[Road-2].design=Catalog.Pedestrian;sim.Refresh();
            var blocked=Patient();
            Check(blocked.Visit.Dispatch==Visit.Pending&&blocked.Visit.Unit==0&&blocked.Visit.Start==Visit.Pending&&
                blocked.Visit.Status(0)=="No road route"&&!blocked.RoadTrip(.05f,out _,out _,out _),"phantom dispatch through foot street");
            Check(sim.TryCitizen(8,out var patient)&&patient.Travel==TravelMode.Walk&&patient.Visit.Start<1440,
                "walk-in patient lost access to care");
            using(var saved=new CitySim((Tile[])map.Clone(),N,sim.CaptureState())){
                Check(saved.TryCitizen(7,out var wait)&&wait.Visit.Dispatch==Visit.Pending&&wait.Visit.Call==-8,"lost wait on reload");
            }
            map[Cut].design=Catalog.OneWay;map[Cut].turns=5;sim.Refresh();
            Check(Patient().Visit.Dispatch==Visit.Pending,"one-way trap");
            Bypass(map);sim.Refresh();
            var restored=Patient();
            Check(restored.ClinicLot==clinic&&restored.Visit.Unit>0&&restored.Visit.Start<1440,"did not resume after repair");
            int response=restored.Visit.Arrival-restored.Visit.Dispatch-restored.Visit.Travel-6;
            Check(response>restored.Visit.Travel,"return detour omitted from response time");
            Check(restored.RoadTrip((restored.Visit.Dispatch+response*.5f)/60,out int from,out int to,out float progress)&&
                from==clinic&&to==Home&&Math.Abs(progress-.5f)<.001f,"ambulance animation ignored response time");
            Debug.Log($"Service access  ambulance  {response} min to home, {restored.Visit.Travel} min to clinic");
        }

        public static void Schools(){
            const int first=Home+1,second=Home+6;
            var map=Streets(36);
            map[first]=map[second]=new Tile{kind=Kind.School,level=1,serviceCut=90};
            var people=new CitizenRecord[36];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{Id=i+1,Home=Home,
                Work=i==0?first:i==1?second:-1,BirthDay=-(i<2?30:10)*360,Health=89,Leisure=80};
            using var sim=new CitySim(map,N,new CityState{Citizens=people});
            int seats=Catalog.PupilsPerTeacher;
            Debug.Log($"Service access  schools  {sim.Report(first).Enrollment} + {sim.Report(second).Enrollment} enrolled, {sim.Report(first).TurnedAway} waiting");
            Check(map[first].jobs==1&&map[second].jobs==1,"missing teachers");
            Check(sim.Report(first).Enrollment==seats&&sim.Report(second).Enrollment==34-seats&&
                sim.Report(first).TurnedAway==0&&sim.Stats.Students==34,"children turned away with available seats");
            Check(sim.TryCitizen(36,out var child)&&child.School==second,"student itinerary differs from register");
            // Keep the displaced teacher available while the school is closed.
            Check(sim.SetHiring(Road+N-4,true)&&sim.SetHiring(Road+N-3,true),"utility staffing setup");
            map[second].serviceCut=100;sim.Refresh();
            Check(sim.Stats.Students==seats&&sim.Report(first).TurnedAway==34-seats,"closed school retained pupils");
            map[second].serviceCut=90;sim.Refresh();
            Debug.Log($"Service access  reopened  {map[first].jobs} + {map[second].jobs} teachers, {sim.Stats.Students} students, {Catalog.Funding(map[second])}% funding, {Catalog.JobCapacity(map[second])} posts");
            Check(sim.Stats.Students==34,"reopened seats ignored");
            map[first].serviceCut=100;sim.Refresh();
            Check(sim.Provider(Home,Kind.School)==second&&sim.Stats.Students==seats,"wrong replacement school");
            map[first].serviceCut=90;
            map[Cut]=default;sim.Refresh();
            Check(sim.Stats.Students==seats,"alternative school on a separate network");

            // The second catchment is processed later in address order. Its
            // local pupils must keep priority when only four seats are spare.
            map[Cut].kind=Kind.Road;
            const int neighbour=Home+7;
            map[neighbour]=new Tile{kind=Kind.Homes,level=4,people=20};
            Array.Resize(ref people,56);
            for(int i=36;i<people.Length;i++)people[i]=new CitizenRecord{Id=i+1,Home=neighbour,Work=-1,
                BirthDay=-10*360,Health=89,Leisure=80};
            using var busy=new CitySim(map,N,new CityState{Citizens=people});
            Check(busy.Stats.Students==2*seats&&busy.Report(second).TurnedAway==0&&busy.Report(first).TurnedAway==6,
                "overflow took local pupils' seats");
            Check(busy.TryCitizen(56,out var local)&&local.School==second,"last local child turned away");
        }
    }
}
#endif
