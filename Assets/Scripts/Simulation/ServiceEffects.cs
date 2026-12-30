using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    internal sealed class ExposureReading
    {
        internal int air,filtered,unfiltered,roads,factory,rail,refuse,idling;
        internal int Noise=>Min(100,roads+factory+rail);
        internal int Source=>Noise==0?0:roads>=Max(factory,rail)?1:factory>=rail?2:3;
        internal int Scenario(int option){
            // The traffic term is separate in the live mood and value models.
            // The sandbox starts with air, not either of those penalized scores.
            int pollution=option==1?filtered:air;
            return Min(100,pollution+(option==2?0:refuse)+(option==3?idling/2:idling));
        }
        internal readonly List<(string source,int amount,int address)> contributors=new();
        internal static void NoiseAt(Tile[] tiles,int size,int id,out int roads,out int works,out int rail){
            roads=works=rail=0;
            for(int dx=-3;dx<=3;dx++)for(int dz=-3;dz<=3;dz++){
                int x=id%size+dx,z=id/size+dz;
                if((uint)x>=size||(uint)z>=size)continue;
                ref var t=ref tiles[x+z*size];int r=dx*dx+dz*dz;
                if(t.kind==Kind.Road)roads=Max(roads,(21+t.traffic)*3/(3+r));
                if(t.kind==Kind.Industry&&t.level>0)works=Max(works,240/(3+r));
                if(t.metroMask!=0||t.metroStop)rail=Max(rail,120/(3+r));
            }
        }
        internal ExposureReading(Tile[] tiles,int size,int id,bool filters){
            NoiseAt(tiles,size,id,out roads,out factory,out rail);
            int px=id%size,pz=id/size;
            for(int x=Max(0,px-12);x<=Min(size-1,px+12);x++)
            for(int z=Max(0,pz-12);z<=Min(size-1,pz+12);z++){
                int lot=x+size*z;
                ref var t=ref tiles[lot];
                if(t.lotParent!=0||t.build!=0)continue;
                int d=(x-px)*(x-px)+(z-pz)*(z-pz);
                if(t.kind==Kind.Industry&&t.level>0){
                    int dx=2*(px-x+t.west)-t.Width+1,dz=2*(pz-z+t.south)-t.Depth+1;
                    int distance=dx*dx+dz*dz;
                    if(distance<=100){
                        int gross=Catalog.Emissions(t);
                        int before=Max(1,gross*(100-distance)/100),after=Max(1,(gross*2/5)*(100-distance)/100);
                        filtered=Min(100,filtered+after);unfiltered=Min(100,unfiltered+before);
                        contributors.Add(("Industry",filters?after:before,lot));
                    }
                }
                if(d>9)continue;
                if(t.kind==Kind.Road&&t.traffic>0){
                    int queue=Min(25,t.traffic/(4+d));
                    if(queue>idling){
                        idling=queue;
                        contributors.RemoveAll(c=>c.source=="Traffic*");contributors.Add(("Traffic*",queue,lot));
                    }
                }
                if(Grid.Zoned(t.kind)&&t.refuse>0&&refuse<25){
                    int impact=Min(25-refuse,1+t.refuse/(5+d*3));
                    refuse+=impact;contributors.Add(("Waste*",impact,lot));
                }
            }
            air=tiles[id].pollution;
            contributors.Sort((a,b)=>a.amount==b.amount?a.address.CompareTo(b.address):b.amount.CompareTo(a.amount));
        }
    }

    internal struct YardForecast
    {
        internal int samples,active,slow,fast,remaining,daysMin,daysMax,delivered,diverted,left,alternative;
        internal long collected;
    }
    public sealed partial class CitySim
    {
        internal YardForecast ForecastYard(int id){
            var yard=Tiles[id];
            var q=new YardForecast{remaining=Max(0,Catalog.Storage(yard)-yard.refuse),alternative=-1};
            if(State.continuity!=null)foreach(var record in State.continuity){
                int count=record?.Delivery(id)??-1;
                if(count<0)continue;
                q.samples++;q.collected+=count;
                if(count==0)continue;
                q.active++;
                q.fast=Max(q.fast,count);q.slow=q.slow==0?count:Min(q.slow,count);
            }
            if(q.active>0){
                q.daysMin=(q.remaining+q.fast-1)/q.fast;
                // Allow for days without any deliveries.
                q.daysMax=(int)Ceiling((double)q.remaining*q.samples/q.active/q.slow);
            }
            if(LastWaste?.loads==null)return q;
            var loads=new Dictionary<int,int>();
            foreach(var drop in LastWaste.loads)if(drop.depot==id){
                q.delivered+=drop.units;
                loads[drop.lot]=loads.GetValueOrDefault(drop.lot)+drop.units;
            }
            // Keep existing rounds intact. Only unused capacity may take a diversion.
            int best=0;
            for(int i=0;i<BuildingCount&&q.diverted<q.delivered;i++){
                int other=BuildingId(i);var t=Tiles[other];
                if(other==id||t.kind!=Kind.Waste)continue;
                // The balance already excludes stored material. Deduct current
                // commitments from the daily crew budget only.
                int quota=Min(t.jobs,Catalog.JobCapacity(t))*Catalog.UnitsPerWorker(t.kind);
                int room=Min(Catalog.ReadyCapacity(t),quota-t.coverage.x-t.cleared);
                if(room<=0)continue;
                var ring=new ServiceRing(size,other,t,State.Outreach);
                int accepted=0;
                while(room>0&&ring.Next(out int lot)){
                    if(!loads.TryGetValue(lot,out int value)||value==0||Tiles[lot].group!=t.group||
                       !Grid.Zoned(Tiles[lot].kind)||!ServiceRoute(other,lot))continue;
                    int take=Min(room,value);room-=take;accepted+=take;loads[lot]-=take;
                }
                if(accepted>best){best=accepted;q.alternative=other;}
                q.diverted+=accepted;
            }
            q.left=q.delivered-q.diverted;return q;
        }
    }
}
