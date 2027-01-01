using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Street elevations for Place Vendôme. No photo textures or scanned assets.
    // A face is indexed by the first vertex of a clockwise edge in Paris 5.city.
    internal static partial class Vendome
    {
        internal static bool Baseline;
        internal readonly struct Opening {
            internal readonly float centre,width;
            internal readonly char kind;
            internal Opening(float centre,float width,char kind){
                this.centre=centre;this.width=width;this.kind=kind;
            }
        }
        internal readonly struct Front {
            internal readonly int end;
            internal readonly Opening[] survey;
            internal Front(int edge,int end,char style,string shop,params Opening[] survey){
                this.edge=edge;this.end=end;this.style=style;this.shop=shop;
                this.survey=survey;bays=survey.Length;
            }
            internal readonly int edge,bays;
            internal readonly char style;
            internal readonly string shop;
            internal Front(int edge,int bays,char style,string shop=null){
                this.edge=edge;end=-1;survey=null;this.bays=bays;this.style=style;this.shop=shop;
            }
        }
        internal sealed class Site {
            internal readonly float eave;
            internal readonly int vertices;
            internal readonly Vector3 start;
            internal readonly Front[] fronts;
            internal Site(float x,float z,int count,float h,params Front[] faces){
                start=new Vector3(4335+x,0,5030+z);vertices=count;eave=h;fronts=faces;
            }
        }
        // P is the classical order, F a five-bay pediment, N the north bevel.
        // S is a side-street shop house and M the later office frontage.
        static readonly Dictionary<int,Site> sites=new(){
            // Rue de la Paix and Place Vendôme
            [391035939]=new(63.84f,70.58f,4,16.6f,new Front(0,4,'P',"BOUCHERON"),new Front(1,3,'S',"CHARVET")),
            [988636120]=new(69.34f,41.51f,14,16.6f,new Front(1,5,'P',"BOUCHERON"),new Front(0,5,'P',"BOUCHERON"),new Front(4,2,'S')),
            [606069557]=new(85.45f,16.76f,53,16.6f,new Front(3,4,'P',"VAN CLEEF"),new Front(0,4,'N',"BLANCPAIN"),new Front(5,7,'S',"ECOLE"),new Front(14,4,'S')),
            [979546473]=new(79.95f,2.22f,13,16.6f,new Front(1,1,'P'),new Front(0,3,'P',"CHANEL")),
            [949584387]=new(71.30f,-11.14f,8,16.6f,new Front(0,4,'P',"CHANEL")),
            [838714443]=new(85.05f,-20.57f,4,16.6f,new Front(2,4,'P',"PIAGET")),
            [388605527]=new(50.09f,-41.39f,6,16.6f,new Front(0,5,'F',"CHAUMET")),
            [140255141]=new(25.73f,-79.50f,29,16.6f,new Front(1,11,'P',"CHAUMET")),
            [684242053]=new(6.48f,-83.03f,25,16.6f,new Front(0,5,'F',"DIOR")),
            [234243554]=new(6.48f,-83.03f,5,16.6f,new Front(4,5,'P',"BREGUET")),
            [391833900]=new(-9.63f,-72.43f,4,16.6f,new Front(3,3,'P',"LOUIS VUITTON")),
            [578182568]=new(-23.38f,-63.00f,6,16.6f,new Front(0,1,'P'),new Front(5,5,'P',"LOUIS VUITTON")),
            [792726990]=new(-26.52f,-107.00f,12,16.6f,new Front(3,5,'P',"LOUIS VUITTON"),new Front(2,4,'S',"GUERLAIN"),new Front(0,2,'S')),
            [51787980]=new(-26.52f,-107.00f,3,16.6f,new Front(2,2,'S',"GUERLAIN")),
            [1010649833]=new(-19.85f,-112.53f,5,16.6f,new Front(4,2,'S')),
            [708251604]=new(-3.74f,-125.47f,14,17.1f,new Front(0,4,'S',"EX NIHILO")),
            [523018628]=new(19.44f,-143.93f,20,18.8f,new Front(0,8,'S',"POMELLATO")),
            [591295040]=new(30.84f,-152.97f,14,15.6f,new Front(0,4,'S')),
            [819064356]=new(42.62f,-162.40f,18,16.2f,new Front(0,4,'S',"BURMA")),
            [595412427]=new(57.16f,-156.11f,16,17.4f,new Front(1,3,'S',"DJULA")),
            [61942452]=new(74.05f,-181.65f,6,20.4f,new Front(0,7,'S')),
            [968475424]=new(77.59f,-173.79f,13,17.7f,new Front(11,5,'S',"OBILIS")),
            [882993467]=new(104.31f,-209.94f,10,18.6f,new Front(0,5,'S',"DIPTYQUE"),new Front(9,8,'S',"GRANADO")),
            // Rue du Marché Saint-Honoré and the market square
            [341746803]=new(119.23f,-174.58f,4,18.1f,new Front(0,3,'S')),
            [46731631]=new(127.49f,-154.93f,14,17.1f,new Front(0,6,'S',"ABRAXAS")),
            [1032970713]=new(133.77f,-140.00f,8,18.5f,new Front(0,4,'S',"PHARMACIE")),
            [587909901]=new(137.31f,-130.97f,10,16.2f,new Front(0,3,'S')),
            [496405422]=new(142.42f,-119.18f,14,16.8f,new Front(0,4,'S')),
            [173559090]=new(145.17f,-112.50f,11,17.7f,new Front(0,2,'S')),
            [1068297786]=new(132.99f,-99.54f,8,17.7f,new Front(0,4,'S'),new Front(1,2,'S')),
            [410151901]=new(125.13f,-96.39f,9,17.2f,new Front(0,2,'S')),
            [694898149]=new(109.41f,-81.07f,16,18.8f,new Front(1,2,'S'),new Front(2,2,'S',"WILD")),
            [723476759]=new(102.34f,-50.82f,8,17.4f,new Front(2,5,'M')),
            [348158485]=new(61.48f,-24.10f,16,15.7f,new Front(5,5,'S')),
            [283367222]=new(140.45f,-37.07f,7,17.2f,new Front(0,4,'S')),
            [830612780]=new(148.70f,-17.82f,7,16.5f,new Front(0,6,'S')),
            [665830683]=new(146.34f,15.97f,10,18.1f,new Front(0,4,'S',"SOLEBOX"),new Front(1,4,'S')),
            [169662331]=new(134.56f,19.90f,8,16.6f,new Front(0,3,'S')),
            // Impasse Gomboust and Rue Danielle Casanova
            [407737020]=new(188.38f,43.87f,5,18.3f,new Front(0,5,'S'),new Front(2,7,'S',"SIENA"),new Front(3,5,'S')),
            [844380331]=new(175.02f,48.58f,15,16.9f,new Front(0,4,'S'),new Front(2,4,'S')),
            [745213696]=new(161.67f,52.90f,15,15.5f,new Front(0,4,'S',"IMMERSION"),new Front(2,4,'S')),
            [264880688]=new(134.56f,62.33f,15,16.8f,new Front(0,8,'S',"CAFE NUANCES"),new Front(2,7,'S',"INAVOUE")),
            [570242613]=new(118.84f,67.83f,23,16.1f,new Front(0,5,'S',"NINA"),new Front(3,2,'S')),
            [766620142]=new(79.95f,-167.50f,4,14.2f),
            [177722916]=new(97.23f,-20.17f,4,9.5f),
            [350153172]=new(88.59f,-22.92f,4,10.2f),
            [906381926]=new(88.20f,-22.53f,7,12.5f),
        };
        // Surveyed stone plaza and short approaches, in the local axes of
        // the square. Leave the pedestrian apron clear of generic avenue rows.
        internal static bool PavedSquare(Vector3 p){
            float x=p.x-4335,z=p.z-5030;
            if(Abs(x)>100||Abs(z)>110)return false;
            float cross=.835f*x-.55f*z,along=.55f*x+.835f*z;
            return cross>=-59&&cross<=62&&along>=-66&&along<=74 ||
                cross>=-11&&cross<=16&&along>=-103&&along<=109;
        }
        internal static Site Lookup(MapFeature f){
            if(Baseline||!sites.TryGetValue(f.seed,out var site)||f.points.Length!=site.vertices||
               (f.points[0]-site.start).sqrMagnitude>.01f)return null;
            return site;
        }

        // Some street edges have sub-metre steps from the map survey. Keep a
        // continuous plane behind the trim without changing the source lot.
        static Vector3[] VendomeEnvelope(MapFeature f){
            var p=f.points;
            (int start,int end) run=f.seed switch{
                606069557 or 684242053 => (0,3),
                979546473 => (1,4),
                792726990 => (3,6),
                1035538631 => (3,5),
                760381083 => (19,22),
                88198367 => (1,4),
                170191630 => (1,3),
                1063787649 => (1,3),
                _ => (0,0)
            };
            if(run.end==0)return p;
            var copy=(Vector3[])p.Clone();
            var delta=p[run.end]-p[run.start];
            float span=delta.sqrMagnitude;
            for(int i=run.start+1;i<run.end;i++){
                float t=Vector3.Dot(p[i]-p[run.start],delta)/span;
                copy[i]=p[run.start]+Clamp01(t)*delta;
            }
            return copy;
        }

        // Preserve the original lots, courtyards and selection surfaces. The
        // sloped shell shares corners even at the square's angled pavilions.
        internal static void Draw(Geo g,MapFeature f,Site site,int lod){
            var p=VendomeEnvelope(f);
            float h=site.eave;
            var wall=C(f.seed%3==0?0xd3c3ab:f.seed%3==1?0xe4d4b9:0xdccbb0);
            var roof=C(0x485363,48);
            int end=f.rings.Length>1?f.rings[1]:p.Length;
            var ridge=new Vector3[p.Length];
            for(int r=0;r<Max(1,f.rings.Length);r++){
                int lo=r==0?0:f.rings[r],hi=r+1<f.rings.Length?f.rings[r+1]:p.Length;
                for(int j=lo;j<hi;j++){
                    int prev=j==lo?hi-1:j-1,next=j+1==hi?lo:j+1;
                    var a=(p[j]-p[prev]).normalized;
                    var b=(p[next]-p[j]).normalized;
                    var inward=Vector3.Cross(Vector3.up,a+b);
                    ridge[j]=p[j]+Vector3.ClampMagnitude(inward*(1.28f/Max(.25f,1+Vector3.Dot(a,b))),1.85f)
                        +Vector3.up*(h+3.82f);
                }
                for(int j=lo;j<hi;j++){
                    int next=j+1==hi?lo:j+1;
                    var a=p[next];var b=p[j];var u=a+Vector3.up*h;var v=b+Vector3.up*h;
                    // Two overlapping cadastral parts share this street wall
                    // with the taller hôtel in front of them.
                    if(!((f.seed==906381926&&j==1)||(f.seed==348158485&&j==2)))
                        g.Quad(a,u,v,b,r>0?C(0xc5bcae,4):wall);
                    g.Quad(u,ridge[next],ridge[j],v,roof);
                }
            }
            for(int j=0;j<f.triangles.Length;j+=3){
                var a=ridge[f.triangles[j]];var b=ridge[f.triangles[j+1]];var c=ridge[f.triangles[j+2]];
                if(Vector3.Cross(b-a,c-a).y>0)g.Tri(a,b,c,roof);else g.Tri(a,c,b,roof);
            }
            if(lod==2)return;
            foreach(var face in site.fronts){
                int next=face.end>=0?face.end:(face.edge+1)%end;
                // Join the survey's tiny offsets in the long corner returns.
                if(face.style=='N'||f.seed==684242053)next=3;
                if(f.seed==792726990&&face.edge==3)next=6;
                if(f.seed==979546473&&face.edge==1)next=4;
                var a=p[next];var b=p[face.edge];
                if((b-a).sqrMagnitude<1)continue;
                new Elevation(g,a,b,h,wall,lod==0,f.seed).Build(face);
            }
        }

        sealed class Elevation
        {
            readonly Geo g;
            readonly Vector3 origin,right,front;
            readonly float length,yaw,h,scale;
            readonly bool fine;
            readonly Color32 wall;
            readonly int seed;
            static readonly Color32 trim=C(0xf3e5cc),cream=C(0xe9d9bd),shade=C(0x96866f),iron=C(0x262829),
                gold=C(0xc29a54),slate=C(0x414951),glass=C(0x40525b),dark=C(0x171c23),linen=C(0xf6efde);
            internal Elevation(Geo geo,Vector3 a,Vector3 b,float eave,Color32 stone,bool detail,int id){
                g=geo;origin=a;length=(b-a).magnitude;right=(b-a)/length;
                front=Vector3.Cross(Vector3.up,right);yaw=Atan2(-right.z,right.x)*Rad2Deg;
                wall=stone;fine=detail;seed=id;
                scale=sites[id].fronts.Length>0&&sites[id].fronts[0].survey!=null?eave/16.6f:1;
                h=eave/scale;
            }
            float Height(float y)=>y+Min(h,y)*(scale-1);
            Vector3 P(float x,float y,float d)=>origin+right*x+Vector3.up*Height(y)+front*d;
            void Panel(float x,float y,float w,float t,float d,Color32 c){
                float a=x-w/2,b=x+w/2;
                g.Quad(P(a,y,d),P(a,y+t,d),P(b,y+t,d),P(b,y,d),c);
            }
            void Box(float x,float y,float w,float t,float d,float depth,Color32 c)=>
                g.Box(P(x,y+t/2,d),new Vector3(w,Height(y+t)-Height(y),depth),c,yaw);
            void Course(float y,float t,float depth,Color32 c)=>Box(length/2,y,length+.04f,t,depth/2,depth,c);
            // All curved trim is emitted as strips, keeping small details cheap.
            void Curve(float x,float y,float rx,float ry,float d,float w,Color32 c,float start=0,float stop=PI,int n=12){
                Vector3 A(float angle,float delta)=>P(x+(rx+delta)*Cos(angle),y+(ry+delta)*Sin(angle),d);
                for(int i=0;i<n;i++){
                    float a=Lerp(start,stop,i/(float)n),b=Lerp(start,stop,(i+1f)/n);
                    g.Quad(A(b,0),A(b,w),A(a,w),A(a,0),c);
                }
            }
            void Rail(float x,float y,float width,float depth,bool gilt){
                Panel(x,y,width,.066f,depth,iron);
                Box(x,y+.83f,width,.065f,depth,.085f,iron);
                if(!fine)return;
                Panel(x,y+.69f,width,.04f,depth,iron);
                int count=Max(4,RoundToInt(width/.155f));
                for(int j=0;j<=count;j++)
                    Panel(x-width*.5f+width*j/count,y,.033f,.86f,depth,iron);
                if(!gilt)return;
                for(int j=-1;j<=1;j++){
                    float cx=x+width*.305f*j;
                    Curve(cx,y+.393f,.198f,.26f,depth+.012f,.034f,j==0?gold:iron,0,PI*2,12);
                    if(j==0)Panel(cx,y+.31f,.075f,.17f,depth+.014f,gold);
                }
            }
            void Window(float x,float y,float w,float t,float d,int key,bool formal){
                Panel(x,y-.08f,w+.19f,t+.2f,d,shade);
                var pane=(key%5) switch{0=>C(0x334653,133),1=>C(0x637581),2=>C(0x475257),3=>C(0x32404b),_=>C(0x4b5c64,112)};
                Panel(x,y,w,t,d+.025f,pane);
                if(!fine){
                    Panel(x,y,.075f,t,d+.06f,cream);
                    Panel(x,y+t*.7f,w,.065f,d+.06f,cream);return;
                }
                // Vary the curtains independently of the stone bay spacing.
                if(key%4==1||key%7==3){
                    for(int side=-1;side<=1;side+=2){
                        float a=x+side*w*.46f;
                        float b=a-side*w*.25f,c=a-side*w*.09f;
                        g.Quad(P(Min(a,c),y,d+.035f),P(Min(a,b),y+t,d+.035f),
                            P(Max(a,b),y+t,d+.035f),P(Max(a,c),y,d+.035f),C(0x9d9788));
                    }
                }
                for(int j=-1;j<=1;j+=2){
                    Box(x+j*(w*.5f+.1f),y-.045f,.17f,t+.21f,d+.068f,.165f,cream);
                    Panel(x+j*(w*.5f-.035f),y,.07f,t,d+.05f,trim);
                    if(formal)Panel(x+j*(w*.5f+.155f),y,.026f,t+.08f,d+.157f,trim);
                }
                Panel(x,y,.075f,t,d+.067f,cream);
                int rows=t>3?5:3;
                for(int j=1;j<rows;j++)Panel(x,y+t*j/rows,w,j==rows-1?.071f:.036f,d+.06f,cream);
                Box(x,y-.13f,w+.50f,.15f,d+.084f,.32f,trim);
                Box(x,y+t+.055f,w+.4f,.17f,d+.064f,.20f,cream);
                if(formal){
                    Box(x,y+t+.24f,w+.59f,.10f,d+.12f,.32f,trim);
                    Panel(x,y+t+.01f,w+.25f,.044f,d+.17f,shade);
                }
            }
            void Bullseye(float x){
                float y=h+1.17f;
                Box(x,h+.04f,1.35f,1.21f,-.36f,1,cream);
                for(int j=0;j<16;j++){
                    float a=j*PI/8,b=(j+1)*PI/8;
                    g.Tri(P(x,y,.16f),P(x+.5f*Cos(b),y+.74f*Sin(b),.16f),
                        P(x+.5f*Cos(a),y+.74f*Sin(a),.16f),glass);
                }
                Curve(x,y,.49f,.73f,.17f,.22f,cream,0,2*PI,16);
                Curve(x,y,.70f,.94f,.19f,.085f,trim,0,2*PI,16);
                Panel(x,y-.72f,.066f,1.44f,.2f,cream);
                Panel(x,y-.035f,.97f,.07f,.2f,cream);
                Box(x,h+.12f,1.89f,.16f,.13f,.38f,trim);
            }
            void Dormer(float x,float bay,bool ornate){
                float y=h+.21f,w=Min(1.16f,.43f*bay);
                Box(x,y,w+.44f,1.97f,-.47f,1.12f,cream);
                Window(x,y+.14f,w,1.54f,.105f,seed, false);
                Curve(x,y+1.92f,w*.5f+.07f,.29f,.18f,.16f,trim);
                if(!fine)return;
                Curve(x,y+1.92f,w*.5f+.23f,.45f,.21f,.08f,slate);
                Box(x,y+1.91f,w+.61f,.09f,.05f,.47f,trim);
                if(ornate)for(int j=-1;j<=1;j+=2){
                    float a=x+j*(w*.5f+.28f);
                    Curve(a,y+.42f,.13f,.13f,.12f,.062f,trim,0,PI*2,9);
                    g.Beam(P(a,y+.48f,.06f),P(a-j*.19f,y+1.65f,.06f),.12f,cream);
                }
            }
            void Cornice(){
                Course(h-.74f,.16f,.25f,shade);Course(h-.58f,.27f,.36f,cream);
                Course(h-.29f,.22f,.55f,trim);Course(h-.055f,.09f,.61f,slate);
                if(fine)for(float x=.28f;x<length;x+=.48f)Box(x,h-.53f,.2f,.23f,.39f,.17f,trim);
            }
            void Pediment(bool measured){
                float mid=length*.5f;
                float half=measured?Min(mid,6.65f):mid;
                if(measured&&seed==88198367){
                    g.Beam(P(mid,h+1.7f,.13f),P(mid,h+7.6f,.13f),.094f,cream);
                    for(int stripe=0;stripe<3;stripe++){
                        float a=mid-stripe*.9f,b=a-.9f;
                        float top=h+7.41f-stripe*.19f;
                        var col=stripe==0?C(0x234681):stripe==1?linen:C(0xc8363d);
                        g.Quad(P(b,top-1.89f,.22f),P(b,top-.19f,.22f),P(a,top,.21f),P(a,top-1.7f,.21f),col);
                        g.Quad(P(a,top-1.7f,.21f),P(a,top,.21f),P(b,top-.19f,.22f),P(b,top-1.89f,.22f),col);
                    }
                }
                g.Tri(P(mid-half,h,.29f),P(mid,h+2.86f,.29f),P(mid+half,h,.29f),wall);
                for(int side=-1;side<=1;side+=2){
                    g.Beam(P(mid+side*half,h,.41f),P(mid,h+2.86f,.41f),.32f,trim);
                    if(fine)g.Beam(P(mid+side*(half-.66f),h,.49f),P(mid,h+2.57f,.49f),.115f,shade);
                }
                if(!fine)return;
                Curve(mid,h+1.13f,.54f,.78f,.36f,.15f,cream,0,PI*2,20);
                for(int j=-1;j<=1;j+=2)for(int k=0;k<6;k++){
                    float t=1-k/7f;
                    Curve(mid+j*(1.06f+k*.57f),h+.47f+t*.46f,.39f*t,.53f*t,.36f,.093f,trim,0,PI*2,10);
                }
            }
            void Store(float x,float bay,int index,string name,bool formal,bool entrance,char kind){
                float w=bay*(formal?.683f:.91f),r=w/2;
                float spring=formal?4.02f:3.58f;
                var frame=formal?dark:(seed%4) switch{0=>C(0x304238),1=>C(0x633c2f),2=>C(0x292e37),_=>C(0x605046)};
                if(seed==348158485)frame=C(0xd2a933);
                Panel(x,0,w+.09f,spring,.055f,shade);
                Panel(x,0,w,spring,.086f,frame);
                if(formal){
                    int n=fine?16:8;
                    for(int j=0;j<n;j++){
                        float a=PI*j/n,b=PI*(j+1)/n;
                        g.Tri(P(x,spring,.093f),P(x+r*Cos(b),spring+r*Sin(b),.093f),P(x+r*Cos(a),spring+r*Sin(a),.093f),glass);
                        if(fine&&j%4==0)g.Beam(P(x,spring,.116f),P(x+r*Cos(a),spring+r*Sin(a),.116f),.058f,iron);
                    }
                    Curve(x,spring,r-.095f,r-.095f,.13f,.096f,frame);
                    Curve(x,spring,r+.01f,r+.01f,.15f,.14f,cream);
                    if(fine){
                        Curve(x,spring,r+.155f,r+.155f,.16f,.032f,shade);
                        Box(x,spring+r-.055f,.29f,.36f,.168f,.19f,trim);
                        for(int j=-1;j<=1;j+=2)
                            Box(x+j*(r+.08f),0,.135f,spring,.105f,.14f,cream);
                    }
                }
                if(kind=='B'||kind=='G'){
                    bool gate=kind=='B';
                    var blue=C(0x1e5686);
                    float sill=gate?.09f:1.21f;
                    if(!gate){
                        Panel(x,0,w,sill,.145f,wall);
                        Box(x,1.12f,w+.14f,.14f,.15f,.29f,trim);
                        Panel(x,.24f,w*.42f,.45f,.18f,iron);
                    }
                    Panel(x,sill,w-.08f,spring-sill,.149f,gate?blue:glass);
                    if(!fine)return;
                    if(gate){
                        for(int j=-1;j<=1;j+=2){
                            float cx=x+j*w*.24f;
                            for(int k=0;k<3;k++){
                                Panel(cx,.24f+1.18f*k,w*.38f,1.09f,.16f,C(0x183854));
                                Panel(cx,.29f+1.18f*k,w*.33f,.99f,.17f,C(0x386c98));
                            }
                            Box(x+j*.16f,1.32f,.065f,.36f,.21f,.072f,gold);
                            Curve(cx,2.87f,.24f,.31f,.19f,.052f,blue,0,PI*2,12);
                        }
                        Panel(x,sill,.067f,spring-sill,.175f,iron);
                        Panel(x,spring-.17f,w,.17f,.18f,blue);
                    }else{
                        for(int j=-4;j<=4;j++)
                            Panel(x+j*w*.102f,sill,.042f,spring-sill,.18f,iron);
                        for(int j=1;j<=5;j++)
                            Panel(x,sill+j*.49f,w-.05f,.043f,.19f,iron);
                        Panel(x,spring-.04f,w,.07f,.18f,iron);
                    }
                    return;
                }
                float top=spring-.55f;
                Panel(x,.24f,w-.26f,top-.35f,.112f,entrance?C(0x242930):glass);
                if(!fine)return;
                if(entrance){
                    for(int j=-1;j<=1;j+=2){
                        float dx=x+j*w*.222f;
                        Panel(dx,.26f,w*.39f,top-.47f,.143f,frame);
                        Panel(dx,.54f,w*.32f,top-1.06f,.156f,C(0x354049));
                        for(int k=0;k<2;k++)Panel(dx,.62f+k*(top*.36f),w*.28f,top*.31f,.17f,frame);
                        Box(x+j*.103f,1.24f,.047f,.62f,.207f,.07f,gold);
                    }
                }else{
                    // Recessed vitrine, warm back panel, cases and mullions.
                    Panel(x,.37f,w-.45f,top-.68f,.127f,C(0x222931));
                    int pattern=(seed+index)%4;
                    var backdrop=pattern switch{0=>C(0x80654e,135),1=>C(0x6b6053,139),2=>C(0x324651,125),_=>C(0x53433b,120)};
                    Panel(x,.73f,w*.55f,1.61f,.139f,backdrop);
                    Panel(x,.56f,w*.66f,.25f,.149f,cream);
                    Panel(x,2.33f,w*.55f,.041f,.157f,C(0xffdf95,198));
                    if(formal){
                        float mid=pattern==1?.17f:pattern==3?-.17f:0;
                        // Necklace bust and a pair of low display cases.
                        float px=x+mid;
                        Box(px,.81f,.42f,.24f,.174f,.081f,cream);
                        g.Quad(P(px-.14f,1.05f,.185f),P(px-.29f,1.62f,.185f),
                            P(px+.29f,1.62f,.185f),P(px+.14f,1.05f,.185f),linen);
                        Panel(px,1.6f,.26f,.16f,.193f,linen);
                        Curve(px,1.66f,.188f,.34f,.205f,.021f,gold,PI,2*PI,12);
                        Panel(px,1.26f,.05f,.084f,.218f,C(0xffdd91,166));
                        for(int s=-1;s<=1;s+=2){
                            float cx=x+s*w*.2f;
                            Box(cx,.81f,.29f,.18f,.18f,.071f,pattern==2?slate:cream);
                            Curve(cx,1.09f,.082f,.09f,.19f,.022f,gold,0,PI*2,10);
                        }
                    }else{
                        for(int j=-1;j<=1;j++){
                            float ht=j==0?.55f:.28f;
                            Panel(x+j*w*.19f,.81f,.29f,ht,.158f,linen);
                            Panel(x+j*w*.19f,.81f+ht,.13f,.12f,.165f,gold);
                        }
                    }
                    for(int j=-1;j<=1;j+=2)Box(x+j*w*.34f,.10f,.055f,top-.10f,.18f,.075f,frame);
                }
                Panel(x,top,w,.036f,.158f,gold);
                if(!string.IsNullOrEmpty(name))
                    MappedArt.Letters(g,name,P(x-w*.415f,top+.15f,.17f),right,front,w*.83f,.26f,linen);
                if(kind=='W'&&name=="RITZ"){
                    var basePoint=P(x-bay*.48f,.13f,1.68f);
                    g.Cylinder(basePoint,.39f,.63f,iron,8,.49f);
                    g.Cylinder(basePoint+Vector3.up*.61f,.1f,.78f,shade,7);
                    g.Cylinder(basePoint+Vector3.up*1.08f,.42f,.65f,C(0x354621),10,.73f);
                    g.Cylinder(basePoint+Vector3.up*1.73f,.73f,.58f,C(0x465b29),10,.42f);
                    g.Cylinder(basePoint+Vector3.up*2.31f,.42f,.13f,C(0x576934),10,.1f);
                }
                if(kind=='W'){
                    // Round canvas hoods project over the arcade.
                    for(int j=0;j<12;j++){
                        float a=j*PI/12,b=(j+1)*PI/12;
                        var l=P(x+r*Cos(a),spring+r*Sin(a),.24f);
                        var u=P(x+r*Cos(b),spring+r*Sin(b),.24f);
                        var v=P(x+r*Cos(b),spring-.22f+r*Sin(b)*.22f,1.55f);
                        var q=P(x+r*Cos(a),spring-.22f+r*Sin(a)*.22f,1.55f);
                        g.Quad(l,u,v,q,linen);g.Quad(q,v,u,l,cream);
                        g.Tri(P(x,spring-.24f,1.55f),v,q,linen);
                    }
                    Panel(x,spring-.39f,w,.18f,1.55f,linen);
                }else if(kind=='A'||(kind=='\0'&&!entrance&&(formal?(index+seed)%5!=2:(index+seed)%3==0))){
                    float a=x-r+.04f,b=x+r-.04f;
                    var canvas=formal?linen:(seed%2==1?C(0x34483f):C(0x8b4537));
                    var l=P(a,top-.03f,.193f);var u=P(b,top-.03f,.193f);
                    var v=P(b,top-.61f,1.22f);var q=P(a,top-.61f,1.22f);
                    g.Quad(l,u,v,q,canvas);g.Quad(q,v,u,l,cream);
                    Panel(x,top-.76f,w-.08f,.16f,1.22f,canvas);
                    g.Beam(q,P(a,top-1.02f,.205f),.041f,iron);
                    g.Beam(v,P(b,top-1.02f,.205f),.041f,iron);
                }
            }
            void Order(float x,float width,bool column){
                float y=6.2f;
                if(column&&fine){
                    g.Cylinder(P(x,y+.45f,.17f),width*.52f,8.28f*scale,cream,12,width*.44f);
                }else Box(x,y+.45f,width,8.28f,.164f,.31f,wall);
                if(!fine)return;
                Box(x,y,width+.29f,.19f,.245f,.48f,trim);
                Box(x,y+.19f,width+.15f,.26f,.209f,.44f,cream);
                Box(x,14.88f,width+.16f,.22f,.215f,.5f,cream);
                Box(x,15.08f,width+.36f,.16f,.267f,.56f,trim);
                for(int j=-1;j<=1;j+=2){
                    Curve(x+j*width*.4f,14.94f,.091f,.096f,.48f,.05f,trim,0,2*PI,10);
                    Panel(x+j*width*.37f,y+.52f,.032f,7.88f,.33f,cream);
                }
            }
            // Cast iron candelabra stand inside the pedestrian apron.
            void Lantern(float x){
                Vector3 B(float y)=>P(x,y,3.42f);
                g.Cylinder(B(.12f),.28f,.57f,iron,10,.21f);
                g.Cylinder(B(.69f),.22f,.76f,iron,10,.13f);
                g.Cylinder(B(1.45f),.12f,3.88f,iron,10,.064f);
                foreach(float y in new[]{.37f,.69f,1.42f,3.9f,4.49f,5.23f})
                    g.Cylinder(B(y),y<1?.26f:.15f,.095f,iron,10);
                for(int j=0;j<5;j++){
                    var dir=j==4?Vector3.zero:j%2==0?right:front;
                    if(j>=2)dir=-dir;
                    var foot=B(j==4?5.32f:4.84f)+dir*.77f;
                    if(j<4){
                        var elbow=B(4.4f)+dir*.64f;
                        g.Beam(B(4.02f),elbow,.062f,iron);
                        g.Beam(elbow,foot,.068f,iron);
                        g.Beam(B(4.53f),elbow,.059f,iron);
                    }
                    g.Cylinder(foot,.084f,.14f,iron,6,.2f);
                    g.Cylinder(foot+Vector3.up*.14f,.17f,.46f,C(0xffedbf,210),6,.24f);
                    g.Cylinder(foot+Vector3.up*.6f,.33f,.21f,iron,6,.085f);
                    g.Cylinder(foot+Vector3.up*.81f,.06f,.12f,iron,6,0);
                    for(int k=0;k<6;k++){
                        float angle=k*PI/3;
                        var spoke=new Vector3(Sin(angle),0,Cos(angle));
                        g.Beam(foot+spoke*.17f+Vector3.up*.13f,foot+spoke*.24f+Vector3.up*.61f,.026f,iron);
                    }
                }
            }
            internal void Build(Front face){
                bool classical=face.style=='P'||face.style=='F'||face.style=='N';
                bool pediment=face.style=='F'||face.style=='N';
                float bay=length/face.bays;
                Cornice();
                if(classical){
                    float depth=face.edge==1&&seed==988636120||face.edge==0&&seed==391035939?2.3f:4.2f;
                    Box(length/2,.012f,length,.128f,depth/2,depth,C(0xb2a796,88));
                    Box(length/2,.012f,length,.148f,depth,.17f,C(0x9a958c));
                    if(fine&&depth>4&&length>12){
                        Lantern(bay*1.08f);
                        if(length>32)Lantern(length-bay*1.1f);
                        for(float x=1.6f;x<length-1;x+=3.5f){
                            if(Abs(x-bay*1.08f)<1)continue;
                            g.Cylinder(P(x,.14f,3.86f),.127f,.55f,C(0x807e75),8,.11f);
                            g.Cylinder(P(x,.64f,3.86f),.114f,.063f,C(0xbab7ac),8);
                        }
                    }
                    Course(0,.33f,.13f,shade);
                    Course(5.83f,.15f,.24f,shade);Course(5.99f,.22f,.42f,trim);
                    Course(15.23f,.17f,.36f,cream);
                    if(fine)for(int j=1;j<=13;j++)Panel(length/2,.41f*j+.12f,length,.024f,.029f,shade);
                    if(pediment)Pediment(face.survey!=null);
                }else{
                    Course(3.63f,.22f,.34f,cream);Course(h-3.49f,.18f,.31f,trim);
                    if(fine)Box(.14f,.04f,.092f,h-.55f,.245f,.12f,slate);
                }
                for(int i=0;i<face.bays;i++){
                    bool surveyed=face.survey!=null;
                    var opening=surveyed?face.survey[i]:default;
                    float x=surveyed?opening.centre*length:(i+.5f)*bay;
                    string name=face.shop;
                    if(seed==140255141)name=i<3?"CHAUMET":i<7?"PATEK PHILIPPE":i<9?"HUBLOT":"REPOSSI";
                    if(seed==684242053&&i<2)name="MIKIMOTO";
                    if(!classical&&i!=face.bays/2)name=null;
                    Store(x,bay,i,name,classical,(i==face.bays/2&&face.bays>=3)||i%7==6,opening.kind);
                    if(classical){
                        float w=surveyed?Min(bay*.54f,opening.width*1.09f):Min(1.96f,bay*.47f);
                        Order(i*bay+.075f,.76f,pediment);
                        if(i==face.bays-1)Order(length-.075f,.76f,pediment);
                        Window(x,6.44f,w,4.12f,.091f,seed+i,true);
                        Window(x,12.04f,w,2.29f,.091f,seed+2*i,true);
                        Rail(x,6.21f,pediment?bay:w+.39f,.48f,true);
                        if(fine){
                            Panel(x,11.12f,w+.24f,.51f,.05f,shade);
                            Panel(x,11.16f,w+.16f,.43f,.06f,wall);
                            Box(x,6.13f,pediment?bay:w+.54f,.12f,.4f,.37f,cream);
                        }
                    }else{
                        int floors=Clamp(RoundToInt((h-4.1f)/3.4f),3,5);
                        float pitch=(h-4.32f)/floors;
                        for(int j=0;j<floors;j++){
                            float y=4.36f+j*pitch;
                            bool balcony=face.style!='M'&&(j==floors-1||(j==0&&seed%2==0));
                            float w=face.style=='M'?bay*.90f:Min(1.72f,bay*.54f);
                            Window(x,y,w,pitch-.85f,.067f,seed+i+j,false);
                            if(balcony){
                                Box(x,y-.2f,bay,.145f,.348f,.71f,trim);
                                Rail(x,y-.05f,bay,.68f,false);
                            }else if(fine&&face.style!='M'){
                                Rail(x,y,w+.22f,.26f,false);
                                if(seed%3==0)for(int s=-1;s<=1;s+=2){
                                    float dx=x+s*w*.80f;
                                    Panel(dx,y,w*.32f,pitch-.83f,.10f,slate);
                                    for(int k=0;k<7;k++)Panel(dx,y+(pitch-.83f)*k/7,w*.32f,.035f,.11f,shade);
                                }
                            }
                        }
                    }
                    if(surveyed&&pediment&&face.bays>=5&&(i==0||i==face.bays-1))Bullseye(x);
                    else if(surveyed&&!pediment&&i%2==1)Bullseye(x);
                    else if(!pediment&&face.style!='M'&&(classical||i%2==0))Dormer(x,bay,classical);
                    if(fine&&i%5==1){
                        Box(x,h+3.28f,1.31f,1.69f,-2.75f,.72f,wall);
                        Box(x,h+4.86f,1.48f,.16f,-2.75f,.8f,shade);
                        for(int k=-1;k<=1;k++)g.Cylinder(P(x+k*.38f,h+5,-2.75f),.126f,.44f,C(0x986347));
                    }
                }
            }
        }
    }
}
