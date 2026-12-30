using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    // Local +Z follows the inbound car. The signal faces down the approach
    // (-Z), regardless of the side the pole is mounted on.
    internal sealed class SignalArt : IDisposable
    {
        const float Reach=305, HeadHeight=5.55f, Pitch=.598f;
        static readonly Color32 Iron=C(0x33434b), Paint=C(0x172329), Silver=C(0xa2b2b4),
            Gold=C(0xf4b536), Shadow=C(0x0a141c);
        static readonly Quaternion Tilt=Quaternion.Euler(16,0,0);
        static readonly Quaternion BrakeTilt=Quaternion.Euler(23,0,0);
        readonly List<int> nearby=new List<int>(8192);
        readonly Plane[] planes=new Plane[6];
        readonly Material lights;
        readonly Batch post,boom,housing,bar,red,amber,green,brakes,blue;
        readonly Batch[] signs=new Batch[4];
        readonly Batch[] batches;
        // Allow every car to brake together. Retain each pose
        // until Draw so brake placement can match the camera-dependent model.
        readonly StreetActor[] stopped=new StreetActor[Transit.DrawCapacity+1];
        readonly StreetActor[] responding=new StreetActor[Transit.DrawCapacity+1];
        int count,responseCount;

        sealed class Batch
        {
            readonly Mesh mesh;
            readonly Material finish;
            readonly Matrix4x4[] transforms=new Matrix4x4[480];
            readonly bool cast;
            int used;
            public Batch(Mesh model,Material material,string label,bool shadows=true)
            {
                mesh=model;mesh.name=label;mesh.UploadMeshData(true);
                finish=material;cast=shadows;
            }
            public void Add(Camera camera,Matrix4x4 pose)
            {
                transforms[used++]=pose;
                if(used==transforms.Length)Flush(camera);
            }
            public void Flush(Camera camera)
            {
                if(used==0)return;
                var shadow=cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if(SystemInfo.supportsInstancing && finish.enableInstancing)
                {
                    var rp=new RenderParams(finish){camera=camera,shadowCastingMode=shadow,
                        receiveShadows=cast,lightProbeUsage=LightProbeUsage.Off,
                        motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                    Graphics.RenderMeshInstanced(rp,mesh,0,transforms,used);
                }
                else
                    for(int j=0;j<used;j++)Graphics.DrawMesh(mesh,transforms[j],finish,0,camera,0,null,shadow,cast);
                used=0;
            }
            public void Dispose(){if(mesh)Object.Destroy(mesh);}
        }

        internal SignalArt(Material material)
        {
            lights=new Material(Resources.Load<Shader>("TrafficLamps")){enableInstancing=true};
            var g=new Geo();
            g.Cylinder(new Vector3(0,-.18f,0),.226f,.34f,Iron,8,.197f);
            g.Cylinder(Vector3.up*.16f,.164f,.88f,Paint,8,.132f);
            g.Cylinder(Vector3.up*1.04f,.112f,5.75f,Iron,8,.086f);
            g.Cylinder(Vector3.up*1.01f,.154f,.108f,Silver,8);
            g.Cylinder(Vector3.up*6.77f,.115f,.092f,Silver,8,.08f);
            for(int k=0;k<2;k++)
                g.Cylinder(Vector3.up*(.36f+k*.26f),.162f,.117f,Gold,8);
            g.Box(0,1.34f,-.117f,.21f,.342f,.138f,Paint);
            g.Box(0,1.37f,-.19f,.145f,.176f,.028f,Gold);
            post=new Batch(g.Bake(),material,"Signal mast");

            g.Clear();
            // The arm spans local X = 0..1. Only this piece stretches as
            // the lane width changes. A short truss stiffens the root.
            g.Box(.5f,6.52f,0,1,.161f,.172f,Iron);
            g.Beam(new Vector3(0,5.86f,0),new Vector3(.365f,6.52f,0),.077f,Iron);
            g.Box(.995f,6.49f,0,.078f,.22f,.22f,Silver);
            boom=new Batch(g.Bake(),material,"Signal cantilever");
            g.Clear();
            Housing(g);
            housing=new Batch(g.Bake(),material,"Traffic signal");
            g.Clear();
            g.Quad(new Vector3(-.5f,0,-.144f),new Vector3(-.5f,0,.144f),
                   new Vector3(.5f,0,.144f),new Vector3(.5f,0,-.144f),C(0xfff8de));
            bar=new Batch(g.Bake(),material,"Stop bar",false);
            red=new Batch(Emitter(C(0xff1426)),lights,"Red signal",false);
            blue=new Batch(Emitter(C(0x1c77ff)),lights,"Response lights",false);
            amber=new Batch(Emitter(C(0xffad09)),lights,"Amber signal",false);
            green=new Batch(Emitter(C(0x03f788)),lights,"Green signal",false);
            brakes=new Batch(Emitter(C(0xff0417,255)),lights,"Brake lights",false);
            for(int i=1;i<=3;i++){
                g.Clear();
                g.Cylinder(Vector3.zero,.072f,2.65f,Iron,8);
                int sides=i==1?8:i==2?3:4;
                void Plate(float radius,float z,Color32 color){
                    var center=new Vector3(0,2.65f,z);
                    Vector3 Rim(int j){
                        float a=(j*2f+(i==1?.5f:i==2?1:0))*PI/sides;
                        return center+new Vector3(Sin(a),Cos(a),0)*radius;
                    }
                    for(int j=0;j<sides;j++){
                        if(z==0)g.Tri(center,Rim(j+1),Rim(j),color);
                        else g.Tri(center,Rim(j),Rim(j+1),color);
                    }
                }
                var white=C(0xfffaed);var redPaint=C(0xd63227);
                Plate(.83f,0,Silver);Plate(.83f,-.08f,i==2?redPaint:white);
                Plate(i==2?.54f:.68f,-.095f,i==1?redPaint:i==2?white:Gold);
                if(i==1){
                    // Raised STOP lettering, facing the incoming lane.
                    string[] rows={"111011101110111","100001001010101","111001001010111","001001001010100","111001001110100"};
                    for(int r=0;r<rows.Length;r++)
                    for(int col=0;col<rows[r].Length;col++)
                        if(rows[r][col]=='1')g.Box((col-7)*.071f,2.65f+(2-r)*.079f,-.11f,.072f,.08f,.02f,white);
                }
                signs[i]=new Batch(g.Bake(),material,"Junction sign");
            }
            batches=new[]{post,boom,housing,bar,red,amber,green,brakes,blue,signs[1],signs[2],signs[3]};
        }

        static void Housing(Geo g)
        {
            // Reflective edge, dark backing plate, contrasting face and
            // separate raised metal cowls over the three recessed lenses.
            g.CappedBox(-.983f,0,.822f,1.966f,.392f,.086f,.043f,Iron);
            g.Box(0,0,-.181f,.824f,2.037f,.058f,Gold);
            g.Box(0,0,-.221f,.741f,1.956f,.062f,Paint);
            g.Box(0,.64f,.204f,.201f,.736f,.19f,Iron);
            g.Box(0,-.48f,.198f,.24f,.53f,.1f,Silver);
            for(int k=-1;k<=1;k++)
            {
                var center=new Vector3(0,k*Pitch,-.273f);
                var off=k==1 ? C(0x582130):k==0 ? C(0x563c1d):C(0x10453c);
                Vector3 a=Vector3.up;
                for(int j=1;j<=12;j++)
                {
                    float theta=j*(PI/6);
                    var b=new Vector3(Sin(theta),Cos(theta),0);
                    var left=center+a*.233f;
                    var right=center+b*.233f;
                    var edgeA=center+a*.281f+Vector3.forward*.016f;
                    var edgeB=center+b*.281f+Vector3.forward*.016f;
                    g.Tri(center,left,right,off);
                    g.Quad(left,edgeA,edgeB,right,Shadow);
                    if(j<=3 || j>=10)
                    {
                        var lipA=edgeA-Vector3.forward*(.088f+.058f*a.y);
                        var lipB=edgeB-Vector3.forward*(.088f+.058f*b.y);
                        g.Quad(edgeA,lipA,lipB,edgeB,Iron);
                        g.Quad(edgeB,lipB,lipA,edgeA,Shadow);
                    }
                    a=b;
                }
            }
        }

        // Premultiplied halo and an opaque core share one oriented plane.
        // Two brake strips share one transform. Their offsets are +/- 1.
        static Mesh Emitter(Color32 tint)
        {
            bool pair=tint.a!=0;
            int n=pair?2:1;
            var points=new Vector3[n*4];var uv=new Vector2[n*4];
            var colors=new Color32[n*4];var tris=new int[n*6];
            for(int k=0;k<n;k++)
            {
                int v=k*4,i=k*6;
                float x=pair ? 2*k-1:0;
                float w=pair?.81f:.674f,h=pair?.291f:.674f;
                for(int j=0;j<4;j++)
                {
                    float u=j<2?-1:1,t=j==0||j==3?-1:1;
                    points[v+j]=new Vector3(x+w*u,t*h,0);
                    uv[v+j]=new Vector2(u,t);colors[v+j]=tint;
                }
                tris[i]=v;tris[i+1]=v+1;tris[i+2]=v+2;
                tris[i+3]=v;tris[i+4]=v+2;tris[i+5]=v+3;
            }
            return new Mesh{vertices=points,uv=uv,colors32=colors,triangles=tris};
        }

        internal void Begin()=>count=responseCount=0;
        internal void Beacon(StreetActor a){
            if(responseCount<responding.Length)responding[responseCount++]=a;
        }
        void DrawBeacons(Camera camera,float seconds){
            var eye=camera.transform.position;
            var rotation=camera.transform.rotation;
            float scale=RealRegion.Active?1+SmoothStep(0,.24f,InverseLerp(85,460,eye.y)):1;
            for(int i=0;i<responseCount;i++){
                ref var a=ref responding[i];
                if((a.Position-eye).sqrMagnitude>Reach*Reach)continue;
                // Two short pulses per side, driven by the city clock so
                // pausing the game freezes the lights along with their unit.
                int beat=FloorToInt(Repeat(seconds*1.25f+(a.Key&7)*.13f,1)*10);
                if(beat%5!=0&&beat%5!=2)continue;
                float side=beat<5?-1:1;
                bool fire=a.Response==ResponseKind.Fire;
                var right=MappedStreets.Right(a.Forward);
                var center=a.Position+scale*(Vector3.up*(fire?2.21f:a.Ambulance?2.39f:1.57f)+
                    a.Forward*(fire?1.82f:a.Ambulance?.72f:-.17f)+right*(side*.49f));
                var lamp=side<0&&!fire&&!a.Ambulance?red:blue;
                lamp.Add(camera,Matrix4x4.TRS(center,rotation,new Vector3(1.14f,.72f,1)*scale));
                var grille=a.Position+scale*(Vector3.up*.86f+a.Forward*(fire||a.Ambulance?2.693f:a.Heavy?2.74f:2.32f)-right*(side*.32f));
                lamp.Add(camera,Matrix4x4.TRS(grille,rotation,Vector3.one*(scale*.47f)));
            }
        }
        internal void Brake(StreetActor a)
        {
            if(a.Kind==StreetKind.Driver && count<stopped.Length)stopped[count++]=a;
        }

        // Width, belt height and overall length, in StreetVehicles model order.
        static readonly Vector3[] bodies={
            new Vector3(1.77f,.895f,3.86f),new Vector3(1.87f,.808f,4.39f),
            new Vector3(1.82f,.925f,4.25f),new Vector3(1.93f,1.06f,4.43f),
            new Vector3(1.81f,.934f,4.10f),new Vector3(1.87f,.874f,4.48f),
            new Vector3(2.03f,1.10f,5.32f),new Vector3(2.03f,1.05f,5.32f)
        };

        void DrawBrakes(Camera camera,Vector3 eye,float seconds)
        {
            float cityScale=RealRegion.Active ? 1+SmoothStep(0,.24f,InverseLerp(85,460,eye.y)):1;
            for(int i=0;i<count;i++)
            {
                ref StreetActor a=ref stopped[i];
                float sq=(eye-a.Position).sqrMagnitude;
                if(sq>Reach*Reach || a.Forward.sqrMagnitude<.5f)continue;
                int k=a.Ambulance?6:Clamp(a.Model,0,7);
                float scale=a.Bay==0?cityScale:1;
                float x,y,z;
                if(sq<164*164 && !a.Ambulance)
                {
                    var shape=bodies[k];
                    x=shape.x*.5f*(k>=6?.945f:.905f)*.723f;
                    y=shape.y-.176f;
                    z=shape.z*.5f+.145f;
                }
                else
                {
                    x=(k>=6?2.03f:1.79f)*.344f;
                    y=k>=6?.815f:.645f;
                    z=(k>=6?2.66f:k==0||k==2||k==4?1.93f:2.205f)+.09f;
                }
                var pos=a.Position+(Vector3.up*y-a.Forward*z)*scale;
                var rot=Quaternion.LookRotation(a.Forward)*BrakeTilt;
                if(a.Indicator!=0&&Repeat(seconds*1.43f+(a.Id&7)*.12f,1)<.52f){
                    var shift=MappedStreets.Right(a.Forward)*(a.Indicator*(x+.105f)*scale);
                    var size=new Vector3(.54f,.34f,1)*scale;
                    amber.Add(camera,Matrix4x4.TRS(pos+shift,rot,size));
                    amber.Add(camera,Matrix4x4.TRS(pos+shift+a.Forward*(2*z*scale),Quaternion.LookRotation(-a.Forward)*BrakeTilt,size));
                }
                if(a.Braking)brakes.Add(camera,Matrix4x4.TRS(pos,rot,new Vector3(x,1,1)*scale));
            }
        }

        void Head(Camera camera,Vector3 at,Quaternion rotation,float scale,Lamp phase)
        {
            var pose=Matrix4x4.TRS(at,rotation*Tilt,Vector3.one*scale);
            housing.Add(camera,pose);
            float y=phase==Lamp.Red ? Pitch:phase==Lamp.Green ? -Pitch:0;
            var lit=phase==Lamp.Red ? red:phase==Lamp.Green ? green:amber;
            var center=pose.MultiplyPoint3x4(new Vector3(0,y,-.315f));
            pose.m03=center.x;pose.m13=center.y;pose.m23=center.z;
            lit.Add(camera,pose);
        }

        // Arms belonging to a node are contiguous. A skew approach can
        // put a normal curb position inside the cross street. Prefer the
        // clearer sidewalk without moving the signal away from its lane.
        static float Clearance(JunctionNetwork network,int index,Vector3 offset)
        {
            var arms=network.Arms;
            int id=arms[index].id;
            float room=float.MaxValue;
            for(int step=-1;step<=1;step+=2)
            for(int i=index+step;(uint)i<(uint)arms.Count && arms[i].id==id;i+=step)
            {
                var other=arms[i];
                float lateral=offset.x*other.approach.z-offset.z*other.approach.x;
                room=Min(room,Abs(lateral)-other.halfWidth);
            }
            return room;
        }

        // A post may be mounted across a skew intersection. Use its actual
        // foot both for drawing and for the pedestrian obstacle index.
        internal static Vector3 Post(JunctionNetwork network,int index,out int mount)
        {
            var arm=network.Arms[index];
            var dir=arm.approach;
            int side=arm.side<0?-1:1;
            var root=arm.center-dir*arm.stop+dir*.39f;
            var offset=new Vector3(dir.z,0,-dir.x)*(side*(arm.halfWidth+(arm.mapped?.34f:.56f)));
            mount=side;
            if(arm.mapped){
                float clear=Clearance(network,index,root+offset-arm.center);
                if(clear<.24f&&Clearance(network,index,root-offset-arm.center)>clear)mount=-side;
            }
            return mount==side?root+offset:root-offset;
        }

        internal void Draw(Camera camera,JunctionNetwork network,float seconds)
        {
            var eye=camera.transform.position;
            if(eye.y>Reach+12)return;
            DrawBrakes(camera,eye,seconds);
            DrawBeacons(camera,seconds);
            nearby.Clear();
            if(network!=null)network.Nearby(eye,Reach+20,nearby);
            if(nearby.Count!=0)GeometryUtility.CalculateFrustumPlanes(camera,planes);
            for(int i=0;i<nearby.Count;i++)
            {
                var arm=network.Arms[nearby[i]];
                var dir=arm.approach;
                var stop=arm.center-dir*arm.stop;
                float sq=(stop-eye).sqrMagnitude;
                if(sq>Reach*Reach || !GeometryUtility.TestPlanesAABB(planes,
                    new Bounds(stop+Vector3.up*3.35f,new Vector3(17,7.3f,17))))continue;

                var right=new Vector3(dir.z,0,-dir.x);
                var rotation=Quaternion.LookRotation(dir);
                int side=arm.side<0 ? -1:1;
                float half=arm.halfWidth;
                float lane=arm.oneWay && half<3 ? 0:Min(1.92f,half*.5f);
                float curb=half+(arm.mapped?.34f:.56f);
                var foot=Post(network,nearby[i],out int mount);
                if(arm.sign!=RoadSign.Lights){
                    signs[(int)arm.sign].Add(camera,Matrix4x4.TRS(foot,rotation,Vector3.one));
                    continue;
                }
                bool dual=arm.oneWay && half>=3;
                post.Add(camera,Matrix4x4.TRS(foot,rotation,Vector3.one));
                float reach=dual || mount!=side ? curb+lane:curb-lane;
                var turn=mount>0 ? Quaternion.LookRotation(-dir):rotation;
                boom.Add(camera,Matrix4x4.TRS(foot,turn,new Vector3(reach,1,1)));
                Lamp phase=arm.Light(seconds);
                var overhead=stop+dir*.03f+Vector3.up*HeadHeight;
                Head(camera,overhead+right*(side*lane),rotation,1,phase);
                if(arm.program!=null&&(arm.program.turns&(1<<arm.direction))!=0)
                    Head(camera,overhead+right*(side*lane-.73f),rotation,.82f,arm.Movement(seconds,true));
                if(dual)Head(camera,overhead-right*(side*lane),rotation,1,phase);
                if(arm.mapped)
                {
                    float width=arm.oneWay?half*2:half;
                    var center=stop+Vector3.up*.025f;
                    if(!arm.oneWay)center+=right*(side*half*.5f);
                    bar.Add(camera,Matrix4x4.TRS(center,rotation,new Vector3(width-.39f,1,1)));
                }
            }
            foreach(var batch in batches)batch.Flush(camera);
        }

        public void Dispose()
        {
            foreach(var batch in batches)batch.Dispose();
            if(lights)Object.Destroy(lights);
        }
    }
}
