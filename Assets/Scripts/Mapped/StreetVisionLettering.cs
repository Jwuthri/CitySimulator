using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven {
    internal static partial class StreetVision {
        sealed partial class Wall {
            // A small single-line shop alphabet, in eighths of the cap height.
            // Stroke geometry is batched directly with the façade, including at
            // oblique viewing angles. No font atlas, text components or draw calls.
            static string Stroke(char c)=>c switch {
                'A'=>"003860 1454", 'B'=>"00084867655404 4463615000",
                'C'=>"6758180701105061", 'D'=>"000838576563513000",
                'E'=>"68080060 0454", 'F'=>"000868 0454", 'G'=>"67581807011050616434",
                'H'=>"0008 6068 0464", 'I'=>"0008", 'J'=>"0110405158",
                'K'=>"0008 0268 2460", 'L'=>"080060", 'M'=>"0008448880",
                'N'=>"00086068", 'O'=>"185867615010010718", 'P'=>"00084867655404",
                'Q'=>"185867615010010718 4260", 'R'=>"00084867655404 3460",
                'S'=>"675818070615536261501001", 'T'=>"0868 3830",
                'U'=>"080110506168", 'V'=>"083068", 'W'=>"0820456088", 'X'=>"0860 0068",
                'Y'=>"083468 3430", 'Z'=>"08680060",
                '0'=>"184857514010010718", '1'=>"162820", '2'=>"06184857560050",
                '3'=>"085824435351401001", '4'=>"40480363", '5'=>"580804445351401001",
                '6'=>"5748180701104051434404", '7'=>"085810", '8'=>"1848575644140301104051534414060718",
                '9'=>"0110405157481807051454", '&'=>"635140200103464738170660",
                '\u0301'=>"1032", '\u0300'=>"1230", '\u0302'=>"002240",
                '\u0308'=>"0001 4041", '\u0327'=>"233100", '-'=>"0444", '.'=>"0001", '\''=>"1816", _=>""
            };
            static int Advance(char c)=>c switch{
                >= '\u0300' and <= '\u036f'=>0,
                'I' or '.' or '\''=>3,'1'=>5,' ' or '-'=>6,'M' or 'W'=>11,
                >= '0' and <= '9' or 'J'=>8,_=>9
            };
            void Fascia(string text,float x,float y,float depth,float width,float height,Color32 ink){
                int span=-2;
                bool top=false,below=false;
                foreach(char c in text){
                    int step=Advance(c);
                    span+=step;
                    if(step==0){if(c=='\u0327')below=true;else top=true;}
                }
                if(span<1)return;
                float rise=top?3.9f:0,desc=below?3.35f:0;
                float unit=Min(height/(9.2f+rise+desc),width/span);
                float across=Min(unit*1.15f,width/span);
                float start=x-(span-1)*across*.5f;
                float baseY=y-(4+(rise-desc)*.5f)*unit;
                float centre=start;
                float radius=unit*(unit<.022f?.69f:.56f);
                foreach(char c in text){
                    int step=Advance(c);
                    float left=start,bottom=baseY;
                    if(step==0){
                        left=centre-2*across;
                        bottom+=unit*(c=='\u0327'?-3.35f:9.9f);
                    }else centre=start+(step-3)*.5f*across;
                    string path=Stroke(c);
                    Vector2 last=default;
                    bool move=true;
                    for(int i=0;i<path.Length;){
                        if(path[i]==' '){move=true;i++;continue;}
                        var pt=new Vector2(left+across*(path[i++]-'0'),bottom+unit*(path[i++]-'0'));
                        if(!move){
                            var v=(pt-last).normalized*radius;
                            var wing=new Vector2(-v.y,v.x);
                            var lo=last-v*.52f;var hi=pt+v*.52f;
                            Vector3 At(Vector2 a)=>P(a.x,a.y,depth);
                            g.Quad(At(lo-wing),At(lo+wing),At(hi+wing),At(hi-wing),ink);
                        }
                        move=false;last=pt;
                    }
                    start+=step*across;
                }
            }
        }
    }
}
