using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Post and Stockton. Survey seeds identify the original parcels in region 6.
        static bool UnionNorth(Geo g,MapFeature f,int lod)
        {
            int kind;
            switch(f.seed){
                case 190623298: kind=1;break; // Apple, 300 Post
                case 284056346: kind=2;break; // Tiffany, 350 Post
                case 606459308: kind=3;break; // Saks, 384 Post
                case 965484989: kind=4;break; // 240 Stockton
                case 274877234: kind=5;break; // south of Maiden Lane
                case 946873182: kind=6;break;
                case 812221272: kind=7;break;
                case 1022555963: kind=8;break;
                case 478945131: kind=9;break;
                case 1044666718: kind=10;break;
                case 222484622: kind=11;break; // Neiman Marcus, Geary corner
                default:return false;
            }
            if(f.points==null || f.points.Length<3 || f.height<2)return false;
            float h=f.height;
            if(kind==11){UnionNeiman(g,f,lod);return true;}
            int wallHex=kind==1?0x9b9f9d:kind==2?0xc6bca8:kind==3?0xd7d1c2:
                kind==4?0xc6aa86:kind==5?0xb39470:kind==6?0xc2b298:
                kind==7?0xa09a8b:kind==8?0xa6a29b:kind==9?0xb9a387:0xbab4a8;
            var wall=C(wallHex);
            var trim=C(kind==2?0xe4d9c3:kind==3?0xe9e2d4:kind==4?0xd8c5a6:0xcac1b0);
            var dark=C(kind==2?0x504f4a:0x444a4b);
            var roof=kind==1?C(0x414952):Surface(0xbab5ab,Gravel);
            int[] rings=f.rings;
            int nr=rings==null||rings.Length==0?1:rings.Length;
            for(int ring=0;ring<nr;ring++){
                int s=rings==null||rings.Length==0?0:rings[ring];
                int e=ring+1<nr?rings[ring+1]:f.points.Length;
                float area=0;
                for(int j=s;j<e;j++)area+=Cross(f.points[j]-f.points[s],f.points[j+1==e?s:j+1]-f.points[s]);
                bool flip=(area<0)!=(ring>0);
                for(int j=s;j<e;j++){
                    int k=j+1==e?s:j+1;
                    Vector3 a=f.points[flip?k:j],b=f.points[flip?j:k];
                    float len=(b-a).magnitude;
                    if(len<.025f)continue;
                    var dir=(b-a)/len;
                    var outwards=Right(dir);
                    float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                    Vector3 P(float x,float y,float d)=>a+dir*x+Vector3.up*y+outwards*d;
                    void Face(float x,float y,float w,float ht,float d,Color32 c){
                        if(w>0 && ht>0)g.Quad(P(x,y,d),P(x,y+ht,d),P(x+w,y+ht,d),P(x+w,y,d),c);
                    }
                    void Box(float x,float y,float w,float ht,float d,float depth,Color32 c){
                        if(w>0 && ht>0 && depth>0)g.Box(P(x+w*.5f,y+ht*.5f,d-depth*.5f),new Vector3(w,ht,depth),c,yaw);
                    }
                    if(kind==1){
                        // Clear double-height storefront. Keep the interior visible
                        // through the sliding portals and the glazed side panels.
                        var steel=C(0xb4b6b2);
                        bool solid=len<8 || Abs(Vector3.Dot(outwards,new Vector3(.98714f,0,.15988f)))>.8f;
                        if(solid){
                            Face(0,0,len,h,0,steel);
                            if(lod!=Far){
                                for(float x=2.4f;x<len;x+=2.4f)Face(x,0,.026f,h,.013f,C(0x878b89));
                                for(float y=2.5f;y<h;y+=2.5f)Face(0,y,len,.024f,.014f,C(0x898d8b));
                            }
                            if(len>10 && Vector3.Dot(outwards,new Vector3(.98714f,0,.15988f))>.8f)
                                UnionAppleMark(g,P(len*.5f,h*.52f,.08f),dir,outwards,Min(3.1f,h*.24f));
                        }else{
                            var glass=C(0x6e9097,143);
                            Face(0,0,len,.32f,0,steel);
                            Face(0,h-.64f,len,.64f,0,steel);
                            int bays=Max(1,RoundToInt(len/3.2f));
                            float appleBay=len/bays;
                            for(int n=0;n<bays;n++){
                                float x=n*appleBay;
                                if(lod==Far || n==0 || n==bays-1){
                                    Face(x+.05f,.34f,appleBay-.1f,h-.99f,0,glass);
                                }else{
                                    // Narrow reflections and the top transom leave the
                                    // central door apertures open to the store.
                                    Face(x+.06f,h*.79f,appleBay-.12f,h*.21f-.64f,0,glass);
                                    if(lod==Close)Face(x+.12f,.4f,.085f,h*.78f,.02f,C(0x98aeb0,143));
                                }
                                if(lod!=Far)Box(x,0,.065f,h,.10f,.10f,steel);
                            }
                            if(lod!=Far){
                                Box(0,h*.49f,len,.10f,.11f,.11f,steel);
                                Box(0,.26f,len,.09f,.08f,.08f,steel);
                            }
                        }
                        continue;
                    }
                    Face(0,0,len,h,0,wall);
                    if(len<1.15f)continue;
                    float ground=Min(h*.36f,kind==3?5.8f:5.0f);
                    float topBand=kind==3?1.55f:kind==4?.9f:.65f;
                    if(lod!=Far){
                        Box(0,.1f,len,.34f,.18f,.18f,dark);
                        Box(0,ground-.19f,len,.24f,.26f,.26f,trim);
                        Box(0,h-topBand,len,topBand*.38f,.31f,.31f,trim);
                        Box(0,h-.23f,len,.23f,.42f,.42f,trim);
                    }
                    int floors=kind==2?10:kind==3?6:Max(2,RoundToInt((h-ground)/3.35f));
                    float story=(h-topBand-ground)/floors;
                    float spacing=kind==3?3.5f:kind==4||kind==5?2.3f:2.65f;
                    int count=Max(1,RoundToInt(len/spacing));
                    float bay=len/count;
                    for(int n=0;n<count;n++){
                        float x=n*bay;
                        var pane=C((n%5)==1?0x54656b:(n%5)==3?0x66777b:0x40535c,143);
                        float inset=kind==3?.14f:.18f;
                        float ww=bay*(1-2*inset);
                        Face(x+bay*inset,.48f,ww,ground-.83f,.035f,pane);
                        if(lod==Close){
                            Box(x+bay*inset,.46f,ww,.10f,.13f,.13f,trim);
                            Box(x+bay*.5f-.035f,.5f,.07f,ground-.8f,.13f,.13f,dark);
                        }
                        for(int floor=0;floor<floors;floor++){
                            float y=ground+floor*story+story*.17f;
                            float wh=story*(kind==2?.69f:kind==3?.66f:.71f);
                            bool blind=kind==3 && floor>=1 && floor<=4 && n!=count/2 && n!=0 && n!=count-1;
                            Face(x+bay*inset,y,ww,wh,.035f,blind?C(0xc9c0b2):pane);
                            if(lod==Far)continue;
                            if(kind==2 || kind==4 || kind==5 || kind==6){
                                Box(x+bay*inset,y-.10f,ww,.12f,.20f,.20f,trim);
                                if(lod==Close){
                                    Box(x+bay*inset,y+wh,ww,.12f,.17f,.17f,trim);
                                    Box(x+bay*.5f-.03f,y,.06f,wh,.10f,.10f,dark);
                                    Box(x+bay*inset,y+wh*.6f,ww,.045f,.10f,.10f,dark);
                                }
                            }else if(kind==3 && lod==Close){
                                Box(x+bay*inset,y-.09f,ww,.10f,.15f,.15f,trim);
                            }
                        }
                    }
                    if(kind==3 && lod!=Far){
                        // Continuous piers and a projecting stone cornice.
                        for(int n=0;n<=count;n++){
                            float x=Clamp(n*bay-.11f,0,Max(0,len-.22f));
                            Box(x,ground,.22f,h-ground-topBand,.19f,.19f,trim);
                        }
                        Box(0,h-1.1f,len,.28f,.56f,.56f,trim);
                    }
                    if(ring==0 && len>7){
                        string sign=kind==2?"TIFFANY & CO.":kind==3?"SAKS FIFTH AVENUE":
                            kind==4?"240 STOCKTON":null;
                        if(sign!=null && lod!=Far && (kind==4?Vector3.Dot(outwards,-UnionEast):Vector3.Dot(outwards,-UnionNorthDir))>.82f){
                            float sy=kind==4?ground-.91f:h-1.92f;
                            float size=kind==4?.82f:1.9f;
                            Box(.01f,sy,len-.02f,size,.65f,.65f,kind==4?dark:trim);
                            Letters(g,sign,P(len*.09f,sy+.12f,.68f),dir,outwards,len*.82f,size-.22f,kind==4?Trim:C(0x342f2d));
                        }
                    }
                }
            }
            g.SurveyCap(f,h,roof,false);
            if(kind==1){
                if(lod!=Far)UnionAppleInterior(g,f,lod);
            }else if(h>9)UnionServices(g,f,lod);
            return true;
        }

        static Vector3 UnionPoint(float u,float v,float y) =>
            new Vector3(4447.2f+u*.98714f-v*.15988f,y,4425.6f+u*.15988f+v*.98714f);
        static Vector3 UnionEast => new Vector3(.98714f,0,.15988f);
        static Vector3 UnionNorthDir => new Vector3(-.15988f,0,.98714f);

        static void UnionAppleInterior(Geo g,MapFeature f,int lod)
        {
            g.SurveyCap(f,.08f,C(0xd6cdb8),false);
            float yaw=-9.2f;
            for(int i=0;i<9;i++)for(int j=0;j<7;j++)
                g.Box(UnionPoint(29.4f+i*3.6f,65.8f+j*3.46f,f.height+.04f),
                    new Vector3(3.51f,.09f,3.37f),C((i+j)%4==1?0x48505b:0x3b424a),yaw);
            // The long cantilevered mezzanine and timber display tables.
            g.Box(UnionPoint(44,82,6.0f),new Vector3(31, .35f,12),C(0xbab8ad),yaw);
            g.Box(UnionPoint(44,82,5.76f),new Vector3(30.6f,.12f,11.7f),C(0xe3dbc6),yaw);
            int rows=lod==Close?3:2;
            for(int row=0;row<rows;row++)for(int col=0;col<5;col++){
                float u=30.5f+col*6.2f,v=67.3f+row*4.3f;
                g.Box(UnionPoint(u,v,.49f),new Vector3(1.0f,.82f,.62f),C(0x797772),yaw);
                g.Box(UnionPoint(u,v,.94f),new Vector3(2.5f,.14f,1.25f),C(0xc18e56),yaw);
                if(lod==Close)for(int k=-1;k<=1;k++)
                    g.Box(UnionPoint(u+k*.57f,v,1.05f),new Vector3(.36f,.07f,.45f),C(0x505b61),yaw);
            }
            for(int col=0;col<4;col++){
                float u=31.5f+col*8.2f;
                g.Box(UnionPoint(u,83,6.38f),new Vector3(1.45f,.42f,1.45f),C(0xb3aea1),yaw);
                g.Beam(UnionPoint(u,83,6.5f),UnionPoint(u,83,8.5f),.19f,C(0x79634b));
                UnionFoliage(g,UnionPoint(u,83,8.7f),1.18f,lod);
            }
            // Slim stair flights connect the floor to the mezzanine.
            if(lod==Close)for(int side=0;side<2;side++)for(int step=0;step<22;step++){
                float u=side==0?28.1f:59.2f;
                g.Box(UnionPoint(u,72.4f+step*.24f,.15f+step*.267f),
                    new Vector3(1.45f,.19f,.31f),C(0xa6aaa6),yaw);
            }
        }

        static void UnionFoliage(Geo g,Vector3 p,float r,int lod)
        {
            int n=lod==Close?10:6;
            var green=C(0x66834a);var light=C(0x819a53);var shade=C(0x4b6c3f);
            for(int i=0;i<n;i++){
                float a=2*PI*i/n,b=2*PI*(i+1)/n;
                Vector3 A=p+new Vector3(Cos(a)*r,0,Sin(a)*r);
                Vector3 B=p+new Vector3(Cos(b)*r,0,Sin(b)*r);
                g.Tri(p+Vector3.up*r*.86f,B,A,i%3==0?light:green);
                g.Tri(p-Vector3.up*r*.68f,A,B,shade);
            }
        }

        static void UnionAppleMark(Geo g,Vector3 center,Vector3 along,Vector3 front,float size)
        {
            // A small sculpted white emblem on the stainless-steel end wall.
            var white=C(0xe9ece5,200);
            Vector3 Q(float x,float y)=>center+along*(x*size)+Vector3.up*(y*size)+front*.035f;
            float[] xs={-.47f,-.49f,-.39f,-.22f,-.03f,.13f,.30f,.43f,.47f,.36f,.32f,.39f,.46f,.37f,.23f,.08f,-.07f,-.20f,-.34f};
            float[] ys={.12f,-.08f,-.31f,-.48f,-.42f,-.48f,-.38f,-.19f,-.05f,.04f,.17f,.29f,.34f,.43f,.48f,.43f,.46f,.48f,.38f};
            for(int i=0;i<xs.Length;i++){
                int j=(i+1)%xs.Length;
                g.Tri(Q(0,0),Q(xs[j],ys[j]),Q(xs[i],ys[i]),white);
            }
            g.Tri(Q(.02f,.50f),Q(.10f,.72f),Q(.29f,.80f),white);
            g.Tri(Q(.02f,.50f),Q(.29f,.80f),Q(.22f,.60f),white);
        }

        static string UnionGlyph(char c)
        {
            switch(c){
                case 'A':return "EHHVHHH";case 'B':return "UHHUHHU";
                case 'C':return "FGGGGGF";case 'D':return "UHHHHHU";
                case 'E':return "VGGUGGV";case 'F':return "VGGUGGG";
                case 'G':return "FGGJHHF";case 'H':return "HHHVHHH";
                case 'I':return "V44444V";case 'J':return "7222IIC";
                case 'K':return "HIKOKIH";case 'L':return "GGGGGGV";
                case 'M':return "HRLLHHH";case 'N':return "HPPLJJH";
                case 'O':return "EHHHHHE";case 'P':return "UHHUGGG";
                case 'Q':return "EHHHLID";case 'R':return "UHHUKIH";
                case 'S':return "FGGE11U";case 'T':return "V444444";
                case 'U':return "HHHHHHE";case 'V':return "HHHHHA4";
                case 'W':return "HHHLLRH";case 'X':return "HHA4AHH";
                case 'Y':return "HHA4444";case 'Z':return "V248GGV";
                case '0':return "EHJLPHE";case '1':return "4C4444E";
                case '2':return "EH1248V";case '3':return "U11E11U";
                case '4':return "26AIV22";case '5':return "VGGU11U";
                case '6':return "EGGUHHE";case '7':return "V124888";
                case '8':return "EHHEHHE";
                case '9':return "EHHF11E";case '&':return "CIA4LID";
                case '.':return "0000066";case '-':return "000E000";case '·':return "0004000";case '\'':return "4420000";default:return "0000000";
            }
        }

        internal static void Letters(Geo g,string text,Vector3 origin,Vector3 along,Vector3 front,float width,float height,Color32 color)
        {
            float cell=Min(width/(text.Length*6-1),height/7);
            float left=(width-cell*(text.Length*6-1))*.5f;
            for(int k=0;k<text.Length;k++){
                string glyph=UnionGlyph(text[k]);
                for(int row=0;row<7;row++){
                    int bits="0123456789ABCDEFGHIJKLMNOPQRSTUV".IndexOf(glyph[row]);
                    for(int col=0;col<5;){
                        if((bits & (1<<(4-col)))==0){col++;continue;}
                        int start=col++;
                        while(col<5 && (bits & (1<<(4-col)))!=0)col++;
                        Vector3 p=origin+along*(left+(k*6+start)*cell)+Vector3.up*((6-row)*cell)+front*.005f;
                        Vector3 q=p+along*((col-start)*cell);
                        g.Quad(p,p+Vector3.up*cell,q+Vector3.up*cell,q,color);
                    }
                }
            }
        }

        static void UnionNeiman(Geo g,MapFeature f,int lod)
        {
            // The curved glass rotunda entrance turns the Stockton / Geary corner.
            float u0=1e6f,u1=-1e6f,v0=1e6f,v1=-1e6f;
            foreach(var p in f.points){
                var d=p-new Vector3(4447.2f,0,4425.6f);
                float u=Vector3.Dot(d,UnionEast),v=Vector3.Dot(d,UnionNorthDir);
                u0=Min(u0,u);u1=Max(u1,u);v0=Min(v0,v);v1=Max(v1,v);
            }
            float h=f.height,r=Min(8,Min(u1-u0,v1-v0)*.3f);
            var wall=C(0x995d4d);var pale=C(0xa66c58);var seam=C(0x815447);
            var bronze=C(0x69594d);var glass=C(0x63757a,143);
            int curve=lod==Close?12:lod==Mid?8:4;
            var points=new Vector3[curve+4];
            points[0]=UnionPoint(u0,v0,0);points[1]=UnionPoint(u1,v0,0);
            points[2]=UnionPoint(u1,v1,0);
            for(int i=0;i<=curve;i++){
                float a=PI*.5f+PI*.5f*i/curve;
                points[i+3]=UnionPoint(u0+r+Cos(a)*r,v1-r+Sin(a)*r,0);
            }
            for(int i=0;i<points.Length;i++){
                var a=points[i];var b=points[(i+1)%points.Length];
                float len=(b-a).magnitude;if(len<.01f)continue;
                var dir=(b-a)/len;var front=Right(dir);
                float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                Vector3 P(float x,float y,float z)=>a+dir*x+Vector3.up*y+front*z;
                void Face(float x,float y,float w,float ht,float z,Color32 c){
                    g.Quad(P(x,y,z),P(x,y+ht,z),P(x+w,y+ht,z),P(x+w,y,z),c);
                }
                bool curved=i>=3 && i<points.Length-1;
                Face(0,0,len,h,0,curved?glass:wall);
                if(lod!=Far && !curved){
                    int nx=Max(1,RoundToInt(len/1.7f)),ny=Max(1,RoundToInt(h/1.7f));
                    float w=len/nx,ht=h/ny;
                    for(int x=0;x<nx;x++)for(int y=0;y<ny;y++){
                        if((x+y)%2==0)Face(x*w+.012f,y*ht+.012f,w-.024f,ht-.024f,.012f,pale);
                    }
                    int bays=Max(1,RoundToInt(len/3.6f));float bay=len/bays;
                    for(int x=0;x<bays;x++){
                        Face(x*bay+.25f,.45f,bay-.5f,Min(4.1f,h*.23f),.035f,glass);
                    }
                }
                if(curved){
                    for(float y=3.5f;y<h;y+=3.6f)Face(0,y,len,.12f,.035f,bronze);
                    if(lod!=Far)g.Beam(P(0,0,.055f),P(0,h,.055f),.11f,bronze);
                }
                if(!curved && len>15 && lod!=Far &&
                    (Vector3.Dot(front, -UnionEast)>.8f || Vector3.Dot(front,UnionNorthDir)>.8f)){
                    float sw=Min(len*.8f,17);
                    Vector3 at=P((len-sw)*.5f,Min(h-1.2f,5.4f),.06f);
                    Letters(g,"NEIMAN MARCUS",at,dir,front,sw,.92f,C(0xe6d7b9));
                }
            }
            g.SurveyCap(f,h,C(0x827a6d),false);
        }
    }
}
