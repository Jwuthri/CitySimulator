using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void RenewalTestCrash(int at,int start){
            var site=sites[at];site.Queues.CrashStart=(ushort)start;sites[at]=site;
        }
    }
    public sealed partial class Mayor
    {
        IEnumerator RenewalFlight(Func<string,IEnumerator> shot){
            int errors=0;
            void Check(bool ok,string title){
                if(!ok){Debug.LogError("Renewal failed "+title);errors++;}
                else Debug.Log("Renewal passed "+title);
            }
            void Aim(int at,float range=93){
                focus=goal=Footprint.At(at,tiles[at]).Center+Vector3.up*5;
                tilt=goalTilt=range<70?20:37;angle=goalAngle=view.LotFacing(at,tiles[at])-22;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            int FindSite(Kind kind,bool spare=false){
                int first=-1;
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);var t=tiles[id];
                    if(t.kind!=kind||!CardLot(id)||t.build>0||!t.connected||!t.power||!t.water||sim.Frontage(id)<0)continue;
                    if(spare&&(t.people<=0||Catalog.Capacity(t)-t.people<2||Viability.Protected(t)))continue;
                    if(first==-1)first=id;
                    if(spare?t.parcel.Active&&t.level>=2:sim.Report(id).Crew.Hired>0)return id;
                }
                return first;
            }
            SetSpeed(0);cycle=hideUI=false;compactHud=true;clock=12;localTime=14;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cityRollout")>=0){
                IEnumerator City(string name){
                    SetSpeed(0);Close();
                    int first=-1,protectedCount=0;
                    for(int j=0;j<sim.BuildingCount;j++){
                        int id=sim.BuildingId(j);var t=tiles[id];
                        if(first<0&&CardLot(id))first=id;
                        if(t.mapped||Architecture.RegionalHome(t,Bay.World)){
                            protectedCount++;
                            if(Lot.AzureHome(t)||LocalStyle.Eligible(t)){Check(false,name+" protected shell "+id);break;}
                        }
                    }
                    Check(!string.IsNullOrEmpty(wallet.ReviewOrigin)&&view.localStyle==null&&
                        catalog.Exists(p=>p.id=="pier"&&(Bay.World==0?p.issue==null:p.issue!=null)),name+" annual reports and style protection");
                    Check(streetReadings.Count==0&&Bay.AzureStreets&&catalog.Count>0&&ImportedFleet.Paint(5,9)==0,name+" shared tools and protected liveries");
                    if(first>=0){
                        StreetCard(first);addressTab=3;TrackStreet(first);
                        Check(ShowingCards&&Watched(first)==0&&CaptureStreet().Length==1,name+" comparison and baseline");
                    }
                    int address=-1;
                    for(int j=0;j<sim.BuildingCount;j++){
                        int lot=sim.BuildingId(j);
                        if(!CardLot(lot))continue;
                        address=lot;break;
                    }
                    if(address>=0){
                        InspectLot(address);serviceTab=0;ReadDesk();
                        Check(HasServiceDesk&&trace!=null&&trace.available==trace.local+trace.imports-trace.exports,name+" service desk");
                    }else Check(liveParis==null&&CityBarVisible,name+" shared city HUD");
                    RecordValues();valueMode=1;RankValues();
                    FindSites((int)Kind.Homes,2,"Middle");
                    Check(valueDay==wallet.Day&&offers.Count<=8&&offers.TrueForAll(o=>CheckSite(o.box)==null)&&
                        (address<0||deskCity==sim)&&decisions.Count==0,name+" Azure13 survey, baseline and clean journal");
                    finderKind=0;valueMode=0;
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-azure15Rollout")>=0){
                        int money=wallet.Money;
                        bool reports=true;
                        for(int tab=0;tab<4;tab++){
                            Neighbourhood(-1,tab);UpdateDesk();
                            reports&=!frozen&&panel==Panel.Neighbourhood&&reportCity==sim;
                            if(tab==0&&deskAddress>=0)reports&=trading.report.Lot==deskAddress;
                            if(tab==1)reports&=zones.Count>0&&zones[0].lot==-1;
                            if(tab==1&&deskAddress>=0&&Array.IndexOf(Environment.GetCommandLineArgs(),"-azure16Rollout")>=0){
                                OpenNightDesk(deskAddress);reports&=careView==3;
                                Debug.Log("Azure16 shared clinic view "+name);
                            }
                            if(tab==2&&deskAddress>=0)reports&=liveDoors!=null;
                        }
                        Check(reports&&wallet.Money==money&&decisions.Count==0,name+" Azure15 all four reports");
                        Close();
                    }
                    Debug.Log($"Renewal city {name} · {sim.BuildingCount} sites · {protectedCount} mapped or regional");
                    yield return null;
                }
                yield return City(city);
                for(int i=1;i<=4;i++){Begin(true,null,false,i);yield return City(city);}
                Begin(false);yield return City(city);
                Begin(false,null,true);yield return City(city);
                Begin(false,Crossbay());yield return City("Crossbay");
                Begin(false,Eastbank());yield return City("Eastbank");
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-generatedQA")>=0){
                    var land=new Landscape{version=1,layout=3,seed=3278,water=25,forest=25,ridges=10};
                    var generated=new GeneratedMap(land);
                    for(int j=-4;j<=4;j++){
                        generated.tiles[generated.center+j]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                        generated.tiles[generated.center+j-N]=new Tile{kind=Kind.Road};
                    }
                    Begin(false,new Snapshot{generated=generated,landscape=land,tiles=generated.tiles,city="Inlet",
                        focus=Pos(generated.center%N,generated.center/N),distance=300,angle=-15,tilt=55,clock=10.5f,localTime=7.92f});
                    yield return City("Generated Inlet");
                }
                for(int i=0;i<Regions.Length;i++){
                    Begin(true,null,false,i+5);yield return City("Mapped "+Regions[i]);
                }
                Debug.Log("Renewal finished "+errors+" errors");yield break;
            }
            var weak=new Tile{kind=Kind.Homes,connected=true,power=true,water=true,mood=70,level=3,value=38,age=100};
            weak.people=Catalog.Capacity(weak)/2;
            int full=Catalog.Capacity(weak);
            for(int day=1;day<=120;day++){
                Viability.Advance(ref weak,2);
                if(day==29)Check(!weak.condition.Warning,"29 days is below warning");
                if(day==30)Check(weak.condition.Warning&&weak.condition.closed==0,"weak month warns without displacement");
                if(day==90)Check(weak.condition.closed==full/4,"three-month vacancy review");
            }
            Check(weak.condition.closed==full/2&&Catalog.Capacity(weak)>=weak.people,"day 120 vacant space only");
            weak.connected=false;
            Viability.Advance(ref weak,2);
            Check(weak.condition.Weak==120&&weak.people==full/2,"outage adds no market penalty");
            weak.connected=true;weak.value=88;Viability.Advance(ref weak,2);
            Check(weak.condition.valueDays==0&&weak.condition.demandDays>120,"independent cause clearance");
            for(int day=0;day<30;day++)Viability.Advance(ref weak,64);
            Check(!weak.condition.Active&&Catalog.Capacity(weak)==full,"healthy month restores full capacity");
            weak.mapped=true;weak.value=0;
            for(int day=0;day<365;day++)Viability.Advance(ref weak,0);
            Check(!weak.condition.Active,"surveyed housing exempt for a year");
            int home=FindSite(Kind.Homes,true),shop=FindSite(Kind.Shops);
            Check(home>=0&&shop>=0,"occupied home with spare space and shop");
            if(home>=0&&shop>=0){
                var original=tiles[home];
                tiles[home].condition.closed=Min(Catalog.Capacity(original)/2,Catalog.Capacity(original)-original.people);
                tiles[home].condition.valueDays=120;
                sim.Refresh();view.Changed();
                int before=wallet.Money,people=tiles[home].people,staff=Catalog.FilledJobs(tiles[home]);
                var q=PriceWork(home,Intervention.Repair);
                Check(PriceWork(home,Intervention.Convert).error!=null,"occupied conversion blocked");
                Check(PriceWork(home,Intervention.Reopen).capacity>Catalog.Capacity(tiles[home]),"partial reopening restores capacity");
                hideUI=true;clock=21;Aim(home,48);yield return shot("RenewalClosedNight");clock=12;hideUI=false;
                Aim(home);StreetCard(home);addressTab=3;
                yield return shot("RenewalWhy");
                var box=AddressRect(0,home);
                yield return Press(box.x+270,box.y+283);
                Check(streetPageLot==home,"open rescue from Why");
                yield return Press(box.x+125,box.y+68);
                Check(chosenWork==Intervention.Repair,"switch to repair quote");
                yield return shot("RenewalQuote");
                yield return Press(box.x+59,box.y+286);
                Check(streetPageLot<0&&wallet.Money==before&&tiles[home].condition.daysLeft==0,"cancel is free");
                Check(q.error==null&&OrderWork(home,Intervention.Repair),"order staffed repair "+q.error);
                Check(wallet.Money==before-q.cost&&tiles[home].people==people&&Catalog.FilledJobs(tiles[home])==staff,"payment charged once and occupants retained");
                Check(!OrderWork(home,Intervention.Repair)&&wallet.Money==before-q.cost,"duplicate order blocked");
                Close();OpenWatch(home);watchMode=3;SetStreetLayer();
                Check(renewalSites.Contains(home),"work highlighted on citywide renewal map");
                yield return shot("RenewalMap");DismissLayers();Close();hideUI=true;Aim(home,48);yield return shot("RenewalWorks");
                for(int i=0;i<7;i++)AdvanceCityDay();
                var path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                try{WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));}
                finally{if(File.Exists(path))File.Delete(path);}
                SetSpeed(0);Close();
                Check(tiles[home].condition.daysLeft==7,"mid-repair reload");
                for(int i=0;i<7;i++)AdvanceCityDay();
                Check(tiles[home].condition.repaired&&tiles[home].condition.closed==0&&tiles[home].level==original.level,"reopen after 14 days");
                hideUI=true;clock=12;Aim(home,48);yield return shot("RenewalOpen");
                clock=21;yield return shot("RenewalOpenNight");clock=12;hideUI=false;
                StreetCard(shop);addressTab=1;Aim(shop);box=AddressRect(0,shop);
                yield return Press(box.x+58,box.y+284);yield return shot("RenewalStaff");
                Check(streetPageLot==shop&&traceMode==0,"trace worker");
                yield return Press(box.x+130,box.y+70);yield return shot("RenewalGoods");
                Check(traceMode==1,"open freight ledger");
                yield return Press(box.x+204,box.y+70);yield return shot("RenewalVisits");
                Check(traceMode==2,"open customer sample");Close();
                Check(WorkJourney(default,out _,out _)=="No completed trip","no fictional zero-minute trip");
            }
            // Separate playtest street with a school, a depot and staffed fire and police bays.
            Begin(true);SetSpeed(0);Close();clock=12;localTime=10;cycle=hideUI=false;
            void Put(int x,int z,Kind use,byte designId=0){
                int at=Index(x,z),owner=Footprint.Owner(tiles,at);
                var old=Footprint.At(owner,tiles[owner]);
                if(old.Area>1)for(int j=0;j<old.Area;j++)tiles[old.Cell(j)]=default;
                tiles[at]=new Tile{kind=use,level=1,design=designId,land=Land.Plain,
                    people=use==Kind.Homes?15:0};
            }
            for(int z=71;z<=76;z++){
                Put(51,z,Kind.Road);Put(54,z,Kind.Road);
                if(z==71||z==76){Put(52,z,Kind.Road);Put(53,z,Kind.Road);}
                Put(55,z,z==74?Kind.School:Kind.Homes,1);
            }
            Put(50,72,Kind.Fire,2);Put(50,73,Kind.Waste,2);
            Put(50,74,Kind.Police,1);Put(50,75,Kind.Power,5);Put(50,76,Kind.Water,3);
            ApplyEdit(new Edit{street=true});
            int fire=Index(50,72),crash=Index(54,72);
            Check(Footprint.ValidMap(tiles),"valid service footprints");
            Debug.Log($"Renewal fire gate {fire} jobs {tiles[fire].jobs}, shift {sim.PresentAt(fire,600)}");
            Check(sim.StaffedStation(fire,600),"crew available at the test fire station");
            sim.RenewalTestCrash(crash,600);
            traffic.Signals(FastRouteRevision);traffic.PlanCalls(FastRouteRevision,600);
            // The roster can include a routine police patrol at the
            // same time. Check this incident throughout its lifetime.
            int ResponseAt(int road){
                for(int i=0;i<traffic.CallCount;i++){
                    var unit=traffic.CallAt(i);
                    if(!unit.Patrol&&unit.Incident==road)return i;
                }
                return -1;
            }
            int response=ResponseAt(crash);
            Check(response>=0,"recorded incident assigned to staffed station");
            if(response>=0){
                var call=traffic.CallAt(response);
                Debug.Log($"Renewal assigned {call.Response} from {call.ResponseBase-1} to {call.Incident}");
                Check(call.Incident==crash&&call.ResponseBase==fire+1&&call.Response==ResponseKind.Fire,"engine leaves correct station");
            }
            Aim(fire,89);yield return shot("RenewalDispatch");
            Check(sim.CrashMinutes(crash,600)==36,"drawing dispatch leaves incident unchanged");
            traffic.PlanCalls(FastRouteRevision,637);
            Check(ResponseAt(crash)<0,"dispatch clears with incident");
            foreach(var kind in new[]{Kind.School,Kind.Waste,Kind.Power,Kind.Water,Kind.Fire,Kind.Police,Kind.Clinic}){
                int id=kind switch{Kind.Fire=>fire,Kind.Police=>Index(50,74),Kind.Waste=>Index(50,73),
                    Kind.Water=>Index(50,76),Kind.Power=>Index(50,75),Kind.School=>Index(55,74),_=>FindSite(kind)};
                if(id<0){Debug.Log("Renewal missing starter fixture "+kind);continue;}
                Check(sim.Frontage(id)>=0&&tiles[id].connected,"connected gate "+kind);
                Aim(id,65);StreetCard(id);addressTab=1;streetPageLot=id;traceMode=3;
                yield return shot("Renewal"+kind);Close();
            }
            // A separate powered street without homes has no labor pool.
            // Conversion must leave the connected city and its contracts alone.
            // Stay on the flat east bank. Overwriting the land tag above
            // the ridge does not flatten the actual rendered terrain.
            for(int x=73;x<=79;x++){
                Check(tiles[Index(x,73)].land==Land.Plain&&tiles[Index(x,74)].land==Land.Plain,
                    "level ground for reuse "+x);
                Put(x,73,Kind.Road);
            }
            Put(73,74,Kind.Power,1);Put(74,74,Kind.Water,1);Put(77,74,Kind.Shops);
            ApplyEdit(new Edit{street=true});
            int vacant=Index(77,74);
            var conversion=PriceWork(vacant,Intervention.Convert);
            int cash=wallet.Money,workers=sim.Stats.Employed;
            Check(conversion.error==null&&OrderWork(vacant,Intervention.Convert)&&tiles[vacant].kind==Kind.Offices&&
                wallet.Money==cash-conversion.cost&&sim.Stats.Employed==workers,"vacant shop converts without displacing workers "+conversion.error);
            if(tiles[vacant].kind==Kind.Offices){
                int beforeReuse=wallet.Money;
                var reuse=PriceWork(vacant,Intervention.Homes);
                bool reused=reuse.error==null&&OrderWork(vacant,Intervention.Homes);
                Check(reused&&tiles[vacant].kind==Kind.Homes&&Catalog.Capacity(tiles[vacant])>0&&
                    wallet.Money==beforeReuse-reuse.cost&&sim.Stats.Employed==workers,"reuse office "+reuse.error);
                if(reused){
                    UndoEdit();
                    Check(wallet.Money==beforeReuse&&tiles[vacant].kind==Kind.Offices,"undo apartment reuse");
                }
                UndoEdit();
                Check(wallet.Money==cash&&tiles[vacant].kind==Kind.Shops,"same-day conversion undo");
            }
            Put(78,74,Kind.Industry);
            ApplyEdit(new Edit{street=true});
            int factory=Index(78,74);
            var industrial=tiles[factory];
            tiles[factory].retainShell=true;
            Check(PriceWork(factory,Intervention.Homes).error!=null,"keep retained industrial shell");
            tiles[factory]=industrial;
            void FrameWorkshop(){
                focus=goal=Footprint.At(factory,tiles[factory]).Center+Vector3.up*3.25f;
                tilt=goalTilt=16;angle=goalAngle=-22;distance=goalDistance=28;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Close();hideUI=true;FrameWorkshop();yield return shot("FactoryBefore");
            Check(view.heights[factory]>1,"factory mesh on level site");
            var mixed=PriceWork(factory,Intervention.Homes);
            int credit=wallet.Money;
            wallet.Money=0;
            Check(!OrderWork(factory,Intervention.Homes)&&tiles[factory].kind==Kind.Industry&&
                wallet.Money==0,"unfunded reuse keeps the factory");
            wallet.Money=credit;
            int funds=wallet.Money;
            bool changed=mixed.error==null&&OrderWork(factory,Intervention.Homes);
            Check(changed&&Catalog.Mixed(tiles[factory])&&Catalog.Capacity(tiles[factory])>0&&
                wallet.Money==funds-mixed.cost&&sim.Stats.Employed==workers,"industrial mixed conversion "+mixed.error);
            if(changed){
                var mill=tiles[factory];
                Check(Catalog.JobCapacity(mill)>0&&mill.style.Valid&&mill.style.ground==Facade.Piers&&
                    mill.style.wall==2&&mill.style.middle==Facade.Frames,"factory jobs and industrial finish");
                FrameWorkshop();yield return shot("FactoryAfter");
                Check(view.heights[factory]>1,"converted mesh on level site");
                UndoEdit();
                Check(wallet.Money==funds&&tiles[factory].kind==Kind.Industry&&
                    tiles[factory].style.Key==industrial.style.Key,"undo mixed use");
            }
            hideUI=false;
            Begin(true);SetSpeed(0);wallet.Money=1000000;
            for(int day=1;day<=365;day++){
                AdvanceCityDay();
                if(day%10==0)yield return null;
                if(day!=120&&day!=365)continue;
                int housed=0,occupied=0,units=0,closed=0;
                for(int j=0;j<sim.BuildingCount;j++){
                    var t=tiles[sim.BuildingId(j)];
                    if(t.kind==Kind.Homes){housed+=t.people;units+=Catalog.Capacity(t);}
                    occupied+=Catalog.FilledJobs(t);closed+=t.condition.closed;
                }
                long debt=0;int members=0,households=0;
                for(int i=0;i<sim.Stats.Population;i++)if(sim.TryScheduled(i,out var c,out int member)&&sim.TryHousehold(c,out var h)){
                    if(h.FirstSlot==member){debt+=h.Debt;households++;}
                    members++;
                }
                Debug.Log($"Renewal census {day} · {housed} residents · {sim.Market.Households} households · {debt} mortgage debt · {occupied} filled jobs · {units-housed} vacancies · {closed} closed");
                Check(wallet.Day==day&&housed==sim.Stats.Population&&members==housed&&households==sim.Market.Households&&debt>=0&&housed<=units&&occupied<=sim.Stats.Jobs,"balanced census at "+day);
            }
            Debug.Log("Renewal finished "+errors+" errors");
        }
    }
}
