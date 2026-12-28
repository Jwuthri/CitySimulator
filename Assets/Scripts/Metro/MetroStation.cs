using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.MetroLanding;

namespace Haven
{
    static class MetroStation
    {
        static readonly Color32 Iron=C(0x234549),Jade=C(0x407266),Stone=C(0xcabfa6),Rim=C(0xf6ebce),
            Slate=C(0x344755),Dark=C(0x162738),Safety=C(0xe9ae32,53),Light=C(0xfff4ce,219),
            Zinc=C(0x91a8ac),Glass=C(0x6da4a8,84),Wood=C(0xb36c3e);

        internal static void Build(Geo g,MetroSurface surface,MetroProfile profile,int stop,int line,bool local,Color32 paint,Tile[] tiles)
        {
            var glass=surface?.glass;
            int last=profile.landings.Length/2-1;
            string code=local?MetroNetwork.Name(line).Replace("Local ","L").ToUpperInvariant():"S"+(line+1);
            paint.a=22;
            for(int i=0;i<2;i++){
                var dir=Quaternion.Euler(0,g.yaw,0)*Vector3.forward;
                ref var side=ref profile.landings[stop*2+i];
                if(!profile.Elevated(stop)){
                    float edge=!local?3.34f:stop==0||stop==last?1.69f:3.74f;
                    side=new MetroLanding(g.origin,dir,edge,tiles);
                }
                if(glass!=null){glass.origin=g.origin;glass.yaw=g.yaw;}
                Deck(g,side,paint,stop,last);
                if(side.facing!=0){
                    g.origin=side.At(.116f,0,side.shift);
                    Flight(g,side,paint,code);
                    g.origin=side.origin;
                }
                if(side.High&&!float.IsNaN(side.lift))Lift(g,side,paint);
                MetroDisplay.Board(g,paint,code,stop,i==0?last:0);
                if(glass!=null){
                    Canopy(g,glass,side.edge,paint);
                    var spill=surface.spill;spill.origin=g.origin;spill.yaw=g.yaw;
                    for(int j=-4;j<4;j++)
                        MetroSurface.Pool(spill,new Vector3(side.edge+1,.846f,2.16f+4.32f*j),1.05f,3.17f,64);
                    if(side.facing!=0)
                        MetroSurface.Pool(spill,new Vector3(6.55f,side.Street+.077f,side.shift-side.facing*8.36f),1.38f,2.42f,113);
                }
                g.yaw+=180;
            }
            g.yaw-=360;
        }

        static void Deck(Geo g,MetroLanding s,Color32 paint,int stop,int last)
        {
            // Narrow walking strip beside the stairwell. The opening in the
            // outer slab stays clear all the way down to street level.
            float x=s.edge;
            void Slab(float a,float b,float z,float d){
                float m=(a+b)*.5f;
                g.Box(m,-.015f,z,b-a,1.31f,d,Slate);
                g.Box(m,.7f,z,b-a,.19f,d,C(0xcabfa6,66));
                g.Box(m,-.79f,z,b-a,.27f,d,Iron);
            }
            Slab(x,5.66f,0,36);
            if(s.facing==0)Slab(5.66f,7.4f,0,36);
            else for(int e=-1;e<=1;e+=2)
                Slab(5.66f,7.4f,(e*(18+Run)+s.shift)*.5f,18-Run-e*s.shift);
            g.Box(x+.14f,.811f,0,.27f,.03f,36,Safety);
            g.Box(x+.36f,.804f,0,.066f,.022f,36,Rim);
            g.Box(7.34f,.04f,0,.17f,1.56f,36,Jade);
            g.Box(7.41f,.55f,0,.12f,.17f,36,paint);
            for(int k=-17;k<=17;k++){
                g.Box(x+.14f,.831f,k,.12f,.017f,.14f,k%3==0?Light:Rim);
                if(k%2==0)g.Box((x+5.48f)*.5f,.797f,k,5.46f-x,.009f,.023f,C(0x898679));
            }
            for(int j=0;j<3;j++)g.Box(7.36f,1.04f+j*.44f,0,.071f,.077f,36,Iron);
            // Backlit station strip. The current station has a larger white ring.
            g.Box(7.18f,2.83f,11.84f,.15f,1.12f,5.26f,Dark);
            g.Box(7.08f,2.9f,11.84f,.053f,.082f,4.59f,paint);
            g.Box(7.44f,2.83f,11.84f,.16f,.91f,5.26f,Dark);
            MetroDisplay.Text(g,new Vector3(7.54f,2.83f,11.84f),Vector3.forward,.084f,"EXIT  >",Rim);
            for(int i=0;i<=last;i++){
                float z=14.1f-4.52f*i/last;
                float r=i==stop?.26f:.125f;
                g.Box(7.04f,2.9f,z,.052f,r,r,i==stop?Light:Rim);
                if(i==stop)g.Box(7,2.9f,z,.04f,.131f,.131f,paint);
            }
            for(int sign=-1;sign<=1;sign+=2){
                float z=sign*12.1f;
                if(s.High&&Abs(s.lift-z)<3.4f||s.facing!=0&&Abs(s.shift-z)<9.55f)continue;
                for(int j=-1;j<=1;j++){
                    g.Box(6.69f+.17f*j,1.268f,z,.148f,.095f,3.41f,Wood);
                    g.Box(6.99f,1.625f+.153f*j,z,.081f,.124f,3.41f,Wood);
                }
                for(int j=-1;j<=1;j+=2)g.Box(6.8f,1.28f,z+j*1.23f,.21f,.96f,.112f,Iron);
            }
            for(int j=-4;j<=4;j++){
                float z=j*4.32f;
                g.Box(7.34f,2.28f,z,.16f,3.07f,.18f,Iron);
                g.Box(7.34f,1.11f,z,.23f,.64f,.29f,Jade);
                g.Box(7.34f,3.58f,z,.3f,.26f,.34f,Rim);
                if(!s.High)g.Box(6.81f,3.79f,z,1.26f,.124f,.18f,Light);
            }
        }

        // Shallow glazed vaults on slender enamelled cantilever trusses.
        static void Canopy(Geo g,Geo glass,float edge,Color32 paint)
        {
            float a=Max(3.42f,edge-.08f),b=7.45f;
            Vector3 Roof(int i,float z)=>new Vector3(Lerp(a,b,i*.25f),3.86f+.64f*Sin(PI*i*.25f),z);
            for(int i=0;i<=4;i++){
                var start=Roof(i,-17.51f);var end=Roof(i,17.51f);
                g.Beam(start,end,i==0||i==4?.17f:.082f,Jade);
                if(i<4)glass.Quad(start,end,Roof(i+1,17.51f),Roof(i+1,-17.51f),Glass);
            }
            for(int j=-4;j<=4;j++){
                float z=j*4.32f;
                for(int i=0;i<4;i++)g.Beam(Roof(i,z),Roof(i+1,z),.121f,Iron);
                g.Beam(Roof(0,z),Roof(4,z),.112f,Jade);
                g.Beam(new Vector3(7.34f,2.99f,z),Roof(2,z),.116f,Jade);
                g.Beam(Roof(0,z),Roof(1,z),.14f,Iron);
                for(int k=1;k<=3;k++)
                    g.Beam(Roof(k,z),new Vector3(Roof(k-1,z).x,3.86f,z),.061f,Iron);
                if(j<4)g.Box(a+.43f,3.77f,z+2.16f,.099f,.09f,3.62f,Light);
            }
            for(int i=-7;i<=7;i++){
                float z=i*2.16f;
                g.Beam(Roof(0,z),Roof(2,z),.064f,Jade);
                g.Beam(Roof(2,z),Roof(4,z),.064f,Jade);
            }
            g.Box(a,3.745f,0,.151f,.19f,35.1f,paint);
            g.Box(b,3.76f,0,.154f,.19f,35.09f,Rim);
        }

        static void Flight(Geo g,MetroLanding s,Color32 paint,string line)
        {
            int dir=s.facing;
            float baseY=s.Street;
            Vector3 On(float x,float t,float height=0)=>new Vector3(x,Lerp(baseY,MetroLanding.Floor,t)+height,(2*t-1)*dir*Run);
            const int count=42;
            float rise=(MetroLanding.Floor-baseY)/count;
            for(int i=0;i<count;i++){
                var p=On(Stairs-.116f,(i+.5f)/count);
                g.Box(p.x,p.y-.136f,p.z,.86f,.27f,Run*2/count+.008f,Zinc);
                g.Box(p.x,p.y+.003f,p.z-dir*Sign(rise)*.121f,.83f,.014f,.034f,Rim);
            }
            // The moving tread mesh sits above a continuous steel stringer.
            for(int j=0;j<3;j++){
                float x=5.54f+j*.91f;
                g.Beam(On(x,0,-.19f),On(x,1,-.19f),.19f,Iron);
                g.Beam(On(x,0,.93f),On(x,1,.93f),.095f,Dark);
                g.Beam(On(x,0,.76f),On(x,1,.76f),.046f,Light);
                for(int i=0;i<=8;i++)g.Beam(On(x,i/8f),On(x,i/8f,.94f),.062f,Iron);
            }
            for(int j=0;j<5;j++)g.Beam(On(5.7f+j*.38f,0,-.46f),On(5.7f+j*.38f,1,-.46f),.39f,Slate);
            for(int i=0;i<2;i++){
                float x=(i==0?Stairs:Escalator)-.116f;
                g.Box(x,baseY-.034f,-dir*(Run+1.46f),.91f,.085f,3.02f,Stone);
            }
            // Keep the path down the centre of each fare gate unobstructed.
            for(int j=0;j<3;j++){
                float x=5.54f+j*.91f,z=-dir*8.06f;
                g.Box(x,baseY+.52f,z,.205f,1.06f,1.18f,Zinc);
                g.Box(x,baseY+1.07f,z,.231f,.13f,1.19f,Dark);
                g.Box(x,baseY+1.144f,z-dir*.31f,.16f,.034f,.21f,paint);
                g.Box(x,baseY+.83f,z-dir*.603f,.172f,.105f,.04f,j==1?C(0x53ffba,119):Light);
                if(j!=1)g.Box(x,baseY+1.46f,z,.109f,2.9f,.119f,Jade);
            }
            g.Box(6.45f,baseY+2.72f,-dir*8.06f,2.08f,.61f,.26f,Dark);
            g.Box(6.45f,baseY+2.39f,-dir*8.06f,2.09f,.077f,.24f,Light);
            MetroDisplay.Text(g,new Vector3(6.45f,baseY+2.71f,-dir*8.21f),Vector3.right*dir,.062f,line+" >",Light);
            // Guard the open stairwell, including the high end of the cut.
            g.Box(5.54f,1.85f,0,.081f,.097f,2*Run,Iron);
            g.Box(5.54f,1.39f,0,.059f,.054f,2*Run,Zinc);
            for(int j=-3;j<=3;j++)g.Box(5.54f,1.29f,j*2.13f,.069f,1.16f,.075f,Iron);
            if(s.High){
                g.Box(6.45f,1.85f,-dir*Run,1.85f,.086f,.087f,Iron);
                g.Box(6.45f,1.37f,-dir*Run,1.85f,.066f,.062f,Iron);
            }
        }

        static void Lift(Geo g,MetroLanding s,Color32 paint)
        {
            float z=s.lift,x=6.55f,h=MetroProfile.Deck;
            g.Box(x,1.68f-h*.5f,z,1.77f,h+3.29f,2.44f,C(0x395a6a));
            for(int j=0;j<6;j++)g.Box(x,-h+.51f+j*1.86f,z,1.86f,.13f,2.48f,Jade);
            g.Box(x,3.38f,z,1.88f,.21f,2.53f,Rim);
            for(int level=0;level<2;level++){
                float y=level==0?s.Street:MetroLanding.Floor;
                g.Box(x,y+1.15f,z-1.241f,1.43f,2.3f,.068f,Zinc);
                g.Box(x,y+1.15f,z-1.285f,.022f,2.3f,.045f,Iron);
                g.Box(x,y+2.39f,z-1.25f,1.39f,.091f,.09f,Light);
            }
            for(int face=-1;face<=1;face+=2){
                g.Box(x,3.73f-h,z+face*1.25f,1.52f,1.41f,.14f,paint);
                MetroArt.Letter(g,new Vector3(x,3.73f-h,z+face*1.39f),.415f,Light);
            }
        }
    }
}
