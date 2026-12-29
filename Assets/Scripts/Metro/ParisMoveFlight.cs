using System;
using System.Collections;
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
                    if(!HouseholdOffer(parent,false,true,out var move,out _))continue;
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
                if(!sim.TryHousehold(c,out var h)||h.Savings<205*h.Members)continue;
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
                    var names=new string[deal.Count];var wages=new int[deal.Count];
                    for(int j=0;j<deal.Count;j++){
                        g.Person(deal.family[j].id,out var p,out _);
                        names[j]=p.Name;wages[j]=p.Salary;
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
                    Check(g.Relocate(deal)&&!g.Relocate(deal),"whole household purchase once");
                    void FreeholderCheck(){
                        var ledger=g.Account(firm);
                        var t=wallet.ParisTrades[wallet.ParisTrades.Length-2];
                        Check(firm==ParisRegion.Freeholder(deal.to)&&t.seller==firm&&t.buyer==deal.id&&
                            t.deal.Count==1&&t.deal.At(0).final==t.price&&t.address==deal.to&&t.price==deal.settled.Price&&ledger.sales==prior.sales+1&&
                            ledger.proceeds==prior.proceeds+t.price-t.fees&&ledger.unitsSold==prior.unitsSold+1+deal.settled.ExtraUnits,
                            "vacancy title and seller payment");
                        Debug.Log($"Metropolis freeholder {ParisRegion.Firm(firm)} ask {t.deal.ask}, received {t.price-t.fees}, balance {ledger.proceeds}");
                    }
                    FreeholderCheck();
                    void Verify(ParisRegion.MoveChoice offer){
                        for(int j=0;j<deal.Count;j++){
                            var p=deal.family[j];
                            Check(g.ShareHome(deal.id,p.id)&&g.Residence(p.id)==offer.to&&g.Workplace(p.id)==p.work&&
                                g.Person(p.id,out var now,out _)&&now.Name==names[j]&&now.Salary==wages[j],"retained member "+p.id);
                        }
                        g.Person(deal.id,out _,out var a);
                        Check(a.Id==old.Id&&a.Members==old.Members&&a.Owner==offer.Buy&&a.Savings==offer.settled.Savings&&
                            a.Debt==offer.settled.Debt&&a.Mortgage==offer.settled.Mortgage&&a.Arrears==offer.settled.Arrears&&
                            a.MonthsLeft==offer.settled.MonthsLeft&&sim.Family(kidId).Parent==deal.id,"family account and parent");
                        Debug.Log($"Metropolis household {a.Id}, members {a.Members}, jobs {a.Workers}, savings {a.Savings}/{offer.settled.Savings}, loan {a.Debt}, rent lock {a.MonthsLeft}, home {offer.to}");
                    }
                    Verify(deal);
                    void CheckTrade(ParisRegion.MoveChoice sale){
                        var trade=wallet.ParisTrades[wallet.ParisTrades.Length-1];
                        var buyer=sale.buyer[0];
                        Check(trade.seller==sale.id&&trade.buyer==buyer.id&&trade.address==sale.from&&
                            trade.price==sale.oldPrice&&trade.price-trade.loan-trade.fees==sale.sale&&
                            g.Residence(buyer.id)==sale.from&&g.Person(buyer.id,out _,out var owner)&&
                            owner.Owner&&owner.Debt==buyer.settled.Debt&&owner.Savings==buyer.settled.Savings,
                            "resale funding and buyer ownership");
                        var d=trade.deal;
                        Check(d.accepted.buyer==trade.buyer&&d.accepted.final==trade.price&&trade.price>=d.reserve,"accepted offer");
                        for(int k=0;k<d.Count;k++){
                            var bid=d.At(k);
                            Check(bid.final>=bid.opening&&bid.final<=trade.price,"best bid");
                            for(int j=0;j<k;j++)Check(d.At(j).buyer!=bid.buyer,"unique bidders");
                        }
                        Debug.Log($"Metropolis negotiation {d.Count} offers, ask {d.ask}, opening {d.accepted.opening}, counter {d.accepted.counter}, final {trade.price}");
                        Debug.Log($"Metropolis resale {trade.seller} to {trade.buyer} price {trade.price}, mortgage paid {trade.loan}, fees {trade.fees}, proceeds {sale.sale}, compared {sale.compared}");
                    }
                    CheckTrade(deal);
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
                    Open(Panel.Housing);salesOpen=true;saleOffset=0;
                    for(int j=0;j<10;j++)yield return null;
                    yield return photo("ParisMoveSales");showBids=true;
                    for(int j=0;j<4;j++)yield return null;
                    yield return photo("ParisMoveBids");saleOffset=1;
                    for(int j=0;j<4;j++)yield return null;
                    yield return photo("ParisMoveCompany");saleOffset=0;showBids=false;salesOpen=false;Close();
                    OpenConnection(deal.id,true);
                    for(int j=0;j<16;j++)yield return null;
                    yield return photo("ParisMoveTogether");LeaveParisRide();
                    File.Delete(temp);WriteSave(temp,SnapshotNow());
                    Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                    Verify(deal);CheckTrade(deal);FreeholderCheck();
                    bool found=g.HouseholdOffer(deal.id,true,false,out var back,out var whyBack);
                    Check(found,"return lease "+whyBack);
                    if(found){
                        Check(g.Relocate(back),"sale and rental");
                        Verify(back);CheckTrade(back);
                        File.Delete(temp);WriteSave(temp,SnapshotNow());
                        Begin(false,ReadSave(temp));SetSpeed(0);g=sim.Region;
                        Verify(back);CheckTrade(back);
                    }
                }
            }finally{File.Delete(temp);}
            Debug.Log("Metropolis finished");
        }
    }
}
