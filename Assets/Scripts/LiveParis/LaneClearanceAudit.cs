using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using static Haven.MappedStreets;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // Optional local QA fixture. Never publish this survey as Current.
        internal RealRegion LaneReference(string folder){
            var path=Path.Combine(folder,"before",world+".city");
            if(!File.Exists(path))return null;
            var prior=new RealRegion(world,true,path,unionSquare,Path.Combine(Application.streamingAssetsPath,"Regions"));
            if(prior.fittedBlocks==0)throw new InvalidDataException("Reference building fit does not match the survey");
            return prior;
        }
    }

    public sealed partial class Geo
    {
        // Clip nearby rendered triangles against a 4.10 x 2.06 m car,
        // including mirrors, from tyre level up to a tall roof. A wall
        // crossing the box need not have a single vertex inside it.
        internal bool IntersectsCar(int start,Vector3 centre,Vector3 forward){
            var side=MappedStreets.Right(forward);
            Span<Vector3> polygon=stackalloc Vector3[10],next=stackalloc Vector3[10];
            Span<Plane> planes=stackalloc Plane[6];
            planes[0]=new Plane(Vector3.up,-.15f);
            planes[1]=new Plane(Vector3.down,2.05f);
            planes[2]=new Plane(side,1.03f);planes[3]=new Plane(-side,1.03f);
            planes[4]=new Plane(forward,2.05f);planes[5]=new Plane(-forward,2.05f);
            centre.y=0;
            for(int i=start;i<indices.Count;i+=3){
                if(indices[i]==indices[i+1])continue;
                for(int j=0;j<3;j++)polygon[j]=verts[indices[i+j]]-centre;
                int n=3;
                foreach(var plane in planes){
                    var last=polygon[n-1];
                    float prev=plane.GetDistanceToPoint(last);
                    int m=0;
                    for(int j=0;j<n;j++){
                        var current=polygon[j];
                        float d=plane.GetDistanceToPoint(current);
                        if((d>0)!=(prev>0))next[m++]=Vector3.LerpUnclamped(last,current,prev/(prev-d));
                        if(d>0)next[m++]=current;
                        last=current;prev=d;
                    }
                    n=m;
                    if(n<3)break;
                    next.Slice(0,n).CopyTo(polygon);
                }
                if(n>=3)return true;
            }
            return false;
        }
    }

    internal sealed partial class ParisFlow
    {
        // Re-identify a directed lane in the current survey from the original
        // audit coordinates. Edge numbers are not stable across imports.
        int ReviewedEdge(Vector3 p,out Vector3 sample){
            int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N,edge=-1;
            float nearest=.12f*.12f;
            sample=p;
            for(int v=Max(0,z-2);v<=Min(Grid.N-1,z+2);v++)
            for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                var span=map.spans[k];
                if(span.path||span.underpass||span.y>.14f)continue;
                for(int e=k*2;e<=k*2+1;e++){
                    if(!map.CanDrive(e))continue;
                    map.Sample(-1,e,-1,span.length*.5f,false,0,out var q,out _);
                    float d=(q.x-p.x)*(q.x-p.x)+(q.z-p.z)*(q.z-p.z);
                    if(d>=nearest)continue;
                    nearest=d;edge=e;sample=q;
                }
            }
            return edge;
        }

        // Optional -streetQA fixture. Only the local road and building
        // meshes and a stationary scale vehicle enter the diagnostic camera.
        internal IEnumerator ReviewLanes(string folder,Action<bool> complete){
            string source=Path.Combine(folder,"lane-sites.csv");
            if(!File.Exists(source))yield break;
            string output=Path.Combine(folder,"lanes");
            Directory.CreateDirectory(output);
            var region=RealRegion.Current;
            var reference=region.LaneReference(folder);
            var stage=new GameObject("Lane clearance review");
            stage.layer=30;
            var mesh=new Mesh();
            var geo=new Geo();
            stage.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=new Material(Resources.Load<Shader>("AtlasGeometry"));
            stage.AddComponent<MeshRenderer>().sharedMaterial=material;
            var lens=new GameObject("Lane inspection camera").AddComponent<Camera>();
            lens.enabled=false;lens.cullingMask=1<<30;
            lens.useOcclusionCulling=false;
            lens.nearClipPlane=.2f;lens.farClipPlane=80;
            lens.fieldOfView=54;lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.72f,.81f,.86f);
            var film=new RenderTexture(448,288,24);
            var capture=new Texture2D(film.width,film.height,TextureFormat.RGB24,false);
            lens.targetTexture=film;
            using var log=new StreamWriter(Path.Combine(folder,"lane-results.csv"));
            log.WriteLine("site,x,z,edge,centre,body,routable,mesh");
            int number=0,missing=0,hit=0,narrow=0,blocked=0,intersections=0;
            try{
                foreach(var line in File.ReadLines(source)){
                    if(!line.StartsWith("lane-",StringComparison.Ordinal))continue;
                    var fields=line.Split(',');
                    var p=new Vector3(float.Parse(fields[1],CultureInfo.InvariantCulture),0,
                                      float.Parse(fields[2],CultureInfo.InvariantCulture));
                    int e=ReviewedEdge(p,out var q);
                    number++;
                    if(e<0){missing++;continue;}
                    var dir=map.Dir(e);
                    var side=Right(dir);
                    bool centre=life.footprints.Hit(q);
                    bool body=centre||life.footprints.Hit(q+side*1.05f)||life.footprints.Hit(q-side*1.05f);
                    bool avoid=life.Obstacle(e);
                    if(centre)hit++;
                    if(body)narrow++;
                    if(avoid)blocked++;
                    bool collision=false;
                    var look=q-dir*8.7f+Vector3.up*2.8f;
                    for(float d=8.7f;d>3;d-=.5f){
                        look=q-dir*d+Vector3.up*2.8f;
                        if(!life.footprints.Hit(look))break;
                    }
                    var view=new Bounds(q+dir*9,new Vector3(48,40,48));
                    int id=RealRegion.Chunk(TileAt(q));
                    void Frame(RealRegion survey,string suffix){
                        geo.Clear();
                        geo.Box(p-Vector3.up*.1f,new Vector3(124,.2f,124),Geo.C(0xb2afa6));
                        for(int z=Max(0,id/32-2);z<=Min(31,id/32+2);z++)
                        for(int x=Max(0,id%32-2);x<=Min(31,id%32+2);x++){
                            var list=survey.regions[x+32*z];
                            if(list==null)continue;
                            foreach(var f in list){
                                if((f.type!=1&&f.type!=2)||!view.Intersects(f.pickBounds))continue;
                                int start=geo.IndexStart;
                                MappedArt.Draw(geo,f,region.world);
                                if(survey==region&&f.type==1&&geo.IntersectsCar(start,q,dir)){
                                    Debug.Log($"Building mesh contact site={number} shell={f.streetShell} seed={f.seed}");
                                    collision=true;
                                }
                            }
                        }
                        geo.origin=new Vector3(q.x,.105f,q.z);geo.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                        StreetVehicles.Build(geo,4);
                        geo.Write(mesh);
                        lens.transform.SetPositionAndRotation(look,Quaternion.LookRotation(q+Vector3.up*1.45f-look));
                        var previous=RenderTexture.active;
                        float relief=Shader.GetGlobalFloat("_ReliefScale");
                        try{
                            Shader.SetGlobalFloat("_ReliefScale",0);
                            lens.Render();
                            RenderTexture.active=film;
                            capture.ReadPixels(new Rect(0,0,film.width,film.height),0,0,false);
                            capture.Apply(false);
                        }finally{
                            Shader.SetGlobalFloat("_ReliefScale",relief);
                            RenderTexture.active=previous;
                        }
                        File.WriteAllBytes(Path.Combine(output,number+suffix+".jpg"),capture.EncodeToJPG(89));
                    }
                    if(reference!=null)Frame(reference,"-before");
                    Frame(region,"");
                    if(collision)intersections++;
                    log.WriteLine(FormattableString.Invariant($"{number},{q.x:F3},{q.z:F3},{e},{!centre},{!body},{!avoid},{!collision}"));
                    if(number%12==0){
                        stage.SetActive(false);
                        yield return null;
                        stage.SetActive(true);
                    }
                }
            }finally{
                stage.SetActive(false);lens.targetTexture=null;
                Object.Destroy(stage);Object.Destroy(lens.gameObject);Object.Destroy(material);
                Object.Destroy(mesh);Object.Destroy(capture);Object.Destroy(film);
            }
            Debug.Log($"Lane review city={region.world} sites={number} missing={missing} centreHits={hit} bodyHits={narrow} blocked={blocked} meshHits={intersections}");
            complete(number>0&&missing==0&&hit==0&&narrow==0&&blocked==0&&intersections==0);
        }
    }
}
