using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static System.Math;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        struct Amenities {
            internal int retail,school,clinic,park,smoke,jobs;
            internal bool waterfront,bus;
        }
        Amenities[] access;
        bool locationDirty=true,filters,outreach;
        static HashSet<Vector2Int> shores;
        // Trace all water rings once, independently of rendered chunks. The
        // coordinates are the same 16 m grid used for the centre's coast bonus.
        static HashSet<Vector2Int> Shoreline(){
            var result=new HashSet<Vector2Int>();
            using var f=new BinaryReader(File.OpenRead(System.IO.Path.Combine(Application.streamingAssetsPath,"Regions","ParisWorld.bin")));
            if(f.ReadInt32()!=0x57504d31)throw new InvalidDataException("Paris survey version");
            var chunks=new (int x,int z,int size)[f.ReadInt32()];
            for(int i=0;i<chunks.Length;i++)chunks[i]=(f.ReadInt32(),f.ReadInt32(),f.ReadInt32());
            byte[] buffer=Array.Empty<byte>();
            foreach(var c in chunks){
                if(buffer.Length<c.size)buffer=new byte[c.size];
                int read=0;
                while(read<c.size){
                    int bytes=f.Read(buffer,read,c.size-read);
                    if(bytes==0)throw new EndOfStreamException();
                    read+=bytes;
                }
                for(int p=0;p<c.size;){
                    int type=buffer[p],n=BitConverter.ToUInt16(buffer,p+5),rings=BitConverter.ToUInt16(buffer,p+7);
                    int triangles=BitConverter.ToInt32(buffer,p+9),points=p+13,ends=points+4*n;
                    p=ends+2*(rings+triangles);
                    if(type!=6)continue;
                    Vector2 Point(int i)=>new Vector2(c.x*32+BitConverter.ToInt16(buffer,points+4*i)/256f,
                        c.z*32+BitConverter.ToInt16(buffer,points+4*i+2)/256f);
                    for(int j=0;j<rings;j++){
                        int a=BitConverter.ToUInt16(buffer,ends+2*j),b=j+1==rings?n:BitConverter.ToUInt16(buffer,ends+2*j+2);
                        var prev=Point(b-1);
                        for(int k=a;k<b;k++){
                            var next=Point(k);
                            int steps=Max(1,Mathf.CeilToInt(Vector2.Distance(prev,next)*2));
                            for(int t=0;t<steps;t++)result.Add(Vector2Int.RoundToInt(Vector2.Lerp(prev,next,t/(float)steps)));
                            prev=next;
                        }
                    }
                }
            }
            return result;
        }

        void PrepareValues(){
            if(!locationDirty&&filters==sim.State.Filters&&outreach==sim.State.Outreach)return;
            shores??=Shoreline();
            filters=sim.State.Filters;outreach=sim.State.Outreach;
            access=new Amenities[coreStart-surveyCount];
            const int span=96;
            var buckets=new Dictionary<Vector2Int,int>();
            var next=new int[access.Length];
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(a.kind!=Kind.Homes)continue;
                var cell=ParisWorld.Address(a.point);
                access[j-surveyCount].waterfront=shores.Contains(cell)||shores.Contains(cell+Vector2Int.left)
                    ||shores.Contains(cell+Vector2Int.right)||shores.Contains(cell+Vector2Int.up)||shores.Contains(cell+Vector2Int.down);
                var key=new Vector2Int(Mathf.FloorToInt(a.point.x/span),Mathf.FloorToInt(a.point.z/span));
                buckets.TryGetValue(key,out next[j-surveyCount]);buckets[key]=j;
            }
            void Spread(Vector3 p,int hub,Kind kind,int radius,int amount){
                if(radius<=0)return;
                int m=radius*Grid.Size;
                for(int x=Mathf.FloorToInt((p.x-m)/span);x<=Mathf.FloorToInt((p.x+m)/span);x++)
                for(int z=Mathf.FloorToInt((p.z-m)/span);z<=Mathf.FloorToInt((p.z+m)/span);z++){
                    if(!buckets.TryGetValue(new Vector2Int(x,z),out int first))continue;
                    for(int j=first;j!=0;j=next[j-surveyCount]){
                        ref var a=ref places[j];
                        float d=(a.point-p).sqrMagnitude;
                        if(d>m*m)continue;
                        ref var v=ref access[j-surveyCount];
                        int value=Max(1,(int)(amount*(1-d/(m*m))));
                        if(kind==Kind.Industry)v.smoke=Min(100,v.smoke+value);
                        else if(kind==Kind.Park)v.park=Max(v.park,value);
                        else if(kind==Kind.Road)v.bus=true;
                        else if(hub!=a.hub||!a.connected)continue;
                        else if(kind==Kind.Shops)v.retail+=value;
                        else if(kind==Kind.Clinic)v.clinic=Max(v.clinic,value);
                        else if(kind==Kind.School)v.school=Max(v.school,value);
                    }
                }
            }
            // One multi-source search on the street graph. Stop at the
            // furthest distance that changes an appraisal.
            if(++epoch==int.MaxValue){Array.Clear(mark,0,mark.Length);epoch=1;}
            heapSize=0;
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(!a.Open)continue;
                if(a.posts>0){
                    float distance=Door(j);
                    if(mark[a.node]!=epoch||distance<cost[a.node])QueueNode(a.node,-1,distance,-1);
                }
                if(a.kind==Kind.Offices)continue;
                var t=Building(j);
                if(a.kind==Kind.Industry)Spread(a.point,a.hub,a.kind,5,filters?Catalog.Emissions(t)*2/5:Catalog.Emissions(t));
                if(a.kind==Kind.Shops)Spread(a.point,a.hub,a.kind,5,8+2*Min(3,(int)t.level));
                if(Catalog.Mixed(t))Spread(a.point,a.hub,Kind.Shops,4,5+Min(3,(int)t.level));
                if(a.kind==Kind.Clinic||a.kind==Kind.School||a.kind==Kind.Park)
                    Spread(a.point,a.hub,a.kind,Catalog.Reach(t,outreach),100);
                if(a.kind==Kind.Road&&t.busMask!=0)Spread(a.point,a.hub,Kind.Road,5,1);
            }
            while(heapSize>0)Expand(PopNode(),-1,24*Grid.Size,true);
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(a.kind==Kind.Homes)access[j-surveyCount].jobs=a.connected&&mark[a.node]==epoch?
                    Min(50,(int)((cost[a.node]+Door(j))/Grid.Size)):50;
            }
            locationDirty=false;
        }
        ulong LocalRail(int home){
            ref var a=ref places[home];
            if(!a.connected||Access(home)>800)return 0;
            uint mask=hubs[a.hub].mask;
            return (mask&0x1ffffu)|((ulong)(mask>>17)<<32);
        }
        internal Site LocalValue(int home,ref Tile t){
            ref var v=ref access[home-surveyCount];
            int flow=t.connected?Max(0,streets[places[home].node].flow):0;
            var s=new Site{Retail=v.retail,Park=v.park,School=v.school,Clinic=v.clinic,Pollution=v.smoke,
                Coast=v.waterfront?9:0,WorkDistance=v.jobs,Traffic=100*flow/(115+flow)};
            t.park=s.Park>0;t.health=s.Clinic>0;t.education=s.School>0;
            t.traffic=s.Traffic;t.pollution=s.Pollution;
            t.value=Clamp(DevelopmentJob.LocationValue(t,s,out _,out _,out _,out _,out _)+5*t.quality+t.siteScore.Value,0,100);
            return s;
        }
    }
}
