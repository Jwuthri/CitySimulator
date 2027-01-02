using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        internal void Equipment(Geo g,MapFeature building,float top,Entry roof){
            if(!fixtures.TryGetValue(building,out var list))return;
            foreach(var s in list){
                var p=s.p+Vector3.up*top;
                float angle=roof!=null&&roof.b>=0?roof.b:180;
                if(s.a==2){
                    g.Cylinder(p-Vector3.up*2,.42f,3.85f,C(0x855544),8,.34f);
                    g.Cylinder(p+Vector3.up*1.84f,.41f,.18f,C(0x414246),8);
                }else{
                    float w=s.a==1?2:1;
                    g.Box(p,new Vector3(w+.07f,.36f,1.55f),C(0x747b80),angle);
                    g.Box(p+Vector3.up*.2f,new Vector3(w,.07f,1.47f),C(s.a==1?0x243858:0x719396),angle);
                    g.Box(p+Vector3.up*.25f,new Vector3(.04f,.031f,1.5f),C(0xa5b3bd),angle);
                }
            }
        }
        void DrawDetail(Geo g,int tile,int lod){
            if(lod>1)return;
            var up=Vector3.up;
            if(cover!=null&&lod==0){
                for(int j=0;j<16;j++)for(int i=0;i<16;i++){
                    int x=tile%32*16+i,z=tile/32*16+j,t=x+512*z;
                    int code=cover[t];
                    if(code!=10&&code!=20&&code!=30&&code!=90&&code!=95)continue;
                    var p=new Vector3(x*16,0,z*16);
                    if(inventory.Contains(t)||HasTree(p)||Near(p,6,out _)>=0||graph.PortalClearance(p)||InBuilding(p))continue;
                    float h=code==10?1.35f:code==30?.27f:.76f;
                    for(int k=0;k<3;k++)
                        g.Cylinder(p+new Vector3(k-1,0,Sin(t+k)),h*.69f,h,C(code>=90?0x919055:code==30?0x849953:0x50733e),6,h*.37f);
                }
            }
            if(details[tile]==null)return;
            var metal=C(0x3c474b);
            foreach(var s in details[tile]){
                var p=s.p;
                if(s.kind==51){if(TreeClear(p)&&!InBuilding(p))MappedArt.SurveyTree(g,p,s.a,lod,s.b);continue;}
                if(s.kind==50){
                    float h=s.a>10?Clamp(.1f*s.a,2,17):6;
                    float r=Clamp(.13f+Sqrt(s.values[0])*.001f,.15f,.37f);
                    g.Box(p+up*h*.5f,new Vector3(.093f,h,.093f),metal);
                    g.Box(p+up*h,new Vector3(r*2,.21f,r*1.6f),C(s.b>3500?0xddefff:0xffda9c,(byte)(s.values[1]==2?0:s.values[1]==1?255:218)));
                    continue;
                }
                if(lod>0)continue;
                if(s.kind==52){
                    Vector3 Point(int j)=>new Vector3(s.values[2*j]*.125f,.116f,s.values[2*j+1]*.125f);
                    for(int j=s.a*2;j<s.values.Length;j+=3){
                        var a=Point(s.values[j]);var b=Point(s.values[j+1]);var c=Point(s.values[j+2]);
                        MappedArt.SidewalkTriangle(g,a,b,c,C(0xb9b3a7,88));
                    }
                }else if(s.kind==43){
                    var v=s.q-p;float length=v.magnitude;
                    if((s.b&1)!=0)g.Steps(s,dem);
                    else{
                        if(city==7&&s.b==0)continue;
                        var lateral=Right(v.normalized)*(s.a*.005f);
                        int count=Max(1,CeilToInt(length/2));
                        for(int j=0;j<count;j++){
                            var a=p+up*.061f+v*(j/(float)count);
                            var b=p+up*.061f+v*((j+1f)/count);
                            MappedArt.Pavement(g,a-lateral,b-lateral,b+lateral,a+lateral,C(0xb9b3a7,88),dem);
                        }
                    }
                    if((s.b&2)!=0){
                        var off=Right(v.normalized)*(s.a*.0044f);
                        int spans=Max(1,CeilToInt(length/2));
                        var start=p+off;
                        g.Beam(start,start+up*.91f,.06f,metal);
                        for(int j=1;j<=spans;j++){
                            var end=Vector3.Lerp(p,s.q,j/(float)spans)+off;
                            g.Beam(start+up*.9f,end+up*.9f,.05f,metal);
                            g.Beam(end,end+up*.91f,.06f,metal);
                            start=end;
                        }
                    }
                }else if(s.kind==45){
                    Bay(s,out var dir,out var step,out int n);
                    float yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                    for(int j=0;j<n;j++)for(int i=-1;i<=1;i+=2)
                        g.Box(p+step*(j+.5f)+Right(dir)*(i*1.18f)+up*.114f,new Vector3(.067f,.018f,4.6f),C(s.a==2?0x338ac1:0xe2dfce),yaw);
                }else if(s.kind==42&&s.a>=6){
                    if(s.a==6){
                        g.Box(p+up*1.35f,new Vector3(2,2.7f,2),C(0x566c76));
                        g.Box(p+up*2.75f,new Vector3(2.18f,.12f,2.18f),metal);
                    }else g.Box(p+up*.087f,new Vector3(.85f,s.a==7?.072f:.24f,.51f),C(s.a==7?0xd3bc7e:0xaaa494));
                }else if(s.kind is 41 or 49 or 42){
                    bool door=s.kind==42;
                    float yaw=Atan2(s.q.x,s.q.z)*Rad2Deg,w=door?(s.a==2?3.1f:s.b==1?1.64f:1.22f):3.6f;
                    void Panel(float y,float z,float width,float height,float depth,Color32 color)=>
                        g.Box(p+up*y+s.q*z,new Vector3(width,height,depth),color,yaw);
                    Panel(1.31f,0,w,2.56f,.14f,metal);
                    Panel(1.29f,.09f,w-.18f,2.36f,.063f,C(door?(s.a==2?0x636965:0x533d34):0x2d424c));
                    if(door){
                        if(s.a==2)for(int j=1;j<=6;j++)Panel(j*.35f,.133f,w-.21f,.028f,.02f,metal);
                        else Panel(1.74f,.13f,w-.36f,.92f,.03f,C(0x26353c));
                        continue;
                    }
                    Panel(1.3f,.14f,.085f,2.4f,.056f,metal);
                    var brand=C(s.a switch{1=>0x165f58,2=>0x962e25,3=>0x138244,5=>0x21354a,_=>0x414155});
                    Panel(2.7f,.14f,w+.12f,.47f,.35f,brand);
                    if(s.a<=2)Panel(2.52f,.56f,w,.115f,1.1f,brand);
                    if(s.a==3){
                        Panel(2.71f,.36f,.36f,.12f,.05f,C(0xd7ffd2,172));
                        Panel(2.71f,.36f,.12f,.36f,.05f,C(0xd7ffd2,172));
                    }
                }
            }
        }
    }
}
