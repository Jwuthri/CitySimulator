using UnityEngine;

namespace Haven
{
    // Stadium-shaped courses with straight cruising legs and constant-radius
    // turns. Lay out channels near crossings first, then in the wider bay.
    internal sealed class WaterRoutes
    {
        internal struct Course
        {
            public Vector3 start, axis;
            public float length, radius, travel, speed;
            public int model;
            public readonly float Perimeter => 2*(length+Mathf.PI*radius);

            public readonly void Sample(float d,out Vector3 p,out Vector3 direction)
            {
                Vector3 a=axis;
                p=start;
                float half=length+Mathf.PI*radius;
                if(d<0)d+=2*half;
                if(d>=half)
                {
                    d-=half;
                    p+=length*a;
                    a=-a;
                }
                Vector3 side=new Vector3(a.z,0,-a.x);
                if(d<=length)
                {
                    direction=a;
                    p+=side*radius+a*d;
                }
                else
                {
                    float theta=(d-length)/radius;
                    float c=Mathf.Cos(theta), s=Mathf.Sin(theta);
                    direction=a*c-side*s;
                    p+=a*length+(side*c+a*s)*radius;
                }
            }
        }

        readonly Tile[] map;
        readonly Course[] routes=new Course[24];
        readonly float[] depth=new float[Grid.Count];
        readonly bool[] open=new bool[Grid.Count];
        readonly bool[] narrow=new bool[Grid.Count];
        int count;
        uint seed, bridgeHash;
        bool inChannel;

        public WaterRoutes(Tile[] map)
        {
            this.map=map;
            // The Sea category also includes sand. Keep the hull well out
            // beyond the actual coastline, with room to swing at each end.
            for(int i=0;i<Grid.Count;i++)
                if(map[i].land==Land.Sea)
                    depth[i]=-Bay.Shore(i%Grid.N,i/Grid.N);
            // Footbridges and rail decks do not necessarily occupy road lots.
            // Mask them before searching for space to sail or turn around.
            if(RealRegion.Active){
                foreach(var list in RealRegion.Current.regions){
                    if(list==null)continue;
                    foreach(var f in list){
                        if(f.height<=0 || (f.type!=2 && f.type!=4 && f.type!=5))continue;
                        for(int j=1;j<f.points.Length;j++){
                            var a=f.points[j-1];
                            var b=f.points[j];
                            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/8));
                            for(int k=0;k<=steps;k++){
                                int tile=MappedStreets.TileAt(Vector3.Lerp(a,b,k/(float)steps));
                                for(int v=-1;v<=1;v++)for(int u=-1;u<=1;u++){
                                    int x=tile%Grid.N+u,z=tile/Grid.N+v;
                                    if(Grid.Inside(x,z))depth[Grid.Index(x,z)]=0;
                                }
                            }
                        }
                    }
                }
            }
        }

        float Random()
        {
            seed=Geo.Hash(seed+1);
            return (seed%65536)/65536f;
        }

        public void Refresh()
        {
            uint fingerprint=731;
            for(int i=0;i<Grid.Count;i++)
                if(map[i].kind==Kind.Road && map[i].land==Land.Sea)
                    fingerprint=Geo.Hash(fingerprint^(uint)i);
            if(bridgeHash==fingerprint) return;
            bridgeHash=fingerprint;
            count=0;
            seed=7242;
            inChannel=false;

            for(int z=1;z<Grid.N-1;z++) for(int x=1;x<Grid.N-1;x++)
            {
                int i=Grid.Index(x,z);
                bool clear=depth[i]>.48f;
                for(int v=-1;v<=1 && clear;v++) for(int u=-1;u<=1;u++)
                {
                    int k=Grid.Index(x+u,z+v);
                    if(map[k].kind==Kind.Road || Bay.Protected(k)) { clear=false; break; }
                }
                narrow[i]=clear;
                open[i]=clear && depth[i]>1.3f;
            }
            // Prioritize deep-water sailing near the opening cameras. Survey
            // these courses again after bridges are added or removed.
            if(Bay.World==0){
                if(Bay.Delta){
                    TryCourse(Grid.Pos(112,77),new Vector3(.4f,0,-1).normalized,10.4f,8);
                    if(count==0)TryCourse(Grid.Pos(113,83),new Vector3(.31f,0,1).normalized,10.4f,8);
                }else{
                    TryCourse(Grid.Pos(65,51),Vector3.back,12,11);
                    TryCourse(Grid.Pos(66,57),new Vector3(.22f,0,1).normalized,10.5f,6);
                }
                if(count>0)routes[0].travel=32f;
            }
            if(RealRegion.Active) MappedHarbor(RealRegion.Current);
            for(int i=Grid.N+1;i<Grid.Count-Grid.N-1 && count<10;i++)
            {
                if(map[i].kind!=Kind.Road || depth[i]<1.7f) continue;
                int x=i%Grid.N,z=i/Grid.N;
                int mask=Streets.Links(map,x,z);
                if(mask!=5 && mask!=10) continue;
                int stride=mask==5?Grid.N:1;
                // Work from the deepest tile in each crossing.
                if(depth[i]<depth[i-stride] || depth[i]<=depth[i+stride]) continue;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 axis=(mask==5?Vector3.right:Vector3.forward)*sign;
                    // Follow a sloping river channel instead of assuming the
                    // deepest water runs perpendicular to the bridge.
                    Vector3 across=new Vector3(axis.z,0,-axis.x);
                    int drift=0;
                    float water=0;
                    for(int n=-2;n<=2;n++)
                    {
                        int u=x+(int)(axis.x*5+across.x*n);
                        int v=z+(int)(axis.z*5+across.z*n);
                        if(!Grid.Inside(u,v)) continue;
                        float d=depth[Grid.Index(u,v)];
                        if(d>water) { water=d; drift=n; }
                    }
                    Vector3 bearing=(axis*5+across*drift).normalized;
                    int prev=count;
                    TryCourse(Grid.Pos(x,z)+bearing*(3*Grid.Size),bearing,11.2f,9);
                    if(count==prev && drift!=0)
                        TryCourse(Grid.Pos(x,z)+axis*(3*Grid.Size),axis,11.2f,9);
                }
            }
            // Start a few near-shore courses next to developed waterfronts.
            // Keep vessels near the returning end of these routes at launch.
            int waterfronts=0, probes=0;
            for(int i=0;i<Grid.Count && waterfronts<5 && probes<160;i++)
            {
                if(map[i].kind!=Kind.Road || map[i].land!=Land.Plain) continue;
                Vector3 road=Grid.Pos(i%Grid.N,i/Grid.N);
                for(int dir=0;dir<4;dir++)
                {
                    Vector3 axis=dir==0?Vector3.back:dir==1?Vector3.left:dir==2?Vector3.forward:Vector3.right;
                    Vector3 start=road+axis*(5.55f*Grid.Size);
                    Vector3 beam=new Vector3(axis.z,0,-axis.x)*(1.85f*Grid.Size);
                    Vector3 approach=start-axis*12.4f;
                    if(!Clear(approach-beam) || !Clear(approach+beam) || !Clear(start)) continue;
                    int prev=count;
                    probes++;
                    TryCourse(start,axis,12.4f,12);
                    if(count==prev) continue;
                    ref Course shore=ref routes[prev];
                    shore.travel=shore.Perimeter-Mathf.PI*.5f*shore.radius;
                    waterfronts++;
                }
            }
            for(int attempt=0;attempt<560 && count<routes.Length;attempt++)
            {
                int i=(int)(Random()*Grid.Count);
                if(!open[i] || (attempt<220 && depth[i]>6)) continue;
                float heading=Random()*2*Mathf.PI;
                TryCourse(Grid.Pos(i%Grid.N,i/Grid.N),
                    new Vector3(Mathf.Cos(heading),0,Mathf.Sin(heading)),
                    12f+Random()*14f,17);
            }

            // On inland maps a river may be the only navigable water.
            // Try shorter ferry runs, only if there is room for a full turn.
            if(count>=8)return;
            inChannel=true;
            int attempts=0;
            for(int j=0;j<Grid.Count && count<8 && attempts<360;j++)
            {
                int i=(j*7919)%Grid.Count;
                if(!narrow[i])continue;
                attempts++;
                Vector3 start=Grid.Pos(i%Grid.N,i/Grid.N);
                float heading=Random()*Mathf.PI*2;
                for(int dir=0;dir<8 && count<8;dir++)
                {
                    float theta=heading+dir*(Mathf.PI/4);
                    int before=count;
                    TryCourse(start,new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta)),8.8f,7);
                    if(count!=before)break;
                }
            }
            inChannel=false;
        }

        // Start on the water nearest the opening district. Try the long
        // direction first, so the Seine and Thames get actual ferry runs.
        void MappedHarbor(RealRegion region)
        {
            bool river=region.world==5 || region.world==8;
            inChannel=river;
            int x=Mathf.RoundToInt(region.focal.x/Grid.Size);
            int z=Mathf.RoundToInt(region.focal.z/Grid.Size);
            int probes=0;
            for(int r=0;r<=64 && count<6 && probes<150;r+=3)
            for(int j=-r;j<=r && count<6 && probes<150;j+=3)
            for(int k=0;k<4 && count<6;k++)
            {
                int i=x+(k<2?j:k==2?r:-r),v=z+(k>=2?j:k==0?r:-r);
                if(!Grid.Inside(i,v) || !open[Grid.Index(i,v)])continue;
                ++probes;
                Vector3 a=Grid.Pos(i,v);
                float best=-1;
                Vector3 axis=default;
                for(int t=0;t<16;t++)
                {
                    float angle=t*(Mathf.PI/8);
                    var d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    float span=0;
                    for(int s=1;s<=16;s++){
                        Vector3 q=a+d*(s*Grid.Size);
                        if(!Clear(q))break;
                        span+=1+Mathf.Min(4,-region.Shore(q.x/Grid.Size,q.z/Grid.Size))*.13f;
                    }
                    if(span>best){axis=d;best=span;}
                }
                if(best>7)TryCourse(a,axis,river?12:17,16);
            }
            inChannel=false;
        }

        bool Clear(Vector3 p)
        {
            int x=Mathf.RoundToInt(p.x/Grid.Size),z=Mathf.RoundToInt(p.z/Grid.Size);
            return Grid.Inside(x,z) && (inChannel?narrow:open)[Grid.Index(x,z)];
        }

        static bool Wet(Vector3 p)
        {
            float x=p.x/Grid.Size,z=p.z/Grid.Size;
            float shore=Bay.Shore(x,z);
            // Imported land is flat, with vertical quays cut from the signed
            // coast field. Its height function returns zero even on open water.
            if(RealRegion.Active)return shore<-.12f;
            return shore<-.035f && Bay.Height(x,z,shore)<Grid.SeaLevel-.5f;
        }

        static bool HullFits(Course route)
        {
            // Checking cell centres alone misses spits of land, small islands
            // and diagonal embankments. Test the swept hull on the same
            // continuous coastline as terrain generation, including turns.
            float radius=route.model==Watercraft.Launch?9.9f:7.45f;
            Vector3 x=Vector3.right*radius,z=Vector3.forward*radius;
            Vector3 u=(x+z)*.707107f,v=(x-z)*.707107f;
            for(float d=0;d<route.Perimeter;d+=4)
            {
                route.Sample(d,out var p,out _);
                if(!Wet(p) || !Wet(p+x) || !Wet(p-x) || !Wet(p+z) || !Wet(p-z) ||
                   !Wet(p+u) || !Wet(p-u) || !Wet(p+v) || !Wet(p-v)) return false;
            }
            return true;
        }

        void TryCourse(Vector3 start,Vector3 axis,float radius,int lots)
        {
            start.y=Grid.SeaLevel;
            Vector3 side=new Vector3(axis.z,0,-axis.x)*radius;
            float step=Grid.Size*.25f;
            float length=0;
            for(float d=-radius;d<=lots*Grid.Size+radius;d+=step)
            {
                Vector3 p=start+axis*d;
                if(!Clear(p) || !Clear(p+side) || !Clear(p-side)) break;
                length=d-radius;
            }
            if(length<2.5f*Grid.Size) return;
            var candidate=new Course{start=start,axis=axis,length=length,radius=radius};
            for(float d=0;d<candidate.Perimeter;d+=step)
            {
                candidate.Sample(d,out var p,out _);
                if(!Clear(p)) return;
            }
            // Each course occupies a capsule. Reject overlapping channels
            // so independent boats can never intersect at a later date.
            for(int j=0;j<count;j++)
            {
                Course other=routes[j];
                float margin=other.radius+radius+Grid.Size;
                for(float d=0;d<=length+step;d+=step)
                {
                    Vector3 delta=start+axis*Mathf.Min(length,d)-other.start;
                    float along=Mathf.Clamp(Vector3.Dot(delta,other.axis),0,other.length);
                    if((delta-other.axis*along).sqrMagnitude<margin*margin) return;
                }
            }
            bool inland=inChannel || Bay.World==1 || Bay.World==4 || Bay.World==5 || Bay.World==8;
            candidate.model=inland ? Watercraft.Launch:Watercraft.Sail+count%3;
            if(!HullFits(candidate))return;
            candidate.speed=candidate.model==Watercraft.Launch?3.67f:1.6f+Random()*.7f;
            candidate.travel=candidate.Perimeter*Random();
            routes[count++]=candidate;
        }

        public int Count => count;
        public bool Locate(int index,out Vector3 position)
        {
            if((uint)index>=(uint)count){position=default;return false;}
            ref Course course=ref routes[index];
            course.Sample(course.travel,out position,out _);
            position.y+=course.model==Watercraft.Launch ? 2.4f : 5.25f;
            return true;
        }

        public void Tick(Watercraft fleet,float seconds)
        {
            for(int i=0;i<count;i++)
            {
                ref Course route=ref routes[i];
                route.travel=(route.travel+seconds*route.speed)%route.Perimeter;
                fleet.Submit(in route,i);
            }
        }
    }
}
