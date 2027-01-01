using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] Skies={"Auto","Fair","Overcast","Rain","Clearing","Snow","Thaw"};
        int skyMode,seasonPreview;
        static readonly string[] SeasonNames={"Calendar","Spring","Summer","Autumn","Winter"};
        int VisualDay=>seasonPreview switch{1=>104,2=>194,3=>284,4=>0,_=>wallet.Day};
        void NextSky(){
            skyMode=(skyMode+1)%Skies.Length;
            Notify("Weather  ·  "+Skies[skyMode]);
        }
        internal static float Forecast(int key)=>((Geo.Hash(unchecked((uint)(key+Bay.World*739+94)))>>8)&65535)/65535f;
        internal static Unity.Mathematics.float4 DayForecast(int day,RegionalCompact plan=default){
            int p=day*4;
            return new Unity.Mathematics.float4(plan.Weather(p,Forecast(p)),plan.Weather(p+1,Forecast(p+1)),
                plan.Weather(p+2,Forecast(p+2)),plan.Weather(p+3,Forecast(p+3)));
        }
        // The HUD calendar has twelve 30-day months. Cache a daily solar offset,
        // using a milder range for subtropical and Pacific coast cities.
        internal static float SeasonSun(int day,int world){
            float amplitude=world==11?.09f:world==1||world==4||world==5||world==8?.32f:.19f;
            return amplitude*Cos((day%360-170)*PI/180);
        }
        void UpdateSky(){
            // Interpolate seeded six-hour forecasts across midnight and save loads.
            float hour=localTime;
            int day=wallet.Day;
            int period=day*4+FloorToInt(hour/6);
            var plan=liveParis==null?wallet.compact:default;
            float storm=Lerp(plan.Weather(period,Forecast(period)),plan.Weather(period+1,Forecast(period+1)),SmoothStep(0,1,Repeat(hour,6)/6));
            float rain=SmoothStep(0,1,InverseLerp(.71f,.93f,storm));
            float cloud=SmoothStep(0,1,InverseLerp(.24f,.8f,storm));
            float wet=Max(rain,.74f*InverseLerp(.76f,.95f,Forecast(period))*(1-Repeat(hour,6)/6));
            if(skyMode>0){
                rain=skyMode==3||skyMode==5?1:0;
                cloud=skyMode==1?0:skyMode==4||skyMode==6?.26f:1;
                wet=skyMode>=3&&skyMode<=5?1:0;
            }
            float season=liveParis!=null?(liveParis.DisplayTime.DayOfYear-1)/365f:Repeat(VisualDay/360f,1);
            float autumn=Clamp01(1-Abs(season-.79f)*7);
            float winter=Clamp01(1-Min(season,1-season)*7);
            float spring=Clamp01(1-Abs(season-.29f)*6);
            float summer=Clamp01(1-Abs(season-.54f)*6);
            float climate=Bay.World==11?.08f:Bay.World==2||Bay.World==6||Bay.World==10?.4f:1;
            float cold=Bay.World==3||Bay.World==7?1:Bay.World==1||Bay.World==5||Bay.World==4||Bay.World==8?.62f:Bay.World==9?.38f:0;
            float freeze=skyMode==5?1:skyMode==0?SmoothStep(0,1,InverseLerp(.24f,.66f,winter*cold)) : 0;
            if(skyMode==0&&plan.WeatherKind(day)!=0){
                freeze=0;
                if(plan.WeatherKind(day)==2||plan.WeatherKind(day)==3){summer=1;winter=0;}
            }
            autumn*=climate;winter*=climate;
            if(liveParis?.pulse?.atlas?.life is DistrictLife life){
                float leaf=InverseLerp(.055f,.54f,life.Green(focus,season));
                summer=Lerp(summer,leaf,.4f);
                spring*=.68f+.54f*leaf;
                autumn*=1-.46f*leaf;
                winter*=1-.48f*leaf;
            }
            float mist=Clamp01(1-Abs(hour-6.4f)/2.15f)*(.28f+.36f*winter+.36f*wet)*(1-rain);
            Vector2? wind=null;
            if(liveParis!=null){
                var weather=liveParis.weather;
                var report=weather.current;
                // Do not inherit the player's simulated rain, winter snow or sky override.
                rain=report?.rain??0;mist=report?.mist??0;cloud=report?.cloud??.22f;
                var sun=liveParis.pulse?.solar;
                if(sun!=null){
                    float layers=1-(1-sun.low*.01f)*(1-sun.mid*.008f)*(1-sun.high*.004f);
                    cloud=Lerp(cloud,layers,report==null?1:.58f);
                }
                freeze=report?.snow??0;wet=report==null?0:weather.wet;
                if(report!=null){
                    var drift=report.Drift;
                    if(sun!=null)drift*=1+Clamp01((sun.gust-report.wind)/45)*(.32f+.29f*Sin((float)(liveParis.data.ViewNow%3600)*.43f));
                    wind=drift;
                }
                if(!liveParis.playing&&liveParis.Drainage&&!liveParis.map&&liveParis.drains.storm.Current is StormFlow.Frame sample){
                    rain=Clamp01(sample.rain/18);
                    wet=Max(rain,sample.surface>0?.72f:0);
                    cloud=Max(cloud,rain*.84f);freeze=0;
                }
            }
            if(traffic!=null)traffic.scenarioRain=liveParis==null&&(!RealRegion.Active||skyMode!=0);
            if(traffic?.gauge is RainGauge gauge){
                gauge.automatic=liveParis!=null||skyMode==0;
                bool viewing=liveParis!=null&&!liveParis.playing;
                gauge.Tick(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    !diagnostic&&Application.isFocused&&gauge.automatic&&(!viewing||liveParis.Drainage));
                if(gauge.automatic&&!viewing){
                    if(liveParis==null){freeze=0;rain=wet=0;}
                    // Particle intensity only. Drainage consumes millimetres directly.
                    if(gauge.Fresh&&freeze==0){
                        rain=gauge.Supplying?Clamp01(Sqrt(gauge.Rate/18)):0;
                        wet=Max(wet,rain);cloud=Max(cloud,rain*.85f);
                    }
                }
            }
            float snowPack=SeasonalSurface(rain,freeze,cloud,ref wet,spring*climate,summer);
            Shader.SetGlobalFloat("_SweepSeconds",localTime*3600);
            view.Weather(rain,cloud,wet,autumn,winter,mist,hour,wind,liveParis?.data?.ViewNow);
            nearbyRoofs.Begin(cam.transform.position,traffic?.StreetQuality??1,rain>.025f||wet>.05f||snowPack>.05f);
            if(nearbyRoofs.Active)buses?.Roofs(nearbyRoofs,cam.transform.position);
            if(traffic!=null){traffic.Rain=rain;traffic.Snow=freeze*rain;traffic.cover=nearbyRoofs;}
        }
    }
    public sealed partial class HarborView
    {
        float rainfall,overcast;
        ShowerMotion shower;
        Material drops;
        readonly System.Collections.Generic.List<int> asphalt=new();
        readonly byte[] condition=new byte[Count*4];
        bool finishDirty;
        // Average wear of the flats on each lot, and lots behind a scaffold.
        internal static readonly byte[] HomeWear=new byte[Count];
        internal static readonly System.Collections.Generic.HashSet<int> HomeWorks=new();
        // Update projected wear without invalidating the district mesh on birthdays.
        void FinishAge(int id,in Tile tile){
            if(tile.kind==Kind.Road)return;
            int i=id*4+1;
            byte age=0;
            if(tile.kind>=Kind.Homes&&tile.level>0&&tile.build==0){
                int exposure=Clamp(tile.condition.Exposure(tile.age)*2,0,255);
                // A serviced apartment can still have a weathered exterior.
                // Renovation of the whole building resets both contributions below.
                if(tile.kind==Kind.Homes&&!tile.mapped&&HomeWear[id]>0)
                    exposure=Max((int)HomeWear[id],exposure*2/3);
                age=(byte)Clamp(exposure+Min(110,tile.distress),0,255);
            }
            // Refurbished facades start clean. Vacancy and structural damage
            // show through even on relatively new lots. Reuse the wear texture.
            if(tile.build==0&&tile.kind>=Kind.Homes&&Grid.Zoned(tile.kind)){
                if(tile.condition.repaired&&tile.condition.damage==0)age=(byte)Min(28+tile.condition.finishMonths*2,(int)age);
                if(tile.condition.closed>0||tile.condition.damage>0)
                    age=(byte)Max((int)age,Min(255,80+tile.condition.damage*2+(tile.condition.closed>0?52:0)));
            }
            if(condition[i]!=age){condition[i]=age;finishDirty=true;}
        }
        Texture2D roadCondition;
        internal static int Wear(in Tile t)=>Clamp(t.age/3,0,100);
        internal static int SurfaceWear(in Tile t){
            // Real traffic and repeated stops concentrate polish and patching.
            // Keep the tariff and resurfacing thresholds tied to road age.
            int traffic=Clamp(t.traffic,0,100);
            int braking=(t.busMask!=0?21:0)+(t.junction!=0||t.ringSize!=0?16:0);
            return Clamp(Wear(t)*(79+traffic/2+braking)/100,0,100);
        }
        void RoadCondition(bool scan){
            if(scan){
                asphalt.Clear();
                for(int j=0;j<condition.Length;j+=4)condition[j]=condition[j+2]=condition[j+3]=0;
                for(int i=0;i<Count;i++)if(map[i].kind==Kind.Road)asphalt.Add(i);
            }
            bool dirty=scan||finishDirty;finishDirty=false;
            foreach(int id in asphalt){
                byte value=(byte)(SurfaceWear(map[id])*255/100);
                int k=id*4;
                var book=staffReports?.Cleaning;
                int due=book?.Due?[id]??0;
                byte grit=book?.Dirt?[id]??0;
                if(condition[k]==value&&condition[k+1]==grit&&condition[k+2]==(byte)due&&condition[k+3]==due>>8)continue;
                condition[k]=value;condition[k+1]=grit;
                condition[k+2]=(byte)due;condition[k+3]=(byte)(due>>8);dirty=true;
            }
            if(!dirty)return;
            if(!roadCondition)roadCondition=new Texture2D(N,N,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            roadCondition.LoadRawTextureData(condition);roadCondition.Apply(false);
            Shader.SetGlobalTexture("_RoadWearMap",roadCondition);
        }
        internal void Weather(float rain,float cloud,float wet,float autumn,float winter,float mist,float hour,Vector2? wind=null,double? liveTime=null){
            rainfall=rain;overcast=cloud;wetness=wet;
            if(rain>=.04f)shower.Advance(liveTime??Time.timeAsDouble,liveTime.HasValue,wind);
            else shower=default;
            // Use the same air mass for trees, parasols, flags and clothing.
            float seconds=(float)((liveTime??Time.timeAsDouble)%180);
            Vector2 flow=rain>=.04f?shower.Wind:wind??new Vector2(1.42f+.37f*Sin(seconds*PI/6),.62f);
            var gust=Vector2.ClampMagnitude(flow*.42f,2.2f);
            Shader.SetGlobalVector("_GroveWind",new Vector4(gust.x,gust.y,seconds,gust.magnitude));
            Shader.SetGlobalVector("_CityWeather",new Vector4(rain,cloud,wet,quality?1:0));
            Shader.SetGlobalVector("_Foliage",new Vector4(autumn,winter,mist,hour));
        }
        internal int WeatherParticles{get;private set;}
        void RainCurtain(float distance,bool inside,float budget){
            WeatherParticles=0;
            if(inside||cam.cullingMask==0||rainfall<.04f||distance>=340)return;
            // Match the zero-opacity branch in Showers. The wind and rain
            // clock still advance while an analytical overlay is open.
            if(!CityRendering.Reference&&(Shader.GetGlobalFloat("_DataLayer")>=1||
                Shader.GetGlobalFloat("_TransitPlan")>=1||Shader.GetGlobalFloat("_HousingView")>=1))return;
            int count=ShowerMotion.Count(rainfall,quality,distance,budget);
            if(count==0)return;
            if(!drops)drops=new Material(Resources.Load<Shader>("Showers"));
            drops.SetVector(showerTravel,shower.Travel);
            drops.SetVector(showerFlow,new Vector4(shower.Wind.x,shower.Wind.y,shower.Seconds,count));
            var draw=new RenderParams(drops){camera=cam,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,worldBounds=new Bounds(cam.transform.position,Vector3.one*38)};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,count*3);
            WeatherParticles=count;
        }
        static readonly int showerTravel=Shader.PropertyToID("_ShowerTravel"),showerFlow=Shader.PropertyToID("_ShowerFlow");
    }

    // Integrate wind displacement instead of multiplying the current gust
    // by the age of the game. The latter teleports the entire field when
    // live wind changes, especially during long sessions and at hour seams.
    internal struct ShowerMotion
    {
        internal const int Limit=6800;
        internal Vector4 Travel;
        internal Vector2 Wind;
        internal float Seconds;
        double last;
        bool ready,live;
        internal static int Count(float rain,bool high,float distance,float budget){
            if(rain<.04f||distance>=340)return 0;
            float zoom=1-SmoothStep(0,1,InverseLerp(210,340,distance));
            float detail=Lerp(.66f,1,InverseLerp(.48f,.94f,budget));
            return RoundToInt(Limit*Clamp01(rain)*(high?1:.39f)*zoom*detail);
        }
        internal void Advance(double now,bool observed,Vector2? drift){
            // Each fall speed is a multiple of .2 m/s. Over 180 seconds
            // every particle completes a whole number of 36 metre wraps.
            Seconds=(float)(now%180);
            var target=drift??new Vector2(2.75f+.56f*Sin(Seconds*PI/6),.69f+.43f*Sin(Seconds*PI/10));
            var rain=drift.HasValue?target*.76f:target;
            var snow=drift.HasValue?target*.29f:target*.24f;
            double elapsed=now-last;
            if(!ready||live!=observed||System.Math.Abs(elapsed)>2){
                Travel=Vector4.zero;
            }else{
                float dt=(float)elapsed;
                Travel.x=Repeat(Travel.x+rain.x*dt,36);
                Travel.y=Repeat(Travel.y+rain.y*dt,36);
                Travel.z=Repeat(Travel.z+snow.x*dt,36);
                Travel.w=Repeat(Travel.w+snow.y*dt,36);
            }
            Wind=rain;last=now;live=observed;ready=true;
        }
    }
}
