using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    [Serializable]
    public sealed class ServiceSample
    {
        // Sorted address, then the network as it was on that day and eight service bits.
        // The low twenty bits include the inherited municipal grid.
        public int day;
        public int[] sites,deliveries;
        internal const int GroupMask=(1<<20)-1,PowerIn=1<<28,WaterIn=1<<29;
        internal int At(int id){
            int lo=0,hi=(sites?.Length??0)/2;
            while(lo<hi){
                int mid=(lo+hi)/2;
                if(sites[mid*2]==id)return sites[mid*2+1];
                if(sites[mid*2]<id)lo=mid+1;else hi=mid;
            }
            return -1;
        }
        internal int Delivery(int id){
            if(deliveries!=null)for(int i=0;i+1<deliveries.Length;i+=2)
                if(deliveries[i]==id)return deliveries[i+1];
            return -1;
        }
    }

    public sealed partial class CityState
    {
        public ServiceSample[] continuity;
    }

    internal sealed class ServiceSeries
    {
        internal int observed,affected,peak,run,restored,transferred;
        internal long addressDays;
        internal readonly int[] trend=new int[30];
        internal readonly HashSet<int> original=new();
        internal ServiceSeries(){Array.Fill(trend,-1);}
        internal void Add(int day,int slot,int hits){
            if(slot<0||slot>=30)return;
            if(slot==0||trend[slot-1]<0)run=0;
            trend[slot]=hits;observed++;addressDays+=hits;
            if(hits>0){affected++;peak=Max(peak,++run);}
            else{if(run>0)restored=day;run=0;}
        }
    }

    public sealed partial class CitySim
    {
        internal static int FailedChecks(in Tile t){
            int bits=(t.connected?0:1)|(t.power?0:2)|(t.water?0:4);
            if(t.kind==Kind.Homes)bits|=(t.education?0:8)|(t.health?0:16);
            for(int k=0;k<3;k++)if(Catalog.ServiceDemand(t,(Kind)((int)Kind.Waste+k))>t.coverage[k])bits|=32<<k;
            return bits;
        }
        int ImportsAt(int group){
            int flags=0;
            for(int i=0;i<UtilityTunnels.Length;i++){
                var edge=UtilityTunnels[i];
                int sign=sites[edge.x].Group==group?-1:sites[edge.y].Group==group?1:0;
                if(sign==0)continue;
                var pair=TunnelFlow(edge.z);
                if(sign*pair.x>0)flags|=ServiceSample.PowerIn;
                if(sign*pair.y>0)flags|=ServiceSample.WaterIn;
            }
            return flags;
        }
        // Published samples own their arrays. Only the staging list is reused.
        readonly List<int> serviceReadings=new();
        void CloseServices(int day){
            var past=State.continuity;
            if(past?.Length>0&&past[^1]?.day==day)return;
            var today=new ServiceSample{day=day};
            var readings=serviceReadings;
            readings.Clear();
            if(readings.Capacity<BuildingCount*2)readings.Capacity=BuildingCount*2;
            var drops=new List<int>();
            var flags=new Dictionary<int,int>();
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                ref var t=ref Tiles[id];
                if(t.lotParent!=0||t.build>0||Grid.Zoned(t.kind)&&t.level==0)continue;
                if(t.kind==Kind.Waste){
                    drops.Add(id);drops.Add(0);
                }
                if(!Grid.Zoned(t.kind)&&!Catalog.ServiceSite(t.kind)&&!Catalog.Depot(t))continue;
                if(!flags.TryGetValue(t.group,out int incoming))flags[t.group]=incoming=ImportsAt(t.group);
                readings.Add(id);
                readings.Add(t.group|incoming|(Grid.Zoned(t.kind)?FailedChecks(t)<<20:0));
            }
            if(drops.Count>0&&LastWaste?.day==day&&LastWaste.loads!=null){
                var indexes=new Dictionary<int,int>();
                for(int i=0;i<drops.Count;i+=2)indexes[drops[i]]=i+1;
                foreach(var item in LastWaste.loads)if(indexes.TryGetValue(item.depot,out int at))drops[at]+=item.units;
            }
            today.sites=readings.ToArray();today.deliveries=drops.ToArray();
            int n=Min(29,past?.Length??0);
            var series=new ServiceSample[n+1];
            if(n>0)Array.Copy(past,past.Length-n,series,0,n);
            series[n]=today;State.continuity=series;
        }
        // Membership is evaluated on the observation date. A later split cannot
        // silently remove an affected home or make it look repaired.
        internal ServiceSeries Continuity(int address,int bit,bool individual){
            var result=new ServiceSeries();
            if(State.continuity==null)return result;
            foreach(var day in State.continuity){
                if(day==null||day.day<=State.Day-30||day.day>State.Day)continue;
                int sample=day.At(address);
                if(sample<0)continue;
                int network=sample&ServiceSample.GroupMask,hits=0;
                for(int i=0;i+1<day.sites.Length;i+=2){
                    int lot=day.sites[i],record=day.sites[i+1];
                    if(individual||network==0){if(lot!=address)continue;}
                    else if((record&ServiceSample.GroupMask)!=network)continue;
                    if((record&(1<<(20+bit)))==0)continue;
                    hits++;result.original.Add(lot);
                }
                result.Add(day.day,29+day.day-State.Day,hits);
            }
            foreach(int lot in result.original)
                if((uint)lot>=Tiles.Length||!Grid.Zoned(Tiles[lot].kind)||Tiles[lot].group!=Tiles[address].group)result.transferred++;
            return result;
        }
    }
}
