using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Local Blender study only. No scan data ships in StreamingAssets.
        static string StudyPath(){
            for(var d=new DirectoryInfo(Application.dataPath);d!=null;d=d.Parent){
                if(d.Name=="Build" || d.Name=="Assets"){
                    var build=d.Name=="Assets"?Path.Combine(d.Parent.FullName,"Build"):d.FullName;
                    return Path.Combine(build,"inputs","UnionSquare","square.usq");
                }
            }
            return null;
        }
        sealed class MeshStudy:IDisposable {
            internal readonly List<(Mesh mesh,Texture2D image)> tiles=new();
            internal readonly MaterialPropertyBlock block=new();
            internal readonly Material material;
            internal readonly Camera eye;
            readonly HashSet<Mesh> modeled=new();
            RenderTexture sun;
            internal float cut=0, pitch=52,yaw=9,range=211;
            internal Vector3 target=new(0,6,0),last;
            internal bool clarity=true,changes,dragging,pan,orbit,hidden;
            internal int triangleCount,viewIndex;
            internal MeshStudy(){
                material=new Material(Resources.Load<Shader>("UnionCompare"));
                eye=new GameObject("Union Square • model review").AddComponent<Camera>();
                eye.clearFlags=CameraClearFlags.SolidColor;
                eye.backgroundColor=new Color(.1f,.14f,.18f);
                eye.cullingMask=1<<30;
                eye.fieldOfView=37;eye.nearClipPlane=.15f;eye.farClipPlane=980;
                eye.allowMSAA=true;
            }
            internal void Load(string path){
                using var f=new BinaryReader(File.OpenRead(path));
                if(f.ReadUInt32()!=0x31515355)throw new InvalidDataException("USQ1 header");
                int count=f.ReadInt32();
                if(count<1||count>3000||f.BaseStream.Length>1024L*1024*1024)throw new InvalidDataException("Scan size");
                static T[] BufferOf<T>(BinaryReader stream,int n,int stride) where T:struct{
                    byte[] data=stream.ReadBytes(n*stride);
                    if(data.Length!=n*stride)throw new EndOfStreamException();
                    var array=new T[n];
                    var dst=System.Runtime.InteropServices.MemoryMarshal.AsBytes(array.AsSpan());
                    data.AsSpan().CopyTo(dst);
                    return array;
                }
                for(int i=0;i<count;i++){
                    int w=f.ReadInt32(),h=f.ReadInt32(),n=f.ReadInt32(),t=f.ReadInt32();
                    if(w<1||h<1||w>2048||h>2048||n<3||n>500000||t<3||t>3000000||t%3!=0)throw new InvalidDataException("Scan tile");
                    var tex=new Texture2D(w,h,TextureFormat.RGB24,true){wrapMode=TextureWrapMode.Clamp,anisoLevel=6,filterMode=FilterMode.Trilinear};
                    var mesh=new Mesh{indexFormat=n>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                    tiles.Add((mesh,tex));
                    var bytes=f.ReadBytes(w*h*3);
                    if(bytes.Length!=w*h*3)throw new EndOfStreamException();
                    // The source only contains mip level zero.
                    tex.SetPixelData(bytes,0);tex.Apply(true,true);
                    mesh.vertices=BufferOf<Vector3>(f,n,12);
                    var edited=BufferOf<Vector3>(f,n,12);mesh.SetUVs(1,edited);
                    mesh.uv=BufferOf<Vector2>(f,n,8);
                    mesh.triangles=BufferOf<int>(f,t,4);
                    // The raw vertices of an added object collapse to a point. Include
                    // its edited extent when Unity tests the tile against the frustum.
                    var bounds=mesh.bounds;
                    if(bounds.size.sqrMagnitude<.000001f)modeled.Add(mesh);
                    foreach(var v in edited)bounds.Encapsulate(v);
                    bounds.Expand(1);mesh.bounds=bounds;
                    mesh.UploadMeshData(true);triangleCount+=t/3;
                }
                if(f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("Trailing scan data");
                // Only reconstructed elements cast new shadows. The source
                // captures already include sunlight on the surrounding city.
                sun=new RenderTexture(4096,4096,0,RenderTextureFormat.RFloat){
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
                sun.Create();
                var caster=new Material(Resources.Load<Shader>("UnionShade"));
                using var cmd=new CommandBuffer{name="Union Square sunlight"};
                cmd.SetRenderTarget(sun);
                cmd.ClearRenderTarget(false,true,Color.clear);
                foreach(var mesh in modeled)cmd.DrawMesh(mesh,Matrix4x4.identity,caster,0,0);
                Graphics.ExecuteCommandBuffer(cmd);
                Destroy(caster);
                block.SetTexture("_Sun",sun);
            }
            public void Dispose(){
                if(sun!=null){sun.Release();Destroy(sun);}
                eye.enabled=false;Destroy(eye.gameObject);Destroy(material);
                foreach(var tile in tiles){Destroy(tile.mesh);Destroy(tile.image);}
                tiles.Clear();
            }
            // The local street grid is rotated 9.2 degrees relative to north.
            static Vector3 Block(float x,float y,float z)=>
                new(-1.65f+.98714f*x-.15988f*y,z,.83f+.15988f*x+.98714f*y);
            // Repeating a street key or pressing its button again follows the block.
            internal static readonly int[][] Streets={
                new[]{6,11,12},new[]{7,13,14},new[]{8,15,16,21},new[]{9,18,20,17,19}
            };
            internal int Street {
                get {
                    for(int i=0;i<Streets.Length;i++)
                        if(Array.IndexOf(Streets[i],viewIndex)>=0)return 6+i;
                    return viewIndex;
                }
            }
            internal void Select(int id){
                changes=false;
                if(id>=6 && id<=9){
                    var stops=Streets[id-6];
                    int next=(Array.IndexOf(stops,viewIndex)+1)%stops.Length;
                    Preset(stops[next]);
                }else Preset(id);
            }
            internal void Preset(int id){
                viewIndex=id;
                (target,range,yaw,pitch)=id switch {
                    1=>(new Vector3(0,4,0),364f,0f,60f),
                    2=>(new Vector3(-5,12,51),97f,1f,20f),
                    3=>(new Vector3(-54,18,0),112f,-85f,24f),
                    4=>(new Vector3(15,13,-38),102f,166f,24f),
                    5=>(new Vector3(-2.15f,28,1.36f),28f,35f,30f),
                    6=>(Block(-6,62,7),32f,18f,-3f),
                    7=>(Block(-83,-7,6),28f,-77f,-3f),
                    8=>(Block(-4,-63,6),33f,193f,-4f),
                    9=>(Block(83,19,6),26f,65f,-4f),
                    10=>(Block(42,26,7),29f,13f,9f),
                    11=>(Block(44,62,6.3f),26f,-17f,-2f),
                    12=>(Block(-38,62,6.5f),25f,-4f,-2f),
                    13=>(Block(-83,-21,6),24f,-108f,-3f),
                    14=>(Block(-83,24,6),24f,-96f,-3f),
                    15=>(Block(40,-62,5),19f,164f,-3f),
                    16=>(Block(-44,-62,5),19f,179f,-3f),
                    17=>(Block(82,-33,6),26f,72f,-3f),
                    18=>(Block(82,31,6),24f,89f,-3f),
                    19=>(Block(82,-71,4.6f),17f,78f,-3f),
                    20=>(Block(82,-16,6),24f,80f,-3f),
                    21=>(Block(-95,-62,4),13.5f,166f,-3f),
                    _=>(new Vector3(0,6,0),211f,9f,52f)
                };
            }
            internal void Render(){
                Quaternion q=Quaternion.Euler(pitch,yaw,0);
                var offset=Vector3.up*4000;
                eye.transform.SetPositionAndRotation(offset+target-q*Vector3.forward*range,q);
                var matrix=Matrix4x4.Translate(offset);
                float split=changes?0:cut;
                block.SetFloat("_Cut",split);
                block.SetFloat("_Clarity",clarity?1:0);
                block.SetFloat("_Movement",changes?1:0);
                for(int pass=0;pass<2;pass++){
                    if(pass==0?split<=0:split>=1)continue;
                    block.SetFloat("_Clean",pass);
                    foreach(var tile in tiles){
                        block.SetTexture("_MainTex",tile.image);
                        block.SetFloat("_Modeled",modeled.Contains(tile.mesh)?1:0);
                        Graphics.DrawMesh(tile.mesh,matrix,material,30,eye,0,block,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
                    }
                }
            }
        }
        MeshStudy meshStudy;
        void BeginMeshStudy(bool capture){
            if(meshStudy!=null)return;
            var path=StudyPath();
            if(!File.Exists(path)){Notify("Local Union Square study not found");return;}
            try{
                meshStudy=new MeshStudy();
                meshStudy.Load(path);
                hideUI=false;cam.enabled=false;
                Debug.Log($"Union mesh ready · {meshStudy.tiles.Count} tiles · {meshStudy.triangleCount} triangles");
                if(!capture && Array.IndexOf(Environment.GetCommandLineArgs(),"-streetTour")>=0)
                    meshStudy.Preset(8);
                if(capture){meshStudy.cut=.5f;StartCoroutine(CaptureStudy());}
            }catch(Exception error){
                Debug.LogException(error);EndMeshStudy();
                if(capture)Application.Quit(1);
                else Notify("Could not open the local scan");
            }
        }
        void EndMeshStudy(){
            if(meshStudy==null)return;
            meshStudy.Dispose();meshStudy=null;
            hideUI=false;cam.enabled=true;previousMouse=Input.mousePosition;
        }
        void UpdateStudy(){
            var s=meshStudy;
            if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.B)){EndMeshStudy();return;}
            if(Input.GetKeyDown(KeyCode.F2))s.hidden=!s.hidden;
            if(Input.GetKeyDown(KeyCode.H))s.Preset(0);
            if(Input.GetKeyDown(KeyCode.C))s.clarity=!s.clarity;
            if(Input.GetKeyDown(KeyCode.M))s.changes=!s.changes;
            if(Input.GetKeyDown(KeyCode.Space)){s.changes=false;s.cut=s.cut>=.5f?0:1;}
            if(Input.GetKeyDown(KeyCode.Tab)){s.changes=false;s.cut=.5f;}
            for(int i=0;i<9;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))s.Select(i);
            if(Input.GetKeyDown(KeyCode.Alpha0))s.Select(9);
            if(Input.GetKeyDown(KeyCode.T))s.Preset(10);
            var m=Input.mousePosition;
            float width=Screen.width,height=Screen.height;
            bool over=s.hidden||m.y>66*scale&&m.y<height-88*scale;
            if(over&&Input.GetMouseButtonDown(0)){
                s.dragging=!s.changes&&s.cut>0&&s.cut<1&&Abs(m.x-s.cut*width)<23*scale;
                s.pan=!s.dragging;
            }
            if(Input.GetMouseButtonUp(0))s.dragging=s.pan=false;
            if(Input.GetMouseButtonDown(1))s.orbit=over;
            if(Input.GetMouseButtonUp(1))s.orbit=false;
            var delta=m-s.last;s.last=m;
            if(s.dragging)s.cut=Clamp(m.x/width,.02f,.98f);
            if(s.orbit){s.yaw+=delta.x*.24f;s.pitch=Clamp(s.pitch-delta.y*.2f,-17,89);}
            if(s.pan){
                s.target-=Quaternion.Euler(0,s.yaw,0)*new Vector3(delta.x,0,delta.y)*(.67f*s.range/height);
                s.target.x=Clamp(s.target.x,-175,175);s.target.z=Clamp(s.target.z,-165,165);
            }
            if(over)s.range=Clamp(s.range*Exp(-Input.mouseScrollDelta.y*.1f),12,425);
            s.Render();
        }
        void StudyHud(){
            var s=meshStudy;
            if(Event.current.type!=EventType.Repaint&&Event.current.type!=EventType.MouseDown)return;
            scale=Min(2.5f,Min(Screen.width/1440f,Screen.height/840f));
            W=Screen.width/scale;H=Screen.height/scale;
            label??=new GUIStyle{clipping=TextClipping.Clip,richText=false};
            mouseUI=Event.current.mousePosition/scale;hitCount=0;tip=null;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float mid=W*.5f,split=W*s.cut;
            bool both=!s.changes&&s.cut>0&&s.cut<1;
            if(both)Fill(R(split-1,0,2,H),White);
            if(!s.hidden){
                Card(R(18,15,314,64),13);
                Txt(R(36,20,282,31),"Union Square",21,White,true);
                Txt(R(36,48,282,22),s.viewIndex switch {
                    5=>"Dewey Monument",6=>"Post Street",7=>"Powell Street",8=>"Geary Street",
                    9=>"Stockton Street",10=>"Northeast palm grove",
                    11=>"Post   /   Apple Union Square",12=>"Post   /   Powell corner",
                    13=>"Powell   /   Hotel entrance",14=>"Powell   /   North wing",
                    15=>"Geary   /   East wing",16=>"Geary   /   Powell corner",
                    17=>"Stockton   /   South shops",18=>"Stockton   /   Post corner",
                    19=>"Stockton   /   Geary corner",20=>"Stockton   /   Maiden Lane",
                    21=>"Geary   /   West of Powell",_=>"San Francisco   /   3D mesh comparison"},13,Mint);
                Card(R(mid-256,15,512,61),13);
                void Mode(int i,string title,float cut){
                    if(Button(R(mid-246+i*126,24,120,42),title,!s.changes&&(i==1?both:s.cut==cut))){
                        s.changes=false;s.cut=cut;
                    }
                }
                Mode(0,"Before",1);Mode(1,"Split",.5f);Mode(2,"LUNA",0);
                if(Button(R(mid+132,24,114,42),"Movement",s.changes))s.changes=!s.changes;
                Card(R(W-323,15,305,61),13);
                if(Button(R(W-316,24,148,42),s.clarity?"Clarity on":"Clarity off",s.clarity))s.clarity=!s.clarity;
                if(Button(R(W-163,24,137,42),"Exit   Esc"))EndMeshStudy();
                if(both){
                    Fill(R(split-20,H*.5f-20,40,40),White,20);
                    Txt(R(split-18,H*.5f-18,36,36),"‹  ›",18,Soft,true,1);
                    if(split>153){Card(R(22,94,116,32),10);Txt(R(22,94,116,32),"BEFORE",13,White,true,1);}
                    if(W-split>153){Card(R(W-138,94,116,32),10);Txt(R(W-138,94,116,32),"LUNA",13,Mint,true,1);}
                }
                Card(R(mid-430,H-64,860,50),12);
                if(!s.changes){
                    void View(int i,int view,string name){
                        bool selected=s.Street==view;
                        if(selected && view>=6 && view<=9){
                            var stops=MeshStudy.Streets[view-6];
                            name+=$"  {Array.IndexOf(stops,s.viewIndex)+1}/{stops.Length} ›";
                        }
                        if(Button(R(mid-424+142*i,H-59,138,40),name,selected))s.Select(view);
                    }
                    View(0,0,"1   Square");View(1,6,"7   Post");View(2,7,"8   Powell");
                    View(3,8,"9   Geary");View(4,9,"0   Stockton");View(5,10,"T   Palms");
                }else
                Txt(R(mid-340,H-60,680,42),"Gray   Unchanged       •       Mint   5 cm       •       Amber   30 cm or rebuilt",14,White,true,1);
            }
            float creditY=s.hidden||W>1550?H-43:H-99;
            Fill(R(15,creditY,324,28),Solid(0x12212a,215),7);
            Txt(R(25,creditY,308,28),"Google Earth & Street View  ·  Imagery © Google",13,White,true);
            GUI.matrix=Matrix4x4.identity;
        }
        IEnumerator CaptureStudy(){
            var s=meshStudy;
            yield return LiveShot("comparison");
            s.hidden=true;
            for(int i=0;i<=21;i++){
                s.Preset(i);
                s.cut=1;yield return LiveShot("raw-"+i);
                s.cut=0;yield return LiveShot("clean-"+i);
            }
            s.Preset(0);s.changes=true;yield return LiveShot("displacement");
            s.changes=false;s.hidden=false;s.cut=.5f;
            EndMeshStudy();
            yield return LiveShot("back-to-city");
            Debug.Log("Union mesh comparison complete");Application.Quit();
        }
    }
}
