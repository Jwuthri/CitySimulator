using System;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int housingLayer,propertyId=-1;
        bool householdDetails,viewTerms;
        int nextHousingCase;
        static string Money(int v)=>(v<0?"−$":"$")+Math.Abs((long)v).ToString("N0");
        static string DeltaPrice(int v)=>(v>0?"+":"")+v+"%";
        static string Share(int count,int total) => total==0?"—":RoundToInt(count*100f/total)+"%";
        void EndHousingLayer()
        {
            if(housingLayer==0)return;
            housingLayer=0;
            RefreshMap();
        }
        Color32 HousingColor(int id,Tile t)
        {
            if(t.kind==Kind.Empty)return default;
            if(HousingTint(id,t,out var tint))return tint;
            if(t.kind!=Kind.Homes||t.level==0||t.build>0)return Solid(0x193043,131);
            var report=sim.Market;
            var unit=sim.Property(id);
            float ratio=housingLayer==1?unit.Price/(float)Max(1,report.AveragePrice):
                housingLayer==2?unit.Rent/(float)Max(1,report.AverageRent):unit.Stress*.04f;
            return HeatColor(ratio);
        }
        void ShowProperty(int id)
        {
            if((uint)id>=Count||tiles[id].kind!=Kind.Homes){Notify("Select a home");return;}
            if(tiles[id].level==0||tiles[id].build>0){Watch(id);return;}
            propertyId=id;
            if(panel!=Panel.Property)Open(Panel.Property);
            GoToLot(id,Max(94,view.heights[id]*2.15f+47));
            goal.y=Max(4,view.heights[id]*.31f);
        }
        void OpenAccount(int lot,int slot)
        {
            if(!sim.TryResident(lot,slot,out var c)){Notify("No resident at this address");return;}
            movingResident=0;personLot=lot;personSlot=slot;personId=c.Id;workerProfile=false;
            if(panel!=Panel.Family)Open(Panel.Family);
        }
        bool SecondDoor(Citizen c)=>sim.TryHousehold(c,out var h)&&((uint)h.Id*2654435761u>>31)!=0;
        void OpenDoor(int id,bool right,int after=-1){
            int first=-1;
            for(int k=0;k<tiles[id].people;k++){
                if(!sim.TryResident(id,k,out var resident)||!sim.TryHousehold(resident,out var group)||
                    group.FirstSlot!=k||SecondDoor(resident)!=right)continue;
                if(first<0)first=k;
                if(k>after){first=k;break;}
            }
            if(first>=0){OpenAccount(id,first);householdDetails=true;return;}
            Notify("No household registered at this door");
        }
        void VisitNextHome(bool mixed)
        {
            int start=Max(0,propertyId+1);
            for(int j=0;j<Count;j++){
                int id=(start+j)%Count;
                var t=tiles[id];
                if(t.kind!=Kind.Homes||t.build>0||t.level<1||t.people<1||mixed&&!Catalog.Mixed(t))continue;
                ShowProperty(id);
                return;
            }
            Notify(mixed?"Zone mixed-use homes to open shops":"Your city has no occupied homes yet");
        }
        bool suburbanMarket;
        int regionalCase;
        void BrowseRegionalAccount(int filter){
            var g=sim.Region;
            int n=g.FindAccount(ref regionalCase,filter);
            if(n<0){Notify("No occupied homes in this group");return;}
            StartParisRide(-1,g.people[n].trip,n);residentTab=0;
        }
        void PriceHistory(float x,float y,bool regional)
        {
            MarketReport Month(int i)=>regional?(i==0?sim.Region.market:sim.Region.prices[i]):sim.HousingTrend(i);
            if(Event.current.type!=EventType.Repaint)return;
            int low=int.MaxValue,high=0,first=0,months=0;
            for(int j=11;j>=0;j--){
                var report=Month(j);
                if(report.Units==0)continue;
                if(first==0)first=report.AveragePrice;
                low=Min(low,report.AveragePrice);
                high=Max(high,report.AveragePrice);
                months++;
            }
            Txt(R(x,y,226,22),"Average price   /   12 months",13,Muted,true);
            bool ready=months>1&&Month(0).Units>0;
            float delta=ready?100f*(Month(0).AveragePrice-first)/first:0;
            string change=ready?(delta>=.05f?"+":"")+delta.ToString("0.0")+"%":"—";
            Txt(R(x+225,y,81,22),change,14,White,true,2);
            if(R(x+225,y,81,22).Contains(mouseUI)&&ready)tip="Change since the first visible month";
            y+=26;
            Fill(R(x,y,306,44),Soft,7);
            if(months==0){Txt(R(x,y,306,44),"Waiting for housing data",13,Muted,false,1);return;}
            // Label both scale limits so small changes are legible without
            // implying that a small dip erased most of a property's value.
            int pad=Max(1000,Max((high-low)/10,high/250));
            high=(high+pad+999)/1000*1000;
            low=(low-pad)/1000*1000;
            Txt(R(x+6,y+1,65,17),"$"+(high/1000)+"k",11,Muted);
            Txt(R(x+6,y+26,65,17),"$"+(low/1000)+"k",11,Muted);
            Fill(R(x+56,y+21.5f,244,1),Line);
            Vector2 prev=default;
            for(int j=0;j<12;j++){
                var report=Month(11-j);
                if(report.Units==0){prev=default;continue;}
                float px=x+64+j*20.8f,py=y+38-32*InverseLerp(low,high,report.AveragePrice);
                if(prev!=default){
                    Segment(prev,new Vector2(px,py),2,Mint);
                }
                bool hoverPoint=R(px-10,y,20.8f,44).Contains(mouseUI);
                float r=hoverPoint?4:j==11?3.5f:2.2f;
                Fill(R(px-r,py-r,2*r,2*r),hoverPoint?White:Mint,r);
                int period=wallet.Day/30-11+j;
                if(hoverPoint&&period>=0)tip=$"{Months[period%12]} {2026+period/12}    /    {Money(report.AveragePrice)}";
                prev=new Vector2(px,py);
            }
        }

        void FinanceSheet(float x,float y)
        {
            var active=panel;
            bool property=active==Panel.Property, account=active==Panel.Family;
            Card(R(x,y,351,583));
            Icon(account?19:39,x+33,y+31,25,Mint);
            Txt(R(x+55,y+14,231,35),account?"Household budget":property?"Property details":"Housing",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=74;
            void Row(string label,string value,Color? color=null)
            {
                Txt(R(x,y,187,23),label,14,Muted);
                Txt(R(x+151,y,155,23),value,14,color??White,true,2);
                y+=25;
            }
            void Rule(){Fill(R(x,y+6,306,1),Line);y+=14;}
            void Pair(string a,string b,string valueA,string valueB,Color? c=null)
            {
                Fill(R(x,y,148,62),Soft,10);Fill(R(x+158,y,148,62),Soft,10);
                Txt(R(x+11,y+6,136,20),a,12,Muted,true);
                Txt(R(x+169,y+6,136,20),b,12,Muted,true);
                Txt(R(x+11,y+26,136,29),valueA,18,White,true);
                Txt(R(x+169,y+26,136,29),valueB,18,c??Mint,true);
                y+=70;
            }
            if(account)
            {
                if(!sim.TryCitizen(personId,out var c)||!sim.TryHousehold(c,out var h)){
                    Row("Household","Moved away");
                    if(Button(R(x,y+10,306,38),"Browse homes"))VisitNextHome(false);
                    return;
                }
                if(householdDetails && viewTerms){
                    if(movingResident==c.Id){MovePanel(x,y,c,h);return;}
                    var quote=sim.Property(h.Home);
                    void Offer(HousingChoice choice){
                        Notify(sim.ChangeHousing(c.Id,choice));
                        RefreshMap();
                    }
                    Txt(R(x,y,306,28),h.Homeless?"Temporary lodging":h.Owner?"Mortgage options":"Lease & purchase",18,White,true);
                    y+=34;
                    Pair("Available savings","Overdue bills",Money(h.Savings),Money(h.Arrears),h.Arrears>0?Rose:Mint);
                    Row("Monthly take-home",Money(h.NetIncome));
                    Row("Asking rent",Money(quote.Rent));
                    Row("Since first listing",DeltaPrice(quote.RentGrowth),quote.Gentrifying?Rose:White);
                    if(h.Missed>0)Row("Missed payments",h.Missed+" of 3",Rose);
                    Rule();
                    if(h.Homeless){
                        Row("Lodging cost",Money(h.Housing));
                        Row("Shared monthly rent",Money(quote.Rent*2/3));
                        Txt(R(x,y+9,306,21),"No permanent lease. Your registered",13,Gold);
                        Txt(R(x,y+30,306,21),"address stays the same during recovery.",13,Muted);
                        Txt(R(x,y+58,306,21),"Clear bills and save one month’s rent.",13,Muted);
                        Txt(R(x,y+79,306,21),"A full lease resumes automatically once",13,Muted);
                        Txt(R(x,y+100,306,21),"affordable. Sharing cuts rent by a third.",13,Muted);
                        if(PrimaryButton(R(x,y+132,306,36),"Share for 1 year  ·  "+Money(quote.Rent*2/3)+" fee"))Offer(HousingChoice.SharedLease);
                        y+=178;
                    }else if(h.Owner){
                        Row("Principal left",Money(h.Debt));
                        Row("Monthly interest",Money(h.Interest));
                        Row("Monthly principal",Money(h.Principal));
                        Row("Upkeep",Money(h.Fees));
                        Row("Home equity",Money(h.Equity));
                        Txt(R(x,y+5,306,21),h.Debt>0?"Extra principal shortens the loan term.":"The mortgage is paid in full.",13,Mint);
                        if(h.Debt>0 && PrimaryButton(R(x,y+33,306,36),"Pay "+Money(h.ExtraPayment)+" from savings"))Offer(HousingChoice.Prepay);
                        y+=79;
                    }else{
                        if(h.MonthsLeft==0){
                            Txt(R(x,y,306,22),"Ask for six months at a lower rent",14,White,true);
                            if(Button(R(x,y+27,148,34),"Ask for 5% off"))Offer(HousingChoice.AskFive);
                            if(Button(R(x+158,y+27,148,34),"Ask for 12% off"))Offer(HousingChoice.AskTwelve);
                        }else{
                            Row("Contract rent",Money(h.Rent),Mint);
                            Txt(R(x,y+4,306,23),h.AgreedRent==0?"New offers open next month":h.MonthsLeft+" months left on the rent cap",13,Muted);
                            y-=25;
                        }
                        y+=71;
                        var deal=sim.Homes.DirectDeal(c.Id,h);
                        if(deal.seller==0)Row("Public home","Not for sale");
                        else{
                            var plan=h;plan.Savings+=h.Deposit;plan.FirstHome=true;
                            plan.Price=deal.accepted.final>0?deal.accepted.final:deal.ask;
                            bool funded=sim.Book.Finance(ref plan,plan.Price,deal.appraisal);
                            Row(deal.accepted.final>0?"Estimated price":"Seller asking price",Money(plan.Price));
                            Row(funded?$"{Loan.Years(plan.Loan)} yr loan at {Rate(Loan.Rate(plan.Loan))}":"Loan",funded?Money(Loan.Payment(plan.Price-plan.Down,plan.Loan))+" / mo":"Refused",funded?White:Rose);
                            Row("Monthly upkeep",Money(plan.Price/720));
                            if(PrimaryButton(R(x,y+5,306,35),funded?"Offer  ·  "+Money(plan.Down)+" down":"Ask the seller"))Offer(HousingChoice.Purchase);
                        }
                        y+=49;
                    }
                    if(h.Missed>0)Txt(R(x,y,306,22),"Three missed payments risk losing the home.",12,Rose);
                    else if(!h.Homeless && !h.Owner)Txt(R(x,y,306,22),"Loan plus upkeep must fit 40% of net pay.",12,Muted);
                    if(Button(R(x,y+26,148,35),"Back to budget"))householdDetails=false;
                    if(PrimaryButton(R(x+158,y+26,148,35),"Move home")){
                        if(sim.Region==null)SearchHomes(c.Id,h.Homeless?false:preferNearby);
                        else{OpenConnection(c.Id,true);ParisMoveMenu(c.Id,true);}
                    }
                    return;
                }
                if(householdDetails){
                    bool shared=tiles[h.Home].blockForm==4;
                    if(shared&&Button(R(x+180,y,126,28),"Next family")){
                        OpenDoor(h.Home,SecondDoor(c),h.FirstSlot);return;
                    }
                    Txt(R(x,y,shared?178:306,26),(tiles[h.Home].blockForm==4?(SecondDoor(c)?"Door B · ":"Door A · "):"Household at ")+Location(h.Home),17,White,true);
                    y+=32;
                    for(int i=0;i<h.Members;i++){
                        int slot=h.FirstSlot+i;
                        if(!sim.TryResident(h.Home,slot,out var member))continue;
                        Rect r=R(x,y,306,31);
                        bool highlighted=member.Id==personId;
                        if(r.Contains(mouseUI)||highlighted)Fill(r,highlighted?Solid(0x235451):Soft,8);
                        Txt(R(x+7,y,177,31),member.Name,13,highlighted?Mint:White,true);
                        Txt(R(x+163,y,135,31),member.Age+"  ·  "+member.Occupation,12,Muted,false,2);
                        if(Action(r,"Open resident profile")){ShowPerson(h.Home,slot);return;}
                        y+=33;
                    }
                    Rule();
                    if(h.Owner){
                        Row("Monthly payment",Money(h.Mortgage),Gold);
                        Row("Principal",Money(h.Principal));
                        Row("Interest",Money(h.Interest));
                        Row("Property upkeep",Money(h.Fees));
                    }else if(h.Homeless){
                        Row("Temporary lodging",Money(h.Housing),Rose);
                    }else{
                        Row("Contract rent",Money(h.Rent));
                        Row("After assistance",Money(h.Rent-h.Aid),Mint);
                    }
                    Row("Unpaid bills",Money(h.Arrears),h.Arrears==0?White:Rose);
                    y+=10;
                    if(Button(R(x,y,306,36),"Back to budget"))householdDetails=false;
                    return;
                }
                Txt(R(x,y,231,25),c.Name,17,White,true);
                if(h.Unit>0&&Action(R(x+211,y,95,25),"Open the home’s record")){OpenFlat(Flat.Key(-1L-h.Home,h.Unit-1));return;}
                Txt(R(x+211,y,95,25),h.Homeless?"Homeless":h.Owner?"Owner ›":h.Missed>0?"At risk ›":"Renter ›",13,h.Insecure?Rose:Gold,true,2);
                Txt(R(x,y+25,307,22),$"{h.Members} in household   ·   {h.Workers} working   ·   Monthly",13,Muted);
                y+=55;
                Pair("Take-home pay","Balance",Money(h.NetIncome),Money(h.Balance),h.Balance<0?Rose:Mint);
                Row(h.Benefit>0?"Benefits":"Gross income",Money(h.Income));Row("Income tax",Money(-h.Tax));
                Row(h.Owner?"Mortgage + upkeep":h.Homeless?"Temporary lodging":"Rent",Money(-h.Housing));
                Row("Living expenses",Money(-h.Essentials));
                Row("Transport",Money(-h.Transport));Row("Rent assistance",Money(h.Aid),h.Aid>0?Mint:Muted);
                Rule();
                Row("Housing share",h.Burden+"% of net pay",h.Burden>30?Rose:Mint);
                Row("Savings",Money(h.Savings));
                if(h.Owner){
                    Row("Loan remaining",Money(h.Debt));Row("Home equity",Money(h.Equity));
                }else{
                    Row("Unpaid bills",Money(h.Arrears),h.Arrears>0?Rose:White);
                    Row("Local sale estimate",Money(h.Price));
                }
                y+=9;
                int adjacent=h.FirstSlot+h.Members;
                if(adjacent>=tiles[h.Home].people)adjacent=0;
                if(Button(R(x,y,95,36),"Profile"))ShowPerson(h.Home,ResolveSlot(c,h));
                if(Button(R(x+104,y,98,36),"Property"))ShowProperty(h.Home);
                if(Button(R(x+211,y,95,36),"Terms")){movingResident=0;viewTerms=true;householdDetails=true;}
                if(PrimaryButton(R(x,y+44,148,36),"Members")){viewTerms=false;householdDetails=true;}
                if(Button(R(x+158,y+44,148,36),adjacent==h.FirstSlot?"Market":"Next household")){
                    if(adjacent==h.FirstSlot)Open(Panel.Housing);else OpenAccount(h.Home,adjacent);
                }
                return;
            }
            if(property)
            {
                var t=tiles[propertyId];
                if(t.kind!=Kind.Homes||t.build>0||t.level<1){Row("Property","Unavailable");return;}
                var q=sim.Property(propertyId);
                Txt(R(x,y,306,29),ProjectName(t),17,White,true);
                Txt(R(x,y+28,176,23),"Lot "+Location(propertyId)+"   ·   "+q.Area+" m²",13,Muted);
                int zone=sim.NeighborhoodOf(propertyId);
                Txt(R(x+166,y+28,140,23),ParisShort(sim.NeighborhoodName(zone),17)+"  ›",13,Mint,true,2);
                if(zone>0&&Action(R(x+166,y+28,140,23),"See how this neighborhood changes")){OpenPlace(zone);return;}
                y+=60;
                Pair("Estimated price","Monthly rent",Money(q.Price),Money(q.Rent));
                Row("Price change",DeltaPrice(q.Change));
                if(MarketLink(x,y,"Homes",$"{q.Households-q.Displaced} of {q.Units} let or owned","See every flat, owner and tenant")){Drill(BuildingPage,Flat.Key(-1L-propertyId,0),0);return;}
                y+=25;
                Row("Residents",$"{t.people} / {Catalog.Capacity(t)}");
                if(q.Units>q.Households+q.ExtraUnits&&q.Price>0&&sim.Homes.Sample(-1L-propertyId,out var listing,out _)){
                    Row("Vacant units",listing.seller<0?HousingBook.Name(listing.seller):"Private owner",Mint);
                    Row("Ask per unit",Money(listing.ask));
                }
                Row("Ground-floor jobs",Catalog.Mixed(t)?$"{t.jobs} / {Catalog.JobCapacity(t)}":"Residential only",Catalog.Mixed(t)?Mint:Muted);
                Rule();
                Row("Land value",t.value+" / 100");
                Row("Metro access",t.metroMask!=0?"Walkable":"Out of reach",t.metroMask!=0?Mint:Muted);
                Row("Pollution",t.pollution+"%");
                Row("Budget stress",q.Stress+" / 100",q.Stress>35?Rose:Mint);
                y+=12;
                if(t.people>0&&Button(R(x,y,148,35),"Residents"))ShowPerson(propertyId,0);
                if(Catalog.Mixed(t)&&t.jobs>0){
                    if(Button(R(x+158,y,148,35),"Shop staff"))ShowPerson(propertyId,0,true);
                }else if(Button(R(x+158,y,148,35),"Inspect")){Open(Panel.Inspect);selected=propertyId;Preview();}
                if(t.blockForm==4){
                    if(Button(R(x,y+43,148,36),"Door A"))OpenDoor(propertyId,false);
                    if(Button(R(x+158,y+43,148,36),"Door B"))OpenDoor(propertyId,true);
                }else if(t.people>0&&PrimaryButton(R(x,y+43,306,36),"Household budget"))OpenAccount(propertyId,0);
                if(Button(R(x,y+86,148,35),"Next home"))VisitNextHome(false);
                if(Button(R(x+158,y+86,148,35),"Market"))Open(Panel.Housing);
                return;
            }
            if(MarketHeader(x,y))return;
            if(MarketPage!=0){DrawMarketPage(x,y);return;}
            bool regional=sim.Region!=null&&suburbanMarket;
            if(sim.Region!=null&&Button(R(x+193,y-60,81,34),regional?"Suburbs":"Centre",regional)){
                EndHousingLayer();suburbanMarket=!regional;return;
            }
            var m=regional?sim.Region.market:sim.Market;
            Pair("Avg. sale estimate","Avg. monthly rent",Money(m.AveragePrice),Money(m.AverageRent));
            PriceHistory(x,y,regional);
            y+=26;
            y+=54;
            Row("Households",m.Households.ToString("N0"));
            Row("Renters / owners",$"{m.Renters:N0} / {m.Owners:N0}");
            Row("Avg. monthly income",Money(m.AverageIncome));
            Row("Over 30% on housing",Share(m.Burdened,m.Households),m.Burdened*3>m.Households?Rose:White);
            Rule();
            Rect subsidy=R(x,y,306,52);
            Fill(subsidy,wallet.HousingAid?Solid(0x235451):Soft,9);
            Txt(R(x+10,y+4,190,22),"Rent assistance",14,White,true);
            int cityCost=regional?ParisRegion.AidShare(m.AidCost):m.AidCost;
            Txt(R(x+10,y+26,255,20),$"{m.Assisted:N0} eligible   ·   {Money(cityCost)} / mo",12,Muted);
            Txt(R(x+245,y+9,52,32),wallet.HousingAid?"ON":"OFF",14,wallet.HousingAid?Mint:Muted,true,1);
            if(Action(subsidy,"Up to $450 for renters earning under $5,000 after tax")){wallet.HousingAid=!wallet.HousingAid;sim.Refresh();RefreshMap();}
            y+=64;
            if(regional){
                Row("Avg. savings",Money(m.AverageSavings));
                Row("Avg. monthly balance",Money(m.AverageBalance),m.AverageBalance<0?Rose:Mint);
                y+=21;
                if(PrimaryButton(R(x,y,148,36),"Browse homes")){BrowseRegionalAccount(-1);return;}
                if(Button(R(x+158,y,148,36),"Over 30%")){BrowseRegionalAccount(3);return;}
            }else{
                for(int j=1;j<=3;j++){
                    if(Button(R(x+(j-1)*105,y,96,32),j==1?"Prices":j==2?"Rents":"Stress",housingLayer==j)){
                        housingLayer=housingLayer==j?0:j;RefreshMap();
                    }
                }
                y+=40;
                HousingLegend(x,y);
                y+=31;
                if(PrimaryButton(R(x,y,148,36),"Browse homes"))VisitNextHome(false);
                if(Button(R(x+158,y,148,36),"Find mixed-use"))VisitNextHome(true);
            }
            y+=47;
            for(int i=0;i<3;i++){
                var r=R(x+i*104,y,98,43);
                int value=i==0?m.Insecure:i==1?m.Homeless:m.GentrifyingLots;
                bool hover=r.Contains(mouseUI);
                ListRow(r);
                Txt(R(r.x,y+2,98,17),i==0?"At risk":i==1?"Homeless":"Gentrifying",12,Muted,true,1);
                Txt(R(r.x,y+18,98,22),value.ToString("N0"),14,value>0?Gold:White,true,1);
                if(Action(r,i==0?"Households missing payments or displaced":i==1?"Households in temporary lodging":"Low and middle income lots with rent up at least 10%")){
                    if(regional){BrowseRegionalAccount(i);return;}
                    if(value>0 && sim.FindHousingCase(ref nextHousingCase,i,out var family)){
                        OpenAccount(family.Home,family.FirstSlot);
                        viewTerms=householdDetails=true;
                    }else Notify("No occupied homes in this group");
                    return;
                }
            }
        }

        int ResolveSlot(Citizen c,Household h)
        {
            for(int j=0;j<h.Members;j++)
                if(sim.TryResident(c.Home,h.FirstSlot+j,out var other)&&other.Id==c.Id)return h.FirstSlot+j;
            return h.FirstSlot;
        }
    }
}
