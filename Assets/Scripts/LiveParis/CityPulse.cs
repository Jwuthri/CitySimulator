using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Process=System.Diagnostics.Process;

namespace Haven
{
    // One read-only source for local crowd, transport and atmosphere changes.
    // The helper publishes complete JSON documents; the player never waits for HTTP.
    internal sealed class CityPulse : IDisposable
    {
        [Serializable] internal sealed class Row {
            public long at,until;
            public float direction,period,current,heading,swell;
            public float value,temperature,dust,optical,coarse,low,mid,high,direct,diffuse,gust;
            public string text,source,kind,line,link;
            public double[] route;
            public bool area,historical;
            [NonSerialized] internal Vector3[] path;
            [NonSerialized] internal bool report;
            public double lat,lon;
            public int delay,day,train;
            public bool cancel;
            [NonSerialized] internal Vector3 point;
        }
        [Serializable] internal sealed class Sheet {
            public long received,observed;
            public string source;
            public Row[] rows,adjust;
            public string[] alerts;
            public bool partial;
            internal Row Sample(double clock,int age){
                int l=0,r=rows.Length;
                while(l<r){
                    int mid=(l+r)/2;
                    if(rows[mid].at<=clock)l=mid+1;else r=mid;
                }
                return l>0&&clock-rows[l-1].at<=age?rows[l-1]:null;
            }
        }
        internal readonly LiveAtlas atlas;
        readonly ParisHistory history;
        readonly LiveLocation city;
        readonly string seed;
        readonly Texture2D texture,relief,heat;
        Sheet roads,pastRoads,lastRoads;
        internal Sheet Source(string name)=>name switch{
            "vigilance"=>vigilance,"localweather"=>localWeather,
            "service"=>live,"swell"=>sea,"level"=>level,"atmosphere"=>atmosphere,
            "sunlight"=>sunlight,"beaches"=>beaches,"roadstate"=>roads,
            "agenda" when !city.Paris=>agenda,_=>calendar.Source(name)
        };
        internal double NextCheck=>refresh;
        long roadStamp;
        internal bool district;
        internal void Terrain(float range,Vector3 center=default){
            if(atlas?.life==null)return;
            atlas.life.ApproachRelief(center,range);
            float scale=.69f*SmoothStep(0,1,InverseLerp(110,245,range));
            atlas.life.scale=scale;
            Shader.SetGlobalFloat("_ReliefScale",scale*655.35f);
        }
        readonly Dictionary<string,long> modified=new();
        Process worker;
        double refresh,read,districtCheck;
        bool waiting;
        Sheet sea,beaches,vigilance,localWeather;
        internal Row waves;
        internal Vector4 waveState;
        Sheet sunlight,atmosphere,level,agenda,live,recorded;
        long replayStamp;
        internal Sheet service;
        internal readonly ParisAgenda calendar=new();
        int calendarRevision;
        internal Row air,water,solar;
        internal readonly StreetScene street=new();
        internal string Datum=>level?.source;
        internal float roadFactor=1,exposure,stage;
        internal bool raining;
        internal bool Loading=>worker!=null&&!worker.HasExited;
        internal int bulletin,train,show,version;
        internal readonly List<Row> shows=new();
        readonly List<(Vector3 point,float gain)> activity=new();
        long block=long.MinValue;
        internal CityPulse(LiveAtlas atlas,ParisHistory history,LiveLocation city,string seed){
            this.history=history;this.city=city;this.atlas=atlas;this.seed=seed;
            if(atlas==null)return;
            if(atlas.life!=null){
                relief=new Texture2D(256,256,TextureFormat.R16,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                relief.LoadRawTextureData(atlas.life.dem);relief.Apply(false,true);
                Shader.SetGlobalTexture("_LiveRelief",relief);
                if(atlas.life.thermal!=null){
                    heat=new Texture2D(256,256,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
                    heat.LoadRawTextureData(atlas.life.thermal);heat.Apply(false,true);
                    Shader.SetGlobalTexture("_LiveHeat",heat);
                }
            }
            texture=new Texture2D(128,128,TextureFormat.R8,false,true){
                name="VIIRS · neighbourhood light",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            texture.LoadRawTextureData(atlas.lights);texture.Apply(false,true);
            Shader.SetGlobalTexture("_LiveRadiance",texture);
        }
        bool SurveyDue(string root){
            bool Due(string key,int days){
                string path=Path.Combine(root,key);
                if(!File.Exists(path))path=Path.Combine(seed,key);
                return !File.Exists(path)||(DateTime.UtcNow-File.GetLastWriteTimeUtc(path)).TotalDays>=days;
            }
            int id=city.id;
            if(Due($"Access{id}.bin",30)||Due($"Fronts{id}.bin",30)||Due($"Locale{id}.bin",30)
               ||Due($"Climate{id}.bin",90)||Due($"Runways{id}.bin",90))return true;
            return atlas?.life?.legacy==true||Due($"StreetLocal{id}.bin",id==7?14:30)||Due($"Almanac{id}.bin",90)
                ||id==9&&Due("TokyoWards.bin",90)||Due($"Life{id}.bin",30)||Due($"Season{id}.bin",28)||Due($"Relief{id}.bin",365)
                ||id==9&&Due("Chiyoda.bin",90)
                ||id is 5 or 6 or 7 or 8 or 10&&Due($"Profile{id}.bin",id switch {5 or 6=>7,8=>90,_=>30});
        }
        void Start(double now){
            if(city.id==12){refresh=double.PositiveInfinity;return;}
            refresh=now+(city.id==11&&string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TIDEHAVEN_GTFS_RT_11"))?3600:75);
            try{
                if(worker!=null&&!worker.HasExited)return;
                worker?.Dispose();worker=null;
                string exe=Path.Combine(Application.dataPath,"Helpers","ParisData");
                if(Application.isEditor)exe=Path.GetFullPath(Path.Combine(Application.dataPath,"../Build/inputs/ParisUpdater/bin/ParisData"));
                if(now>=districtCheck){
                    districtCheck=now+86400;
                    string root=Path.Combine(history.folder,"District");
                    if(SurveyDue(root))using(Process.Start(new System.Diagnostics.ProcessStartInfo(exe){
                        Arguments=$"\"{root}\" \"{seed}\" --district {city.id}",WorkingDirectory=history.folder,
                        UseShellExecute=false,CreateNoWindow=true})){}
                }
                worker=Process.Start(new System.Diagnostics.ProcessStartInfo(exe){
                    Arguments=$"\"{history.folder}\" \"{seed}\" --pulse {city.id}",WorkingDirectory=history.folder,
                    UseShellExecute=false,CreateNoWindow=true});
            }catch(Exception e){Debug.LogWarning("Live Cities · "+e.Message);}
        }
        Sheet Parse(string raw){
            var doc=JsonUtility.FromJson<Sheet>(raw);
            if(doc?.rows==null||doc.rows.Length>12000||doc.received<=0)throw new InvalidDataException("Invalid observations");
            foreach(var q in doc.rows)if(q.lat!=0)q.point=city.World(q.lat,q.lon);
            return doc;
        }
        void Load(string key,ref Sheet sheet){
            try{
                string path=Path.Combine(history.folder,key+".json");
                var info=new FileInfo(path);
                if(!info.Exists||info.Length>4000000)return;
                long ticks=info.LastWriteTimeUtc.Ticks;
                if(modified.TryGetValue(key,out var prev)&&prev==ticks)return;
                modified[key]=ticks;
                string raw=File.ReadAllText(path);
                var doc=Parse(raw);
                if(key=="service"||key=="roadstate")history.Record(key,doc.received,ParisHistory.Pack(raw));
                if(key=="agenda")block=long.MinValue;
                sheet=doc;
            }catch(Exception e){Debug.LogWarning("Live Cities · "+key+" · "+e.Message);}
        }
        internal void Tick(ParisFeeds data,ParisWeather weather,bool online){
            double now=data.now,clock=data.ViewNow;
            if(online&&now>=refresh)Start(now);
            bool loading=Loading;
            if(now>=read||waiting&&!loading){
                read=now+2;
                Load("atmosphere",ref atmosphere);Load("level",ref level);
                if(city.id==10){Load("roadstate",ref roads);Load("beaches",ref beaches);}
                if(city.id is 6 or 7 or 9 or 10 or 11)Load("swell",ref sea);
                Load("sunlight",ref sunlight);Load("service",ref live);
                if(city.Paris){
                    Load("vigilance",ref vigilance);Load("localweather",ref localWeather);
                    calendar.Read(history.folder,now);
                    if(calendarRevision!=calendar.revision){
                        calendarRevision=calendar.revision;
                        agenda=new Sheet{rows=calendar.rows.ToArray()};block=long.MinValue;
                    }
                }else Load("agenda",ref agenda);
            }
            waiting=loading;
            if(city.id==10&&atlas?.life!=null){
                long at=history.Find("roadstate",1200);
                if(at!=roadStamp){
                    roadStamp=at;pastRoads=null;
                    if(at>0)try{pastRoads=Parse(history.Read("roadstate",at));}catch(Exception){history.failed=true;}
                }
                var sheet=data.Replay?pastRoads:roads;
                if(sheet!=null&&(clock-sheet.received>1200||clock<sheet.received))sheet=null;
                if(sheet!=lastRoads||block!=(long)clock/300){
                    lastRoads=sheet;atlas.life.congestion.Clear();atlas.life.revision++;
                    if(sheet!=null)foreach(var q in sheet.rows)
                        if(q.at<=clock&&clock-q.at<1200)atlas.life.congestion[q.train]=(int)q.value;
                }
            }
            long stamp=history.Find("service",180);
            if(stamp!=replayStamp){
                replayStamp=stamp;recorded=null;
                if(stamp>0)try{recorded=Parse(history.Read("service",stamp));}
                catch(Exception){history.failed=true;}
            }
            service=data.Replay?recorded:live!=null&&now>=live.received&&now-live.received<=180?live:null;
            solar=sunlight?.Sample(clock,5400);
            var wind=weather.current?.Drift??Vector2.zero;
            Shader.SetGlobalVector("_LiveClouds",solar==null?Vector4.zero:new Vector4(
                solar.low*.01f,solar.mid*.01f,solar.high*.01f,1+solar.direct/(solar.direct+solar.diffuse+1)));
            Shader.SetGlobalVector("_LiveDrift",new Vector4(wind.x,wind.y,solar?.gust??0,(float)(clock%86400)));
            air=atmosphere?.Sample(clock,5400);
            water=level?.Sample(clock,city.id>=9?5400:7200);
            float haze=air==null?0:Clamp01((air.value-4)/85+air.optical*.32f+air.coarse*.001f);
            float dust=air==null?0:Clamp01(air.dust/90);
            stage=water==null?0:.32f*(float)Math.Tanh((water.value-(city.Paris?1.2f:0))*(city.id==8?.35f:city.id==10?2:.9f));
            Shader.SetGlobalVector("_LiveConditions",new Vector4(haze,dust,stage,texture!=null?1:0));
            var w=weather.current;
            waves=sea?.Sample(clock,5400);
            float theta=(waves?.direction??w?.direction??0)*Deg2Rad;
            float flow=(waves?.heading??0)*Deg2Rad;
            float drift=waves?.current??0;
            float height=waves==null?.035f+wind.magnitude*.012f:Clamp(waves.value,.04f,5);
            waveState=new Vector4(-Sin(theta),-Cos(theta),height,waves?.period??3.2f);
            Shader.SetGlobalVector("_LiveWave",waveState);
            Shader.SetGlobalVector("_LiveCurrent",new Vector4(Sin(flow)*drift,Cos(flow)*drift,waves?.swell??0,(float)(clock%86400)));
            if(atlas?.life!=null){
                atlas.life.warm=InverseLerp(21,34,w?.temperature??0)*Clamp01((solar?.direct??250)/490);
                Shader.SetGlobalFloat("_LiveWarm",heat==null?0:atlas.life.warm);
            }
            data.runwaySurvey=atlas?.life;
            data.runwayWind=wind;
            raining=w!=null && w.rain>0 && w.snow==0 && w.wind<50;
            exposure=w==null?0:Clamp01(w.rain*.8f+w.snow*.23f+Max(0,w.wind-25)*.009f);
            roadFactor=w==null?1:Clamp(1-.14f*w.rain-.15f*w.snow-.07f*weather.wet-.2f*w.mist-.12f*Clamp01((3-w.visibility)/3),.55f,1);
            if(block==(long)clock/300)return;
            atlas?.life?.Update(data.local,atlas);
            block=(long)clock/300;version++;activity.Clear();shows.Clear();areaDemand=0;losses.Clear();show=0;
            if(agenda==null)return;
            foreach(var q in agenda.rows){
                if(city.Paris){
                    if(q.historical)continue;
                    var window=new ParisMobility.Window{row=q,start=(float)((q.at-clock)/60),end=(float)((q.until-clock)/60)};
                    if(window.end < -window.Tail||window.start>8*1440)continue;
                    if(window.end>=0)shows.Add(q);
                    float gainNow=window.Wave(0);
                    if(gainNow>0){
                        if(q.area)areaDemand=Min(1,areaDemand+gainNow*(window.Loss?(string.IsNullOrEmpty(q.line)?.55f:.07f):.1f));
                        else activity.Add((window.Gateway(0),q.value*gainNow));
                        if(window.Loss&&window.During(0))losses.Add(window);
                    }
                    continue;
                }
                if(clock>q.until+2700||clock<q.at-8*86400)continue;
                if(clock<=q.until)shows.Add(q);
                if(q.at-clock>3600)continue;
                float gain=clock<q.at?1-(float)(q.at-clock)/3600:clock>q.until?1-(float)(clock-q.until)/2700:
                    .54f+.46f*Clamp01(1-(float)Math.Min(clock-q.at,q.until-clock)/1800);
                activity.Add((q.point,q.value*gain));
            }
        }
        internal Row Beach(string name,double clock){
            if(beaches!=null)foreach(var r in beaches.rows)
                if(r.text==name&&r.at<=clock&&clock-r.at<10800)return r;
            return null;
        }
        float areaDemand;
        internal readonly List<ParisMobility.Window> losses=new();
        internal float Demand(Vector3 p){
            float v=areaDemand;
            foreach(var e in activity){
                float d=(e.point-p).sqrMagnitude;
                if(d<160000)v+=e.gain*Exp(-d/23500);
            }
            return Min(3,v);
        }
        public void Dispose(){
            worker?.Dispose();
            street.Dispose();
            Shader.SetGlobalVector("_LiveClouds",Vector4.zero);
            Shader.SetGlobalVector("_LiveDrift",Vector4.zero);
            Shader.SetGlobalVector("_LiveWave",Vector4.zero);
            Shader.SetGlobalVector("_LiveCurrent",Vector4.zero);
            Shader.SetGlobalTexture("_LiveHeat",Texture2D.blackTexture);
            Shader.SetGlobalFloat("_LiveWarm",0);
            if(heat!=null)UnityEngine.Object.Destroy(heat);
            Shader.SetGlobalInt("_MouthCount",0);
            Shader.SetGlobalFloat("_ReliefScale",0);
            Shader.SetGlobalTexture("_LiveRelief",Texture2D.blackTexture);
            if(relief!=null)UnityEngine.Object.Destroy(relief);
            Shader.SetGlobalVector("_LiveConditions",Vector4.zero);
            Shader.SetGlobalTexture("_LiveRadiance",Texture2D.whiteTexture);
            if(texture!=null)UnityEngine.Object.Destroy(texture);
        }
    }
}
