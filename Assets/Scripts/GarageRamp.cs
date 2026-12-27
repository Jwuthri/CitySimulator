using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // The lane and its mesh sample the same two hairpins and long incline.
    // The right half of each turn is flat where it meets the parking aisle.
    internal readonly struct GarageRamp
    {
        const float Radius=2.5f;
        readonly float x,end,y;
        internal GarageRamp(float aisle,float depth,int floor){
            x=aisle-Radius;end=depth*.5f-4.45f;y=floor*Deck.Pitch;
        }
        internal const int Samples=48;
        internal Vector3 Point(int i,float offset=0){
            float angle=i<16?PI*i/16:i<=32?PI:PI+PI*(i-32)/16;
            float r=Radius+offset;
            float z=i<16?end:i>32?-end:Lerp(end,-end,(i-16)/16f);
            float length=2*end+PI*Radius;
            float along=i<=16?(i-8)*PI*Radius/16:i<=32?PI*Radius/2+end-z:
                length+(i-40)*PI*Radius/16;
            // Vertical easements at both ends avoid pitching abruptly.
            float s=Clamp(along,0,length);
            float run=s<1?s*s*.5f:s>length-1?length-1-(length-s)*(length-s)*.5f:s-.5f;
            return new Vector3(x+r*Cos(angle),y+.11f+Deck.Pitch*run/(length-1),z+r*Sin(angle));
        }
        internal static float Row(int row,float depth)=>Lerp(5.65f-depth/2,depth/2-4.35f,row/(3*depth/16-1));
        internal static Vector3 Stair(float aisle,float depth,int floor,int flight,float step){
            float u=step/10;
            return new Vector3(aisle+2.55f+3.95f*(flight==0?u:1-u),
                .11f+(floor-(flight+u)*.5f)*Deck.Pitch,depth*.5f-(flight==0?.9f:2.23f));
        }
    }

    internal readonly partial struct Lot
    {
        void GarageFloor(float a,float d,int f){
            float y=f*Haven.Deck.Pitch;
            var road=C(0x485b69);var rail=C(0x18b9ae);var paint=C(0xffcd57);
            // Leave a through opening for the ramp and the fire stairs.
            B(a-.05f,y-.12f,-1.5f,4.9f,.42f,d-3,road);
            B(a+5.1f,y-.12f,-1.5f,5.4f,.42f,d-3,road);
            B(a-.05f,y-.12f,d/2-1.5f,4.9f,.42f,3,road);
            B(a-7.28f,y-.12f,0,1.44f,.42f,d-.15f,Concrete);
            B(a+7.8f,y-.12f,0,.38f,.42f,d-.15f,Concrete);
            for(int row=0;row<3*d/16;row++){
                float z=GarageRamp.Row(row,d);
                Top(a+5.15f,y+.11f,z-1.29f,4.98f,.115f,White);
                Top(a+5.15f,y+.11f,z+1.29f,4.98f,.115f,White);
                B(a+7.1f,y+.18f,z,.23f,.16f,1.65f,paint);
            }
            Top(a+1.95f,y+.11f,0,.85f,d-.45f,rail);
            if(f==0){
                B(a+5.05f,y-.12f,d/2-1.5f,5.3f,.42f,3,road);
                return;
            }
            var ramp=new GarageRamp(a,d,f-1);
            for(int i=0;i<GarageRamp.Samples;i++){
                var left=ramp.Point(i,-1.72f);var right=ramp.Point(i,1.72f);
                var l=ramp.Point(i+1,-1.72f);var r=ramp.Point(i+1,1.72f);
                g.Quad(left,l,r,right,C(0x657987));
                var down=Vector3.down*.2f;
                g.Quad(right+down,r+down,l+down,left+down,Concrete);
                g.Quad(left,left+down,l+down,l,Concrete);
                g.Quad(right,r,r+down,right+down,Concrete);
                if(!g.low){
                    g.Beam(left,l,.15f,paint);g.Beam(right,r,.15f,White);
                    g.Beam(left+Vector3.up*.68f,l+Vector3.up*.68f,.12f,rail);
                    if(i%4==0)g.Beam(left,left+Vector3.up*.7f,.12f,Steel);
                    if(i%4<2)g.Beam(ramp.Point(i),ramp.Point(i+1),.075f,paint);
                }
            }
            B(a+7.04f,y+.02f-Haven.Deck.Pitch/2,d/2-1.56f,1.14f,.18f,2.62f,paint);
            for(int j=0;j<2;j++){
                for(int n=0;n<10;n++){
                    var p=GarageRamp.Stair(a,d,f,j,n+.5f);
                    B(p.x,p.y-.1f,p.z,.41f,.2f,1.27f,n%2==0?Ivory:Concrete);
                }
                var lift=new Vector3(0,.84f,j==0?.61f:-.61f);
                g.Beam(GarageRamp.Stair(a,d,f,j,0)+lift,GarageRamp.Stair(a,d,f,j,10)+lift,.1f,paint);
            }
            B(a+2.41f,y+.02f,d/2-1.56f,.38f,.18f,2.62f,paint);
        }
    }
}
