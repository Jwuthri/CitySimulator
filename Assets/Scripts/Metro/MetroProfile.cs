using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Distance along the horizontal alignment remains the timetable coordinate.
    // Each bit belongs to a stop, including the two flat terminal aprons.
    internal sealed class MetroProfile
    {
        internal const float Tunnel=-8f, Deck=6.95f;
        // The arch intersects the sloping track below grade. Keep drawing
        // each coach until both bogies and the trailing end are inside.
        internal const float Mouth=-2.55f, Portal=-6.9f;
        // The rider's reference point is the floor, 80 cm above the rails.
        internal static bool Underground(int network,float floor)
            =>network>=Passengers.M && network<Passengers.R && floor<Mouth+.8f;
        internal readonly int Mask;
        internal readonly MetroLanding[] landings;
        readonly float[] stops;
        readonly Grade[] grades;
        readonly Dictionary<int,byte> medians=new Dictionary<int,byte>();
        internal readonly List<(Vector3 a,Vector3 b)> cuts=new List<(Vector3,Vector3)>();
        internal void Publish(Tile[] tiles,int shift){
            foreach(var pair in medians)tiles[pair.Key].metroWorks|=(byte)(pair.Value<<shift);
            if(RealRegion.Active)foreach(int id in overhead)tiles[id].metroWorks|=(byte)(shift==0?16:32);
        }
        internal bool Split(int tile)=>medians.ContainsKey(tile);
        readonly struct Grade
        {
            readonly float start,run;
            // Constant grade with parabolic vertical curves at both ends.
            // The mouth lies on the straight part, shared by both directions.
            const float Ease=.13f, Fraction=Ease*.5f+(1-Ease)*(Deck-Mouth)/(Deck-Tunnel);
            internal Grade(float start,float finish){
                this.start=start;run=(finish-start)/Fraction;
            }
            internal static float Limit(float available)=>available*Fraction;
            internal float Height(float d){
                float u=Clamp01((d-start)/run);
                float fall=u<Ease?u*u/(2*Ease):u>1-Ease?1-Ease-(1-u)*(1-u)/(2*Ease):u-Ease*.5f;
                return Lerp(Deck,Tunnel,fall/(1-Ease));
            }
        }
        internal const string Obstructed="No clear space for a ramp. Move the stop or use a tunnel.";
        // Reserve the entire width, including platforms and covered approaches.
        internal readonly HashSet<int> overhead=new HashSet<int>();
        internal readonly List<(Vector3 position,Vector3 forward,float half,bool seating)> supports=new List<(Vector3,Vector3,float,bool)>();

        internal bool NearPlatform(float metres){
            for(int i=0;i<stops.Length;i++)if(Elevated(i)&&Abs(stops[i]-metres)<18.4f)return true;
            return false;
        }

        internal void IndexSupports(WalkField field)
        {
            foreach(var cut in cuts){
                var delta=cut.b-cut.a;
                field.Obstacle((cut.a+cut.b)*.5f,delta.normalized,0,0,4.38f,delta.magnitude*.5f);
            }
            foreach(var side in landings)if(side.High)side.Register(field);
            foreach(var item in supports)for(int sign=-1;sign<=1;sign+=2){
                field.Obstacle(item.position,item.forward,sign*item.half,0,.53f,.77f);
                if(item.seating)field.Obstacle(item.position,item.forward,sign*item.half,2.01f,.38f,1.19f);
            }
        }

        internal MetroProfile(CitySim sim,int elevated,float[] platforms,IList<Vector3> points,
            IList<float> distance,MetroTrack local=null)
        {
            stops=platforms;
            landings=new MetroLanding[platforms.Length*2];
            Mask=elevated & ((1<<stops.Length)-1);
            if(Mask==0)return;
            grades=new Grade[stops.Length];
            // Refit all affected approaches when loading an obstructed legacy stop.
            while(Mask!=0){
                int blocked=Conflict(sim,points,distance,local);
                if(blocked<0)break;
                Mask&=~(1<<blocked);
                overhead.Clear();medians.Clear();
                System.Array.Clear(landings,0,landings.Length);
            }
        }

        // Look outward from the high platform. A descent can cross a road
        // while it still has headroom, or beyond the closed tunnel roof.
        bool Fit(CitySim sim,IList<Vector3> p,IList<float> d,int leg)
        {
            int sign=Elevated(leg-1)?1:-1;
            float origin=sign==1?stops[leg-1]:stops[leg],span=stops[leg]-stops[leg-1];
            float flat=Min(17,span*.28f),limit=Min(196,span-flat);
            int k=1;
            Vector3 At(float t){
                float m=origin+sign*t;
                while(k<d.Count-1&&d[k]<m)k++;
                while(k>1&&d[k-1]>m)k--;
                return Vector3.Lerp(p[k-1],p[k],InverseLerp(d[k-1],d[k],m));
            }
            var map=sim.Tiles;
            var roads=RealRegion.Active?MappedStreets.For(RealRegion.Current):null;
            var from=At(0);
            var axis=(At(Min(span,60))-from).normalized;
            var check=new HashSet<int>();
            // Use the widest clear interval. On a straight city avenue reserve
            // one additional lot at each end for the traffic tapers.
            float best=0,start=0,end=0,first=flat;
            int firstTile=-1,lastTile=-1;
            bool aligned=Abs(axis.x)<.001f||Abs(axis.z)<.001f;
            bool horizontal=Abs(axis.x)>Abs(axis.z);
            float side=horizontal?from.z:from.x;
            aligned&=Abs(side-Round(side/Grid.Size)*Grid.Size)<.1f;
            int step=(horizontal?1:Grid.N)*((horizontal?axis.x:axis.z)<0?-1:1);
            int roadStart=-1,roadEnd=-1;
            float roadAt=0;
            for(float t=0;t<=limit;t+=2){
                var q=At(t);
                if(!sim.Geometry.RailClear(q,q,5.45f,check))break;
                int id=MappedStreets.TileAt(q);
                ref var tile=ref map[id];
                bool street=tile.kind==Kind.Road&&!tile.mapped;
                bool clear=!street&&tile.land==Land.Plain;
                if(roads!=null&&clear){
                    int edge=roads.Closest(q,Vector3.zero,out float at);
                    if(edge>=0){
                        float width=roads.spans[edge>>1].half+4.85f;
                        clear=(q-roads.Origin(edge)-roads.Dir(edge)*at).sqrMagnitude>width*width;
                    }
                }
                if(!clear)first=t+2;
                if(clear&&t>first){
                    float a=Max(flat,first-6),b=Min(t-11,a+Min((t-a)*.76f,Grade.Limit(span-flat-a)));
                    if(b-a>best){best=b-a;start=a;end=b;firstTile=-1;}
                }
                if(!street||!aligned||Curves.Curved(tile)||tile.land!=Land.Plain||
                   Abs((horizontal?q.z:q.x)-side)>.22f||
                   Streets.Links(map,id%Grid.N,id/Grid.N)!=(horizontal?10:5)){
                    roadStart=roadEnd=-1;continue;
                }
                if(id==roadEnd)continue;
                float center=Vector3.Dot(Grid.Pos(id%Grid.N,id/Grid.N)-from,axis);
                if(center<14)continue;
                if(roadStart<0||id!=roadEnd+step){roadStart=id;roadAt=center;}
                roadEnd=id;
                if(Abs(roadEnd-roadStart)<2*Abs(step))continue;
                float begin=Max(flat,roadAt+1),mouth=center-7;
                if(mouth-begin>best&&mouth-begin<=Grade.Limit(span-flat-begin)){
                    best=mouth-begin;start=begin;end=mouth;firstTile=roadStart;lastTile=id;
                }
            }
            if(best<23)return false;
            if(firstTile>=0){
                for(int id=firstTile;;id+=step){
                    medians[id]=(byte)(id==Min(firstTile,lastTile)?2:id==Max(firstTile,lastTile)?1:3);
                    if(id==lastTile)break;
                }
            }
            grades[leg]=new Grade(start,end);
            return true;
        }

        int Conflict(CitySim sim,IList<Vector3> p,IList<float> d,MetroTrack local)
        {
            var field=sim.Geometry;
            for(int j=1;j<stops.Length;j++)
                if(Elevated(j)!=Elevated(j-1)&&!Fit(sim,p,d,j))return Elevated(j)?j:j-1;
            int leg=0;
            int k=1;
            for(int j=0;j<stops.Length;j++){
                if(!Elevated(j))continue;
                while(k<d.Count-1&&d[k]<stops[j])k++;
                var dir=(p[k]-p[k-1]).normalized;
                var center=p[k-1]+dir*(stops[j]-d[k-1]);
                if(local!=null){
                    var right=local.Right[local.Keys[j]];
                    dir=new Vector3(-right.z,0,right.x);
                    center=p[local.Keys[j]];
                }
                if(!field.RailClear(center-dir*18,center+dir*18,7.55f,overhead))return j;
                center.y=Deck;
                for(int i=0;i<2;i++){
                    float edge=local==null?3.34f:j==0||j==stops.Length-1?1.69f:3.74f;
                    var side=new MetroLanding(center,i==0?dir:-dir,edge,sim.Tiles);
                    if(side.facing==0&&float.IsNaN(side.lift))return j;
                    landings[j*2+i]=side;
                }
            }
            for(k=1;k<p.Count;k++){
                float h0=Height(d[k-1]),h1=Height(d[k]);
                if(Max(h0,h1)<Mouth)continue;
                var a=p[k-1];var b=p[k];
                if(Min(h0,h1)<Mouth){
                    var mouth=Vector3.Lerp(a,b,InverseLerp(h0,h1,Mouth));
                    var extension=(b-a).normalized*8.5f;
                    if(h0<h1)a=mouth-extension;else b=mouth+extension;
                }
                if(field.RailClear(a,b,5.45f,overhead))continue;
                float mid=(d[k-1]+d[k])*.5f;
                while(leg<stops.Length&&mid>stops[leg])leg++;
                if(leg==0)return 0;
                if(leg==stops.Length){leg=0;return stops.Length-1;}
                if(!Elevated(leg))return leg-1;
                if(!Elevated(leg-1))return leg;
                return mid-stops[leg-1]<stops[leg]-mid?leg-1:leg;
            }
            return -1;
        }
        internal bool Elevated(int station)=>(Mask & (1<<station))!=0;
        internal float Platform(int station)=>Elevated(station)?Deck:Tunnel;

        internal float Height(float metres)
        {
            if(Mask==0)return Tunnel;
            int end=1;
            while(end<stops.Length && metres>stops[end])end++;
            if(end==stops.Length)return Platform(end-1);
            float a=Platform(end-1),b=Platform(end);
            if(a==b)return a;
            return grades[end].Height(a>b?metres-stops[end-1]:stops[end]-metres);
        }

        internal static int Remove(int mask,int index)
        {
            int before=(1<<index)-1;
            return (mask&before)|((mask>>1)&~before);
        }
        internal static int Append(int mask,int count)
            =>count>0 && (mask&(1<<(count-1)))!=0 ? mask|(1<<count) : mask;
    }
}
