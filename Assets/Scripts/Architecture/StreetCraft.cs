using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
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

        void BalconyUse(BlockEnvelope s){
            var n=s.balconyNormal;var d=new Vector2(-n.y,n.x);
            var p=s.balcony+n*.34f;
            float angle=Atan2(-n.x,-n.y)*Rad2Deg,y=s.balconyHeight;
            // Keep the centre clear for the resident. The chair folds up
            // against the wall beside the table on narrow street balconies.
            if(Bay.World!=1&&Pick(9112,3)==0){
                var table=s.balcony+d*.967f;
                g.Cylinder(AtHeight(table,y+.012f),.034f,.68f,Ink,6);
                g.Cylinder(AtHeight(table,y+.692f),.248f,.043f,Deck,10);
                g.Cylinder(AtHeight(table+d*.09f,y+.735f),.046f,.086f,Ivory,7);
                var chair=s.balcony+d*1.31f;
                g.Box(AtHeight(chair,y+.49f),V(.058f,.74f,.34f),Deck,angle);
                for(int j=-1;j<=1;j+=2)
                    g.Box(AtHeight(chair+n*(j*.167f),y+.465f),V(.038f,.934f,.037f),Ink,angle);
            }
            if(Pick(662,3)==0){
                for(int i=0;i<3;i++){
                    var a=p+d*(-1.06f+i*.395f);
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
