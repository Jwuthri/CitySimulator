using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Direction bits run clockwise, north (positive z) first. The traffic graph
    // and mesh generator share these links so junctions agree with vehicle paths.
    public static partial class Streets
    {
        internal const float Surface = .075f;
        const float Edge = 3.6f;
        const float Paint = Surface + .018f;
        const int N = 1, E = 2, S = 4, W = 8;
        static readonly Color32 Road = C(0x56606a);
        internal static Color32 SurfaceColor(int d)=>d==1?C(0xb29774):d==2?C(0x888786):
            d==Catalog.Pedestrian?C(0xd9ceba):d==4?C(0x343942):Road;
        static readonly Color32 Line = C(0xf5f3de);
        static readonly Color32 Median = C(0xf7d18b);
        static readonly Color32 Curb = C(0xeee2c9);
        static readonly Color32 Pavement = C(0xcac5b5);
        static readonly Color32 Metal = C(0x3e535b);

        // Detailed strips keep their original RGB. Encode the side and
        // junction fade in four unused alpha codes for District.shader.
        const byte LeftTrack=15,RightTrack=16,LeftMouth=17,RightMouth=18;
        internal static bool RoadFace(Color32 color){
            if(color.a>=LeftTrack && color.a<=RightMouth)color.a=0;
            for(int d=1;d<=4;d++)if(color.Equals(SurfaceColor(d)))return true;
            return color.Equals(SurfaceColor(Catalog.Pedestrian)) || color.Equals(Road) || color.Equals(Line) || color.Equals(Median);
        }

        internal static void LaneStrip(Geo g,Vector3 a,Vector3 b,Vector3 c,Vector3 d,
            bool fadeStart=false,bool fadeEnd=false,int design=0)
        {
            var asphalt=SurfaceColor(design);
            if(!g.urbanSurfaces||design==Catalog.Pedestrian){g.Quad(a,b,c,d,asphalt);return;}
            Color32 left0=asphalt,left1=asphalt,right1=asphalt,right0=asphalt;
            left0.a=fadeStart?LeftMouth:LeftTrack;
            left1.a=fadeEnd?LeftMouth:LeftTrack;
            right1.a=fadeEnd?RightMouth:RightTrack;
            right0.a=fadeStart?RightMouth:RightTrack;
            g.Quad(a,b,c,d,left0,left1,right1,right0);
        }
        static void LaneStrip(Geo g,float from,int design,bool junction=false){
            LaneStrip(g,new Vector3(-Edge,Surface,from),new Vector3(-Edge,Surface,8),
                new Vector3(Edge,Surface,8),new Vector3(Edge,Surface,from),junction,false,design);
        }

#if UNITY_EDITOR
        public static void CheckRoadSelection(){
            var corners=new MappedArt.Corners();
            var at=Vector3.zero;
            void Arm(Vector3 dir,float width,float elevation=0){
                corners.Add(new MapFeature{width=width,height=elevation,points=new[]{at,at+dir*32}});
            }
            Arm(Vector3.right,10);Arm(Vector3.forward,6);
            Arm(Vector3.left,10,4);Arm(Vector3.back,6,-1);
            if(corners.Across(at,Vector3.right)!=0)
                throw new System.Exception("A bend or grade separation gained a crossing");
            Arm(Vector3.left,10);
            if(corners.Across(at,Vector3.right)!=6 || corners.Across(at,Vector3.forward)!=10)
                throw new System.Exception("Crossing does not clear the junction");
            for(uint seed=0;seed<64;seed++){
                var blocked=new PavementProps(seed,0,false,E);
                var free=new PavementProps(seed,0,false,0);
                if(blocked.verge||blocked.fitting!=0||blocked.hydrant||blocked.planter||free.bench&&free.planter||free.lamp&&free.hydrant)
                    throw new System.Exception("Street furniture overlaps the driveway or another prop");
            }
            var g=new Geo();
            void Check(float x,float z,bool expected,float limit=20){
                bool hit=g.Nearest(new Ray(new Vector3(x,10,z),Vector3.down),ref limit);
                if(hit!=expected)throw new System.Exception($"Road selection failed at {x}, {z}");
            }
            var road=new MapFeature{type=2,width=6,height=3,
                points=new[]{Vector3.zero,new Vector3(0,0,20),new Vector3(20,0,20)}};
            MappedArt.RoadSurface(g,road,1,12,28);
            Check(0,14,true);Check(6,20,true);Check(0,10,false);Check(10,20,false);
            Check(3.5f,14,false);Check(0,14,false,6);Check(0,14,true,7);
            g.Clear();
            var map=new Tile[Grid.Count];
            int lot=Grid.Index(4,4);
            map[lot].kind=map[lot-Grid.N].kind=map[lot+Grid.N].kind=Kind.Road;
            for(int design=0;design<=Catalog.LastDesign(Kind.Road);design++){
                g.Clear();
                map[lot].design=design;
                Draw(g,map,4,4);
                g.KeepRoadSurface();
                Check(0,0,true);Check(2,7,true);Check(7,0,false);Check(-7,0,false);
            }
        }
#endif

        internal static int Links(Tile[] map, int x, int z)
        {
            return (Grid.At(map,x,z+1)==Kind.Road ? N : 0)
                 | (Grid.At(map,x+1,z)==Kind.Road ? E : 0)
                 | (Grid.At(map,x,z-1)==Kind.Road ? S : 0)
                 | (Grid.At(map,x-1,z)==Kind.Road ? W : 0);
        }

        // Same direction bits as Links. A painted parking frontage needs a
        // dropped curb and a clear apron, including on secondary lot cells.
        internal static int Driveways(Tile[] map,int x,int z){
            if(!Grid.Inside(x,z)||map[Grid.Index(x,z)].slip!=0)return 0;
            bool Access(int u,int v){
                if(!Grid.Inside(u,v))return false;
                int cell=Grid.Index(u,v);
                // Reserve the curb only where a walking route actually ends.
                // Keep bays and furniture clear of the public entrance.
                if(map[cell].publicPath&&PublicPaths.For(map).Entrance(Grid.Index(x,z),cell))return true;
                int i=Footprint.Owner(map,cell);
                return map[i].kind==Kind.Parking || map[i].wings.site.HasParking || map[i].walkEdges!=0;
            }
            return (Access(x,z+1)?N:0)|(Access(x+1,z)?E:0)|(Access(x,z-1)?S:0)|(Access(x-1,z)?W:0);
        }

        // Tile.layout is zero on older roads, retaining their automatic edges.
        internal const byte Trees=1,Parking=2,Benches=3,Lamps=4,Planters=5,Racks=6,Bins=7;

        // One parallel bay fits beside a straight two-lane street while
        // leaving a continuous footway. Direction is the car's heading.
        internal static int CurbDirection(Tile[] map,int tile)=>CurbDirection(map,tile,map[tile]);
        internal static int CurbDirection(Tile[] map,int tile,in Tile t){
            if(t.lanes!=0){
                int d=LaneLayout.Bay(t),mx=tile%Grid.N,mz=tile/Grid.N;
                if(d<0||t.busMask!=0||t.metroStop||t.Median!=0||t.land!=Land.Plain||Curves.Curved(t)||
                    Links(map,mx,mz)!=(5<<(d&1))||(Driveways(map,mx,mz)&(1<<((d+1)&3)))!=0)return -1;
                return d;
            }
            if(t.kind!=Kind.Road || t.design==5 || t.design==Catalog.Pedestrian || t.design==Catalog.OneWay ||
               t.layout==Trees || t.layout>=Benches || t.design==Catalog.Avenue&&t.layout!=Parking || t.mapped || t.land!=Land.Plain || t.busMask!=0 ||
               t.metroStop || t.Median!=0 || Curves.Curved(t))return -1;
            int x=tile%Grid.N,z=tile/Grid.N,mask=Links(map,x,z);
            if(mask!=(N|S) && mask!=(E|W))return -1;
            int drives=Driveways(map,x,z);
            int heading=(mask==(N|S)?0:1)+((x+z)&1)*2;
            if(t.loadingMate>0&&(uint)(t.loadingMate-1)<map.Length&&CurbWindow.Pair(tile,t,t.loadingMate-1,map[t.loadingMate-1],Grid.N)
               &&(t.loadingSide&1)==(heading&1))heading=t.loadingSide;
            if((drives & (1<<((heading+1)&3)))!=0)heading^=2;
            return (drives & (1<<((heading+1)&3)))==0?heading:-1;
        }

        internal static bool Intersection(int mask)
        {
            // Three or more arms.
            int rest = mask & (mask - 1);
            return (rest & (rest - 1)) != 0;
        }

        // The same smooth tapers drive asphalt, routed traffic and sidewalks.
        internal static float Split(int mask,float u)
            =>SmoothStep(mask&1,(mask>>1)&1,u);

        static void MedianRoad(Geo g,int mask,int design)
        {
            for(int k=0;k<8;k++){
                float z=k*2-8;
                float f=Split(mask,k/8f),t=Split(mask,(k+1)/8f);
                for(int side=-1;side<=1;side+=2){
                    float a=side*Lerp(1.8f,5.85f,f),b=side*Lerp(1.8f,5.85f,t);
                    float w=Lerp(1.8f,1.43f,f),v=Lerp(1.8f,1.43f,t);
                    LaneStrip(g,new Vector3(a-w,Surface,z),new Vector3(b-v,Surface,z+2),
                        new Vector3(b+v,Surface,z+2),new Vector3(a+w,Surface,z),false,false,design);
                    if(g.low)continue;
                    var p=new Vector3(a+side*w,.105f,z);var q=new Vector3(b+side*v,.105f,z+2);
                    g.Beam(p,q,.145f,Curb);
                    var toward=Vector3.right*side*.26f;
                    g.Beam(p-toward,q-toward,.071f,Line);
                    p.x=a-side*(w-.12f);q.x=b-side*(v-.12f);
                    g.Beam(p,q,.067f,Median);
                }
            }
        }

        internal static void Arrow(Geo g){
            Flat(g,-.22f,-2.3f,.22f,.35f,Paint+.013f,Line);
            g.Tri(new Vector3(-1.16f,.106f,.34f),new Vector3(0,.106f,2.4f),new Vector3(1.16f,.106f,.34f),Line);
        }

        static void Promenade(Geo g,int mask){
            Flat(g,-Edge,-Edge,Edge,Edge,Surface,SurfaceColor(Catalog.Pedestrian));
            for(int d=0;d<4;d++){
                if((mask&(1<<d))==0)continue;
                g.yaw=d*90;
                LaneStrip(g,Edge,Catalog.Pedestrian);
                if(g.low)continue;
                for(int s=-1;s<=1;s+=2){
                    Flat(g,s*3.09f-.16f,Edge,s*3.09f+.16f,8,Paint,Curb);
                    var basePoint=new Vector3(s*2.57f,.055f,6.8f);
                    g.Cylinder(basePoint,.127f,.13f,Metal,8,.091f);
                    g.Cylinder(basePoint+Vector3.up*.13f,.087f,.56f,Metal,8);
                    g.Cylinder(basePoint+Vector3.up*.69f,.092f,.073f,C(0xffdb8a,107),8);
                    g.Cylinder(basePoint+Vector3.up*.763f,.097f,.087f,Metal,8,.049f);
                }
                Flat(g,-2.93f,6.6f,2.93f,6.88f,Paint,Curb);
            }
        }

        public static void Draw(Geo g, Tile[] map, int x, int z)
        {
            DrawBase(g,map,x,z);
            int i=Grid.Index(x,z);
            if(map[i].furniture!=0)Haven.Pavement.Draw(g,map,i);
        }
        static void DrawBase(Geo g, Tile[] map, int x, int z)
        {
            int mask = Links(map,x,z);
            ref Tile tile=ref map[Grid.Index(x,z)];
            if(tile.slip!=0){Taper(g,tile);return;}
            if(tile.roundabout){Circle(g,map,Grid.Index(x,z),mask);return;}
            if(Curves.Curved(tile))
            {
                Curves.Draw(g,map,Grid.Index(x,z),mask);
                return;
            }
            int drives=Driveways(map,x,z);
            bool bridge = tile.land == Land.Sea;
            bool straight = mask == (N|S) || mask == (E|W);
            bool crossing = Intersection(mask);
            uint seed = Hash((uint)(Grid.Index(x,z) + 845));
            float yaw = g.yaw;

            if (bridge)
            {
                Bridge(g,map,x,z,mask,straight);
                g.yaw = 0;
            }
            else
            {
                // Pale pedestrian apron continues to each building's plot.
                if(tile.corridor!=0&&(mask&~(5<<(tile.turns&1)))==0){
                    g.yaw=(tile.turns&1)*90;
                    g.Box(0,-.015f,0,tile.RoadWidth,.14f,16,Pavement);
                    g.yaw=yaw;
                }else g.Box(0,-.015f,0,16,.14f,16,Pavement);
            }

            bool wideMouth=false;
            if(crossing&&!bridge&&!tile.mapped&&tile.design!=Catalog.Pedestrian)
                for(int q=0;q<4;q++)if((mask&(1<<q))!=0&&map[Junction.Neighbour(Grid.Index(x,z),q)].lanes!=0)wideMouth=true;
            if((tile.lanes!=0||wideMouth)&&tile.Median==0){
                Curves.LaneStreet(g,map,Grid.Index(x,z),mask,drives);
                g.yaw=yaw;return;
            }
            if(tile.design==Catalog.Pedestrian){
                Promenade(g,mask);
                if(straight&&!bridge&&tile.furniture==0){
                    g.yaw=mask==(N|S)?0:90;
                    for(int sign=-1;sign<=1;sign+=2){
                        int side=mask==(N|S)?(sign>0?E:W):(sign>0?S:N);
                        if((drives&side)==0)MappedArt.TreeBed(g,new Vector3(sign*6.75f,.06f,0),5.15f,6,seed+(uint)(sign+1));
                    }
                }
                g.yaw=yaw;return;
            }
            if (straight)
            {
                g.yaw = mask == (N|S) ? 0 : 90;
                if(tile.Median!=0){MedianRoad(g,tile.Median,tile.design);g.yaw=yaw;return;}
                LaneStrip(g,-8,tile.design);
                if(tile.design==Catalog.Avenue){
                    // A narrow island between the two existing lane paths.
                    // Leave both junction approaches and station tapers clear.
                    g.Box(0,.145f,0,1.04f,.18f,14.1f,Curb);
                    g.Box(0,.25f,0,.82f,.08f,13.82f,C(0x739f48));
                    if(!bridge&&!tile.metroStop){
                        MappedArt.Plant(g,new Vector3(0,.28f,0),4.95f,seed,PlantingSite.Avenue);
                        if(!g.low)for(int s=-1;s<=1;s+=2)
                            MappedArt.HedgeRow(g,new Vector3(0,.29f,s*3.65f),.76f,.47f,5.7f,seed+(uint)(s+1));
                    }
                }
                if(CycleTracks.Active(tile))CycleTracks.Straight(g,drives!=0);
                int curb=CurbDirection(map,Grid.Index(x,z));
                if(curb>=0){
                    var market=map[Grid.Index(x,z)];
                    if(market.loadingMate>0&&!g.low){
                        float prior=g.yaw;g.yaw=curb*90;
                        for(int k=-4;k<=4;k++)g.Box(5.96f,.115f,k*1.24f,.135f,.037f,.82f,C(0xf6b547));
                        g.Cylinder(new Vector3(6.36f,.1f,-5.42f),.055f,2.45f,Metal,7);
                        g.Box(6.36f,2.42f,-5.42f,.66f,.68f,.08f,C(0x225f83));
                        g.Box(6.36f,2.46f,-5.42f,.41f,.23f,.09f,Line);
                        for(int i=-1;i<=1;i+=2)g.Box(6.36f+i*.14f,2.32f,-5.42f,.09f,.09f,.1f,Metal);
                        g.yaw=prior;
                    }
                    // The lay-by is cut into the pavement. Reserve the
                    // pedestrian strip outside it and move street furniture.
                    drives|=1<<((curb+1)&3);
                    int bayStart=g.Count;
                    float turn=g.yaw;g.yaw=curb*90;
                    Flat(g,Edge,-5.8f,6.04f,5.8f,Surface,SurfaceColor(tile.design));
                    if(!g.low){
                        g.Box(6.12f,.103f,0,.16f,.09f,11.6f,Curb);
                        for(int end=-1;end<=1;end+=2){
                            Flat(g,3.75f,end*3.2f-.065f,5.88f,end*3.2f+.065f,Paint,Line);
                            Flat(g,3.75f,end*2.8f-.43f,3.88f,end*2.8f+.43f,Paint,Line);
                        }
                        for(int j=-2;j<=2;j++)Flat(g,5.77f,j*1.18f-.35f,5.88f,j*1.18f+.35f,Paint,Line);
                    }
                    g.parkingBay=(bayStart,g.Count);
                    g.yaw=turn;
                }
                if (!g.low)
                {
                    if(!bridge&&tile.design!=1&&tile.design!=Catalog.Avenue&&seed%5==0){
                        var p=new Vector3((seed&8)==0?1.72f:-1.72f,Surface+.007f,2.48f);
                        g.Cylinder(p,.381f,.009f,C(0x363d3f),12);
                        g.Cylinder(p+Vector3.up*.01f,.325f,.006f,C(0x525657),12);
                        for(int k=-2;k<=2;k++){
                            float r=.274f-Abs(k)*.044f;
                            Flat(g,p.x-r,p.z+k*.102f,p.x+r,p.z+k*.102f+.022f,Surface+.026f,Metal);
                        }
                    }
                    if(tile.design==4){
                        for(int sign=-1;sign<=1;sign+=2)
                            Flat(g,.16f*sign-.06f,-8,.16f*sign+.06f,8,Paint,Median);
                    }else if(tile.design!=1&&tile.design!=Catalog.Avenue&&tile.design!=Catalog.OneWay)
                    for(int j=-6;j<8;j+=4)
                        Flat(g,-.078f,j-1,.078f,j+1,Paint,Median);
                    for(int s=-1;s<=1;s+=2)
                    {
                        int side=mask==(N|S)?(s>0?E:W):(s>0?S:N);
                        if((drives&side)!=0)continue;
                        g.Box((Edge+.12f)*s,.111f,0,.24f,.142f,16,Curb);
                        if(tile.design!=1)Flat(g,3.26f*s-.066f,-8,3.26f*s+.066f,8,Paint,Line);
                        if(!bridge)
                        {
                            Flat(g,5.85f*s-.055f,-8,5.85f*s+.055f,8,.071f,Curb);
                            if(tile.design!=1&&!CycleTracks.Active(tile)){
                                float gutter=s*(Edge-.125f);
                                Flat(g,gutter-.115f,-8,gutter+.115f,8,Surface+.004f,C(0x49525a));
                            }
                            if(tile.design!=1&&(seed&3)==(s<0?1u:2u)){
                                // Inlet flush with the asphalt, inside the kerb.
                                float u=s*(Edge-.126f);
                                Flat(g,u-.108f,3.1f,u+.108f,3.92f,.085f,Metal);
                                for(int k=0;k<6;k++)
                                    Flat(g,u-.092f,3.16f+k*.124f,u+.092f,3.21f+k*.124f,.09f,C(0x172328));
                            }
                            // Expansion joints in the sandstone paving.
                            for(int j=-6;j<8;j+=4)
                                Flat(g,5.3f*s-1.44f,j,5.3f*s+1.44f,j+.04f,.063f,C(0xbab6aa));
                        }
                    }
                }
                if (!bridge && tile.busMask==0 && !tile.metroStop && !CycleTracks.Active(tile))
                    Boulevard(g,seed,drives|Haven.Pavement.Blocked(tile,mask),tile.layout);
            }
            else
            {
                Flat(g,-Edge,-Edge,Edge,Edge,Surface,SurfaceColor(tile.design));
                int id=Grid.Index(x,z);
                int crossings=crossing&&!g.low?mask&~Junction.Interior(map,id,mask):0;
                int incoming=crossings!=0?Junction.Approaches(map,id):0;
                for(int q=0;q<4;q++)
                {
                    g.yaw = q * 90;
                    bool forward = (mask & (1<<q))!=0;
                    bool right = (mask & (1<<((q+1)&3)))!=0;
                    if(forward)
                    {
                        LaneStrip(g,Edge,tile.design,true);
                        if(CycleTracks.Active(tile))CycleTracks.Crossing(g,right&&(mask & (1<<((q+3)&3)))!=0);
                        if(!g.low)
                        {
                            if((crossings&(1<<q))!=0)Crosswalk(g,(incoming&(1<<q))!=0);
                            else if(!crossing&&tile.design!=1&&tile.design!=Catalog.Avenue&&tile.design!=Catalog.OneWay)
                            {
                                Flat(g,-.078f,5,.078f,7,Paint,Median);
                                Flat(g,-.078f,.4f,.078f,2.45f,Paint,Median);
                            }
                        }
                    }
                    if (!g.low)
                    {
                        if(forward && right){
                            int ramps=bridge||CycleTracks.Active(tile)?0:crossings;
                            Fillet(g,(ramps&(1<<q))!=0,(ramps&(1<<((q+1)&3)))!=0);
                        }
                        else
                        {
                            if(!right) g.Box(Edge+.12f,.111f,forward?4:Edge*.5f,.24f,.142f,forward?8:Edge,Curb);
                            if(!forward) g.Box(right?4:Edge*.5f,.111f,Edge+.12f,right?8:Edge,.142f,.24f,Curb);
                        }
                    }
                    if(bridge || CycleTracks.Active(tile) || (drives&((1<<q)|(1<<((q+1)&3))))!=0) continue;
                    if (!right && !forward)
                    {
                        Flat(g,4.55f,4.55f,7.68f,7.68f,.07f,C(0x90b865));
                        MappedArt.TreeBed(g,new Vector3(6,.07f,6),5.1f,2.93f,(seed>>3)+(uint)q);
                    }
                    if(!g.low && (q==0 || (q==2 && crossing))) Light(g,5.85f,5.8f);
                }
            }
            if(tile.design==Catalog.OneWay){g.yaw=(tile.turns&3)*90;Arrow(g);}
            g.yaw = yaw;
        }

        static void Flat(Geo g,float x1,float z1,float x2,float z2,float y,Color32 color)
        {
            g.Quad(new Vector3(x1,y,z1),new Vector3(x1,y,z2),
                   new Vector3(x2,y,z2),new Vector3(x2,y,z1),color);
        }

        // A segmented quarter-circle carries the kerb around a corner. The
        // asphalt fan meets the two rectangular arms without overlapping them.
        static void Fillet(Geo g,bool forwardRamp,bool rightRamp)
        {
            const float radius=1.75f;
            const float c=Edge+radius;
            Vector3 pivot=new Vector3(c,Surface,c);
            Vector3 mid=new Vector3(Edge,Surface,Edge);
            Vector3 a=pivot-Vector3.right*radius;
            Vector3 b=a+Vector3.right*.24f;
            Vector3 lift=Vector3.up*.107f;
            for(int i=1;i<=4;i++)
            {
                float arc=i*Mathf.PI/8;
                Vector3 v=new Vector3(Mathf.Cos(arc),0,Mathf.Sin(arc));
                Vector3 p=pivot-v*radius, t=p+v*.24f;
                g.Tri(mid,a,p,Road);
                g.Quad(a,a+lift,p+lift,p,Curb);
                g.Quad(a+lift,b+lift,t+lift,p+lift,Curb);
                g.Quad(b,t,t+lift,b+lift,Curb);
                a=p; b=t;
            }
            // Drop the kerb only on the sides that have a crossing.
            float yaw=g.yaw;
            for(int axis=0;axis<2;axis++){
                g.yaw=yaw+axis*90;
                float side=axis==0?1:-1;
                if(!(axis==0?forwardRamp:rightRamp)){
                    float length=8-c;
                    g.Box(Edge+.12f,.111f,side*(8-.5f*length),.24f,.142f,length,Curb);
                    continue;
                }
                float z=side*(Junction.Stop-Junction.CrossingInset);
                g.Box(Edge+.12f,.066f,z,.24f,.03f,1.91f,Curb);
                Flat(g,Edge+.24f,z-.87f,Edge+.82f,z+.87f,.083f,C(0xc29b54));
                for(int j=-4;j<5;j++)Flat(g,Edge+.285f,z+j*.185f-.025f,Edge+.78f,z+j*.185f+.025f,.089f,C(0xe5c481));
                // Continuous sloping wings join the tactile pad to the
                // full-height kerb. Keep the stripe and clear width unchanged.
                for(int end=-1;end<=1;end+=2){
                    float low=z+end*.955f,high=low+end*.29f;
                    var l=new Vector3(Edge,.081f,low);
                    var h=new Vector3(Edge,.182f,high);
                    var w=Vector3.right*.24f;
                    if(end>0)g.Quad(l,h,h+w,l+w,Curb);
                    else g.Quad(h,l,l+w,h+w,Curb);
                    var baseLow=new Vector3(Edge,.047f,low);
                    var baseHigh=new Vector3(Edge,.047f,high);
                    if(end>0)g.Quad(baseLow,baseHigh,h,l,Curb);else g.Quad(baseHigh,baseLow,l,h,Curb);
                }
                float remain=8-Abs(z)-1.245f;
                if(remain>0)g.Box(Edge+.12f,.111f,side*(8-remain*.5f),.24f,.142f,remain,Curb);
            }
            g.yaw=yaw;
        }

        internal static void Crosswalk(Geo g,bool incoming)
        {
            // Keep the stop bar in sync with JunctionNetwork. Eight broader
            // stripes read at street level with six fewer triangles per arm.
            const float center=Junction.Stop-Junction.CrossingInset;
            for(int i=0;i<8;i++){
                float x=(i-3.5f)*.84f;
                Flat(g,x-.223f,center-.89f,x+.223f,center+.89f,Paint,Line);
            }
            if(incoming)Flat(g,-3.25f,Junction.Stop-.11f,-.10f,Junction.Stop+.11f,Paint,Line);
        }

        // One source for boulevard decoration and the pedestrian clearance
        // test. Selection includes low-detail props before their mesh is visible.
        internal readonly struct PavementProps
        {
            public readonly bool bed,bench,lamp,planter,hydrant,verge;
            public readonly int fitting;
            public readonly float offset;
            // Place secondary furniture toward a property line, opposite
            // the tree bed. Leave the centre clear for doors and paths.
            public float FittingZ=>offset<0?6.61f:-6.61f;
            public readonly uint key;
            internal PavementProps(uint seed,int s,bool horizontal,int drives,byte edge=0)
            {
                key=Hash(seed+(uint)s);
                offset=(key&1)==0?3.8f:-3.8f;
                int bit=horizontal?(s==0?S:N):(s==0?E:W);
                bool clear=(drives&bit)==0;
                verge=clear;
                fitting=clear&&(edge==0||edge==Trees)&&(key>>17)%10<6?1+(int)((key>>21)%5):0;
                if(edge>=Benches){
                    bed=hydrant=false;
                    bench=clear&&edge==Benches;
                    lamp=clear&&edge==Lamps&&s==0;
                    planter=clear&&edge>=Planters;
                    return;
                }
                bed=clear&&(edge==Trees||(key>>2)%6!=1);
                bench=clear&&(key&3)==0;
                lamp=clear&&s==0&&(key>>4)%3!=0;
                planter=clear&&!bench&&(key>>6)%3==0;
                hydrant=clear&&!lamp&&(key>>10)%4==0;
            }
        }

        static void Boulevard(Geo g,uint seed,int drives,byte edge)
        {
            // Blend planting and street furniture finishes over several
            // blocks without changing the obstacle or navigation footprint.
            var point=g.origin;
            float mix=.5f+.24f*Sin(point.x*.016f+Bay.World)+.24f*Cos(point.z*.019f-point.x*.007f);
            var lawn=Color32.Lerp(C(0x688454),C(0xa5b278),mix);
            var enamel=Color32.Lerp(C(0x314940),C(0x775847),mix);
            // Alternate shade trees, small planted beds and lanterns. Keep the
            // inner two metres of pavement free of obstacles for foot traffic.
            float yaw=g.yaw;
            for(int s=0;s<2;s++)
            {
                var props=new PavementProps(seed,s,yaw!=0,drives,edge);
                g.yaw=yaw+s*180;
                uint k=props.key;
                float offset=props.offset;
                if(!g.low&&props.bed){
                    for(int side=-1;side<=1;side+=2){
                        g.Box(6.86f+side*.887f,.104f,offset,.08f,.095f,4.71f,Metal);
                        g.Box(6.86f,.104f,offset+side*2.32f,1.77f,.095f,.08f,Metal);
                    }
                }
                if(props.bed)
                {
                    Flat(g,5.99f,offset-2.36f,7.78f,offset+2.36f,.073f,lawn);
                    if(!g.low&&(k&3)==1){
                        var iron=C(0x394443);
                        for(int rail=-1;rail<=1;rail+=2){
                            float x=6.85f+.76f*rail;
                            for(int post=-1;post<=1;post+=2)
                                g.Box(new Vector3(x,.31f,offset+post*2.12f),new Vector3(.075f,.49f,.075f),iron);
                            g.Box(new Vector3(x,.53f,offset),new Vector3(.064f,.068f,4.31f),iron);
                        }
                    }
                    MappedArt.TreeBed(g,new Vector3(6.85f,.073f,offset),4.3f+(k%19)*.119f,4.57f,k>>1);
                }
                if(g.low) continue;
                PavementDetail(g,props);
                // Recessed slots are batched with the existing curb geometry.
                // No raised mesh for pedestrians or cycles to collide with.
                if((k&3)==1){
                    float z=Sign(offset)*4.79f;
                    Flat(g,3.73f,z-.397f,4.06f,z+.397f,.062f,C(0x454b50));
                    for(int bar=-3;bar<=3;bar++)
                        Flat(g,3.758f,z+.104f*bar-.027f,4.032f,z+.104f*bar+.027f,.064f,C(0x20292b));
                }
                var at=new Vector3(6.64f,.055f,-offset);
                if(edge>=Benches&&(props.bench||props.planter))StreetItem(g,edge,at,k);
                else if(props.bench)MappedArt.ParkSeat(g,at,Vector3.forward,Vector3.right);
                else if(props.planter&&(k>>13)%5==0)NewsStand(g,at,k);
                else if(props.planter&&(k>>12)%3==0)CycleStand(g,at);
                else if(props.planter&&(k>>12)%3==1)SortingBins(g,at);
                else if(props.planter){
                    bool utility=(k>>17)%4==0;
                    if(utility)MappedArt.ServiceBox(g,at-Vector3.forward*.72f,Vector3.forward,k);
                    var center=utility?at+Vector3.forward*.45f:at;
                    float span=utility?1.36f:2.26f;
                    g.Box(center+Vector3.up*.2f,new Vector3(.91f,.4f,span),enamel);
                    g.Box(center+Vector3.up*.405f,new Vector3(.97f,.06f,span+.06f),C(0x515953));
                    MappedArt.HedgeRow(g,center+Vector3.up*.435f,.83f,.62f,span-.09f,k);
                }
                if((k&7)==1){
                    Flat(g,3.19f,-.58f,3.56f,.58f,Surface+.008f,Metal);
                    for(int v=-3;v<=3;v++)Flat(g,3.21f,v*.14f-.024f,3.54f,v*.14f+.024f,Surface+.012f,C(0x1f272d));
                }
                if(props.lamp)Light(g,4.14f,-offset);
                else if(props.hydrant)MappedArt.Hydrant(g,new Vector3(4.14f,.055f,-offset),Vector3.forward);
            }
            g.yaw=yaw;
        }

        // All three treatments occupy the same .97 by 2.32 m planting bay.
        internal static void StreetItem(Geo g,byte edge,Vector3 at,uint seed){
            if(edge==Benches)MappedArt.ParkSeat(g,at,Vector3.forward,Vector3.right);
            else if(edge==Lamps)Light(g,at.x,at.z);
            else if(edge==Racks)CycleStand(g,at);
            else if(edge==Bins)SortingBins(g,at);
            else if(edge==Planters){
                g.Box(at+Vector3.up*.2f,new Vector3(.91f,.4f,2.26f),Metal);
                g.Box(at+Vector3.up*.405f,new Vector3(.97f,.06f,2.32f),C(0x515953));
                MappedArt.HedgeRow(g,at+Vector3.up*.435f,.83f,.62f,2.17f,seed);
            }
        }
        // The pavement mask already reserves this strip for pedestrians and cars.
        static void NewsStand(Geo g,Vector3 p,uint key){
            var green=C(0x254b47);var paper=C(0xf4e7c8);
            g.Box(p+Vector3.up*.93f,new Vector3(.81f,1.86f,1.82f),green);
            g.Box(p+Vector3.up*1.96f,new Vector3(.93f,.19f,2.11f),C(0x345e56));
            g.Box(p+new Vector3(-.414f,1.14f,0),new Vector3(.03f,1.03f,1.66f),Metal);
            for(int shelf=0;shelf<2;shelf++){
                for(int j=-2;j<=2;j++){
                    var at=p+new Vector3(-.431f,.91f+shelf*.49f,j*.301f);
                    var tint=(key+j+shelf)%3==0?C(0xa33d31):C(0x456486);
                    g.Box(at,new Vector3(.035f,.414f,.274f),paper);
                    g.Box(at+new Vector3(-.022f,.139f,0),new Vector3(.015f,.061f,.239f),tint);
                    g.Box(at+new Vector3(-.022f,-.043f,0),new Vector3(.014f,.178f,.215f),tint);
                }
            }
            g.Box(p+new Vector3(-.39f,.661f,0),new Vector3(.161f,.067f,1.81f),green);
        }
        static void CycleStand(Geo g,Vector3 p)
        {
            for(int i=-1;i<=1;i++){
                var a=p+Vector3.forward*(i*.77f);
                for(int s=-1;s<=1;s+=2){
                    var foot=a+Vector3.right*(s*.34f);
                    g.Cylinder(foot,.075f,.047f,Metal,6);
                    g.Beam(foot,foot+Vector3.up*.74f,.052f,Metal);
                    g.Beam(foot+Vector3.up*.74f,a+new Vector3(s*.235f,.86f,0),.052f,Metal);
                }
                g.Box(a+Vector3.up*.86f,new Vector3(.49f,.052f,.052f),Metal);
                g.Box(a+Vector3.up*.86f,new Vector3(.18f,.057f,.057f),Curb);
            }
        }

        static void SortingBins(Geo g,Vector3 p)
        {
            for(int j=-1;j<=1;j++){
                var a=p+Vector3.forward*(j*.642f);
                var color=C(j==0?0x357593:j<0?0x278471:0xd99a3e);
                g.Box(a+Vector3.up*.43f,new Vector3(.58f,.86f,.59f),Metal);
                g.Box(a+Vector3.up*.91f,new Vector3(.62f,.15f,.614f),color);
                g.Box(a+Vector3.up*.993f,new Vector3(.24f,.025f,.38f),C(0x172733));
                g.Box(a+new Vector3(-.295f,.58f,0),new Vector3(.024f,.19f,.29f),Curb);
            }
        }

        internal static void Light(Geo g,float x,float z,int side=1)
        {
            if(g.Prop("prop/Light_Normal",new Vector3(x,.056f,z),side==1?0:180,.51f,5.53f,.54f))return;
            // Cast shoe, tapered base and spun shaft share the street batch.
            g.Cylinder(new Vector3(x,.05f,z),.146f,.165f,C(0x333b40),8,.121f);
            g.Cylinder(new Vector3(x,.215f,z),.115f,.52f,Metal,8,.093f);
            g.Cylinder(new Vector3(x,.735f,z),.099f,.072f,C(0x778087),8,.066f);
            g.Cylinder(new Vector3(x,.807f,z),.068f,4.4f,Metal,8,.045f);
            var bend=new Vector3(x-side*.59f,5.51f,z);
            g.Beam(new Vector3(x,5.14f,z),bend,.115f,Metal);
            g.Beam(new Vector3(x,4.61f,z),bend,.055f,Metal);
            g.Beam(bend,new Vector3(x-side*1.44f,5.51f,z),.097f,Metal);
            g.Box(x-side*1.52f,5.49f,z,.85f,.14f,.37f,Metal);
            g.Box(x-side*1.53f,5.392f,z,.77f,.071f,.32f,C(0xffdf9b,255));
            g.Box(x+side*.056f,1.27f,z,.11f,.36f,.137f,C(0x758086));
        }

        static bool SameSpan(Tile[] map,int x,int z,int mask)
        {
            return Grid.At(map,x,z)==Kind.Road && map[Grid.Index(x,z)].land==Land.Sea
                && !Curves.Curved(map[Grid.Index(x,z)]) && Links(map,x,z)==mask;
        }

        // Every tile computes its own position in a straight run. This keeps
        // the same span geometry on either side of a chunk or LOD boundary.
        static void Bridge(Geo g,Tile[] map,int x,int z,int mask,bool straight)
        {
            Color32 steel=C(0x496676);
            Color32 balustrade=C(0xf1e4c9);
            if (!straight)
            {
                g.Box(0,-.36f,0,16,.83f,16,Pavement);
                g.Box(0,-2.7f,0,5,4,5,steel);
                for(int q=0;q<4;q++)
                {
                    g.yaw=q*90;
                    if((mask&(1<<q))==0)
                        g.Box(0,.52f,7.82f,16,.95f,.26f,balustrade);
                }
                return;
            }
            bool east=mask==(E|W);
            g.yaw=east?90:0;
            int dx=east?1:0, dz=east?0:1;
            int left=0,right=0;
            while(SameSpan(map,x-(left+1)*dx,z-(left+1)*dz,mask)) left++;
            while(SameSpan(map,x+(right+1)*dx,z+(right+1)*dz,mask)) right++;
            int length=left+1+right;
            if(Bay.World==1 || Bay.World==4)
            {
                RiverBridge(g,left,length,Bay.World==4);
                return;
            }
            if(Bay.World==3)steel=C(0x474b50);
            g.Box(0,-.34f,0,12.45f,.72f,16,steel);
            g.Box(0,-.065f,0,12.6f,.24f,16,Pavement);
            for(int side=-1;side<=1;side+=2)
            {
                g.Box(6.04f*side,.15f,0,.28f,.19f,16,balustrade);
                g.Box(6.04f*side,1.1f,0,.12f,.10f,16,steel);
                if(!g.low)
                {
                    for(int j=-7;j<=7;j+=2)
                        g.Box(6.04f*side,.65f,j,.088f,.85f,.088f,steel);
                    g.Box(6.04f*side,.75f,0,.09f,.08f,16,steel);
                }
            }

            if(Bay.World==2 && !east && x==WorldCities.Landmark(2)%Grid.N && Mathf.Abs(z-WorldCities.Landmark(2)/Grid.N)<14)return;
            // On long viaducts repeat the span in groups of about 8 tiles.
            int spans=Mathf.Max(1,Mathf.RoundToInt(length/8f));
            int section=left*spans/length;
            int begin=(section*length+spans-1)/spans;
            int end=((section+1)*length+spans-1)/spans;
            int sectionSize=end-begin;
            int slot=left-begin;
            int first=sectionSize<6 ? sectionSize/2 : sectionSize/4;
            int last=sectionSize<6 ? first : sectionSize-first-1;
            bool tower=length>=4 && (slot==first || slot==last);
            if(tower || (length<4 && slot%2==0))
            {
                g.Box(0,-1.86f,0,11.45f,2.42f,2.44f,C(0x9ca7aa));
                g.Box(0,-.88f,0,12.4f,.58f,3.12f,balustrade);
            }
            if(!tower) return;
            // Tapered vermilion portals, with pale stays radiating down to
            // either side of the deck. Cap stay ends before the next portal.
            float negative=slot==first ? slot*16+7f : (last-first)*8-1f;
            float positive=slot==last ? (sectionSize-slot-1)*16+7f : (last-first)*8-1f;
            if(Bay.World==3)
            {
                StoneSuspension(g,negative+1,positive+1,slot!=first,slot!=last);
                return;
            }
            float h=Mathf.Clamp(Mathf.Max(negative,positive)*.69f,17,30);
            Color32 red=C(0xd3553d), redCap=C(0xff8654);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 foot=new Vector3(5.79f*side,-.60f,0);
                Vector3 head=new Vector3(4.63f*side,h,0);
                g.Beam(foot,head,1.27f,red);
                g.Box(foot.x,.78f,0,1.55f,1.74f,1.85f,red);
                g.Box(head.x,h,0,1.41f,.57f,1.41f,redCap);
                g.Box(head.x,h+.43f,0,.34f,.37f,.34f,C(0xff4528,255));
                for(int dir=-1;dir<=1;dir+=2)
                {
                    float reach=dir<0 ? negative:positive;
                    int count=Mathf.Max(2,Mathf.RoundToInt(reach/5.3f));
                    for(int i=0;i<count;i++)
                    {
                        float u=(i+1f)/count;
                        Vector3 top=Vector3.Lerp(foot,head,.49f+.465f*u);
                        Vector3 deck=new Vector3(5.79f*side,.32f,reach*u*dir);
                        g.Beam(deck,top,.155f,balustrade);
                    }
                }
            }
            g.Box(0,h-.76f,0,9.4f,1.19f,1.19f,red);
            g.Box(0,h*.452f,0,10.6f,.87f,1.01f,red);
        }

        // The river crossings sit close to the waterline. Segmental arches
        // carry the deck, with stone cutwaters and lamps above each pier.
        static void RiverBridge(Geo g,int slot,int length,bool london)
        {
            Color32 stone=C(london?0xb8a383:0xd3bc97);
            Color32 trim=C(london?0x8bb39a:0xf5e1b9);
            Color32 rail=C(london?0x427a64:0x524d46);
            Color32 frame=C(london?0x29614e:0xb4966e);
            Color32 bronze=C(london?0xd6a746:0xe3b55a);
            g.Box(0,-.125f,0,12.73f,.36f,16,Pavement);
            g.Box(0,-.31f,0,12.91f,.16f,16,frame);
            g.Box(0,-1.47f,-7.99f,13.05f,2.67f,1.43f,stone);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*6.36f;
                int steps=g.low?6:12;
                Vector3 a=new Vector3(x,-1.73f,-8);
                for(int j=1;j<=steps;j++)
                {
                    float z=16f*j/steps-8;
                    Vector3 b=new Vector3(x,-.44f-1.29f*Pow(z/8,2),z);
                    g.Beam(a,b,london?.26f:.43f,london?frame:stone);
                    if(!g.low)
                    {
                        if(london)
                        {
                            float rise=-.28f-a.y;
                            g.Box(x,-.28f-rise*.5f,a.z,.19f,rise,.16f,rail);
                            g.Beam(a+Vector3.right*(side*.13f),b+Vector3.right*(side*.13f),.085f,trim);
                        }
                        else
                        {
                            float rise=-.18f-(a.y+b.y)*.5f;
                            g.Box(x,-.18f-rise*.5f,(a.z+b.z)*.5f,.31f,rise,15.7f/steps,stone);
                        }
                    }
                    a=b;
                }

                float edge=side*6.13f;
                g.Box(edge,.24f,0,.41f,.37f,16,london?rail:stone);
                g.Box(edge,1.24f,0,.36f,.19f,16,london?frame:trim);
                if(!g.low)
                {
                    for(int j=0;j<20;j++)
                    {
                        float z=-7.6f+j*.8f;
                        if(london)
                        {
                            g.Box(edge,.8f,z,.13f,.88f,.094f,frame);
                            g.Beam(new Vector3(edge,.51f,z-.36f),new Vector3(edge,1.08f,z),.083f,rail);
                            g.Beam(new Vector3(edge,.51f,z+.36f),new Vector3(edge,1.08f,z),.083f,rail);
                        }
                        else
                        {
                            g.Box(edge,.81f,z,.225f,.8f,.235f,stone);
                            g.Box(edge,.78f,z,.291f,.22f,.31f,trim);
                        }
                    }
                    g.Box(edge,1.36f,0,.13f,.055f,16,london?bronze:stone);
                }
                for(int j=0;j<2;j++)
                {
                    float z=j==0?-7.96f:0;
                    g.Box(edge,.79f,z,.72f,1.47f,.79f,london?frame:stone);
                    g.Box(edge,1.47f,z,.93f,.22f,1.01f,trim);
                    if(!g.low)g.Box(edge+side*.36f,.86f,z,.095f,.35f,.35f,bronze);
                    if(j==0)
                    {
                        g.Cylinder(new Vector3(edge,-2.75f,z),1.46f,2.76f,stone,8,1.03f);
                        g.Cylinder(new Vector3(edge,-.18f,z),1.17f,.42f,trim,8,1.2f);
                    }
                }
                if(slot==length-1)g.Box(edge,.76f,7.72f,.79f,1.45f,.56f,london?rail:stone);
                if((slot&1)==0 || length<3)
                    Lantern(g,edge,-7.95f,london,rail,bronze);
            }
        }

        static void Lantern(Geo g,float x,float z,bool london,Color32 iron,Color32 gilt)
        {
            g.Cylinder(new Vector3(x,1.5f,z),.28f,2.85f,iron,6,.118f);
            g.Cylinder(new Vector3(x,1.73f,z),.32f,.16f,gilt,6);
            g.Cylinder(new Vector3(x,3.86f,z),.22f,.15f,gilt,6);
            for(int j=-1;j<=1;j++)
            {
                if(g.low && j!=0)continue;
                float h=j==0?5.12f:4.48f;
                Vector3 bottom=new Vector3(x,h,z+j*1.04f);
                g.Beam(new Vector3(x,4.03f,z),bottom,.118f,iron);
                g.Cylinder(bottom,.31f,.15f,gilt,6);
                g.Cylinder(bottom+Vector3.up*.15f,.25f,.6f,C(0xffe6aa,255),6,london?.28f:.38f);
                g.Cylinder(bottom+Vector3.up*.75f,.43f,.35f,iron,6,.035f);
                if(!g.low)g.Box(x,h+1.13f,bottom.z,.114f,.23f,.114f,gilt);
            }
        }

        // Masonry portals over the East River carry paired Gothic openings
        // above the carriageway. Each cable meets its opposite half at the
        // sag point with zero slope, independently of road direction or LOD.
        static void StoneSuspension(Geo g,float back,float front,bool joinBack,bool joinFront)
        {
            Color32 block=C(0x9e7858), ashlar=C(0xbd956d), cornice=C(0xdec19a);
            Color32 cable=C(0x454443), rope=C(0x766c5e);
            g.Box(0,-1,0,15.65f,2.02f,5.4f,block);
            g.Box(0,10.75f,0,12.97f,1.55f,3.19f,ashlar);
            g.Box(0,11.44f,0,14.43f,.43f,3.68f,cornice);
            g.Box(0,18.8f,0,1.84f,15,3.12f,block);
            g.Box(0,25.42f,0,14.62f,3.55f,3.31f,ashlar);
            g.Box(0,27.36f,0,15.51f,.61f,3.92f,cornice);
            g.Box(0,27.94f,0,14.85f,.63f,3.57f,block);
            for(int side=-1;side<=1;side+=2)
            {
                float x=6.18f*side;
                g.Box(x,12.5f,0,2.47f,26.28f,3.54f,ashlar);
                g.Box(x,1.64f,0,2.95f,3.44f,4.24f,block);
                g.Box(x,3.45f,0,3.04f,.5f,4.46f,cornice);
                g.Box(x,28.42f,0,2.54f,1.07f,3.78f,ashlar);
                g.Box(x,29.04f,0,2.8f,.27f,4.04f,cornice);
                g.Box(x,29.42f,0,.31f,.4f,.31f,C(0xff5f38,255));
                for(int face=-1;face<=1;face+=2)
                {
                    float z=1.65f*face;
                    g.Beam(new Vector3(side*5.47f,6.5f,z),new Vector3(side*3.6f,10.33f,z),.84f,block);
                    // Two lancets with keystones and highlighted archivolts.
                    float m=side*3.03f;
                    for(int j=-1;j<=1;j+=2)
                    {
                        var a=new Vector3(m+j*2.24f,18.54f,z);
                        var b=new Vector3(m+j*1.54f,21.55f,z);
                        var c=new Vector3(m,24.1f,z);
                        g.Beam(a,b,.8f,block);
                        g.Beam(b,c,.8f,block);
                        if(!g.low)
                        {
                            Vector3 lift=new Vector3(0,.62f,face*.34f);
                            g.Beam(a+lift,b+lift,.22f,cornice);
                            g.Beam(b+lift,c+lift,.22f,cornice);
                        }
                    }
                    g.Box(m,24.23f,z,.73f,1.34f,.91f,cornice);
                    if(!g.low)
                    {
                        for(int j=4;j<=24;j+=2)g.Box(x,j,z*1.08f,2.46f,.095f,.075f,block);
                        for(int j=-2;j<=2;j++)g.Box(m+.94f*j,26.72f,z,.45f,.74f,.58f,block);
                    }
                }

                for(int dir=-1;dir<=1;dir+=2)
                {
                    float reach=dir<0?back:front;
                    bool linked=dir<0?joinBack:joinFront;
                    int count=Max(5,RoundToInt(reach/2.75f));
                    Vector3 last=new Vector3(x,28.74f,0);
                    for(int j=1;j<=count;j++)
                    {
                        float t=j/(float)count;
                        float y=linked?3.64f+25.1f*(1-t)*(1-t):Lerp(28.74f,1.28f,t)-8*t*(1-t);
                        Vector3 point=new Vector3(x,y,dir*reach*t);
                        g.Beam(last,point,.29f,cable);
                        if(y>1.32f)g.Beam(new Vector3(x,1.12f,point.z),point,.097f,rope);
                        if(!g.low && j%3==0 && t<.66f)
                            g.Beam(new Vector3(x,24.68f,0),new Vector3(x,.93f,point.z),.072f,cable);
                        last=point;
                    }
                }
            }
        }
    }
}
