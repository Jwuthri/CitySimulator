using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static void ServiceTrials(Action<bool,string> check){
            const int n=32,a=8*n+4,b=8*n+26,home=b+n;
            var cells=new Tile[n*n];
            for(int j=0;j<5;j++){
                cells[a+j].kind=Kind.Road;cells[b-j].kind=Kind.Road;
            }
            cells[a+n]=new Tile{kind=Kind.Power,level=1};
            cells[a+n+1]=new Tile{kind=Kind.Water,level=1};
            cells[home]=new Tile{kind=Kind.Homes,level=2,people=5};
            cells[home-4]=new Tile{kind=Kind.Homes,level=2,people=4};
            using(var world=new CitySim(cells,n))
            using(var tubes=new MetroNetwork(world,null,false)){
                check(tubes.Add(0,a)==null&&tubes.Add(0,b)==null,"terminals");
                var route=tubes.Lines[0];route.mains=true;tubes.Refresh();world.Refresh();
                foreach(bool water in new[]{false,true}){
                    var from=world.TraceUtility(a+n,water);var to=world.TraceUtility(home,water);
                    check(from.exports==300&&to.imports==300&&to.peakFlow==300&&from.local+to.local==from.available+to.available,
                        "conserved signed meters "+water);
                    check(from.projected==0&&to.projected==0&&to.streets.Count==5&&world.VehicleGroup(a)!=world.VehicleGroup(b),
                        "loss preview isolated "+water);
                }
                world.Step();
                route.mains=false;tubes.Refresh();world.Refresh();
                var lost=world.TraceUtility(home,false);
                check(lost.priorImport>0&&lost.available==0&&!cells[home].power,"suspended lease");
                world.Step();world.Step();
                route.mains=true;tubes.Refresh();world.Refresh();world.Step();
                var h=world.Continuity(home,1,false);
                check(h.peak==2&&h.addressDays==4&&h.restored==world.State.Day,"daily failures and recovery "+h.addressDays+"/"+h.peak);
                cells[b-2]=default;world.Refresh();world.Step();
                var split=world.Continuity(home,1,false);
                check(split.original.Contains(home-4)&&split.transferred==1&&split.addressDays==4,"old membership retained after split");
                cells[a]=default;tubes.Refresh();world.Refresh();
                check(world.TraceUtility(home,true).imports==0&&!cells[home].water,"severed approach");
                for(int i=0;i<33;i++)world.Step();
                check(world.State.continuity.Length==30,"bounded history");
            }
            cells=new Tile[n*n];
            for(int x=a;x<=b;x++)cells[x].kind=Kind.Road;
            for(int x=a+6;x<=a+10;x++)cells[x-n].kind=Kind.Road;
            int station=a+n;
            cells[station]=new Tile{kind=Kind.Fire,level=1};
            cells[station+1]=new Tile{kind=Kind.Power,level=1};
            cells[station+2]=new Tile{kind=Kind.Water,level=1};
            cells[home]=new Tile{kind=Kind.Homes,level=2,people=4,age=200};
            cells[home].condition.fireCall=1;
            var state=new CityState{Day=1,civic=new CivicLife{fireDay=1,fireLot=home,engine=station,hydrant=true}};
            using(var city=new CitySim(cells,n,state)){
                city.AdvanceFire(600);
                var o=city.State.civic.order;
                check(o.Active&&o.eta>600&&o.arrival==0&&o.outbound.Length>10,"dispatch estimate");
                cells[a+8]=default;city.Refresh();city.AdvanceFire(601);
                var revised=city.State.civic.order;
                check(revised.revision>o.revision&&revised.Active&&revised.eta>o.eta,"road closure reroute");
                var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                using var copy=new CitySim((Tile[])cells.Clone(),n,saved);
                cells[a+8-n]=default;city.Refresh();city.AdvanceFire(602);
                check(city.State.civic.order.blocked==602&&city.State.civic.engine<0,"both routes blocked");
                copy.AdvanceFire(revised.eta);
                check(copy.State.civic.order.arrival==revised.eta&&copy.State.civic.order.worked==0,"reload at arrival");
                copy.AdvanceFire(1440);
                var settled=copy.State.civic.order;
                check(settled.returned>settled.worked&&settled.worked>settled.arrival&&settled.revision==revised.revision,"fast clock completes return");
            }
            cells=new Tile[n*n];
            cells[home]=new Tile{kind=Kind.Homes,level=2};
            cells[home+1]=new Tile{kind=Kind.Industry,level=3};
            var baseLine=new ExposureReading(cells,n,home,false);
            var distant=new ExposureReading(cells,n,a,false);
            cells[home].pollution=baseLine.unfiltered;
            cells[home-1]=new Tile{kind=Kind.Road,traffic=85};
            cells[home].refuse=75;
            var exposure=new ExposureReading(cells,n,home,false);
            check(exposure.factory>0&&exposure.roads>0&&exposure.refuse>0&&exposure.contributors.Count==3,"three sources");
            for(int option=1;option<4;option++)check(exposure.Scenario(option)<exposure.Scenario(0),"local improvement "+option);
            check(new ExposureReading(cells,n,a,false).Scenario(0)==distant.Scenario(0)&&cells[home].pollution==baseLine.unfiltered,"distance and no economic write");
        }
        IEnumerator ServiceDeskFlight(Func<string,IEnumerator> photo){
            int failures=0;
            void Check(bool ok,string name){
                if(!ok){Debug.LogError("Services FAIL "+name);failures++;}
                else Debug.Log("Services passed "+name);
            }
            Begin(true);SetSpeed(0);Close();clock=12;localTime=10;cycle=hideUI=false;compactHud=true;
            ServiceTrials(Check);
            void Aim(int at,float range){
                focus=goal=Footprint.At(at,tiles[at]).Center+Vector3.up*4;
                tilt=goalTilt=range<70?25:42;angle=goalAngle=view.LotFacing(at,tiles[at])-22;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            int Cell(int z)=>Index(50,z);
            void Put(int x,int z,Kind use,byte designId=0){
                int at=Index(x,z),owner=Footprint.Owner(tiles,at);
                var old=Footprint.At(owner,tiles[owner]);
                if(old.Area>1)for(int j=0;j<old.Area;j++)tiles[old.Cell(j)]=default;
                tiles[at]=new Tile{kind=use,level=1,design=designId,decks=1,land=Land.Plain,people=use==Kind.Homes?15:0};
            }
            var kinds=new[]{Kind.Power,Kind.Water,Kind.School,Kind.Clinic,Kind.Fire,Kind.Police,Kind.Waste,Kind.Parking};
            for(int z=70;z<=79;z++){
                Put(51,z,Kind.Road);Put(54,z,Kind.Road);
                if(z==70||z==79){Put(52,z,Kind.Road);Put(53,z,Kind.Road);}
                Put(55,z,Kind.Homes,1);
                if(z>70&&z<79)Put(50,z,kinds[z-71],(byte)(z==78?3:z==77?4:0));
            }
            ApplyEdit(new Edit{street=true});
            for(int i=0;i<6;i++){
                AdvanceCityDay();
                var w=sim.LastWaste;
                Check(w!=null&&w.opening+w.newWaste==w.Collected+w.backlog+w.overflow,"waste balance day "+wallet.Day);
            }
            int home=Index(55,72),fire=Cell(75);
            Check(sim.Continuity(home,1,true).observed>=5,"published continuity");
            var yardReport=sim.ForecastYard(Cell(77));
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(new CityState{continuity=wallet.continuity}));
            Check(saved.continuity[^1].At(home)==wallet.continuity[^1].At(home),"daily sample serialization");
            Check(yardReport.remaining+tiles[Cell(77)].refuse==Catalog.Storage(tiles[Cell(77)])&&
                yardReport.diverted+yardReport.left==yardReport.delivered,"storage and diversion");
            localTime=10;SetSpeed(0);
            Aim(Cell(71),152);InspectLot(Cell(71));Check(HasServiceDesk&&serviceTab==0,"plant opens network");
            yield return photo("Network");
            motion=false;lossPreview=true;yield return photo("Outage");motion=true;
            Close();Aim(home,91);InspectLot(home);serviceTab=1;yield return photo("Continuity");
            serviceTab=3;scenario=3;yield return photo("Effects");
            Close();Aim(Cell(77),81);InspectLot(Cell(77));yield return photo("Yard");Close();
            var approaches=new Dictionary<int,Tile>();
            for(int z=69;z<=80;z++)for(int x=48;x<=52;x++){
                int road=Index(x,z);
                if(tiles[road].kind==Kind.Road)approaches.Add(road,tiles[road]);
            }
            Check(yardReport.active>=3&&yardReport.daysMin>0&&yardReport.daysMax>=yardReport.daysMin,"measured fill interval");
            Check(traffic.GateQueue(Cell(77),357)>0,"assigned rounds approaching shift");
            var oldCut=tiles[Cell(71)].serviceCut;
            tiles[Cell(71)].serviceCut=50;sim.Refresh();
            Check(Catalog.Supply(tiles[Cell(71)])>0&&Catalog.Funding(tiles[Cell(71)])==50,"reduced generation");
            Aim(Cell(71),32);InspectLot(Cell(71));serviceTab=2;yield return photo("Reduced");Close();
            tiles[Cell(71)].serviceCut=oldCut;sim.Refresh();
            bool kit=Architecture.StreetKit;
            try{
                hideUI=true;
                for(int k=0;k<2;k++){
                    Architecture.StreetKit=k==1;
                    for(int pass=0;pass<4;pass++){
                        localTime=pass==0?2:10;
                        if(pass>0){
                            foreach(var road in approaches)tiles[road.Key]=pass==2?default:road.Value;
                            ApplyEdit(new Edit{street=true});
                        }
                        if(pass==2)Check(traffic.GateQueue(Cell(77),357)==0,"closed yard no queue");
                        view.Changed(true);
                        string label=(k==0?"Local":"Kit")+new[]{"Idle","Busy","Interrupted","Restored"}[pass];
                        for(int j=0;j<kinds.Length;j++){
                            int id=Cell(71+j);
                            Check(tiles[id].connected==(pass!=2),label+" "+kinds[j]);
                            Aim(id,33);yield return photo(label+kinds[j]);
                        }
                    }
                }
            }finally{Architecture.StreetKit=kit;hideUI=false;}
            wallet.civic=new CivicLife{fireDay=wallet.Day,fireLot=home,engine=fire,hydrant=true};
            tiles[home].condition.fireCall=wallet.Day;
            sim.AdvanceFire(600);sim.Refresh();
            var order=wallet.civic.order;
            traffic.Signals(FastRouteRevision);traffic.PlanCalls(FastRouteRevision,600);
            int engines=0;
            for(int i=0;i<traffic.CallCount;i++){
                var call=traffic.CallAt(i);
                if(call.FireRun&&call.orderId==order.id&&call.routeVersion==order.revision&&call.callDestination==home)engines++;
            }
            Check(engines==1&&order.Active,"one matching engine "+engines+" "+order.Stage);
            if(engines==1){
                FollowOrder(order);
                Check(subject.FireRun&&following&&subject.orderId==order.id,"follow incident at street height");
                focus=goal=subject.Center;tilt=goalTilt=23;angle=goalAngle=InitialApproach(subject)+49;
                distance=goalDistance=18;PlaceCamera();view.Rebuild(true);
                yield return photo("Engine");Close();
            }
            Aim(fire,72);InspectLot(fire);serviceTab=4;yield return photo("Dispatch");
            Aim(home,129);yield return photo("Destination");
            Check(wallet.civic.order.arrival==0&&wallet.civic.order.revision==order.revision,"camera independent");
            sim.AdvanceFire(wallet.civic.FireEnd);traffic.PlanCalls(FastRouteRevision,wallet.civic.FireEnd);
            int returning=0;
            for(int i=0;i<traffic.CallCount;i++)if(traffic.CallAt(i).orderId==order.id&&traffic.CallAt(i).Returning)returning++;
            Check(returning==1&&wallet.civic.order.Returning,"same assignment on return");
            sim.AdvanceFire(1440);
            Check(wallet.civic.order.returned>0,"offscreen order returned");
            Debug.Log("Services finished failures="+failures);
        }
    }
}
