using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven
{
    internal sealed partial class ParisFlow
    {
        Car example;
        float mouthMetres,exitMetres;
        Vector3 exitPosition,exitDirection;
        internal void ShowPassage(bool leaving,out Vector3 at,out Vector3 forward){
            var c=example;
            var m=c.motor;
            if(!leaving){
                var actor=m.pose;
                actor.Speed=7;actor.Position=c.path[0];actor.Forward=(c.path[1]-c.path[0]).normalized;
                m.Start(signals,c.path,c.meters,actor,0);
                m.Position(c.path,c.meters);
                cars.Add(c);
            }
            var empty=new TrafficProximity();empty.Clear();
            float goal=leaving?Mathf.Min(c.meters[^1]-.1f,exitMetres+3):mouthMetres-2;
            for(int frame=0;frame<10000&&m.progress<goal;frame++)
                m.Advance(signals,empty,c.path,c.meters,.1f,frame*.1f,9,c.meters[^1],tiles);
            at=exitPosition;forward=exitDirection;
            Debug.Log($"Tunnel preview id={m.pose.Id} distance={m.progress:F1} position={m.pose.Position:F2} visible={!MappedStreets.BehindPortal(m.pose.Position)}");
        }
        // Exercise the same route builder, speed controller, steering and
        // signals as the game. Keep the test road clear of unrelated drivers.
        internal bool AuditBores(string folder,int world,out Vector3 focus,out Vector3 forward){
            int boundary=0,access=0,incomingOnly=0;
            int tried=0,passed=0,blocked=0,orphan=0,dead=0,through=0,incorrect=0;
            float best=float.MaxValue;
            focus=Vector3.zero;forward=Vector3.forward;
            var empty=new TrafficProximity();empty.Clear();
            using var log=new StreamWriter(Path.Combine(folder,"crossings.csv"));
            using var ends=new StreamWriter(Path.Combine(folder,"tunnel-ends.csv"));
            ends.WriteLine("x,z,end_x,end_z,outlet,approach");
            using var tips=new StreamWriter(Path.Combine(folder,"road-ends.csv"));
            log.WriteLine("entry_x,entry_z,exit_x,exit_z,vehicle,entry_m,exit_m,lowest_y,result");
            tips.WriteLine("x,z,width_m,direction,reason");
            for(int e=0;e<map.first.Length;e++){
                ref var s=ref map.spans[e>>1];
                if(s.path||!map.CanDrive(e))continue;
                if(!s.underpass){
                    int links=0;
                    for(int j=map.first[e];j>=0;j=map.next[j])
                        if(j!=(e^1)&&map.CanDrive(j)&&map.HasExit(j))links++;
                    if(links==0){
                        var at=map.Origin(e^1);
                        tips.WriteLine(FormattableString.Invariant($"{at.x:F2},{at.z:F2},{2*s.half:F2},{s.oneWay},surface terminus"));
                        dead++;
                    }
                    continue;
                }
                int approach=-1;
                float dot=-.73f;
                bool incoming=false;
                for(int j=map.first[e^1];j>=0;j=map.next[j]){
                    if(map.spans[j>>1].underpass||!map.CanDrive(j^1))continue;
                    incoming=true;
                    float alignment=Vector3.Dot(map.Dir(j^1),map.Dir(e));
                    if(alignment<=dot||life?.Permitted(j^1)==false||sensor[j^1]?.Closed==true||!OpenBore(j^1,e))continue;
                    dot=alignment;approach=j^1;
                }
                if(!incoming)continue;
                var mouth=map.Origin(e);
                var outlet=map.Destination(e);
                int last=e;
                while(map.TunnelExit(last)>=0&&map.spans[map.TunnelExit(last)>>1].underpass)last=map.TunnelExit(last);
                var terminal=map.Origin(last^1);
                ends.WriteLine(FormattableString.Invariant($"{mouth.x:F2},{mouth.z:F2},{terminal.x:F2},{terminal.z:F2},{outlet},{approach}"));
                if(outlet is MappedStreets.Outlet.Access or MappedStreets.Outlet.IncomingOnly){
                    if(outlet==MappedStreets.Outlet.Access)access++;else incomingOnly++;
                    tips.WriteLine(FormattableString.Invariant($"{mouth.x:F2},{mouth.z:F2},{2*s.half:F2},{s.oneWay},{outlet}"));
                    if(approach>=0||map.HasExit(e))incorrect++;
                    continue;
                }
                bool leaves=outlet==MappedStreets.Outlet.Boundary;
                if(leaves)boundary++;
                if(!map.HasExit(e)){
                    tips.WriteLine(FormattableString.Invariant($"{mouth.x:F2},{mouth.z:F2},{2*s.half:F2},{s.oneWay},no directed tunnel exit"));
                    orphan++;continue;
                }
                through++;
                if(approach<0){
                    tips.WriteLine(FormattableString.Invariant($"{mouth.x:F2},{mouth.z:F2},{2*s.half:F2},{s.oneWay},restricted approach or route"));
                    blocked++;continue;
                }
                var car=new Car();
                float length=BuildPath(car,approach,0,e);
                int entry=car.edges.IndexOf(e);
                if(entry<1){incorrect++;continue;}
                int outside=entry;
                while(outside<car.edges.Count&&map.spans[car.edges[outside]>>1].underpass)outside++;
                if(leaves!=(outside==car.edges.Count)){incorrect++;continue;}
                float start=car.meters[entry-1],end=car.meters[outside-1];
                var exit=leaves?terminal:map.Origin(car.edges[outside]);
                int id=-800000-(++tried);
                var m=car.motor;
                var actor=new StreetActor{Kind=StreetKind.Driver,Id=id,Key=id,Home=-1,Slot=-1,Network=-1,Line=-1,Speed=7};
                m.Start(signals,car.path,car.meters,actor,0);
                m.Position(car.path,car.meters);
                float low=m.pose.Position.y,goal=leaves?Mathf.Max(.01f,length-1.2f):Mathf.Min(length-.02f,end+3);
                bool ok=(leaves?car.edges[^1]==last&&goal>start:goal>end)&&MappedStreets.Node(exit)!=MappedStreets.Node(mouth);
                for(int frame=0;frame<10000&&m.progress<goal&&ok;frame++){
                    var before=m.pose.Position;
                    m.Advance(signals,empty,car.path,car.meters,.1f,frame*.1f,9,length,tiles);
                    low=Mathf.Min(low,m.pose.Position.y);
                    ok=m.pose.Id==id&&m.live&&(before-m.pose.Position).sqrMagnitude<4&&m.wait<105;
                }
                ok&=m.progress>=goal&&(leaves||!MappedStreets.BehindPortal(m.pose.Position));
                if(ok)passed++;
                log.WriteLine(FormattableString.Invariant($"{mouth.x:F2},{mouth.z:F2},{exit.x:F2},{exit.z:F2},{id},{start:F1},{end:F1},{low:F2},{(ok?"pass":"FAIL")}"));
                float rank=world==5?(mouth-new Vector3(1712.3f,0,4129)).sqrMagnitude:
                    (world==7?(mouth-new Vector3(5420,0,7230)).magnitude*.3f:0)+Mathf.Abs(s.half-4.9f)*14+Mathf.Abs(end-start-110)*.1f+(1-dot)*70;
                if(world!=5){
                    // Keep both cameras on the playable map with clear sightlines.
                    if(mouth.x<80||mouth.x>8100||mouth.z<80||mouth.z>8100)rank+=1000;
                    var d=map.Dir(e);
                    for(int k=1;k<=6;k++){
                        var p=mouth-d*(4*k);
                        if(MappedArt.InsideBuilding(p))rank+=150;
                        rank+=Mathf.Min(30,RealRegion.Current.heights[MappedStreets.TileAt(p)])*.45f;
                    }
                }
                if(ok&&!leaves&&rank<best){
                    best=rank;focus=mouth;forward=map.Dir(e);
                    example=car;mouthMetres=start;exitMetres=end;
                    exitPosition=exit;exitDirection=-map.Dir(car.edges[outside]);
                }
            }
            Debug.Log($"Tunnel audit city={world} seams={map.Seams} surfaceEnds={dead} exits={through} noExit={orphan} restricted={blocked} crossings={passed}/{tried} invalid={incorrect} boundary={boundary} access={access} incomingOnly={incomingOnly} focus={focus:F2}");
            return example!=null&&passed==tried&&incorrect==0&&orphan==0;
        }
    }

    public sealed partial class Mayor
    {
        IEnumerator TunnelFlight(){
            var s=liveParis;
            yield return null;
            LiveHome();s.tab=0;s.colors=false;s.collapsed=true;hideUI=true;
            s.history.Seek(Math.Floor(s.data.now-(s.data.local.TimeOfDay.TotalSeconds+43200)%86400),s.data.now);
            yield return null;yield return null;
            bool pass=s.traffic.AuditBores(Path.GetDirectoryName(Application.consoleLogPath),s.place.id,out var at,out var dir);
            if(!pass){Debug.LogError("Tunnel flight failed");Application.Quit(1);yield break;}
            s.traffic.ShowPassage(false,out _,out _);
            float yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            LiveLook(at+Vector3.up*1.8f,23,yaw+6,12);
            yield return LiveShot("mouth");
            LiveLook(at+Vector3.up*1.5f,58,yaw-32,32);
            yield return LiveShot("crossing");
            s.traffic.ShowPassage(true,out at,out dir);
            yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            LiveLook(at+Vector3.up*1.8f,26,yaw-12,11);
            yield return LiveShot("exit");
            Debug.Log("Tunnel flight passed");
            Application.Quit(0);
        }
    }
}
