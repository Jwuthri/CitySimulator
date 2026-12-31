using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Convert the last occupied floor to a steep slate attic. The zinc
        // flat and the dormers meet the same four roof planes at both LODs.
        void AtticStorey(StreetPlate p,Color32 trim){
            float h=p.pitch,y=h*(p.floors-1),top=y+h,w=p.width,d=p.depth;
            var o=V(0,0,p.z);
            var slate=FinishPaint(Pick(6437,2)==0?0x505b60:0x44494e,23);
            var lead=C(0x515556);
            var stone=C(0xd9cdb7);
            B(0,y+.147f,p.z,w+.661f,.26f,d+.661f,stone);
            B(0,y+.317f,p.z,w+.45f,.107f,d+.45f,lead);
            for(int f=0;f<4;f++){
                float r=(f%2==0?d:w)*.5f;
                float span=f%2==0?w:d;
                var a=o+Local(f,-span*.5f-.18f,y+.35f,r+.18f);
                var b=o+Local(f,-span*.5f+1.08f,top,r-1.08f);
                var c=o+Local(f,span*.5f-1.08f,top,r-1.08f);
                var e=o+Local(f,span*.5f+.18f,y+.35f,r+.18f);
                g.Quad(a,b,c,e,slate);
                g.Beam(a,b,.117f,lead);
                int count=Max(2,RoundToInt((span-2.47f)/2.53f));
                for(int i=0;i<count;i++){
                    float u=(span-2.36f)*((i+.5f)/count-.5f);
                    Trim(o,f,u,y+1.365f,r-.431f,1.381f,1.896f,1.162f,lead);
                    Trim(o,f,u,y+2.34f,r-.427f,1.608f,.132f,1.428f,stone);
                    Trim(o,f,u,y+2.434f,r-.427f,1.656f,.072f,1.477f,lead);
                    if(!Fine){
                        Panel(o,f,u,y+1.419f,r+.165f,1.12f,1.494f,Glass);
                        continue;
                    }
                    Sash(o,f,u,y+1.419f,r+.141f,1.038f,1.44f,trim,2,6597+f*11+i);
                    for(int j=-1;j<=1;j+=2)
                        Trim(o,f,u+.597f*j,y+1.395f,r+.207f,.118f,1.712f,.109f,stone);
                }
            }
            B(0,top+.033f,p.z,w-2.028f,.113f,d-2.028f,lead);
            Top(0,top+.094f,p.z,w-2.23f,d-2.23f,Ballast(lead));
            for(int j=-1;j<=1;j+=2){
                float x=j*(w*.5f-1.89f);
                float z=p.z+j*1.48f;
                B(x,top+.539f,z,.718f,1.079f,1.563f,FinishPaint(0x905541,25));
                B(x,top+1.085f,z,.859f,.129f,1.674f,stone);
                for(int i=-1;i<=1;i++)
                    g.Cylinder(V(x,top+1.147f,z+i*.474f),.155f,.39f,C(0x9e5741),7,.118f);
            }
            if(Fine)RoofServices(0,top+.102f,p.z+.98f,0);
        }
    }
}
