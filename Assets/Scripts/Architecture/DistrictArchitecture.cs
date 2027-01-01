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

        void RoofLife(BlockEnvelope block,float y,int style,bool autoRoof,bool terrace){
            bool azure=Bay.AzureStreets&&Bay.World!=1&&autoRoof&&g.buildingKit!=null;
            if(!Fine&&!azure&&!terrace)return;
            int fitted=0;
            Vector2 first=default,second=default;
            int feature=autoRoof?Pick(7531,5):-1;
            foreach(var wall in block.walls){
                var d=wall.b-wall.a;
                if(d.magnitude<5)continue;
                var inward=new Vector2(-d.y,d.x).normalized;
                var center=(wall.a+wall.b)*.5f+inward*3.1f;
                if(!block.RoofSpace(center,2.6f)||
                   Vector2.Distance(center,new Vector2(block.doorX,block.doorZ+2.45f))<4)continue;
                // Reject duplicate locations on split or opposing wall edges.
                if(fitted>0&&(center-first).sqrMagnitude<25 || fitted>1&&(center-second).sqrMagnitude<25)continue;
                if(fitted==0)first=center;else if(fitted==1)second=center;
                float x=center.x,z=center.y;
                if(terrace&&autoRoof&&fitted==0){
                    // Everything fits the same 2.6 m clear disc as the plant.
                    B(x,y+.17f,z,3.65f,.24f,2.68f,Deck);
                    for(int side=-1;side<=1;side+=2){
                        for(int end=-1;end<=1;end+=2)
                            B(x+side*1.71f,y+1.42f,z+end*1.2f,.104f,2.38f,.104f,Lead);
                        B(x+side*1.71f,y+1.42f,z, .118f,2.34f,2.37f,C(0x739199,20));
                        B(x,y+.58f,z+side*1.24f,3.56f,.6f,.17f,Stone);
                        B(x,y+1.32f,z+side*1.24f,3.56f,.065f,.087f,Lead);
                    }
                    if(Fine){
                        for(int j=-5;j<=5;j++)
                            B(x+j*.351f,y+2.64f,z,.212f,.11f,2.71f,OakTable);
                        B(x,y+.48f,z-.67f,2.3f,.41f,.57f,OakTable);
                        B(x,y+.87f,z-.91f,2.3f,.48f,.09f,Deck);
                        g.Cylinder(V(x,y+.29f,z+.38f),.059f,.56f,Ink,7);
                        g.Cylinder(V(x,y+.85f,z+.38f),.44f,.067f,Ivory,12);
                        for(int j=-1;j<=1;j+=2){
                            B(x+j*1.37f,y+.54f,z+.55f,.41f,.52f,.46f,Stone);
                            MappedArt.Tuft(g,V(x+j*1.37f,y+.78f,z+.55f),.67f,(uint)(seed+j),true);
                        }
                    }else B(x,y+2.64f,z,3.68f,.11f,2.71f,OakTable);
                    break;
                }
                if(azure&&fitted==0&&feature>=2){
                    // Set back the plant deck and keep the same crown in the distance mesh.
                    float rise=feature==2?.84f:feature==3?1.48f:2.12f;
                    B(x,y+.11f,z,3.94f,.22f,2.88f,Lead);
                    B(x,y+rise*.5f,z,3.42f,rise,2.36f,Steel);
                    B(x,y+rise,z,3.68f,.16f,2.59f,feature==4?Ivory:Lead);
                    if(Fine){
                        for(float dy=.37f;dy<rise-.1f;dy+=.18f)
                            for(int side=-1;side<=1;side+=2)B(x,y+dy,z+1.19f*side,3.28f,.073f,.09f,Ink);
                        for(int k=-1;k<=1;k+=2){
                            B(x+k*.85f,y+rise+.25f,z,1.17f,.38f,1.21f,Stone);
                            g.Cylinder(V(x+k*.85f,y+rise+.44f,z),.46f,.066f,Ink,12);
                        }
                    }
                    if(!Fine)break;
                    fitted++;
                    continue;
                }
                if(!Fine){
                    // Keep the silhouette of the large monitor or stair enclosure.
                    if(feature==0)B(x,y+.49f,z,3.44f,.98f,2.43f,Lead);
                    if(feature==1)B(x,y+1.16f,z,3.18f,2.32f,2.35f,Stone);
                    break;
                }
                if(fitted==0&&feature==0){
                    // Sloping glazed roof monitor, with a raised curb and ribs.
                    B(x,y+.19f,z,3.48f,.36f,2.57f,Lead);
                    B(x,y+.68f,z+1.11f,3.44f,.68f,.21f,Stone);
                    for(int j=-1;j<=1;j+=2)
                        g.Tri(V(x+1.69f*j,y+.36f,z-j*1.2f),V(x+1.69f*j,y+.36f,z+j*1.2f),
                            V(x+1.69f*j,y+1.01f,z+1.2f),Steel);
                    var a=V(x-1.72f,y+.37f,z-1.22f);
                    var b=V(x-1.72f,y+1.04f,z+1.22f);
                    var across=V(3.44f,0,0);
                    g.Quad(a,b,b+across,a+across,C(0x527789,20));
                    for(int j=0;j<=5;j++)g.Beam(a+across*(j*.2f),b+across*(j*.2f),.065f,Ivory);
                }else if(fitted==0&&feature==1){
                    // Access stair enclosure with a metal door and exhaust slots.
                    B(x,y+1.13f,z,3.16f,2.26f,2.34f,style==2?C(0x89583d):Stone);
                    B(x,y+2.31f,z,3.45f,.15f,2.6f,Lead);
                    B(x-.69f,y+1,z-1.19f,1,2,.09f,Steel);
                    for(int j=0;j<4;j++)B(x+.71f,y+1.21f+.123f*j,z-1.19f,1,.069f,.08f,Lead);
                }else if(fitted==0&&feature==4){
                    // A north-light greenhouse wholly inside the checked roof disc.
                    var frame=style==2?Lead:Ivory;
                    var glass=C(0x79a09e,20);
                    B(x,y+.17f,z,3.32f,.34f,2.48f,Stone);
                    B(x,y+.97f,z,3.21f,1.26f,2.36f,glass);
                    for(int side=-1;side<=1;side+=2){
                        float edge=z+side*1.18f;
                        B(x,y+1.61f,edge,3.35f,.085f,.09f,frame);
                        var ridge=V(x-1.62f,y+2.24f,z);
                        var sill=V(x-1.62f,y+1.61f,edge);
                        var span=V(3.24f,0,0);
                        if(side>0)g.Quad(ridge,sill,sill+span,ridge+span,glass);
                        else g.Quad(sill,ridge,ridge+span,sill+span,glass);
                        for(int j=0;j<=4;j++){
                            var v=span*(j*.25f);
                            g.Beam(sill+v,ridge+v,.058f,frame);
                            g.Beam(sill+v,sill+v-Vector3.up*1.28f,.065f,frame);
                        }
                        float end=x+side*1.62f;
                        g.Tri(V(end,y+1.61f,z+side*1.18f),V(end,y+2.24f,z),V(end,y+1.61f,z-side*1.18f),glass);
                    }
                    B(x,y+2.24f,z,3.36f,.08f,.09f,frame);
                }else if(fitted==2)RoofServices(x,y+.03f,z,style);
                else if(fitted==0&&style!=1)Solar(x,y+.1f,z,1);
                else{
                    B(x,y+.08f,z,3.5f,.14f,3.3f,Paving);
                    for(int side=-1;side<=1;side+=2){
                        Planter(x+side*1.43f,y+.15f,z,.48f,2.98f);
                        B(x,y+.52f,z+side*1.51f,3.4f,.068f,.065f,Lead);
                        for(int i=-1;i<=1;i++)B(x+i*1.53f,y+.29f,z+side*1.51f,.067f,.52f,.067f,Lead);
                    }
                    Bench(V(x,y+.15f,z+.75f),0);
                    if(feature==3){
                        var oak=C(0x92633e);
                        for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2)
                            B(x+j*1.11f,y+1.29f,z+k*1.24f,.095f,2.32f,.095f,oak);
                        for(int j=-1;j<=1;j+=2)B(x+j*1.11f,y+2.46f,z,.14f,.17f,2.86f,oak);
                        for(int j=-4;j<=4;j++)B(x,y+2.6f,z+j*.31f,2.72f,.13f,.15f,oak);
                    }
                }
                if(++fitted>=3)break;
            }
        }

        void SharedSpaces(BlockEnvelope s,Tile t){
            if(s.hasBalcony){
                BalconyUse(s,t);
                float y=s.balconyHeight;
                var p=s.balcony;var n=s.balconyNormal;
                float angle=Atan2(n.x,-n.y)*Rad2Deg;
                var tangent=new Vector2(-n.y,n.x);
                g.Box(AtHeight(p,y-.073f),V(2.93f,.14f,.75f),Ivory,-angle);
                g.Box(AtHeight(p+n*.36f,y+.85f),V(2.91f,.064f,.062f),Ink,-angle);
                for(int j=-7;j<=7;j++)
                    g.Box(AtHeight(p+n*.36f+tangent*(j*.2f),y+.42f),V(.031f,.84f,.031f),Lead);
                var pot=p+tangent*1.02f;
                if(!HasBalconyTable)Planter(pot.x,y,pot.y,.52f,.49f);
            }
            if(s.hasCafe){
                float x=s.cafe.x,z=s.cafe.y;
                Top(x,.065f,z,2.73f,1.82f,Paving);
                g.Cylinder(V(x,.07f,z),.063f,2.36f,Lead,8);
                g.Cylinder(V(x,.79f,z),.52f,.08f,OakTable,12);
                bool staffed=Transit.LiveTerrace(t);
                if(!staffed)g.Cylinder(V(x,2.19f,z),.96f,.34f,Pick(74,2)==0?C(0xbd463a):C(0x31766e),10,.09f);
                for(int k=-1;k<=1;k+=2){
                    B(x+k*.89f,.48f,z,.48f,.08f,.51f,OakTable);
                    B(x+k*1.1f,.74f,z,.07f,.54f,.51f,OakTable);
                    for(int j=-1;j<=1;j++)if(j!=0)B(x+k*.89f,.265f,z+j*.2f,.36f,.38f,.055f,Steel);
                    if(!staffed)g.Cylinder(V(x+k*.3f,.85f,z),.077f,.15f,Ivory);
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

        void ArcadeDetails(BlockEnvelope block,Tile t,int style,float pitch,float height,bool retail,Color32 trim,bool boutique=false,bool flatBlock=false){
            int counter=0;
            foreach(var e in block.walls){
                var delta=e.b-e.a;
                float length=delta.magnitude;
                if(length<.6f)continue;
                var dir=delta.normalized;
                var normal=new Vector2(dir.y,-dir.x);
                float angle=Atan2(-dir.y,dir.x)*Rad2Deg;
                var mid=(e.a+e.b)*.5f;
                if(!flatBlock&&(style==1||style==2)){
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
                    if(StreetRenovation(t)&&Min(Vector2.Distance(p,e.a),Vector2.Distance(p,e.b))>1.1f)
                        EntryFinish(p,dir,normal,angle,retail,trim);
                    if(length>3.4f)AddressPlate(AtHeight(p+normal*.54f,2.64f),
                        V(dir.x,0,dir.y),V(normal.x,0,normal.y),angle);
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
                        if(width>=1.64f)Fascia(AtHeight(p+normal*(flatBlock?.665f:.28f),3.01f),AtHeight(normal,0),TradeName(t),width,.52f);
                    }
                }
                if(boutique||!retail||length<3.6f||flatBlock&&(t.kind==Kind.Offices||Catalog.Office(t)))continue;
                for(float x=2;x<length-1.75f;x+=4.5f){
                    var p=e.a+dir*x;
                    if(p.x>block.garageLeft-1.6f&&p.x<block.garageRight+1.6f||Abs(p.x-block.doorX)<2.6f)continue;
                    var color=counter%2==0?ShopPaint:Color32.Lerp(ShopPaint,Ink,.18f);
                    g.Box(AtHeight(p+normal*.16f,pitch-.41f),V(3.32f,.63f,.29f),color,angle);
                    var saved=g.origin;var yaw=g.yaw;
                    g.origin=saved+Quaternion.Euler(0,yaw,0)*AtHeight(p,0);g.yaw=yaw+angle;
                    string shop=TradeName(t);
                    StoreSign(0,pitch-.4f,-.327f,shop,Min(.076f,3.1f/(shop.Length*4)));
                    bool cloth=StreetRenovation(t);
                    for(int j=-4;j<=4;j++){
                        var stripe=(j&1)==0?color:Ivory;
                        B(j*.35f,pitch-.82f,-.41f,.35f,.13f,.81f,stripe);
                        if(cloth)HangingCloth(g,V(j*.35f,pitch-.865f,-.814f),Vector3.right*.35f,.147f,stripe);
                    }
                    g.origin=saved;g.yaw=yaw;
                    counter++;
                }
            }
        }
    }
}
