using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Haven
{
    /// <summary>
    /// A single isolated studio renders catalog models on demand. The same
    /// architecture, colors and detail geometry are used as in a live lot.
    /// </summary>
    public sealed class ModelCards : IDisposable
    {
        const int Layer = 30, Width = 82*4, Height = 77*4;
        static readonly Vector3 Studio = new Vector3(-1250, -400, -1250);
        readonly Dictionary<int,RenderTexture> cache=new Dictionary<int,RenderTexture>();
        readonly Geo geo=new Geo();
        readonly List<Vector3> points=new List<Vector3>(4096);
        readonly GameObject root;
        readonly Camera lens;
        readonly MeshRenderer model;
        readonly Mesh geometry;
        readonly Material lighting;

        readonly StreetModels streetLibrary;
        readonly MaterialPropertyBlock studioProperties=new();
        internal ModelCards(Material cityMaterial,StreetModels streetLibrary)
        {
            this.streetLibrary=streetLibrary;
            studioProperties.SetFloat("_Studio",1);
            root=new GameObject("Catalog studio") { layer=Layer,hideFlags=HideFlags.HideAndDontSave };
            root.transform.position=Studio;
            geometry=new Mesh { name="Catalog lot" };
            root.AddComponent<MeshFilter>().sharedMesh=geometry;
            model=root.AddComponent<MeshRenderer>();
            model.enabled=false;
            model.shadowCastingMode=ShadowCastingMode.Off;
            model.receiveShadows=false;
            model.lightProbeUsage=LightProbeUsage.Off;
            model.reflectionProbeUsage=ReflectionProbeUsage.Off;
            Shader shader=Resources.Load<Shader>("ModelCard");
            if(shader!=null) lighting=new Material(shader);
            model.sharedMaterial=lighting!=null ? lighting : cityMaterial;

            var cameraObject=new GameObject("Catalog lens") { layer=Layer, hideFlags=HideFlags.HideAndDontSave };
            cameraObject.transform.SetParent(root.transform,false);
            lens=cameraObject.AddComponent<Camera>();
            lens.enabled=false;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=Color.clear;
            lens.orthographic=true;
            lens.aspect=(float)Width/Height;
            lens.nearClipPlane=1;
            lens.farClipPlane=320;
            lens.cullingMask=1<<Layer;
            lens.useOcclusionCulling=false;
            lens.allowHDR=false;
            lens.allowMSAA=false;
        }

        static int SampleSeed(Kind k,int design)=>k==Kind.Homes ? 55+57*128 : k==Kind.Shops && design==1 ? 53+55*128 : 3+57*128;
        void Pose(Tile tile,int seed,int turns,int yaw,Tile[] map=null)
        {
            geo.Clear();
            float w=tile.SiteWidth(0),d=tile.SiteDepth(0);
            geo.Box(0,-.42f,0,w-.02f,.83f,d-.02f,Geo.C(0x91a095));
            geo.Box(0,-.82f,0,w-.61f,.26f,d-.61f,Geo.C(0x506977));
            geo.yaw=yaw;
            if(map!=null&&tile.parcel.Active&&ParcelBook.For(map).sites.TryGetValue(tile.parcel.address,out var outline)){
                var lot=new Lot(geo,seed,Architecture.ModelLevel(tile),tile.design,tile.income);
                lot.ParcelBuilding(tile,tile.parcel.Width,tile.parcel.Depth,outline,map);
            }else Architecture.Draw(geo,tile,seed);
            if(tile.build==0 && !tile.parcel.Active && tile.kind==Kind.Power && (tile.design==0 || tile.design==2))
            {
                geo.origin=Quaternion.Euler(0,yaw,0)*Architecture.RotorHub(tile,yaw);
                Architecture.Rotor(geo);
            }
            FrameGeometry(turns);
        }
        void FrameGeometry(int turns){
            geo.Write(geometry);
            // Frame the exact projected silhouette, including blades and spires.
            float pitch=Mathf.Lerp(36,26,Mathf.InverseLerp(8,34,geometry.bounds.size.y));
            Quaternion rotation=Quaternion.Euler(pitch,-32+turns*45,0);
            Quaternion inverse=Quaternion.Inverse(rotation);
            geometry.GetVertices(points);
            var bounds=new Bounds(inverse*points[0],Vector3.zero);
            for(int i=1;i<points.Count;i++) bounds.Encapsulate(inverse*points[i]);
            lens.orthographicSize=1.065f*Mathf.Max(bounds.extents.y,bounds.extents.x/lens.aspect);
            var center=Studio+rotation*bounds.center;
            lens.transform.SetPositionAndRotation(center-rotation*Vector3.forward*145,rotation);
        }

        internal Texture Furniture(byte edge){
            int key=0x620000+edge;
            if(!cache.TryGetValue(key,out var target)){
                target=new RenderTexture(164,154,24,RenderTextureFormat.ARGB32){
                    name="Pavement "+edge,useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                cache.Add(key,target);
            }
            if(target.IsCreated())return target;
            target.Create();
            geo.Clear();geo.low=false;geo.yaw=90;
            if(edge==Streets.Trees)MappedArt.TreeBed(geo,Vector3.zero,5.5f,4.57f,214);
            else Streets.StreetItem(geo,edge,Vector3.zero,214);
            FrameGeometry(0);Render(target);
            return target;
        }

        // Bounded, least-recently-used portrait cache. Retain the actual outfit
        // in the residents panel without allocating one texture per citizen.
        readonly int[] portraits=new int[128],stamp=new int[128];
        int PortraitSlot(int look){
            int oldest=0;
            for(int i=0;i<portraits.Length;i++){
                if(stamp[i]==0||portraits[i]==look){stamp[i]=Time.frameCount+1;return i;}
                if(stamp[i]<stamp[oldest])oldest=i;
            }
            stamp[oldest]=Time.frameCount+1;
            return oldest;
        }
        public Texture StreetIcon(int style,bool vehicle=false,int id=0)
        {
            int look=style*4097+(id==0?0:(int)(Geo.Hash((uint)id+5923u)&4095)+1);
            int slot=vehicle?0:PortraitSlot(look);
            int key=vehicle?0x610000+style:0x600000+slot;
            if(!cache.TryGetValue(key,out var target)){
                target=new RenderTexture(vehicle?Width:Width/2,vehicle?Height:Height/2,24,RenderTextureFormat.ARGB32){
                    name=vehicle?"Vehicle portrait":"Resident portrait",useMipMap=true,
                    autoGenerateMips=true,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                cache.Add(key,target);
            }
            if(target.IsCreated()&&(vehicle||portraits[slot]==look))return target;
            if(!vehicle)portraits[slot]=look;
            if(!target.IsCreated())target.Create();
            var asset=!vehicle?streetLibrary.Citizen(style,id):
                style>=8+ImportedFleet.Count?streetLibrary[StreetModels.CastEnd+style-8-ImportedFleet.Count]:
                style>=8?streetLibrary.Fleet(style-8):streetLibrary[style];
            float height=asset.near.bounds.max.y;
            var pose=Quaternion.Euler(vehicle?19:6,vehicle?141:162,0);
            lens.orthographicSize=vehicle?(style>=6?2.7f:2.29f):height*.229f;
            Vector3 center=Studio+Vector3.up*height*(vehicle?.47f:.80f);
            lens.transform.SetPositionAndRotation(center-pose*Vector3.forward*145,pose);
            var filter=model.GetComponent<MeshFilter>();
            var original=model.sharedMaterial;
            try{
                filter.sharedMesh=asset.near;
                model.sharedMaterial=asset.material;
                studioProperties.SetVector("_Stride",!vehicle&&id!=0?StreetModels.Resident(-1,id):Vector4.zero);
                model.SetPropertyBlock(studioProperties);
                Render(target);
            }finally{
                filter.sharedMesh=geometry;
                model.sharedMaterial=original;
                model.SetPropertyBlock(null);
            }
            return target;
        }

        public Texture Preview(Kind k,int design,int income)
        {
            int key=((int)k<<16) | (design<<8) | income;
            if(cache.TryGetValue(key,out var target))
            {
                if(target.IsCreated()) return target;
            }
            else
            {
                target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32) {
                    name=$"Catalog {k} {design} {income}",useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
                cache.Add(key,target);
            }
            target.Create();
            var sample=new Tile {kind=k,level=design==3 ? 3 : 1,design=design,income=income};
            if(Catalog.Venue(sample)){
                var size=Footprint.DefaultSize(k,design);
                sample.lotWidth=(byte)size.x;sample.lotDepth=(byte)size.y;
            }
            Pose(sample,SampleSeed(k,design),0,0);
            Render(target);
            return target;
        }

        // All construction previews share one reusable target. A new model is drawn
        // only on a change of design, construction day or camera angle.
        RenderTexture study;
        internal string StudyKit{get;private set;}
        internal string StudyReason{get;private set;}
        int lastStudy=-1;
        public Texture Study(Tile t,int turns,int seed=-1,int yaw=0,Tile[] map=null)
        {
            if(seed<0)seed=SampleSeed(t.kind,t.design);
            int key=HashCode.Combine(t.kind,t.design,t.income,t.level,t.build,turns,yaw,
                HashCode.Combine(t.SiteWidth(0),t.SiteDepth(0),t.layout,t.quality,seed,t.wings.Key,t.style.Key,t.parcel.Active));
            key=HashCode.Combine(key,map,t.parcel.address,t.blockForm,CityKits.Active,t.retainShell,t.mapped,Bay.World);
            if(study==null)
                study=new RenderTexture(Width*2,Height*2,24,RenderTextureFormat.ARGB32) {
                    name="Construction preview",useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
            if(lastStudy==key&&study.IsCreated())return study;
            if(!study.IsCreated())study.Create();
            Pose(t,seed,turns,yaw,map);
            StudyKit=geo.buildingKit;
            StudyReason=StudyKit!=null?(t.parcel.Active?"Fitted to street":"Module assembly"):
                t.mapped||Architecture.RegionalHome(t,Bay.World)||Bay.World==1&&t.parcel.Active?"Regional architecture":
                t.retainShell||t.district.historic?"Protected shell":
                !Architecture.StreetKit?"Original style selected":!CityKits.Active?"Kit pack unavailable":
                t.build>0?"Under construction":Catalog.ForSale(t)?"Awaiting permit":
                t.wings.Custom?"Site-specific plan":Catalog.Mixed(t)?"Mixed-use design":
                Catalog.ServiceSite(t.kind)?"Purpose-built service":"Local design mix";
            Render(study);
            lastStudy=key;
            return study;
        }

        void Render(RenderTexture target)
        {
            RenderTexture prior=RenderTexture.active;
            try
            {
                model.enabled=true;
                lens.targetTexture=target;
                lens.Render();
            }
            finally
            {
                lens.targetTexture=null;
                model.enabled=false;
                RenderTexture.active=prior;
            }
        }

        public void Dispose()
        {
            foreach(var t in cache.Values) { t.Release(); Object.Destroy(t); }
            cache.Clear();
            if(study!=null){study.Release();Object.Destroy(study);}
            Object.Destroy(root);
            Object.Destroy(geometry);
            if(lighting!=null) Object.Destroy(lighting);
        }
    }
}
