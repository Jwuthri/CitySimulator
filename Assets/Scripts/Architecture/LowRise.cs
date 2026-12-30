using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static bool AutomaticLowRise(Tile t)=>t.style.Automatic&&!t.style.plain&&t.style.roof==RoofStyle.Auto&&
            t.build==0&&Bay.World!=1&&!t.mapped&&!t.retainShell&&!t.district.historic;

        Color32 Ballast(Color32 tint){
            var c=Color32.Lerp(tint,Pick(8117,3) switch {
                0=>C(0x99958e),1=>C(0xb4ada1),_=>C(0x827f7a)},.83f);
            if(g.urbanSurfaces)c.a=19;
            return c;
        }

        // The same setback works on the outside and on the courtyard return.
        // Keep the outer face on the surveyed wall line, including at party walls.
        void Coping(Vector2 a,Vector2 b,Vector2 normal,float y,Color32 wall){
            var mid=(a+b)*.5f;
            float angle=Atan2(normal.x,-normal.y)*-Rad2Deg;
            float span=(b-a).magnitude;
            float rise=.35f+.065f*Pick(730,4);
            g.Box(AtHeight(mid-normal*.132f,y+rise*.5f),V(span,rise,.264f),wall,angle);
            if(!Fine)return;
            g.Box(AtHeight(mid-normal*.14f,y+rise),V(span,.093f,.365f),C(0xcac5b8),angle);
            var p=a-normal*.27f;var q=b-normal*.27f;
            var inset=normal*.22f;
            g.Quad(AtHeight(p,y+.014f),AtHeight(p-inset,y+.014f),AtHeight(q-inset,y+.014f),
                AtHeight(q,y+.014f),Lead);
        }

        // Each assembly fits a clearance disc, so no part can straddle a
        // courtyard, notch, or slanted edge. Larger silhouettes are fitted first.
        void ServiceRoof(BlockEnvelope shape,float y,Color32 wall,Color32 cap){
            int edges=shape.walls.Count;
            if(edges==0)return;
            int limit=Clamp(1+FloorToInt(shape.area/83),2,6);
            System.Span<Vector3> used=stackalloc Vector3[6];
            int count=0;
            for(int part=0;part<limit+1;part++){
                bool core=part==0, unit=part==1||part==3&&shape.area>295;
                if(!Fine&&part>3)break;
                float radius=core?2.53f:unit?1.95f:1.1f;
                int start=Pick(5321+part,edges);
                for(int i=0;i<edges*3;i++){
                    var edge=shape.walls[(start+i)%edges];
                    var d=edge.b-edge.a;
                    if(d.sqrMagnitude<radius*radius*2)continue;
                    var inward=new Vector2(-d.y,d.x).normalized;
                    float fraction=i>=edges*2?.50f:i>=edges?.72f:.28f;
                    if(Pick(947+part,2)==0)fraction=1-fraction;
                    var p=edge.a+d*fraction+inward*(radius+.64f);
                    if(!shape.Inside(p)||shape.Clearance(p)<radius+.33f)continue;
                    bool clear=true;
                    for(int j=0;j<count;j++){
                        var q=used[j];
                        float gap=q.y+radius+1;
                        if((new Vector2(q.x,q.z)-p).sqrMagnitude<gap*gap){clear=false;break;}
                    }
                    if(!clear)continue;
                    used[count++]=V(p.x,radius,p.y);
                    var saved=g.origin;float yaw=g.yaw;
                    g.origin=g.WorldPoint(AtHeight(p,y));g.yaw+=Atan2(-d.y,d.x)*Rad2Deg;
                    if(core)RoofHouse(wall,cap);
                    else if(unit&&part==3&&Pick(596,3)!=0)RoofLantern();
                    else if(unit)CoolingDeck(part);
                    else if(Fine)VentStack(part);
                    g.origin=saved;g.yaw=yaw;
                    break;
                }
                if(count>=limit)break;
            }
        }

        void RoofHouse(Color32 wall,Color32 cap){
            int type=Pick(3918,4);
            float h=type==1?1.55f:2.34f;
            if(type==0){
                RoofLantern();
                return;
            }
            var render=Color32.Lerp(wall,C(0xa39a89),.54f);
            B(0,h*.5f,0,3.78f,h,2.17f,render);
            B(0,h+.036f,0,4.04f,.155f,2.41f,Stone);
            if(!Fine)return;
            B(0,.12f,0,3.99f,.24f,2.36f,Lead);
            B(0,h-.128f,0,3.86f,.08f,2.23f,Shade(render,.63f));
            Top(0,h+.118f,0,3.81f,2.18f,cap);
            if(type>=2){
                B(-.94f,1.08f,-1.12f,1.09f,2.13f,.105f,Ink);
                B(-.94f,1.06f,-1.18f,.97f,2.05f,.04f,C(0x788080));
                B(-.6f,1,-1.226f,.18f,.044f,.056f,Steel);
                B(-.94f,.095f,-1.43f,1.27f,.19f,.58f,Concrete);
                B(-.94f,2.19f,-1.27f,1.42f,.075f,.44f,Lead);
            }
            float width=type<2?3.24f:1.49f;
            for(int sign=-1;sign<=1;sign+=2){
                float x=type<2?0:.81f;
                B(x,h-.53f,sign*1.1f,width,.54f,.06f,Ink);
                for(int i=0;i<4;i++)B(x,h-.735f+.127f*i,sign*1.14f,width,.053f,.082f,Steel);
            }
            // Hinged inspection hatch and a short vent on the larger enclosures.
            if(type>=2){
                B(-.69f,h+.18f,0,1.29f,.13f,1.04f,Lead);
                B(-.69f,h+.25f,0,1.21f,.084f,.95f,Steel);
                for(int j=-1;j<=1;j+=2)B(-.69f+j*.38f,h+.293f,.41f,.159f,.045f,.14f,Dark);
                g.Cylinder(V(1.14f,h+.115f,.4f),.174f,.225f,Steel,8);
                g.Cylinder(V(1.14f,h+.34f,.4f),.227f,.075f,Lead,8);
            }
            // Raised sheet metal coping around the small upper roof.
            for(int sign=-1;sign<=1;sign+=2){
                B(0,h+.16f,sign*1.146f,4.03f,.116f,.118f,Lead);
                B(sign*1.95f,h+.16f,0,.127f,.116f,2.18f,Lead);
            }
        }

        // Two banks of glazing on a raised curb catch light from either side.
        void RoofLantern(){
            B(0,.193f,0,3.25f,.38f,1.7f,Lead);
            var ridge=V(-1.55f,.93f,0);
            var width=V(3.1f,0,0);
            for(int j=-1;j<=1;j+=2){
                var edge=V(-1.55f,.388f,j*.79f);
                var start=j<0?edge:ridge;
                var stop=j<0?ridge:edge;
                g.Quad(start,stop,stop+width,start+width,C(0x5f7780,20));
                if(Fine)for(int k=0;k<5;k++){
                    var dx=width*(k*.25f);
                    g.Beam(edge+dx,ridge+dx,.074f,Stone);
                }
                var peak=V(1.55f*j,.93f,0);
                g.Tri(peak,V(peak.x,.379f,.79f*j),V(peak.x,.379f,-.79f*j),Steel);
            }
            if(Fine)g.Beam(ridge,ridge+width,.103f,Lead);
        }

        void CoolingDeck(int part){
            var shell=Pick(559+part,2)==0?C(0xc5c4b9):Steel;
            if(!Fine){B(-.58f,.54f,0,1.88f,1.08f,1.38f,shell);return;}
            Top(0,.017f,0,3.31f,1.91f,Shade(Lead,.84f));
            for(int j=-1;j<=1;j+=2)B(-.56f,.113f,j*.49f,2.05f,.204f,.145f,Steel);
            Plant(-.58f,.21f,0);
            B(-.58f,1.062f,0,1.86f,.057f,1.36f,shell);
            // Galvanised supply duct, raised off the deck, with folded joints.
            B(.93f,.68f,0,1.31f,.54f,.77f,shell);
            B(1.27f,.23f,0,.63f,.46f,.77f,shell);
            B(1.27f,.082f,0,.76f,.15f,.93f,Steel);
            for(int i=0;i<3;i++)B(.39f+i*.487f,.68f,0,.047f,.59f,.824f,Lead);
        }

        void VentStack(int part){
            int n=1+Pick(157+part,2);
            float h=.61f+Pick(531+part,4)*.166f;
            B(0,.078f,0,n*.73f,.15f,.74f,Lead);
            for(int i=0;i<n;i++){
                float x=(i-(n-1)*.5f)*.68f;
                g.Cylinder(V(x,.14f,0),.235f,h,Steel,8,.183f);
                g.Cylinder(V(x,.14f+h,0),.172f,.122f,Ink,8);
                g.Cylinder(V(x,.26f+h,0),.288f,.088f,Stone,8,.19f);
            }
        }
    }
}
