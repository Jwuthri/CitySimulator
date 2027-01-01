using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Curves
    {
        const float Edge=3.6f, WalkEdge=7.16f;
        const float RoadY=Streets.Surface, PaintY=RoadY+.019f;
        static readonly Color32 Walk=C(0xcac5b5), Kerb=C(0xeee2c9);
        static readonly Color32 Median=C(0xf7d18b), Mark=C(0xf5f3de), Iron=C(0x415765);
        static readonly int[] ParkedPaint={0xe8ebdf,0x426889,0xd15839,0xf1bd4c,0x385d59,0x7a8b92};

        readonly struct Cut
        {
            public readonly Vector3 p, side;
            public Cut(Vector3 position,Vector3 heading) { p=position; side=Side(heading); }
            public Cut(Arc arc,float t):this(arc.Point(t),arc.Tangent(t)) { }
            public Vector3 Point(float x,float height) => p+x*side+height*Vector3.up;
        }

        static void Band(Geo g,Cut a,Cut b,float x0,float x1,float y,Color32 color)
        {
            g.Quad(a.Point(x0,y),b.Point(x0,y),b.Point(x1,y),a.Point(x1,y),color);
        }

        static void Deck(Geo g,Cut a,Cut b)
        {
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*WalkEdge;
                Vector3 x0=a.Point(x,.055f),x1=b.Point(x,.055f);
                Vector3 low=Vector3.down*.85f;
                if(s>0) g.Quad(x0,x1,x1+low,x0+low,Iron);
                else g.Quad(x1,x0,x0+low,x1+low,Iron);
                g.Beam(x0,x1,.21f,Kerb);
                g.Beam(x0+Vector3.up,x1+Vector3.up,.13f,Kerb);
                g.Beam(x0,x0+Vector3.up,.113f,Iron);
            }
        }

        static void Disc(Geo g,Vector3 center,float radius,float height,Color32 color)
        {
            center.y=height;
            Vector3 last=center+Vector3.forward*radius;
            int count=g.low?10:18;
            for(int k=1;k<=count;k++)
            {
                float theta=2*PI*k/count;
                Vector3 next=center+radius*new Vector3(Sin(theta),0,Cos(theta));
                g.Tri(center,last,next,color);
                last=next;
            }
        }

        // Stop at the actual end of the incoming lane. On a skew street
        // the tangent through the hub can miss that lane by several metres.
        internal static void SignalLine(Tile[] map,int id,int q,Vector3 hub,
            out Vector3 center,out Vector3 inbound,out float stop){
            Port(map,id,q,new Arc(map[id]),out var port,out var outward);
            inbound=-outward;
            float reach=Vector3.Dot(port-hub,outward);
            center=port+inbound*reach;
            stop=Max(Junction.Stop,reach-.36f);
        }

        static void Branch(Geo g,Vector3 hub,Vector3 port,Vector3 tangent,int design)
        {
            float distance=(port-hub).magnitude;
            if(distance<.2f) return;
            // The cross-section meets the neighbouring grid tile at precisely
            // the same width and tangent even on a diagonal approach.
            Vector3 middle=port-tangent*Min(3,distance*.36f);
            Cut a=new Cut(hub,(middle-hub).normalized);
            for(int j=1;j<=3;j++)
            {
                float u=j/3f, v=1-u;
                Vector3 center=v*v*hub+2*v*u*middle+u*u*port;
                Cut b=new Cut(center,((middle-hub)*v+(port-middle)*u).normalized);
                Band(g,a,b,-WalkEdge,WalkEdge,.052f,Walk);
                if(j==3)
                    Streets.LaneStrip(g,a.Point(-Edge,.084f),b.Point(-Edge,.084f),
                        b.Point(Edge,.084f),a.Point(Edge,.084f),true,false,design);
                else Band(g,a,b,-Edge,Edge,.084f,Streets.SurfaceColor(design));
                a=b;
            }
        }

        internal static void Draw(Geo g,Tile[] map,int i,int mask)
        {
            ref Tile t=ref map[i];
            Arc arc=new Arc(t);
            bool sea=t.land==Land.Sea;
            Vector3 oldOrigin=g.origin;
            float oldYaw=g.yaw;
            g.origin=Vector3.zero; g.yaw=0;
            Vector3 hub=arc.Point(Mid(i,t));
            float begin=t.curveFrom,end=t.curveTo;
            float length=(arc.Point(end)-arc.Point(begin)).magnitude;
            int steps=Max(2,CeilToInt(length/(g.low?5.25f:2.15f)));
            int crossings=!g.low&&Streets.Intersection(mask)&&t.design!=Catalog.Pedestrian
                ?mask&~Junction.Interior(map,i,mask):0;
            int incoming=crossings!=0?Junction.Approaches(map,i):0;
            bool branch=false,prev=false,next=false;
            for(int d=0;d<4;d++)
            {
                if((mask & (1<<d))==0) continue;
                int type=Port(map,i,d,arc,out Vector3 point,out Vector3 direction);
                if(type<0)prev=true;
                else if(type>0)next=true;
                else
                {
                    Branch(g,hub,point,direction,t.design);
                    branch=true;
                }
                if((crossings&(1<<d))!=0){
                    SignalLine(map,i,d,hub,out var center,out var approach,out float stop);
                    g.origin=center-approach*(stop-Junction.Stop)+Vector3.up*.012f;
                    g.yaw=Atan2(-approach.x,-approach.z)*Rad2Deg;
                    Streets.Crosswalk(g,(incoming&(1<<d))!=0);
                    g.origin=Vector3.zero;g.yaw=0;
                }
            }
            if(branch || !prev || !next)
            {
                Disc(g,hub,t.corridor==0?WalkEdge:t.RoadWidth*.5f,.05f,Walk);
                Disc(g,hub,Edge,.088f,Streets.SurfaceColor(t.design));
            }

            uint seed=Hash((uint)i+2793u);
            bool clearApron=Streets.Driveways(map,i%Grid.N,i/Grid.N)!=0;
            bool walk=t.design==Catalog.Pedestrian;
            bool custom=t.lanes!=0&&t.Median==0;
            bool flipped=custom&&LaneReverse(t,arc.Tangent((begin+end)*.5f));
            bool parkingEdge=t.layout==Streets.Parking||t.layout==0&&t.design!=Catalog.Avenue&&seed%5<=1;
            int parking=parkingEdge&&t.design!=Catalog.OneWay&&!walk&&!CycleTracks.Active(t)&&!clearApron && !branch && !sea && t.busMask==0 && !t.metroStop && t.Median==0 && prev && next && length>9
                ? ((seed&8)==0?1:-1) : 0;
            Cut a=new Cut(arc,begin);
            for(int k=1;k<=steps;k++)
            {
                // Sampling the actual endpoint parameters avoids visible seams
                // when neighbouring intervals are rendered at different LODs.
                Cut b=new Cut(arc,k==steps?end:LerpUnclamped(begin,end,k/(float)steps));
                if(!custom)Band(g,a,b,-WalkEdge,WalkEdge,.055f,Walk);
                if(custom){
                    Band(g,a,b,-t.RoadWidth*.5f,t.RoadWidth*.5f,.058f,Walk);
                    if(!branch)SectionKerbs(g,a,b,t,clearApron);
                    LaneBands(g,a,b,t,flipped,branch,k);
                    if(sea)Deck(g,a,b);
                    a=b;continue;
                }
                // Carry the same edge coordinates along the sampled arc.
                // Merge the tracks into the unmarked apron around a branch.
                Streets.LaneStrip(g,a.Point(-Edge,RoadY),b.Point(-Edge,RoadY),
                    b.Point(Edge,RoadY),a.Point(Edge,RoadY),
                    branch&&k>1,branch&&k<steps,t.design);
                if(CycleTracks.Active(t) && !branch){
                    for(int s=-1;s<=1;s+=2){
                        float center=s*CycleTracks.Offset;
                        Band(g,a,b,center-.79f,center+.79f,.086f,CycleTracks.Green);
                        if(!g.low)Band(g,a,b,center+s*.72f-.045f,center+s*.72f+.045f,.109f,Mark);
                    }
                }
                if(sea) Deck(g,a,b);
                if(!g.low && !branch)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*3.26f;
                        if(!walk&&t.design!=1)Band(g,a,b,x-.066f,x+.066f,PaintY,Mark);
                        if(parking==side) continue;
                        if(!walk&&!sea&&t.design!=1&&!CycleTracks.Active(t)){
                            float lip=side*(Edge-.125f);
                            Band(g,a,b,lip-.115f,lip+.115f,RoadY+.004f,C(0x49525a));
                            if(!clearApron&&k==(steps+1)/2&&(seed&3)==(side<0?1u:2u)){
                                var origin=(a.Point(lip,RoadY+.01f)+b.Point(lip,RoadY+.01f))*.5f;
                                var sideVector=(a.side+b.side).normalized*.107f;
                                var forward=(b.p-a.p).normalized*Min(.39f,(b.p-a.p).magnitude*.47f);
                                g.Quad(origin-sideVector-forward,origin-sideVector+forward,origin+sideVector+forward,origin+sideVector-forward,Iron);
                                for(int slot=0;slot<6;slot++){
                                    var q=origin+Vector3.up*.005f+forward*(slot*.31f-.82f);
                                    var bar=forward*.065f;
                                    g.Quad(q-sideVector-bar,q-sideVector+bar,q+sideVector+bar,q+sideVector-bar,C(0x182125));
                                }
                            }
                        }
                        x=side*(Edge+.1f);
                        Band(g,a,b,x-.11f,x+.11f,.11f,Kerb);
                        x=side*6.95f;
                        Band(g,a,b,x-.075f,x+.075f,.067f,Kerb);
                    }
                }
                if(!branch&&t.design==Catalog.Avenue){
                    Band(g,a,b,-.52f,.52f,.125f,Kerb);
                    Band(g,a,b,-.39f,.39f,.134f,C(0x739f48));
                }
                if(!branch && !g.low && t.design==4){
                    for(int sign=-1;sign<=1;sign+=2)
                        Band(g,a,b,.16f*sign-.06f,.16f*sign+.06f,PaintY,Median);
                }
                a=b;
            }
            if(!custom && !g.low && !branch && (t.design==0||t.design==2||t.design==5))
            {
                int dashes=Max(1,RoundToInt(length/4));
                for(int j=0;j<dashes;j++)
                {
                    Cut from=new Cut(arc,LerpUnclamped(begin,end,(j+.25f)/dashes));
                    Cut to=new Cut(arc,LerpUnclamped(begin,end,(j+.75f)/dashes));
                    Band(g,from,to,-.078f,.078f,PaintY,Median);
                }
            }

            float mid=(begin+end)*.5f;
            Vector3 dir=arc.Tangent(mid);
            g.origin=arc.Point(mid);
            g.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
            if(custom&&!branch)LaneDetails(g,t,flipped,length,seed,!sea&&!clearApron&&t.busMask==0&&!t.metroStop,false);
            if(!custom&&t.design==Catalog.OneWay && length>=5){
                float yaw=g.yaw;
                if(Vector3.Dot(Axes[t.turns&3],dir)<0)g.yaw+=180;
                Streets.Arrow(g);
                g.yaw=yaw;
            }
            if(sea)
            {
                g.Box(0,-1.72f,0,3.5f,3.4f,1.8f,C(0x98a9ad));
                g.Box(0,-.33f,0,13.5f,.65f,1.55f,Iron);
            }
            else if(!custom&&t.furniture==0&&!CycleTracks.Active(t)&&!clearApron && !branch && prev && next && t.busMask==0 && !t.metroStop && t.Median==0 && length>7)
            {
                if(parking!=0 && !g.low){
                    int bayStart=g.Count;
                    Parking(g,parking,seed);
                    g.parkingBay=(bayStart,g.Count);
                }
                int side=parking!=0?-parking:(seed&16)==0?1:-1;
                if(t.layout>=Streets.Benches){
                    if(!g.low)Streets.StreetItem(g,t.layout,new Vector3(5.48f,.08f,0),seed);
                }
                else if(t.layout==Streets.Trees||(seed&3)!=0)
                {
                    g.Box(4.95f*side,.09f,0,1.68f,.11f,3.84f,C(0x83ae60));
                    MappedArt.TreeBed(g,new Vector3(4.95f*side,.145f,0),4.36f+(seed%14)*.13f,3.77f,seed>>2);
                }
                else if(!g.low)
                {
                    Streets.Light(g,4.38f*side,0,side);
                }
            }
            g.origin=oldOrigin;g.yaw=oldYaw;
        }

        static void Parking(Geo g,int side,uint seed)
        {
            float x=side*4.76f;
            // Inset space with a border and short white bay marks.
            g.Box(x,.063f,0,2.30f,.028f,6.26f,C(0x7c8385));
            g.Box(x+side*1.19f,.115f,0,.15f,.13f,6.33f,Kerb);
            for(int j=-1;j<=1;j+=2)
                g.Box(x,.095f,j*2.99f,2.16f,.03f,.13f,Mark);
            if((seed>>5)%6==0) return;
            var orientation=Quaternion.Euler(0,g.yaw,0);
            g.parked=new StreetActor{Kind=StreetKind.Parked,Position=g.origin+orientation*new Vector3(x,.05f,0),
                Forward=orientation*Vector3.forward*side};
            var paint=C(ParkedPaint[(seed>>3)%ParkedPaint.Length]);
            StreetVehicles.Parked(g,new Vector3(x,.077f,0),side,paint);
        }
    }
}
