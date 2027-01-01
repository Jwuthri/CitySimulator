using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        internal int TreeAudit(out int skipped){
            int examined=0;skipped=0;
            foreach(int kind in new[]{8,39,51})if(category[kind]!=null)foreach(var r in category[kind]){
                examined++;
                if(!TreeClear(r.p))skipped++;
            }
            return examined;
        }
    }

    internal sealed partial class ParisFlow
    {
        internal bool StreetSurvey(string folder,out Vector3 junction,out Vector3 deck,out float heading){
            var region=RealRegion.Current;
            Debug.Log($"Street fit adjusted={region.fittedBlocks} covered={region.coveredBlocks} paintIntersections={region.paintCuts}");
            var footprints=life.footprints;
            int grades=0,jumps=0,lanes=0,conflicts=0,junctions=0,stacked=0,avoided=0;
            float best=float.NegativeInfinity,top=-1;
            junction=deck=RealRegion.Current.focal;heading=0;
            using var log=new StreamWriter(Path.Combine(folder,"review.csv"));
            log.WriteLine("check,x,z");
            void Flag(string label,Vector3 p)=>log.WriteLine(FormattableString.Invariant($"{label},{p.x:F1},{p.z:F1}"));
            foreach(var list in RealRegion.Current.regions)if(list!=null)foreach(var b in list){
                if(b.type!=1||b.minHeight>1.9f||!footprints.Hit(b.pickBounds.center,2,b))continue;
                stacked++;Flag("building-centroid",b.pickBounds.center);
            }
            var arms=new List<int>();
            for(int k=0;k<map.spans.Length;k++){
                ref var s=ref map.spans[k];if(s.underpass||s.path)continue;
                var p=s.origin+s.dir*(s.length*.5f);
                if(s.rise+s.fall>0){
                    grades++;
                    if(Abs(s.rise-s.fall)>s.length*.075f+.005f){jumps++;Flag("slope",p);}
                    float quality=(s.rise+s.fall)*2+s.half-RealRegion.Current.heights[TileAt(p)]*.4f;
                    if(quality>top&&p.x>100&&p.z>100&&p.x<8090&&p.z<8090){
                        top=quality;deck=p+Vector3.up*((s.rise+s.fall)*.5f);
                    }
                    continue;
                }
                for(int e=k*2;e<=k*2+1;e++){
                    if(!map.CanDrive(e))continue;
                    map.Sample(-1,e,-1,s.length*.5f,false,0,out var lane,out _);
                    lanes++;
                    if(footprints.Hit(lane)&&!map.PortalClearance(lane)){conflicts++;if(life.Obstacle(e))avoided++;Flag(life.Obstacle(e)?"lane-avoided":"lane-footprint",lane);}
                    if(s.half<3||life.JunctionArms(e,arms)<3)continue;
                    junctions++;
                    var at=map.Origin(e);
                    if(at.x<120||at.z<120||at.x>8070||at.z>8070||footprints.Hit(at))continue;
                    float score=Min(arms.Count,4)*2+Min(5,s.half)+Min(s.length,30)*.12f+
                        (life.Crossing(at)?6:0)+(sensor[e]?.current.Valid==true?6:0)-
                        RealRegion.Current.heights[TileAt(at)]*.4f-(at-RealRegion.Current.focal).magnitude*.001f;
                    if(score>best){best=score;junction=at;heading=Atan2(s.dir.x,s.dir.z)*Rad2Deg;}
                }
            }
            int trees=life.TreeAudit(out int skipped);
            if(pulse.atlas.crowns!=null)foreach(var list in pulse.atlas.crowns)if(list!=null)foreach(var pt in list){
                trees++;
                if(!life.TreeClear(new Vector3(pt.x,0,pt.z)))skipped++;
            }
            Debug.Log($"Street audit geometry bridges={grades} steep={jumps} junctionArms={junctions} laneSamples={lanes} footprintFlags={conflicts} avoided={avoided} buildingFlags={stacked} treeChecks={trees} treeExclusions={skipped}");
            return jumps==0&&junctions>0&&lanes>0&&region.fittedBlocks>0&&region.paintCuts>0&&stacked==0;
        }
        // Isolated straight test strip in the local driving convention.
        // Take permissions and lateral spacing from an imported street,
        // independent of whether a slow delivery or pedestrian happens to
        // be present when this particular city is captured.
        internal bool CheckDriving(){
            int e=-1;
            for(int k=0;k<map.spans.Length;k++)if(life.PassingLane(k)){
                int candidate=k*2+(map.spans[k].oneWay<0?1:0);
                if(!life.Obstacle(candidate)&&life.Permitted(candidate)){e=candidate;break;}
            }
            var c=new Car{passAt=-100};
            var f=e<0?Vector3.forward:map.Dir(e);
            var p=new Vector3(4000,.1f,4000);
            for(int i=0;i<=70;i+=2){
                c.path.Add(p+f*i);c.meters.Add(i);c.edges.Add(e);
            }
            var a=new StreetActor{Kind=StreetKind.Driver,Id=-70010,Model=1,Speed=6,Forward=f,Position=p};
            var m=c.motor;m.StartWithStops(a,0);
            var walker=new StreetActor{Kind=StreetKind.Walker,Id=9001,Position=p+f*14,Forward=Right(f),Speed=1.4f};
            nearby.Clear();nearby.Add(walker,walker.Speed);
            bool yield=nearby.Ahead(a,6,c.path,c.meters,0,20).pedestrian;
            for(int t=0;t<80;t++)m.Advance(signals,nearby,c.path,c.meters,.1f,t*.1f,7,70);
            float stopped=m.progress;
            yield&=stopped>1&&stopped<12&&m.speed<.35f;
            nearby.Clear();
            for(int t=0;t<65;t++)m.Advance(signals,nearby,c.path,c.meters,.1f,t*.1f,7,70);
            bool released=m.progress>18;
            bool merge=false,pass=false;
            if(e>=0){
                int before=passes;
                float shift=-2*map.Offset(e,false,0);
                m.StartWithStops(a,0);
                var slow=a;slow.Id--;slow.Position+=f*19;slow.Speed=1.5f;
                var alongside=a;alongside.Id-=2;alongside.Position+=Right(f)*shift;
                nearby.Add(slow,slow.Speed);nearby.Add(alongside,6);
                float speed=8,goal=70;
                Drive(c,ref speed,goal);
                merge=passes==before;
                nearby.Clear();nearby.Add(slow,slow.Speed);
                Drive(c,ref speed,goal);
                float excursion=Vector3.Dot(c.path[12]-p,Right(f));
                pass=passes==before+1&&Abs(excursion-shift)<.01f&&Abs(Vector3.Dot(c.path[30]-p,Right(f)))<.01f;
                passes=before;
            }
            nearby.Clear();
            int baseline=service.Count,scene=-1;
            for(int k=0;k<map.spans.Length;k++){
                var s=map.spans[k];
                if(s.length<10||s.path||s.underpass||s.half<3.45f)continue;
                int edge=k*2+(s.oneWay<0?1:0);
                if(!Stage(edge,s.origin+s.dir*(s.length*.52f),2))continue;
                scene=edge;break;
            }
            bool response=scene>=0&&service.Count-baseline>=2&&service[^1].role==5&&obstructed.Remove(scene);
            service.RemoveRange(baseline,service.Count-baseline);
            Debug.Log($"Street audit fixture response={response} yield={yield} stop={stopped:F1} released={released} edge={e} busyMergeHeld={merge} passAndReturn={pass}");
            return response&&yield&&released&&merge&&pass;
        }

        internal float ClearView(Vector3 target,float preferred){
            float best=float.MaxValue,heading=preferred;
            for(int i=0;i<24;i++){
                float angle=preferred+15*i;
                var dir=new Vector3(Sin(angle*Deg2Rad),0,Cos(angle*Deg2Rad));
                float cost=Abs(DeltaAngle(preferred,angle))*.012f;
                for(int j=3;j<=49;j+=2){
                    var p=target-dir*j;
                    if(life.InBuilding(p))cost+=12;
                    if(j<29&&life.HasTree(p))cost+=4;
                }
                foreach(var list in pulse.atlas.crowns)if(list!=null)foreach(var tree in list){
                    float x=target.x-tree.x,z=target.z-tree.z;
                    if(Abs(x)>53||Abs(z)>53)continue;
                    float d=x*dir.x+z*dir.z;
                    if(d<3||d>49||d*.62f>tree.y+3)continue;
                    cost+=4*Max(0,5-Abs(x*dir.z-z*dir.x));
                }
                if(cost<best){best=cost;heading=angle;}
            }
            return heading;
        }
        internal void AuditTraffic(string name,Vector3 at){
            int sampled=0,flags=0,grade=0;
            foreach(var c in cars){
                var a=c.motor.pose;
                if((a.Position-at).sqrMagnitude>110*110||BehindPortal(a.Position))continue;
                sampled++;
                if(MappedArt.InsideBuilding(a.Position)&&!map.PortalClearance(a.Position))flags++;
                RoadMotion.Sample(c.path,c.meters,c.motor.progress,out var p,out _);
                if(Abs(p.y-a.Position.y)>.27f)grade++;
            }
            Debug.Log($"Street audit {name} localCars={sampled} footprintFlags={flags} verticalFlags={grade} parked={life.parked.Count} walkers={walkers?.crossingPeople.Count} service={service.Count} passes={passes}");
        }
    }

    public sealed partial class Mayor
    {
        IEnumerator StreetFlight(){
            var s=liveParis;
            yield return null;
            LiveHome();s.tab=0;s.colors=false;s.collapsed=true;hideUI=true;s.daylight=false;s.walks.enabled=true;
            void ClockAt(int hour)=>s.history.Seek(Math.Floor(s.data.now-(s.place.Local(DateTimeOffset.FromUnixTimeSeconds((long)s.data.now)).TimeOfDay.TotalSeconds+86400-3600*hour)%86400),s.data.now);
            ClockAt(12);
            yield return null;yield return null;
            var folder=Path.GetDirectoryName(Application.consoleLogPath);
            bool ok=s.traffic.AuditBores(folder,s.place.id,out var at,out var dir);
            ok&=s.traffic.CheckDriving();
            ok&=s.traffic.StreetSurvey(folder,out var cross,out var bridge,out float yaw);
            yaw=s.traffic.ClearView(cross,yaw+16);
            LiveLook(cross+Vector3.up,58,yaw,53);
            yield return LiveShot("junction");s.traffic.AuditTraffic("junction",cross);
            LiveLook(bridge,106,32,36);
            yield return LiveShot("bridge");s.traffic.AuditTraffic("bridge",bridge);
            if(at!=Vector3.zero)s.traffic.ShowPassage(false,out _,out _);
            LiveLook(at+Vector3.up*1.8f,29,Atan2(dir.x,dir.z)*Rad2Deg+9,15);
            yield return LiveShot("portal");s.traffic.AuditTraffic("portal",at);
            yield return s.traffic.ReviewLanes(folder,pass=>ok&=pass);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-heavyQA")>=0)
                ok&=s.pulse.atlas.life.heavy.Audit(folder,s.transit?.localNetwork);
            ClockAt(22);
            yield return null;yield return null;
            LiveLook(cross+Vector3.up,48,yaw,36);
            yield return LiveShot("night");s.traffic.AuditTraffic("night",cross);
            Debug.Log("Street audit "+(ok?"passed":"failed")+" city="+s.place.id);
            Application.Quit(ok?0:1);
        }
    }
}
