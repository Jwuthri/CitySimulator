using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // The Powell Street hotel and the Geary Street department stores.
        // Local axes follow the street grid around the square.
        static Vector2 SquareWestLocal(Vector3 p)
        {
            float x=p.x-4447.2f,z=p.z-4425.6f;
            const float c=.98714f,s=-.15988f;
            return new Vector2(x*c-z*s,x*s+z*c);
        }

        static bool UnionWest(Geo g,MapFeature f,int lod)
        {
            if(f==null || f.type!=1 || f.points==null || f.points.Length<3 || f.height<=0)return false;
            Vector3 center=Vector3.zero;
            foreach(var p in f.points)center+=p;
            center/=f.points.Length;
            var local=SquareWestLocal(center);
            float x=local.x,z=local.y,h=f.height;
            // Survey parts are kept at their recorded heights and outlines.
            int kind=0;
            if(x> -143 && x< -81 && z> -45 && z<46 && h>=55 && h<=66)kind=1;
            else if(x> -180 && x< -147 && z> -46 && z<47 && h>=105 && h<=135)kind=2;
            else if(x> -43 && x<65 && z> -151 && z< -60 && h>=40 && h<=51)kind=3;
            else if(x> -65 && x< -37 && z> -108 && z< -61 && h>=23 && h<=31)kind=4;
            else if(x> -115 && x< -79 && z> -106 && z< -60 && h>=23 && h<=38)kind=4;
            if(kind==0 || f.minHeight>.5f)return false;

            Color32 wall=kind==1?C(0xcdbb9d):kind==2?C(0xb7a88e):
                kind==3?C(0xb6aaa0):C(0xd5c2a4);
            Color32 trim=kind==1?C(0xe3d4b9):kind==2?C(0xd0c2a7):
                kind==3?C(0xd3c6b8):C(0xe7d7b9);
            Color32 shadow=C(0x8a7963),frame=kind==1?C(0x726b57):C(0x6d6861);
            Color32 roof=kind==1?Surface(0xa0553d,Clay):Surface(0xb1ada4,Gravel),glass=C(0x365363,138),warm=C(0x9c7750,156);
            if(kind==2){glass=C(0x425d69,140);frame=C(0x8c8070);}
            if(kind==3){glass=C(0x466170,140);frame=C(0x807971);}
            var pnts=f.points;
            int nr=f.rings==null?0:f.rings.Length;
            for(int ring=0;ring<Max(1,nr);ring++)
            {
                int start=nr==0?0:f.rings[ring],end=ring+1<nr?f.rings[ring+1]:pnts.Length;
                float area=0;
                for(int j=start;j<end;j++)
                    area+=Cross(pnts[j]-pnts[start],pnts[j+1==end?start:j+1]-pnts[start]);
                bool flip=(area<0)!=(ring>0);
                for(int j=start;j<end;j++)
                {
                    int next=j+1==end?start:j+1;
                    Vector3 a=pnts[flip?next:j],b=pnts[flip?j:next];
                    float length=(b-a).magnitude;
                    if(length<.08f)continue;
                    var dir=(b-a)/length;
                    var outward=Right(dir);
                    float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                    Vector3 P(float u,float y,float d)=>a+dir*u+Vector3.up*y+outward*d;
                    void Face(float u,float y,float w,float ht,float d,Color32 col)
                    {
                        if(w<=0||ht<=0)return;
                        g.Quad(P(u,y,d),P(u,y+ht,d),P(u+w,y+ht,d),P(u+w,y,d),col);
                    }
                    void Block(float u,float y,float w,float ht,float d,float depth,Color32 col)
                    {
                        if(w<=0||ht<=0)return;
                        g.Box(P(u+w*.5f,y+ht*.5f,d-depth*.5f),new Vector3(w,ht,depth),col,yaw);
                    }
                    void Band(float y,float ht,float projection,Color32 col)
                    {
                        // A thin continuous moulding follows every survey edge.
                        if(lod==Close)Block(0,y,length,ht,projection,projection+.015f,col);
                        else Face(0,y,length,ht,projection,col);
                    }
                    g.Quad(P(0,0,0),P(0,h,0),P(length,h,0),P(length,0,0),wall);
                    if(length<1.1f)continue;
                    if(lod!=Far && ring==0)
                        Block(0,h,length,.38f,.02f,.30f,trim);

                    if(kind==1 || kind==4)
                    {
                        float ground=kind==1?6.1f:4.8f;
                        float crown=kind==1?3.8f:2.1f;
                        int floors=Max(1,RoundToInt((h-ground-crown)/(kind==1?4.2f:3.7f)));
                        float pitch=(h-ground-crown)/floors;
                        int bays=Max(1,RoundToInt(length/(kind==1?3.7f:3.3f)));
                        float step=length/bays;
                        Band(.18f,.46f,.16f,shadow);
                        Band(ground-.38f,.32f,.35f,trim);
                        Band(ground,.22f,.25f,trim);
                        Band(h-crown-.35f,.35f,.42f,trim);
                        Band(h-.72f,.23f,.42f,shadow);
                        Band(h-.47f,.47f,.72f,trim);
                        if(lod!=Far)
                        {
                            // Rusticated stone courses at pedestrian height.
                            for(float y=1.0f;y<ground-.6f;y+=.85f)
                                Face(0,y,length,.045f,.012f,shadow);
                            if(kind==1)
                            {
                                Band(ground+pitch*2-.18f,.22f,.22f,trim);
                                Band(h-crown+.38f,.23f,.25f,trim);
                            }
                        }
                        for(int k=0;k<bays;k++)
                        {
                            float u=(k+.5f)*step,ww=Min(step*.64f,2.65f);
                            float left=u-ww*.5f;
                            // Tall ground-floor arcade, with a stone arch ring.
                            float bottom=.72f, spring=ground*.63f, rise=Min(ww*.5f,ground*.3f);
                            Face(left,bottom,ww,spring-bottom,.025f,glass);
                            int arc=lod==Close?10:lod==Mid?5:3;
                            Vector3 prev=P(left,spring,.03f);
                            for(int q=1;q<=arc;q++)
                            {
                                float t=PI*q/arc;
                                var cur=P(u-ww*.5f*Cos(t),spring+rise*Sin(t),.03f);
                                g.Tri(P(u,spring,.03f),prev,cur,glass);
                                if(lod==Close)
                                    g.Beam(prev+outward*.10f,cur+outward*.10f,.16f,trim);
                                prev=cur;
                            }
                            if(lod==Close)
                            {
                                Block(left-.13f,bottom,.13f,spring-bottom,.16f,.16f,trim);
                                Block(left+ww,bottom,.13f,spring-bottom,.16f,.16f,trim);
                                Block(u-.035f,bottom,.07f,spring-bottom,.08f,.06f,frame);
                                Block(left,spring-.06f,ww,.09f,.09f,.08f,frame);
                            }
                            for(int row=0;row<floors;row++)
                            {
                                float y=ground+row*pitch+pitch*.19f,hh=pitch*.62f;
                                Color32 pane=((k*7+row*3+f.seed)&15)==0?warm:glass;
                                Face(left,y,ww,hh,.028f,pane);
                                if(lod==Far)continue;
                                if(lod==Close)
                                {
                                    Block(left-.12f,y-.08f,.12f,hh+.17f,.15f,.15f,trim);
                                    Block(left+ww,y-.08f,.12f,hh+.17f,.15f,.15f,trim);
                                    Block(u-.035f,y,.07f,hh,.075f,.055f,frame);
                                    Block(left,y+hh*.53f,ww,.075f,.075f,.055f,frame);
                                    if(kind==1 && row==floors-1)
                                        Block(left-.17f,y+hh,ww+.34f,.18f,.23f,.23f,trim);
                                }
                                if(lod==Close)Block(left-.18f,y-.16f,ww+.36f,.16f,.32f,.32f,trim);
                                else Face(left-.1f,y-.12f,ww+.2f,.12f,.12f,trim);
                            }
                            // Recessed attic windows and paired cornice brackets.
                            if(kind==1)
                            {
                                Face(u-ww*.34f,h-crown+.8f,ww*.68f,crown*.43f,.025f,glass);
                                if(lod==Close)
                                    Block(u-.18f,h-.98f,.36f,.48f,.53f,.53f,trim);
                            }
                        }
                        if(kind==1 && ring==0 && length>9 && outward.x*.98714f+outward.z*.15988f>.88f)
                        {
                            // The Powell Street entrance canopy and its red fascia.
                            var mid=SquareWestLocal(P(length*.5f,0,0));
                            if(Abs(mid.y)<18)
                            {
                                float w=Min(length-.8f,10.8f),u=(length-w)*.5f;
                                var red=C(0x852e36);
                                if(lod!=Far)Block(u,4.5f,w,.28f,2.1f,2.1f,red);
                                Face(u,4.38f,w,.65f,2.12f,red);
                                SquareLetters(g,P(length*.5f,4.71f,2.14f),dir,outward,"WESTIN ST FRANCIS",Min(.095f,w/70));
                                if(lod==Close)
                                {
                                    // Angled flagstaffs flank the entrance.
                                    for(int side=-1;side<=1;side+=2)
                                    {
                                        float at=length*.5f+side*w*.39f;
                                        var foot=P(at,6.2f,.15f);
                                        var tip=P(at,8.8f,2.0f);
                                        g.Beam(foot,tip,.065f,C(0x91734b));
                                        var top=tip-Vector3.up*.12f;
                                        var fly=dir*(side*1.28f);
                                        for(int stripe=0;stripe<7;stripe++)
                                        {
                                            var aa=top-Vector3.up*(stripe*.13f);
                                            var bb=aa-Vector3.up*.13f;
                                            g.Quad(aa,bb,bb+fly,aa+fly,C((stripe&1)==0?0xad3943:0xf0e6d6));
                                        }
                                        var canton=top+outward*.012f;
                                        g.Quad(canton,canton-Vector3.up*.52f,
                                            canton-Vector3.up*.52f+fly*.43f,canton+fly*.43f,C(0x344b69));
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        bool tower=kind==2;
                        float baseH=tower?5.5f:5.8f;
                        float cap=tower?1.6f:2.2f;
                        int floors=Max(1,RoundToInt((h-baseH-cap)/(tower?3.65f:4.15f)));
                        float pitch=(h-baseH-cap)/floors;
                        int bays=Max(1,RoundToInt(length/(tower?3.05f:4.1f)));
                        float step=length/bays;
                        Band(.15f,.42f,.13f,shadow);
                        Band(baseH-.28f,.32f,.25f,trim);
                        Band(h-.48f,.48f,.42f,trim);
                        for(int k=0;k<bays;k++)
                        {
                            float u=k*step,margin=step*(tower?.14f:.105f),ww=step-2*margin;
                            Face(u+margin,.7f,ww,baseH-1.2f,.03f,glass);
                            for(int row=0;row<floors;row++)
                            {
                                float y=baseH+row*pitch;
                                float gap=tower?.25f:.58f;
                                Color32 pane=((k*5+row*13+f.seed)&31)==0?warm:glass;
                                Face(u+margin,y+gap,ww,pitch-gap-.19f,.03f,pane);
                                if(lod!=Far)
                                {
                                    Face(u,y,step,.16f,.12f,trim);
                                    if(lod==Close && !tower)
                                        Block(u+margin,y+gap-.12f,ww,.12f,.24f,.24f,trim);
                                }
                            }
                            if(tower && lod!=Far && k%3==0)
                            {
                                if(lod==Close)Block(u+.025f,baseH,.18f,h-baseH-.5f,.24f,.24f,trim);
                                else Face(u+.025f,baseH,.18f,h-baseH-.5f,.16f,trim);
                            }
                        }
                        if(kind==3 && ring==0 && length>28)
                        {
                            var localNormal=new Vector2(outward.x*.98714f+outward.z*.15988f,
                                                        -outward.x*.15988f+outward.z*.98714f);
                            if(localNormal.y>.96f && length>85){
                                // Geary has two very different elevations. The former
                                // I. Magnin building is clad in white stone. The main
                                // entry next door has a bowed, multi-floor glass wall.
                                float wing=length*.37f;
                                var marble=C(0xe7e2da);
                                Block(0,0,wing,h,.34f,.38f,marble);
                                float pitchX=wing/9,pitchY=(h-11)/9;
                                for(int ix=1;ix<=7;ix++)for(int iy=0;iy<9;iy++){
                                    float xx=(ix+.2f)*pitchX,yy=5+iy*pitchY;
                                    Face(xx,yy,.6f*pitchX,pitchY*.67f,.38f,glass);
                                    if(lod==Close)Block(xx,yy-.1f,.6f*pitchX,.11f,.53f,.17f,Metal);
                                }
                                for(int n=0;n<7;n++)
                                    Face(1+n*(wing-1)/7,.25f,(wing-2)/7-.26f,4.13f,.39f,glass);
                                float span=length-wing;
                                int panes=lod==Far?10:26;
                                Vector3 Bow(int i,float y){
                                    float t=(float)i/panes;
                                    return P(wing+span*t,y,.52f+2.1f*Pow(Max(0,1-Abs(t-.5f)*4),2));
                                }
                                for(int pane=0;pane<panes;pane++){
                                    var tint=pane%4==0?C(0x435461,141):C(0x526879,137);
                                    g.Quad(Bow(pane,0),Bow(pane,h-.9f),Bow(pane+1,h-.9f),Bow(pane+1,0),tint);
                                    g.Beam(Bow(pane,0),Bow(pane,h-.9f),pane%5==0?.53f:.14f,Metal);
                                    for(int row=1;row<=8;row++){
                                        float y=row*(h-1.35f)/8;
                                        g.Beam(Bow(pane,y),Bow(pane+1,y),.47f,frame);
                                        if(lod==Close)g.Beam(Bow(pane,y-.36f),Bow(pane+1,y-.36f),.1f,trim);
                                    }
                                }
                                Block(wing,h-.96f,span,1.01f,2.78f,2.8f,trim);
                                Block(wing+span*.36f,4.1f,span*.28f,.45f,4.3f,4.32f,C(0xa12d3a));
                                UnionLetters(g,"MACY'S",P(wing*.22f,h-4.8f,.46f),dir,outward,wing*.56f,2.53f,Dark);
                                UnionLetters(g,"MACY'S",P(wing+.35f*span,h-4.6f,2.78f),dir,outward,span*.30f,2.65f,Trim);
                            }
                            else if(localNormal.x<-.83f)
                            {
                                float width=Min(13f,length*.35f),u=(length-width)*.5f;
                                var red=C(0xc32a40);
                                Face(u,h-5.0f,width,2.5f,.18f,C(0x45474b));
                                float px=Min(.24f,width/32);
                                SquareLetters(g,P(length*.5f+px*2,h-3.75f,.21f),dir,outward,"MACY'S",px);
                                // Five-point red star on the store's sign.
                                var star=P(length*.5f-px*12,h-3.75f,.22f);
                                float radius=px*2.4f;
                                Vector3 previous=star+Vector3.up*radius;
                                for(int point=1;point<=10;point++)
                                {
                                    float angle=point*PI/5;
                                    float r=(point&1)==0?radius:radius*.43f;
                                    var vertex=star+dir*(Sin(angle)*r)+Vector3.up*(Cos(angle)*r);
                                    g.Tri(star,previous,vertex,red);
                                    previous=vertex;
                                }
                                if(lod!=Far && length>48)
                                {
                                    // A projecting red entrance canopy.
                                    Block(u,4.45f,width,.24f,1.55f,1.55f,red);
                                    Face(u,4.26f,width,.48f,1.57f,red);
                                }
                            }
                        }
                    }
                }
            }
            g.SurveyCap(f,h,roof,false);
            UnionServices(g,f,lod);
            return true;
        }

        static void SquareLetters(Geo g,Vector3 center,Vector3 dir,Vector3 normal,string word,float pixel)
        {
            // Flat enamel letters, merged into horizontal strokes.
            for(int i=0;i<word.Length;i++)
            {
                int glyph=word[i]=='\'' ? 0b010_010_000_000_000 : Lot.SignGlyph(word[i]);
                for(int row=0;row<5;row++)
                {
                    int bits=(glyph>>(row*3))&7;
                    for(int j=0;j<3;j++)
                    {
                        if((bits&(4>>j))==0)continue;
                        int left=j;
                        while(j<2 && (bits&(2>>j))!=0)j++;
                        float x=(4*(i-(word.Length-1)*.5f)+left-1.5f)*pixel;
                        var a=center+dir*x+Vector3.up*((row-2.5f)*pixel)+normal*.012f;
                        var u=Vector3.up*pixel;
                        var r=dir*((j-left+1)*pixel);
                        g.Quad(a,a+u,a+u+r,a+r,Trim);
                    }
                }
            }
        }
    }
}
