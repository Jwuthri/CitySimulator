using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // A measuring overlay. The entire parcel and its anchor are deliberately
    // independent of Tile / Footprint. They never enter a city's ownership map.
    [Serializable]
    internal sealed class FrontageStudy
    {
        public int anchor,road;
        public Vector2Int door;
        public List<Vector2Int> ring=new(96);
        internal static Vector2Int Cm(Vector3 p)=>new(RoundToInt(p.x*100),RoundToInt(p.z*100));
        internal static Vector3 Position(Vector2Int p)=>new(p.x*.01f,.55f,p.y*.01f);
        internal static long Cross(Vector2Int a,Vector2Int b,Vector2Int c)=>
            (long)(b.x-a.x)*(c.y-a.y)-(long)(b.y-a.y)*(c.x-a.x);

        internal double Area(){
            long twice=0;
            for(int i=2;i<ring.Count;i++)twice+=Cross(ring[0],ring[i-1],ring[i]);
            return Math.Abs(twice)/20000.0;
        }
        static bool Intersects(Vector2Int a,Vector2Int b,Vector2Int c,Vector2Int d){
            if(Max(a.x,b.x)<Min(c.x,d.x)||Max(c.x,d.x)<Min(a.x,b.x)||
               Max(a.y,b.y)<Min(c.y,d.y)||Max(c.y,d.y)<Min(a.y,b.y))return false;
            return Math.Sign(Cross(a,b,c))*Math.Sign(Cross(a,b,d))<=0&&
                Math.Sign(Cross(c,d,a))*Math.Sign(Cross(c,d,b))<=0;
        }
        internal bool Simple(){
            int n=ring.Count;
            for(int i=0;i<n;i++){
                var a=ring[i];var b=ring[(i+1)%n];
                if(a==b||Min(a.x,a.y)<-800||Max(a.x,a.y)>(N*16-8)*100)return false;
                for(int j=i+2;j<n;j++){
                    if(i==0&&j==n-1)continue;
                    if(Intersects(a,b,ring[j],ring[(j+1)%n]))return false;
                }
            }
            return n>=3&&Area()>=16;
        }
        internal bool Linked(Tile[] map)=>(uint)road<map.Length&&map[road].kind==Kind.Road;
        internal bool Measure(int address,List<Curves.Front> samples,int last,float depth){
            ring.Clear();
            if(last<1||last>=samples.Count||depth<1)return false;
            // Reject folded offsets on the inside of a tight bend. Each
            // back-wall span must advance in the same direction as its curb.
            for(int i=0;i<=last;i++)ring.Add(Cm(samples[i].edge));
            for(int i=last;i>=0;i--){
                var sample=samples[i];
                var back=sample.edge+sample.outward*depth;
                if(i<last){
                    var next=samples[i+1];
                    if(Vector3.Dot(next.edge-back+next.outward*depth,next.edge-sample.edge)<=.5f)return false;
                }
                ring.Add(Cm(back));
            }
            if(!Simple())return false;
            anchor=address;
            road=samples[last/2].road;
            door=ring[last/2];
            return true;
        }
    }
}
