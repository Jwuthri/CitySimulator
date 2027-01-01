using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class HeavyRoads
    {
        // Inspect three poses from one movement, using the same vehicle mesh
        // and local street geometry as the player. Keep relief off like ReviewLanes.
        void Views(string folder,Body body,Course course,bool crossing){
            if(course.Length<=0)return;
            string name=(body.bus?"bus":"truck")+(crossing?"-passage":"-turn");
            var stage=new GameObject("Heavy street inspection"){layer=30};
            var mesh=new Mesh();
            var geo=new Geo();
            stage.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=new Material(Resources.Load<Shader>("AtlasGeometry"));
            stage.AddComponent<MeshRenderer>().sharedMaterial=material;
            var lens=new GameObject("Street camera").AddComponent<Camera>();
            lens.enabled=false;lens.cullingMask=1<<30;lens.useOcclusionCulling=false;
            lens.nearClipPlane=.18f;lens.farClipPlane=95;
            lens.fieldOfView=55;lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.72f,.81f,.86f);
            var film=new RenderTexture(640,388,24);
            var capture=new Texture2D(film.width,film.height,TextureFormat.RGB24,false);
            lens.targetTexture=film;
            var previous=RenderTexture.active;
            float relief=Shader.GetGlobalFloat("_ReliefScale");
            try{
                Shader.SetGlobalFloat("_ReliefScale",0);
                var mid=course.At(course.Length*.5f);
                for(int k=0;k<3;k++){
                    var q=course.At(course.Length*k*.5f);
                    var view=new Bounds(q.p,new Vector3(84,56,84));
                    int id=RealRegion.Chunk(TileAt(q.p));
                    geo.Clear();
                    geo.Box(q.p-Vector3.up*(q.p.y+.1f),new Vector3(162,.2f,162),Geo.C(0xb2afa6));
                    for(int z=Max(0,id/32-2);z<=Min(31,id/32+2);z++)
                    for(int x=Max(0,id%32-2);x<=Min(31,id%32+2);x++){
                        var list=region.regions[x+32*z];
                        if(list==null)continue;
                        foreach(var f in list){
                            if((f.type==1||f.type==2||f.type==5&&f.height>0)&&view.Intersects(f.pickBounds))MappedArt.Draw(geo,f,region.world);
                        }
                    }
                    geo.origin=q.p;geo.yaw=Atan2(q.f.x,q.f.z)*Rad2Deg;
                    Vehicle(geo,body);
                    geo.Write(mesh);
                    var focus=(course.points[0]+course.points[^1])*.5f+Vector3.up;
                    var eye=focus+Vector3.up*Max(33,course.Length*1.54f)-mid.f*.5f;
                    if(crossing){
                        focus=q.p+Vector3.up*1.63f;
                        float offset=k==2?1:-1;
                        eye=focus+q.f*(offset*(body.bus?13:10))+Vector3.up*1.62f;
                        var offsetSide=Right(q.f)*-1.75f;
                        if(!life.footprints.Hit(eye+offsetSide))eye+=offsetSide;
                    }
                    lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
                    lens.Render();RenderTexture.active=film;
                    capture.ReadPixels(new Rect(0,0,film.width,film.height),0,0,false);
                    capture.Apply(false);
                    File.WriteAllBytes(Path.Combine(folder,name+"-"+k+".jpg"),capture.EncodeToJPG(92));
                }
            }finally{
                Shader.SetGlobalFloat("_ReliefScale",relief);RenderTexture.active=previous;
                stage.SetActive(false);lens.targetTexture=null;
                Object.Destroy(stage);Object.Destroy(lens.gameObject);Object.Destroy(material);
                Object.Destroy(mesh);Object.Destroy(film);Object.Destroy(capture);
            }
        }
    }
}
