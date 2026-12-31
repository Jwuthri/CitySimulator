using System;
using System.IO;
using System.Collections;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static void OvernightChecks(Action<bool,string> check){
            using var people=new NativeArray<Citizen>(1,Allocator.Temp);
            using var sites=new NativeArray<Site>(4,Allocator.Temp);
            using var services=new NativeArray<RunInfo>(2,Allocator.Temp);
            using var calls=new NativeArray<TimetableEntry>(4,Allocator.Temp);
            using var occupied=new NativeArray<ulong>(640,Allocator.Temp);
            using var sold=new NativeArray<int2>(ReservationJob.SpanCount,Allocator.Temp);
            using var tickets=new NativeList<Ticket>(8,Allocator.Temp);
            var job=new ReservationJob{count=1,scanAll=true,people=people,sites=sites,size=16,services=services,calls=calls,
                occupied=occupied,soldOut=sold,tickets=tickets,serviceDay=7};
            for(int i=0;i<4;i++)job.calls[i]=new TimetableEntry{stop=i,arrival=10*(i%2),dwell=.5f};
            for(int i=0;i<2;i++)job.services[i]=new RunInfo{fleet=1,seats=1,stops=2,visits=2,first=i*2,interval=20,
                period=20,loop=true,offset=i*320,words=1,revision=i+51};
            void Run(int end){
                job.people[0]=new Citizen{Id=3,Home=0,Work=3,Employer=Kind.Clinic,Travel=TravelMode.Bus,Line=1,Board=0,Alight=1,
                    RailFrom=0,RailTo=1,SecondFrom=0,SecondTo=1,SecondBoard=2,SecondAlight=3,Connection=2,StartMinute=930,EndMinute=end};
                tickets.Clear();
                for(int i=0;i<640;i++)job.occupied[i]=0;
                job.Execute();
            }
            Run(1406);
            var a=tickets[2];var b=tickets[3];
            check(a.seat==0&&b.seat==0&&a.serviceDay==7&&b.serviceDay==8&&a.aboard<1440&&b.aboard<60&&people[0].HomeMinutes>34,
                $"overnight change {a.serviceDay}/{a.aboard} to {b.serviceDay}/{b.aboard} duration {people[0].HomeMinutes}");
            Run(1406);
            check(tickets[3].run==b.run&&tickets[3].seat==0&&tickets[3].revision==51,"rebuild keeps morning reservation");
            Run(1439);check(tickets[2].seat<0&&tickets[3].seat<0,"missed last departure releases both segments");
            var service=services[0];service.fleet=0;job.services[0]=service;Run(1406);
            check(tickets[2].seat<0&&tickets[3].seat<0,"cancelled connection");
            service.fleet=1;service.revision++;job.services[0]=service;Run(1406);
            check(tickets[3].revision==52&&tickets[3].seat==0,"rebook on edited service");
        }

        IEnumerator AzureMarketFlight(Func<string,IEnumerator> shot,string dir){
            int errors=0;
            void Check(bool ok,string label){
                if(!ok){Debug.LogError("Azure16 failed "+label);errors++;}
                else Debug.Log("Azure16 passed "+label);
            }
            void Aim(int at){
                focus=goal=Pos(at%N,at/N)+Vector3.up*4;distance=goalDistance=115;angle=goalAngle=-23;tilt=goalTilt=38;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Begin(true);SetSpeed(0);Close();clock=11;localTime=12;compactHud=true;largerText=Screen.width<=1280;cycle=hideUI=false;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-azure16Minute")>=0){
                yield return MarketMinute(dir);yield break;
            }
            OvernightChecks(Check);MarketChecks(Check);
            Neighbourhood(-1,1);UpdateDesk();
            int clinic=-1,patients=-1;
            foreach(var z in zones)if(z.lot>=0&&z.patients>patients){patients=z.patients;clinic=z.lot;}
            Check(clinic>=0,"clinic open");
            if(clinic>=0){
                Aim(clinic);Neighbourhood(clinic,1);UpdateDesk();
                yield return shot("Clinic");careView=1;yield return shot("Patient");
                careView=2;yield return shot("Trial");OpenNightDesk(clinic);yield return shot("Staff");
                Check(nightWorkers.Count>0,"night roster "+nightWorkers.Count);
            }
            Close();
            int road=MarketBay(out bool flip);
            if(road>=0){
                int money=wallet.Money;Aim(road);OpenStreetTask(road,0);otherCurb=flip;curbEnd=20;
                yield return shot("Curb");Close();Check(money==wallet.Money&&tiles[road].loadingMate==0,"cancelled curb preview is free");
            }
            int line=Array.FindIndex(buses.Lines,l=>l.Active&&!l.surveyed&&l.stops.Length>=3);
            Check(line>=0,"regular bus service");
            if(line>=0){
                var l=buses.Lines[line];Aim(l.stops[1]);OpenLineLab(line,1);labKind=1;PriceTrial();
                Check(labStops.Count==2&&l.stops.Length>2,"short turn preview preserves service, affected "+labLost);
                yield return shot("Short");labKind=0;PriceTrial();yield return shot("Coach");
                bool managed=wallet.MunicipalFleet;
                wallet.MunicipalFleet=true;buses.Refresh();PriceTrial();
                Check(labSpare>0||labIssue!=null,"no coach offer without depot capacity");
                wallet.MunicipalFleet=managed;buses.Refresh();PriceTrial();
                int fleet=l.Fleet;
                if(labIssue==null){
                    CommitTrial();Check(trials.Count>0&&l.Fleet==fleet+1,"one extra coach");
                    Close();
                    string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                    try{WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));}finally{File.Delete(path);}
                    Check(trials.Count>0&&buses.Lines[line].Fleet==fleet+1,"trial and fleet survive save");
                    for(int i=0;i<8;i++){
                        localTime=8;passengers.Dispatch(480,FastRouteRevision);ObserveTransit();
                        var riders=new System.Collections.Generic.List<int>{13,21};
                        passengers.NoteCall(line,1,0,490,3,4,2,default,1,riders,4);
                        passengers.NoteCall(line,1,0,500,2,4,2,default,1,riders,14);
                        localTime=9;passengers.Dispatch(540,FastRouteRevision);ObserveTransit();
                        AdvanceCityDay();
                    }
                    OpenLineLab(line,1);yield return shot("Results");
                    Check(trials.Count>0&&!trials[0].interrupted&&trials[0].after[6].calls>0,"seven completed days");
                    if(trials.Count>0){
                        var result=trials[0].after[6];
                        Check(result.left==4&&result.riders?.Length==2&&result.minutes==60,"four events, two people and one service hour");
                    }
                }else Debug.Log("Azure16 coach blocked "+labIssue);
            }
            Debug.Log("Azure16 finished "+errors+" errors");
        }
        int MarketBay(out bool flip){
            int best=-1,score=-1;flip=false;
            for(int i=0;i<sim.DeliveryCount;i++){
                var d=sim.DeliveryAt(i);int road=sim.Frontage(d.Shop);
                if(road<0||d.Unload<480||d.Arrival>=1196)continue;
                otherCurb=false;
                if(CurbQuote(road,out int mate,out int side)!=null)continue;
                otherCurb=!CurbWindow.Serves(road,side,d.Shop,N);
                if(CurbQuote(road,out mate,out side)!=null||!CurbWindow.Serves(road,side,d.Shop,N))continue;
                int rank=LaneLayout.BikeFor(tiles[road],side)?4:0;
                foreach(var line in buses.Lines)if(line.Active)foreach(int stop in line.stops)
                    if(Journey.Blocks(stop,road,N)<4)rank+=3;
                if(rank<=score)continue;
                best=road;score=rank;flip=otherCurb;
            }
            return best;
        }

        float marketCaptureStep;
        IEnumerator MarketMinute(string dir){
            int road=MarketBay(out bool flip);
            if(road>=0){OpenStreetTask(road,0);otherCurb=flip;curbEnd=20;ApplyCurb(false);Close();}
            int index=-1;
            for(int j=0;j<sim.DeliveryCount;j++){
                var d=sim.DeliveryAt(j);
                if(d.Bay==road+1&&road>=0){index=j;break;}
                if(index<0&&d.Unload>=480)index=j;
            }
            if(index<0){Debug.LogError("Azure16 no load");yield break;}
            var load=sim.DeliveryAt(index);
            road=load.Bay>0?load.Bay-1:sim.Frontage(load.Shop);
            localTime=(load.Unload-0.33f)/60;
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            Snapshot saved;
            try{WriteSave(path,SnapshotNow());saved=ReadSave(path);}finally{File.Delete(path);}
            const int fps=12;
            Time.captureFramerate=fps;marketCaptureStep=1f/fps;
            for(int pass=0;pass<4;pass++){
                if(pass>0)Begin(false,saved);
                SetSpeed(0);Close();hideUI=true;cycle=false;skyMode=pass==1?3:1;clock=12;
                localTime=(load.Unload-.33f)/60;
                string folder=dir+new[]{"Street","Rain","Above","Cyclist"}[pass]+"/";Directory.CreateDirectory(folder);
                focus=goal=Pos(road%N,road/N)+Vector3.up*1.4f;
                angle=goalAngle=(Streets.Links(tiles,road%N,road/N)==10?90:0)-12;
                distance=goalDistance=pass==2?46:24;tilt=goalTilt=pass==2?63:8;
                if(pass==3){
                    for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                        if(c.Travel!=TravelMode.Bicycle||c.Scooter||c.Work<0||c.Outbound<5||c.ClinicAddress>0)continue;
                        float at=(c.RoadArrival-c.Outbound*.6f)/60;
                        if(!traffic.AtTime(c,at,FastRouteRevision,out var bike)||!bike.Bicycle||bike.Id!=c.Id)continue;
                        localTime=at;Meet(bike);FollowStreet();SetSpeed(0);hideUI=true;
                        focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;
                        Debug.Log($"Azure16 cyclist {c.Id} {c.Name}");break;
                    }
                }
                PlaceCamera();view.Rebuild(true);
                for(int i=0;i<12;i++)yield return null;
                FleetAudit.current=new FleetAudit();
                var names=new System.Collections.Generic.HashSet<int>();
                var aboard=new System.Collections.Generic.List<Ticket>();
                using var roster=new StreamWriter(folder+"manifest.csv");
                roster.WriteLine("frame,role,actor,name,line,vehicle,run,seat");
                roster.WriteLine($"0,Delivery,{load.TruckId},Shop {load.Shop} cases {load.Cases},,,,");
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                using var log=new StreamWriter(folder+"actors.csv");
                log.WriteLine("frame,minute,id,key,role,model,style,activity,network,coach,x,y,z,lean,door,metres,speed,hold,onScreen");
                Debug.Log($"Azure16 minute {folder} truck {load.TruckId} cases {load.Cases} shop {load.Shop} road {road} time {load.Unload}");
                streetSeconds=0;SetSpeed(1);
                for(int i=0;i<60*fps;i++){
                    yield return new WaitForEndOfFrame();
                    CaptureFrame(img);img.Apply();
                    File.WriteAllBytes(folder+i.ToString("D4")+".jpg",img.EncodeToJPG(85));
                    for(int j=0;j<traffic.Street.Count;j++){
                        var a=traffic.Street.Items[j];
                        if((a.Position-focus).sqrMagnitude>55*55)continue;
                        var p=cam.WorldToViewportPoint(a.Position+Vector3.up);
                        string role=a.Freight?"Van":a.Bicycle?"Cycle":a.Shopping?"Customer":a.Kind.ToString();
                        if(a.Person&&a.Id>0&&names.Add(a.Id)&&sim.TryCitizen(a.Id,out var resident))
                            roster.WriteLine($"{i},{role},{a.Id},{resident.Name},,,,");
                        if(a.Kind==StreetKind.Bus&&i%fps==0){
                            int coach=a.Key%BusNetwork.MaxFleet;
                            passengers.VisitOnboard(a.Line,coach,aboard);
                            foreach(var rider in aboard)roster.WriteLine($"{i},Riding,{rider.id},,{a.Line+1},{coach},{rider.run},{rider.seat+1}");
                        }
                        log.WriteLine(FormattableString.Invariant($"{i},{localTime*60:F3},{a.Id},{a.Key},{role},{a.Model},{a.Style},{a.Activity},{a.Network},{a.VehicleIndex},{a.Position.x:F2},{a.Position.y:F3},{a.Position.z:F2},{a.Lean:F2},{a.DoorFraction:F2},{a.RouteMeter:F2},{a.Speed:F2},{a.Hold},{p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1}"));
                    }
                }
                SetSpeed(0);Destroy(img);
                FleetAudit.current.Save(folder+"fleet.csv");FleetAudit.current=null;
                using var stops=new StreamWriter(folder+"stops.csv");
                stops.WriteLine("line,stop,minute,calls,boarded,misses");
                foreach(var h in passengers.SaveHours())stops.WriteLine(FormattableString.Invariant($"{h.line+1},{h.stop+1},{h.last:F3},{h.calls},{h.boarded},{h.left}"));
            }
            marketCaptureStep=0;Time.captureFramerate=0;Debug.Log("Azure16 fixed minute finished");
        }
    }
}
