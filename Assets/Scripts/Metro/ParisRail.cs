using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Compiled by Tools/Maps/paris.py. Only the station catalogue is shared.
    // The snapped entrances and dispatch state belong to the current city.
    [Serializable] internal sealed class ParisRail
    {
        [Serializable] internal sealed class Station
        {
            public string name;
            public int x,z;
            [NonSerialized] internal int tile;
        }
        [Serializable] internal sealed class Run
        {
            public int[] indices;
            public Segment[] segments;
            [NonSerialized] internal int line;
        }
        [Serializable] internal sealed class Segment
        {
            public int[] xz;

            // Retain surveyed bends between the two snapped street entrances.
            internal void Append(Vector3 start,Vector3 end,List<Vector3> path,List<float> distances){
                Vector3 Point(int i)=>new Vector3(xz[i],0,xz[i+1]);
                Vector3 a=Point(0),b=Point(xz.Length-2);
                float reach=Min(155,Vector3.Distance(a,b)*.48f);
                for(int i=2;i<xz.Length;i+=2){
                    Vector3 p=Point(i);
                    Vector3 offset=(start-a)*(1-InverseLerp(0,reach,Vector3.Distance(p,a)))+
                        (end-b)*(1-InverseLerp(0,reach,Vector3.Distance(p,b)));
                    p=i==xz.Length-2?end:p+offset;
                    Vector3 last=path[path.Count-1];
                    float length=Vector3.Distance(last,p);
                    if(p!=end&&(length<1||Vector3.Distance(p,end)<1))continue;
                    int n=Max(1,CeilToInt(length/4));
                    float head=distances[distances.Count-1];
                    for(int j=1;j<=n;j++){
                        path.Add(j==n?p:Vector3.Lerp(last,p,j/(float)n));
                        distances.Add(head+length*j/n);
                    }
                }
            }
        }
        [Serializable] internal sealed class Route
        {
            public string name;
            public int colour;
            public Station[] stations;
            public Run[] runs;
            internal string Code=>name.Replace("METRO ","M").Replace("TRAIN ","T ");
        }
        [Serializable] internal sealed class Departure
        {
            public string origin,destination;
            public int x,z,minute;
        }
        public Route[] routes;
        public Departure[] board;
        public string date;
        // One representative train per terminal on the mapped surface track.
        // Its dwell and riders are shared with the regional timetable.
        internal sealed class Terminal{
            internal RegionView.PlatformTrain train;
            internal int first,hub;
        }
        [NonSerialized] internal List<Terminal> terminals;
        // A station building may cover the start of a track. Find a clear
        // stretch long enough to see all seven coaches leave the platform.
        static MapFeature Exposed(MapFeature rail,bool reverse,out float score){
            var map=RealRegion.Current;
            var points=rail.points;
            int n=points.Length;
            Vector3 P(int i)=>points[reverse?n-1-i:i];
            var clear=new List<Vector3>();
            MapFeature best=null;
            float walked=0,span=0,bestScore=float.PositiveInfinity;
            void Keep(){
                if(span<150)return;
                float rank=walked-span-Min(span,800)*.30f;
                if(rank>=bestScore)return;
                bestScore=rank;
                best=new MapFeature{points=clear.ToArray()};
            }
            for(int i=1;i<n;i++){
                Vector3 a=P(i-1),b=P(i);
                float length=Vector3.Distance(a,b);
                if(length<.01f)continue;
                int steps=CeilToInt(length/5);
                for(int j=1;j<=steps;j++){
                    var p=Vector3.Lerp(a,b,j/(float)steps);
                    walked+=length/steps;
                    int x=RoundToInt(p.x/Size),z=RoundToInt(p.z/Size);
                    if(!Inside(x,z)||map.owners[Index(x,z)]>=0){
                        Keep();clear.Clear();span=0;continue;
                    }
                    if(clear.Count>0)span+=length/steps;
                    clear.Add(p);

                }
            }
            Keep();score=bestScore;
            return best;
        }
        internal void Platforms(ParisRegion region){
            terminals=new List<Terminal>();
            for(int a=0,b;a<board.Length;a=b){
                var origin=board[a];b=a+1;
                while(b<board.Length&&board[b].origin==origin.origin)b++;
                var target=new Vector3(origin.x,0,origin.z);
                if(target.x<0||target.x>8176||target.z<0||target.z>8176)continue;
                var candidates=new List<(float score,MapFeature path)>();
                foreach(var chunk in RealRegion.Current.regions){
                    if(chunk==null)continue;
                    foreach(var rail in chunk){
                        if(rail.type!=4||rail.points.Length<2)continue;
                        var p=rail.points[0];var q=rail.points[rail.points.Length-1];
                        float distance=Vector3.Distance(p,q);
                        if(distance<230)continue;
                        float left=Vector3.Distance(p,target),right=Vector3.Distance(q,target);
                        if(Min(left,right)>545||Abs(left-right)<160)continue;
                        var path=Exposed(rail,right<left,out float rank);
                        if(path!=null)candidates.Add((Min(left,right)+rank,path));
                    }
                }
                candidates.Sort((l,r)=>l.score.CompareTo(r.score));
                foreach(var candidate in candidates){
                    var train=new RegionView.PlatformTrain(candidate.path,0x28769b,0);
                    if(terminals.Exists(t=>(t.train.Berth-train.Berth).sqrMagnitude<16)){
                        UnityEngine.Object.Destroy(train.carriage);continue;
                    }
                    int hub=region.lines[31].stops.Find(i=>region.hubs[i].name==origin.origin);
                    terminals.Add(new Terminal{train=train,first=a,hub=hub});break;
                }
            }
        }
        internal Terminal Platform(int index)=>terminals.Find(t=>t.first==index);
        [NonSerialized] MaterialPropertyBlock stride;
        internal void Draw(Camera camera,Material city,float hour,ParisRegion region,StreetModels models){
            int now=ParisRegion.Seconds(hour);
            foreach(var t in terminals){
                float distance=(camera.transform.position-t.train.Berth).sqrMagnitude;
                if(distance>1900*1900)continue;
                var v=region.AtPlatform(t.hub,31,now);
                if(!v.Present)continue;
                t.train.Depart(camera,city,Max(0,Max(v.until,v.after)));
                if(distance>430*430)continue;
                bool leaving=v.ordinal>0;
                int seconds=leaving?now-v.call.arr:v.call.dep-now;
                if(seconds<0||leaving&&seconds>=65)continue;
                int n=Min(56,leaving?v.Exit:v.Board);
                stride??=new MaterialPropertyBlock();
                for(int i=0;i<n;i++){
                    float gap=Clamp01((seconds-i%6)/15f);
                    if(gap<=0)continue;
                    float d=9.3f+(i%7)*18.6f+gap*(i/7-3.5f)*.95f;
                    Vector3 p=t.train.Point(d);
                    var lateral=Vector3.Cross(Vector3.up,(t.train.Point(d+1)-p).normalized);
                    var pos=p+Vector3.up*.1f+lateral*(1.6f+gap*(.85f+(i%3)*.72f));
                    var m=models.Citizen((i+t.hub)%8,t.hub*131+i);
                    stride.SetVector("_Stride",StreetModels.Resident(gap<1?(now*5+i)%24:-1,t.hub*131+i));
                    Graphics.DrawMesh(m.near,Matrix4x4.TRS(pos,Quaternion.LookRotation(leaving?lateral:-lateral),Vector3.one),
                        m.material,0,camera,0,stride);
                }
            }
        }
        internal static bool Enabled=>Bay.World==5 && RealRegion.Active;
        static readonly Route[] service=new Route[MetroNetwork.LineCount];
        internal static int Ink(int i)=>service[i]?.colour??0x72b9e6;
        internal static string Code(int i)=>service[i]?.Code??"–";
        internal static ParisRail Load(){
            var path=Path.Combine(Application.streamingAssetsPath,"Regions","ParisRail.json");
            var data=JsonUtility.FromJson<ParisRail>(File.ReadAllText(path));
            int slot=MetroNetwork.Editable;
            foreach(var route in data.routes)foreach(var run in route.runs){
                if(slot>=service.Length||run.indices.Length>MetroNetwork.MaxStops)
                    throw new InvalidDataException("Paris rail capacity exceeded on "+route.name);
                run.line=slot;service[slot++]=route;
            }
            return data;
        }
    }

    public sealed partial class MetroNetwork
    {
        const int ParisRadius=19;
        internal int ParisEntrance(int x,int z,HashSet<int> used=null){
            if(x<0||x>(N-1)*Size||z<0||z>(N-1)*Size)return -1;
            int best=-1;
            float nearest=240*240;
            for(int j=Max(0,z/Size-15);j<=Min(N-1,z/Size+15);j++)
            for(int i=Max(0,x/Size-15);i<=Min(N-1,x/Size+15);i++){
                int id=Index(i,j);
                if(!Road(id)||(used!=null&&used.Contains(id)))continue;
                var p=Center(id);
                float d=(x-p.x)*(x-p.x)+(z-p.z)*(z-p.z);
                if(d<nearest){best=id;nearest=d;}
            }
            return best;
        }
        void InstallParis(){
            paris=ParisRail.Load();
            foreach(var route in paris.routes){
                var used=new HashSet<int>();
                foreach(var s in route.stations){
                    s.tile=ParisEntrance(s.x,s.z,used);
                    if(s.tile>=0)used.Add(s.tile);
                }
                foreach(var run in route.runs){
                    var stops=new List<int>();
                    foreach(int i in run.indices){
                        var s=route.stations[i];
                        if(s.tile>=0)stops.Add(s.tile);
                        else Debug.LogWarning("No accessible entrance for "+route.name+" / "+s.name);
                    }
                    Lines[run.line]=new MetroLine{stops=stops.ToArray(),operated=true,
                        alignment=stops.Count==run.indices.Length?run.segments:null};
                }
            }
            sim.Region=new ParisRegion(sim,this);
        }
    }
}
