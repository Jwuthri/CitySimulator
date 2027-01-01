using System;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static UnityEngine.Mathf;
using static Haven.BusLine;
using Object = UnityEngine.Object;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // The daily route scheduler owns every visible commuter and identity.
        // Riders here are projections of that same live seat mask.
        internal StreetIndex Street;
        readonly Geo builder=new Geo();
        readonly Mesh[] coaches=new Mesh[LineCount],distant=new Mesh[LineCount];
        readonly Mesh[] riders=new Mesh[4];
        readonly Matrix4x4[][] riderBatches=new Matrix4x4[4][];
        readonly int[] riderCounts=new int[4],seatColumns=new int[Seats];
        readonly Matrix4x4[] seatWindows=new Matrix4x4[Seats];
        readonly Matrix4x4[] farVehicles=new Matrix4x4[MaxFleet];
        readonly Matrix4x4[] stopTransforms=new Matrix4x4[LineCount*MaxStops],nearStops=new Matrix4x4[LineCount*MaxStops];
        int stopCount;
        internal float DisplayMinute;
        const int boardLimit=12;
        readonly int[] boardLine=new int[LineCount*MaxStops],boardStop=new int[LineCount*MaxStops];
        readonly int[] boardKeys=new int[boardLimit];
        int boardCount=-1;
        internal int ArrivalBoards=>Max(0,boardCount);
        Mesh timetable;
        readonly Mesh[] guides=new Mesh[LineCount];
        readonly Matrix4x4[] vehicles=new Matrix4x4[MaxFleet];
        // Coach liveries vary per line. Door panels share one mesh across
        // all lines, flushed in batches below the two-matrix instance limit.
        readonly Matrix4x4[] panels=new Matrix4x4[480];
        readonly int[] shelterAt=new int[Count];
        readonly Plane[] planes=new Plane[6];
        Mesh shelters,proposal,door,furnishings;
        Material street,normal,muted,highlight;
        int previewLine=-1,previewTile=-1;
        Vector3 eye;

        static Vector3 Side(Vector3 dir) => new Vector3(dir.z,0,-dir.x);
        static Vector3 Axis(int dir) => dir==0 ? Vector3.forward : dir==1 ? Vector3.right :
                                          dir==2 ? Vector3.back : Vector3.left;

        Platform Locate(Leg leg)
        {
            var forward=Axis(leg.enter);
            Vector3 point=Curves.Center(tiles,leg.tile);
            if(measured!=null && tiles[leg.tile].mapped)
            {
                SampleLeg(leg,leg.arrival,Lane,out point,out forward);
                int edge=leg.edgeId-1;
                if(edge<0)edge=measured.Closest(point,forward,out _);
                float step=edge<0?4.5f:measured.spans[edge>>1].half+1.56f-measured.side*measured.Offset(edge,false,0);
                point+=Side(forward)*(step*measured.side);
            }
            else if(Curves.Curved(tiles[leg.tile]))
            {
                SampleLeg(leg,leg.arrival,Lane,out point,out forward);
                point.y=0;
                var road=tiles[leg.tile];
                point+=Side(forward)*(road.corridor==0?4.5f:LaneLayout.Platform(road)-LaneLayout.Lateral(road,leg.enter,Lane,false,0));
            }
            else
            {
                point+=Side(forward)*LaneLayout.Platform(tiles[leg.tile]);
                if(leg.arrival<.4f) point-=forward*5.93f;
            }
            return new Platform { center=point, heading=forward };
        }

        void InitRendering(Material material)
        {
            street=material;
            var shader=Resources.Load<Shader>("BusGuide");
            normal=new Material(shader);
            muted=new Material(shader) { renderQueue=3019 };
            muted.SetFloat("_Opacity",.46f);
            highlight=new Material(shader) { renderQueue=3021 };
            for(int i=0;i<LineCount;i++)
            {
                builder.Clear();
                BusArt.Coach(builder,i,measured?.side??1);
                coaches[i]=builder.Bake();
                coaches[i].name="Bus "+(i+1);
                coaches[i].UploadMeshData(true);
                builder.Clear();
                BusArt.DistantCoach(builder,i);
                distant[i]=builder.Bake();
                distant[i].name="Distant bus "+(i+1);
                distant[i].UploadMeshData(true);
                guides[i]=new Mesh { name="Route "+(i+1) };
            }
            for(int column=0;column<riders.Length;column++){
                builder.Clear();
                BusArt.Rider(builder,column);
                riders[column]=builder.Bake();
                riders[column].name="Seated bus passenger";
                riders[column].UploadMeshData(true);
                riderBatches[column]=new Matrix4x4[128];
            }
            for(int seat=0;seat<Seats;seat++)
                seatWindows[seat]=BusArt.WindowSeat(seat,measured?.side??1,out seatColumns[seat]);
            shelters=new Mesh { name="Shelters" };
            proposal=new Mesh { name="Planned route" };
            builder.Clear();
            BusArt.Door(builder,measured?.side??1);
            door=builder.Bake();
            door.name="Sliding bus door";
            door.UploadMeshData(true);
            builder.Clear();
            BusArt.StopDetail(builder);
            furnishings=builder.Bake();
            furnishings.name="Bus stop furniture";
            furnishings.UploadMeshData(true);
        }

        // A stroke on the same lane geometry used by a coach. Subdivide only
        // where the vehicle turns, preserving long straight runs as one quad.
        void Ribbon(Leg leg,int index,bool ghost)
        {
            float half=ghost ? .81f : 1.24f;
            float lane=1.16f+index*.12f;
            int steps=leg.edgeId!=0?5:leg.enter==leg.exit && !Curves.Curved(tiles[leg.tile]) && tiles[leg.tile].Median==0 ? 1 :
                      (leg.enter^2)==leg.exit ? 16 : 6;
            var ink=Color(index);
            if(ghost) ink=Color32.Lerp(ink,Geo.C(0xffffff),.41f);
            SampleLeg(leg,0,lane,out var p,out var dir);
            p.y=Max(.31f,p.y+.22f);
            Vector3 normalA=Side(dir)*half;
            for(int j=1;j<=steps;j++)
            {
                SampleLeg(leg,j/(float)steps,lane,out var q,out var t);
                q.y=Max(.31f,q.y+.22f);
                Vector3 normalB=Side(t)*half;
                builder.Quad(p-normalA,q-normalB,q+normalB,p+normalA,ink);
                p=q;
                normalA=normalB;
            }
            if(steps!=1 || leg.stop>=0 || ghost || (leg.tile%N+leg.tile/N)%4!=1) return;
            Vector3 center=p-dir*6;
            center.y=.37f;
            builder.Tri(center-dir*1.71f-normalA*.81f,center+dir*1.43f,
                        center-dir*1.71f+normalA*.81f,Geo.C(0xffffff));
        }

        void Disk(Vector3 c,float radius,Color32 ink)
        {
            Vector3 p=c+Vector3.forward*radius;
            for(int i=1;i<=16;i++)
            {
                float theta=i*(PI/8);
                var q=c+new Vector3(Sin(theta)*radius,0,Cos(theta)*radius);
                builder.Tri(c,p,q,ink);
                p=q;
            }
        }

        void Marker(int id,Color32 ink,bool first)
        {
            Vector3 p=Curves.Center(tiles,id);
            p.y=.45f;
            float r=first ? 5.35f : 4.28f;
            Disk(p,r,Geo.C(0x153649));
            Disk(p+Vector3.up*.025f,r-.48f,Geo.C(0xffffff));
            Disk(p+Vector3.up*.05f,r-1.54f,ink);
            if(first) Disk(p+Vector3.up*.075f,1.27f,Geo.C(0xffffff));
        }

        void RebuildMeshes()
        {
            previewLine=previewTile=-1;
            stopCount=0;boardCount=-1;
            Array.Clear(shelterAt,0,shelterAt.Length);
            for(int i=0;i<LineCount;i++)
            {
                builder.Clear();
                var line=Lines[i];
                if(line.Active)
                    foreach(var step in line.route) Ribbon(step,i,false);
                var ink=line.Broken ? Geo.C(0xf33b54) : Color(i);
                for(int j=0;j<line.stops.Length;j++) Marker(line.stops[j],ink,j==0);
                builder.Write(guides[i]);
            }
            builder.Clear();
            for(int i=0;i<LineCount;i++)
            {
                var line=Lines[i];
                if(!line.Active) continue;
                for(int j=0;j<line.stops.Length;j++)
                {
                    int id=line.stops[j];
                    Platform p=line.platforms[j];
                    int bit=1<<((RoundToInt(Atan2(p.heading.x,p.heading.z)*2/PI)+4)&3);
                    // Two lines serving the same curb share the shelter.
                    if((shelterAt[id]&bit)!=0) continue;
                    shelterAt[id]|=bit;
                    builder.origin=p.center;
                    builder.yaw=Atan2(p.heading.x,p.heading.z)*Rad2Deg+(measured?.side<0?180:0);
                    bool corner=(p.center-Curves.Center(tiles,id)).sqrMagnitude>55;
                    BusArt.Stop(builder,i,corner);
                    coverLengths[stopCount]=(corner?3.17f:4.63f)*.5f+.105f;
                    boardLine[stopCount]=i;boardStop[stopCount]=j;
                    stopTransforms[stopCount++]=Matrix4x4.TRS(p.center,Quaternion.Euler(0,builder.yaw,0),Vector3.one);
                }
            }
            builder.Write(shelters);
        }

        void Preview(int index,int hover)
        {
            if(index==previewLine && hover==previewTile) return;
            previewLine=index;
            previewTile=hover;
            proposal.Clear();
            if((uint)index>=LineCount || !ValidRoad(hover)) return;
            var line=Lines[index];
            if(Array.IndexOf(line.stops,hover)>=0) return;
            builder.Clear();
            bool valid=Check(index,hover)==null;
            if(valid && line.stops.Length>0)
            {
                // Check has already traced the proposed loop. A stop turn can
                // change an earlier approach too, so draw any revised prefix.
                int start=offsets[line.stops.Length-1];
                if(line.Active&&line.route[0].edgeId==0){
                    int common=0,limit=Min(start,line.stopLeg[line.stops.Length-1]);
                    while(common<limit&&line.route[common].tile==cells[common])common++;
                    if(common<limit||start!=limit)start=Max(0,common-1);
                }
                for(int j=start;j<cells.Count;j++) Ribbon(Segment(j,-1),index,true);
            }
            Marker(hover,valid ? Color(index) : Geo.C(0xf23953),false);
            builder.Write(proposal);
        }

        void Doors(Coach bus,Vector3 p,Vector3 forward,Quaternion rot,ref int count)
        {
            Vector3 side=Side(forward)*(measured?.side??1);
            float elapsed=bus.dwellSpan-bus.dwell;
            float opening=bus.dwellSpan>0?Clamp01(Min(elapsed,bus.dwell)/(bus.dwellSpan*.066f)):0;
            float slide=SmoothStep(.267f,.784f,opening);
            for(int pair=-1;pair<=1;pair+=2)
            {
                Vector3 center=p+side*1.278f+forward*(pair>0 ? BusArt.FrontDoor : BusArt.RearDoor);
                panels[count++]=Matrix4x4.TRS(center+forward*slide,rot,Vector3.one);
                panels[count++]=Matrix4x4.TRS(center-forward*slide,rot,Vector3.one);
            }
        }

        void Cabin(Camera cam,BusLine line,int vehicle,Matrix4x4 coach,Vector3 toEye)
        {
            if(!line.scheduled||line.pattern==null)return;
            ulong booked=line.pattern.occupied[vehicle]&((1UL<<Seats)-1);
            if(booked==0)return;
            // Opaque bodywork hides the seats on the far side. Avoid any
            // submissions when viewed head-on or straight down from above.
            float side=toEye.x*coach.m00+toEye.y*coach.m10+toEye.z*coach.m20;
            if(Abs(side)<=1.22f)return;
            while(booked!=0){
                int seat=Unity.Mathematics.math.tzcnt(booked);
                booked&=booked-1;
                int column=seatColumns[seat];
                if((column<2)!=(side<0))continue;
                var batch=riderBatches[column];
                batch[riderCounts[column]++]=coach*seatWindows[seat];
                if(riderCounts[column]==batch.Length)DrawRiders(cam,column);
            }
        }

        void DrawRiders(Camera cam,int column)
        {
            Instances(cam,riders[column],riderBatches[column],riderCounts[column],ShadowCastingMode.Off);
            riderCounts[column]=0;
        }

        void Instances(Camera cam,Mesh mesh,Matrix4x4[] matrices,int count,ShadowCastingMode shadows=ShadowCastingMode.On)
        {
            if(count==0) return;
            if(SystemInfo.supportsInstancing && street.enableInstancing)
            {
                var rp=new RenderParams(street) {
                    camera=cam, shadowCastingMode=shadows,receiveShadows=true,
                    motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,lightProbeUsage=LightProbeUsage.Off
                };
                Graphics.RenderMeshInstanced(rp,mesh,0,matrices,count);
            }
            else for(int j=0;j<count;j++) Graphics.DrawMesh(mesh,matrices[j],street,0,cam,0,null,shadows,true);
        }

        static void Show(Camera cam,Mesh mesh,Material ink)
        {
            if(mesh.vertexCount==0) return;
            Graphics.DrawMesh(mesh,Matrix4x4.identity,ink,0,cam,0,null,ShadowCastingMode.Off,false);
        }

        internal StreetModels library;
        readonly Vector4[] fleetWheel=new Vector4[MaxFleet];
        internal int CoachKit(BusLine line)=>library==null||!CityKits.Active||line.coach==0?-1:line.coach==1?12:11;
        void Render(Camera cam,bool overlay,int activeLine,int hover)
        {
            if(shelters.vertexCount>0) Graphics.DrawMesh(shelters,Matrix4x4.identity,street,0,cam);
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            // On hardware without instancing each profile needs its own draw.
            float cabinRange=SystemInfo.supportsInstancing&&street.enableInstancing?64:18;
            int nearby=0,boards=0;bool refreshBoards=false;
            for(int j=0;j<stopCount;j++){
                var m=stopTransforms[j];
                Vector3 center=new Vector3(m.m03,m.m13+1.6f,m.m23);
                float square=(center-eye).sqrMagnitude;
                if(square>=135*135||!GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*6)))continue;
                nearStops[nearby++]=m;
                if(square>55*55||boards>=boardLimit)continue;
                float wait=NextBusMinutes(boardLine[j],boardStop[j],DisplayMinute);
                int minutes=wait<0?-1:Min(99,CeilToInt(wait));
                int key=j*128+minutes+1;
                refreshBoards|=boardKeys[boards]!=key;
                boardKeys[boards++]=key;
            }
            if(refreshBoards||boards!=boardCount){
                boardCount=boards;
                if(boards>0){
                    if(!timetable){timetable=new Mesh{name="Scheduled bus arrivals"};timetable.MarkDynamic();}
                    builder.Clear();
                    for(int b=0;b<boards;b++){
                        var transform=stopTransforms[boardKeys[b]/128];
                        builder.origin=transform.MultiplyPoint3x4(Vector3.zero);
                        builder.yaw=Atan2(transform.m02,transform.m22)*Rad2Deg;
                        BusArt.Countdown(builder,boardKeys[b]%128-1);
                    }
                    builder.Write(timetable);
                }
            }
            if(boards>0)Graphics.DrawMesh(timetable,Matrix4x4.identity,street,0,cam,0,null,ShadowCastingMode.Off,false);
            Instances(cam,furnishings,nearStops,nearby);
            int doorCount=0;
            for(int i=0;i<LineCount;i++)
            {
                BusLine line=Lines[i];
                if(overlay) Show(cam,guides[i],activeLine<0 || i==activeLine ? normal : muted);
                if(!line.Active) continue;
                int count=0,farCount=0,kit=CoachKit(line);
                for(int v=0;v<line.vehicles.Length;v++)
                {
                    var bus=line.vehicles[v];
                    var leg=line.route[bus.leg];
                    Vector3 p,forward;
                    float speed;
                    if(line.scheduled){
                        ref var pose=ref line.poses[v];
                        p=pose.position;forward=pose.forward;speed=pose.speed;
                    }else{
                        SampleCoach(leg,bus.t,out p,out forward);
                        speed=bus.dwell>0?0:1;
                    }
                    if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(p,Vector3.one*10)))continue;
                    // A short mapped turnaround can yield an undefined heading.
                    // Fall back to the leg direction before batching the coach and its doors.
                    if(!float.IsFinite(p.sqrMagnitude))p=Curves.Center(tiles,leg.tile);
                    if(!float.IsFinite(forward.sqrMagnitude)||forward.sqrMagnitude<.0001f)forward=Axis(leg.enter);
                    var rot=Quaternion.LookRotation(forward);
                    var matrix=Matrix4x4.TRS(p,rot,Vector3.one);
                    float distanceSq=(p-eye).sqrMagnitude;
                    FleetAudit.current?.Add(v,"line "+(i+1),kit,kit<0?"city coach":ImportedFleet.Names[kit],Sqrt(distanceSq),0);
                    if(kit>=0){
                        fleetWheel[count]=CarMotion.State(6,bus.leg*16+bus.t*leg.length,speed<=0);
                        vehicles[count++]=matrix;
                    }else if(distanceSq>240*240)farVehicles[farCount++]=matrix;
                    else{
                        vehicles[count++]=matrix;
                        Doors(bus,p,forward,rot,ref doorCount);
                        if(doorCount==panels.Length){
                            Instances(cam,door,panels,doorCount);
                            doorCount=0;
                        }
                        if(distanceSq<cabinRange*cabinRange)Cabin(cam,line,v,matrix,eye-p);
                    }
                    Street?.Add(new StreetActor{Kind=StreetKind.Bus,Key=i*MaxFleet+v,Line=i,Position=p,Forward=forward,
                        Tile=leg.tile,Load=bus.load,Speed=speed,Hold=Hold(i,v)});
                }
                if(kit>=0){
                    if(count>0)library.FleetBatch(new RenderParams(street){camera=cam,shadowCastingMode=ShadowCastingMode.On,
                        receiveShadows=true,lightProbeUsage=LightProbeUsage.Off},kit,vehicles,count,fleetWheel);
                    continue;
                }
                Instances(cam,coaches[i],vehicles,count);
                Instances(cam,distant[i],farVehicles,farCount);
            }
            Instances(cam,door,panels,doorCount);
            for(int column=0;column<riders.Length;column++)DrawRiders(cam,column);
            if(overlay && activeLine>=0 && hover>=0)
            {
                Preview(activeLine,hover);
                Show(cam,proposal,highlight);
            }
        }

        public void Dispose()
        {
            if(street==null) return;
            foreach(var mesh in coaches) Object.Destroy(mesh);
            foreach(var mesh in distant) Object.Destroy(mesh);
            foreach(var mesh in riders) Object.Destroy(mesh);
            Object.Destroy(furnishings);
            Object.Destroy(timetable);
            foreach(var mesh in guides) Object.Destroy(mesh);
            Object.Destroy(shelters);
            Object.Destroy(proposal);
            Object.Destroy(door);
            Object.Destroy(normal);
            Object.Destroy(muted);
            Object.Destroy(highlight);
        }
    }
}
