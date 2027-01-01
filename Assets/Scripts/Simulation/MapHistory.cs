using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Haven
{
    public sealed partial class CityState
    {
        // Every change to the map since the record began. Only saves carry it.
        // A running city keeps it in CitySim.Past.
        public string MapLog;
    }

    internal struct MapChange{internal int day,lot,look;}

    // What stood on each lot and when it changed. A look is everything that
    // decides a building's place, use, size and style, or a road's layout.
    // Lots with the same look share it, so the log holds three numbers per
    // change. People, money, wear, planting and lane links are not recorded.
    internal sealed class MapHistory
    {
        interface IField{void Int(ref int v);}
        struct Hasher:IField{
            internal ulong h;
            public void Int(ref int v){h=(h^(uint)v)*0x9E3779B97F4A7C15UL;h^=h>>29;}
        }
        struct Writer:IField{
            internal BinaryWriter to;
            public void Int(ref int v)=>Put(to,v);
        }
        struct Reader:IField{
            internal BinaryReader from;
            public void Int(ref int v)=>v=Take(from);
        }
        static void Put(BinaryWriter to,int v){
            uint u=(uint)(v<<1^v>>31);
            while(u>127){to.Write((byte)(u|128));u>>=7;}
            to.Write((byte)u);
        }
        static int Take(BinaryReader from){
            uint u=0;
            for(int shift=0;shift<35;shift+=7){
                byte b=from.ReadByte();u|=(uint)(b&127)<<shift;
                if(b<128)return (int)(u>>1)^-(int)(u&1);
            }
            throw new InvalidDataException("Invalid city history");
        }

        // One list of fields hashes, writes and reads. New fields go at the end
        // of Walk behind a higher Version, or older saves stop loading.
        const int Version=1;
        static void Four<T>(ref T f,ref byte a,ref byte b,ref byte c,ref byte d)where T:struct,IField{
            int v=a|b<<8|c<<16|d<<24;f.Int(ref v);
            a=(byte)v;b=(byte)(v>>8);c=(byte)(v>>16);d=(byte)(v>>24);
        }
        static void Two<T>(ref T f,ref ushort a,ref ushort b)where T:struct,IField{
            int v=a|b<<16;f.Int(ref v);a=(ushort)v;b=(ushort)(v>>16);
        }
        static void Bits<T>(ref T f,ref uint u)where T:struct,IField{int v=(int)u;f.Int(ref v);u=(uint)v;}
        static void Row<T>(ref T f,ref Unity.Mathematics.uint4 r)where T:struct,IField{
            Bits(ref f,ref r.x);Bits(ref f,ref r.y);Bits(ref f,ref r.z);Bits(ref f,ref r.w);
        }
        // Addresses count from the lot itself, so equal buildings share a look.
        static void Near<T>(ref T f,ref int address,int lot)where T:struct,IField{
            int v=address==0?0:address-1-lot;
            if(address!=0&&v>=0)v++;
            f.Int(ref v);address=v==0?0:v>0?lot+v:lot+v+1;
        }
        static void Walk<T>(ref T f,ref Tile t,int lot)where T:struct,IField{
            int kind=(int)t.kind;f.Int(ref kind);t.kind=(Kind)kind;
            Near(ref f,ref t.lotParent,lot);Near(ref f,ref t.spanRoot,lot);
            byte none=0,tunnel=(byte)(t.raised.tunnel?1:0);
            Four(ref f,ref t.raised.radius,ref t.raised.axis,ref t.raised.height,ref t.raised.start);
            Four(ref f,ref t.raised.end,ref tunnel,ref none,ref none);t.raised.tunnel=tunnel!=0;
            if(t.lotParent!=0)return; // The owner of the site has the rest.
            int flags=(t.build>0?1:0)|(t.mapped?2:0)|(t.retainShell?4:0)|(t.privateSchool?8:0)|(t.metroStop?16:0)|(t.roundabout?32:0)|
                (t.adaptiveSignal?64:0)|(t.district.continuous?128:0)|(t.district.basement?256:0)|(t.district.historic?512:0)|(t.parcel.Active?1024:0)|
                (t.keepFront?2048:0)|(t.shellSetback<<12)|(t.constructionEra<<14);
            f.Int(ref flags);
            t.build=flags&1;t.mapped=(flags&2)!=0;t.retainShell=(flags&4)!=0;t.privateSchool=(flags&8)!=0;t.metroStop=(flags&16)!=0;
            t.roundabout=(flags&32)!=0;t.adaptiveSignal=(flags&64)!=0;t.district.continuous=(flags&128)!=0;
            t.district.basement=(flags&256)!=0;t.district.historic=(flags&512)!=0;
            t.keepFront=(flags&2048)!=0;t.shellSetback=(byte)((flags>>12)&3);
            t.constructionEra=(byte)((flags>>14)&3);
            f.Int(ref t.level);f.Int(ref t.design);f.Int(ref t.income);f.Int(ref t.shellPlate);f.Int(ref t.garageArea);
            Four(ref f,ref t.lotWidth,ref t.lotDepth,ref t.west,ref t.south);
            Four(ref f,ref t.layout,ref t.turns,ref t.quality,ref t.decks);
            Four(ref f,ref t.finish,ref t.facade,ref t.packStyle,ref t.blockForm);
            Four(ref f,ref t.rules.minFloors,ref t.rules.maxFloors,ref t.rules.building,ref t.rules.parking);
            Four(ref f,ref t.rules.bands,ref t.district.style,ref t.district.min,ref t.district.max);
            Four(ref f,ref t.district.setback,ref t.district.shops,ref t.district.bays,ref t.homeWalk);
            Four(ref f,ref t.slip,ref t.protectedLeft,ref t.ringSize,ref t.corridor);
            Four(ref f,ref t.loadingStart,ref t.loadingEnd,ref t.loadingSide,ref none);
            ushort cut=(ushort)t.benchCut;
            Two(ref f,ref t.noTurns,ref t.junction);Two(ref f,ref t.lanes,ref cut);t.benchCut=(short)cut;
            Bits(ref f,ref t.furniture);Near(ref f,ref t.loadingMate,lot);
            Near(ref f,ref t.curveA,lot);Near(ref f,ref t.curveB,lot);Near(ref f,ref t.curveC,lot);
            int from=BitConverter.SingleToInt32Bits(t.curveFrom),to=BitConverter.SingleToInt32Bits(t.curveTo);
            f.Int(ref from);f.Int(ref to);
            t.curveFrom=BitConverter.Int32BitsToSingle(from);t.curveTo=BitConverter.Int32BitsToSingle(to);
            f.Int(ref t.wings.a);f.Int(ref t.wings.b);f.Int(ref t.wings.c);f.Int(ref t.wings.d);f.Int(ref t.wings.e);f.Int(ref t.wings.f);
            Four(ref f,ref t.wings.site.floors,ref t.wings.site.parkingAngle,ref none,ref none);
            if(t.wings.site.Active){
                Row(ref f,ref t.wings.site.rows0);Row(ref f,ref t.wings.site.rows1);Row(ref f,ref t.wings.site.rows2);Row(ref f,ref t.wings.site.rows3);
                for(int i=0;i<4;i++){Row(ref f,ref t.wings.site.planting[i]);Row(ref f,ref t.wings.site.species[i]);}
            }
            if((flags&1024)!=0){
                ref var p=ref t.parcel;
                int x=p.x,z=p.z,yaw=p.yaw,span=p.span,run=p.run,area=p.area;
                f.Int(ref p.address);f.Int(ref p.street);f.Int(ref x);f.Int(ref z);f.Int(ref yaw);f.Int(ref span);f.Int(ref run);f.Int(ref area);
                p.x=(short)x;p.z=(short)z;p.yaw=(short)yaw;p.span=(ushort)span;p.run=(ushort)run;p.area=(ushort)area;
            }
        }
        // Open ground is zero, whatever a demolition left behind on it.
        internal static ulong Look(in Tile tile,int lot){
            if(tile.kind==Kind.Empty&&tile.spanRoot==0)return 0;
            var t=tile;var f=new Hasher{h=0x243F6A8885A308D3UL};
            Walk(ref f,ref t,lot);
            return f.h==0?1:f.h;
        }

        // Look n is the bytes from starts[n] to starts[n+1]. Look 0 is open ground.
        readonly MemoryStream shapes=new();
        readonly BinaryWriter pen;
        readonly List<int> starts=new(){0,0};
        readonly List<ulong> hashes=new(){0};
        readonly Dictionary<ulong,int> index=new(){{0,0}};
        readonly List<MapChange> log=new();
        readonly Dictionary<int,int> today=new(); // Lot to its entry on the last day.
        readonly int[] now;
        readonly ulong[] seen;
        internal int Opening{get;private set;}=-1;
        internal int Entries=>log.Count;
        internal int Looks=>hashes.Count;
        int last=-1;
        internal MapHistory(int lots){now=new int[lots];seen=new ulong[lots];pen=new BinaryWriter(shapes);}

        internal bool Differs(Tile[] map,int lot)=>Look(in map[lot],lot)!=seen[lot];
        internal void Note(Tile[] map,int lot,int day){
            ulong h=Look(in map[lot],lot);
            if(h==seen[lot])return;
            seen[lot]=h;
            if(!index.TryGetValue(h,out int look)){
                var t=map[lot];var f=new Writer{to=pen};
                Walk(ref f,ref t,lot);
                if(t.parcel.Active)pen.Write(ParcelBook.For(map).sites.TryGetValue(lot,out var site)?JsonUtility.ToJson(site):"");
                look=hashes.Count;hashes.Add(h);index.Add(h,look);starts.Add((int)shapes.Length);
            }
            day=Math.Max(day,last);
            if(day!=last){today.Clear();last=day;}
            // An edit undone the same day leaves no trace. Changes() drops it.
            var change=new MapChange{day=day,lot=lot,look=look};
            if(today.TryGetValue(lot,out int at))log[at]=change;
            else{today.Add(lot,log.Count);log.Add(change);}
            now[lot]=look;
        }
        internal void NoteAll(Tile[] map,int day){
            if(Opening<0)Opening=day;
            for(int i=0;i<map.Length;i++)if(map[i].kind!=Kind.Empty||seen[i]!=0||map[i].spanRoot!=0)Note(map,i,day);
        }

        // In order of day, then lot, with one entry each and no change that
        // changes nothing. A city and its reloaded copy give the same list.
        internal MapChange[] Changes(){
            var list=log.ToArray();
            for(int i=0,end;i<list.Length;i=end){
                for(end=i+1;end<list.Length&&list[end].day==list[i].day;)end++;
                // Keep the later of two entries for one lot, from before and after a reload.
                var order=new int[end-i];var part=new MapChange[end-i];
                for(int k=0;k<order.Length;k++){order[k]=k;part[k]=list[i+k];}
                Array.Sort(order,(a,b)=>part[a].lot!=part[b].lot?part[a].lot.CompareTo(part[b].lot):a.CompareTo(b));
                for(int k=0;k<order.Length;k++)list[i+k]=part[order[k]];
            }
            var before=new int[now.Length];int n=0;
            for(int i=0;i<list.Length;i++){
                var c=list[i];
                if(i+1<list.Length&&list[i+1].day==c.day&&list[i+1].lot==c.lot||before[c.lot]==c.look)continue;
                before[c.lot]=c.look;list[n++]=c;
            }
            Array.Resize(ref list,n);
            return list;
        }
        internal int[] Standing()=>(int[])now.Clone();
        internal Tile Build(int look,int lot,out string site){
            Tile t=default;site=null;
            if(look==0)return t;
            using var from=new BinaryReader(new MemoryStream(shapes.GetBuffer(),starts[look],starts[look+1]-starts[look],false));
            var f=new Reader{from=from};
            Walk(ref f,ref t,lot);
            if(t.parcel.Active)site=from.ReadString();
            return t;
        }

        // Safe beside the renderer. It reads the lists and never writes them.
        internal string Pack(){
            if(Opening<0)return null;
            var list=Changes();
            using var output=new MemoryStream();
            using(var zip=new DeflateStream(output,System.IO.Compression.CompressionLevel.Fastest,true))
            using(var to=new BinaryWriter(new BufferedStream(zip,65536))){
                Put(to,Version);Put(to,now.Length);Put(to,Opening);Put(to,list.Length);
                int day=0,lot=0;
                foreach(var c in list){Put(to,c.day-day);day=c.day;}
                foreach(var c in list){Put(to,c.lot-lot);lot=c.lot;}
                // Number looks by first use. A new one is then always zero.
                var order=new List<int>{0};var number=new int[hashes.Count];
                foreach(var c in list){
                    if(c.look!=0&&number[c.look]==0){number[c.look]=order.Count;order.Add(c.look);Put(to,0);}
                    else Put(to,order.Count-number[c.look]);
                }
                Put(to,order.Count);
                for(int i=1;i<order.Count;i++)Put(to,starts[order[i]+1]-starts[order[i]]);
                var bytes=shapes.GetBuffer();
                for(int i=1;i<order.Count;i++)to.Write(bytes,starts[order[i]],starts[order[i]+1]-starts[order[i]]);
            }
            return Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
        }
        internal static MapHistory Open(string packed,int lots){
            var h=new MapHistory(lots);
            if(string.IsNullOrEmpty(packed))return h;
            void Require(bool ok){if(!ok)throw new InvalidDataException("Invalid city history");}
            using var zip=new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)),CompressionMode.Decompress);
            using var from=new BinaryReader(new BufferedStream(zip,65536));
            Require(Take(from)==Version);Require(Take(from)==lots);
            h.Opening=Take(from);int n=Take(from);
            Require(h.Opening>=0&&n>=0&&n<100000000);
            var list=new MapChange[n];int day=0,lot=0,used=1;
            for(int i=0;i<n;i++){int step=Take(from);Require(step>=0);list[i].day=day+=step;}
            for(int i=0;i<n;i++){list[i].lot=lot+=Take(from);Require((uint)lot<(uint)lots);}
            for(int i=0;i<n;i++){
                int back=Take(from);Require(back>=0&&back<=used);
                list[i].look=back==0?used++:used-back;
            }
            Require(Take(from)==used);
            for(int i=1;i<used;i++){int size=Take(from);Require(size>0&&size<1<<20);h.starts.Add(h.starts[i]+size);}
            var bytes=new byte[h.starts[used]];
            for(int at=0;at<bytes.Length;){int got=from.Read(bytes,at,bytes.Length-at);Require(got>0);at+=got;}
            h.pen.Write(bytes);
            const int far=1<<20; // Clear of zero, which means no address.
            for(int i=1;i<used;i++){
                var t=h.Build(i,far,out _);ulong key=Look(in t,far);
                Require(h.index.TryAdd(key,i));h.hashes.Add(key);
            }
            foreach(var c in list){h.now[c.lot]=c.look;h.seen[c.lot]=h.hashes[c.look];}
            h.log.AddRange(list);h.last=day;
            return h;
        }
    }

    public sealed partial class CitySim
    {
        internal MapHistory Past{get;private set;}
        bool[] fresh=Array.Empty<bool>();
        void OpenPast(){Past=MapHistory.Open(State.MapLog,Tiles.Length);State.MapLog=null;}
        // Edits and loading can touch any lot. A day only changes structures
        // and the lots that growth reports.
        void RecordMap(bool advance){
            if(!advance&&(Past.Opening<0||!StreamHousing)){Past.NoteAll(Tiles,State.Day);return;}
            // A same-day refresh (including a fire) can touch any lot.
            // Compare in parallel, then append changes in original lot order.
            int n=advance?BuildingCount:Tiles.Length;
            const int part=512;
            if(fresh.Length<n)fresh=new bool[n];
            System.Threading.Tasks.Parallel.For(0,(n+part-1)/part,k=>{
                for(int i=k*part;i<Math.Min(n,(k+1)*part);i++)fresh[i]=Past.Differs(Tiles,advance?BuildingId(i):i);
            });
            for(int i=0;i<n;i++)if(fresh[i])Past.Note(Tiles,advance?BuildingId(i):i,State.Day);
            if(advance)foreach(int lot in land)Past.Note(Tiles,lot,State.Day);
        }
    }

    // The map as it stood on another day, in an array of its own. The live
    // tiles are only read, so leaving is nothing more than dropping this.
    internal sealed class PastCity
    {
        internal readonly Tile[] Tiles;
        readonly Tile[] present;
        readonly MapHistory history;
        readonly MapChange[] log;
        readonly int[] before,standing,shown,at;
        readonly ParcelBook sites,presentSites;
        int cursor;
        internal readonly int First,Last;
        internal int Day{get;private set;}
        internal PastCity(CitySim sim){
            present=sim.Tiles;history=sim.Past;
            Tiles=(Tile[])present.Clone();
            log=history.Changes();cursor=log.Length;
            standing=history.Standing();shown=(int[])standing.Clone();at=(int[])standing.Clone();
            before=new int[log.Length];
            var look=new int[present.Length];
            for(int i=0;i<log.Length;i++){before[i]=look[log[i].lot];look[log[i].lot]=log[i].look;}
            First=history.Opening;Last=Day=sim.State.Day;
            presentSites=ParcelBook.For(present);sites=ParcelBook.For(Tiles);
            foreach(var site in presentSites.sites.Values)sites.Add(Tiles,site);
            Gardens.Share(present,Tiles);LaneConnections.Share(present,Tiles);PublicPaths.Share(present,Tiles);EarthField.Share(present,Tiles);
        }
        readonly List<int> stirred=new();
        // Lists the lots that now look different.
        internal void MoveTo(int day,List<int> changed){
            day=Math.Clamp(day,First,Last);changed.Clear();stirred.Clear();
            while(cursor>0&&log[cursor-1].day>day){cursor--;at[log[cursor].lot]=before[cursor];stirred.Add(log[cursor].lot);}
            while(cursor<log.Length&&log[cursor].day<=day){at[log[cursor].lot]=log[cursor].look;stirred.Add(log[cursor].lot);cursor++;}
            Day=day;
            foreach(int lot in stirred){
                if(at[lot]==shown[lot])continue;
                shown[lot]=at[lot];changed.Add(lot);
                if(sites.sites.ContainsKey(lot))sites.Remove(lot);
            }
            // A curved site is surveyed against its street. Lay the streets first.
            int titles=0;
            foreach(int lot in changed){Tiles[lot]=Stand(lot,out string site);if(site!=null)stirred[titles++]=lot;}
            for(int i=0;i<titles;i++){
                int lot=stirred[i];
                CurveParcel plot;
                if(shown[lot]==standing[lot])presentSites.sites.TryGetValue(lot,out plot);
                else{
                    history.Build(shown[lot],lot,out string saved);
                    plot=saved.Length==0?null:Curves.Restore(JsonUtility.FromJson<CurveParcel>(saved),Tiles);
                }
                if(plot!=null)sites.Add(Tiles,plot);else Tiles[lot].parcel=default;
            }
        }
        Tile Stand(int lot,out string site){
            site=null;
            // The same look as today keeps today's planting, lanes and wear.
            if(shown[lot]==standing[lot]){var same=present[lot];if(same.parcel.Active)site="";return same;}
            var t=history.Build(shown[lot],lot,out site);
            t.land=present[lot].land;
            if(shown[lot]==0)return t;
            t.connected=t.power=t.water=true;
            if(t.build>0)t.build=Math.Max(2,Catalog.Duration(t)/2);
            else if(t.lotParent==0)t.people=t.kind==Kind.Homes?Catalog.Capacity(t):Catalog.JobCapacity(t);
            return t;
        }
        // Every lot that does not look as it does today.
        internal void Differences(List<int> lots){
            lots.Clear();
            for(int i=0;i<shown.Length;i++)if(shown[i]!=standing[i])lots.Add(i);
        }
    }
}
