using System.Collections.Generic;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    /// <summary>
    /// Compact playable interpretations of four cities. Distances and blocks are
    /// deliberately compressed around the historic centers. Positive Z is north.
    /// </summary>
    public static class WorldCities
    {
        public static int Landmark(int city) => city == 2 ? Index(112,139) :
            city == 3 ? Index(111,91) : Index(115,123);

        public static int Center(int city) => city == 2 ? Index(114,137) :
            city == 3 ? Index(114,96) : city == 4 ? Index(116,124) : Index(115,124);

        static float Length(float x, float z) => Sqrt(x*x + z*z);

        // Pure signed fields keep the three terrain samples per lot continuous and
        // can be evaluated from terrain worker threads without shared mutable state.
        public static float Shore(int city, float x, float z)
        {
            switch (city)
            {
                case 1: return Seine(x,z);
                case 2: return GoldenGate(x,z);
                case 3: return Harbor(x,z);
                default: return Thames(x,z);
            }
        }

        static float Seine(float x, float z)
        {
            float center = 129 + 3.5f * Sin((x-111)*.125f) - .14f*(x-113);
            if (x < 98) center += 15 * Sin((98-x)*.083f) * Clamp01((98-x)*.05f);
            if (x > 159) center += 13 * Sin((x-159)*.066f) * Clamp01((x-159)*.055f);
            float dy = z-center, dx = x-132;
            float banks = Abs(dy)-2.35f-.2f*Cos(.23f*x)-3.6f*Clamp01(1-Abs(dx)*.092f);
            // The river splits around the Île de la Cité.
            banks = Max(banks,2.75f-Length(.41f*dx,dy));
            float marne = 116 + 9*Sin((x-164)*.076f) + 8*Clamp01((184-x)*.05f);
            return Min(banks,Max(Abs(z-marne)-1.45f,163-x));
        }

        static float GoldenGate(float x, float z)
        {
            float pacific = x-90-5*Sin(.064f*z);
            float north = 127.5f+2.25f*Cos((x-112)*.21f)+1.7f*Sin((x-112)*.093f);
            float bay = 136+4*Sin((z-109)*.127f)+18*Clamp01((95-z)*.015f);
            float city = Min(Min(pacific,bay-x),north-z);
            float marin = Min(z-149+1.2f*Cos((x-111)*.18f),128+5*Cos(.1f*z)-x);
            marin = Min(marin,x-80+8*Sin(.09f*z));
            float east = x - 173 - 8*Sin(z*.071f) - 3*Cos(z*.14f);
            float land = Max(Max(city,marin),east);
            land = Max(land,3.35f-Length((x-136)*.87f,(z-137)*1.34f));
            land = Max(land,5.3f-Length((x-151)*1.45f,(z-121)*.73f));
            return land;
        }

        static float Harbor(float x,float z)
        {
            float axis = 122+.08f*(z-120);
            float radius = 10.6f-.28f*Max(0,110-z)-.65f*Max(0,102-z)-.11f*Max(0,z-146);
            float island = Min(Min(z-96,184-z),radius-Abs(x-axis)+.64f*Sin(z*.35f));
            // Central Park reservoir and the elongated strip of Roosevelt Island.
            island=Min(island,Length((x-124)*1.5f,z-134)-1.03f);
            float jersey = 102+.09f*(z-116)+2.6f*Sin(z*.097f)-x;
            float queens = x-140-2.6f*Sin(.13f*z)-.1f*(z-117)+Max(0,109-z)*.5f;
            queens = Min(queens, z-63+8*Sin(x*.084f));
            float bronx = Min(z-168-6*Sin(x*.098f),x-112+7*Cos(z*.056f));
            float staten = 29-Length((x-87)*.82f,(z-49)*.98f);
            float land = Max(Max(island,jersey),Max(queens,Max(bronx,staten)));
            land = Max(land,4.35f-Length((x-111)*.84f,(z-91)*1.05f));
            land = Max(land,2.02f-Length(x-136-.12f*(z-138),(z-138)*.18f));
            return land;
        }

        static float Bend(float x,float z)
        {
            if(x>=0 && z>=0)return Abs(Length(x,z)-6);
            return x>z ? Length(x-6,z) : Length(x,z-6);
        }

        static float Thames(float x,float z)
        {
            // The Westminster reach runs north, turns east at the Embankment
            // and bends south below Tower Bridge.
            float run = Length(x-120,z-Clamp(z,115f,126f));
            float dist = Min(run,Min(Bend(126-x,z-126),Bend(x-114,115-z)));
            if(x<114)
            {
                float upstream = 109+5*(Cos((x-114)*.14f)-1)+5*Sin((x-114)*.047f);
                dist=Min(dist,Abs(z-upstream));
            }
            if(x>126)
            {
                float downstream = 132+4.8f*(Cos((x-126)*.145f)-1);
                if(x>149) downstream+=9*Sin((x-149)*.12f)*Clamp01((x-149)*.08f);
                dist=Min(dist,Abs(z-downstream));
            }
            return dist-2.55f;
        }

        static int[] Stops(params int[] xz)
        {
            int[] tiles = new int[xz.Length/2];
            for (int k=0;k<tiles.Length;k++) tiles[k] = Index(xz[2*k],xz[2*k+1]);
            return tiles;
        }

        public static int[][] Routes(int city)
        {
            switch(city)
            {
                case 1: return new[] {
                    Stops(105,120, 110,120, 113,120, 117,120, 122,120, 127,120, 132,120, 132,115, 122,115, 113,115, 105,115),
                    Stops(110,120, 110,138, 115,138, 120,138, 126,138, 132,138, 137,138, 137,115, 127,120, 117,120)
                };
                case 2: return new[] {
                    Stops(112,152, 112,124, 116,124, 121,124, 126,124, 131,124, 131,119, 126,119, 116,119, 112,119),
                    Stops(116,119, 121,119, 126,119, 131,119, 131,114, 131,109, 131,104, 126,104, 121,104, 116,104, 116,114)
                };
                case 3: return new[] {
                    Stops(119,101, 119,106, 119,111, 119,116, 119,121, 119,126, 119,131, 119,136, 119,141, 128,141, 128,131, 128,121, 128,111, 128,106),
                    Stops(119,106, 124,106, 128,106, 143,106, 148,106, 148,111, 148,116, 143,116, 128,116, 124,116, 119,116)
                };
                default: return new[] {
                    Stops(104,115, 109,115, 113,115, 113,120, 113,125, 113,130, 113,135, 108,135, 104,135, 104,125),
                    Stops(113,125, 126,125, 131,125, 131,136, 136,136, 141,136, 146,136, 146,116, 136,116, 126,116, 113,115)
                };
            }
        }

        public static void Populate(Tile[] map,int city)
        {
            var district = new Layout(map,city);
            switch(city)
            {
                case 1: district.Paris(); break;
                case 2: district.SanFrancisco(); break;
                case 3: district.NewYork(); break;
                default: district.London(); break;
            }
            district.Build();
        }

        sealed class Layout
        {
            readonly Tile[] map;
            readonly int city, anchor, ax, az;
            readonly List<int> curve = new List<int>();
            readonly List<int> campuses = new List<int>();
            readonly List<int> works = new List<int>();

            public Layout(Tile[] map,int city)
            {
                this.map=map;
                this.city=city;
                anchor=Landmark(city); ax=anchor%N; az=anchor/N;
            }

            void Street(int x0,int z0,int x1,int z1,bool bridge=false)
            {
                int dx=x0<x1?1:x0>x1?-1:0, dz=z0<z1?1:z0>z1?-1:0;
                for(int x=x0,z=z0;;x+=dx,z+=dz)
                {
                    int i=Index(x,z);
                    if (map[i].land==Land.Plain || bridge && map[i].land==Land.Sea)
                    {
                        map[i].kind=Kind.Road;
                        map[i].level=1;
                    }
                    if(x==x1 && z==z1)break;
                }
            }

            void East(int z,int start,int end,bool bridge=false)=>Street(start,z,end,z,bridge);
            void North(int x,int start,int end,bool bridge=false)=>Street(x,start,x,end,bridge);

            void Arc(int x0,int z0,int cx,int cz,int x1,int z1)
            {
                int a=Index(x0,z0),c=Index(cx,cz),b=Index(x1,z1);
                if(Curves.Plan(map,a,c,b,curve,out _)) Curves.Apply(map,curve,a,c,b);
            }

            public void Paris()
            {
                // A green processional axis, diagonal boulevards and a star of
                // streets on the north bank, with four bridges over the Seine.
                foreach(int z in new[]{110,115,120}) East(z,105,142);
                foreach(int x in new[]{105,110,113,117,122,127,132,137,142}) North(x,110,120);
                North(113,120,125); North(117,120,125);
                East(125,113,117);
                foreach(int z in new[]{138,143,148}) East(z,102,142);
                foreach(int x in new[]{102,106,115,120,132,142}) North(x,138,148);
                foreach(int x in new[]{110,122,127,137}) North(x,120,148,true);
                Arc(105,120,107,124,113,125);
                Arc(117,125,125,121,137,120);
                Arc(106,138,111,141,115,143);
                Arc(115,143,120,144,127,148);
                Arc(102,143,98,151,110,148);
                Arc(132,138,140,132,142,143);
                campuses.AddRange(Stops(105,118, 115,139, 125,118, 134,141, 140,114));
                works.AddRange(Stops(142,109, 102,147, 141,148, 106,109));
            }

            public void SanFrancisco()
            {
                // Golden Gate promenade south to the Presidio and Marina. The
                // long green strip at the west end follows Golden Gate Park.
                North(112,114,157,true);
                North(108,152,157); North(117,152,157);
                East(152,108,117); East(157,108,117);
                foreach(int z in new[]{99,104,114,119,124}) East(z,101,134);
                East(109,116,134);
                foreach(int x in new[]{101,106,111})
                {
                    North(x,99,104);
                    if(x!=111) North(x,114,124);
                }
                foreach(int x in new[]{116,121,126,131}) North(x,99,124);
                North(135,109,119);
                Arc(101,104,95,108,101,114);
                Arc(121,104,126,110,135,119);
                Arc(106,124,108,128,112,126);
                Arc(117,157,128,159,117,152);
                campuses.AddRange(Stops(109,155, 104,117, 116,120, 127,120, 128,105, 112,101));
                works.AddRange(Stops(133,102, 105,99, 103,124, 117,157));
            }

            public void NewYork()
            {
                // A narrow Manhattan street grid framing Central Park, two East
                // River crossings and a tiny arrival quay on Liberty Island.
                East(93,109,113);
                foreach(int z in new[]{101,106,111,116,121,126,141,146}) East(z,114,131);
                foreach(int z in new[]{131,136}) { East(z,114,119); East(z,128,132); }
                North(115,106,146); North(119,100,146); North(124,100,126); North(128,104,146);
                North(131,119,146);
                East(106,128,149,true); East(116,128,149,true);
                East(111,143,149); East(101,143,149);
                North(143,101,116); North(148,101,116);
                Arc(119,101,121,111,128,121);
                Arc(119,126,116,134,119,141);
                Arc(148,101,155,107,148,116);
                campuses.AddRange(Stops(117,105, 126,113, 119,122, 128,132, 121,142, 145,110));
                works.AddRange(Stops(149,105, 146,117, 128,146, 115,140));
            }

            public void London()
            {
                // Westminster Bridge and Lambeth Bridge connect the two banks.
                // Four north-bank avenues descend toward the docks.
                foreach(int z in new[]{115,120,125,130,135}) East(z,104,113);
                foreach(int x in new[]{104,109,113}) North(x,115,135);
                East(115,113,126,true); East(125,113,131,true);
                East(120,126,147); East(116,126,147); East(111,126,147);
                North(126,111,125); North(131,111,141,true);
                North(136,111,120); North(141,111,120); North(146,111,141,true);
                North(136,136,141); North(141,136,141);
                East(136,126,150); East(141,126,150); North(150,136,141);
                North(126,136,141);
                Arc(113,135,123,143,131,141);
                Arc(113,130,122,134,126,136);
                Arc(104,135,96,128,104,120);
                Arc(126,125,134,122,141,120);
                Arc(146,111,153,115,146,120);
                campuses.AddRange(Stops(106,116, 112,131, 127,120, 132,138, 145,138, 145,113));
                works.AddRange(Stops(146,111, 105,135, 150,141, 127,110));
            }

            bool Protected(int x,int z) => city!=2 && Abs(x-ax)<=1 && Abs(z-az)<=1;

            bool Frontage(int x,int z)
            {
                for(int d=0;d<4;d++)
                {
                    int dx=d==0?1:d==1?-1:0,dz=d==2?1:d==3?-1:0;
                    Tile near=map[Index(x+dx,z+dz)];
                    if(near.kind==Kind.Road || near.land==Land.Plain && map[Index(x+2*dx,z+2*dz)].kind==Kind.Road)
                        return true;
                }
                return false;
            }

            bool Buildable(int x,int z)
            {
                int i=Index(x,z);
                return !Protected(x,z) && map[i].land==Land.Plain && map[i].kind!=Kind.Road
                    && Frontage(x,z) && !Curves.Reserved(map,i);
            }

            void Facility(int center,Kind kind,int design)
            {
                int x=center%N,z=center/N;
                for(int radius=0;radius<=6;radius++)
                for(int dz=-radius;dz<=radius;dz++)
                for(int dx=-radius;dx<=radius;dx++)
                {
                    if(Max(Abs(dx),Abs(dz))!=radius || !Buildable(x+dx,z+dz))continue;
                    int i=Index(x+dx,z+dz);
                    if(map[i].kind!=Kind.Empty && !Zoned(map[i].kind))continue;
                    map[i]=new Tile {kind=kind,level=1,design=design};
                    return;
                }
            }

            public void Build()
            {
                if(city!=2)map[anchor]=new Tile {kind=Kind.Park,design=2,level=1};
                for(int z=96;z<=162;z++)
                for(int x=95;x<=155;x++)
                {
                    int i=Index(x,z);
                    if(map[i].kind!=Kind.Empty || !Buildable(x,z))continue;
                    uint seed=Geo.Hash(unchecked((uint)(i+city*173003)));
                    int chance=(int)(seed%100);
                    bool port=false,lawn=false;
                    int density=68;
                    float core=99;
                    switch(city)
                    {
                        case 1:
                            lawn=x>=114 && x<=116 && z>=114 && z<=125;
                            port=x>=136 && z<=115;
                            core=Length(x-104,z-145);
                            density=z>137?69:64;
                            break;
                        case 2:
                            lawn=x<=115 && z>=105 && z<=113;
                            port=x>=128 && z<=105;
                            core=Length(x-131,z-117);
                            density=z>=150?46:x<111?51:73;
                            break;
                        case 3:
                            lawn=x>=120 && x<=127 && z>=127 && z<=140;
                            port=x>=144 && z<=108;
                            core=Min(Length(x-121,z-104),Length(x-123,z-120)*1.2f);
                            density=x>137?62:84;
                            break;
                        case 4:
                            lawn=x>=105 && x<=108 && z>=126 && z<=129;
                            port=x>=141 && z<=117;
                            core=Min(Length(x-134,z-137),Length(x-146,z-136)*1.5f);
                            density=64;
                            break;
                    }
                    if(lawn)
                    {
                        if((x+z)%3==0)map[i]=new Tile{kind=Kind.Park,level=1,design=1};
                        continue;
                    }
                    if(chance>=density)continue;
                    if(chance<4)
                    {
                        map[i]=new Tile {kind=Kind.Park,level=1,design=1+(int)(seed>>14)%3};
                        continue;
                    }
                    if(port)
                    {
                        map[i]=new Tile {kind=Kind.Industry,level=1+(int)(seed>>12)%3,design=1+(int)(seed>>16)%3};
                        continue;
                    }
                    bool shop=(seed>>8)%100 < (core<5.5f?(city==4?42:city==3?54:58):city==1?34:31);
                    int tier=(int)(seed>>18)%3+1;
                    int level=1+(int)(seed>>20)%2;
                    int design=0;
                    if(core<5.5f)
                    {
                        // Office clusters step down into perimeter apartment blocks.
                        level=Clamp(FloorToInt(5.25f-core*.42f+(seed%113)*.009f),2,5);
                        design=shop?2:3;
                        if(level==5 && (seed&4)==0)level=4;
                        tier=3;
                    }
                    else if(city==1)
                    {
                        design=shop?((seed&4)==0?1:3):((seed&8)==0?1:2);
                        tier=(seed&2)==0?2:3;
                    }
                    else if(city==3 && x<138)
                    {
                        design=shop?((seed&3)==0?2:3):((seed&7)<2?3:2);
                        level=1+(int)(seed>>23)%3;
                    }
                    else if(city==4)
                    {
                        design=shop?((seed&3)==0?3:1):((seed&7)<3?2:1);
                        if(x<117)tier=3;
                    }
                    else
                    {
                        design=shop?1:((seed&7)<(city==2?3:1)?2:1);
                        if(city==2 && x>123 && z<126 && z>106 && (seed&3)==0)design=shop?3:2;
                    }
                    map[i]=new Tile{kind=shop?Kind.Shops:Kind.Homes,level=level,design=design,income=tier};
                }

                for(int j=0;j<campuses.Count;j++)
                {
                    Facility(campuses[j],Kind.School,j%2==0?2:1);
                    Facility(campuses[j]+3,Kind.Clinic,j%2==0?1:2);
                }
                int power=0,water=0;
                foreach(var tile in map)
                {
                    if(tile.kind==Kind.Empty || tile.kind==Kind.Road)continue;
                    power+=Catalog.PowerLoad(tile);
                    water+=Catalog.WaterLoad(tile);
                }
                // Leave headroom for the initial wave of arrivals and development.
                int plants=Max(1,CeilToInt(power*1.38f/3600f));
                int towers=Max(1,CeilToInt(water*1.38f/3600f));
                for(int j=0;j<plants;j++)Facility(works[j%works.Count],Kind.Power,3);
                for(int j=0;j<towers;j++)Facility(works[(j+1)%works.Count]+2,Kind.Water,3);
            }
        }
    }
}
