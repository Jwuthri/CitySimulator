#if UNITY_EDITOR
using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Found26(){
            Guard26();
            var old=Bay.Generated;
            var host=new GameObject("Inactive placement fixture");
            host.SetActive(false);
            try{
                using var file=new StreamWriter(Path.Combine(Folder,"months.csv")){AutoFlush=true};
                file.WriteLine("layout,buy,age,cost,road,area,firstOccupancy,cash,debt,occupiedMetres,vsWait,pop,employed,students,roadBill,land,operations,debtPaid,recurring,crew,hires,outages,missDays,growingDays,pile,emergency,residual,streak,firstPass");
                var mayor=host.AddComponent<Mayor>();
                foreach(bool homes in new[]{false,true})mayor.FoundBranch26(homes,Folder,file);
            }finally{Bay.Generated=old;UnityEngine.Object.DestroyImmediate(host);}
        }
    }
    public sealed partial class Mayor {
        [Serializable] sealed class FoundSave26 {
            public CityState state;
            public Landscape land;
            public List<int> ids=new();
            public List<Tile> changed=new();
        }
        internal static void CheckBudget26(){
            var s=CityState.Founded();
            int opening=s.Money;
            var shortfall=ProjectCash(s,-s.DebtService,3,0,1460,0,s.Debt);
            Verify26(shortfall.low<0&&s.Money==opening,"188 over budget");
            s.Money+=10000;
            var pay=ProjectCash(s,-s.DebtService+100,3,0,1460,0,s.Debt);
            var keep=ProjectCash(s,-s.DebtService+100,3,0,1460);
            Verify26(pay.first==s.Money-s.Debt-1460+100&&pay.second==pay.first+100&&pay.third==pay.second+100
                &&pay.third-pay.debt>keep.third-keep.debt&&s.Money==opening+10000,"188 three closes");
        }
        static int At26(int x,int z)=>Index(220+x,220+z);
        static void Verify26(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        internal void FoundBranch26(bool homes,string folder,StreamWriter log,StreamWriter doors=null,StreamWriter jobs=null){
            string layout=homes?"homes":"mixed";
            var land=new Landscape{version=1,seed=182,layout=3};
            string path=Path.Combine(folder,layout+"-90.json.gz");
            Bay.Generated=new GeneratedMap(land);
            using(var first=new CitySim(Bay.Generated.tiles,N,CityState.Founded())){
                Attach(first);
                using var tube=new MetroNetwork(first,null,false);metro=tube;
                using var trains=new RailNetwork(first,null,false);rail=trains;
                int initial=wallet.Money;
                Construct26(true,homes,16,out int roads,out int area);
                int cost=initial-wallet.Money;
                for(int i=0;i<90;i++)first.Step();
                var save=new FoundSave26{state=first.CaptureState(),land=land};
                for(int i=0;i<tiles.Length;i++)if(tiles[i].kind!=Kind.Empty){
                    save.ids.Add(i);save.changed.Add(tiles[i]);
                }
                Debug.Log($"Street26 {layout} setup {cost} roads {roads} area {area} day90 {wallet.Money} debt {wallet.Debt} workers {first.Stats.Employed}");
                using var writer=new StreamWriter(new GZipStream(File.Create(path),CompressionMode.Compress));
                writer.Write(JsonUtility.ToJson(save));
            }
            void Attach(CitySim s){
                sim=s;earth=EarthField.For(tiles);works=new WorkPlan();heldServices.Clear();
                brush.Clear();frontParcels.Clear();
            }
            int[] waiting=new int[25];
            foreach(int run in jobs!=null?new[]{0,4}:doors==null?new[]{0,4,16}:new[]{0,4,16,5,6}){
                int buy=run==5||run==6?4:run;
                var trial=new DoorTrial();
                using var reader=new StreamReader(new GZipStream(File.OpenRead(path),CompressionMode.Decompress));
                var save=JsonUtility.FromJson<FoundSave26>(reader.ReadToEnd());
                Bay.Generated=new GeneratedMap(save.land);
                var map=Bay.Generated.tiles;
                for(int j=0;j<save.ids.Count;j++)map[save.ids[j]]=save.changed[j];
                using var branch=new CitySim(map,N,save.state);
                Attach(branch);
                using var tube=new MetroNetwork(branch,null,false);metro=tube;
                using var trains=new RailNetwork(branch,null,false);rail=trains;
                var basis=CashBasis.At(wallet);
                wallet.LandRate=5;
                int yard=At26(23,21);
                int plant=At26(12,21),pump=At26(14,21);
                selectedGrid=tiles[plant].group;
                works=new WorkPlan{active=true,power=plant,water=pump,powerOnly=true,waterOnly=true,powerBudget=20,waterBudget=20};
                int balance=wallet.Money;
                var quote=SurveyWorks();
                Verify26(quote.error==null&&quote.services.Count==2&&quote.price==0&&quote.delay==0&&
                    tiles[plant].serviceCut==0&&wallet.Money==balance,"186 budget "+quote.error);
                foreach(var service in quote.services){
                    Verify26(tiles[service.id].quality==service.model.quality,"186 upgrade");
                    tiles[service.id].serviceCut=service.model.serviceCut;
                }
                sim.Refresh();sim.Repay();
                works=new WorkPlan();
                Verify26(wallet.Debt==0,"Repayment unavailable");
                int cash=wallet.Money,road=0,landArea=0;
                if(buy>0)Construct26(false,false,buy,out road,out landArea);
                int price=cash-wallet.Money,hire=0,streak=0,firstPass=0,occupied=0;
                Debug.Log($"Street26 {layout} buy {buy} price {price} road {road} area {landArea}");
                for(int day=1;day<=720;day++){
                    if(day%30==1)hire+=StreetChecks23.Crew26(branch,yard);
                    branch.Step();
                    Verify26(basis.Unexplained(wallet)==0,"Cash day "+day);
                    if(buy>0&&occupied==0&&wallet.rows[0].now.occupied>0)occupied=day;
                    if(day%30!=0)continue;
                    var m=wallet.MonthlyAccounts[^1];var r=m.opening;
                    Verify26(r.known,"Missing month on "+day+" samples "+r.days);
                    int metres=0;
                    foreach(var row in wallet.rows)for(int k=0;k<row.lots.Length;k++)
                        metres+=FrontageReading.At(tiles,row,k).metres;
                    if(buy==0)waiting[day/30]=metres;
                    int gain=metres-waiting[day/30];
                    streak=gain>0&&r.streak>0?streak+1:0;
                    if(streak>=3&&firstPass==0)firstPass=day;
                    var s=sim.Stats;
                    log.WriteLine($"{layout},{run},{day},{price},{road},{landArea},{occupied},{wallet.Money},{wallet.Debt},{metres},{gain},{s.Population},{s.Employed},{s.Students},{m.bill.roads},{m.bill.land},{m.paid},{m.service},{r.recurring},{tiles[yard].jobs},{hire},{r.outages},{r.missed},{r.growth},{sim.LastWaste.backlog},{r.emergency},{basis.Unexplained(wallet)},{streak},{firstPass}");
                    // Act after logging the settled month, never inside its cash reading.
                    if(jobs!=null&&run==4)MeasureJobs28(jobs,layout,day);
                    if(doors!=null)Measure27(doors,trial,layout,run,day,metres);
                }
            }
        }
        void CheckStroke26(int amount){
            int cash=wallet.Money;
            gridReview=false;rowIndex=0;selectedGrid=PlanGrid(0);
            works=new WorkPlan{crew=1,levy=4,repay=true};
            pinnedLots.Add(RowId(0));
            var original=StreetSnapshot();
            var crewPlan=SurveyWorks();
            QuoteWaste(crewPlan);
            Verify26(crewPlan.yardId>=0&&crewPlan.wasteNeed>0,"187 existing yard");
            if(crewPlan.wasteNow<crewPlan.wasteNeed)
                Verify26(crewPlan.candidates.Count==2&&crewPlan.rounds[1]>crewPlan.rounds[0]&&
                    crewPlan.rounds[2]==crewPlan.wasteNeed,"187 two real workers");
            int oldMoney=wallet.Money;
            works.active=true;works.power=At26(12,21);works.powerOnly=true;works.powerBudget=10;
            orderQuote=SurveyWorks();MeasureUtilities();
            Verify26(orderQuote.error==null&&orderQuote.price==0&&wallet.Money==oldMoney,"186 no-cost preview");
            int minimum=utilityFit[0].Minimum(orderQuote.services[0].model,0);
            var low=ProjectStreet(orderQuote);
            Debug.Log($"Street26 low power fit {minimum} first {low.blocked} yard {crewPlan.yardId} applicants {crewPlan.candidates.Count} rounds {string.Join("/",crewPlan.rounds)} reach gaps {crewPlan.unreachable.Count}");
            original();orderQuote=new WorkOrder();
            includeStroke=false;
            for(int j=4;j<16;j++)stageStroke.Add(RowId(j));
            var four=CompareSelection(true);
            Verify26(!four.unavailable&&four.capital<amount&&reviewTiles.Count==16,"184 four titles");
            MoveTitles(false);stageStroke.Clear();
            foreach(var h in skipped)stageStroke.Add(h.site.address);
            includeStroke=true;
            var restored=CompareSelection(true);
            Verify26(!restored.unavailable&&restored.capital==amount&&reviewTiles.Count==4,"184 restore all");
            works.levy=9;works.repay=false;works.crew=2;
            var alternate=StreetSnapshot();
            original();
            Verify26(reviewTiles.Count==16&&works.levy==4&&works.repay&&works.crew==1&&pinnedLots.Count==1,"188 A");
            alternate();
            Verify26(reviewTiles.Count==4&&works.levy==9&&!works.repay&&works.crew==2,"188 B");
            original();
            stageStroke.Clear();stageStroke.Add(RowId(7));includeStroke=false;
            var less=CompareSelection(true);
            Verify26(!less.unavailable&&less.capital==amount-Catalog.Price(reviewTiles[7])&&wallet.Money==cash,"184 one title");
            Debug.Log($"Street26 drag 4/16/15 {four.capital}/{restored.capital}/{less.capital} first {four.revenue.blocked}/{restored.revenue.blocked}/{less.revenue.blocked}");
            pinnedLots.Clear();stageStroke.Clear();works=new WorkPlan();
        }
        void Construct26(bool first,bool homes,int count,out int road,out int area){
            void Pay(int amount){
                Verify26(wallet.Money>=amount,$"Need {amount}, have {wallet.Money}");
                wallet.Money-=amount;wallet.editSpend+=amount;sim.Refresh();
            }
            var row=new Edit();
            void Place(int x,int z,Kind kind){
                var size=Footprint.DefaultSize(kind,1);
                var box=new Footprint(220+x,220+z,size.x,size.y);
                string error=CheckSite(box);Verify26(error==null,kind+" "+error);
                int id=box.Address;
                var t=box.SizeTile(new Tile{kind=kind,design=1},id);
                if(!Zoned(kind))t.level=1;
                t=DistrictPlan.Apply(t,tiles[id].district,id);
                if(!Zoned(kind))t.build=Catalog.Duration(t);
                box.Place(tiles,id,t);
                if(!Zoned(kind))Pay(Catalog.Price(t));
                else{row.ids.Add(id);row.price+=Catalog.Price(t);}
            }
            int before=wallet.Money;
            var path=new List<int>();
            int a=At26(11,28),b=At26(31,30);
            if(first)for(int x=11;x<=30;x++)path.Add(At26(x,20));
            else for(int z=21;z<28;z++)path.Add(At26(11,z));
            void Street(bool arc){
                tool=arc?CurveTool:1;problem=null;
                firstPoint=bend=path[0];hover=path[^1];
                brush.Clear();brush.AddRange(path);
                roadStroke.Clear();roadStroke.AddRange(path);
                MeasureRoadOrder();Verify26(problem==null&&price>0,"Road "+problem);
                if(arc)Curves.Apply(tiles,path,a,a,b);
                foreach(int id in path){
                    ref var t=ref tiles[id];
                    if(!arc){
                        string issue=CheckSite(new Footprint(id%N,id/N,1,1));Verify26(issue==null,issue);
                        t=Choice();
                    }
                    SetRoadLength(ref t,id);t.build=Catalog.Duration(t);
                }
                Pay(price);brush.Clear();roadStroke.Clear();firstPoint=bend=hover=-1;tool=0;
            }
            Street(false);
            if(!first){
                path.Clear();Verify26(Curves.Plan(tiles,a,a,b,path,out string reason),reason);
                Street(true);
            }
            road=before-wallet.Money;
            if(first){
                Place(12,21,Kind.Power);Place(14,21,Kind.Water);Place(15,21,Kind.School);
                // Redraw a two-cell yard down to the one-cell purchase before committing.
                selectedGrid=sim.SiteGroup(new Footprint(243,241,1,1));works.waste=At26(23,21);
                works.yardSize=2;var draft=SurveyWorks();
                works.yardSize=1;var final=SurveyWorks();
                Verify26(draft.error==null&&final.error==null&&draft.price>final.price,"Redraw "+draft.error+" "+final.error);
                Place(23,21,Kind.Waste);
            }
            area=0;
            var sites=new List<CurveParcel>();
            for(int k=0;k<count;k++){
                Kind use=(k%8) switch{0=>Kind.Shops,3=>Kind.Industry,7=>Kind.Offices,_=>Kind.Homes};
                if(homes&&k>=8)use=Kind.Homes;
                if(first){Place(15+k%8*2+k/8,k<8?19:21,use);area+=Size*Size;continue;}
                var f=new Curves.Front(default,k<8?Vector3.back:Vector3.forward,a);
                var run=new Curves.FrontRun(tiles,f,f,1);
                float left=58+30*(k%8);
                var p=run.Slice(tiles,left,left+(k==0?19:22),1800);
                Verify26(p!=null,"Bend corner "+k);
                string error=AllocateParcel(p,ParcelBook.For(tiles));Verify26(error==null,k+" "+error);
                var t=p.DistrictModel(tiles,new Tile{kind=use,design=1});
                Verify26(p.FitsPlan(t.wings)&&PolicyIssue(p.address,p,t,p.street,p.fit.yaw)==null,"Plan "+k);
                sites.Add(p);reviewSites.Add(p);reviewTiles.Add(t);
                frontParcels.Add(p);brush.Add(p.address);
                row.ids.Add(p.address);row.price+=Catalog.Price(t);area+=p.fit.area;
            }
            if(!first){
                brush.Clear();frontParcels.Clear();
                if(count==16)CheckStroke26(row.price);
                foreach(var p in sites){
                    tiles[p.address]=reviewTiles[row.ids.IndexOf(p.address)];
                    ParcelBook.For(tiles).Add(tiles,p);
                }
                reviewSites.Clear();reviewTiles.Clear();
            }
            TrackBlock(row);Pay(row.price);
            Verify26(Footprint.ValidMap(tiles),"Invalid footprint");
        }
    }
}
#endif
