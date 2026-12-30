#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace Haven
{
    // Neighborhoods on one street, far enough apart to have their own economy.
    public static class ZoneGrowthChecks
    {
        const int n=128,Road=8;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Zone growth check failed. "+detail);
        }

        public static void Run(){
            Economy();
            Debug.Log("Zone growth checks passed. Neighborhood totals add up, reach follows the streets, and reloads and repeated runs agree.");
        }

        static int At(int x,int side=-1)=>(Road+side)*n+x;
        // Homes and work at the left end, homes without work at the right end.
        static Tile[] Town(int gap=-1){
            var map=new Tile[n*n];
            for(int x=2;x<n-2;x++)if(x!=gap)map[Road*n+x].kind=Kind.Road;
            foreach(int x in new[]{4,100}){
                map[At(x,1)].kind=Kind.Power;map[At(x+1,1)].kind=Kind.Water;
            }
            for(int x=16;x<24;x++)map[At(x)]=new Tile{kind=Kind.Homes,level=3,people=40};
            for(int x=24;x<30;x++)map[At(x)]=new Tile{kind=x<27?Kind.Shops:Kind.Industry,level=3};
            for(int x=112;x<120;x++)map[At(x)]=new Tile{kind=Kind.Homes,level=3,people=40};
            return map;
        }
        static ZoneEconomy Around(CitySim sim,int lot)=>sim.EconomyAt(sim.ZoneFor(lot));

        static void Economy(){
            using var sim=new CitySim(Town(),n);
            for(int day=0;day<35;day++)sim.Step();
            sim.Refresh();Totals(sim); // Settle last night, then compare with the census.
            var busy=Around(sim,At(16));var quiet=Around(sim,At(112));
            Check(busy.ReachJobs>quiet.ReachJobs&&quiet.ReachJobs>0,"Homes next to work reach more of it "+busy.ReachJobs+" "+quiet.ReachJobs);
            Check(busy.Profit.x+busy.Profit.y!=0&&quiet.Profit.x==0&&quiet.Crews.x==0,"Profit belongs to the zone that earned it");

            // A reload and a second run see the same neighborhoods, on any number of threads.
            using var loaded=new CitySim((Tile[])sim.Tiles.Clone(),n,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState())));
            int workers=JobsUtility.JobWorkerCount;
            JobsUtility.JobWorkerCount=0;
            try{loaded.Step();}finally{JobsUtility.JobWorkerCount=workers;}
            sim.Step();
            Same(sim,loaded,"the day after a reload");

            // Cutting the street leaves the far homes nothing to reach.
            using var cut=new CitySim(Town(64),n);
            int before=quiet.ReachJobs;quiet=Around(cut,At(112));
            Check(quiet.ReachJobs<before&&quiet.ReachJobs<=quiet.Posts+Around(cut,At(100,1)).Posts&&Around(cut,At(16)).ReachJobs>0,"A cut street still reaches work "+quiet.ReachJobs+" "+before);
        }

        static void Totals(CitySim sim){
            long residents=0,posts=0,open=0,homes=0;
            for(int z=0;z<sim.ZoneCount;z++){
                var e=sim.EconomyAt(z);
                residents+=e.Residents;posts+=e.Posts;open+=e.Openings;homes+=e.Homes;
            }
            var s=sim.Stats;
            Check(residents==s.Population&&homes==s.Homes,"Residents and homes "+residents+" "+s.Population+" "+homes+" "+s.Homes);
            Check(posts==s.Labor.Posts&&open==s.Labor.Open,"Posts and openings "+posts+" "+s.Labor.Posts+" "+open+" "+s.Labor.Open);
        }

        static void Same(CitySim a,CitySim b,string when){
            Check(a.ZoneCount==b.ZoneCount,"Zones differ "+when);
            for(int z=0;z<a.ZoneCount;z++)
                Check(a.EconomyAt(z).Equals(b.EconomyAt(z)),"Neighborhood "+z+" differs "+when+"\n"+JsonUtility.ToJson(a.EconomyAt(z))+"\n"+JsonUtility.ToJson(b.EconomyAt(z)));
        }
    }
}
#endif
