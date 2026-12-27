using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    /// <summary>
    /// Procedural building kit. The street is at -Z in lot space. Both detail
    /// levels use the same stateless seed so district silhouettes stay put.
    /// </summary>
    public static partial class Architecture
    {
        static int ModelLevel(Tile tile)
        {
            int level = Mathf.Clamp(tile.level, 1, 5);
            if(tile.design>0){
                if(tile.kind==Kind.Homes&&!Catalog.Mixed(tile))level=tile.design==1?(tile.income==3||level>=3?2:1):tile.design==2?(level>=4?4:3):(level>=4?5:4);
                if(tile.kind==Kind.Shops)level=tile.design==1?(level>=3?2:1):tile.design==2?(level>=4?5:4):3;
                if(tile.kind==Kind.Industry)level=tile.design==1?1:tile.design==2?2:Mathf.Max(level,3);
            }
            return level;
        }

        public static bool HasDrivewayCar(Tile tile,int seed)
        {
            return !CustomModel(tile) && tile.kind==Kind.Homes && tile.build==0 && tile.level>0 && !Catalog.Mixed(tile)
                && Lot.HasDrivewayCar(ModelLevel(tile),seed);
        }

        internal static void DrawModel(Geo g, Tile tile, int seed)
        {
            int level=ModelLevel(tile);
            var lot = new Lot(g, seed, level, tile.design, tile.income);
            if(tile.build>0){lot.Site(tile);return;}
            if(Catalog.Mixed(tile)){lot.MixedUse();return;}
            if(tile.design==1||tile.design==3){
                bool large=tile.design==3;
                switch(tile.kind){
                    case Kind.Park:
                        if(!large&&!CustomModel(tile))lot.PocketGarden();
                        else lot.Leisure(large);
                        return;
                    case Kind.Power: lot.NewPower(large);return;
                    case Kind.Water: lot.Waterworks(large);return;
                    case Kind.School: lot.Campus(large,false);return;
                    case Kind.Clinic: lot.Campus(large,true);return;
                }
            }
            switch (tile.kind)
            {
                case Kind.Homes:    lot.Housing(); break;
                case Kind.Shops:    lot.Commerce(); break;
                case Kind.Industry: lot.Works(); break;
                case Kind.Park:     lot.Garden(); break;
                case Kind.Power:    lot.Energy(); break;
                case Kind.Water:    lot.Reservoir(); break;
                case Kind.School:   lot.Academy(); break;
                case Kind.Clinic:   lot.Hospital(); break;
            }
        }
    }

    internal readonly partial struct Lot
    {
        static readonly Color32
            White = C(0xfff8e7), Ivory = C(0xf8eddb), Stone = C(0xd4c9b2),
            Stucco = C(0xefe2c8), Concrete = C(0xb2b2a7), Deck = C(0xb18155),
            Pine = C(0x365956), Ink = C(0x344655), Dark = C(0x2e3a42),
            Lead = C(0x6c7a82), Steel = C(0x99acb2), Glass = C(0x44778c),
            Paving = C(0xd9ceba), Lawn = C(0x91b95e), Hedge = C(0x51924b),
            Pool = C(0x41c9d1), Red = C(0xe35236), Gold = C(0xf5ad40),
            Teal = C(0x188f8b), Blue = C(0x277296), Coral = C(0xf57755),
            Light = C(0xffe8ac, 215);

        static readonly Color32[] Plasters =
        {
            C(0xffedcf), C(0xf4e8d2), C(0xf0b48a), C(0xafd7cf), C(0xf3d293),
            C(0xf4eee3), C(0xe89b7d), C(0xe2c9ae), C(0xfaf3dc), C(0xb0cdde)
        };
        static readonly Color32[] Roofs =
        {
            C(0xcc5936), C(0xbd4934), C(0xe57a47), C(0xab5233),
            C(0x44627a), C(0x458285), C(0xd4633d), C(0xd5744b)
        };
        static readonly Color32[] Accents =
        {
            Red, Blue, Teal, Gold, Coral, C(0x4b8c6a), C(0x3c5374), C(0xee8d43)
        };
        static readonly Color32[] Windows =
        {
            C(0x345569, 230), C(0x4a7082), C(0x395d71, 152),
            C(0x315268), C(0x447486, 205), C(0x375568), C(0x6995a0)
        };

        readonly Geo g;
        readonly int seed, level, design, income;
        readonly Color32 plaster, roof, accent;
        bool Fine => !g.low;

        public Lot(Geo geo, int seed, int level,int design=0,int income=0)
        {
            this.g = geo;
            this.seed = seed;
            this.level = level;this.design=design;this.income=income;
            plaster = Plasters[Hash(seed, 2) % Plasters.Length];
            roof = Roofs[Hash(seed, 5) % Roofs.Length];
            accent = Accents[Hash(seed, 9) % Accents.Length];
            if(income==3){plaster=Hash(seed, 8)%2==0?Ivory:White;roof=Steel;accent=Teal;}
            if(income==1){plaster=Color32.Lerp(plaster,Stone,.39f);roof=Roofs[Hash(seed,5)%3];}
        }

        // Salt identifies a design choice, never the order a feature is drawn.
        static int Hash(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed + (uint)salt * 0x9e3779b9u;
                h = (h ^ (h >> 16)) * 0x7feb352du;
                h = (h ^ (h >> 15)) * 0x846ca68bu;
                return (int)((h ^ (h >> 16)) & 0x7fffffffu);
            }
        }

        int Pick(int salt, int count) => Hash(seed, salt) % count;
        Color32 Pane(int tag) => Windows[Pick(127 + tag, Windows.Length)];
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Color32 Shade(Color32 c, float factor)
        {
            return new Color32((byte)(c.r * factor), (byte)(c.g * factor), (byte)(c.b * factor), c.a);
        }

        void B(float x, float y, float z, float w, float h, float d, Color32 color)
            => g.Box(x, y, z, w, h, d, color);

        // A single upward facing quad for paving and painted details.
        void Top(float x, float y, float z, float w, float d, Color32 c)
        {
            if(g.plants!=null && (c.Equals(Lawn)||c.Equals(C(0xa0bd68))||c.Equals(C(0x99bf66)))){
                g.plants.Lawn(g,V(x,y,z),w,d,c);
                return;
            }
            w *= 0.5f;
            d *= 0.5f;
            g.Quad(V(x-w,y,z-d), V(x-w,y,z+d), V(x+w,y,z+d), V(x+w,y,z-d), c);
        }

        void Yard(Color32 c)
        {
            Top(0,.028f,0,16,16,c);
            // Close the lot edge against sloping banks and lowered sidewalks.
            if(Fine)
                for(int face=0;face<4;face++)
                    Panel(Vector3.zero,face,0,-.482f,7.996f,16,1.02f,Concrete);
        }
        void Path(float x, float z, float w, float d) => Top(x, .062f, z, w, d, Paving);
        void Tree(float x, float z, float h, int salt, float y = .05f)
            => g.Tree(V(x,y,z), h, Hash(seed, salt));

        // Coordinates along each facade run left to right when viewed from
        // outside. This keeps doors, balconies and shading aligned on a corner.
        static Vector3 Local(int face, float u, float y, float r)
        {
            switch (face & 3)
            {
                case 0: return V(u, y, -r);
                case 1: return V(r, y, u);
                case 2: return V(-u, y, r);
                default: return V(-r, y, -u);
            }
        }

        void Trim(Vector3 o, int face, float u, float y, float r, float w, float h, float d, Color32 c)
        {
            g.Box(o + Local(face,u,y,r), (face & 1) == 0 ? V(w,h,d) : V(d,h,w), c);
        }

        void Panel(Vector3 o, int face, float u, float y, float r, float w, float h, Color32 c)
        {
            var p = o + Local(face, u - w * .5f, y - h * .5f, r);
            var x = Local(face,w,0,0);
            var up = V(0,h,0);
            g.Quad(p, p+up, p+up+x, p+x, c);
        }

        // Vertex colour keeps the lower reflection in shade without adding
        // geometry or changing the independent night illumination of each pane.
        void Window(Vector3 o,int face,float u,float y,float r,float w,float h,Color32 tint)
        {
            var p=o+Local(face,u-w*.5f,y-h*.5f,r);
            var x=Local(face,w,0,0);
            var up=Vector3.up*h;
            var sky=Color32.Lerp(tint,new Color32(167,205,218,tint.a),.37f);
            var low=Shade(tint,.66f);
            g.Quad(p,p+up,p+up+x,p+x,low,sky,sky,low);
            // Skip full tower curtain walls. Their bays have their own mullions.
            if(g.urbanSurfaces && h<3.5f && w<5){
                int bay=face*913+Mathf.RoundToInt(u*17)+Mathf.RoundToInt(y*73);
                g.Glazing(7+Pick(bay,16)/32f);
            }
        }

        // Thin window bands are retained on distant buildings to keep the
        // color balance of the skyline when individual lights disappear.
        void Glaze(Vector3 o, int face, float r, float span, float sill, float height,
                   int count, float portion, int tag, bool shutters = false)
        {
            float pitch = span / count;
            if (!Fine)
            {
                Panel(o,face,0,sill+height*.5f,r+.05f,span*.85f,height*.78f,Glass);
                return;
            }
            for (int j = 0; j < count; j++)
            {
                float u = (j - (count - 1) * .5f) * pitch;
                float w = pitch * portion;
                int id=tag+face*100+j;
                float mid=sill+height*.5f;
                Window(o,face,u,mid,r+.028f,w,height,Pane(id));
                // Restrict deep reveals to the lower two floors. Tall facades
                // keep single panes for the upper and rear elevations.
                if(shutters || (sill+o.y<6 && face==0))
                {
                    WindowReveal(o,face,u,sill,r,w,height,id);
                }
                else if(face!=2 && (sill+o.y<6 || face==0))
                {
                    Panel(o,face,u,mid,r+.056f,.068f,height,Ivory);
                    Panel(o,face,u,sill-.025f,r+.068f,w+.09f,.1f,White);
                }
                if (shutters)
                {
                    Panel(o,face,u-w*.5f-.18f,sill+height*.5f,r+.04f,.33f,height+.07f,accent);
                    Panel(o,face,u+w*.5f+.18f,sill+height*.5f,r+.04f,.33f,height+.07f,accent);
                    Trim(o,face,u,sill-.04f,r+.08f,w+.14f,.11f,.23f,White);
                }
            }
        }

        // A boxed pitched roof, with separate painted end walls and ridge cap.
        void Gable(float x, float y, float z, float w, float d, float rise, Color32 tile,
                   Color32 wall, bool ridgeAlongX = false)
        {
            int face = ridgeAlongX ? 1 : 0;
            var o = V(x,y,z);
            float half = (ridgeAlongX ? d : w) * .5f;
            float run = (ridgeAlongX ? w : d) * .5f;
            for (int end=0; end<2; end++)
            {
                int f = face + 2*end;
                g.Tri(o+Local(f,-half,0,run),o+Local(f,0,rise,run),o+Local(f,half,0,run),wall);
                var a = o + Local(f,-half-.32f,-.04f,run+.32f);
                var b = o + Local(f,-half-.32f,-.04f,-run-.32f);
                var c = o + Local(f,0,rise+.12f,-run-.32f);
                var e = o + Local(f,0,rise+.12f,run+.32f);
                var surface=tile;
                if(g.urbanSurfaces)surface.a=12;
                var eave=Shade(surface,.79f);
                g.Quad(a,b,c,e,eave,eave,surface,surface);
                if (Fine)
                {
                    g.Beam(a,e,.15f,tile);
                    g.Beam(a,b,.17f,Lead);
                    g.Beam(a-Vector3.up*.14f,b-Vector3.up*.14f,.13f,Ivory);
                    // Close the verge between the overhang and the gable.
                    var drop=Vector3.down*.18f;
                    g.Quad(a,e,e+drop,a+drop,Ivory);
                    g.Quad(c,b,b+drop,c+drop,Ivory);
                    g.Beam(c,b,.15f,tile);
                    if(g.urbanSurfaces)continue;
                    // Thin overlapping courses follow the exact pitch. Their
                    // lower lips catch the light without modelling each tile.
                    var seam=Shade(tile,.83f);
                    var lift=Vector3.up*.016f;
                    for(int k=1;k<10;k++)
                    {
                        float t=k*.1f;
                        g.Quad(Vector3.Lerp(a,e,t)+lift,Vector3.Lerp(b,c,t)+lift,
                            Vector3.Lerp(b,c,t+.011f)+lift,Vector3.Lerp(a,e,t+.011f)+lift,seam);
                    }
                }
            }
            if (Fine) Trim(o,face,0,rise+.13f,0,.2f,.18f,run*2+.78f,tile);
        }

        void Parapet(float x,float y,float z,float w,float d,Color32 edge)
        {
            B(x,y,z,w+.28f,.32f,d+.28f,edge);
            Top(x,y+.17f,z,w-.4f,d-.4f,Concrete);
            if (!Fine) return;
            for (int i=0; i<4; i++)
            {
                float span = i%2 == 0 ? w : d;
                float run = i%2 == 0 ? d : w;
                var o=V(x,y,z);
                Trim(o,i,0,.31f,run*.5f,span+.14f,.3f,.23f,edge);
                Panel(o,i,0,.204f,run*.5f+.118f,span+.14f,.078f,Shade(edge,.63f));
                Panel(o,i,0,.407f,run*.5f+.119f,span+.14f,.081f,Ivory);
            }
        }

        void Plant(float x, float y, float z)
        {
            B(x,y+.44f,z,1.75f,.88f,1.26f,Steel);
            if (!Fine) return;
            Top(x,y+.9f,z,1.28f,.89f,Lead);
            for (int i=-2;i<=2;i++) Top(x+i*.25f,y+.925f,z,.075f,.87f,Steel);
        }

        void Solar(float x, float y, float z, int count)
        {
            var c = C(0x335676);
            for (int j=0;j<count;j++)
            {
                var a = V(x-1.75f,y+.09f,z+j*1.86f-.75f);
                var b = a+V(0,.38f,1.46f);
                var w = V(3.5f,0,0);
                g.Quad(a,b,b+w,a+w,c);
                if (!Fine) continue;
                g.Beam(b,b+w,.09f,Steel);
                for(int i=0;i<=3;i++)
                {
                    var offset = w*(i/3f);
                    g.Beam(a+offset,b+offset,.04f,Steel);
                }
            }
        }

        void Planter(float x,float y,float z,float w,float d)
        {
            if(!Fine){
                B(x,y+.46f,z,w-.12f,.57f,d-.1f,Hedge);
                return;
            }
            B(x,y+.18f,z,w,.36f,d,Stone);
            B(x,y+.365f,z,w+.048f,.075f,d+.048f,Ivory);
            Top(x,y+.408f,z,w-.12f,d-.12f,Shade(Hedge,.51f));
            bool across=w>d;
            float length=Mathf.Max(w,d)-.21f;
            int n=Mathf.Clamp(Mathf.RoundToInt(length/1.04f),1,6);
            float step=length/n, radius=(Mathf.Min(w,d)-.15f)*.5f;
            for(int i=0;i<n;i++){
                float u=(i-(n-1)*.5f)*step;
                float h=.32f+.039f*Pick(722+i,5);
                var pos=V(x+(across?u:0),y+.48f,z+(across?0:u));
                var size=across?V(step*.58f,h,radius):V(radius,h,step*.58f);
                uint key=(uint)Hash(seed,117+i);
                if(i%3==1 && radius>.34f)
                    MappedArt.Tuft(g,pos-Vector3.up*.075f,.504f,key,true);
                else
                    g.Blob(pos,size,Color32.Lerp(Hedge,Pine,.13f*Pick(516+i,5)),key);
            }
        }

        void Flag(float x, float y, float z, Color32 c)
        {
            B(x,y+1.9f,z,.09f,3.8f,.09f,White);
            B(x+.68f,y+3.22f,z,1.36f,.88f,.045f,c);
            if (Fine) B(x+.48f,y+3.22f,z,.2f,.87f,.064f,White);
        }
    }
}
