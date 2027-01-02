using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int parisPage=-1,parisFirst,parisTerminal,parisLater;
        bool ParisOpen=>metro?.paris!=null&&parisPage>=0;
        static readonly string[] ParisTabs={"Métro","RER","Transilien","TER"};
        static readonly string[] ParisKinds={"METRO ","RER ","TRAIN "};
        void ParisChoose(int page){
            parisPage=page;parisFirst=metroStation=parisLater=parisTerminal=0;
            var data=metro.paris;
            if(page==data.routes.Length){railIndex=0;return;}
            var r=data.routes[page];
            railIndex=r.runs.Length>0?r.runs[0].line:0;
            int first=Array.FindIndex(r.stations,s=>s.tile>=0);
            if(first>=0)parisFirst=first/8*8;
        }
        void ChooseMetro(int line){
            parisPage=-1;
            if(line>=MetroNetwork.Editable&&metro.paris!=null){
                int page=Array.FindIndex(metro.paris.routes,r=>Array.Exists(r.runs,run=>run.line==line));
                if(page>=0)ParisChoose(page);
            }
            railIndex=line;metroStation=0;
        }
        void ParisPick(int tile){
            var routes=metro.paris.routes;
            for(int step=0;step<routes.Length;step++){
                int index=(parisPage+step)%routes.Length;
                var r=routes[index];
                int i=Array.FindIndex(r.stations,s=>s.tile==tile);
                if(i<0)continue;
                ParisChoose(index);ParisFocus(r,i);return;
            }
        }
        void ParisFocus(ParisRail.Route route,int i){
            var s=route.stations[i];
            if(s.tile<0)return;
            parisFirst=i/8*8;
            foreach(var run in route.runs){
                int ordinal=Array.IndexOf(run.indices,i);
                if(ordinal<0)continue;
                railIndex=run.line;metroStation=ordinal;break;
            }
            GoToLot(s.tile,128);
            Notify(route.Code+"   ·   "+s.name);
        }
        static string ParisShort(string name,int max)=>name.Length>max?name.Substring(0,max-1)+"…":name;

        void ParisSheet(float x,float y){
            var data=metro.paris;
            var routes=data.routes;
            bool ter=parisPage==routes.Length;
            Card(R(x,y,351,582));
            Icon(38,x+33,y+31,26,Mint);
            if(Button(R(x+55,y+12,225,37),"Greater Paris  /  Regional map")){ShowRegion(parisPage);return;}
            if(Sym(R(x+299,y+12,38,38),24,"Close")){Close();return;}
            x+=18;y+=59;
            int tab=ter?3:Array.FindIndex(ParisKinds,k=>routes[parisPage].name.StartsWith(k));
            float left=x;
            for(int i=0;i<4;i++){
                float width=i==2?106:i==0?76:59;
                if(Button(R(left,y,width,34),ParisTabs[i],tab==i)){
                    ParisChoose(i==3?routes.Length:Array.FindIndex(routes,r=>r.name.StartsWith(ParisKinds[i])));return;
                }
                left+=width+5;
            }
            if(ter)ParisDepartures(x,y+49,data);
            else ParisStations(x,y+49,routes,tab);
            Fill(R(x,y+457,315,1),Line);
            if(Button(R(x,y+469,152,36),"Build local line")){parisPage=-1;railIndex=metroStation=0;Preview();return;}
            if(Button(R(x+161,y+469,154,36),"Atlas Rail   Y"))OpenRail();
        }

        void ParisStations(float x,float y,ParisRail.Route[] routes,int tab){
            int number=0;
            for(int i=0;i<routes.Length;i++){
                var r=routes[i];
                if(!r.name.StartsWith(ParisKinds[tab]))continue;
                var cell=R(x+(number%9)*35,y+(number/9)*36,31,30);
                number++;
                if(i==parisPage||cell.Contains(mouseUI))Fill(R(cell.x-2,cell.y-2,35,34),i==parisPage?White:Muted,10);
                Color c=Geo.C(r.colour,255);
                Fill(cell,c,8);
                string code=r.name.Substring(ParisKinds[tab].Length);
                Txt(cell,code,code.Length>2?11:15,c.grayscale>.56f?Ink:Color.white,true,1);
                if(Action(cell,r.name+"   /   "+r.stations.Length+" stations")){ParisChoose(i);return;}
            }
            y+=76;
            var route=routes[parisPage];
            var stations=route.stations;
            bool live=route.runs.Length>0;
            int inCity=0,aboard=0,waiting=0,standing=0,left=0,retry=0,road=0,walk=0,transfer=0;
            float late=0;
            foreach(var s in stations)if(s.tile>=0)inCity++;
            foreach(var run in route.runs){
                aboard+=metro.Lines[run.line].Onboard;
                waiting+=metro.Lines[run.line].Waiting;
                var t=passengers.lines[Passengers.M+run.line];
                if(t?.standing==null)continue;
                standing+=ShuttleClock.Sum(t.standing);left+=t.leftBehind;retry+=t.reboarded;
                road+=t.byRoad;walk+=t.onFoot;transfer+=t.byTransit;late=Max(late,t.delay);
            }
            string summary=inCity==0?"Regional service":live?inCity+" in city":"Onward service";
            Txt(R(x,y,239,28),route.Code+"   ·   "+summary,16,White,true);
            if(Button(R(x+245,y,31,28),"‹"))parisFirst=parisFirst==0?(stations.Length-1)/8*8:parisFirst-8;
            if(Button(R(x+282,y,31,28),"›"))parisFirst=parisFirst+8>=stations.Length?0:parisFirst+8;
            y+=34;
            for(int i=parisFirst;i<Min(stations.Length,parisFirst+8);i++){
                var s=stations[i];
                var row=R(x,y+(i-parisFirst)*28,314,27);
                bool local=s.tile>=0;
                if(row.Contains(mouseUI))Fill(row,Line,6);
                Fill(R(x+4,row.y+9,9,9),local?Geo.C(route.colour,255):Muted,5);
                Txt(R(x+22,row.y,251,27),ParisShort(s.name,33),13,local?White:Muted,local);
                Txt(R(x+274,row.y,36,27),local?"Visit":"Map",12,local?Mint:Gold,false,2);
                if(Action(row,s.name)){
                    if(local)ParisFocus(route,i);
                    else ShowRegion(parisPage,NearestStop(parisPage,new Vector2(s.x,s.z)));
                    return;
                }
            }
            y+=229;
            var status=R(x,y,314,23);
            Txt(status,live?$"{aboard:N0} aboard · {standing:N0} standing · {waiting:N0} waiting":$"{parisFirst+1}–{Min(parisFirst+8,stations.Length)} of {stations.Length} stops   ·   Regional connection",13,Pearl);
            if(live&&status.Contains(mouseUI))tip=$"Last 10 min · {retry} boarded after waiting · {transfer} switched lines · {road} by road incl. bike-share · {walk} walking";
            if(live){
                var l=metro.Lines[railIndex];
                Txt(R(x,y+25,167,18),l.Broken?"Street missing":$"{l.Fleet} trains · {l.Headway} min",13,l.Broken?Rose:Mint,true);
                Txt(R(x,y+43,167,18),$"{left} left behind · +{RoundToInt(late*60)}s max",12,left>0?Gold:Pearl);
                if(l.Active&&PrimaryButton(R(x+169,y+28,145,33),"Watch boarding"))WatchLine(Passengers.M+railIndex);
            }else if(PrimaryButton(R(x,y+28,314,33),$"{sim.Region.lines[parisPage].boardings:N0} boardings   /   Open map"))ShowRegion(parisPage);
        }

        void ParisDepartures(float x,float y,ParisRail data){
            var board=data.board;
            int a=parisTerminal,b=a+1;
            while(b<board.Length&&board[b].origin==board[a].origin)b++;
            var station=board[a];
            Txt(R(x,y,234,31),ParisShort(station.origin,28),15,White,true);
            if(Button(R(x+243,y,32,31),"‹")){
                int i=a==0?board.Length-1:a-1;
                while(i>0&&board[i-1].origin==board[i].origin)i--;
                parisTerminal=i;parisLater=0;return;
            }
            if(Button(R(x+282,y,32,31),"›")){parisTerminal=b%board.Length;parisLater=0;return;}
            int now=FloorToInt(localTime*60)%1440;
            int first=a;
            while(first<b&&board[first].minute<now)first++;
            Txt(R(x,y+38,314,24),"TER departures    /    "+ClockText(now)+"    ·    "+(b-a)+" daily",14,Mint,true);
            Fill(R(x,y+70,314,1),Line);
            for(int i=0;i<Min(8,b-a-parisLater);i++){
                int k=first-a+i+parisLater;
                var d=board[a+k%(b-a)];
                float top=y+78+i*29;
                Txt(R(x,top,77,28),ClockText(d.minute)+(k>=b-a?" +1":""),14,k>=b-a?Muted:Mint,true);
                var row=R(x+80,top,234,28);
                Txt(row,ParisShort(d.destination,29),14,White,true);
                if(Action(row,d.destination)){ShowDeparture(d);return;}
            }
            Txt(R(x,y+318,314,22),"SNCF   ·   "+data.date+"   ·   Repeating timetable",13,Muted);
            Txt(R(x,y+341,314,22),"Select a train to track it    /    +1 tomorrow",13,Muted);
            var platform=data.Platform(a);
            if(platform!=null){
                if(Button(R(x,y+370,145,33),"Find platform")){
                    goal=platform.train.Berth+Vector3.up*3;goalDistance=149;goalTilt=48;
                }
            }else if(Button(R(x,y+370,145,33),"Open station"))ShowDeparture(station);
            if(b-a>8&&Button(R(x+154,y+370,160,33),parisLater+8>=b-a?"Next departures":"Later trains"))
                parisLater=parisLater+8>=b-a?0:parisLater+8;
        }
    }
}
