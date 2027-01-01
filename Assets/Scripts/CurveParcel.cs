using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // The native day simulation only needs a small, blittable view of a site.
    // All lengths and offsets except area (m²) and yaw (degrees) are cm.
    internal struct ParcelFit
    {
        internal int address,street;
        internal short x,z,yaw;
        internal ushort span,run,area;
        internal bool Active=>span!=0;
        internal float Width=>span*.01f;
        internal float Depth=>run*.01f;
        internal int Plate=>(span*run+5000)/10000;
        internal Vector3 Offset=>new(x*.01f,0,z*.01f);
        internal Vector3 Center=>Pos(address%N,address/N)+Offset;
    }

    // Stations run from A to B in millionths of the original quadratic.
    // The ring follows the sidewalk, then returns along the rear boundary.
    [Serializable]
    internal sealed partial class CurveParcel
    {
        public int address,street,a,c,b,side,from,to,depth;
        public byte frontageWidth;
        // Keep the generated parking layout stable when reopening older titles.
        public bool compactDrive,sideGarden;
        // Save the original survey independently. The yard owns land but
        // must never change the plate, its local coordinates or its driveway.
        public Vector2Int[] yardBase;
        public int yardWidth,yardSide,yardStation;
        public bool yardStreet;
        public byte yardPlant;
        public byte[] yardMarks;
        internal byte YardAt(int index)=>yardMarks is {Length:>0}?yardMarks[index]:yardPlant;
        [NonSerialized] internal CurveParcel yardOrigin;
        [NonSerialized] internal Vector3[] gardenPoints;

        internal CurveParcel WithYard(Tile[] map,int width,int side,byte plant){
            if(width<2||width>32||side< -1||side>1||yardOrigin!=null||sideGarden||plant>2)return null;
            CurveParcel p;
            if(!free){
                // A side garden can extend the surveyed arc, but may never
                // change which street owns the original front door.
                p=Curves.ResizeBend(map,this,side==0?2:side<0?0:1,side<0?-width:width);
                if(p==null||p.street!=street)return null;
                if(side!=0)p.yardStation=side<0?from:to;
            }else{
                int start=side>0?1:ring.Length-1;
                if(side==0){
                    float best=0;
                    var rear=Quaternion.Euler(0,fit.yaw,0)*Vector3.forward;
                    for(int j=2;j<ring.Length-1;j++){
                        float depth=Vector3.Dot((Point(j)+Point(j+1))*.5f-Portal,rear);
                        if(depth>best&&Vector3.Distance(Point(j),Point(j+1))>4){best=depth;start=j;}
                    }
                    if(best==0)return null;
                }
                var a=ring[start];var b=ring[(start+1)%ring.Length];
                if((b-a).sqrMagnitude<400*400)return null;
                Vector2 dir=((Vector2)(b-a)).normalized;
                Vector2 outward=new Vector2(dir.y,-dir.x)*winding;
                var inset=Vector2Int.RoundToInt(dir*120);
                var offset=Vector2Int.RoundToInt(outward*(width*100));
                var outline=new List<Vector2Int>(ring);
                outline.InsertRange(start+1,new[]{a+inset,a+inset+offset,b-inset+offset,b-inset});
                p=new CurveParcel{free=true,compactDrive=compactDrive,ring=outline.ToArray(),street=street,a=this.a,b=this.b,c=c,frontageWidth=frontageWidth};
                if(p.SurveyShape()!=null)return null;
                // The brush and its planting still use the original inset.
                p.painted=painted;p.rows=rows;p.core=core;
            }
            if(p.fit.area<=fit.area||!p.cells.Contains(address))return null;
            p.yardOrigin=this;p.yardBase=ring;p.yardStreet=streetLot;p.yardWidth=width;p.yardSide=side;
            p.sideGarden=side!=0;p.yardPlant=plant;
            var area=p.fit.area;p.fit=fit;p.frame=frame;p.fit.area=area;p.Assign(address);
            var points=new List<Vector3>();
            var outer=System.Array.ConvertAll(p.ring,q=>new Vector3(q.x*.01f,0,q.y*.01f));
            var inner=System.Array.ConvertAll(ring,q=>new Vector3(q.x*.01f,0,q.y*.01f));
            foreach(int id in p.cells){
                var middle=Pos(id%N,id/N);
                for(int x=-6;x<=6;x+=4)for(int z=-6;z<=6;z+=4){
                    var q=middle+new Vector3(x,0,z);
                    if(Mayor.InWedge(outer,q,1.2f)&&!Mayor.InWedge(inner,q,0)&&!NearEdge(q,1.2f))points.Add(q);
                }
            }
            p.gardenPoints=points.ToArray();
            return p;
        }
        public Vector2Int[] ring;
        [NonSerialized] internal ParcelFit fit;
        [NonSerialized] internal readonly List<int> cells=new();
        internal int Last=>free?1:ring.Length/2-1;
        internal Vector3 Point(int i)=>new(ring[i].x*.01f,0,ring[i].y*.01f);
        internal Vector3 Portal=>yardOrigin!=null?yardOrigin.Portal:free?(Point(0)+Point(1))*.5f:Point(Last/2);
        internal int FrontSeed{
            get{
                var v=Portal;
                return (int)(Geo.Hash(unchecked((uint)(Mathf.RoundToInt(v.x*10)*73856093^Mathf.RoundToInt(v.z*10)*19349663)))&0x7fffffff);
            }
        }
        internal bool Parent(in Tile t)=>Curves.Curved(t)&&t.curveA==a&&t.curveC==c&&t.curveB==b;
        // Geometry caches are read-only once surveyed. Painting replaces the
        // value-type WingPlan, while boundary edits replace the parcel.
        internal CurveParcel DraftCopy(){
            var copy=(CurveParcel)MemberwiseClone();
            copy.ring=(Vector2Int[])ring?.Clone();
            copy.yardBase=(Vector2Int[])yardBase?.Clone();
            copy.yardMarks=(byte[])yardMarks?.Clone();
            return copy;
        }
        internal bool SameQuote(CurveParcel p){
            // Unity serializes an unset array as empty, including on old titles.
            int marks=yardMarks?.Length??0;
            if(marks!=(p.yardMarks?.Length??0))return false;
            for(int i=0;i<marks;i++)if(yardMarks[i]!=p.yardMarks[i])return false;
            if(yardWidth!=p.yardWidth||yardSide!=p.yardSide||yardPlant!=p.yardPlant||free!=p.free||sideGarden!=p.sideGarden||compactDrive!=p.compactDrive||address!=p.address||street!=p.street||a!=p.a||b!=p.b||c!=p.c||side!=p.side||
               from!=p.from||to!=p.to||depth!=p.depth||ring.Length!=p.ring.Length)return false;
            for(int i=0;i<ring.Length;i++)if(ring[i]!=p.ring[i])return false;
            return true;
        }
        // Every strip is convex (checked below). Separating axes permit a
        // common boundary of any length, but never a positive-area overlap.
        internal readonly struct Strip
        {
            readonly Vector2Int p,q,r,s;
            internal Strip(Vector2Int p,Vector2Int q,Vector2Int r,Vector2Int s){
                this.p=p;this.q=q;this.r=r;this.s=s;
            }
            static long Cross(Vector2Int a,Vector2Int b,Vector2Int v)=>
                (long)(b.x-a.x)*(v.y-a.y)-(long)(b.y-a.y)*(v.x-a.x);
            internal bool Convex{
                get{
                    int k=Math.Sign(Cross(p,q,r));
                    return k!=0&&k*Cross(q,r,s)>0&&k*Cross(r,s,p)>0&&k*Cross(s,p,q)>0;
                }
            }
            bool Outside(Vector2Int a,Vector2Int b,int k)=>k*Cross(a,b,p)<=0&&k*Cross(a,b,q)<=0&&
                k*Cross(a,b,r)<=0&&k*Cross(a,b,s)<=0;
            bool Separated(in Strip t){
                int k=Math.Sign(Cross(p,q,r));
                return t.Outside(p,q,k)||t.Outside(q,r,k)||r!=s&&t.Outside(r,s,k)||t.Outside(s,p,k);
            }
            internal bool Overlaps(in Strip t)=>!Separated(t)&&!t.Separated(this);
        }
        int Pieces=>free?triangles.Count:Last;
        Strip Band(int i){
            if(free){
                var face=triangles[i];
                return new Strip(ring[face.x],ring[face.y],ring[face.z],ring[face.z]);
            }
            return new Strip(ring[i],ring[i+1],ring[ring.Length-i-2],ring[ring.Length-i-1]);
        }
        internal bool Intersects(in Strip t){
            for(int i=0;i<Pieces;i++)if(Band(i).Overlaps(t))return true;
            return false;
        }
        internal bool Overlaps(CurveParcel other){
            for(int i=0;i<other.Pieces;i++)if(Intersects(other.Band(i)))return true;
            return false;
        }
        internal bool Survey(FrontageStudy shape){
            if(!shape.Simple())return false;
            ring=shape.ring.ToArray();
            int last=Last;
            for(int i=0;i<last;i++)if(!Band(i).Convex)return false;
            // A straight frame inside ALL front, rear and end supports.
            // Work relative to the front midpoint for precision on large maps.
            var anchor=Portal;
            var normal=Point(ring.Length-1-last/2)-anchor;
            int yaw=RoundToInt(Atan2(normal.x,normal.z)*Rad2Deg);
            var rot=Quaternion.Euler(0,yaw,0);
            var right=rot*Vector3.right;var back=rot*Vector3.forward;
            float front=float.MinValue,rear=float.MaxValue;
            int x0=N,z0=N,x1=-1,z1=-1;
            for(int i=0;i<ring.Length;i++){
                var p=Point(i);
                float z=Vector3.Dot(p-anchor,back);
                if(i<=last)front=Max(front,z);else rear=Min(rear,z);
                int xg=FloorToInt((p.x+8)/Size),zg=FloorToInt((p.z+8)/Size);
                x0=Min(x0,xg);z0=Min(z0,zg);x1=Max(x1,xg);z1=Max(z1,zg);
            }
            float X(int i)=>Vector3.Dot(Point(i)-anchor,right);
            int left=X(0)<X(last)?0:last,rt=last-left;
            float low=Max(X(left),X(ring.Length-left-1)),high=Min(X(rt),X(ring.Length-rt-1));
            // An inside bend must progress monotonically along the facade.
            for(int i=1;i<=last;i++){
                if((X(i)-X(i-1))*(rt-left)<=0||
                    (X(ring.Length-i-1)-X(ring.Length-i))*(rt-left)<=0)return false;
            }
            int width=FloorToInt((high-low-.64f)*100),length=FloorToInt((rear-front-.64f)*100);
            if(width<600||length<990||width>10800||length>10800)return false;
            var center=anchor+right*((low+high)*.5f)+back*((front+rear)*.5f);
            fit=new ParcelFit{span=(ushort)width,run=(ushort)length,yaw=(short)yaw,
                street=street,area=(ushort)RoundToInt((float)shape.Area())};
            frame=center;
            return IndexCells(x0,x1,z0,z1);
        }
        bool IndexCells(int x0,int x1,int z0,int z1){
            for(int z=z0;z<=Min(N-1,z1);z++)for(int x=x0;x<=Min(N-1,x1);x++){
                int l=x*1600-800,m=z*1600-800;
                if(Intersects(new Strip(new(l,m),new(l+1600,m),new(l+1600,m+1600),new(l,m+1600))))
                    cells.Add(Index(x,z));
            }
            return cells.Count>0;
        }
        [NonSerialized] internal Vector3 frame;
        internal void Assign(int id){
            address=fit.address=id;
            var d=frame-Pos(id%N,id/N);
            fit.x=(short)RoundToInt(d.x*100);fit.z=(short)RoundToInt(d.z*100);
        }
        internal Tile Plan(Tile t){
            t.lotWidth=t.lotDepth=1;t.west=t.south=0;
            t.parcel=fit;t.curveA=a;t.curveC=c;t.curveB=b;
            if(!t.rules.Planned)t.rules=LotRules.Preset(t.design==1?1:t.design==3?3:2);
            t.wings=painted?InitialPlan(t.rules,t.design,((address%N+address/N)&1)!=0):
                t.rules.Layout(t.rules.minFloors,t.design,((address%N+address/N)&1)!=0,fit.span,fit.run,compactDrive);
            return t;
        }
    }

    // One address per taxpayer, many sites per touched cell. The weak key
    // keeps imports, live cities and discarded test worlds independent.
    internal sealed class ParcelBook
    {
        static readonly ConditionalWeakTable<Tile[],ParcelBook> books=new();
        internal static ParcelBook For(Tile[] map)=>books.GetValue(map,_=>new ParcelBook());
        internal readonly Dictionary<int,CurveParcel> sites=new();
        readonly Dictionary<int,List<CurveParcel>> index=new();
        internal bool Occupied(int cell)=>index.ContainsKey(cell);
        internal bool At(int cell,out List<CurveParcel> found)=>index.TryGetValue(cell,out found);
        internal bool BlocksRoad(int cell,int a,int c,int b){
            if(At(cell,out var list))foreach(var p in list)if(p.a!=a||p.b!=b||p.c!=c)return true;
            return false;
        }
        internal void Add(Tile[] map,CurveParcel p){
            sites.Add(p.address,p);
            map[p.address].parcel=p.fit;
            foreach(int id in p.cells){
                if(!At(id,out var bucket))index.Add(id,bucket=new List<CurveParcel>(2));
                bucket.Add(p);
            }
        }
        internal void Remove(int address){
            var p=sites[address];
            sites.Remove(address);
            foreach(int id in p.cells){
                var bucket=index[id];
                bucket.Remove(p);
                if(bucket.Count==0)index.Remove(id);
            }
        }
        internal CurveParcel[] Capture(){
            var a=new CurveParcel[sites.Count];
            sites.Values.CopyTo(a,0);
            Array.Sort(a,(x,y)=>x.address.CompareTo(y.address));
            return a;
        }
    }
}
