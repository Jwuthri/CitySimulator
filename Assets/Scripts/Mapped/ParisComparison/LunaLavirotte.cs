using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    public static partial class MappedArt
    {
        // Avenue Rapp. All ornament is built in the plane of the surveyed frontage.
        sealed class LavirotteFace
        {
            readonly Geo g;
            readonly Vector3 center, right, normal;
            readonly float yaw;
            readonly bool detail;
            static readonly Color32 Sand=C(0xb79a72), LightStone=C(0xd1b58c),
                Umber=C(0x806044), Clay=C(0x9e674b), Deep=C(0x544635),
                Glaze=C(0x458d79), GreenHi=C(0x79a38a), Bronze=C(0x7b7050),
                Iron=C(0x343c35), GlassDark=C(0x283b3a), GlassMid=C(0x496062),
                Slate=C(0x484c48), Gold=C(0xb69a62), Wood=C(0x553b2c);
            public LavirotteFace(Geo g,Vector3 center,Vector3 normal,bool detail){
                this.g=g;this.center=center;this.normal=normal;this.detail=detail;
                right=Vector3.Cross(normal,Vector3.up);
                yaw=Atan2(-right.z,right.x)*Rad2Deg;
            }
            Vector3 P(float x,float y,float d)=>center+right*x+Vector3.up*y+normal*d;
            void Panel(float l,float b,float r,float t,float d,Color32 c){
                g.Quad(P(l,b,d),P(l,t,d),P(r,t,d),P(r,b,d),c);
            }
            void Block(float x,float y,float d,float w,float h,float depth,Color32 c){
                g.Box(P(x,y,d),new Vector3(w,h,depth),c,yaw);
            }
            void Line(float x,float y,float d,float xx,float yy,float dd,float width,Color32 c){
                g.Beam(P(x,y,d),P(xx,yy,dd),width,c);
            }
            void Oval(float x,float y,float d,float rx,float ry,float rz,Color32 c,int steps=10){
                // Low relief ellipsoids, with a forward-facing cap.
                int bands=4;
                for(int j=0;j<bands;j++){
                    float a0=PI*.5f*j/bands,a1=PI*.5f*(j+1)/bands;
                    for(int i=0;i<steps;i++){
                        float t0=2*PI*i/steps,t1=2*PI*(i+1)/steps;
                        Vector3 V(float a,float t)=>P(x+rx*Cos(a)*Cos(t),y+ry*Cos(a)*Sin(t),d+rz*Sin(a));
                        g.Quad(V(a0,t0),V(a1,t0),V(a1,t1),V(a0,t1),c);
                    }
                }
            }
            void Curve(float x,float y,float d,float rx,float ry,float start,float end,float width,Color32 c,int count=12){
                float px=x+rx*Cos(start),py=y+ry*Sin(start);
                for(int i=1;i<=count;i++){
                    float a=Lerp(start,end,i/(float)count),nx=x+rx*Cos(a),ny=y+ry*Sin(a);
                    Line(px,py,d,nx,ny,d,width,c);px=nx;py=ny;
                }
            }
            void Scroll(float x,float y,float d,float radius,int sign,Color32 c){
                if(!detail)return;
                float px=x+radius*sign,py=y;
                for(int i=1;i<=14;i++){
                    float a=i*PI*2.05f/14,rr=radius*(1-i/17f);
                    float nx=x+sign*rr*Cos(a),ny=y+rr*Sin(a);
                    Line(px,py,d,nx,ny,d,.045f,c);px=nx;py=ny;
                }
            }
            void ArchBand(float x,float spring,float d,float rx,float ry,float thick,Color32 c,int count=18){
                for(int i=0;i<count;i++){
                    float a=PI*i/count,b=PI*(i+1)/count;
                    g.Quad(P(x+rx*Cos(b),spring+ry*Sin(b),d),
                        P(x+(rx+thick)*Cos(b),spring+(ry+thick)*Sin(b),d+.015f),
                        P(x+(rx+thick)*Cos(a),spring+(ry+thick)*Sin(a),d+.015f),
                        P(x+rx*Cos(a),spring+ry*Sin(a),d),c);
                }
            }
            // The opening has a shaped head, stone reveals, separate panes and raised frames.
            void Window(float x,float bottom,float w,float h,float arch,Color32 trim,bool mullion=true){
                float l=x-w/2,r=x+w/2,top=bottom+h,spring=top-arch;
                Panel(l-.10f,bottom-.09f,r+.10f,spring+.02f,.025f,Deep);
                Panel(l,bottom,r,spring,.045f,GlassDark);
                if(arch>0){
                    for(int i=0;i<14;i++){
                        float a=PI*i/14,b=PI*(i+1)/14;
                        g.Tri(P(x,spring,.045f),P(x+w*.5f*Cos(b),spring+arch*Sin(b),.045f),
                            P(x+w*.5f*Cos(a),spring+arch*Sin(a),.045f),GlassDark);
                    }
                    ArchBand(x,spring,.17f,w*.5f,arch,.16f,trim);
                }else Block(x,top+.055f,.12f,w+.30f,.13f,.24f,trim);
                float paneTop=spring-.04f;
                if(paneTop>bottom+.15f){
                    Panel(l+.09f,bottom+.08f,x-.035f,paneTop,.054f,GlassMid);
                    Panel(x+.035f,bottom+.08f,r-.09f,paneTop,.054f,GlassMid);
                    // A narrow reflected sky edge in each pane.
                    if(detail){
                        Panel(l+.13f,bottom+.14f,l+.17f,paneTop-.06f,.06f,C(0x667673));
                        Panel(x+.13f,bottom+.14f,x+.16f,paneTop-.06f,.06f,C(0x627572));
                    }
                }
                Block(l-.055f,(bottom+spring)*.5f,.14f,.11f,spring-bottom,.23f,trim);
                Block(r+.055f,(bottom+spring)*.5f,.14f,.11f,spring-bottom,.23f,trim);
                Block(x,bottom-.06f,.19f,w+.36f,.14f,.39f,trim);
                if(mullion){
                    Block(x,(bottom+top)*.5f,.095f,.065f,h,.09f,LightStone);
                    Block(x,bottom+h*.67f,.10f,w,.055f,.09f,LightStone);
                }
            }
            void Rail(float l,float r,float y,float depth,float h,bool stone){
                Block((l+r)*.5f,y,depth,r-l+.08f,.11f,.15f,stone?LightStone:Iron);
                Block((l+r)*.5f,y+h,depth,r-l+.12f,.11f,.16f,stone?LightStone:Iron);
                int n=Max(2,CeilToInt((r-l)/(stone ? .34f : .23f)));
                for(int i=0;i<=n;i++){
                    float x=Lerp(l,r,i/(float)n);
                    if(stone){
                        Block(x,y+h*.48f,depth,.075f,h*.86f,.075f,LightStone);
                        if(detail) Oval(x,y+h*.49f,depth+.02f,.085f,h*.22f,.075f,Sand,6);
                    }else{
                        Line(x,y,depth,x,y+h,depth,.037f,Iron);
                        if(detail && i<n && (i&1)==0){
                            Curve(x+(r-l)/n*.5f,y+h*.50f,depth,.085f,.19f,0,2*PI,.028f,Iron,8);
                        }
                    }
                }
            }
            void Balcony(float x,float y,float w,float depth,bool stone){
                int n=12;
                float Front(float t)=>.28f+depth*Sqrt(Max(0,1-t*t));
                for(int i=0;i<n;i++){
                    float a=-1+2*i/(float)n,b=-1+2*(i+1)/(float)n;
                    float xa=x+w*.5f*a,xb=x+w*.5f*b,da=Front(a),db=Front(b);
                    g.Quad(P(xb,y,0),P(xb,y,db),P(xa,y,da),P(xa,y,0),LightStone);
                    g.Quad(P(xa,y,da),P(xb,y,db),P(xb,y-.22f,db),P(xa,y-.22f,da),Sand);
                    Line(xa,y+.12f,da,xb,y+.12f,db,.075f,stone?Sand:Iron);
                    Line(xa,y+.86f,da,xb,y+.86f,db,.085f,stone?LightStone:Iron);
                    Line(xa,y+.12f,da,xa,y+.86f,da,stone ? .095f : .04f,stone?Sand:Iron);
                    if(detail&&!stone && i%2==0)Scroll(xa,y+.49f,da,.16f,1,Iron);
                }
                if(detail) for(int i=-1;i<=1;i++){
                    float xx=x+i*w*.29f;
                    Oval(xx,y-.29f,.31f,.20f,.30f,.21f,Clay);
                    Scroll(xx,y-.31f,.53f,.16f,i<0?-1:1,Gold);
                }
            }
            void FlowerBox(float x,float y,float w,float d,int seed){
                Block(x,y,d,w,.18f,.28f,Umber);
                int n=Max(4,RoundToInt(w*4));
                for(int i=0;i<n;i++){
                    uint h=Hash((uint)(seed*81+i*173));
                    float xx=x-w*.46f+w*.92f*i/(n-1f);
                    float yy=y+.13f+(h%13)*.015f;
                    Oval(xx,yy,d,.15f,.17f,.14f, i%2==0?Glaze:C(0x507b4e),6);
                    if(i%2==0)Oval(xx,yy+.12f,d+.08f,.09f,.09f,.09f,i%3==0?C(0xd86779):C(0xa83f55),6);
                }
            }
            void Masonry(float width,float height,bool front){
                Panel(-width/2,0,width/2,height,0,Sand);
                if(!detail)return;
                float course=.48f;
                for(int row=0;row<CeilToInt(height/course);row++){
                    float b=row*course+.013f,t=Min(height,(row+1)*course-.012f);
                    float step=1.05f;
                    for(int col=-1;col<CeilToInt(width/step)+1;col++){
                        float l=Max(-width/2,-width/2+col*step+(row%2)*step*.5f+.012f);
                        float r=Min(width/2,-width/2+(col+1)*step+(row%2)*step*.5f-.012f);
                        if(r<=l||t<=b)continue;
                        uint h=Hash((uint)(row*137+col*57+1300));
                        Color32 baseCol=front?(b<7.8f?Sand:b<16.3f?C(0x927658):C(0x926b4f)):C(0xa48a6a);
                        Color32 tint=Color32.Lerp(baseCol,(h&1)==0?LightStone:Umber,(h%10)*.014f);
                        Panel(l,b,r,t,.006f,tint);
                    }
                }
            }
            public void Side(float width,float height,int index){
                Masonry(width,height,false);
                if(width<1.5f)return;
                int count=Max(1,FloorToInt(width/2.8f));
                float spacing=width/count;
                for(int floor=0;floor<5;floor++){
                    float y=1+floor*3.85f;
                    if(y+2.3f>height)continue;
                    for(int k=0;k<count;k++){
                        float x=-width/2+spacing*(k+.5f);
                        Window(x,y,Min(1.18f,spacing*.6f),2.18f,0,Sand,detail);
                    }
                    Block(0,y-.37f,.08f,width,.12f,.17f,Umber);
                }
            }
            public void Front(float width,float height){
                Masonry(width,height,true);
                // Limestone plinth and the ground-floor portal.
                Block(0,.20f,.10f,width,.40f,.22f,Umber);
                foreach(float x in new[]{-5.45f,-2.6f,5.25f}){
                    Window(x,.65f,1.45f,2.85f,0,LightStone);
                    if(detail)for(int j=-2;j<=2;j++)Line(x+j*.23f,.78f,.25f,x+j*.23f,2.8f,.25f,.035f,Iron);
                }
                float door=1.65f;
                Window(door,.14f,2.08f,3.43f,.68f,Clay,false);
                Panel(door-.92f,.17f,door+.92f,2.64f,.09f,Wood);
                Block(door,1.42f,.16f,.065f,2.53f,.12f,Umber);
                for(int s=-1;s<=1;s+=2){
                    float x=door+s*.48f;
                    Panel(x-.33f,.44f,x+.33f,1.35f,.11f,C(0x654734));
                    Panel(x-.33f,1.55f,x+.33f,2.47f,.11f,GlassDark);
                    Curve(x,2.04f,.20f,.29f,.41f,0,2*PI,.045f,Bronze);
                    Oval(door+s*.13f,1.43f,.24f,.055f,.12f,.065f,Gold,8);
                    for(int j=0;j<4;j++){
                        float xx=door+s*(1.19f+.11f*Sin(j*1.4f)),yy=.55f+j*.79f;
                        Oval(xx,yy,.25f,.19f,.30f,.16f,Sand);
                        Scroll(xx,yy,.42f,.17f,s,Gold);
                    }
                }
                // First storey: four arched openings and continuous balustrade.
                foreach(float x in new[]{-5.35f,-2.05f,1.28f,4.65f}){
                    Window(x,4.15f,1.70f,2.75f,.66f,LightStone);
                    ArchBand(x,6.24f,.27f,1.02f,.86f,.20f,Sand);
                    if(detail){
                        Oval(x,7.15f,.28f,.20f,.27f,.15f,Gold);
                        FlowerBox(x,4.21f,1.35f,.43f,(int)(x*30));
                    }
                }
                Block(0,7.55f,.20f,width+.12f,.27f,.50f,LightStone);
                Rail(-width/2+.18f,width/2-.18f,7.70f,.40f,.72f,true);
                // Rectangular apartment windows.
                foreach(float x in new[]{-5.45f,-1.9f,1.3f,4.65f})
                    Window(x,8.48f,1.25f,2.66f,0,LightStone);
                Block(0,11.53f,.10f,width,.12f,.25f,Umber);
                Window(-5.45f,11.85f,1.42f,3.16f,.13f,LightStone);
                Balcony(-5.45f,11.76f,2.05f,.53f,false);
                // Great central bay and its broad, shallow ceramic arch.
                Window(-.25f,12.05f,3.30f,3.35f,.53f,LightStone);
                Balcony(-.25f,12.02f,5.15f,1.02f,false);
                if(detail) FlowerBox(-.25f,12.84f,3.8f,1.19f,17);
                for(int i=0;i<26;i++){
                    float a=PI*i/26,b=PI*(i+1)/26;
                    float xa=-.05f+4.04f*Cos(a),xb=-.05f+4.04f*Cos(b);
                    float ya=14.60f+1.53f*Sin(a),yb=14.60f+1.53f*Sin(b);
                    Line(xa,ya,.33f,xb,yb,.33f,.23f,Clay);
                    if(detail)Line(xa,ya+.13f,.39f,xb,yb+.13f,.39f,.065f,Gold);
                }
                // Oval window in its asymmetric right-hand oriel.
                Oval(5.05f,14.05f,.06f,.77f,1.30f,.05f,GlassDark,20);
                Curve(5.05f,14.05f,.23f,.80f,1.32f,0,2*PI,.15f,LightStone,24);
                Line(5.05f,12.84f,.24f,5.05f,15.27f,.24f,.065f,LightStone);
                Line(4.31f,14.05f,.24f,5.79f,14.05f,.24f,.055f,LightStone);
                Balcony(5.05f,12.35f,2.34f,.62f,true);
                if(detail){
                    Scroll(3.89f,12.39f,.47f,.38f,-1,Clay);
                    Scroll(6.19f,12.39f,.47f,.38f,1,Clay);
                }
                // Loggia with glazed green ceramic columns and arched heads.
                Block(0,16.42f,.21f,width+.10f,.27f,.52f,Umber);
                for(int i=0;i<4;i++){
                    float x=-5.25f+i*3.48f;
                    Window(x,16.79f,2.32f,3.24f,.72f,Clay);
                    Rail(x-1.12f,x+1.12f,16.79f,.24f,.62f,true);
                    ArchBand(x,19.31f,.26f,1.20f,.76f,.18f,Gold);
                }
                for(int i=0;i<=4;i++){
                    float x=-7.0f+i*3.48f;
                    Block(x,18.18f,.19f,.29f,2.60f,.32f,Glaze);
                    Block(x,16.85f,.22f,.43f,.23f,.42f,Gold);
                    Block(x,19.49f,.22f,.45f,.22f,.42f,Gold);
                    if(detail)Oval(x,19.64f,.25f,.24f,.22f,.19f,Clay);
                }
                Block(0,20.39f,.22f,width+.28f,.27f,.55f,Umber);
                Block(0,20.58f,.22f,width+.34f,.12f,.60f,Gold);
            }
            public void Dormers(float width){
                // Upright dormers project through the steep slate roof.
                for(int i=0;i<4;i++){
                    float x=-5.20f+i*3.48f;
                    Block(x,22.02f,-.16f,2.05f,2.55f,.82f,Clay);
                    WindowAtDormer(x);
                    Rail(x-1.12f,x+1.12f,20.76f,.43f,.57f,false);
                    if(detail){
                        for(int s=-1;s<=1;s+=2){
                            float xx=x+s*1.15f;
                            Oval(xx,22.95f,.26f,.19f,.38f,.20f,Gold);
                            Oval(xx,23.29f,.28f,.14f,.17f,.16f,Sand);
                            Scroll(xx,22.66f,.42f,.21f,s,Gold);
                        }
                    }
                }
            }
            void WindowAtDormer(float x){
                // The backing is forward of the dormer mass.
                Panel(x-.78f,20.95f,x+.78f,23.12f,.275f,GlassDark);
                Panel(x-.65f,21.10f,x+.65f,23.00f,.285f,C(0xa9aaa0));
                Block(x,22.05f,.31f,.055f,1.94f,.09f,Sand);
                for(int j=0;j<7;j++)Block(x,21.22f+j*.25f,.31f,1.28f,.025f,.045f,C(0x777c74));
                Block(x,23.17f,.26f,1.79f,.16f,.26f,Gold);
                ArchBand(x,23.19f,.27f,.84f,.35f,.15f,Clay,12);
            }
        }

        internal static void LunaLavirotte(Geo g,MapFeature f,int lod){
            int n=PhotoFacade.Faces(f);
            if(n<3)return;
            float bottom=Max(0,f.minHeight);
            float eave=Min(20.65f,f.height-3.6f);
            bool detail=lod!=Far;
            for(int i=0;i<n;i++){
                float width=PhotoFacade.Width(f,i);
                if(width<.05f)continue;
                PhotoFacade.Facing(f,i,out var mid,out var normal);
                mid.y=0;
                var face=new LavirotteFace(g,mid,normal,detail);
                if(i==11){
                    face.Front(width,eave);
                    face.Dormers(width);
                }else face.Side(width,eave,i);
            }
            // Offset the entire survey ring to retain the rear wing and its roof.
            float sign=Mathf.Sign(PhotoFacade.Area(f,0,n));
            var inset=new Vector3[n];
            for(int i=0;i<n;i++){
                var a=f.points[(i+n-1)%n];var b=f.points[i];var c=f.points[(i+1)%n];
                var e1=(b-a).normalized;var e2=(c-b).normalized;
                var inward1=-Right(e1)*sign;var inward2=-Right(e2)*sign;
                var bis=(inward1+inward2).normalized;
                float dist=Min(2.8f,1.8f/Max(.42f,Vector3.Dot(bis,inward1)));
                inset[i]=b+bis*dist;
            }
            float roofTop=f.height-.65f;
            Color32 slate=C(0x494b45),edge=C(0x666356);
            for(int i=0;i<n;i++){
                int j=(i+1)%n;
                var a=At(f.points[i],eave);var b=At(f.points[j],eave);
                var u=At(inset[i],roofTop);var v=At(inset[j],roofTop);
                // Survey winding is normalized for the exterior face.
                if(sign>0)g.Quad(a,u,v,b,slate);else g.Quad(b,v,u,a,slate);
                if(detail){
                    // Rows of small overlapping slate courses.
                    for(int row=1;row<12;row++){
                        float t=row/12f;
                        var p=Vector3.Lerp(a,u,t);var q=Vector3.Lerp(b,v,t);
                        g.Beam(p+Vector3.up*.018f,q+Vector3.up*.018f,.027f,edge);
                        int count=Max(1,RoundToInt((q-p).magnitude/.65f));
                        for(int k=0;k<count;k++){
                            float s=(k+(row%2)*.5f)/count;
                            var lo=Vector3.Lerp(p,q,s);
                            var hi=Vector3.Lerp(Vector3.Lerp(a,u,(row+1)/12f),Vector3.Lerp(b,v,(row+1)/12f),s);
                            g.Beam(lo+Vector3.up*.018f,hi+Vector3.up*.018f,.018f,edge);
                        }
                    }
                }
            }
            // The survey triangulation preserves the concave plan on the upper roof.
            if(f.triangles!=null)for(int i=0;i+2<f.triangles.Length;i+=3){
                int ia=f.triangles[i],ib=f.triangles[i+1],ic=f.triangles[i+2];
                if(ia>=n||ib>=n||ic>=n)continue;
                var a=At(inset[ia],roofTop);var b=At(inset[ib],roofTop);var c=At(inset[ic],roofTop);
                if(Vector3.Cross(b-a,c-a).y<0)g.Tri(a,c,b,slate);else g.Tri(a,b,c,slate);
            }
            if(bottom>.05f)g.SurveyCap(f,bottom,C(0x806044),true);
        }
    }
}
