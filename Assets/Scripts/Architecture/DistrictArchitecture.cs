using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        internal static int Character(Tile t,int lotSeed){
            if(t.district.style!=0)return t.district.style;
            if(Bay.World==4||Bay.World==3)return 2;
            if(Bay.World==2)return 4;
            return (int)(Geo.Hash((uint)lotSeed)%4)+1;
        }
        static Color32 RenderWall(int style,Color32 local,int variant){
            return style switch{
                1=>variant==0?C(0xc8b79d):C(0xe5d9bc),
                2=>variant==0?C(0x854935):C(0xb16a48),
                3=>variant==0?C(0xefd0a4):C(0xffebce),
                4=>variant==0?C(0x77858c):C(0xc1cacd),
                _=>local};
        }

        void RoofLife(BlockEnvelope block,float y,int style){
            if(!Fine)return;
            int fitted=0;
            foreach(var wall in block.walls){
                var d=wall.b-wall.a;
                if(d.magnitude<5)continue;
                var inward=new Vector2(-d.y,d.x).normalized;
                var center=(wall.a+wall.b)*.5f+inward*3.1f;
                if(!block.Inside(center)||block.Clearance(center)<2.6f||
                   Vector2.Distance(center,new Vector2(block.doorX,block.doorZ+2.45f))<4)continue;
                float x=center.x,z=center.y;
                if(fitted==2)RoofServices(x,y+.03f,z,style);
                else if(fitted==0&&style!=1)Solar(x,y+.1f,z,1);
                else{
                    B(x,y+.08f,z,3.5f,.14f,3.3f,Paving);
                    for(int side=-1;side<=1;side+=2){
                        Planter(x+side*1.43f,y+.15f,z,.48f,2.98f);
                        B(x,y+.52f,z+side*1.51f,3.4f,.068f,.065f,Lead);
                        for(int i=-1;i<=1;i++)B(x+i*1.53f,y+.29f,z+side*1.51f,.067f,.52f,.067f,Lead);
                    }
                    Bench(V(x,y+.15f,z+.75f),0);
                }
                if(++fitted>=3)break;
            }
        }

        void SharedSpaces(BlockEnvelope s,Tile t){
            if(s.hasBalcony){
                BalconyUse(s);
                float y=s.balconyHeight;
                var p=s.balcony;var n=s.balconyNormal;
                float angle=Atan2(n.x,-n.y)*Rad2Deg;
                var tangent=new Vector2(-n.y,n.x);
                g.Box(AtHeight(p,y-.073f),V(2.93f,.14f,.75f),Ivory,-angle);
                g.Box(AtHeight(p+n*.36f,y+.85f),V(2.91f,.064f,.062f),Ink,-angle);
                for(int j=-7;j<=7;j++)
                    g.Box(AtHeight(p+n*.36f+tangent*(j*.2f),y+.42f),V(.031f,.84f,.031f),Lead);
                var pot=p+tangent*1.02f;
                Planter(pot.x,y,pot.y,.52f,.49f);
            }
            if(s.hasCafe){
                float x=s.cafe.x,z=s.cafe.y;
                Top(x,.065f,z,2.73f,1.82f,Paving);
                g.Cylinder(V(x,.07f,z),.063f,2.36f,Lead,8);
                g.Cylinder(V(x,.79f,z),.52f,.08f,OakTable,12);
                g.Cylinder(V(x,2.19f,z),.96f,.34f,Pick(74,2)==0?C(0xbd463a):C(0x31766e),10,.09f);
                for(int k=-1;k<=1;k+=2){
                    B(x+k*.89f,.48f,z,.48f,.08f,.51f,OakTable);
                    B(x+k*1.1f,.74f,z,.07f,.54f,.51f,OakTable);
                    for(int j=-1;j<=1;j++)if(j!=0)B(x+k*.89f,.265f,z+j*.2f,.36f,.38f,.055f,Steel);
                    g.Cylinder(V(x+k*.3f,.85f,z),.077f,.15f,Ivory);
                }
            }
            if(s.court&&s.gardenRadius>4.4f&&t.kind==Kind.Homes){
                float x=s.garden.x,z=s.garden.y-2.88f;
                Top(x,.11f,z,4,1.92f,C(0xce9661));
                for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2)
                    g.Beam(V(x+j*1.68f,.12f,z+k*.79f),V(x+j*1.68f,2.35f,z),.114f,Steel);
                B(x,2.34f,z,3.68f,.16f,.16f,Gold);
                for(int i=-1;i<=1;i+=2){
                    B(x+i*.73f,.69f,z,.71f,.09f,.32f,Blue);
                    for(int k=-1;k<=1;k+=2)B(x+i*.73f+k*.31f,1.51f,z,.029f,1.68f,.029f,Lead);
                }
            }
        }
        static Color32 OakTable=>C(0xb98151);

        void ArcadeDetails(BlockEnvelope block,Tile t,int style,float pitch,float height,bool retail,Color32 trim){
            int counter=0;
            foreach(var e in block.walls){
                var delta=e.b-e.a;
                float length=delta.magnitude;
                if(length<.6f)continue;
                var dir=delta.normalized;
                var normal=new Vector2(dir.y,-dir.x);
                float angle=Atan2(-dir.y,dir.x)*Rad2Deg;
                var mid=(e.a+e.b)*.5f;
                if(style==1||style==2){
                    float rise=style==1?1.44f:.49f;
                    float inset=style==1?.78f:.28f;
                    var a=e.a-normal*.06f;var b=e.b-normal*.06f;
                    if(block.Inside(mid-normal*inset)){
                        g.Quad(AtHeight(a,height+.1f),AtHeight(a-normal*inset,height+rise),
                            AtHeight(b-normal*inset,height+rise),AtHeight(b,height+.1f),style==1?C(0x45505b):Lead);
                        if(Fine&&style==1&&e.front)for(float x=1.4f;x<length-1;x+=3.05f){
                            var p=e.a+dir*x-normal*.32f;
                            g.Box(AtHeight(p,height+.62f),V(1.02f,1.19f,.56f),Ivory,angle);
                            g.Box(AtHeight(p+normal*.29f,height+.66f),V(.67f,.86f,.065f),Glass,angle);
                            g.Box(AtHeight(p,height+1.25f),V(1.18f,.14f,.79f),Lead,angle);
                        }
                    }
                }
                if(!Fine||!e.front)continue;
                bool door=block.doorX>=Min(e.a.x,e.b.x)&&block.doorX<Max(e.a.x,e.b.x);
                if(door){
                    var p=new Vector2(block.doorX,block.doorZ);
                    Vestibule(p,dir,normal,angle);
                    g.Box(AtHeight(p+normal*.05f,1.26f),V(1.85f,2.5f,.09f),Ink,angle);
                    foreach(int sign in new[]{-1,1}){
                        var q=p+dir*(sign*.96f);
                        g.Box(AtHeight(q+normal*.17f,1.33f),V(.18f,2.66f,.34f),Ivory,angle);
                        g.Box(AtHeight(q+normal*.36f,1.94f),V(.13f,.42f,.12f),Light,angle);
                    }
                    g.Box(AtHeight(p+normal*.23f,2.64f),V(2.19f,.19f,.58f),trim,angle);
                    if(retail){
                        float width=2.14f;
                        if(block.garageRight>block.garageLeft)
                            width=Min(width,2*(Max(block.garageLeft-p.x,p.x-block.garageRight)-.08f));
                        if(width>=1.64f)Fascia(AtHeight(p+normal*.28f,3.01f),AtHeight(normal,0),TradeName(t),width,.52f);
                    }
                }
                if(!retail||length<3.6f)continue;
                for(float x=2;x<length-1.75f;x+=4.5f){
                    var p=e.a+dir*x;
                    if(p.x>block.garageLeft-1.6f&&p.x<block.garageRight+1.6f||Abs(p.x-block.doorX)<2.6f)continue;
                    var color=counter%2==0?ShopPaint:Color32.Lerp(ShopPaint,Ink,.18f);
                    g.Box(AtHeight(p+normal*.16f,pitch-.41f),V(3.32f,.63f,.29f),color,angle);
                    var saved=g.origin;var yaw=g.yaw;
                    g.origin=saved+Quaternion.Euler(0,yaw,0)*AtHeight(p,0);g.yaw=yaw+angle;
                    StoreSign(0,pitch-.4f,-.327f,TradeName(t),.076f);
                    for(int j=-4;j<=4;j++)B(j*.35f,pitch-.82f,-.41f,.35f,.13f,.81f,(j&1)==0?color:Ivory);
                    g.origin=saved;g.yaw=yaw;
                    counter++;
                }
            }
        }
    }
}
