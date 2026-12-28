using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly MoveOffer[] moveOptions=new MoveOffer[4];
        int movingResident,moveCount,moveSelection;
        bool preferNearby;

        void SearchHomes(int id,bool nearby){
            preferNearby=nearby;
            movingResident=id;
            moveSelection=0;
            moveCount=sim.FindVacancies(id,moveOptions,nearby);
            if(moveCount>0)GoToLot(moveOptions[0].Destination);
        }

        void MovePanel(float x,float y,Citizen person,Household account)
        {
            Txt(R(x,y,306,27),account.Homeless?"Find permanent housing":"Move household",18,White,true);
            Txt(R(x,y+29,306,23),$"{account.Members} residents   ·   From {Location(account.Home)}",14,Muted);
            if(Button(R(x,y+61,148,33),"Lowest rent",!preferNearby))SearchHomes(person.Id,false);
            if(Button(R(x+158,y+61,148,33),"Closest first",preferNearby))SearchHomes(person.Id,true);
            if(moveCount==0){
                Txt(R(x,y+127,306,24),"No suitable vacancies found.",16,Gold,true);
                Txt(R(x,y+164,306,24),"Look for an affordable vacant unit with",14,White);
                Txt(R(x,y+186,306,24),"utilities and room for everyone. Workers",14,White);
                Txt(R(x,y+208,306,24),"need a road connection to their jobs.",14,White);
                Txt(R(x,y+252,306,24),"Try adding homes or enabling rental aid.",14,Muted);
            }else{
                for(int k=0;k<moveCount;k++){
                    var option=moveOptions[k];var r=R(x,y+110+37*k,306,33);
                    bool current=k==moveSelection;
                    Fill(r,current?Solid(0x235451):Soft,8);
                    Txt(R(x+9,r.y+4,92,24),Location(option.Destination),14,current?Mint:White,true);
                    Txt(R(x+98,r.y+4,94,24),option.Distance+" blocks",13,Muted,false,1);
                    Txt(R(x+183,r.y+4,114,24),Money(option.Rent)+" / mo",14,White,true,2);
                    if(Action(r,"Preview vacant home")){moveSelection=k;GoToLot(option.Destination);}
                }
                var choice=moveOptions[moveSelection];
                void Cost(int i,string label,int value){
                    Txt(R(x,y+262+24*i,202,22),label,14,Muted);
                    Txt(R(x+193,y+262+24*i,113,22),Money(value),14,value<0?Rose:White,true,2);
                }
                Cost(0,account.Owner?"Sale less debt and 3%":"Current savings",account.Owner?choice.Proceeds:account.Savings);
                Cost(1,choice.Recovery?"Moving fee waived":"Moving fee",-choice.Fee);
                Cost(2,"Arrears paid on move",choice.Arrears-account.Arrears);
                Cost(3,"Savings after move",choice.Cash);
                Txt(R(x,y+364,306,22),"12-month rent cap. Travel costs may change.",13,Muted);
                if(Button(R(x,y+396,306,40),account.Owner?"Sell and move to "+Location(choice.Destination):
                        "Sign lease at "+Location(choice.Destination),true)){
                    if(!sim.Relocate(person.Id,choice)){
                        SearchHomes(person.Id,preferNearby);
                        Notify("Offer changed. Review the updated homes.");
                        return;
                    }
                    movingResident=0;householdDetails=viewTerms=false;
                    sim.TryCitizen(person.Id,out var moved);
                    sim.TryHousehold(moved,out var family);
                    personLot=moved.Home;personSlot=ResolveSlot(moved,family);
                    following=false;StopTour();InvalidateDailyRoutes();
                    traffic.Refresh();view.Changed();RefreshMap();GoToLot(moved.Home);
                    Notify("Household moved to "+Location(moved.Home));
                    return;
                }
            }
            if(Button(R(x,y+446,306,36),"Back to terms")){
                movingResident=0;
                GoToLot(account.Home);
            }
        }
    }
}
