using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        enum Entry : byte { Unknown, Home, Retail, Mixed, Bank, Office, Hotel, School, Clinic, Utility, Civic }

        // A city's architectural style determines the fabric of its buildings.
        // Only the imported use can supply a shop, a service sign or a marquee.
        static Entry EntranceFor(MapFeature f)
        {
            switch(f.specialUse)
            {
                case 0: break;
                case 8: return Entry.Utility;          // Garages
                case 10: case 11: return Entry.Retail; // Food and department stores
                case 12: return Entry.Bank;
                case 16: return Entry.Mixed;           // Homes above retail
                default: return Entry.Civic;
            }
            switch(f.useKind)
            {
                case Kind.Homes: return Entry.Home;
                case Kind.Shops:
                    return f.useDesign==1 ? Entry.Retail : f.useDesign==3 ? Entry.Hotel :
                           f.useDesign==2 ? Entry.Office : Entry.Unknown;
                case Kind.School: return Entry.School;
                case Kind.Clinic: return Entry.Clinic;
                case Kind.Power: case Kind.Water: case Kind.Industry: return Entry.Utility;
                default: return Entry.Unknown;
            }
        }

        static void Panel(Geo g,Vector3 center,Vector3 along,float w,float h,Color32 paint)
        {
            var x=along*(w*.5f);
            var y=Vector3.up*(h*.5f);
            g.Quad(center-x-y,center-x+y,center+x+y,center+x-y,paint);
        }

        static void Front(Geo g,Vector3 p,Vector3 along,Vector3 outwards,float width,float height,
                          int style,uint seed,Entry entry,int design,int lod)
        {
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var up=Vector3.up;
            var door=p+outwards*.066f;
            if(entry==Entry.Utility)
            {
                float span=Min(design==1 ? 3.24f:5.37f,width*.62f);
                float lift=Min(3.69f,height-.45f);
                Panel(g,door+up*(lift*.5f),along,span,lift,Metal);
                for(int j=1;j<=6;j++)
                    Panel(g,door+up*(j*lift/7)+outwards*.048f,along,span-.18f,.069f,Vent);
                g.Box(p+up*lift+outwards*.19f,new Vector3(span+.28f,.23f,.44f),Dark,yaw);
                return;
            }

            bool shop=entry==Entry.Retail || entry==Entry.Mixed;
            bool publicDoor=entry==Entry.Clinic || entry==Entry.School;
            bool home=entry==Entry.Home;
            float spanWidth=Min(width,15.3f);
            float w=Min(width*.32f,home ? (design==1 ? 1.23f:1.97f) : shop ? 2.76f:4.1f);
            float lintel=Min(height-.36f,home ? 2.49f:2.79f);
            float doorY=lintel*.5f;
            if(home)
            {
                // A recessed timber door, transom and shallow stone step.
                var wood=(seed%3) switch {0=>C(0x674633),1=>C(0x285651),_=>C(0x394b61)};
                Panel(g,door+up*doorY,along,w+.23f,lintel,Trim);
                Panel(g,door+up*doorY+outwards*.038f,along,w,lintel,wood);
                Panel(g,door+up*(lintel-.24f)+outwards*.069f,along,w-.18f,.32f,Pane);
                g.Box(p+up*.111f+outwards*.27f,new Vector3(w+.46f,.22f,.66f),Stone,yaw);
            }
            else
            {
                Panel(g,door+up*doorY,along,w,lintel,Pane);
                Panel(g,door+up*doorY+outwards*.043f,along,.117f,lintel,Dark);
            }

            if(shop || entry==Entry.Bank)
            {
                // Center both panes underneath the same canopy at either zoom.
                if(spanWidth>7.1f)
                {
                    float span=spanWidth*.258f;
                    for(int j=-1;j<=1;j+=2)
                    {
                        var side=door+along*(j*spanWidth*.308f);
                        Panel(g,side+up*1.33f,along,span,2.33f,Pane);
                        if(lod==Close)
                        {
                            Panel(g,side+outwards*.042f+up*1.33f,along,.112f,2.33f,Trim);
                            Panel(g,side+outwards*.052f+up*.31f,along,span,.35f,Dark);
                        }
                    }
                }
                if(shop) Canopy(g,p,along,outwards,spanWidth*.89f,height,seed);
                else g.Box(p+up*lintel+outwards*.22f,new Vector3(spanWidth*.9f,.33f,.54f),C(0x96713f),yaw);
            }
            else if(publicDoor)
                ServiceEntry(g,p,along,outwards,width,height,entry,design,yaw);
            else if(entry==Entry.Hotel)
            {
                float canopy=Min(width*.69f,6.4f);
                var top=p+up*lintel+outwards*.87f;
                g.Box(top,new Vector3(canopy,.38f,1.83f),C(0x245451),yaw);
                g.Box(top+outwards*.912f,new Vector3(canopy,.084f,.08f),C(0xe4bb77,139),yaw);
                for(int j=-1;j<=1;j+=2)
                    g.Box(top+along*(j*canopy*.455f)+outwards*.62f-up*(lintel*.5f),
                          new Vector3(.17f,lintel,.17f),C(0xa17d4e),yaw);
            }
            else
            {
                bool office=entry==Entry.Office;
                float depth=office?1.14f:.39f;
                g.Box(p+up*lintel+outwards*(depth*.45f),new Vector3(w+.53f,.21f,depth),office?Metal:Trim,yaw);
            }

            if(lod!=Close)return;
            if(!publicDoor && entry!=Entry.Civic && entry!=Entry.Bank &&
               (style==Paris || style==Barcelona || style==Painted) && height>8.4f)
            {
                int rows=height>13.4f ? 2:1;
                for(int j=0;j<rows;j++)
                {
                    float y=j==0 ? 3.42f : height-3.17f;
                    var center=p+outwards*.43f+up*y;
                    g.Box(center,new Vector3(width*.91f,.17f,.96f),Trim,yaw);
                    g.Box(center+outwards*.44f+up*.73f,new Vector3(width*.91f,.22f,.1f),Dark,yaw);
                    if((seed&1)==0) g.Box(center+along*(width*.28f)+up*.61f,
                                        new Vector3(1.86f,.42f,.54f),C(0x568253),yaw);
                }
            }
            if(shop && style==Tokyo && width>8 && height>8)
            {
                var sign=p+along*(width*.39f)+outwards*.64f+up*5.57f;
                var accent=C(Canvas[(seed>>4)%Canvas.Length],108);
                g.Box(sign,new Vector3(.54f,4.42f,1.26f),accent,yaw);
                for(int i=-1;i<=1;i++) g.Box(sign+up*(i*1.21f),new Vector3(.58f,.71f,.6f),Light,yaw);
            }
        }

        static void ServiceEntry(Geo g,Vector3 p,Vector3 along,Vector3 front,float width,
                                 float height,Entry entry,int design,float yaw)
        {
            bool medical=entry==Entry.Clinic;
            var up=Vector3.up;
            float span=Min(width*.74f,design==1 ? 4.3f:6.42f);
            float y=Min(2.92f,height-.22f);
            var color=medical ? C(0x0c827e):design==1 ? C(0xda843e):C(0x31537d);
            var canopy=p+up*y+front*.86f;
            g.Box(canopy,new Vector3(span,.32f,1.83f),color,yaw);
            if(medical)
            {
                // A white medical plus is legible from the overhead view too.
                var top=canopy+up*.187f;
                var x=along*.61f;var z=front*.61f;
                g.Quad(top-x-z*.27f,top+x-z*.27f,top+x+z*.27f,top-x+z*.27f,Trim);
                g.Quad(top-x*.27f-z,top+x*.27f-z,top+x*.27f+z,top-x*.27f+z,Trim);
            }
            if(height<4.8f)return;
            float radius=Min((height-y-.42f)*.45f,design==1?.84f:1.08f);
            var center=p+up*(y+radius+.31f)+front*.105f;
            if(medical)
            {
                Panel(g,center,along,2*radius,2*radius,color);
                center+=front*.04f;
                Panel(g,center,along,1.49f*radius,.47f*radius,Trim);
                Panel(g,center,along,.47f*radius,1.49f*radius,Trim);
            }
            else
            {
                // A modest school clock above the main portal.
                var a=center+up*radius;
                for(int j=1;j<=12;j++)
                {
                    var v=Compass[(j*5)%60];
                    var b=center+(along*v.x+up*v.z)*radius;
                    g.Tri(center,a,b,Trim);
                    a=b;
                }
                var dial=center+front*.04f;
                Panel(g,dial+up*(radius*.32f),along,.13f,.8f*radius,Dark);
                Panel(g,dial+along*(radius*.23f),along,.56f*radius,.13f,Dark);
            }
        }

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

        static readonly int[] Grasses={0x84ba55,0x67b661,0x93c651,0x5dab67,0x87ba46,0x75ae56};
        [System.ThreadStatic] static float[] crossings;

        static void Garden(Geo g,MapFeature f,int lod,uint seed)
        {
            var triangles=f.triangles;
            if(triangles==null || triangles.Length<3) return;
            var p=f.points;
            Cap(g,f,.039f+seed%7*.001f,Surface(Grasses[seed%Grasses.Length],Lawn));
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
            int world=RealRegion.Current?.world??5;
            bool formal=high-low<24 || (world==5 && area<9400) || (n<=8 && area<1500);
            float spacing=Max(formal?9.6f:11.5f,Sqrt(area/940));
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
                        Tree(g,b,h,r,detail);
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
            var petal=(seed%4) switch {0=>C(0xffb345),1=>C(0xc453cb),2=>C(0xff4664),_=>C(0xf2ddc2)};
            for(int j=-1;j<=1;j++)
            {
                var c=p+along*(j*.78f)+up*.28f;
                Bough(g,c,.664f,.383f,C(0x55764c),seed+(uint)(j+1),4);
                if((seed&1)==1)
                {
                    g.Box(c+up*.31f+across*.129f,new Vector3(.358f,.142f,.335f),petal,yaw);
                    g.Box(c+up*.282f-across*.234f+along*.18f,new Vector3(.227f,.138f,.248f),petal,yaw);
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
            }
            Tree(g,p,h,seed,lod,true);
        }

        static Vector3 Join(Vector3 before,Vector3 after)
        {
            Vector3 sum=before+after;
            float m=1+Vector3.Dot(before,after);
            return m<.18f ? Right(after) : Right(sum)/Max(m,.42f);
        }

        static void Line(Geo g,MapFeature f,int city,int lod,uint seed)
        {
            bool path=f.type==5,rail=f.type==4,bridge=f.height>.001f;
            if(bridge){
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
            int shade=rail ? 0x7a7771 : path ? 0xd7ccad : width>9 ? 0x56606b : 0x69717b;
            var p=f.points;
            float y=(path ? .067f : rail ? .107f : .085f+width*.001f)+Max(0,f.height);
            Vector3 previous=Vector3.zero;
            float travelled=0;
            bool boulevard=width>7.35f || (city==5 && width>6.3f);
            float spacing=city==5 || city==10 || city==9 ? 11.6f : 14.8f;
            if(width<5.6f) spacing+=7;
            float marker=4.2f+(seed%23)*.15f;
            var site=lod==Far || path || rail || bridge || width<4.4f ? null:Planting.Nearby(f);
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
                var a=At(p[j-1],y);
                var b=At(p[j],y);
                // Quai Jacques Chirac, the long footpath beside the landing.
                if(city==5 && path && lod!=Far && length>160 &&
                    (p[j-1]-new Vector3(1737,0,4218)).sqrMagnitude<3)
                    RiversideMarket(g,f,b,-dir,length,lod,seed);
                Vector3 al=a-n0*half,ar=a+n0*half,bl=b-n1*half,br=b+n1*half;
                if(lod==Far || path)
                    g.Quad(al,bl,br,ar,C(shade));
                else
                {
                    // Red encodes segment length in half metres. Long lines
                    // use evenly repeating whole periods. Green carries the
                    // accumulated dash offset through a turn.
                    int periods=RoundToInt(length/6);
                    var packed=new Color32((byte)Clamp(RoundToInt(length*2),1,255),
                        (byte)RoundToInt(Repeat(travelled/6f,1)*255),(byte)Clamp(periods,1,255),(byte)(code*4));
                    Patch(g,al,bl,br,ar,packed);
                }
                if(bridge && !path)
                {
                    float baseY=Min(-.48f,y-.64f);
                    g.Quad(At(bl,baseY),bl,al,At(al,baseY),Metal);
                    g.Quad(At(ar,baseY),ar,br,At(br,baseY),Metal);
                    if(lod!=Far && width>4)
                    {
                        g.Beam(al+Vector3.up*.76f,bl+Vector3.up*.76f,.17f,Trim);
                        g.Beam(ar+Vector3.up*.76f,br+Vector3.up*.76f,.17f,Trim);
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
                        g.Quad(pl,ql,bl+drop,al+drop,Stone);
                        g.Quad(ar+drop,br+drop,qr,pr,Stone);
                    }

                    while(marker<travelled+length)
                    {
                        int k=RoundToInt(marker);
                        var r=Hash(seed+(uint)k);
                        float dist=marker-travelled;
                        float side=(seed&1)==0 ? 1 : -1;
                        var normal=Right(dir)*side;
                        var curb=a+dir*dist;
                        if(marker>4 && (j<p.Length-1 || length-dist>4))
                        {
                            float offset=half+(boulevard ? 1.47f:1.18f);
                            float height=(boulevard?10.4f:width>5.5f?8.3f:6.3f)+(r>>6)%19*.104f;
                            var at=curb+normal*offset;
                            var other=curb-normal*offset;
                            bool first=site.Free(at);
                            if(first) StreetTree(g,at,dir,height,r,lod);
                            if((boulevard || !first) && site.Free(other))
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
