using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisMobility
    {
        internal readonly Dictionary<int,int> measuredRoads=new();
        internal int roadHour=-1;
        internal float intensity=1,truckShare=.03f,vanShare=.07f,twoWheel=.125f;
        float parcPeak;
        internal int SensorPressure(int tile)=>measuredRoads.TryGetValue(tile,out var n)?n:0;
        internal void MeasureRoads(int h){
            if(Data==null)return;
            int day=date.DayOfWeek==System.DayOfWeek.Sunday||city.Region.entries.Holiday(date)?2:
                date.DayOfWeek==System.DayOfWeek.Saturday?1:0;
            int slot=24*day+h;
            if(roadHour==slot)return;
            roadHour=slot;
            var mix=Data.mix;
            int i=slot*6;
            float motor=Max(1,mix[i]+mix[i+1]+mix[i+2]);
            truckShare=mix[i+2]/motor;vanShare=mix[i+1]/motor;
            twoWheel=mix[i+3]/(motor+mix[i+3]);
            // Passenger-car equivalents include buses and the space shared with bikes.
            float volume=motor+mix[i+2]+mix[i+3]*.45f+mix[i+4]*2+mix[i+5]*.18f;
            intensity=Clamp(volume/340,.15f,1.65f);
            measuredRoads.Clear();
            int profile=longWeekend?72+h:slot;
            float squared=0;int sites=0;
            foreach(var site in Data.counters){
                int baseline=site.baseline[profile];
                site.flow=baseline;
                site.busy=site.occupancy[profile];
                if(baseline<0)continue;
                // Estimate relative extra demand at the busiest part of a game
                // for roads without loops. A fall in flow can coincide with queues.
                float peak=0;
                for(int j=0;j<6;j++){
                    float change=site.deltaK[j]*1.35f+site.delta[j]*.007f;
                    peak=Max(peak,change);
                }
                float relativePeak=peak/Max(4,site.busy*1.35f+baseline*.007f);
                squared+=Min(1,relativePeak*relativePeak);sites++;
                foreach(var w in today)if(Parc(w)){
                    int relative=h-RoundToInt(w.start/60)+3;
                    if((uint)relative>=6)continue;
                    float flow=site.delta[relative],occupation=site.deltaK[relative];
                    int dayKey=date.Year*10000+date.Month*100+date.Day;
                    if(season.response.TryGetValue((site.id,dayKey),out var estimate)||
                       season.response.TryGetValue((site.id,0),out estimate)){
                        flow=Lerp(flow,estimate.q[relative],.35f);
                        occupation=Lerp(occupation,estimate.k[relative],.35f);
                    }
                    site.flow=Max(0,site.flow+RoundToInt(flow));
                    site.busy=Clamp(site.busy+occupation,0,100);
                }
                // Do not add neighbouring counters repeatedly on shared road cells.
                float busy=(site.busy*1.35f+site.flow*.007f)/TravelSpeed;
                int u=RoundToInt(site.x/16f),v=RoundToInt(site.z/16f);
                for(int z=Max(0,v-7);z<=Min(Grid.N-1,v+7);z++)
                for(int x=Max(0,u-7);x<=Min(Grid.N-1,u+7);x++){
                    int cell=Grid.Index(x,z);
                    if(city.Tiles[cell].kind!=Kind.Road)continue;
                    int n=RoundToInt(busy*(1-((u-x)*(u-x)+(v-z)*(v-z))/49f));
                    if(n>SensorPressure(cell))measuredRoads[cell]=Min(52,n);
                }
            }
            Spillback();
            parcPeak=sites==0?1:Sqrt(squared/sites);
        }
        internal int PassingDemand(int original)=>RoundToInt(original*Lerp(1,intensity,.65f));
        internal int PassingVehicle(int id){
            float roll=(Geo.Hash((uint)id+21751u)%10000)*.0001f;
            return roll<truckShare?6:roll<truckShare+vanShare?7:
                roll<truckShare+vanShare+.02f?4:StreetVehicles.PrivateModel(id);
        }
    }
}
