using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        RailNetwork rail;
        int railIndex,railStation;
        static readonly int[] Frequencies={4,6,8,12,20};

        void SetupRail(bool starter,RailLine[] saved)
        {
            rail=new RailNetwork(sim,view.material,starter,saved);
            railIndex=railStation=0;
        }
        void OpenRail()
        {
            Open(Panel.Rail);
            if(panel==Panel.Rail)FocusRail();
        }
        void FocusRail()
        {
            var line=rail.Lines[railIndex];
            if(line.stops.Length==0)return;
            Vector3 a=rail.Station(railIndex,0),b=a;
            for(int j=1;j<line.stops.Length;j++)
            {
                var p=rail.Station(railIndex,j);a=Vector3.Min(a,p);b=Vector3.Max(b,p);
            }
            goal=(a+b)*.5f;
            goalTilt=68;
            goalDistance=Clamp((b-a).magnitude*1.81f,207,12700);
            goal+=Quaternion.Euler(0,goalAngle,0)*Vector3.right*(goalDistance*.117f);
        }
        void RailTick(float dt)
        {
            bool show=panel==Panel.Rail && !hideUI;
            rail.MapDistance=distance;rail.SelectedStation=railStation;
            rail.Tick(dt,cam,show?railIndex:-1,show?hover:-1);
        }

        void FinishRail(RailLine[] before,int cost)
        {
            wallet.Money-=cost;
            Record(new Edit{railBefore=before,price=cost});
            sim.Refresh();RefreshMap();
            railStation=Max(0,rail.Lines[railIndex].stops.Length-1);
            PlayBuild();
        }
        void ChangeStation(int tile)
        {
            string issue=rail.Check(railIndex,tile,out int cost);
            if(issue!=null || cost>wallet.Money && cost>0){Notify(issue??"Insufficient funds");return;}
            var before=rail.Snapshot();
            issue=rail.Change(railIndex,tile,out cost);
            if(issue!=null){Notify(issue);return;}
            FinishRail(before,cost);
        }
        void UndoRail(Edit edit)
        {
            wallet.Money+=edit.price;rail.Restore(edit.railBefore);
            sim.Refresh();RefreshMap();
            railStation=0;
            Notify("Rail change undone");
        }
        void ChangeFrequency(int minutes)
        {
            var line=rail.Lines[railIndex];
            if(minutes==line.minutes && !line.paused)return;
            var old=rail.Snapshot();
            line.paused=minutes==0;
            if(minutes>0)line.minutes=minutes;
            rail.Refresh();FinishRail(old,0);
        }
        void RailBadge(float x,float y)
        {
            Fill(R(x,y,22,21),Mint,5);
            Fill(R(x+3,y+4,16,8),Ink,2);
            Fill(R(x+4,y+15,4,4),Ink,2);
            Fill(R(x+14,y+15,4,4),Ink,2);
            Fill(R(x+2,y+23,18,2),Mint,1);
        }
        void RailPanel()
        {
            float x=W-377,y=96;
            Card(R(x,y,355,591));
            RailBadge(x+22,y+18);
            Txt(R(x+56,y+12,238,36),"Rail network",20,White,true);
            if(Sym(R(x+302,y+11,38,38),24,"Close")){Close();return;}
            x+=21;y+=60;
            bool metro=railIndex<4;
            if(Button(R(x,y,152,36),"Metro",metro) && !metro)
            {railIndex-=4;railStation=0;FocusRail();}
            if(Button(R(x+160,y,152,36),"Regional trains",!metro) && metro)
            {railIndex+=4;railStation=0;FocusRail();}
            metro=railIndex<4;
            y+=46;
            for(int j=0;j<4;j++)
            {
                int k=(metro?0:4)+j;
                var rect=R(x+j*80,y,72,37);
                Fill(rect,railIndex==k?White:rect.Contains(mouseUI)?Solid(0x365668):Soft,9);
                Fill(R(rect.x+10,y+12,13,13),RailNetwork.Color(k),7);
                Txt(R(rect.x+31,y+3,36,31),RailNetwork.Name(k),15,railIndex==k?Ink:White,true);
                if(Action(rect)){railIndex=k;railStation=0;FocusRail();}
            }
            var line=rail.Lines[railIndex];
            int n=line.stops.Length;
            y+=50;
            string state=line.Broken?"Street connection lost":n<2?"Planning":line.paused?"Suspended":"Running";
            Txt(R(x,y,175,22),state,14,line.Broken?Rose:line.Active?Mint:Gold,true);
            Txt(R(x+157,y,155,22),n+" stops    "+(line.Metres/1000f).ToString("0.00")+" km",14,White,true,2);
            y+=30;
            Fill(R(x,y,312,1),Line);y+=9;
            Txt(R(x,y,310,23),"Time between trains",14,Muted,true);
            y+=29;
            for(int j=0;j<Frequencies.Length;j++)
            {
                int m=Frequencies[j];
                if(Button(R(x+j*63,y,59,34),m+" min",line.minutes==m && !line.paused))
                    ChangeFrequency(m);
            }
            y+=45;
            string[] labels={"Commuters","Trains","On board","Waiting"};
            int[] values={sim.RailRiders[railIndex],line.Fleet,line.Onboard,line.Waiting};
            for(int j=0;j<4;j++)
            {
                float left=x+(j==0?0:98+(j-1)*73);
                Txt(R(left,y,96,21),labels[j],12,Muted,true);
                Txt(R(left,y+20,84,28),values[j].ToString("N0"),18,White,true);
            }
            y+=54;
            Txt(R(x,y,160,25),"Monthly fares",14,Muted);
            Txt(R(x+139,y,173,25),"+$"+rail.Revenue(railIndex).ToString("N0"),15,Mint,true,2);
            y+=25;
            Txt(R(x,y,160,25),"Operating cost",14,Muted);
            Txt(R(x+139,y,173,25),"−$"+line.Cost.ToString("N0"),15,Gold,true,2);
            y+=33;
            Fill(R(x,y,312,1),Line);y+=11;
            if(n==0)
            {
                Txt(R(x,y,315,26),"Start on a street",16,White,true);
                Txt(R(x,y+28,316,23),metro?"Tunnels connect stations directly.":"Tracks follow existing roads.",14,Muted);
                Txt(R(x,y+51,316,23),"Two stations start a new service.",14,Muted);
            }
            else
            {
                railStation=Clamp(railStation,0,n-1);
                if(Button(R(x,y,38,30),"‹"))railStation=(railStation+n-1)%n;
                if(Button(R(x+275,y,37,30),"›"))railStation=(railStation+1)%n;
                int id=line.stops[railStation];
                int wait=rail.UntilDeparture(railIndex,railStation);
                string timing=wait<0?"No service":wait==0?"Boarding":"Next in "+wait+" min";
                Txt(R(x+43,y,227,30),"Station "+(railStation+1)+" / "+n+"   ·   "+timing,14,White,true,1);
                if(Button(R(x,y+38,151,32),"Locate station"))
                {goal=rail.Station(railIndex,railStation);goalDistance=157;goalTilt=44;}
                if(Button(R(x+159,y+38,153,32),"Remove station")){ChangeStation(id);return;}
            }
            y+=83;
            if(Button(R(x,y,96,34),"Fit line"))FocusRail();
            if(Button(R(x+103,y,106,34),line.paused?"Resume":"Suspend"))ChangeFrequency(line.paused?line.minutes:0);
            if(Button(R(x+216,y,96,34),"Clear line") && n>0)
            {
                var before=rail.Snapshot();rail.Clear(railIndex);FinishRail(before,0);return;
            }
            y+=45;
            Txt(R(x,y,315,22),"Click a street to add or remove a station.",13,White,true);
            Txt(R(x,y+22,318,22),metro?"$1,400 per station  +  $3/m of tunnel":"$2,400 per station  +  $5/m of track",13,Muted);
            if(hover>=0 && !OverHud(Input.mousePosition))
            {
                string issue=rail.Check(railIndex,hover,out int price);
                if(price>wallet.Money && price>0)issue="Insufficient funds";
                string hint=issue??(rail.IsStation(railIndex,hover)?"Remove station":"Add station    $"+price.ToString("N0"));
                float w=Max(145,Min(421,hint.Length*7.56f+29));
                Rect box=R(Clamp(mouseUI.x+17,8,W-w-11),Clamp(mouseUI.y+22,80,H-153),w,34);
                Fill(box,Ink,9);Txt(box,hint,13,issue!=null?Rose:Mint,true,1);
            }
        }
    }
}
