using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed class EventView : IDisposable
    {
        const int Ball=32, Fans=33, Guests=49, Batch=500;
        readonly Mesh[] meshes=new Mesh[Guests+8];
        readonly Matrix4x4[][] poses=new Matrix4x4[Guests+8][];
        readonly int[] counts=new int[Guests+8];
        RenderParams draw;
        Matrix4x4 root;
        static readonly int[] Kits={0xe63835,0x2582ed,0xffd534,0x242333,0xfaf4e5,0xf48422,0x26a594,0xeeeeea};
        static readonly int[] Faces={0xe0a06c,0x954d35,0xfac38c,0x663d2b};

        readonly Vector3[] seats=new Vector3[3920];
        internal EventView(){
            int count=0;
            for(int seat=0;seat<7;seat++)for(int row=0;row<12;row++)for(int bay=0;bay<48;bay++){
                if(bay%6==1&&(row==6||row==7))continue;
                float r=8+row*.72f+(row>=6?1:0)+.33f;
                float h=1.75f+row*.55f+(row>=6?1.25f:0);
                seats[count++]=Vector3.Lerp(Lot.Bowl(bay,r,h),Lot.Bowl(bay+1,r,h),(seat+1.5f)/8);
            }
            for(int m=0;m<meshes.Length;m++){
                poses[m]=new Matrix4x4[Batch];
                if(m>=Guests)continue;
                var g=new Geo();
                if(m==Ball){
                    g.Blob(Vector3.zero,Vector3.one*.29f,C(0xfff9df),7);
                    g.Box(0,.23f,0,.18f,.08f,.18f,C(0x141c2a));
                }else if(m<Fans)Runner(g,m/8,m%8);
                else{
                    int k=(m-Fans)%8;
                    bool cheer=m>=Fans+8;
                    var shirt=C(Kits[k]);
                    g.Box(0,.46f,0,.4f,.56f,.27f,shirt);
                    g.Box(0,.87f,0,.26f,.27f,.24f,C(Faces[k%4]));
                    g.Box(0,1,0,.28f,.1f,.26f,C(0x362a29));
                    g.Box(0,.16f,.12f,.38f,.2f,.54f,C(0x263551));
                    if(cheer)for(int side=-1;side<=1;side+=2)
                        g.Beam(new Vector3(.16f*side,.63f,0),new Vector3(.34f*side,1.21f,.08f),.12f,shirt);
                }
                meshes[m]=g.Bake();
            }
        }
        static void Runner(Geo g,int team,int phase){
            var shirt=C(Kits[team]);var skin=C(Faces[(phase/8+team)%4]);
            var shorts=C(team==0?0xfff8ed:0x192642);
            float stride=Sin(phase*PI/4);
            g.Box(0,1.2f,.04f,.48f,.63f,.32f,shirt);
            g.Box(0,.91f,0,.46f,.24f,.34f,shorts);
            g.Box(0,1.69f,.07f,.29f,.33f,.29f,skin);
            g.Box(0,1.84f,.05f,.31f,.12f,.32f,C(0x322322));
            for(int s=-1;s<=1;s+=2){
                float step=s*stride;
                var hip=new Vector3(s*.13f,.92f,0);
                var knee=new Vector3(s*.14f,.54f,.11f+.18f*step);
                var foot=new Vector3(s*.14f,.12f+.2f*Max(0,-step),.31f*step);
                g.Beam(hip,knee,.195f,shorts);g.Beam(knee,foot,.14f,shirt);
                g.Box(foot.x,foot.y,foot.z+.065f,.17f,.15f,.31f,C(0x161c23));
                var elbow=new Vector3(.32f*s,1.16f,-.18f*step);
                g.Beam(new Vector3(.23f*s,1.47f,0),elbow,.155f,shirt);
                g.Beam(elbow,new Vector3(.3f*s,1.03f,.21f-.24f*step),.12f,skin);
            }
        }
        public void Dispose(){
            for(int i=0;i<Guests;i++)UnityEngine.Object.Destroy(meshes[i]);
        }
        void Flush(int i){
            if(counts[i]==0)return;
            if(SystemInfo.supportsInstancing&&draw.material.enableInstancing)
                Graphics.RenderMeshInstanced(draw,meshes[i],0,poses[i],counts[i]);
            else for(int j=0;j<counts[i];j++)Graphics.DrawMesh(meshes[i],poses[i][j],draw.material,0,draw.camera);
            counts[i]=0;
        }
        void Put(int i,Vector3 p,Vector3 face,float scale=1){
            if(counts[i]==Batch)Flush(i);
            face.y=0;
            poses[i][counts[i]++]=root*Matrix4x4.TRS(p,face.sqrMagnitude<.00001f?Quaternion.identity:Quaternion.LookRotation(face),Vector3.one*scale);
        }
        internal void Render(VenueEvent e,Tile t,int yaw,Camera camera,Material material,Mesh[] people,float minute){
            draw=new RenderParams(material){camera=camera,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,
                lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            var center=Footprint.At(e.lot,t).Center;
            bool sideways=yaw%180!=0;
            int w=sideways?t.Depth:t.Width,d=sideways?t.Width:t.Depth;
            if(e.Football&&w<d){yaw+=90;(w,d)=(d,w);}
            float sx=w*16f/(e.Football?80:e.design==6?32:48),sz=d*16f/(e.Football?64:32);
            root=Matrix4x4.TRS(center,Quaternion.Euler(0,yaw,0),new Vector3(sx,Clamp(Sqrt(sx*sz),.48f,1.3f),sz));

            float wave=e.Wave(minute);
            bool leaving=minute>=e.End;
            int crowd=e.Football?0:Min(e.Visitors,RoundToInt(wave*Min(e.Football?156:48,e.Visitors*.4f)));
            float seconds=minute*60;
            int frame=FloorToInt(seconds*14);
            for(int k=0;k<8;k++)meshes[Guests+k]=people[TransitModels.PersonDetail+k*TransitModels.WalkFrames+(frame+3*k)%TransitModels.WalkFrames];
            if(e.Football)Pitch(e,minute);
            for(int i=0;i<crowd;i++){
                uint hash=Hash((uint)(i+e.lot));
                float side=i%2==0?1:-1;
                // Evenly spaced groups with a little jitter prevent clumps at the gate.
                float progress=Repeat(seconds*(e.Football ? .028f : .05f)+i*.381966f+(hash%31)*.00032f,1);
                if(leaving)progress=1-progress;
                float span=e.Football?39:e.design==6?15:23;
                float entry=e.Football?29.4f:e.design==8?9:10;
                float lane=e.Football?32.6f:16.2f;
                float gate=side*(.55f+(hash>>16)%6*(e.Football?1.45f:.72f));
                float x=Lerp(span*side,gate,progress/.81f);
                float z=-Lerp(lane+(hash>>9)%6*.48f,entry,(progress-.81f)/.19f);
                float y=e.design==8?Lerp(.15f,1.7f,InverseLerp(-15.5f,-12.5f,z)):.16f;
                Put(Guests+(int)(hash%8),new Vector3(x,y,z),(progress<.81f?Vector3.left*side:Vector3.forward)*(leaving?-1:1),.96f);
            }
            for(int i=0;i<meshes.Length;i++)Flush(i);
        }

        void Pitch(VenueEvent e,float minute){
            var match=new Football(e,minute);
            float seconds=minute*60;
            int inside=e.Inside(minute);
            // A coprime stride fills the bowl across sections, leaving the stair aisles clear.
            for(int j=0;j<e.supporters.Count;j++){
                var fan=e.supporters[j];
                if(minute<fan.arrive||minute>=fan.leave)continue;
                int slot=e.SeatAt(j);
                int bay=slot%48;
                var p=seats[slot];
                int k=(int)(Hash((uint)fan.id)%8);
                if(k>4&&p.z>0)k=0;
                if(k>4&&p.z<0)k=1;
                bool cheering=match.goal||((FloorToInt(seconds*.48f)+bay*2+k)%33==0);
                if(cheering)p.y+=.17f+.11f*Sin(seconds*6+j);
                Put(Fans+k+(cheering?8:0),p,-p,.91f);
            }
            // Supporters move between portals and rows during admission and exit.
            bool exit=minute>=e.End;
            int walking=Min(inside,RoundToInt(e.Wave(minute)*Min(66,e.attendance*.055f)));
            for(int i=0;i<walking;i++){
                int bay=2*(i%24);
                float step=Repeat(seconds*.075f+i*.618f,1);
                if(exit)step=1-step;
                bool upper=(i/3)%2==0;
                float r=upper?13.38f+step*4.18f:12.25f-step*4.18f;
                float y=upper?6.3f+step*2.75f:4.5f-step*2.75f;
                var p=Vector3.Lerp(Lot.Bowl(bay,r,y),Lot.Bowl(bay+1,r,y),.055f);
                Put(Guests+i%8,p,upper==exit?-p:p,.76f);
            }
            if(!match.playing)return;
            var ball=match.Ball();
            for(int n=0;n<22;n++){
                Vector3 p=match.Player(n);
                var forward=match.Heading(n);
                if(forward.sqrMagnitude<.012f)forward=ball-p;
                int kit=n%11==0?2:n/11;
                Put(kit*8+(FloorToInt(seconds*10)+n*3)%8,p+Vector3.up*.31f,forward);
            }
            Put(24+FloorToInt(seconds*9)%8,new Vector3(ball.x*.44f,.31f,ball.z*.42f-4),ball+Vector3.forward*4);
            Put(Ball,ball+Vector3.up*.61f,Vector3.forward);
        }
    }
}
