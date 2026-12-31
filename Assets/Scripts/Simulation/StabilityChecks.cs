#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Two small towns left alone for five years, one short of workers and one
    // short of jobs. Their numbers may move, but none may run away, no dollar may
    // appear and a second run must end the same.
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.StabilityChecks.Run
    public static class StabilityChecks
    {
        const int n=64,years=5,Quarter=90;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Stability check failed. "+detail);
        }

        static CitySim Town(bool offices){
            var map=NewBuildingChecks.Plots();
            if(!offices)for(int i=0;i<map.Length;i++)if(map[i].kind==Kind.Offices)map[i].kind=Kind.Homes;
            // Every street gets a school, a clinic, a park and a fire station.
            var services=new[]{Kind.School,Kind.Clinic,Kind.Park,Kind.Fire};
            for(int row=8;row<=40;row+=8)for(int k=0;k<services.Length;k++)
                map[(row+1)*n+15+k*10]=new Tile{kind=services[k]};
            return new CitySim(map,n,new CityState{Money=50000000});
        }

        public static void Run(){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            HousingBook.Proof=true; // The audit throws on the day that money appears or disappears.
            try{
                foreach(bool offices in new[]{true,false}){
                    string first=Live(offices,true),second=Live(offices,false);
                    Check(first==second,"Two runs end differently\n"+first+"\n"+second);
                }
            }finally{HousingBook.Proof=false;}
            Debug.Log(FormattableString.Invariant($"Stability checks passed. Two towns kept their people, jobs, homes, firms, rents and banks for {years} years, twice with the same result, in {clock.Elapsed.TotalSeconds:F0} s."));
        }

        static string Live(bool offices,bool report){
            using var sim=Town(offices);
            string town=offices?"Short of workers":"Short of jobs";
            var shut=new bool[n*n];
            int failures=0,peak=0,rent=0;
            for(int day=1;day<=years*360;day++){
                sim.Step();
                for(int lot=0;lot<n*n;lot++){
                    if(!Catalog.Business(sim.Tiles[lot].kind))continue;
                    bool closed=sim.Report(lot).Bankrupt;
                    if(closed&&!shut[lot])failures++;
                    shut[lot]=closed;
                }
                if(day%Quarter!=0)continue;
                var s=sim.Stats;var m=sim.Market;
                int firms=0,burnt=0;long units=0,vacant=0,excess=0;
                for(int lot=0;lot<n*n;lot++){
                    var t=sim.Tiles[lot];
                    if(t.level==0||t.build>0)continue;
                    if(Catalog.Business(t.kind))firms++;
                    if(t.kind!=Kind.Homes)continue;
                    // A family can retain a unit after capacity falls. Surplus
                    // households on one lot cannot occupy vacancies on another.
                    var q=sim.Property(lot);
                    units+=q.Units;
                    int available=q.Units-q.Households-q.ExtraUnits;
                    vacant+=Math.Max(0,available);
                    excess+=Math.Max(0,-available);
                    if(t.condition.damage>0)burnt++;
                }
                double Share(long part,long whole)=>100.0*part/Math.Max(1,whole);
                double jobless=Share(s.seekingToday,s.Employed+s.seekingToday),posts=Share(s.Jobs-s.Employed,s.Jobs),
                    homes=Share(vacant,units),failed=Share(failures,firms),homeless=Share(m.Homeless,m.Households);
                long capital=Enumerable.Range(0,HousingBook.Banks).Min(b=>sim.Book.Capital(b));
                string now=FormattableString.Invariant($"{town}, day {day}: {s.Population} people, {jobless:F1}% jobless, {posts:F1}% of posts and {homes:F1}% of homes empty, {excess} units over capacity, {homeless:F1}% homeless, {failures} of {firms} firms failed, rent {m.AverageRent}, weakest bank {capital}, {burnt} burnt homes");
                if(report&&day%360==0)Debug.Log("Stability "+now);
                failures=0;peak=Math.Max(peak,s.Population);
                Check(capital>0,"A bank has lost its capital. "+now);
                Check(failed<=5,"Firms fail in rows. "+now);
                Check(burnt<=4,"Burnt homes pile up. "+now);
                Check(s.Population*100L>=peak*95L,$"People leave, there were {peak}. "+now);
                Check(jobless<=25&&posts<=35&&homes<=20&&homeless<=20,"The town is out of balance. "+now);
                if(day<=360){rent=m.AverageRent;continue;}
                // The first year is the building boom. After it, both towns settle.
                // Homes still go up until about day 510. A small change in the loan rate
                // decides whether two or three crews build them, which moves that by a month.
                Check((posts<=15||day<540)&&jobless<=20,"Jobs and workers drift apart. "+now);
                Check(m.AverageRent*100L>=rent*75L&&m.AverageRent*100L<=rent*125L,$"Rents run away from {rent}. "+now);
            }
            return sim.State.Money+" "+sim.Book.Worth()+" "+sim.Homes.Digest();
        }
    }
}
#endif
