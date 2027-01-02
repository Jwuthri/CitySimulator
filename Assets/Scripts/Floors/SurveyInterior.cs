using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class FloorPlan
    {
        internal SurveyInterior Surveyed;
        internal SiteGrid Site;
        internal bool Basement;
        internal ParcelFit Plot;
        internal int RoomCount(int level)=>level==0&&Surveyed!=null?Surveyed.streetRooms:Rooms.Length;
        internal bool FitSurvey(BlockEnvelope shell,Tile tile,Citizen person,int identity){
            if(shell==null)return false;
            int floors=Max(1,tile.wings.Tallest);
            float pitch=WingPlan.Pitch(tile.kind);
            int steps=CeilToInt(pitch/.36f);
            var layout=SurveyInterior.For(shell,floors>1,steps);
            if(layout.rooms.Count==0)return false;
            Surveyed=layout;Basement=tile.district.basement;Site=tile.wings.site;Plot=tile.parcel;
            Origin=tile.parcel.Center;Yaw=tile.parcel.yaw;
            Floors=floors;Pitch=pitch;Steps=steps;Tread=.255f;
            Bounds=layout.bounds;Width=SourceWidth=Bounds.width;Depth=SourceDepth=Bounds.height;
            SourceHeight=Height;
            Entrance=new Vector3(shell.doorX,0,shell.doorZ);
            Lobby=Hall=layout.lobby;Landing=layout.landing;Stairs=layout.stairs;Elevator=layout.lift;
            house=shell.detached;
            Rooms=new FloorRoom[layout.rooms.Count];
            labels=new string[Floors][];
            Allocate(person,identity);
            for(int i=0;i<Rooms.Length;i++){
                var r=layout.rooms[i];
                Rooms[i]=new FloorRoom(i,r.Bounds,r.Door,r.Target,Label(TargetFloor,i),Use(TargetFloor,i));
            }
            Unit=Rooms[TargetRoom].Label;
            return true;
        }
    }

    // Slabs are cut from the actual roof triangles. The half-metre lattice
    // below is only for locating clear rooms and routing between thresholds.
    internal sealed class SurveyInterior
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BlockEnvelope,SurveyInterior> cache=new();
        internal static SurveyInterior For(BlockEnvelope shell,bool high,int steps)=>
            cache.GetValue(shell,s=>new SurveyInterior(s,high,steps));
        internal readonly BlockEnvelope shell;
        internal readonly Rect bounds,lobby;
        internal Rect stairs,lift,landing;
        internal readonly List<FloorRoom> rooms=new();
        internal readonly List<Vector2> lower,upper;
        internal readonly List<Rect> groundRuns=new(),upperRuns=new();
        readonly int w,h,start;
        bool[] clear;
        readonly bool[] streetClear,upperClear;
        internal readonly int streetRooms;
        readonly int[] parent,queue;
        readonly List<int> stops=new();
        readonly Vector2 origin;
        const float step=.5f;

        SurveyInterior(BlockEnvelope shape,bool high,int steps){
            shell=shape;
            var lo=shape.roof[0];var hi=lo;
            foreach(var v in shape.roof){lo=Vector2.Min(lo,v);hi=Vector2.Max(hi,v);}
            bounds=new Rect(lo,hi-lo);
            origin=lo+Vector2.one*.25f;
            w=CeilToInt(bounds.width*2);h=CeilToInt(bounds.height*2);
            clear=new bool[w*h];parent=new int[w*h];queue=new int[w*h];
            float best=float.MaxValue;
            var entry=new Vector2(shape.doorX,shape.doorZ+.65f);
            for(int i=0;i<clear.Length;i++){
                var p=Point(i);
                if(!shape.Inside(p)||shape.Clearance(p)<.36f||Garage(p.x,.36f))continue;
                clear[i]=true;
                float d=(p-entry).sqrMagnitude;
                if(d<best){best=d;start=i;}
            }
            if(best==float.MaxValue)return;
            lobby=new Rect(Point(start)-Vector2.one*.45f,Vector2.one*.9f);
            Flood(start);
            int rise=CeilToInt((steps*.255f+1)*2);
            // A combined stair and lift bank is preferred. A shallow lot
            // may have space only for a lift along one of its shorter sides.
            for(int trial=0;trial<(high?5:1);trial++){
                bool both=trial==0;
                int a=both?11:6,b=both?rise:5;
                if(high&&!Core(a,b,both,trial))continue;
                Pack(10,9);Pack(7,7);Pack(6,6);
                if(rooms.Count==0)Pack(5,6);
                // A narrow house beside a garage can still fit a 2 x 3 m
                // room alongside the metre-wide access path.
                if(rooms.Count==0&&bounds.width<=10.01f){
                    Pack(4,6);
                    // Long single-storey studios can place the bed lengthwise.
                    if(!high&&rooms.Count==0)Pack(3,8);
                }
                if(rooms.Count!=0)break;
                if(!high)return;
                int core=Index(landing.min+new Vector2(.25f,1.25f));
                Mark(core%w,core/w,a,b,true);
                stops.Clear();stairs=lift=landing=default;Flood(start);
            }
            if(rooms.Count==0)return;
            streetRooms=rooms.Count;
            streetClear=clear;
            // An arcade removes floor space only at street level. Keep all
            // existing doors, then fit additional rooms on the bridge above it.
            if(high&&shape.garageRight>shape.garageLeft){
                clear=(bool[])streetClear.Clone();
                for(int i=0;i<clear.Length;i++){
                    var p=Point(i);
                    if(Garage(p.x,.36f)&&shell.Inside(p)&&shell.Clearance(p)>=.36f)clear[i]=true;
                }
                Pack(10,9);Pack(7,7);Pack(6,6);
            }
            upperClear=clear;
            upper=new List<Vector2>(shape.roof);
            if(high){
                if(stairs.width>0)upper=Subtract(upper,stairs);
                upper=Subtract(upper,lift);
            }
            lower=shape.garageRight>shape.garageLeft?
                Subtract(upper,Rect.MinMaxRect(shape.garageLeft,lo.y-1,shape.garageRight,hi.y+1)):upper;
            Runs(false,upperRuns);Runs(true,groundRuns);
        }
        bool Garage(float x,float r)=>x>=shell.garageLeft-r&&x<=shell.garageRight+r;
        Vector2 Point(int i)=>origin+new Vector2(i%w,i/w)*step;
        int Index(Vector2 p)=>Clamp(RoundToInt((p.x-origin.x)*2),0,w-1)+w*Clamp(RoundToInt((p.y-origin.y)*2),0,h-1);
        bool Free(int x,int z,int a,int b){
            for(int j=z;j<z+b;j++)for(int i=x;i<x+a;i++)if(!clear[i+j*w])return false;
            return true;
        }
        void Mark(int x,int z,int a,int b,bool value){
            for(int j=z;j<z+b;j++)for(int i=x;i<x+a;i++)clear[i+j*w]=value;
        }
        int Flood(int from){
            System.Array.Clear(parent,0,parent.Length);
            if(!clear[from])return 0;
            int n=1;queue[0]=from;parent[from]=from+1;
            for(int k=0;k<n;k++){
                int i=queue[k];
                void Push(int j){
                    if(clear[j]&&parent[j]==0){queue[n++]=j;parent[j]=i+1;}
                }
                if(i%w!=0)Push(i-1);
                if(i%w<w-1)Push(i+1);
                if(i>=w)Push(i-w);
                if(i+w<parent.Length)Push(i+w);
            }
            return n;
        }
        bool Core(int a,int b,bool both,int trial){
            int chosen=-1;float best=float.MaxValue;
            for(int z=2;z+b<=h;z++)for(int x=0;x+a<=w;x++){
                int i=z*w+x;
                if(parent[i]==0||!Free(x,z-2,a,b+2))continue;
                if(start%w>=x&&start%w<x+a&&start/w>=z&&start/w<z+b)continue;
                // Tuck the core against an edge, leaving the longer run
                // clear for apartments even in shallow street-front buildings.
                float cost=(Point(i)+new Vector2(a*.25f,0)-Point(start)).magnitude;
                if(x>0&&Free(x-1,z,1,b)&&x+a<w&&Free(x+a,z,1,b))cost+=32;
                if(z+b<h&&Free(x,z+b,a,1))cost+=16;
                if(trial>1)cost=trial==2?x+z*.01f:trial==3?-x+z*.01f:-z+x*.01f;
                if(cost<best){chosen=i;best=cost;}
            }
            if(chosen<0)return false;
            int col=chosen%w,row=chosen/w;
            Mark(col,row,a,b,false);
            var p=Point(chosen)-Vector2.one*.25f;
            landing=new Rect(p.x,p.y-1,a*step,1);
            lift=new Rect(landing.xMax-2.6f,p.y,2.56f,2.4f);
            if(both)stairs=new Rect(p.x,p.y,2.84f,b*step);
            Flood(start);
            for(int i=0;i<a;i++)stops.Add(chosen-w+i);
            if(parent[chosen-w]!=0)return true;
            Mark(col,row,a,b,true);stops.Clear();stairs=lift=landing=default;Flood(start);return false;
        }
        void Pack(int a,int b){
            int reachable=Flood(start);
            for(int z=0;z+b<=h&&rooms.Count<96;z++)for(int x=0;x+a<=w&&rooms.Count<96;x++){
                int id=z*w+x;
                if(parent[id]==0||!Free(x,z,a,b))continue;
                var r=new Rect(Point(id)-Vector2.one*.25f,new Vector2(a,b)*step);
                if(r.Overlaps(lobby)||r.Overlaps(landing))continue;
                int row=Index(r.center)/w*w;
                bool left=x>=2&&parent[row+x-2]!=0;
                bool right=x+a+1<w&&parent[row+x+a+1]!=0;
                if(!left&&!right)continue;
                Mark(x,z,a,b,false);
                int n=Flood(start);
                bool ok=n>=reachable-a*b-2||rooms.Count==0&&a<=6;
                foreach(int s in stops)if(parent[s]==0)ok=false;
                left=left&&parent[row+x-2]!=0;
                right=right&&parent[row+x+a+1]!=0;
                if(!ok||!left&&!right){
                    Mark(x,z,a,b,true);Flood(start);continue;
                }
                int side=left?1:-1;
                int access=row+(left?x-2:x+a+1);
                stops.Add(access);stops.Add(access+side);
                var door=new Vector3(left?r.xMin:r.xMax,0,r.center.y);
                rooms.Add(new FloorRoom(rooms.Count,r,door,door+Vector3.right*side*1.12f,null,default));
                reachable=n;x+=a-1;
            }
        }

        internal Vector3 Threshold(int room,float y){
            var r=rooms[room];
            return r.Door+Vector3.up*y-Vector3.right*r.Side*.75f;
        }
        internal void Path(Vector3 a,Vector3 b,System.Action<Vector3> visit){
            int to=Index(new Vector2(b.x,b.z)),i=Index(new Vector2(a.x,a.z));
            lock(this){
                clear=a.y<.1f?streetClear:upperClear;
                Flood(to);
                if(parent[i]==0)throw new System.InvalidOperationException("Disconnected floor threshold");
                int prev=0;
                while(i!=to){
                    int next=parent[i]-1;
                    if(next-i!=prev){var p=Point(i);visit(new Vector3(p.x,a.y,p.y));}
                    prev=next-i;i=next;
                }
                var end=Point(to);visit(new Vector3(end.x,a.y,end.y));visit(b);
            }
        }
        void Runs(bool ground,List<Rect> runs){
            for(int z=0;z<h;z++){
                int begin=-1;
                for(int x=0;x<=w;x++){
                    var p=Point(z*w+x);
                    if(x<w&&(!ground||!Garage(p.x,0))&&shell.Inside(p)){
                        if(begin<0)begin=x;
                    }else if(begin>=0){
                        runs.Add(new Rect(bounds.xMin+begin*step,bounds.yMin+z*step,(x-begin)*step,step));begin=-1;
                    }
                }
            }
        }
        // Peel off four half-planes. Only the polygon remaining inside
        // all four cuts belongs to the shaft or street-level drive.
        static List<Vector2> Subtract(List<Vector2> source,Rect hole){
            var output=new List<Vector2>();
            var a=new List<Vector2>(8);var b=new List<Vector2>(8);var keep=new List<Vector2>(8);
            for(int k=0;k<source.Count;k+=3){
                a.Clear();a.Add(source[k]);a.Add(source[k+1]);a.Add(source[k+2]);
                for(int cut=0;cut<4&&a.Count>2;cut++){
                    int axis=cut/2;
                    bool min=(cut&1)==0;
                    float line=min?hole.min[axis]:hole.max[axis];
                    b.Clear();keep.Clear();
                    for(int i=0;i<a.Count;i++){
                        var p=a[i];var q=a[(i+1)%a.Count];
                        bool inside=min?p[axis]>=line:p[axis]<=line;
                        (inside?b:keep).Add(p);
                        if(inside!=(min?q[axis]>=line:q[axis]<=line)){
                            var t=Vector2.LerpUnclamped(p,q,(line-p[axis])/(q[axis]-p[axis]));
                            b.Add(t);keep.Add(t);
                        }
                    }
                    for(int i=2;i<keep.Count;i++){output.Add(keep[0]);output.Add(keep[i-1]);output.Add(keep[i]);}
                    (a,b)=(b,a);
                }
            }
            return output;
        }
    }
}
