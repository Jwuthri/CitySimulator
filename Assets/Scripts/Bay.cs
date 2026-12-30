using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public static class Bay
    {
        internal static GeneratedMap Generated;
        public static int World {get;set;}
        internal static bool AzureStreets;
        public static bool Protected(int tile){
            if(World==0 || tile<0)return false;
            if(RealRegion.Active)return RealRegion.Current.Protected(tile);
            int anchor=WorldCities.Landmark(World);
            int x=Abs(tile%N-anchor%N),z=Abs(tile/N-anchor/N);
            return World==2?x==0&&z<=6:x<=1&&z<=1;
        }
        public static bool Delta {get;set;}
        // Coordinates are in lots. Signed distance is positive on dry land.
        public static float Shore(float x,float z)
        {
            if(Generated!=null)return Generated.Shore(x,z);
            if(RealRegion.Active)return RealRegion.Current.Shore(x,z);
            if(World!=0)return WorldCities.Shore(World,x,z);
            if(x>255||z>255){
                float u=x>255?511-x:x,v=z>255?511-z:z;
                if(u>255)u=255;
                if(v>255)v=255;
                return Min(Shore(u,v),Min(509-x,509-z));
            }
            if(Delta)return DeltaShore(x,z);
            if(x>128||z>128){
                float east=Min(x-139.5f+5.5f*Sin(z*.113f), 252-x+6*Sin(z*.129f));
                float latitude=z-(25+14*Sin(x*.081f)+6*Cos(x*.167f));
                float strait=Abs(z-125-8*Sin(x*.08f))-3.1f-Cos(x*.17f);
                float bay=Min(Min(latitude,east),Min(strait,246-z+5*Cos(x*.17f)));
                float north=Min(Min(114+6*Sin(z*.18f)-x,x-8+5*Sin(z*.135f)),Min(z-148-8*Cos(x*.084f),245-z+7*Sin(x*.163f)));
                north=Min(north,ScaledDistance(x-66,z-198,.8f,1.2f)-13f-2*Cos(x*.31f));
                bay=Max(north,bay);
                bay=Min(bay,ScaledDistance(x-182,z-194,1,.68f)-12+2*Sin(z*.32f));
                bay=Min(bay,Abs(x-192+17*Cos(z*.035f)+3*Sin(z*.108f))-2.7f);
                bay=Max(bay,9-ScaledDistance(x-231,z-21,.65f,1.1f));
                // A shallow sound separates the larger new peninsulas from the old bay.
                float channel=Max(x-128,z-128);
                if(channel<3)bay=Lerp(Shore(Min(x,128),Min(z,128)),bay,channel/3);
                return bay+.6f*(PerlinNoise(x*.29f,z*.29f)-.5f);
            }
            float river=66.3f+.88f*Sin(z*.18f-3.7f)+1.32f*Sin(z*.073f-4f);
            float delta=Abs(x-river)-3.25f-.38f*Cos(z*.33f)-Max(0,51-z)*.53f;
            float south=z-(41.65f+3*Cos(x*.118f)+2.4f*Sin(x*.27f)+1.35f*Cos(x*.39f));
            float coast=Min(delta,south);
            coast=Min(coast,Min(68-Abs(x-62)+4*Sin(z*.18f),131-z+3*Cos(x*.34f)));
            coast=Min(coast,19+Sin(z*.085f)*3+Abs(z-56)*.85f-(x-94));
            float archipelago=Max(10.3f-ScaledDistance(x-32,z-22,.76f,1.23f),7.5f-ScaledDistance(x-90,z-26,.59f,1.05f));
            archipelago=Max(archipelago,4.2f-ScaledDistance(x-112,z-17,1.0f,.85f));
            return Max(archipelago,coast)+.4f*(PerlinNoise(x*.43f,z*.43f)-.5f);
        }
        static float DeltaShore(float x,float z)
        {
            float river=123+15*Sin(z*.05f)+4*Cos(z*.14f);
            float main=Abs(x-river)-(4.4f+Sin(z*.18f)+Max(0,77-z)*.21f);
            float creek=Abs(x-67-9*Cos(z*.09f)-Max(0,z-104)*.68f)-2.4f;
            float fork=Abs(z-99-21*Cos(x*.048f))-2.35f;
            float coast=Min(Min(main,creek),fork);
            coast=Min(coast,Min(121-Abs(x-126)+7*Sin(z*.08f),234-z+6*Sin(x*.12f)));
            coast=Min(coast,z-29-11*Cos(x*.065f)-6*Sin(x*.15f));
            coast=Min(coast,ScaledDistance(x-194,z-172,.66f,1.32f)-22+3*Sin(x*.19f));
            return Max(coast,10-ScaledDistance(x-120,z-23,1,.82f))+.74f*(PerlinNoise(x*.31f,z*.31f)-.5f);
        }
        static float ScaledDistance(float x,float z,float xs,float zs) => Sqrt(x*x*xs*xs+z*z*zs*zs);
        static float Mountains(float x,float z)
        {
            if(RealRegion.Active)return 0;
            if(World==0 && (x>255||z>255))return Mountains(x>255?Min(255,511-x):x,z>255?Min(255,511-z):z);
            if(World!=0){
                float h1=1-ScaledDistance(x-51,z-188,.034f,.019f);
                float h2=1-ScaledDistance(x-212,z-48,.029f,.046f);
                float h3=1-ScaledDistance(x-176,z-229,.018f,.035f);
                return Max(0,Max(h1,Max(h2,h3)))*(World==2?1:.48f);
            }
            if(Delta){
                float hill=1-ScaledDistance(x-64,z-161,.024f,.032f);
                hill=Max(hill,1-ScaledDistance(x-156,z-218,.02f,.035f));
                hill=Max(hill,1-ScaledDistance(x-18,z-72,.041f,.018f));
                hill=Max(hill,1-ScaledDistance(x-234,z-94,.032f,.024f));
                return Max(0,hill);
            }
            if(x>128||z>128){
                float hill=1-ScaledDistance(x-153,z-64,.055f,.027f);
                hill=Max(hill,1-ScaledDistance(x-225,z-192,.035f,.026f));
                hill=Max(hill,1-ScaledDistance(x-53,z-232,.024f,.04f));
                hill=Max(hill,1-ScaledDistance(x-109,z-174,.057f,.033f));
                if(x<128 && z<=146)hill=Max(hill,(146-z)*.047f);
                return Max(0,hill);
            }
            float h=Max(0,1-Max(0,ScaledDistance(x-33,z-90,.046f,.067f)));
            h=Max(h,1-ScaledDistance(x-52,z-113,.053f,.053f));
            h=Max(h,1-ScaledDistance(x-103,z-97,.039f,.029f));
            h=Max(h,1-ScaledDistance(x-7,z-61,.065f,.047f));
            h=Max(h,(1-ScaledDistance(x-27,z-22,.113f,.19f))*.42f);
            h=Max(h,Max(0,(z-114)*.062f));
            return h;
        }
        public static float Height(float x,float z,float shore)
        {
            if(shore<.6f)return Max(-12,(shore-.6f)*5f);
            float m=Generated?.Hill(x,z)??Mountains(x,z);
            if(m<.01f)return 0;
            return (m*m*.53f+m*.47f)*210*(.45f+.67f*PerlinNoise(x*.135f,z*.135f)+.21f*PerlinNoise(x*.55f,z*.55f))*Clamp01(shore*.3f);
        }

        // The old shoreline setback can extend onto a completely level tile.
        // Test all nine vertices used by ScenarioTerrain before releasing it.
        static bool LevelBank(int x,int z){
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                float u=x+i*.5f,v=z+j*.5f,s=Shore(u,v);
                if(s<.6f || Height(u,v,s)!=0)return false;
            }
            return true;
        }

        public static Tile[] Generate(bool starter)
        {
            // Fixed starts and their thumbnails must ignore the current custom city.
            var old=Generated;
            try{Generated=null;return FixedMap(starter);}
            finally{Generated=old;}
        }
        static Tile[] FixedMap(bool starter)
        {
            if(RealRegion.Active)return (Tile[])RealRegion.Current.template.Clone();
            Tile[] map=new Tile[Count];
            for(int i=0;i<Count;i++){
                int x=i%N,z=i/N;
                float shore=Shore(x,z);
                map[i].land=shore<.6f || (shore<1.29f && !LevelBank(x,z))?Land.Sea:
                    Mountains(x,z)>.001f?Land.Ridge:Land.Plain;
            }
            if(!starter)return map;
            if(World!=0){WorldCities.Populate(map,World);return PrepareBlocks(map);}
            void Put(int x,int z,Kind k,int l=1,bool bridge=false){
                int i=Index(x,z);
                if(!bridge && map[i].land!=Land.Plain)return;
                map[i].kind=k;map[i].level=l;
            }
            void Street(int x,int z,int endX,int endZ,bool bridge=false){
                int n=Max(Abs(endX-x),Abs(endZ-z));
                for(int i=0;i<=n;i++) Put(x+(endX-x)*i/n,z+(endZ-z)*i/n,Kind.Road,1,bridge);
            }
            // A central boulevard, smaller residential loops, and a port on the east bank.
            for(int z=50;z<=70;z+=4){
                int start=z==50?46:z==70?41:36;
                Street(start,z,z==70?56:61,z);
            }
            for(int x=36;x<=61;x+=5) Street(x,x==36||x==41?54:50,x,x==36||x==61?66:70);
            Street(56,54,82,54,true);
            Street(56,66,77,66,true);
            Street(73,54,73,66);
            Street(77,54,77,66);
            Street(82,54,82,62);
            Street(72,58,82,58);
            Street(72,62,82,62);

            bool Near(int x,int z,int d) => At(map,x+d,z)==Kind.Road || At(map,x-d,z)==Kind.Road ||
                At(map,x,z+d)==Kind.Road || At(map,x,z-d)==Kind.Road;
            for(int z=49;z<=71;z++)for(int x=35;x<=83;x++){
                int i=Index(x,z);
                if(map[i].kind!=Kind.Empty || map[i].land!=Land.Plain)continue;
                if(!Near(x,z,1))continue;
                uint r=Geo.Hash((uint)StyleSeed(x,z));
                if(x>=71){
                    if((x==71 && z<55) || z<53 || z>67 || x>=78 && z>=63 || r%11<2)continue;
                    Put(x,z,z>62?Kind.Homes:Kind.Industry,r%7==1?3:1+(int)(r%2));
                    continue;
                }
                if(x>62 || z<50 && x<46 || z<=53 && x<41)continue;
                float dist=ScaledDistance(x-54,z-56,1,.99f);
                if(dist>20 || dist>13 && r%5==0 || r%13==2) continue;
                if(r%19==0){Put(x,z,Kind.Park);continue;}
                bool retail=(r>>10)%100<(dist<5.8f?51:21);
                int level=Clamp(FloorToInt(4.55f-dist*.285f+(r%400)*.004f-1f),1,5);
                if(level==5 && (r&8)==0)level=4;
                Put(x,z,retail?Kind.Shops:Kind.Homes,level);
            }
            Put(53,55,Kind.Shops,5);Put(55,57,Kind.Shops,5);Put(54,55,Kind.Park);
            for(int x=56;x<=57;x++)for(int z=48;z<=49;z++)Put(x,z,Kind.Park);
            Put(52,56,Kind.Park); Put(52,57,Kind.Park);
            Put(49,55,Kind.School);Put(39,63,Kind.School);Put(74,65,Kind.School);
            Put(47,61,Kind.Clinic);Put(60,55,Kind.Clinic);Put(76,61,Kind.Clinic);
            Put(37,65,Kind.Power);Put(81,61,Kind.Power);
            Put(42,69,Kind.Water);Put(60,65,Kind.Water);
            // Street-facing shophouses in the historic center, with apartments above.
            for(int z=51;z<=65;z++)for(int x=43;x<=60;x++){
                int i=Index(x,z);
                if(map[i].kind!=Kind.Homes||!Near(x,z,1))continue;
                if((z==55&&x>=50&&x<=60)||Geo.Hash((uint)i)%11==0){
                    map[i].design=4;map[i].income=1+(x+z)%3;
                }
            }
            Curves.Seed(map);
            // Starter corridors around the central market. Save files retain the
            // street types chosen by their players.
            for(int x=41;x<=61;x++)for(int z=54;z<=62;z++){
                int i=Index(x,z);
                if((z==58||x==51||x==56)&&map[i].kind==Kind.Road&&!Curves.Curved(map[i]))map[i].design=5;
            }
            return PrepareBlocks(map);
        }

        // Only for fresh compact starts. Surveyed cities and save files already
        // carry their own addresses. Keep custom districts and landmarks intact.
        static Tile[] PrepareBlocks(Tile[] map){
            HomeFronts.RetainHomes(map);
            if(World==1)return map;
            bool FitsBlock(Footprint box,Tile model){
                if(!box.Fits||HomeFronts.Street(map,box.Address,box)<0)return false;
                for(int n=0;n<box.Area;n++){
                    int i=box.Cell(n);
                    ref var t=ref map[i];
                    if(t.kind!=model.kind||t.design!=model.design||t.lotParent!=0||t.Area!=1||
                       t.mapped||t.parcel.Active||t.wings.Custom||t.land!=Land.Plain||Protected(i)||
                       Abs(t.level-model.level)>1||Curves.Reserved(map,i))return false;
                    // A rear house may depend on a side passage through this plot.
                    for(int d=0;d<4;d++){
                        int j=i-HomeFronts.Step(d,N);
                        if((uint)j<Count&&map[j].homeWalk==d+1&&!box.Contains(j))return false;
                    }
                }
                return true;
            }
            // Reserve perimeter blocks before shorter rows take the frontage.
            // In a three-deep city block the fourth corner is often bare land.
            // Only take that interior cell when all three neighbours agree.
            for(int i=0;i<Count;i++){
                var model=map[i];
                if((model.kind!=Kind.Homes&&model.kind!=Kind.Shops)||model.lotParent!=0||model.Area!=1||
                   Catalog.Mixed(model)||Architecture.RegionalHome(model,World)||model.design==1)continue;
                var box=new Footprint(i%N,i/N,2,2);
                if(!box.Fits||HomeFronts.Street(map,i,box)<0)continue;
                int gap=-1;
                for(int n=1;n<4;n++){
                    int j=box.Cell(n);var cell=map[j];
                    if(cell.kind!=Kind.Empty)continue;
                    if(gap>=0||cell.land!=Land.Plain||cell.mapped||cell.walkEdges!=0||cell.groundPlants!=0||
                       cell.lotParent!=0||cell.parcel.Active||Protected(j)||Curves.Reserved(map,j)||
                       HomeFronts.Street(map,j,Footprint.At(j,cell))>=0){gap=-2;break;}
                    gap=j;
                }
                if(gap==-2)continue;
                var original=gap>=0?map[gap]:default;
                if(gap>=0)map[gap]=new Tile{kind=model.kind,design=model.design,level=model.level,metroMask=original.metroMask};
                bool valid=FitsBlock(box,model);
                if(gap>=0)map[gap]=original;
                if(!valid)continue;
                model.homeWalk=0;
                for(int n=1;n<4;n++)model.level=Max(model.level,map[box.Cell(n)].level);
                box.Place(map,box.Address,model);
            }
            for(int i=0;i<Count;i++){
                var model=map[i];
                if(!Zoned(model.kind)||model.lotParent!=0||model.Area!=1||Catalog.Mixed(model))continue;
                uint h=Geo.Hash((uint)i+301);
                if(h%5==0)continue;
                int x=i%N,z=i/N;
                int w=model.kind==Kind.Industry?3:2;
                var b=new Footprint(x,z,w,2);
                if(h%3==0||!FitsBlock(b,model)){
                    bool side=(h&8)!=0;
                    b=new Footprint(x,z,side?1:w,side?2:1);
                    if(!FitsBlock(b,model)){
                        b=new Footprint(x,z,side?2:1,side?1:2);
                        if(!FitsBlock(b,model))continue;
                    }
                }
                model.homeWalk=0;
                for(int n=1;n<b.Area;n++)model.level=Max(model.level,map[b.Cell(n)].level);
                b.Place(map,b.Address,model);
            }
            MeasureStarterFronts(map);
            return map;
        }

        // Redistribute a shared boundary between two ordinary neighbours.
        // The street, taxpayer addresses, outer perimeter and land use stay put.
        static void MeasureStarterFronts(Tile[] map){
            var book=ParcelBook.For(map);
            bool Ordinary(int id){
                var t=map[id];
                return Zoned(t.kind)&&t.Area==1&&t.lotParent==0&&!t.parcel.Active&&!t.wings.Custom&&
                    !t.mapped&&t.homeWalk==0&&t.walkEdges==0&&t.turns==0&&t.level>0&&!Protected(id)&&
                    !Architecture.RegionalHome(t,World)&&!Catalog.Mixed(t)&&!Curves.Reserved(map,id);
            }
            void Set(int id,CurveParcel p,bool infill=false){
                var t=map[id];
                p.Assign(id);
                int floors=Clamp(Architecture.Storeys(t),1,20);
                // Deep blocks and corner shops have room for occupied upper floors.
                if(infill&&t.kind!=Kind.Industry&&t.design!=1)
                    floors=Max(floors,p.fit.area>=500?4:3);
                t.rules=LotRules.Preset(floors<3?1:floors<8?2:3);
                t.rules.minFloors=(byte)Max(1,floors-t.level+1);
                t.rules.maxFloors=(byte)Min(24,t.rules.minFloors+4);
                t=p.Plan(t);t.rules.SetHeight(ref t.wings,t.level);
                map[id]=t;book.Add(map,p);
            }
            for(int i=0;i<Count;i++){
                if(!Ordinary(i))continue;
                int street=HomeFronts.Street(map,i,Footprint.At(i,map[i]));
                if(street<0||Curves.Curved(map[street])||map[street].land!=Land.Plain)continue;
                var normal=new Vector2Int(i%N-street%N,i/N-street/N);
                var along=new Vector2Int(Abs(normal.y),Abs(normal.x));
                if(!Inside(i%N+along.x,i/N+along.y))continue;
                int step=along.x+N*along.y,j=i+step;
                if(!Ordinary(j)||map[j].kind!=map[i].kind||map[street+step].kind!=Kind.Road||
                   Curves.Curved(map[street+step])||map[street+step].land!=Land.Plain)continue;
                int split=13+(int)(Geo.Hash((uint)i)%3);
                if((i&2)==0)split=32-split;
                var start=new Vector2Int(i%N,i/N)*Size-(along+normal)*8;
                var a=CurveParcel.Rectangle(start,along,normal,split,16,street);
                var b=CurveParcel.Rectangle(start+along*split,along,normal,32-split,16,street+step);
                if(a.SurveyShape()!=null||b.SurveyShape()!=null)continue;
                Set(i,a);Set(j,b);
            }
            // Reuse established addresses. A corner lot surrenders a small
            // triangle to the pavement wherever a second street meets it.
            for(int i=0;i<Count;i++){
                var t=map[i];
                if(!Zoned(t.kind)||t.lotParent!=0||t.mapped||t.parcel.Active||t.wings.Custom||
                   t.homeWalk!=0||t.walkEdges!=0||t.turns!=0||t.level==0||Protected(i)||Architecture.RegionalHome(t,World)||
                   t.land!=Land.Plain||Curves.Reserved(map,i))continue;
                var box=Footprint.At(i,t);
                int road=HomeFronts.Street(map,i,box);
                if(road<0||Curves.Curved(map[road]))continue;
                var back=road/N<box.Z?Vector2Int.up:road/N>box.North?Vector2Int.down:
                         road%N<box.X?Vector2Int.right:Vector2Int.left;
                var side=new Vector2Int(back.y,-back.x);
                int width=(back.x==0?box.Width:box.Depth)*Size;
                int depth=(back.x==0?box.Depth:box.Width)*Size;
                var origin=new Vector2Int((box.X+box.Right)*8,(box.Z+box.North)*8)-side*(width/2)-back*(depth/2);
                var end=origin+side*width;
                bool Street(Vector2Int v)=>At(map,v.x/Size,v.y/Size)==Kind.Road;
                bool left=Street(origin+(back-side)*8),right=Street(end+(back+side)*8);
                // Keep catalogue houses and factories on ordinary rectangular sites.
                if(!left&&!right&&(depth<24||width<24)&&(t.kind==Kind.Industry||
                   Architecture.Storeys(t)<=2||Geo.Hash((uint)i)%4!=0))continue;
                var p=CurveParcel.Rectangle(origin,side,back,width,depth,road);
                if(left||right){
                    int cut=Min(width-12,3+(int)(Geo.Hash((uint)i)%3));
                    if(left&&right)cut=Min(cut,(width-12)/2);
                    var ring=new System.Collections.Generic.List<Vector2Int>{
                        (origin+side*(left?cut:0))*100,(end-side*(right?cut:0))*100};
                    if(right)ring.Add((end+back*cut)*100);
                    ring.Add(p.ring[2]);ring.Add(p.ring[3]);
                    if(left)ring.Add((origin+back*cut)*100);
                    p.streetLot=false;p.ring=ring.ToArray();
                }
                if(p.SurveyShape()!=null||!p.cells.Contains(i)||!Curves.AttachShape(map,p)||Curves.Curved(map[p.street]))continue;
                bool clear=true;
                foreach(int cell in p.cells)if(!box.Contains(cell)||book.Occupied(cell))clear=false;
                if(!clear)continue;
                for(int n=0;n<box.Area;n++){
                    int j=box.Cell(n);
                    if(j!=i)map[j]=new Tile{land=map[j].land,metroMask=map[j].metroMask};
                }
                Set(i,p,true);
            }
        }
    }
}
