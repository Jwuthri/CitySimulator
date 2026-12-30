#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.NeighborhoodChecks.Run
    public static class NeighborhoodChecks
    {
        const int n=64;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Neighborhood check failed. "+detail);
        }
        public static void Run(){
            using var sim=new CitySim(NewBuildingChecks.Plots(),n,new CityState{Money=50000000});
            for(int day=0;day<360;day++)sim.Step();
            var now=sim.NeighborhoodsNow.ToArray();
            Check(now.Length>1&&now[0].day==360,"A close every month");
            Check(now.Sum(p=>p.people)==sim.Stats.Population,$"{now.Sum(p=>p.people)} people in neighborhoods, {sim.Stats.Population} in the city");
            Check(now.Sum(p=>p.homes)==sim.Market.Units&&now.Sum(p=>p.households)==sim.Market.Households,"Homes and households add up");
            Check(now.Sum(p=>p.firms)>0&&now.All(p=>p.staff<=p.posts&&p.closed<=p.firms),"Firms and posts");
            Check(sim.NeighborhoodHistory(now[0].zone).Select(p=>p.day).SequenceEqual(sim.NeighborhoodHistory(now[0].zone).Select(p=>p.day).Distinct()),
                "One record a month");

            var names=new HashSet<string>();
            for(int zone=1;zone<=256;zone++)Check(names.Add(sim.NeighborhoodName(zone)),"Two neighborhoods named "+sim.NeighborhoodName(zone));

            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
            using var copy=new CitySim((Tile[])sim.Tiles.Clone(),n,saved);
            Check(copy.State.Neighborhoods.SequenceEqual(sim.State.Neighborhoods),"A reload keeps every record");

            // Forty years stay small, because old months become quarters.
            for(int day=390;day<=40*360;day+=30)sim.RecordNeighborhoods(day);
            var days=sim.NeighborhoodHistory(now[0].zone).Select(p=>p.day).ToArray();
            Check(days.Length<=121+121&&days.Contains(40*360-30)&&days.Contains(720)&&!days.Contains(750),days.Length+" records after 40 years");
            Debug.Log($"Neighborhood checks passed. {now.Length} neighborhoods, {days.Length} records each after 40 years.");
        }
    }
}
#endif
