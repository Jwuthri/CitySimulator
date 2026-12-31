using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        internal BusLine.CoachPose ProbeDeck(BusLine line,float minute)=>PoseAt(line,line.pattern,0,minute);
    }
    public sealed partial class Mayor
    {
        static void MarketChecks(Action<bool,string> check){
            using var loads=new NativeList<Delivery>(8,Allocator.Temp);
            var shop=new Operations{Kind=Kind.Shops,Lot=90,Demand=100,firstShift=32,lastShift=80,LocalCases=20};
            shop.Crew.Output=1000;
            loads.Add(new Delivery{Cases=4,Arrival=400});
            loads.Add(new Delivery{Cases=6,Arrival=720,NextShop=1});
            loads.Add(new Delivery{Cases=10,Arrival=1230,NextShop=2});
            shop.FreightHead=3;
            int closing=FreightLedger.Stock(shop,loads,1440,out var sold);
            check(sold==50&&sold+closing==100&&FreightLedger.Stock(shop,loads,400,out _)==20&&
                 FreightLedger.Stock(shop,loads,1440,out _)==closing,"stock before, during and after trade. Sold "+sold);
            loads.Clear();shop.FreightHead=0;
            var plant=new DailyStaff();
            FreightLedger.Send(ref shop,ref plant,30,161,loads,1,30,2,70,800,816,800);
            var other=new Operations{Lot=89};
            FreightLedger.Send(ref other,ref plant,29,100,loads,1,30,2,70,800,816,loads[2].Arrival);
            check(loads.Length==5&&loads[0].Unload==800&&loads[1].Unload>=loads[0].Arrival&&
                loads[2].Unload>=loads[1].Arrival&&loads[3].Unload>=loads[2].Arrival&&loads[3].Wait>0&&
                loads[4].Bay==0&&loads[4].Arrival>=816,"competing loads and overflow");
        }
        IEnumerator WorksDeskFlight(Func<string,IEnumerator> photo){
            int failures=0;
            void Check(bool ok,string name){
                if(!ok){failures++;Debug.LogError("Works FAIL "+name);}else Debug.Log("Works passed "+name);
            }
            Snapshot SavePoint(){
                var path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                try{WriteSave(path,SnapshotNow());return ReadSave(path);}finally{File.Delete(path);}
            }
            void Aim(int at,float range=90,float pitch=42,float yaw=-22){
                focus=goal=Pos(at%N,at/N)+Vector3.up*3;tilt=goalTilt=pitch;angle=goalAngle=yaw;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            MarketChecks(Check);
            largerText=Screen.width<=1280;motion=Screen.width<1600;
            Debug.Log("Works display "+Screen.width+" large "+largerText+" motion "+motion);
            Begin(true);SetSpeed(0);Close();clock=12;localTime=10;cycle=hideUI=false;compactHud=true;wallet.Money+=100000;
            Check(sim.DeliveryCount>0,"working factory");
            if(sim.DeliveryCount>0){
                var delivery=sim.DeliveryAt(0);int shop=delivery.Shop;
                localTime=delivery.Arrival/60f;
                InspectLot(shop);serviceTab=5;Aim(shop,75);
                yield return photo("Deliveries");
                int amount=sim.ShopStock(shop,delivery.Arrival);
                var cash=wallet.Money;
                Close();hideUI=true;
                int bayShop=-1,atBay=-1;
                for(int i=0;i<sim.DeliveryCount;i++){
                    var leg=sim.DeliveryAt(i);
                    int source=sim.Frontage(leg.Shop);
                    if(source<0||leg.Arrival>=1196||leg.Arrival<480)continue;
                    otherCurb=false;
                    if(CurbQuote(source,out _,out int side)!=null)continue;
                    bool flip=!CurbWindow.Serves(source,side,leg.Shop,N);
                    otherCurb=flip;
                    if(CurbQuote(source,out _,out side)!=null||!CurbWindow.Serves(source,side,leg.Shop,N))continue;
                    bayShop=leg.Shop;atBay=source;OpenStreetTask(source,0);otherCurb=flip;curbEnd=20;ApplyCurb(false);Close();
                    break;
                }
                int best=-1,busy=-1;
                var wave=new int[1440];
                for(int i=0;i<sim.DeliveryCount;i++)wave[sim.DeliveryAt(i).Unload]++;
                for(int i=0;i<sim.DeliveryCount;i++){
                    var load=sim.DeliveryAt(i);
                    int score=wave[load.Unload]+(load.Bay>0?1000:0);
                    if(score<=busy||sim.Frontage(load.Shop)<0)continue;
                    best=i;busy=score;
                }
                if(best>=0){
                    var load=sim.DeliveryAt(best);
                    int at=sim.Frontage(load.Shop);
                    localTime=(load.Unload+.11f)/60;
                    Debug.Log("Works busy minute "+load.Unload+" simultaneous "+wave[load.Unload]+" bay "+load.Bay+" requested "+bayShop);
                    if(load.Bay>0){
                        int prior=sim.ShopStock(load.Shop,load.Unload);
                        var charge=wallet.Money;
                        Begin(false,SavePoint());SetSpeed(0);Close();hideUI=true;
                        var loaded=sim.DeliveryAt(best);
                        Check(loaded.Bay==load.Bay&&loaded.TruckId==load.TruckId&&loaded.Arrival==load.Arrival&&
                            sim.ShopStock(loaded.Shop,loaded.Unload)==prior&&wallet.Money==charge,"saved during unloading");
                    }
                    Aim(at,25,11,14);yield return photo("MarketFront");
                    Aim(at,29,18,92);yield return photo("MarketSide");
                    Aim(at,69,75);yield return photo("MarketAbove");
                    bool visible=false;
                    for(int k=0;k<traffic.Street.Count;k++)visible|=traffic.Street.Items[k].Id==load.TruckId;
                    Debug.Log("Works handoff visible "+visible);
                    if(load.Bay>0)Check(visible,"same truck at reserved curb");
                }
                if(atBay>=0){
                    OpenStreetTask(atBay,0);ApplyCurb(true);Close();
                    Check(wallet.Money==cash-CurbWindow.Price,"single recurring charge");
                    cash=wallet.Money;
                }
                bool oldQuick=quick;
                for(int level=0;level<2;level++){
                    quick=level==0;view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;
                    for(int wet=0;wet<2;wet++){
                        skyMode=wet==0?1:3;
                        for(int frame=0;frame<10;frame++){
                            clock=18+frame*.46f;
                            Aim(shop,330-29*frame,34);
                            if(frame==0||frame==9)yield return photo((quick?"Fast":"High")+(wet==0?"Dry":"Rain")+(frame==0?"Dusk":"Night"));
                            else yield return null;
                        }
                    }
                }
                quick=oldQuick;view.quality=!quick;skyMode=1;clock=12;hideUI=false;
                localTime=delivery.Arrival/60f;
                Begin(false,SavePoint());SetSpeed(0);Close();
                Check(amount==sim.ShopStock(shop,delivery.Arrival)&&cash==wallet.Money,"stock and receipts on reload");
            }
            int line=Array.FindIndex(buses.Lines,l=>l.Active&&l.stops.Length>=3&&!l.surveyed);
            Check(line>=0,"active coach service");
            if(line>=0){
                int start=sim.State.Day,version=buses.Lines[line].signature;
                for(int i=0;i<7;i++){
                    if(i==3){
                        var stops=buses.Lines[line].stops;
                        int first=stops[0];Array.Copy(stops,1,stops,0,stops.Length-1);stops[^1]=first;
                        buses.Refresh();sim.Refresh();traffic.Refresh();InvalidateDailyRoutes();
                    }
                    if(i!=1){
                        passengers.NoteCall(line,0,0,490,3,4,2,default,1);
                        passengers.NoteCall(line,0,0,490,3,4,2,default,1);
                        passengers.NoteCall(line,0,0,505,0,1,0,default);
                    }
                    if(i==5){Begin(false,SavePoint());SetSpeed(0);Close();}
                    AdvanceCityDay();SetSpeed(0);
                }
                var old=passengers.Past(start,line,version,0,8);var l=buses.Lines[line];
                int fare=l.ticket,pax=l.Riders,cost=l.Cost;
                Check(old.calls==2&&old.left==2&&old.transfers==1&&old.longest==900&&
                    passengers.Past(start+1,line,version,0,8).calls==0,"old version, gap and skipped hour");
                Check(l.signature!=version&&passengers.Past(start+3,line,l.signature,0,8).calls==2&&
                    passengers.Past(start+3,line,version,0,8).calls==0&&l.Cost==l.Fleet*32+l.stops.Length*3,"route change and reload");
                Aim(l.stops[0]);Open(Panel.Buses);timetableLine=busIndex=line;timetableStop=0;stopReport=true;pickedHour=8;
                yield return photo("SevenDays");
                Check(fare==l.ticket&&pax==l.Riders&&cost==l.Cost,"history is read only");
            }
            Begin(true);SetSpeed(0);Close();clock=12;localTime=10;cycle=hideUI=false;compactHud=true;wallet.Money+=100000;
            bool Space(int at){
                for(int z=-12;z<=12;z++)for(int x=-11;x<=14;x++){
                    int id=at+x+z*N;
                    if(tiles[id].kind!=Kind.Empty||tiles[id].land!=Land.Plain||tiles[id].mapped||Bay.Protected(id)||
                        Abs(earth.Original(id))>.001f||!earth.Open(id))return false;
                }
                return true;
            }
            int root=-1;
            for(int z=16;z<N-16&&root<0;z+=3)for(int x=16;x<N-16;x+=3)if(Space(x+z*N)){root=x+z*N;break;}
            Check(root>=0,"available terrain "+root);
            if(root<0){Debug.LogError("Works finished failures="+failures);yield break;}
            void Road(int x,int z)=>tiles[root+x+z*N]=new Tile{kind=Kind.Road,level=1};
            for(int x=-9;x<=9;x++)Road(x,0);
            foreach(int s in new[]{-1,1}){
                Road(9*s,1);Road(7*s,1);
                for(int x=7;x<=9;x++)Road(s*x,2);
                for(int z=6;z<=10;z++)Road(0,s*z);
                for(int x=1;x<=12;x++)Road(x,s*10);
            }
            for(int z=-9;z<=9;z++)Road(12,z);
            tiles[root+13+6*N]=new Tile{kind=Kind.Power,design=2,level=1};
            tiles[root+13+7*N]=new Tile{kind=Kind.Water,design=2,level=1};
            int lower=Array.FindLastIndex(buses.Lines,v=>!v.Active&&v.stops.Length==0);
            if(lower>=0)buses.Lines[lower].stops=new[]{root-5,root+5};
            ApplyEdit(new Edit{street=true});
            OpenStreetTask(root,1);Aim(root,225);
            var p=spanDraft;int a=root-6*N,b=root+6*N;
            var issue=SpanIssue(root,p,out _);
            Check(issue==null,"perpendicular streets "+issue);
            var bad=p;bad.height=18;bad.radius=5;
            Check(SpanIssue(root,bad,out _)!=null,"grade");
            tiles[root+N].publicPath=true;Check(SpanIssue(root,p,out _)!=null,"footpath");tiles[root+N].publicPath=false;
            tiles[root+N].metroStop=true;Check(SpanIssue(root,p,out _)!=null,"rail");tiles[root+N].metroStop=false;
            tiles[root+N].busMask=1;Check(SpanIssue(root,p,out _)!=null,"stop");tiles[root+N].busMask=0;
            yield return photo("Section");
            if(issue==null){
                var before=wallet.Money;
                var tunnel=p;tunnel.tunnel=true;
                Check(SpanIssue(root,tunnel,out _)==null&&tunnel.Cost>p.Cost,"tunnel feasibility");
                CommitSpan(root,tunnel,false);
                var bore=new List<Vector3>();
                Check(tiles[root].raised.tunnel&&before-wallet.Money==tunnel.Cost&&
                    RoadLeg(bore,a,b,true)&&bore.Exists(v=>v.y< -5),"vehicle uses road tunnel");
                Check(tiles[root].kind==Kind.Road&&sim.StreetGrid(a)!=sim.StreetGrid(root),"tunnel crossing isolation");
                UndoEdit();Check(tiles[root+N].spanRoot==0&&before==wallet.Money,"undo tunnel");
                CommitSpan(root,p,false);Check(tiles[root].raised.Active&&before-wallet.Money==p.Cost,"purchase");
                UndoEdit();Check(tiles[root+N].spanRoot==0&&before==wallet.Money,"undo");
                CommitSpan(root,p,false);
                var path=new List<Vector3>();
                Check(RoadLeg(path,a,b,true)&&path.Exists(v=>v.y>6),"vehicle climbs deck");
                Check(sim.StreetGrid(a)!=sim.StreetGrid(root)&&sim.VehicleGroup(a)!=sim.VehicleGroup(root),"isolated utilities and traffic");
                rampSpacing=3;rampSide=0;
                int cash=wallet.Money;
                var conflict=root+3+N;
                tiles[conflict].publicPath=true;
                Check(RampPlan(root,p,rampLots)!=null&&wallet.Money==cash,"ramp path protected");
                tiles[conflict].publicPath=false;
                string rampProblem=RampPlan(root,p,rampLots);
                Check(rampProblem==null&&rampLots.Count==36,"interchange plan "+rampProblem);
                if(rampProblem==null&&BuildRamps(root,p)){
                    Check(sim.VehicleGroup(a)==sim.VehicleGroup(root)&&wallet.Money==cash-36*CitySim.Price(Kind.Road),"interchange routes");
                    UndoEdit();
                    Check(tiles[conflict].kind==Kind.Empty&&tiles[root].raised.Active&&wallet.Money==cash,"interchange undo");
                }
                StreetActor actor=default;
                Check(view.PickSurface(new Ray(Pos(root%N,root/N+1)+Vector3.up*50,Vector3.down),root+N,ref actor,float.PositiveInfinity)==root,"deck pick");
                Close();Aim(root,77,13,36);hideUI=true;
                // Controlled alignment. Send the first shipment through the new
                // portals and sample a scheduled coach at the street underneath.
                if(sim.DeliveryCount>0&&lower>=0&&buses.Lines[lower].Active){
                    var load=sim.DeliveryAt(0);
                    var oldRoute=traffic.FreightRoute;
                    traffic.FreightRoute=(src,dst,points)=>RoadLeg(points,a,b,true);
                    float middle=(load.Departure+load.Unload)*.5f;
                    bool ready=traffic.PreviewFreight(0,middle,FastRouteRevision,out var truck);
                    traffic.FreightRoute=oldRoute;
                    localTime=middle/60;
                    passengers.Dispatch(localTime*60,FastRouteRevision);
                    var service=buses.Lines[lower];
                    float closest=999;
                    if(service.pattern!=null)for(int i=0;i<1800&&closest>1;i++){
                        var bus=buses.ProbeDeck(service,middle+i/60f);
                        float error=Abs(bus.position.x-truck.Position.x);
                        if(error<closest&&Abs(bus.position.z-truck.Position.z)<6){
                            closest=error;
                            // Hold the sampled coach pose for the clearance capture.
                            service.poses[0]=bus;
                        }
                    }
                    Debug.Log("Works alignment "+truck.Position+" coach offset "+closest);
                    Check(ready&&truck.Position.y>6&&closest<3&&service.poses[0].position.y<.5f,"scheduled coach path under truck");
                }else Check(false,"lower bus loop");
                yield return photo("Crossing");hideUI=false;
                tiles[root].submergedRoad=true;sim.Refresh();path.Clear();
                Check(RoadLeg(path,a,b,true)&&path.Exists(v=>v.y>6),"surface flood");
                tiles[root].submergedRoad=false;sim.Refresh();
            }
            int curb=root+12;
            OpenStreetTask(curb,0);Aim(curb);
            string why=CurbQuote(curb,out int mate,out _);
            Check(why==null,"curb preview "+why);yield return photo("LoadingHours");
            if(why==null){
                ApplyCurb(false);
                Check(CurbWindow.Blocks(tiles,mate,420,450)&&CurbWindow.Blocks(tiles,curb,1330,430)&&
                    !CurbWindow.Blocks(tiles,curb,780,840),"morning and overnight parking");
                UndoEdit();Check(tiles[curb].loadingMate==0,"undo pair");
                OpenStreetTask(curb,0);curbEnd=14;ApplyCurb(false);
                tiles[mate].submergedRoad=true;Check(!CurbWindow.Blocks(tiles,curb,420,450),"closed approach");tiles[mate].submergedRoad=false;
            }
            var grades=new List<int>();
            for(int x=3;x<=10;x++){
                int id=root+x+11*N;var grade=earth.GradeAt(id);grade.shift=x%2+1;earth.Set(grade);grades.Add(id);
            }
            view.Regrade(grades);sim.Refresh();
            int row=root+6+10*N;
            OpenStreetTask(row,2);padSide=-1;padLimit=4;padGap=-1;SurveyPads();Aim(row,170,41,170);
            Check(padCount==4,"first four pads "+string.Join("/",pads.ConvertAll(v=>v.reason)));
            yield return photo("Terraces");
            padGap=1;SurveyPads();
            Check(pads.Count==8&&pads[1].reason=="Gap"&&padCount==4,"skip a passage");
            padGap=-1;SurveyPads();
            var water=earth.volume;
            if(padCount>0)PurchasePads(padCost);
            Begin(false,SavePoint());SetSpeed(0);Close();
            Check(tiles[root+N].spanRoot==root+1&&tiles[root].raised.Active&&tiles[curb].loadingEnd==14,"saved deck and loading hours");
            OpenStreetTask(row,2);padSide=-1;padLimit=8;SurveyPads();
            var quote=padCost;var budget=wallet.Money;
            Check(padCount==4,"remaining pads "+padCount);
            if(quote>0)PurchasePads(quote);
            Check(grades.TrueForAll(id=>tiles[id].kind==Kind.Homes)&&earth.volume==water&&budget-wallet.Money==quote,"completed row and water balance");
            int bank=grades[2]+N;
            earth.pools[bank]=new Pool{id=bank,flow=1,remaining=7};
            for(int i=0;i<14;i++)earth.Step();
            earth.Measure();SyncFlood();view.DrawRunoff();
            Check(earth.volume>0&&grades.TrueForAll(id=>earth.Water(id)==0)&&
                Abs((float)(earth.added-earth.released)*256-earth.volume)<.1f,"storm storage and dry doors");
            if(tiles[root].raised.Active)CommitSpan(root,p,true);
            Check(tiles[root].kind==Kind.Road&&tiles[root+N].spanRoot==0&&!tiles[root].raised.Active,"remove and retain lower street");
            Debug.Log("Works finished failures="+failures);
        }
    }
}
