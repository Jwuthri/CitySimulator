using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Follow straight glazing bays and tangent corner arcs around one
        // closed perimeter, in the same order on all four elevations.
        void CornerTower(StreetPlate p,bool curved){
            float w=p.width,d=p.depth,z=p.z,h=p.pitch;
            int floors=p.floors;
            bool bronze=Pick(8043,2)!=0;
            bool fluted=!curved&&Pick(8190,2)!=0;
            var columns=C(bronze?0xb79469:curved?0xa0aeb5:0x4e5a5e);
            var spandrel=C(curved?0x254954:bronze?0x473e35:0x273747);
            var rim=C(curved?0xd1d1be:bronze?0x997957:0x65747b);
            var glass=C(curved?0x376176:bronze?0x605344:0x395463);
            int cap=curved?1+Pick(13871,3):fluted?2:Min(5,floors/3);
            int split=floors-cap;
            for(int level=0;level<2;level++){
                int start=level==0?1:split,last=level==0?split:floors;
                float retreat=level==0?0:Min((Min(w,d)-7.4f)*.5f,.64f+.21f*Pick(13872,5));
                float halfX=w*.5f-retreat,halfZ=d*.5f-retreat;
                float radius=curved?Min(halfX,halfZ)*(.396f+.081f*Pick(13873,6)):fluted?1.39f:2.57f;
                float sill=start*h,top=last*h;
                var center=V(0,0,z);
                for(int f=0;f<4;f++){
                    float span=f%2==0?halfX:halfZ,edge=f%2==0?halfZ:halfX;
                    int straight=Max(2,RoundToInt((span-radius)*2/1.645f));
                    int arcs=curved?4:1;
                    var a=Local(f,radius-span,0,edge);
                    for(int j=1;j<=straight+arcs;j++){
                        float angle=(j-straight)*PI/(2*arcs);
                        var b=j<=straight?Local(f,Lerp(radius-span,span-radius,(float)j/straight),0,edge):
                            Local(f,span-radius+radius*Sin(angle),0,edge-radius+radius*Cos(angle));
                        var n=Vector3.Cross(Vector3.up,b-a).normalized;
                        // A single mullion spans all the floors between setbacks.
                        if(fluted&&j<=straight+1)
                            Trim(center,f,Vector3.Dot(a,Local(f,1,0,0)),(sill+top)*.5f,edge+.155f,.189f,top-sill,.38f,columns);
                        else if(Fine||j==1||j==straight+1)
                            g.Box(center+a+n*.028f+Vector3.up*((sill+top)*.5f),V(.094f,top-sill,.094f),columns,0);
                        float scale=curved?1.065f:1.039f;
                        var outerA=center+a*scale;var outerB=center+b*scale;
                        var u=center+a;var v=center+b;
                        g.Quad(u+Vector3.up*sill,u+Vector3.up*top,v+Vector3.up*top,v+Vector3.up*sill,spandrel);
                        for(int i=start;i<last;i++){
                            float y=i*h;
                            var lo=Vector3.up*(y+.406f);var hi=Vector3.up*(y+h-.27f);
                            var left=u+n*.023f;var right=v+n*.023f;
                            int key=7191+f*83+j*251+i;
                            var light=Shade(glass,.74f);
                            var sky=Color32.Lerp(glass,C(0x91b4bd),.22f+Pick(key,4)*.036f);
                            g.Quad(left+lo,left+hi,right+hi,right+lo,light,sky,sky,light);
                            if(g.urbanSurfaces)g.Glazing(7+Pick(key,16)/32f);
                            if(fluted||!curved&&i%4!=0||!Fine&&i%2!=0)continue;
                            var ledge=Vector3.up*(y+.132f);
                            var thickness=Vector3.up*(curved?.197f:.085f);
                            g.Quad(outerA+ledge,outerA+ledge+thickness,outerB+ledge+thickness,outerB+ledge,rim);
                            if(Fine){
                                g.Quad(outerA+ledge+thickness,u+ledge+thickness,v+ledge+thickness,outerB+ledge+thickness,rim);
                                g.Quad(u+ledge,outerA+ledge,outerB+ledge,v+ledge,spandrel);
                            }
                        }
                        var soffit=Vector3.up*(top-.13f);var lid=Vector3.up*(top+.166f);
                        g.Quad(outerA+soffit,outerA+lid,outerB+lid,outerB+soffit,rim);
                        g.Tri(outerA+lid,center+lid,outerB+lid,Ballast(Lead));
                        if(Fine)g.Quad(u+soffit,outerA+soffit,outerB+soffit,v+soffit,spandrel);
                        a=b;
                    }
                }
            }
            CityPlant(0,z,h*floors+.17f,floors,spandrel,curved?0:fluted?2:3);
        }
    }
}
