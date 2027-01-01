using System;
using System.Collections.Generic;

namespace Haven {
    public sealed partial class CitySim {
        internal int NextResidentId=>counts[2];

        // Allocate the city's actual band receipts in census order. Rounding
        // carries between addresses and then between bands, just as in Collect.
        internal TaxBands StreetShare(HashSet<int> ids,out TaxBands rest)=>StreetShare(ids,out rest,out _,out _);
        internal TaxBands StreetShare(HashSet<int> ids,out TaxBands rest,out int land,out int otherLand){
            long basis=0;
            land=0;
            TaxBands street=default,all=default;
            var rates=State.Rates;
            var lots=new List<(TaxBands before,TaxBands amount)>();
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                ref var t=ref Tiles[id];
                if(!Grid.Zoned(t.kind))continue;
                long next=basis+CityStats.Assessment(t);
                if(ids.Contains(id))land+=CityStats.Levy(next,State.LandRate)-CityStats.Levy(basis,State.LandRate);
                basis=next;
                var amount=TaxBase(t,homeRoll[i]);
                if(ids.Contains(id))lots.Add((all,amount));
                for(int k=0;k<9;k++)all[k]+=amount[k];
            }
            long carry=0;
            otherLand=Stats.LandTax-land;
            rest=Stats.Taxes;
            for(int k=0;k<9;k++){
                foreach(var lot in lots){
                    long before=carry+(long)lot.before[k]*rates[k];
                    street[k]+=(int)((before+(long)lot.amount[k]*rates[k])/200-before/200);
                }
                carry=(carry+(long)all[k]*rates[k])%200;
                rest[k]-=street[k];
            }
            return street;
        }
        internal static TaxBands TaxBase(Tile t,HomeRoll roll){
            TaxBands basis=default;
            if(!Grid.Zoned(t.kind)||t.level==0||t.build!=0)return basis;
            int rate=Catalog.TaxYield(t);
            if(t.kind!=Kind.Homes)basis.AddBusiness(t,t.people*rate);
            else{
                if(Catalog.Mixed(t))basis.AddBusiness(t,t.jobs*Catalog.ShopTaxYield(t));
                if(t.people>0){
                    basis.Low=roll.low*rate;basis.Middle=roll.middle*rate;basis.High=roll.high*rate;
                }
            }
            return basis;
        }
    }
    public sealed partial class Mayor {
        int revenuePage,revenueRevision=-1,revenueNumber,arrivals,relocations,births,filledHere,jobMoves;
        int hereLand,elseLand;
        TaxBands hereTax,elseTax;
        void ReadStreetRevenue(BlockSale selectedRow){
            int root=StreetRoot(selectedRow.number);
            if(revenueRevision==sim.Revision&&revenueNumber==root)return;
            revenueNumber=root;revenueRevision=sim.Revision;
            arrivals=relocations=births=filledHere=jobMoves=0;
            var ids=new HashSet<int>();
            foreach(var row in wallet.rows){
                if(StreetRoot(row.number)!=root)continue;
                for(int k=0;k<row.lots.Length;k++){
                    int id=row.lots[k];
                    if(row.fees[k]==-1||(uint)id>=tiles.Length||tiles[id].kind!=row.Use(k)||!ids.Add(id))continue;
                    var t=tiles[id];filledHere+=Catalog.FilledJobs(t);
                    for(int j=0;j<Catalog.FilledJobs(t);j++)
                        if(sim.TryWorker(id,j,out var worker)&&worker.LastMove.Length>0)jobMoves++;
                    if(t.kind!=Kind.Homes||row.budget.nextCitizen==0)continue;
                    for(int j=0;j<t.people;j++)if(sim.TryResident(id,j,out var person)){
                        if(person.Id<row.budget.nextCitizen)relocations++;
                        else if(person.BirthDay>row.day)births++;
                        else arrivals++;
                    }
                }
            }
            hereTax=sim.StreetShare(ids,out elseTax,out hereLand,out elseLand);
        }
        void StreetReceipts(float x,float y,BlockSale row){
            if(Button(R(x+264,y+70,114,30),"‹ Totals")){revenuePage=0;return;}
            Txt(R(x,y+70,260,30),"Current tax per month",16,Gold,true);
            Txt(R(x,y+104,378,23),"Tax group                         Street          Rest of city",13,Muted);
            for(int j=0;j<9;j++){
                float top=y+127+20*j;int k=TaxOrder[j];
                Txt(R(x,top,151,22),TaxGroups[k],14,Pearl);
                Txt(R(x+144,top,102,22),Money(hereTax[k]),14,Mint,true,2);
                Txt(R(x+248,top,129,22),Money(elseTax[k]),14,White,false,2);
            }
            Txt(R(x,y+307,150,22),"City land levy",14,Gold,true);
            Txt(R(x+144,y+307,102,22),Money(hereLand),14,Mint,true,2);
            Txt(R(x+248,y+307,129,22),Money(elseLand),14,White,false,2);
            var start=Array.Find(wallet.rows,r=>r.number==revenueNumber);
            bool known=start.budget.nextCitizen!=0;
            Txt(R(x,y+330,378,24),known?$"Arrivals {arrivals}   ·   Moved here {relocations}   ·   Births {births}":"Earlier resident history unavailable",13,Pearl);
            string gain=known?$"City employment {sim.Stats.Employed-start.budget.employedAtOrder:+#;-#;0} since order":"City baseline unavailable";
            Txt(R(x,y+356,378,24),$"{filledHere} jobs filled   ·   "+gain,13,Pearl);
            Txt(R(x,y+384,378,43),jobMoves+" workers here switched for pay or travel.\nShared works are listed separately in Totals.",13,Muted);
        }
    }
}
