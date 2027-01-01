using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Fixed top hem, free lower edge. Reuse the district's foliage
        // gust so neighbours respond together, without a separate renderer.
        static void HangingCloth(Geo mesh,Vector3 top,Vector3 across,float drop,Color32 color){
            var loose=color;loose.a=1;
            var a=top-across*.5f;var b=top+across*.5f;
            var c=a-Vector3.up*drop;var d=b-Vector3.up*drop;
            mesh.Quad(a,b,d,c,color,color,loose,loose);
            mesh.Quad(b,a,c,d,color,color,loose,loose);
        }

        // The local frame comes from the actual parcel edge or kit socket.
        // Use the existing near mesh and keep the 42 cm deep aisle clear.
        static void BalconyKit(Geo mesh,Vector3 deck,Vector3 side,Vector3 front,float width,int key){
            float yaw=Atan2(-side.z,side.x)*Rad2Deg;
            Vector3 P(float x,float y,float depth=.19f)=>deck+side*x+Vector3.up*y+front*depth;
            void Bar(float x,float y,float z,float w,float h,float d,Color32 paint)=>
                mesh.Box(P(x,y,z),V(w,h,d),paint,yaw);
            var steel=C(0x353a40);var linen=C(0xe8dfc9);
            int choice=(int)(Geo.Hash((uint)key)%5);
            if(choice==0&&width>=1.53f){
                // A compact city bike parked parallel to the rail.
                var blue=C(0x2d7f86);
                for(int end=-1;end<=1;end+=2){
                    var center=P(end*.465f,.272f);
                    Vector3 prev=center+side*.257f;
                    for(int k=1;k<=10;k++){
                        float a=k*PI*.2f;
                        Vector3 v=center+.257f*(side*Cos(a)+Vector3.up*Sin(a));
                        mesh.Beam(prev,v,.034f,steel);
                        if(k%3==0)mesh.Beam(v,center,.009f,Lead);
                        prev=v;
                    }
                }
                var rear=P(-.465f,.272f);var crank=P(-.05f,.232f);
                var saddle=P(-.188f,.697f);var fork=P(.344f,.635f);
                mesh.Beam(rear,crank,.031f,blue);mesh.Beam(rear,saddle,.029f,blue);
                mesh.Beam(crank,saddle,.037f,blue);mesh.Beam(saddle,fork,.038f,blue);
                mesh.Beam(crank,fork,.042f,blue);mesh.Beam(P(.465f,.272f),P(.288f,.827f),.035f,steel);
                Bar(.288f,.827f,.19f,.049f,.046f,.3f,steel);
                Bar(-.19f,.725f,.19f,.193f,.062f,.106f,steel);
            }else if(choice<=2){
                float half=Min(.67f,width*.42f);
                for(int j=-1;j<=1;j+=2)Bar(j*half,.49f,.22f,.025f,.98f,.025f,Lead);
                Bar(0,.962f,.22f,half*2,.024f,.026f,Lead);
                for(int i=-1;i<=1;i++){
                    float h=.44f+.049f*((key+i+6)&3);
                    var paint=i==0?linen:i<0?C(0x42769b):C(0xb2543c);
                    HangingCloth(mesh,P(i*half*.62f,.95f,.236f),side*(half*.55f),h,paint);
                }
            }else{
                Bar(.27f,.341f,.199f,.382f,.682f,.312f,steel);
                Bar(.27f,.713f,.199f,.415f,.055f,.345f,Deck);
                mesh.Cylinder(P(.27f,.742f),.071f,.119f,linen,7);
                Bar(-.25f,.218f,.196f,.35f,.436f,.29f,C(0x99674c));
                MappedArt.Tuft(mesh,P(-.25f,.43f),.5f,(uint)key,true);
            }
        }
        // Local dimensions stay inside the clearance circle reserved on the roof.
        void RoofServices(float x,float y,float z,int style){
            if(style==1||style==2){
                var brick=style==1?Stone:C(0x91543b);
                B(x,y+.62f,z,1.18f,1.24f,.61f,brick);
                B(x,y+1.28f,z,1.32f,.14f,.72f,Ivory);
                for(int i=-1;i<=1;i++){
                    var p=V(x+.39f*i,y+1.35f,z);
                    g.Cylinder(p,.126f,.36f,C(0xb6694a),7,.104f);
                    g.Cylinder(p+Vector3.up*.34f,.139f,.07f,C(0x86452d),7);
                    g.Cylinder(p+Vector3.up*.41f,.09f,.01f,Ink,7);
                }
                g.Beam(V(x+.73f,y,z),V(x+.73f,y+2.25f,z),.032f,Lead);
                for(int i=0;i<3;i++)B(x+.73f,y+2.12f-i*.14f,z,.89f,.026f,.032f,Lead);
            }else{
                B(x,y+.36f,z,1.49f,.65f,1.17f,C(0xa2adb1));
                for(int i=0;i<4;i++)B(x,y+.18f+i*.12f,z-.59f,1.24f,.049f,.048f,Lead);
                g.Cylinder(V(x,y+.69f,z),.46f,.05f,Ink,10);
                for(int i=-2;i<=2;i++)B(x+i*.145f,y+.746f,z,.028f,.015f,.84f-Abs(i)*.1f,Steel);
                B(x+.99f,y+.22f,z,.54f,.32f,.43f,Steel);
            }
            B(x-.13f,y+.15f,z-1.32f,1.61f,.24f,.77f,Lead);
            B(x-.13f,y+.28f,z-1.32f,1.5f,.046f,.69f,C(0x63859a,20));
            B(x-.13f,y+.31f,z-1.32f,.048f,.04f,.72f,Ivory);
        }

        internal static bool StreetRenovation(Tile t)=>Bay.World!=1&&!t.mapped&&!t.retainShell&&
            !t.district.historic&&t.style.Automatic&&t.style.fromPack==0&&t.style.Key==0&&
            !t.style.plain&&t.blockForm!=4;

        // A tilt window is hinged at the sill. Fit its swept depth inside
        // the existing bay-window setback, including on angled street edges.
        void TiltWindow(Vector2 centre,Vector2 along,Vector2 outward,float bottom,float top,
                        float half,Color32 trim,Color32 pane,int key){
            var mesh=g;
            float span=Min(.36f,half*.46f);
            float height=top-bottom;
            float rise=Max(0,height-.045f);
            Vector3 Point(float x,float h,float depth)=>AtHeight(centre+along*x+outward*depth,bottom+h);
            Vector3 a=Point(-span,.034f,.054f),b=Point(span,.034f,.054f);
            float opening=Min(.32f,height*.14f)*(.65f+.17f*(key%3));
            Vector3 c=Point(-span,rise,.054f+opening),d=Point(span,rise,.054f+opening);
            // The reveal remains dark behind the moving plane of glass.
            mesh.Quad(Point(-span,.02f,.036f),Point(-span,height,.036f),
                Point(span,height,.036f),Point(span,.02f,.036f),Ink);
            mesh.Quad(a,c,d,b,pane);
            if(mesh.urbanSurfaces)mesh.Glazing(7+key%8/16f);
            mesh.Beam(a,c,.044f,trim);mesh.Beam(b,d,.044f,trim);
            mesh.Beam(c,d,.053f,trim);mesh.Beam(a,b,.051f,trim);
            mesh.Beam(Vector3.Lerp(a,c,.76f),Vector3.Lerp(b,d,.76f),.032f,trim);
        }

        void BowWindow(Vector2 centre,Vector2 along,Vector2 normal,float bottom,float top,
                       float half,Color32 trim,Color32 pane,int finish){
            float cut=Min(.31f,half*.4f);
            var frame=finish==0?C(0x334744):finish==1?Ivory:trim;
            var mesh=g;
            Vector3 P(float x,float z,float y)=>AtHeight(centre+along*x+normal*z,y);
            for(int face=0;face<3;face++){
                float x0=face==0?-half:face==1?cut-half:half-cut;
                float x1=face==0?cut-half:face==1?half-cut:half;
                float z0=face==0?.061f:.445f,z1=face==2?.061f:.445f;
                var a=P(x0,z0,bottom);var b=P(x1,z1,bottom);
                var rise=Vector3.up*(top-bottom);
                mesh.Quad(a,a+rise,b+rise,b,pane);
                if(mesh.urbanSurfaces)mesh.Glazing(7+finish/16f);
                mesh.Beam(a,a+rise,.064f,frame);
                if(face==2)mesh.Beam(b,b+rise,.064f,frame);
                if(face==1)mesh.Beam((a+b)*.5f,(a+b)*.5f+rise,.043f,frame);
                mesh.Beam(a+rise*.76f,b+rise*.76f,.044f,frame);
                mesh.Beam(a,b,.125f,Stone);mesh.Beam(a+rise,b+rise,.108f,Lead);
                var c=P(x0,.034f,bottom);var d=P(x1,.034f,bottom);
                mesh.Quad(c,a,b,d,Stone);mesh.Quad(c+rise,d+rise,b+rise,a+rise,Lead);
            }
        }
        // Fit the entrance to the wall segment. The threshold and glazing
        // stay within the existing opening, including on oblique frontages.
        void EntryFinish(Vector2 p,Vector2 side,Vector2 outward,float angle,bool retail,Color32 trim){
            var mesh=g;
            void Part(float x,float y,float z,float w,float h,float depth,Color32 color)=>
                mesh.Box(AtHeight(p+side*x+outward*z,y),V(w,h,depth),color,angle);
            var frame=retail?Ink:Pick(8457,3)==0?C(0x3c5c54):Pick(8458,2)==0?Deck:trim;
            Part(0,.101f,.208f,1.74f,.033f,.293f,Lead);
            Part(0,2.17f,.133f,1.73f,.075f,.071f,frame);
            Part(0,2.327f,.104f,1.71f,.217f,.038f,Glass);
            // Jambs surround the two moving leaves supplied by FrontageLife.
            // The dark backing remains visible through the open doorway.
            for(int end=-1;end<=1;end+=2)
                Part(end*.846f,1.13f,.139f,.069f,2.12f,.131f,frame);
        }

        void Vestibule(Vector2 p,Vector2 tangent,Vector2 normal,float angle){
            var panel=p+tangent*.95f+normal*.352f;
            g.Box(AtHeight(panel,1.24f),V(.167f,.33f,.06f),Steel,angle);
            g.Box(AtHeight(panel+normal*.042f,1.304f),V(.119f,.089f,.031f),Ink,angle);
            for(int i=0;i<3;i++)
                g.Box(AtHeight(panel+normal*.044f,1.128f+i*.041f),V(.096f,.018f,.029f),Gold,angle);
            var box=p-tangent*.962f+normal*.39f;
            g.Box(AtHeight(box,1.12f),V(.31f,.41f,.124f),C(0x394853),angle);
            g.Box(AtHeight(box+normal*.071f,1.23f),V(.27f,.049f,.065f),C(0xb39864),angle);
            g.Box(AtHeight(box+normal*.067f,1.09f),V(.18f,.064f,.021f),Ivory,angle);
        }

        bool HasBalconyTable=>Bay.World!=1&&Pick(9112,3)==0;
        void BalconyUse(BlockEnvelope s,Tile t){
            var n=s.balconyNormal;var d=new Vector2(-n.y,n.x);
            var p=s.balcony+n*.34f;
            float angle=Atan2(-n.x,-n.y)*Rad2Deg,y=s.balconyHeight;
            // Keep the centre clear for the resident. The chair folds up
            // against the wall beside the table on narrow street balconies.
            if(HasBalconyTable){
                var table=s.balcony+d*.967f;
                g.Cylinder(AtHeight(table,y+.012f),.034f,.68f,Ink,6);
                g.Cylinder(AtHeight(table,y+.692f),.248f,.043f,Deck,10);
                g.Cylinder(AtHeight(table+d*.09f,y+.735f),.046f,.086f,Ivory,7);
                var chair=s.balcony+d*1.31f;
                g.Box(AtHeight(chair,y+.49f),V(.058f,.74f,.34f),Deck,angle);
                for(int j=-1;j<=1;j+=2)
                    g.Box(AtHeight(chair+n*(j*.167f),y+.465f),V(.038f,.934f,.037f),Ink,angle);
            }
            if(Transit.Adaptable(t))return;
            if(Pick(662,3)==0){
                // Keep the laundry to the side of the usable handrail.
                if(Bay.World!=1){
                    for(int j=0;j<2;j++){
                        var post=p+d*(j==0?-1.39f:-.335f);
                        g.Beam(AtHeight(post,y+.835f),AtHeight(post,y+1.184f),.022f,Lead);
                    }
                    g.Beam(AtHeight(p-d*1.39f,y+1.18f),AtHeight(p-d*.335f,y+1.18f),.014f,Steel);
                }
                for(int i=0;i<3;i++){
                    var a=p+d*(Bay.World==1?-1.06f+i*.395f:-1.202f+i*.34f);
                    if(Bay.World!=1){
                        float drop=.356f+.071f*i;
                        HangingCloth(g,AtHeight(a,y+1.176f),AtHeight(d*.305f,0),drop,
                            i==1?C(0xa6644f):i==0?Ivory:C(0x527288));
                        g.Box(AtHeight(a+d*.109f,y+1.18f),V(.025f,.066f,.067f),Deck,angle);
                        continue;
                    }
                    g.Box(AtHeight(a,y+.67f),V(.373f,.41f+.055f*i,.07f),i==1?C(0xbb624e):i==0?Ivory:C(0x51779b),angle);
                }
            }else{
                var a=p-d*.83f;
                g.Box(AtHeight(a,y+.82f),V(.92f,.22f,.24f),C(0x934e38),angle);
                for(int i=-2;i<=2;i++){
                    var b=a+d*(.16f*i);
                    g.Box(AtHeight(b,y+.984f),V(.19f,.14f,.185f),Hedge,angle);
                    g.Box(AtHeight(b+n*.05f,y+1.07f),V(.096f,.071f,.121f),i%2==0?C(0xe45652):Ivory,angle);
                }
            }
        }
    }
}
