using System;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        string RailHint()=>Array.IndexOf(metro.Lines[railIndex].stops,hover)>=0
            ?"Remove station":"Station + tunnel   "+Money(metro.Price(railIndex,hover));

        void ChangeRail(int lot)
        {
            var stops=metro.Lines[railIndex].stops;
            if(lot<0&&stops.Length==0)return;
            bool remove=Array.IndexOf(stops,lot)>=0;
            var edit=new Edit{rail=railIndex,stops=(int[])stops.Clone(),
                price=remove||lot<0?0:metro.Price(railIndex,lot)};
            string error=null;
            if(lot<0)metro.Clear(railIndex);
            else error=remove?metro.Remove(railIndex,lot):metro.Add(railIndex,lot);
            if(error!=null){Notify(error);return;}
            Record(edit);
            ApplyEdit(edit);
            PlayBuild();
        }

        int riderCursor;
        void FindRider(int line,bool atlas=false)
        {
            var mode=atlas && line>=RailNetwork.Modes?TravelMode.Train:TravelMode.Metro;
            int target=atlas?line%RailNetwork.Modes:line;
            int riders=atlas?sim.RailRiders[line]:line<0?sim.Stats.LocalMetroRiders:sim.MetroRiders[line];
            if(riders<=0){Notify("No commuters on this service yet");return;}
            // Walk the packed population once instead of scanning every map
            // cell. Repeated visits to the same line reveal different riders.
            int population=sim.Stats.Population;
            for(int i=0;i<population;i++)
            {
                if(riderCursor>=population)riderCursor=0;
                if(!sim.TryScheduled(riderCursor++,out var c,out int slot))continue;
                bool matches=false;
                for(int j=0;j<c.LegCount;j++){
                    int net=c.ServiceAt(j);
                    if(ServiceId.Mode(net)==mode&&(net>=Passengers.S)==atlas&&
                       (target<0||ServiceId.Line(net)==target+1)){matches=true;break;}
                }
                if(!matches)continue;
                ShowPerson(c.Home,slot);
                return;
            }
            Notify("No commuters on this line yet");
        }

        void RailSheet(float x,float y)
        {
            Card(R(x,y,351,582));
            if(Sym(R(x+253,y+15,32,32),12,"Collapse line controls")){railExpanded=false;return;}
            Icon(38,x+33,y+32,27,Mint);
            Txt(R(x+56,y+14,225,36),"Streets Metro",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=75;
            for(int i=0;i<MetroNetwork.LineCount;i++)
            {
                var r=R(x+i*52,y,45,35);
                bool active=i==railIndex;
                var c=MetroNetwork.Color(i);
                if(active||r.Contains(mouseUI))Fill(R(r.x-2,y-2,49,39),active?White:Muted,10);
                Fill(r,Ink,9);
                Fill(R(r.x+2,y+2,41,31),c,7);
                Txt(r,"M"+(i+1),14,Ink,true,1);
                if(Action(r)){railIndex=i;Preview();}
            }
            y+=44;
            var route=metro.Lines[railIndex];var s=sim.Stats;
            int n=route.stops.Length;
            void Row(string k,string v,Color? c=null){
                Txt(R(x,y,143,22),k,14,Muted);
                Txt(R(x+144,y,162,22),v,14,c??White,true,2);
                y+=23;
            }
            Row("M"+(railIndex+1)+"   ·   "+n+" stations",route.Broken?"Street missing":route.Active?"In service":n==0?"New line":"Add a station",route.Broken?Rose:route.Active?Mint:Gold);
            Row("Tunnel and fleet",$"{route.Metres:N0} m · {route.Fleet} "+(route.Fleet==1?"train":"trains"));
            Row(route.Active?"Every "+route.Headway+" min":"No service",sim.MetroRiders[railIndex].ToString("N0")+" regular riders");
            y+=5;
            int network=Passengers.M+railIndex;
            LineOccupancy(x,y,306,network,route.Active);
            y+=89;
            Row("Line cost",Money(route.Cost)+" / mo",Gold);
            Row("Streets riders",s.LocalMetroRiders.ToString("N0"));
            Row("Network fares",wallet.TransitPass?"Free travel":Money(s.MetroRevenue)+" / mo",Mint);
            Row("Network cost",Money(s.MetroExpense)+" / mo",Gold);
            y+=6;
            if(n>0){
                // Select any station in order, including a broken stop that needs repair.
                for(int i=0;i<n;i++){
                    float dx=x+(i%8)*39,dy=y+(i/8)*31;
                    var cell=R(dx,dy,33,26);
                    int id=route.stops[i];
                    bool broken=tiles[id].kind!=Kind.Road;
                    Fill(cell,broken?Rose:cell.Contains(mouseUI)?White:MetroNetwork.Color(railIndex),7);
                    Txt(cell,(i+1).ToString(),12,Ink,true,1);
                    if(Action(cell,"Station "+(i+1)+"     /     Lot "+Location(id)))GoToLot(id,119);
                }
            }
            if(n<=8)
                Txt(R(x,y+30,306,21),n<2?"Add two stations for two-way service.":"Select a station number to visit it.",13,Muted);
            y+=62;
            Txt(R(x,y,306,21),"Click streets to add or remove stations.",13,White,true);
            Txt(R(x,y+20,306,21),"$3,500 per station + $8 per lot of tunnel.",13,Muted);
            y+=47;
            if(Button(R(x,y,147,34),"Atlas Rail  Y")){OpenRail();return;}
            if(Button(R(x+157,y,149,34),"Clear line")){ChangeRail(-1);return;}
            if(Button(R(x,y+41,147,34),"Meet a rider")){FindRider(railIndex);return;}
            if(Button(R(x+157,y+41,149,34),"Watch boarding",true))WatchLine(network);
        }

    }
}
