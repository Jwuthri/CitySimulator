using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    // Density is estimated from station entries. No passenger-level records.
    internal sealed partial class ParisWalks : IDisposable
    {
        [Serializable] internal sealed class Profiles {
            public Station[] stations;
            public string edition;
            public string[] holidays,vacation;
            internal int Hour(DateTimeOffset t){
                string day=t.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                int type=t.DayOfWeek==DayOfWeek.Sunday||Array.IndexOf(holidays,day)>=0?4:
                    (t.DayOfWeek==DayOfWeek.Saturday?2:0)+(Array.IndexOf(vacation,day)>=0?1:0);
                return 24*type+t.Hour;
            }
        }
        [Serializable] internal sealed class Station {
            public string name;
            public double lat,lon;
            public int[] hours;
            [NonSerialized] internal Vector3 point;
        }
        internal static Profiles Load(string folder){
            var p=JsonUtility.FromJson<Profiles>(File.ReadAllText(Path.Combine(folder,"ParisFootfall.json")));
            if(p.stations.Length<240||p.holidays==null||p.vacation==null)throw new InvalidDataException("Incomplete station profiles");
            foreach(var st in p.stations){
                if(st.hours.Length!=120)throw new InvalidDataException("Bad station profile");
                st.point=ParisGeo.World(st.lat,st.lon);
            }
            return p;
        }
        sealed class Walker {
            internal int style;
            internal float lane,speed,phase,length,waitAt,hold;
            internal double lastClock,delay;
            internal float rate=1;
            internal readonly List<int> edges=new();
        }
        readonly List<Walker> routes=new();
        readonly MappedStreets map=MappedStreets.For(RealRegion.Current);
        const int MaxWalkers=960;
        // Keep the walks in the same eight buckets used by playable cities.
        // Reserve exact per-style capacity on route refresh, never per frame.
        readonly Matrix4x4[][] batches=new Matrix4x4[TransitModels.Count][];
        readonly bool[][] coveredByUmbrella=new bool[8][];
        readonly Vector4[][] strides=new Vector4[8][];
        readonly int[] submitted=new int[TransitModels.Count];
        readonly List<Station> hubs=new();
        [Serializable] internal sealed class Place {
            public string name;
            public float x,z;
            public int kind;
            internal Vector3 point=>new(x,0,z);
        }
        [Serializable] internal sealed class Gazetteer {public Place[] places;}
        internal static Place[] Places(string folder,int id)=>JsonUtility.FromJson<Gazetteer>(
            File.ReadAllText(Path.Combine(folder,$"Places{id}.json"))).places;
        internal CityPulse pulse;
        internal ParisMobility events;
        int Revision=>events?.version??pulse.version;
        int version;
        internal Place[] places;
        internal Profiles profiles;
        internal Station nearest;
        internal int visible,entries;
        internal bool enabled=true;
        Vector3 origin;
        long bucket=-1;
        int intensity=-1,crowdLevel=-1;
        internal void Set(Profiles p){profiles=p;bucket=-1;}
        bool Walkable(int j)=>!map.spans[j].underpass&&(map.spans[j].path||map.spans[j].sidewalk);
        void Route(int start,System.Random rng){
            var w=new Walker{style=rng.Next(8),speed=1.04f+(float)rng.NextDouble()*.65f,
                lane=(float)rng.NextDouble()*2-1,phase=(float)rng.NextDouble()};
            int e=start;
            while(e>=0&&w.edges.Count<35&&w.length<160){
                w.edges.Add(e);
                w.length+=map.spans[e>>1].length;
                if(w.waitAt==0&&w.length>6&&pulse?.atlas?.life?.Crossing(map.Origin(e^1))==true){
                    w.waitAt=w.length-2.8f;w.hold=(9+18*w.phase)*w.speed;
                }
                int next=-1;float best=-1;
                for(int k=map.first[e];k>=0;k=map.next[k]){
                    if((k>>1)==(e>>1)||!Walkable(k>>1)||Abs(map.spans[k>>1].y-map.spans[e>>1].y)>.35f)continue;
                    float alignment=Vector3.Dot(map.Dir(e),map.Dir(k));
                    float score=alignment+(float)rng.NextDouble()*.88f;
                    if(alignment>-.45f&&score>best){best=score;next=k;}
                }
                e=next;
            }
            if(w.length>14)routes.Add(w);
        }
        void Populate(Vector3 center,DateTimeOffset t,Tile[] tiles,float rain){
            GatherCrossings(center);
            crowdLevel=SceneDetail.Level(4);
            version=Revision;routes.Clear();hubs.Clear();nearest=null;entries=0;
            origin=center;bucket=t.ToUnixTimeSeconds()/3600;intensity=RoundToInt(rain*3);
            int h=profiles?.Hour(t)??(t.Hour+((int)t.DayOfWeek is 0 or 6?48:0));
            float closest=500*500;
            if(profiles!=null)foreach(var st in profiles.stations){
                float d=(st.point-center).sqrMagnitude;
                if(d<550*550)hubs.Add(st);
                if(d<closest){closest=d;nearest=st;entries=st.hours[h];}
            }
            float day=t.Hour<5?.075f:t.Hour<7?.25f:t.Hour>=22?.47f:1;
            int cx=RoundToInt(center.x/16),cz=RoundToInt(center.z/16);
            var heat=new float[27,27];
            if(places!=null)foreach(var poi in places){
                int x=RoundToInt(poi.x/16)-cx+13,z=RoundToInt(poi.z/16)-cz+13;
                if(x< -4||z< -4||x>30||z>30)continue;
                float demand=poi.kind switch{
                    0=>t.Hour<5?.2f:3,1=>.6f,2=>t.Hour is >=9 and <21?.5f:.03f,
                    3=>t.Hour is >=11 and <23?.42f:.08f,4=>h is >=7 and <=19?.45f:.01f,
                    5=>t.Hour is >=9 and <20?1:.07f,_=>.24f};
                for(int u=Max(0,x-4);u<=Min(26,x+4);u++)
                for(int v=Max(0,z-4);v<=Min(26,z+4);v++)
                    heat[u,v]+=demand/(1+(u-x)*(u-x)+(v-z)*(v-z));
            }
            for(int x=Max(1,cx-13);x<=Min(Grid.N-2,cx+13);x++)
            for(int z=Max(1,cz-13);z<=Min(Grid.N-2,cz+13);z++){
                int id=Grid.Index(x,z);
                float activity=1+Min(8,heat[x-cx+13,z-cz+13]);
                for(int i=-1;i<=1;i++)for(int k=-1;k<=1;k++){
                    var kind=tiles[Grid.Index(x+i,z+k)].kind;
                    if(kind==Kind.Shops&&t.Hour>=9&&t.Hour<21)activity+=.32f;
                    if(kind==Kind.Offices&&h<24&&t.Hour>=8&&t.Hour<=19)activity+=.23f;
                    if(kind==Kind.Park&&t.Hour>=9&&t.Hour<19)activity+=.12f;
                }
                for(int j=map.streets[id];j>=0;j=map.spans[j].link){
                    if(!Walkable(j))continue;
                    ref var span=ref map.spans[j];
                    Vector3 p=span.origin+.5f*span.length*span.dir;
                    if((center-p).sqrMagnitude>202*202)continue;
                    float population=pulse?.atlas==null?1:Clamp(.55f+Sqrt(pulse.atlas.People(p)/26000f),.55f,2.2f);
                    // Playable Paris already renders residents and commuters.
                    float density=events!=null?events.Footfall(p):.009f*day*activity*population+.058f*pulse.Demand(p);
                    density+=.021f*(pulse?.atlas?.life?.Foot(p)??0);
                    foreach(var st in hubs){
                        float d=(st.point-p).sqrMagnitude;
                        if(d<330*330)density+=.000029f*st.hours[h]*Exp(-d/18500);
                    }
                    if(pulse?.atlas?.life is DistrictLife climate&&climate.warm>0){
                        float warmth=climate.warm*Clamp01(.55f+climate.Heat(p)*.09f);
                        density*=1+warmth*(climate.HasTree(p)||climate.Cover(p)==10?.55f:-.35f);
                    }
                    // More through traffic on active daytime frontages. Keep
                    // the overnight baseline and weather response intact.
                    float frontage=Clamp01((activity-1)*.35f+density*3.5f);
                    float flow=1+day*(.12f+.43f*frontage);
                    float expected=Min(.29f,density*flow*SceneDetail.Crowds)*(1-.33f*rain)*span.length;
                    var rng=new System.Random(unchecked(j*7919+1013));
                    for(int n=FloorToInt(expected+(float)rng.NextDouble());n>0;n--)Route(2*j+rng.Next(2),rng);
                }
            }
            routes.Sort((a,b)=>(map.Origin(a.edges[0])-center).sqrMagnitude.CompareTo((map.Origin(b.edges[0])-center).sqrMagnitude));
            int limit=crowdLevel==2?MaxWalkers:crowdLevel==0?384:736;
            if(routes.Count>limit)routes.RemoveRange(limit,routes.Count-limit);
            Array.Clear(submitted,0,submitted.Length);
            foreach(var walker in routes)submitted[TransitModels.Riders+walker.style]++;
            for(int style=0;style<8;style++){
                int slot=TransitModels.Riders+style;
                submitted[slot]+=32;
                if(submitted[slot]<=(batches[slot]?.Length??0))continue;
                int capacity=Min(MaxWalkers,NextPowerOfTwo(submitted[slot]));
                coveredByUmbrella[style]=new bool[capacity];
                batches[slot]=new Matrix4x4[capacity];strides[style]=new Vector4[capacity];
            }
        }
        double paceClock,paceOffset;
        // Apply weather speed only to elapsed time. Avoid advancing the whole
        // route when the shower intensity changes or the hour rolls over.
        double WalkClock(double time,float rain){
            double dt=time-paceClock;
            paceClock=time;
            if(dt<0||dt>10)paceOffset=0;
            else paceOffset+=dt*Clamp01(rain)*.141;
            return time+paceOffset;
        }

        struct WaitingWalker{
            public int style,index;
            public Vector3 pos,dir;
            public bool paired;
        }
        readonly WaitingWalker[] waitingNearby=new WaitingWalker[18];
        int waitingCount;
        void WaitTogether(int style,int index,Vector3 pos,Vector3 dir,double clock){
            if(waitingCount>=waitingNearby.Length)return;
            ref var current=ref waitingNearby[waitingCount];
            current=new WaitingWalker{style=style,index=index,pos=pos,dir=dir};
            for(int i=0;i<waitingCount;i++){
                ref var other=ref waitingNearby[i];
                if(other.paired||Vector3.Dot(dir,other.dir)<.68f)continue;
                var delta=pos-other.pos;
                if(Abs(delta.y)>.27f||delta.sqrMagnitude<.61f||delta.sqrMagnitude>2.55f||
                   Abs(Vector3.Dot(dir,delta))>.73f)continue;
                current.paired=other.paired=true;
                float side=Sign(delta.x*dir.z-delta.z*dir.x);
                float beat=Repeat((float)(clock%60)+.39f*(style+other.style),6);
                float turn=side*.78f*SmoothStep(0,1,Min(beat,3.4f-beat)*1.65f);
                strides[other.style][other.index].x=turn;
                strides[style][index].x=-turn;
                break;
            }
            waitingCount++;
        }
        readonly Mesh[] umbrellas=new Mesh[4];
        readonly Matrix4x4[] rainBatch=new Matrix4x4[MaxWalkers];
        static Mesh Umbrella(int shade){
            var g=new Geo();
            int hue=shade switch{0=>0x283858,1=>0xb74242,2=>0x167b81,_=>0xe3ae4b};
            var paint=Geo.C(hue);var lining=Geo.C(0x334054);
            var top=new Vector3(.12f,2.13f,.09f);
            g.Beam(top+Vector3.up*.04f,new Vector3(.193f,1.23f,.278f),.021f,lining);
            Vector3 Arc(int i,float r,float drop)=>top+new Vector3(Sin(i*PI/5)*r,-drop,Cos(i*PI/5)*r);
            for(int i=0;i<10;i++){
                var a=Arc(i,.34f,.065f);var b=Arc(i+1,.34f,.065f);
                var c=Arc(i,.54f,.24f);var d=Arc(i+1,.54f,.24f);
                g.Tri(top,a,b,paint);g.Quad(a,c,d,b,paint);
                g.Tri(top,d,c,lining);
            }
            var result=g.Bake();result.UploadMeshData(true);return result;
        }
        public void Dispose(){foreach(var mesh in umbrellas)if(mesh!=null)UnityEngine.Object.Destroy(mesh);}
        internal void Draw(Camera cam,StreetModels models,Material material,Vector3 center,float distance,
            DateTimeOffset t,Tile[] tiles,float rain,StreetFlood flood=null,SnowPrints prints=null,WeatherCover cover=null){
            visible=0;crossingPeople.Clear();
            if(!enabled||distance>360||ParisWorld.Outside(center))return;
            if(crowdLevel!=SceneDetail.Level(4)||version!=Revision||bucket!=t.ToUnixTimeSeconds()/3600||intensity!=RoundToInt(rain*3)||(center-origin).sqrMagnitude>46*46)Populate(center,t,tiles,rain);
            var draw=new RenderParams(material){camera=cam,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true};
            double time=t.ToUnixTimeMilliseconds()*.001;
            Array.Clear(submitted,0,submitted.Length);
            double clock=WalkClock(time,rain);
            waitingCount=0;
            bool umbrellasOut=flood!=null?flood.Rain>.03f:pulse?.raining??rain>.1f;
            foreach(var w in routes){
                // Keep the original path phase across changes of walking
                // speed. Delay only the distance that has not yet been walked.
                double elapsed=clock-w.lastClock;
                if(elapsed<0||elapsed>10)w.delay=0;
                else w.delay+=elapsed*w.speed*(1-w.rate);
                w.lastClock=clock;w.rate=1;
                double steps=clock*w.speed+w.phase*w.length*2-w.delay;
                float leg=w.length+w.hold,travel=(float)(steps%(2*leg));
                bool reverse=travel>leg;
                float along=Min(travel,2*leg-travel);
                bool waiting=w.hold>0&&along>=w.waitAt&&along<w.waitAt+w.hold;
                float d=along-Clamp(along-w.waitAt,0,w.hold);
                var path=w.edges;
                int i=0;
                while(i<path.Count-1&&d>map.spans[path[i]>>1].length)d-=map.spans[path[i++]>>1].length;
                map.Sample(i>0?path[i-1]:-1,path[i],i+1<path.Count?path[i+1]:-1,d,true,w.lane,out var pos,out var dir);
                if((pos-center).sqrMagnitude>180*180||dir.sqrMagnitude<.01f)continue;
                pulse?.atlas?.life?.Sidewalk(ref pos,dir,w.lane);
                if(RealRegion.Current?.unionSquare==true)MappedArt.UnionWalk(ref pos);
                if(flood!=null&&pos.y<.24f){
                    Vector3 heading=reverse?-dir:dir;
                    float curb=flood.Depth(path[i]);
                    if(curb>=.01f){
                        // Move toward the dry side of the sidewalk.
                        pos+=MappedStreets.Right(dir)*(.62f*InverseLerp(.01f,.12f,curb));
                        w.rate=Lerp(.91f,.57f,InverseLerp(.01f,.12f,curb));
                    }
                    float here=flood.At(pos),ahead=flood.At(pos+heading*1.3f);
                    if(here<StreetFlood.Crossing&&ahead>=StreetFlood.Crossing){
                        w.rate=0;waiting=true;flood.waiting++;
                    }else if(here>=.01f)w.rate=Min(w.rate,Lerp(.76f,.33f,InverseLerp(.01f,.12f,here)));
                    if(w.rate<1)flood.walkers++;
                }
                int slot=TransitModels.Riders+w.style;
                int count=submitted[slot]++;
                int person=RoundToInt(w.phase*100000);
                var facing=reverse?-dir:dir;
                float grade=CityGrade.Slope(pos,facing);
                w.rate*=Clamp(1-Max(0,grade)*2.2f-Max(0,-grade-.07f)*1.4f,.44f,1);
                bool open=umbrellasOut&&w.phase<.78f&&(pos-center).sqrMagnitude<110*110&&cover?.Under(pos)!=true;
                coveredByUmbrella[w.style][count]=open;
                var pose=StreetModels.Stride((int)(steps/1.48%1*48));
                if(open)pose=new Vector4(waiting?-1:pose.x,0,1,8);
                else if(waiting)pose=new Vector4(0,0,.056f,-3);
                strides[w.style][count]=StreetModels.Dress(pose,person);
                if(waiting&&!open&&(pos-cam.transform.position).sqrMagnitude<34*34)
                    WaitTogether(w.style,count,pos,facing,time);
                prints?.Trace(person,pos,facing,true);
                batches[slot][count]=Matrix4x4.TRS(pos,Quaternion.LookRotation(facing),Vector3.one);
            }
            CrossGroups(t,umbrellasOut,flood,prints,cover);
            models.RankPortraits(cam.transform.position,batches,submitted,strides);
            for(int style=0;style<8;style++){
                int slot=TransitModels.Riders+style,count=submitted[slot];
                if(count==0)continue;
                var batch=batches[slot];
                int covered=0;
                if(umbrellasOut)for(int j=0;j<count;j++){
                    if(!coveredByUmbrella[style][j])continue;
                    ref var pose=ref batch[j];
                    if(cover!=null&&cover.Active){
                        cover.Umbrella(pose.MultiplyPoint3x4(new Vector3(.12f,2.04f,.09f)),.54f);
                    }
                    rainBatch[covered++]=pose;
                }
                if(covered>0&&SystemInfo.supportsInstancing){
                    int shade=style%4;
                    if(umbrellas[shade]==null)umbrellas[shade]=Umbrella(shade);
                    Graphics.RenderMeshInstanced(draw,umbrellas[shade],0,rainBatch,covered);
                }
                models.Actors(draw,TransitModels.PersonDetail+style*TransitModels.WalkFrames,batch,count,strides[style]);
                visible+=count;
            }
        }
    }
}
