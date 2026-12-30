using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // A continuous street wall of small shops. Only the upper apartments
        // retreat from the property line as a parcel gains extra floors.
        int ApartmentFloors => level * 2 + Pick(462, 2);

        public void MixedUse(Tile t)
        {
            int style=income==0?1+Pick(688,3):income;
            Color32 wall=style==1 ? Pick(411,2)==0?C(0xb8664f):C(0xde976c) : style==2 ? plaster : White;
            Color32 trim=style==1?Ivory:style==2?C(0x30706c):C(0x31495a);
            Color32 shop=style==1?C(0x305f70):style==2?C(0xbf5546):C(0x167872);
            int direction=Pick(415,2)==1?1:-1;
            const float baseHeight=4.45f, pitch=3.03f;
            int floors=ApartmentFloors;
            int streetFloors=Min(floors,4+Pick(184,2));
            float setback=baseHeight+streetFloors*pitch;
            float top=baseHeight+floors*pitch;

            Yard(Paving);
            Top(0,.05f,-6.92f,15.94f,1.92f,Stone);
            B(0,baseHeight*.5f,.56f,14.36f,baseHeight,10.8f,trim);
            B(0,baseHeight-.14f,.56f,14.76f,.31f,11.28f,Ivory);
            const float front=-4.84f;
            if(Fine)
            {
                var o=V(0,0,front);
                // The apartment door is separate from the two shop entrances.
                Panel(o,0,0,1.57f,.04f,2.24f,3.09f,Ink);
                Panel(o,0,0,1.48f,.065f,1.67f,2.76f,Glass);
                Panel(o,0,0,1.48f,.083f,.1f,2.76f,Stone);
                B(0,3.17f,front-.53f,2.38f,.18f,1.26f,Deck);
                B(0,3.05f,front-.99f,2.03f,.064f,.058f,Light);
                B(0,.105f,front-.48f,2.14f,.17f,1.11f,Concrete);
                for(int side=-1;side<=1;side+=2)
                {
                    Color32 canvas=side==-1?shop:style==3?Deck:accent;
                    float x=side*4.06f;
                    B(side*1.25f,2.1f,front-.09f,.23f,4.2f,.34f,White);
                    B(side*6.94f,2.1f,front-.09f,.4f,4.2f,.34f,White);
                    ShopWindows(x,front,5.44f,3,canvas);
                    // A lit display window, a recessed door and a blade of warm light.
                    Panel(o,0,x-side*1.8f,1.45f,.105f,1.47f,2.72f,C(0x283e4b));
                    Panel(o,0,x-side*1.8f,1.75f,.12f,1.24f,1.72f,C(0x4f7e87,134));
                    Panel(o,0,x+side*.9f,.98f,.11f,3.3f,.13f,Light);
                    for(int j=0;j<4;j++)
                    {
                        float height=.29f+.11f*Pick(j+side*10,4);
                        Panel(o,0,x+side*(j*.79f-.26f),1.05f+height*.5f,.12f,.56f,height,Accents[Pick(158+j+side*4,8)]);
                    }
                    B(x,3.69f,front-.11f,5.63f,.99f,.27f,canvas);
                    StoreSign(x,3.71f,front-.27f,side==-1?(Pick(427,2)==0?"CAFE":"DELI"):(Pick(436,2)==0?"BOOKS":"BREAD"));
                    if(side==-1 || style==1)Awning(x,3.19f,front,5.42f,canvas);
                    else
                    {
                        B(x,3.08f,front-.54f,5.5f,.15f,1.28f,Ink);
                        B(x,3f,front-1.15f,5.35f,.09f,.16f,Light);
                    }
                    int face=side<0?3:1;
                    Glaze(V(0,0,.56f),face,7.18f,10.35f,.32f,2.65f,5,.86f,331);
                    Trim(V(0,0,.56f),face,0,3.3f,7.35f,10.55f,.18f,.52f,canvas);
                }
                Glaze(V(0,0,.56f),2,5.4f,13.24f,1.27f,1.46f,5,.66f,453);
                // Cafe seating and the grocer's pavement display.
                for(int k=0;k<2;k++)
                {
                    float x=-5.12f+k*1.95f;
                    B(x,.43f,-6.75f,.14f,.8f,.14f,Ink);
                    g.Cylinder(V(x,.79f,-6.75f),.46f,.08f,White,7);
                    for(int j=-1;j<=1;j+=2)
                    {
                        B(x+.67f*j,.27f,-6.75f,.35f,.47f,.42f,Deck);
                        B(x+.84f*j,.64f,-6.75f,.08f,.59f,.42f,shop);
                    }
                }
                B(3.94f,.48f,-5.37f,2.71f,.92f,.87f,Deck);
                for(int i=0;i<3;i++)B(3.1f+i*.85f,1.05f,-5.37f,.68f,.26f,.77f,i==0?Gold:i==1?Red:Hedge);
                Planter(6.43f,.06f,-6.7f,1.82f,1.74f);
                Tree(6.43f,-6.7f,4.15f,156);
            }
            else
            {
                Panel(V(0,0,0),0,0,1.68f,4.9f,13.55f,2.81f,Glass);
                Awning(-4,3.21f,front,5.5f,shop);
                Awning(4,3.21f,front,5.5f,accent);
            }

            // Deep bays and projecting balconies wrap the residential floors.
            ApartmentsAbove(0,.5f,13.32f,10.56f,baseHeight,pitch,streetFloors,style,direction,wall,trim,t);
            bool step=floors>streetFloors;
            float rx=0, rz=.5f, width=13.32f, depth=10.56f;
            if(step)
            {
                rx=direction*.98f;rz=1.03f;width=10.32f;depth=8.61f;
                B(0,setback,.5f,13.6f,.29f,10.92f,Ivory);
                ApartmentsAbove(rx,rz,width,depth,setback+.12f,pitch,floors-streetFloors,style,-direction,
                    style==3?C(0x77a7ae):Ivory,trim);
                if(Fine)
                {
                    Planter(-direction*5.91f,setback+.16f,.54f,1.13f,8.7f);
                    for(int i=-1;i<=1;i++)
                        Tree(-direction*5.3f,2.94f*i+.51f,2.1f,427+i,setback+.26f);
                }
                top+=.12f;
            }
            // Preserve the recessed upper plate and two independent shop fronts.
            if(Architecture.StreetKit&&!t.mapped&&floors>=7)
                SkyTerrace(rx,rz,top,width,depth,wall,trim);
            else RoofGarden(rx,top,rz,width,depth,style,shop);
        }

        void ApartmentsAbove(float x,float z,float width,float depth,float start,float pitch,int floors,
            int style,int direction,Color32 wall,Color32 trim,Tile home=default)
        {
            float height=pitch*floors;
            var o=V(x,start,z);
            B(x,start+height*.5f,z,width,height,depth,wall);
            for(int face=0;face<4;face++)
            {
                bool front=(face&1)==0;
                float span=front?width:depth;
                float r=(front?depth:width)*.5f;
                float band=span*.43f;
                float offset=span*.235f*direction*(face==0?1:-1);
                if(!front)
                {
                    float u=direction*span*.21f;
                    if(Fine)Trim(o,face,u,height*.5f,r+.08f,.71f,height,.24f,trim);
                    else Panel(o,face,u,height*.5f,r+.11f,.71f,height,trim);
                }
                int fitted=face==0?AzureFront(home,new Vector2(x-width*.5f,z-r),Vector2.right,width,start,pitch,floors,wall,trim):0;
                for(int floor=fitted;floor<floors;floor++)
                {
                    float h=floor*pitch;
                    int tag=220+floor*7;
                    float u=style==3&&floor%2==1?-offset:offset;
                    if(!Fine)
                    {
                        Panel(o,face,0,h+1.61f,r+.054f,span*.83f,1.84f,Glass);
                        if(front)Panel(o,face,u,h+.61f,r+.63f,band,.73f,style==3?White:trim);
                        continue;
                    }
                    Glaze(o,face,r,span-.74f,h+.54f,2.13f,front?4:3,style==3?.91f:.69f,tag);
                    if(!front)continue;
                    // A solid, shaded floor with glass returns, a slim cap and planter boxes.
                    Trim(o,face,u,h+.07f,r+.47f,band,.2f,1.08f,White);
                    Color32 rail=style==1?trim:style==2?C(0x73959c):C(0x77bcc0);
                    Panel(o,face,u,h+.6f,r+1.01f,band,.82f,rail);
                    for(int s=-1;s<=1;s+=2)
                        Panel(o,face+s,-s*(r+.51f),h+.6f,s*u+band*.5f,.98f,.82f,rail);
                    Trim(o,face,u,h+1.04f,r+1,band,.085f,.11f,style==3?White:Ink);
                    if(Pick(865+floor*4+face,4)==0)
                        Trim(o,face,u-1,h+1.02f,r+.78f,1.64f,.54f,.4f,Hedge);
                    if(style==1)
                        Panel(o,face,-u,h+.37f,r+.035f,band,.14f,White);
                }
            }
        }

        void RoofGarden(float x,float y,float z,float w,float d,int style,Color32 color)
        {
            Parapet(x,y,z,w,d,Ivory);
            Top(x,y+.18f,z,w-1.14f,d-.72f,Deck);
            B(x-1.86f,y+1.51f,z+1.88f,4.16f,2.68f,3.81f,plaster);
            B(x-1.86f,y+2.87f,z+1.88f,4.54f,.26f,4.12f,White);
            Top(x+2.51f,y+.22f,z+1.86f,3.87f,3.91f,style==3?Pool:Lawn);
            if(!Fine)return;
            Panel(V(x-1.86f,y,z+1.88f),0,0,1.46f,1.94f,3.57f,2.19f,Glass);
            Planter(x-2.72f,y+.2f,z-d*.5f+1.06f,3.76f,.94f);
            Planter(x+3.56f,y+.2f,z-1.5f,1.03f,3.76f);
            Tree(x+3.54f,z-1.81f,2.69f,778,y+.27f);
            if(style==3)
            {
                B(x+2.49f,y+.34f,z+1.92f,4.14f,.36f,3.68f,White);
                Top(x+2.49f,y+.53f,z+1.92f,3.81f,3.33f,Pool);
            }
            else
            {
                Planter(x+2.52f,y+.22f,z+1.76f,3.51f,.94f);
                Tree(x+2.5f,z+1.75f,2.53f,819,y+.37f);
            }
            Solar(x-1.86f,y+3,z+1.79f,1);
            Parasol(x+.65f,y+.22f,z-2.41f,color);
        }

        // Original voxel lettering. Merge horizontal strokes into single quads.
        internal static int SignGlyph(char letter) => letter switch{
                'A'=>0b010_101_111_101_101, 'B'=>0b110_101_110_101_110,
                'C'=>0b111_100_100_100_111, 'D'=>0b110_101_101_101_110,
                'E'=>0b111_100_110_100_111, 'F'=>0b111_100_110_100_100,
                'I'=>0b111_010_010_010_111, 'K'=>0b101_101_110_101_101,
                'L'=>0b100_100_100_100_111, 'O'=>0b111_101_101_101_111,
                'R'=>0b110_101_110_101_101, 'S'=>0b111_100_111_001_111,
                'H'=>0b101_101_111_101_101, 'T'=>0b111_010_010_010_010,
                'P'=>0b110_101_110_100_100, 'U'=>0b101_101_101_101_111,
                'Y'=>0b101_101_010_010_010, 'N'=>0b101_111_111_111_101,
                'M'=>0b101_111_111_101_101, 'Z'=>0b111_001_010_100_111,
                'W'=>0b101_101_111_111_101,
                '0'=>0b111_101_101_101_111, '1'=>0b010_110_010_010_111,
                '2'=>0b111_001_111_100_111, '3'=>0b111_001_111_001_111,
                '4'=>0b101_101_111_001_001, '5'=>0b111_100_111_001_111,
                '6'=>0b111_100_111_101_111, '7'=>0b111_001_010_010_010,
                '8'=>0b111_101_111_101_111, '9'=>0b111_101_111_001_111,
                '·'=>0b000_000_010_000_000,
                'V'=>0b101_101_101_101_010, 'G'=>0b111_100_101_101_111,
                _=>0
            };

        // Match CityMarket.AddressLabel, including the one-based row and
        // column. The style seed is the reversible grid address on ordinary lots.
        static readonly string[] BlockNumbers=System.Array.ConvertAll(
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(1,Grid.N)),n=>n.ToString());
        void AddressPlate(Vector3 at,Vector3 tangent,Vector3 outward,float bearing){
            if(Bay.World==1||seed<0||seed>=81920+Grid.Count)return;
            int pitch=seed<16384?128:seed<81920?256:Grid.N;
            int id=seed-(pitch==128?0:pitch==256?16384:81920);
            int x=id%pitch,z=id/pitch;
            if(Grid.StyleSeed(x,z)!=seed)return;
            var a=BlockNumbers[x];var b=BlockNumbers[z];
            const float size=.021f;
            g.Box(at,V(.74f,.209f,.033f),C(0x193d51),bearing);
            var front=at+outward*.018f;
            Lettering(front-tangent*((b.Length+1)*2*size),tangent,outward,a,size);
            Lettering(front+tangent*((a.Length+1)*2*size),tangent,outward,b,size);
            Lettering(front+tangent*((a.Length-b.Length)*2*size),tangent,outward,"·",size);
        }

        void StoreSign(float x,float y,float z,string word,float pixel=.13f,int face=0)
        {
            Lettering(V(x,y,z),Local(face,1,0,0),Local(face,0,0,1),word,pixel);
        }
        void Lettering(Vector3 origin,Vector3 along,Vector3 normal,string word,float pixel){
            var up=Vector3.up*pixel;
            for(int i=0;i<word.Length;i++)
            {
                int glyph=SignGlyph(word[i]);
                for(int row=0;row<5;row++)
                {
                    int bits=(glyph>>(3*row))&7;
                    for(int j=0;j<3;j++)
                    {
                        if((bits&(4>>j))==0)continue;
                        int left=j;
                        while(j<2&&(bits&(2>>j))!=0)j++;
                        float u=4*(i-(word.Length-1)*.5f)+(left+j)*.5f-1;
                        var advance=along*((j-left+1)*pixel);
                        var p=origin+normal*.01f+along*(u*pixel)+up*(row-2.5f)-advance*.5f;
                        g.Quad(p,p+up,p+up+advance,p+advance,Light);
                    }
                }
            }
        }
    }
}
