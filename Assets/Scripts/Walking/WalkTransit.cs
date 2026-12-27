using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Only street-height solids. The guideway, canopies and elevated
    // platforms leave the crossing beneath them open.
    internal sealed partial class WalkField
    {
        struct StreetBox
        {
            internal Vector3 center,forward;
            internal float width,depth;
            internal int next;
            internal Vector3 Local(Vector3 p)
            {
                float x=p.x-center.x,z=p.z-center.z;
                return new Vector3(x*forward.z-z*forward.x,0,x*forward.x+z*forward.z);
            }
        }

        // Cell lists share one backing store. No allocations on a query,
        // including for a rotated support extending into a neighbouring tile.
        readonly int[] streetHeads;
        readonly bool[] prepared;
        readonly List<StreetBox> streetBoxes=new List<StreetBox>();
        readonly HashSet<int> shelters=new HashSet<int>();
        internal void Revision(int value,RailNetwork rail=null,BusNetwork buses=null,Transit traffic=null,MetroNetwork metro=null)
        {
            if(revision==value)return;
            revision=value;
            System.Array.Clear(streetHeads,0,streetHeads.Length);
            System.Array.Clear(prepared,0,prepared.Length);
            streetBoxes.Clear();shelters.Clear();
            if(traffic!=null)IndexSignals(traffic.Signals(value));
            rail?.IndexStreetProps(this);
            if(metro!=null)foreach(var line in metro.Lines)line.track?.Profile.IndexSupports(this);
            buses?.IndexStreetProps(this,shelters);
        }

        internal void IndexSignals(JunctionNetwork junctions)
        {
            for(int i=0;i<junctions.Arms.Count;i++){
                var foot=SignalArt.Post(junctions,i,out _);
                Obstacle(foot,Vector3.forward,0,0,.23f,.23f);
            }
        }

        bool TransitObstacle(int cursor,Vector3 a,Vector3 b)
        {
            while(cursor!=0){
                var box=streetBoxes[cursor-1];
                if(box.center.y<=Max(a.y,b.y)+2.05f&&
                    Box(box.Local(a),box.Local(b),0,0,box.width,box.depth))return true;
                cursor=box.next;
            }
            return false;
        }

        internal void Obstacle(Vector3 p,Vector3 forward,float x,float z,float width,float depth)
        {
            var center=p+new Vector3(forward.z,0,-forward.x)*x+forward*z;
            // Include the rotated corners of the expanded rectangle in
            // the broad phase when a box reaches across a cell boundary.
            width+=Radius;depth+=Radius;
            float dx=Abs(forward.z)*width+Abs(forward.x)*depth;
            float dz=Abs(forward.x)*width+Abs(forward.z)*depth;
            int x0=Cell(center.x-dx),x1=Cell(center.x+dx);
            int z0=Cell(center.z-dz),z1=Cell(center.z+dz);
            for(int j=z0;j<=z1;j++)for(int i=x0;i<=x1;i++){
                int id=Index(i,j);
                if((uint)id<streetHeads.Length)AddBox(id,center,forward,width,depth);
            }
        }

        void AddBox(int id,Vector3 center,Vector3 forward,float width,float depth)
        {
            streetBoxes.Add(new StreetBox{center=center,forward=forward,
                width=width,depth=depth,next=streetHeads[id]});
            streetHeads[id]=streetBoxes.Count;
        }

        internal void Portal(Vector3 p,Vector3 dir)
        {
            for(int s=-1;s<=1;s+=2)Obstacle(p,dir,s*4.59f,0,.51f,.73f);
        }

        internal void Shelter(Vector3 p,Vector3 dir,bool compact)
        {
            // BusArt.Stop: merged bench and rear wall, glass wings and sign.
            // Retain the open strip along the front for boarding.
            float w=compact?3.17f:4.63f;
            Obstacle(p,dir,.45f,0,.45f,w*.5f-.1f);
            for(int s=-1;s<=1;s+=2)Obstacle(p,dir,0,s*(w*.5f-.15f),.89f,.1f);
            Obstacle(p,dir,-1.11f,.31f*w,.055f,.055f);
        }
    }

    public sealed partial class RailNetwork
    {
        internal void IndexStreetProps(WalkField field)
        {
            for(int i=0;i<Modes;i++)paths[i].profile?.IndexSupports(field);
            for(int i=Modes;i<LineCount;i++){
                var line=Lines[i];
                if(line.Broken||line.stops.Length<2)continue;
                var path=paths[i];
                // Same arc distances and portal spacing as RailArt.Viaduct.
                int count=Max(1,RoundToInt(path.Length/31f));
                for(int j=0;j<=count;j++){
                    var p=path.At(path.Length*j/count,out var dir);
                    field.Portal(p,dir);
                }
                for(int k=0;k<line.stops.Length;k++){
                    if(!Suitable(line.stops[k]))continue;
                    var p=path.At(TrainCenter(i,path.station[k]),out var dir);
                    for(int s=-1;s<=1;s+=2)field.Obstacle(p,dir,s*4.82f,s*7,1.22f,1.42f);
                }
            }
        }
    }

    public sealed partial class BusNetwork
    {
        internal void IndexStreetProps(WalkField field,HashSet<int> seen)
        {
            // Match BusView's shared-stop and left-hand traffic rules.
            foreach(var line in Lines){
                if(!line.Active)continue;
                for(int j=0;j<line.stops.Length;j++){
                    var p=line.platforms[j];
                    int id=line.stops[j];
                    int direction=(RoundToInt(Atan2(p.heading.x,p.heading.z)*2/PI)+4)&3;
                    if(!seen.Add(id*4+direction))continue;
                    var dir=new Vector3(p.heading.x,0,p.heading.z).normalized;
                    if(dir==Vector3.zero)dir=Vector3.forward;
                    field.Shelter(p.center,measured?.side<0?-dir:dir,
                        (p.center-Curves.Center(tiles,id)).sqrMagnitude>55);
                }
            }
        }
    }
}
