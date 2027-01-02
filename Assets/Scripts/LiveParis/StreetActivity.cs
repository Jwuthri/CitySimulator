using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        // See street_almanac.encode. Only the clock-dependent indexes below change after loading.
        internal sealed class Entry {
            internal int kind,a,b,edge=-1;
            internal string name;
            internal Vector3 p,q;
            internal ushort[] values;
        }
        readonly List<Entry>[] district=new List<Entry>[RealRegion.Chunks];
        readonly List<Entry>[] category=new List<Entry>[57];
        readonly Dictionary<int,Entry> roadTags=new();
        readonly HashSet<int> trees=new(),controlled=new();
        readonly Dictionary<int,List<Entry>> sweeping=new();
        internal readonly List<Entry> seasonBirds=new();
        readonly HashSet<Entry> activeSweep=new();
        internal bool ActiveSweep(Entry s)=>activeSweep.Contains(s);
        internal Entry Visit(int k,int offset){
            if(Count(k)==0)return null;
            var rows=category[k];
            Entry backup=null,openSite=null;
            for(int j=0;j<rows.Count;j++){
                var s=rows[(offset+j)%rows.Count];
                if(k==4){
                    backup??=s;
                    if(MappedArt.InsideBuilding(s.p)||Obstructed(s.p))continue;
                }
                if(k is 1 or 31){
                    if(s.edge<0||MappedArt.InsideBuilding(s.p))continue;
                    backup??=s;
                    if(!Serving(s))continue;
                    openSite??=s;
                    if(Obstructed(s.p)||HasTree(s.p+Direction(s)*1.25f))continue;
                }
                return s;
            }
            return openSite??backup;
        }
        bool Obstructed(Vector3 p){
            if(HasTree(p))return true;
            var crowns=RealRegion.Current?.atlas?.crowns[RealRegion.Chunk(TileAt(p))];
            if(crowns!=null)foreach(var crown in crowns)
                if(Abs(crown.x-p.x)<3&&Abs(crown.z-p.z)<3)return true;
            return false;
        }
        internal bool legacy,holiday,schoolDay,summer;
        internal string holidayName;
        internal float schoolRush;
        internal string[] vacation;
        internal int hour,localRows,collection,materials;
        internal int Count(int kind)=>category[kind]?.Count??0;
        internal Entry Example(int k)=>Count(k)>0?category[k][Count(k)/2]:null;
        internal IEnumerable<Entry> Nearby(Vector3 pos){
            int tile=RealRegion.Chunk(TileAt(pos)),u=tile%RealRegion.Across,v=tile/RealRegion.Across;
            for(int z=Max(0,v-1);z<=Min(RealRegion.Across-1,v+1);z++)
            for(int x=Max(0,u-1);x<=Min(RealRegion.Across-1,u+1);x++){
                var list=district[x+z*RealRegion.Across];
                if(list!=null)foreach(var s in list)yield return s;
            }
        }
        internal static Entry[] ActivityRows(BinaryReader r){
            int n=r.ReadInt32();
            if(n<0||n>1000000)throw new InvalidDataException("Activity count");
            var rows=new Entry[n];
            for(int i=0;i<n;i++){
                var row=rows[i]=new Entry{kind=r.ReadByte(),p=Point(r),q=Point(r),a=r.ReadInt32(),b=r.ReadInt32()};
                int size=r.ReadUInt16();
                if(row.kind>=57||size>512)throw new InvalidDataException("Street feature");
                row.name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(size));
                int m=r.ReadUInt16();
                if(row.kind==52?(row.a<3||2*row.a>m||(m-2*row.a)%3!=0):m>336||row.kind==33&&m!=168)throw new InvalidDataException("Activity profile");
                if(m==0)continue;
                row.values=new ushort[m];
                for(int j=0;j<m;j++)row.values[j]=r.ReadUInt16();
            }
            return rows;
        }
        void ReadActivity(BinaryReader r){
            foreach(var s in ActivityRows(r)){
                (category[s.kind]??=new()).Add(s);
                if(s.kind>=31&&s.kind<=40)localRows++;
                if(s.kind==11){roadTags[s.a]=s;if((s.b&7)!=0)materials++;}
            }
        }
        static int TreeKey(Vector3 p)=>RoundToInt(p.x/4)+4096*RoundToInt(p.z/4);
        internal bool HasTree(Vector3 p){
            if(trees.Count==0)return false;
            int c=TreeKey(p);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)if(trees.Contains(c+i+j*4096))return true;
            return false;
        }
        internal bool Crossing(Vector3 p)=>controlled.Contains(TileAt(p));
        void AddPoint(Entry s)=>(district[RealRegion.Chunk(TileAt(s.p))]??=new()).Add(s);
        // Immutable after indexing. The same street can also be shown without a live overlay.
        readonly Dictionary<(MapFeature,int),List<Vector2>> paint=new();
        readonly Dictionary<int,List<Entry>> zebras=new();
        internal List<Vector2> PaintMasks(MapFeature f,int i)=>paint.TryGetValue((f,i),out var ranges)?ranges:null;
        bool PaintFree(Span span,float radius){
            var f=span.road;
            if(f==null||span.length<2*radius)return false;
            var cuts=PaintMasks(f,span.segment)??f.clearPaint?[span.segment];
            if(cuts==null)return true;
            float centre=Vector3.Dot(span.origin-f.points[span.segment-1],span.dir)+span.length*.5f;
            foreach(var range in cuts)if(centre+radius>range.x&&centre-radius<range.y)return false;
            return true;
        }
        internal bool NearCrossing(Vector3 p,float radius,Vector3 axis=default){
            int key=FloorToInt(p.x/8)+2048*FloorToInt(p.z/8);
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                if(zebras.TryGetValue(key+x+2048*z,out var list))
                    foreach(var entry in list){
                        var delta=p-entry.p;
                        if(delta.sqrMagnitude>=radius*radius)continue;
                        if(axis==default||delta.sqrMagnitude<2.85f*2.85f)return true;
                        var other=graph.spans[entry.edge];
                        if(Abs(Vector3.Dot(axis,other.dir))>.83f&&Abs(Vector3.Dot(delta,Right(axis)))<2.5f)return true;
                    }
            return false;
        }
        bool SurveyCrossing(Entry s){
            int edge=Near(s.p,9,out var p);
            if(edge<0)return false;
            var span=graph.spans[edge];
            // Opposite kerb observations can be several metres apart.
            // Collapse along this carriageway only, keeping divided roads.
            if(NearCrossing(p,7.9f,span.dir))return false;
            int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N;
            for(int v=Max(0,z-2);v<=Min(Grid.N-1,z+2);v++)
            for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
            for(int k=graph.streets[Grid.Index(u,v)];k>=0;k=graph.spans[k].link){
                ref var road=ref graph.spans[k];
                if(road.path||road.underpass||Abs(road.y-span.y)>.05f||
                   Abs(Vector3.Dot(road.dir,span.dir))>.67f)continue;
                var delta=p-road.origin;
                float along=Vector3.Dot(delta,road.dir);
                // A pin snapped to the centre of the junction can paint
                // across flowing traffic. Leave the actual arms to the
                // surveyed crossings or corner fallback.
                if(along>=-.15f&&along<=road.length+.15f&&
                   Abs(Vector3.Dot(delta,Right(road.dir)))<road.half+.45f)return false;
            }
            var f=span.road;
            if(f==null)return false;
            int key=FloorToInt(p.x/8)+2048*FloorToInt(p.z/8);
            if(!zebras.TryGetValue(key,out var list))zebras[key]=list=new();
            s.edge=edge;s.p=p;
            list.Add(s);
            for(int i=Max(1,span.segment-1);i<=Min(span.segment+1,f.points.Length-1);i++){
                var d=f.points[i]-f.points[i-1];
                float t=Vector3.Dot(p-f.points[i-1],d.normalized),len=d.magnitude;
                if(t<=-1.6f||t>=len+1.6f)continue;
                if(!paint.TryGetValue((f,i),out var ranges))
                    paint[(f,i)]=ranges=f.clearPaint?[i] is List<Vector2> masks?new(masks):new();
                RealRegion.InsertCut(ranges,new(Max(0,t-1.6f),Min(len,t+1.6f)));
            }
            return true;
        }
        void IndexActivity(RealRegion region){
            var tables=new HashSet<int>();
            // Prefer a marked, tactile or signal-controlled observation.
            static int Rank(Entry row)=>(row.a&7)==1?0:1+(row.a&248);
            category[12]?.Sort((a,b)=>Rank(b).CompareTo(Rank(a)));
            foreach(int k in new[]{31,1,2,3,4,5,6,8,12,32,33,34,35,36,37,38,39}){
                if(category[k]==null)continue;
                foreach(var s in category[k]){
                    if(k==4)PlaceEntrance(s,region);
                    if(k is 8 or 39)trees.Add(TreeKey(s.p));
                    if(k==12&&(s.a&128)!=0)controlled.Add(TileAt(s.p));
                    if(k==12&&!SurveyCrossing(s))continue;
                    if(k is 1 or 31){
                        s.edge=Near(s.p,27,out var p);
                        if(s.edge<0)continue;
                        var span=graph.spans[s.edge];
                        var right=Right(span.dir);
                        float sign=Sign(Vector3.Dot(s.p-p,right));
                        s.p=p+sign*right*(span.half+(k==31&&s.b!=0?-1.05f:1.22f));
                        if(!tables.Add(RoundToInt(s.p.x/7)+2048*RoundToInt(s.p.z/7))){s.edge=-1;continue;}
                    }
                    AddPoint(s);
                }
            }
            for(int k=0;k<rules.Length;k++){
                if(!roadTags.TryGetValue(rules[k].way,out var r)||r.edge>=0||((r.b&760)==0&&r.name.Length==0))continue;
                var span=graph.spans[k];
                if(span.length<5)continue;
                r.edge=k;r.p=span.origin+span.dir*(span.length*.5f);r.p.y=span.y;
                AddPoint(r);
            }
        }
        internal int Near(Vector3 p,float radius,out Vector3 anchor){
            int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16),best=-1;
            anchor=p;
            float nearest=radius*radius;
            for(int y=Max(0,z-2);y<=Min(Grid.N-1,z+2);y++)
            for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
            for(int k=graph.streets[Grid.Index(u,y)];k>=0;k=graph.spans[k].link){
                ref var s=ref graph.spans[k];
                if(s.path||s.underpass)continue;
                var a=s.origin+s.dir*Clamp(Vector3.Dot(p-s.origin,s.dir),0,s.length);
                float d=(p-a).sqrMagnitude;
                if(d>=nearest)continue;
                nearest=d;best=k;anchor=a;anchor.y=s.y;
            }
            return best;
        }
        internal int Surface(Vector3 p){
            int k=Near(p,5,out _);
            return k>=0&&roadTags.TryGetValue(rules[k].way,out var s)?s.b&7:0;
        }
        internal bool Serving(Entry s){
            if(s.kind==31)return (s.a==0||summer)&&hour>=9&&hour<23;
            if(s.values?.Length==42)return (s.values[slot>>3]&(1<<(slot&7)))!=0;
            if(s.kind==53)return s.a==1?hour>=17&&hour<24:hour>=10&&hour<18;
            if(s.kind is 41 or 49)return s.a switch {1=>hour>=7&&hour<20,2=>hour>=11&&hour<23,5=>hour>=9&&hour<22,_=>hour>=9&&hour<19};
            return (s.a&4)!=0?hour>=7&&hour<19:(s.a&8)!=0?hour>=16||hour<1:hour>=11&&hour<23;
        }
        void Calendar(DateTimeOffset t){
            hour=t.Hour;summer=t.Month>=4&&t.Month<=10;
            int date=t.Year*10000+t.Month*100+t.Day;
            holidayName=null;
            if(category[20]!=null)foreach(var s in category[20])if(date==s.a)holidayName=s.name;
            holiday=holidayName!=null;
            schoolDay=!holiday&&t.DayOfWeek!=DayOfWeek.Saturday&&t.DayOfWeek!=DayOfWeek.Sunday;
            for(int k=21;k<=22;k++)if(category[k]!=null)foreach(var s in category[k])if(date>=s.a&&date<=s.b)schoolDay=false;
            if(schoolDay&&vacation!=null&&Array.IndexOf(vacation,t.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture))>=0)schoolDay=false;
            float h=hour+t.Minute/60f;
            float end=city==11?(t.DayOfWeek==DayOfWeek.Friday?11.5f:14.5f):city==5||city==10?16.5f:15.25f;
            schoolRush=schoolDay?Clamp01(1-Min(Abs(h-(city==11?7.5f:8.4f)),Abs(h-end))/.9f):0;
            seasonBirds.Clear();
            if(category[23]!=null)foreach(var s in category[23])if(s.a==(t.Month%12)/3)seasonBirds.Add(s);
            sweeping.Clear();activeSweep.Clear();collection=0;
            if(category[32]==null)return;
            foreach(var s in category[32]){
                int from=s.b/100,to=s.b%100;
                var d=from>to&&hour<to?t.AddDays(-1):t;
                if((s.a&7)!=((int)d.DayOfWeek+6)%7||(s.a&(8<<((d.Day-1)/7)))==0||holiday&&(s.a&512)==0)continue;
                if(from<to?hour<from||hour>=to:hour>=to&&hour<from)continue;
                collection++;activeSweep.Add(s);
                float length=(s.q-s.p).magnitude;
                int prev=-1;
                for(float m=0;m<=length;m+=24){
                    int key=Cell(Vector3.Lerp(s.p,s.q,m/Max(1,length)));
                    if(key==prev)continue;
                    if(!sweeping.TryGetValue(key,out var list))sweeping[key]=list=new();
                    list.Add(s);prev=key;
                }
            }
        }
        bool NoParking(int k,Vector3 p){
            if(roadTags.TryGetValue(rules[k].way,out var tag)&&(tag.b&1024)!=0)return true;
            if(sweeping.Count==0)return false;
            int key=Cell(p);
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
                if(!sweeping.TryGetValue(key+x+128*z,out var entries))continue;
                foreach(var r in entries){
                    var v=r.q-r.p;
                    var delta=p-r.p-v*Clamp01(Vector3.Dot(p-r.p,v)/Max(.1f,v.sqrMagnitude));
                    if(delta.sqrMagnitude<160&&(Vector3.Dot(delta,Right(v))>0)==((r.a&256)!=0))return true;
                }
            }
            return false;
        }
        void Activity(DateTimeOffset t){
            foreach(var s in destinations){
                if(!Serving(s))continue;
                float w=s.kind==53?.55f:.024f;
                blocks[Cell(s.p)].visits+=w;
            }
            var khda=Example(40);
            foreach(int k in new[]{1,2,3,4,6,31,33,38}){
                if(category[k]==null)continue;
                foreach(var s in category[k]){
                    float weight=0,orders=0;
                    switch(k){
                        case 1:case 2:case 31:
                            if(!Serving(s))continue;
                            weight=k==2?.04f:.09f;
                            orders=k==31?0:(s.a&3)!=0?.5f:hour<11?.18f:.025f;break;
                        case 3:
                            if(!schoolDay||hour<6||hour>18)continue;
                            float capacity=s.a>0?s.a:khda!=null?khda.a/(float)Max(1,khda.b):450;
                            weight=Clamp(Sqrt(capacity/500),.3f,2)*(.12f+schoolRush*(s.b==0?2:.74f));break;
                        case 33:weight=Sqrt(s.values[(int)t.DayOfWeek*24+hour]/850f);break;
                        case 38:weight=Sqrt(s.a/115000f)*(morning||evening?1.5f:day?.7f:hour<5?0:.3f);break;
                        default:weight=hour<5?.01f:morning||evening?.34f:.15f;break;
                    }
                    if(weight==0)continue;
                    Spread(s.p,k is 33 or 38?4:2,(j,w)=>{
                        blocks[j].visits+=w*weight;
                        blocks[j].orders+=w*orders;
                    });
                }
            }
        }
    }
}
