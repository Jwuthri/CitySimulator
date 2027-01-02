using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // One reusable near mesh per vehicle. Units are metres, +Z is the front axle.
    internal static class StreetVehicles
    {
        static readonly string[] Registrations={"TH 281","TH 604","TH 953","TH 137","TC 429","EV 572","TR 386","VN 715"};
        static readonly string[] Labels = {
            "Compact", "Sport coupe", "Station wagon", "SUV", "City taxi", "Luxury EV", "Box truck", "Cargo van"
        };
        public static string Name(int model) => (uint)model<Labels.Length ? Labels[model] : "Vehicle";

        // Stable per-owner rolls keep driving, searching and parked cars alike.
        // Compact, wagon and crossover make up the everyday fleet. Sports
        // and luxury cars are uncommon even in the highest income tier.
        internal static int PrivateModel(int owner,int incomeTier=0){
            uint roll=Hash((uint)owner+839u)%1000;
            if(incomeTier==1)return roll<650?0:roll<902?2:roll<997?3:roll<999?5:1;
            if(incomeTier==3)return roll<226?0:roll<522?2:roll<890?3:roll<970?5:1;
            return roll<450?0:roll<750?2:roll<974?3:roll<994?5:1;
        }

        // Background traffic also includes working vehicles and passing cabs.
        internal static int PassingModel(int id){
            uint role=Hash((uint)id+21751u)%100;
            return role<3?6:role<10?7:role<12?4:PrivateModel(id);
        }

        readonly struct Silhouette
        {
            public readonly float width,length,belt,roof,radius,axle,rear,front,backTop,frontTop;
            public readonly Color32 paint;
            public Silhouette(int hex,float width,float length,float belt,float roof,float radius,float axle,
                float rear,float backTop,float frontTop,float front)
            {
                paint=C(hex);this.width=width;this.length=length;this.belt=belt;this.roof=roof;
                this.radius=radius;this.axle=axle;
                this.rear=rear;this.backTop=backTop;this.frontTop=frontTop;this.front=front;
            }
        }

        // Rear deck, rear roof, front roof and cowl independently set the glass rake.
        static readonly Silhouette[] Models = {
            new Silhouette(0xd4d1c9,1.77f,3.86f,.895f,1.51f,.300f,1.223f,-1.758f,-1.370f, .452f,1.130f),
            new Silhouette(0x76241f,1.87f,4.39f,.808f,1.28f,.315f,1.402f,-1.700f, -.660f, .300f,1.162f),
            new Silhouette(0x455e6b,1.82f,4.25f,.925f,1.49f,.315f,1.353f,-1.983f,-1.761f, .517f,1.218f),
            new Silhouette(0xb9bec0,1.93f,4.43f,1.06f,1.73f,.364f,1.411f,-2.067f,-1.723f, .654f,1.245f),
            new Silhouette(0xe9a023,1.81f,4.10f,.934f,1.48f,.306f,1.278f,-1.676f,-1.014f, .468f,1.172f),
            new Silhouette(0x28445d,1.87f,4.48f,.874f,1.39f,.332f,1.451f,-1.921f, -.915f, .421f,1.447f),
            new Silhouette(0xf6ead4,2.03f,5.32f,1.10f,2.09f,.384f,1.682f,  .732f,  .784f,1.843f,2.361f),
            new Silhouette(0x8f989a,2.03f,5.32f,1.05f,2.14f,.371f,1.667f,-2.543f,-2.462f,1.442f,2.155f)
        };
        static readonly Color32 Black=C(0x13191e), Rubber=C(0x222427), Steel=C(0x506170), Alloy=C(0xb6c4c9),
            Chrome=C(0xe5eeee), Red=C(0xee3323,95), Brake=C(0xfc473b,170), Amber=C(0xff9528,135),
            LED=C(0xf1feff,241), Blue=C(0x364450), Glass=C(0x14222b), Sky=C(0x8dbece),
            Asphalt=C(0x29313e), Under=C(0x121e23), Teal=C(0x187783), Orange=C(0x925437);

        public static void Build(Geo g,int model)
        {
            int k=(uint)model<Models.Length ? model : 0;
            new Body(g,k,Models[k]).Draw();
        }

        // Static parking is baked into whole blocks. Use the compact silhouette
        // with single-face lamps and hubs instead of the moving car's full trim.
        public static void Parked(Geo g,Vector3 center,int direction,Color32 paint)
        {
            if(g.assemblingFacade)return;
            if(g.streetLibrary!=null){
                int type=PrivateModel(RoundToInt(g.origin.x*10)*73856093 ^ RoundToInt(g.origin.z*10)*19349663 ^ direction);
                g.PlaceStreetModel(type,center,direction<0?180:0);
                return;
            }
            var origin=g.origin;
            float yaw=g.yaw;
            // Site scaling affects the driveway position, never the car itself.
            var scale=g.scale;
            g.origin+=Quaternion.Euler(0,yaw,0)*Vector3.Scale(center,scale);
            g.scale=Vector3.one;
            if(direction<0)g.yaw+=180;
            var lower=Glass;var upper=Blue;
            if(g.urbanSurfaces){lower.a=upper.a=13;paint.a=14;}
            g.CappedBox(.172f,0,1.77f,.72f,3.86f,.158f,.089f,paint);
            g.CappedBox(1.416f,-.436f,1.414f,.095f,1.87f,.088f,.057f,paint);
            for(int s=-1;s<=1;s+=2){
                if(g.urbanSurfaces){
                    var end=new Vector3(0,.432f,s*1.941f);
                    var dx=Vector3.right*s*.493f;
                    var dy=Vector3.up*.085f;
                    g.Quad(end-dx-dy,end+dx-dy,end+dx+dy,end-dx+dy,s>0?Black:Steel);
                    end+=Vector3.forward*s*.005f;
                    dx*=.39f;dy*=.64f;
                    g.Quad(end-dx-dy,end+dx-dy,end+dx+dy,end-dx+dy,Chrome);
                    g.Box(s*.935f,.985f,.83f,.196f,.093f,.104f,paint);
                    g.Box(s*.886f,.246f,0,.018f,.065f,1.87f,Black);
                }
                var a=new Vector3(s*.785f,.89f,-1.698f);
                var b=new Vector3(s*.785f,.89f,1.135f);
                var c=new Vector3(s*.674f,1.437f,.452f);
                var d=new Vector3(s*.674f,1.437f,-1.33f);
                if(s>0)g.Quad(a,d,c,b,lower,upper,upper,lower);
                else g.Quad(a,b,c,d,lower,lower,upper,upper);
                var lo=new Vector3(-s*.785f,.89f,s>0?b.z:a.z);
                var hi=new Vector3(-s*.674f,c.y,s>0?c.z:d.z);
                g.Quad(lo,new Vector3(-lo.x,lo.y,lo.z),new Vector3(-hi.x,hi.y,hi.z),hi,lower,lower,upper,upper);
                g.Beam(b,c,.069f,paint);
                g.Beam(a,d,.093f,paint);
                g.Beam(new Vector3(s*.786f,.89f,-.18f),new Vector3(s*.675f,c.y,-.18f),.082f,Black);
                for(int end=-1;end<=1;end+=2){
                    var lamp=new Vector3(s*.52f,.637f,end*1.936f);
                    var dx=Vector3.right*(end*.181f);
                    var dy=Vector3.up*.072f;
                    g.Quad(lamp-dx-dy,lamp+dx-dy,lamp+dx+dy,lamp-dx+dy,end>0?LED:Brake);
                    var hub=new Vector3(s*.918f,.3f,end*1.22f);
                    var last=Vector3.up*.3f;
                    for(int j=1;j<=8;j++){
                        float t=j*PI*.25f;
                        var next=new Vector3(0,Cos(t),s*Sin(t))*.3f;
                        g.Quad(hub+last*.55f,hub+last,hub+next,hub+next*.55f,Rubber);
                        g.Tri(hub,hub+last*.55f,hub+next*.55f,Steel,j%2==0?Chrome:Black,Alloy);
                        var inset=Vector3.left*(s*.201f);
                        if(last.y<0 || next.y<0)
                            g.Quad(hub+last+inset,hub+next+inset,hub+next,hub+last,Under);
                        last=next;
                    }
                }
            }
            g.origin=origin;
            g.scale=scale;
            g.yaw=yaw;
        }

        // Front faces on mirrored panels have reversed winding. Keeping identical
        // cross sections on both sides also makes exact wheel arches inexpensive.
        sealed class Body
        {
            readonly Geo g;
            readonly int k;
            readonly Silhouette shape;
            readonly bool sport,ev,suv,van,truck,commercial,longRoof;
            readonly float w,l,h,r,arch,axle,ride,roof,xBase,xTop;
            readonly Color32 paint,shade,shine,trim;

            public Body(Geo geo,int model,Silhouette spec)
            {
                g=geo;k=model;shape=spec;
                sport=k==1;ev=k==5;van=k==7;truck=k==6;suv=k==3;commercial=truck||van;
                longRoof=k==2||suv;
                w=spec.width*.5f;l=spec.length*.5f;h=spec.belt;r=spec.radius;
                arch=r+(suv?.062f:.037f);axle=spec.axle;
                ride=sport?.138f:suv?.235f:commercial?.261f:.183f;
                roof=spec.roof;
                xBase=w*(commercial?.934f:.899f);
                xTop=w*(commercial?.869f:longRoof?.813f:sport?.723f:.762f);
                paint=Bay.World==7 && (k==3 || k==4) ? C(0xe69b19):shape.paint;
                paint.a=2;
                shade=Color32.Lerp(paint,Black,.24f);shade.a=2;
                shine=Color32.Lerp(paint,Chrome,.13f);shine.a=2;
                trim=suv||commercial?Asphalt:shade;
            }

            public void Draw()
            {
                g.Box(0,ride+.105f,0,(w-.18f)*2,.215f,l*1.89f,Under);
                for(int side=-1;side<=1;side+=2)
                {
                    Shell(side);
                    Wheel(side,-axle);Wheel(side,axle);
                    SideDetails(side);
                }
                Cabin();
                End(1);End(-1);
                if(truck)Freight();
                if(van)Van();
                if(k==4 || (Bay.World==7 && k==3))Taxi();
            }

            void Face(int side,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
            {
                if(side>0)g.Quad(a,b,c,d,color);else g.Quad(a,d,c,b,color);
            }
            void Triangle(int side,Vector3 a,Vector3 b,Vector3 c,Color32 ca,Color32 cb,Color32 cc)
            {
                if(side>0)g.Tri(a,b,c,ca,cb,cc);else g.Tri(a,c,b,ca,cc,cb);
            }

            readonly struct Cross
            {
                public readonly Vector3 sill,waist,edge,ridge,deck;
                public Cross(float x,float z,float bottom,float height)
                {
                    sill=new Vector3(x,bottom,z);
                    waist=new Vector3(x,height-.109f,z);
                    edge=new Vector3(x*.96f,height-.033f,z);
                    ridge=new Vector3(x*.91f,height,z);
                    deck=new Vector3(0,height+.023f,z);
                }
            }
            Cross Section(int side,float z,float bottom)
            {
                float fraction=Clamp01((Abs(z)-l+.46f)/.46f);
                fraction*=fraction;
                float taper=(commercial?.055f:.146f)*fraction;
                if(!commercial)taper+=.013f*(1-Clamp01(Abs(z)/axle));
                float dip=z<0?.054f:commercial?.051f:sport?.164f:.128f;
                return new Cross(side*w*(1-taper),z,bottom,h-dip*fraction);
            }
            void Panel(int side,Cross a,Cross b)
            {
                // A rolled lower door and shoulder break up the flat side reflection.
                Vector3 Fold(Cross c,float t,float offset)=>Vector3.Lerp(c.sill,c.waist,t)+Vector3.right*(side*offset*Clamp01((l-Abs(c.sill.z))/.25f));
                var a1=Fold(a,.21f,.012f);var b1=Fold(b,.21f,.012f);
                var a2=Fold(a,.76f,.016f);var b2=Fold(b,.76f,.016f);
                Face(side,a.sill,a1,b1,b.sill,shade);
                Face(side,a1,a2,b2,b1,paint);
                Face(side,a2,a.waist,b.waist,b2,paint);
                Face(side,a.waist,a.edge,b.edge,b.waist,shine);
                Face(side,a.edge,a.ridge,b.ridge,b.edge,paint);
                var left=Vector3.Lerp(a.ridge,a.deck,.26f)+Vector3.up*.013f;
                var right=Vector3.Lerp(b.ridge,b.deck,.26f)+Vector3.up*.013f;
                Face(side,a.ridge,left,right,b.ridge,paint);
                Face(side,left,a.deck,b.deck,right,paint);
            }
            void Shell(int side)
            {
                int start=g.Count;
                var last=Section(side,-l,ride);
                void Add(float z,float y)
                {
                    var next=Section(side,z,y);
                    Panel(side,last,next);
                    last=next;
                }
                Add(-l+.064f,ride);Add(-l+.179f,ride);
                float flare=suv?.062f:.028f;
                Color32 liner=suv||commercial?Rubber:shade;
                for(int q=-1;q<=1;q+=2)
                {
                    float mid=q*axle;
                    Add(mid-arch,ride);
                    // The lip curves around an open wheel well. Its inner wall
                    // continues into the dark recess behind the tyre.
                    last=Section(side,mid-arch,r);
                    for(int i=1;i<=8;i++){
                        float a=i*(PI/8);
                        var prev=last;
                        Add(mid-arch*Cos(a),r+arch*Sin(a));
                        var p=prev.sill;var u=last.sill;
                        var inward=Vector3.left*(side*.225f);
                        Face(side,p,u,u+inward,p+inward,Under);
                        var hub=new Vector3(side*w,r,mid);
                        var lift=new Vector3(side*.009f,0,0);
                        Face(side,p+lift,p+lift+(p-hub).normalized*flare,u+lift+(u-hub).normalized*flare,u+lift,liner);
                    }
                    last=Section(side,mid+arch,ride);
                }
                Add(l-.179f,ride);Add(l-.064f,ride);
                Add(l,ride);
                g.SmoothPanel(start);
                float inset=axle-arch;
                g.Box(side*(w-.021f),ride+.027f,0,.059f,.109f,2*inset,trim);
                if(ev||suv)g.Box(side*(w+.013f),ride+.093f,0,.018f,.031f,2*inset,Alloy);
                g.Box(side*(w-.244f),ride+r*.71f,0,.058f,1.42f*r,2*l-.4f,Under);
            }

            // Sidewall, bright machined lip, dark brake disc and inset spokes.
            void Wheel(int s,float z)
            {
                float rim=sport||ev?.712f:commercial?.538f:.62f;
                float outer=w-.009f;
                Vector3 Point(float angle,float radius,float depth)
                    => new Vector3(s*(outer+depth),r+Sin(angle)*r*radius,z+Cos(angle)*r*radius);
                int n=sport||ev?24:18;
                for(int i=0;i<n;i++)
                {
                    float a=i*(2*PI/n),b=(i+1)*(2*PI/n);
                    var p=Point(a,.952f,0);var q=Point(b,.952f,0);
                    var u=Point(a,rim,.012f);var v=Point(b,rim,.012f);
                    var innerA=Point(a,rim-.08f,.016f);var innerB=Point(b,rim-.08f,.016f);
                    Face(s,Point(a,1,-.221f),p,q,Point(b,1,-.221f),Under);
                    Face(s,p,u,v,q,Rubber);
                    Face(s,u,innerA,innerB,v,ev?Alloy:Chrome);
                    Triangle(s,innerA,Point(0,0,.016f),innerB,Steel,Black,Steel);
                }
                int spokes=ev?7:sport?6:5;
                for(int i=0;i<spokes;i++)
                {
                    float a=i*(2*PI/spokes),theta=ev?.32f:.141f;
                    float f=ev?.21f:.04f;
                    Face(s,Point(a-theta,rim-.053f,.023f),Point(a-f,.081f,.031f),
                         Point(a+.66f,.081f,.031f),Point(a+theta,rim-.053f,.023f),ev?SilverWheel:Alloy);
                }
                for(int j=0;j<12;j++){
                    float a=j*PI/6;
                    Triangle(s,Point(a,.167f,.034f),Point(0,0,.04f),Point(a+PI/6,.167f,.034f),Alloy,Black,Steel);
                }
            }
            static readonly Color32 SilverWheel=C(0xe6eee6);

            void FlatSide(int s,float z0,float z1,float y0,float y1,float extra,Color32 tint)
            {
                float x=s*(w+extra+.017f);
                Face(s,new Vector3(x,y0,z0),new Vector3(x,y1,z0),new Vector3(x,y1,z1),new Vector3(x,y0,z1),tint);
            }
            void SideDetails(int s)
            {
                float pillar=truck?.907f:van?.308f:sport?-.475f:-.157f;
                Color32 seam=Color32.Lerp(Black,paint,.58f);
                float handleZ=truck?1.01f:van?.42f:pillar+.12f;
                float end=axle-arch-.034f;
                float gap=truck?r*2+.062f:ride+.077f;
                FlatSide(s,pillar-.008f,pillar+.008f,gap,h-.111f,.004f,seam);
                if(!truck){
                    FlatSide(s,end-.017f,end,ride+.097f,h-.11f,.004f,seam);
                    if(!sport)FlatSide(s,-end,-end+.017f,ride+.097f,h-.11f,.004f,seam);
                }
                for(int j=0;j<(!truck&&!sport?2:1);j++)
                {
                    float center=j==0?handleZ:-end+.172f;
                    if(van && j==1)center=pillar-.181f;
                    g.Box(s*(w+.032f),h-.218f,center,.032f,.047f,.186f,commercial?Black:Alloy);
                }
                // A short mounting arm, painted shell, indicator and mirror glass.
                float z=shape.front-(commercial?.275f:.306f);
                float y=h+(commercial?.277f:.113f);
                g.Beam(new Vector3(s*xBase,y-.081f,z),new Vector3(s*(w+.072f),y,z-.017f),.045f,Black);
                float x=s*(w+.115f);
                g.Box(x,y,z,.188f,commercial?.243f:.113f,.121f,commercial?Black:paint,s*12);
                g.Box(x,y,z-.062f,.148f,commercial?.191f:.082f,.018f,Sky,s*12);
                g.Box(x,y-.017f,z+.053f,.128f,.026f,.029f,Amber,s*12);
                if(Bay.World==7&&(k==3||k==4)){
                    // Circular cab medallion, with an inset crossbar on the door.
                    float x0=s*(w+.024f),y0=h-.293f,z0=.36f;
                    Vector3 badge=new Vector3(x0,y0,z0);
                    var last=badge+Vector3.up*.156f;
                    for(int i=1;i<=12;i++){
                        float a=i*PI/6;
                        var next=badge+new Vector3(0,Cos(a)*.156f,s*Sin(a)*.156f);
                        g.Tri(badge,last,next,Black);last=next;
                    }
                    FlatSide(s,z0-.091f,z0+.091f,y0+.044f,y0+.083f,.026f,paint);
                    FlatSide(s,z0-.025f,z0+.025f,y0-.094f,y0+.044f,.026f,paint);
                }else if(k==4){
                    for(int i=0;i<12;i++){
                        float a=-.786f+i*.131f;
                        float b=h-.385f+(i%2)*.093f;
                        FlatSide(s,a,a+.131f,b,b+.093f,.014f,Black);
                    }
                }
                if(sport){
                    FlatSide(s,-end+.012f,-end+.145f,.26f,.427f,.014f,Black);
                    FlatSide(s,-end+.068f,end,.204f,.251f,.014f,Black);
                }
            }

            // Sky at the crown fades into the darker street at the belt line.
            void Pane(int winding,Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool front=false)
            {
                var low=C(0x0c141a,3);
                var high=C(0x202d34,3);
                // Bow the windshield into the gasket, returning to zero offset
                // along all four borders so the A pillars stay sealed.
                int start=g.Count;
                int slices=Abs(a.x-b.x)>.5f?8:4;
                Vector3 outward=Vector3.Cross(b-a,d-a).normalized*winding;
                Vector3 Point(float u,float v){
                    var point=Vector3.Lerp(Vector3.Lerp(a,b,u),Vector3.Lerp(d,c,u),v);
                    return point+outward*((front?.038f:.021f)*16*u*(1-u)*v*(1-v));
                }
                for(int i=0;i<slices;i++){
                    float u=i/(float)slices,t=(i+1)/(float)slices;
                    for(int j=0;j<3;j++){
                        float v=j/3f,r=(j+1)/3f;
                        var p=Point(u,v);var q=Point(t,v);var m=Point(t,r);var n=Point(u,r);
                        var bottom=Color32.Lerp(low,high,v);var top=Color32.Lerp(low,high,r);
                        if(winding>0)g.Quad(p,q,m,n,bottom,bottom,top,top);
                        else g.Quad(p,n,m,q,bottom,top,top,bottom);
                    }
                }
                g.SmoothPanel(start);
            }

            void Cabin()
            {
                float baseZ=(shape.rear+shape.front)*.5f;
                float length=shape.front-shape.rear;
                g.Box(0,h-.034f,baseZ,2*xBase,.075f,length,paint);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 a=new Vector3(s*xBase,h,shape.rear);
                    Vector3 b=new Vector3(s*xBase,h,shape.front);
                    Vector3 c=new Vector3(s*xTop,roof,shape.frontTop);
                    Vector3 d=new Vector3(s*xTop,roof,shape.backTop);
                    // The surround and pillars sit between panes, independent of rake.
                    var bottomA=Vector3.Lerp(a,d,.082f);
                    var bottomB=Vector3.Lerp(b,c,.082f);
                    var topA=Vector3.Lerp(a,d,.908f);
                    var topB=Vector3.Lerp(b,c,.908f);
                    Face(-s,a,b,bottomB,bottomA,ev||sport?Chrome:paint);
                    Face(-s,topA,topB,c,d,suv||ev?Black:paint);
                    Vector3 Center(float z,bool upper)
                    {
                        var left=upper?topA:bottomA;
                        var right=upper?topB:bottomB;
                        return Vector3.Lerp(left,right,InverseLerp(left.z,right.z,z));
                    }
                    float column=van?.308f:sport?-.475f:-.157f;
                    const float lip=.105f;
                    Vector3 lowStart=truck||sport ? Vector3.Lerp(bottomA,bottomB,.068f) : Center(column+.046f,false);
                    Vector3 highStart=truck||sport ? Vector3.Lerp(topA,topB,.079f) : Center(column+.046f,true);
                    var lowEnd=Vector3.Lerp(bottomB,bottomA,.036f);
                    var highEnd=Vector3.Lerp(topB,topA,commercial?.074f:.058f);
                    Face(-s,lowEnd,bottomB,topB,highEnd,paint);
                    Pane(-s,lowStart,lowEnd,highEnd,highStart,true);
                    if(truck||sport||van)
                    {
                        Face(-s,bottomA,lowStart,highStart,topA,paint);
                    }
                    else
                    {
                        var lowPost=Center(column-.047f,false);
                        var highPost=Center(column-.047f,true);
                        Face(-s,lowPost,lowStart,highStart,highPost,Black);
                        var lowRear=Vector3.Lerp(bottomA,bottomB,lip*.58f);
                        var highRear=Vector3.Lerp(topA,topB,lip);
                        Face(-s,bottomA,lowRear,highRear,topA,paint);
                        if(longRoof)
                        {
                            var q1=Center(-1.135f,false);var q2=Center(-1.175f,true);
                            var q3=Center(-1.036f,false);var q4=Center(-1.076f,true);
                            Pane(-s,lowRear,q1,q2,highRear);
                            Face(-s,q1,q3,q4,q2,Black);
                            Pane(-s,q3,lowPost,highPost,q4);
                        }
                        else Pane(-s,lowRear,lowPost,highPost,highRear);
                    }
                    // Sloped end glass with a continuous rubber gasket.
                    float lo=s==1?shape.front:shape.rear;
                    float hi=s==1?shape.frontTop:shape.backTop;
                    var loL=new Vector3(-xBase,h,lo);
                    var loR=new Vector3(xBase,h,lo);
                    var hiL=new Vector3(-xTop,roof,hi);
                    var hiR=new Vector3(xTop,roof,hi);
                    var p=Vector3.Lerp(loL,hiL,.086f);var q=Vector3.Lerp(loR,hiR,.086f);
                    var j=Vector3.Lerp(loL,hiL,.912f);var m=Vector3.Lerp(loR,hiR,.912f);
                    if(s==-1&&commercial)
                    {
                        Face(s,loL,loR,hiR,hiL,paint);
                    }
                    else
                    {
                        Face(s,loL,loR,q,p,Black);
                        Face(s,j,m,hiR,hiL,ev||sport?Black:paint);
                        var p1=Vector3.Lerp(p,q,.048f);var q1=Vector3.Lerp(q,p,.048f);
                        var j1=Vector3.Lerp(j,m,.047f);var m1=Vector3.Lerp(m,j,.047f);
                        Face(s,p,p1,j1,j,paint);
                        Face(s,q1,q,m,m1,paint);
                        Pane(s,p1,q1,m1,j1,s==1);
                        if(s==1){
                            for(int blade=-1;blade<=1;blade+=2){
                                var left=Vector3.Lerp(p1,q1,blade<0?.028f:.49f);
                                var right=Vector3.Lerp(p1,q1,blade<0?.45f:.921f);
                                var offset=Vector3.forward*.018f;
                                g.Beam(left+offset,right+offset+(m1-q1)*.078f,.017f,Rubber);
                            }
                        }
                        if(s==-1)g.Box(0,j.y-.012f,j.z-.008f,.436f,.041f,.026f,Brake);
                    }
                }
                // A pair of stamped hood creases follows the shoulder taper.
                if(!commercial)for(int s=-1;s<=1;s+=2){
                    var a=new Vector3(w*s*.61f,h+.021f,shape.front);
                    var b=new Vector3(w*s*.49f,h+.023f,l-.46f);
                    var dx=Vector3.right*(.019f*s);
                    Face(s,a,b,b+dx,a+dx,shine);
                }
                float roofLength=shape.frontTop-shape.backTop;
                float roofCenter=(shape.frontTop+shape.backTop)*.5f;
                g.CappedBox(roof-.031f,roofCenter,xTop*2+.024f,.085f,roofLength+.04f,.103f,.061f,suv?Black:paint);
                if(sport||ev||suv){
                    float paneLength=roofLength*(ev?.868f:.69f);
                    var center=new Vector3(0,roof+.056f,roofCenter);
                    var dx=Vector3.right*xTop*.79f;
                    var dz=Vector3.forward*paneLength*.5f;
                    g.Quad(center-dx-dz,center-dx+dz,center+dx+dz,center+dx-dz,C(0x14222b,3));
                    g.Box(0,roof+.057f,roofCenter,xTop*1.67f,.009f,.049f,Black);
                }
                if(longRoof){
                    for(int s=-1;s<=1;s+=2){
                        float x=s*xTop*.886f;
                        g.Box(x,roof+.116f,roofCenter,.055f,.047f,roofLength*.83f,Alloy);
                        g.Box(x,roof+.084f,roofCenter+roofLength*.36f,.061f,.099f,.136f,Black);
                        g.Box(x,roof+.084f,roofCenter-roofLength*.36f,.061f,.099f,.136f,Black);
                    }
                }
                if(longRoof||k==0){
                    g.Box(0,roof+.023f,shape.backTop-.108f,xTop*2+.025f,.073f,.203f,paint);
                    g.Box(0,roof+.009f,shape.backTop-.217f,.43f,.034f,.024f,Brake);
                }
                if(sport){
                    g.Box(0,h+.049f,-l+.38f,1.58f,.058f,.139f,Black);
                    g.Box(0,h+.013f,-l+.38f,.746f,.056f,.095f,Black);
                    for(int s=-1;s<=1;s+=2)
                        g.Box(s*.396f,h+.015f,1.536f,.131f,.021f,.352f,Asphalt,s*8);
                }
                if(van){
                    for(int s=-2;s<=2;s++)g.Box(s*.302f,roof+.089f,-.712f,.062f,.031f,3.02f,paint);
                }
            }

            void End(int sign)
            {
                float z=l*sign;
                var section=Section(1,z,ride);
                void Cap(Vector3 a,Vector3 b,Color32 col)
                    => Face(sign,new Vector3(-a.x,a.y,z),a,b,new Vector3(-b.x,b.y,z),col);
                Cap(section.sill,section.waist,paint);
                Cap(section.waist,section.edge,shine);
                Cap(section.edge,section.ridge,paint);
                for(int side=-1;side<=1;side+=2){
                    var a=section.ridge;a.x*=side;
                    var b=section.deck;
                    var mid=Vector3.Lerp(a,b,.26f)+Vector3.up*.013f;
                    Face(sign*side,new Vector3(0,a.y,z),a,mid,b,paint);
                }
                float lip=section.waist.x;
                bool front=sign==1;
                float lightY=section.waist.y-.015f;
                float lightH=ev?.069f:suv||commercial?.157f:.104f;
                // A full-width lower valance, inset vents and painted corners.
                g.CappedBox(ride-.009f,z-sign*.079f,lip*1.98f,.135f,.267f,.094f,.032f,trim);
                if(front){
                    if(!ev){
                        g.Box(0,lightY-.038f,z+.011f,lip*.95f,commercial||suv?.178f:.117f,.049f,Black);
                        for(int row=-1;row<=1;row++){
                            float y=lightY-.038f+row*.033f;
                            g.Quad(new Vector3(-lip*.435f,y,z+.039f),new Vector3(lip*.435f,y,z+.039f),
                                new Vector3(lip*.435f,y+.01f,z+.039f),new Vector3(-lip*.435f,y+.01f,z+.039f),Steel);
                        }
                    }
                    g.Box(0,ride+.164f,z+.04f,lip*(sport?1.57f:1.07f),.139f,.046f,Under);
                    g.Box(0,lightY,z+.055f,.083f,.078f,.021f,Chrome);
                    if(ev)g.Box(0,lightY+.028f,z+.039f,lip*1.66f,.023f,.028f,LED);
                }else{
                    if(ev||sport||suv)g.Box(0,lightY,z-.037f,lip*1.74f,.048f,.033f,Red);
                    g.Box(0,lightY-.069f,z-.038f,lip*.89f,.026f,.026f,Alloy);
                }
                for(int s=-1;s<=1;s+=2){

                    // Swept lamp recess with two projectors and a light guide.
                    Vector3 Lens(float u,float v,float depth)=>new Vector3(
                        s*lip*(.45f+.53f*u),lightY+v*lightH+u*u*.062f,z+sign*depth);
                    void Strip(float lo,float hi,float inner,float outer,float depth,Color32 color){
                        Face(s*sign,Lens(inner,lo,depth),Lens(outer,lo,depth),
                            Lens(outer,hi,depth),Lens(inner,hi,depth),color);
                    }
                    Strip(-.62f,.61f,0,1,.032f,front?Black:C(0x5a1218));
                    Strip(-.42f,.39f,.06f,.95f,.036f,front?Steel:Brake);
                    Strip(.24f,.44f,.045f,.96f,.042f,front?LED:Red);
                    Strip(-.46f,.39f,.86f,.95f,.044f,front?Amber:Red);
                    if(front){
                        for(int lamp=0;lamp<2;lamp++){
                            var center=Lens(.24f+.34f*lamp,-.065f,.043f);
                            for(int j=0;j<10;j++){
                                Vector3 Edge(int step)=>center+new Vector3(Cos(step*PI/5)*.042f,Sin(step*PI/5)*.036f,0);
                                g.Tri(center,Edge(j),Edge(j+1),Chrome,Black,Steel);
                            }
                        }
                    }
                    float lower=ride+.155f;
                    if(front){
                        g.Box(s*lip*.769f,lower,z+.044f,.163f,.091f,.041f,Black);
                        g.Box(s*lip*.772f,lower,z+.068f,.097f,.035f,.026f,LED);
                    }else if(!ev){
                        g.Box(s*lip*.716f,ride+.017f,z-.055f,.159f,.079f,.11f,Steel);
                        g.Box(s*lip*.716f,ride+.017f,z-.117f,.127f,.048f,.018f,Black);
                    }
                }
                float plateY=front?ride+.191f:Min(lightY-.168f,ride+.253f);
                g.Box(0,plateY,z+sign*.073f,.392f,.129f,.039f,Black);
                g.Box(0,plateY,z+sign*.097f,.366f,.107f,.018f,front?Chrome:C(0xffdb83));
                // Both ends of a shared mesh carry the same fleet code.
                string registration=Registrations[k];
                for(int i=0;i<registration.Length;i++){
                    int glyph=Lot.SignGlyph(registration[i]);
                    for(int row=0;row<5;row++)for(int col=0;col<3;col++){
                        if((glyph&(1<<(14-row*3-col)))==0)continue;
                        int start=col;
                        while(col<2&&(glyph&(1<<(13-row*3-col)))!=0)col++;
                        var p=new Vector3(sign*(i*4+start-11.5f)*.014f,plateY+(.035f-row*.014f),z+sign*.111f);
                        var dx=Vector3.right*(sign*.014f*(col-start+1));
                        var dy=Vector3.down*.014f;
                        g.Quad(p,p+dy,p+dy+dx,p+dx,Black);
                    }
                }
            }

            void Taxi()
            {
                float y=roof+.054f;
                g.Box(0,y+.029f,-.184f,.776f,.076f,.303f,Black);
                g.Box(0,y+.153f,-.184f,.682f,.194f,.229f,C(0xffeeb3,218));
                const string word="TAXI";
                for(int i=0;i<word.Length;i++){
                    int glyph=word[i]=='X'?0b101_101_010_101_101:Lot.SignGlyph(word[i]);
                    for(int j=0;j<15;j++){
                        if((glyph&(1<<(14-j)))==0)continue;
                        var p=new Vector3(.205f-(4*i+j%3)*.027f,y+.22f-j/3*.027f,-.066f);
                        var dx=Vector3.left*.026f;var dy=Vector3.down*.026f;
                        g.Quad(p,p+dx,p+dx+dy,p+dy,Black);
                    }
                }
            }

            // High cargo body, ribbed shutter and wraparound delivery livery.
            void Freight()
            {
                const float center=-.993f, length=3.286f;
                g.Box(0,1.782f,center,2.072f,1.516f,length,Chrome);
                g.Box(0,1.107f,center,2.103f,.16f,length+.018f,Steel);
                g.Box(0,2.535f,center,2.109f,.086f,length+.061f,Alloy);
                for(int s=-1;s<=1;s+=2){
                    Vector3 PanelPoint(float y,float z,float offset=0)
                        => new Vector3(s*(1.043f+offset),y,z);
                    void Band(float y0,float y1,float z0,float z1,Color32 color)
                        => Face(s,PanelPoint(y0,z0),PanelPoint(y1,z0),PanelPoint(y1,z1),PanelPoint(y0,z1),color);
                    Band(1.184f,1.308f,-2.61f,.636f,Black);
                    Band(1.308f,1.884f,-2.61f,.636f,Orange);
                    for(int j=0;j<3;j++){
                        float z=-.895f+j*.288f;
                        Face(s,PanelPoint(1.308f,z,.007f),PanelPoint(1.884f,z+.353f,.007f),
                            PanelPoint(1.884f,z+.527f,.007f),PanelPoint(1.308f,z+.174f,.007f),Chrome);
                    }
                    g.Box(s*1.011f,1.845f,-2.616f,.083f,1.395f,.081f,Alloy);
                    g.Box(s*1.011f,1.845f,.626f,.083f,1.395f,.081f,Alloy);
                    g.Box(s*.876f,2.451f,-2.651f,.14f,.061f,.036f,Red);
                    g.Box(s*.876f,2.501f,.681f,.14f,.067f,.051f,Amber);
                    g.Box(s*.732f,1.085f,-2.649f,.374f,.056f,.042f,Brake);
                }
                g.Box(0,1.821f,-2.646f,1.829f,1.278f,.043f,Alloy);
                for(int i=0;i<7;i++)
                    g.Box(0,1.256f+i*.185f,-2.673f,1.81f,.021f,.017f,Steel);
                g.Box(0,1.291f,-2.694f,.327f,.097f,.052f,Black);
                g.Box(0,1.294f,-2.719f,.262f,.031f,.026f,Chrome);
            }

            void Van()
            {
                Vector3 Rear(float x,float y)
                    => new Vector3(x,y,Lerp(shape.rear,shape.backTop,InverseLerp(h,roof,y))-.011f);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 Side(float z,float y)
                        => new Vector3(s*(Lerp(xBase,xTop,InverseLerp(h,roof,y))+.008f),y,z);
                    FlatSide(s,-2.266f,1.305f,.885f,.934f,.009f,Teal);
                    Face(s,Side(-2.349f,1.226f),Side(-2.31f,1.693f),Side(-.177f,1.693f),Side(-.484f,1.226f),Teal);
                    Face(s,Side(-.391f,1.226f),Side(-.084f,1.693f),Side(.111f,1.693f),Side(-.196f,1.226f),Chrome);
                    g.Beam(Side(.307f,h),Side(.307f,roof-.084f),.018f,shade);
                    g.Beam(Side(-1.247f,h),Side(-1.247f,roof-.084f),.018f,shade);
                    g.Beam(Side(-2.246f,1.141f),Side(-1.237f,1.141f),.038f,Steel);
                    float x0=s<0?-.821f:.065f;
                    float x1=s<0?-.065f:.821f;
                    Pane(-1,Rear(x0,1.307f),Rear(x1,1.307f),Rear(x1,1.941f),Rear(x0,1.941f));
                    g.Beam(Rear(s*.872f,1.144f),Rear(s*.842f,1.729f),.056f,Brake);
                }
                g.Beam(Rear(0,h),Rear(0,roof),.021f,Steel);
                g.Box(0,2.034f,Rear(0,2.034f).z,.398f,.058f,.024f,Brake);
                g.Box(.187f,1.183f,Rear(0,1.183f).z,.207f,.057f,.037f,Black);
            }
        }
    }
}
