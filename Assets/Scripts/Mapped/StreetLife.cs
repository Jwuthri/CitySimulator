using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        static readonly int[] Awnings={0xd96143,0x235e60,0x367d91,0xe49f3e,0x3d6950,0xc2503b};

        static void Front(Geo g,Vector3 p,Vector3 along,Vector3 outwards,float width,float height,int style,uint seed,bool shop,bool apartments,string[] names,bool setback)
        {
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            // Set-back entrance glazing, projecting canopy and shopfront.
            float w=Min(4.1f,width*.32f);
            var accent=C(Awnings[(seed>>4)%6]);
            bool retail=shop || style==Paris || style==Barcelona || (seed&3)==1;
            bool high=style==Office || style==Glass || style==Deco;
            Color32 cap=high ? Metal : retail ? accent : Trim;
            var a=p+outwards*.064f-along*(w*.5f);
            var b=a+along*w;
            var skyPane=C(0x7399ae,Pane.a);
            var lowPane=C(0x1d384c,Pane.a);
            // Atlas tags 24 and 25 carry the door and timber jamb coordinates.
            var upDoor=Vector3.up*2.79f;
            Patch(g,a,a+upDoor,b+upDoor,b,Surface(0x416577,24));
            if(!shop && w>=1.45f){
                for(int side=-1;side<=1;side+=2){
                    var edge=(side<0?a:b)+outwards*.023f;
                    var left=edge-along*.075f;
                    var right=edge+along*.075f;
                    Patch(g,left,left+upDoor,right+upDoor,right,Surface(0xb57848,25));
                    Panel(g,p+outwards*.11f+Vector3.up*1.11f+along*(side*.14f),along,.044f,.82f,C(0xe9c287));
                }
                var pad=b+outwards*.036f+Vector3.up*1.43f;
                Panel(g,pad,along,.135f,.26f,Dark);
                Panel(g,pad+outwards*.009f,along,.09f,.045f,Light);
            }
            var vertical=Vector3.up;
            var door=p+outwards*.094f;
            Panel(g,door+vertical*1.395f,along,.1f,2.79f,Dark);
            Panel(g,door+vertical*2.26f,along,w,.083f,Dark);
            Panel(g,door+vertical*.19f,along,w,.16f,Metal);
            // Tight street frontages use a shallow door hood, folded fabric
            // awnings and Juliet rails below the first full storey.
            if(!shop)g.Box(p+vertical*2.83f+outwards*(setback?.15f:.59f),
                new Vector3(w+.65f,.22f,setback?.38f:1.34f),cap,yaw);
            if(shop)
            {
                // One painted fascia for each business, with its real name when
                // the survey has it.
                int units=Max(1,names?.Length??0);
                float run=Min(width*.94f,units*6.2f),unit=run/units;
                for(int k=0;k<units;k++){
                    string word=BuildingNames.Sign(names?[k])??StockSign(seed+(uint)k);
                    uint tint=Hash(seed+(uint)k*31+7);
                    var middle=p+along*((k-(units-1)*.5f)*unit)+vertical*2.98f;
                    g.Box(middle+outwards*.13f,new Vector3(unit-.1f,.6f,.26f),C(ShopPaints[tint%(uint)ShopPaints.Length]),yaw);
                    g.Box(middle+vertical*.335f+outwards*.18f,new Vector3(unit-.02f,.08f,.38f),Stone,yaw);
                    float size=Min(.34f,(unit-.4f)*7/(word.Length*6-1)),line=size*(word.Length*6-1)/7;
                    Letters(g,word,middle-along*(line*.5f)-vertical*(size*.5f)+outwards*.265f,along,outwards,line,size,Light);
                }
                Panel(g,door+vertical*2.5f,along,w-.23f,.26f,Light);
                for(int side=-1;side<=1;side+=2)
                {
                    Panel(g,door+vertical*1.16f+along*(side*.19f),along,.047f,.61f,Trim);
                    g.Box(p+vertical*1.38f+along*(side*w*.5f)+outwards*.09f,
                        new Vector3(.153f,2.76f,.28f),Metal,yaw);
                }
            }
            if(retail && width>9.1f)
            {
                float span=Min(4.72f,width*.247f);
                for(int j=-1;j<=1;j+=2)
                {
                    var side=p+along*(j*width*.307f);
                    var left=side-along*(span*.5f)+outwards*.041f;
                    var right=left+along*span;
                    var up=Vector3.up*2.77f;
                    g.Quad(left,left+up,right+up,right,lowPane,skyPane,skyPane,lowPane);
                    Panel(g,side+outwards*.117f+vertical*1.385f,along,.102f,2.77f,Trim);
                    Panel(g,side+outwards*.117f+vertical*2.05f,along,span,.092f,Trim);
                    float reach=setback?.29f:.97f,drop=setback?.22f:.61f;
                    var off=outwards*reach-vertical*drop;
                    g.Quad(left+up+off,left+up,right+up,right+up+off,accent);
                    Panel(g,side+outwards*(reach+.046f)+vertical*(2.696f-drop),along,span,.156f,Trim);
                    if(!shop)continue;
                    // Shadowed recess with shelves of different heights.
                    var shelf=side+outwards*.078f+vertical*.79f;
                    Panel(g,shelf,along,span,.127f,Light);
                    Panel(g,shelf-vertical*.49f,along,span,.45f,cap);
                    for(int k=0;k<6;k++)
                    {
                        uint paint=Hash(seed+(uint)(k+j*10+17));
                        float tall=.38f+.09f*(paint%6);
                        var anchor=shelf+along*((k-2.5f)*span*.153f)+vertical*(.066f+tall*.5f);
                        Panel(g,anchor,along,span*.128f,tall,C(Awnings[(paint>>4)%6]));
                        Panel(g,anchor+outwards*.016f,along,span*.09f,.076f,Trim);
                    }
                    for(int k=0;k<4;k++){
                        var mark=left+up+along*(span*(k*2+1)/9)+vertical*.02f;
                        var step=along*(span/9);
                        g.Quad(mark+off,mark,mark+step,mark+step+off,Trim);
                    }
                }
            }
            if((apartments || style==Paris || style==Barcelona || style==Painted) && height>(apartments?4.62f:8.4f))
            {
                int rows=height>13.4f ? 2:1;
                // A slab above the shops would hide their names from the street.
                for(int j=shop?1:0;j<rows;j++)
                {
                    float y=j==0 ? 3.29f : height-3.17f;
                    bool shallow=setback&&y<4.7f;
                    var center=p+outwards*(shallow?.13f:.43f)+Vector3.up*y;
                    g.Box(center,new Vector3(width*.91f,.17f,shallow?.32f:.96f),Trim,yaw);
                    var rail=center+outwards*(shallow?.13f:.45f);
                    Panel(g,rail+vertical*.83f,along,width*.91f,.129f,Dark);
                    Panel(g,rail+vertical*.22f,along,width*.91f,.074f,Dark);
                    int posts=Clamp(RoundToInt(width*.65f),4,14);
                    for(int k=0;k<=posts;k++)
                        Panel(g,rail+vertical*.52f+along*(width*.9f*(k/(float)posts-.5f)),along,.085f,.68f,Dark);
                    if(!shallow&&(seed&1)==0) g.Box(center+along*(width*.28f)+Vector3.up*.61f,
                                        new Vector3(1.86f,.42f,.54f),C(0x568253),yaw);
                }
            }
            if(style==Tokyo && width>8 && height>8)
            {
                var sign=p+along*(width*.39f)+outwards*(setback?.16f:.64f)+Vector3.up*5.07f;
                accent.a=108;
                g.Box(sign,new Vector3(.54f,4.73f,setback?.31f:1.26f),accent,yaw);
                for(int i=-1;i<=1;i++) g.Box(sign+Vector3.up*(i*1.21f),new Vector3(.58f,.71f,setback?.33f:.6f),Light,yaw);
            }
        }

        static void Panel(Geo g,Vector3 center,Vector3 along,float width,float height,Color32 c)
        {
            var right=along*(width*.5f);
            var up=Vector3.up*(height*.5f);
            g.Quad(center-right-up,center-right+up,center+right+up,center+right-up,c);
        }

        static readonly int[] ShopPaints={0x1f3d34,0x23324a,0x5a2328,0x26282b,0x6a4a2c,0x2f4f57,0x4b3a52,0x7a3b26};
        static string StockSign(uint seed)=>(seed%6) switch {0=>"CAFE",1=>"DELI",2=>"BAKERY",3=>"TEA",4=>"BAR",_=>"MARKET"};

        static void WaterTank(Geo g,Vector3 p,int lod)
        {
            g.Cylinder(p,1.29f,1.84f,Dark,6,1.19f);
            g.Cylinder(p+Vector3.up*1.81f,1.64f,2.91f,C(0x866752),9);
            g.Cylinder(p+Vector3.up*4.69f,1.76f,1.21f,Metal,9,0);
            if(lod==Close)
                for(int j=0;j<2;j++) g.Cylinder(p+Vector3.up*(2.16f+1.86f*j),1.68f,.13f,Dark,9);
        }

        static void Equipment(Geo g,Vector3 p,Vector3 x,Vector3 z,float radius,int type,int lod,uint seed)
        {
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            if(type==Paris || type==London)
            {
                var c=type==Paris?Stone:Copper;
                var a=p+x*(radius*.43f);
                g.Box(a+Vector3.up*.72f,new Vector3(.74f,1.49f,Min(radius,1.72f)),c,yaw);
                if(lod==Close)
                {
                    for(int j=-1;j<=1;j+=2)
                        g.Cylinder(a+Vector3.up*1.43f+z*(j*.34f),.19f,.59f,Copper,5);
                    if(radius>3) g.Box(p-x*(radius*.49f)+Vector3.up*.61f,new Vector3(.85f,1.22f,1.49f),c,yaw);
                }
                return;
            }
            if(type==Brownstone && p.y>13 && radius>2.08f && (seed&3)==1)
            {
                WaterTank(g,p,lod);
                return;
            }
            bool tower=p.y>34;
            float h=tower ? 2.23f : 1.12f;
            float aWidth=Min(radius*1.23f,tower ? 9.6f : 3.46f);
            g.Box(p+Vector3.up*(h*.494f),new Vector3(aWidth,h,aWidth*.71f),Vent,yaw);
            if(lod==Mid && !tower) return;
            g.Box(p+Vector3.up*(h+.011f),new Vector3(aWidth*1.07f,.17f,aWidth*.78f),Trim,yaw);
            if(tower && radius>2.1f && (seed&7)==1)
            {
                g.Cylinder(p+Vector3.up*h,.127f,5.13f,Metal,5,.077f);
                g.Cylinder(p+Vector3.up*(h+5.09f),.146f,.32f,C(0xfa5d39,223),5);
            }
            if(lod!=Close) return;
            for(int j=-1;j<=1;j+=2)
            {
                var c=p+Vector3.up*(h+.108f)+x*(aWidth*.216f*j);
                g.Cylinder(c,aWidth*.183f,.11f,Metal,7);
                g.Cylinder(c+Vector3.up*.104f,aWidth*.066f,.04f,Vent,5);
            }
            if(radius>4.46f)
            {
                var c=p+z*(radius*.68f);
                g.Box(c+Vector3.up*.52f,new Vector3(2.81f,1.04f,1.52f),Metal,yaw);
                g.Box(c+Vector3.up*1.06f,new Vector3(2.89f,.14f,1.57f),Vent,yaw);
            }
        }

        static readonly int[] Grasses={0x719953,0x68964f,0x769d56,0x619354,0x73984b,0x6b9451};
        [System.ThreadStatic] static float[] crossings;

        // A park can span several hundred metres in just two triangles.
        // Subdivide the cap near the same cuts used by the street and
        // ground meshes so the grass cannot form a lid over an entrance.
        // The NYC survey also contains block-long sidewalk triangles. Keep
        // pedestrian surfaces finer than lawns, including along narrow edges.
        internal static void SidewalkTriangle(Geo g,Vector3 a,Vector3 b,Vector3 c,Color32 tint){
            GroundTriangle(g,GeometryRegion,a,b,c,tint,16f);
        }
        static void GroundTriangle(Geo g,RealRegion region,Vector3 a,Vector3 b,Vector3 c,Color32 tint,float maxEdgeSquared=100f){
            float ab=(a-b).sqrMagnitude,bc=(b-c).sqrMagnitude,ca=(c-a).sqrMagnitude;
            float longest=Max(ab,Max(bc,ca));
            if(region==null||longest<3.6f||((region.grade==null||longest<=maxEdgeSquared)&&!region.TouchesCut(a,b,c))){
                if(Vector3.Cross(b-a,c-a).y<0)g.Tri(a,c,b,tint);
                else g.Tri(a,b,c,tint);
                return;
            }
            if(bc>ab&&bc>=ca)(a,b,c)=(b,c,a);
            else if(ca>ab&&ca>bc)(a,b,c)=(c,a,b);
            var mid=(a+b)*.5f;
            GroundTriangle(g,region,a,mid,c,tint,maxEdgeSquared);
            GroundTriangle(g,region,mid,b,c,tint,maxEdgeSquared);
        }
        static void Garden(Geo g,MapFeature f,int lod,uint seed)
        {
            var triangles=f.triangles;
            if(triangles==null || triangles.Length<3) return;
            var p=f.points;
            float elevation=.039f+seed%7*.001f;
            var tint=Surface(Grasses[seed%Grasses.Length],Lawn);
            var region=GeometryRegion;
            bool split=region?.grade!=null;
            if(region!=null)for(int j=2;j<triangles.Length&&!split;j+=3)
                split=region.TouchesCut(p[triangles[j-2]],p[triangles[j-1]],p[triangles[j]]);
            if(!split)g.SurveyCap(f,elevation,tint,false);
            else for(int j=2;j<triangles.Length;j+=3)
                GroundTriangle(g,region,At(p[triangles[j-2]],elevation),At(p[triangles[j-1]],elevation),
                    At(p[triangles[j]],elevation),tint);
            float area=0;
            for(int j=2;j<triangles.Length;j+=3)
            {
                var a=p[triangles[j-2]];
                area+=Abs(Cross(p[triangles[j-1]]-a,p[triangles[j]]-a))*.5f;
            }
            if(area<28) return;

            // Keep the trees in a rectangular allée parallel to its long
            // sides. Scan against every ring so courtyards remain clear.
            int rings=f.rings?.Length??0;
            int n=rings>1 ? f.rings[1] : p.Length;
            Vector3 along=Vector3.right;
            float longest=0;
            for(int i=0;i<n;i++)
            {
                var edge=p[(i+1)%n]-p[i];
                if(edge.sqrMagnitude>longest) {longest=edge.sqrMagnitude;along=edge;}
            }
            if(longest<.01f) return;
            along.Normalize();
            var across=Right(along);
            var origin=p[0];
            float low=0,high=0;
            for(int i=1;i<n;i++)
            {
                float h=Vector3.Dot(p[i]-origin,across);
                low=Min(low,h);high=Max(high,h);
            }
            if(high-low<1.6f) return;
            int world=GeometryRegion?.world??5;
            bool formal=high-low<24 || (world==5 && area<9400) || (n<=8 && area<1500);
            // Smaller groves along park edges. Keep the formal central lawn
            // and cap the area cost on the largest parks.
            float spacing=Max(formal?8.6f:9.65f,Sqrt(area/1090));
            int rows=Clamp(RoundToInt((high-low)/spacing),1,180);
            float pitch=(high-low)/rows;
            var site=lod!=Far ? Planting.Nearby(f) : null;
            if(crossings==null || crossings.Length<p.Length) crossings=new float[Max(64,p.Length)];
            for(int row=0;row<rows;row++)
            {
                uint bank=Hash(seed+673u*(uint)row);
                float z=low+pitch*(row+.5f+(formal?0:(bank%101-50f)*.0021f));
                int cuts=0;
                for(int k=0;k<Max(1,rings);k++)
                {
                    int start=rings==0 ? 0:f.rings[k],end=k+1<rings ? f.rings[k+1]:p.Length;
                    var a=p[end-1]-origin;
                    float za=Vector3.Dot(a,across);
                    for(int i=start;i<end;i++)
                    {
                        var b=p[i]-origin;
                        float zb=Vector3.Dot(b,across);
                        if((za>z)!=(zb>z))
                            crossings[cuts++]=Vector3.Dot(a+(b-a)*((z-za)/(zb-za)),along);
                        a=b;za=zb;
                    }
                }
                if(cuts>2) System.Array.Sort(crossings,0,cuts);
                for(int j=1;j<cuts;j+=2)
                {
                    float width=crossings[j]-crossings[j-1];
                    if(width<3.8f) continue;
                    int trees=Max(1,RoundToInt(width/spacing));
                    float gap=width/trees;
                    for(int i=0;i<trees;i++)
                    {
                        // Give the larger parterres a clear center framed by
                        // parallel tree rows, rather than filling the lawn.
                        bool lawn=formal && rows>=5 && trees>=6 && row>0 && row<rows-1 &&
                           i>0 && i<trees-1 && (row>1 && row<rows-2 || rows<7);
                        uint r=Hash(bank+343u*(uint)j+227u*(uint)i);
                        if(lod==Far && (lawn || r%5>1)) continue;
                        if(lod==Mid && !formal && r%5==4) continue;
                        float offset=formal?0:((r>>7)%71-35f)*.0061f;
                        float u=crossings[j-1]+(i+.5f+offset)*gap;
                        var b=At(origin+along*u+across*z,.042f);
                        if(site==null ? !DryGround(b) : !site.Free(b)) continue;
                        if(lawn || (!formal && gap>8 && (r>>4)%10==0)){
                            if(site!=null && gap>6 && pitch>5 && (r>>12)%4!=0)
                                GardenLife(g,b,along,across,site,r,lod);
                            continue;
                        }
                        float h=formal ? 10.2f+(r>>8)%20*.093f : 7.5f+(r>>8)%67*.103f;
                        h=Min(h,Min(gap,pitch)*.77f+4.1f);
                        int detail=lod==Close && area>46000 && (r&1)==0 ? Mid:lod;
                        if(GeometryRegion?.atlas==null)Tree(g,b,h,r,detail);
                        if(detail==Close&&g.plants!=null&&gap>5&&pitch>4&&site.Covers(b)&&(r&3)!=0){
                            // Layer low plants near the trunk inside this row's
                            // available interval, away from path and wall edges.
                            for(int s=-1;s<=1;s+=2){
                                var foot=b+along*(s*1.24f);
                                if(!site.Free(foot)||!site.Free(foot+along*(s*.55f)))continue;
                                uint key=Hash(r+(uint)(s+13));
                                g.plants.Shrub(g,foot+Vector3.up*.41f,new Vector3(.63f,.45f,.54f),key);
                                if((key&3)==0)Tuft(g,foot-along*(s*.47f),.48f,key,true);
                            }
                        }
                        if(detail!=Far && gap>8.5f && (r>>6)%5<2)
                        {
                            var center=b+along*(gap*.31f);
                            if(site.Free(center) && site.Free(center+along*1.18f) && site.Free(center-along*1.18f)){
                                if(detail==Close && r%3==1)Border(g,center,along,across,r);
                                else FlowerBed(g,center,along,3.15f,seed,lod);
                            }
                        }
                    }
                }
            }
        }

        static void Border(Geo g,Vector3 p,Vector3 along,Vector3 across,uint seed)
        {
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var up=Vector3.up;
            g.Box(p+up*.106f,new Vector3(2.47f,.23f,1.14f),C(0x436045),yaw);
            for(int j=-1;j<=1;j++)
            {
                var c=p+along*(j*.78f)+up*.28f;
                Bough(g,c,.664f,.383f,C(0x55764c),seed+(uint)(j+1),4);
                if((seed&1)==1)
                {
                    Tuft(g,c+across*.205f,.537f,Hash(seed+(uint)(j+1)),true);
                }
            }
        }

        static void StreetTree(Geo g,Vector3 p,Vector3 dir,float h,uint seed,int lod)
        {
            // Raised iron grate and an inset of warm soil tie each trunk
            // into the paving. In a row these read as regular tree pits.
            if(lod==Close)
            {
                float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                p.y-=.046f;
                g.Box(p+Vector3.up*.025f,new Vector3(1.49f,.073f,1.12f),C(0x646960),yaw);
                g.Box(p+Vector3.up*.065f,new Vector3(1.27f,.038f,.91f),C(0x6e5742),yaw);
                PitDetail(g,p+Vector3.up*.095f,dir,seed);
                if((seed&3)==0){
                    for(int k=-2;k<=2;k++){
                        if(k==0)continue;
                        g.Box(p+dir*(.226f*k)+Vector3.up*.096f,new Vector3(.059f,.035f,.96f),Iron,yaw);
                    }
                }else if(g.plants!=null){
                    for(int side=-1;side<=1;side+=2)
                        g.plants.Shrub(g,p+dir*(.41f*side)+Vector3.up*.26f,
                            new Vector3(.259f,.21f,.264f),Hash(seed+(uint)(side+3)));
                }
            }
            Tree(g,p,h,seed,lod,true);
        }

        static Vector3 Join(Vector3 before,Vector3 after)
        {
            Vector3 sum=before+after;
            float m=1+Vector3.Dot(before,after);
            return m<.18f ? Right(after) : Right(sum)/Max(m,.42f);
        }

        // Replay just the asphalt, using the same joins and bridge elevation as the scene.
        internal static void RoadSurface(Geo g,MapFeature f,int detail,float start=0,float end=float.PositiveInfinity)
            => Line(g,f,0,detail==1?Close:Mid,0,start,end);

        // The park stays continuous over the depressed transverse roads.
        // Each short mapped bore has two visible stone portals at grade.
        static void Portal(Geo g,Vector3 mouth,Vector3 inward,float half,int lod){
            var side=Right(inward);
            float yaw=Atan2(inward.x,inward.z)*Rad2Deg;
            void Box(float x,float y,float z,float w,float h,float d,Color32 c)
                =>g.Box(mouth+side*x+Vector3.up*y+inward*z,new Vector3(w,h,d),c,yaw);
            var stone=C(0x887c6b);
            Box(0,.085f,1.9f,half*2,.023f,3.84f,C(0x30343a));
            Box(0,1.99f,3.88f,half*2,4,.13f,C(0x151b20));
            Box(0,4.16f,1.95f,half*2+1.9f,.62f,4.08f,stone);
            Box(0,4.53f,1.95f,half*2+2.12f,.15f,4.29f,C(0xb1a893));
            // A planted bank hides the back of the short portal. The top
            // blends into the park before the crossing footpaths.
            var up=Vector3.up;
            float w=half+.88f;
            var top=mouth+up*4.62f+inward*.21f;
            var lip=top;
            top+=inward*3.89f;
            g.Quad(lip-side*w,top-side*w,top+side*w,lip+side*w,Surface(0x698c49,Lawn));
            var toe=mouth+inward*6.35f+up*.049f;
            g.Quad(top-side*w,toe-side*w,toe+side*w,top+side*w,Surface(0x698c49,Lawn));
            for(int j=-1;j<=1;j+=2){
                var a=lip+side*(j*w);
                var b=toe+side*(j*w);
                var c=mouth+side*(j*(w+3.15f))+up*.053f;
                var d=c+inward*6;
                if(j<0)g.Quad(c,d,b,a,Surface(0x688e48,Lawn));
                else g.Quad(a,b,d,c,Surface(0x688e48,Lawn));
                if(g.plants!=null&&lod==Close)
                    for(int k=0;k<3;k++){
                        var center=Vector3.Lerp(c,a,.19f+k*.236f)+inward*(1+k*.47f);
                        g.plants.Shrub(g,center+up*.6f,new Vector3(1.15f,.91f,1.11f),(uint)(26+5*j+k));
                    }
            }
            if(lod!=Far){
                for(int j=0;j<12;j++){
                    Vector3 Arch(int t,float scale){
                        float angle=PI*t/12;
                        return mouth+side*(Cos(angle)*half*scale)+up*(2.85f+Sin(angle)*1.03f*scale)-inward*.16f;
                    }
                    var a=Arch(j,1);var b=Arch(j+1,1);
                    var c=Arch(j,1.12f);var d=Arch(j+1,1.12f);
                    g.Quad(a,b,d,c,j%2==0?C(0xa89c88):C(0xb9af99));
                    g.Quad(b,a,a+up*(4.43f-a.y),b+up*(4.43f-b.y),stone);
                }
            }
            for(int s=-1;s<=1;s+=2){
                Box(s*(half+.46f),1.92f,1.94f,.92f,3.9f,4.04f,stone);
                if(lod==Far)continue;
                Box(s*(half+.46f),1.52f,-.32f,1.18f,3.04f,.62f,stone);
                Box(s*(half+.46f),3.08f,-.32f,1.31f,.22f,.74f,Trim);
                Box(s*(half-.24f),3.72f,.71f,.22f,.066f,.88f,C(0xffdca2,210));
                for(int k=0;k<4;k++)
                    Box(s*(half+.46f),.44f+k*.69f,-.641f,1.18f,.039f,.025f,C(0x514a40));
            }
        }

        internal static float TreeSpacing(int city,float width)
            =>(city==5||city==10||city==9?11.6f:14.8f)+(width<5.6f?7:0);
        internal static float FirstTree(uint seed)=>4.2f+(seed%23)*.15f;

        // A single wide quad cuts across a crown or a change of camber.
        // Split across the lanes where its centre or diagonal misses the DEM.
        static void RoadPatch(Geo g,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color,byte[] dem,int lo=0,int hi=8){
            if(dem!=null&&hi-lo>1){
                var p=(a+d)*.5f;var q=(b+c)*.5f;
                float h=CityGrade.Sample(dem,a),k=CityGrade.Sample(dem,c);
                // Catch crests and dips along the street before splitting
                // across it. Keep the second half's dash origin in metres.
                if(lo==0&&hi==8&&(q-p).sqrMagnitude>.25f){
                    var l=(a+b)*.5f;var r=(d+c)*.5f;
                    if(Abs(h+CityGrade.Sample(dem,b)-2*CityGrade.Sample(dem,l))>.012f||
                       Abs(k+CityGrade.Sample(dem,d)-2*CityGrade.Sample(dem,r))>.012f||
                       Abs(CityGrade.Sample(dem,p)+CityGrade.Sample(dem,q)-2*CityGrade.Sample(dem,(p+q)*.5f))>.012f){
                        float length=(q-p).magnitude;
                        if(color.r!=0)color.r=(byte)Max(1,RoundToInt(length));
                        RoadPatch(g,a,l,r,d,color,dem);
                        color.g=(byte)RoundToInt(Repeat(color.g/255f+length/12,1)*255);
                        RoadPatch(g,l,b,c,r,color,dem);
                        return;
                    }
                }
                if(Abs(h+k-2*CityGrade.Sample(dem,(p+q)*.5f))>.014f||
                   Abs(h+CityGrade.Sample(dem,d)-2*CityGrade.Sample(dem,p))>.014f||
                   Abs(k+CityGrade.Sample(dem,b)-2*CityGrade.Sample(dem,q))>.014f){
                    int mid=(lo+hi)/2;
                    RoadPatch(g,a,b,q,p,color,dem,lo,mid);
                    RoadPatch(g,p,q,c,d,color,dem,mid,hi);
                    return;
                }
            }
            if(lo==0&&hi==8){Patch(g,a,b,c,d,color);return;}
            // On short patches blue normally holds one repeat or 240+surface.
            // Use its spare range for interior eighths, leaving the dash phase intact.
            Color32 Corner(int x,int y){
                var v=color;
                v.a+=(byte)(2*y+(x==8?1:0));
                if(x>0&&x<8)v.b=(byte)(16*x+Max(0,color.b-240));
                return v;
            }
            g.Quad(a,b,c,d,Corner(lo,0),Corner(lo,1),Corner(hi,1),Corner(hi,0));
        }

        static void Line(Geo g,MapFeature f,int city,int lod,uint seed,float start=-1,float end=0)
        {
            bool path=f.type==5,rail=f.type==4,bridge=f.height>.001f;
            bool asphaltOnly=start>=0;
            if(f.height<0){
                if(asphaltOnly)return;
                var ends=f.points;
                int last=ends.Length-1;
                Portal(g,ends[0],(ends[1]-ends[0]).normalized,f.width*.5f,lod);
                Portal(g,ends[last],(ends[last-1]-ends[last]).normalized,f.width*.5f,lod);
                return;
            }
            if(bridge && !asphaltOnly){
                var first=f.points[0];
                var last=f.points[f.points.Length-1];
                if(city==5 && path && (first-new Vector3(1548,0,4233)).sqrMagnitude<3 &&
                    (last-new Vector3(1660,0,4124)).sqrMagnitude<3)
                    RiverBridge(g,first,last,34,true,lod);
                if(city==8 && !path && (first-new Vector3(2981,0,3054)).sqrMagnitude<3 &&
                    (last-new Vector3(3229,0,3041)).sqrMagnitude<3)
                    RiverBridge(g,first-Vector3.forward*2,last-Vector3.forward,27,false,lod);
            }
            if(lod==Far && path) return;
            float width=Max(1.2f,f.width);
            float half=width*.5f;
            int code=rail ? Rail : path ? Path : width<5.2f ? Street :
                      width<8.5f ? Main : width<11.5f ? Avenue : Highway;
            int shade=rail ? 0x7a7771 : path ? 0xada594 : width>9 ? 0x56606b : 0x69717b;
            var p=f.points;
            float y=(path ? .067f : rail ? .107f : .085f+width*.001f)+Max(0,f.height);
            Vector3 previous=Vector3.zero;
            float travelled=0;
            bool boulevard=width>7.35f || (city==5 && width>6.3f);
            float spacing=TreeSpacing(city,width);
            float marker=FirstTree(seed);
            var site=asphaltOnly || lod==Far || path || rail || bridge || width<4.4f ? null:Planting.Nearby(f);
            for(int j=1;j<p.Length;j++)
            {
                var delta=p[j]-p[j-1];
                float length=delta.magnitude;
                if(length<.02f) continue;
                var dir=delta/length;
                var n0=j==1 || previous.sqrMagnitude<.9f ? Right(dir):Join(previous,dir);
                var n1=j==p.Length-1 ? Right(dir) : Join(dir,(p[j+1]-p[j]).normalized);
                // At tight zigzags the inner miter can cross the opposite end
                // of a short segment. A square cap avoids an inverted strip.
                float edge=half+(lod==Close && !path && !rail ? 1.34f : 0);
                if(Abs(Vector3.Dot(n0-n1,dir))*edge>=length-.012f)
                    n0=n1=Right(dir);
                bool onWestminster=city==8&&bridge&&!rail&&RealRegion.Westminster(p[j-1])&&RealRegion.Westminster(p[j]);
                var deck=bridge&&!rail&&(!path||onWestminster)?GeometryRegion:null;
                var a=At(p[j-1],y+(deck?.Deck(p[j-1])??0));
                var b=At(p[j],y+(deck?.Deck(p[j])??0));
                // Quai Jacques Chirac, the long footpath beside the landing.
                if(city==5 && path && lod!=Far && length>160 &&
                    (p[j-1]-new Vector3(1737,0,4218)).sqrMagnitude<3)
                    RiversideMarket(g,f,b,-dir,length,lod,seed);
                Vector3 al=a-n0*half,ar=a+n0*half,bl=b-n1*half,br=b+n1*half;
                if(asphaltOnly){
                    float u=Clamp01((start-travelled)/length),v=Clamp01((end-travelled)/length);
                    if(v>u)g.Quad(Vector3.Lerp(al,bl,u),Vector3.Lerp(al,bl,v),
                        Vector3.Lerp(ar,br,v),Vector3.Lerp(ar,br,u),Color.white);
                    travelled+=length;
                    if(travelled>=end)return;
                    previous=dir;
                    continue;
                }
                var roadGrid=lod==Close&&!path&&!rail&&!bridge?GeometryRegion?.grade:null;
                float spacingM=roadGrid!=null?2:GeometryRegion?.grade==null?120:lod==Far?10:5;
                if(lod==Far || path){
                    int parts=Max(1,CeilToInt(length/spacingM));
                    for(int k=0;k<parts;k++){
                        float u=k/(float)parts,v=(k+1f)/parts;
                        var l=Vector3.Lerp(al,bl,u);var r=Vector3.Lerp(ar,br,u);
                        var ll=Vector3.Lerp(al,bl,v);var rr=Vector3.Lerp(ar,br,v);
                        var dem=GeometryRegion?.grade;
                        float dh=CityGrade.Sample(dem,ll)-CityGrade.Sample(dem,l);
                        if(path&&!bridge&&lod==Close&&width<=3.2f&&Abs(dh)>.19f*length/parts&&length/parts>1){
                            // Inferred stair on steep narrow footways only.
                            int n=Clamp(RoundToInt(Abs(dh)/.16f),2,24);
                            for(int step=0;step<n;step++){
                                var a0=Vector3.Lerp(l,ll,step/(float)n);var b0=Vector3.Lerp(r,rr,step/(float)n);
                                var a1=Vector3.Lerp(l,ll,(step+1f)/n);var b1=Vector3.Lerp(r,rr,(step+1f)/n);
                                var lift=Vector3.up*Abs(dh/n);
                                if(dh>0){g.Quad(a0,a0+lift,b0+lift,b0,Stone);a0+=lift;b0+=lift;}
                                else{g.Quad(b1,b1+lift,a1+lift,a1,Stone);a1+=lift;b1+=lift;}
                                g.Quad(a0,a1,b1,b0,Surface(shade,Path));
                            }
                        }else g.Quad(l,ll,rr,r,path ? Surface(shade,Path):C(shade));
                    }
                }
                else
                {
                    // Red encodes segment length in half metres. Long lines
                    // use evenly repeating whole periods. Green carries the
                    // accumulated dash offset through a turn.
                    int periods=RoundToInt(length/6);
                    // Short strips derive dash repeats from red. Use spare blue for mapped surfacing.
                    if(!rail&&length<127){
                        int surface=GeometryRegion?.atlas?.life?.Surface((a+b)*.5f)??0;
                        if(surface>0)periods=240+surface;
                    }
                    var packed=new Color32((byte)Clamp(RoundToInt(length*2),1,255),
                        (byte)RoundToInt(Repeat(travelled/6f,1)*255),(byte)Clamp(periods,1,255),(byte)(code*4));
                    // Keep long strips on the same curved approach as the
                    // car and the two-metre pavement grid underneath.
                    int cuts=!bridge&&length>2&&GeometryRegion?.AtCut((a+b)*.5f)==true?CeilToInt(length/2):1;
                    var masks=GeometryRegion?.atlas?.life?.PaintMasks(f,j)??f.clearPaint?[j];
                    if(cuts==1&&masks==null&&length<=spacingM)RoadPatch(g,al,bl,br,ar,packed,roadGrid);
                    else{
                        void Slice(float from,float to,bool blank){
                            int count=CeilToInt((to-from)/(cuts==1?spacingM:2f));
                            for(int part=0;part<count;part++){
                                float x=Lerp(from,to,part/(float)count),z=Lerp(from,to,(part+1f)/count);
                                float t=x/length,u=z/length;
                                var piece=packed;
                                piece.r=blank?(byte)0:(byte)Max(1,RoundToInt((z-x)*2));
                                piece.g=(byte)RoundToInt(Repeat((travelled+x)/6,1)*255);
                                if(piece.b<240)piece.b=1;
                                RoadPatch(g,Vector3.Lerp(al,bl,t),Vector3.Lerp(al,bl,u),
                                    Vector3.Lerp(ar,br,u),Vector3.Lerp(ar,br,t),piece,roadGrid);
                            }
                        }
                        float startAt=0;
                        if(masks!=null)foreach(var mask in masks){
                            Slice(startAt,mask.x,false);
                            Slice(mask.x,mask.y,true);
                            startAt=mask.y;
                        }
                        Slice(startAt,length,false);
                    }
                }
                if(bridge && !path)
                {
                    if(onWestminster){previous=dir;travelled+=length;continue;}
                    float baseY=Min(-.48f,y-.64f);
                    if(deck!=null&&Max(a.y,b.y)>.29f){
                        var down=Vector3.down*.51f;
                        g.Quad(bl+down,bl,al,al+down,Metal);
                        g.Quad(ar+down,ar,br,br+down,Metal);
                        g.Quad(al+down,ar+down,br+down,bl+down,Dark);
                        if(lod!=Far){
                            foreach(int side in new[]{-1,1}){
                                if(!deck.Guarded(f,j,side))continue;
                                var l=side<0?al:ar;var r=side<0?bl:br;
                                g.Beam(l+Vector3.up*.28f,r+Vector3.up*.28f,.42f,C(0x999692));
                                g.Beam(l+Vector3.up*.94f,r+Vector3.up*.94f,.093f,Metal);
                                if(lod==Close)for(int u=0;u<3;u++){
                                    var p0=Vector3.Lerp(l,r,u/3f);
                                    g.Beam(p0,p0+Vector3.up*.94f,.068f,Metal);
                                }
                            }
                            if(a.y>2.2f&&j%6==0&&deck.atlas?.life?.PierClear(a)!=false){
                                float yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                                g.Box(a-Vector3.up*(a.y*.5f+.24f),new Vector3(Min(width*.44f,3),a.y,1.19f),C(0x96928b),yaw);
                                g.Box(a-Vector3.up*.78f,new Vector3(width*.87f,.57f,1.55f),Metal,yaw);
                            }
                        }
                        travelled+=length;previous=dir;
                        continue;
                    }
                    g.Quad(At(bl,baseY),bl,al,At(al,baseY),Metal);
                    g.Quad(At(ar,baseY),ar,br,At(br,baseY),Metal);
                    if(lod!=Far && width>4 && !(lod==Close && !rail && width<=5 && length>=4))
                    {
                        if(deck?.Guarded(f,j,-1)!=false)g.Beam(al+Vector3.up*.76f,bl+Vector3.up*.76f,.17f,Trim);
                        if(deck?.Guarded(f,j,1)!=false)g.Beam(ar+Vector3.up*.76f,br+Vector3.up*.76f,.17f,Trim);
                    }
                }
                else if(site!=null)
                {
                    if(lod==Close && width>5)
                    {
                        Vector3 drop=Vector3.down*.027f;
                        var pl=a-n0*(half+1.34f)+drop;
                        var ql=b-n1*(half+1.34f)+drop;
                        var pr=a+n0*(half+1.34f)+drop;
                        var qr=b+n1*(half+1.34f)+drop;
                        // The pavement edge follows the same vertical curvature as the road.
                        int runs=Max(1,CeilToInt(length/(GeometryRegion?.grade==null?spacingM:2f)));
                        for(int k=0;k<runs;k++){
                            float u=k/(float)runs,v=(k+1f)/runs;
                            Pavement(g,Vector3.Lerp(pl,ql,u),Vector3.Lerp(pl,ql,v),
                                Vector3.Lerp(al,bl,v)+drop,Vector3.Lerp(al,bl,u)+drop,Surface(0xc7bca7,Path),GeometryRegion?.grade);
                            Pavement(g,Vector3.Lerp(ar,br,u)+drop,Vector3.Lerp(ar,br,v)+drop,
                                Vector3.Lerp(pr,qr,v),Vector3.Lerp(pr,qr,u),Surface(0xc7bca7,Path),GeometryRegion?.grade);
                        }
                    }

                    while(marker<travelled+length)
                    {
                        int k=RoundToInt(marker);
                        var r=Hash(seed+(uint)k);
                        float dist=marker-travelled;
                        float side=(seed&1)==0 ? 1 : -1;
                        var normal=Right(dir)*side;
                        var curb=a+dir*dist;
                        if(marker>4 && (j<p.Length-1 || length-dist>4) &&
                           !(city==5 && (Vendome.PavedSquare(curb)||StreetVision.Narrow(curb))))
                        {
                            float offset=half+(boulevard ? 1.47f:1.18f);
                            float height=(boulevard?10.4f:width>5.5f?8.3f:6.3f)+(r>>6)%19*.104f;
                            var at=curb+normal*offset;
                            var other=curb-normal*offset;
                            bool first=site.Free(at);
                            if(first && GeometryRegion?.atlas==null) StreetTree(g,at,dir,height,r,lod);
                            // The walking graph uses FirstTree and TreeSpacing
                            // for gaps. Fill the opposite side at existing marks.
                            bool paired=width>=5.5f && (r>>14)%5<3 && site.Covers(other);
                            if(GeometryRegion?.atlas==null && (boulevard || !first || paired) && site.Free(other))
                                StreetTree(g,other,dir,height*.954f,Hash(r+2),lod);
                            if(width>5 && length-dist>6 && (r>>9)%4==0)
                            {
                                // Parasols sit behind the walking lane, in open setbacks.
                                var patio=curb+normal*(half+4.35f)+dir*4.7f;
                                if(ClearTable(site,patio,dir,normal))
                                {
                                    Parasol(g,At(patio,0),dir,normal,r,lod);
                                    var second=patio+dir*3.45f;
                                    if(ClearTable(site,second,dir,normal))Parasol(g,At(second,0),dir,normal,r,lod);
                                }
                            }
                            if(lod==Close && boulevard && length-dist>12){
                                var bed=curb+normal*(half+1.17f)+dir*Min(6.7f,spacing*.5f);
                                if(site.Covers(bed) && site.Free(bed) && site.Free(bed-dir) && site.Free(bed+dir)){
                                    float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                                    bool utility=(r>>16)%5==0;
                                    if(utility)ServiceBox(g,bed-dir*.72f-Vector3.up*.027f,dir,r);
                                    var center=utility?bed+dir*.45f:bed;
                                    float span=utility?1.36f:2.26f;
                                    g.Box(center+Vector3.up*.19f,new Vector3(span,.46f,.89f),Iron,yaw);
                                    g.Box(center+Vector3.up*.42f,new Vector3(span+.06f,.068f,.96f),Slate,yaw);
                                    g.plants?.Row(center+Vector3.up*.45f,dir*(span-.09f),.62f,.83f,r);
                                }
                            }
                            var pole=curb-normal*(half+.86f)+dir*2.36f;
                            if(lod==Close && (r%3)==0 && width>5.5f && site.Free(pole))
                            {
                                pole.y-=.032f;
                                var head=pole+Vector3.up*5.94f;
                                g.Beam(pole,head,.142f,Metal);
                                g.Beam(head,head+normal*1.56f,.137f,Metal);
                                g.Box(head+normal*1.47f,new Vector3(.42f,.17f,.59f),Light);
                            }
                        }
                        marker+=spacing;
                    }
                }
                travelled+=length;
                previous=dir;
            }
        }
    }
}
