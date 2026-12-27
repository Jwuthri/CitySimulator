using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class CityChecks
    {
        public static void Run(){
            bool delta=Bay.Delta;
            int world=Bay.World;
            try{
                Bay.Delta=false;
                for(int city=1;city<=4;city++){
                    Bay.World=city;
                    var map=Bay.Generate(true);
                    int landmark=WorldCities.Landmark(city);
                    if(map[landmark].kind!=(city==2?Kind.Road:Kind.Park))
                        throw new InvalidOperationException("Incorrect landmark site for city "+city);
                    int[][] stops=WorldCities.Routes(city);
                    var saved=Array.ConvertAll(stops,ids=>new BusLine{stops=ids});
                    using var sim=new CitySim(map,N);
                    using var bus=new BusNetwork(sim,null,false,saved);
                    sim.Refresh();
                    int population=sim.Stats.Population,riders=sim.Stats.BusRiders;
                    if(!bus.Lines[0].Active||!bus.Lines[1].Active||riders==0)
                        throw new InvalidOperationException("Disconnected bus service in city "+city);
                    for(int i=0;i<60;i++)sim.Step();
                    if(sim.Stats.Unserved!=0||sim.Stats.Disconnected!=0||sim.Stats.Population==0)
                        throw new InvalidOperationException("Incomplete services in city "+city);
                    Debug.Log($"Haven city {city} checks passed. Residents {population} to {sim.Stats.Population} in 60 days. Opening bus riders {riders}.");
                }
            }finally{Bay.World=world;Bay.Delta=delta;}
        }
    }
}
