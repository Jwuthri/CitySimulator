using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator PhaseTwoFlight(Func<string,IEnumerator> shot){
            int failures=0,tests=0;
            void Test(bool ok,string title){
                tests++;
                if(ok)Debug.Log("Decisions passed "+title);
                else{failures++;Debug.LogError("Decisions failed "+title+"  "+problem);}
            }
            void Pose(int id,float zoom,float pitch=58){
                focus=goal=Pos(id%N,id/N)+Vector3.up*1.4f;
                distance=goalDistance=zoom;angle=goalAngle=-12;tilt=goalTilt=pitch;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Reload(){
                string path=Path.Combine(Application.temporaryCachePath,"PortDecisions-"+Guid.NewGuid()+".tide");
                Snapshot copy;
                try{WriteSave(path,SnapshotNow());copy=ReadSave(path);}
                finally{if(File.Exists(path))File.Delete(path);}
                Begin(false,copy);SetSpeed(0);Close();noticeEnd=0;
            }
            void Street(int start,int end,byte width,bool upgrade=false){
                PickTool(1);design[1]=0;resurface=upgrade;
                editLanes=true;draftLanes=width==20?(ushort)0x3322:LaneLayout.Default;draftWidth=width;
                anchor=start;hover=end;Preview();
            }
            SetSpeed(0);cycle=hideUI=false;clock=11;yield return null;
            int cash=wallet.Money,net=sim.Stats.Net,income=sim.Stats.Income;
            Test(wallet.LandRate==0&&sim.Stats.LandTax==0&&new Tile().RoadWidth==16,"legacy defaults");
            Open(Panel.Budget);yield return Press(W-230,433);
            Test(showAccounts,"open accounts from budget");
            Test(sim.MoveReserve(1000)&&sim.Stats.Net==net&&wallet.Money+wallet.Reserve==cash,"reserve conserves money");
            Test(!sim.MoveReserve(-1001)&&!sim.MoveReserve(wallet.Money)&&sim.MoveReserve(-500),"reserve limits and release");
            wallet.LandRate=5;sim.Refresh();
            Test(sim.Stats.LandTax>0&&sim.Stats.Income==income+sim.Stats.LandTax,"land levy reaches the operating ledger");
            Debug.Log($"Decisions base {sim.Stats.LandAssessment}, tax {sim.Stats.LandTax}");
            for(int month=0;month<4;month++){
                for(int tick=0;tick<30;tick++)AdvanceCityDay();
                yield return null;
            }
            var readings=wallet.MonthlyAccounts;
            Test(readings?.Length==4&&readings[0].day==30&&readings[0].transfer==500&&readings[1].transfer==0&&
                readings[3].day==120&&readings[3].people==sim.Stats.Population,"calendar and monthly transfers");
            measureA=1;measureB=0;showAccounts=true;noticeEnd=0;
            yield return shot("DecisionsBudget");
            string before=JsonUtility.ToJson(new HistoryProbe{months=readings});
            Reload();
            Test(before==JsonUtility.ToJson(new HistoryProbe{months=wallet.MonthlyAccounts})&&wallet.LandRate==5&&wallet.Reserve==500,"all saved chart observations match");
            PickTool(0);Open(Panel.Buses);busIndex=0;busSettings=true;
            var line=buses.Lines[0];
            cash=wallet.Money;int original=line.stops.Length;
            int fresh=-1;
            foreach(var segment in line.route)if(Array.IndexOf(line.stops,segment.tile)<0&&buses.Check(0,segment.tile)==null){fresh=segment.tile;break;}
            Test(fresh>=0,"intermediate street on starter loop");
            if(fresh>=0){
                DraftRoute();DraftPlace(line.stops[0],fresh);
                Test(draftStops[1]==fresh&&routeIssue==null&&routePrice==BusNetwork.StopPrice&&coachCount>0&&
                    draftLoop.Count>original&&line.stops.Length==original&&wallet.Money==cash,"reversible stop insertion with priced route");
                DraftPlace(fresh,line.stops[1]);Test(draftStops[2]==fresh,"drag to reorder");
                DraftPlace(fresh,line.stops[1]);ticket=1;PriceRoute();
                Test(draftStops[1]==fresh&&projectedReceipts==0&&missingStops==0,"free line retains current boarding stops");
                Pose(line.stops[0],335);yield return shot("DecisionsRoute");
                FinishRoute();Test(buses.Lines[0].Active&&buses.Lines[0].stops[1]==fresh&&wallet.Money==cash-BusNetwork.StopPrice,"commit one stop without replacing line");
                Test(sim.FareRiders(0)==0&&sim.Stats.BusRevenue==sim.FareRiders(1)&&buses.Lines[1].ticket==0,"free exception isolated to one line");
                bool valid=true;
                for(int i=0;sim.TryScheduled(i,out var rider,out _);i++)for(int j=0;j<rider.LegCount;j++){
                    int route=rider.ServiceAt(j);if(route<0||route>=Passengers.M)continue;
                    var stops=buses.Lines[route].stops;
                    valid&=Array.IndexOf(stops,rider.BoardAt(j))>=0&&Array.IndexOf(stops,rider.AlightAt(j))>=0;
                }
                Test(valid,"commuters use valid stops after edits");
                UndoEdit();Test(buses.Lines[0].stops.Length==original&&wallet.Money==cash,"restore original bus order and funds");
                DraftRoute();ticket=3;PriceRoute();FinishRoute();
                Test(sim.Stats.BusRevenue==sim.FareRiders(0)*3+sim.FareRiders(1),"through fares match receipts");
                wallet.TransitPass=true;sim.Refresh();Test(sim.Stats.BusRevenue==0&&sim.Stats.MetroRevenue==0,"city pass takes priority");
                wallet.TransitPass=false;sim.Refresh();compareBuses=showBusLedger=true;
                yield return shot("DecisionsFares");Reload();
                Test(buses.Lines[0].ticket==3&&TicketPrice.For(0,wallet.BusTariffs)==3,"line tariffs survive reload");
                PickTool(0);Open(Panel.Buses);busIndex=0;ChangeBusService(true,0);
                DraftRoute();int expressStops=draftStops.Count;DraftPlace(draftStops[0],fresh);
                ticket=2;FinishRoute();
                Test(buses.Lines[0].Express&&buses.Lines[0].stops.Length==expressStops&&buses.Lines[0].ticket==2,"change express fare without editing its stops");
                ChangeBusService(false,0);
                Test(buses.Lines[0].stops.Length==original&&buses.Lines[0].ticket==2,"restore full local loop and keep fare");
            }

            // Between the last occupied street and the foothills in Port Azure.
            Begin(true);SetSpeed(0);Close();
            const int east=43,northBank=73;
            int Site(int along,int across)=>Index(east+along,northBank+across);
            int a=Site(0,0),b=Site(18,0),mid=Site(8,0);
            int initialTitles=ParcelBook.For(tiles).sites.Count;
            Street(a,b,12);Test(problem==null&&price>0,"local street quote");Commit();anchor=-1;
            Test(tiles[mid].RoadWidth==12&&Curves.Reserved(tiles,mid+N)==false,"local street keeps usable land");
            Street(a,b,20,true);Pose(mid,123);yield return shot("DecisionsWidth");
            Test(problem==null&&price>0,"widen clear street");Commit();
            Test(tiles[mid].RoadWidth==20&&Curves.Reserved(tiles,mid+N),"boulevard reserves actual edges");
            UndoEdit();Test(tiles[mid].RoadWidth==12&&!Curves.Reserved(tiles,mid+N),"exact road width undo");
            int approach=Site(8,-3);
            Street(approach,mid,12);Commit();
            Test(tiles[approach].kind==Kind.Road&&tiles[mid-N].kind==Kind.Road&&tiles[a].group==tiles[approach].group,"extension connected to North Port Azure");
            PickTool(2);design[2]=2;lotSettings[2]=LotRules.Preset(2);FixMetres(new Vector2Int(32,36));
            rowLots=followRoad=true;paintLots=false;
            yield return Press(DockX+488,DockY-33);
            yield return Press(ShelfX+202,ShelfY+25);
            Test(districtBrush&&FollowRoad,"districts retain the follow tool");
            policy=new DistrictPlan{min=4,max=7,continuous=true,style=3};
            codeTitle="Harbour court";SaveCode();codeTitle="Eastbank";SaveCode(localCodes[0]);
            Test(localCodes.Count==2&&localCodes[1].title=="Harbour court","independent named copies");
            OpenCodes();yield return shot("DecisionsCodes");
            UsePreset(localCodes[1]);anchor=Site(2,1);hover=Site(14,1);Preview();
            Test(problem==null&&quote.sites>1&&quote.floorArea>0&&quote.houses>0&&quote.sites==frontParcels.Count,"straight block quote");
            Pose(mid+N,176);yield return shot("DecisionsBlock");
            FixMetres(new Vector2Int(16,16));activeCode.bays=12;Preview();
            Debug.Log($"Decisions parking {quote.policyErrors}/{quote.sites}, {quote.usable} usable, {quote.bayDeficit} missing");
            Test(problem!=null&&quote.sites>1&&quote.policyErrors==quote.sites&&quote.bayDeficit>0,"show every infeasible parking requirement");
            cash=wallet.Money;Commit();
            Test(wallet.Money==cash&&ParcelBook.For(tiles).sites.Count==initialTitles,"reject unfittable block as a unit");
            FixMetres(new Vector2Int(32,36));activeCode.bays=0;Preview();
            if(problem==null&&frontParcels.Count>0){
                var title=frontParcels[0];int area=quote.area,count=quote.sites;
                Test(Abs(title.Point(0).z-northBank*16-6)<.025f,"local curb at six metres");
                var firstRow=frontParcels.ToArray();
                Commit();int measured=0;
                foreach(var p in firstRow)if(ParcelBook.For(tiles).sites.TryGetValue(p.address,out var built))measured+=built.fit.area;
                Test(measured==area&&tiles[title.address].district.min==4&&ParcelBook.For(tiles).sites.Count==initialTitles+count,"commissioned lots match forecast");
                cash=wallet.Money;Street(a,b,20,true);
                Test(problem!=null&&roadConflicts.Count>0,"show all occupied widening conflicts");Commit();
                Test(wallet.Money==cash&&tiles[mid].RoadWidth==12,"refuse widening without charge");
                PickTool(0);Reload();
                Test(localCodes.Count==2&&tiles[title.address].parcel.Active&&tiles[mid].RoadWidth==12,"saved code and local title");
            }

            var code=localCodes[1];
            Begin(true);SetSpeed(0);Close();PickTool(CurveTool);editLanes=true;draftWidth=12;draftLanes=LaneLayout.Default;
            foreach(int cell in new[]{a,Site(8,4),Site(17,0)}){hover=cell;ClickCurve();}
            int bendId=Site(8,2);
            Test(Curves.Curved(tiles[bendId])&&tiles[bendId].RoadWidth==12,"build measured bend");
            PickTool(2);UsePreset(code);anchor=Site(2,2);hover=Site(13,3);Preview();
            Test(problem==null&&frontParcels.Count>1&&frontParcels[0].frontageWidth==12,"code follows curved road");
            if(problem==null&&frontParcels.Count>0){
                var parcel=frontParcels[0];
                Pose(bendId+N,224);yield return shot("DecisionsCurve");
                Commit();PickTool(0);Reload();
                Test(tiles[parcel.address].parcel.Active&&ParcelBook.For(tiles).sites[parcel.address].SameQuote(parcel),"curved title restores centimetre survey");
                cash=wallet.Money;Street(bendId,bendId,20,true);
                Test(problem!=null&&roadConflicts.Count>0,"wider bend refuses courtyard");Commit();
                Test(wallet.Money==cash&&tiles[bendId].RoadWidth==12&&tiles[parcel.address].parcel.street==parcel.street,"curve and access unchanged");
                Pose(bendId,155);noticeEnd=0;yield return shot("DecisionsConflict");
            }
            Begin(true);SetSpeed(0);Close();
            mid+=N;Street(a+N,b+N,0);Commit();Street(mid-2*N,mid+4*N,0);Commit();
            PickTool(0);InspectLot(mid);int mask=Junction.Approaches(tiles,mid);
            Test(mask==15,"four-way junction");Pose(mid,56);
            if(mask==15){
                OpenGeometry(mask);
                Test(buses.Signals.Timing(mid)?.adaptive==true,"queue timing by default");
                ToggleAdaptive();
                Test(buses.Signals.Timing(mid)==null,"manual timing override");
                ToggleAdaptive();ToggleArrow(0);
                var timing=buses.Signals.Timing(mid);
                Test(timing!=null&&timing.period==41,"protected left adds one phase");
                if(timing!=null){
                    var north=new SignalArm{id=mid,rules=tiles[mid].junction,program=timing};
                    float start=41-timing.offset;
                    for(int i=0;i<5;i++)timing.Observe(start+2,0,true);
                    timing.Observe(start+43,0,false);
                    Test(timing.split==3&&north.Movement(start+43,true)==Lamp.Green&&north.Light(start+43)==Lamp.Red,"protected left queue gets exclusive green");
                    Test(north.Movement(start+53,true)==Lamp.Red&&north.Light(start+53)==Lamp.Green,"through traffic resumes after clearance");
                }
                yield return shot("DecisionsSignals");
                signalEditor=false;OpenLanePanel(mask);SetConnection(0,2,1);yield return shot("DecisionsHandles");
                editingLinks=false;OpenGeometry(mask);ringPreview=true;ringDraft=2;
                int corner=mid+N+1;var prior=tiles[corner];tiles[corner].district=new DistrictPlan{min=1,max=1,historic=true};
                Test(RingPlan(mid,2,out _,out int blocked)!=null&&blocked>0,"ring rejects historic corner");
                tiles[corner]=prior;cash=wallet.Money;
                Test(RingPlan(mid,2,out int estimate,out _)==null&&estimate>0,"quote ring cost before commit");
                float space=CoachEnvelope(mid,0,2,2,false);
                Debug.Log("Decisions coach clearance "+space);
                Test(space>0,"coach clears central island");
                for(int size=0;size<3;size++){
                    float closest=100;
                    for(int from=0;from<4;from++)for(int to=0;to<4;to++)if(from!=to)
                        closest=Min(closest,CoachEnvelope(mid,from,to,size,false));
                    Test(closest>0,"12 coach paths clear island at "+(2*Ring.Radius(size)).ToString("0.0")+" m");
                }
                yield return shot("DecisionsRing");CommitRing();
                Test(tiles[mid].ringSize==2&&tiles[mid].roundabout&&wallet.Money==cash-estimate,"fund and open large circle");
                PickTool(0);Reload();Pose(mid,47,52);
                yield return shot("DecisionsCircle");
                Test(tiles[mid].ringSize==2&&tiles[mid].protectedLeft==1&&tiles[mid].adaptiveSignal,"roundabout and saved signal plan");
                InspectLot(mid);ringDraft=0;CommitRing();ToggleCircle();
                Test(!tiles[mid].roundabout&&tiles[mid].ringSize==0&&buses.Signals.Timing(mid)!=null&&
                    LaneConnections.For(tiles).Read(tiles[mid],0,2)==1,"shrink and restore original signals and lane pair");
            }
            Debug.Log($"Decisions finished {tests} checks, {failures} failures");
        }
        [Serializable] sealed class HistoryProbe {public CityMonth[] months;}
    }
}
