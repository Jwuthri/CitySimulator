using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static Haven.Geo;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    // All permanent street furniture, buildings and landscapes are combined by district.
    public sealed partial class HarborView : IDisposable
    {
        const int Block=4, Across=N/Block, Chunks=Across*Across;
        readonly GameObject root=new GameObject("Bay");
        public readonly Material material=new Material(Resources.Load<Shader>("District")) { enableInstancing=true };
        readonly Material water=new Material(Resources.Load<Shader>("Tidal"));
        Material sky;
        readonly Mesh[] blocks=new Mesh[Chunks], alternate=new Mesh[Chunks];
        readonly MeshFilter[] filters=new MeshFilter[Chunks];
        readonly int[] signatures=new int[Count];
        const int TerrainSteps=64;
        const int FieldSize=(N+64)*2+1, WaterStride=N+66;
        readonly int[] wetCells=new int[WaterStride*WaterStride];
        readonly RegionView region;
        readonly bool[] dirty=new bool[Chunks], coarse=new bool[Chunks];
        readonly int[] cached=new int[Count];
        readonly List<Mesh> statics=new List<Mesh>();
        readonly Geo scratch=new Geo();
        Tile[] map;
        public readonly float[] heights=new float[Count];
        Texture2D coast;
        public readonly Texture2D overlay=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        readonly Texture2D streets=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        readonly Color32[] lanterns=new Color32[Count];
        readonly Camera mirror;
        readonly RenderTexture reflections;
        readonly Light sun;
        // Forward screen-space shadows can force a depth prepass even when
        // the camera no longer requests one. Preserve the lighting setting
        // when the map returns from the empty one-metre shadow range.
        LightShadows? priorSunShadows;
        internal void OverviewShadows(bool far){
            if(far&&QualitySettings.shadowDistance<=1){
                if(priorSunShadows.HasValue)return;
                priorSunShadows=sun.shadows;
                sun.shadows=LightShadows.None;
            }else if(priorSunShadows.HasValue){
                sun.shadows=priorSunShadows.Value;
                priorSunShadows=null;
            }
        }
        readonly Camera cam;
        readonly List<Matrix4x4> turbines=new List<Matrix4x4>();
        Mesh blades;
        float phase, fairPhase;
        Vector3 previousEye,mirrorEye;
        Quaternion mirrorRotation;
        float mirrorFov,mirrorAspect;
        bool pending=true,previousQuality;
        float lastMirror=-1,mirrorNight=-1,mirrorDusk=-1;
        public readonly Fair fair=new Fair();
        public bool quality=true;
        // Only the detailed blocks need the surface shader. The pilot switch
        // preserves the original four-chunk assignment for comparison flights.
        readonly Material urbanSurfaces;
        readonly bool pilotOnly;
        Material BlockMaterial(int i,bool low){
            if(!urbanSurfaces)return material;
            if(!pilotOnly)return low ? material : urbanSurfaces;
            int x=i%Across,z=i/Across;
            return x*Block/8>=12 && x*Block/8<=13 && z*Block/8>=9 && z*Block/8<=10 ? urbanSurfaces : material;
        }

        public HarborView(Tile[] tiles, Camera camera,bool textured=true,bool detailedSurfaces=true,bool pilotOnly=false)
        {
            map=tiles; cam=camera;earth=EarthField.For(tiles);
            this.pilotOnly=pilotOnly;
            if(!RealRegion.Active&&!CityRendering.PriorEastFrame){
                material.EnableKeyword("HAVEN_GRID");
                water.EnableKeyword("HAVEN_GRID");
            }
            if(detailedSurfaces){
                urbanSurfaces=new Material(material);
                urbanSurfaces.EnableKeyword("URBAN_SURFACES");
                urbanSurfaces.SetTexture("_LawnMap",Resources.Load<Texture2D>("GardenGrass"));
                urbanSurfaces.SetTexture("_Asphalt",Resources.Load<Texture2D>("Eastbank/asphalt_02"));
                urbanSurfaces.SetTexture("_Aggregate",Resources.Load<Texture2D>("Eastbank/asphalt_04"));
                urbanSurfaces.SetTexture("_Pavers",Resources.Load<Texture2D>("Eastbank/concrete_pavement_02"));
                urbanSurfaces.SetTexture("_Concrete",Resources.Load<Texture2D>("Eastbank/concrete_wall_004"));
                urbanSurfaces.SetTexture("_Brick",Resources.Load<Texture2D>("Eastbank/red_brick_03"));
            }
            // Shared by mapped streets, generated blocks and garden meshes.
            Shader.SetGlobalTexture("_AggregateSlope",Resources.Load<Texture2D>("AggregateSlope"));
            Shader.SetGlobalTexture("_PaverSlope",Resources.Load<Texture2D>("PaverSlope"));
            Shader.SetGlobalTexture("_MeadowSlope",Resources.Load<Texture2D>("MeadowSlope"));
            sun=Node("Sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.shadowStrength=.91f;
            sun.shadowBias=.108f;
            sun.shadowNormalBias=.20f;
            sun.shadows=LightShadows.Soft;
            sun.shadowCustomResolution=4096;
            sun.renderMode=LightRenderMode.ForcePixel;
            RenderSettings.sun=sun;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowProjection=ShadowProjection.CloseFit;
            QualitySettings.shadowCascades=4;
            QualitySettings.shadowCascade4Split=new Vector3(.18f,.36f,.65f);
            QualitySettings.shadowResolution=ShadowResolution.VeryHigh;
            QualitySettings.pixelLightCount=1;
            cam.depthTextureMode=DepthTextureMode.Depth;
            sky=new Material(Resources.Load<Shader>("MaritimeSky"));
            RenderSettings.skybox=sky;
            cam.clearFlags=CameraClearFlags.Skybox;
            cam.allowHDR=false;
            mirror=Node("Reflection").AddComponent<Camera>();mirror.enabled=false;
            reflections=new RenderTexture(800,450,16,RenderTextureFormat.ARGB32);
            water.SetTexture("_Mirror",reflections);
            Shader.SetGlobalFloat("_Lots",N);Shader.SetGlobalTexture("_Overlay",overlay);
            if(textured)InitPlanting();
            if(!CityRendering.Reference)water.EnableKeyword("UNCUT_WATER");
            Terrain();
            if(earth.grades.Count>0)Regrade(earth.grades.Keys);
            DrawRunoff();
            scratch.Clear();
            Architecture.Rotor(scratch);
            blades=scratch.Bake();statics.Add(blades);
            if(RealRegion.Active)region=new RegionView(root.transform,map,material,heights,urbanSurfaces,foliage);
            if(!CityRendering.Reference&&region==null&&!pilotOnly){
                int budget=RegionView.CacheLimit();
                streetGroups=new CityBlocks(root.transform,Across,budget/2,blocks,filters,material,coarse);
                if(plants!=null)treeGroups=new CityBlocks(root.transform,Across,budget/4,plantMeshes,plantFilters,foliage,coarse,true);
            }
            Changed(true);
        }
        GameObject Node(string name){
            var go=new GameObject(name);
            go.transform.SetParent(root.transform,false);
            return go;
        }
        GameObject Materialize(Mesh m, Material mat, string name){
            var go=Node(name);
            go.AddComponent<MeshFilter>().sharedMesh=m;
            go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return go;
        }
        void Terrain()
        {
            int resolution=RealRegion.Active?RegionalBanks.Width:FieldSize;
            coast=new Texture2D(resolution,resolution,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
            if(RealRegion.Active)MappedTerrain(RealRegion.Current);
            else ScenarioTerrain();
            // Summed areas allow an exact, constant-cost "all dry" check over
            // any rectangle. One wet sample is enough to keep reflections on.
            for(int z=1;z<WaterStride;z++)for(int x=1;x<WaterStride;x++){
                int p=x+z*WaterStride;
                wetCells[p]+=wetCells[p-1]+wetCells[p-WaterStride]-wetCells[p-WaterStride-1];
            }
            var geo=new Geo{origin=new Vector3(N*8,SeaLevel,N*8)};
            geo.Quad(new Vector3(-11500,0,-11500),new Vector3(-11500,0,11500),new Vector3(11500,0,11500),new Vector3(11500,0,-11500),C(0xffffff));
            if(RealRegion.Active)banks.Inland(geo);
            Mesh sea=geo.Bake();statics.Add(sea);
            var go=Materialize(sea,water,"Estuary");go.layer=4;
            go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        }

        void ScenarioTerrain()
        {
            // The sea shader and the indexed ground mesh share one shoreline sample field.
            // Patches share positions on their borders, including across map quadrants.
            const int dim=FieldSize;
            var depths=new byte[dim*dim];
            var shore=new float[dim*dim];
            var elevations=new float[dim*dim];
            System.Threading.Tasks.Parallel.For(0,dim,j=>{
                for(int i=0;i<dim;i++){
                    int p=i+dim*j;
                    float s=Bay.Shore(i/2f-32,j/2f-32);
                    elevations[p]=Bay.Height(i/2f-32,j/2f-32,s);
                    shore[p]=s;depths[p]=(byte)(255*Clamp01((2.31f-s)/11));
                }
            });
            coast.SetPixelData(depths,0);coast.Apply(false,true);water.SetTexture("_Coast",coast);
            const int steps=TerrainSteps,stride=steps+1;
            Vector3[] verts=new Vector3[stride*stride];
            Color32[] colors=new Color32[verts.Length];
            var normals=new Vector3[verts.Length];
            int[] tris=new int[steps*steps*6];
            for(int z=-32;z<N+32;z+=32)for(int x=-32;x<N+32;x+=32){
                int count=0;
                for(int j=0;j<=steps;j++)for(int i=0;i<=steps;i++){
                    int a=(x+32)*2+i,b=(z+32)*2+j;
                    float u=a/2f-32,v=b/2f-32;
                    int index=a+b*dim;
                    float s=shore[index],y=elevations[index];
                    int h=i+stride*j;
                    verts[h]=new Vector3(u*16,y-.035f,v*16);
                    if(verts[h].y<=SeaLevel)wetCells[a/2+1+(b/2+1)*WaterStride]=1;
                    var normal=LandscapeDetail.Normal(a>0?elevations[index-1]:y,a<dim-1?elevations[index+1]:y,
                        b>0?elevations[index-dim]:y,b<dim-1?elevations[index+dim]:y);
                    normals[h]=normal;
                    colors[h]=LandscapeDetail.Soil(u,v,s,y,normal);
                    if(i==0||j==0)continue;
                    int p=h-stride-1,q=h-1,d=h-stride;
                    if(verts[p].y<-2 && verts[q].y<-2 && y<-2 && verts[d].y<-2)continue;
                    tris[count++]=p;tris[count++]=q;tris[count++]=h;
                    tris[count++]=p;tris[count++]=h;tris[count++]=d;
                }
                if(count>0){
                    var ground=new Mesh{name="Coastline"};statics.Add(ground);
                    ground.vertices=verts;ground.colors32=colors;
                    ground.SetTriangles(tris,0,count,0);
                    ground.normals=normals;
                    var mr=Materialize(ground,turf?turf:material,"Meadow").GetComponent<MeshRenderer>();
                    mr.shadowCastingMode=ShadowCastingMode.Off;
                    if(x>=0&&z>=0&&x<N&&z<N)landPatches[new Vector2Int(x/32,z/32)]=ground;
                    else ground.UploadMeshData(true);
                }
            }
        }

        readonly bool[] immediate=new bool[Chunks];
        int dirtyBlocks;
        bool stagingObsolete;
        void InvalidateBlock(int i,bool edit=true){
            if(!dirty[i])dirtyBlocks++;
            dirty[i]=true;
            immediate[i]|=edit;
            if(i==staging)stagingObsolete=true;
            pending=true;
        }

        internal CitySim staffReports;
        // Roads keep their lamp pixels. For buildings the blue channel stays zero.
        // Alpha = 1 + 32 * use + occupancy. Zero alpha keeps specialist art intact.
        internal static Color32 WindowLight(in Tile t,in Operations shift){
            if(!Architecture.StreetKit||t.mapped||t.build!=0||t.lotParent!=0||t.kind<Kind.Homes||
               Architecture.RegionalHome(t,Bay.World)||Catalog.Venue(t)||t.kind==Kind.Park||
               t.kind==Kind.Parking||Zoned(t.kind)&&t.level<=0)return default;
            int use=t.kind switch{
                Kind.Homes=>Catalog.Mixed(t)?7:0,Kind.Shops=>Catalog.Office(t)?2:1,Kind.Offices=>2,
                Kind.Industry=>3,Kind.School=>4,Kind.Clinic=>5,_=>6
            };
            int present=t.kind==Kind.Homes?t.people:Max(0,Catalog.FilledJobs(t)-shift.Crew.Absent);
            int capacity=t.kind==Kind.Homes?Catalog.Capacity(t):Catalog.JobCapacity(t);
            int lit=t.power&&present>0&&(t.kind==Kind.Homes||!shift.Bankrupt)?Clamp(1+30*present/Max(1,capacity),1,31):0;
            // Keep code 255 as the largest representable value.
            if(use==7)lit=Min(lit,30);
            byte first=shift.firstShift,last=shift.lastShift;
            if(use==5){
                first=(byte)((shift.Crew.Night>0?1:0)|(shift.Crew.Day>0?2:0)|(shift.Crew.Evening>0?4:0));
                last=0;
            }
            // Building-only blue codes 1–40 give the last occupied floor.
            // Road lamps use 48, 105 and 255. Keep opening hours intact.
            int cutoff=0;
            if(t.condition.closed>0&&!Viability.Protected(t)){
                int full=Max(1,Catalog.PhysicalCapacity(t));
                cutoff=Clamp(RoundToInt(Architecture.Storeys(t)*(1f-t.condition.closed/(float)full)),1,40);
            }
            return new Color32(first,last,(byte)cutoff,(byte)(1+32*use+lit));
        }

        internal int FootprintRevision { get; private set; }
        internal void DirtyParcels(IList<CurveParcel> parcels){
            FootprintRevision++;
            if(parcels==null)return;
            foreach(var p in parcels)foreach(int cell in p.cells)InvalidateBlock(BlockId(cell));
            lastMirror=-1;
        }

        // During passive replay the old meshes stay visible. Inspect changed
        // buildings in bounded batches before the first morning render. A
        // click or synchronous refresh drains the unscanned suffix in Changed.
        struct LotScan {
            internal int next,revision;
            internal bool roads,energy,gardens,lights;
        }
        LotScan morning;
        internal bool PrepareMorningLots(CitySim daily,double until){
            if(morning.next==0)morning.revision=daily.Revision;
            int count=daily.BuildingCount;
            while(morning.next<count){
                if(Time.realtimeSinceStartupAsDouble>=until)return false;
                int end=Min(count,morning.next+512);
                ScanLots(false,daily,null,morning.next,end,ref morning.roads,ref morning.energy,ref morning.gardens,ref morning.lights);
                morning.next=end;
            }
            return true;
        }

        void ScanLots(bool all,CitySim daily,IReadOnlyList<int> lots,int begin,int end,
            ref bool roads,ref bool energy,ref bool gardens,ref bool roomLights){
            bool edit=daily==null&&lots==null;
            for(int active=begin;active<end;active++){
                int i=lots!=null?lots[active]:daily==null?active:daily.BuildingId(active);
                if(lots!=null)spans.Remove(i);
                ref var t=ref map[i];
                if(daily==null&&t.raised.Active&&t.spanRoot==i+1)spans.Add(i);
                FinishAge(i,t);
                if(t.kind!=Kind.Road){
                    var shift=staffReports!=null&&t.lotParent==0&&!t.mapped&&
                        (t.kind>=Kind.Shops||Catalog.Mixed(t))?staffReports.Report(i):default;
                    var usage=WindowLight(in t,in shift);
                    var old=lanterns[i];
                    if(old.a!=usage.a||old.r!=usage.r||old.g!=usage.g||old.b!=usage.b){
                        lanterns[i]=usage;
                        roomLights=true;
                    }
                }
                if(region!=null&&daily==null){
                    var clear=RealRegion.Current.metroClearance;
                    bool reserved=(t.metroWorks&48)!=0;
                    if(clear[i]!=reserved){
                        clear[i]=reserved;
                        region.Invalidate(i);
                    }
                }
                if(region!=null && t.mapped){
                    if(cached[i]<0)continue;
                    if(!all){
                        // Restoring a mapped building may replace a custom lot.
                        region.Invalidate(i);
                        InvalidateBlock(i%N/Block+i/N/Block*Across);
                        pending=true;
                        roads|=cached[i]/16==(int)Kind.Road;
                        energy|=cached[i]/16==(int)Kind.Power;
                    }
                    heights[i]=RealRegion.Current.heights[i];
                    cached[i]=-1;
                    continue;
                }
                if(cached[i]<0)region.Invalidate(i);
                int code=(int)t.kind*16+t.level;
                int sig=t.busMask | (t.metroStop?1<<24:0) | (t.design<<8) | (t.income<<12) | (t.build<<16);
                if(t.kind==Kind.Road)sig^=(Streets.Driveways(map,i%N,i/N)<<27)^
                    unchecked(t.noTurns*7919)^(t.submergedRoad?0x5be031:0);
                if(t.kind==Kind.Road)sig^=(t.Median<<22) | (t.turns<<16) | ((t.layout&3)<<20) | ((t.layout>>2)<<25);
                if(t.kind==Kind.Road)unchecked{sig^=t.lanes*61987^(int)(t.furniture*2654435761u);}
                // Choosing explicit controls can move the boundary of a shared junction.
                if(t.kind==Kind.Road&&(t.junction!=0||t.protectedLeft!=0||t.adaptiveSignal))sig^=0x4318c2a7;
                if(t.lotParent!=0)sig=~t.lotParent;
                else if(t.kind>=Kind.Homes){
                    sig|=t.Width | t.Depth<<3 | t.layout<<6 | t.turns<<10 | t.quality<<14 | t.west<<25 | t.south<<28;
                    if(t.district.Active)sig^=HashCode.Combine(t.district.style,t.district.shops,t.district.continuous,t.district.basement,t.district.setback);
                    sig^=t.wings.Key ^ t.decks*37651 ^ t.style.Key*71237;
                }
                if(t.curveTo>0)unchecked{sig^=t.curveA*73856093^t.curveC*19349663^t.curveB*83492791^int.MinValue;}
                unchecked{sig^=t.spanRoot*17291^t.loadingMate*7171^t.loadingStart*3181^t.loadingEnd*619;}
                if(t.slip!=0)sig^=t.slip*853741;
                if(t.roundabout)sig^=0x18ef1974;
                sig^=t.walkEdges*7919;
                if(t.kind==Kind.Empty)sig^=(int)t.groundPlants;
                sig^=unchecked(t.garden*13579);
                if(Catalog.Independent(t))sig^=0x1F13175;
                if(!t.mapped&&Grid.Zoned(t.kind))sig^=(t.blockWeeks<=-2?(t.people==0?84313:0)^(t.refuse>0?9321:0):0)^t.blockWeeks*45947^Geo.Patina(t)*792491^(t.condition.closed>0?32177:0)^Min(5,t.distress/15)*27691^(t.condition.daysLeft>0||HomeWorks.Contains(i)?0x136852:0);
                if(t.lotParent==0&&StreetCharacter.Local(t))
                    sig^=t.constructionEra*130363^(int)StreetCharacter.Upkeep(t)*63473;
                if(t.brand!=0)sig^=unchecked(t.brand*40503); // A new firm hangs a new sign.
                if(Catalog.Landfill(t))sig^=(t.refuse*5/Catalog.Storage(t))*71513;
                if(code==cached[i]&&sig==signatures[i])continue;
                pending=true;signatures[i]=sig;
                int x=i%N,z=i/N;
                InvalidateBlock(x/Block+z/Block*Across,edit);
                // An end gate belongs to both addresses, even across a chunk seam.
                if(cached[i]>=0&&(Grid.Zoned(t.kind)||Grid.Zoned((Kind)(cached[i]/16)))){
                    if(x%Block==0&&x>0)InvalidateBlock(BlockId(i-1),edit);
                    if(x%Block==Block-1&&x<N-1)InvalidateBlock(BlockId(i+1),edit);
                    if(z%Block==0&&z>0)InvalidateBlock(BlockId(i-N),edit);
                    if(z%Block==Block-1&&z<N-1)InvalidateBlock(BlockId(i+N),edit);
                }
                if(t.kind==Kind.Road||cached[i]/16==(int)Kind.Road){
                    roads=true;
                    for(int j=Max(0,z-2);j<=Min(N-1,z+2);j+=1)
                        for(int k=Max(0,x-2);k<=Min(N-1,x+2);k++){
                            int root=Footprint.Owner(map,Index(k,j));
                            InvalidateBlock(k/Block+j/Block*Across,lots==null);
                            InvalidateBlock(BlockId(root),lots==null);
                        }
                }
                if(t.kind==Kind.Power||cached[i]/16==(int)Kind.Power)energy=true;
                if(t.kind==Kind.Park||cached[i]/16==(int)Kind.Park)gardens=true;
                cached[i]=code;
            }
        }

        public void Changed(bool all=false,CitySim daily=null,IReadOnlyList<int> lots=null)
        {
            FootprintRevision++;
            if(all)for(int i=0;i<Chunks;i++)InvalidateBlock(i);
            bool roads=all,energy=all,gardens=all,roomLights=false;
            // Edits scan all parcels to detect demolition. A daily update can
            // only change an existing structure, including construction sites.
            // Rewinding names the lots itself.
            int n=lots!=null?lots.Count:daily==null?Count:daily.BuildingCount;
            bool edit=daily==null&&lots==null;
            if(edit)spans.Clear();
            int first=0;
            if(daily!=null&&!all&&lots==null&&morning.next>0&&morning.revision==daily.Revision){
                first=morning.next;roads=morning.roads;energy=morning.energy;
                gardens=morning.gardens;roomLights=morning.lights;
            }
            morning=default;
            ScanLots(all,daily,lots,first,n,ref roads,ref energy,ref gardens,ref roomLights);
            if(daily!=null)MidnightProbe.Mark("facades");
            if(gardens&&region==null){
                fair.Update(map);
                for(int i=0;i<Count;i++)if(map[i].kind==Kind.Park)InvalidateBlock((i%N)/Block+(i/N)/Block*Across,edit);
            }
            if(roads){
                haulRevision++;
                for(int i=0;i<Count;i++){
                    if(map[i].kind!=Kind.Road)continue;
                    int mask=Streets.Links(map,i%N,i/N);
                    uint seed=Hash(Hash((uint)i+845));
                    bool straight=mask==5||mask==10;
                    // Store the pavement light position and whether both corners have lamps.
                    Vector2 spot=straight?new Vector2(2.62f,(seed&1)==0?-3.8f:3.8f):new Vector2(4.33f,5.8f);
                    if(mask==10)spot=new Vector2(spot.y,-spot.x);
                    byte brightness=(byte)(map[i].land==Land.Sea?105:straight&&(seed>>4)%3==0?48:255);
                    if(map[i].furniture!=0)for(int slot=0;slot<8;slot++){
                        if((Pavement.Read(map[i].furniture,slot)&7)!=Streets.Lamps||!Pavement.Free(map,i,map[i],slot)||
                            !Pavement.Position(map,i,map[i],slot,out var p,out _))continue;
                        var offset=p-Grid.Pos(i%N,i/N);
                        spot=Vector2.ClampMagnitude(new Vector2(offset.x,offset.z),7.98f);
                        brightness=255;break;
                    }
                    lanterns[i]=new Color32((byte)(127+spot.x*15.9f),(byte)(127+spot.y*15.9f),brightness,(byte)(Streets.Intersection(mask)?255:0));
                }
            }
            if(daily!=null)MidnightProbe.Mark("streetLights");
            RoadCondition(roads||!roadCondition);
            if(daily!=null)MidnightProbe.Mark("roadWear");
            if(roads||roomLights){
                streets.SetPixels32(lanterns);streets.Apply(false);
                Shader.SetGlobalTexture("_StreetLight",streets);
            }
            if(roads||energy){
                turbines.Clear();
                for(int i=0;i<Count;i++){
                    int x=i%N,z=i/N;
                    if(map[i].mapped)continue;
                    if(map[i].kind==Kind.Road && map[i].land==Land.Sea)
                        InvalidateBlock(x/Block+z/Block*Across,edit);
                    if(map[i].kind==Kind.Power&&!map[i].parcel.Active&&map[i].lotParent==0&&map[i].build==0&&(map[i].design==0||map[i].design==2)){
                        int yaw=LotFacing(i,map[i]);
                        var rot=Quaternion.Euler(0,yaw,0);
                        turbines.Add(Matrix4x4.TRS(Footprint.At(i,map[i]).Center+rot*Architecture.RotorHub(map[i],yaw),rot,Vector3.one));
                    }
                }
            }
        }
        readonly Geo probe=new Geo();

        readonly System.Collections.Generic.HashSet<int> probedParcels=new();
        internal int PickSurface(Ray ray,int ground,ref StreetActor actor,float limit,bool roads=false)
        {
            // Walk grid boundaries front-to-back. Only generate triangles for
            // candidate structures that actually overlap the ray in height.
            // Imported survey footprints can span many lots or overhang a
            // street. Compare their actual geometry with the actor depth
            // before walking the ordinary axis-aligned city parcels.
            lastSurfaceHit=default;
            if(region!=null){
                var hit=new SurfaceHit{lot=-1};
                region.Pick(ray,ref limit,ref hit,roads);
                if(hit.IsBuilding || hit.IsRoad){
                    lastSurfaceHit=hit;
                    ground=hit.lot;
                    actor=default;
                }
            }
            var book=ParcelBook.For(map);
            probedParcels.Clear();
            if((uint)ground<map.Length&&map[ground].parcel.Active)ground=-1;
            Vector3 o=ray.origin,d=ray.direction;
            if(d.y>=-.001f)return ground;
            float stop=Min(limit,(o.y-SeaLevel+1)/-d.y);
            float start=Max(0,(o.y-180)/-d.y);
            var p=ray.GetPoint(start);
            int x=FloorToInt((p.x+8)/16),z=FloorToInt((p.z+8)/16);
            int sx=d.x<0?-1:1,sz=d.z<0?-1:1;
            float dx=16/Max(.000001f,Abs(d.x)),dz=16/Max(.000001f,Abs(d.z));
            float tx=start+Max(0,(x*16+sx*8-p.x)*sx)*dx/16;
            float tz=start+Max(0,(z*16+sz*8-p.z)*sz)*dz/16;
            int lastProbe=-1;
            for(int j=0;j<180&&start<stop;j++){
                float leave=Min(tx,tz);
                if(Inside(x,z)){
                    int cell=Index(x,z);
                    if(map[cell].spanRoot!=0&&o.y+leave*d.y<=17){
                        probe.Clear();
                        if(SpanCell(probe,cell,out int anchor)&&probe.Nearest(ray,ref limit)){
                            lastSurfaceHit=default;ground=anchor;stop=Min(stop,limit);actor=default;
                        }
                    }
                    if(book.At(cell,out var found))foreach(var site in found){
                        int lot=site.address;
                        if(o.y+leave*d.y>Max(heights[lot],4)+.4f||!probedParcels.Add(lot))continue;
                        probe.Clear();probe.low=coarse[BlockId(lot)];
                        probe.origin=site.fit.Center;probe.yaw=site.fit.yaw;
                        if(!DrawStudio(probe,lot))Architecture.Draw(probe,Dressed(map[lot],lot),StyleSeed(lot%N,lot/N),map);
                        if(!probe.Nearest(ray,ref limit))continue;
                        lastSurfaceHit=default;actor=default;ground=lot;stop=Min(stop,limit);
                    }
                    int id=Footprint.Owner(map,cell);var tile=map[id];
                    bool curve=tile.kind==Kind.Road&&Curves.Curved(tile);
                    float height=curve?2:heights[id];
                    if(id!=lastProbe && !tile.parcel.Active && !tile.mapped && height>0 && o.y+leave*d.y<=height+.4f){
                        // A probe tests the whole footprint. Skip subsequent
                        // cells on the same address after missing its geometry.
                        lastProbe=id;
                        bool low=coarse[BlockId(id)];
                        probe.Clear();probe.low=low;probe.origin=Pos(x,z);
                        if(!low)probe.streetLibrary=streetLibrary;
                        if(curve)Streets.Draw(probe,map,x,z);
                        else if(region==null&&Bay.Protected(id)){
                            if(id==WorldCities.Landmark(Bay.World))Landmarks.Draw(probe,Bay.World,id);
                        }else if(fair.Has(id))fair.Draw(probe,id);
                        else{
                            int seed=StyleSeed(id%N,id/N);
                            probe.origin=Footprint.At(id,tile).Center;
                            probe.yaw=LotFacing(id,tile);
                            if(!DrawStudio(probe,id))Architecture.Draw(probe,VisibleDecks(id,tile),seed,map);
                            if(!low&&Architecture.HasDrivewayCar(tile,seed)){
                                var q=Quaternion.Euler(0,probe.yaw,0);
                                probe.parked=new StreetActor{Kind=StreetKind.Parked,Forward=q*Vector3.forward,
                                    Position=Pos(x,z)+q*new Vector3(5.87f,.035f,-5.64f)};
                            }
                        }
                        var parked=probe.parked;
                        if(parked.Kind!=StreetKind.None&&parked.Hit(ray,.04f,out float car)&&car<limit){
                            lastSurfaceHit=default;parked.Tile=id;parked.Key=id;actor=parked;return id;
                        }
                        if(!curve&&probe.Nearest(ray,ref limit)){
                            lastSurfaceHit=default;
                            actor=default;return id;
                        }
                    }
                }
                start=leave;
                if(tx<tz){x+=sx;tx+=dx;}else{z+=sz;tz+=dz;}
            }
            return ground;
        }

        internal int LotFacing(int id,Tile t)=>SiteFacing(map,id,t);
        internal static int SiteFacing(Tile[] map,int id,Tile t){
            if(t.parcel.Active)return t.parcel.yaw;
            int turn=t.turns*90;
            if(t.kind==Kind.Homes&&!t.mapped){
                var box=Footprint.At(id,t);
                int front=HomeFronts.Street(map,id,box);
                if(front<0&&HomeFronts.Rear(t))front=id+2*HomeFronts.Step(t.homeWalk-1,N);
                return front<0?turn:HomeFronts.Yaw(box,front)+turn;
            }
            var b=Footprint.At(id,t);
            for(int k=1;k<=2;k++){
                for(int x=b.X;x<=b.Right;x++)if(At(map,x,b.Z-k)==Kind.Road)return turn;
                for(int z=b.Z;z<=b.North;z++)if(At(map,b.Right+k,z)==Kind.Road)return turn-90;
                for(int z=b.Z;z<=b.North;z++)if(At(map,b.X-k,z)==Kind.Road)return turn+90;
                for(int x=b.X;x<=b.Right;x++)if(At(map,x,b.North+k)==Kind.Road)return turn+180;
            }
            return turn;
        }
        int cutGarage=-1,cutDeck;
        internal void SliceParking(int lot,int floor){
            if(cutGarage==lot && cutDeck==floor)return;
            if(cutGarage>=0)InvalidateBlock(BlockId(cutGarage));
            cutGarage=lot;cutDeck=floor;pending=true;
            if(lot>=0)InvalidateBlock(BlockId(lot));
        }
        Tile VisibleDecks(int id,Tile t){
            if(id==cutGarage && t.kind==Kind.Parking)t.decks=(byte)Min(t.decks,cutDeck+1);
            return Dressed(t,id);
        }

        readonly List<PlantBatch.Placement>[] plantingPlans=
            new List<PlantBatch.Placement>[Chunks];
        // Limit extra meshes for repeatedly visited blocks. Each slot owns
        // at most one alternate and the vegetation belonging to that mesh.
        readonly int[] cacheRing=new int[6144/(Block*Block)],cacheSlot=new int[Chunks];
        int nextCacheSlot,alternateTotal;
        readonly int alternateLimit=RegionView.CacheLimit();
        readonly int[] alternateBytes=new int[Chunks];
        public int BlockCacheHits{get;private set;}
        public float BlockCacheMB=>alternateTotal/1048576f;
        public float BlockCacheLimitMB=>alternateLimit/1048576f;
        void WeighAlternate(int i){
            int size=RegionView.MeshBytes(alternate[i])+RegionView.MeshBytes(sparePlants[i]);
            alternateTotal+=size-alternateBytes[i];alternateBytes[i]=size;
            // A camera reversal can exchange a small proxy for a detailed
            // mesh. Re-account on swaps as well as on initial insertion.
            for(int k=0;k<cacheRing.Length && alternateTotal>alternateLimit;k++){
                int evict=cacheRing[(nextCacheSlot+k)%cacheRing.Length]-1;
                if(evict>=0 && evict!=i)DropAlternate(evict);
            }
            if(alternateTotal>alternateLimit)DropAlternate(i);
        }
        void DropAlternate(int i){
            if(!alternate[i])return;
            alternateTotal-=alternateBytes[i];alternateBytes[i]=0;
            Object.Destroy(alternate[i]);alternate[i]=null;
            if(sparePlants[i]){Object.Destroy(sparePlants[i]);sparePlants[i]=null;}
            if(coarse[i]){plantingPlans[i]=null;streetsByChunk[i]=null;}
            cacheRing[cacheSlot[i]]=0;
        }
        readonly Plane[] motionPlanes=new Plane[6];
        float movingUntil=-1;
        Quaternion previousOrientation;
        bool travelling;
        const int DetailRadius=560;
        // Build one replacement in the reusable scratch buffers. The displayed
        // mesh, material, planting plan and pick heights change together at upload.
        int staging=-1,nextCell,nextSurface;
        byte stagedLod;
        readonly float[] stagedHeights=new float[Block*Block];

        void StartBlock(int i,bool low,byte lod){
            staging=i;stagingObsolete=false;nextCell=nextSurface=0;stagedLod=lod;
            Geo g=scratch;g.Clear();g.low=low;g.animateSite=true;
            stagedModels.Clear();
            if(!low){g.streetLibrary=streetLibrary;g.placements=stagedModels;}
            g.urbanSurfaces=!low && urbanSurfaces && BlockMaterial(i,low)==urbanSurfaces;
            if(plants==null)return;
            plants.Reset();plants.Lod=lod;g.plants=plants;
            plants.capture=low?null:(plantingPlans[i]??=new List<PlantBatch.Placement>(32));
            plants.capture?.Clear();
        }
        void DrawStreet(Geo g,int x,int z,int index){
            int start=g.Count;
            var pack=PackAt(index);
            if(pack?.Streets!=true||!LocalStyle.Street(map[index]))pack=null;
            g.streetDress=pack;
            Streets.Draw(g,map,x,z);
            g.streetDress=null;
            g.MarkRoad(start,index);
            g.RoadFinish(start,pack);
        }
        bool FinishBlock(double deadline){
            int i=staging,x0=i%Across*Block,z0=i/Across*Block;
            Geo g=scratch;
            bool low=g.low;
            byte lod=stagedLod;
            bool timed=!double.IsPositiveInfinity(deadline);
            var parcels=ParcelBook.For(map);
            while(nextCell<Block*Block){
                // Prioritize immediate edits and initial population. Limit the
                // cost of a detail transition even within a single dense block.
                if(timed && nextCell!=0 && Time.realtimeSinceStartupAsDouble>=deadline)return false;
                int cell=nextCell++,x=x0+cell%Block,z=z0+cell/Block;
                stagedHeights[cell]=-1;blockOutlets[cell]=null;stagedMachines[cell]=default;
                int index=Index(x,z);
                ref var t=ref map[index];
                if(t.mapped || temporaryLot>=0 && temporarySite.Contains(index)&&(draftGarden==null||draftGarden.Includes(index)))continue;
                g.origin=Pos(x,z);g.yaw=0;
                if(t.lotParent!=0)continue;
                stagedHeights[cell]=0;
                if(t.spanRoot>0)SpanCell(g,index,out _);
                if(region==null&&Bay.Protected(index)){
                    if(t.kind==Kind.Road)DrawStreet(g,x,z,index);
                    if(index==WorldCities.Landmark(Bay.World)){
                        g.origin=Pos(x,z);g.yaw=0;
                        int start=g.Count;Landmarks.Draw(g,Bay.World,index);
                        stagedHeights[cell]=g.TopSince(start);
                    }
                }
                else if(t.kind==Kind.Road)DrawStreet(g,x,z,index);
                else if(fair.Has(index)){fair.Draw(g,index);stagedHeights[cell]=7;}
                else if(t.kind==Kind.Empty){
                    if(t.walkEdges!=0)HomeFronts.Pave(g,t);
                    else if((region==null||t.groundPlants!=0)&&(!low||t.land!=Land.Sea)&&!parcels.Occupied(index)&&
                            !Curves.Reserved(map,index)&&temporaryOutline?.cells.Contains(index)!=true){
                        if(region==null&&!t.publicPath&&!earth.grades.ContainsKey(index)&&!submerged.Contains(index))Wild(g,x,z,t.land,t.groundPlants);
                        if(t.groundPlants!=0&&!submerged.Contains(index))DrawPlanting(g,index,t.groundPlants);
                    }
                }
                else {
                    g.origin=Footprint.At(index,t).Center;
                    g.yaw=LotFacing(index,t);
                    int start=g.Count;g.exteriorTop=0;
                    var model=VisibleDecks(index,t);
                    if(index==paintedLot)model=model.Finished(previewStyle);
                    else if(streetPaint!=null&&streetPaint.TryGetValue(index,out var sample))model=model.Finished(sample);
                    if(HomeWorks.Contains(index)&&!model.mapped)model.condition.daysLeft=1; // Scaffold.
                    g.openPit=CanOpenPit(index,model);
                    g.shift=null;g.machine=null;g.outlet=null;if(!DrawStudio(g,index))Architecture.Draw(g,model,StyleSeed(x,z),map);blockOutlets[cell]=g.outlet;
                    stagedMachines[cell]=new SiteBatch(g,index,model);
                    g.openPit=false;g.shift=null;g.excavation=null;
                    if(t.benchCut!=0&&!t.mapped&&!t.retainShell&&!t.wings.Custom&&!Architecture.RegionalHome(t,Bay.World)){
                        g.origin=Pos(x,z);g.yaw=LotFacing(index,t);
                        float edge=Min(1.6f,Abs(t.benchCut)*.01f);
                        for(int step=0;step<4;step++){
                            float height=.18f+edge*(step+1)/4;
                            g.Box(-5.85f+step*3.9f,height*.5f,7.68f,3.9f,height,.43f,Geo.C(0x938878));
                            g.Box(-5.85f+step*3.9f,height,7.68f,3.9f,.11f,.55f,Geo.C(0xc2b9a6));
                        }
                    }
                    g.MarkParcel(start,index);
                    stagedHeights[cell]=Max(g.exteriorTop,g.TopSince(start));
                }
            }
            // A dense block can have hundreds of thousands of vertices.
            // Budget the material pass separately and keep the old mesh and
            // pick heights live until there is time to start the upload.
            bool stream=timed&&g.Count>65534;
            if(timed){
                if(g.urbanSurfaces||stream){
                    while(nextSurface<g.Count){
                        if(Time.realtimeSinceStartupAsDouble>=deadline)return false;
                        int end=Min(nextSurface+4096,g.Count);
                        if(g.urbanSurfaces)g.ResolveSurfaces(nextSurface,end);
                        if(stream)g.MeasureBlock(nextSurface,end);
                        nextSurface=end;
                    }
                    g.urbanSurfaces=false;
                }
                if(Time.realtimeSinceStartupAsDouble>=deadline)return false;
            }
            SplitBlock(i);
            staging=-1;
            for(int j=0;j<nextCell;j++){
                int index=Index(x0+j%Block,z0+j/Block);
                CommitSite(index,stagedMachines[j]);
                if(stagedHeights[j]<0)continue;
                heights[index]=stagedHeights[j];
                if(blockOutlets[j].HasValue){
                    int facing=LotFacing(index,map[index]);
                    var spacing=Vector3.right*(2.32f*(map[index].layout==0?1:.8f));
                    equipment[index]=(blockOutlets[j].Value,Quaternion.Euler(0,facing,0)*spacing);
                }else if(equipment.Count!=0)equipment.Remove(index);
                if(map[index].Area<=1)continue;
                var box=Footprint.At(index,map[index]);
                for(int cell=0;cell<box.Area;cell++)if(Footprint.Owner(map,box.Cell(cell))==index)heights[box.Cell(cell)]=heights[index];
            }
            if(excavationPatches.Count!=0)ApplyOpenings();
            if(low!=coarse[i] && urbanSurfaces && !pilotOnly && filters[i])
                filters[i].GetComponent<MeshRenderer>().sharedMaterial=BlockMaterial(i,low);
            if(dirty[i]||low!=coarse[i])DropAlternate(i);
            if(!dirty[i] && low!=coarse[i] && blocks[i] && blocks[i].vertexCount>10000){
                int evicted=cacheRing[nextCacheSlot]-1;
                if(evicted>=0)DropAlternate(evicted);
                cacheSlot[i]=nextCacheSlot;cacheRing[nextCacheSlot]=i+1;
                nextCacheSlot=(nextCacheSlot+1)%cacheRing.Length;
                if(plants!=null)CachePlanting(i);
                alternate[i]=blocks[i];blocks[i]=new Mesh{name="Block "+i};
                filters[i].sharedMesh=blocks[i];
            }
            if(dirty[i]){lastMirror=-1;dirtyBlocks--;}
            if(low!=coarse[i] && streetsByChunk[i]?.Count>0)streetDirty=true;
            immediate[i]=dirty[i]=false;coarse[i]=low;
            if(waiting!=null)waiting[i]=false;
            if(!low)CommitModels(i);
            if(plants!=null){
                if(low&&!alternate[i])plantingPlans[i]=null;
                if(!low)plantingPlans[i]=plants.capture;
                g.plants=null;plants.capture=null;
                UploadPlanting(i,lod);
            }
            if(alternate[i])WeighAlternate(i);
            else if(low)streetsByChunk[i]=null;
            if(g.Count==0&&!blocks[i])return true;
            if(!blocks[i]){
                blocks[i]=new Mesh { name="Block "+i };
                filters[i]=Materialize(blocks[i],BlockMaterial(i,low),"Block "+i).GetComponent<MeshFilter>();
            }
            if(stream){
                if(blocks[i].vertexCount!=0)blocks[i].Clear(false);
                g.PreparedBlock().Write(blocks[i]);
            }
            else g.Write(blocks[i]);
            return true;
        }

        bool NeedsCoarse(int i,Vector3 eye,out float distance){
            distance=(eye-Pos(i%Across*Block+Block/2,i/Across*Block+Block/2)).sqrMagnitude;
            float cutoff=(coarse[i]?495:DetailRadius)*(quality?1:.74f)*SceneDetail.Facades;
            return distance>cutoff*cutoff;
        }

        // Large saves can contain 16,384 blocks. Finish the camera's
        // entire frustum plus a perimeter before releasing the loading screen.
        // Unseen blocks use the normal mesh builder and upload budget.
        readonly List<(float distance,int block)> distant=new();
        bool[] waiting;
        Vector3 lastWarmEye;
        Quaternion lastWarmRotation;
        float lastWarmFov,lastWarmAspect;
        Vector3 BlockCenter(int i)=>Pos(i%Across*Block+Block/2,i/Across*Block+Block/2);
        bool InOpeningView(int i,Vector3 eye){
            var center=BlockCenter(i);
            if((center-eye).sqrMagnitude<850*850)return true;
            // Include tall roofs, broad footprints and space for a camera pan.
            return GeometryUtility.TestPlanesAABB(motionPlanes,new Bounds(center+Vector3.up*180,
                new Vector3(Block*Size+640,560,Block*Size+640)));
        }
        void RememberView(){
            lastWarmEye=cam.transform.position;lastWarmRotation=cam.transform.rotation;
            lastWarmFov=cam.fieldOfView;lastWarmAspect=cam.aspect;
            GeometryUtility.CalculateFrustumPlanes(cam,motionPlanes);
        }
        internal void OpenView(Vector3 focus){
            RememberView();
            waiting=new bool[Chunks];
            for(int i=0;i<Chunks;i++){
                if(InOpeningView(i,lastWarmEye))continue;
                distant.Add(((BlockCenter(i)-focus).sqrMagnitude,i));
                waiting[i]=true;
                InvalidateBlock(i,false);
                immediate[i]=false;
            }
            distant.Sort((a,b)=>b.distance.CompareTo(a.distance));
            Rebuild(true,true);
        }
        // A camera jump or edit takes priority over the original load order.
        void PrioritizeCamera(Vector3 eye,Quaternion rotation){
            if((eye-lastWarmEye).sqrMagnitude<64*64&&Quaternion.Angle(rotation,lastWarmRotation)<2&&
               cam.fieldOfView==lastWarmFov&&cam.aspect==lastWarmAspect)return;
            RememberView();
            foreach(var item in distant)
                if(waiting[item.block]&&InOpeningView(item.block,eye))waiting[item.block]=false;
        }
        internal int PendingViewBlocks=>distant.Count;
        internal void CheckLoadedView(){
            GeometryUtility.CalculateFrustumPlanes(cam,motionPlanes);
            foreach(var item in distant){
                int i=item.block;
                if(dirty[i]&&GeometryUtility.TestPlanesAABB(motionPlanes,new Bounds(BlockCenter(i)+Vector3.up*120,
                    new Vector3(Block*Size+96,320,Block*Size+96))))
                    throw new InvalidOperationException("Visible block missing on load "+i);
            }
        }

        public void Rebuild(bool initial=false)=>Rebuild(initial,false);
        void Rebuild(bool initial,bool opening)
        {
            int budget=initial?Chunks:192/(Block*Block);
            Vector3 eye=cam.transform.position;
            // During a pan keep existing off-screen meshes usable. Finish
            // their detail transitions once movement stops. Edits never wait.
            // Motion is a speed, not a distance per frame. Keep slow wheel
            // gestures and orbiting on the same shadow atlas at 60 and 120 Hz.
            var orientation=cam.transform.rotation;
            float step=Clamp(Time.unscaledDeltaTime,1f/240,.05f)*(travelling?3:9);
            if(!initial&&((eye-previousEye).sqrMagnitude>step*step ||
                Abs(Quaternion.Dot(previousOrientation,orientation))<.999999f))
                movingUntil=Time.unscaledTime+.24f;
            previousOrientation=orientation;
            travelling=!initial&&Time.unscaledTime<movingUntil;
            if(!initial&&!pending&&eye==previousEye&&quality==previousQuality)return;
            if(!initial&&distant.Count!=0)PrioritizeCamera(eye,orientation);
            if(travelling)GeometryUtility.CalculateFrustumPlanes(cam,motionPlanes);
            // Pending off-screen detail changes used to force a complete grid
            // scan on every pan. Search the camera band while in motion, then
            // sweep once on settling. Dirty geometry always gets a full scan.
            bool deferred=travelling;
            int left=0,right=Across-1,first=0,last=Across-1;
            if(!initial&&dirtyBlocks==0&&(!pending||travelling)){
                const int span=Block*Size;
                left=Max(0,FloorToInt((Min(previousEye.x,eye.x)-DetailRadius*SceneDetail.Facades)/span));
                right=Min(right,FloorToInt((Max(previousEye.x,eye.x)+DetailRadius*SceneDetail.Facades)/span));
                first=Max(0,FloorToInt((Min(previousEye.z,eye.z)-DetailRadius*SceneDetail.Facades)/span));
                last=Min(last,FloorToInt((Max(previousEye.z,eye.z)+DetailRadius*SceneDetail.Facades)/span));
            }
            // A city block can contain dozens of furnished high-rises.
            // Spread costly remeshing across frames while moving the camera.
            double deadline=initial?double.PositiveInfinity:Time.realtimeSinceStartupAsDouble+(travelling?.0010:.0015);
            previousQuality=quality;previousEye=eye;
            if(staging>=0){
                if(initial||stagingObsolete||(!dirty[staging]&&scratch.low!=NeedsCoarse(staging,eye,out _))){
                    // A quick wheel reversal can make an in-flight replacement
                    // obsolete. Leave the displayed mesh and pick heights alone.
                    scratch.plants=null;
                    if(!scratch.low&&coarse[staging])plantingPlans[staging]=null;
                    if(plants!=null)plants.capture=null;
                    staging=-1;
                }else{
                    if(!FinishBlock(deadline))return;
                    budget--;
                    if(Time.realtimeSinceStartupAsDouble>=deadline)return;
                }
            }
            for(int row=first;row<=last && budget>0;row++)
            for(int i=row*Across+left;i<=row*Across+right && budget>0;i++){
                if(distant.Count!=0&&waiting[i]&&!immediate[i]&&(opening||!initial))continue;
                if(region!=null&&!dirty[i]&&!blocks[i])continue;
                int x0=i%Across*Block,z0=i/Across*Block;
                bool low=NeedsCoarse(i,eye,out float distance);
                byte lod=PlantLevel(i,distance,low);
                bool change=plants!=null && lod!=levels[i];
                if(!dirty[i] && low==coarse[i] && !change)continue;
                if(travelling&&!dirty[i]&&blocks[i]&&
                    !GeometryUtility.TestPlanesAABB(motionPlanes,new Bounds(Pos(x0+Block/2,z0+Block/2)+Vector3.up*48,new Vector3(Block*Size+56,176,Block*Size+56)))){
                    deferred=true;continue;
                }
                if(!dirty[i]&&!low&&!coarse[i]&&change&&plantingPlans[i]!=null){
                    plants.Replay(scratch,plantingPlans[i],lod);
                    UploadPlanting(i,lod);
                    budget--;
                    if(!initial&&Time.realtimeSinceStartupAsDouble>=deadline)budget=0;
                    continue;
                }
                // Reuse the other detail level for urban blocks when the camera swings back.
                if(!dirty[i] && low!=coarse[i] && alternate[i] && (plants==null || savedLevels[i]==lod || !low&&plantingPlans[i]!=null)){
                    if(low!=coarse[i] && urbanSurfaces && !pilotOnly && filters[i])
                        filters[i].GetComponent<MeshRenderer>().sharedMaterial=BlockMaterial(i,low);
                    if(plants!=null)SwapPlanting(i);
                    var swap=blocks[i];blocks[i]=alternate[i];alternate[i]=swap;
                    if(streetsByChunk[i]?.Count>0)streetDirty=true;
                    SplitBlock(i);
                    filters[i].sharedMesh=blocks[i];coarse[i]=low;
                    BlockCacheHits++;WeighAlternate(i);
                    // A quick sweep can restore dozens of cached meshes.
                    // Include swaps in the upload deadline even without a
                    // vegetation rebuild. Any skipped plant LOD is revisited.
                    if(!initial&&Time.realtimeSinceStartupAsDouble>=deadline){pending=true;return;}
                    if(plants!=null&&levels[i]!=lod){
                        plants.Replay(scratch,plantingPlans[i],lod);
                        UploadPlanting(i,lod);
                        budget--;
                        if(!initial&&Time.realtimeSinceStartupAsDouble>=deadline)budget=0;
                    }
                    continue;
                }
                StartBlock(i,low,lod);
                if(!FinishBlock(immediate[i]?double.PositiveInfinity:deadline)){pending=true;return;}
                budget--;
                if(!initial&&Time.realtimeSinceStartupAsDouble>=deadline)budget=0;
            }
            // FinishBlock may yield partway through a dense mesh. Keep it
            // queued until the complete block has actually been uploaded.
            while(!opening&&distant.Count>0&&budget>0&&Time.realtimeSinceStartupAsDouble<deadline){
                int lastIndex=distant.Count-1,i=distant[lastIndex].block;
                if(dirty[i]){
                    bool low=NeedsCoarse(i,eye,out float distance);
                    StartBlock(i,low,PlantLevel(i,distance,low));
                    if(!FinishBlock(deadline)){pending=true;return;}
                    budget--;
                }
                waiting[i]=false;
                distant.RemoveAt(lastIndex);
            }
            if(!travelling)JoinBlocks(initial);
            pending=deferred||budget==0||distant.Count!=0||streetGroups?.Pending==true||treeGroups?.Pending==true;
        }
        void Wild(Geo g,int x,int z,Land land,uint overrides)
        {
            bool coast=land==Land.Sea;
            if(coast && Bay.Shore(x,z)<.18f)return;
            uint seed=Hash((uint)(StyleSeed(x,z)+823));
            int trees=LandscapeDetail.Stand(x,z,land,seed);
            int visible=g.low?Min(2,trees):trees;
            for(int j=0;j<visible;j++){
                uint s=Hash(seed+(uint)j*17);
                var offset=LandscapeDetail.Offset(trees,j,seed,s);
                float u=offset.x,v=offset.y;
                if(overrides!=0&&LandscapeDetail.Overridden(overrides,u,v))continue;
                float shore=Bay.Shore(x+u,z+v);
                if(shore<.47f)continue;
                float h=Bay.Height(x+u,z+v,shore)+earth.Offset(x+u,z+v);
                if(LandscapeDetail.AboveTreeLine(h,s))continue;
                var p=new Vector3(16*u,h-.072f,16*v);
                if(coast){
                    if(shore<.76f || (s&3)==1)continue;
                    // Leave the sandy strip open below the dune grass.
                    MappedArt.Tuft(g,p,.54f+(s%9)*.045f,s,false);
                    if(shore>1 && (s&1)==0)
                        g.Blob(p+Vector3.up*.35f,new Vector3(1.22f,.61f,.9f),C(0x799552),s);
                    continue;
                }
                var site=land==Land.Ridge?PlantingSite.Ridge:shore<2.4f?PlantingSite.Waterfront:PlantingSite.Woodland;
                float height=(site==PlantingSite.Waterfront?4.25f:5.4f)+(s%310)*.02f;
                MappedArt.Plant(g,p-Vector3.up*Clamp(h,0,.9f),height,s,site);
                if(!g.low && h==0 && s%3==0){
                    var shrub=p+new Vector3(1.17f,.42f,-.27f);
                    g.Blob(shrub,new Vector3(1.18f,.634f,1.03f),C(0x578244),s);
                    MappedArt.Tuft(g,p+new Vector3(.85f,0,.64f),.65f,s,false);
                }
            }
            if(!g.low && land==Land.Plain && (seed%4)==0){
                var c=new Vector3((seed%97)*.11f-5,-.045f,((seed>>10)%91)*.11f-5);
                for(int i=0;i<5;i++){
                    uint r=Hash(seed+(uint)i);
                    var p=c+new Vector3(i*.625f-1.25f,0,(r%24)*.057f-.63f);
                    MappedArt.Tuft(g,p,.33f+(r%7)*.042f,r,(r&3)==1);
                }
            }
        }

        // A tilted viewport projects to a trapezoid on the water. A single
        // axis-aligned box can include whole rivers behind the camera. Test
        // small patches against the existing summed-area table instead.
        // For a downward frustum every patch lies inside its four corners.
        readonly Vector3[] waterCorners=new Vector3[4];
        readonly Vector3[] waterRow=new Vector3[5];
        internal int MirrorPasses {get;private set;}
        internal int DryCorners {get;private set;}
        bool WaterInView()
        {
            float xmin=float.MaxValue,zmin=xmin,xmax=float.MinValue,zmax=xmax;
            for(int i=0;i<4;i++){
                var ray=cam.ViewportPointToRay(new Vector3(i&1,i>>1,0));
                if(ray.direction.y>=-.001f||ray.origin.y<=SeaLevel-CityGrade.Datum)return true;
                Vector3 p=ray.GetPoint((SeaLevel-CityGrade.Datum-ray.origin.y)/ray.direction.y);
                waterCorners[i]=p;
                xmin=Min(xmin,p.x);xmax=Max(xmax,p.x);zmin=Min(zmin,p.z);zmax=Max(zmax,p.z);
            }
            if(!WetRectangle(xmin,zmin,xmax,zmax))return false;
            for(int y=0;y<=4;y++){
                Vector3 a=Vector3.LerpUnclamped(waterCorners[0],waterCorners[2],y*.25f);
                Vector3 b=Vector3.LerpUnclamped(waterCorners[1],waterCorners[3],y*.25f);
                Vector3 prev=default;
                for(int x=0;x<=4;x++){
                    var old=waterRow[x];
                    var q=Vector3.LerpUnclamped(a,b,x*.25f);
                    if(y>0&&x>0){
                        var left=waterRow[x-1];
                        var lo=Vector3.Min(Vector3.Min(old,prev),Vector3.Min(q,left));
                        var hi=Vector3.Max(Vector3.Max(old,prev),Vector3.Max(q,left));
                        if(WetRectangle(lo.x,lo.z,hi.x,hi.z))return true;
                    }
                    prev=old;waterRow[x]=q;
                }
            }
            DryCorners++;
            return false;
        }

        bool WetRectangle(float xmin,float zmin,float xmax,float zmax){
            if(region!=null&&(xmin<-6||zmin<-6||xmax>N*Size-10||zmax>N*Size-10))return true;
            int x0=FloorToInt(xmin/16)+31,z0=FloorToInt(zmin/16)+31;
            int x1=FloorToInt(xmax/16)+34,z1=FloorToInt(zmax/16)+34;
            if(x0<0||z0<0||x1>=WaterStride||z1>=WaterStride)return true;
            int a=z0*WaterStride,b=z1*WaterStride;
            return wetCells[b+x1]-wetCells[b+x0]-wetCells[a+x1]+wetCells[a+x0]>0;
        }

        // Only reflected rays passing through the sea can contribute to the
        // water. Bound their slope using the largest known dry square around
        // the camera. The wet-cell index covers both scenarios and real maps.
        Matrix4x4 ReflectionCull(){
            float height=mirrorEye.y-SeaLevel+CityGrade.Datum;
            var basis=cam.transform;
            float up=basis.up.y;
            if(height<=0 || up<.1f || cam.orthographic)return mirror.projectionMatrix;

            float dry=0;
            for(int r=16;r<=512;r*=2){
                if(WetRectangle(mirrorEye.x-r,mirrorEye.z-r,mirrorEye.x+r,mirrorEye.z+r))break;
                dry=r;
            }
            // A ray at unit forward depth has length at most corner. Even
            // the steepest ray must travel to the water before its reflection.
            float y=Tan(mirror.fieldOfView*Deg2Rad*.5f),x=y*mirrorAspect;
            float corner=Sqrt(1+x*x+y*y);
            float nearest=Sqrt(height*height+dry*dry);
            float slope=height*corner/nearest;
            float down=-basis.forward.y;
            float margin=Abs(basis.right.y)*x+.08f*y; // camera roll and ripple sampling
            float bottom=Max(-y,(down-slope-margin)/up);
            float top=Min(y,(down+margin)/up);
            float near=Max(mirror.nearClipPlane,.8f*nearest/corner);
            if(top<=bottom || near>=mirror.farClipPlane)return mirror.projectionMatrix;
            return Matrix4x4.Frustum(-x*near,x*near,bottom*near,top*near,near,mirror.farClipPlane);
        }

        bool regionShown,motionShadows,highShadows;
        static float Evening(float hour,float peak,float span){
            float difference=Abs(hour-peak);
            return SmoothStep(1,0,Min(difference,24-difference)/span);
        }
        public void Render(float distance,float night,float dusk,float seconds,float hour,bool inCabin=false,Transit streetTraffic=null)
        {
            long streamStart=profileStream?System.Diagnostics.Stopwatch.GetTimestamp():0;
            region?.Render(cam,distance,quality,!regionShown);
            if(profileStream)profileStreamMs=(System.Diagnostics.Stopwatch.GetTimestamp()-streamStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            region?.StationTraffic(cam,material,seconds);
            regionShown=true;
            bool coastal=Architecture.CoastalLight;
            float altitude=region!=null?40-24*dusk:43-27*dusk;
            // Swing the shared sky, shadows and reflections together. A periodic
            // path also keeps the night fill continuous across midnight.
            float phaseOfDay=(hour-12.5f)*(PI/12);
            float elevation=Clamp01((Cos(phaseOfDay)-.18f)/.82f);
            if(coastal)altitude=Lerp(9.5f,region!=null?42:47,elevation);
            float bearing=region!=null ? (Bay.World==9 ? -12:78):42;
            sun.transform.rotation=Quaternion.Euler(altitude,bearing+74*Sin(phaseOfDay),0);
            Color daylight=Color.Lerp(new Color(1.21f,.616f,.314f),new Color(.944f,.863f,.748f),elevation);
            daylight=Color.Lerp(daylight,new Color(.52f,.59f,.67f),overcast*.76f);
            float direct=Shader.GetGlobalVector("_LiveClouds").w;
            if(direct>=1)daylight*=Lerp(.77f,1.08f,direct-1);
            Shader.SetGlobalVector("_Daylight",daylight);
            Shader.SetGlobalFloat("_CoastalLight",coastal?1:0);
            Shader.SetGlobalVector("_WindowUse",new Vector4(.055f+.225f*Evening(hour,20.5f,6),
                .045f+.555f*Evening(hour,18.5f,6),.055f+.415f*Evening(hour,17,7),hour));
            Shader.SetGlobalVector("_CivicUse",new Vector4(.26f+.24f*Evening(hour,16,7),
                .16f+.21f*Evening(hour,15,5),.61f,.34f));
            Color haze=Color.Lerp(Color.Lerp(new Color(.832f,.888f,.942f),new Color(1,.7f,.51f),dusk),new Color(.09f,.16f,.27f),night);
            if(coastal)haze=Color.Lerp(Color.Lerp(new Color(.716f,.807f,.901f),new Color(.987f,.738f,.58f),dusk),new Color(.072f,.12f,.203f),night);
            Shader.SetGlobalVector("_HarborSun",-sun.transform.forward);
            haze=Color.Lerp(haze,Color.Lerp(new Color(.58f,.64f,.71f),new Color(.105f,.123f,.153f),night),overcast*.9f);
            Shader.SetGlobalVector("_Horizon",haze);
            Shader.SetGlobalFloat("_Night",night);Shader.SetGlobalFloat("_Dusk",dusk);
            float fogStart=distance*(region!=null ? .94f:.79f);
            float fogRange=region!=null ? 585+distance*.76f:553+distance*.52f;
            fogRange*=1-.41f*rainfall;
            RainCurtain(distance,inCabin,streetTraffic?.StreetQuality??1);
            float streetRange=1-SmoothStep(0,1,InverseLerp(9,91,distance));
            Shader.SetGlobalFloat("_StreetExposure",inCabin?0:streetRange*(.105f+.072f*overcast+.13f*night));
            Shader.SetGlobalFloat("_FogBase",fogStart);
            Shader.SetGlobalFloat("_FogScale",1/fogRange);
            // Harbor.cginc leaves under 0.12% scene colour at 3.5 fog ranges.
            // Cull here in both cameras, keeping the original maximum for aerial views.
            cam.farClipPlane=Min(18200,fogStart+3.5f*fogRange);
            Shader.SetGlobalFloat("_AO",quality?1:0);
            cam.backgroundColor=haze;
            DrawStreetModels();
            DrawRooms(seconds);
            // At the mapped starting views, even the ground under the landmark
            // can be farther away than a kilometre. Keep its cast shadow.
            float limit=region!=null ? (quality?2950:1500) : (quality?1020:480);
            limit*=SceneDetail.Shadows;
            QualitySettings.shadowDistance=distance>limit*1.28f?1:Clamp(distance*1.92f*SceneDetail.Shadows,125*SceneDetail.Shadows,limit);
            // Use a smaller shadow atlas only in motion above street level.
            // Keep the capture stable through wheel events and restore on settle.
            // Hysteresis avoids reallocating both shadow maps repeatedly
            // when a wheel gesture or follow camera straddles the cutoff.
            bool movingHigh=travelling&&distance>(motionShadows?49:55);
            motionShadows=movingHigh;
            Shader.SetGlobalFloat("_MovingHigh",movingHigh?1:0);
            int resolution=quality&&!movingHigh?4096:2048;
            if(sun.shadowCustomResolution!=resolution)sun.shadowCustomResolution=resolution;
            // From above, the two nearest cascades hold only air. Draw the
            // other two, split at the same depth.
            float lowest=Min(PI*.5f,Asin(Clamp(-cam.transform.forward.y,-1,1))+cam.fieldOfView*Deg2Rad*.5f);
            float ground=lowest<=0?0:cam.transform.position.y*Cos(cam.fieldOfView*Deg2Rad*.5f)/Sin(lowest)/QualitySettings.shadowDistance;
            highShadows=ground>=(highShadows?.34f:.36f);
            int cascades=movingHigh||highShadows?2:4;
            if(QualitySettings.shadowCascades!=cascades)QualitySettings.shadowCascades=cascades;
            QualitySettings.shadowCascade2Split=highShadows?.65f:1f/3;
            fairPhase=(fairPhase+seconds*6.6f)%360;fair.Animate(material,cam,fairPhase);
            phase=(phase+seconds*44)%360;
            Matrix4x4 spin=Matrix4x4.Rotate(Quaternion.AngleAxis(phase,Vector3.forward));
            if(!inCabin){RunEquipment(seconds);DrawSiteMachines(seconds,night,streetTraffic?.Conditions);}
            else Shader.SetGlobalInt(siteLightCount,0);
            for(int i=0;i<turbines.Count;i++)
                Graphics.DrawMesh(blades,turbines[i]*spin,material,0,cam);
            ReflectPaving(distance,night,inCabin,streetTraffic);
            float reflection=SceneDetail.Reflections(quality)&&!inCabin?(region!=null?SmoothStep(1,0,InverseLerp(545,770,distance)):distance<1350?1:0):0;
            if(skipProfileMirror||reflection>0&&!WaterInView())reflection=0;
            water.SetFloat("_Reflect",reflection);
            if(reflection<=0){lastMirror=-1;return;}
            // Reproject the last reflection onto the sea between captures. Rotation
            // is exact on the plane. Limit translation to bound parallax at the bank.
            var cameraTransform=cam.transform;
            float travel=Max(.12f,(cameraTransform.position.y-SeaLevel)*(movingHigh?.09f:.05f));
            float shift=(mirrorEye-cameraTransform.position).sqrMagnitude;
            float turn=Quaternion.Angle(mirrorRotation,cameraTransform.rotation);
            bool still=shift<.000001f && turn<.01f;
            if(lastMirror>=0 && shift<travel*travel && turn<cam.fieldOfView*(movingHigh?.05f:.035f)
               &&mirrorFov==cam.fieldOfView&&mirrorAspect==cam.aspect
               &&Abs(mirrorNight-night)<.005f&&Abs(mirrorDusk-dusk)<.005f
               &&Time.unscaledTime-lastMirror<(still?.12f:movingHigh?1f/16:1f/24))return;
            mirrorFov=cam.fieldOfView;mirrorAspect=cam.aspect;
            mirrorEye=cameraTransform.position;mirrorRotation=cameraTransform.rotation;
            lastMirror=Time.unscaledTime;mirrorNight=night;mirrorDusk=dusk;
            mirror.CopyFrom(cam);
            mirror.enabled=false; mirror.depthTextureMode=DepthTextureMode.None;
            mirror.allowMSAA=false;
            mirror.targetTexture=reflections;
            mirror.cullingMask=~((1<<4)|(1<<30));
            mirror.backgroundColor=haze;
            float surface=SeaLevel-CityGrade.Datum;
            mirror.transform.position=Vector3.Scale(cam.transform.position,new Vector3(1,-1,1))+Vector3.up*(surface*2);
            Matrix4x4 flip=Matrix4x4.Scale(new Vector3(1,-1,1));flip.m13=surface*2;
            mirror.worldToCameraMatrix=cam.worldToCameraMatrix*flip;
            Vector3 point=mirror.worldToCameraMatrix.MultiplyPoint(Vector3.up*(surface-.03f));
            Vector3 normal=mirror.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            // Guard band for small pans. Keep a finite culling frustum even
            // though the oblique water clip plane skews the raster far plane.
            mirror.aspect=mirrorAspect;
            mirror.fieldOfView=2*Rad2Deg*Atan(1.14f*Tan(mirrorFov*Deg2Rad*.5f));
            mirror.ResetProjectionMatrix();
            // Only narrow the culling volume. Raster projection and water UVs
            // still use the full guard band for the next reprojected frame.
            mirror.cullingMatrix=ReflectionCull()*mirror.worldToCameraMatrix;
            water.SetMatrix("_MirrorVP",mirror.projectionMatrix*cam.worldToCameraMatrix);
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(point,normal)));
            bool previous=GL.invertCulling;
            // The rippled 800px reflection does not need shadows, which would
            // draw the city several more times. Always restore the main light,
            // including on render errors.
            var shadows=sun.shadows;
            try{
                sun.shadows=LightShadows.None;
                GL.invertCulling=!previous;
                mirror.Render();
                MirrorPasses++;
            }finally{
                GL.invertCulling=previous;
                sun.shadows=shadows;
            }
        }
        public void Dispose()
        {
            Shader.SetGlobalInt(siteLightCount,0);
            if(RenderSettings.skybox==sky)RenderSettings.skybox=null;
            Object.Destroy(sky);
            streetDispatch?.Dispose();
            if(facades)Object.Destroy(facades);
            streetLibrary.Dispose();
            DisposePlanting();
            DisposeSelection();region?.Dispose();fair.Dispose();
            if(root){root.SetActive(false);Object.Destroy(root);}
            streetGroups?.Dispose();treeGroups?.Dispose();
            foreach(var m in blocks)if(m)Object.Destroy(m);
            foreach(var m in alternate)if(m)Object.Destroy(m);
            if(vapor)Object.Destroy(vapor);
            foreach(var m in statics)Object.Destroy(m);
            if(urbanSurfaces)Object.Destroy(urbanSurfaces);
            if(cuts)Object.Destroy(cuts);if(runoff)Object.Destroy(runoff);
            Object.Destroy(material);Object.Destroy(water);
            Object.Destroy(drops);Object.Destroy(roadCondition);
            Object.Destroy(streets);Object.Destroy(coast);Object.Destroy(overlay);
            ReleaseStreetMirror();
            reflections.Release();Object.Destroy(reflections);
        }
    }
}
