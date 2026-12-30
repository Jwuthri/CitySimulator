using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        // Seed the links in a disposable QA city. Housing, hiring, booking,
        // household settlement and persistence all use the normal game paths.
        internal MoveChoice HouseFixture(out int child){
            ListHomes();
            foreach(var groups in new[]{innerHomes,outerHomes}){
                int total=0,two=0,three=0;
                foreach(var area in groups)foreach(var v in area.homes){
                    total++;if(v.beds>=2)two++;if(v.beds>=3)three++;
                }
                Debug.Log($"Metropolis {(groups==innerHomes?"central":"outer")} vacancies {total}, 2+ beds {two}, 3+ beds {three}");
            }
            child=0;
            for(int workers=2;workers>0;workers--){
                int tested=0;
                for(int i=0;i<sim.Market.Households&&tested<600;i++){
                    var h=sim.AccountAt(i);
                    if(!h.Owner||h.Debt==0||h.Members<2||h.Workers!=workers||h.Arrears>0)continue;
                    int parent=0,kid=0;
                    for(int j=0;j<h.Members;j++){
                        sim.TryResident(h.Home,h.FirstSlot+j,out var c);
                        if(c.Age<17)kid=c.Id;
                        else if(c.Age>=34&&c.Work>=0)parent=c.Id;
                    }
                    if(kid==0||parent==0)continue;
                    tested++;
                    if(h.Unit>0&&BusyFlat(Flat.Key(Residence(parent),h.Unit-1))||!HouseholdOffer(parent,false,true,out var move,out _))continue;
                    var f=relatives.Member(parent);f.Raise(kid,calendar);relatives.Relatives[parent]=f;
                    var minor=relatives.Member(kid);minor.Parent=parent;relatives.Relatives[kid]=minor;
                    child=kid;return move;
                }
            }
            return default;
        }
        internal MoveChoice CoupleFixture(){
            int reachable=0,beds=0;
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                if(c.Age<23||c.Age>46||c.Work<0||district[c.Work]==0||c.ClinicAddress!=0)continue;
                if(!sim.TryHousehold(c,out var h)||h.Owner&&h.Members==1||h.Savings<205*h.Members)continue;
                int dest=district[c.Work]-1;
                for(int hub=0;hub<areas.Length;hub++){
                    if(!connections.ContainsKey((hub,dest))||hubs[hub].city)continue;
                    var d=areas[hub];reachable++;
                    for(int j=d.first;j<d.end;j++){
                        var a=places[j];
                        if(a.residents==0||a.homes<=a.residents)continue;
                        int n=a.first+a.residents-1;
                        var r=people[n];
                        if(!r.Employed||r.age<22||r.age>45||!HouseholdAt(n,out var host)||
                            host.Members>=HousingJob.UnitSize(PriceSeed(a.key),Building(j))||host.Homeless)continue;
                        beds++;
                        if(Itinerary(a.key,-1L-c.Work)<0||!Chat(c.Id,r.identity))continue;
                        int e=Graph().Find(n,r.identity,c.Id);
                        var edge=bonds[e];edge.Score=100;edge.Partner=edge.Married=true;bonds[e]=edge;
                        relatives.Marry(c.Id,r.identity,calendar);
                        if(Offer(c.Id,true,false,out var offer,out string reason))return offer;
                        throw new InvalidOperationException(reason);
                    }
                }
                if(reachable>5000)break;
            }
            throw new InvalidOperationException($"No couple fixture, routes {reachable}, beds {beds}");
        }
        internal (int id,int parent) LeavingFixture(){
            string reason=null;int attempts=0;
            for(int n=0;n<population;n++){
                var r=people[n];
                if(r.age!=18||!r.Employed||!places[r.work].Central||!HouseholdAt(n,out var h)||h.Members<2)continue;
                int parent=0;
                for(int k=0;k<h.Members;k++){
                    var a=people[places[r.home].first+h.FirstSlot+k];
                    if(a.age>=39&&a.age<65)parent=a.identity;
                }
                if(parent==0)continue;
                attempts++;
                if(!Offer(r.identity,false,true,out _,out reason)){
                    if(attempts>100)break;
                    continue;
                }
                var f=relatives.Member(r.identity);f.Parent=parent;relatives.Relatives[r.identity]=f;
                var adult=relatives.Member(parent);adult.Raise(r.identity,calendar);relatives.Relatives[parent]=adult;
                return (r.identity,parent);
            }
            throw new InvalidOperationException($"No leaving fixture after {attempts} attempts {reason}");
        }
    }
    public sealed partial class Mayor
    {
        IEnumerator ParisMoveFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Metropolis failed "+what);}
            var g=sim.Region;
            var m=g.CoupleFixture();
            g.Person(m.id,out var original,out _);
            g.Person(m.partner,out var partner,out var host);
            long hostJob=g.Workplace(m.partner);
            OpenConnection(m.id,true);ParisMoveMenu(m.id);parisChoice=m;
            for(int frame=0;frame<16;frame++)yield return null;
            yield return photo("ParisMoveOffer");
            moveProfile=0;Close();
            Check(g.Relocate(m)&&!g.Relocate(m),"move once only");
            void Couple(){
                Check(!sim.TryCitizen(m.id,out _)&&g.Residence(m.id)==m.to&&g.Residence(m.partner)==m.to&&
                    g.Pair(m.id,m.partner).Married,"cohabitation and spouse");
                if(!g.Person(m.id,out var now,out var joint)){
                    Debug.LogError("Metropolis failed to resolve moved partner");return;
                }
                Check(g.Person(m.partner,out var spouse,out var other)&&g.Workplace(m.partner)==hostJob&&
                    spouse.Salary==partner.Salary&&g.ShareHome(m.id,m.partner)&&g.Apart(m.id)==0,"partner job and household");
                Check(joint.Id==other.Id&&joint.Members==host.Members+1&&
                    joint.Savings==host.Savings+m.Cash&&joint.Arrears==host.Arrears+m.arrears,"combined accounts");
                int n=g.LocalPerson(m.id);
                Check(n>=0&&g.people[n].trip==m.trip&&g.Workplace(m.id)==m.work&&now.Name==original.Name&&
                    now.Salary==original.Salary&&now.BirthDay==original.BirthDay,"outward identity, booking and job");
                Debug.Log($"Metropolis spouse {original.Name} -> {now.Name}, income {original.Salary}/{now.Salary}, job {m.work}/{g.Workplace(m.id)}, savings {host.Savings+m.Cash}/{joint.Savings}, members {host.Members+1}/{joint.Members}");
            }
            Couple();
            OpenConnection(m.id,true);
            for(int frame=0;frame<18;frame++)yield return null;
            yield return photo("ParisMoveFamily");LeaveParisRide();
            var kid=g.LeavingFixture();
            g.Offer(kid.id,false,true,out var lease,out _);
            g.Person(kid.id,out var young,out var source);
            wallet.Day=6;
            int before=wallet.ParisMovedPeople;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            sim.Step();
            timer.Stop();
            int batch=0,working=0,kept=0;
            foreach(var m2 in g.moves.Values){
                if(m2.day!=wallet.Day||g.Residence(m2.id)!=m2.home)continue;
                batch++;
                if(m2.work==0||!g.ContractOpen(m2)||!g.Person(m2.id,out var worker,out _)||
                    worker.Age>=65||worker.ClinicAddress!=0)continue;
                working++;
                if(g.Workplace(m2.id)==m2.work)kept++;
                else Debug.LogError($"Metropolis lost contract {m2.id}, age {worker.Age}, home {m2.home}, trip {m2.trip}, expected {m2.work}, actual {g.Workplace(m2.id)}, tier {worker.ParisTier}, local {worker.Work}, industry {worker.Career.Field}");
            }
            Debug.Log($"Metropolis weekly moves {wallet.ParisLastWeek}, households {wallet.ParisHouseholdMoves}, people {wallet.ParisMovedPeople-before}, at destination {batch}, open jobs kept {kept}/{working}, purchases {wallet.ParisPurchases}, sales {wallet.ParisSales}, full simulation day {timer.ElapsedMilliseconds} ms");
            // From here on every day must balance to the dollar.
            HousingBook.Proof=true;
            Check(batch==wallet.ParisMovedPeople-before&&kept==working,"weekly destinations and open jobs");
            Check(wallet.ParisLastWeek>24,"housing market above old cap");
            sim.Refresh();
            void Adult(){
                if(!g.Person(kid.id,out var now,out var tenant)){
                    Debug.LogError($"Metropolis failed resident {kid.id}, destination population {sim.Tiles[(int)(-1-lease.to)].people}");return;
                }
                g.Person(kid.parent,out _,out var remaining);
                Check(sim.TryCitizen(kid.id,out _)&&g.Residence(kid.id)==lease.to&&
                    sim.Family(kid.id).Parent==kid.parent&&g.Residence(kid.parent)==lease.from,"grown child and parent");
                Check(now.Name==young.Name&&now.Salary==young.Salary&&g.Workplace(kid.id)==lease.work,"inward identity and job");
                Check(remaining.Savings+tenant.Savings==source.Savings-lease.fee&&tenant.Savings==lease.Cash&&
                    tenant.Arrears+remaining.Arrears==source.Arrears&&remaining.Debt==source.Debt&&tenant.Members==1,"leaving accounts");
                Debug.Log($"Metropolis adult {young.Name} -> {now.Name}, home {lease.to}/{g.Residence(kid.id)}, job {lease.work}/{g.Workplace(kid.id)}, salary {young.Salary}/{now.Salary}, savings {lease.Cash}/{tenant.Savings}, remaining {remaining.Savings}/{source.Savings-lease.share}");
            }
            Adult();Couple();
            string temp=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
                WriteSave(temp,SnapshotNow());
                Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                Adult();Couple();
                Check(wallet.ParisCrossings>=2&&wallet.ParisCouples>0&&wallet.ParisDepartures>0,"move history");
                OpenConnection(kid.id,true);
                for(int frame=0;frame<16;frame++)yield return null;
                yield return photo("ParisMoveOut");
                Close();
                int teen=0;
                for(int i=0;i<g.population;i++){
                    var r=g.people[i];
                    if(wallet.Day+1-r.birthday!=18*360)continue;
                    teen=r.identity;break;
                }
                Check(teen!=0&&!g.Offer(teen,false,true,out _,out string why)&&why.Contains("18"),"underage lease blocked");
                sim.Step();
                Check(g.Person(teen,out var adult,out _)&&adult.Age==18,"birthday in the same roster");
                Debug.Log($"Metropolis birthday {teen} now {adult.Age}, both partner salaries {partner.Salary} and {original.Salary}");
                Couple();Adult();
                var deal=g.HouseFixture(out int kidId);
                Check(deal.Whole,"owner with children can buy across the boundary");
                if(deal.Whole){
                    g.Person(deal.id,out _,out var old);
                    var names=new string[deal.Count];
                    for(int j=0;j<deal.Count;j++){
                        g.Person(deal.family[j].id,out var p,out _);
                        names[j]=p.Name;
                    }
                    Check(!g.Offer(kidId,false,true,out _,out _),"minor cannot sign the lease");
                    Check(deal.listing.appraisal==old.Price&&deal.sale==(int)((long)deal.oldPrice*97/100)-old.Debt&&
                        deal.settled.Savings==old.Savings+deal.sale-deal.fee-deal.paid-deal.settled.DownPayment,"closing arithmetic");
                    OpenConnection(deal.id,true);ParisMoveMenu(deal.id,true);parisChoice=deal;
                    for(int j=0;j<16;j++)yield return null;
                    yield return photo("ParisMovePurchase");moveProfile=0;Close();
                    var firm=deal.purchase.seller;
                    var prior=g.Account(firm);
                    Check(g.Portfolio(firm).vacant>0,"seller has vacant inventory");
                    Check(g.HouseholdOffer(deal.id,false,true,out var reduced,out _,-3)&&
                        reduced.listing.ask<deal.listing.ask&&g.Account(firm).sales==prior.sales&&
                        g.Residence(deal.id)==deal.from,"change asking price without closing");
                    Debug.Log($"Metropolis revised ask {deal.listing.ask} to {reduced.listing.ask}");
                    int listings=wallet.ParisListings.Length;
                    Check(g.Relocate(deal)&&!g.Relocate(deal)&&wallet.ParisListings.Length==listings+1&&
                        g.Residence(deal.id)==deal.from&&g.Account(firm).sales==prior.sales,"post once without transfer");
                    int posted=wallet.Day;
                    sim.Step();yield return null;
                    int contested=0,counters=0,chosen=-1,solo=0,empty=0,peak=0;
                    var bidding=new HashSet<int>();
                    void CountBids(ParisDeal d){
                        for(int k=0;k<d.Count;k++)Check(bidding.Add(d.At(k).household),"one live offer per household");
                    }
                    foreach(var item in wallet.ParisListings){
                        CountBids(item.sale);CountBids(item.purchase);
                        if(item.purchase.seller<0){
                            if(item.purchase.Count==0)empty++;
                            if(item.purchase.Count==1)solo++;
                            peak=Math.Max(peak,item.purchase.Count);
                        }
                        if(item.purchase.Count>=2){
                            contested++;
                            if(item.id>0&&item.purchase.Count==5&&item.purchase.At(0).counter>0)chosen=item.id;
                        }
                        for(int k=0;k<item.purchase.Count;k++)if(item.purchase.At(k).counter>0)counters++;
                    }
                    Debug.Log($"Metropolis demand no bids {empty}, one {solo}, competing {contested}, peak {peak}, unique households {bidding.Count}");
                    Check(empty>0&&solo>0&&contested>0&&counters>0&&wallet.ParisPurchases==0,"competing company bids before sale");
                    Debug.Log($"Metropolis live listings {wallet.ParisListings.Length}, contested company homes {contested}, counters {counters}");
                    Open(Panel.Housing);salesOpen=showListings=true;trackedListing=chosen;showLinked=true;
                    for(int j=0;j<6;j++)yield return null;
                    yield return photo("ParisMoveListings");salesOpen=false;Close();
                    var snapshot=wallet.ParisListings;
                    File.Delete(temp);WriteSave(temp,SnapshotNow());
                    Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                    Check(wallet.ParisListings.Length==snapshot.Length&&wallet.ParisListings[0].id==deal.id&&
                        wallet.ParisListings[0].purchase.Count>0&&wallet.ParisListings[0].purchase.At(0).Equals(snapshot[0].purchase.At(0)),"live bid reload");
                    sim.Step();yield return null;
                    Check(wallet.ParisPurchases==0&&g.Residence(deal.id)==deal.from,"no early settlement");
                    sim.Step();yield return null;
                    int cuts=0,competed=0,outbid=0;
                    foreach(var item in wallet.ParisListings){
                        if(item.purchase.ask<item.purchase.initialAsk||item.sale.ask<item.sale.initialAsk)cuts++;
                    }
                    int contracts=0,linked=0;
                    var first=default(ParisListing);
                    foreach(var item in wallet.ParisListings){
                        if(item.closingDay==0)continue;
                        contracts++;
                        if(item.sale.seller>0&&item.purchase.seller<0)linked++;
                        if(item.purchase.seller<0&&item.purchase.Count>1&&item.purchase.Count<=5)first=item;
                        Check(item.closingDay>=wallet.Day+2&&item.closingDay<=wallet.Day+5,"settlement window");
                        if(item.purchase.seller<0)Check(g.Residence(item.purchase.accepted.buyer)==item.purchase.accepted.origin,
                            "buyer stays home while financing");
                    }
                    // Newcomers may buy from the same company on arrival.
                    foreach(var deed in sim.Book.deeds)
                        if(deed.kind==DeedKind.Arrival&&deed.seller==firm&&deed.day>posted){
                            prior.sales++;prior.proceeds+=(long)deed.price*97/100;
                        }
                    var sold=g.Account(firm);
                    Debug.Log($"Metropolis company {firm} sales {sold.sales}/{prior.sales}, proceeds {sold.proceeds}/{prior.proceeds}, purchases {wallet.ParisPurchases}");
                    Check(contracts>0&&linked>0&&cuts>0&&wallet.ParisExpiredBids>0&&wallet.ParisPurchases==0&&
                        sold.sales==prior.sales&&sold.proceeds==prior.proceeds&&g.Residence(deal.id)==deal.from,"accepted before payment");
                    Debug.Log($"Metropolis financing {contracts}, linked {linked}, expired {wallet.ParisExpiredBids}, cuts {wallet.ParisCuts}");
                    Open(Panel.Housing);salesOpen=showListings=true;showLinked=true;listingGroup=2;
                    trackedListing=first.id;trackedAddress=first.to;
                    for(int j=0;j<5;j++)yield return null;
                    yield return photo("ParisMoveAgreed");salesOpen=false;listingGroup=0;Close();
                    File.Delete(temp);WriteSave(temp,SnapshotNow());
                    Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                    Check(first.closingDay>0&&Array.Exists(wallet.ParisListings,l=>l.to==first.to&&l.closingDay==first.closingDay&&
                        l.purchase.accepted.Equals(first.purchase.accepted)),"agreed terms reload");
                    var completed=new List<ParisTrade>();
                    g.SaleRecorded+=completed.Add;
                    int total=0,linkedSales=0,days=0,unsold=0;
                    int discounted=0,held=0;
                    Check(ParisRegion.PriceCut(0,0,8)<ParisRegion.PriceCut(0,0,-8)&&
                        ParisRegion.PriceCut(3,2,0)==0,"asking prices respond to demand");
                    var lenders=new ParisLandlord[8];
                    while(wallet.Day<posted+12){
                        completed.Clear();
                        int deeds=sim.Book.deeds.Count;
                        for(int f=0;f<lenders.Length;f++)lenders[f]=g.Account(-1-f);
                        var pending=wallet.ParisListings;
                        var due=new Dictionary<long,ParisDeal>();
                        var chains=new Dictionary<int,ParisListing>();
                        var cash=new Dictionary<int,int>();
                        foreach(var l in pending){
                            if(l.closingDay!=wallet.Day+1)continue;
                            if(l.sale.seller>0)due.Add(l.FromFlat,l.sale);
                            if(l.purchase.seller!=0)due.Add(l.ToFlat,l.purchase);
                            if(l.sale.seller>0&&l.purchase.seller<0&&g.Person(l.id,out _,out var vendor)){
                                chains.Add(l.id,l);cash.Add(l.id,vendor.Cash-vendor.Arrears);
                            }
                        }
                        sim.Step();yield return null;
                        if(completed.Count>0)days++;
                        total+=completed.Count;
                        foreach(var t in completed){
                            var book=t.deal;
                            long flat=Flat.Key(t.address,t.unit-1);
                            Check(due.TryGetValue(flat,out var expected)&&expected.accepted.Equals(book.accepted)&&
                                book.agreedDay+2<=t.day&&t.day<=book.agreedDay+5&&book.accepted.buyer==t.buyer&&
                                book.accepted.final==t.price&&book.agreedDay<=book.accepted.expires&&t.price>=book.reserve&&
                                g.FlatOf(t.buyer)==flat&&g.Person(t.buyer,out _,out var buyer)&&buyer.Owner&&
                                buyer.Debt==t.price-t.down,"funded title "+t.buyer);
                            due.Remove(flat);
                            for(int k=0;k<book.Count;k++){
                                var b=book.At(k);
                                if(book.agreedDay<=b.expires&&!b.withdrawn)
                                    Check(b.final<=t.price+book.repairs&&b.final>=b.opening&&b.final<=b.limit,"eligible best price");
                            }
                            if(t.seller<0&&t.seller>=-lenders.Length){
                                lenders[-1-t.seller].sales++;
                                lenders[-1-t.seller].proceeds+=t.price-t.fees;
                                if(book.Count>1){
                                    competed++;
                                    if(t.buyer!=book.At(0).buyer)outbid++;
                                }
                            }else if(t.seller>0&&chains.TryGetValue(t.seller,out var chain)){
                                linkedSales++;
                                int net=cash[t.seller]+t.price-t.fees-t.loan-160-45*chain.members-completed.Find(o=>o.buyer==t.seller).down;
                                Check(g.Residence(t.seller)==chain.to&&g.Person(t.seller,out _,out var moved)&&
                                    moved.Owner&&moved.Savings==net,"linked household cash "+t.seller);
                            }
                        }
                        foreach(var pair in due){
                            var offer=pair.Value;
                            unsold++;
                            Check(g.FlatOf(offer.accepted.buyer)!=pair.Key||g.Person(offer.accepted.buyer,out _,out var lodger)&&!lodger.Owner,
                                "no failed transfer "+pair.Key);
                        }
                        bidding.Clear();
                        void ActiveBids(ParisDeal d){
                            if(d.accepted.buyer!=0){
                                Check(bidding.Add(d.accepted.household),"exclusive accepted offer");
                            }else for(int k=0;k<d.Count;k++){
                                var b=d.At(k);
                                if(b.expires>=wallet.Day&&!b.withdrawn)
                                    Check(bidding.Add(b.household),"exclusive across rounds");
                            }
                        }
                        foreach(var l in wallet.ParisListings){
                            ActiveBids(l.sale);ActiveBids(l.purchase);
                            Check(l.closingDay>0||wallet.Day-l.opened<12,"listing lifetime");
                            if(l.start==wallet.Day&&l.opened<l.start&&l.purchase.seller!=0){
                                if(l.purchase.ask<l.purchase.initialAsk)discounted++;
                                else held++;
                            }
                        }
                        // Newcomers buy from the same companies on arrival.
                        for(;deeds<sim.Book.deeds.Count;deeds++){
                            var deed=sim.Book.deeds[deeds];
                            if(deed.kind!=DeedKind.Arrival||deed.seller<-lenders.Length||deed.seller>=0)continue;
                            lenders[-1-deed.seller].sales++;lenders[-1-deed.seller].proceeds+=(long)deed.price*97/100;
                        }
                        for(int f=0;f<lenders.Length;f++){
                            var paid=g.Account(-1-f);
                            Check(paid.proceeds==lenders[f].proceeds&&paid.sales==lenders[f].sales,"landlord funds exactly once");
                        }
                    }
                    g.SaleRecorded-=completed.Add;
                    Debug.Log($"Metropolis relistings {discounted} below original ask, {held} held firm, {unsold} untransferred titles");
                    Check(discounted>0&&held>0&&wallet.ParisWithdrawn>0,"relistings and stale homes");
                    Check(wallet.ParisComparables!=null&&Array.Exists(wallet.ParisComparables,v=>v!=0),"observed sale premium feedback");
                    Check(total==wallet.ParisPurchases&&days>=3&&linkedSales>0&&competed>0&&outbid>0,"staggered settlements");
                    Check(ParisRegion.Comparable(0,80,8)>0&&ParisRegion.Comparable(0,-80,8)<0&&
                        ParisRegion.Comparable(5,0,0)<5,"local sale evidence and decay");
                    Debug.Log($"Metropolis settled {total} across {days} days, linked {linkedSales}, competing {competed}, rival wins {outbid}, deals falling through {wallet.ParisFailedClosings}");
                    for(int j=0;j<deal.Count;j++){
                        var member=deal.family[j];
                        Check(g.ShareHome(deal.id,member.id)&&g.Person(member.id,out var now,out _)&&now.Name==names[j],
                            "family integrity "+member.id);
                    }
                    var last=wallet.ParisTrades[wallet.ParisTrades.Length-1];
                    PropertyQuote PriceTest(int free,int inquiries,int sales){
                        var job=new HousingJob{Demand=50,Vacancy=9};
                        var tile=new Tile{kind=Kind.Homes,connected=true,water=true,power=true,level=1,value=55};
                        PropertyQuote q=default;
                        job.Appraise(123,tile,1,ref q,10,0,false,0);
                        q.MarketPressure=ParisRegion.MarketSignal(100,free,inquiries,sales,0);
                        job.Settle=true;
                        job.Appraise(123,tile,1,ref q,10,0,false,0);
                        return q;
                    }
                    var tight=PriceTest(1,40,3);var loose=PriceTest(30,1,0);
                    Check(tight.Price>tight.Prior&&loose.Price<loose.Prior&&tight.Rent>loose.Rent,"supply and demand appraisal");
                    Debug.Log($"Metropolis controlled pricing {tight.Prior} -> scarce {tight.Price} rent {tight.Rent}, surplus {loose.Price} rent {loose.Rent}");
                    Open(Panel.Housing);salesOpen=true;showListings=false;saleOffset=0;
                    for(int j=0;j<6;j++)yield return null;
                    yield return photo("ParisMoveSales");showBids=true;
                    for(int j=0;j<4;j++)yield return null;
                    yield return photo("ParisMoveBids");saleOffset=Array.FindLastIndex(wallet.ParisTrades,t=>t.seller<0&&t.deal.Count>1);
                    saleOffset=wallet.ParisTrades.Length-1-saleOffset;
                    for(int j=0;j<4;j++)yield return null;
                    yield return photo("ParisMoveCompany");saleOffset=0;showBids=false;salesOpen=false;Close();
                    long home=g.Residence(deal.id);
                    var savedAccount=g.Account(firm);
                    File.Delete(temp);WriteSave(temp,SnapshotNow());
                    Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                    Check(g.Residence(deal.id)==home&&g.Account(firm).Equals(savedAccount)&&
                        sim.Family(kidId).Parent==deal.id&&wallet.ParisTrades[wallet.ParisTrades.Length-1].buyer==last.buyer,
                        "post settlement reload");
                }
            }finally{File.Delete(temp);}
            Debug.Log("Metropolis finished");
        }
    }
}
