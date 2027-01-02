using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Geo
    {
        // Survey caps are planar. Reuse the file's indices rather than
        // shipping three copies of a point shared by three roof triangles.
        // Keep the original triangle order (including holes) for ray tests.
        internal void SurveyCap(MapFeature f,float y,Color32 tint,bool underside)
        {
            var triangles=f.triangles;
            if(triangles==null || triangles.Length<3)return;
            var points=f.points;
            int first=verts.Count;
            var normal=underside?Vector3.down:Vector3.up;
            for(int i=0;i<points.Length;i++){
                var v=points[i];v.y=y;
                verts.Add(P(v));normals.Add(normal);colors.Add(tint);
            }
            for(int j=2;j<triangles.Length;j+=3){
                int a=triangles[j-2],b=triangles[j-1],c=triangles[j];
                var u=points[b]-points[a];var v=points[c]-points[a];
                float turn=u.x*v.z-u.z*v.x;
                if(Abs(turn)<.0001f)continue;
                bool flip=(turn<0)==underside;
                indices.Add(first+a);
                indices.Add(first+(flip?c:b));
                indices.Add(first+(flip?b:c));
            }
        }
    }

    /// <summary>
    /// The source polygons stay in their survey coordinates. Batches use one
    /// material and Geo's existing color stream. Low alpha codes select a
    /// finish, with the two low bits carrying the corners of a normalized UV
    /// rectangle on a wall or street segment. Ordinary colors and lights are
    /// still available on small architectural details.
    /// </summary>
    public static partial class MappedArt
    {
        const int Paris=1, Painted=2, Brownstone=3, London=4, Tokyo=5, Barcelona=6, Gulf=7;
        const int Glass=8, Office=9, Deco=10, Warehouse=11;
        const int Zinc=12, Clay=13, Tar=14, Gravel=15, Lawn=16;
        const int Street=17, Main=18, Avenue=19, Highway=20, Rail=21, Path=22;
        const int Close=0, Mid=1, Far=2;

        static readonly Color32 Trim=C(0xf7ecda), Metal=C(0x637481), Dark=C(0x314556),
            Stone=C(0xc7bca7), Vent=C(0xa8adb0), Pane=C(0x34576c,143), Copper=C(0xab603b),
            Light=C(0xffe8a6,217);

        static readonly int[] Facades={
            0xefe2c8,0xe4d3b4,0xf1e8d4,0xdcc8a6,0xf3ead8,0xd2b994,0xe8d6b6,0xe3dac6,
            0x72cbb5,0xffdda6,0x7fc5e2,0x6887b1,0xf6bb53,0xe47862,0xc6a1d4,0xf3ac99,
            0x9f6151,0xc78763,0xae6a51,0xca9e77,0xd2b18e,0x96594a,0xb9a697,0xc8b095,
            0xb8674c,0xb88360,0x9e5949,0xc79768,0xaf6b50,0xd4ae78,0xd7b1a1,0xc78c68,
            0xffe5be,0xa6c7c9,0xc78963,0x779da6,0xdfaf8c,0xffead7,0xe5c4a9,0xa3654c,
            0xeeb987,0xf5d5a3,0xeab17a,0xeac39c,0xe6946e,0xe0ae86,0xffe7ca,0xd9ac74,
            0xf4dfba,0xe5c399,0xe5cbab,0xf7e7c9,0xdad1c7,0xf4e0bf,0xf4ecda,0xdcc3a6,
            0x319c99,0x498eaf,0x6abbbb,0x609ace,0x355580,0x377d77,0x7bbad7,0xbb8056,
            0xd0a27d,0x86afa9,0x93baca,0xd7e2e2,0x648496,0xb56649,0xecd4a5,0x8597a8,
            0xefdcb7,0xd6baa0,0xe7d1b3,0xb7ac9d,0xe0c39e,0xd2bda1,0xc7c2b6,0xf3e2c6,
            0xb8bebe,0xd2ccbc,0x9aa9b2,0xbfc5bf,0xbcb6a9,0xd0c8ba,0xbfc4c7,0xbbc6be
        };

        static readonly int[] ParisZinc={0x8f9598,0x848b90,0x9ea3a5,0x777f86};
        static readonly int[] Roofs={
            0x536c83,0x495568,0x788998,0x39445d,0x4d717b,0x84949e,0x656f83,0x49698a,
            0xc77751,0xd58354,0xb2674b,0xd6936b,0xc88363,0xb15a42,0xca7246,0xcd8c6c,
            0x6c6260,0x364559,0x696569,0x4c5361,0x826956,0x637476,0x536577,0x605562,
            0x968678,0xb5afa4,0x719696,0xd6b794,0xb79579,0x8a8483,0x89827b,0xcdc6b7
        };

        public static void Draw(Geo g,MapFeature f,int world) => Emit(g,f,world,g.low?Mid:Close);
        public static void Distant(Geo g,MapFeature f,int world) => Emit(g,f,world,Far);

        static void Emit(Geo g,MapFeature f,int world,int lod)
        {
            if(f?.points==null || f.points.Length<2) return;
            if(world==6 && GeometryRegion?.unionSquare==true && (f.type==3 || f.type==5) &&
                (f.points[0]-UnionCenter).sqrMagnitude<100*100 && UnionGround(g,f,lod))return;
            uint seed=Hash((uint)f.seed+637u);
            switch(f.type)
            {
                case 1:
                    int start=g.IndexStart,first=g.Count;
                    Building(g,f,world,lod,seed);
                    bool passage=false;
                    if(GeometryRegion?.openings.TryGetValue(f,out var arches)==true){
                        passage=true;
                        foreach(var arch in arches)g.ClearPassage(start,arch);
                    }
                    g.LevelShell(first,f,GeometryRegion?.grade,passage);
                    break;
                case 3: Garden(g,f,lod,seed); break;
                case 6: TunnelMouth(g,f,world,lod);break;
                case 2: case 4: case 5:
                    Line(g,f,world,lod,seed);
                    if(lod==Close && f.type!=4 && f.height>=0)StreetDetails(g,f,seed);
                    break;
            }
        }

        static Vector3 At(Vector3 p,float y) => new Vector3(p.x,y,p.z);
        static Vector3 Right(Vector3 dir) => new Vector3(dir.z,0,-dir.x);
        static float Cross(Vector3 a,Vector3 b) => a.x*b.z-a.z*b.x;

        static Color32 Surface(int hex,int kind) => C(hex,(byte)(kind*4));
        // The shader reads the lowest bit of green as the second material of a
        // family: plaster instead of cut stone, slate instead of zinc.
        static Color32 Second(Color32 c,bool on){c.g=(byte)(c.g&254|(on?1:0));return c;}
        // Few Paris buildings have a surveyed wall. Tall blocks are mostly cut
        // stone and low ones mostly plaster. Barcelona is rendered throughout.
        static bool Plaster(int world,int surveyed,float height,uint seed) =>
            surveyed>0 ? surveyed==Barcelona : world==10 || world==5 && (seed>>9)%100<(height<15?85:25);

        internal static void Patch(Geo g,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
        {
            // A,B,C,D correspond to (0,0), (0,1), (1,1), (1,0).
            Color32 u=color,v=color,uv=color;
            u.a+=1; v.a+=2; uv.a+=3;
            // These patches are planar. Share the diagonal and retain each
            // corner's payload, winding and triangle order for picking.
            g.Quad(a,b,c,d,color,v,uv,u);
        }

        static int WallType(int world,float top,float height,float area,uint seed)
        {
            uint r=seed%100;
            if(height<8 && area>530) return Warehouse;
            if(world==9 && top>25) return r<40 ? Glass : r<71 ? Office : r<84 ? Deco : Tokyo;
            if(world==7 && top<56 && r<39) return Brownstone;
            if(world==8 && top<37 && r<72) return London;
            if(top>37 && world==7 && r<42) return Deco;
            if(top>42 && world==11 && r<23) return Gulf;
            if(top>46 || (top>22 && (world==6||world==7||world==9||world==11) && r<34))
                return (seed>>8)%100<52 || top>320 ? Glass : Office;
            if(top>23 && world==8 && r<66) return r<32 ? Glass : Office;
            if(area>980 && world!=5 && r<45) return Office;
            return Clamp(world-4,Paris,Gulf);
        }

        static int RoofType(int world,int style,float height,uint seed)
        {
            if(style>=Glass) return seed%5<3 ? Gravel : Tar;
            switch(world)
            {
                case 5: return seed%10<9 ? Zinc : Gravel;
                case 6: return seed%7==2 ? Clay : Gravel;
                case 7: return seed%10<7 ? Tar : Gravel;
                case 8: return seed%8<6 ? Zinc : seed%8==7 ? Clay : Tar;
                case 9: return height<16 && seed%10<6 ? Zinc : seed%10==9 ? Clay : Gravel;
                case 10: return seed%6<4 ? Clay : Gravel;
                default: return Gravel;
            }
        }

        static void Building(Geo g,MapFeature f,int world,int lod,uint seed)
        {
            switch(f.reviewModel){
                case ComparisonModel.Astra: AstraLavirotte(g,f,lod);return;
                case ComparisonModel.Luna: LunaLavirotte(g,f,lod);return;
                case ComparisonModel.Sol: SolLavirotte(g,f,lod);return;
                case ComparisonModel.Haiku: HaikuLavirotte(g,f,lod);return;
                case ComparisonModel.Sonnet: SonnetLavirotte(g,f,lod);return;
                case ComparisonModel.Opus: OpusLavirotte(g,f,lod);return;
            }
            if(GeometryRegion?.atlas?.life?.removed.Contains(f)==true)return;
            var photo=f.photo;
            if(photo!=null&&f.streetShell==StreetShell.Original){
                if(photo.BaseWall()!=null){PhotoBuilding(g,f,photo,lod);return;}
                ShopOnly(g,f,photo);
            }
            if(world==5 && photo==null && Vendome.Lookup(f) is Vendome.Site site){
                Vendome.Draw(g,f,site,lod);return;
            }
            var streets=world==5&&photo==null?GeometryRegion?.surveyedStreets:null;
            var frontage=streets?.Find(f);
            StreetVision.Site[] measured=null;
            if(frontage!=null&&lod==Close&&(g.streetFocus==null||g.streetFocus.Near(f,frontage))){
                measured=streets.Decode(frontage);
                if(measured==null)frontage=null;
            }
            if(world==5 && photo==null && frontage==null && StreetVision.Lookup(f) is StreetVision.Site streetSite){
                StreetVision.Draw(g,f,streetSite,lod);return;
            }
            if(f.streetShell==StreetShell.Original && world==6 && GeometryRegion?.unionSquare==true && (f.points[0]-UnionCenter).sqrMagnitude<320*320 && UnionBuilding(g,f,lod))return;
            Vector3[] p=f.points;
            int[] rings=f.rings;
            int nr=rings?.Length??0;
            int n=nr>1 ? rings[1] : p.Length;
            if(n<3 || f.height<=0) return;
            float bottom=Max(0,f.minHeight),top=f.height;
            LiveAtlas.Survey survey=default;
            GeometryRegion?.atlas?.facades.TryGetValue(f,out survey);
            // Preserve landmarks and tall or multi-part silhouettes. Only refine
            // low-rise buildings with a compatible survey height.
            if(bottom==0 && top<40 && f.parts==null && !f.fitted){
                float surveyedHeight=survey.h>0?survey.h:survey.floors*3.13f;
                if(surveyedHeight>3 && Abs(surveyedHeight-top)<Min(4,top*.32f))top=surveyedHeight;
            }
            if(top<=bottom+.04f) return;
            float h=top-bottom;
            // A local reference keeps the winding test precise at map edges.
            Vector3 origin=p[0],center=Vector3.zero;
            float area=0,longest=0;
            int corner=0;
            bool convex=nr<=1 && n<=9;
            float winding=0;
            for(int j=0;j<n;j++)
            {
                int next=j+1==n?0:j+1;
                Vector3 side=p[next]-p[j];
                center+=p[j]-origin;
                area+=Cross(p[j]-origin,p[next]-origin);
                float len=side.sqrMagnitude;
                if(len>longest){longest=len;corner=j;}
                if(convex)
                {
                    float turn=Cross(side,p[next+1==n?0:next+1]-p[next]);
                    if(winding*turn<-.0001f) convex=false;
                    if(Abs(turn)>.001f) winding=turn;
                }
            }
            center=origin+center/n;
            float size=Abs(area)*.5f;
            if(size<.06f || longest<.01f) return;
            int style=WallType(world,top,h,size,seed);
            bool station=world==9 && StationFront(center,top);
            if(survey.style>0)style=survey.style;
            if(station)style=Brownstone;
            int roof=RoofType(world,style,h,seed>>7);
            Color32 wall=Surface(Facades[(style-1)*8+(int)((seed>>13)&7)],style);
            if(h<2.46f) wall.a=0;
            var lid=Surface(Roofs[(roof-Zinc)*8+(int)((seed>>17)&7)],roof);
            if(survey.wall>0)wall=Surface(survey.wall,style);
            if(survey.roof>0)lid=Surface(survey.roof,roof);
            if(station){wall=Surface(0xbf563c,Brownstone);lid=Surface(0x344a5e,Zinc);}
            if(f.streetShell==StreetShell.Original&&!station&&world==9&&GeometryRegion?.atlas?.models.TryGetValue(f,out var measuredMesh)==true){
                measuredMesh.Draw(g,wall,lid);return;
            }
            if(f.streetShell==StreetShell.Support){
                PassageWalls(g,f,lod,world);
                return;
            }
            if(f.gantry!=null)CanopyFrame(g,f,lod);
            // The shader reads the lowest bit of blue as "shops at street level".
            wall.b&=254;
            wall=Second(wall,Plaster(world,survey.style,h,seed));
            var frontWall=wall;
            if(f.storefront&&bottom<.3f)frontWall.b|=1;
            bool mansard=style==Paris && roof==Zinc && size>50 && h>10;
            bool pitched=(roof==Zinc || roof==Clay && world!=10) && convex && size>22 && size<860 && h>5;
            if(!station && survey.shape!=0){
                mansard=survey.shape==3 && h>7;
                pitched=survey.shape>=2 && convex && h>4;
            }
            // On complex Haussmann blocks the mansard uses the surveyed
            // perimeter. Only shrink convex roofs (keep all courtyards open).
            var detail=GeometryRegion?.atlas?.life;
            DistrictLife.Entry record=null;
            if(!station)detail?.roofs.TryGetValue(f,out record);
            int shape=(record?.a??0)&7;
            bool slate=survey.roof==0x53565f || survey.roof==0 && roof==Zinc && !station &&
                (world==8 || world==5 && (seed>>5)%100<35);
            if(slate && survey.roof==0)lid=Surface(0x55626f,roof);
            else if(world==5 && roof==Zinc && survey.roof==0)lid=Surface(ParisZinc[(seed>>17)&3],roof);
            if(record!=null){
                if(shape>0){
                    mansard=shape==4&&h>7;
                    pitched=shape>1&&convex&&h>4;
                }
                int tint=record.name switch{
                    "slate"=>0x535863,"copper"=>0x639586,"metal" or "zinc"=>0x868f98,
                    "roof_tiles" or "tiles" or "tile"=>0xb96b51,"concrete"=>0xa8a59e,
                    "gravel"=>0x878279,"tar_paper"=>0x49494b,_=>0};
                if(tint!=0){
                    slate=record.name=="slate";
                    lid=Surface(tint,record.name switch{
                        "slate" or "copper" or "metal" or "zinc"=>Zinc,
                        "concrete" or "gravel"=>Gravel,"tar_paper"=>Tar,_=>Clay});
                }
            }
            lid=Second(lid,slate);
            bool garden=record==null && survey.roof==0 && !station && !pitched && !mansard && size>240 && h>7 && bottom<1 &&
                        (seed>>22)%100<(world==9?16:world==10?14:world==5?5:11);
            if(garden)lid=Surface((seed&1)==0?0x6f9b56:0x55915e,Lawn);
            float rise=mansard ? Min(h*.22f,3.36f) : pitched ? Min(Min(h*.22f,3.64f),Sqrt(size)*.177f) : 0;
            if(rise>0&&record!=null&&record.a>=8)
                rise=Clamp(Tan((record.a>>3)*Deg2Rad)*Sqrt(size)*.32f,.46f,Min(6,h*.38f));
            float eave=top-rise;
            if(frontage!=null){
                // Every LOD uses the same eave. Off-camera elevations use the
                // existing Paris wall shader without loading any floor records.
                eave=frontage.eave;
                mansard=frontage.roof==1;
                rise=frontage.roof==4?0:mansard?3.66f:2.82f;
                top=eave+rise;h=top-bottom;
                shape=0;garden=false;pitched=convex&&frontage.roof!=4;
                if(!convex&&rise>0)mansard=true;
                wall=frontWall=Surface(frontage.wall,Paris);
                lid=frontage.roof switch{
                    2=>Surface(0x53565f,Zinc),
                    3=>Surface(0xa5604b,Clay),
                    4=>Surface(0x89847c,Gravel),
                    _=>Surface(ParisZinc[(seed>>17)&3],Zinc)
                };
            }
            float inset=shape==5?.03f:shape==7?.55f:style==Paris ? .79f : .36f;
            var ridge=record!=null&&record.b>=0?new Vector3(Cos(record.b*Deg2Rad),0,-Sin(record.b*Deg2Rad))
                :(p[(corner+1)%n]-p[corner]).normalized;
            Vector3 Upper(Vector3 v){
                if(shape!=2&&shape!=3&&shape!=6)return At(center+(v-center)*inset,top);
                var along=ridge*Vector3.Dot(v-center,ridge);
                var slope=v-center-along;
                var shift=shape==6?-Right(ridge)*Sqrt(size)*.19f:Vector3.zero;
                return At(center+along*(shape==3?.54f:.89f)+slope*.075f+shift,top);
            }
            if(lod==Close)detail?.Equipment(g,f,top,record);
            bool refine=world==6 && GeometryRegion?.unionSquare==true && lod!=Far &&
                !pitched && !mansard && !garden && f.parts==null && bottom<.3f && h>=9 && size>110;
            bool exact=lod==Close || (lod==Mid && top>36);

            for(int k=0;k<Max(1,nr);k++)
            {
                int start=nr==0 ? 0 : rings[k],end=k+1<nr ? rings[k+1] : p.Length;
                float signed=area;
                if(k>0)
                {
                    signed=0;
                    for(int j=start;j<end;j++)
                        signed+=Cross(p[j]-p[start],p[j+1==end?start:j+1]-p[start]);
                }
                // The visible side of a courtyard faces into the hole.
                bool flip=(signed<0) != (k>0);
                for(int j=start;j<end;j++)
                {
                    int next=j+1==end ? start : j+1;
                    Vector3 a=p[flip?next:j],b=p[flip?j:next];
                    if((a-b).sqrMagnitude<.0001f) continue;
                    var l=At(a,bottom);var r=At(b,bottom);
                    var u=At(a,eave);var v=At(b,eave);
                    var face=k==0?frontWall:wall;
                    bool detailed=k==0&&measured!=null&&StreetVision.HasEdge(measured,j);
                    if(detailed)face.a=0;
                    if(exact && face.a!=0) Patch(g,l,u,v,r,face);
                    else g.Quad(l,u,v,r,face);
                    if(!detailed && k==0 && h>18 && top>(lod==Far ? 66:34) && (u-v).sqrMagnitude>65)
                        TowerFace(g,u,v,h,seed,lod,f.streetShell==StreetShell.Setback?Max(bottom,4.6f):bottom);
                    if(mansard)
                    {
                        var x1=At(pitched ? center+(a-center)*inset:a,top);
                        var y1=At(pitched ? center+(b-center)*inset:b,top);
                        if(detailed || lod==Far || (v-u).sqrMagnitude<7)g.Quad(u,x1,y1,v,lid);
                        else Mansard(g,u,v,x1,y1,lid,lod);
                        if(pitched)g.Tri(At(center,top),y1,x1,lid);
                        continue;
                    }
                    if(k==0 && !pitched && lod!=Far && top>7 && (u-v).sqrMagnitude>30 && top<=34)
                    {
                        var lip=Right((v-u).normalized)*.26f+Vector3.up*.09f;
                        g.Quad(u+lip,u,v,v+lip,Trim);
                        g.Quad(u+lip-Vector3.up*.34f,u+lip,v+lip,v+lip-Vector3.up*.34f,Stone);
                    }
                    if(refine && k==0 && h<=34 && style==Painted)
                        UnionCornice(g,u,v,h,lod,seed);
                    if(!pitched) continue;
                    var x=Upper(a);
                    var y=Upper(b);
                    g.Quad(u,x,y,v,lid);
                    g.Tri(At(center,top),y,x,lid);
                }
            }
            if(!pitched) g.SurveyCap(f,top,lid,false);
            if(measured!=null){
                StreetVision.DressEdges(g,f,measured);
                return;
            }
            if(bottom>.3f && lod!=Far) g.SurveyCap(f,bottom,
                f.streetShell is StreetShell.Overhead or StreetShell.Canopy?C(0x5e6060):Metal,true);
            if((lod==Far && top<66) || h<2.5f) return;
            if(garden && lod==Far)return;

            // Match the road-facing entrance picked at import. Retain the
            // longest-edge basis for the roof at all levels of detail.
            int after=corner+1==n ? 0 : corner+1;
            var a0=p[area<0 ? after : corner];
            var a1=p[area<0 ? corner : after];
            float length=Sqrt(longest);
            var dir=(a1-a0)/length;
            var outwards=Right(dir);
            if(lod==Close && length>5.1f && h>4.69f && bottom<.3f)
            {
                var left=a0;var right=a1;
                if(f.frontage>=0)
                {
                    int next=f.frontage+1==n?0:f.frontage+1;
                    left=p[area<0?next:f.frontage];
                    right=p[area<0?f.frontage:next];
                }
                float width=(right-left).magnitude;
                var along=(right-left)/width;
                Front(g,At((left+right)*.5f,bottom),along,Right(along),width,
                    eave-bottom,style,seed,f.storefront,f.apartments,f.shops,f.streetShell==StreetShell.Setback);
            }
            if(lod==Mid && h>5 && bottom<.3f && length>7 && (style==Paris || style==Barcelona || seed%3==0))
                Canopy(g,At((a0+a1)*.5f,bottom),dir,outwards,Min(length*.85f,13),seed,f.streetShell==StreetShell.Setback);
            if(size<34 || h<5 || (lod==Mid && top<23 && !garden && !mansard && seed%3!=0)) return;

            // Place small roof equipment in the footprint's interior, including
            // on buildings with courtyards or strongly concave street fronts.
            var seat=center;
            float room=0;
            if(convex)
            {
                room=float.MaxValue;
                for(int j=0;j<n;j++)
                {
                    var edge=p[j+1==n?0:j+1]-p[j];
                    if(edge.sqrMagnitude<.0001f) continue;
                    room=Min(room,Abs(Cross(edge,center-p[j]))/edge.magnitude);
                }
                if(pitched) room*=inset;
            }
            else if(f.triangles!=null)
            {
                var tri=f.triangles;
                for(int j=2;j<tri.Length;j+=3)
                {
                    var a=p[tri[j-2]];var b=p[tri[j-1]];var c=p[tri[j]];
                    float x=(b-c).magnitude,y=(a-c).magnitude,z=(a-b).magnitude;
                    float sum=x+y+z;
                    if(sum<.01f) continue;
                    float r=Abs(Cross(b-a,c-a))/sum;
                    if(r<=room) continue;
                    room=r;
                    seat=(x*a+y*b+z*c)/sum;
                }
            }
            if(station){
                if(top==36 && room>=9)StationLantern(g,At(seat,top));
                return;
            }
            if(refine && room>3 && top<=50)
                UnionSquareArt.UnionRoofPlant(g,At(seat,top),dir,outwards,room,lod,seed);
            else if(garden && room>3.85f)
                RoofTerrace(g,At(seat,top),dir,outwards,room,lod,seed);
            else if(world==7 && room>2.2f && top>17 && top<85 && seed%5==1 && lod!=Far)
                WaterTank(g,At(seat,top),lod);
            else if(room>3 && h>23 && top>31) TowerRoof(g,At(seat,top),dir,outwards,room,lod,seed);
            else if(room>.76f && lod!=Far) Equipment(g,At(seat,top),dir,outwards,room,style,lod,seed);
        }
    }
}
