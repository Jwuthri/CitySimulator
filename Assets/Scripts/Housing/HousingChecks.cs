#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Haven
{
    public sealed partial class CitySim
    {
        public static void CheckHousingBook(){
            HousingBook.Proof=true;
            try{HousingBook.Verify();}
            finally{HousingBook.Proof=false;}
        }
        // Five weeks of the starter cities, with every day audited. The housing
        // flight in the player covers the large surveyed cities.
        public static void CheckHousingCities(){
            HousingBook.Proof=true;
            var failed=new List<string>();
            var args=Environment.GetCommandLineArgs();
            int only=Array.IndexOf(args,"-housingWorld");
            foreach(int world in only>=0?new[]{int.Parse(args[only+1])}:new[]{0,1,2,3,4}){
                var region=RealRegion.Current;int oldWorld=Bay.World;bool delta=Bay.Delta;var generated=Bay.Generated;
                try{
                    RealRegion.Current=world>=5?new RealRegion(world):null;
                    Bay.Generated=null;Bay.World=world;Bay.Delta=false;
                    using var city=new CitySim(Bay.Generate(true),512,null);
                    var clock=Stopwatch.StartNew();
                    for(int d=0;d<36;d++)city.Step();
                    UnityEngine.Debug.Log($"Housing city {world} passed in {clock.ElapsedMilliseconds} ms. {city.Homes.Survey()}");
                }catch(Exception e){failed.Add(world+": "+e.Message);UnityEngine.Debug.Log($"Housing city {world} failed. {e}");}
                finally{RealRegion.Current=region;Bay.World=oldWorld;Bay.Delta=delta;Bay.Generated=generated;}
            }
            HousingBook.Proof=false;
            if(failed.Count>0)throw new InvalidOperationException("Housing check failed in cities "+string.Join("; ",failed));
        }
    }

    // Money and titles must reconcile after every step. With Proof on, the book
    // itself throws when a dollar appears, disappears or changes hands twice.
    internal sealed partial class HousingBook
    {
        static void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException("Housing book check failed. "+label);
        }
        static CityState Copy(CitySim city)=>JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
        const int Size=32;
        static int Lot(int x,int y)=>x+Size*y;
        static Tile[] Town(int homes,out CitizenRecord[] people){
            var map=new Tile[Size*Size];
            var list=new List<CitizenRecord>();
            for(int street=4;street<=20;street+=4){
                for(int x=1;x<=28;x++)map[Lot(x,street)].kind=Kind.Road;
                map[Lot(2,street+1)].kind=Kind.Power;map[Lot(3,street+1)].kind=Kind.Water;
                map[Lot(4,street+1)].kind=Kind.School;map[Lot(5,street+1)].kind=Kind.Clinic;
                for(int x=6;x<28;x++){
                    bool work=x%3==0;
                    int lot=Lot(x,street+1);
                    int design=street==4?1:street==8?3:2,tier=1+x/2%3;
                    map[lot]=work?new Tile{kind=x%2==0?Kind.Shops:Kind.Offices,level=5,design=x%2,mapped=true}:
                        new Tile{kind=Kind.Homes,design=design,income=tier,level=3,mapped=true};
                    if(work||homes--<=0)continue;
                    int n=Math.Max(1,Catalog.Capacity(map[lot])*3/4);
                    map[lot].people=n;
                    for(int k=0;k<n;k++)list.Add(new CitizenRecord{Id=list.Count+1,Home=lot,Work=-1,Health=92,Leisure=85,
                        BirthDay=-(24+(list.Count*7)%22)*360});
                }
            }
            for(int x=1;x<=20;x++)for(int y=4;y<=20;y++)if(x==1)map[Lot(x,y)].kind=Kind.Road;
            people=list.ToArray();return map;
        }

        internal static void Verify(){
            var clock=Stopwatch.StartNew();
            long last=0;
            foreach(var part in new Action[]{Credit,Deals,CheckRentAndResale,Hardship,Response,Living}){
                part();
                UnityEngine.Debug.Log($"Housing {part.Method.Name} took {clock.ElapsedMilliseconds-last} ms");last=clock.ElapsedMilliseconds;
            }
        }

        // Lending rules, bank by bank.
        static void Credit(){
            var map=Town(8,out var people);
            using var city=new CitySim(map,Size,new CityState{Day=3,Citizens=people});
            var book=city.Book;
            var h=new Household{Id=7,Lead=7,Members=2,Income=7000,Essentials=1500,Savings=60000,Credit=80};
            var good=h;
            Check(book.Finance(ref good,200000,200000)&&good.Down>=20000&&good.Down<60000&&good.Loan!=0,"approve a sound buyer");
            Check(CitySim.ApplyTerms(ref good,HousingChoice.Purchase,default,default,false,out _)&&good.Owner&&
                good.Debt+good.Down==200000&&good.Savings+good.Down==60000,"purchase identity");
            var poor=h;poor.Credit=22;
            Check(!book.Finance(ref poor,200000,200000)&&poor.Savings==60000,"reject a poor credit history");
            var thin=h;thin.Income=3000;
            Check(!book.Finance(ref thin,400000,400000),"reject on debt to income");
            var low=h;
            Check(book.Finance(ref low,200000,160000)&&low.Down==56000&&low.Down>good.Down,"a low appraisal needs a larger deposit");
            low=h;Check(!book.Finance(ref low,200000,150000)&&low.Savings==60000,"reject when the appraisal gap exceeds savings");
            int before=book.MaxPrice(h,int.MaxValue);
            Check(before>200000&&before<2000000,"purchasing power");
            city.State.HousingRate=750;
            int dear=book.MaxPrice(h,int.MaxValue);
            Check(dear<before*95L/100,"higher rates cut purchasing power");
            city.State.HousingRate=0;
            city.State.HousingRules.firstBuyerAid=5;h.FirstHome=true;h.Savings=16000;
            var aided=h;var unaided=h;unaided.FirstHome=false;
            Check(book.MaxPrice(aided,int.MaxValue)>book.MaxPrice(unaided,int.MaxValue),"first purchase help");
            city.State.HousingRules=default;
            Check(HousingMarket.MarketSignal(100,3,40,4,0)>HousingMarket.MarketSignal(100,30,40,4,0),"extra supply cools prices");
            UnityEngine.Debug.Log($"Housing credit checks passed. Buyer limit {before} at 4.8%, {dear} at 7.5%.");
        }

        // Single transactions, with every party's balance.
        static void Deals(){
            var map=Town(30,out var people);
            using var city=new CitySim(map,Size,new CityState{Day=3,Citizens=people});
            var book=city.Book;var market=city.Homes;
            // One building, many owners.
            long tower=0;int most=0;
            foreach(long address in market.Addresses(0)){
                book.Occupancy(address,out int units);
                var owners=new HashSet<int>();
                for(int u=0;u<units;u++)owners.Add(book.Owner(Flat.Key(address,u)));
                if(owners.Count>most){most=owners.Count;tower=address;}
            }
            Check(most>=4,"distinct owners in one building "+most);
            // Two neighbours change hands on the same day.
            book.Occupancy(tower,out int flats);
            var picks=new List<int>();
            for(int u=0;u<flats&&picks.Count<2;u++){
                int i=book.occupants[u];
                if(i>=0&&!market.At(i).Owner&&market.At(i).ExtraUnits==0)picks.Add(i);
            }
            Check(picks.Count==2,"two rented neighbours");
            int person=market.At(picks[0]).Lead;
            foreach(int i in picks){
                var h=market.At(i);
                long flat=Flat.Key(tower,h.Unit-1),before=book.Open();
                int trades=book.deeds.Count;
                // Use the same settlement path as investors, including private seller credits.
                book.Sell(flat,h.Price,Institutions,default,3);
                book.Prove(before,"Sale of one flat");
                Check(book.Landlord(flat)==Institutions&&book.deeds.Count==trades+1&&market.At(i).Lead==h.Lead,"tenant stays after a sale");
            }
            // A resident investor dies. Two heirs share the homes.
            long a=Flat.Key(tower,market.At(picks[0]).Unit-1),b=Flat.Key(tower,market.At(picks[1]).Unit-1);
            int first=market.At(3).Lead,second=market.At(4).Lead;
            book.SetTitle(a,new Title{owner=99999999});book.SetTitle(b,new Title{owner=99999999});
            book.heirs[99999999]=(first,second);
            book.Bequeath(99999999,3);
            var pair=new HashSet<int>{book.Landlord(a),book.Landlord(b)};
            Check(pair.Contains(first)&&pair.Contains(second)&&book.Holdings(99999999).Count==0,"inheritance of several homes");
            Check(book.deeds[book.LastDeed(a)].kind==DeedKind.Inheritance&&book.deeds[book.deeds[book.LastDeed(a)].prior].kind==DeedKind.Investment,"ownership history");
            // Renovation raises the condition and pays a named builder.
            int worn=Flat.Condition(a,book.RenovatedDay(a),3);
            long start=book.Open();
            book.Renovate(a,1,market.At(picks[0]).Price,Institutions,1000000,3,false);
            Check(book.works.Count==1,"renovation started");
            book.Prove(start,"Renovation");
            book.Works(400);
            Check(book.works.Count==0&&Flat.Condition(a,book.RenovatedDay(a),400)>=Math.Max(99,worn),"renovated flat");
            // Reload keeps every title.
            var save=Copy(city);
            using var again=new CitySim((Tile[])city.Tiles.Clone(),Size,save);
            Check(again.Book.titles.Count==book.titles.Count&&again.Book.Landlord(a)==book.Landlord(a)&&
                again.Book.deeds.Count==book.deeds.Count&&again.Book.Worth()==book.Worth(),
                $"titles survive a reload. Titles {book.titles.Count}/{again.Book.titles.Count}, owner {book.Landlord(a)}/{again.Book.Landlord(a)}, "+
                $"deeds {book.deeds.Count}/{again.Book.deeds.Count}, worth {book.Worth()}/{again.Book.Worth()}, credits {book.credits.Count}/{again.Book.credits.Count}");
            UnityEngine.Debug.Log($"Housing deal checks passed. {most} owners in one building, {book.deeds.Count} deeds.");
        }

        // Rent, arrears, eviction, foreclosure and resale across month ends.
        static void CheckRentAndResale(){
            var map=Town(40,out var people);
            using var draft=new CitySim(map,Size,new CityState{Day=5,Citizens=people});
            var save=Copy(draft);
            int owner=-1,tenant=-1;
            for(int i=0;i<save.Accounts.Length;i++){
                if(save.Accounts[i].Tenure==1&&owner<0&&save.Accounts[i].Debt>0&&
                   draft.Book.Holdings(save.Accounts[i].Lead).Count==0)owner=i;
                if(save.Accounts[i].Tenure==0&&tenant<0)tenant=i;
            }
            Check(owner>=0&&tenant>=0,"one owner and one tenant");
            // Ensure the next payment exceeds even the gross earnings of this
            // seed, including anyone who moves in or changes jobs meanwhile.
            save.Accounts[owner].Savings=0;save.Accounts[owner].Missed(5);
            var borrower=draft.Homes.At(draft.Homes.Locate(save.Accounts[owner].Lead));
            int flood=Math.Max(save.Accounts[owner].Debt*2,(int)Math.Ceiling(Math.Max(15000,borrower.Income*2)/Loan.Factor(save.Accounts[owner].Loan)));
            save.HousingBanks[Loan.Bank(save.Accounts[owner].Loan)].loans+=flood-save.Accounts[owner].Debt;
            save.Accounts[owner].Debt=flood;save.Accounts[owner].Mortgage=Loan.Payment(flood,save.Accounts[owner].Loan);
            save.Accounts[owner].Loan=Loan.Restructure(save.Accounts[owner].Loan);
            using var city=new CitySim((Tile[])draft.Tiles.Clone(),Size,save);
            var book=city.Book;
            int id=save.Accounts[owner].Lead;
            long flat=city.Homes.FlatOf(id);
            for(int i=0;i<26;i++)city.Step();
            long rents=0;foreach(var o in book.orgs)rents+=o.rents;
            Check(rents>0,"landlords collect rent");
            int foreclosed=0;foreach(var b in book.banks)foreclosed+=b.foreclosures;
            var pos=city.Homes.Locate(id);
            var after=pos<0?default:city.Homes.At(pos);
            Check(foreclosed>0,$"foreclosure for {id} (slot {pos}, missed {after.Missed}, debt {after.Debt}, income {after.Income}, balance {after.Balance}, savings {after.Savings})");
            bool deed=false,resold=false;
            foreach(var d in book.deeds)deed|=d.flat==flat&&d.kind==DeedKind.Foreclosure;
            Check(deed,"the bank takes title");
            var log=new System.Text.StringBuilder();
            for(int i=0;i<200&&!resold;i++){
                city.Step();
                foreach(var d in book.deeds)resold|=d.flat==flat&&IsBank(d.seller);
                if(city.State.Day%30==0 && book.titles.TryGetValue(flat,out var heldTitle)){
                    var quote=city.Homes.QuoteAt(Flat.Address(flat));
                    log.Append($" month {city.State.Day/30} held since {heldTitle.since}, busy {city.Homes.BusyFlat(flat)}, closed {book.Closed(flat)}, rent {quote.Rent}, price {quote.Price}, rate {book.FixedRate};");
                }
                if(i%9!=0||log.Length>2500)continue;
                int held=0,let=0,ads=0,bids=0;long ask=0;
                foreach(var t in book.titles)if(IsBank(t.Value.owner)){held++;if(book.Occupant(t.Key,out _))let++;}
                foreach(var l in city.State.ParisListings??Array.Empty<ParisListing>())if(IsBank(l.purchase.seller)){ads++;bids+=l.purchase.Count;ask=l.purchase.ask;}
                log.Append($" d{city.State.Day}:{held} held,{let} let,{ads} ads at {ask},{bids} bids;");
            }
            Check(resold,$"the bank sells the home again. Average savings {city.Market.AverageSavings}, income {city.Market.AverageIncome}, jobs {city.Stats.Jobs} for {city.Stats.Population}, units {city.Market.Units}/{city.Market.Households}, moves {city.State.ParisMoveCount}."+log);
            UnityEngine.Debug.Log($"Housing month checks passed. Rent collected {rents}, foreclosures {foreclosed}.");
        }

        // A tenant repays late rent, another loses the home after notice, and
        // owners with dear loans refinance.
        static void Hardship(){
            var map=Town(40,out var people);
            // Start the notice on the eve of settlement. During a full
            // search week the tenant can move and avoid the third missed bill.
            using var draft=new CitySim(map,Size,new CityState{Day=29,Citizens=people});
            var save=Copy(draft);
            int late=0,broke=0,loans=0;
            for(int i=0;i<save.Accounts.Length;i++){
                ref var a=ref save.Accounts[i];
                if(a.Tenure==1&&a.Debt>40000){
                    a.Loan=Loan.Pack(Math.Max(0,Loan.Bank(a.Loan)),900,30,false);a.Mortgage=Loan.Payment(a.Debt,a.Loan);
                    a.Credit=85;a.Savings=60000;loans++;
                }
                if(a.Tenure!=0||a.ExtraUnits>0)continue;
                var h=draft.Homes.At(draft.Homes.Locate(a.Lead));
                if(broke==0&&h.Workers>0){
                    broke=a.Lead;a.Savings=0;a.Deposit=900;
                    // A rent far above the pay. Two bills are already missed.
                    a.Terms=(h.NetIncome*2+3000)<<8|12<<4|2;
                }else if(late==0&&h.Balance>300){late=a.Lead;a.Savings=0;a.Arrears=600;a.Terms=a.Terms&~255|12<<4|1;}
            }
            Check(late>0&&broke>0&&loans>2,"tenants and borrowers");
            using var city=new CitySim((Tile[])draft.Tiles.Clone(),Size,save);
            var book=city.Book;
            for(int i=0;i<100;i++)city.Step();
            int at=city.Homes.Locate(late);
            Check(at>=0&&city.Homes.At(at).Arrears==0,"late rent is repaid from later income");
            Check(city.State.HousingEvictions>0,"eviction after notice");
            Check(city.Homes.HasResident(broke),"an evicted tenant stays in the city");
            for(int i=0;i<100;i++)city.Step();
            int refinanced=0;foreach(var b in book.banks)refinanced+=b.refinanced;
            Check(refinanced>0,"refinancing");
            UnityEngine.Debug.Log($"Housing hardship checks passed. {city.State.HousingEvictions} evictions, {refinanced} of {loans} dear loans refinanced.");
        }

        // The same town three times. Only the loan rate or the number of empty
        // homes differs, so the gap is the market's answer.
        static void Response(){
            const int days=300;
            (double price,double rent,int bought,long lent) Run(int homes,int rate){
                var map=Town(40,out var people);
                var lots=new List<long>();
                for(int i=0;i<map.Length;i++)if(map[i].kind==Kind.Homes){
                    if(map[i].people>0)lots.Add(-1L-i);
                    else if(homes-->0)map[i].level=3;else map[i]=default;
                }
                using var city=new CitySim(map,Size,new CityState{Day=3,Citizens=people});
                for(int d=0;d<days;d++){if(rate>0)city.State.HousingRate=rate;city.Step();}
                double price=0,rent=0;
                foreach(long lot in lots){var q=city.Homes.QuoteAt(lot);price+=q.Price;rent+=q.Rent;}
                long lent=0;foreach(var b in city.Book.banks)lent+=b.lent;
                return (price/lots.Count,rent/lots.Count,city.State.ParisPurchases,lent);
            }
            var normal=Run(2,Loan.Legacy);var dear=Run(2,800);var supply=Run(60,Loan.Legacy);
            string text=$"Price, rent and purchases after {days} days: normal {normal.price:F0}/{normal.rent:F0}/{normal.bought} with {normal.lent} lent, "+
                $"8% loans {dear.price:F0}/{dear.rent:F0}/{dear.bought} with {dear.lent} lent, extra homes {supply.price:F0}/{supply.rent:F0}/{supply.bought}.";
            Check(dear.price<normal.price*.97&&dear.rent/dear.price>normal.rent/normal.price,"higher rates lower prices and lift yields. "+text);
            Check(supply.price<normal.price&&supply.rent<normal.rent,"extra supply cools prices and rents. "+text);
            UnityEngine.Debug.Log("Housing response checks passed. "+text);
        }

        // Name the saved fields that disagree, with the first few entries.
        static string Difference(CitySim a,CitySim b){
            var x=a.CaptureState();var y=b.CaptureState();
            var text=new System.Text.StringBuilder();
            text.Append($"\nWealth {a.Book.Worth()}/{b.Book.Worth()}, deeds {a.Book.deeds.Count}/{b.Book.deeds.Count}, treasury {x.Money}/{y.Money}, market {JsonUtility.ToJson(a.Market)} vs {JsonUtility.ToJson(b.Market)}");
            for(int i=0,n=0;i<Math.Min(a.Homes.Households,b.Homes.Households)&&n<3;i++){
                var l=a.Homes.At(i);var r=b.Homes.At(i);
                if(l.Income==r.Income&&l.Transport==r.Transport&&l.Savings==r.Savings&&l.Price==r.Price&&l.Balance==r.Balance)continue;
                text.Append($"\nHousehold {l.Lead}/{r.Lead} at {l.Home} earnings {l.Income}/{r.Income} cost {l.Transport}/{r.Transport} savings {l.Savings}/{r.Savings} value {l.Price}/{r.Price} balance {l.Balance}/{r.Balance}");n++;
            }
            foreach(var f in typeof(CityState).GetFields()){
                object p=f.GetValue(x),q=f.GetValue(y);
                if(f.Name=="HousingTitles"||p==null&&q==null)continue;
                if(p is Array m&&q is Array n){
                    int shown=0;
                    if(m.Length!=n.Length)text.Append($"\n{f.Name} length {m.Length}/{n.Length}");
                    for(int i=0;i<Math.Min(m.Length,n.Length)&&shown<3;i++){
                        string s=JsonUtility.ToJson(m.GetValue(i)),t=JsonUtility.ToJson(n.GetValue(i));
                        if(s=="{}"){s=m.GetValue(i).ToString();t=n.GetValue(i).ToString();}
                        if(s!=t){shown++;text.Append($"\n{f.Name}[{i}] {s}\n   against {t}");}
                    }
                }else if(!Equals(p,q)&&(f.FieldType.IsPrimitive||f.FieldType==typeof(string)))text.Append($"\n{f.Name} {p}/{q}");
            }
            return text.Length>6000?text.ToString(0,6000):text.ToString();
        }

        // Two years of ordinary life, with a developer, a policy change and a
        // reload in the middle of open contracts.
        static void Living(){
            var map=Town(70,out var people);
            int site=Lot(27,21);
            map[site]=new Tile{kind=Kind.Homes,design=2,income=2,level=2,mapped=true,build=20};
            var city=new CitySim(map,Size,new CityState{Day=2,Citizens=people,Money=5000000});
            CitySim twin=null;
            try{
                int stages=0,peers=0,rivals=0,tours=0,scaffolds=0,planned=0;
                long financed=0;
                var clock=Stopwatch.StartNew();
                for(int day=0;day<720;day++){
                    if(day==240)city.State.HousingRules=new HousingPolicy{propertyTax=6,vacancyTax=20,rentCap=2,transferTax=1,
                        renovationGrant=25,firstBuyerAid=3,publicHomes=20,affordableShare=20};
                    city.Step();
                    scaffolds=Math.Max(scaffolds,HarborView.HomeWorks.Count);
                    foreach(var p in city.Book.projects){
                        financed=Math.Max(financed,p.debt);
                        if(p.Planning(city.State.Day)){planned++;Check(p.paid==0,"no work before the permit");}
                    }
                    foreach(var w in city.Book.works)if(w.stay!=0)
                        Check(!city.Book.Occupant(w.stay,out _)&&city.Book.Closed(w.stay),"a temporary home has no other tenant");
                    for(int i=0;city.TryScheduled(i,out var c,out _);i++)if(c.Viewing&&c.LeisureTrip.Valid){
                        Check(map[c.LeisureTrip.Lot].kind==Kind.Homes&&c.LeisureTrip.Lot!=c.Home,"viewing address");tours++;
                    }
                    var seen=new Dictionary<long,int>();
                    foreach(var a in city.State.ParisListings??Array.Empty<ParisListing>()){
                        long key=a.purchase.seller!=0?a.to:a.from;
                        seen.TryGetValue(key,out int n);seen[key]=n+1;peers=Math.Max(peers,n+1);
                        rivals=Math.Max(rivals,Math.Max(a.purchase.Count,a.sale.Count));
                    }
                    if(day%61!=40&&day!=101&&day!=102&&day!=103&&day!=104)continue;
                    // Reload at a different stage of the bidding every time.
                    stages++;
                    twin?.Dispose();
                    // Loading times every commute against today's traffic, while a
                    // running city keeps older timings. Align those plans, which
                    // are not housing state, so any gap below is a lost record.
                    city.Refresh();
                    twin=new CitySim((Tile[])city.Tiles.Clone(),Size,Copy(city));
                    Check(twin.Book.Worth()==city.Book.Worth(),"cash after reload on day "+day);
                    for(int k=0;k<8&&day<719;k++,day++){
                        city.Step();twin.Step();
                        if(city.Book.Worth()!=twin.Book.Worth()||city.Book.deeds.Count!=twin.Book.deeds.Count||
                            !city.Market.Equals(twin.Market)||city.State.Money!=twin.State.Money)
                            Check(false,$"replay on day {day}, {k+1} days after the reload."+Difference(city,twin));
                    }
                }
                var s=city.State;var book=city.Book;
                var kinds=new int[9];foreach(var d in book.deeds)kinds[(int)d.kind]++;
                Check(peers>=2,"simultaneous sales in one building");
                Check(rivals>=2,"competing buyers");
                Check(tours>0,"buyers walk to viewings");
                Check(planned>0,"building plans wait for a permit");
                Check(s.HousingStays>0,"families move out during heavy work");
                Check(scaffolds>0,"scaffolds on buildings under repair");
                Check(s.HousingPresold>0&&city.Book.presales.Count+s.HousingLapsed<=s.HousingPresold,"flats sold before completion");
                Check(kinds[(int)DeedKind.Sale]>0&&s.ParisMoveCount>0,"sales and moves");
                Check(kinds[(int)DeedKind.Development]>0&&financed>0,"developer with a building loan");
                Check(s.HousingRevenue>0&&s.HousingSpending>0,"policy costs and revenue");
                Check(s.HousingRenovated>0&&s.HousingInspections>0,"renovations and inspections");
                int refinanced=0;long loans=0;foreach(var b in book.banks){refinanced+=b.refinanced;loans+=b.loans;}
                UnityEngine.Debug.Log($"Housing life checks passed. {s.Day} days in {clock.ElapsedMilliseconds} ms, {stages} reloads, "+
                    $"{city.Market.Households} households, {s.ParisMoveCount} moves, deeds {string.Join("/",kinds)}, "+
                    $"{peers} listings in one building, {rivals} rival bids, {tours} viewing trips, {s.ParisFailedClosings} failed closings, {s.HousingBackups} backups, "+
                    $"{s.HousingRenovated} renovations, {s.HousingEvictions} evictions, rate {book.FixedRate}, loans {loans}, refinanced {refinanced}, "+
                    $"tax {s.HousingRevenue}, spending {s.HousingSpending}, waiting {s.HousingWaiting}, {planned} planning days, {s.HousingStays} temporary homes, {s.HousingPresold} sold off plan, {s.HousingLapsed} lapsed.");
            }finally{twin?.Dispose();city.Dispose();}
        }
    }
    internal partial class HousingMarket {
        internal string Survey(){
            ListHomes();
            var s=sim.State;var m=sim.Market;
            long units=0,free=0,empty=0,shut=0;
            foreach(long key in Addresses(0)){
                var q=QuoteAt(key);units+=q.Units;empty+=Math.Max(0,q.Units-q.Households-q.ExtraUnits);
                if(!Serviced(key,out int beds,out int width))shut++;else free+=Math.Max(0,beds);
            }
            return $"{m.Households} households, {units} homes, {empty} empty, {shut} closed buildings, {free} free beds, {forRent.Count} to let, "+
                $"{s.ParisListings?.Length??0} listings, {s.ParisPurchases} purchases, {s.ParisMoveCount} moves, {s.ParisWithdrawn} withdrawn, "+
                $"{s.ParisFailedClosings} failed, {sim.Book.deeds.Count} deeds, {m.Owners} owners, buyers {buyers.Count}, savings {m.AverageSavings}, price {m.AveragePrice}, rent {m.AverageRent}, income {m.AverageIncome}";
        }
    }
    static class RecordExtensions {
        internal static void Missed(ref this HouseholdRecord r,int months)=>r.Terms=r.Terms&~15|months;
    }
}
#endif
