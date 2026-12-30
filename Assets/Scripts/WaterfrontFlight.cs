using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator WaterfrontFlight(Func<string,IEnumerator> shot){
            int errors=0;
            void Check(bool ok,string name){
                if(!ok){Debug.LogError("Waterfront failed "+name);errors++;}
                else Debug.Log("Waterfront passed "+name);
            }
            void Look(int id,float zoom=89,float pitch=48,float yaw=15){
                focus=goal=Pos(id%N,id/N);tilt=goalTilt=pitch;angle=goalAngle=yaw;
                distance=goalDistance=zoom;PlaceCamera();noticeEnd=0;view.Rebuild(true);
            }
            Snapshot SavePoint(){
                var path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                try{WriteSave(path,SnapshotNow());return ReadSave(path);}finally{File.Delete(path);}
            }
            SetSpeed(0);cycle=hideUI=false;compactHud=true;clock=12;wallet.Money+=60000;
            int home=-1,next=-1;
            var plan=new Tile{kind=Kind.Homes,level=1};
            for(int z=26;z<106&&home<0;z++)for(int x=26;x<106;x++){
                int id=Index(x,z);
                if(!earth.Open(id)||tiles[id].land!=Land.Plain||sim.Frontage(id)<0)continue;
                int side=Abs(sim.Frontage(id)-id)==1?N:1;
                if(!earth.Open(id+side)||tiles[id+side].land!=Land.Plain)continue;
                var g=earth.GradeAt(id);g.shift=-1;earth.Set(g);
                var b=new Footprint(x,z,1,1);
                if(Terrace(b,plan,out _)==null){home=id;next=id+side;break;}
                g.shift=0;earth.Set(g);
            }
            Check(home>=0,"serviced terrace pair");if(home<0)yield break;
            var bank=earth.GradeAt(next);bank.shift=-1;earth.Set(bank);
            view.Regrade(new[]{home,next});sim.Refresh();view.Changed();
            var box=new Footprint(home%N,home/N,1,1);
            PickTool((int)Kind.Homes);paintLots=rowLots=followRoad=brushNext=false;
            hover=home;anchor=-1;Look(home,98);Preview();
            string status=Terrace(box,Choice(),out var pad);int cash=wallet.Money,total=price;
            Check(problem==null&&status==null&&previewLot.Area==1&&pad.cost>0&&price==Catalog.Price(Choice())+pad.cost,
                "single pad quote "+problem+" "+status);
            yield return shot("WaterfrontPad");
            PickTool(0);
            Check(wallet.Money==cash&&earth.Bed(home)==-1,"cancel retains grade and money");
            var grade=earth.GradeAt(home);grade.shift=-4;earth.Set(grade);
            Check(Terrace(box,plan,out _)!=null,"unsafe cut blocked");
            grade.shift=-1;earth.Set(grade);
            earth.pools[home]=new Pool{id=home,depth=.01f};
            Check(Terrace(box,plan,out _)!=null,"submerged pad blocked");
            earth.pools.Remove(home);
            void PlaceHome(){
                PickTool((int)Kind.Homes);hover=home;anchor=-1;Preview();Commit();PickTool(0);
            }
            PlaceHome();
            Check(tiles[home].kind==Kind.Homes&&earth.Bed(home)==0&&earth.Bed(next)==-1&&wallet.Money==cash-total,"level once, keep bank and charge once");
            UndoEdit();
            Check(earth.Bed(home)==-1&&wallet.Money==cash&&earth.volume==0&&tiles[home].kind==Kind.Empty,"undo restores grade and balance");
            PlaceHome();
            earth.pools[next]=new Pool{id=next,flow=1,remaining=7};
            for(int i=0;i<14;i++)earth.Step();
            earth.Measure();SyncFlood();view.DrawRunoff();
            Check(earth.volume>0&&earth.Water(home)==0&&Abs((float)(earth.added-earth.released)*256-earth.volume)<.1f,"storm storage and foundation");
            var saved=SavePoint();var water=EarthField.For(saved.tiles);
            Check(saved.tiles[home].kind==Kind.Homes&&water.Bed(next)==-1&&Abs(earth.volume-water.volume)<.05f&&saved.state.Money==wallet.Money,"save storm and slab");
            float high=earth.volume;
            earth.pools[next]=new Pool{id=next,depth=earth.Water(next),flow=-1};
            for(int k=0;k<50;k++)earth.Step();
            SyncFlood();view.DrawRunoff();
            Check(earth.volume<high&&earth.Water(home)==0,"drain adjacent plot");
            int front=sim.Frontage(home);
            Check(front>=0&&WalkLanding(Pos(front%N,front/N),out _,out _),"walk by drained doorstep");

            // Isolated two-way rectangle with a straight one-way branch and
            // a continuous cycle detour around both restricted turns.
            int node=-1;
            for(int z=18;z<170&&node<0;z++)for(int x=17;x<170;x++){
                int mid=Index(x,z);bool clear=true;
                for(int j=-1;j<=5&&clear;j++)for(int i=-5;i<=5;i++){
                    int id=mid+i+j*N;
                    if(!earth.Open(id)||tiles[id].land!=Land.Plain){clear=false;break;}
                }
                if(clear){node=mid;break;}
            }
            Check(node>0,"junction fixture");if(node<0)yield break;
            for(int i=-4;i<=4;i++)for(int j=0;j<=4;j++){
                if(j>0&&j<4&&i!=0&&Abs(i)!=4)continue;
                bool arm=i==0&&j>0&&j<4;
                tiles[node+i+j*N]=new Tile{kind=Kind.Road,design=arm?Catalog.OneWay:0,turns=(byte)(arm?10:0)};
            }
            int top=node+4*N;
            buses.Refresh();sim.Refresh();traffic.Refresh();view.Changed();
            InspectLot(node);Look(node,66,62,14);previewSlip=node;
            Check(SlipQuote(node,out var merge)==null&&merge.slip==1,"inbound quote");
            yield return shot("WaterfrontMerge");
            int before=wallet.Money;ApplySlip();
            Check(tiles[node].slip==1&&Junction.Rule(tiles[node].junction,0)==RoadSign.Yield&&wallet.Money==before-SlipRoad.Cost,"paid yield on merge");
            Check(TurnRules.Allowed(tiles[node],2,3)&&!TurnRules.Allowed(tiles[node],2,1)&&TurnRules.Allowed(tiles[node],1,1),"legal turn and through lane");
            var road=new List<int>();
            Check(TurnRules.Detour(tiles,node+N,node-2,road)&&road.Contains(node),"car and freight near-side merge");
            Check(TurnRules.Detour(tiles,node+N,node+2,road)&&road.Count>4,"missed turn uses legal detour");
            road.Clear();
            Check(rail.RoadPath(node-2,node+2,road,true)&&!road.Contains(node),"bikes avoid merge");
            Check(!sim.Geometry.Dry(Pos(node%N,node/N)),"no pedestrian crossing on nose");
            var a=tiles[node+N];tiles[node+N].land=Land.Sea;
            Check(SlipRoad.Shape(tiles,node)==0,"bridge cannot become a slip junction");
            tiles[node+N]=a;
            InspectLot(top);Look(top,60,64,170);ApplySlip();
            Check(tiles[top].slip==7&&TurnRules.Allowed(tiles[top],1,2)&&!TurnRules.Allowed(tiles[top],3,2),"right-hand exit");
            yield return shot("WaterfrontExit");
            UndoEdit();Check(tiles[top].slip==0,"restore junction on undo");
            InspectLot(top);ApplySlip();
            int bus=Array.FindIndex(buses.Lines,l=>l.stops.Length==0);
            Check(bus>=0,"test line available");if(bus<0)yield break;
            var route=buses.Lines[bus];
            route.stops=new[]{top-2,node+2*N,node-2};
            buses.Refresh();sim.Refresh();traffic.Refresh();InvalidateDailyRoutes();
            Check(route.Active&&Array.Exists(route.route,l=>l.tile==node)&&Array.Exists(route.route,l=>l.tile==top),"coach follows both slip turns");
            Check(buses.Check(bus,node)!=null,"no stop on taper");
            saved=SavePoint();
            Check(saved.tiles[node].slip==1&&saved.tiles[top].slip==7,"save both turn restrictions");
            Begin(false,saved);SetSpeed(0);Close();Look(node,90);
            Check(tiles[node].slip==1&&buses.Lines[bus].Active,"rebuild the junction graph on reload");
            int line=Array.FindIndex(buses.Lines,l=>l.Active&&l.stops.Length>=3&&!l.surveyed);
            Check(line>=0,"active timetable");if(line<0)yield break;
            float minute=localTime*60;
            passengers.Dispatch(minute,FastRouteRevision);
            for(int i=1;i<=160;i++)passengers.Dispatch(minute+i*.125f,FastRouteRevision);
            localTime=(minute+20)/60;
            var observed=passengers.SaveHours();
            Check(observed.Length>0&&Array.Exists(observed,h=>h.gaps>0&&h.Seen>0),"coach calls and gaps recorded");
            var best=default(StopHour);
            foreach(var h in observed)if(h.line==line&&(h.left>best.left||h.left==best.left&&h.calls>best.calls))best=h;
            int hour=best.hour;
            var l0=buses.Lines[line];
            Check(best.calls>0&&best.Seen<=l0.Fleet&&passengers.Hour(line,best.stop,(hour+12)%24).calls==0,"unknown hours stay blank");
            passengers.Dispatch(localTime*60,FastRouteRevision);
            Check(passengers.Hour(line,best.stop,hour).calls==best.calls,"pause does not duplicate calls");
            Check(buses.AvailableCoaches(line)>=l0.Fleet,"available includes assigned coaches");
            saved=SavePoint();Check(Array.Exists(saved.stopHours,h=>h.calls==best.calls&&h.line==line&&h.hour==hour),"hourly strip saved");
            Look(l0.stops[best.stop],62,67,0);Open(Panel.Buses);
            timetableLine=busIndex=line;timetableStop=best.stop;pickedHour=hour;stopReport=true;
            yield return shot("WaterfrontPeak");
            if(best.left>0){
                Check(best.person>0&&sim.TryResident(best.home,best.member,out var rider)&&rider.Id==best.person,"sampled queue resolves to same rider");
            }
            int rides=passengers.Count,money=wallet.Money,stops=l0.stops.Length;
            DraftRoute();draftStops.RemoveAt(stops-1);PriceRoute();
            Check(l0.stops.Length==stops&&money==wallet.Money&&rides==passengers.Count,"short-turn preview leaves bookings and fares alone");
            Close();PickTool(0);Look(Index(53,54),125,42,40);
            SetSpeed(2);int prior=rate;var eye=cam.transform.position;double at=cityHours;
            StartWalk();Check(onFoot&&Pace==0,"paused walk by default");
            if(onFoot){
                SetSound(false);motion=false;walkLive=true;yield return shot("WaterfrontWalk");
                Check(onFoot&&Pace==1&&cityHours>at&&quiet&&!motion&&rides==passengers.Count,"live walk without synthetic bookings");
                var safe=foot;
                int id=MappedStreets.TileAt(foot);
                int test=node+3;
                foot=Pos(test%N,test/N)+Vector3.forward*5.2f;
                safeCount=1;safeWalk[0]=safe;
                earth.pools[test]=new Pool{id=test,depth=.6f};CheckPavement();
                Check(onFoot&&MappedStreets.TileAt(foot)==id,"return to prior pavement after flood");
                safeCount=0;earth.pools[id]=new Pool{id=id,depth=.8f};CheckPavement();
                Check(!onFoot&&rate==prior&&(cam.transform.position-eye).sqrMagnitude<.001f,"no safe return restores map and speed");
                earth.pools.Remove(test);earth.pools.Remove(id);motion=true;
            }
            SetSpeed(0);StartWalk();walkLive=true;EndWalk();
            Check(Pace==0&&rate==0,"exit restores paused map");
            Debug.Log("Waterfront finished "+errors+" errors");
        }
    }
}
