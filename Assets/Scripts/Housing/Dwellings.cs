using System;
using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    // A dwelling is an address plus a flat number. The key never changes with
    // the census, the household roster or the order of a building's accounts.
    internal static class Flat
    {
        internal const int Room=4096;
        internal static long Key(long address,int unit)=>address*Room+unit;
        internal static long Address(long flat)=>flat>>12;
        internal static int Unit(long flat)=>(int)(flat&(Room-1));
        internal static uint Hash(long flat)=>math.hash(new uint2((uint)flat,(uint)(flat>>32)));

        // Keep every known number, then hand out the lowest free run. Numbers
        // promised to a buyer are skipped while the building has another one.
        internal static void Assign(Span<Household> homes,int units,long address,Span<ulong> taken,
            NativeHashSet<long> promised){
            units=math.min(units,Room);
            taken.Clear();
            bool missing=false;
            for(int i=0;i<homes.Length;i++){
                ref var h=ref homes[i];
                if(h.Unit>0&&h.Unit+h.ExtraUnits<=Room&&Free(taken,h.Unit-1,h.ExtraUnits+1))Mark(taken,h.Unit-1,h.ExtraUnits+1);
                else{h.Unit=0;missing=true;}
            }
            if(!missing)return;
            for(int i=0;i<homes.Length;i++){
                ref var h=ref homes[i];
                if(h.Unit>0)continue;
                int width=h.ExtraUnits+1,pick=-1,spare=-1;
                for(int u=0;u+width<=Room;u++){
                    if(!Free(taken,u,width))continue;
                    if(spare<0)spare=u;
                    if(u+width>units)break;
                    bool held=false;
                    if(promised.IsCreated)for(int k=u;k<u+width;k++)held|=promised.Contains(Key(address,k));
                    if(held)continue;
                    pick=u;break;
                }
                if(pick<0)pick=spare;
                if(pick<0)continue;
                h.Unit=pick+1;Mark(taken,pick,width);
            }
        }
        static bool Free(Span<ulong> taken,int first,int count){
            for(int u=first;u<first+count;u++)if((taken[u>>6]&(1UL<<(u&63)))!=0)return false;
            return true;
        }
        static void Mark(Span<ulong> taken,int first,int count){
            for(int u=first;u<first+count;u++)taken[u>>6]|=1UL<<(u&63);
        }

        // Wear is a closed form of the last renovation day, so an untouched
        // flat costs nothing to simulate. About 2.4 points are lost a year.
        internal static int OriginalDate(uint hash)=>-(int)(hash%9000)-1;
        internal static int Renovated(long flat,int stored)=>stored!=0?stored:OriginalDate(Hash(flat));
        internal static int Condition(long flat,int stored,int day)=>Wear(Renovated(flat,stored),day);
        internal static int Wear(int since,int day)=>math.clamp(100-(day-since)/150,15,100);
        // Percent above or below the building's average flat.
        internal static int Quality(long flat,int stored,int day)=>
            QualityAt(Condition(flat,stored,day),Hash(flat));
        internal static int QualityAt(int condition,uint hash)=>(condition-70)/4+(int)((hash>>16)%9)-4;
        // Monthly heating and power for one flat. A renovated flat pays about a
        // quarter of what a neglected one does. The living costs in
        // HousingJob already hold the bill of a typical flat.
        internal const int TypicalEnergy=100;
        internal static int Energy(long flat,int stored,int day)=>40+(100-Condition(flat,stored,day))*2;
        // Letters A to G, as on an energy label.
        internal static char Label(int energy)=>(char)('A'+math.clamp((energy-40)/25,0,6));
        internal static int Worth(int average,int quality)=>(int)((long)average*(100+quality)/100);
    }

    // Loan terms packed into one saved integer. Zero is the original fixed
    // 4.8% thirty-year mortgage, so accounts in old saves keep their payment.
    internal static class Loan
    {
        internal const int Legacy=480;
        internal static int Pack(int bank,int rate,int years,bool variable)=>
            rate|(variable?1<<12:0)|(bank+1)<<13|years<<17;
        internal static int Rate(int loan)=>(loan&4095)==0?Legacy:loan&4095;
        internal static bool Variable(int loan)=>(loan&(1<<12))!=0;
        internal static int Bank(int loan)=>((loan>>13)&7)-1;
        internal static bool Restructured(int loan)=>(loan&(1<<16))!=0;
        internal static int Years(int loan)=>loan==0?30:loan>>17&63;
        internal static int Reprice(int loan,int rate)=>(loan&~4095)|rate;
        internal static int Restructure(int loan)=>loan|(1<<16);
        internal static int Interest(int debt,int loan)=>(int)((long)debt*Rate(loan)/120000);
        // Monthly payment for each dollar borrowed.
        internal static double Factor(int loan){
            double r=Rate(loan)/120000d;
            return r/(1-Math.Pow(1+r,-Years(loan)*12));
        }
        internal static int Payment(int principal,int loan){
            int rate=Rate(loan),months=Years(loan)*12;
            if(rate==Legacy&&months==360)return Household.Payment(principal);
            double r=rate/120000d;
            return (int)Math.Ceiling(principal*r/(1-Math.Pow(1+r,-months)));
        }
    }
}
