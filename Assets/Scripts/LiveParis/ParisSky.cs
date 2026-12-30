using System;
using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    // Shared meshes are created on first sighting. Aircraft are drawn only
    // within the camera's local airspace, never in the economic simulation.
    internal sealed class ParisSky : IDisposable
    {
        internal const int Layer=29;
        readonly Mesh[] fleet=new Mesh[4];
        readonly Mesh blades=Airframe.Propeller(),gear=Airframe.Gear();
        readonly MaterialPropertyBlock finish=new();
        static readonly int[] Livery={0x103762,0x6f213e,0x10484e,0x152855};
        static readonly int[] Stripe={0x1fc6bd,0xff905b,0x77d6a1,0x5795fb};
        readonly Mesh ground;
        readonly Material strip=new(Resources.Load<Shader>("LiveRunway"));
        readonly Material atlas=new(Resources.Load<Shader>("LiveTerrain"));
        readonly Material paint=new(Resources.Load<Shader>("LiveAircraft"));
        readonly ParisRegion region;
        readonly Texture2D[] terrain=new Texture2D[3];
        internal Texture2D Terrain(int level){
            if(region!=null)return region.Terrain(level);
            if(!terrain[level]){
                var t=new Texture2D(2,2,TextureFormat.RGB24,true){wrapMode=TextureWrapMode.Clamp};
                t.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(RealRegion.SurveyFolder,$"Atlas{Bay.World}_{7+level*2}.png")),true);
                terrain[level]=t;
            }
            return terrain[level];
        }
        bool loaded;
        internal ParisSky(ParisRegion region){
            this.region=region;
            ground=new Mesh{name="Paris • aerial survey"};
            ground.vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};
            ground.triangles=new[]{0,1,2,0,2,3};
        }
        internal void Aerial(Camera cam){
            
            if(!loaded){
                atlas.SetTexture("_Wide",Terrain(0));
                atlas.SetTexture("_Metro",Terrain(1));
                atlas.SetTexture("_Core",Terrain(2));
                loaded=true;
            }
            Graphics.DrawMesh(ground,Matrix4x4.TRS(ParisGeo.Centre-Vector3.up*.4f,Quaternion.identity,
                new Vector3(460000,1,460000)),atlas,Layer,cam);
        }
        internal void Draw(Camera cam,ParisFeeds data){
            if(loaded&&data.runwaySurvey?.Strips!=null)
                foreach(var r in data.runwaySurvey.Strips){
                    var mid=(r.p+r.q)*.5f;
                    if((mid-cam.transform.position).sqrMagnitude>18000*18000)continue;
                    var dir=r.q-r.p;
                    mid.y=Max(.12f,(r.a+r.b)*.5f-(Bay.World==5?40:0));
                    Graphics.DrawMesh(ground,Matrix4x4.TRS(mid,Quaternion.LookRotation(dir),
                        new Vector3(dir.magnitude>1900?23:15,1,dir.magnitude*.5f)),strip,Layer,cam);
                }
            foreach(var a in data.planes){
                Vector3 p=data.Locate(a,out float yaw);
                if((cam.transform.position-p).sqrMagnitude>15000*15000)continue;
                float blend=SmoothStep(0,1,(float)(data.ViewNow-a.received)/5);
                float vertical=Lerp(a.previous?.velocity.y??a.velocity.y,a.velocity.y,blend);
                float pitch=Clamp(-Atan2(vertical,a.knots*.514444f)*Rad2Deg,-16,12);
                float bank=Lerp(a.previous?.roll??a.roll,a.roll,blend);
                if(a.roll==0&&a.previous!=null&&a.previous.roll==0)
                    bank=Clamp(-DeltaAngle(a.previous.bearing,a.bearing)*.65f,-25,25)*4*blend*(1-blend);
                var family=Airframe.Kind(a.type);
                int index=(int)family;
                if(!fleet[index])fleet[index]=Airframe.Build(family);
                // Original colour schemes keyed to a callsign prefix. These
                // are illustrative, not an identification of the airline.
                int style=0;
                for(int j=0;j<Min(3,a.call.Length);j++)style=(style*31+a.call[j])&3;
                finish.SetColor("_Hull",C(Livery[style],255));
                finish.SetColor("_Stripe",C(Stripe[style],255));
                finish.SetFloat("_Cabin",a.type=="A388"?2:Airframe.Size(a.type)>1.28f?1:0);
                var matrix=Matrix4x4.TRS(p,Quaternion.Euler(pitch-1.8f,yaw,bank),Vector3.one*Airframe.Size(a.type));
                Graphics.DrawMesh(fleet[index],matrix,paint,Layer,cam,0,finish);
                // Indicative gear state only. ADS-B does not report deployment.
                if(family!=Airframe.Family.Light&&a.knots<215&&p.y<(a.climb>150?140:480))
                    Graphics.DrawMesh(gear,matrix,paint,Layer,cam);
                void Rotor(Vector3 hub,float scale){
                    var spin=Quaternion.AngleAxis((float)(data.ViewNow%1)*6840,Vector3.forward);
                    Graphics.DrawMesh(blades,matrix*Matrix4x4.TRS(hub,spin,Vector3.one*scale),paint,Layer,cam);
                }
                if(family==Airframe.Family.Regional){
                    Rotor(new Vector3(-6,1.13f,6),1);
                    Rotor(new Vector3(6,1.13f,6),1);
                }else if(family==Airframe.Family.Light)Rotor(new Vector3(0,-.08f,2.4f),.41f);
            }
        }
        public void Dispose(){
            foreach(var t in terrain)if(t)Object.Destroy(t);
            Object.Destroy(strip);Object.Destroy(ground);Object.Destroy(atlas);Object.Destroy(paint);
            foreach(var mesh in fleet)if(mesh)Object.Destroy(mesh);
            Object.Destroy(blades);Object.Destroy(gear);
        }
    }
}
