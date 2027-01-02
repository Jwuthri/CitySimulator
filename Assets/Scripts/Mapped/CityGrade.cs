using System.IO;
using System.Collections.Generic;
using System.IO.Compression;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal readonly byte[] grade;
        internal readonly Dictionary<int,List<DistrictLife.Entry>> stairs=new();
        internal void ReadSteps(string root){
            string path=Path.Combine(root,$"Access{world}.bin");
            if(!File.Exists(path))return;
            try{
                using var input=new BinaryReader(new GZipStream(File.OpenRead(path),CompressionMode.Decompress));
                if(new string(input.ReadChars(4))!="ACT1")return;
                foreach(var row in DistrictLife.ActivityRows(input)){
                    if(row.kind!=43||(row.b&1)==0)continue;
                    int key=Chunk(MappedStreets.TileAt(row.p));
                    if(!stairs.TryGetValue(key,out var list))stairs[key]=list=new();
                    list.Add(row);
                }
            }catch(System.Exception e) when(e is IOException || e is InvalidDataException){
                Debug.LogWarning("OSM steps · "+e.Message);
            }
        }
    }

    // Simulation coordinates remain local to the road or lot. Rebase only
    // the render elevation so a summit still has street-scale camera distances.
    internal static class CityGrade
    {
        static byte[] active;
        static Texture2D texture;
        internal static float Datum {get;private set;}
        internal static byte[] Load(string folder,int city){
            if(city<5||city>11)return null;
            string path=Path.Combine(folder,$"Grades{city}.bin");
            if(File.Exists(path)){
                var data=File.ReadAllBytes(path);
                if(data.Length==1024*1024*2)return data;
            }
            path=Path.Combine(folder,$"Relief{city}.bin");
            if(!File.Exists(path))return null;
            using var r=new BinaryReader(File.OpenRead(path));
            if(new string(r.ReadChars(4))!="RLF1")return null;
            r.BaseStream.Position=4+16384;
            var old=r.ReadBytes(131072);
            return old.Length==131072?old:null;
        }

        internal static float Sample(byte[] data,Vector3 p){
            if(data==null)return 0;
            int n=data.Length==131072?256:1024;
            float x=Clamp((p.x+8)*(n/8192f)-.5f,0,n-1.0001f);
            float z=Clamp((p.z+8)*(n/8192f)-.5f,0,n-1.0001f);
            int j=((int)x+n*(int)z)*2;
            int V(int k)=>data[k]+256*data[k+1];
            return .01f*Lerp(Lerp(V(j),V(j+2),x-(int)x),Lerp(V(j+2*n),V(j+2*n+2),x-(int)x),z-(int)z);
        }
        internal static float Slope(Vector3 p,Vector3 forward){
            var data=RealRegion.Active?RealRegion.Current.grade:null;
            if(data==null)return 0;
            return Clamp((Sample(data,p+forward*6)-Sample(data,p-forward*6))/12,-.32f,.32f);
        }
        internal static float Rise(Vector3 p)=>Sample(active,p)-Datum;
        internal static void Release(){
            if(texture)Object.Destroy(texture);
            texture=null;active=null;Datum=0;
            Shader.SetGlobalInt("_MouthCount",0);
            Shader.SetGlobalFloat("_TerrainDatum",0);
            Shader.SetGlobalFloat("_ReliefScale",0);
            Shader.SetGlobalTexture("_LiveRelief",Texture2D.blackTexture);
        }
        internal static void Bind(Vector3 center){
            var data=RealRegion.Active?RealRegion.Current.grade:null;
            if(data!=active){
                if(texture)Object.Destroy(texture);
                if(data==null)Shader.SetGlobalInt("_MouthCount",0);
                active=data;
                if(data!=null){
                    int n=data.Length==131072?256:1024;
                    texture=new Texture2D(n,n,TextureFormat.R16,false,true){name="Survey elevation",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                    texture.LoadRawTextureData(data);texture.Apply(false,true);
                }
                Shader.SetGlobalTexture("_LiveRelief",data==null?Texture2D.blackTexture:texture);
                Shader.SetGlobalFloat("_ReliefScale",data==null?0:655.35f);
            }
            Datum=Sample(data,center);
            Shader.SetGlobalFloat("_TerrainDatum",Datum);
        }

        internal static Vector3 Ground(Ray r){
            float t=Max(0,-r.origin.y/Min(-.001f,r.direction.y));
            if(active==null||r.direction.y>=-.001f)return r.GetPoint(t);
            // Conservative step down the sightline, then refine the first
            // crossing. A direct secant from the flat plane can skip a ridge.
            float lo=0,hi=0;
            for(int i=0;i<160;i++){
                Vector3 q=r.GetPoint(hi);
                float clearance=q.y-Rise(q);
                if(clearance<=.001f)break;
                lo=hi;hi+=Max(.05f,clearance/(.58f-r.direction.y));
            }
            for(int i=0;i<12;i++){
                float mid=(lo+hi)*.5f;var q=r.GetPoint(mid);
                if(q.y>Rise(q))lo=mid;else hi=mid;
            }
            Vector3 p=r.GetPoint(hi);p.y=0;return p;
        }
    }

    public sealed partial class Geo
    {
        // Batch vertices are already in map space. Cancel the shader's
        // differential rise across each rigid shell, retaining a level floor.
        internal void LevelShell(int first,MapFeature f,byte[] dem,bool passage){
            if(first==Count||dem==null)return;
            var p=f.points;
            int count=f.rings?.Length>1?f.rings[1]:p.Length;
            float lo=float.MaxValue,hi=float.MinValue;
            for(int i=0;i<count;i++){
                float h=CityGrade.Sample(dem,p[i]);
                lo=Min(lo,h);hi=Max(hi,h);
            }
            if(hi-lo<.025f)return;
            // Maintain headroom above a covered road, even on the uphill side.
            float floor=passage?hi:(lo+hi)*.5f;
            for(int i=first;i<Count;i++){
                var q=verts[i];
                float offset=floor-CityGrade.Sample(dem,q);
                // Keep the lower part of a clipped passage on its own grade.
                if(passage)offset*=SmoothStep(0,1,InverseLerp(4.5f,7,q.y));
                q.y+=offset;verts[i]=q;
            }
            if(passage||f.minHeight>.2f)return;
            // Segmented stone plinth below exposed walls, inset slightly
            // to leave the original façade and shop apertures unobstructed.
            var stone=C(0x88837a);
            var center=f.pickBounds.center;center.y=0;
            for(int i=0;i<count;i++){
                var a=p[i];var b=p[(i+1)%count];
                int pieces=Max(1,CeilToInt((b-a).magnitude/5));
                for(int k=0;k<pieces;k++){
                    var u=Vector3.Lerp(a,b,k/(float)pieces);
                    var v=Vector3.Lerp(a,b,(k+1f)/pieces);
                    u+=.02f*(center-u).normalized;v+=.02f*(center-v).normalized;
                    float left=floor-CityGrade.Sample(dem,u),right=floor-CityGrade.Sample(dem,v);
                    if(Max(left,right)<.015f)continue;
                    u.y=v.y=-.35f;
                    var l=u;var r=v;l.y=Max(.02f,left+.08f);r.y=Max(.02f,right+.08f);
                    Quad(u,l,r,v,stone);Quad(v,r,l,u,stone);
                }
            }
        }

        internal void Steps(DistrictLife.Entry row,byte[] heights){
            var delta=row.q-row.p;
            float length=delta.magnitude;
            if(length<.15f||length>180)return;
            var side=MappedStreets.Right(delta/length)*Clamp(row.a*.005f,.42f,5);
            float yaw=Atan2(delta.x,delta.z)*Rad2Deg;
            int count=Clamp(RoundToInt(length/.36f),1,400);
            for(int j=0;j<count;j++){
                var a=row.p+delta*(j/(float)count);
                var b=row.p+delta*((j+1f)/count);
                float y=Max(CityGrade.Sample(heights,a),CityGrade.Sample(heights,b))+.105f;
                int first=Count;
                Box((a+b)*.5f,new Vector3(side.magnitude*2,.19f,length/count),C(j%2==0?0xaea79a:0xb2ac9f),yaw);
                for(int k=first;k<Count;k++){
                    var p=verts[k];p.y+=y-.095f-CityGrade.Sample(heights,p);verts[k]=p;
                }
            }
        }
        internal int PavingPoint(Vector3 p,Color32 color){
            int n=Count;
            verts.Add(p);normals.Add(Vector3.up);colors.Add(color);
            return n;
        }
        internal void PavingFace(int a,int b,int c,int d){
            indices.Add(a);indices.Add(b);indices.Add(c);
            indices.Add(a);indices.Add(c);indices.Add(d);
        }
        internal void RaiseProbe(){
            for(int i=0;i<verts.Count;i++){
                var p=verts[i];p.y+=CityGrade.Rise(p);verts[i]=p;
            }
        }
    }
}
