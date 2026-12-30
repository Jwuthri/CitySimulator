using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        internal struct Visit
        {
            internal int service,ordinal,until,after;
            internal Call call;
            internal int Board=>call.board;
            internal int Exit=>call.exit;
            internal bool Present=>until<35&&after<35;
            internal float Offset{
                get{
                    float t=Max(0,Max(until,after));
                    return Sign(after-until)*(t<12?.41f*t*t:9.84f*(t-6));
                }
            }
        }

        // Resolve a shared platform to the closest arrival or departure. At a
        // terminus the timetable only records one end of the platform dwell.
        internal Visit AtPlatform(int id,int line,int now){
            int best=int.MaxValue;
            Visit result=default;
            foreach(var l in hubs[id].visits){
                var t=trains[l.train];
                if(t.line!=line)continue;
                var a=t.calls[l.from];
                a.arr=ServiceTime(a.arr);a.dep=ServiceTime(a.dep);
                int until=a.arr-now-(l.from==0?180:0);
                int after=now-a.dep-(l.from==l.to?90:0);
                if(after>35){until+=86400;after-=86400;}
                int distance=Max(until,after);
                if(distance>=best)continue;
                best=distance;
                result=new Visit{service=l.train,ordinal=l.from,until=until,after=after,call=a};
            }
            return result;
        }

        internal PlatformScene scene;
        // The regional station view represents a district, with one platform
        // sampled from the actual schedule. It never instantiates another city.
        internal sealed class PlatformScene
        {
            const int Layer=30;
            readonly GameObject root=new GameObject("Greater Paris platform");
            readonly Camera camera;
            readonly Material paint=new Material(Resources.Load<Shader>("ModelCard"));
            readonly RenderTexture target=new RenderTexture(1400,980,24);
            readonly MeshRenderer site,train;
            readonly MeshRenderer[] people=new MeshRenderer[48];
            readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
            int location=-1,levels=-1,route=-1;
            Mesh ground,stock;

            MeshRenderer Item(string name){
                var go=new GameObject(name){layer=Layer};
                go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>();
                var mesh=go.AddComponent<MeshRenderer>();
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                mesh.receiveShadows=false;
                mesh.sharedMaterial=paint;
                return mesh;
            }
            internal PlatformScene(){
                root.hideFlags=HideFlags.HideAndDontSave;
                root.transform.position=new Vector3(-2100,-410,-1500);
                site=Item("District");
                train=Item("Train");
                for(int i=0;i<people.Length;i++)people[i]=Item("Commuter");
                var lens=new GameObject("Platform lens");
                lens.transform.SetParent(root.transform,false);
                camera=lens.AddComponent<Camera>();
                camera.enabled=false;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=C(0x9bb5c7);
                camera.nearClipPlane=.3f;camera.farClipPlane=260;
                camera.fieldOfView=42;
                camera.cullingMask=1<<Layer;
                camera.allowHDR=false;camera.useOcclusionCulling=false;
                camera.targetTexture=target;
                root.SetActive(false);
            }
            void Construct(int id,int line,int built,Color32 tint){
                location=id;route=line;levels=built;
                if(ground)Object.Destroy(ground);
                if(stock)Object.Destroy(stock);
                var g=new Geo();
                var steel=C(0x435661);var concrete=C(0xb8b7ae);
                g.Box(0,-.33f,9,220,.46f,150,C(0x73906b));
                g.Box(0,.02f,0,210,.25f,10,C(0x524e51));
                for(int j=-1;j<=1;j+=2){
                    float z=j==1?0:4.35f;
                    for(int i=-90;i<90;i++)g.Box(i*.92f,.166f,z,.23f,.125f,2.56f,C(0x898780));
                    for(int k=-1;k<=1;k+=2)g.Box(0,.256f,z+k*.73f,208,.146f,.11f,C(0xabaeb4));
                    float side=j==1?-1.7f:6.05f;
                    g.Box(0,.47f,side-j*3.84f,139,1.17f,7.68f,concrete);
                    g.Box(0,1.065f,side-j*.26f,139,.03f,.39f,C(0xf4c35c));
                    for(int m=-23;m<=23;m++){
                        g.Box(m*2.92f,1.063f,side-j*3.85f,.023f,.02f,7.66f,C(0x797b78));
                        g.Box(m*2.92f,1.07f,side-j*.95f,2.2f,.024f,.085f,C(0xf9faf5));
                    }
                    for(int k=-6;k<=6;k++){
                        float x=k*10;
                        float back=side-5.2f*j;
                        if(j==1&&Abs(x)<15)continue;
                        g.Box(x,3.08f,back,.2f,4.1f,.24f,steel);
                        g.Box(x,4.96f,back+j*1.65f,.23f,.18f,6.82f,steel);
                        g.Box(x,5.16f,back+j*1.65f,10.06f,.19f,6.96f,C(0x526574));
                        g.Box(x,5.12f,back+j*5.15f,10,.18f,.08f,tint);
                        g.Box(x,3.45f,back+j*.3f,3.5f,.84f,.12f,C(0x1a3448));
                        g.Box(x,3.2f,back+j*.3f,3.5f,.13f,.15f,tint);
                        g.Box(x,1.49f,back+j*.85f,3.1f,.11f,.53f,C(0x966442));
                        for(int s=-1;s<=1;s+=2)g.Box(x+s,1.26f,back+j*.85f,.1f,.45f,.41f,steel);
                    }
                }
                g.Box(0,.01f,18,189,.24f,9,C(0x565e65));
                g.Box(0,.69f,-9.52f,138,.33f,.49f,steel);
                for(int i=-37;i<=37;i++){
                    g.Box(i*1.83f,1.52f,-9.52f,.069f,1.12f,.069f,steel);
                    g.Box(i*1.83f,2.05f,-9.52f,1.86f,.065f,.068f,steel);
                    g.Box(i*1.83f,1.56f,-9.52f,1.86f,.065f,.068f,steel);
                    g.Box(i*1.83f,.95f,-9.52f,1.86f,.24f,.69f,steel);
                    if(i%4==0)g.Tree(new Vector3(i*1.83f,0,-13.8f),4+Abs(i%3),id*100+40+i);
                    g.Blob(new Vector3(i*1.83f,.14f,-10.9f),new Vector3(1.41f,1.12f,1.06f),C(0x448252),(uint)(id*100+50+i));
                }
                for(int i=-15;i<=15;i++){
                    g.Box(i*6,.14f,18,3,.02f,.15f,C(0xf5efe4));
                    g.Tree(new Vector3(i*7,.1f,22),5+(i+20)%4,id*32+20+i);
                }
                for(int row=0;row<2;row++)for(int k=-5;k<=5;k++){
                    int seed=200+id*32+row*11+k;
                    bool job=(k+row+id)%3==0;
                    int lift=job?built/10:built%10;
                    g.origin=new Vector3(k*16,0,31+row*17);
                    g.Box(0,-.12f,0,16,.28f,16,concrete);
                    Architecture.Draw(g,new Tile{kind=job?Kind.Offices:Kind.Homes,
                        level=Min(5,1+seed%3+lift),people=12,income=2,connected=true,power=true,water=true},seed);
                    g.origin=default;g.yaw=0;g.scale=Vector3.one;
                }
                ground=g.Bake();site.GetComponent<MeshFilter>().sharedMesh=ground;
                g.Clear();
                for(int k=-3;k<=3;k++){
                    float pitch=line<17?11.48f:16.072f;
                    g.origin=new Vector3(k*pitch,.34f,0);
                    g.scale=line<17?Vector3.one:new Vector3(1,1.05f,1.4f);
                    g.yaw=k==-3?-90:90;
                    MetroArt.Car(g,tint,Abs(k)==3);
                }
                stock=g.Bake();train.GetComponent<MeshFilter>().sharedMesh=stock;
            }
            internal Texture Draw(int id,int line,int built,Color32 tint,Visit v,StreetModels models,int now,bool close){
                if(location!=id||route!=line||levels!=built)Construct(id,line,built,tint);
                Vector3 eye=close?new Vector3(9,4.65f,-8.4f):new Vector3(21,15,-27);
                camera.transform.position=site.transform.position+eye;
                camera.transform.LookAt(site.transform.position+new Vector3(0,2,-1.6f));
                train.transform.SetPositionAndRotation(site.transform.position+Vector3.right*v.Offset,Quaternion.identity);
                train.enabled=v.Present;
                int before=v.call.dep-now,since=now-v.call.arr;
                int waiting=before>=0&&before<360?Min(30,v.Board):0;
                int off=since>=0&&since<28?Min(18,v.Exit):0;
                for(int i=0;i<people.Length;i++){
                    var person=people[i];
                    if(!(person.enabled=i<waiting+off))continue;
                    bool leaving=i>=waiting;
                    int k=leaving?i-waiting:i;
                    float x=((k%4)-1.5f)*(line<17?5.74f:8.036f);
                    float f=leaving?Clamp01((since-k%4)/21f):Clamp01((before-k%4)/14f);
                    if(f<=0){person.enabled=false;continue;}
                    float z=Lerp(-1.1f,-3.3f-(k*13%18)*.24f,f);
                    x+=f*(((k*7)%11)-5)*.42f;
                    var m=models.Citizen((i+id)%8,id*131+i);
                    person.GetComponent<MeshFilter>().sharedMesh=m.near;
                    person.sharedMaterial=m.material;
                    person.transform.SetPositionAndRotation(site.transform.position+new Vector3(x,1.08f,z),
                        Quaternion.Euler(0,leaving?180:0,0));
                    props.SetFloat("_Studio",1);
                    props.SetVector("_Stride",StreetModels.Resident(f>=1?-1:(now*5+i)%24,id*131+i));
                    person.SetPropertyBlock(props);
                }
                var prior=RenderTexture.active;
                try{root.SetActive(true);camera.Render();}
                finally{root.SetActive(false);RenderTexture.active=prior;}
                return target;
            }
            internal void Dispose(){
                Object.Destroy(root);Object.Destroy(ground);Object.Destroy(stock);Object.Destroy(paint);
                target.Release();Object.Destroy(target);
            }
        }
    }
}
