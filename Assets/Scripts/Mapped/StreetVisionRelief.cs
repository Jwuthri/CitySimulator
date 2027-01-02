using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven {
    internal static partial class StreetVision {
        internal static bool HasEdge(Site[] fronts,int edge){
            foreach(var f in fronts)if(f.edge==edge)return true;
            return false;
        }
        internal static void DressEdges(Geo g,MapFeature f,Site[] fronts){
            int end=f.rings.Length>1?f.rings[1]:f.points.Length;
            foreach(var m in fronts){
                var a=f.points[(m.edge+1)%end];var b=f.points[m.edge];
                var wall=new Wall(g,m,a,b,g.streetFocus==null||g.streetFocus.Fine(a,b),f.seed);
                int start=g.ReviewTriangles;
                wall.Build();
                if(TrialFaces!=null&&TrialSlots.ContainsKey(m.key)){
                    int faces=g.ReviewTriangles-start;
                    TrialFaces.AddOrUpdate(m.key,faces,(_,old)=>System.Math.Max(old,faces));
                }
                RecordWall?.Invoke(m.key);
            }
        }
        [System.Serializable]
        internal sealed class Floor {
            public float bottom,top,left,right;
            public float[] x,w;
            public string shape,shutters,rail,crown;
            public float[] blinds;
            public int[] cloth;
            public bool[] pots;
        }
        [System.Serializable]
        internal sealed class Opening {
            public float left,right;
            public string kind,trim,canopy;
            public bool arch;
            public string inscription;
            public int ink;
            public int enamel;
            public int[] glaze;
        }
        sealed partial class Wall {
            // The silhouette remains at the map edge. The dressed skin projects 17 cm
            // and the joinery sits behind it. Distance meshes use the same openings.
            const float Skin=.17f;
            Color32 ashlar,highlight,mortar;
            static Color32 Shade(Color32 a,float f)=>new((byte)Min(255,a.r*f),(byte)Min(255,a.g*f),(byte)Min(255,a.b*f),a.a);
            void Wash(float x,float y,float w,float h,float d,Color32 lower,Color32 upper){
                if(h<=0||w<=0)return;
                float a=x-w/2,b=x+w/2;
                g.Quad(P(a,y,d),P(a,y+h,d),P(b,y+h,d),P(b,y,d),lower,upper,upper,lower);
            }
            void Surround(float x,float y,float w,float h,float edge,float d,Color32 color){
                Panel(x-w/2+edge/2,y,edge,h,d,color);
                Panel(x+w/2-edge/2,y,edge,h,d,color);
                Panel(x,y,w,edge,d,color);Panel(x,y+h-edge,w,edge,d,color);
            }
            // UVs follow the wall plane even where a sill or a pier splits a course.
            // Keep the texture ID and the glass/stone tag constant across each quad.
            void Surface(float a,float b,float y,float t,float d,bool pane){
                byte index=FlatTrial?(byte)(s.surface-1):(byte)(2*(s.surface-1)+(pane?1:0));
                Color32 UV(float u,float v)=>new((byte)RoundToInt(255*Clamp01(u/length)),
                    (byte)RoundToInt(255*Clamp01(v/s.eave)),index,(byte)(pane?3:2));
                g.Quad(P(a,y,d),P(a,t,d),P(b,t,d),P(b,y,d),UV(a,y),UV(a,t),UV(b,t),UV(b,y));
            }
            // AtlasGeometry recognizes a constant material byte plus a 6-bit
            // signature in the low RGB bits. Preserve all legacy photo UV slots.
            static Color32 SurveyPaint(Color32 c,byte kind)=>new(
                (byte)((c.r&252)|1),(byte)((c.g&252)|3),(byte)((c.b&252)|2),kind);
            // Build the masonry between the openings, with real return faces and soffits.
            void Pier(float a,float b,float y,float top){
                if(b-a<.001f||top-y<.001f)return;
                float x=(a+b)/2,w=b-a;
                if(s.surface>0){
                    Surface(a,b,y,top,Skin,false);
                    return; // Joints and returns now shade in the material map.
                }
                if(s.city){
                    // No per-building texture arrays. Vary stone and runoff
                    // across the existing pier vertices, with a darker footing
                    // and areas protected from rain beneath projecting courses.
                    float Exposure(float u,float z){
                        float weather=.023f*Sin(u*3.7f+seed%263)+.013f*Sin(u*19.1f+z);
                        float plinth=.19f*(1-Clamp01(z*.63f));
                        return 1.018f+weather-plinth;
                    }
                    byte kind=s.masonry=="brick"?(byte)107:
                        s.joints=="smooth"||s.joints=="base"&&y>=FittedGround?(byte)109:(byte)106;
                    Color32 Finish(float u,float z,float f)=>SurveyPaint(Shade(ashlar,Exposure(u,z)*f),kind);
                    g.Quad(P(a,y,Skin),P(a,top,Skin),P(b,top,Skin),P(b,y,Skin),
                        Finish(a,y,1),Finish(a,top,.905f),Finish(b,top,.905f),Finish(b,y,1));
                    return; // joints now follow the entire building in the shader
                }else Wash(x,y,w,top-y,Skin,ashlar,Shade(ashlar,.93f));
                if(!fine||s.joints=="smooth"||s.joints=="base"&&y>=FittedGround)return;
                float unit=s.masonry=="brick"?.19f:.435f;
                for(float z=Ceil((y+.01f)/unit)*unit;z<top-.01f;z+=unit){
                    Panel(x,z,w,.012f,Skin+.004f,mortar);
                    float step=unit*2.5f,phase=RoundToInt(z/unit)%2*step*.5f;
                    for(float u=Ceil((a-phase)/step)*step+phase;u<b;u+=step)
                        Panel(u,z+.012f,.009f,Min(unit,top-z)-.008f,Skin+.004f,mortar);
                }
            }
            void Reveal(float x,float y,float w,float h,float lo,float hi){
                float a=x-w/2,b=x+w/2,t=y+h;
                Pier(a,b,lo,y);Pier(a,b,t,hi);
                if(!fine)return;
                var shade=Shade(ashlar,.66f);
                g.Quad(P(a,y,Skin),P(a,t,Skin),P(a,t,.02f),P(a,y,.02f),shade);
                g.Quad(P(b,y,.02f),P(b,t,.02f),P(b,t,Skin),P(b,y,Skin),shade);
                g.Quad(P(a,t,Skin),P(b,t,Skin),P(b,t,.02f),P(a,t,.02f),shade);
                g.Quad(P(a,y,.02f),P(b,y,.02f),P(b,y,Skin),P(a,y,Skin),highlight);
            }
            void Pane(float x,float y,float w,float h,int code,bool shop,int[] glaze=null,float u=.5f){
                if(s.surface>0){
                    Surface(x-w/2,x+w/2,y,y+h,.034f,true);
                    return;
                }
                // AtlasGeometry reserves alpha 1..103 for material tags. Interpolating
                // those codes across glass would draw other surfaces inside the pane.
                var low=shop?C(0x233235):code%3==0?C(0x374445):C(0x4f5d64);
                var sky=shop?C(0x5a6969):code%4==0?C(0x99adb4):C(0x748896);
                if(shop&&glaze?.Length==8){
                    int j=Clamp(FloorToInt(u*4),0,3);
                    low=C(glaze[j]);sky=C(glaze[j+4]);
                }
                if(s.city){
                    byte kind=shop?(byte)111:(byte)110;
                    low=SurveyPaint(low,kind);sky=SurveyPaint(sky,kind);
                }
                Wash(x,y,w,h,.034f,low,sky);
                if(!fine)return;
                float l=x-w*.49f,r=x+w*.49f,top=y+h;
                var haze=Color32.Lerp(low,sky,.62f);
                if(s.city)haze=SurveyPaint(haze,low.a);
                g.Quad(P(l,y+h*.45f,.04f),P(l,top,.04f),P(r,top,.04f),P(r,y+h*.63f,.04f),haze,sky,sky,haze);
                if(shop)return;
                if(!s.city&&code%4==1)Wash(x,y+h*.73f,w,h*.27f,.05f,C(0xc2bcb0),C(0x736d62));
                if(code%3!=1){
                    var cloth=code%2==0?C(0xd6ccba):C(0x919895);
                    for(int side=-1;side<=1;side+=2){
                        float a=x+side*w*.48f;
                        g.Quad(P(a,y,.051f),P(a,top,.051f),P(a-side*w*.18f,top,.051f),P(a-side*w*.09f,y,.051f),
                               Shade(cloth,.7f),cloth,Shade(cloth,.84f),cloth);
                    }
                }
            }
            void Guard(float x,float y,float width,float depth,bool balcony){
                if(balcony){
                    Box(x,y-.18f,width+.17f,.15f,depth*.5f,depth+.2f,ashlar);
                    Box(x,y-.07f,width+.19f,.062f,depth*.5f,depth+.24f,highlight);
                }
                float height=balcony?.89f:.59f;
                Panel(x,y,width,.055f,depth,iron);
                Box(x,y+height,width,.046f,depth,.068f,iron);
                if(!fine){
                    if(s.city){
                        int posts=Max(2,RoundToInt(width/.275f));
                        for(int i=0;i<=posts;i++)Panel(x-width*.5f+width*i/posts,y,.039f,height,depth,iron);
                    }
                    return;
                }
                Panel(x,y+height-.112f,width,.025f,depth,iron);
                int bars=Max(3,RoundToInt(width/.127f));
                for(int i=0;i<=bars;i++){
                    float u=x-width*.5f+width*i/bars;
                    Panel(u,y,i%4==0?.042f:.023f,height,depth,iron);
                    if(!balcony||i%3!=1)continue;
                    Vector3 Loop(float a,float b)=>P(u+(.116f+b)*Cos(a),y+.385f+(.249f+b)*Sin(a),depth+.022f);
                    for(int k=0;k<8;k++){
                        float a=k*PI/4,b=a+PI/4;
                        g.Quad(Loop(a,0),Loop(a,.022f),Loop(b,.022f),Loop(b,0),iron);
                    }
                }
                for(int sign=-1;sign<=1;sign+=2){
                    float u=x+sign*width*.5f;
                    g.Beam(P(u,y+height,Skin),P(u,y+height,depth),.05f,iron);
                    if(!balcony)continue;
                    for(float d=.26f;d<depth;d+=.145f)
                        g.Beam(P(u,y,d),P(u,y+height,d),.024f,iron);
                }
                if(!balcony)return;
                int brackets=Max(2,CeilToInt(width/1.65f));
                for(int i=0;i<brackets;i++){
                    float u=x+(width-.48f)*(i/(brackets-1f)-.5f);
                    Box(u,y-.40f,.215f,.28f,.29f,.38f,ashlar);
                    Box(u,y-.29f,.255f,.12f,.39f,.52f,highlight);
                }
            }
            void Louvre(float x,float y,float w,float h,string finish,int side){
                if(w<.11f)return;
                var paint=finish switch{
                    "ivory"=>C(0xe3dfc9),"sage"=>C(0x899a81),"gray"=>C(0x9caaa6),
                    "dark"=>C(0x304c45),_=>Pigment(finish)};
                if((s.surface>0||s.city)&&fine){
                    // A folded leaf pivots about its jamb. Keep the frame and slats
                    // in the same plane, even at an oblique camera angle.
                    float angle=.035f+.52f*Pow(Abs(Sin(x*3.7f+y*1.83f+(seed&255))),8);
                    float hinge=x-side*w/2;
                    Vector3 Leaf(float u,float v,float d)=>P(hinge+side*u*Cos(angle),y+v,.204f+u*Sin(angle)+d);
                    void Slat(float a,float b,float lo,float hi,float d,Color32 c){
                        float l=side<0?b:a,r=side<0?a:b;
                        g.Quad(Leaf(l,lo,d),Leaf(l,hi,d),Leaf(r,hi,d),Leaf(r,lo,d),c);
                    }
                    var faded=Shade(paint,.92f+.10f*Sin(x*11+y));
                    // A single pitched shutter plane carries antialiased blades.
                    // Keep the silhouette, hinge, hardware and cross rails as meshes.
                    if(s.city){
                        Slat(0,w,0,h,0,SurveyPaint(faded,114));
                    }else{
                        Slat(0,w,0,h,0,Shade(faded,.68f));
                        int count=Max(6,RoundToInt(h/.087f));
                        for(int k=0;k<count;k++)
                            Slat(.031f,w-.031f,h*k/count,h*(k+.79f)/count,.011f,Shade(faded,1-.13f*k/count));
                    }
                    Slat(0,.037f,0,h,.016f,faded);Slat(w-.037f,w,0,h,.016f,faded);
                    Slat(0,w,.44f*h,.44f*h+.068f,.02f,faded);
                    for(int k=0;k<2;k++){
                        float bottom=k==0?.15f:h-.19f;
                        Slat(0,w*.58f,bottom,bottom+.034f,.026f,iron);
                    }
                    return;
                }
                Panel(x,y,w,h,.203f,paint);
                if(!fine)return;
                var edge=Shade(paint,.78f);
                Surround(x,y,w,h,.041f,.218f,edge);
                int n=Max(6,RoundToInt(h/.087f));
                for(int j=1;j<n;j++)Panel(x,y+h*j/n,w-.067f,.018f,.221f,edge);
                Panel(x,y+h*.44f,w,.067f,.225f,paint);
                for(int i=0;i<2;i++)Box(x,y+.17f+i*(h-.32f),w*.62f,.032f,.227f,.028f,Shade(iron,1.4f));
            }
            void Dress(Floor row,int i,int code,float x,float y,float w,float h){
                float drop=row.blinds[i]*h;
                if(drop>.065f){
                    var fabric=C(row.cloth[i]);
                    float z=y+h-drop;
                    Wash(x,z,w-.04f,drop,.113f,fabric,Shade(fabric,.63f));
                    Panel(x,z,w,.036f,.119f,Shade(fabric,.51f));
                    for(float t=z+.08f;t<y+h;t+=.095f)
                        Panel(x,t,w-.045f,.012f,.117f,Shade(fabric,.82f));
                }
                if(!row.pots[i])return;
                float span=w*.68f;
                Box(x,y+.018f,span,.143f,.245f,.18f,C(0x815645));
                Box(x,y+.144f,span+.03f,.038f,.245f,.193f,C(0x9b6957));
                for(int j=0;j<12;j++){
                    float u=x+span*(j/11f-.5f),z=y+.163f;
                    var c=(code+j)%3==0?C(0x778541):C(0x405833);
                    float phase=Sin(code*.21f+j*4.1f);
                    var tip=P(u+phase*.109f,z+.19f+.13f*phase,.37f);
                    g.Tri(P(u-.081f,z,.314f),tip,P(u+.081f,z,.314f),Shade(c,.57f),c,c);
                    if(j%3==0)Panel(u,z+.133f+.11f*phase,.058f,.052f,.381f,C(0xbb464c));
                }
            }
            void Sash(Floor row,int i,int level,float x,float w,float space,bool shared,BayFit measured=null){
                float pitch=row.top-row.bottom;
                float sill=pitch*(row.shape=="short"?.24f:row.shape=="tall"?.105f:.16f);
                float y=row.bottom+sill;
                float h=pitch-sill-(level==s.rows.Length-1?.59f:.44f);
                float rise=row.shape=="arched"?Min(w*.35f,h*.28f):0;
                string crown=row.crown,shutters=row.shutters,guard=row.rail;
                float offset=0;
                if(measured!=null){
                    y=measured.sill;h=measured.head-y;rise=measured.arch;
                    crown=measured.crown;shutters=measured.shutters;guard=measured.guard;
                    if(measured.recess>0)offset=Skin-measured.recess-.034f;
                }
                h-=rise;
                int code=(seed&65535)+i*23+level*7;
                Reveal(x,y,w,h,row.bottom,row.top);
                if(measured!=null&&measured.recess>0)
                    Surface(x-w/2,x+w/2,y,y+h,Skin-measured.recess,true);
                else Pane(x,y,w,h,code,false);
                var paint=Color32.Lerp(frame,cream,.19f);
                Surround(x,y,w,h,.055f,.089f+offset,paint);
                Panel(x,y,.062f,h,.098f+offset,paint);
                for(int k=1;k<=3;k++)Panel(x,y+h*k/4,w,k==3?.049f:.027f,.096f+offset,paint);
                if(rise>0)Arch(x,y+h,w/2,rise,.199f,highlight);
                if((s.surface>0||s.city)&&fine&&row.blinds?.Length>i&&row.pots?.Length>i&&row.cloth?.Length>i)
                    Dress(row,i,code,x,y,w,h);
                if(shutters!="none"){
                    float sw=Min(w*.43f,space-.125f);
                    for(int j=-1;j<=1;j+=2)Louvre(x+j*(w*.5f+.103f+sw/2),y,sw,h,shutters,j);
                }
                if(fine){
                    Box(x,y-.095f,w+.31f,.105f,.237f,.24f,highlight);
                    for(int j=-1;j<=1;j+=2)Box(x+j*(w*.5f+.045f),y,.089f,h,.183f,.058f,highlight);
                    float t=y+h+rise;
                    if(crown!="plain"){
                        Box(x,t+.012f,w+.28f,.11f,.195f,.136f,ashlar);
                        Box(x,t+.111f,w+.4f,.06f,.237f,.194f,highlight);
                    }
                    if(crown=="pediment"){
                        float r=w/2+.18f;
                        g.Tri(P(x-r,t+.17f,.245f),P(x,t+.37f,.245f),P(x+r,t+.17f,.245f),ashlar);
                        for(int j=-1;j<=1;j+=2)g.Beam(P(x,t+.38f,.29f),P(x+j*r,t+.18f,.29f),.073f,highlight);
                    }
                    if(crown=="keystone"){
                        Box(x,t-.08f,.21f,.252f,.242f,.178f,highlight);
                        Box(x,t,.13f,.115f,.343f,.058f,ashlar);
                    }
                }
                if(shared)return;
                bool big=guard=="projecting";
                if(big||guard=="guards")Guard(x,y,w+(big?Min(.7f,space):.17f),measured!=null?measured.depth:(big?.88f:.324f),big);
            }
            void Entry(float x,float w,float y,float h,Color32 color,bool gate){
                int leaves=w>1.41f||gate?2:1;
                Panel(x,y,w,h,.032f,Shade(color,.65f));
                float lw=(w-.12f)/leaves;
                for(int i=0;i<leaves;i++){
                    float cx=x+lw*(i+.5f-leaves*.5f);
                    Wash(cx,y+.04f,lw-.025f,h-.07f,.058f,color,Shade(color,.72f));
                    if(!fine)continue;
                    float inside=lw*.77f;
                    float lower=y+h*.105f,mid=y+h*.37f;
                    for(int part=0;part<2;part++){
                        float z=part==0?lower:mid;
                        float ph=z==lower?h*.21f:h*.53f;
                        Panel(cx,z,inside,ph,.074f,Shade(color,.60f));
                        Surround(cx,z,inside,ph,.042f,.086f,Shade(color,1.36f));
                        Panel(cx,z+.059f,inside-.137f,ph-.138f,.092f,color);
                        Surround(cx,z+.091f,inside-.18f,ph-.197f,.018f,.1f,Shade(color,1.25f));
                    }
                    float pull=cx+(i==0?1:-1)*lw*.38f;
                    Box(pull,y+.93f,.08f,.22f,.114f,.033f,gold);
                    Box(pull,y+.98f,.058f,.12f,.146f,.069f,gold);
                    Panel(cx,y+.048f,lw-.05f,.078f,.108f,C(0x736141));
                }
                if(fine){
                    Box(x,.027f,w+.12f,.112f,.21f,.44f,mortar);
                    Panel(x,y+h-.255f,w,.224f,.063f,glass);
                    for(int i=1;i<7;i++)Panel(x+w*(i/7f-.5f),y+h-.25f,.026f,.21f,.081f,iron);
                }
            }
            void Display(float x,float w,float y,float h,Color32 color,int index,bool closed,int[] glaze){
                Panel(x,y,w,h,.03f,color);
                if(closed){
                    Wash(x,y+.12f,w-.1f,h-.14f,.067f,Shade(color,.87f),Shade(color,1.16f));
                    if(fine)for(float t=.16f;t<h-.02f;t+=.082f)Panel(x,y+t,w-.117f,.016f,.079f,Shade(color,.55f));
                    return;
                }
                int n=Max(1,RoundToInt(w/1.65f));
                float step=(w-.08f)/n;
                for(int i=0;i<n;i++){
                    float cx=x+step*(i+.5f-n*.5f);
                    Pane(cx,y+.3f,step-.07f,h-.37f,(seed&65535)+i,true,glaze,(i+.5f)/n);
                    if(!fine){
                        if(s.city)Panel(cx-step*.5f,y,.066f,h,.098f,color);
                        continue;
                    }
                    // A recessed display with a plinth, light strip and art behind the glass.
                    float dw=step*.59f,dh=h*.42f;
                    var art=((seed&255)+index+i)%4;
                    var canvas=art switch{0=>C(0x9c7859),1=>C(0x7c8883),2=>C(0x925749),_=>C(0xb9b5aa)};
                    if(i==n-1&&n>1){
                        Surround(cx,y+.072f,step-.12f,h*.79f,.063f,.092f,color);
                        Box(cx-step*.33f,y+.96f,.034f,.52f,.119f,.05f,gold);
                    }else if(s.surface==0&&!s.city){
                        Panel(cx,y+.65f,dw,dh,.056f,C(0xc1b89e));
                        Panel(cx,y+.74f,dw*.81f,dh-.19f,.063f,canvas);
                        Panel(cx+(art-1.5f)*dw*.08f,y+.75f,dw*.33f,dh*.52f,.072f,C(0x405254));
                        Panel(cx,y+.31f,step*.72f,.18f,.084f,C(0x898781));
                    }
                    Panel(cx,y+h-.16f,step*.74f,.027f,.098f,C(0xffdfa1,155));
                    Panel(cx,y+h*.8f,step,.059f,.115f,color);
                    Surround(cx,y+.043f,step-.055f,.204f,.018f,.054f,Shade(color,1.43f));
                    Box(cx-step*.5f,y,.064f,h,.098f,.14f,color);
                }
            }
            void PhotoSign(int id,float x,float y,float w){
                // Two atlas columns and sixteen rows with bleed margins.
                byte slice=(byte)(32+id/32);
                Color32 UV(int a,int b)=>new((byte)(128*(id%2)+2+123*a),
                    (byte)(16*((id/2)%16)+1+13*b),slice,2);
                float l=x-w/2,r=x+w/2;
                g.Quad(P(l,y,.341f),P(l,y+.411f,.341f),P(r,y+.411f,.341f),P(r,y,.341f),
                       UV(0,0),UV(0,1),UV(1,1),UV(1,0));
            }
            void Shop(Opening op,float x,float w,int sign){
                bool door=op.kind is "door" or "gate" or "archway";
                bool shop=op.kind is "display" or "shutter";
                var paint=Pigment(op.trim);
                if((s.surface>0||s.city)&&op.enamel>0)paint=Color32.Lerp(paint,C(op.enamel),.65f);
                int photoSign=-1;
                if(shop&&s.surface>0&&TrialTiles!=null){
                    var tile=TrialTiles[s.surface-1];
                    if(sign<tile.signs.Length){
                        photoSign=tile.signs[sign];
                        if(tile.paints[sign]>0)paint=C(tile.paints[sign]);
                    }
                }
                float y=door?.128f:shop?.087f:.64f;
                float top=FittedGround-(shop?.59f:.32f);
                float rise=op.arch?Min(w*.47f,.84f):0,h=top-y-rise;
                Reveal(x,y,w,h,0,FittedGround);
                if(shop)Display(x,w,y,h,paint,sign,op.kind=="shutter",op.glaze);
                else if(door)Entry(x,w,y,h,paint,op.kind!="door");
                else{
                    Pane(x,y,w,h,seed&255,false);
                    Surround(x,y,w,h,.084f,.11f,paint);
                    Panel(x,y+h*.77f,w,.056f,.113f,paint);
                    Box(x,y-.12f,w+.22f,.13f,.18f,.26f,ashlar);
                    if(fine&&(!s.city||(seed&3)==0)){
                        for(float u=.08f;u<w;u+=.137f)Panel(x-w/2+u,y,.018f,h,.122f,iron);
                    }else if(s.city){
                        Panel(x,y,.056f,h,.115f,paint);
                        Panel(x,y+h*.39f,w,.029f,.114f,paint);
                    }
                }
                if(rise>0){
                    Arch(x,top-rise,w*.5f,rise,.201f,shop?paint:highlight);
                    if(fine)Box(x,top-.057f,.215f,.19f,.24f,.16f,highlight);
                }
                if(!fine){
                    if(shop&&s.city)Panel(x,top,w+.104f,.422f,.201f,paint);
                    return;
                }
                for(int j=-1;j<=1;j+=2){
                    float a=x+j*(w/2+.029f);
                    Box(a,y,.115f,top-y,.176f,.141f,shop?paint:highlight);
                    if(door){
                        Box(a,.11f,.172f,.37f,.21f,.192f,mortar);
                        Box(a,top-rise-.185f,.204f,.135f,.22f,.204f,highlight);
                    }
                }
                if(door&&!op.arch){
                    Box(x,top,w+.32f,.112f,.193f,.203f,highlight);
                    Box(x,top+.106f,w+.46f,.053f,.225f,.26f,ashlar);
                }
                if(!shop)return;
                Box(x,top,w+.104f,.422f,.201f,.242f,paint);
                Box(x,top+.41f,w+.19f,.057f,.22f,.355f,Shade(paint,1.26f));
                var foil=op.trim is "cream" or "white" or "gold"?iron:C(0xe9d4a5);
                Panel(x,top+.026f,w-.03f,.013f,.331f,foil);
                string word=s.city?op.inscription:sign<s.places.Length?s.places[sign]:null;
                string label=BuildingNames.Sign(word,s.city?48:32,s.city);
                Color32 lettering=op.ink>0?C(op.ink):foil;
                if(photoSign>=0)PhotoSign(photoSign,x,top,w+.10f);
                else if(!string.IsNullOrEmpty(label)&&w>.95f){
                    if(Abs((lettering.r-paint.r)*.3f+(lettering.g-paint.g)*.59f+(lettering.b-paint.b)*.11f)<76)
                        lettering=paint.r+paint.g+paint.b>400?Color32.Lerp(lettering,iron,.68f):
                            op.ink>0?Shade(lettering,1.44f):cream;
                    if(Abs((lettering.r-paint.r)*.3f+(lettering.g-paint.g)*.59f+(lettering.b-paint.b)*.11f)<62)
                        lettering=paint.r+paint.g+paint.b>400?iron:cream;
                    if(s.city){
                        if(op.canopy=="none"||w<=1.1f)
                            Fascia(label,x,top+.224f,.353f,w*.916f,.345f,lettering);
                    }else{
                        float size=Min(.279f,w*.90f*7/(label.Length*6-1));
                        MappedArt.Letters(g,label,P(x-.45f*w,top+(.422f-size)/2,.348f),right,front,w*.90f,size,lettering);
                    }
                }
                if(op.canopy=="none")return;
                var cloth=Pigment(op.canopy);
                float a0=x-w/2,b0=x+w/2;
                var p=P(a0,top,.284f);var q=P(b0,top,.284f);
                var r=P(b0,top-.37f,1.18f);var t=P(a0,top-.37f,1.18f);
                g.Quad(p,q,r,t,cloth);g.Quad(t,r,q,p,cloth);
                bool valance=s.city&&!string.IsNullOrEmpty(label)&&w>1.1f;
                float hem=valance?.322f:.164f;
                Panel(x,top-.364f-hem,w,hem,1.18f,cloth);
                Panel(x,top-.337f-hem,w,.019f,1.19f,Shade(cloth,1.48f));
                if(valance){
                    if(Abs((lettering.r-cloth.r)*.3f+(lettering.g-cloth.g)*.59f+(lettering.b-cloth.b)*.11f)<82)
                        lettering=cloth.r+cloth.g+cloth.b>400?iron:cream;
                    Fascia(label,x,top-.50f,1.208f,w*.915f,.219f,lettering);
                }
                g.Beam(P(a0,top-.706f,.17f),t,.036f,iron);
                g.Beam(P(b0,top-.706f,.17f),r,.036f,iron);
            }
            void StreetHardware(){
                // A service line follows the band above the shops. Endpoints and
                // sag depend on the building, independent of the model choice.
                float top=FittedGround+.062f;
                int clips=Max(3,CeilToInt(length/2.35f));
                for(int k=0;k<clips;k++){
                    float a=length*k/clips,b=length*(k+1)/clips;
                    var mid=P((a+b)/2,top-.045f-.028f*Sin(k+(seed&63)),.354f);
                    g.Beam(P(a,top,.354f),mid,.019f,iron);
                    g.Beam(mid,P(b,top,.354f),.019f,iron);
                }
                for(int oi=0;oi<s.openings.Length;oi++){
                    var op=s.openings[oi];
                    if(op.kind!="gate"&&op.kind!="door"&&op.kind!="archway")continue;
                    float u=(fit==null?op.left:fit.left[oi])*length;
                    Box(u-.055f,1.17f,.128f,.234f,.267f,.064f,C(0x655e51));
                    for(int j=0;j<4;j++)Panel(u-.055f,1.21f+j*.043f,.074f,.011f,.302f,gold);
                    if(string.IsNullOrEmpty(s.address))break;
                    var number=s.address.Split(' ')[0];
                    if(number.Length<1||number.Length>4||!char.IsDigit(number[0]))break;
                    float x=(fit==null?op.left+op.right:fit.left[oi]+fit.right[oi])*length/2,z=FittedGround-.29f;
                    float d=s.city?.388f:.336f;
                    Box(x,z,.328f,.202f,d,.021f,C(0x183965));
                    Surround(x,z,.322f,.194f,.011f,d+.014f,C(0x668579));
                    MappedArt.Letters(g,number,P(x-.124f,z+.035f,d+.018f),right,front,.248f,.126f,cream);
                    break;
                }
            }
            // Glass and ribbon façades have their own structure. The storey
            // grid for punched windows cannot represent continuous glazing.
            Color32 Glazing(float u,float v,Color32 fallback){
                if(s.film?.Length!=36)return SurveyPaint(fallback,113);
                float x=Clamp(u*6-.5f,0,5),y=Clamp(v*6-.5f,0,5);
                int a=Min(4,(int)x),b=Min(4,(int)y);
                Color32 Row(int offset)=>Color32.Lerp(C(s.film[offset+a]),C(s.film[offset+a+1]),x-a);
                var tint=Color32.Lerp(Row(b*6),Row(b*6+6),y-b);
                return SurveyPaint(Color32.Lerp(fallback,tint,.77f),113);
            }
            void CurtainWall(bool ribbon){
                int columns=Clamp(s.panels,1,64),rows=Clamp(s.bands,1,64);
                bool shops=System.Array.Exists(s.openings,o=>o.kind=="display"||o.kind=="shutter");
                float start=shops?FittedGround:0f;
                var metal=C(0x677477);var gasket=C(0x344346);var satin=C(0xa8b0a9);
                if(shops){
                    float end=0;
                    int sign=0;
                    foreach(var op in s.openings){
                        float l=op.left*length,r=op.right*length;
                        Pier(end,l,0,start);
                        Shop(op,(l+r)*.5f,r-l,sign);
                        if(op.kind is "display" or "shutter")sign++;
                        end=r;
                    }
                    Pier(end,length,0,start);
                    rows=Max(1,rows-RoundToInt(rows*start/s.eave));
                }
                float dx=length/columns,dy=(s.eave-start)/rows;
                for(int j=0;j<rows;j++){
                    float baseY=start+dy*j;
                    if(ribbon)Panel(length*.5f,baseY,length,dy*.34f,.079f,ashlar);
                    float y=baseY+(ribbon?dy*.34f:0);
                    float h=baseY+dy-y;
                    for(int i=0;i<columns;i++){
                        float u=dx*(i+.5f);
                        float value=.92f+.08f*Sin(i*7.9f+j*2.71f+seed%173);
                        var darkPane=Glazing(u/length,y/s.eave,Shade(C(0x536969),value));
                        var lightPane=Glazing(u/length,(y+h)/s.eave,Shade(C(0xa0beb6),value));
                        Wash(u,y,dx,h,.069f,darkPane,lightPane);
                        if(fine)Panel(u,y+h-.051f,dx,.046f,.079f,gasket);
                    }
                    Panel(length*.5f,y,length,.037f,.118f,metal);
                    if(fine)Panel(length*.5f,y+.024f,length,.014f,.124f,satin);
                }
                for(int i=0;i<=columns;i++){
                    float u=i*dx;
                    if(fine)Box(u,start,.049f,s.eave-start,.108f,.087f,metal);
                    else Panel(u,start,.052f,s.eave-start,.111f,metal);
                    Panel(u+.011f,start,.017f,s.eave-start,.156f,satin);
                }
                if(!shops){
                    // Keep entrances recessed into the mullion grid.
                    foreach(var op in s.openings){
                        if(op.kind!="door"||op.right-op.left>.5f)continue;
                        float x=(op.left+op.right)*length*.5f;
                        float w=Min((op.right-op.left)*length,2.38f);
                        float h=Min(FittedGround-.18f,2.61f);
                        Surround(x,.025f,w,h,.059f,.179f,metal);
                        Box(x+w*.31f,.86f,.033f,.54f,.208f,.056f,satin);
                    }
                }
                Band(s.eave-.063f,.09f,.21f,metal);
                if(!shops)Band(0,.099f,.169f,gasket);
            }
            void BuildRelief(){
                if(s.city&&TrialSlots!=null&&TrialSlots.TryGetValue(s.key,out var slot)){
                    s.surface=slot;
                    fit=TrialFits?[slot-1];
                    if(FlatTrial){
                        Surface(0,length,0,s.eave,.025f,false);
                        return;
                    }
                }
                var rgb=s.tint;
                var sample=new Color32((byte)rgb[0],(byte)rgb[1],(byte)rgb[2],0);
                ashlar=Color32.Lerp(stone,sample,.58f);
                if(s.surface>0)ashlar=Color32.Lerp(ashlar,sample,.7f);
                if(s.city&&s.wall=="pale limestone")
                    ashlar=Color32.Lerp(ashlar,C(0xf9deb4),.12f+((seed>>8)&7)*.022f);
                highlight=Shade(ashlar,1.083f);mortar=Shade(ashlar,.8f);
                if(s.city&&s.skin is "glass" or "ribbon"){
                    CurtainWall(s.skin=="ribbon");return;
                }
                float end=0;
                int sign=0;
                for(int oi=0;oi<s.openings.Length;oi++){
                    var op=s.openings[oi];
                    float l=(fit==null?op.left:fit.left[oi])*length,r=(fit==null?op.right:fit.right[oi])*length;
                    Pier(end,l,0,FittedGround);
                    Shop(op,(l+r)*.5f,r-l,sign);
                    if(op.kind is "display" or "shutter")sign++;
                    end=r;
                }
                Pier(end,length,0,FittedGround);
                if(fit!=null&&!fit.stereo){MeasuredFloors();return;}
                bool blind=s.city&&s.skin=="blank";
                if(blind)Pier(0,length,FittedGround,s.eave);
                for(int level=0;!blind&&level<s.rows.Length;level++){
                    var row=s.rows[level];end=0;
                    var trial=fit?.rows[level];
                    int count=trial==null?row.x.Length:trial.bays.Length;
                    float Axis(int i)=>(trial==null?row.x[i]:trial.bays[i].x)*length;
                    float Span(int i)=>trial==null?row.w[i]:trial.bays[i].w*length;
                    for(int i=0;i<count;i++){
                        var bay=trial?.bays[i];
                        float x=Axis(i),w=Span(i);
                        float next=i+1<count?Axis(i+1)-Span(i+1)*.5f:length;
                        float space=Min(x-w*.5f-end,next-x-w*.5f)*.49f;
                        Pier(end,x-w/2,row.bottom,row.top);
                        bool shared=row.rail=="continuous"&&x>=row.left*length&&x<=row.right*length;
                        Sash(row,bay==null?i:bay.original,level,x,w,space,shared,bay);
                        end=x+w*.5f;
                    }
                    Pier(end,length,row.bottom,row.top);
                    if(row.rail=="continuous")
                        Guard((row.left+row.right)*.5f*length,row.bottom+.265f,(row.right-row.left)*length,
                              trial==null?1.016f:trial.depth,true);
                    if(level==0||row.crown!="plain"){
                        Band(row.bottom-.055f,.10f,.302f,highlight);
                        if(fine)Band(row.bottom-.123f,.069f,.229f,mortar);
                    }
                }
                float h=s.eave;
                Band(h-.26f,.143f,.335f,ashlar);Band(h-.119f,.149f,.49f,highlight);
                if(fine){
                    if(s.cornice!="plain"){
                        Band(h-.392f,.062f,.292f,mortar);
                        Band(h-.334f,.067f,.302f,highlight);
                    }
                    if(s.cornice=="dentils")
                        for(float u=.18f;u<length;u+=.302f)Box(u,h-.389f,.137f,.15f,.297f,.177f,highlight);
                    for(int j=0;j<2;j++){
                        float x=j==0?.098f:length-.098f;
                        if(s.pilasters){
                            Box(x,.13f,.18f,h-.47f,.22f,.137f,ashlar);
                            Box(x,h-.52f,.26f,.14f,.227f,.19f,highlight);
                        }
                    }
                    var zinc=C(0x8b8984);
                    Box(.062f,.04f,.079f,h-.254f,.31f,.086f,zinc);
                    for(float z=.95f;z<h-.4f;z+=2.2f)Box(.063f,z,.107f,.056f,.308f,.11f,iron);
                }
                if(s.rows.Length==0)return;
                if((s.surface>0||s.city)&&fine)StreetHardware();
                var last=s.rows[s.rows.Length-1];
                for(int i=0;i<last.x.Length;i++)RoofBay(i,last.x[i]*length,h);
            }
        }
    }
}
