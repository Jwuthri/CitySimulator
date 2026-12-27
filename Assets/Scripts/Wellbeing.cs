using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool explainMood;
        void Wellbeing(float x,float y)
        {
            if(!sim.TryCitizen(personId,out var c)){explainMood=false;return;}
            Card(R(x,y,351,575));
            Icon(20,x+33,y+31,24,Mint);
            Txt(R(x+55,y+13,235,36),"Happiness",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=76;
            Portrait(x,y,64,StreetActor.Look(c));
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
            LineItem("Relationships",Signed(c.SocialMood),Mint);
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
            if(Button(R(x,y,148,38),"Back to profile",true))explainMood=false;
            if(Button(R(x+158,y,148,38),"Visit home")){GoToLot(c.Home,95);InspectLot(c.Home);}
        }
    }
}
