#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        internal static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException(detail);
            Debug.Log("Street23 PASS "+detail);
        }
        [Serializable] sealed class Decision {
            public int side;
            public Tile[] tiles;
            public CityState state;
        }
        const int Side=64;
        static int Lot(int x,int y)=>y*Side+x;

        // Small, flat Edit Mode fixture. Charge all works at catalogue prices.
        // No occupants, firms or completed buildings are seeded.
        static int Purchase(CitySim sim,int y,int count,bool residential=false,int yardX=14,bool infill=false){
            var s=sim.State;var tiles=sim.Tiles;
            var row=new BlockSale{day=s.Day,number=++s.rowNumber,kind=Kind.Homes,tracked=true,
                lots=new int[count],uses=new Kind[count],fees=new int[count],saleDays=new int[count],
                changes=new ListingChange[count]};
            int cost=0;
            void Buy(int x,int z,Kind kind){
                int id=Lot(x,z);
                if(tiles[id].kind!=Kind.Empty)throw new InvalidOperationException("Duplicate order");
                var t=new Tile{kind=kind,design=kind==Kind.Road?0:1};
                if(!Grid.Zoned(kind)){t.level=1;t.build=Catalog.Duration(t);}
                cost+=Catalog.Price(t);tiles[id]=t;
            }
            if(!infill&&y==20){
                Buy(12,y+1,Kind.Power);Buy(13,y+1,Kind.Water);
                Buy(yardX,y+1,Kind.Waste);Buy(15,y+1,Kind.School);
            }else if(!infill)for(int z=21;z<y;z++)Buy(11,z,Kind.Road);
            if(!infill)for(int x=11;x<=30;x++)Buy(x,y,Kind.Road);
            for(int k=0;k<count;k++){
                int x=15+k%8*2,z=y+(k<8?-1:1);
                if(k>=8||infill)x++;
                Kind use=(k%8) switch{0=>Kind.Shops,3=>Kind.Industry,7=>Kind.Offices,_=>Kind.Homes};
                if(residential&&k>=8)use=Kind.Homes;
                Buy(x,z,use);
                row.lots[k]=Lot(x,z);row.uses[k]=use;
                var t=tiles[row.lots[k]];
                row.cost+=Catalog.Price(t);
                row.changes[k]=new ListingChange{title=k,permit=Permit.Review,capacity=CitySim.OpeningSize(t)};
            }
            int left=row.cost/4;
            for(int k=0;k<count;k++){
                int fee=Math.Min(left,Math.Max(1,Catalog.Price(tiles[row.lots[k]])/4));
                left-=fee;row.fees[k]=fee==0?-2:fee;
            }
            if(cost>s.Money)throw new InvalidOperationException($"Unaffordable {cost} with {s.Money}");
            row.basis=CashBasis.At(s);
            var rows=new System.Collections.Generic.List<BlockSale>(s.rows??Array.Empty<BlockSale>()){row};
            s.rows=rows.ToArray();s.Money-=cost;s.editSpend+=cost;
            sim.Refresh();
            return cost;
        }
        public static void Trial(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
            Run();
            Compare(false);
            Compare(true);
        }
        static void Compare(bool residential,string test=null,System.IO.StreamWriter results=null){
            int yardX=test=="location"||test=="locationHire"?23:14;
            string layout=residential?"homes":"mixed";
            using var first=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
            int setup=Purchase(first,20,16,residential,yardX);
            first.CheckLocalQuote(Lot(17,19));
            for(int day=0;day<90;day++)first.Step();
            var start=first.CaptureState();
            string save=JsonUtility.ToJson(new Decision{side=Side,tiles=first.Tiles,state=start});
            string folder=Environment.GetEnvironmentVariable("TIDEHAVEN_TEST_RESULTS");
            if(test==null&&!string.IsNullOrEmpty(folder)){
                using var file=System.IO.File.Create(System.IO.Path.Combine(folder,layout+"-90.json.gz"));
                using var zip=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Compress);
                using var writer=new System.IO.StreamWriter(zip);
                writer.Write(save);
            }
            var loaded=JsonUtility.FromJson<Decision>(save).state;
            var entries=loaded.rows[0].changes;
            var original=start.rows[0];
            Check(entries.Length==original.changes.Length&&Array.TrueForAll(entries,c=>Array.IndexOf(original.changes,c)>=0),
                "164 "+layout+" dates and events survive reload");
            if(!residential&&test==null)Check(Array.Exists(entries,c=>c.step==TitleEvent.Occupied&&original.Use(c.title)==Kind.Homes)&&
                Array.Exists(entries,c=>c.step==TitleEvent.Occupied&&original.Use(c.title)==Kind.Shops),"164 mixed home and shop occupied");
            foreach(var kind in new[]{Kind.Homes,Kind.Shops}){
                int count=Array.FindAll(entries,c=>c.step==TitleEvent.Occupied&&original.Use(c.title)==kind).Length;
                Debug.Log($"Street23 {layout} {kind} first occupants by day 90 on {count} titles");
            }
            Check(loaded.MonthlyAccounts[^1].settled.day==90,"165 close history survives reload");
            Debug.Log($"Street23 {layout} baseline cost {setup}, day {start.Day}, cash {start.Money}, debt {start.Debt}, people {first.Stats.Population}, households {first.Market.Households}");
            if(!residential){
                const string header="layout,choice,age,price,front1,front2,homes1,homes2,filled1,filled2,newHouseholds,netFilled,cityEmployed,switchedJobsTo2,relocatedTo2,arrivalsTo2,bornAfterDecision2,customers1,customers2,pupils,unserved,wasteMissed,yardStaff,staffLimit,yardCapacity,wasteServed,lowCash,emergency,operations,debtPaid,property,cash,debt,sales,housing,other,positiveStreak,residual";
                if(test==null)Debug.Log("Street23 CSV "+header);
                else if(test=="control")results.WriteLine("test,"+header+",backlog,roads,services,policies,income,expenses,missed1,missed2,retained,school,yard,water,power");
            }
            foreach(int n in new[]{0,16,4}){
                var branch=JsonUtility.FromJson<Decision>(save);
                using var city=new CitySim(branch.tiles,branch.side,branch.state);
                var s=city.State;var basis=CashBasis.At(s);
                int yardId=Lot(yardX,21);
                int price=test==null?0:Intervene(city,test,yardId);
                price+=n==0?0:Purchase(city,test=="short"?24:28,n);
                int low=s.Money,emergency=0,streak=0,best=0;
                long tax=basis.sources.property,property=0;
                bool clean=true;
                var previous=new System.Collections.Generic.Dictionary<int,int>();
                foreach(var person in start.Citizens??Array.Empty<CitizenRecord>())previous[person.Id]=person.Work;
                for(int day=1;day<=720;day++){
                    city.Step();
                    if(s.Day!=start.Day+day)throw new InvalidOperationException("City stopped "+s.Day);
                    if(test!=null)Balance(city);
                    low=Math.Min(low,s.Money);emergency+=city.EmergencyLoan;
                    int missed=0;
                    foreach(var row in s.rows)foreach(int id in row.lots){
                        var lot=city.Tiles[id];
                        if(lot.level>0&&lot.build==0)missed+=Math.Max(0,Catalog.ServiceDemand(lot,Kind.Waste)-lot.coverage.x);
                    }
                    if(city.EmergencyLoan>0||city.Stats.Unserved>0||missed>0)clean=false;
                    if(day%30!=0)continue;
                    var month=s.MonthlyAccounts[^1];
                    property=month.settled.sources.property-tax;tax=month.settled.sources.property;
                    streak=month.Recurring(property)>0&&clean?streak+1:0;
                    clean=true;
                    best=Math.Max(best,streak);
                    if(day!=30&&day!=90&&day!=360&&day!=720)continue;
                    var a=s.rows[0];var b=n==0?default:s.rows[1];
                    int moved=0,arrived=0,born=0,switched=0;
                    foreach(var person in city.CaptureState().Citizens??Array.Empty<CitizenRecord>()){
                        if(n==0)continue;
                        bool resident=previous.TryGetValue(person.Id,out int job);
                        if(resident&&Array.IndexOf(a.lots,job)>=0&&Array.IndexOf(b.lots,person.Work)>=0)switched++;
                        if(Array.IndexOf(b.lots,person.Home)<0)continue;
                        if(resident)moved++;
                        else if(person.BirthDay>start.Day)born++;
                        else arrived++;
                    }
                    int Customers(BlockSale row){
                        int sum=0;
                        foreach(int id in row.lots)if(city.Tiles[id].kind==Kind.Shops)sum+=city.Report(id).Today.Customers;
                        return sum;
                    }
                    var yard=city.Tiles[yardId];
                    var cash=CashBasis.At(s);
                    long gap=basis.Unexplained(s);
                    string rowData=$"{layout},{n},{day},{price},{a.now.occupied*16},{b.now.occupied*16},{a.families.current?.Length??0},{b.families.current?.Length??0},{a.now.jobs},{b.now.jobs},{city.Market.Households-first.Market.Households},{a.now.jobs+b.now.jobs-start.rows[0].now.jobs},{city.Stats.Employed},{switched},{moved},{arrived},{born},{Customers(a)},{(n==0?0:Customers(b))},{city.Stats.Students},{city.Stats.Unserved},{missed},{yard.jobs},{Catalog.JobCapacity(yard)},{Catalog.ReadyCapacity(yard)},{yard.coverage.x},{low},{emergency},{month.paid},{month.service},{property},{s.Money},{s.Debt},{cash.sales-basis.sales},{cash.housing-basis.housing},{cash.other-basis.other},{best},{gap}";
                    if(test==null)Debug.Log("Street23 CSV "+rowData);
                    else{
                        int services=0;
                        for(int k=0;k<city.BuildingCount;k++){
                            var lot=city.Tiles[city.BuildingId(k)];
                            if(Catalog.Civic(lot))services+=Catalog.Upkeep(lot);
                        }
                        int retained=0;
                        foreach(var person in city.CaptureState().Citizens??Array.Empty<CitizenRecord>())
                            if(previous.ContainsKey(person.Id))retained++;
                        int Bill(int x)=>Catalog.Upkeep(city.Tiles[Lot(x,21)]);
                        results.WriteLine($"{test},{rowData},{city.LastWaste.backlog},{city.MonthlyRoadCost},{services},{city.Stats.Policies},{city.Stats.Income},{city.Stats.Expenses-s.DebtService},{city.StreetMisses(a)},{city.StreetMisses(b)},{retained},{Bill(15)},{Bill(yardX)},{Bill(13)},{Bill(12)}");
                    }
                    if(gap!=0)throw new InvalidOperationException("Unexplained cash "+gap);
                }
            }
        }
        public static void Run(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
            var b=new Builders{Rate=400,Credit=1000000};
            var home=new Tile{kind=Kind.Homes};
            var slow=new ZoneEconomy{Idle=6000};
            Check(CitySim.GrantQuote(b,home,50,default,default,default).Contains("128%"),"159 normal market");
            Check(CitySim.GrantQuote(b,home,50,slow,default,default).Contains("falls short")&&b.Aid==0&&
                b.Ask(home,50,slow,default,default,out int earns)==Permit.Costs&&earns==89,"159 local vacancy cap");
            b.Credit=0;
            Check(CitySim.GrantQuote(b,home,50,default,default,default).Contains("credit needed"),"159 credit");
            b.Aid=10;
            b.Ask(home,50,slow,default,default,out int max);
            Check(max==97,"159 maximum aid remains short");
            var close=new CityMonth{day=750,paid=-226,service=708,sales=2000};
            Check(close.Recurring(0)==-934&&close.Recurring(10)==-924,"165 sale excluded from recurring result");
            var legacy=JsonUtility.FromJson<ListingChange>("{\"age\":14,\"title\":2}");
            Check(legacy.step==TitleEvent.Bid&&legacy.age==14,"164 legacy title record");
            Mayor.CheckDraft23();
            ServiceAccessChecks.Vehicles();
            Check(true,"163 truck coverage follows vehicle access");
            ZoneGrowthChecks.Run();
            Check(true,"162 connected and disconnected job markets, transit, reload");
        }
    }
    public sealed partial class CitySim {
        internal void CheckLocalQuote(int id){
            int group=Tiles[id].group;
            int z=ZoneNear(id,group);
            StreetChecks23.Check(z>=0,"159 selected address has a local market");
            var normal=economies[z];var prior=propertyQuotes[id];
            var before=CashBasis.At(State);long credit=Book.Lendable;
            int rate=State.HousingRate;
            try{
                State.HousingRate=400;
                economies[z]=new ZoneEconomy{Idle=6000};
                StreetChecks23.Check(HousingBidTest(id,Tiles[id],group,50).Contains("falls short"),"159 local grant quote");
                propertyQuotes[id]=new PropertyQuote{Frozen=true};
                StreetChecks23.Check(HousingBidTest(id,Tiles[id],group,50).Contains("freeze")&&
                    before.cash==State.Money&&Book.Lendable==credit,"159 freeze and unchanged credit");
            }finally{propertyQuotes[id]=prior;economies[z]=normal;State.HousingRate=rate;}
            var snapshot=State.rows;
            int count=snapshot[0].changes.Length;
            try{
                RecordDecision(-1L-id,false);RecordDecision(-1L-id,true);
                var log=State.rows[0].changes;
                StreetChecks23.Check(log[^2].step==TitleEvent.Refused&&log[^1].step==TitleEvent.Approved&&
                    snapshot[0].changes.Length==count,"164 refusal and revision preserve previous snapshot");
            }finally{State.rows=snapshot;}
            int repay=Repay();
            try{
                StreetChecks23.Check(repay>0&&before.Unexplained(State)==0&&before.operations==State.paidOperations&&
                    before.debt-State.Debt==repay,"165 early repayment affects financing only");
            }finally{State.Money=before.cash;State.Debt=before.debt;}
        }
    }
    public sealed partial class Mayor {
        internal static void CheckDraft23(){
            var host=new GameObject("Street data checks");
            host.SetActive(false);
            try{host.AddComponent<Mayor>().CheckDraftData();}
            finally{UnityEngine.Object.DestroyImmediate(host);}
        }
        void CheckDraftData(){
            StreetChecks23.Check(PreviewFor(Permit.Ready,false)==PreviewForm.Building&&
                PreviewFor(Permit.Review,false)==PreviewForm.Dots&&PreviewFor(Permit.Costs,false)==PreviewForm.Outline&&
                PreviewFor(Permit.Ready,false,true)==PreviewForm.Outline&&PreviewFor(Permit.Costs,true)==PreviewForm.Building,
                "160 ready, review, blocked, deferred and full plan");
            gridReview=true;
            for(int x=0;x<8;x++){
                reviewSites.Add(null);reviewBoxes.Add(new Footprint(50+x,59,1,1));
                reviewTiles.Add(new Tile{kind=x==7?Kind.Shops:Kind.Homes});
                if(x%2==0||x==7)stageStroke.Add(RowId(x));
            }
            pinnedLots.Add(RowId(7));
            var restore=StreetSnapshot();
            MoveTitles(false);
            StreetChecks23.Check(reviewSites.Count==4&&skipped.Count==4&&reviewTiles[3].kind==Kind.Shops,"161 three homes and pinned shop");
            stageStroke.Add(skipped[0].box.Address);
            MoveTitles(true);
            StreetChecks23.Check(reviewSites.Count==5&&skipped.Count==3,"161 recover one title");
            restore();
            StreetChecks23.Check(reviewSites.Count==8&&skipped.Count==0&&RowId(7)==Grid.Index(57,59),"161 undo stroke");
            reviewSites.Clear();reviewBoxes.Clear();reviewTiles.Clear();pinnedLots.Clear();gridReview=false;
            var map=new Tile[Grid.Count];
            for(int x=43;x<=65;x++)map[Grid.Index(x,58)]=new Tile{kind=Kind.Road,level=1};
            using var city=new CitySim(map,Grid.N,CityState.Founded());
            sim=city;earth=EarthField.For(map);
            var p=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,54,54,Grid.Index(51,58));
            p.streetLot=false;p.painted=true;p.ring[3].x+=700;
            StreetChecks23.Check(p.SurveyShape()==null&&p.PrepareBrush()&&Curves.AttachShape(tiles,p),"163 tapered yard");
            p.Assign(Grid.Index(51,60));
            var model=FreePlan(p,new Tile{kind=Kind.Waste,level=1,design=1});
            selectedGrid=ServiceGroup(model,Footprint.At(p.address,model));
            heldServices[Kind.Waste]=(p,model);works.custom.Add(Kind.Waste);works.waste=p.address;
            var order=SurveyWorks();
            StreetChecks23.Check(order.error==null&&order.shapes.Count==1&&order.price==Catalog.Price(model)&&wallet.Money==10000,"163 held quote "+order.error);
            gridReview=true;works.active=true;
            int expected=order.price;
            for(int i=0;i<4;i++){
                var box=new Footprint(54+2*i,59,1,1);
                reviewSites.Add(null);reviewBoxes.Add(box);pinnedLots.Add(box.Address);
                var t=new Tile{kind=Kind.Homes,design=1};reviewTiles.Add(t);
                expected+=Catalog.Price(t);
            }
            var total=CompareSelection();
            StreetChecks23.Check(!total.unavailable&&total.capital==expected&&reviewTiles.Count==4&&skipped.Count==0,"171–172 four pinned titles, shared yard charged once");
            CheckPlans25(order.price,total.revenue);
            pinnedLots.Clear();rowIndex=0;
            var small=CompareSelection();
            StreetChecks23.Check(!small.unavailable&&small.capital==order.price+Catalog.Price(reviewTiles[0])&&reviewTiles.Count==4&&skipped.Count==0&&rowIndex==0,"172 smaller quote restores draft");
            map[p.street].design=Catalog.Pedestrian;
            StreetChecks23.Check(SurveyWorks().error=="Waste trucks need road access","163 reject pedestrian entrance");
            sim=null;
        }
    }
}
#endif
