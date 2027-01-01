using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // The survey has separate lines for the paths and traffic lanes.
        // Place one deck under the whole crossing at the two landmark bridges.
        static void RiverBridge(Geo g,Vector3 start,Vector3 end,float width,bool paris,int lod)
        {
            var length=(end-start).magnitude;
            var dir=(end-start)/length;
            var right=Right(dir);
            var up=Vector3.up;
            var center=At((start+end)*.5f,-.473f);
            float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
            var masonry=paris ? C(0xd7bd96):C(0x5b997e);
            var iron=paris ? Dark:C(0x1a614f);
            int sections=paris?1:CeilToInt(length/5f);
            Vector3 Point(Vector3 p)=>paris?p:p+up*RealRegion.WestminsterRise(p);
            if(paris)g.Box(center,new Vector3(length+2,1.05f,width),masonry,yaw);
            else for(int j=0;j<sections;j++){
                var a=Point(start+dir*(length*j/sections))+up*.052f;
                var b=Point(start+dir*(length*(j+1)/sections))+up*.052f;
                var span=right*(width*.5f);var drop=up*1.05f;
                g.Quad(a-span,b-span,b+span,a+span,masonry);
                g.Quad(a+span-drop,b+span-drop,b-span-drop,a-span-drop,iron);
                for(int side=-1;side<=1;side+=2){
                    var l=a+side*span;var r=b+side*span;
                    if(side<0)(l,r)=(r,l);
                    g.Quad(l-drop,l,r,r-drop,masonry);
                }
            }
            if(lod==Far)return;
            int bays=paris ? 5:7;
            for(int s=-1;s<=1;s+=2){
                var basePoint=At(start,.06f)+right*(s*(width*.5f-.26f));
                var tip=basePoint+dir*length;
                for(int j=0;j<sections;j++){
                    var a=Point(Vector3.Lerp(basePoint,tip,(float)j/sections));
                    var b=Point(Vector3.Lerp(basePoint,tip,(float)(j+1)/sections));
                    g.Beam(a+up*.62f,b+up*.62f,1.18f,masonry);
                    g.Beam(a+up*1.23f,b+up*1.23f,.27f,Trim);
                }
                for(int j=0;j<=bays;j++){
                    var p=Point(Vector3.Lerp(basePoint,tip,(float)j/bays));
                    float pier=2.1f+p.y-.06f;
                    g.Cylinder(p-up*pier,1.45f,pier+1.38f,masonry,8,1.04f);
                    g.Cylinder(p+up*1.38f,1.15f,.32f,Trim);
                    g.Cylinder(p+up*1.7f,.26f,4.21f,iron,6,.142f);
                    var lantern=p+up*5.73f;
                    g.Beam(lantern-dir*.91f,lantern+dir*.91f,.16f,iron);
                    for(int k=-1;k<=1;k++){
                        var foot=lantern+dir*(k*.86f)+up*(k==0?.42f:0);
                        if(k==0)g.Cylinder(lantern,.17f,.46f,iron,5);
                        g.Cylinder(foot,.29f,.74f,Light,6,.42f);
                        g.Cylinder(foot+up*.74f,.49f,.4f,iron,6,.05f);
                    }
                }
            }
        }

        static void RiversideMarket(Geo g,MapFeature line,Vector3 a,Vector3 dir,float length,int lod,uint seed)
        {
            var site=Planting.Nearby(line);
            var side=Right(dir);
            float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
            var up=Vector3.up;
            for(int i=0;i<18;i++){
                var at=At(a+dir*(9+i*(length-18)/17)+side*5.2f,0);
                if(!ClearTable(site,at,dir,side) || !site.Free(at+dir*2.4f) || !site.Free(at-dir*2.4f))continue;
                uint r=Hash(seed+(uint)i);
                if(i%4==0){
                    Parasol(g,at,dir,side,r,lod);
                    if(ClearTable(site,at+dir*3.8f,dir,side))Parasol(g,at+dir*3.8f,dir,side,r,lod);
                    continue;
                }
                if(i%4==1){
                    Tree(g,at,8.7f,r,lod);
                    FlowerBed(g,at-side*1.32f,dir,4.2f,r,lod);
                    continue;
                }
                var accent=C(Canvas[r%Canvas.Length]);
                var baseColor=C(0x1d624f);
                g.Box(at+up*.56f,new Vector3(5.9f,1.16f,2.64f),baseColor,yaw);
                g.Box(at+up*1.17f,new Vector3(6.14f,.14f,2.98f),Trim,yaw);
                for(int s=-1;s<=1;s+=2){
                    g.Box(at+side*(1.24f*s)+up*2.07f+dir*2.79f,new Vector3(.15f,2.16f,.15f),Dark,yaw);
                    g.Box(at+side*(1.24f*s)+up*2.07f-dir*2.79f,new Vector3(.15f,2.16f,.15f),Dark,yaw);
                    var eave=at+side*(s*1.89f)+up*3.05f;
                    for(int k=-4;k<=4;k++){
                        var x=dir*(k*.73f);
                        var y=dir*(s*.365f);
                        var t=at+up*4.13f+x;
                        var b=eave+x;
                        var color=(k&1)==0?accent:Trim;
                        g.Quad(b-y,t-y,t+y,b+y,color);
                        g.Quad(b-y-up*.34f,b-y,b+y,b+y-up*.34f,color);
                    }
                }
                // Shoppers face the counter and leave the walking lane free.
                for(int j=0;j<3;j++){
                    var visitor=at-side*(2.02f+j*.27f)+dir*(j*1.43f-1.6f);
                    var shirt=C(Canvas[(r+(uint)j)%Canvas.Length]);
                    var skin=j==1?C(0xbb7348):C(0xffca91);
                    g.Box(visitor+up*.46f,new Vector3(.42f,.92f,.34f),Dark,yaw);
                    g.Box(visitor+up*1.12f,new Vector3(.55f,.78f,.41f),shirt,yaw);
                    g.Box(visitor+up*1.67f,new Vector3(.37f,.4f,.37f),skin,yaw);
                    g.Box(visitor+up*1.82f,new Vector3(.42f,.17f,.42f),j==2?Copper:Dark,yaw);
                    if(lod==Close)
                        g.Box(visitor+dir*.4f+up*.61f,new Vector3(.26f,.51f,.36f),Trim,yaw);
                }
                if(lod==Mid)continue;
                for(int j=-3;j<=3;j++){
                    var tray=at+dir*(j*.76f)+up*1.34f;
                    g.Box(tray,new Vector3(.72f,.21f,1.97f),Copper,yaw);
                    g.Blob(tray+up*.186f,new Vector3(.38f,.24f,.91f),C(Flowers[(j+3)%Flowers.Length]),Hash((uint)(j+4)));
                }
            }
        }
    }
}
