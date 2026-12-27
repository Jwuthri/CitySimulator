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

        public ModelCards(Material cityMaterial)
        {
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

        void Pose(Kind k,int design,int income,int remaining=0,int turns=0)
        {
            geo.Clear();
            // A subtle cutaway edge grounds the lot on transparent backgrounds.
            geo.Box(0,-.42f,0,15.98f,.83f,15.98f,Geo.C(0x91a095));
            geo.Box(0,-.82f,0,15.39f,.26f,15.39f,Geo.C(0x506977));
            var tile=new Tile {kind=k,level=design==3 ? 3 : 1,design=design,income=income,build=remaining};
            int seed=k==Kind.Homes ? 55+57*128 : k==Kind.Shops && design==1 ? 53+55*128 : 3+57*128;
            Architecture.Draw(geo,tile,seed);
            if(remaining==0 && k==Kind.Power && (design==0 || design==2))
            {
                geo.origin=Architecture.Hub;
                Architecture.Rotor(geo);
            }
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
            Pose(k,design,income);
            Render(target);
            return target;
        }

        // All construction previews share one reusable target. A new model is drawn
        // only on a change of design, construction day or camera angle.
        RenderTexture study;
        int lastStudy=-1;
        public Texture Study(Tile t,int turns)
        {
            int key=((int)t.kind<<16)|(t.design<<13)|(t.income<<10)|(t.build<<4)|turns;
            if(study==null)
                study=new RenderTexture(Width*2,Height*2,24,RenderTextureFormat.ARGB32) {
                    name="Construction preview",useMipMap=true,autoGenerateMips=true,
                    filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
            if(lastStudy==key&&study.IsCreated())return study;
            if(!study.IsCreated())study.Create();
            Pose(t.kind,t.design,t.income,t.build,turns);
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
