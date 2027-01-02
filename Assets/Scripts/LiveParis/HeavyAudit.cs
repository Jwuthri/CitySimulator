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
            int crossed=0,access=0,seams=0,noStart=0,noEnd=0,tooTight=0;
            var route=new Course();
            var example=new Course();
            float best=float.MaxValue;
            using var sites=new StreamWriter(Path.Combine(folder,body.bus?"bus-sites.csv":"truck-sites.csv"));
            sites.WriteLine("vehicle,edge,x,z,dx,dz,half,base,level,status");
            using var blocked=new StreamWriter(Path.Combine(folder,body.bus?"bus-reach.csv":"truck-reach.csv"));
            blocked.WriteLine("edge,incoming,terminal,x,z,y,dx,dz,roads,possible,open");
            var ends=new HashSet<(int edge,bool incoming)>();
            foreach(int e in under){
                var q=Station(body,e);
                var mid=map.Origin(e)+map.Dir(e)*(map.spans[e>>1].length*.5f);
                string vehicle=body.bus?"coach":"truck";
                void Site(string status)=>sites.WriteLine(FormattableString.Invariant($"{vehicle},{e},{mid.x:F2},{mid.z:F2},{map.Dir(e).x:F3},{map.Dir(e).z:F3},{map.spans[e>>1].half:F1},{map.spans[e>>1].y:F2},{q.p.y:F2},{status}"));
                void Blocked(string reason){
                    Site(reason);
                    var point=map.Origin(e)+map.Dir(e)*(map.spans[e>>1].length*.5f);
                    string kind=body.bus?"coach":"truck";
                    log.WriteLine(FormattableString.Invariant($"{kind},{e},-1,{point.x:F2},{point.z:F2},{reason}"));
                }

                var nodes=new List<int>();
                List<int> Approach(bool incoming){
                    nodes.Clear();
                    var chain=Daylight(body,e,incoming,nodes.Add);
                    if(chain!=null)return chain;
                    foreach(int u in nodes){
                        var a=Station(body,u);
                        int roads=0,possible=0,day=0;
                        for(int k=map.first[incoming?u^1:u];k>=0;k=map.next[k]){
                            int target=incoming?k^1:k;
                            if(!BusEdge(target,-1)||(target>>1)==(u>>1))continue;
                            roads++;
                            var b=Station(body,target);
                            if(b.f==default)continue;
                            possible++;
                            if(Open(body,b))day++;
                        }
                        if(!ends.Add((u,incoming)))continue;
                        blocked.WriteLine(FormattableString.Invariant($"{e},{incoming},{u},{a.p.x:F2},{a.p.z:F2},{a.p.y:F2},{a.f.x:F2},{a.f.z:F2},{roads},{possible},{day}"));
                    }
                    return null;
                }
                var before=q.f==default?null:Approach(true);
                var after=q.f==default?null:Approach(false);
                if(before!=null&&after!=null){
                    before.RemoveAt(before.Count-1);before.AddRange(after);
                    if(!Follow(body,before,route)){failures++;Site("invalid");continue;}
                }else if(CrossSection(body,e,route)){
                    seams++;
                }else if(!Access(body,before??after,before==null,route)&&!BayDrive(body,e,route)){
                    if(q.f==default){
                        tooTight++;Blocked("narrow");
                        map.Sample(-1,e,-1,map.spans[e>>1].length*.5f,false,0,out var p,out var f);
                        var test=new Pose(p-Right(f)*map.Offset(e,false,0),f);
                        if(!Clear(body,test,test)&&obstacle!=null)
                            Debug.Log($"Heavy obstacle {vehicle} {e} {test.p} type={obstacle.type} shell={obstacle.streetShell} y={obstacle.minHeight}-{obstacle.height} at={obstacle.pickBounds.center} size={obstacle.pickBounds.size}");
                    }
                    else if(before==null){noStart++;Blocked("no approach");}
                    else{noEnd++;Blocked("no exit");}
                    continue;
                }
                bool clear=true;
                // Probe intermediate poses between the exact steering knots.
                for(float m=0;m<=route.Length;m+=.65f){
                    var p=route.At(m);
                    if(!Clear(body,p,p)){clear=false;break;}
                }
                if(!Open(body,route.At(0))||!Open(body,route.At(route.Length)))clear=false;
                if(!clear){Site("contact");failures++;log.WriteLine($"crossing,{e},-1,0,0,replay");}
                else{
                    if(route.bay>0){access++;Site(route.reverseIn?"reverse in":"reverse out");continue;}
                    crossed++;Site("through");
                    float score=Abs(route.Length-35)+(Covered(route.At(route.Length*.5f).p)?0:100)
                        +15*(1-Vector3.Dot(route.heading[0],route.heading[^1]));
                    if(score>=best)continue;
                    best=score;example=route;route=new Course();
                }
            }
            Debug.Log($"Heavy passages city={region.world} bus={body.bus} spans={under.Count} crossed={crossed} access={access} seams={seams} noEntry={noStart} noExit={noEnd} narrow={tooTight} contacts={failures}");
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
                double coveredMetres=0,gapMetres=0,totalRoad=0,drift=0;
                int samples=0,remote=0,excursions=0;float worst=0;
                using var trace=new StreamWriter(Path.Combine(folder,"coach-fit.csv"));
                trace.WriteLine("line,from,to,road,furthest,average");
                foreach(var p in timetable.busPaths){
                    bool entered=false;
                    if(p.bearing!=null){
                        gapMetres+=Max(0,p.length[0]-p.surveyStart)+Max(0,p.surveyEnd-p.length[^1]);
                        float distance=0,off=0,largest=0;int count=0;
                        for(int j=1;j<p.points.Length;j++)
                            if(!p.Outside((p.length[j-1]+p.length[j])*.5f))distance+=Distance(p.points[j-1],p.points[j]);
                        for(float m=p.surveyStart;m<=p.surveyEnd;m+=45){
                            int j=Array.BinarySearch(p.sourceLength,m);
                            j=Clamp(j>=0?j:~j,1,p.sourceLength.Length-1);
                            var at=Vector3.Lerp(p.sourcePoints[j-1],p.sourcePoints[j],InverseLerp(p.sourceLength[j-1],p.sourceLength[j],m));
                            if(!InCity(at))continue;
                            float error=Distance(at,p.Point(m));
                            if(error>125)remote++;
                            off+=error;count++;largest=Max(largest,error);
                        }
                        totalRoad+=distance;drift+=off;samples+=count;worst=Max(worst,largest);
                        trace.WriteLine(FormattableString.Invariant($"{p.line.name},{p.surveyStart:F1},{p.surveyEnd:F1},{distance:F1},{largest:F1},{off/Max(1,count):F1}"));
                        bool ClosedEnd(int i)=>!Open(coach,new Pose(p.points[i],p.bearing[i]));
                        if(p.points.Length<2||ClosedEnd(0)||ClosedEnd(p.points.Length-1))errors++;
                        if(p.length[0]!=p.surveyStart||p.length[^1]!=p.surveyEnd)errors++;
                    }
                    for(int j=1;j<p.points.Length;j++){
                        var a=p.points[j-1];var b=p.points[j];
                        if(!InCity(a)&&!InCity(b))continue;
                        if(!entered){routes++;entered=true;}
                        if(!p.Outside(p.length[j-1])&&p.Outside((p.length[j-1]+p.length[j])*.5f)){
                            // Only allow a recorded exit at the survey boundary.
                            // Check the original shape throughout the interval.
                            bool external=p.excursions!=null&&p.excursions.Contains((p.length[j-1],p.length[j]))
                                &&Open(coach,new Pose(a,p.bearing[j-1]))&&Open(coach,new Pose(b,p.bearing[j]))
                                &&Crossing(a,p.bearing[j-1],p.Point(p.length[j-1]+.05f),false)
                                &&Crossing(b,p.bearing[j],p.Point(p.length[j]-.05f),true);
                            for(float m=p.length[j-1]+1;external&&m<p.length[j];m+=2)
                                if(InCity(p.Point(m)))external=false;
                            if(external){excursions++;continue;}
                            errors++;breaks++;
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
                Debug.Log($"Coach fit city={region.world} driven={totalRoad:F0} samples={samples} deviation={drift/Max(samples,1):F1} worst={worst:F0} remote={remote} excursions={excursions}");
                Debug.Log($"Heavy timetable city={region.world} routes={routes} samples={segments} covered={passages} driven={coveredMetres:F0} breaks={breaks} missing={gapMetres:F0} hits={errors} ms={timer.ElapsedMilliseconds}");
            }
            if(timetable==null||misses>0||region.world is >=5 and <=11&&matchedPaths==0)errors++;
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
                string prior=Path.Combine(folder,"heavy_sites.csv");
                if(File.Exists(prior))foreach(var line in File.ReadLines(prior)){
                    var fields=line.Split(',');
                    if(fields[0]!=region.world.ToString()||fields[1]!=kind)continue;
                    // Grade adjustments can split a junction, renumbering
                    // every subsequent edge. Match location AND travel axis.
                    float Field(int k)=>float.Parse(fields[k],System.Globalization.CultureInfo.InvariantCulture);
                    var where=new Vector3(Field(3),0,Field(4));
                    var axis=new Vector3(Field(6),0,Field(7));
                    int tile=TileAt(where),x=tile%Grid.N,z=tile/Grid.N,pick=-1;
                    for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
                    for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
                    for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                        int e=k*2+(Vector3.Dot(axis,map.spans[k].dir)<0?1:0);
                        if(!BusEdge(e,-1)||(axis-map.Dir(e)).sqrMagnitude>.00001f)continue;
                        if(Distance(where,map.Origin(e)+map.Dir(e)*(.5f*map.spans[k].length))>=.05f)continue;
                        if(pick>=0&&pick!=e)errors++;
                        pick=e;
                    }
                    if(pick<0){errors++;Debug.LogError($"Lost passage {kind} {where} {axis}");}
                    else if(!under.Contains(pick))under.Add(pick);
                }
                int drives=Crossings(body,under,folder,log,out int failures);
                errors+=failures;
                if(drives==0||turns==0)errors++;
            }
            return errors==0;
        }
    }
}
