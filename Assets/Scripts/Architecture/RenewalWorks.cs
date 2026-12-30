using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        internal static int Patina(Tile t)=>t.condition.damage>0?5+t.condition.damage/10:t.condition.repaired||t.build>0||t.mapped?0:Min(4,t.age/180);
        internal void WeatherWalls(int first,int age){
            if(age<=0)return;
            for(int i=first;i<Count;i++){
                if(age>=5){
                    if(verts[i].y>.6f&&colors[i].a<80){
                        var soot=C(0x2a2625,colors[i].a);
                        float streak=.08f*Sin(verts[i].x*2+verts[i].z*3);
                        colors[i]=Color32.Lerp(colors[i],soot,Min(.92f,.062f*age+streak));
                    }
                    continue;
                }
                if(Abs(normals[i].y)>.18f||colors[i].a!=0)continue;
                var paint=colors[i];
                if(paint.b>paint.r+16)continue;
                colors[i]=Color32.Lerp(paint,C(0x79695c),age*.053f);
            }
        }
        // Measure the finished front wall in the site's own frame, excluding
        // pavement. Support the deck beyond its corners, leaving the door open.
        internal void RepairDeck(int first,Vector3 pivot,float bearing){
            if(low||first==Count)return;
            float height=TopSince(first)-pivot.y;
            float front=float.MaxValue,l=float.MaxValue,r=float.MinValue;
            var inverse=Quaternion.Euler(0,-bearing,0);
            for(int i=first;i<Count;i++){
                var p=inverse*(verts[i]-pivot);
                if(p.y<1.9f||p.y>Min(height,7.5f)||Abs(p.x)>6)continue;
                front=Min(front,p.z);l=Min(l,p.x);r=Max(r,p.x);
            }
            if(r-l<2.6f||front==float.MaxValue)return;
            var oldOrigin=origin;var oldYaw=yaw;var oldScale=scale;
            origin=pivot;yaw=bearing;scale=Vector3.one;
            float z=front-.68f,h=Min(16f,height),mid=(l+r)*.5f,w=Min(8,r-l);
            var metal=C(0x9fa9ad);var timber=C(0xd7ad72);var safety=C(0xf8be44);
            for(int k=-1;k<=1;k+=2){
                float x=mid+k*w*.5f;
                Box(x,.13f,z,.31f,.18f,.94f,C(0x3b464a));
                for(int side=-1;side<=1;side+=2)
                    Box(x,h*.5f,z+side*.4f,.085f,h,.085f,metal);
            }
            for(float y=2.9f;y<h;y+=2.65f){
                Box(mid,y,z,w+.24f,.13f,.94f,timber);
                Box(mid,y+.13f,z-.44f,w+.22f,.21f,.07f,safety);
                Box(mid,y+.91f,z-.44f,w+.22f,.061f,.07f,metal);
                if(y+2.65f<h)for(int s=-1;s<=1;s+=2)
                    Beam(new Vector3(mid-w*.5f,y+1.32f-s*1.27f,z-.45f),
                        new Vector3(mid+w*.5f,y+1.32f+s*1.27f,z-.45f),.067f,metal);
            }
            origin=oldOrigin;yaw=oldYaw;scale=oldScale;
        }
    }
    internal readonly partial struct Lot
    {
        void IntakeBridge(Vector3 p,float radius,float level){
            var galvanised=C(0x95a5a9);
            B(p.x,level+.25f,p.z,2*radius,.14f,.72f,Steel);
            g.Cylinder(p+Vector3.up*(level+.3f),.35f,.49f,C(0x3d777a),12);
            if(!Fine)return;
            for(int s=-1;s<=1;s+=2){
                float edge=p.z+s*.34f;
                for(int i=-3;i<=3;i++)B(p.x+i*radius/3,level+.67f,edge,.056f,.82f,.056f,galvanised);
                B(p.x,level+1.08f,edge,2*radius,.065f,.065f,C(0xe6b54e));
            }
        }
        void PowerCabinet(float x,float z){
            B(x,.19f,z,2.08f,.28f,1.38f,Concrete);
            B(x,.95f,z,1.63f,1.36f,1.07f,C(0x497073));
            if(!Fine)return;
            for(int i=-4;i<=4;i++)B(x+i*.175f,.9f,z-.55f,.08f,.96f,.22f,Steel);
            for(int i=-1;i<=1;i++){
                for(int j=0;j<4;j++)g.Cylinder(V(x+i*.53f,1.58f+j*.11f,z),.127f,.071f,Ivory,8);
                g.Cylinder(V(x+i*.53f,1.56f,z),.06f,.57f,Steel,8);
            }
        }
    }
}
