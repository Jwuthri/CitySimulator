using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.MappedStreets;

namespace Haven
{
    public static partial class MappedArt
    {
        internal static bool InsideBuilding(Vector3 p,RealRegion map=null){
            map??=GeometryRegion;
            return map!=null&&(planting??=new Planting()).InBuilding(p,map,RealRegion.Chunk(TileAt(p)));
        }
        internal static void SurveyTree(Geo g,Vector3 p,int family,int lod,int dbh=0){
            uint seed=Hash((uint)(p.x*8177+p.z));
            if(lod>1||lod==1&&seed%3!=0||GeometryRegion?.metroClearance[TileAt(p)]==true)return;
            float h=dbh>0?Clamp(3.2f+Sqrt(dbh)*1.35f,4,15):5.5f+(seed%38)*.1f;
            if(family==2){Palm(g,p,h,seed,lod);return;}
            if(family==3||family==4){
                g.Cylinder(p,.16f,h*.57f,Bark,6,.1f);
                for(int j=0;j<3;j++){
                    float r=(.25f-.047f*j)*h;
                    g.Cylinder(p+Vector3.up*(h*(.39f+.15f*j)),r,h*.29f,
                        C(family==3?0x286453+j*0x041004:0x9965af+j*0x0d1011),7,family==3?.05f:r*.49f);
                }
            }else Tree(g,p,h,seed%5==1?seed+1:seed,lod,true);
        }
    }

    internal sealed partial class DistrictLife
    {
        // Indoor exits have no visible interior. Move their furniture and
        // passenger origin together to a nearby opening on the street side.
        internal bool TreeClear(Vector3 p){
            if(graph.PortalClearance(p))return false;
            int k=Near(p,10,out var q);
            if(k<0||graph.spans[k].y>.14f)return true;
            return (q-p).sqrMagnitude>Pow(graph.spans[k].half+.18f,2);
        }
        void PlaceEntrance(Entry s,RealRegion map){
            if(!MappedArt.InsideBuilding(s.p,map))return;
            int k=Near(s.p,40,out var curb);
            var toward=k<0?Vector3.forward:(curb-s.p).normalized;
            toward.y=0;
            if(toward.sqrMagnitude<.01f)toward=Vector3.forward;
            for(int m=2;m<=18;m+=2)for(int j=0;j<8;j++){
                var p=s.p+Quaternion.Euler(0,45*((j+1)/2)*(j%2==0?1:-1),0)*toward*m;
                if(MappedArt.InsideBuilding(p,map)||map.Shore(p.x/16,p.z/16)<.9f)continue;
                int edge=Near(p,14,out var road);
                if(edge>=0&&(p-road).magnitude<graph.spans[edge].half+.45f)continue;
                s.p=p;return;
            }
        }
        internal float Approach(Entry s,float range,out float pitch){
            int k=Near(s.p,32,out var curb);
            var axis=k<0?Vector3.forward:graph.spans[k].dir;
            var normal=Right(axis)*Sign(Vector3.Dot(s.p-curb,Right(axis)));
            float depth=Clamp((s.p-curb).magnitude/14,.31f,.83f);
            var face=normal*depth+axis*Sqrt(1-depth*depth);
            float baseYaw=Atan2(face.x,face.z)*Rad2Deg;
            // Test both directions along the street, then shorter sight lines
            // for exits in narrow lanes or recessed station courtyards.
            float best=-1,bearing=baseYaw;
            pitch=32;
            for(int pass=0;pass<3;pass++){
                float tilt=pass==0?32:pass==1?55:72;
                float reach=range*Cos(tilt*Deg2Rad);
                for(int j=0;j<12;j++){
                    float yaw=baseYaw+30*((j+1)/2)*(j%2==0?1:-1);
                    var dir=Quaternion.Euler(0,yaw,0)*Vector3.forward;
                    float score=1;
                    for(float m=1;m<=reach+1;m+=1.5f){
                        var sample=s.p-dir*m;
                        if(MappedArt.InsideBuilding(sample)){score=0;break;}
                        if(m>3&&Obstructed(sample))score-=.06f;
                    }
                    if(score>best){bearing=yaw;pitch=tilt;best=score;}
                    if(best>=.99f)return bearing;
                }
                if(best>.62f)break;
            }
            return bearing;
        }
        internal Vector3 Direction(Entry s)=>graph.spans[s.edge].dir*(rules[s.edge].allowed<0?-1:1);
        internal Vector3 SignBase(Entry s)=>s.p+Right(Direction(s))*(graph.side*(graph.spans[s.edge].half+.31f));
        void DrawStreet(Geo g,int tile,int lod){
            if(lod>1||district[tile]==null)return;
            var white=C(0xe7e7d7);var steel=C(0x43535a);var blue=C(0x166ba0);var amber=C(0xf8b039);
            foreach(var s in district[tile]){
                var p=s.p;
                if(s.kind==8&&inventory.Contains(TileAt(p)))continue;
                if(s.kind is 8 or 39){if(TreeClear(p)&&!InBuilding(p))MappedArt.SurveyTree(g,p,s.kind==39?s.a:1,lod);continue;}
                if(lod!=0)continue;
                if(s.kind is 34 or 35){
                    var delta=s.q-p;
                    float len=delta.magnitude;
                    if(len<.2f||len>180)continue;
                    var v=delta/len;
                    float angle=Atan2(v.x,v.z)*Rad2Deg;
                    Vector3 mid=p+delta*.5f;
                    int road=Near(mid,14,out var anchor);
                    if(road<0)continue;
                    mid.y=anchor.y+.017f;
                    if(s.kind==34){
                        g.Box(mid,new Vector3(1.27f,.006f,len),C(s.a==1?0x387677:0x496f80),angle);
                        g.Box(mid+Right(v)*.64f+Vector3.up*.005f,new Vector3(.088f,.006f,len),white,angle);
                    }else for(float m=.3f;m<len;m+=.82f)
                        for(int j=-1;j<=1;j+=2)g.Box(mid+v*(m-len*.5f)+Right(v)*j*.95f,new Vector3(.27f,.012f,.35f),white,angle);
                    continue;
                }
                if(s.kind==36){
                    int n=Clamp(s.a/2,1,5);
                    for(int j=0;j<n;j++){
                        Vector3 a=p+Vector3.right*(j-n*.5f)*.75f+Vector3.forward*.35f,b=a-Vector3.forward*.7f;
                        g.Beam(a,a+Vector3.up,.055f,steel);g.Beam(b,b+Vector3.up,.055f,steel);
                        g.Beam(a+Vector3.up,b+Vector3.up,.055f,steel);
                    }
                    continue;
                }
                if(s.kind==37||s.kind==4){
                    bool metro=s.kind==4;
                    g.Cylinder(p,.055f,2.5f,steel,6);
                    g.Box(p+Vector3.up*2.45f,new Vector3(metro?1.24f:.45f,.46f,.12f),metro?C(city==5?0x226a53:0x234278):blue);
                    g.Box(p+Vector3.up*2.45f,new Vector3(metro?.94f:.24f,.09f,.14f),C(0xf6edc3,170));
                    if(metro)for(int j=-1;j<=1;j+=2){
                        var a=p+Vector3.right*(1.13f*j);
                        g.Box(a+new Vector3(0,.48f,-1),new Vector3(.1f,.91f,2),steel);
                        g.Beam(a+Vector3.up,a+Vector3.up-Vector3.forward*2,.11f,C(0xbfc8c2));
                    }
                    continue;
                }
                if(s.kind==5){
                    g.Box(p+Vector3.up*.58f,new Vector3(1.32f,1.04f,.88f),C(s.a==1?0x2c7662:0x586060));
                    g.Box(p+Vector3.up*1.12f,new Vector3(1.38f,.14f,.93f),s.a==1?amber:steel);
                    continue;
                }
                if(s.kind!=11&&s.kind!=12)continue;
                int k=s.edge;
                if(k<0)continue;
                var span=graph.spans[k];
                Vector3 dir=s.kind==11?Direction(s):span.dir,right=Right(dir);
                float yaw=Atan2(dir.x,dir.z)*Rad2Deg,half=span.half;
                void Box(float x,float y,float z,float w,float h,float depth,Color32 color)=>
                    g.Box(p+right*x+dir*z+Vector3.up*y,new Vector3(w,h,depth),color,yaw);
                if(s.kind==12){
                    int type=s.a&7;
                    if(type==4||type==3)for(int j=-1;j<=1;j+=2)Box(0,.026f,1.24f*j,half*2,.012f,.14f,white);
                    if(type!=1&&type!=4)for(float x=-half+.42f;x<half-.16f;x+=.78f){
                        if(type==2)for(int j=-1;j<=1;j+=2)Box(x,.026f,j,.27f,.014f,.27f,white);
                        else Box(x,.026f,0,.41f,.012f,2.22f,white);
                    }
                    if((s.a&16)!=0)for(int j=-1;j<=1;j+=2)Box(0,.1f,j*2,.93f,.19f,1.53f,C(0xaaaca5));
                    for(int j=-1;j<=1;j+=2){
                        if((s.a&128)==0&&type!=1){
                            float edge=j*(half+.72f);
                            if(city==8){
                                for(int band=0;band<6;band++)Box(edge,.2f+band*.4f,1.31f,.106f,.4f,.106f,band%2==0?C(0x232729):white);
                                Box(edge,2.53f,1.31f,.286f,.286f,.286f,C(0xffae16,158));
                            }else if(city==9||city==5||city==10){
                                Box(edge,.42f,1.35f,.105f,.84f,.105f,city==9?white:C(city==5?0x464340:0x696b6c));
                                Box(edge,.77f,1.35f,.109f,.112f,.109f,city==9?C(0xff9220):white);
                            }else{
                                Box(edge,1.24f,1.36f,.072f,2.48f,.072f,C(0x747778));
                                Box(edge,2.26f,1.36f,.62f,.62f,.057f,city==11?C(0x2469b0):C(0xc3d84c));
                                Box(edge,2.25f,1.36f,.092f,.34f,.069f,city==11?white:C(0x202628));
                            }
                        }
                        if((s.a&8)!=0){
                            Box(j*(half+.36f),.04f,0,.64f,.046f,1.67f,amber);
                            for(int m=-3;m<=3;m++)Box(j*(half+.36f),.07f,m*.2f,.52f,.023f,.041f,C(0xffdb7a));
                        }
                        if((s.a&96)!=0){
                            Box(j*(half+.35f),.82f,1.25f,.084f,1.64f,.084f,steel);
                            Box(j*(half+.35f),1.16f,1.25f,.19f,.36f,.17f,amber);
                            Box(j*(half+.35f),1.18f,1.15f,.113f,.14f,.037f,steel);
                        }
                    }
                    continue;
                }
                float lane=graph.side*half*.48f;
                if((s.b&64)!=0&&PaintFree(span,span.length*.5f))Box(graph.side*(half-1.14f),.015f,0,2.22f,.009f,span.length,C(0x994e40));
                bool arrow=(s.b&56)!=0&&PaintFree(span,1.6f);
                if(arrow)Box(lane,.032f,-.29f,.13f,.014f,1.47f,white);
                for(int bit=0;arrow&&bit<3;bit++)if((s.b&(8<<bit))!=0){
                    int side=bit-1;
                    var end=p+right*(lane+.62f*side)+dir*(side==0?1.15f:.41f)+Vector3.up*.035f;
                    if(side!=0)Box(lane+side*.31f,.032f,.41f,.64f,.014f,.13f,white);
                    else Box(lane,.032f,.74f,.13f,.014f,.8f,white);
                    var forward=side==0?dir:side*right;
                    g.Tri(end+forward*.32f,end-forward*.21f+Right(forward)*.29f,end-forward*.21f-Right(forward)*.29f,white);
                }
                if(s.name.Length==0&&(s.b&640)==0)continue;
                float offset=graph.side*(half+.31f);
                Box(offset,1.53f,0,.092f,3.06f,.09f,steel);
                Box(offset,2.89f,0,1.84f,.72f,.11f,white);
                Box(offset,2.89f,0,1.74f,.63f,.129f,(s.b&512)!=0?C(0xbf4c38):blue);
                Box(offset,2.91f,0,1.27f,.07f,.14f,white);
                Box(offset,2.74f,0,.77f,.044f,.14f,white);
            }
        }
    }
}
