using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class HeavyRoads
    {
        static void Vehicle(Geo geo,Body body){
            if(!body.bus){StreetVehicles.Build(geo,6);return;}
            geo.scale=new Vector3(1,1,12f/8.5f);
            BusArt.Coach(geo,0,1,"7",Geo.C(0x188399));
        }
        int Crossings(Body body,List<int> under,string folder,StreamWriter log,out int failures){
            failures=0;
            int crossed=0,noStart=0,noEnd=0,tooTight=0;
            var route=new Course();
            var example=new Course();
            float best=float.MaxValue;
            foreach(int e in under){
                var q=Station(body,e);
                void Blocked(string reason){
                    var point=map.Origin(e)+map.Dir(e)*(map.spans[e>>1].length*.5f);
                    string kind=body.bus?"coach":"truck";
                    log.WriteLine(FormattableString.Invariant($"{kind},{e},-1,{point.x:F2},{point.z:F2},{reason}"));
                }
                if(q.f==default){tooTight++;Blocked("narrow");continue;}
                var before=Daylight(body,e,true);var after=Daylight(body,e,false);
                if(before==null){noStart++;Blocked("no approach");continue;}
                if(after==null){noEnd++;Blocked("no exit");continue;}
                before.RemoveAt(before.Count-1);before.AddRange(after);
                Start(body,before[0],route);
                for(int i=1;i<before.Count;i++)Link(body,before[i-1],before[i],route);
                bool clear=true;
                // Probe intermediate poses between the exact steering knots.
                for(float m=0;m<=route.Length;m+=.65f){
                    var p=route.At(m);
                    if(!Clear(body,p,p)){clear=false;break;}
                }
                if(!clear){failures++;log.WriteLine($"crossing,{e},-1,0,0,replay");}
                else{
                    crossed++;
                    float score=Abs(route.Length-35)+(Covered(route.At(route.Length*.5f).p)?0:100)
                        +15*(1-Vector3.Dot(route.heading[0],route.heading[^1]));
                    if(score>=best)continue;
                    best=score;example=route;route=new Course();
                }
            }
            Debug.Log($"Heavy passages city={region.world} bus={body.bus} spans={under.Count} crossed={crossed} noEntry={noStart} noExit={noEnd} narrow={tooTight} contacts={failures}");
            Views(folder,body,example,true);
            return crossed;
        }


        sealed class DriveResult
        {
            internal int rejected,links,turns,covered,tests,bad,blocked;
            internal List<int> under;
            internal List<string> messages;
            internal Course corner;
            internal float best;
        }
        DriveResult Review(Body body,string kind,List<int> edges){
            var messages=new List<string>();
            int rejected=0,links=0,turns=0,covered=0,tests=0,bad=0,blocked=0;

            var course=new Course();
            var under=new List<int>();
            var corner=new Course();
            float best=float.MaxValue;
            foreach(int e in edges){

                map.Sample(-1,e,-1,map.spans[e>>1].length*.5f,false,0,out var lane,out _);
                var at=Station(body,e);
                bool through=Covered(at.f==default?lane:at.p);
                if(through)under.Add(e);
                bool used=false;
                for(int j=map.first[e];j>=0;j=map.next[j]){
                    if(!BusEdge(j,e))continue;
                    if(!Link(body,e,j)){rejected++;continue;}
                    Start(body,e,course);Link(body,e,j,course);
                    links++;used=true;
                    if(Vector3.Dot(map.Dir(e),map.Dir(j))<.91f)turns++;
                    if(through)covered++;
                    float angle=Abs(Vector3.Dot(map.Dir(e),map.Dir(j)));
                    float score=angle*40+Abs(course.Length-18);
                    if(!through&&score<best&&course.points[0].y<.2f&&Open(body,Station(body,j))
                        &&Open(body,Station(body,e))&&Open(body,course.At(course.Length*.5f))){
                        best=score;
                        Start(body,e,corner);Link(body,e,j,corner);
                    }
                    for(int k=1;k<course.points.Count;k++){
                        var a=course.At(course.metres[k-1]);
                        var b=course.At(course.metres[k]);
                        tests++;
                        if(Clear(body,a,b))continue;
                        bad++;
                        messages.Add(FormattableString.Invariant($"{kind},{e},{j},{a.p.x:F2},{a.p.z:F2},sweep"));
                    }
                }
                if(through&&!used){
                    blocked++;
                    var a=map.Origin(e);
                    messages.Add(FormattableString.Invariant($"{kind},{e},-1,{a.x:F2},{a.z:F2},no onward link"));
                }
            }
            return new DriveResult{rejected=rejected,links=links,turns=turns,covered=covered,
                tests=tests,bad=bad,blocked=blocked,under=under,messages=messages,corner=corner,best=best};
        }

        // Uncached playback checks the exact piecewise poses used by the
        // vehicles, including alignment at stop times and map boundaries.
        internal bool Audit(string folder,ParisTransit timetable){
            var timer=System.Diagnostics.Stopwatch.StartNew();
            using var log=new StreamWriter(Path.Combine(folder,"heavy.csv"));
            log.WriteLine("vehicle,from,to,x,z,problem");
            int errors=0;
            foreach(var body in new[]{coach,truck}){
                var model=new Geo();
                Vehicle(model,body);
                if(!body.bus)StreetVehicles.Build(model,7);
                var size=model.HalfExtents();
                Debug.Log($"Heavy envelope bus={body.bus} extents={size:F3}");
                if(size.x>body.side||size.z>body.nose||size.y>body.height)errors++;
            }
            if(timetable!=null){
                int routes=0,segments=0,passages=0,breaks=0;
                double coveredMetres=0,gapMetres=0;
                foreach(var p in timetable.busPaths){
                    bool entered=false;
                    if(p.bearing!=null){
                        gapMetres+=Max(0,p.length[0]-p.surveyStart)+Max(0,p.surveyEnd-p.length[^1]);
                        bool ClosedEnd(int i)=>!Open(coach,new Pose(p.points[i],p.bearing[i]));
                        if(p.points.Length<2||ClosedEnd(0)||ClosedEnd(p.points.Length-1))errors++;
                        if(p.breaksBefore!=null)foreach(int k in p.breaksBefore)
                            if(ClosedEnd(k-1)||ClosedEnd(k))errors++;
                    }
                    for(int j=1;j<p.points.Length;j++){
                        var a=p.points[j-1];var b=p.points[j];
                        if(!InCity(a)&&!InCity(b))continue;
                        if(!entered){routes++;entered=true;}
                        if(p.breaksBefore?.Contains(j)==true){
                            breaks++;
                            gapMetres+=p.length[j]-p.length[j-1];continue;
                        }
                        coveredMetres+=p.length[j]-p.length[j-1];
                        segments++;
                        if(Covered(a))passages++;
                        var f=p.Heading(p.length[j-1],4.56f);var g=p.Heading(p.length[j],4.56f);
                        if(f.sqrMagnitude<.9f||g.sqrMagnitude<.9f||p.length[j]<=p.length[j-1]||
                           Vector3.Dot(f,g)<0||!Clear(coach,new(a,f),new(b,g))){
                            errors++;
                            log.WriteLine(FormattableString.Invariant($"scheduled-{p.line.name},{j-1},{j},{a.x:F2},{a.z:F2},sweep"));
                        }
                    }
                }
                Debug.Log($"Heavy timetable city={region.world} routes={routes} samples={segments} covered={passages} driven={coveredMetres:F0} breaks={breaks} missing={gapMetres:F0} hits={errors} ms={timer.ElapsedMilliseconds}");
            }
            if(timetable==null||misses>0||region.world is 5 or 6 or 7 or 8 or 11&&matchedPaths==0)errors++;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-busFitQA")>=0)return errors==0;
            foreach(var body in new[]{truck,coach}){
                string kind=body.bus?"coach":"truck";
                int rejected=0,links=0,turns=0,covered=0,tests=0,bad=0,blocked=0;
                var under=new List<int>();
                var corner=new Course();
                float best=float.MaxValue;
                var batches=new List<int>[8];
                for(int k=0;k<batches.Length;k++)batches[k]=new();
                for(int e=0;e<map.first.Length;e++){
                    if(!map.CanDrive(e)||map.spans[e>>1].underpass||!life.LegalTurn(e))continue;
                    int chunk=RealRegion.Chunk(TileAt(map.Origin(e)));
                    batches[(chunk/32+chunk)%batches.Length].Add(e);
                }
                var results=new DriveResult[batches.Length];
                System.Threading.Tasks.Parallel.For(0,batches.Length,k=>{
                    results[k]=Fork().Review(body,kind,batches[k]);
                });
                foreach(var row in results){
                    rejected+=row.rejected;links+=row.links;turns+=row.turns;
                    covered+=row.covered;tests+=row.tests;bad+=row.bad;blocked+=row.blocked;
                    under.AddRange(row.under);
                    foreach(var line in row.messages)log.WriteLine(line);
                    if(row.best<best){corner=row.corner;best=row.best;}
                }
                errors+=bad;
                Debug.Log($"Heavy drive city={region.world} vehicle={kind} links={links} turns={turns} covered={covered} rejected={rejected} noOnward={blocked} intervals={tests} hits={bad} ms={timer.ElapsedMilliseconds}");
                Views(folder,body,corner,false);
                int drives=Crossings(body,under,folder,log,out int failures);
                errors+=failures;
                if(drives==0||turns==0)errors++;
            }
            return errors==0;
        }
    }
}
