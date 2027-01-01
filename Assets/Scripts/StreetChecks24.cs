#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace Haven {
    public sealed partial class Mayor {
        internal static int YardUpgrade(Tile next)=>UpgradeCost(next);
    }
    public static partial class StreetChecks23 {
        static string Folder=>Environment.GetEnvironmentVariable("TIDE24");
        static void Assert24(bool ok,string msg){
            if(!ok)throw new InvalidOperationException(msg);
        }
        static Decision LoadTown(string name){
            using var file=File.OpenRead(Path.Combine(Folder,"../Block23",name+"-90.json.gz"));
            using var stream=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Decompress);
            using var reader=new StreamReader(stream);
            return JsonUtility.FromJson<Decision>(reader.ReadToEnd());
        }
        static void Balance(CitySim sim){
            var w=sim.LastWaste;
            Assert24(w.opening+w.newWaste==w.Collected+w.backlog+w.overflow,"Waste balance day "+sim.State.Day);
        }
        static void AuditTown(string layout,StreamWriter output){
            var saved=LoadTown(layout);
            using var sim=new CitySim(saved.tiles,Side,saved.state);
            var at=Lot(14,21);
            var yard=sim.Tiles[at];
            foreach(int x in new[]{14,23})foreach(int y in new[]{20,28}){
                var ring=new ServiceRing(Side,Lot(x,21),yard,false);
                var covered=new HashSet<int>();
                while(ring.Next(out int id))covered.Add(id);
                int count=0;
                for(int k=0;k<16;k++)if(covered.Contains(Lot(15+2*(k%8)+k/8,y+(k<8?-1:1))))count++;
                Assert24(count==(x==23?16:y==20?12:9),"167 radius "+count);
            }
            using var fresh=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
            Purchase(fresh,20,16,layout=="homes");
            fresh.State.rows[0].collection=new StreetCollection{tracked=true,yard=at+1};
            Decision checkpoint=null;
            for(int d=1;d<=91;d++){
                fresh.Step();Balance(fresh);
                var c=fresh.State.rows[0].collection;
                if(c.opening.day>0&&c.week.day==0&&checkpoint==null)
                    checkpoint=JsonUtility.FromJson<Decision>(JsonUtility.ToJson(new Decision{tiles=fresh.Tiles,state=fresh.CaptureState()}));
            }
            var record=fresh.State.rows[0].collection;
            Assert24(checkpoint!=null&&record.week.day==record.opening.day+7&&record.month.day==record.opening.day+30,"173 checkpoint dates");
            using(var again=new CitySim(checkpoint.tiles,Side,checkpoint.state)){
                while(again.State.Day<record.month.day)again.Step();
                Assert24(again.State.rows[0].collection.Equals(record),"173 reload totals "+layout);
            }
            Debug.Log($"Street24 PASS 173 {layout} reload {record.opening.day}/{record.week.day}/{record.month.day}");
            var before=(Tile[])sim.Tiles.Clone();
            sim.Step();Balance(sim);
            Debug.Log($"Street24 {layout} day 91 fresh backlog {fresh.LastWaste.backlog}, archived reload {sim.LastWaste.backlog}");
            var w=sim.LastWaste;
            foreach(int id in sim.State.rows[0].lots){
                var t=sim.Tiles[id];
                int current=0,old=0;
                foreach(var p in w.loads)if(p.lot==id){if(p.arrears)old+=p.units;else current+=p.units;}
                int generated=t.refuse+old+current-before[id].refuse;
                Assert24(current==t.coverage.x&&generated>=current,"167 lot "+id);
                var why=sim.PickupAt(id,out _);
                output.WriteLine($"{layout},{id},{before[id].refuse},{generated},{current},{old},{t.refuse},{why}");
            }
            sim.Refresh();
            int money=sim.State.Money;
            var projected=new int[sim.Tiles.Length];
            var existing=new CollectionStudy(sim,Side,sim.State.Outreach);
            existing.groups.Add(sim.Tiles[at].group);
            existing.Collect();
            foreach(int id in sim.State.rows[0].lots)
                Assert24(existing.Supply(id)==sim.Tiles[id].coverage.x,"169 unchanged address "+id);
            var retired=sim.State.rows[0];retired.fees=(int[])retired.fees.Clone();
            Array.Fill(retired.fees,-1);
            Assert24(sim.StreetMisses(retired)==0,"173 retired doors");
            var study=new CollectionStudy(sim,Side,sim.State.Outreach);
            yard=sim.Tiles[at];study.groups.Add(yard.group);
            yard.jobs=1;
            Assert24(Catalog.ReadyCapacity(yard)==120,"170 first crew");
            foreach(int x in new[]{14,23}){
                int id=Lot(x,21),street=Lot(x,20);
                sim.ProjectCoverage(id,yard,projected,sim.State.Outreach,street);
                var empty=yard;empty.jobs=0;
                study.candidate=(id,empty,street);
                study.Collect(first:true);
                foreach(int title in sim.State.rows[0].lots)
                    Assert24(study.Supply(title)==projected[title],"169 allocation "+title);
            }
            Assert24(sim.State.Money==money,"169 hover cost");
            Debug.Log("Street24 PASS 169–170 replacement, overlapping yards and first crew "+layout);
        }
        static int Intervene(CitySim sim,string test,int id){
            var s=sim.State;
            if(test=="outreach"){s.Outreach=true;sim.Refresh();}
            if(test=="expand"){
                var next=sim.Tiles[id];next.quality++;
                int price=Mayor.YardUpgrade(next)+Math.Max(0,Catalog.Price(next)-Catalog.Price(sim.Tiles[id]));
                s.Money-=price;s.editSpend+=price;sim.Tiles[id]=next;sim.Refresh();
                return price;
            }
            if(test=="hire"||test=="locationHire"){
                var applicants=new List<Citizen>();
                sim.Candidates(id,false,applicants);
                if(applicants.Count==0)sim.Candidates(id,true,applicants);
                if(applicants.Count==0){Debug.Log("Street24 no available worker");return 0;}
                var person=applicants[0];var prior=sim.Tiles[id];
                int payroll=sim.Report(id).Payroll+sim.Offer(id,person).Salary;
                Assert24(sim.Recruit(id,person.Id,person.Work),"Recruitment");
                Assert24(sim.Report(id).Payroll==payroll,"170 first payroll");
                Assert24(!sim.Recruit(id,person.Id,person.Work),"Double recruitment");
                var next=sim.Tiles[id];
                Debug.Log($"Street24 worker from {person.Work} crew {prior.jobs}->{next.jobs} payroll {payroll} monthly {Catalog.Upkeep(prior)}->{Catalog.Upkeep(next)}");
            }
            return 0;
        }
        public static void Trial24(){
            Check24();
            using var rows=new StreamWriter(Path.Combine(Folder,"streets.csv"));
            foreach(string test in new[]{"control","location","hire","outreach","expand","short","locationHire"}){
                Debug.Log("Street24 starting "+test);
                Compare(false,test,rows);Compare(true,test,rows);rows.Flush();
            }
            Debug.Log("Street24 PASS 174 finished");
        }
        public static void Check24(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
            using var output=new StreamWriter(Path.Combine(Folder,"pickups.csv"));
            output.WriteLine("layout,id,opening,generated,served,arrearsCleared,remaining,reason");
            AuditTown("mixed",output);AuditTown("homes",output);
            ServiceAccessChecks.Vehicles();
            Mayor.CheckDraft23();
            Debug.Log("Street24 PASS 167–168 ledger, radius and truck access");
        }
    }
}
#endif
