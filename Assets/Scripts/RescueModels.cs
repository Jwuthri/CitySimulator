using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.RescueHardware;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Same 21 joints and two-weight envelopes as ResidentRig. The hands
        // and boots follow world targets instead of a repeating walk clip.
        sealed class RescuePose
        {
            readonly Vector4[] rows=new Vector4[63];
            MaterialPropertyBlock block;
            Matrix4x4 body,world;
            StreetModels.Model model;
            Mesh bearer;

            // The bag and right hand in the field medic scan form one surface.
            // Slice the free side on the sagittal plane, then reflect it and
            // remap left joints to right. Keep the original on-duty mesh intact.
            static Mesh FreeHands(Mesh source){
                var positions=source.vertices;var normals=source.normals;var uv=source.uv;
                var joints=new List<Vector4>();source.GetUVs(1,joints);
                var triangles=source.triangles;
                var p=new List<Vector3>();var n=new List<Vector3>();
                var tex=new List<Vector2>();var weights=new List<Vector4>();
                var indices=new List<int>();var edges=new Dictionary<(int,int),int>();
                const float mid=-.043f;
                int Vertex(int a,int b){
                    if(edges.TryGetValue((a,b),out int index))return index;
                    int start=p.Count;
                    float t=a==b?0:InverseLerp(positions[a].x,positions[b].x,mid);
                    Vector3 v=Vector3.Lerp(positions[a],positions[b],t);
                    v.x=a==b?v.x-mid:0;
                    Vector3 normal=Vector3.Lerp(normals[a],normals[b],t).normalized;
                    var skin=joints[a];
                    if(a!=b && v.y>.6f && v.y<.98f)skin=Vector4.zero;
                    var st=Vector2.Lerp(uv[a],uv[b],t);
                    p.Add(v);n.Add(normal);tex.Add(st);weights.Add(skin);
                    v.x=-v.x;normal.x=-normal.x;
                    if(skin.x>=5 && skin.x<13)skin.x+=8;
                    if(skin.y>=5 && skin.y<13)skin.y+=8;
                    p.Add(v);n.Add(normal);tex.Add(st);weights.Add(skin);
                    edges.Add((a,b),start);return start;
                }
                System.Span<int> face=stackalloc int[4];
                for(int i=0;i<triangles.Length;i+=3){
                    if(joints[triangles[i]].w>0)continue;
                    int count=0;
                    for(int j=0;j<3;j++){
                        int a=triangles[i+j],b=triangles[i+(j+1)%3];
                        bool left=positions[a].x<mid;
                        if(left)face[count++]=Vertex(a,a);
                        if(left!=(positions[b].x<mid))face[count++]=left?Vertex(a,b):Vertex(b,a);
                    }
                    for(int j=2;j<count;j++){
                        indices.Add(face[0]);indices.Add(face[j-1]);indices.Add(face[j]);
                        indices.Add(face[0]+1);indices.Add(face[j]+1);indices.Add(face[j-1]+1);
                    }
                }
                var mesh=new Mesh{name="Stretcher bearer"};
                mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,tex);mesh.SetUVs(1,weights);
                mesh.SetTriangles(indices,0);mesh.RecalculateTangents();mesh.bounds=source.bounds;
                mesh.UploadMeshData(true);return mesh;
            }
            public void Release(){if(bearer)Object.Destroy(bearer);}

            float h;
            int uniform;
            public Vector3 Torso(Vector3 local)=>world.MultiplyPoint3x4(body.MultiplyPoint3x4(local));

            void Set(int bone,Matrix4x4 m){
                for(int i=0;i<3;i++)rows[bone*3+i]=m.GetRow(i);
            }
            static Matrix4x4 Map(Vector3 from,Vector3 to,Quaternion rotation)=>
                Matrix4x4.TRS(to,rotation,Vector3.one)*Matrix4x4.Translate(-from);
            public void Begin(StreetModels.Model source,int role,Vector3 origin,Quaternion facing,
                              float sink=0,float lean=0,float scale=1){
                model=source;uniform=role;h=model.material.GetFloat("_Height");
                world=Matrix4x4.TRS(origin,facing,Vector3.one*scale);
                var pivot=new Vector3(0,.516f,-.022f)*h;
                body=Map(pivot,pivot-Vector3.up*sink,Quaternion.Euler(lean,0,0));
                for(int i=0;i<21;i++)Set(i,body);
            }

            // Solve the bend in a pole-defined plane. Stop just short of
            // full extension to prevent an elbow flipping through the sleeve.
            void Limb(int b,Vector3 root,Vector3 middle,Vector3 tip,Vector3 goal,Vector3 pole,bool arm){
                var a=body.MultiplyPoint3x4(root);
                var d=world.inverse.MultiplyPoint3x4(goal)-a;
                float l=(middle-root).magnitude,r=(tip-middle).magnitude;
                float length=Clamp(d.magnitude,Abs(l-r)+.005f,l+r-.003f);
                var axis=d.normalized;
                float along=(length*length+l*l-r*r)/(2*length);
                var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
                var joint=a+axis*along+bend*Sqrt(Max(0,l*l-along*along));
                var end=a+axis*length;
                var upper=Quaternion.FromToRotation(middle-root,joint-a);
                var lower=Quaternion.FromToRotation(tip-middle,end-joint);
                Set(b,Map(root,a,upper));
                Set(b+1,Map(middle,joint,lower));
                if(arm)Set(b+2,Map(middle,joint,lower));
                else {
                    var foot=Matrix4x4.Translate(end-tip);
                    Set(b+2,foot);Set(b+3,foot);
                }
            }
            // Keep the pelvis as the support point while the spine leans,
            // the legs fold, and the head turns independently.
            public void Supported(StreetModels.Model source,Vector3 hip,Quaternion facing,float scale,float lean,float turn){
                float height=source.material.GetFloat("_Height");
                var pivot=new Vector3(0,.516f,-.022f)*height;
                Begin(source,3,hip-facing*pivot*scale,facing,0,lean,scale);
                var neck=new Vector3(0,.859f,0)*h;
                var head=body*Map(neck,neck,Quaternion.Euler(lean*.22f,turn,-turn*.21f));
                Set(3,head);Set(4,head);
            }
            public void FoldLeg(int s,float thigh,float shin,float spread){
                int b=s<0?9:17;
                var hip=new Vector3(s*.055f,.516f,-.022f)*h;
                var knee=new Vector3(s*.071f,.274f,-.014f)*h;
                var ankle=new Vector3(s*.078f,.063f,-.019f)*h;
                var upper=Map(hip,hip,Quaternion.Euler(-thigh,0,s*spread));
                var lower=Map(knee,upper.MultiplyPoint3x4(knee),Quaternion.Euler(-shin,0,s*spread*.34f));
                var boot=Map(ankle,lower.MultiplyPoint3x4(ankle),Quaternion.Euler(-shin*.75f,0,0));
                Set(b,upper);Set(b+1,lower);Set(b+2,boot);Set(b+3,boot);
            }
            public void Hand(int s,Vector3 grip){
                float x=s*(uniform==2?.173f:uniform==1||uniform==5?.166f:.142f);
                Limb(s<0?6:14,new Vector3(x*.78f,.804f,-.019f)*h,
                    new Vector3(x,.625f,-.032f)*h,new Vector3(x,.461f,.006f)*h,
                    grip,new Vector3(.66f*s,-1,-.68f),true);
            }
            public void Foot(int s,Vector3 sole){
                Limb(s<0?9:17,new Vector3(s*.055f,.516f,-.022f)*h,
                    new Vector3(s*.071f,.274f,-.014f)*h,new Vector3(s*.078f,.063f,-.019f)*h,
                    sole+world.MultiplyVector(Vector3.up*(.063f*h)),new Vector3(s*.31f,0,1),false);
            }
            public void Draw(Camera cam,int resident=0){
                block??=new MaterialPropertyBlock();
                block.SetVector("_Stride",resident==0?new Vector4(0,0,1,0):StreetModels.Dress(new Vector4(0,0,1,0),resident));
                block.SetFloat("_RescuePose",uniform);
                // A responder between the camera and the ambulance is part
                // of the tracked action. Do not fade their limbs like scenery.
                block.SetVector(followRay,Vector4.zero);
                block.SetVectorArray("_RescueRows",rows);
                if(uniform==2&&!bearer)bearer=FreeHands(model.near);
                Graphics.DrawMesh(uniform==2?bearer:model.near,world,model.ForDetail(uniform!=2),0,cam,0,block);
            }
        }

        readonly RescuePose rescuePose=new();
        MaterialPropertyBlock rescueEquipment;
        void DrawRescueEquipment(Mesh mesh){
            rescueEquipment??=new MaterialPropertyBlock();
            rescueEquipment.SetVector(followRay,Vector4.zero);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,view.material,0,cam,0,rescueEquipment);
        }

        void Responder(Geo g,bool fire,Vector3 feet,Vector3 face,float stride,float sink,float lean,
                       Vector3 left,Vector3 right,float spread=0,bool partner=false,
                       Vector3? leftBoot=null,Vector3? rightBoot=null,bool ladder=false){
            if(face.sqrMagnitude<.1f)face=Vector3.forward;
            var rotation=Quaternion.LookRotation(face);
            var p=rescuePose;
            p.Begin(view.streetLibrary[fire||partner?79:84],fire?1:partner?5:2,feet,rotation,sink,lean);
            for(int s=-1;s<=1;s+=2){
                float step=s*stride;
                var sole=s<0?leftBoot:rightBoot;
                p.Foot(s,sole??(feet+rotation*new Vector3(s*(.133f+.055f*spread),
                    Max(0,step)*.124f,step*.265f+s*.18f*spread)));
                p.Hand(s,s<0?left:right);
            }
            p.Draw(cam);
            if(!fire)return;

            var black=C(0x161f2c);var gold=C(0xffb322,19);var tape=C(0xfff3ab,50);
            var up=Vector3.up;
            // Rolled helmet brim, crown ribs, rear neck guard and front badge.
            var head=p.Torso(new Vector3(0,1.674f,-.022f));
            g.Cylinder(head-up*.07f,.139f,.095f,black,20,.149f);
            g.Cylinder(head,.18f,.019f,black,24,.176f);
            g.Cylinder(head+up*.019f,.176f,.016f,gold,24,.14f);
            g.Cylinder(head+up*.035f,.141f,.073f,gold,20,.123f);
            g.Cylinder(head+up*.108f,.123f,.04f,gold,20,.081f);
            g.Cylinder(head+up*.148f,.081f,.016f,gold,20,.035f);
            g.Cylinder(head+up*.047f,.14f,.017f,tape,20,.136f);
            Tube(g,head+face*.11f+up*.079f,head+face*.141f+up*.079f,.042f,black);
            Tube(g,head+face*.141f+up*.079f,head+face*.144f+up*.079f,.029f,tape);
            // The ladder rescuer wears a low-profile rescue harness.
            if(ladder){
                for(int s=-1;s<=1;s+=2){
                    var shoulder=p.Torso(new Vector3(s*.135f,1.487f,-.063f));
                    Tube(g,shoulder,p.Torso(new Vector3(s*.147f,1.025f,-.162f)),.035f,black);
                    Tube(g,shoulder,p.Torso(new Vector3(s*.118f,1.25f,.132f)),.032f,black);
                }
                return;
            }
            // Air cylinder with valve, webbing and regulator line.
            Vector3 Tank(float y)=>p.Torso(new Vector3(0,y,-.261f));
            Tube(g,Tank(.978f),Tank(1.46f),.099f,C(0xe3e4d7),16);
            Tube(g,Tank(1.46f),Tank(1.51f),.099f,C(0xb9c2c7),16,.058f);
            Tube(g,Tank(.929f),Tank(.99f),.053f,black,16,.10f);
            for(int s=-1;s<=1;s+=2){
                float y=1.23f+s*.142f;
                Tube(g,Tank(y),Tank(y+.046f),.103f,black);
                var shoulder=p.Torso(new Vector3(s*.118f,1.48f,-.042f));
                Tube(g,Tank(1.392f),shoulder,.036f,black);
                var buckle=p.Torso(new Vector3(s*.1f,1.32f,.122f));
                Tube(g,shoulder,buckle,.034f,black);
                Tube(g,buckle,p.Torso(new Vector3(s*.144f,1,.076f)),.03f,black);
            }
        }
    }

    internal static class RescueHardware
    {
        public static void Tube(Geo g,Vector3 a,Vector3 b,float radius,Color32 finish,int sides=10,float end=-1){
            if(end<0)end=radius;
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            var y=Vector3.Cross(axis,x);
            var lo=a+x*radius;var hi=b+x*end;
            for(int j=1;j<=sides;j++){
                float angle=j*(2*PI/sides);
                var n=x*Cos(angle)+y*Sin(angle);
                var next=a+n*radius;var cap=b+n*end;
                g.Quad(lo,next,cap,hi,finish);
                g.Tri(a,next,lo,finish);g.Tri(b,hi,cap,finish);
                lo=next;hi=cap;
            }
        }
    }
}
