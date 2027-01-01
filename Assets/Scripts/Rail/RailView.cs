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
        readonly Mesh[] platforms=new Mesh[Modes];
        readonly Mesh[] structures=new Mesh[LineCount],maps=new Mesh[LineCount],cars=new Mesh[LineCount];
        readonly Matrix4x4[] poses=new Matrix4x4[MaxFleet*4];
        readonly Matrix4x4[] distantPoses=new Matrix4x4[MaxFleet*4];
        readonly Mesh[] distantCars=new Mesh[LineCount];
        readonly Plane[] coachPlanes=new Plane[6];
        readonly Geo art=new Geo();
        Mesh preview;
        Material street,overlay,muted,cutaway;
        MetroSurface surfaceView;
        SlidingDoors doorSet;
        bool previewReady;
        static Vector3 Side(Vector3 v)=>new Vector3(v.z,0,-v.x);
        static Color32 Opaque(int hex)=>C(hex,255);
        static Color32 Painted(int i)=>C(Hues[i]);

        void InitModels(Material district)
        {
            surfaceView=new MetroSurface(district,Modes,false);
            street=surfaceView.outside;
            doorSet=new SlidingDoors(false,MaxFleet*4);
            cutaway=new Material(Resources.Load<Shader>("MetroRail")){enableInstancing=true,renderQueue=3039};
            cutaway.SetFloat("_Opacity",1);
            cutaway.SetFloat("_DepthWrite",1);
            var ink=Resources.Load<Shader>("GuideInk");
            overlay=new Material(ink){renderQueue=3036};
            overlay.SetFloat("_Through",.77f);
            muted=new Material(ink){renderQueue=3034};
            muted.SetFloat("_Through",.33f);
            preview=new Mesh{name="Rail preview"};
            for(int i=0;i<LineCount;i++)
            {
                if(i<Modes)platforms[i]=new Mesh{name=Name(i)+" subway platforms"};
                structures[i]=new Mesh{name=Name(i)+" stations"};
                maps[i]=new Mesh{name=Name(i)+" alignment"};
                art.Clear();
                Coach(art,i);
                cars[i]=art.Bake();
                cars[i].name=Name(i)+" carriage";
                cars[i].UploadMeshData(true);
                art.Clear();
                Coach(art,i,true);
                distantCars[i]=art.Bake();
                distantCars[i].name=Name(i)+" distant carriage";
                distantCars[i].UploadMeshData(true);
            }
        }

        void RebuildModel(int i)
        {
            var line=Lines[i];
            var path=paths[i];
            art.Clear();
            if(!line.Broken && line.stops.Length>=2){
                if(i>=Modes)Viaduct(art,path,i);
                else MetroGuideway.Build(art,path.profile,path.nodes,path.metres,null,Color(i),true,tiles,surfaceView.opening);
            }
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
                if(i<Modes){
                    if(path.profile!=null&&line.Elevated(k)){
                        art.origin=path.At(TrainCenter(i,path.station[k]),out dir)+Vector3.up*MetroProfile.Deck;
                        art.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                        MetroStation.Build(art,surfaceView,path.profile,k,i,false,Color(i),tiles);
                    }else if(RealRegion.Active&&sim.Geometry.MappedEntrance(tile,out var curb,out var forward)){
                        art.origin=curb;
                        art.yaw=Atan2(forward.x,forward.z)*Rad2Deg;
                        MetroArt.Entrance(art,Color(i),true,default);
                    }else{
                        art.origin=art.WorldPoint(new Vector3(5.95f,0,junction?5.88f:0));
                        MetroArt.Entrance(art,Color(i),junction,default);
                    }
                }
                else if(!line.Broken && line.stops.Length>=2){
                    float m=TrainCenter(i,path.station[k]);
                    art.origin=path.At(m,out dir);
                    art.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                    Platform(art,i);
                }
            }
            art.Write(structures[i]);
            if(i<Modes)
            {
                surfaceView.Bake(i);
                art.Clear();
                if(path.profile!=null)
                    MetroGuideway.Build(art,path.profile,path.nodes,path.metres,null,Color(i),false,tiles);
                for(int k=0;path.profile!=null&&k<line.stops.Length;k++)
                {
                    float m=TrainCenter(i,path.station[k]);
                    art.origin=path.At(m,out Vector3 dir)+Vector3.up*path.profile.Platform(k);
                    art.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                    MetroStation.Build(art,null,path.profile,k,i,false,Color(i),tiles);
                }
                art.Write(platforms[i]);
            }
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

        static void DrawCoaches(Camera camera,Material material,Mesh mesh,Matrix4x4[] transforms,int count,bool elevated)
        {
            if(count==0)return;
            if(material.enableInstancing && SystemInfo.supportsInstancing)
                Graphics.RenderMeshInstanced(new RenderParams(material){camera=camera,shadowCastingMode=elevated?ShadowCastingMode.On:ShadowCastingMode.Off,
                    receiveShadows=true,lightProbeUsage=LightProbeUsage.Off},mesh,0,transforms,count);
            else for(int j=0;j<count;j++)
                Graphics.DrawMesh(mesh,transforms[j],material,0,camera,0,null,ShadowCastingMode.Off,false);
        }

        void Draw(Camera camera,int selected,int hover)
        {
            bool haveFrustum=false;
            Vector3 eye=camera.transform.position;
            for(int i=0;i<LineCount;i++)
            {
                RailLine line=Lines[i];
                if(line.stops.Length==0)continue;
                if(i<Modes)surfaceView.Draw(camera,i);
                if(structures[i].vertexCount>0)
                    Graphics.DrawMesh(structures[i],Matrix4x4.identity,street,0,camera);
                bool visible=selected>=0 && (selected<Modes)==(i<Modes);
                if(visible && MapDistance<650)Graphics.DrawMesh(maps[i],Matrix4x4.identity,selected==i?overlay:muted,
                    0,camera,0,null,ShadowCastingMode.Off,false);
                if(!line.Active || (i<Modes && !visible && line.elevated==0))continue;
                bool outside=i>=Modes || !visible;
                if(i<Modes)surfaceView.display.Draw(camera,paths[i].profile,services[i],minuteNow[i],street,visible?cutaway:null);
                if(visible && i<Modes && MapDistance<650 && platforms[i].vertexCount>0)
                    Graphics.DrawMesh(platforms[i],Matrix4x4.identity,cutaway,0,camera,0,null,ShadowCastingMode.Off,false);
                if(!haveFrustum){
                    GeometryUtility.CalculateFrustumPlanes(camera,coachPlanes);
                    haveFrustum=true;
                }
                int count=0,distantCount=0;
                for(int train=0;train<line.Fleet;train++)
                {
                    float m,doors=0;
                    int sign;
                    if(clocked[i] && services[i]!=null)
                        m=ShuttleClock.Position(services[i],minuteNow[i],train,paths[i].station,out sign,out _,out doors);
                    else TrainStatus(i,train,out m,out sign,out _);
                    int carsPerTrain=i<Modes?3:4;
                    for(int j=0;j<carsPerTrain;j++)
                    {
                        Vector3 p=CoachCenter(i,m,sign,j,out Vector3 direction);
                        if(direction.sqrMagnitude<.5f || outside&&p.y<MetroProfile.Portal)continue;
                        // Unity culls an instanced draw as a single box. Avoid
                        // sending an entire route when a single car is visible.
                        // Allow extra space for viaduct shadows near the edge.
                        if(!GeometryUtility.TestPlanesAABB(coachPlanes,new Bounds(p,Vector3.one*(i<Modes?14:72))))continue;
                        var pose=Matrix4x4.TRS(p,Quaternion.LookRotation(direction),Vector3.one);
                        if((p-eye).sqrMagnitude>=420*420)distantPoses[distantCount++]=pose;
                        else{
                            if(i<Modes&&j!=1)surfaceView.Lamps(camera,outside?street:cutaway,p,direction,(j-1)*sign>0);
                            doorSet.Add(p,direction,doors);
                            poses[count++]=pose;
                        }
                    }
                }
                var material=outside?street:cutaway;
                DrawCoaches(camera,material,cars[i],poses,count,outside);
                DrawCoaches(camera,material,distantCars[i],distantPoses,distantCount,outside);
                if(i<Modes&&outside)DrawCoaches(camera,surfaceView.glazing,surfaceView.windows,poses,count,false);
                doorSet.Flush(camera,material);
            }
            surfaceView.signals.Flush(camera);
            if(selected>=0 && MapDistance>=650)Overview(camera,selected,hover);
            if(selected>=0 && MapDistance<650 && (uint)hover<Grid.Count)
            {
                Proposal(selected,hover);
                Graphics.DrawMesh(preview,Matrix4x4.identity,overlay,0,camera,0,null,ShadowCastingMode.Off,false);
            }
        }

        public void Dispose()
        {
            foreach(var mesh in platforms)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in structures)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in maps)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in cars)if(mesh)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in distantCars)if(mesh)UnityEngine.Object.Destroy(mesh);
            if(preview)UnityEngine.Object.Destroy(preview);
            if(diagram)UnityEngine.Object.Destroy(diagram);
            if(diagramInk)UnityEngine.Object.Destroy(diagramInk);
            doorSet?.Dispose();
            surfaceView?.Dispose();
            if(cutaway)UnityEngine.Object.Destroy(cutaway);
            if(overlay)UnityEngine.Object.Destroy(overlay);
            if(muted)UnityEngine.Object.Destroy(muted);
        }
    }
}
