using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class RailNetwork
    {
        public const float DeckHeight=9.6f;
        readonly Mesh[] structures=new Mesh[LineCount],maps=new Mesh[LineCount],cars=new Mesh[LineCount];
        readonly Matrix4x4[] poses=new Matrix4x4[MaxFleet*4];
        readonly Geo art=new Geo();
        Mesh preview;
        Material street,overlay,muted;
        bool previewReady;
        static Vector3 Side(Vector3 v)=>new Vector3(v.z,0,-v.x);
        static Color32 Opaque(int hex)=>C(hex,255);
        static Color32 Painted(int i)=>C(Hues[i]);

        void InitModels(Material district)
        {
            street=district;
            var ink=Resources.Load<Shader>("GuideInk");
            overlay=new Material(ink){renderQueue=3036};
            overlay.SetFloat("_Through",.77f);
            muted=new Material(ink){renderQueue=3034};
            muted.SetFloat("_Through",.33f);
            preview=new Mesh{name="Rail preview"};
            for(int i=0;i<LineCount;i++)
            {
                structures[i]=new Mesh{name=Name(i)+" stations"};
                maps[i]=new Mesh{name=Name(i)+" alignment"};
                art.Clear();
                Coach(art,i);
                cars[i]=art.Bake();
                cars[i].name=Name(i)+" carriage";
                cars[i].UploadMeshData(true);
            }
        }

        void RebuildModel(int i)
        {
            var line=Lines[i];
            var path=paths[i];
            art.Clear();
            if(!line.Broken && line.stops.Length>=2 && i>=Modes)Viaduct(art,path,i);
            for(int k=0;k<line.stops.Length;k++)
            {
                int tile=line.stops[k];
                if(!Suitable(tile))continue;
                Vector3 p=Station(i,k);
                int mask=Streets.Links(tiles,tile%Grid.N,tile/Grid.N);
                bool junction=Streets.Intersection(mask);
                Vector3 dir=(mask&5)==5?Vector3.forward:Vector3.right;
                if(!line.Broken && line.stops.Length>=2 && (i>=Modes || Curves.Curved(tiles[tile])))
                {
                    float m=path.station[k];
                    float sight=RealRegion.Active?10:3;
                    dir=(path.At(Min(path.Length,m+sight),out _)-path.At(Max(0,m-sight),out _)).normalized;
                }
                art.origin=p;
                art.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                if(i<Modes)
                    Entrance(art,i,junction);
                else if(!line.Broken && line.stops.Length>=2)
                    Platform(art,i,k==0?1:k==line.stops.Length-1?-1:0);
            }
            art.Write(structures[i]);
            art.Clear();
            if(!line.Broken && line.stops.Length>=2)Stroke(art,path,i,0,false);
            for(int k=0;k<line.stops.Length;k++)
            {
                Vector3 p=Station(i,k);
                p.y=i<Modes?.51f:DeckHeight+.4f;
                Disk(art,p,5.95f,Opaque(0x092334));
                Disk(art,p,4.91f,Opaque(0xeaffff));
                Disk(art,p,3.83f,line.Broken?Opaque(0xf44e4e):Color(i));
                Disk(art,p,1.8f,Opaque(0x14293e));
            }
            art.Write(maps[i]);
        }

        static void Disk(Geo g,Vector3 p,float radius,Color32 ink)
        {
            Vector3 a=p+Vector3.forward*radius;
            for(int i=1;i<=20;i++)
            {
                float t=i*PI*.1f;
                Vector3 b=p+new Vector3(Sin(t)*radius,0,Cos(t)*radius);
                g.Tri(p,a,b,ink);a=b;
            }
        }

        static void Strip(Geo g,Vector3 a,Vector3 b,Vector3 r,Vector3 s,float left,float right,Color32 ink)
        {
            g.Quad(a+r*left,b+s*left,b+s*right,a+r*right,ink);
        }

        static void Stroke(Geo g,RailPath path,int index,int start,bool ghost)
        {
            bool metro=index<Modes;
            Color32 ink=Color(index,ghost?(byte)186:(byte)235);
            Vector3 lift=Vector3.up*(metro?.43f:DeckHeight+.3f);
            Vector3 last=Vector3.zero;
            for(int j=Max(1,start+1);j<path.nodes.Count;j++)
            {
                Vector3 a=path.nodes[j-1]+lift,b=path.nodes[j]+lift;
                Vector3 right=Side((b-a).normalized);
                Vector3 end=j+1==path.nodes.Count?right:Side((path.nodes[j+1]-path.nodes[j-1]).normalized);
                if(j==start+1)last=right;
                float width=metro?3.68f:2;
                Strip(g,a,b,last,end,-width,width,C(0x0b2438,ghost?(byte)130:(byte)210));
                if(!ghost && metro)
                {
                    Strip(g,a,b,last,end,-2.98f,-.33f,ink);
                    Strip(g,a,b,last,end,.33f,2.98f,ink);
                    var mid=(a+b)*.5f;
                    var d=(b-a).normalized*.23f;
                    Strip(g,mid-d,mid+d,right,right,-2.92f,2.92f,C(0xffffff,100));
                }
                else Strip(g,a,b,last,end,-width*.72f,width*.72f,ink);
                last=end;
            }
        }

        void Proposal(int line,int stop)
        {
            string error=Check(line,stop,out _);
            if(previewReady)return;
            art.Clear();
            bool remove=IsStation(line,stop);
            if(error==null && !remove && trial.nodes.Count>1)
                Stroke(art,trial,line,trial.nodeAtStop[Lines[line].stops.Length-1],true);
            Vector3 p=Point(stop);
            p.y=line<Modes?.74f:DeckHeight+.65f;
            Disk(art,p,7.4f,Opaque(0x11283b));
            Disk(art,p,6.2f,error!=null||remove?Opaque(0xff6957):Opaque(0x73f3d5));
            Disk(art,p,4.1f,Opaque(0xffffff));
            art.Write(preview);
            previewReady=true;
        }

        void Draw(Camera camera,int selected,int hover)
        {
            for(int i=0;i<LineCount;i++)
            {
                RailLine line=Lines[i];
                if(line.stops.Length==0)continue;
                if(structures[i].vertexCount>0)
                    Graphics.DrawMesh(structures[i],Matrix4x4.identity,street,0,camera);
                bool visible=selected>=0 && (selected<Modes)==(i<Modes);
                if(visible && MapDistance<650)Graphics.DrawMesh(maps[i],Matrix4x4.identity,selected==i?overlay:muted,
                    0,camera,0,null,ShadowCastingMode.Off,false);
                if(!line.Active || (i<Modes && !visible))continue;
                int count=0;
                for(int train=0;train<line.Fleet;train++)
                {
                    TrainStatus(i,train,out float m,out int sign,out _);
                    int carsPerTrain=i<Modes?3:4;
                    RailPath path=paths[i];
                    float half=5.12f*carsPerTrain;
                    float centre=Clamp(m,half,path.Length-half);
                    for(int j=0;j<carsPerTrain;j++)
                    {
                        float d=centre+sign*((carsPerTrain-1)*.5f-j)*10.24f;
                        Vector3 front=path.At(d+sign*3.27f,out _),rear=path.At(d-sign*3.27f,out _);
                        Vector3 direction=(front-rear).normalized;
                        if(direction.sqrMagnitude<.5f)continue;
                        Vector3 p=(front+rear)*.5f+Side(direction)*1.72f;
                        p.y=i<Modes?.69f:DeckHeight+.21f;
                        poses[count++]=Matrix4x4.TRS(p,Quaternion.LookRotation(direction),Vector3.one);
                    }
                }
                if(count==0)continue;
                if(i>=Modes && street.enableInstancing && SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(new RenderParams(street){camera=camera,shadowCastingMode=ShadowCastingMode.On,
                        receiveShadows=true,lightProbeUsage=LightProbeUsage.Off},cars[i],0,poses,count);
                else for(int j=0;j<count;j++)
                    Graphics.DrawMesh(cars[i],poses[j],i<Modes?overlay:street,0,camera,0,null,ShadowCastingMode.Off,false);
            }
            if(selected>=0 && MapDistance>=650)Overview(camera,selected,hover);
            if(selected>=0 && MapDistance<650 && (uint)hover<Grid.Count)
            {
                Proposal(selected,hover);
                Graphics.DrawMesh(preview,Matrix4x4.identity,overlay,0,camera,0,null,ShadowCastingMode.Off,false);
            }
        }

        public void Dispose()
        {
            foreach(var mesh in structures)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in maps)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in cars)if(mesh)UnityEngine.Object.Destroy(mesh);
            if(preview)UnityEngine.Object.Destroy(preview);
            if(diagram)UnityEngine.Object.Destroy(diagram);
            if(diagramInk)UnityEngine.Object.Destroy(diagramInk);
            if(overlay)UnityEngine.Object.Destroy(overlay);
            if(muted)UnityEngine.Object.Destroy(muted);
        }
    }
}
