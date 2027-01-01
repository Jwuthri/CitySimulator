using System.Collections;
using UnityEngine;

namespace Haven
{
    internal sealed partial class CabinView
    {
        internal void CaptureParisCoach(string path){
            var prior=RenderTexture.active;
            var frame=new Texture2D(film.width,film.height,TextureFormat.RGB24,false);
            try{
                RenderTexture.active=film;
                frame.ReadPixels(new Rect(0,0,film.width,film.height),0,0);
                frame.Apply();
                System.IO.File.WriteAllBytes(path,frame.EncodeToPNG());
            }finally{RenderTexture.active=prior;Object.Destroy(frame);}
        }
    }

    public sealed partial class Mayor
    {
        // Sample the same playable city twice, with identical lighting, camera,
        // service day and clock. No advances through midnight or saved edits.
        IEnumerator ParisMatchReport(){
            SetSpeed(0);SetSun(14);
            // Map startup launches this coroutine before its finally block.
            // Refreshing earlier leaves the first sample on the launch date.
            while(preparing!=0||midnightPending||midnightRequested)yield return null;
            var p=sim.mobility;
            p.off=true;p.open=false;
            liveParis.counters=false;
            var folder=System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            var game=ParisMobility.Sample("football");
            foreach(var item in p.Calendar)
                if(item.kind=="football"&&item.text.Contains("Auxerre")){game=item;break;}
            if(game.at>0){
                p=sim.mobility=new ParisMobility(sim,ParisGeo.Local(System.DateTimeOffset.FromUnixTimeSeconds(game.at)).Date);
                p.off=true;
            }
            int start=game.at>0?(int)ParisGeo.Local(System.DateTimeOffset.FromUnixTimeSeconds(game.at)).TimeOfDay.TotalMinutes:1245;
            var match=new ParisMobility.Window{row=game,start=start,end=start+(game.until-game.at)/60f};
            var gate=match.Gateway(start);
            var roads=new System.Collections.Generic.List<int>();
            int closest=-1;float near=float.MaxValue;
            for(int t=0;t<tiles.Length;t++){
                if(tiles[t].kind!=Kind.Road)continue;
                float d=(Grid.Pos(t%Grid.N,t/Grid.N)-gate).sqrMagnitude;
                if(d>600*600)continue;
                roads.Add(t);
                if(d<near){near=d;closest=t;}
            }
            Debug.Log($"PSG report · {game.text} · {game.source} · {start} to {match.end} · {roads.Count} roads · tile {closest}");
            int page=System.Array.FindIndex(metro.paris.routes,r=>r.Code=="M9");
            if(closest<0||page<0){Debug.LogError("PSG missing approach or M9");Application.Quit(1);yield break;}
            (int riding,int waiting) Riders(string code){
                int aboard=0,platform=0;
                for(int k=0;k<MetroNetwork.LineCount;k++){
                    var line=passengers.lines[Passengers.M+k];
                    if(line==null||MetroNetwork.Name(k)!=code)continue;
                    for(int j=0;j<line.fleet;j++)aboard+=line.load[j];
                    foreach(int n in line.waiting)platform+=n;
                }
                return (aboard,platform);
            }
            var csv=new System.Text.StringBuilder("match,minute,cells,mean,slow,closest,m9,m10,waiting9,waiting10,allEventRiders\n");
            var audit=new System.Text.StringBuilder("match,minute,route,pattern,aboard,waiting,capacity\n");
            var seats=new System.Collections.Generic.List<int>();
            var tickets=new System.Collections.Generic.List<Ticket>();
            foreach(bool on in new[]{false,true}){
                localTime=18;p.scenarioDay=sim.State.Day;p.scenario=on?match:null;p.dirty=true;
                UpdateParisEvents();
                if(p.dirty||p.date==default){
                    Debug.LogError("PSG service day not ready");Application.Quit(1);yield break;
                }
                Debug.Log($"PSG entry profile · {p.date:yyyy-MM-dd} · category {sim.Region.entries.Category}");
                foreach(var train in sim.Region.trains){
                    int regular=0;
                    foreach(var call in train.calls){
                        regular+=call.board-call.exit;
                        if(regular+call.visitors!=call.load||call.load<0||call.load+call.unavailable>train.Capacity)
                            throw new System.InvalidOperationException("Paris regional passenger balance "+train.line);
                    }
                    if(regular!=0)throw new System.InvalidOperationException("Paris passenger terminal");
                }
                for(int m=1080;m<=1435;m+=5){
                    localTime=m/60f;
                    UpdateParisEvents();passengers.Dispatch(m,FastRouteRevision);
                    int sum=0,slow=0;
                    foreach(int t in roads){int n=sim.Congestion(t,m);sum+=n;if(n>=60)slow++;}
                    var a=Riders("M9");var b=Riders("M10");
                    for(int i=MetroNetwork.Editable;i<MetroNetwork.LineCount;i++){
                        var l=metro.Lines[i];
                        var table=passengers.lines[Passengers.M+i];
                        if(table==null)throw new System.InvalidOperationException("Missing service "+i);
                        foreach(int load in table.load)if(load<0||load>table.seats)throw new System.InvalidOperationException("Train overflow "+i);
                        if(l.Onboard!=ShuttleClock.Sum(table.load)||l.Waiting!=ShuttleClock.Sum(table.waiting))
                            throw new System.InvalidOperationException("Paris display mismatch "+i);
                        audit.AppendLine($"{(on?1:0)},{m},{MetroNetwork.Name(i)},{i},{l.Onboard},{l.Waiting},{table.fleet*table.seats}");
                    }
                    var row=System.FormattableString.Invariant($"{(on?1:0)},{m},{roads.Count},{(float)sum/roads.Count:F3},{slow},{sim.Congestion(closest,m)},{a.riding},{b.riding},{a.waiting},{b.waiting},{passengers.VisitorLoad}");
                    csv.AppendLine(row);
                    if(m!=1080&&m!=start-15&&m!=start+60&&m!=match.end+15&&m!=1435)continue;
                    string tag="psg-"+(on?"match":"normal")+"-"+m;
                    Debug.Log("PSG sample "+row);
                    Open(Panel.None);hideUI=true;layer=Layer.Natural;RefreshMap();
                    LiveLook(gate,205,15,49);
                    yield return LiveShot(tag+"-street");
                    if(on&&m==start-15){
                        hideUI=false;p.open=true;
                        yield return LiveShot(tag+"-game");
                        p.open=false;
                    }
                    ParisGameLayer(Layer.Traffic);hideUI=true;
                    LiveLook(gate,1320,0,77);
                    yield return LiveShot(tag+"-traffic");
                    Open(Panel.Metro);ParisChoose(page);hideUI=true;
                    LiveLook(ParisGeo.World(48.855,2.295),3400,0,77);
                    yield return LiveShot(tag+"-metro");
                    // Pick the nearest scheduled M9 to La Muette by position
                    // alone, so a fuller train cannot bias the comparison.
                    if(m==start-15){
                        hideUI=false;yield return LiveShot(tag+"-line");hideUI=true;
                    }
                    if(!ViewParisCoach(railIndex,ParisGeo.World(48.8581,2.2741))){
                        Debug.LogError("PSG missing train");Application.Quit(1);yield break;
                    }
                    yield return null;
                    if(!cabinActive||!parisCoach.HasValue){
                        Debug.LogError("PSG train camera unavailable");Application.Quit(1);yield break;
                    }
                    var ride=parisCoach.Value;
                    var service=passengers.lines[ride.network];
                    passengers.VisitOnboard(ride.network,ride.vehicle,tickets);
                    passengers.EntrySeats(ride.network,ride.vehicle,tickets,seats);
                    if(seats.Count+tickets.Count!=service.load[ride.vehicle]||
                        new System.Collections.Generic.HashSet<int>(seats).Count!=seats.Count)
                        throw new System.InvalidOperationException("Passenger seat balance");
                    Debug.Log($"PSG coach {tag} M9 train {ride.vehicle} · {service.load[ride.vehicle]}/{service.seats} aboard");
                    cabin.CaptureParisCoach(System.IO.Path.Combine(folder,"live-"+tag+"-cabin.png"));
                    parisCoach=null;
                    yield return null;
                    Open(Panel.None);hideUI=true;layer=Layer.Natural;RefreshMap();
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"match.csv"),csv.ToString());
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"lines.csv"),audit.ToString());
            Debug.Log("PSG report finished");
            Application.Quit();
        }

        IEnumerator ParisEventFlight(){
            var p=sim.mobility;
            SetSpeed(0);
            bool failed=false;
            void Check(bool ok,string label){
                if(!ok){Debug.LogError("Paris event failure · "+label);failed=true;}
            }
            // Exercise an automatic dated entry separately from manual overrides.
            var schedule=new ParisAgenda();
            var dated=ParisMobility.Sample("strike");
            dated.line="M9";
            var noon=System.DateTimeOffset.UtcNow;
            noon=new System.DateTimeOffset(ParisGeo.Local(noon).Date,System.TimeSpan.Zero).AddHours(12);
            dated.at=noon.ToUnixTimeSeconds();dated.until=dated.at+3600;
            schedule.rows.Add(dated);
            var past=ParisMobility.Sample("riot");
            past.at=dated.at;past.until=dated.until;past.historical=true;
            schedule.rows.Add(past);
            var automatic=new ParisMobility(sim);
            automatic.Read(schedule);automatic.Prepare(sim.State.Day);
            Check(automatic.today.Count==1,"dated calendar excludes history");
            if(automatic.today.Count==1){
                var window=automatic.today[0];
                Check(ParisEventSeats.Seats(window,"M9",dated.point,window.start,2,50)==-50
                    &&ParisEventSeats.Seats(window,"M10",dated.point,window.start,2,50)==0
                    &&ParisEventSeats.Seats(window,"M9",dated.point,window.end+60,2,50)==0,"line and time scope");
            }
            automatic.Prepare(sim.State.Day+1);
            Check(automatic.today.Count==0,"no daily recurrence");
            localTime=8.17f;
            LiveLook(ParisMobility.Sample("march").point,245,15,55);
            yield return null;
            float top=(CityBarVisible?16:88)+(ParisPlaying?50:0);
            yield return Press(W-97,top+16);
            Check(p.open,"open Events");
            float left=W-364,body=top+37;
            yield return Press(left+272,body+19);
            Check(p.off,"disable calendar");
            UpdateParisEvents();
            int initial=passengers.Unassigned;
            int baseRiders=sim.Stats.MetroRiders;
            Debug.Log($"Paris event baseline · {initial} unassigned · {baseRiders} metro · {passengers.Count} legs · {p.Calendar.Count} listings");
            for(int i=0;i<scenarios.Length;i++){
                string kind=scenarios[i];
                yield return Press(left+i%4*83+39,body+245+i/4*33);
                Check(p.scenario?.row.kind==kind,"select "+kind);
                if(p.scenario==null)break;
                UpdateParisEvents();
                var w=p.scenario;
                LiveLook(w.Gateway(localTime*60),245,15,55);
                yield return null;
                int best=0,tile=-1;
                foreach(var pair in p.pressure)if(pair.Value>best){tile=pair.Key;best=pair.Value;}
                if(tile<0)for(int t=0;t<tiles.Length;t++)if(tiles[t].kind==Kind.Road){tile=t;break;}
                int pressure=sim.Congestion(tile,localTime*60);
                float seconds=sim.QueueSeconds(tile,localTime*60);
                Debug.Log($"Paris event {kind} · {p.active} active · {p.pressure.Count} roads · {p.closed.Count} blocked · pressure {pressure} · {seconds:F2}s · {passengers.EventLines} lines · {p.blocked} lost · {p.visitors} reserved · {p.regional} regional seat-segments · {passengers.VisitorLoad} aboard · {passengers.Unassigned} unassigned · {sim.Stats.MetroRiders} metro");
                Check(p.active==1&&p.Road(tile)>0,kind+" pressure");
                Check(passengers.EventLines>0&&(p.blocked>0||p.visitors>0),kind+" seats");
                if(kind=="strike")Check(passengers.Unassigned!=initial||sim.Stats.MetroRiders!=baseRiders,"strike passenger response");
                if(w.Stadium)Check(p.regional>0&&passengers.VisitorLoad>0,kind+" stadium crowd");
                if(kind=="football"){
                    int parcel=MappedStreets.TileAt(w.Gateway(localTime*60));
                    var lot=new ParkingLot(parcel,new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2},parcel-Grid.N,0,true);
                    lot.ReserveEvents(p);
                    int occupied=lot.Taken(localTime*60);
                    Debug.Log($"Paris event garage · {occupied} of {lot.usable} test bays occupied");
                    Check(occupied>0&&occupied<=lot.usable&&!ParkingBook.Available(lot.bays[0],w.start,w.end)
                        &&ParkingBook.Available(lot.bays[0],w.end+90,w.end+100),"visitor bay conflict and release");
                }
                if(kind=="march"||kind=="riot"){
                    Check(p.closed.Count>0&&traffic.Conditions.Avoid(MappedStreets.TileAt(w.Point(localTime*60))),kind+" detour");
                    if(kind=="march"){
                        int first=MappedStreets.TileAt(w.Point(localTime*60));
                        p.Update(w.end-4,traffic.Conditions,null);
                        Check(!p.closed.Contains(first)&&p.closed.Contains(MappedStreets.TileAt(w.Point(w.end-4))),"moving closure");
                        p.Update(localTime*60,traffic.Conditions,null);
                    }
                }
                if(kind=="march"||kind=="football"){
                    yield return LiveShot("events-"+kind);
                    Debug.Log($"Paris event {kind} · {p.walks?.visible} visible foot travellers");
                    Check(p.walks?.visible>0,kind+" sidewalks");
                }
                yield return Press(left+288,body+278);
                Check(p.scenario==null,"clear control "+kind);
                UpdateParisEvents();
                Check(p.closed.Count==0&&p.Road(tile)==0&&sim.Congestion(tile,localTime*60)<pressure&&sim.QueueSeconds(tile,localTime*60)<seconds&&passengers.EventLines==0,"clear "+kind);
                Debug.Log($"Paris event clear {kind} · pressure {sim.Congestion(tile,localTime*60)} · {sim.QueueSeconds(tile,localTime*60):F2}s · {passengers.Unassigned} unassigned");
                yield return null;
            }
            Debug.Log("Paris events QA "+(failed?"failed":"passed"));
            Application.Quit(failed?1:0);
        }
    }
}
