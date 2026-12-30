using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Haven
{
    // One neighborhood at a month's close. Counts cover everything inside it.
    // Money is the average over homes or households, in whole dollars.
    internal struct NeighborhoodPoint
    {
        internal int day,zone;
        internal int people,homes,households,owners,income,price,rent;
        internal int burdened,insecure; // Households paying over 30%, and those behind on rent or without a home.
        internal int posts,staff,firms,closed;
        internal int buildings,floors;
    }

    public sealed partial class CityState
    {
        // Sorted by day, then neighborhood. Replaced on every change, never
        // edited, so a save or a chart can read it from another thread.
        [NonSerialized] internal NeighborhoodPoint[] Neighborhoods;
        public string NeighborhoodLog;
    }

    // Neighborhoods are the housing market's own zones: 32 by 32 lots on a street
    // grid, and one per station in the Paris suburbs.
    public sealed partial class CitySim
    {
        internal const int MonthlyFor=3600,Quarter=90; // Ten years of months, then quarters.

        internal int NeighborhoodOf(int lot)=>Homes.MarketZone(-1L-lot);
        internal ReadOnlySpan<NeighborhoodPoint> NeighborhoodsOn(int day){
            var log=State.Neighborhoods;
            if(log==null)return default;
            int first=First(log,day);
            return log.AsSpan(first,First(log,day+1)-first);
        }
        // The latest close, or nothing before the first one.
        internal ReadOnlySpan<NeighborhoodPoint> NeighborhoodsNow=>
            State.Neighborhoods is {Length:>0} log?NeighborhoodsOn(log[^1].day):default;
        internal bool Neighborhood(int zone,out NeighborhoodPoint point){
            foreach(var p in NeighborhoodsNow)if(p.zone==zone){point=p;return true;}
            point=default;return false;
        }
        internal List<NeighborhoodPoint> NeighborhoodHistory(int zone){
            var list=new List<NeighborhoodPoint>();
            foreach(var p in State.Neighborhoods??Array.Empty<NeighborhoodPoint>())if(p.zone==zone)list.Add(p);
            return list;
        }
        static int First(NeighborhoodPoint[] log,int day){
            int low=0,high=log.Length;
            while(low<high){int mid=(low+high)/2;if(log[mid].day<day)low=mid+1;else high=mid;}
            return low;
        }

        static readonly string[] placeNames=("Linden Mill Harbor Chapel Orchard Foundry Market Lantern Willow Station Castle Garden "+
            "Copper Quarry Abbey Meadow Tanner Juniper Bridge Weaver Laurel Granary Falcon").Split(' ');
        static readonly string[] placeKinds={"Row","Quarter","Hill","Cross","Park","Yards","Green","Gate","Heights","Fields","End","Side"};
        // Fixed by position, so a neighborhood keeps its name in every save.
        // The step shares no factor with the number of names, so none repeats.
        internal string NeighborhoodName(int zone){
            if(zone<=0)return "Outside the city";
            if(Region!=null)foreach(long key in Homes.Addresses(0))if(Homes.MarketZone(key)==zone)return Homes.AddressLabel(key);
            int n=(int)(zone*157L%(placeNames.Length*placeKinds.Length));
            return placeNames[n%placeNames.Length]+" "+placeKinds[n/placeNames.Length];
        }

        // Runs with the housing accounts, after rents and deeds are settled.
        internal void RecordNeighborhoods(int day){
            var market=Homes;
            var now=new NeighborhoodPoint[market.Zones];
            var price=new long[now.Length];var rent=new long[now.Length];var income=new long[now.Length];
            foreach(long key in market.Addresses(0)){
                var q=market.QuoteAt(key);
                if(q.Units==0)continue;
                int z=market.MarketZone(key);
                ref var p=ref now[z];
                p.homes+=q.Units;price[z]+=(long)q.Price*q.Units;rent[z]+=(long)q.Rent*q.Units;
                if(key>=0)p.buildings++;
            }
            for(int i=0;i<market.Households;i++){
                var h=market.At(i);
                int z=market.MarketZone(market.AddressOf(i));
                ref var p=ref now[z];
                p.households++;p.people+=h.Members;income[z]+=h.Income;
                if(h.Owner)p.owners++;
                if(h.Burden>30)p.burdened++;
                if(h.Insecure)p.insecure++;
            }
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);
                var t=Tiles[lot];
                if(t.build>0||Grid.Zoned(t.kind)&&t.level==0)continue;
                ref var p=ref now[NeighborhoodOf(lot)];
                p.buildings++;p.floors+=t.level;
                var firm=Report(lot);
                if(!Catalog.Business(firm.Kind))continue;
                p.firms++;
                if(firm.Bankrupt){p.closed++;continue;}
                p.posts+=firm.Crew.Positions;p.staff+=firm.Crew.Hired;
            }
            var next=new List<NeighborhoodPoint>(State.Neighborhoods?.Length+64??64);
            foreach(var p in State.Neighborhoods??Array.Empty<NeighborhoodPoint>())
                if(p.day<day&&(p.day>day-MonthlyFor||p.day%Quarter==0))next.Add(p);
            for(int z=0;z<now.Length;z++){
                var p=now[z];
                if(p.homes+p.buildings+p.households==0)continue;
                p.day=day;p.zone=z;
                p.price=(int)(price[z]/Math.Max(1,p.homes));p.rent=(int)(rent[z]/Math.Max(1,p.homes));
                p.income=(int)(income[z]/Math.Max(1,p.households));
                next.Add(p);
            }
            State.Neighborhoods=next.ToArray();
        }

        const int LogVersion=1;
        internal static void PackNeighborhoods(CityState state){
            var log=state.Neighborhoods;
            if(log==null||log.Length==0)return;
            using var output=new MemoryStream();
            using(var zip=new DeflateStream(output,CompressionLevel.Fastest,true))
            using(var w=new BinaryWriter(new BufferedStream(zip,65536))){
                w.Write(LogVersion);w.Write(log.Length);
                foreach(var p in log){
                    w.Write(p.day);w.Write(p.zone);w.Write(p.people);w.Write(p.homes);w.Write(p.households);w.Write(p.owners);
                    w.Write(p.income);w.Write(p.price);w.Write(p.rent);w.Write(p.burdened);w.Write(p.insecure);
                    w.Write(p.posts);w.Write(p.staff);w.Write(p.firms);w.Write(p.closed);w.Write(p.buildings);w.Write(p.floors);
                }
            }
            state.NeighborhoodLog=Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
        }
        internal static void UnpackNeighborhoods(CityState state){
            if(string.IsNullOrEmpty(state.NeighborhoodLog))return;
            using var zip=new DeflateStream(new MemoryStream(Convert.FromBase64String(state.NeighborhoodLog)),CompressionMode.Decompress);
            using var r=new BinaryReader(new BufferedStream(zip,65536));
            if(r.ReadInt32()!=LogVersion)throw new InvalidDataException("Unknown neighborhood history");
            int n=r.ReadInt32();
            if(n<0||n>10000000)throw new InvalidDataException("Invalid neighborhood history");
            var log=new NeighborhoodPoint[n];
            for(int i=0;i<n;i++)log[i]=new NeighborhoodPoint{
                day=r.ReadInt32(),zone=r.ReadInt32(),people=r.ReadInt32(),homes=r.ReadInt32(),households=r.ReadInt32(),owners=r.ReadInt32(),
                income=r.ReadInt32(),price=r.ReadInt32(),rent=r.ReadInt32(),burdened=r.ReadInt32(),insecure=r.ReadInt32(),
                posts=r.ReadInt32(),staff=r.ReadInt32(),firms=r.ReadInt32(),closed=r.ReadInt32(),buildings=r.ReadInt32(),floors=r.ReadInt32()};
            state.Neighborhoods=log;state.NeighborhoodLog=null;
        }
    }
}
