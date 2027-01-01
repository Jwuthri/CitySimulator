#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        // One founding save per layout and yard location. Every intervention
        // gets its own wait, including the same tax and staffing decisions.
        public static void Viability25(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
            using var log=new StreamWriter(Path.Combine(Folder,"months.csv"));
            log.WriteLine("plan,layout,buy,age,capital,repaid,openingCash,cash,debt,front,waitFront,added,people,employed,pupils,operations,service,property,recurring,income,landTax,roads,power,water,school,yard,peakPower,powerSupply,peakWater,waterSupply,outageDays,crew,recruits,peakWaste,capacity,missed,growingDays,pile,emergency,residual,streak,firstPass");
            foreach(bool homes in new[]{false,true}){
                string layout=homes?"homes":"mixed";
                string Found(int yard){
                    using var town=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
                    Purchase(town,20,16,homes,yard);
                    for(int i=0;i<90;i++)town.Step();
                    return JsonUtility.ToJson(new Decision{state=town.CaptureState(),tiles=town.Tiles,side=Side});
                }
                string original=Found(14),near=Found(23);
                void Trial(string name,bool closer=false,int land=0,bool repay=false,int utility=100,
                    int school=100,int crew=0,bool infill=false,bool housing=false,bool tax=false){
                    var wait=new int[25];
                    foreach(int buy in new[]{0,4,16}){
                        var branch=JsonUtility.FromJson<Decision>(closer?near:original);
                        using var sim=new CitySim(branch.tiles,Side,branch.state);
                        var s=sim.State;var basis=CashBasis.At(s);
                        int yard=Lot(closer?23:14,21);
                        if(tax)sim.SetTax(0,s.Rates.Low+1);
                        if(land!=0){s.LandRate=land;sim.Refresh();}
                        if(utility!=100||school!=100){
                            sim.Tiles[Lot(12,21)].serviceCut=sim.Tiles[Lot(13,21)].serviceCut=(byte)(100-utility);
                            sim.Tiles[Lot(15,21)].serviceCut=(byte)(100-school);
                            sim.Refresh();
                        }
                        int paid=repay?sim.Repay():0;
                        int price=buy==0?0:Purchase(sim,28,buy,housing);
                        if(infill)price+=Purchase(sim,20,4,infill:true);
                        int opening=s.Money;
                        Require(opening>0&&basis.cash-opening==price+paid,"182 purchase");
                        int streak=0,first=0,recruits=0,emergency=0;
                        long property=basis.sources.property;
                        for(int age=30;age<=720;age+=30){
                            // Hire through the normal candidate list, including
                            // transfers only when there is no unemployed candidate.
                            for(int slot=sim.Tiles[yard].jobs;slot<crew;slot++){
                                var candidates=new List<Citizen>();
                                sim.Candidates(yard,false,candidates);
                                if(candidates.Count==0)sim.Candidates(yard,true,candidates);
                                if(candidates.Count==0)break;
                                var hire=candidates[0];
                                Require(sim.Recruit(yard,hire.Id,hire.Work),"182 hire");
                                recruits++;
                            }
                            int outages=0,growing=0,power=0,water=0;
                            long missed=0,peak=0;
                            for(int d=1;d<=30;d++){
                                sim.Step();
                                Require(s.Day==60+age+d&&basis.Unexplained(s)==0,"182 day "+s.Day);
                                Balance(sim);
                                var w=sim.LastWaste;var stats=sim.Stats;
                                emergency+=sim.EmergencyLoan;
                                power=Math.Max(power,stats.PowerUsed);water=Math.Max(water,stats.WaterUsed);
                                bool off=stats.Unserved>0||stats.PowerUsed>stats.PowerCapacity||stats.WaterUsed>stats.WaterCapacity;
                                for(int j=0;j<sim.BuildingCount;j++){
                                    var t=sim.Tiles[sim.BuildingId(j)];
                                    if(t.build>0||t.level==0)continue;
                                    if(!t.power||!t.water)off=true;
                                }
                                // Today's work must not be masked by clearing old piles.
                                long shortfall=w.newWaste;
                                foreach(var load in w.loads)if(!load.arrears)shortfall-=load.units;
                                Require(shortfall>=0,"182 pickups");
                                missed+=shortfall;
                                if(off)outages++;
                                if(w.backlog>w.opening||w.overflow>0)growing++;
                                peak=Math.Max(peak,w.newWaste);
                            }
                            var m=s.MonthlyAccounts[^1];var bill=m.bill;var b=sim.Stats;
                            long taxPaid=m.settled.sources.property-property;
                            property=m.settled.sources.property;
                            long net=m.Recurring(taxPaid);
                            int front=0;
                            foreach(var row in s.rows)front+=row.now.occupied*Grid.Size;
                            if(buy==0)wait[age/30]=front;
                            int baseline=wait[age/30],added=front-baseline;
                            bool viable=added>0&&net>0&&outages==0&&emergency==0&&missed==0&&growing==0;
                            streak=viable?streak+1:0;
                            if(streak==3&&first==0)first=age;
                            var station=sim.Tiles[yard];
                            log.WriteLine($"{name},{layout},{buy},{age},{price},{paid},{opening},{s.Money},{s.Debt},{front},{baseline},{added},{b.Population},{b.Employed},{b.Students},{m.paid},{m.service},{taxPaid},{net},{b.Income},{b.LandTax},{bill.roads},{bill.power},{bill.water},{bill.schools},{bill.waste},{power},{b.PowerCapacity},{water},{b.WaterCapacity},{outages},{station.jobs},{recruits},{peak},{Catalog.ReadyCapacity(station)},{missed},{growing},{sim.LastWaste.backlog},{emergency},{basis.Unexplained(s)},{streak},{first}");
                        }
                        log.Flush();
                    }
                    Debug.Log($"Street182 {layout} {name}");
                }
                Trial("control");
                Trial("closer",closer:true);
                Trial("infill",infill:true);
                Trial("housing",housing:true);
                Trial("lowTax",tax:true);
                Trial("repay",repay:true);
                Trial("utilities",utility:20);
                Trial("school",school:10);
                Trial("recruit",crew:2);
                Trial("land",land:5);

                // Isolate each step of the recovery before trying land tax.
                Trial("staffed",closer:true,crew:2);
                Trial("fit",closer:true,crew:2,utility:20);
                Trial("noLand",closer:true,crew:2,utility:20,repay:true);
                Trial("smallSchool",closer:true,crew:2,utility:20,repay:true,school:10);
                Trial("keepLoan",closer:true,crew:2,utility:20,land:5);
                for(int step=1;step<=5;step++)
                    Trial("rate"+step,closer:true,crew:2,utility:20,repay:true,land:step);
            }
            Debug.Log("Street182 complete");
        }
    }
}
#endif
