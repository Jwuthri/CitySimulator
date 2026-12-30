using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool fireVisible;
        Mesh fireVolume,sparks;
        Material fireMaterial,emberMaterial;
        Texture3D fireNoise;
        MaterialPropertyBlock fireParameters;
        float fireTime;
        readonly Vector4[] fireScreens=new Vector4[6];
        int plumeCount;

        void ReleaseFireArt(){
            if(rescueMesh)Destroy(rescueMesh);
            ReleaseCrew();
            if(fireVolume)Destroy(fireVolume);
            if(sparks)Destroy(sparks);
            if(fireMaterial)Destroy(fireMaterial);
            if(emberMaterial)Destroy(emberMaterial);
            if(fireNoise)Destroy(fireNoise);
            fireVisible=false;
        }

        void PrepareFireArt(){
            // A repeating lattice of independent random values. Hardware
            // interpolation supplies continuous noise in every camera direction.
            const int n=64;
            var values=new Color32[n*n*n];
            for(uint i=0;i<values.Length;i++){
                uint h=Geo.Hash(i+397u);
                values[i]=new Color32((byte)h,(byte)(h>>8),(byte)(h>>16),(byte)(h>>24));
            }
            fireNoise=new Texture3D(n,n,n,TextureFormat.RGBA32,false){
                name="Convection noise",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat
            };
            fireNoise.SetPixels32(values);fireNoise.Apply(false,true);
            fireMaterial=new Material(Resources.Load<Shader>("FireVolume"));
            fireMaterial.SetTexture("_Noise",fireNoise);
            fireParameters=new MaterialPropertyBlock();
            fireVolume=new Mesh{name="Building plume"};
            var g=new Geo();
            g.Box(3,9,1,22,26,18,Color.white);g.Write(fireVolume);
            // Each quad carries a stable seed. The shader moves its centre and
            // stretches it along the projected velocity of the cinder.
            sparks=ParticleQuads("Rising cinders",72,fireVolume.bounds);
            emberMaterial=new Material(Resources.Load<Shader>("FireEmbers"));
        }

        static Mesh ParticleQuads(string name,int count,Bounds bounds){
            var points=new Vector3[count*4];var faces=new int[count*6];
            for(int k=0;k<count;k++){
                for(int j=0;j<4;j++)points[k*4+j]=new Vector3((j&1)*2-1,(j>>1)*2-1,k+.5f);
                int v=k*4,f=k*6;
                faces[f]=v;faces[f+1]=v+2;faces[f+2]=v+1;
                faces[f+3]=v+1;faces[f+4]=v+2;faces[f+5]=v+3;
            }
            return new Mesh{name=name,vertices=points,triangles=faces,bounds=bounds};
        }

        Vector3 FirePoint(int id,out Vector3 normal){
            ref var t=ref tiles[id];
            Vector3 center=Footprint.At(id,t).Center;
            int street=sim.Frontage(id);
            normal=street>=0?Curves.Center(tiles,street)-center:Vector3.back;
            normal.y=0;normal.Normalize();
            float depth=t.parcel.Active?t.parcel.Depth:Size;
            var at=center+normal*Min(3.8f,depth*.18f);
            at.y=Max(.6f,view.heights[id]-.72f);
            return at;
        }

        void DrawFireArt(){
            var call=wallet.civic;
            float minute=localTime*60;
            DrawRescues(call.rescue,minute);
            if(!call.Burning(wallet.Day,minute)||call.fronts==null)return;
            // Visual turbulence runs on a short physical timescale even on fast
            // days. The simulation clock determines ignition and suppression.
            if(Pace>0)fireTime+=Min(Time.unscaledDeltaTime,.08f)*Min(1.6f,1+.12f*(Pace-1));
            DrawHoseCrew(call,minute);
            foreach(var front in call.fronts){
                int id=front.lot;
                if(front.start>minute||(uint)id>=Count)continue;
                ref var t=ref tiles[id];
                if(t.condition.fireCall!=wallet.Day||!Zoned(t.kind))continue;
                var at=FirePoint(id,out var normal);
                float range=(at-cam.transform.position).magnitude;
                if(range>480)continue;
                if(!fireVolume)PrepareFireArt();
                fireVisible=true;
                float growth=SmoothStep(.26f,1,(minute-front.start)/4);
                float burn=growth*(call.order.OnScene?1-SmoothStep(0,1,call.Suppression(minute)):
                    SmoothStep(0,1,(call.FireEnd-minute)/12));
                float smoke=SmoothStep(0,1,(call.FireEnd-minute)/5)*SmoothStep(.36f,1,(minute-front.start)/3);
                float scale=Clamp(.73f+.0052f*front.loss+.065f*(Sqrt(t.Area)-1),.7f,1.45f);
                var screen=cam.WorldToViewportPoint(at+Vector3.up*(2.4f*scale));
                if(screen.z>0&&plumeCount<fireScreens.Length){
                    float size=screen.z*Tan(cam.fieldOfView*Deg2Rad*.5f)/(3.9f*scale);
                    fireScreens[plumeCount++]=new Vector4(screen.x,screen.y,size*cam.aspect,size);
                }
                var matrix=Matrix4x4.TRS(at,Quaternion.identity,Vector3.one*scale);
                float seed=(Geo.Hash((uint)id)&4095)*.0137f;
                Vector4 water=default;
                for(int j=0;j<sprayLines;j++){
                    if(impacts[j].lot!=id)continue;
                    var hit=(impacts[j].point-at)/scale;
                    if(water.w>0)hit=(hit+(Vector3)water)*.5f;
                    water=new Vector4(hit.x,hit.y,hit.z,water.w+impacts[j].flow);
                }
                fireParameters.SetVector("_Water",water);
                fireParameters.SetVector("_Fire",new Vector4(fireTime,seed,burn,smoke));
                fireParameters.SetVector("_Axis",new Vector4(normal.z,-normal.x,quick?1:0,range));
                Graphics.DrawMesh(fireVolume,matrix,fireMaterial,0,cam,0,fireParameters,ShadowCastingMode.Off,false);
                if(burn>.1f&&range<135)
                    Graphics.DrawMesh(sparks,matrix,emberMaterial,0,cam,0,fireParameters,ShadowCastingMode.Off,false);
            }
        }
    }
}
