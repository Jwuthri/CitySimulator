using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] AwardNames={
            "A place to live","Payday","Town center","Garden city",
            "Clean commute","A growing city","Open doors","Metropolis"
        };
        static readonly string[] Targets={
            "Welcome 100 residents.",
            "Fill 300 jobs and balance the budget.",
            "Reach 2,000 residents with 75% happiness.",
            "Give 95% of 2,000 residents access to parks.",
            "At 3,000 residents, stay below 28% traffic",
            "House 6,000 people with full utilities.",
            "Reach 98% health and school coverage",
            "Reach 12,000 residents with 80% happiness."
        };
        static readonly int[] Awards={1200,2000,3000,4000,5000,7500,10000,25000};
        bool Achieved(int i){
            var s=sim.Stats;
            return i switch{
                0=>s.Population>=100,
                1=>s.Employed>=300&&s.Net>=0,
                2=>s.Population>=2000&&s.Happiness>=75,
                3=>s.Population>=2000&&s.ParkCoverage>=95,
                4=>s.Population>=3000&&s.Traffic<28&&s.Pollution<10,
                5=>s.Population>=6000&&s.Unserved==0,
                6=>s.Population>=4500&&s.HealthCoverage>=98&&s.EducationCoverage>=98,
                7=>s.Population>=12000&&s.Happiness>=80,
                _=>false
            };
        }
        void CheckAwards(){
            for(int i=0;i<Awards.Length;i++){
                if((wallet.Awards&(1<<i))!=0||!Achieved(i))continue;
                wallet.Awards|=1<<i;
                wallet.Money+=Awards[i];
                Notify(AwardNames[i]+"    +$"+Awards[i].ToString("N0")+" grant   /   G");
                return;
            }
        }
        void Goals(float x,float y){
            for(int i=0;i<Awards.Length;i++){
                bool won=(wallet.Awards&(1<<i))!=0;
                Txt(R(x,y,196,24),AwardNames[i],15,won?Mint:White,true);
                Txt(R(x+200,y,106,24),won?"Achieved":"$"+Awards[i].ToString("N0"),13,won?Mint:Gold,true,2);
                Txt(R(x,y+23,316,20),Targets[i],13,Muted);
                if(i==4||i==6){
                    y+=18;
                    Txt(R(x,y+23,316,20),i==4?"and below 10% pollution.":"with at least 4,500 residents.",13,Muted);
                }
                y+=52;
            }
        }
    }
}
