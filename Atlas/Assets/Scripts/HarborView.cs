using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static Haven.Geo;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    // All permanent street furniture, buildings and landscapes are combined by district.
    public sealed partial class HarborView : IDisposable
    {
        const int Block=8, Across=N/Block, Chunks=Across*Across;
        readonly GameObject root=new GameObject("Bay");
        public readonly Material material=new Material(Resources.Load<Shader>("District")) { enableInstancing=true };
        readonly Material water=new Material(Resources.Load<Shader>("Tidal"));
        readonly Mesh[] blocks=new Mesh[Chunks], alternate=new Mesh[Chunks];
        readonly MeshFilter[] filters=new MeshFilter[Chunks];
        readonly int[] signatures=new int[Count];
        const int FieldSize=(N+64)*2+1;
        readonly RegionView region;
        readonly bool[] dirty=new bool[Chunks], coarse=new bool[Chunks];
        readonly int[] cached=new int[Count];
        readonly List<Mesh> statics=new List<Mesh>();
        readonly Geo scratch=new Geo();
        readonly Tile[] map;
        public readonly float[] heights=new float[Count];
        Texture2D coast;
        public readonly Texture2D overlay=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        readonly Texture2D streets=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        readonly Color32[] lanterns=new Color32[Count];
        readonly Camera mirror;
        readonly RenderTexture reflections;
        readonly Light sun;
        readonly Camera cam;
        readonly List<Matrix4x4> turbines=new List<Matrix4x4>();
        Mesh blades;
        float phase, fairPhase;
        public readonly Fair fair=new Fair();
        public bool quality=true;
        public HarborView(Tile[] tiles, Camera camera)
        {
            map=tiles; cam=camera;
            sun=Node("Sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.shadowStrength=.91f;
            sun.shadowBias=.16f;
            sun.shadowNormalBias=.32f;
            sun.shadows=LightShadows.Soft;
            sun.shadowCustomResolution=4096;
            sun.renderMode=LightRenderMode.ForcePixel;
            RenderSettings.sun=sun;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowProjection=ShadowProjection.CloseFit;
            QualitySettings.shadowCascades=4;
            QualitySettings.shadowCascade4Split=new Vector3(.18f,.36f,.65f);
            QualitySettings.shadowResolution=ShadowResolution.VeryHigh;
            QualitySettings.pixelLightCount=1;
            cam.depthTextureMode=DepthTextureMode.Depth;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.allowHDR=false;
            mirror=Node("Reflection").AddComponent<Camera>();mirror.enabled=false;
            reflections=new RenderTexture(800,450,16,RenderTextureFormat.ARGB32);
            water.SetTexture("_Mirror",reflections);
            Shader.SetGlobalFloat("_Lots",N);Shader.SetGlobalTexture("_Overlay",overlay);
            Terrain();
            scratch.Clear();
            Architecture.Rotor(scratch);
            blades=scratch.Bake();statics.Add(blades);
            if(RealRegion.Active)region=new RegionView(root.transform,map,material,heights);
            Changed(true);
        }
        GameObject Node(string name){
            var go=new GameObject(name);
            go.transform.SetParent(root.transform,false);
            return go;
        }
        GameObject Materialize(Mesh m, Material mat, string name){
            var go=Node(name);
            go.AddComponent<MeshFilter>().sharedMesh=m;
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return go;
        }
        void Terrain()
        {
            int resolution=RealRegion.Active?RegionalBanks.Width:FieldSize;
            coast=new Texture2D(resolution,resolution,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
            if(RealRegion.Active)MappedTerrain(RealRegion.Current);
            else ScenarioTerrain();
            var geo=new Geo{origin=new Vector3(N*8,SeaLevel,N*8)};
            geo.Quad(new Vector3(-11500,0,-11500),new Vector3(-11500,0,11500),new Vector3(11500,0,11500),new Vector3(11500,0,-11500),C(0xffffff));
            Mesh sea=geo.Bake();statics.Add(sea);
            var go=Materialize(sea,water,"Estuary");go.layer=4;
            go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        }

        void ScenarioTerrain()
        {
            // The sea shader and the indexed ground mesh share one shoreline sample field.
            // Patches share positions on their borders, including across map quadrants.
            const int dim=FieldSize;
            var depths=new byte[dim*dim];
            var shore=new float[dim*dim];
            System.Threading.Tasks.Parallel.For(0,dim,j=>{
                for(int i=0;i<dim;i++){
                    int p=i+dim*j;
                    float s=Bay.Shore(i/2f-32,j/2f-32);
                    shore[p]=s;depths[p]=(byte)(255*Clamp01((2.31f-s)/11));
                }
            });
            coast.SetPixelData(depths,0);coast.Apply(false,true);water.SetTexture("_Coast",coast);
            const int steps=64,stride=steps+1;
            Vector3[] verts=new Vector3[stride*stride];
            Color32[] colors=new Color32[verts.Length];
            int[] tris=new int[steps*steps*6];
            for(int z=-32;z<N+32;z+=32)for(int x=-32;x<N+32;x+=32){
                int count=0;
                for(int j=0;j<=steps;j++)for(int i=0;i<=steps;i++){
                    int a=(x+32)*2+i,b=(z+32)*2+j;
                    float u=a/2f-32,v=b/2f-32;
                    float s=shore[a+b*dim],y=Bay.Height(u,v,s);
                    int h=i+stride*j;
                    verts[h]=new Vector3(u*16,y-.035f,v*16);
                    if(s>-.65f){
                        float noise=PerlinNoise(u*.13f,v*.13f)*.81f+.19f*PerlinNoise(u*1.4f,v*1.4f);
                        Color32 lawn=Color32.Lerp(C(Bay.Delta?0x539963:0x6eaa58),C(Bay.Delta?0xabcc7c:0xbac963),Clamp01(noise*1.5f-.25f));
                        Color32 rock=Color32.Lerp(C(0x6a827a),C(0xb6ae93),noise);
                        var c=Color32.Lerp(lawn,rock,Clamp01((y-35-35*noise)*.025f));
                        c=Color32.Lerp(c,C(0xf3f3e8),Clamp01((y-130+noise*20)*.024f));
                        colors[h]=Color32.Lerp(C(0xf3d69a),c,Clamp01((s-.56f)*1.8f));
                    } else colors[h]=C(0xe3c48a);
                    if(i==0||j==0)continue;
                    int p=h-stride-1,q=h-1,d=h-stride;
                    if(verts[p].y<-2 && verts[q].y<-2 && y<-2 && verts[d].y<-2)continue;
                    tris[count++]=p;tris[count++]=q;tris[count++]=h;
                    tris[count++]=p;tris[count++]=h;tris[count++]=d;
                }
                if(count>0){
                    var ground=new Mesh{name="Coastline"};statics.Add(ground);
                    ground.vertices=verts;ground.colors32=colors;
                    ground.SetTriangles(tris,0,count,0);
                    ground.RecalculateNormals();
                    var mr=Materialize(ground,material,"Meadow").GetComponent<MeshRenderer>();
                    mr.shadowCastingMode=ShadowCastingMode.Off;
                    ground.UploadMeshData(true);
                }
            }
        }

        public void Changed(bool all=false)
        {
            if(all)Array.Fill(dirty,true);
            bool roads=all,energy=all,gardens=all;
            for(int i=0;i<Count;i++){
                var t=map[i];
                if(region!=null&&t.mapped){
                    if(cached[i]>=0&&!all){
                        region.Invalidate(i);
                        dirty[BlockId(i)]=true;
                    }
                    heights[i]=RealRegion.Current.heights[i];cached[i]=-1;continue;
                }
                if(cached[i]<0)region.Invalidate(i);
                int code=(int)t.kind*16+t.level;
                int sig=t.busMask | (t.design<<8) | (t.income<<12) | (t.build<<16);
                if(t.curveTo>0)unchecked{sig^=t.curveA*73856093^t.curveC*19349663^t.curveB*83492791^int.MinValue;}
                if(code==cached[i]&&sig==signatures[i])continue;
                signatures[i]=sig;
                int x=i%N,z=i/N;
                dirty[x/Block+z/Block*Across]=true;
                if(t.kind==Kind.Road||cached[i]/16==(int)Kind.Road){
                    roads=true;
                    for(int j=Max(0,z-2);j<=Min(N-1,z+2);j+=1)
                        for(int k=Max(0,x-2);k<=Min(N-1,x+2);k++)
                            dirty[k/Block+j/Block*Across]=true;
                }
                if(t.kind==Kind.Power||cached[i]/16==(int)Kind.Power)energy=true;
                if(t.kind==Kind.Park||cached[i]/16==(int)Kind.Park)gardens=true;
                cached[i]=code;
            }
            if(gardens&&region==null){
                fair.Update(map);
                for(int i=0;i<Count;i++)if(map[i].kind==Kind.Park)dirty[(i%N)/Block+(i/N)/Block*Across]=true;
            }
            if(roads){
                for(int i=0;i<Count;i++){
                    lanterns[i]=default;
                    if(map[i].kind!=Kind.Road)continue;
                    int mask=Streets.Links(map,i%N,i/N);
                    uint seed=Hash(Hash((uint)i+845));
                    bool straight=mask==5||mask==10;
                    // Store the pavement light position and whether both corners have lamps.
                    Vector2 spot=straight?new Vector2(2.62f,(seed&1)==0?-3.8f:3.8f):new Vector2(4.33f,5.8f);
                    if(mask==10)spot=new Vector2(spot.y,-spot.x);
                    byte brightness=(byte)(map[i].land==Land.Sea?105:straight&&(seed>>4)%3==0?48:255);
                    lanterns[i]=new Color32((byte)(127+spot.x*15.9f),(byte)(127+spot.y*15.9f),brightness,(byte)(Streets.Intersection(mask)?255:0));
                }
                streets.SetPixels32(lanterns);streets.Apply(false);
                Shader.SetGlobalTexture("_StreetLight",streets);
            }
            if(roads||energy){
                turbines.Clear();
                for(int i=0;i<Count;i++){
                    int x=i%N,z=i/N;
                    if(map[i].kind==Kind.Road && map[i].land==Land.Sea)
                        dirty[x/Block+z/Block*Across]=true;
                    if(map[i].kind==Kind.Power&&map[i].build==0&&(map[i].design==0||map[i].design==2)){
                        var site=map[i].infill?RealRegion.Current.Site(i):null;
                        var rot=Quaternion.Euler(0,site?.fit.yaw??Facing(x,z),0);
                        float scale=site?.Scale??1;
                        turbines.Add(Matrix4x4.TRS((site?.Origin??Pos(x,z))+rot*Architecture.Hub*scale,rot,Vector3.one*scale));
                    }
                }
            }
        }
        int Facing(int x,int z)
        {
            for(int k=1;k<=2;k++){
                if(At(map,x,z-k)==Kind.Road)return 0;
                if(At(map,x+k,z)==Kind.Road)return -90;
                if(At(map,x-k,z)==Kind.Road)return 90;
                if(At(map,x,z+k)==Kind.Road)return 180;
            }
            return 0;
        }
        public void Rebuild(bool initial=false)
        {
            int budget=initial?Chunks:3;
            Vector3 eye=cam.transform.position;
            for(int i=0;i<Chunks && budget>0;i++){
                int x0=i%Across*Block,z0=i/Across*Block;
                float distance=(eye-Pos(x0+4,z0+4)).sqrMagnitude;
                float cutoff=(coarse[i]?495:560)*(quality?1:.74f);
                bool low=distance>cutoff*cutoff;
                if(!dirty[i] && low==coarse[i])continue;
                // Reuse the other detail level for urban blocks when the camera swings back.
                if(!dirty[i] && alternate[i]){
                    var swap=blocks[i];blocks[i]=alternate[i];alternate[i]=swap;
                    filters[i].sharedMesh=blocks[i];coarse[i]=low;
                    continue;
                }
                if(dirty[i] && alternate[i]){Object.Destroy(alternate[i]);alternate[i]=null;}
                if(!dirty[i] && blocks[i] && blocks[i].vertexCount>18000){
                    alternate[i]=blocks[i];blocks[i]=new Mesh{name="Block "+i};
                    filters[i].sharedMesh=blocks[i];
                }
                dirty[i]=false;coarse[i]=low;budget--;
                Geo g=scratch;g.Clear();g.low=low;
                for(int z=z0;z<z0+Block;z++)for(int x=x0;x<x0+Block;x++){
                    var index=Index(x,z);var t=map[index];g.origin=Pos(x,z);g.yaw=0;
                    if(t.mapped)continue;
                    heights[index]=0;
                    if(region==null&&Bay.Protected(index)){
                        if(t.kind==Kind.Road)Streets.Draw(g,map,x,z);
                        if(index==WorldCities.Landmark(Bay.World)){
                            g.origin=Pos(x,z);g.yaw=0;
                            int start=g.Count;Landmarks.Draw(g,Bay.World,index);
                            heights[index]=g.TopSince(start);
                        }
                    }
                    else if(t.kind==Kind.Road)Streets.Draw(g,map,x,z);
                    else if(fair.Has(index)){fair.Draw(g,index);heights[index]=7;}
                    else if(t.kind==Kind.Empty){if(region==null && t.land!=Land.Sea && !Curves.Reserved(map,index))Wild(g,x,z,t.land);}
                    else if(Zoned(t.kind)&&t.level==0){
                        int color=t.kind==Kind.Homes?0x6bc888:t.kind==Kind.Shops?0x51a7e2:0xefbe51;
                        g.Box(0,.01f,0,15.55f,.06f,15.55f,C(color));
                        g.Box(-4,.68f,-5,.14f,1.3f,.14f,C(0x71584c));g.Box(-4,1.18f,-5,1.6f,.68f,.12f,C(0xfff2d5));
                    } else {
                        int start=g.Count; DrawAddress(g,index); heights[index]=g.TopSince(start);
                        if(t.infill && t.build==0)RealRegion.Current.Site(index).Courtyard(g);
                    }
                }
                if(g.Count==0&&!blocks[i])continue;
                if(!blocks[i]){
                    blocks[i]=new Mesh { name="Block "+i };
                    filters[i]=Materialize(blocks[i],material,"Block "+i).GetComponent<MeshFilter>();
                }
                g.Write(blocks[i]);
            }
        }
        static void Wild(Geo g,int x,int z,Land land)
        {
            uint s=Hash((uint)(StyleSeed(x,z)+823));
            float n=PerlinNoise(x*.109f+13,z*.109f+36);
            if(land==Land.Sea && Bay.Shore(x,z)<-1)return;
            int trees=land==Land.Sea?2:land==Land.Ridge?3:n>.61f?5:n>.48f?2:((s&3)==0?1:0);
            if(g.low&&trees>2)trees=2;
            for(int j=0;j<trees;j++){
                s=Hash(s+1);
                float u=((s%1000)*.001f-.5f)*.76f,v=(((s>>11)%1000)*.001f-.5f)*.76f;
                float shore=Bay.Shore(x+u,z+v);
                float h=Bay.Height(x+u,z+v,shore);
                Vector3 p=new Vector3(16*u,h-.1f,16*v);
                if(land==Land.Sea && shore<.83f){
                    if(shore>-.22f && (s&3)==1)g.Blob(p+Vector3.up*.3f,new Vector3(2.4f,2.1f,2.8f),C(0x9b9781),s);
                    continue;
                }
                if(h>94 || (h>40 && s%3==0))continue;
                g.Tree(p-Vector3.up*Min(h,.9f),5.4f+(s%310)*.02f,(int)s);
            }
        }

        bool regionShown;
        public void Render(float distance,float night,float dusk,float seconds)
        {
            region?.Render(cam,distance,quality,!regionShown);
            region?.StationTraffic(cam,material,seconds);
            regionShown=true;
            sun.transform.rotation=Quaternion.Euler(region!=null ? 43-21*dusk:51-28*dusk,region!=null ? (Bay.World==9 ? -12:78):42,0);
            Color haze=Color.Lerp(Color.Lerp(new Color(.81f,.914f,.973f),new Color(1,.7f,.51f),dusk),new Color(.09f,.16f,.27f),night);
            Shader.SetGlobalVector("_Horizon",haze);
            Shader.SetGlobalFloat("_Night",night);Shader.SetGlobalFloat("_Dusk",dusk);
            Shader.SetGlobalFloat("_FogBase",distance*(region!=null ? .94f:.79f));
            Shader.SetGlobalFloat("_FogScale",region!=null ? 1/(650+distance*.76f):1/(500+distance*.54f));
            Shader.SetGlobalFloat("_AO",quality?1:0);
            cam.backgroundColor=haze;
            // At the mapped starting views, even the ground under the landmark
            // can be farther away than a kilometre. Keep its cast shadow.
            float limit=region!=null ? (quality?2950:1500) : (quality?1020:480);
            QualitySettings.shadowDistance=distance>limit*1.28f?1:Clamp(distance*1.92f,125,limit);
            sun.shadowCustomResolution=quality?4096:2048;
            fairPhase=(fairPhase+seconds*6.6f)%360;fair.Animate(material,cam,fairPhase);
            phase=(phase+seconds*44)%360;
            Matrix4x4 spin=Matrix4x4.Rotate(Quaternion.AngleAxis(phase,Vector3.forward));
            for(int i=0;i<turbines.Count;i++)
                Graphics.DrawMesh(blades,turbines[i]*spin,material,0,cam);
            float reflection=quality?(region!=null?SmoothStep(1,0,InverseLerp(545,770,distance)):distance<1350?1:0):0;
            water.SetFloat("_Reflect",reflection);
            if(reflection<=0)return;
            mirror.CopyFrom(cam);
            mirror.enabled=false; mirror.depthTextureMode=DepthTextureMode.None;
            mirror.allowMSAA=false;
            mirror.targetTexture=reflections;
            mirror.cullingMask=~((1<<4)|(1<<30));
            mirror.backgroundColor=haze;
            mirror.transform.position=Vector3.Scale(cam.transform.position,new Vector3(1,-1,1))+Vector3.up*(SeaLevel*2);
            Matrix4x4 flip=Matrix4x4.Scale(new Vector3(1,-1,1));flip.m13=SeaLevel*2;
            mirror.worldToCameraMatrix=cam.worldToCameraMatrix*flip;
            Vector3 point=mirror.worldToCameraMatrix.MultiplyPoint(Vector3.up*(SeaLevel-.03f));
            Vector3 normal=mirror.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            mirror.projectionMatrix=cam.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(point,normal)));
            bool previous=GL.invertCulling;
            try{GL.invertCulling=!previous;mirror.Render();}
            finally{GL.invertCulling=previous;}
        }
        public void Dispose()
        {
            DisposeSelection();region?.Dispose();fair.Dispose();
            if(root){root.SetActive(false);Object.Destroy(root);}
            foreach(var m in blocks)if(m)Object.Destroy(m);
            foreach(var m in alternate)if(m)Object.Destroy(m);
            foreach(var m in statics)Object.Destroy(m);
            Object.Destroy(material);Object.Destroy(water);
            Object.Destroy(streets);Object.Destroy(coast);Object.Destroy(overlay);
            reflections.Release();Object.Destroy(reflections);
        }
    }
}
