using UnityEngine;
using static Haven.Geo;
using Line=Haven.ParisTransit.Line;

namespace Haven
{
    // Representative formations. The timetable identifies the service and
    // its route, but does not specify which physical set has been assigned.
    internal static class ParisRollingStock
    {
        static readonly Color32 White=C(0xe3ecec),Silver=C(0xbacbd1),Glass=C(0x193246,4),
            Rubber=C(0x1a252e),Steel=C(0x485c69),Headlight=C(0xfff4cd,234),Led=C(0xffb54c,210);

        internal static (int cars,float pitch) Formation(Line l)=>l.mode switch{
            ParisTransit.Bus=>(1,12f),
            ParisTransit.Rer=>(8,23f),
            ParisTransit.Tram when l.TramTrain=>(3,14f),
            ParisTransit.Tram when l.name=="T5"=>(3,8.33f),
            ParisTransit.Tram when l.name=="T2"=>(10,6.5f),
            ParisTransit.Tram when l.name is "T1" or "T7" or "T8"=>(5,6.6f),
            ParisTransit.Tram=>(7,6.35f),
            ParisTransit.Transilien when l.name is "H" or "J" or "K" or "L" or "P"=>(8,14.1f),
            ParisTransit.Transilien=>(6,18.6f),
            ParisTransit.Tgv=>(10,20f),
            ParisTransit.Ter=>(6,18.6f),
            ParisTransit.Intercites=>(9,24.8f),
            ParisTransit.Eurostar=>(10,20f),
            _=>(l.name is "3B" or "7B"?3:5,15f)
        };

        // New IDFM shapes already follow the individual tracks in each direction.
        internal static float TrackOffset(Line l)=>l.mode switch{
            ParisTransit.Rer=>-1.9f, ParisTransit.Metro=>1.57f, >=ParisTransit.Tgv=>-1.85f, _=>0f
        };

        internal static void Track(Geo g,Line line,Vector3 a,Vector3 b,Vector3 dir){
            var normal=MappedStreets.Right(dir);
            void Strip(float offset,float halfWidth,Color32 color){
                var edge=normal*halfWidth;
                var x=a+normal*offset-dir*.09f;
                var y=b+normal*offset+dir*.09f;
                g.Quad(x-edge,x+edge,y+edge,y-edge,color);
            }
            bool guided=line.name is "T5" or "T6";
            if(line.Mainline){
                a+=normal*TrackOffset(line);
                b+=normal*TrackOffset(line);
            }
            for(int side=-1;side<=1;side+=2){
                Strip(side*.72f,.14f,C(0x263542,214));
                if(!guided)Strip(side*.72f,.058f,C(0xd1dbe1,230));
            }
            if(guided)Strip(0,.061f,C(0xe6eff3,244));
        }
        internal static void Build(Geo g,Line line,bool cab){
            if(line.Mainline&&line.mode!=ParisTransit.Ter){
                Express(g,line,cab);
                return;
            }
            bool tram=line.mode==ParisTransit.Tram;
            float pitch=Formation(line).pitch;
            bool upper=!tram&&pitch>16;
            float w=tram?2.45f:3.01f,top=tram?3.12f:upper?4.37f:3.81f;
            float len=pitch-.21f,end=len*.5f;
            var paint=C(line.colour);
            var blue=C(0x59acd2);
            float sill=tram?1.09f:upper?.92f:1.52f;
            // Continuous glass band, flush doors, tapered cab and roof equipment.
            g.CappedBox(.29f,0,w,.68f,len,.31f,.07f,Steel);
            g.CappedBox(.48f,0,w+.04f,top-.58f,len,.35f,.12f,White);
            g.CappedBox(.52f,0,w+.06f,.26f,len+.04f,.36f,.03f,paint);
            g.CappedBox(sill,0,w+.07f,top-sill-.35f,len+.06f,.38f,.045f,Glass);
            g.CappedBox(top-.34f,0,w+.10f,.25f,len+.08f,.38f,.045f,paint);
            g.CappedBox(top-.16f,0,w+.02f,.22f,len,.33f,.09f,Silver);
            if(upper)g.CappedBox(2.18f,0,w+.09f,.53f,len+.08f,.4f,.05f,blue);
            for(int side=-1;side<=1;side+=2){
                float x=side*(w*.5f+.05f);
                int windows=Mathf.Max(2,Mathf.RoundToInt((len-1.2f)/1.36f));
                for(int i=1;i<windows;i++)
                    g.Box(x,(top-.35f+sill)*.5f,Mathf.Lerp(.6f-end,end-.6f,(float)i/windows),.04f,top-.35f-sill,.10f,Rubber);
                int doors=len<10?1:2;
                for(int i=0;i<doors;i++){
                    float door=doors==1?(cab?-.65f:0):(i==0?-1:1)*end*.61f;
                    float h=tram?2.28f:2.54f;
                    g.Box(x+side*.026f,.54f+h*.5f,door,.06f,h,1.41f,Rubber);
                    for(int leaf=-1;leaf<=1;leaf+=2){
                        float z=door+leaf*.34f;
                        g.Box(x+side*.067f,.54f+h*.5f,z,.05f,h-.034f,.65f,tram?White:blue);
                        g.Box(x+side*.10f,.84f+h*.5f,z,.02f,h*.52f,.49f,Glass);
                        g.Box(x+side*.103f,.76f,z,.024f,.23f,.64f,paint);
                    }
                }
                float bogie=(end-.98f)*side;
                g.Box(0,.29f,bogie,w-.34f,.50f,1.44f,Rubber);
                g.Box(0,top+.13f,bogie*.67f,w*.62f,.20f,tram?1.32f:2.5f,Steel);
                for(int vent=-3;vent<=3;vent++)
                    g.Box(0,top+.25f,bogie*.67f+vent*(tram?.153f:.29f),w*.51f,.045f,.067f,Silver);
            }
            g.Box(0,top*.5f,-end-.12f,w-.31f,top-.69f,.40f,Rubber);
            if(cab){
                g.Box(0,1.01f,end+.036f,w-.57f,.76f,.12f,paint);
                g.Box(0,top-.65f,end+.04f,w-.66f,.42f,.085f,Rubber);
                g.Box(0,top-.64f,end+.092f,w*.38f,.087f,.028f,Led);
                for(int side=-1;side<=1;side+=2){
                    var bottom=new Vector3(side*(w*.5f-.34f),1.43f,end+.092f);
                    var apex=new Vector3(bottom.x*.87f,top-.81f,end+.08f);
                    g.Beam(bottom,apex,.091f,White);
                    g.Box(bottom.x,1.01f,end+.115f,.33f,.117f,.093f,Headlight);
                }
                g.Box(0,.48f,end+.08f,w*.64f,.24f,.17f,Steel);
                // Folded collector and contact head on each powered end.
                float roof=top+.31f;
                g.Box(0,roof,0,1.02f,.10f,1.04f,Steel);
                for(int side=-1;side<=1;side+=2){
                    var elbow=new Vector3(side*.32f,roof+.55f,-.74f);
                    g.Beam(new Vector3(side*.4f,roof,.4f),elbow,.069f,Rubber);
                    g.Beam(elbow,new Vector3(side*.21f,roof+.99f,.45f),.061f,Steel);
                }
                g.Box(0,roof+1,.45f,1.61f,.085f,.14f,Rubber);
            }
        }

        // A dedicated power car with a lofted cab, a recessed windscreen and
        // a tapered skirt. Passenger vehicles have a separate window layout.
        static void Express(Geo g,Line line,bool cab){
            bool channel=line.mode==ParisTransit.Eurostar,ic=line.mode==ParisTransit.Intercites;
            bool duplex=!channel&&!ic;
            var livery=channel?C(0x1b3055):line.name=="OUIGO"?C(0x04b4dc):ic?C(0x455768):C(0xe4e9ea);
            var accent=channel?C(0xffcf21):line.name=="OUIGO"?C(0xf54190):ic?C(0xe26846):C(0xb62249);
            float end=Formation(line).pitch*.5f-.14f;
            float top=cab?3.92f:duplex?4.24f:3.81f;
            float nose=cab?(ic?2.35f:channel?6.8f:5.6f):0;
            float len=2*end-nose,z=-nose*.5f;
            g.CappedBox(.45f,z,2.93f,top-.45f,len,.21f,.31f,livery);
            g.CappedBox(.23f,z,2.68f,.49f,len,.22f,.13f,Steel);
            g.CappedBox(top-.08f,z,2.18f,.14f,len-.32f,.24f,.07f,Silver);
            g.Box(0,1.98f,-end-.15f,2.34f,3.12f,.34f,Rubber);
            for(int s=-1;s<=1;s+=2){
                g.Box(0,.30f,z+(len*.5f-1.65f)*s,2.40f,.52f,2.32f,Rubber);
                g.Box(s*1.47f,.86f,z,.055f,.24f,len-.38f,accent);
                g.Box(s*1.47f,top-.46f,z,.04f,.12f,len-.40f,channel?accent:Steel);
                if(cab){
                    g.Box(s*1.47f,2.35f,z-.9f,.045f,1.47f,len*.58f,Steel);
                    for(int j=-12;j<=12;j++)
                        g.Box(s*1.5f,2.35f,z-.9f+j*len*.022f,.042f,1.35f,.059f,Silver);
                    g.Box(s*1.48f,2.62f,end-nose-1.16f,.045f,1.02f,1.69f,Glass);
                }else{
                    for(int deck=0;deck<(duplex?2:1);deck++){
                        float y=duplex?1.51f+deck*1.54f:2.26f;
                        g.Box(s*1.47f,y,0,.052f,1.02f,len-3.91f,Glass);
                        int panes=ic?12:10;
                        for(int j=1;j<panes;j++)
                            g.Box(s*1.506f,y,(len-3.9f)*((float)j/panes-.5f),.034f,1.06f,.15f,livery);
                    }
                    for(int k=-1;k<=1;k+=2){
                        float door=k*(end-1.14f);
                        g.Box(s*1.48f,1.91f,door,.06f,2.46f,1.16f,accent);
                        g.Box(s*1.52f,2.31f,door,.03f,.92f,.62f,Glass);
                    }
                }
            }
            if(!cab)return;
            for(int s=-1;s<=1;s+=2){
                var elbow=new Vector3(s*.38f,top+.82f,-end+2.9f);
                g.Beam(new Vector3(s*.46f,top,-end+5.6f),elbow,.101f,Steel);
                g.Beam(elbow,new Vector3(s*.31f,top+1.21f,-end+4.84f),.094f,Rubber);
            }
            g.Box(0,top+1.21f,-end+4.84f,1.8f,.095f,.15f,Steel);
            // Cross sections run clockwise when viewed from behind.
            Vector3[] previous=null;
            void Slice(float t,float w,float h,float baseY,bool windscreen=false){
                float front=end-nose*(1-t);
                Vector3 At(float x,float y)=>new(x*w,Mathf.Lerp(baseY,h,y),front);
                var ring=new[]{At(-.77f,0),At(.77f,0),At(1,.16f),At(1,.62f),
                    At(.86f,.88f),At(.64f,1),At(-.64f,1),At(-.86f,.88f),At(-1,.62f),At(-1,.16f)};
                if(previous!=null)for(int i=0;i<ring.Length;i++){
                    int j=(i+1)%ring.Length;
                    Color32 paint=i==0?Steel:i==1||i==9?accent:windscreen&&i>=3&&i<=7?Glass:
                        channel&&t>.6f?accent:livery;
                    g.Quad(previous[i],previous[j],ring[j],ring[i],paint);
                }
                if(t==1)for(int i=0;i<ring.Length;i++)
                    g.Tri(At(0,.5f),ring[i],ring[(i+1)%ring.Length],Steel);
                previous=ring;
            }
            Slice(0,1.49f,top,.29f);
            Slice(.18f,1.48f,3.83f,.29f);
            Slice(.47f,1.40f,ic?3.45f:2.82f,.31f,true);
            Slice(.62f,1.32f,ic?3.15f:2.26f,.34f,true);
            Slice(.88f,1.10f,ic?2.66f:1.64f,.41f);
            Slice(1,.79f,ic?2.38f:1.36f,.53f);
            for(int s=-1;s<=1;s+=2)
                g.Box(s*.52f,ic?1.69f:1.07f,end+.019f,.33f,.117f,.074f,Headlight);
        }
    }
}
