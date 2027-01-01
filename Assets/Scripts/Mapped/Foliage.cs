using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Linden, chestnut, plane and oak tones. The low sun and the color
        // gradient of each bough supply the warm end of the foliage palette.
        static readonly int[] Leaves={
            0x70aa43,0x54a458,0x308354,0x4f903e,0x318861,0x87aa39,
            0x79aa45,0x549139,0x22765a,0x389550,0x419557,0x94af38
        };
        static readonly Color32 Bark=C(0x756047),Sapwood=C(0x9b8667),
            LeafShadow=C(0x1c483b),LeafLight=C(0xd0e96c),LeafBlue=C(0x537f68);

        // A shared table makes the randomized, interleaved rings cheap enough
        // for avenues. Angles increase clockwise when seen from above.
        static readonly Vector3[] Compass=Directions();
        static Vector3[] Directions()
        {
            var d=new Vector3[60];
            for(int j=0;j<d.Length;j++)
            {
                float a=j*(2*PI/d.Length);
                d[j]=new Vector3(Sin(a),0,Cos(a));
            }
            return d;
        }

        static void Tree(Geo g,Vector3 p,float h,uint seed,int lod,bool street=false)
        {
            if(GeometryRegion?.metroClearance[MappedStreets.TileAt(p)]==true)return;
            int city=GeometryRegion?.world??0;
            if((city==11 || city==10 && street && (seed%5)==1) && lod!=Far){
                Palm(g,p,h,seed,lod);
                return;
            }
            if(g.plants!=null){
                int level=g.plants.Lod;
                if(lod==Mid&&level==0)g.plants.Lod=1;
                var site=street?PlantingSite.Avenue:PlantingSite.Garden;
                if(street&&GeometryRegion?.surveyedStreets!=null)site=PlantingSite.Pollard;
                Plant(g,p,h,seed,site);
                g.plants.Lod=level;
                return;
            }
            float width=h*((street?.326f:.377f)+((seed>>11)%55)*.001f);
            var leaf=C(Leaves[seed%Leaves.Length]);
            // Flowering trees come in little groves and runs along an avenue.
            // Sample the same position for each mesh detail level.
            uint grove=Hash((uint)(FloorToInt(p.x/54)*1723+FloorToInt(p.z/54)));
            int bloom=city==9?26:city==5?16:city==10 || city==6?13:city==11?0:8;
            if((grove%100<bloom && (seed>>12)%5!=0) || (bloom>0 && seed%23==3))
            {
                bool violet=city==6 || city==10;
                leaf=Color32.Lerp(C(violet?0x9559cc:0xf36282),C(violet?0xd0a1eb:0xffc7cd),
                    ((seed>>9)%20)*.05f);
            }
            int angle=(int)((seed>>17)%60);
            var lean=Compass[angle]*(width*.122f);
            var up=Vector3.up;
            if(lod==Far)
            {
                // A broad shoulder with an offset, gently rounded top.
                var cap=p+lean+up*h;
                var basePoint=p+up*(h*.255f);
                var shadow=Color32.Lerp(leaf,LeafShadow,.43f);
                var light=Color32.Lerp(leaf,LeafLight,.21f);
                var center=p+up*(h*.626f);
                var last=center+Compass[angle]*width;
                for(int j=1;j<=5;j++)
                {
                    var next=center+Compass[(angle+j*12)%60]*width;
                    g.Tri(cap,last,next,light,leaf,leaf);
                    g.Tri(basePoint,next,last,shadow,leaf,leaf);
                    last=next;
                }
                return;
            }

            var fork=p+lean*.44f+up*(h*.31f);
            if(lod==Mid)
            {
                // Large park polygons and long avenues can use this district
                // mesh even when one end reaches the foreground. Preserve the
                // layered silhouette and the same leader as the close tree.
                Stem(g,p,fork+up*(h*.237f),h*.031f,h*.018f,3,Bark);
                Bough(g,p+lean+up*(h*.719f),width*.775f,h*.281f,leaf,seed,5);
                for(int j=0;j<2;j++)
                {
                    uint r=Hash(seed+1247u+(uint)j*17);
                    int bearing=(angle+(j==0 ? 11:34)+(int)(r%11))%60;
                    var spread=Compass[bearing]*(width*(.466f+((r>>3)%12)*.012f));
                    var center=p+spread+up*(h*(.515f+((r>>8)%12)*.01f));
                    var color=Color32.Lerp(leaf,j==0?LeafLight:LeafBlue,.139f);
                    Bough(g,center,width*(.54f+((r>>16)%9)*.012f),h*.208f,color,r,4);
                }
                return;
            }

            var bark=(seed&1)==0 ? Bark:Sapwood;
            Stem(g,p,fork,h*.034f,h*.021f,5,bark);
            Stem(g,fork, fork+up*(h*.308f)+lean,h*.022f,h*.013f,4,bark);
            // The main leader rises above three or four spreading scaffold
            // branches. Stagger their forks, aspect and colors independently.
            Bough(g,p+lean+up*h*.737f,width*.77f,h*.263f,leaf,seed,6);
            int count=(int)(seed>>8)%2+3;
            for(int j=0;j<count;j++)
            {
                uint r=Hash(seed+1247u+(uint)j*17);
                var dir=Compass[(angle+j*(60/count)+(int)(r%5))%60];
                float y=.501f+((r>>14)%151)*.001f;
                var center=p+up*(y*h)+dir*(width*(.49f+(r>>19)%13*.01f));
                var color=Color32.Lerp(leaf,j%2==1?LeafBlue:LeafLight,.07f+(r>>5)%12*.008f);
                Stem(g,fork+up*(j*h*.021f),center,h*.016f,h*.008f,3,bark);
                float radius=width*(.481f+(r>>12)%14*.01f);
                float depth=h*(.17f+(r>>4)%59*.001f);
                Bough(g,center,radius,depth,color,r,5);
                if(street || (r&3)==0){
                    var edge=center+dir*radius*.64f+up*depth*.23f;
                    Bough(g,edge,radius*.543f,depth*.575f,color,r>>5,4);
                    if(street && j%2==0)Sprays(g,edge,radius*.52f,depth*.55f,color,r,leaf.b>128);
                }
            }
        }

        // Both ends sit inside other geometry, so trunk and limbs need no caps.
        static void Stem(Geo g,Vector3 lower,Vector3 upper,float r0,float r1,int sides,Color32 bark)
        {
            var a=Compass[0];
            for(int j=1;j<=sides;j++)
            {
                var b=Compass[(j*60/sides)%60];
                g.Quad(lower+a*r0,lower+b*r0,upper+b*r1,upper+a*r1,bark);
                a=b;
            }
        }

        static void Bough(Geo g,Vector3 center,float width,float height,Color32 leaf,uint seed,int sides)
        {
            if(g.plants!=null){
                g.plants.Shrub(g,center,new Vector3(width,height,width),seed);
                return;
            }
            int start=g.Count;
            int angle=(int)(seed%60);
            int step=60/sides;
            var top=center+Vector3.up*height+Compass[angle]*(width*.16f);
            var foot=center-Vector3.up*(height*.89f);
            bool blossom=leaf.b>128 || leaf.r>207;
            var shade=Color32.Lerp(leaf,blossom?C(0x922f58):LeafShadow,.56f);
            var sun=Color32.Lerp(leaf,blossom?C(0xffefdd):LeafLight,.36f);
            // Alpha 1 is plain colour in Atlas and marks flexible foliage
            // in the district shader. Every vertex on a face uses the same tag.
            leaf.a=shade.a=sun.a=1;
            Vector3 a=default,b=default;
            Color32 ca=default,cb=default;
            for(int j=0;j<=sides;j++)
            {
                int i=(angle+j*step)%60;
                uint r=Hash(seed+(uint)i*313u);
                var c=center+Compass[i]*(width*(.88f+(r%21)*.009f))
                     -Vector3.up*(height*(.224f+((r>>5)%19)*.013f));
                var d=center+Compass[(i+step/2)%60]*(width*(.67f+((r>>10)%25)*.012f))
                     +Vector3.up*(height*(.464f+((r>>15)%28)*.009f));
                var cc=Color32.Lerp(shade,leaf,.42f+((r>>20)%21)*.02f);
                var cd=Color32.Lerp(leaf,sun,((r>>25)%26)*.023f);
                if(j>0)
                {
                    g.Tri(foot,c,a,shade,cc,ca);
                    g.Tri(a,c,b,ca,cc,cb);
                    g.Tri(b,c,d,cb,cc,cd);
                    g.Tri(top,b,d,sun,cb,cd);
                }
                a=c;b=d;ca=cc;cb=cd;
            }
            if(!g.low)g.SoftenFoliage(start,center);
        }
    }
}
