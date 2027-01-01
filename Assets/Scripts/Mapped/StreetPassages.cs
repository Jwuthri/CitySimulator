using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Ground-floor wings share a ceiling with the full upper footprint.
        // No second roof, rooftop plant, shop canopy or balcony in the opening.
        static void PassageWalls(Geo g,MapFeature f,int lod,int city){
            var p=f.points;
            var masonry=city is 5 or 8 or 10?C(0xb7a893):C(0xa3a29c);
            var plinth=C(0x575b5b);
            var joint=C(0x76746f);
            float floor=Max(.02f,f.minHeight),top=f.height;
            if(floor>=top)return;
            for(int k=0;k<f.rings.Length;k++){
                int start=f.rings[k],end=k+1<f.rings.Length?f.rings[k+1]:p.Length;
                float area=0;
                for(int j=start;j<end;j++)area+=Cross(p[j]-p[start],p[j+1==end?start:j+1]-p[start]);
                bool flip=(area<0)!=(k>0);
                for(int j=start;j<end;j++){
                    int next=j+1==end?start:j+1;
                    var a=p[flip?next:j];var b=p[flip?j:next];
                    float length=(b-a).magnitude;
                    if(length<.01f)continue;
                    var axis=(b-a)/length;
                    var normal=Right(axis);
                    g.Quad(At(a,floor),At(a,top),At(b,top),At(b,floor),masonry);
                    if(lod==Far||length<.55f||top-floor<1)continue;
                    void Rail(float level,float width,Color32 c,float depth){
                        var offset=normal*depth;
                        g.Quad(At(a,level)+offset,At(a,level+width)+offset,
                               At(b,level+width)+offset,At(b,level)+offset,c);
                    }
                    Rail(floor,.52f,plinth,.022f);
                    Rail(top-.28f,.28f,joint,.027f);
                    if(lod!=Close)continue;
                    int panels=CeilToInt(length/3.2f);
                    for(int q=1;q<panels;q++){
                        var u=a+axis*(length*q/panels)+normal*.017f;
                        g.Beam(At(u,floor+.52f),At(u,top-.28f),.017f,joint);
                    }
                    if(length<3.1f)continue;
                    for(float t=1.55f;t<length-.7f;t+=6.4f){
                        var light=At(a+axis*t,top-.41f)+normal*.08f;
                        g.Beam(light-axis*.52f,light+axis*.52f,.122f,plinth);
                        light+=normal*.069f;
                        g.Beam(light-axis*.44f,light+axis*.44f,.063f,C(0xffedbf,199));
                    }
                }
            }
        }

        // Detached survey roofs (e.g. a toll canopy) span between verges.
        // The compiler checks both footings against neighbouring roads.
        static void CanopyFrame(Geo g,MapFeature f,int lod){
            var a=f.gantry[0];var b=f.gantry[1];
            var axis=(b-a).normalized;
            var steel=C(0x51595b);var footing=C(0x929592);
            float h=f.minHeight+.045f;
            g.Beam(At(a,h),At(b,h),.17f,steel);
            for(int sign=-1;sign<=1;sign+=2){
                var p=sign==1?b:a;
                g.Beam(p,At(p,h),.184f,steel);
                if(lod==Far)continue;
                g.Cylinder(p,.225f,.64f,footing,8);
                g.Beam(At(p,h-.73f),At(p-axis*sign*.72f,h),.098f,steel);
            }
        }
    }
}
