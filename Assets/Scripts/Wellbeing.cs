using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim {
        internal DevelopmentJob.MoodParts MoodAt(int home,out int baseScore){
            var t=Tiles[home];var site=sites[home];baseScore=site.BaseMood;
            DevelopmentJob.LocationValue(t,site,out int park,out int health,out int school,0,out _);
            return DevelopmentJob.Contributions(t,site,networks[site.Group],State.Rates.For(t),park,health,school,UnrestAt(home));
        }
    }
    public sealed partial class Mayor
    {
        bool explainMood;
        void NeighborhoodScore(float x,float y,int home,Citizen? resident=null){
            var t=tiles[home];
            var a=sim.MoodAt(home,out int score);
            LotCard(R(x,y,306,(a.protest<0?486:462)+(a.block!=0?24:0)));x+=16;y+=13;
            Txt(R(x,y,274,28),"Home environment",18,White,true);y+=34;
            void Row(string text,int amount){
                Txt(R(x,y,222,23),text,14,Pearl);
                Txt(R(x+205,y,67,23),Signed(amount),14,amount<0?Rose:Mint,true,2);y+=24;
            }
            Row("Starting score",76);Row("Park access",a.greenery);Row("School access",a.school);
            Row("Health care",a.care);Row("Local taxes",a.taxes);Row("Job access",a.jobs);
            Row("Street traffic",a.traffic);Row("Pollution",a.pollution);Row("Road, water and power",a.utilities);
            Row("Building and site",a.design);
            if(a.block!=0)Row("Neighborhood trend",a.block);
            if(a.protest<0)Row("Rent protest",a.protest);
            if(a.Total!=score)Row("Limits and daily adjustment",score-a.Total);
            Txt(R(x,y,275,23),$"Location   {score} / 100",15,White,true);y+=25;
            if(resident is Citizen person)Row("Service shortfalls",person.LocalMood-score);
            Txt(R(x,y,275,24),t.people>0?$"Mean resident happiness   {t.mood}%":"No current occupants",14,Muted);y+=32;
            void Link(int i,Kind kind,string label){
                int id=resident is Citizen c&&kind==Kind.School&&c.Age>=6&&c.Age<18?c.School:
                    resident is Citizen patient&&kind==Kind.Clinic&&patient.ClinicLot>=0?patient.ClinicLot:sim.Provider(home,kind);
                if(id>=0){
                    if(Button(R(x+i*138,y,133,33),label+"   ›")){explainMood=false;InspectLot(id);}
                }else Txt(R(x+i*138,y,133,33),"No "+label.ToLower(),13,Gold,true,1);
            }
            Link(0,Kind.School,"School");Link(1,Kind.Clinic,"Clinic");
        }
        void Wellbeing(float x,float y)
        {
            if(!sim.TryCitizen(personId,out var c)){explainMood=false;return;}
            if(!ParisOpen&&c.Home>=0&&c.Home<tiles.Length&&tiles[c.Home].kind==Kind.Homes)
                NeighborhoodScore(Max(12,x-320),y,c.Home,c);
            Card(R(x,y,351,575));
            Icon(20,x+33,y+31,24,Mint);
            Txt(R(x+55,y+13,235,36),"Happiness",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=76;
            Portrait(x,y,64,StreetActor.Look(c),c.Id);
            Txt(R(x+78,y+2,217,26),c.Name,17,White,true);
            Txt(R(x+78,y+29,226,30),MoodName(c.Happiness)+"   ·   "+c.Happiness+"%",18,MoodColor(c.Happiness),true);
            y+=80;
            void LineItem(string key,string value,Color? color=null){
                Txt(R(x,y,199,24),key,14,Muted);
                Txt(R(x+178,y,128,24),value,14,color??White,true,2);
                y+=27;
            }
            LineItem("Neighborhood   ·   60%",c.LocalMood+" / 100");
            LineItem("Health   ·   20%",c.Health+" / 100");
            LineItem("Leisure   ·   20%",c.Leisure+" / 100");
            Fill(R(x,y+4,306,1),Line);y+=14;
            LineItem("Weighted score",c.BaseMood.ToString(),Mint);
            LineItem("Commute   ·   "+c.Commute+" min",Signed(-c.TravelPenalty),c.TravelPenalty>0?Rose:Muted);
            LineItem(c.Age<18?"School access":"Employment",Signed(-c.OpportunityPenalty),c.OpportunityPenalty>0?Rose:Muted);
            LineItem("Personal outlook",Signed(c.Outlook));
            LineItem(c.ShowBonus>0?"Friends + performance":"Relationships",Signed(c.SocialMood+c.ShowBonus),Mint);
            y+=8;
            var t=tiles[c.Home];
            string advice=!t.connected?"Restore street access to this home.":!t.water?"Restore the water supply.":!t.power?"Restore the electricity supply.":
                c.OpportunityPenalty>0?(c.Age<18?"Build a school closer to home.":"Add jobs near this home."):
                t.pollution>22?"Move heavy industry away from homes.":c.TravelPenalty>0?"Connect home and work by transit.":
                !t.health?"Extend clinic coverage to this block.":!t.park?"Place a park near this home.":!t.education?"Extend school coverage here.":
                t.traffic>36?"Ease traffic around this home.":"Keep local services running.";
            Fill(R(x,y,306,74),Soft,11);
            Txt(R(x+13,y+8,282,24),"Current need    /    "+c.Need,14,Mint,true);
            Txt(R(x+13,y+36,288,24),advice,13,White);
            y+=87;
            if(PrimaryButton(R(x,y,148,38),"Back to profile"))explainMood=false;
            if(Button(R(x+158,y,148,38),"Visit home")){GoToLot(c.Home,95);InspectLot(c.Home);}
        }
    }
}
