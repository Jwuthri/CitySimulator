using System;
using UnityEngine;

namespace Haven {
    [Serializable] public struct HousingFlows {
        public long permits,transfers,property,aid;
        public long Net=>permits+transfers+property-aid;
    }
    [Serializable] public struct CashBasis {
        public bool known;
        public int day,cash,debt,reserve;
        public long edits,sales,operations,taxes,interest,housing,yieldPaid,other,rescue,districts;
        public HousingFlows sources;
        public static CashBasis At(CityState s)=>new CashBasis{
            known=true,day=s.Day,cash=s.Money,debt=s.Debt,reserve=s.Reserve,edits=s.editSpend,
            sales=s.landProceeds,operations=s.paidOperations,taxes=s.accruedTax,interest=s.paidInterest,
            housing=s.HousingRevenue-s.HousingSpending,sources=s.housingFlows,yieldPaid=s.fundIncome,other=s.civicReceipts,rescue=s.rescueLedger.Spent,districts=s.districtSpending
        };
        public long Unexplained(CityState s)=>s.Money-(long)cash+s.editSpend-edits-(s.landProceeds-sales)-
            (s.paidOperations-operations)-(s.Debt-debt)+(s.paidInterest-interest)+(s.Reserve-reserve)-
            (s.HousingRevenue-s.HousingSpending-housing)-(s.fundIncome-yieldPaid)-(s.civicReceipts-other)+(s.rescueLedger.Spent-rescue)+(s.districtSpending-districts);
    }
    public sealed partial class CityState {
        public HousingFlows housingFlows,pendingHousing;
        public CashBasis accountStart,lastClose,previousClose;
        public long fundIncome,civicReceipts;
    }
    public sealed partial class Mayor {
        bool showCash,previousMonth;
        static string Dollars(long v)=>(v<0?"−$":"$")+Math.Abs(v).ToString("N0");
        void CashSheet(CashBasis from,bool block){
            var s=wallet;var now=CashBasis.At(s);
            float x=block?24:(W-494)/2,y=Mathf.Clamp((H-534)/2,65,110);
            Card(R(x,y,494,534));x+=20;y+=14;
            Txt(R(x,y,315,32),"City cash movements",20,White,true);
            if(Button(R(x+348,y,104,32),"‹  Back")){showCash=false;return;}
            if(!block){
                if(Button(R(x,y+41,222,30),"Since day "+s.accountStart.day,!previousMonth))previousMonth=false;
                if(Button(R(x+231,y+41,223,30),"Last closed month",previousMonth))previousMonth=true;
                if(previousMonth){
                    if(!s.lastClose.known){Txt(R(x,y+94,400,25),"First statement at month end",15,Pearl);return;}
                    from=s.previousClose;now=s.lastClose;
                }
            }else Txt(R(x,y+40,450,27),"Across the city since purchase   ·   Includes this row",14,Pearl);
            if(!from.known){Txt(R(x,y+94,420,25),"No breakdown saved for this period",15,Gold);return;}
            long tax=(now.taxes-from.taxes)/30,housing=now.housing-from.housing;
            long fees=now.sources.permits-from.sources.permits,transfer=now.sources.transfers-from.sources.transfers;
            long levy=now.sources.property-from.sources.property,aid=now.sources.aid-from.sources.aid;
            long ops=now.operations-from.operations,finance=now.debt-from.debt-(now.interest-from.interest);
            long edits=from.edits-now.edits,sales=now.sales-from.sales,fund=now.yieldPaid-from.yieldPaid;
            long reserve=from.reserve-now.reserve,other=now.other-from.other;
            long rescue=from.rescue-now.rescue;
            long districts=from.districts-now.districts;
            long rest=now.cash-rescue-districts-(long)from.cash-edits-sales-ops-finance-reserve-housing-fund-other;
            void LineAt(int i,string label,long value,bool strong=false){
                float top=y+80+(25-(rescue==0?0:1)-(districts==0?0:2))*i;
                if(strong)Fill(R(x-5,top,461,24),Recess,4);
                Txt(R(x+4,top,292,24),label,14,strong?White:Pearl,strong);
                Txt(R(x+294,top,152,24),Dollars(value),15,value<0?Rose:strong?Mint:White,true,2);
            }
            LineAt(0,"Opening cash   ·   Day "+from.day,from.cash,true);
            LineAt(1,"Construction and refunds",edits);
            LineAt(2,"Public land sales",sales);
            LineAt(3,"Operating taxes incl. land",tax);
            LineAt(4,"Other operations incl. rounding",ops-tax);
            LineAt(5,"Borrowing less principal and interest",finance);
            LineAt(6,"Transfers from / to reserves",reserve);
            LineAt(7,"Reserve earnings",fund);
            LineAt(8,"Grants, tickets and parking",other);
            LineAt(9,"Net housing payments",housing,true);
            LineAt(10,"    Construction permits",fees);
            LineAt(11,"    Transaction taxes",transfer);
            LineAt(12,"    Property taxes",levy);
            LineAt(13,"    Housing aid",-aid);
            LineAt(14,"    Timing and prior balances",housing-fees-transfer-levy+aid);
            int row=15;
            if(rescue!=0)LineAt(row++,"Paris rescue and extra coverage",rescue);
            if(districts!=0)LineAt(row++,"Paris district policies",districts);
            LineAt(row++,"Unclassified cash",rest);
            LineAt(row,"Closing cash   ·   Day "+now.day,now.cash,true);
        }
    }
}
