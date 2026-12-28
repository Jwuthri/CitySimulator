using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    // Surface lots have two rows. Garages reserve one row for circulation.
    internal static class Deck
    {
        internal const float Pitch=3.6f;
        internal static float Aisle(int col,float width)=>8+16*col-width/2;
        internal static float Row(int row,float depth)=>7+16*(row/3)+3*(row%3)-depth/2;
        internal static int Front(Tile[] map,Footprint b,int yaw){
            int axis=(yaw/90+4)%4;
            int n=axis%2==0?b.Width:b.Depth;
            for(int i=0;i<n;i++){
                int k=(n-1)/2+((i+1)/2)*(i%2==0?-1:1);
                int x=axis==1?b.X-1:axis==3?b.Right+1:b.X+k;
                int z=axis==0?b.Z-1:axis==2?b.North+1:b.Z+k;
                if(At(map,x,z)==Kind.Road)return Index(x,z);
            }
            return -1;
        }
    }

    internal readonly partial struct Lot
    {
        internal void CarPark(Tile t,float w,float d){
            var asphalt=C(0x536675);var edge=C(0xf3eadd);var accent=C(0x13aaa4);
            for(int f=0;f<t.decks;f++){
                float y=f*Haven.Deck.Pitch;
                if(t.design!=2 || f==0){
                B(0,y-.16f,0,w-.1f,.44f,d-.1f,Concrete);
                B(0,y+.064f,0,w-.44f,.05f,d-.44f,asphalt);
                }
                B(0,y+.36f,d/2-.28f,w-.32f,.62f,.28f,edge);
                for(int s=-1;s<=1;s+=2){
                    B(s*(w/2-.24f),y+.36f,0,.26f,.62f,d-.5f,edge);
                    if(f>0)B(s*(w/2-.22f),y+.82f,0,.18f,.31f,d-.48f,accent);
                }
                if(f>0){
                    B(0,y+.42f,-d/2+.24f,w-.35f,.8f,.36f,edge);
                    B(0,y+.76f,-d/2+.17f,w-.35f,.24f,.32f,accent);
                }
                for(int col=0;col<w/16;col++){
                    float a=Haven.Deck.Aisle(col,w);
                    if(t.design==2){GarageFloor(a,d,f);continue;}
                    for(int row=0;row<3*d/16;row++){
                        float z=Haven.Deck.Row(row,d);
                        for(int side=-1;side<=1;side+=2){
                            float x=a+side*5;
                            Top(x,y+.105f,z-1.5f,5,.13f,edge);
                            if(row%3==2)Top(x,y+.105f,z+1.5f,5,.13f,edge);
                            if(!g.low)B(x+side*1.98f,y+.18f,z,.22f,.17f,1.62f,Gold);
                        }
                    }
                }
                if(f+1<t.decks)for(float z=1-d/2;z<d/2;z+=8)
                    for(float x=.55f-w/2;x<w/2;x+=16)B(x,y+1.8f,z,.58f,3.6f,.58f,edge);
            }
            // Payment terminal at the base of the existing car-park sign.
            // Keep ramps, aisle centres and numbered stalls clear.
            float px=1.7f-w/2,pz=1.1f-d/2;
            if(Fine&&Architecture.StreetKit){
                B(px,.87f,pz,.74f,1.58f,.46f,Ink);
                B(px,1.65f,pz,.78f,.16f,.49f,accent);
                B(px,1.28f,pz-.245f,.52f,.37f,.046f,C(0x78d1dd,105));
                B(px,.96f,pz-.25f,.37f,.086f,.079f,Steel);
                B(px,.54f,pz-.25f,.49f,.18f,.06f,Lead);
                for(int s=-1;s<=1;s+=2){
                    g.Cylinder(V(px+s*.74f,.08f,pz),.085f,.81f,Ink,8);
                    g.Cylinder(V(px+s*.74f,.78f,pz),.089f,.08f,Gold,8);
                }
            }
            B(px,1.6f,pz,.28f,3.1f,.28f,Steel);
            B(px,3.1f,pz,2.35f,2.5f,.4f,Blue);
            B(px-.42f,3.08f,pz-.23f,.26f,1.7f,.1f,White);
            B(px+.42f,3.46f,pz-.23f,.26f,.94f,.1f,White);
            for(int k=0;k<2;k++)B(px,3.1f+k*.76f,pz-.23f,1.05f,.23f,.1f,White);
        }
    }

    internal sealed partial class ParkingLot
    {
        internal int decks,fee;
        internal bool Public=>decks>0;
        internal bool addressOnly;
        internal ParkingLot(int owner,Tile t,int street,int angle,bool facility){
            id=owner;front=street;yaw=angle;center=Footprint.At(id,t).Center;
            width=(yaw%180==0?t.Width:t.Depth)*16;
            depth=(yaw%180==0?t.Depth:t.Width)*16;
            addressOnly=!facility;open=street>=0;
            if(!facility)return;
            decks=t.decks;fee=t.parkingFee;
            var q=Quaternion.Euler(0,yaw,0);
            float gate=open?(Quaternion.Inverse(q)*(Pos(front%N,front/N)-center)).x:0;
            Vector3 World(float x,float z,int level=0)=>center+q*new Vector3(x,.11f+level*Haven.Deck.Pitch,z);
            float entry=-depth/2;
            for(int f=0;f<decks;f++)
            for(int col=0;col<width/16;col++)
            for(int row=0;row<3*depth/16;row++)
            for(int side=-1;side<=1;side+=2){
                if(decks>1 && side<0)continue;
                float a=Haven.Deck.Aisle(col,width);
                float z=decks>1?GarageRamp.Row(row,depth):Haven.Deck.Row(row,depth);
                float x=a+side*5;
                var bay=new ParkingBay{number=bays.Count+1,floor=f,local=new Vector2(x,z),nose=Vector2.right*side,
                    position=World(x,z,f),forward=q*(Vector3.right*side)};
                bays.Add(bay);
                if(!open)continue;
                var drive=bay.drive=new ParkingPath();
                drive.Add(World(gate,entry-5.7f));drive.Add(World(gate,entry+3));
                drive.Add(World(a,entry+3));
                // Pass each lower row before turning onto the next ramp.
                // Departures retrace the same connected lane downhill.
                for(int level=0;level<f;level++){
                    var ramp=new GarageRamp(a,depth,level);
                    for(int i=0;i<=GarageRamp.Samples;i++)drive.Add(center+q*ramp.Point(i));
                }
                float turn=decks>1?Min(2.25f,z-entry-(f==0?3:4.45f)):1f;
                for(int k=0;k<=8;k++){
                    float theta=k*PI/16;
                    drive.Add(World(a+side*turn*(1-Cos(theta)),z-turn+turn*Sin(theta),f));
                }
                drive.Add(bay.position);
                var walk=bay.toStreet=bay.walk=new ParkingPath();
                float strip=decks>1?1.95f:side*1.66f;
                walk.Add(World(x,z-1.24f,f));walk.Add(World(a+strip,z-1.24f,f));
                for(int level=f;level>0;level--){
                    walk.Add(World(a+strip,depth/2-.9f,level));
                    for(int flight=0;flight<2;flight++)for(int k=0;k<=10;k++)
                        walk.Add(center+q*GarageRamp.Stair(a,depth,level,flight,k));
                    walk.Add(World(a+strip,depth/2-2.23f,level-1));
                }
                walk.Add(World(a+strip,entry+3));walk.Add(World(gate,entry+3));
                walk.Add(World(gate,entry-1.35f));usable++;
            }
        }
    }
}
