using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool supplyTab;

        void SupplyComparison(float x,float y,ConstructionDemand p){
            Txt(R(x+16,y+45,328,24),"− Shortage     /     + Surplus against model target",13,Pearl,true);
            Txt(R(x+16,y+69,115,23),"Citywide",12,Muted,true);
            Txt(R(x+168,y+69,84,23),"Now",12,Muted,true,2);
            Txt(R(x+253,y+69,89,23),"After works",12,Muted,true,2);
            int peak=1;
            for(int i=0;i<4;i++)peak=Max(peak,Max(Abs(p.Gap[i]),Abs(p.PlannedGap[i])));
            for(int i=0;i<4;i++){
                float top=y+94+37*i;
                var r=R(x+10,top,340,35);
                if(i==demandFocus||r.Contains(mouseUI))Fill(r,r.Contains(mouseUI)?HoverHarbor:Selected,5);
                int kind=DockGroups[2][i];
                Icon(kind,x+25,top+17,16,ZoneTints[i]);
                Txt(R(x+40,top,74,35),Names[kind],13,White,true);
                float zero=x+144;
                Fill(R(zero,top+5,1,25),Muted);
                void Bar(int amount,bool future){
                    float width=36f*amount/peak;
                    var ink=amount<0?Gold:Mint;
                    if(amount!=0)Fill(R(zero+Min(0,width),top+(future?19:10),Max(1,Abs(width)),5),ink,2);
                    Txt(R(x+(future?255:174),top,future?87:78,35),amount==0?"0":Signed(amount),14,amount==0?Pearl:ink,true,2);
                }
                Bar(p.Gap[i],false);Bar(p.PlannedGap[i],true);
                if(Action(r,"Compare open places with funded construction"))demandFocus=i;
            }
            int k=demandFocus;
            Fill(R(x+14,y+245,332,111),Recess,7);
            Txt(R(x+23,y+248,312,24),k==0?"Homes   /   Resident places":Names[DockGroups[2][k]]+"   /   Jobs",13,ZoneTints[k],true);
            void Figure(int i,string name,int value){
                float left=x+23+i*106;
                Txt(R(left,y+273,100,20),name,12,Pearl);
                Txt(R(left,y+291,100,24),value.ToString("N0"),15,White,true);
            }
            Figure(0,"Open supply",p.supply[k]);
            Figure(1,"Vacant",Max(0,p.supply[k]-p.occupied[k]));
            Figure(2,"Being built",p.building[k]);
            Txt(R(x+23,y+313,307,22),$"Target     {p.target[k]:N0} now    →    {p.plannedTarget[k]:N0} after works",13,White,true);
            Txt(R(x+23,y+334,313,20),"Full projects assumed   ·   Before taxes",12,Pearl);
            var s=sim.Stats;
            GridUsage(x+16,y+365,Layer.Power,s.PowerUsed,s.PowerCapacity);
            GridUsage(x+16,y+392,Layer.Water,s.WaterUsed,s.WaterCapacity);
            GridUsage(x+16,y+419,Layer.Waste,p.demand,p.capacity);
        }
    }
}
