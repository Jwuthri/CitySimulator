using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Painted signwriter's strokes. Each pair is an x,y point in a
        // nine-unit cap height, with spaces between pen strokes.
        static string ShopGlyph(char c)=>c switch{
            'A'=>"004980 1464",'B'=>"00095978765505 5583826000",
            'C'=>"7869290702206081",'D'=>"00094987825000",
            'E'=>"79090070 0565",'F'=>"000979 0565",
            'G'=>"782907021060728444",'H'=>"0009 8089 0585",
            'I'=>"1989 5950 1080",'J'=>"1989 69621001",
            'K'=>"0900 0279 2580",'L'=>"090080",
            'M'=>"0009448980",'N'=>"00098089",
            'O'=>"206081877919070120",'P'=>"00096988866505",
            'Q'=>"206081877919070120 4380",'R'=>"00096988866505 4580",
            'S'=>"7869290706457382602001",'T'=>"0989 4940",
            'U'=>"090220608289",'V'=>"094089",'W'=>"0920466089",
            'X'=>"0980 0089",'Y'=>"094489 4440",'Z'=>"09890080",
            _=>""
        };

        void ShopTitle(Vector3 center,string word,float span,float height,Color32 paint,bool serif){
            float size=Min(height/9,span/(12*word.Length-4));
            var start=center-V((12*word.Length-4)*size*.5f,4.5f*size,0);
            var mesh=g;
            void Stroke(Vector3 a,Vector3 b,float width){
                var dir=(b-a).normalized;
                var cross=new Vector3(-dir.y,dir.x,0)*width;
                a-=dir*width*.48f;b+=dir*width*.48f;
                mesh.Quad(a-cross,a+cross,b+cross,b-cross,paint);
            }
            for(int i=0;i<word.Length;i++){
                string glyph=ShopGlyph(word[i]);
                var last=Vector3.zero;
                bool active=false;
                for(int k=0;k<glyph.Length;){
                    if(glyph[k]==' '){active=false;k++;continue;}
                    float x=glyph[k++]-'0',y=glyph[k++]-'0';
                    var p=start+V((i*12+x)*size,y*size,0);
                    if(active){
                        bool vertical=Abs(p.x-last.x)<.01f&&Abs(p.y-last.y)>size*5;
                        Stroke(last,p,size*(serif?(vertical?.724f:.398f):.609f));
                        if(serif&&vertical){
                            var tip=Vector3.right*(size*1.57f);
                            Stroke(p-tip,p+tip,size*.34f);
                            Stroke(last-tip,last+tip,size*.34f);
                        }
                    }
                    active=true;last=p;
                }
            }
        }
    }
}
