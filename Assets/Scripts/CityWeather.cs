using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] Skies={"Auto","Fair","Overcast","Rain","Clearing"};
        int skyMode;
        void NextSky(){
            skyMode=(skyMode+1)%Skies.Length;
            Notify("Weather  ·  "+Skies[skyMode]);
        }
        void UpdateSky(){
            // Interpolate seeded six-hour forecasts across midnight and save loads.
            float hour=localTime;
            int day=wallet.Day;
            int period=day*4+FloorToInt(hour/6);
            float Forecast(int key)=>((Geo.Hash(unchecked((uint)(key+Bay.World*739+94)))>>8)&65535)/65535f;
            float storm=Lerp(Forecast(period),Forecast(period+1),SmoothStep(0,1,Repeat(hour,6)/6));
            float rain=SmoothStep(0,1,InverseLerp(.71f,.93f,storm));
            float cloud=SmoothStep(0,1,InverseLerp(.24f,.8f,storm));
            float wet=Max(rain,.74f*InverseLerp(.76f,.95f,Forecast(period))*(1-Repeat(hour,6)/6));
            if(skyMode>0){
                rain=skyMode==3?1:0;
                cloud=skyMode==1?0:skyMode==4?.26f:1;
                wet=skyMode>=3?1:0;
            }
            float season=Repeat(day/365f,1);
            float autumn=Clamp01(1-Abs(season-.79f)*7);
            float winter=Clamp01(1-Min(season,1-season)*7);
            view.Weather(rain,cloud,wet,autumn,winter);
            if(traffic!=null)traffic.Rain=rain;
        }
    }
    public sealed partial class HarborView
    {
        float rainfall,overcast;
        Mesh shower;
        Material drops;
        readonly System.Collections.Generic.List<int> asphalt=new();
        readonly byte[] condition=new byte[Count*2];
        bool finishDirty;
        // Update projected wear without invalidating the district mesh on birthdays.
        void FinishAge(int id,in Tile tile){
            int i=id*2+1;
            byte age=tile.kind>=Kind.Homes&&tile.level>0&&tile.build==0?
                (byte)Clamp((tile.age/30)*8+Min(110,tile.distress),0,255):(byte)0;
            if(condition[i]!=age){condition[i]=age;finishDirty=true;}
        }
        Texture2D roadCondition;
        internal static int Wear(in Tile t)=>Clamp(t.age/3,0,100);
        void RoadCondition(bool scan){
            if(scan){
                asphalt.Clear();
                for(int j=0;j<condition.Length;j+=2)condition[j]=0;
                for(int i=0;i<Count;i++)if(map[i].kind==Kind.Road)asphalt.Add(i);
            }
            bool dirty=scan||finishDirty;finishDirty=false;
            foreach(int id in asphalt){
                byte value=(byte)(Wear(map[id])*255/100);
                if(condition[id*2]!=value){condition[id*2]=value;dirty=true;}
            }
            if(!dirty)return;
            if(!roadCondition)roadCondition=new Texture2D(N,N,TextureFormat.RG16,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            roadCondition.LoadRawTextureData(condition);roadCondition.Apply(false);
            Shader.SetGlobalTexture("_RoadWearMap",roadCondition);
        }
        internal void Weather(float rain,float cloud,float wet,float autumn,float winter){
            rainfall=rain;overcast=cloud;
            Shader.SetGlobalVector("_CityWeather",new Vector4(rain,cloud,wet,quality?1:0));
            Shader.SetGlobalVector("_Foliage",new Vector4(autumn,winter,0,0));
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
