using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal partial class HousingMarket
    {
        internal struct Advert {
            internal long flat;
            internal int price,rent,beds,area,owner,condition,opened,homes;
            internal bool sale;
        }
        // Everything a household could buy or rent today.
        internal void Adverts(List<Advert> into){
            into.Clear();ListHomes();IndexListings();
            var sales=new HashSet<long>();
            Advert Read(long flat,int units,int width){
                var q=QuoteAt(Flat.Address(flat));
                return new Advert{flat=flat,area=q.Area*units,beds=Max(1,width)*units,homes=q.Units,
                    condition=Flat.Condition(flat,Book.RenovatedDay(flat),Today),rent=Flat.Worth(q.Rent*units,Flat.Quality(flat,Book.RenovatedDay(flat),Today))};
            }
            foreach(var a in sim.State.ParisListings??Array.Empty<ParisListing>()){
                if(a.closingDay>0)continue;
                void Add(long flat,int units,ParisDeal d){
                    if(d.seller==0||!sales.Add(flat))return;
                    Serviced(Flat.Address(flat),out _,out int width);
                    var home=Read(flat,units,width);
                    home.sale=true;home.price=d.ask;home.owner=d.seller;home.opened=a.opened;into.Add(home);
                }
                if(a.fromUnit>0)Add(a.FromFlat,1+a.extra,a.sale);
                if(a.toUnit>0&&!a.lease)Add(a.ToFlat,a.units,a.purchase);
            }
            foreach(var v in forRent.Values){
                if(sales.Contains(v.Key)||pendingHomes.Contains(v.Key))continue;
                var home=Read(v.Key,1,v.width);
                home.owner=v.owner;home.price=v.Price(1);home.rent=v.Rent(1,0);into.Add(home);
            }
        }
        internal struct District { internal long sample; internal int units,homes,price,rent,heat; }
        internal List<District> Districts(){
            var sums=new (long sample,long units,long homes,long price,long rent)[Zones];
            foreach(long key in Addresses(0)){
                var q=QuoteAt(key);
                if(q.Units==0)continue;
                ref var s=ref sums[MarketZone(key)];
                s.sample=key;s.units+=q.Units;s.homes+=q.Households+q.ExtraUnits;s.price+=(long)q.Price*q.Units;s.rent+=(long)q.Rent*q.Units;
            }
            var list=new List<District>();
            foreach(var s in sums)if(s.units>0)list.Add(new District{sample=s.sample,units=(int)s.units,homes=(int)s.homes,
                price=(int)(s.price/s.units),rent=(int)(s.rent/s.units),heat=Pressure(s.sample)});
            list.Sort((a,b)=>b.price.CompareTo(a.price));
            return list;
        }
        internal Vector3 Door(long key)=>DoorOf(key);
        internal string FlatLabel(long flat)=>AddressLabel(Flat.Address(flat))+" · Flat "+(Flat.Unit(flat)+1);
    }

    internal sealed partial class HousingBook
    {
        // Homes held by one owner, for the inspector. Stops at the limit.
        internal void Portfolio(int owner,List<long> flats,int limit){
            flats.Clear();
            if(owner>0){flats.AddRange(Holdings(owner));flats.Sort();return;}
            foreach(long address in Market.Addresses(0)){
                Occupancy(address,out int units);
                for(int u=0;u<units;u++){
                    long flat=Flat.Key(address,u);
                    if(Landlord(flat)!=owner||occupants[u]>=0&&Market.At(occupants[u]).Owner)continue;
                    flats.Add(flat);
                    if(flats.Count>=limit)return;
                }
            }
        }
        internal (int people,int homes,int largest) PrivateLandlords(){
            int homes=0,largest=0,most=0;
            foreach(var p in holdings){
                homes+=p.Value.Count;
                if(p.Value.Count>most||p.Value.Count==most&&p.Key<largest){most=p.Value.Count;largest=p.Key;}
            }
            return (holdings.Count,homes,largest);
        }
        // Dominant owner of a building for the map. 0 residents, 1 private
        // landlords, 2 companies and funds, 3 the housing office.
        internal int OwnerKind(long address){
            Occupancy(address,out int units);
            Span<int> count=stackalloc int[4];
            for(int u=0;u<units;u++){
                int owner=occupants[u]>=0&&Market.At(occupants[u]).Owner?0:Landlord(Flat.Key(address,u));
                count[occupants[u]>=0&&owner==0?0:owner>0?1:owner==Authority?3:2]++;
            }
            int best=0;for(int k=1;k<4;k++)if(count[k]>count[best])best=k;
            return best;
        }
        internal (int condition,int burden,bool works) BuildingState(long address,int day){
            Occupancy(address,out int units);
            int condition=0,burden=0,homes=0;bool busy=false;
            for(int u=0;u<units;u++){
                long flat=Flat.Key(address,u);
                condition+=Flat.Condition(flat,RenovatedDay(flat),day);
                if(occupants[u]>=0){burden+=Market.At(occupants[u]).Burden;homes++;}
            }
            foreach(var w in works)if(Flat.Address(w.flat)==address){busy=true;break;}
            return (condition/Math.Max(1,units),burden/Math.Max(1,homes),busy);
        }
        internal int BuiltDay(long address)=>buildings.TryGetValue(address,out var b)?b.built:0;
        internal long BankCapital(int b)=>Capital(b);
    }

    public sealed partial class Mayor
    {
        const int SearchPage=1,SalesPage=2,TrendsPage=3,BanksPage=4,OwnersPage=5,BuildersPage=6,PlansPage=7,PolicyPage=8,MapsPage=9,
            FlatPage=10,BuildingPage=11,OwnerPage=12,PlanPage=13;
        const float PageRow=45;
        static readonly (string name,string detail)[] marketPages={
            ("Market","Average prices, rents and hardship"),("Homes","Search every home for sale or rent"),
            ("Sales","Live bids and completed sales"),("Trends","Prices, supply, credit and districts"),
            ("Banks","Lending, capital and foreclosures"),("Owners","Landlords, funds and public homes"),
            ("Builders","Developers and building sites"),("Permits","Plans and proposals to answer"),("Policy","Taxes, tenant rules and grants"),
            ("Maps","Color the city by housing data"),("Neighborhoods","How each one changes, and its protests")};
        // The last entries come after the pages for one flat, owner or plan.
        static int MenuPage(int row)=>row<=MapsPage?row:row+PlacesPage-MapsPage-1;
        static int MenuRow(int page)=>page<=MapsPage?page:page>=PlacesPage?page-PlacesPage+MapsPage+1:0;
        int marketPage,marketOwner,marketRow;
        long marketFlat;
        bool marketMenu,marketFocus,wantFocus;
        readonly Stack<(int page,long flat,int owner,int row)> marketTrail=new();
        int MarketPage=>salesOpen?SalesPage:marketPage;
        bool MarketTyping=>TalkTyping||panel==Panel.Housing&&MarketPage==SearchPage&&marketFocus;
        void ShowMarket(int page){
            if(panel!=Panel.Housing)Open(Panel.Housing);
            marketMenu=marketFocus=false;marketTrail.Clear();marketRow=0;GUI.FocusControl(null);
            salesOpen=page==SalesPage;marketPage=salesOpen?0:page;
            if(!salesOpen)return;
            showListings=true;trackedListing=listingIndex=listingGroup=bidPage=0;trackedAddress=0;showLinked=showBids=false;saleOffset=0;
        }
        void Drill(int page,long flat,int owner){
            if(panel!=Panel.Housing){Open(Panel.Housing);marketTrail.Clear();marketPage=0;salesOpen=false;}
            marketTrail.Push((MarketPage,marketFlat,marketOwner,marketRow));
            salesOpen=marketFocus=false;marketPage=page;marketFlat=flat;marketOwner=owner;marketRow=0;GUI.FocusControl(null);
        }
        void OpenFlat(long flat)=>Drill(FlatPage,flat,0);
        void OpenOwner(int id){if(id!=0)Drill(OwnerPage,0,id);}
        void MarketBack(){
            var last=marketTrail.Count>0?marketTrail.Pop():default;
            salesOpen=last.page==SalesPage;marketPage=salesOpen?0:last.page;
            marketFlat=last.flat;marketOwner=last.owner;marketRow=last.row;
        }
        string OwnerName(int id)=>id==0?"—":id<0?HousingBook.Name(id):FamilyName(id);
        void LocateHome(long address){
            if(address<0){GoToLot((int)(-1-address));return;}
            goal=sim.Homes.Door(address)+Vector3.up*7;goalTilt=46;goalDistance=164;
        }

        // ---- Shared pieces ---------------------------------------------
        void Segment(Vector2 a,Vector2 b,float width,Color c){
            var d=b-a;var old=GUI.matrix;
            // Rotate in logical points before applying the HUD scale.
            GUI.matrix=old*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.AngleAxis(Atan2(d.y,d.x)*Rad2Deg,Vector3.forward),Vector3.one);
            Fill(R(0,-width/2,d.magnitude,width),c);
            GUI.matrix=old;
        }
        void Pager(float x,float y,int count,int size){
            int last=Max(0,(count-1)/size);
            marketRow=Clamp(marketRow,0,last);
            if(marketRow>0&&Button(R(x,y,87,32),"‹ Prev"))marketRow--;
            Txt(R(x+88,y,130,32),$"{marketRow+1:N0} / {last+1:N0}",14,White,true,1);
            if(marketRow<last&&Button(R(x+219,y,87,32),"Next ›"))marketRow++;
        }
        void MarketStat(float x,float y,string label,string value,Color? c=null){
            Txt(R(x,y,170,23),label,14,Muted);Txt(R(x+140,y,166,23),value,14,c??White,true,2);
        }
        bool MarketLink(float x,float y,string label,string value,string hint){
            var r=R(x-5,y,316,24);
            if(r.Contains(mouseUI))Fill(r,Soft,6);
            Txt(R(x,y,120,23),label,14,Muted);Txt(R(x+96,y,210,23),ParisShort(value,27)+"  ›",14,Mint,true,2);
            return Action(r,hint);
        }
        void MarketPair(float x,float y,string a,string b,string va,string vb,Color? c=null){
            Fill(R(x,y,148,62),Soft,10);Fill(R(x+158,y,148,62),Soft,10);
            Txt(R(x+11,y+6,132,20),a,12,Muted,true);Txt(R(x+169,y+6,132,20),b,12,Muted,true);
            Txt(R(x+11,y+26,132,29),va,18,White,true);Txt(R(x+169,y+26,132,29),vb,18,c??Mint,true);
        }
        static string Millions(long v)=>(v<0?"−$":"$")+(Math.Abs(v)>=1000000000?(Math.Abs(v)/1e9).ToString("0.0")+"bn":
            Math.Abs(v)>=1000000?(Math.Abs(v)/1e6).ToString("0.0")+"m":Math.Abs(v)>=10000?(Math.Abs(v)/1000).ToString("N0")+"k":Math.Abs(v).ToString("N0"));
        static string Rate(int points)=>(points/100f).ToString("0.00")+"%";
        static string ConditionName(int c)=>c>=85?"Excellent":c>=70?"Good":c>=50?"Fair":c>=35?"Worn":"Poor";

        // The current page name opens the list of pages.
        bool MarketHeader(float x,float y){
            int page=MarketPage;
            if(marketTrail.Count>0){if(Button(R(x+121,y-60,68,34),"‹ Back")){MarketBack();return true;}}
            else if(Button(R(x+111,y-60,page==PlacesPage&&!marketMenu?138:82,34),(marketMenu?"Close":MenuRow(page)<marketPages.Length?marketPages[MenuRow(page)].name:"Market")+"  ›",marketMenu))marketMenu=!marketMenu;
            if(!marketMenu)return false;
            for(int i=0;i<marketPages.Length;i++){
                var r=R(x,y+i*PageRow,306,PageRow-3);
                ListRow(r,MenuPage(i)==page);
                Txt(R(x+12,r.y+1,280,22),marketPages[i].name,15,White,true);
                Txt(R(x+12,r.y+21,280,19),marketPages[i].detail,12,Muted);
                int open=i==PlansPage?WaitingPlans():0;
                if(open>0)Txt(R(x+180,r.y,114,r.height),open.ToString("N0")+" waiting",13,Gold,true,2);
                if(Action(r)){ShowMarket(MenuPage(i));return true;}
            }
            return true;
        }
        void DrawMarketPage(float x,float y){
            switch(MarketPage){
                case SearchPage:HomeSearch(x,y);break;
                case SalesPage:SalesSheet(x,y);break;
                case TrendsPage:TrendSheet(x,y);break;
                case BanksPage:BankSheet(x,y);break;
                case OwnersPage:OwnerList(x,y);break;
                case BuildersPage:BuilderSheet(x,y);break;
                case PlansPage:PlansSheet(x,y);break;
                case PlanPage:PlanSheet(x,y);break;
                case PolicyPage:PolicySheet(x,y);break;
                case MapsPage:MapSheet(x,y);break;
                case FlatPage:FlatSheet(x,y);break;
                case BuildingPage:BuildingSheet(x,y);break;
                case OwnerPage:OwnerSheet(x,y);break;
                case PlacesPage:PlacesSheet(x,y);break;
                case PlacePage:PlaceSheet(x,y);break;
            }
        }

        // ---- Search ----------------------------------------------------
        static readonly string[] homeTypes={"All types","Houses","Apartments"},homeSorts={"Lowest price","Highest price","Newest","Best yield","Best condition","Largest"};
        static readonly int[] bedSteps={0,2,3,4,5},areaSteps={0,50,75,100,150},saleLimits={0,150000,250000,400000,600000,1000000},rentLimits={0,600,900,1300,1800,2500};
        string homeQuery="";
        bool findRent;
        int homeType,homeBeds,homeArea,homeLimit,homeSort,advertVersion=-1;
        readonly List<HousingMarket.Advert> adverts=new(),homesFound=new();
        void FilterHomes(){
            homesFound.Clear();
            int limit=(findRent?rentLimits:saleLimits)[homeLimit];
            string text=homeQuery.Trim();
            foreach(var a in adverts){
                int cost=findRent?a.rent:a.price;
                if(a.sale==findRent||a.beds<bedSteps[homeBeds]||a.area<areaSteps[homeArea]||limit>0&&cost>limit||
                   homeType==1&&a.homes>2||homeType==2&&a.homes<=2)continue;
                if(text.Length>0&&sim.Homes.FlatLabel(a.flat).IndexOf(text,StringComparison.OrdinalIgnoreCase)<0&&
                   OwnerName(a.owner).IndexOf(text,StringComparison.OrdinalIgnoreCase)<0)continue;
                homesFound.Add(a);
            }
            bool rent=findRent;
            long Key(HousingMarket.Advert a)=>homeSort switch{
                0=>rent?a.rent:a.price,1=>-(rent?a.rent:a.price),2=>-a.opened,3=>-(long)a.rent*1000000/Max(1,a.price),4=>-a.condition,_=>-a.area};
            homesFound.Sort((a,b)=>{int order=Key(a).CompareTo(Key(b));return order!=0?order:a.flat.CompareTo(b.flat);});
        }
        void RefreshAdverts(){
            if(advertVersion==sim.Homes.Edition)return;
            advertVersion=sim.Homes.Edition;sim.Homes.Adverts(adverts);FilterHomes();
        }
        void HomeSearch(float x,float y){
            RefreshAdverts();
            branchField??=new GUIStyle(GUI.skin.textField){font=normal,fontSize=16,alignment=TextAnchor.MiddleLeft,
                padding=new RectOffset(11,9,0,0),normal={background=null,textColor=White},focused={background=null,textColor=White}};
            var field=R(x,y,306,34);Fill(field,Recess,6);
            if(marketFocus&&Event.current.type==EventType.KeyDown&&(Event.current.keyCode==KeyCode.Escape||Event.current.keyCode==KeyCode.Return)){
                marketFocus=false;GUI.FocusControl(null);Event.current.Use();
            }
            if(Event.current.type==EventType.MouseDown){
                marketFocus=field.Contains(mouseUI);wantFocus=marketFocus;
                if(!marketFocus)GUI.FocusControl(null);
            }
            GUI.SetNextControlName("market-search");
            string text=GUI.TextField(field,homeQuery,40,branchField);
            if(wantFocus){GUI.FocusControl("market-search");wantFocus=false;}
            if(homeQuery==""&&!marketFocus)Txt(R(x+12,y,280,34),"Search a place or an owner",14,Muted);
            bool changed=text!=homeQuery;homeQuery=text;
            void Cycle(ref int value,int count){value=(value+1)%count;changed=true;}
            if(Button(R(x,y+42,148,30),"For sale",!findRent)&&findRent){findRent=false;homeLimit=0;changed=true;}
            if(Button(R(x+158,y+42,148,30),"To rent",findRent)&&!findRent){findRent=true;homeLimit=0;changed=true;}
            if(Button(R(x,y+76,98,30),homeTypes[homeType],homeType>0))Cycle(ref homeType,homeTypes.Length);
            if(Button(R(x+104,y+76,98,30),homeBeds==0?"Any beds":bedSteps[homeBeds]+"+ beds",homeBeds>0))Cycle(ref homeBeds,bedSteps.Length);
            if(Button(R(x+208,y+76,98,30),homeArea==0?"Any size":areaSteps[homeArea]+"+ m²",homeArea>0))Cycle(ref homeArea,areaSteps.Length);
            int limit=(findRent?rentLimits:saleLimits)[homeLimit];
            if(Button(R(x,y+110,148,30),limit==0?"Any price":"Up to "+Money(limit),homeLimit>0))Cycle(ref homeLimit,saleLimits.Length);
            if(Button(R(x+158,y+110,148,30),homeSorts[homeSort],homeSort>0))Cycle(ref homeSort,homeSorts.Length);
            if(changed){marketRow=0;FilterHomes();}
            Txt(R(x,y+144,306,22),homesFound.Count==1?"1 home":homesFound.Count.ToString("N0")+" homes",13,Mint,true);
            if(homesFound.Count==0){
                Txt(R(x,y+176,306,50),adverts.Count==0?"Every home is taken. Zone more homes.":
                    !(findRent?adverts.Exists(a=>!a.sale):adverts.Exists(a=>a.sale))?findRent?"Nothing to rent today.":"Nothing for sale today.":
                    "No homes match. Widen a filter.",14,Muted);return;
            }
            const int rows=6;
            Pager(x,y+452,homesFound.Count,rows);
            for(int i=0;i<rows&&marketRow*rows+i<homesFound.Count;i++){
                var a=homesFound[marketRow*rows+i];
                var r=R(x,y+170+i*46,306,44);
                ListRow(r);
                Txt(R(x+6,r.y+2,205,22),ParisShort(sim.Homes.FlatLabel(a.flat),28),14,White,true);
                Txt(R(x+206,r.y+2,94,22),findRent?Money(a.rent)+"/mo":Money(a.price),14,Gold,true,2);
                string more=findRent?a.owner==HousingBook.Authority?"Public home":"":(a.rent*1200f/Max(1,a.price)).ToString("0.0")+"% yield";
                Txt(R(x+6,r.y+23,205,18),$"{a.beds} beds  ·  {a.area} m²  ·  {ConditionName(a.condition)}",12,Muted);
                Txt(R(x+206,r.y+23,94,18),!findRent&&wallet.Day-a.opened>0&&homeSort==2?wallet.Day-a.opened+"d listed":more,12,Muted,false,2);
                if(Action(r,OwnerName(a.owner))){OpenFlat(a.flat);LocateHome(Flat.Address(a.flat));return;}
            }
        }

        // ---- One home --------------------------------------------------
        static readonly string[] deedNames={"Sold","Bought by tenant","Inherited","To estate","Foreclosed","Built","Sold with tenant","Bought by newcomer","Sold off plan"};
        void FlatSheet(float x,float y){
            var market=sim.Homes;var book=sim.Book;
            long address=Flat.Address(marketFlat);
            var q=market.QuoteAt(address);
            int unit=Flat.Unit(marketFlat);
            if(q.Units<=unit&&!book.Occupant(marketFlat,out _)){Txt(R(x,y,306,60),"This home no longer exists.",14,Muted);return;}
            bool lived=book.Occupant(marketFlat,out var h);
            // A joined home is recorded under its first flat.
            if(lived)marketFlat=Flat.Key(address,h.Unit-1);
            int day=wallet.Day,since=book.RenovatedDay(marketFlat),quality=Flat.Quality(marketFlat,since,day),width=1+(lived?h.ExtraUnits:0);
            int price=lived?h.Price:Flat.Worth(q.Price,quality),rent=lived?h.Rent:Flat.Worth(q.Rent,quality);
            int condition=Flat.Condition(marketFlat,since,day),energy=Flat.Energy(marketFlat,since,day)*width,owner=book.Owner(marketFlat);
            Txt(R(x,y,226,26),ParisShort(market.FlatLabel(marketFlat),29),16,White,true);
            if(Button(R(x+236,y-3,70,30),"Locate"))LocateHome(address);
            if(Action(R(x,y+26,306,22),"See every home in this building")){Drill(BuildingPage,marketFlat,0);return;}
            Txt(R(x,y+26,306,22),$"{q.Area*width} m²   ·   1 of {q.Units} in the building  ›",13,Mint);
            MarketPair(x,y+54,"Estimated value",lived&&!h.Owner&&!h.Homeless?"Rent paid":"Market rent",Money(price),Money(rent));
            y+=122;
            if(MarketLink(x,y,"Owner",OwnerName(owner),"Open the owner’s homes")){if(owner>0&&lived&&h.Owner)OpenConnection(owner,true);else OpenOwner(owner);return;}
            y+=25;
            if(lived){if(MarketLink(x,y,h.Owner?"Residents":h.Homeless?"In lodging":"Tenant",FamilyName(h.Lead)+(h.Members>1?" +"+(h.Members-1):""),"Follow this household")){OpenConnection(h.Lead,true);return;}}
            else MarketStat(x,y,"Occupied","Vacant",Gold);
            y+=25;
            MarketStat(x,y,"Condition",ConditionName(condition)+"  ·  "+condition+" / 100",condition<50?Rose:White);y+=25;
            MarketStat(x,y,"Energy",Flat.Label(energy/width)+"  ·  "+Money(energy)+" / mo");y+=25;
            foreach(var w in book.works){
                if(w.stay==marketFlat){MarketStat(x,y,"Lent to a family",$"{w.end-day}d left",Gold);y+=25;break;}
                if(w.flat!=marketFlat)continue;
                MarketStat(x,y,"Renovation",$"{w.end-day}d left  ·  {Money(w.cost)}",Gold);y+=25;
                if(w.stay!=0){if(MarketLink(x,y,"Family staying at",ParisShort(market.FlatLabel(w.stay),24),"Open their temporary home")){Drill(FlatPage,w.stay,0);return;}y+=25;}
                break;
            }
            book.titles.TryGetValue(marketFlat,out var title);
            int debt=lived&&h.Owner?h.Debt:title.debt,loan=lived&&h.Owner?h.Loan:title.loan,payment=lived&&h.Owner?h.Mortgage:title.payment;
            if(debt>0){
                int bank=Max(0,Loan.Bank(loan));
                if(MarketLink(x,y,"Mortgage",Money(debt)+"  "+Rate(Loan.Rate(loan)),HousingBook.Name(HousingBook.Lenders-bank)+(Loan.Variable(loan)?", variable rate":", fixed rate")+", "+Loan.Years(loan)+" years")){OpenOwner(HousingBook.Lenders-bank);return;}
                y+=25;
            }
            if(lived&&!h.Owner&&!h.Homeless){MarketStat(x,y,"Lease",$"{h.MonthsLeft} mo left  ·  {Money(h.Deposit)} deposit");y+=25;}
            if(!(lived&&h.Owner)){
                var rules=book.Policy;
                int costs=(int)(price/1500+price/6000+(long)price*(rules.propertyTax+rules.landTax/2+(lived?0:rules.vacancyTax)+(owner>0?rules.secondHomeTax:0))/12000)+(debt>0?payment:0);
                int net=(lived?rent:0)-costs;
                MarketStat(x,y,"Owner’s month",Money(lived?rent:0)+" − "+Money(costs));y+=25;
                MarketStat(x,y,"Return on value",(net*1200f/Max(1,price)).ToString("0.0")+"% a year",net<0?Rose:Mint);y+=25;
            }
            foreach(var a in wallet.ParisListings??Array.Empty<ParisListing>()){
                bool selling=a.sale.seller!=0&&a.fromUnit>0&&a.FromFlat==marketFlat,buying=a.purchase.seller!=0&&a.toUnit>0&&a.ToFlat==marketFlat;
                if(!selling&&!buying)continue;
                var d=selling?a.sale:a.purchase;
                if(MarketLink(x,y,a.closingDay>0?"Closing":"For sale",a.closingDay>0?Money(d.accepted.final)+"  day "+(a.closingDay+1):Money(d.ask)+"  "+(day-a.opened)+"d",
                    $"{a.viewings} viewings, {d.Count} offers")){
                    marketTrail.Clear();ShowMarket(SalesPage);trackedListing=a.id;trackedAddress=a.id==0?a.to:0;return;
                }
                y+=25;break;
            }
            Fill(R(x,y+6,306,1),Line);y+=12;
            Txt(R(x,y,306,20),"Ownership history",13,Mint,true);y+=21;
            int row=0;
            for(int i=book.LastDeed(marketFlat);i>=0&&row<3;i=book.deeds[i].prior,row++,y+=20){
                var d=book.deeds[i];
                Txt(R(x,y,196,19),$"Day {d.day+1}  ·  {deedNames[(int)d.kind]}",12,Pearl);
                Txt(R(x+190,y,116,19),d.price>0?Money(d.price):"—",12,White,true,2);
                if(R(x,y,306,19).Contains(mouseUI))tip=OwnerName(d.seller)+"  ›  "+OwnerName(d.buyer);
            }
            if(row==0){Txt(R(x,y,306,19),title.since>0?"Held since day "+(title.since+1):"No change of owner since the city began",12,Muted);y+=20;}
            int zone=market.MarketZone(address);row=0;
            var trades=wallet.ParisTrades??Array.Empty<ParisTrade>();
            for(int i=trades.Length-1;i>=0&&row<2;i--){
                var t=trades[i];
                if(market.QuoteAt(t.address).Units==0||market.MarketZone(t.address)!=zone||t.address==address&&t.unit==unit+1)continue;
                if(row++==0){Txt(R(x,y+3,306,20),"Nearby sales",13,Mint,true);y+=24;}
                Txt(R(x,y,196,19),ParisShort(market.FlatLabel(Flat.Key(t.address,Max(0,t.unit-1))),30),12,Pearl);
                Txt(R(x+190,y,116,19),Money(t.price),12,White,true,2);
                if(t.unit>0&&Action(R(x,y,306,19),"Day "+(t.day+1)+", compare this home")){OpenFlat(Flat.Key(t.address,t.unit-1));return;}
                y+=20;
            }
        }
        void BuildingSheet(float x,float y){
            var market=sim.Homes;var book=sim.Book;
            long address=Flat.Address(marketFlat);
            var q=market.QuoteAt(address);
            int units=Min(q.Units,Flat.Room),owned=0,let=0;
            market.Range(address,out int first,out int count);
            for(int i=first;i<first+count;i++){var h=market.At(i);if(h.Owner)owned+=1+h.ExtraUnits;else if(!h.Homeless)let+=1+h.ExtraUnits;}
            Txt(R(x,y,226,26),ParisShort(market.AddressLabel(address),29),16,White,true);
            if(Button(R(x+236,y-3,70,30),"Locate"))LocateHome(address);
            int built=book.BuiltDay(address);
            Txt(R(x,y+27,306,21),$"{owned} owned   ·   {let} rented   ·   {Max(0,units-owned-let)} empty"+(built>0?"   ·   Built day "+(built+1):""),13,Mint);
            const int rows=10;
            Pager(x,y+452,units,rows);
            for(int i=0;i<rows&&marketRow*rows+i<units;i++){
                long flat=Flat.Key(address,marketRow*rows+i);
                bool lived=book.Occupant(flat,out var h);
                var r=R(x,y+56+i*39,306,37);
                ListRow(r);
                Txt(R(x+6,r.y,54,37),"Flat "+(Flat.Unit(flat)+1),13,White,true);
                Txt(R(x+62,r.y+1,165,19),ParisShort(OwnerName(book.Owner(flat)),25),12,Pearl);
                Txt(R(x+62,r.y+18,165,17),lived?h.Owner?"Lives here":h.Homeless?"Lodging elsewhere":ParisShort("Let to "+FamilyName(h.Lead),27):"Empty",11,lived?Muted:Gold);
                Txt(R(x+222,r.y,78,37),lived&&!h.Owner&&!h.Homeless?Money(h.Rent)+"/mo":Money(lived?h.Price:Flat.Worth(q.Price,Flat.Quality(flat,book.RenovatedDay(flat),wallet.Day))),13,Gold,true,2);
                if(Action(r)){OpenFlat(flat);return;}
            }
        }

        // ---- Owners ----------------------------------------------------
        readonly List<long> portfolio=new();
        (int owner,int version) portfolioKey;
        (int version,int people,int homes,int largest) landlordCount=(-1,0,0,0);
        void OwnerList(float x,float y){
            if(landlordCount.version!=sim.Homes.Edition){
                var (people,homes,largest)=sim.Book.PrivateLandlords();
                landlordCount=(sim.Homes.Edition,people,homes,largest);
            }
            int live=0;foreach(var m in sim.Homes.Reports())live+=m.Owners;
            MarketPair(x,y,"Owner-occupied","Private landlords",live.ToString("N0"),landlordCount.homes.ToString("N0")+" homes");
            y+=70;
            if(landlordCount.largest!=0){if(MarketLink(x,y,$"{landlordCount.people:N0} people",FamilyName(landlordCount.largest),"Largest private landlord")){OpenOwner(landlordCount.largest);return;}}
            else MarketStat(x,y,"Landlords","None yet");
            y+=31;
            void Line2(int id){
                var (empty,rented)=sim.Homes.Portfolio(id);
                var r=R(x,y,306,30);ListRow(r);
                Txt(R(x+6,y,176,30),ParisShort(HousingBook.Name(id),26),13,White,true);
                Txt(R(x+178,y,122,30),$"{rented:N0} let  ·  {empty:N0} empty",12,Muted,false,2);
                if(Action(r)){OpenOwner(id);}
                y+=31;
            }
            Line2(HousingBook.Authority);
            for(int k=0;k<3;k++)Line2(HousingBook.Institutions-k);
            for(int k=0;k<HousingBook.Companies;k++)Line2(-1-k);
            Line2(HousingBook.Estate);
        }
        void OwnerSheet(float x,float y){
            int id=marketOwner;var book=sim.Book;
            Txt(R(x,y,306,26),ParisShort(OwnerName(id),32),17,White,true);
            if(portfolioKey!=(id,sim.Homes.Edition)){
                portfolioKey=(id,sim.Homes.Edition);book.Portfolio(id,portfolio,400);
            }
            string total=portfolio.Count>=400?"400+":portfolio.Count.ToString("N0");
            y+=30;
            void Row(string label,string value,Color? c=null){MarketStat(x,y,label,value,c);y+=24;}
            if(id>0){
                long rent=0,debt=0,value=0;
                foreach(long flat in portfolio){
                    if(book.Occupant(flat,out var h)){value+=h.Price;if(!h.Homeless)rent+=h.Rent;}
                    else{var q=sim.Homes.QuoteAt(Flat.Address(flat));value+=q.Price;}
                    if(book.titles.TryGetValue(flat,out var t))debt+=t.debt;
                }
                MarketPair(x,y,"Homes let","Rent a month",total,Millions(rent));y+=70;
                Row("Value of homes",Millions(value));Row("Loans on homes",Millions(debt));
                if(sim.Homes.Person(id,out _,out var own)){Row("Savings",Money(own.Savings));Row("Credit score",own.Credit==0?"No record yet":own.Credit+" / 100");}
                if(PrimaryButton(R(x,y+4,306,32),"Follow this person")){OpenConnection(id,true);return;}
                y+=44;
            }else if(HousingBook.IsBank(id)){
                int b=HousingBook.Lenders-id;var bank=book.banks[b];
                MarketPair(x,y,"Loans","Capital",Millions(bank.loans),(100f*book.BankCapital(b)/Max(1f,bank.loans)).ToString("0.0")+"%");y+=70;
                Row("Cash",Millions(bank.cash));Row("Interest earned",Millions(bank.interest),Mint);Row("Losses",Millions(bank.losses),bank.losses>0?Rose:White);
                Row("Loans made",bank.originated.ToString("N0"));Row("Refused / refinanced",$"{bank.rejections:N0} / {bank.refinanced:N0}");
                Row("Restructured",bank.restructured.ToString("N0"));Row("Foreclosures",bank.foreclosures.ToString("N0"),bank.foreclosures>0?Rose:White);
            }else{
                var o=book.Org(id);
                MarketPair(x,y,"Homes","Cash",total,Millions(o.cash),o.cash<0?Rose:Mint);y+=70;
                Row("Rent received",Millions(o.rents),Mint);Row("Repairs and insurance",Millions(o.costs));
                Row("Property taxes",Millions(o.taxes));Row("Loan interest",Millions(o.interest));
                Row("Homes bought / sold",$"{o.purchases:N0} / {o.unitsSold:N0}");Row("Sale proceeds",Millions(o.proceeds));
            }
            if(portfolio.Count==0){Txt(R(x,y+8,306,24),"No homes held today.",13,Muted);return;}
            const float foot=674;
            int rows=Max(1,(int)((foot-36-y)/36));
            Pager(x,foot-34,portfolio.Count,rows);
            for(int i=0;i<rows&&marketRow*rows+i<portfolio.Count;i++){
                long flat=portfolio[marketRow*rows+i];
                bool lived=book.Occupant(flat,out var h);
                var r=R(x,y+4+i*36,306,34);ListRow(r);
                Txt(R(x+6,r.y,204,34),ParisShort(sim.Homes.FlatLabel(flat),29),13,White,true);
                Txt(R(x+206,r.y,94,34),lived&&!h.Homeless?Money(h.Rent)+"/mo":"Empty",13,lived?Gold:Muted,true,2);
                if(Action(r)){OpenFlat(flat);LocateHome(Flat.Address(flat));return;}
            }
        }

        // ---- Trends ----------------------------------------------------
        static readonly string[] trendTabs={"Prices","Supply","Credit","Districts"};
        int trendTab;
        int districtVersion=-1;
        List<HousingMarket.District> districtList;
        void Chart(float x,float y,string title,Func<int,float> value,Func<float,string> show,Color tint){
            var points=wallet.HousingPoints;
            Txt(R(x,y,196,22),title,13,Muted,true);
            Txt(R(x+186,y,120,22),show(value(points.Length-1)),15,White,true,2);
            var box=R(x,y+25,306,86);Fill(box,Soft,7);
            float low=float.MaxValue,high=float.MinValue;
            for(int i=0;i<points.Length;i++){low=Min(low,value(i));high=Max(high,value(i));}
            float pad=Max((high-low)*.12f,Max(Abs(high)*.004f,.01f));low=Max(0,low-pad);high+=pad;
            Txt(R(x+6,y+27,60,16),show(high),10,Muted);Txt(R(x+6,y+93,60,16),show(low),10,Muted);
            Vector2 prev=default;
            float step=points.Length>1?226f/(points.Length-1):0;
            for(int i=0;i<points.Length;i++){
                var p=new Vector2(points.Length>1?x+70+i*step:x+183,y+105-74*InverseLerp(low,high,value(i)));
                if(i>0&&Event.current.type==EventType.Repaint)Segment(prev,p,2,tint);
                bool over=R(p.x-Max(4,step/2),box.y,Max(8,step),box.height).Contains(mouseUI);
                if(over||i==points.Length-1)Fill(R(p.x-3.5f,p.y-3.5f,7,7),over?White:tint,3.5f);
                if(over)tip="Day "+(points[i].day+1)+"   ·   "+show(value(i));
                prev=p;
            }
        }
        void TrendSheet(float x,float y){
            for(int i=0;i<4;i++)if(Button(R(x+i*77,y,75,30),trendTabs[i],trendTab==i)){trendTab=i;marketRow=0;}
            y+=42;
            if(trendTab==3){AreaSheet(x,y);return;}
            var p=wallet.HousingPoints;
            if(p==null||p.Length==0){Txt(R(x,y,306,60),"The first figures arrive at the end of the month.",14,Muted);return;}
            string Count(float v)=>v.ToString("N0");string Percent(float v)=>v.ToString("0.0")+"%";
            // Totals are cumulative, so a month is the step between two points.
            float Step(int i,Func<int,int> total)=>i==0?p[0].day<=31?total(0):0:Max(0,total(i)-total(i-1));
            if(trendTab==0){
                Chart(x,y,"Average price",i=>p[i].price,v=>Money((int)v),Mint);
                Chart(x,y+124,"Average rent",i=>p[i].rent,v=>Money((int)v),Gold);
                Chart(x,y+248,"Price in years of income",i=>p[i].price/(12f*Max(1,p[i].income)),v=>v.ToString("0.0"),Rose);
                Txt(R(x,y+374,306,40),"Affordability falls as the last line rises.",12,Muted);
            }else if(trendTab==1){
                Chart(x,y,"Empty homes",i=>100f*p[i].vacant/Max(1,p[i].units),Percent,Gold);
                Chart(x,y+124,"Homes on the market",i=>p[i].listings,Count,Mint);
                Chart(x,y+248,"Sales in the month",i=>Step(i,k=>p[k].sales),Count,Mint);
                var last=p[p.Length-1];
                Txt(R(x,y+374,306,22),$"{last.built:N0} homes built   ·   {last.waiting:N0} waiting for public homes",12,Muted);
            }else{
                Chart(x,y,"Fixed mortgage rate",i=>p[i].rate/100f,v=>v.ToString("0.00")+"%",Mint);
                Chart(x,y+124,"Foreclosures in the month",i=>Step(i,k=>p[k].foreclosures),Count,Rose);
                Chart(x,y+248,"Over 30% on housing",i=>100f*p[i].burdened/Max(1,p[i].households),Percent,Gold);
                var last=p[p.Length-1];
                Txt(R(x,y+374,306,22),$"{last.evictions:N0} evictions since the city began",12,Muted);
            }
        }
        void AreaSheet(float x,float y){
            if(districtVersion!=sim.Homes.Edition){districtVersion=sim.Homes.Edition;districtList=sim.Homes.Districts();}
            if(districtList==null||districtList.Count==0)return;
            const int rows=9;
            Pager(x,y+410,districtList.Count,rows);
            float top=districtList[0].price;
            for(int i=0;i<rows&&marketRow*rows+i<districtList.Count;i++){
                var d=districtList[marketRow*rows+i];
                var r=R(x,y+i*45,306,43);ListRow(r);
                Txt(R(x+6,r.y+1,200,21),ParisShort(sim.Region!=null?sim.Homes.AddressLabel(d.sample):"District "+sim.Homes.MarketZone(d.sample),27),13,White,true);
                Txt(R(x+202,r.y+1,98,21),Money(d.price),13,Gold,true,2);
                Fill(R(x+6,r.y+27,120*d.price/top,6),Mint,3);
                Txt(R(x+132,r.y+21,168,19),$"{Money(d.rent)}  ·  {100*Max(0,d.units-d.homes)/Max(1,d.units)}% empty  ·  {d.heat:+#;−#;0}",12,Muted,false,2);
                if(Action(r,"Demand pressure is on the right. Click to locate"))LocateHome(d.sample);
            }
        }

        // ---- Banks and builders ----------------------------------------
        void BankSheet(float x,float y){
            var book=sim.Book;
            MarketPair(x,y,"Fixed rate","Smallest deposit",Rate(book.FixedRate),book.MinDown(0)+"% down",wallet.HousingTight>0?Rose:Mint);
            y+=72;
            long loans=0,capital=0;int lost=0,refused=0;
            for(int b=0;b<HousingBook.Banks;b++){
                var bank=book.banks[b];
                loans+=bank.loans;capital+=book.BankCapital(b);lost+=bank.foreclosures;refused+=bank.rejections;
                var r=R(x,y,306,58);ListRow(r);
                Txt(R(x+8,y+4,290,23),HousingBook.Name(HousingBook.Lenders-b),15,White,true);
                Txt(R(x+8,y+29,290,21),$"{Millions(bank.loans)} lent   ·   {100f*book.BankCapital(b)/Max(1f,bank.loans):0.0}% capital   ·   {bank.foreclosures} lost",12,Muted);
                if(Action(r)){OpenOwner(HousingBook.Lenders-b);return;}
                y+=60;
            }
            y+=8;
            MarketStat(x,y,"Money lent",Millions(loans));MarketStat(x,y+25,"Bank capital",Millions(capital));
            MarketStat(x,y+50,"Foreclosures",lost.ToString("N0"),lost>0?Rose:White);MarketStat(x,y+75,"Loans refused",refused.ToString("N0"));
            Txt(R(x,y+102,306,22),wallet.HousingTight>0?"Losses made banks ask for more down.":"Banks lend at normal terms.",13,Muted);
        }
        void BuilderSheet(float x,float y){
            var book=sim.Book;
            MarketPair(x,y,"Homes built","Building pace",wallet.HousingBuilt.ToString("N0"),book.Appetite+"%",book.Appetite<80?Rose:Mint);
            if(R(x+158,y,148,62).Contains(mouseUI))tip="Loan rates, empty homes and policy set how often sites start";
            y+=68;
            for(int k=0;k<HousingBook.DeveloperCount;k++){
                int id=HousingBook.Developers-k,sites=0;
                foreach(var p in book.projects)if(p.developer==id&&!p.finished)sites++;
                var r=R(x,y,306,35);ListRow(r);
                var plan=HousingBook.StrategyOf(id);var past=book.RecordOf(id);
                Txt(R(x+6,y+1,176,19),HousingBook.Name(id),13,White,true);
                Txt(R(x+170,y+1,130,19),$"{sites} {(sites==1?"site":"sites")}  ·  {Millions(book.Org(id).cash)}",12,book.Org(id).cash<0?Rose:Muted,false,2);
                Txt(R(x+6,y+18,170,17),plan.Builds,11,Muted);
                Txt(R(x+160,y+18,140,17),$"{past.finished:N0} done, {past.late:N0} late, {past.failed:N0} failed",11,past.failed>0?Rose:Muted,false,2);
                if(Action(r,"Prefers "+plan.Seeks+$". Bought {past.bought:N0} sites, outbid {past.outbid:N0} times")){OpenOwner(id);return;}
                y+=36;
            }
            Txt(R(x,y+6,306,22),$"{wallet.HousingRenovated:N0} renovated  ·  {wallet.HousingPresold:N0} sold off plan  ·  {wallet.HousingBankruptcies:N0} failed",13,Mint);
            y+=32;
            var works=book.projects.FindAll(p=>!p.addition);
            if(works.Count==0){Txt(R(x,y,306,24),"No building sites.",13,Muted);return;}
            const int rows=4;
            Pager(x,y+150,works.Count,rows);
            for(int i=0;i<rows&&marketRow*rows+i<works.Count;i++){
                var p=works[marketRow*rows+i];
                var r=R(x,y+i*37,306,35);ListRow(r);
                Txt(R(x+6,r.y+1,200,18),ParisShort(sim.Homes.AddressLabel(p.address),28),13,White,true);
                Txt(R(x+206,r.y+1,94,18),p.units>0?HomeCount(p.units):p.posts+" jobs",12,Pearl,false,2);
                int done=p.finished?100:Clamp((int)(100L*p.paid/Max(1,p.cost)),0,99);
                Txt(R(x+6,r.y+17,200,16),ParisShort(HousingBook.Name(p.developer),24)+(p.failed?"  ·  Rescued":""),11,Muted);
                Txt(R(x+186,r.y+17,114,16),p.stage!=SiteStage.None?SiteStatus(p):p.finished?"Selling":p.Planning(wallet.Day)?$"Planning, {p.start-wallet.Day}d":done+"% of "+Millions(p.cost),11,p.finished?Mint:Gold,false,2);
                if(Action(r,p.debt>0?Millions(p.debt)+" loan from "+HousingBook.Name(HousingBook.Lenders-Max(0,Loan.Bank(p.loan)))+", land "+Millions(p.land):p.plan!=PlanState.Settled?"Review the plans":"No loan left")){
                    LocateHome(p.address);if(p.plan!=PlanState.Settled)OpenPlan(p.address);
                    return;
                }
            }
        }

        // ---- Permits ---------------------------------------------------
        int planSocial,planLevy,planLevel;
        string SiteStatus(HousingProject p)=>p.stage switch{
            SiteStage.Land=>"Owns the site",SiteStage.Proposed=>PlanStatus(p),SiteStage.Clearing=>"Tenants leaving",_=>"Starts tomorrow"};
        int WaitingPlans(){int n=0;foreach(var p in sim.Book.projects)if(p.plan==PlanState.Waiting)n++;return n;}
        void OpenPlan(long address){
            int i=sim.Book.PlanAt(address);
            if(i<0)return;
            planSocial=sim.Book.projects[i].social;planLevy=sim.Book.projects[i].levy;planLevel=sim.Book.projects[i].level;
            Drill(PlanPage,address,0);
        }
        string PlanStatus(HousingProject p)=>p.plan==PlanState.Approved?"Approved":p.plan==PlanState.Refused?"Refused":
            p.stage!=SiteStage.None?$"Expires in {Max(1,p.start-wallet.Day)}d":sim.Book.Held(p)?$"On hold, {p.filed+HousingBook.HoldDays-wallet.Day}d":$"Passes in {Max(1,p.start-wallet.Day)}d";
        static string HomeCount(int n)=>n.ToString("N0")+(n==1?" home":" homes");
        void PlansSheet(float x,float y){
            var book=sim.Book;ref var policy=ref book.Policy;
            var plans=book.projects.FindAll(p=>p.plan!=PlanState.Settled);
            plans.Sort((a,b)=>a.start!=b.start?a.start.CompareTo(b.start):a.address.CompareTo(b.address));
            MarketPair(x,y,"Waiting","Building pace",WaitingPlans().ToString("N0"),book.Appetite+"%",book.Appetite<80?Rose:Mint);
            if(R(x+158,y,148,62).Contains(mouseUI))tip="Refusing plans makes builders start fewer homes for months";
            y+=70;
            Txt(R(x,y,306,22),"Plans you do not answer",13,Muted,true);
            string[] rules={"Pass","Hold "+HousingBook.LargePlan+"+","Hold all"};
            for(int i=0;i<3;i++){
                var r=R(x+i*103,y+25,100,30);
                if(r.Contains(mouseUI))tip=i==0?"They pass when their time is up":
                    (i==1?$"Plans with {HousingBook.LargePlan} homes or more":"All plans")+$" wait for you. Builders give up after {HousingBook.HoldDays} days";
                if(Button(r,rules[i],policy.holdPlans==i))policy.holdPlans=i;
            }
            y+=68;
            Txt(R(x,y,306,22),$"{wallet.HousingApproved:N0} approved  ·  {wallet.HousingRefused:N0} refused  ·  {wallet.HousingWithdrawn:N0} withdrawn",13,Mint);
            y+=30;
            if(plans.Count==0){Txt(R(x,y,306,48),"No plans to review. Zone land for homes,\nor wait for a developer to propose a site.",13,Muted);return;}
            const int rows=6;
            for(int i=0;i<rows&&marketRow*rows+i<plans.Count;i++){
                var p=plans[marketRow*rows+i];
                var r=R(x,y+i*43,306,41);ListRow(r);
                Txt(R(x+8,r.y+2,190,20),ParisShort(sim.Homes.AddressLabel(p.address),26),13,White,true);
                Txt(R(x+198,r.y+2,100,20),p.units>0?HomeCount(p.units):p.posts+" jobs",13,Pearl,true,2);
                Txt(R(x+8,r.y+21,180,18),ParisShort(p.stage!=SiteStage.None?HousingBook.StrategyOf(p.developer).Builds:HousingBook.Name(p.developer),25),12,p.stage!=SiteStage.None?Mint:Muted);
                Txt(R(x+178,r.y+21,120,18),PlanStatus(p),12,p.plan==PlanState.Approved?Mint:p.plan==PlanState.Refused?Rose:Gold,true,2);
                if(Action(r,p.stage!=SiteStage.None?"Review this proposal. Nothing changes without your approval":"Review these plans")){OpenPlan(p.address);LocateHome(p.address);return;}
            }
            y+=rows*43+6;
            Pager(x,y,plans.Count,rows);
            // Proposals can cost people their home, so each needs its own answer.
            if(plans.Exists(p=>p.plan==PlanState.Waiting&&p.stage==SiteStage.None)&&Button(R(x,y+40,306,32),"Approve all waiting plans"))
                foreach(var p in plans)if(p.plan==PlanState.Waiting&&p.stage==SiteStage.None)book.Decide(p.address,true);
        }
        void PlanSheet(float x,float y){
            var book=sim.Book;int at=book.PlanAt(marketFlat);
            Txt(R(x,y,306,26),ParisShort(sim.Homes.AddressLabel(marketFlat),32),17,White,true);
            y+=30;
            if(at<0){Txt(R(x,y,306,24),"This plan has been settled.",14,Muted);return;}
            var p=book.projects[at];
            if(p.stage!=SiteStage.None){ProposalSheet(x,y,p);return;}
            var near=sim.Homes.Nearby(p.address);
            if(MarketLink(x,y,"Builder",HousingBook.Name(p.developer),"See the finances of this company")){OpenOwner(p.developer);return;}
            y+=30;
            MarketPair(x,y,"New homes","Price of each",p.units.ToString("N0"),Money(p.price),Gold);y+=70;
            void Row(string label,string value,Color? c=null){MarketStat(x,y,label,value,c);y+=24;}
            var m=sim.Homes.LocalMarket(p.address);
            int empty=100*Max(0,m.Units-m.Households)/Max(1,m.Units);
            Row(p.address<0?"Empty homes in the city":"Empty homes in the suburbs",empty+"%",empty<4?Rose:White);
            Row("Street traffic",near.traffic+"%",near.traffic>60?Rose:White);
            Row("School and clinic",(near.school?"School":"No school")+" / "+(near.clinic?"clinic":"no clinic"),near.school&&near.clinic?White:Rose);
            Row("Building cost",Millions(p.cost));
            y+=8;
            Txt(R(x,y,306,22),"Your terms",13,Muted,true);y+=25;
            void Term(string name,ref int value,int least,int step,int most,string show,string effect){
                Txt(R(x,y,150,30),name,13,Pearl);
                if(R(x,y,150,30).Contains(mouseUI))tip=effect;
                if(value>least&&Button(R(x+150,y,29,28),"−"))value=Max(least,value-step);
                Txt(R(x+179,y,98,29),show,13,value==0?Muted:Mint,true,1);
                if(value<most&&Button(R(x+277,y,29,28),"+"))value=Min(most,value+step);
                y+=33;
            }
            // The city rule on affordable homes is the lowest a permit can ask.
            var plain=p;plain.social=0;int rule=book.Social(plain);
            planSocial=Max(planSocial,rule);
            Term("Homes for the public",ref planSocial,rule,1,p.units,planSocial==0?"None":planSocial+" of "+p.units,"The housing office gets these homes for free");
            Term("Payment to the city",ref planLevy,0,HousingBook.LevyStep,HousingBook.MostLevy,planLevy==0?"None":Millions((long)p.cost*planLevy/100),"A one-time share of the building cost");
            int asked=planSocial>rule?planSocial:0;
            int margin=book.Margin(p,planSocial,planLevy),need=book.Hurdle(p.address);
            bool agrees=book.Accepts(p,asked,planLevy);
            Row("Builder’s profit",margin+"%",agrees?Mint:Rose);
            Txt(R(x,y,306,22),agrees?asked==0&&planLevy==0?"No terms. The builder will start.":$"The builder accepts {need}% or more.":$"The builder needs {need}% and would walk away.",13,agrees?Muted:Rose);
            y+=32;
            if(p.plan!=PlanState.Waiting){
                bool yes=p.plan==PlanState.Approved;
                Txt(R(x,y,306,22),yes?book.Accepts(p,p.social,p.levy)?"Approved. Work starts tomorrow.":"Approved. The builder will walk away.":"Refused. The plot clears tomorrow.",14,yes?Mint:Rose,true);
            }else Txt(R(x,y,306,22),book.Held(p)?$"On hold. The builder waits {p.filed+HousingBook.HoldDays-wallet.Day} more days.":
                p.start-wallet.Day<=1?"Passes tomorrow without an answer.":$"Passes in {p.start-wallet.Day} days without an answer.",13,Gold,true);
            y+=30;
            if(PrimaryButton(R(x,y,149,38),"Approve"))book.Decide(p.address,true,asked,planLevy);
            var no=R(x+157,y,149,38);
            if(no.Contains(mouseUI))tip=$"The plot stays empty for {HousingBook.RefusedDays} days";
            if(Button(no,"Refuse"))book.Decide(p.address,false);
        }
        // A company wants to build on a site that it owns.
        void ProposalSheet(float x,float y,HousingProject filed){
            var book=sim.Book;var plan=HousingBook.StrategyOf(filed.developer);
            if(planLevel<1||planLevel>filed.top)planLevel=filed.level;
            var p=book.Lower(filed,planLevel);
            y-=4;
            if(MarketLink(x,y,"Company",HousingBook.Name(p.developer),"See the finances of this company")){OpenOwner(p.developer);return;}
            y+=24;
            Txt(R(x,y,306,20),plan.Builds,14,Mint,true);y+=23;
            int jobs=book.Jobs(p);
            MarketPair(x,y,p.units>0?"New homes":"New jobs",p.units>0?"Price of each":"Size",p.units>0?p.units.ToString("N0"):jobs.ToString("N0"),
                p.units>0?Money(p.price):(jobs*UpgradeCase.PostArea).ToString("N0")+" m²",Gold);y+=67;
            void Row(string label,string value,Color? c=null){MarketStat(x,y,label,value,c);y+=21;}
            var old=tiles[(int)(-1-p.address)];
            Row("Replaces",p.was==Kind.Empty?"Open land":ParisShort(old.design>0?Catalog.Choice(old.kind,old.design):RealRegion.Title(null,old),22));
            int staff=Catalog.Business(p.was)?old.people:0;
            Row(staff>0?"Workers who lose jobs":"Households that move",staff+p.families==0?"None":(staff+p.families).ToString("N0"),staff+p.families>0?Rose:White);
            Row("Height",Storeys(p)+" floors"+(p.units>0&&jobs>0?$", {jobs:N0} jobs":""));
            Row("Building cost",Millions(p.cost));
            Row("City tax a month",Money(book.TaxOf(p)),Mint);
            y+=5;
            Txt(R(x,y,306,21),"Your terms",13,Muted,true);y+=22;
            bool Term(string name,ref int value,int least,int step,int most,string show,string effect){
                int old=value;
                Txt(R(x,y,150,29),name,13,Pearl);
                if(R(x,y,150,29).Contains(mouseUI))tip=effect;
                if(value>least&&Button(R(x+150,y,29,28),"−"))value=Max(least,value-step);
                Txt(R(x+179,y,98,28),show,13,value==0?Muted:Mint,true,1);
                if(value<most&&Button(R(x+277,y,29,28),"+"))value=Min(most,value+step);
                y+=31;return value!=old;
            }
            var plain=p;plain.social=0;int rule=book.Social(plain);
            planSocial=Clamp(planSocial,rule,p.units);
            if(Term("Floors",ref planLevel,1,1,filed.top,Storeys(p)+" floors","Fewer floors mean fewer homes and less profit"))planSocial=book.Lower(filed,planLevel).offerSocial;
            if(p.units>0)Term("Homes for the public",ref planSocial,rule,1,p.units,planSocial==0?"None":planSocial+" of "+p.units,
                p.offerSocial>0?$"The company offers {p.offerSocial}. The housing office gets them for free":"The housing office gets these homes for free");
            Term("Payment to the city",ref planLevy,0,HousingBook.LevyStep,HousingBook.MostLevy,planLevy==0?"None":Millions((long)p.cost*planLevy/100),
                p.offerLevy>0?$"The company offers {Millions((long)p.cost*p.offerLevy/100)}":"A one-time share of the building cost");
            bool agrees=book.Accepts(p,planSocial>rule?planSocial:0,planLevy);
            Row("Company’s profit",book.Margin(p,planSocial,planLevy)+"%",agrees?Mint:Rose);
            Txt(R(x,y,306,20),agrees?"The company accepts these terms.":$"The company needs {book.Hurdle(p.address)}% and would walk away.",13,agrees?Muted:Rose);
            y+=22;
            bool yes=p.plan==PlanState.Approved;
            Txt(R(x,y,306,21),p.plan==PlanState.Waiting?$"Expires in {Max(1,p.start-wallet.Day)} days. Nothing changes until you approve.":
                !yes?"Refused. The site stays as it is.":!book.Accepts(p,p.social,p.levy)?"Approved. The company will walk away.":
                p.families>0?"Approved. The tenants look for homes first.":"Approved. Work starts soon.",13,p.plan==PlanState.Waiting?Gold:yes?Mint:Rose,true);
            y+=26;
            if(PrimaryButton(R(x,y,149,36),"Approve"))book.Decide(p.address,true,planSocial>rule?planSocial:0,planLevy,planLevel);
            var no=R(x+157,y,149,36);
            if(no.Contains(mouseUI))tip="The company keeps the site and may return with a lower building";
            if(Button(no,"Refuse"))book.Decide(p.address,false);
        }
        int Storeys(in HousingProject p)=>Architecture.Storeys(sim.Book.PlanTile(p));
        // Small plans pass quietly. Large or held ones get a notice.
        void PlanNotice(){
            int homes=0,count=0;long first=0;
            foreach(var p in sim.Book.projects)if(p.stage==SiteStage.Proposed&&p.plan==PlanState.Waiting&&p.filed==wallet.Day){
                Notify(HousingBook.Name(p.developer)+" proposes "+sim.Book.Pitch(p).ToLowerInvariant()+"   ·   Housing / Permits");return;
            }
            foreach(var p in sim.Book.projects){
                if(p.plan!=PlanState.Waiting||p.filed!=wallet.Day||p.units<HousingBook.LargePlan&&!sim.Book.Held(p))continue;
                if(count++==0)first=p.address;
                homes+=p.units;
            }
            if(count>0)Notify(HomeCount(homes)+" planned"+(count==1?" at "+sim.Homes.AddressLabel(first):$" on {count} sites")+"   ·   Housing / Permits");
        }

        // ---- Policy ----------------------------------------------------
        void PolicySheet(float x,float y){
            ref var p=ref sim.Book.Policy;
            MarketPair(x,y,"Raised so far","Spent so far",Millions(wallet.HousingRevenue),Millions(wallet.HousingSpending),wallet.HousingSpending>0?Gold:Mint);
            y+=70;
            void Lever(string name,ref int value,int step,int most,Func<int,string> show,string effect){
                Txt(R(x,y,166,29),name,13,Pearl);
                if(R(x,y,170,29).Contains(mouseUI))tip=effect;
                if(value>0&&Button(R(x+170,y,29,28),"−"))value=Max(0,value-step);
                Txt(R(x+199,y,78,29),value==0?"Off":show(value),13,value==0?Muted:Mint,true,1);
                if(value<most&&Button(R(x+277,y,29,28),"+"))value=Min(most,value+step);
                y+=30;
            }
            string Yearly(int v)=>(v/10f).ToString("0.0")+"% / yr";string Percent(int v)=>v+"%";
            Lever("Property tax",ref p.propertyTax,1,30,Yearly,"Every owner pays. Raises revenue and landlord costs");
            Lever("Housing land charge",ref p.landTax,1,30,Yearly,"Owner bill uses half the rate on home value");
            Lever("Empty home tax",ref p.vacancyTax,5,100,Yearly,"Owners pay for each vacant home");
            Lever("Second home tax",ref p.secondHomeTax,5,50,Yearly,"Private landlords pay on homes they do not live in");
            Lever("Extra sales tax",ref p.transferTax,1,2,Percent,"Added to the 1% transfer tax. Slows new building");
            Lever("Rent increase limit",ref p.rentCap,1,10,v=>v+"% / yr","Caps increases for sitting tenants");
            Lever("Longer eviction notice",ref p.notice,1,6,v=>"+"+v+" mo","Tenants get more time to repay");
            Lever("First home help",ref p.firstBuyerAid,5,20,Percent,"The city pays this share of a first home");
            Lever("Renovation grant",ref p.renovationGrant,10,80,Percent,"The city pays this share of repairs");
            Lever("Builder grant",ref p.developerAid,1,10,Percent,"The city pays this share of building costs");
            Lever("Affordable homes",ref p.affordableShare,5,50,Percent,"Share of new homes that go to the housing office");
            Lever("Buy public homes",ref p.publicHomes,5,100,v=>Money(v*10000)+"/mo","Monthly budget for the housing office");
            Txt(R(x,y,166,29),"Tenants may buy",13,Pearl);
            if(R(x,y,170,29).Contains(mouseUI))tip="Public tenants can buy the home they rent";
            if(Button(R(x+199,y,78,28),p.rightToBuy?"On":"Off",p.rightToBuy))p.rightToBuy=!p.rightToBuy;
            y+=32;
            Txt(R(x,y,306,20),"Changes apply from the next monthly bill.",12,Muted);
        }

        // ---- Maps ------------------------------------------------------
        static readonly (string name,string low,string high)[] housingMaps={("None","",""),
            ("Prices","Low","High"),("Rents","Low","High"),("Budget stress","Calm","Severe"),("Empty homes","Full","Empty"),
            ("Owners","",""),("Housing cost","Light","Heavy"),("Condition","Good","Poor"),("Building work","",""),("Neighborhood stage","","")};
        static readonly Color32 OwnBlue=Solid(0x5aa9ff,193),OwnMint=Solid(0x31edc5,193),OwnGold=Solid(0xffca51,190),OwnRose=Solid(0xf35581,205);
        static readonly (string name,Color32 tint)[] ownerLegend={("Residents",OwnMint),("Private landlords",OwnGold),("Companies",OwnRose),("Public",OwnBlue)},
            workLegend={("Building site",OwnGold),("New this year",OwnMint),("Repairs",OwnBlue)};
        readonly Dictionary<int,Color32> housingTints=new();
        (int layer,int version) tintKey;
        void MapSheet(float x,float y){
            Txt(R(x,y,306,22),"Pick what the city shows. Click a home to inspect it.",12,Muted);
            y+=28;
            for(int i=1;i<housingMaps.Length;i++){
                var r=R(x,y+(i-1)*44,306,42);
                ListRow(r,housingLayer==i);
                Txt(R(x+14,r.y,270,42),housingMaps[i].name,15,housingLayer==i?Mint:White,true);
                if(Action(r)){housingLayer=housingLayer==i?0:i;RefreshMap();}
            }
            HousingLegend(x,y+406);
            if(sim.Region!=null)Txt(R(x,y+470,306,38),"Maps color central Paris. Suburbs are in\nTrends › Districts.",12,Muted);
        }
        void HousingLegend(float x,float y){
            if(housingLayer==0){Txt(R(x,y,307,23),"Select an overlay or click a home.",13,Muted,false,1);return;}
            var keys=housingLayer==5?ownerLegend:housingLayer==8?workLegend:housingLayer==StageLayer?stageLegend:null;
            if(keys!=null){
                for(int k=0;k<keys.Length;k++){
                    float at=x+k%2*156,top=y+k/2*20;
                    var c=keys[k].tint;c.a=255;
                    Fill(R(at,top+6,11,11),c,3);Txt(R(at+17,top,134,22),keys[k].name,12,Pearl);
                }
                return;
            }
            var map=housingMaps[housingLayer];
            Txt(R(x,y,46,23),map.low,12,Mint,true);Txt(R(x+254,y,52,23),map.high,12,Rose,true,2);
            for(int z=0;z<17;z++)Fill(R(x+50+11.7f*z,y+8,12,7),z<9?Color32.Lerp(Mint,Gold,z/9f):Color32.Lerp(Gold,Rose,(z-9)/7f));
        }
        // Buildings change color once a day at most, so read each one once.
        bool HousingTint(int id,Tile t,out Color32 tint){
            tint=default;
            if(housingLayer<4)return false;
            if(tintKey!=(housingLayer,sim.Homes.Edition)){tintKey=(housingLayer,sim.Homes.Edition);housingTints.Clear();}
            if(housingTints.TryGetValue(id,out tint))return true;
            long address=-1L-id;
            Color32 quiet=Solid(0x193043,131);
            if(housingLayer==8&&t.kind==Kind.Homes&&t.build>0)tint=OwnGold;
            else if(t.kind!=Kind.Homes||t.level==0||t.build>0)tint=quiet;
            else if(housingLayer==StageLayer)tint=StageColor(sim.LifeOf(sim.NeighborhoodOf(id)).stage,193);
            else if(housingLayer==5)tint=ownerLegend[sim.Book.OwnerKind(address)].tint;
            else{
                var q=sim.Property(id);
                var (condition,burden,works)=housingLayer==4?default:sim.Book.BuildingState(address,wallet.Day);
                int built=sim.Book.BuiltDay(address);
                if(housingLayer==8)tint=works?OwnBlue:built>0&&wallet.Day-built<360?OwnMint:quiet;
                else{
                    float ratio=housingLayer==4?.55f+3f*Max(0,q.Units-q.Households-q.ExtraUnits)/Max(1,q.Units):
                        housingLayer==6?burden/30f:1+(65-condition)*.02f;
                    tint=HeatColor(ratio);
                }
            }
            housingTints[id]=tint;return true;
        }
        static Color32 HeatColor(float ratio)=>ratio<1?Color32.Lerp(OwnMint,OwnGold,InverseLerp(.55f,1,ratio)):Color32.Lerp(OwnGold,OwnRose,InverseLerp(1,1.65f,ratio));
    }
}
