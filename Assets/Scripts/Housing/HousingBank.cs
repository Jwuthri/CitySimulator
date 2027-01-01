using System;
using static System.Math;

namespace Haven
{
    [Serializable] public struct HousingBank {
        // Capital is cash plus loans and repossessed homes, less funding.
        public long cash,funding,loans,reo,interest,losses,lent;
        public int originated,rejections,foreclosures,restructured,refinanced;
    }
    // Every lever starts at the setting that matches a city without it.
    [Serializable] public struct HousingPolicy {
        // Yearly rates on value in tenths of a percent, or percent of a price.
        public int propertyTax,landTax,vacancyTax,secondHomeTax,transferTax;
        // Percent limits on sitting tenants' increases, and months of notice.
        public int rentCap,notice;
        public int firstBuyerAid,renovationGrant,developerAid,affordableShare,publicHomes;
        // Plans that wait for the player: 0 none, 1 large ones, 2 all.
        public int holdPlans;
        public bool rightToBuy;
    }
    public sealed partial class CityState {
        public HousingBank[] HousingBanks;
        public int HousingRate,HousingTight,HousingAppetite,HousingWaiting,HousingEvictions;
        public HousingPolicy HousingRules;
        // Real treasury flows of the policies above since the city began.
        public long HousingRevenue,HousingSpending;
    }

    internal sealed partial class HousingBook
    {
        internal HousingBank[] banks=new HousingBank[Banks];
        internal ref HousingPolicy Policy=>ref State.HousingRules;
        internal int FixedRate=>State.HousingRate>0?State.HousingRate:Loan.Legacy;
        internal int EvictAfter=>3+Policy.notice;
        int TransferTax=>1+Policy.transferTax;
        void LoadPolicy(){}
        static int BankOf(int loan)=>Max(0,Loan.Bank(loan));

        // A bank keeps seven percent of its loans in capital and borrows the
        // rest, so losses shrink what it can lend next month.
        internal long Capital(int b)=>banks[b].cash+banks[b].loans+banks[b].reo-banks[b].funding;
        long Room(int b)=>Capital(b)*100/7-banks[b].loans-banks[b].reo;
        bool CanLend(int debt){for(int b=0;b<Banks;b++)if(Room(b)>=debt)return true;return debt==0;}
        internal void Lend(int loan,int debt){
            ref var b=ref banks[BankOf(loan)];
            if(b.cash<debt){long raise=debt-b.cash+debt/20;b.funding+=raise;b.cash+=raise;}
            b.cash-=debt;b.loans+=debt;b.lent+=debt;b.originated++;
        }
        internal void Discharge(int loan,int debt){
            ref var b=ref banks[BankOf(loan)];
            b.cash+=debt;b.loans-=debt;
        }
        void WriteOff(int loan,int debt){
            if(debt<=0)return;
            ref var b=ref banks[BankOf(loan)];
            b.loans-=debt;b.losses+=debt;
        }
        internal void Decline(int lead)=>banks[lead%Banks].rejections++;
        // Opening balance sheets for loans that predate the book.
        void OpenBanks(long[] opened){
            for(int b=0;b<Banks;b++){
                ref var bank=ref banks[b];
                if(bank.funding==0)bank.cash+=3000000;
                bank.loans+=opened[b];bank.funding+=opened[b]*89/100;
                bank.cash+=opened[b]/50;
            }
        }

        // Smallest down payment for a credit score, before a personal top-up.
        internal int MinDown(int credit)=>(credit==0||credit>=65?10:credit>=50?15:credit>=35?20:100)-
            (credit>=88?5:0)+State.HousingTight;
        // The cheapest bank that can still lend sets the borrower's rate.
        bool Offer(Household h,int debt,out int bank,out int rate,out bool variable){
            bank=-1;rate=int.MaxValue;
            variable=Geo.Hash((uint)h.Lead^0x7a1u)%6==0;
            for(int b=0;b<Banks;b++){
                long room=Room(b);
                if(room<debt)continue;
                // Lenders widen their margin as spare capital runs out.
                int margin=(int)Max(0,40-room*400/Max(1,banks[b].loans+1000000));
                if(margin<rate||margin==rate&&b==h.Lead%Banks){rate=margin;bank=b;}
            }
            if(bank<0)return false;
            rate=Clamp(rate+FixedRate+(h.Credit>0?Max(0,65-h.Credit)*5:0)-(variable?35:0),150,1500);
            return true;
        }
        static int Budget(Household h,int price)=>
            Min(h.NetIncome*4/10,h.NetIncome-h.Essentials-h.Transport)-price/720;
        internal int Grantable(Household h,int price)=>
            h.FirstHome&&Policy.firstBuyerAid>0?(int)((long)price*Min(20,Policy.firstBuyerAid)/100):0;

        // Choose the bank, down payment and term. The appraisal caps the loan,
        // so a buyer pays any premium above it in cash.
        internal bool Finance(ref Household h,int price,int value){
            if(h.Grant>0){h.Savings-=h.Grant;h.Grant=0;}
            int min=MinDown(h.Credit);
            int grant=Grantable(h,price);
            h.Savings+=grant;h.Grant=grant;
            h.Down=0;h.Loan=0;
            int share=Max(0,100-min);
            long down=Max(price-(long)Min(price,value)*share/100,1);
            int cap=Budget(h,price);
            if(h.Savings<down||cap<0)return Undo(ref h);
            if(down<price){
                if(!Offer(h,(int)(price-down),out int bank,out int rate,out bool variable))return Undo(ref h);
                int loan=Loan.Pack(bank,rate,30,variable);
                // Put down more if that brings the payment within reach.
                if(Loan.Payment((int)(price-down),loan)>cap){
                    down=Max(down,price-(long)(cap/Loan.Factor(loan)));
                    while(down<price&&Loan.Payment((int)(price-down),loan)>cap)down+=100;
                    if(h.Savings<down)return Undo(ref h);
                }
                // A comfortable borrower prefers to be free of debt sooner.
                foreach(int years in terms){
                    int shorter=Loan.Pack(bank,rate,years,variable);
                    int payment=Loan.Payment((int)(price-down),shorter);
                    if(payment*100L>h.NetIncome*24L||payment*10L>cap*9L)continue;
                    loan=shorter;break;
                }
                h.Loan=loan;
            }
            h.Price=price;h.Down=(int)Min(down,price);
            return true;
        }
        static readonly int[] terms={15,20,25};
        static bool Undo(ref Household h){h.Savings-=h.Grant;h.Grant=0;return false;}
        // The highest price at or below a limit that a bank would finance.
        internal int MaxPrice(Household h,int limit){
            h.Savings-=h.Grant;h.Grant=0;
            int min=MinDown(h.Credit),savings=h.Savings;
            if(savings<=0||limit<=0)return 0;
            double cap=Min(h.NetIncome*4/10,h.NetIncome-h.Essentials-h.Transport);
            if(cap<=0)return 0;
            double aid=h.FirstHome?Min(20,Policy.firstBuyerAid)/100d:0;
            double price=limit;
            if(min<100){
                if(!Offer(h,Min(limit,1000000)/2,out int bank,out int rate,out bool variable))return 0;
                double f=Loan.Factor(Loan.Pack(bank,rate,30,variable));
                price=Min(price,savings/Max(.01,min/100d-aid));
                price=Min(price,(cap+savings*f)/(f*(1-aid)+1/720d));
            }else price=Min(price,savings/Max(.01,1-aid));
            // Rounding can leave the closed form a few dollars out of reach.
            for(int p=(int)(price/100)*100;p>0;p=Min(p-100,(int)(p*.995)/100*100)){
                var test=h;
                if(Finance(ref test,p,limit==int.MaxValue?p:limit))return p;
                if(p<price*.9)break;
            }
            return 0;
        }

        // Rates follow the city's own economy in small monthly steps.
        void SetRate(){
            var m=sim.Market;
            long loans=0,losses=0,capital=0;
            for(int b=0;b<Banks;b++){loans+=banks[b].loans;losses+=banks[b].losses;capital+=Capital(b);}
            int stress=m.Households>0?100*m.Insecure/m.Households:0;
            int target=Loan.Legacy+Clamp(m.Change*18,-90,140)+(sim.Stats.ResidentialDemand-50)*2-Min(80,stress*6);
            int now=FixedRate;
            State.HousingRate=Clamp(now+Clamp(target-now,-15,15),300,800);
            long ratio=loans>0?capital*1000/loans:200;
            State.HousingTight=ratio<75?10:ratio<90?5:0;
            // Builders start fewer homes when credit is dear or flats sit empty.
            int empty=m.Units>0?100*Max(0,m.Units-m.Households)/m.Units:0;
            int appetite=100-(State.HousingRate-Loan.Legacy)/4+Clamp(m.Change*4,-25,25)-Max(0,empty-12)*2+
                Policy.developerAid*3-Policy.affordableShare/2-Max(0,Policy.transferTax)*2-
                // Refused plans make builders look elsewhere for a while.
                (int)(60L*State.HousingDoubt/Max(400,State.HousingDecided));
            State.HousingDecided=State.HousingDecided*3/4;State.HousingDoubt=State.HousingDoubt*3/4;
            State.HousingAppetite=Clamp(appetite,20,170);
        }
        internal int Appetite=>State.HousingAppetite>0?State.HousingAppetite:100;

        // ---- The treasury ----------------------------------------------
        long owed;
        // Suburban authorities keep all but one percent, as with other taxes.
        partial void TraceReceipt(long address,int source,long gross,long share);
        internal void Tax(long flat,long amount,int source=0){
            long share=flat<0?amount:amount/100;
            TraceReceipt(flat,source,amount,share);
            if(source==1)State.pendingHousing.permits+=share;
            else if(source==2)State.pendingHousing.transfers+=share;
            else State.pendingHousing.property+=share;
            owed+=share;external-=amount-share;
        }
        internal void Grant(long address,int amount){
            if(amount<=0)return;
            int share=address<0?amount:(amount+99)/100;
            TraceReceipt(address,3,amount,share);
            State.pendingHousing.aid+=share;owed-=share;external+=amount-share;
        }
        void PayTreasury(){
            ref var due=ref State.pendingHousing;
            ref var posted=ref State.housingFlows;
            posted.permits+=due.permits;posted.property+=due.property;
            posted.transfers+=due.transfers;posted.aid+=due.aid;
            due=default;
            if(owed==0)return;
            int amount=(int)Clamp(owed,-1000000000L,1000000000L);
            if(amount>0)State.HousingRevenue+=amount;else State.HousingSpending-=amount;
            State.ApplyCash(amount);owed-=amount;
        }

        // Money for a named owner. A resident receives it at the next daily
        // posting, after any move that is rewriting their account today.
        readonly System.Collections.Generic.List<(int owner,long amount)> credits=new();
        internal void Credit(int owner,long amount){
            if(amount==0)return;
            if(owner<0)Org(owner).cash+=amount;else credits.Add((owner,amount));
        }
        void Post(){
            foreach(var (owner,amount) in credits){
                int i=Market.Locate(owner);
                if(i<0){Org(Estate).cash+=amount;continue;}
                var h=Market.At(i);
                long cash=h.Savings+amount;
                if(cash<0){h.Arrears=(int)Min(100000000,h.Arrears-cash);cash=0;}
                h.Savings=(int)Min(1000000000,cash);
                Touch(i,h);
            }
            credits.Clear();
        }

        // Movers are paid on the day. Overdue bills go to the old landlord or,
        // for an owner, to the bank that holds the loan.
        internal void MovingBill(long flat,int id,int fee,int overdue){
            Org(Agents).cash+=fee;
            if(overdue<=0)return;
            external+=overdue;
            if(Occupant(flat,out var h)&&h.Owner){ref var b=ref banks[BankOf(h.Loan)];b.cash+=overdue;b.interest+=overdue;}
            else Credit(Landlord(flat),overdue);
        }
        bool dirty;
        // Keep the published bill, burden and stress in step with new terms.
        void Touch(int i,Household h){
            new HousingJob{HousingAid=State.HousingAid}.Reassess(ref h);
            Market.Set(i,h);dirty=true;
        }
    }
}
