using System;

namespace Haven
{
    public sealed partial class CityState
    {
        // Combined policy charge still owed, in 1/1440ths of a dollar.
        public int ParisRescueRemainder;
    }

    public sealed partial class CitySim
    {
        internal const int ParisUnitDaily=160, ParisBedDaily=100;
        const int ParisBudgetMinutes=1440;

        int DebitParisRescue(long charge){
            int paid=(int)Math.Min(charge,Math.Max(0,State.Money));
            State.Money-=paid;
            return paid;
        }

        internal int ParisRescueCost(string kind,bool missed,int uninsured){
            int operating=kind switch {"Fire"=>10,"Flood"=>7,"Crash"=>5,_=>2};
            int assistance=Math.Min(30,Math.Max(0,uninsured)/10);
            return DebitParisRescue(operating+(missed?4:0)+assistance);
        }

        internal int ParisRescueCoverage(int minutes,bool reinforce,bool extraBeds){
            int daily=(reinforce?ParisUnitDaily:0)+(extraBeds?ParisBedDaily:0);
            if(minutes<=0||daily==0)return 0;
            int carry=State.ParisRescueRemainder;
            if(carry<0||carry>=ParisBudgetMinutes)carry=0;
            long accrued=(long)daily*minutes+carry;
            State.ParisRescueRemainder=(int)(accrued%ParisBudgetMinutes);
            return DebitParisRescue(accrued/ParisBudgetMinutes);
        }

        internal void CheckParisBudget(Action<bool,string> check){
            int cash=State.Money, remainder=State.ParisRescueRemainder;
            try{
                State.Money=10000;
                State.ParisRescueRemainder=0;
                check(ParisRescueCost("Medical",false,-1)==2&&ParisRescueCost("Crash",false,59)==10&&
                      ParisRescueCost("Fire",true,int.MaxValue)==44&&ParisRescueCost("Flood",false,0)==7&&
                      State.Money==9937,"Rescue operations, missed calls and bounded assistance");

                int before=State.Money;
                int whole=ParisRescueCoverage(1501,true,true);
                int fraction=State.ParisRescueRemainder;
                check(whole==271&&fraction==20&&State.Money==before-whole,"Rescue policies across midnight");
                State.Money=before;
                State.ParisRescueRemainder=0;
                int split=0;
                for(int i=0;i<1501;i++)split+=ParisRescueCoverage(1,true,true);
                check(split==whole&&State.Money==before-whole&&State.ParisRescueRemainder==fraction,
                      "Rescue minute steps preserve cash and fraction");

                before=State.Money;
                check(ParisRescueCoverage(0,true,true)==0&&ParisRescueCoverage(-1,true,true)==0&&
                      ParisRescueCoverage(1440,false,false)==0&&State.Money==before&&
                      State.ParisRescueRemainder==fraction,"Paused and disabled rescue policies preserve carry");
                check(ParisRescueCoverage(1440,true,false)==ParisUnitDaily&&
                      ParisRescueCoverage(1440,false,true)==ParisBedDaily&&
                      State.Money==before-ParisUnitDaily-ParisBedDaily&&State.ParisRescueRemainder==fraction,
                      "Rescue daily prices apply independently");
                State.Money=3;
                check(ParisRescueCost("Fire",false,0)==3&&State.Money==0&&
                      ParisRescueCoverage(int.MaxValue,true,true)==0&&State.Money==0,"Rescue debits only available cash");
                State.Money=-1;
                check(ParisRescueCost("Crash",true,100)==0&&State.Money==-1,"Rescue never credits an overdrawn city");
            }finally{
                State.Money=cash;
                State.ParisRescueRemainder=remainder;
            }
        }
    }
}
