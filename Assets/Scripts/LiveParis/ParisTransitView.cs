using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Ride=Haven.ParisTransit.Ride;
using Path=Haven.ParisTransit.Path;
using Line=Haven.ParisTransit.Line;

namespace Haven
{
    internal sealed class ParisTransitView : IDisposable
    {
        internal readonly ParisTransit localNetwork,mainline;
        internal bool LongDistance=>mode>=ParisTransit.Tgv;
        internal ParisTransit network=>LongDistance?mainline:localNetwork;
        internal int direction; // 0 both, 1 arrivals, 2 departures
        internal int mode;
        internal string filter="";
        internal bool routes=true,markers=true,follow,busInput;
        internal Ride selected,upcoming;
        internal readonly List<Ride> matches=new();
        internal readonly List<Path> paths=new();
        internal readonly List<Line> rail=new();
        internal int matchedLines;
        readonly Dictionary<(Line,bool),Mesh> models=new();
        readonly HashSet<Path> seen=new();
        readonly HashSet<Line> lines=new();
        readonly InstanceStream fleetBatches=new(false);
        readonly Mesh guides=new(){name="Paris • scheduled routes"};
        readonly Material ink=new(Resources.Load<Shader>("GuideInk"));
        readonly Material trains=new(Resources.Load<Shader>("MetroRail")){renderQueue=3051};
        readonly Geo geo=new();
        Vector3 origin,traceCenter;
        float traceWidth;
        double sortAgain;
        bool rebuild;
        internal ParisTransitView(ParisTransit network,ParisTransit trainsTable){
            localNetwork=network;mainline=trainsTable;
            ink.SetFloat("_Through",.82f);
            trains.SetFloat("_DepthWrite",1);
            trains.SetFloat("_Opacity",1);
            foreach(var line in network.lines)if(line.mode!=ParisTransit.Bus)rail.Add(line);
            int Seq(Line line){
                if(line.Regional)return line.name[0];
                string code=line.name.TrimStart('T').TrimEnd('a','b','B');
                return int.TryParse(code,out int n)?n*2+(line.name.EndsWith("b",StringComparison.OrdinalIgnoreCase)?1:0):99;
            }
            rail.Sort((a,b)=>a.mode!=b.mode?a.mode.CompareTo(b.mode):Seq(a).CompareTo(Seq(b)));
        }
        internal void Clear(){
            selected=null;follow=false;sortAgain=0;busInput=false;
        }
        internal void Select(Ride ride){
            selected=ride;follow=true;sortAgain=0;
        }
        internal void Filter(int kind,string route,int way=0){
            Clear();mode=kind;filter=route;direction=way;upcoming=null;
        }
        internal bool Accept(Line line)=>mode==line.mode&&
            (filter.Length==0||string.Equals(filter,line.name,StringComparison.OrdinalIgnoreCase));
        internal bool Accept(Ride v)=>Accept(v.Line)&&(direction==0||v.path.inbound==(direction==1));

        internal void Update(DateTimeOffset local,Vector3 center,bool open){
            localNetwork.Tick(local);
            mainline?.Tick(local);
            if(!open)return;
            if(selected!=null){
                selected=network.Continue(selected);
                if(selected==null)Clear();
            }
            double now=local.ToUnixTimeMilliseconds()*.001;
            // A history seek can move back before the last sort. Refresh
            // the list with the reindexed services on that very frame.
            if(now>=sortAgain-2&&now<sortAgain&&(center-origin).sqrMagnitude<150*150)return;
            sortAgain=now+2;origin=center;
            matches.Clear();lines.Clear();
            foreach(var v in network.active)if(Accept(v)){
                matches.Add(v);lines.Add(v.Line);
            }
            matchedLines=lines.Count;
            upcoming=LongDistance&&matches.Count==0?network.NextTrain(local.Date,mode,direction):null;
            matches.Sort((a,b)=>(a.position-center).sqrMagnitude.CompareTo((b.position-center).sqrMagnitude));
            // A selected journey always draws its own stop pattern, including
            // express sections and short turns. Background paths share shapes.
            seen.Clear();paths.Clear();
            if(selected!=null)paths.Add(selected.path);
            else foreach(var v in matches){
                if(seen.Add(v.path))paths.Add(v.path);
                if(mode==ParisTransit.Bus&&filter.Length==0&&paths.Count>=36)break;
            }
            rebuild=true;
        }

        Mesh Model(Line line,bool cab){
            if(models.TryGetValue((line,cab),out var item))return item;
            // Retain a bounded rolling set of liveries while exploring the region.
            if(models.Count>=100){
                foreach(var mesh in models.Values)UnityEngine.Object.Destroy(mesh);
                models.Clear();
            }
            geo.Clear();
            var paint=Geo.C(line.colour);
            if(line.mode==ParisTransit.Bus)item=BusArt.CoachMesh(geo,0,1,line.name,paint);
            else if(line.mode>=ParisTransit.Tram)
                ParisRollingStock.Build(geo,line,cab);
            else{
                MetroArt.Car(geo,paint,cab);
                MetroArt.Saloon(geo,paint,true,true);
                // The standard mesh has openings for the playable city's
                // separate platform door animation. Close them in transit view.
                for(int side=-1;side<=1;side+=2)
                for(int end=-1;end<=1;end+=2)
                for(int leaf=-1;leaf<=1;leaf+=2){
                    float z=2.78f*end+.36f*leaf;
                    geo.Box(1.44f*side,1.88f,z,.095f,2.16f,.69f,paint);
                    geo.Box(1.49f*side,2.2f,z,.024f,1.08f,.55f,Geo.C(0x19394a));
                    geo.Box(1.49f*side,1.07f,z,.024f,.16f,.66f,Geo.C(0xe4edea));
                }
            }
            if(line.mode!=ParisTransit.Bus)item=geo.Bake();
            item.name="Paris • "+line.Label;item.UploadMeshData(true);
            models.Add((line,cab),item);
            return item;
        }
        void DrawRide(Camera cam,Material street,Ride v,bool background=false){
            var line=v.Line;
            if(line.ferry){
                if(!models.TryGetValue((line,true),out var hull))
                    models[(line,true)]=hull=ParisSeine.Vessel(0);
                var dir=v.path.Tangent(v.metres,8);
                if(dir.sqrMagnitude>.01f)Graphics.DrawMesh(hull,v.position,Quaternion.LookRotation(dir),street,0,cam);
                return;
            }
            bool bus=line.mode==ParisTransit.Bus,tram=line.mode==ParisTransit.Tram;
            if(bus&&(v.path.bearing==null||v.path.Outside(v.metres)))return;
            var (n,size)=ParisRollingStock.Formation(line);
            float offset=ParisRollingStock.TrackOffset(line);
            float centerMetres=v.metres;
            if(line.Mainline){
                // The published terminal point represents a stop at the
                // buffer end. Keep the full formation on the platform.
                float half=n*size*.5f;
                float gap=v.path.inbound?v.path.at[^1]-v.metres:v.metres;
                centerMetres+=(v.path.inbound?-1:1)*Max(0,half-.25f*gap);
            }
            for(int j=0;j<n;j++){
                float m=centerMetres+((n-1)*.5f-j)*size;
                float at=Clamp(m,0,v.path.length[^1]);
                var forward=v.path.Heading(at,size*.38f);
                if(forward.sqrMagnitude<.4f)continue;
                var center=v.path.Point(at)+(m-at)*forward+Vector3.up*(bus?0:.29f);
                center+=MappedStreets.Right(forward)*offset;
                var rotation=Quaternion.LookRotation(j>0&&j==n-1?-forward:forward);
                var scale=line.mode>=ParisTransit.Tram?Vector3.one:
                    new Vector3(1,line.mode==ParisTransit.Rer?1.16f:1,size/(bus?8.5f:11.2f));
                fleetBatches.Add(cam,Model(line,j==0||j==n-1),background||bus||tram&&v!=selected?street:trains,
                    Matrix4x4.TRS(center,rotation,scale));
            }
        }
        internal static Color32 Tint(Line line){
            Color32 c=Geo.C(line.colour,255);
            if(Max(c.r,Max(c.g,c.b))<150)c=Color32.Lerp(c,Color.white,.28f);
            return c;
        }
        void Trace(Vector3 center,float width,float reach){
            traceCenter=center;traceWidth=width;rebuild=false;geo.Clear();
            foreach(var p in paths){
                var c=Tint(p.line);c.a=selected==null?(byte)169:(byte)240;
                bool rails=width<=1.6f&&p.line.mode>=ParisTransit.Tram;
                int j=Array.BinarySearch(p.length,p.at[0]);
                j=j<0?~j:j+1;
                Vector3 a=p.Point(Max(p.length[0],p.at[0]))+Vector3.up*.24f;
                for(;j<p.points.Length;j++){
                    bool last=p.length[j]>=p.at[^1];
                    var b=(last?p.Point(p.at[^1]):p.points[j])+Vector3.up*.24f;
                    var delta=b-a;
                    if((a-center).sqrMagnitude<reach*reach&&delta.sqrMagnitude>.01f){
                        var right=MappedStreets.Right(delta.normalized)*width;
                        var tail=delta.normalized*Min(width*.34f,1);
                        geo.Quad(a-right-tail,a+right-tail,b+right+tail,b-right+tail,c);
                        if(rails)ParisRollingStock.Track(geo,p.line,a,b,delta.normalized);
                    }
                    a=b;
                    if(last)break;
                }
            }
            geo.Write(guides);
        }
        internal void Draw(Camera cam,Material street,Vector3 center,float distance,bool open){
            if(open&&routes){
                float width=distance<200?.64f:distance<550?1.6f:distance<1600?3.8f:distance<4400?9:18;
                // The selected tram uses the rail cutaway so that roofs and
                // trees do not hide it. Other street traffic stays occluded.
                bool surface=mode is ParisTransit.Bus or ParisTransit.Tram;
                if(surface&&distance<200)width=.31f;
                float through=mode==ParisTransit.Tram&&selected!=null?.38f:.03f;
                ink.SetFloat("_Through",surface?Lerp(through,.65f,InverseLerp(180,1100,distance)):.82f);
                if(rebuild||traceWidth!=width||(center-traceCenter).sqrMagnitude>400*400)
                    Trace(center,width,Max(1900,distance*3));
                if(guides.vertexCount>0)Graphics.DrawMesh(guides,Matrix4x4.identity,ink,0,cam);
            }
            if(distance>1350)return;
            float reach=Min(1650,distance*1.8f+120);
            if(!open&&mainline!=null&&distance<=570)
                foreach(var v in mainline.active)
                    if((v.position-center).sqrMagnitude<=reach*reach)DrawRide(cam,street,v,true);
            foreach(var v in (open?network:localNetwork).active){
                bool bus=v.Line.mode==ParisTransit.Bus;
                if(!open&&(v.Line.mode!=ParisTransit.Tram&&!bus&&!v.Line.ferry||distance>570))continue;
                if(open&&(!Accept(v)||selected!=null&&selected.Line!=v.Line))continue;
                if((v.position-center).sqrMagnitude>reach*reach)continue;
                if(bus&&distance>700&&v!=selected)continue;
                DrawRide(cam,street,v);
            }
            fleetBatches.Flush(cam);
        }
        public void Dispose(){
            foreach(var mesh in models.Values)UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(ink);UnityEngine.Object.Destroy(trains);UnityEngine.Object.Destroy(guides);
        }
    }
}
