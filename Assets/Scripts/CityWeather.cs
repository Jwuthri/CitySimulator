using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] Skies={"Auto","Fair","Overcast","Rain","Clearing","Snow"};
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
                cloud=skyMode==1?0:skyMode==4?.26f:1;
                wet=skyMode>=3?1:0;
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
            Shader.SetGlobalVector("_Season",new Vector4(spring*climate,summer,freeze,freeze*wet));
            float mist=Clamp01(1-Abs(hour-6.4f)/2.15f)*(.28f+.36f*winter+.36f*wet)*(1-rain);
            Vector4 wind=Vector4.zero;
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
                    wind=new Vector4(drift.x,drift.y,1,(float)(liveParis.data.ViewNow%3600));
                }
                Shader.SetGlobalVector("_Season",new Vector4(spring*climate,summer,freeze,freeze*wet));
            }
            Shader.SetGlobalVector("_ParisWind",wind);
            Shader.SetGlobalFloat("_SweepSeconds",localTime*3600);
            view.Weather(rain,cloud,wet,autumn,winter,mist,hour);
            if(traffic!=null){traffic.Rain=rain;traffic.Snow=freeze*rain;}
        }
    }
    public sealed partial class HarborView
    {
        float rainfall,overcast;
        Mesh shower;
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
                int exposure=Clamp((tile.age/30)*8,0,255);
                // A serviced apartment can still have a weathered exterior.
                // Renovation of the whole building resets both contributions below.
                if(tile.kind==Kind.Homes&&!tile.mapped&&HomeWear[id]>0)
                    exposure=Max((int)HomeWear[id],exposure*2/3);
                age=(byte)Clamp(exposure+Min(110,tile.distress),0,255);
            }
            // Refurbished facades start clean. Vacancy and structural damage
            // show through even on relatively new lots. Reuse the wear texture.
            if(tile.build==0&&tile.kind>=Kind.Homes&&Grid.Zoned(tile.kind)){
                if(tile.condition.repaired&&tile.condition.damage==0)age=(byte)Min(28,(int)age);
                if(tile.condition.closed>0||tile.condition.damage>0)
                    age=(byte)Max((int)age,Min(255,80+tile.condition.damage*2+(tile.condition.closed>0?52:0)));
            }
            if(condition[i]!=age){condition[i]=age;finishDirty=true;}
        }
        Texture2D roadCondition;
        internal static int Wear(in Tile t)=>Clamp(t.age/3,0,100);
        void RoadCondition(bool scan){
            if(scan){
                asphalt.Clear();
                for(int j=0;j<condition.Length;j+=4)condition[j]=condition[j+2]=condition[j+3]=0;
                for(int i=0;i<Count;i++)if(map[i].kind==Kind.Road)asphalt.Add(i);
            }
            bool dirty=scan||finishDirty;finishDirty=false;
            foreach(int id in asphalt){
                byte value=(byte)(Wear(map[id])*255/100);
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
        internal void Weather(float rain,float cloud,float wet,float autumn,float winter,float mist,float hour){
            rainfall=rain;overcast=cloud;wetness=wet;
            Shader.SetGlobalVector("_CityWeather",new Vector4(rain,cloud,wet,quality?1:0));
            Shader.SetGlobalVector("_Foliage",new Vector4(autumn,winter,mist,hour));
        }
        void RainCurtain(float distance,bool inside){
            if(rainfall<.04f||inside||distance>340||cam.cullingMask==0)return;
            if(!drops){
                drops=new Material(Resources.Load<Shader>("Showers"));
                // Every triangle is one streak. The vertex shader wraps world
                // positions around the camera so turning never rotates the rain.
                var g=new Geo();
                for(int i=0;i<6800;i++){
                    float F(int k)=>(Geo.Hash((uint)(i*3+k))&65535)/65536f;
                    var p=new Vector3(F(0),F(1),F(2));
                    g.Tri(p,p+Vector3.right*2,p+Vector3.up*2,Geo.C(0xffffff));
                }
                shower=g.Bake();shower.bounds=new Bounds(Vector3.zero,Vector3.one*70);
            }
            Graphics.RenderMesh(new RenderParams(drops){camera=cam,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false},
                shower,0,Matrix4x4.Translate(cam.transform.position));
        }
    }
}
