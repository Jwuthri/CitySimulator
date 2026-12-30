using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisSeine
    {
        readonly Mesh[] hulls=new Mesh[3],guides=new Mesh[3];
        readonly Geo foam=new();
        readonly Mesh[] pontoons=new Mesh[9];
        readonly Matrix4x4[] moorings=new Matrix4x4[9];
        Material fleet,ink;
        Mesh wake;
        internal static Color32 Tint(int line)=>C(line==Shuttle?0x57e1bc:line==Mouches?0xffb769:0x78c4ff,255);
        static float Bow(int line)=>line==Shuttle?12:line==Mouches?23:21;
        static float BeamWidth(int line)=>line==Shuttle?3.42f:line==Mouches?4.35f:4.2f;

        // Longitudinal sections, from the flat transom to the rounded stem.
        internal static Mesh Vessel(int line){
            var g=new Geo();
            bool small=line==Shuttle,terrace=line==Mouches;
            float l=Bow(line),r=BeamWidth(line),floor=small?.92f:1.15f;
            var white=C(0xf8f6ea);var metal=C(0xbacdd0);var rubber=C(0x1c3042);
            var trim=C(small?0x158782:terrace?0xd73824:0x195187);
            var pane=C(terrace?0x263e53:0x10536a,112);var light=C(0xffe5a9,255);
            float[] z={-1,-.94f,-.8f,.66f,.8f,.91f,.98f,1};
            float[] w={.75f,.95f,1,1,.92f,.73f,.41f,.14f};
            void Band(float y,float width,float top,float broad,Color32 color){
                for(int i=0;i<w.Length;i++){
                    int j=(i+1)%w.Length;
                    Vector3 P(int k,float h,float breadth)=>new(w[k]*r*breadth,h,z[k]*l);
                    if(j!=0)foreach(int side in new[]{-1,1}){
                        var a=P(i,y,width*side);var b=P(j,y,width*side);
                        var c=P(j,top,broad*side);var d=P(i,top,broad*side);
                        if(side>0)g.Quad(a,d,c,b,color);else g.Quad(a,b,c,d,color);
                    }
                    if(i==0||j==0){
                        int sign=i==0?-1:1;
                        g.Quad(P(i,y,-sign*width),P(i,y,sign*width),P(i,top,sign*broad),P(i,top,-sign*broad),color);
                    }
                    if(j!=0&&top==floor)
                        g.Quad(P(i,top,-broad),P(j,top,-broad),P(j,top,broad),P(i,top,broad),C(0xc2a887));
                }
            }
            Band(-.24f,.82f,.25f,.98f,rubber);Band(.25f,.98f,.48f,1,trim);
            Band(.48f,1,floor-.16f,1,white);Band(floor-.16f,1,floor,1.02f,rubber);
            // Side saloon and sloping multi-panel glass roof.
            float a=-l*(small?.57f:.73f),b=l*.54f,mid=(a+b)*.5f,span=b-a;
            float rail=r-.43f,roof=floor+(small?1.53f:1.85f);
            g.CappedBox(floor,mid,2*rail,.5f,span,.42f,.08f,white);
            g.CappedBox(floor+.42f,mid,2*rail+.05f,.15f,span+.05f,.43f,.04f,trim);
            g.CappedBox(floor+.55f,mid,2*rail,roof-floor-.55f,span,.43f,.04f,pane);
            for(int side=-1;side<=1;side+=2){
                float x=rail*side;
                g.Box(x,roof,mid,.14f,.14f,span,white);
                g.Box(x,roof-.12f,mid,.08f,.055f,span-.9f,light);
                for(float p=a+.48f;p<b;p+=1.72f)
                    g.Box(x,(floor+roof)*.5f,p,.13f,roof-floor,.11f,white);
                for(float p=a;p<=b;p+=4.5f)
                    g.Cylinder(new(side*(r+.02f),.35f,p),.14f,.66f,rubber);
            }
            void Rail(float x,float y,float start,float end){
                for(float p=start;p<end;p+=1.75f)g.Box(x,y+.41f,p,.068f,.82f,.068f,metal);
                g.Box(x,y+.79f,(start+end)/2,.08f,.085f,end-start,white);
                g.Box(x,y+.43f,(start+end)/2,.05f,.05f,end-start,metal);
            }
            if(!terrace){
                Vector3 Rib(int k,float p){
                    float t=(k-4)*.25f;
                    return new Vector3(rail*t,roof+(small?.85f:1.04f)*Sqrt(Max(0,1-t*t)),p);
                }
                for(int i=0;i<8;i++){
                    g.Quad(Rib(i,a),Rib(i,b),Rib(i+1,b),Rib(i+1,a),pane);
                    g.Beam(Rib(i,a),Rib(i,b),.055f,metal);
                    for(float p=a;p<=b;p+=2.32f)g.Beam(Rib(i,p),Rib(i+1,p),.105f,white);
                    g.Beam(Rib(i,b),Rib(i+1,b),.12f,white);
                    Vector3 Foot(int k,float p)=>new(Rib(k,p).x,roof,p);
                    g.Quad(Foot(i,a),Rib(i,a),Rib(i+1,a),Foot(i+1,a),pane);
                    g.Quad(Foot(i+1,b),Rib(i+1,b),Rib(i,b),Foot(i,b),pane);
                }
                g.Box(0,roof+(small?.84f:1.04f),mid,.49f,.13f,span,white);
            }else{
                g.CappedBox(roof,mid,rail*2+.34f,.28f,span+.5f,.65f,.04f,white);
                g.Box(0,roof+.29f,mid,rail*1.89f,.04f,span-.7f,C(0xad8e72));
                for(int side=-1;side<=1;side+=2)Rail(side*rail,roof+.27f,a,b);
                for(int row=0;row<18;row++){
                    float p=a+1.5f+row*1.44f;
                    for(int side=-1;side<=1;side+=2){
                        g.Box(side*2,roof+.62f,p,2.7f,.21f,.51f,trim);
                        g.Box(side*2,roof+.8f,p-.22f,2.7f,.41f,.1f,trim);
                        if((row+side)%3==0)continue;
                        float x=side*(1.06f+(row*7%5)*.48f);
                        g.Box(x,roof+1,p,.41f,.52f,.32f,C(row%3==0?0xbac7aa:0x254058));
                        g.Cylinder(new(x,roof+1.27f,p),.14f,.25f,C(0xbb8b65));
                    }
                }
            }
            // The bulwark tracks the narrowing foredeck.
            for(int side=-1;side<=1;side+=2){
                Vector3 post=default;
                for(int j=3;j<8;j++){
                    var foot=new Vector3(side*(r*w[j]-.18f),floor,z[j]*l);
                    g.Beam(foot,foot+Vector3.up*.79f,.07f,metal);
                    if(j!=3){
                        g.Beam(post+Vector3.up*.79f,foot+Vector3.up*.79f,.084f,white);
                        g.Beam(post+Vector3.up*.39f,foot+Vector3.up*.39f,.058f,metal);
                    }
                    post=foot;
                }
                g.Cylinder(new(side*r*.41f,floor,l*.86f),.17f,.36f,rubber);
                g.Cylinder(new(side*r*.41f,floor+.36f,l*.86f),.23f,.1f,metal);
                for(int j=0;j<(small?1:2);j++){
                    float xx=side*(.78f+j*1.03f);
                    g.Box(xx,floor+.36f,a-.89f,.91f,.2f,.72f,trim);
                    g.Box(xx,floor+.6f,a-.56f,.91f,.64f,.11f,white);
                }
                // Life rings beside the aft doors.
                float ringX=side*(rail+.1f);
                Vector3 Ring(float t)=>new(ringX,floor+.99f+.37f*Sin(t),a+1.07f+.37f*Cos(t));
                for(int j=0;j<16;j++)g.Beam(Ring(j*PI/8),Ring((j+1)*PI/8),.14f,j%4==0?white:C(0xff5a20));
            }
            // Pilot house, navigation lamps, open aft platform and flagstaff.
            float cabin=l*.632f,h=floor+1.45f;
            g.CappedBox(floor,cabin,3.61f,1.45f,2.79f,.4f,.06f,white);
            g.CappedBox(h,cabin,3.81f,.98f,2.91f,.43f,.05f,pane);
            g.CappedBox(h+.95f,cabin,4.15f,.23f,3.23f,.48f,.07f,white);
            g.Cylinder(new(0,h+1.16f,cabin),.32f,.39f,metal);
            for(int side=-1;side<=1;side+=2){
                Rail(side*(r-.24f),floor,-.9f*l,a);
                Rail(side*(r-.23f),floor,b,.66f*l);
                g.Box(side*1.9f,h+1,cabin,.22f,.2f,.55f,C(side==1?0x39ef8a:0xff3531,255));
                g.Box(side*1.6f,floor+.38f,-l*.843f,1.03f,.74f,.78f,white);
                g.Box(side*1.6f,floor+.78f,-l*.843f,1.06f,.13f,.8f,trim);
            }
            g.Cylinder(new(0,floor,-l*.95f),.054f,2.37f,metal);
            for(int i=0;i<3;i++)
                g.Box(.05f*i,floor+1.94f-i*.04f,-l*.95f-i*.38f,.064f,.73f,.39f,C(i==0?0x17569e:i==1?0xffffff:0xf03c38));
            var mesh=g.Bake();mesh.UploadMeshData(true);return mesh;
        }
        // The gangway span varies with the bank at each of the nine stops.
        static Mesh Pontoon(float bank){
            var g=new Geo();
            var deck=C(0xbda58b);var metal=C(0x9aadb6);var paint=C(0x126264);var light=C(0xffdc8b,255);
            g.Box(6.28f,.29f,0,4.34f,.8f,19.9f,C(0x273942));
            g.Box(6.28f,.77f,0,4.38f,.16f,19.92f,deck);
            g.Box(4.07f,.53f,0,.18f,.25f,19.74f,paint);
            for(int j=-9;j<=9;j+=3)
                g.Cylinder(new Vector3(4.02f,.21f,j),.19f,.71f,C(0x17242b));
            for(int side=-1;side<=1;side+=2){
                g.Box(6.3f,1.76f,side*9.76f,4.1f,.09f,.085f,metal);
                g.Box(8.29f,1.76f,side*5.49f,.09f,.09f,8.55f,metal);
                for(int j=0;j<5;j++)g.Box(8.29f,1.31f,side*(1.27f+j*2.12f),.08f,.91f,.08f,metal);
                g.Cylinder(new Vector3(4.56f,.8f,side*9.73f),.15f,1.1f,paint);
                g.Cylinder(new Vector3(4.56f,1.9f,side*9.73f),.14f,.17f,light);
                for(int j=0;j<2;j++)g.Box(5.43f+j*2.54f,2.02f,side*3.23f,.11f,2.36f,.11f,metal);
            }
            g.Box(6.7f,3.24f,0,3.22f,.17f,7.88f,paint);
            g.Box(5.18f,3.13f,0,.11f,.1f,7.31f,light);
            g.Box(6.42f,1.16f,-6.3f,2.1f,.63f,2.2f,paint);
            g.Box(6.42f,2.16f,-6.3f,2.1f,1.37f,2.2f,C(0x254452,112));
            g.Box(6.42f,2.9f,-6.3f,2.45f,.15f,2.52f,metal);
            var lo=new Vector3(8.2f,.85f,0);var hi=new Vector3(bank+1.5f,1.54f,0);
            var edge=Vector3.forward*1.13f;
            g.Quad(lo-edge,lo+edge,hi+edge,hi-edge,deck);
            for(int side=-1;side<=1;side+=2){
                var a=lo+side*edge;var b=hi+side*edge;
                g.Beam(a,b,.16f,metal);
                g.Beam(a+Vector3.up,b+Vector3.up,.08f,metal);
                int posts=CeilToInt((bank-6.7f)/2.7f);
                for(int i=0;i<=posts;i++){
                    var p=Vector3.Lerp(a,b,i/(float)posts);
                    g.Beam(p,p+Vector3.up,.065f,metal);
                }
            }
            var mesh=g.Bake();mesh.UploadMeshData(true);return mesh;
        }
        void InitArt(){
            ink=new Material(Resources.Load<Shader>("GuideInk"));ink.SetFloat("_Through",.04f);
            fleet=new Material(Resources.Load<Shader>("SeineFleet"));fleet.SetFloat("_Waterline",Grid.SeaLevel);
            wake=new Mesh();wake.MarkDynamic();
            var loop=routes[Shuttle];
            for(int i=0;i<pontoons.Length;i++){
                float m=loop.calls[i];
                pontoons[i]=Pontoon(loop.quay[i]);
                moorings[i]=Matrix4x4.TRS(loop.Point(m),Quaternion.LookRotation(loop.Direction(m,9.5f)),Vector3.one);
            }
            for(int i=0;i<3;i++){
                hulls[i]=Vessel(i);
                var path=routes[i].points;var geo=new Geo();
                var c=Tint(i);c.a=155;
                for(int k=1;k<path.Length;k++){
                    var a=path[k-1]+Vector3.up*.12f;var b=path[k]+Vector3.up*.12f;
                    var offset=Vector3.Cross(Vector3.up,b-a).normalized*1.05f;
                    geo.Quad(a-offset,a+offset,b+offset,b-offset,c);
                }
                guides[i]=geo.Bake();guides[i].UploadMeshData(true);
            }
        }
        void Trail(Sailing v){
            float speed=Clamp01(v.speed*.38f);
            // A short contact shadow on the surface anchors the hull to the river.
            var starboard=Vector3.Cross(Vector3.up,v.forward);
            var dark=C(0x102333,103);var clear=C(0x102333);
            for(int sign=-1;sign<=1;sign+=2){
                var edge=starboard*(sign*BeamWidth(v.line));
                var a=v.position+Vector3.up*.06f+edge*.86f-v.forward*(Bow(v.line)*.88f);
                var b=a+v.forward*(Bow(v.line)*1.57f);
                foam.Quad(a,b,b+edge*.42f,a+edge*.42f,dark,dark,clear,clear);
            }
            if(speed<.09f)return;
            for(int i=-1;i<=1;i++){
                Vector3 left=default,right=default,mid=default;
                Color32 last=default;
                var rim=C(0x9cdee1,0);
                for(int k=0;k<=40;k++){
                    float t=k/40f;
                    float ripple=Sin(k*2.7f-i*5-Time.unscaledTime*4);
                    float m=v.metres-Bow(v.line)*(i==0?.91f:.62f)-t*39*speed;
                    var side=Vector3.Cross(Vector3.up,v.course.Direction(m,9));
                    var p=v.course.Point(m)+Vector3.up*.105f+side*(i*(BeamWidth(v.line)+t*6)+.27f*ripple);
                    var w=side*((i==0?2.53f:.62f)+t*1.54f+.37f*ripple);
                    var c=C(0xe3fafa,(byte)((i==0?122:183)*speed*(1-t)*(1-t)*(.87f+.22f*ripple)));
                    if(k>0){
                        foam.Quad(left,mid,p,p-w,rim,last,c,rim);
                        foam.Quad(mid,right,p+w,p,last,rim,rim,c);
                        float u=k*1.76f+Time.unscaledTime*2.1f;
                        var peak=p+w*(.66f*Sin(u));
                        var cross=side*(.08f+.17f*(1-t));
                        var streak=v.forward*(.22f+.49f*Abs(Cos(u)));
                        var tip=C(0xf2fff9,(byte)(175*speed*(1-t)));
                        foam.Quad(peak-streak,peak-cross,peak+streak,peak+cross,rim,tip,rim,tip);
                    }
                    left=p-w;right=p+w;mid=p;last=c;
                }
            }
        }
        internal Vector4 wave;
        internal float levelOffset,waveClock;
        internal void Draw(Camera cam,Vector3 center,float distance,bool open){
            if(distance>5200)return;
            void Render(Mesh mesh,Matrix4x4 pose,Material mat)=>
                Graphics.DrawMesh(mesh,Matrix4x4.Translate(Vector3.up*levelOffset)*pose,mat,0,cam,0,null,ShadowCastingMode.Off,false);
            if(open&&lines&&distance>225)
                for(int i=0;i<3;i++)if((filter<0||filter==i)&&(selected==null||selected.line==i))
                    Render(guides[i],Matrix4x4.identity,ink);
            if(distance<1600)
                for(int i=0;i<pontoons.Length;i++)Render(pontoons[i],moorings[i],fleet);
            foam.Clear();
            foreach(var v in active){
                if((center-v.position).sqrMagnitude>Pow(distance*2.5f+450,2))continue;
                float t=wave.w>0?2*PI*(waveClock/Max(1,wave.w)-(v.position.x*wave.x+v.position.z*wave.y)/Max(6,1.56f*wave.w*wave.w)):Time.unscaledTime+v.departure;
                float motion=Clamp(wave.z*8,.31f,2.6f);
                var turn=Quaternion.LookRotation(v.forward)*Quaternion.Euler(.19f*motion*Sin(t*1.4f),0,.46f*motion*Sin(t));
                Render(hulls[v.line],Matrix4x4.TRS(v.position+Vector3.up*(.035f*motion*Sin(t)),turn,Vector3.one),fleet);
                if(distance<1150)Trail(v);
            }
            if(foam.Count==0)return;
            foam.Write(wake);Render(wake,Matrix4x4.identity,ink);
        }
        void ReleaseArt(){
            Object.Destroy(fleet);Object.Destroy(ink);Object.Destroy(wake);
            foreach(var m in pontoons)Object.Destroy(m);
            foreach(var m in hulls)Object.Destroy(m);
            foreach(var m in guides)Object.Destroy(m);
        }
    }
}
