using UnityEngine;
using System.Collections;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Link the normally isolated photography lot to a populated road network.
        void ConnectTestArena(int street){
            var queue=new System.Collections.Generic.Queue<int>();
            var parent=new System.Collections.Generic.Dictionary<int,int>();
            int start=street+3;
            queue.Enqueue(start);parent[start]=-1;
            while(queue.Count>0){
                int p=queue.Dequeue();
                if(tiles[p].kind==Kind.Road){
                    for(int k=parent[p];k!=-1;k=parent[k])tiles[k].kind=Kind.Road;
                    break;
                }
                foreach(int n in new[]{p-1,p+1,p-Grid.N,p+Grid.N}){
                    if((uint)n>=tiles.Length||parent.ContainsKey(n)||tiles[n].land!=Land.Plain||
                        tiles[n].kind!=Kind.Empty&&tiles[n].kind!=Kind.Road||
                        Mathf.Abs(n%Grid.N-street%Grid.N)<=2&&Mathf.Abs(n/Grid.N-street/Grid.N)<=5)continue;
                    parent[n]=p;queue.Enqueue(n);
                }
            }
            sim.Refresh();
        }

        // A second audience shares the street, train and parking during a show.
        void CheckConcurrentShows(int theater){
            int cinema=-1;
            for(int dx=-2;dx<=2;dx++){
                int candidate=theater+dx;
                if(tiles[candidate].kind==Kind.Empty&&tiles[candidate-Grid.N].kind==Kind.Road){
                    cinema=candidate;break;
                }
            }
            if(cinema<0){Debug.LogError("Concurrent venue site failed");return;}
            var previous=tiles[cinema];
            try{
                tiles[cinema]=new Tile{kind=Kind.Park,design=6};
                sim.Refresh();
                traffic.EnsureDay(FastRouteRevision);
                var identities=new System.Collections.Generic.HashSet<int>();
                var spaces=new System.Collections.Generic.HashSet<ParkingBay>();
                var seats=new System.Collections.Generic.HashSet<(int network,int run,int seat)>();
                foreach(int lot in new[]{theater,cinema}){
                    var show=sim.EventAt(lot);
                    if(show==null||show.supporters.Count==0){Debug.LogError("Concurrent attendance failed");continue;}
                    foreach(var visit in show.supporters){
                        if(!identities.Add(visit.id)||!sim.Traveler(visit.id,out var person)||person.match.lot!=lot){
                            Debug.LogError("Concurrent identity failed");continue;
                        }
                        if(person.match.mode==TravelMode.Car){
                            var stay=traffic.Parking.Stay(visit.id,false);
                            if(stay==null||!stay.Here(1150)||!spaces.Add(stay.bay))Debug.LogError("Shared parking failed");
                        }
                        if(person.match.mode==TravelMode.Train){
                            var rider=person.ForMatch();
                            foreach(bool back in new[]{false,true})
                                if(!passengers.Find(rider,back,out var t)||!seats.Add((t.network,t.run,t.seat)))
                                    Debug.LogError("Shared train seats failed");
                        }
                    }
                }
                Debug.Log($"QA concurrent audiences {identities.Count} unique people, {spaces.Count} bays, {seats.Count} train reservations");
            }finally{
                tiles[cinema]=previous;
                sim.Refresh();
                traffic.EnsureDay(FastRouteRevision);
            }
        }

        IEnumerator CheckEvent(int id,System.Func<string,IEnumerator> photo){
            var e=sim.EventAt(id);
            if(e==null||!e.Connected){Debug.LogError("Venue schedule failed");yield break;}
            {
                wallet.Money=Mathf.Max(wallet.Money,30000);
                int line=MetroNetwork.LineCount-1;
                metro.Clear(line);
                int far=-1;
                for(int j=0;sim.TryScheduled(j,out var guest,out _);j++){
                    int road=sim.Frontage(guest.Home);
                    if(road>=0&&Mathf.Abs(road%Grid.N-e.front%Grid.N)+Mathf.Abs(road/Grid.N-e.front/Grid.N)>18){far=road;break;}
                }
                int service=RailNetwork.LineCount-1;
                rail.Clear(service);
                if(rail.Change(service,e.front,out _)!=null||rail.Change(service,far,out _)!=null)
                    Debug.LogError("Guest train setup failed");
                if(metro.Add(line,far)!=null||metro.Add(line,e.front)!=null)Debug.LogError("Fan metro setup failed");
                sim.Refresh();
            }
            OpenEvent(id);
            SkipEvent(e.DaysUntil,e.Gates-12);rate=0;
            e=sim.EventAt(id);
            int before=wallet.Money-wallet.parkingIncome;
            {
                Debug.Log($"QA visitors {e.carGuests} car {e.trainGuests} train, {e.attendance} admitted of {e.demand}");
                int cars=0,trains=0;
                foreach(int key in e.visitors){
                    if(!sim.Traveler(key,out var guest)||sim.TryCitizen(key,out _)){Debug.LogError("Guest identity failed");break;}
                    var plan=guest.match;
                    if(plan.Return>=1440||guest.Trip((plan.Return+.5f)/60,out _,out _,out _)||guest.Destination(e.start/60f)!=id||
                        !guest.Trip((plan.leave+.5f)/60,out int from,out int to,out _)||from!=id||to!=guest.Home)
                        Debug.LogError("Guest return failed");
                    if(plan.mode==TravelMode.Car){
                        var bay=traffic.Parking.Stay(key,false);
                        if(bay==null||!bay.Here(e.start)||bay.Here(plan.Return))Debug.LogError("Guest bay failed");
                        if(cars<3&&traffic.AtTime(guest,(plan.Depart+.5f)/60,FastRouteRevision,out var a)&&
                            traffic.AtTime(guest,(plan.Return-.5f)/60,FastRouteRevision,out var b)&&
                            a.Kind==StreetKind.Driver&&b.Kind==StreetKind.Driver)cars++;
                    }else if(trains<3){
                        var traveler=guest.ForMatch();
                        if(passengers.Find(traveler,false,out var outbound)&&passengers.Find(traveler,true,out var inbound)&&
                            traffic.AtTime(guest,(outbound.aboard+outbound.exit)/120,FastRouteRevision,out var a)&&
                            traffic.AtTime(guest,(inbound.aboard+inbound.exit)/120,FastRouteRevision,out var b)&&
                            a.Kind==StreetKind.Passenger&&b.Kind==StreetKind.Passenger)trains++;
                    }
                }
                Debug.Log($"QA guest round trips {cars} car {trains} train");
                if(cars==0||trains==0||e.attendance!=e.fans.Count+e.visitors.Count)Debug.LogError("Guest travel failed");
                Debug.Log($"QA fans {e.walkers} walk {e.drivers} drive {e.riders} metro");
                foreach(var lot in traffic.Parking.facilities){
                    var dest=new ParkingLot(e.lot,tiles[e.lot],e.front,view.LotFacing(e.lot,tiles[e.lot]),false);
                    Debug.Log($"QA lot {lot.id} front {lot.front} bays {lot.usable} path {ParkingWalk(lot,dest)!=null} stays {lot.stays.Count}");
                }
                int[] routes=new int[6];
                foreach(int i in e.fans){
                    sim.TryScheduled(i,out var fan,out _);
                    var t=fan.match;
                    if(routes[(int)t.mode]<3&&traffic.AtTime(fan,(t.Depart+.5f)/60,FastRouteRevision,out var a)&&
                        traffic.AtTime(fan,(t.leave+.5f)/60,FastRouteRevision,out var b)){
                        if(t.mode==TravelMode.Metro){
                            var rider=fan.ForMatch();
                            if(!passengers.Find(rider,false,out var first)||!passengers.Find(rider,true,out var last)||
                                !traffic.AtTime(fan,(first.aboard+first.exit)/120,FastRouteRevision,out a)||a.Kind!=StreetKind.Passenger||
                                !traffic.AtTime(fan,(last.aboard+last.exit)/120,FastRouteRevision,out b)||b.Kind!=StreetKind.Passenger)
                                Debug.LogError("Fan seat failed");
                        }
                        if(t.mode==TravelMode.Car){
                            var stay=traffic.Parking.Stay(fan.Id,false);
                            if(stay==null||stay.Missed||!stay.Here(e.start)||stay.Here(t.Return)||
                                !traffic.AtTime(fan,((stay.arrival+stay.Inside)*.5f)/60,FastRouteRevision,out a)||a.Kind!=StreetKind.Walker||
                                !traffic.AtTime(fan,((stay.Leave+stay.departure)*.5f)/60,FastRouteRevision,out b)||b.Kind!=StreetKind.Walker)
                                Debug.LogError("Fan parking handoff failed");
                        }
                        routes[(int)t.mode]++;
                    }
                    if(t.Return>=1440||fan.Activity(e.start/60f)!="At the "+t.Venue||fan.Destination(e.start/60f)!=id||fan.Destination((t.Return+.5f)/60)!=fan.Home||
                        !fan.Trip((t.Depart+.5f)/60,out int from,out int to,out _)||from!=fan.Home||to!=id||
                        !fan.Trip((t.leave+.5f)/60,out from,out to,out _)||from!=id||to!=fan.Home)
                        Debug.LogError("Fan itinerary failed");
                }
                Debug.Log($"QA fan poses {string.Join(",",routes)}");
                if(e.fans.Count==0||e.Football&&(routes[1]==0||routes[2]==0||routes[4]==0))Debug.LogError("Fan travel modes failed");
            }
            int quiet=sim.Congestion(e.front,e.start);
            SkipEvent(0,e.Gates+19);rate=0;
            int sold=e.Entered(localTime*60);
            int rush=sim.Congestion(e.front,localTime*60);
            if(sold<=0||wallet.Money-wallet.parkingIncome!=before+sold*e.price||rush<=quiet)Debug.LogError("Venue admission or traffic failed "+e.design);
            {
                EventCamera(e,false);focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                yield return photo(e.Football?"Gates":Catalog.Choice(Kind.Park,e.design)+"Arrivals");
                Save(true);FinishSave();
                var data=ReadSave(FileName(true));
                using(var restored=new CitySim(data.tiles,Grid.N,data.state)){
                    restored.CollectTickets(data.localTime*60);
                    if(restored.State.Money!=wallet.Money)Debug.LogError("Duplicate gate after reload failed");
                    restored.CollectTickets(e.start);
                    if(restored.State.Money-restored.State.parkingIncome!=before+e.attendance*e.price)Debug.LogError("Reloaded gate revenue failed");
                }
            }
            SkipEvent(0,e.start+31.82f);rate=0;
            sim.CollectTickets(localTime*60);
            if(e.Inside(localTime*60)!=e.attendance||wallet.Money-wallet.parkingIncome!=before+e.attendance*e.price)
                Debug.LogError("Event ledger failed "+e.design);
            if(e.Football){
                EventCamera(e,true);focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                yield return photo("MatchDay");
                hideUI=true;focus=Footprint.At(id,tiles[id]).Center;angle=-13;distance=100;tilt=53;PlaceCamera();
                yield return photo("FullHouse");hideUI=false;
                var first=new Football(e,e.start+47);
                var last=new Football(e,e.End);
                if(!first.half||first.playing||last.playing||first.home>last.home||first.away>last.away||last.elapsed!=90)
                    Debug.LogError("Match clock failed");
            }
            if(!e.Football){
                OpenEvent(id);ToggleVenue();
                yield return null;yield return null;
                int seen=0;
                for(int section=0;section<CabinView.Sections(e);section++){
                    venueSection=section;
                    yield return null;
                    seen+=venueStudio.VisibleGuests;
                    if(section!=0)continue;
                    var rt=venueStudio.VenueFrame;
                    var prior=RenderTexture.active;
                    var frame=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    try{
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..","..",Catalog.Choice(Kind.Park,e.design)+"Inside.png"),frame.EncodeToPNG());
                    }finally{RenderTexture.active=prior;Destroy(frame);}
                }
                if(seen!=e.attendance)Debug.LogError("Interior roster failed "+e.design+" "+seen+"/"+e.attendance);
                Debug.Log("QA interior "+e.design+" guests "+seen);
                LeaveVenue();
            }
            SkipEvent(0,e.End+12);rate=0;
            if(e.Inside(localTime*60)>=e.attendance||e.Inside(e.End+35)!=0||sim.Congestion(e.front,localTime*60)<=quiet)
                Debug.LogError("Departure wave failed "+e.design);
            Debug.Log($"QA event {e.design}: {e.attendance} paid, gate {e.attendance*e.price}, traffic {quiet} to {rush}");
            {
                EventCamera(e,false);focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                yield return photo(e.Football?"FullTime":Catalog.Choice(Kind.Park,e.design)+"Departures");
                if(e.Football&&System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-eventFilm")>=0)
                    yield return FilmMatch(e);
                float clockBeforePreview=localTime;
                foreach(var mode in new[]{TravelMode.Car,TravelMode.Train}){
                    localTime=(e.Gates-90)/60f;
                    if(!FollowFan(e,mode,localTime*60,true)){Debug.LogError("Visitor follow failed "+mode);continue;}
                    int rider=subject.Id;
                    rate=0;
                    if(!sim.Traveler(rider,out var guest))continue;
                    float minute;
                    if(mode==TravelMode.Train){
                        passengers.Find(guest.ForMatch(),false,out var seat);
                        minute=(seat.aboard+seat.exit)*.5f;
                    }else{
                        var stop=traffic.Parking.Stay(rider,false);
                        minute=stop.Approach-.04f;
                    }
                    localTime=minute/60;
                    StartFollowing(guest,false);rate=0;
                    focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                    yield return photo((e.Football?"":Catalog.Choice(Kind.Park,e.design))+"Visitor"+mode);
                    OpenEvent(id);localTime=(e.start+5)/60f;
                    if(!FollowFan(e,mode,localTime*60,true)||subject.Id!=rider||!subject.Returning)
                        Debug.LogError("Visitor homebound follow failed "+mode);
                    rate=0;OpenEvent(id);
                }
                localTime=clockBeforePreview;
            }
            if(e.Football){
                ScheduleFixture(@"{""home"":""Seaside"",""away"":""Northside"",""minute"":660,""date"":""2034-06-07""}",id);
                Save(true);FinishSave();
                var saved=ReadSave(FileName(true));
                using(var tomorrow=new CitySim(saved.tiles,Grid.N,saved.state)){
                    tomorrow.Step();
                    var next=tomorrow.EventAt(id);
                    if(next?.fixture?.home!="Seaside"||next.fixture.away!="Northside"||next.start!=660||!next.Today)
                        Debug.LogError("Imported fixture reload failed");
                    else Debug.Log("QA fixture restored for tomorrow");
                }
                wallet.fixture=null;sim.Refresh();
            }
            if(e.design==5)CheckConcurrentShows(id);
            Close();localTime=8;
        }

        // Optional deterministic camera pass using the actual game renderer.
        IEnumerator FilmMatch(VenueEvent e){
            var path=System.IO.Path.Combine(Application.dataPath,"..","..","MatchFrames");
            System.IO.Directory.CreateDirectory(path);
            var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var center=Footprint.At(e.lot,tiles[e.lot]).Center;
            int scoring=31;
            for(int p=0;p<90;p++){
                var shot=new Football(e,e.start+p+(p>=45?15:0)+.98f);
                if(shot.goal){scoring=p;break;}
            }
            float scoringMinute=e.start+scoring+(scoring>=45?15:0);
            const int fps=24;
            float original=localTime;
            for(int i=0;i<fps*16;i++){
                float time=i/(float)fps;
                if(time<3||time>=13){
                    bool exit=time>=13;
                    float seconds=exit?time-13:time;
                    localTime=((exit?e.End+12:e.Gates+19)+seconds/60)/60;
                    focus=center+Vector3.back*31+Vector3.up*3;
                    distance=50;angle=(exit?19:-21)+seconds*2;tilt=17;hideUI=true;
                }else if(time<6){
                    localTime=(e.start+4+(time-3)/60)/60;
                    focus=center;distance=105;angle=-17+(time-3)*3;tilt=50;hideUI=true;
                }else{
                    localTime=(scoringMinute+(51.7f+time-6)/60)/60;
                    EventCamera(e,true);focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;hideUI=false;
                }
                PlaceCamera();yield return null;yield return new WaitForEndOfFrame();
                frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(path,i.ToString("D4")+".jpg"),frame.EncodeToJPG(94));
            }
            Destroy(frame);hideUI=false;localTime=original;
        }
    }
}
