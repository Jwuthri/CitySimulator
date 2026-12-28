using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        RailNetwork rail;
        int networkIndex,railStation;
        static readonly int[] Frequencies={4,6,8,12,20};

        void SetupRail(bool starter,RailLine[] saved)
        {
            rail=new RailNetwork(sim,view.material,starter,saved);
            networkIndex=railStation=0;
        }
        void OpenRail()
        {
            Open(Panel.Rail);
            if(panel==Panel.Rail)FocusRail();
        }
        void FocusRail()
        {
            var line=rail.Lines[networkIndex];
            if(line.stops.Length==0)return;
            Vector3 a=rail.Station(networkIndex,0),b=a;
            for(int j=1;j<line.stops.Length;j++)
            {
                var p=rail.Station(networkIndex,j);a=Vector3.Min(a,p);b=Vector3.Max(b,p);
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
            rail.Tick(dt,cam,show?networkIndex:-1,show?hover:-1);
        }

        void FinishRail(RailLine[] before,int cost)
        {
            wallet.Money-=cost;
            Record(new Edit{railBefore=before,price=cost});
            InvalidateDailyRoutes();sim.Refresh();view.Changed();RefreshMap();
            railStation=Max(0,rail.Lines[networkIndex].stops.Length-1);
            PlayBuild();
        }
        void ChangeStation(int tile)
        {
            string issue=rail.Check(networkIndex,tile,out int cost);
            if(issue!=null || cost>wallet.Money && cost>0){Notify(issue??"Insufficient funds");return;}
            var before=rail.Snapshot();
            issue=rail.Change(networkIndex,tile,out cost);
            if(issue!=null){Notify(issue);return;}
            FinishRail(before,cost);
        }
        void UndoRail(Edit edit)
        {
            wallet.Money+=edit.price;rail.Restore(edit.railBefore);
            InvalidateDailyRoutes();sim.Refresh();view.Changed();RefreshMap();
            railStation=0;
            Notify("Rail change undone");
        }
        void ChangeFrequency(int minutes)
        {
            var line=rail.Lines[networkIndex];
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
            if(Sym(R(x+126,y+15,32,32),12,"Collapse line controls")){railExpanded=false;return;}
            RailBadge(x+22,y+18);
            Txt(R(x+56,y+12,101,36),"Atlas Rail",20,White,true);
            if(Button(R(x+162,y+14,134,33),this.metro.paris!=null?"Paris rail  U":"Streets Metro  U")){Open(Panel.Metro);return;}
            if(Sym(R(x+302,y+11,38,38),24,"Close")){Close();return;}
            x+=21;y+=60;
            bool metro=networkIndex<4;
            if(Button(R(x,y,152,36),"Subway",metro) && !metro)
            {networkIndex-=4;railStation=0;FocusRail();}
            if(Button(R(x+160,y,152,36),"Regional trains",!metro) && metro)
            {networkIndex+=4;railStation=0;FocusRail();}
            metro=networkIndex<4;
            y+=44;
            for(int j=0;j<4;j++)
            {
                int k=(metro?0:4)+j;
                var rect=R(x+j*80,y,72,37);
                Fill(rect,networkIndex==k?White:rect.Contains(mouseUI)?Solid(0x365668):Soft,9);
                Fill(R(rect.x+10,y+12,13,13),RailNetwork.Color(k),7);
                Txt(R(rect.x+31,y+3,36,31),RailNetwork.Name(k),15,networkIndex==k?Ink:White,true);
                if(Action(rect)){networkIndex=k;railStation=0;FocusRail();}
            }
            var line=rail.Lines[networkIndex];
            int n=line.stops.Length;
            y+=44;
            string state=line.Broken?"Street connection lost":n==0?"Click a street to start":n==1?"Add a second station":line.paused?"Suspended":"Running";
            Txt(R(x,y,175,22),state,14,line.Broken?Rose:line.Active?Mint:Gold,true);
            Txt(R(x+157,y,155,22),n+" stops    "+(line.Metres/1000f).ToString("0.00")+" km",14,White,true,2);
            y+=25;
            Txt(R(x,y,203,23),"Time between trains",14,Muted,true);
            Txt(R(x+205,y,107,23),line.Fleet+(line.Fleet==1?" train":" trains"),14,White,true,2);
            y+=27;
            for(int j=0;j<Frequencies.Length;j++)
            {
                int m=Frequencies[j];
                if(Button(R(x+j*63,y,59,34),m+" min",line.minutes==m && !line.paused))
                    ChangeFrequency(m);
            }
            y+=43;
            int network=Passengers.S+networkIndex;
            LineOccupancy(x,y,312,network,line.Active);
            y+=89;
            void Metric(float dx,string title,string value,Color tint)
            {
                Txt(R(x+dx,y,101,18),title,12,Muted,true);
                Txt(R(x+dx,y+18,101,24),value,15,tint,true);
            }
            Metric(0,"Regular riders",sim.RailRiders[networkIndex].ToString("N0"),White);
            Metric(107,"Monthly fares",wallet.TransitPass?"Free travel":Money(rail.Revenue(networkIndex)),Mint);
            Metric(214,"Monthly cost",Money(line.Cost),Gold);
            Fill(R(x,y+46,312,1),Line);y+=57;
            if(n==0)
            {
                Txt(R(x,y,315,26),"Start on a street",16,White,true);
                Txt(R(x,y+28,316,23),metro?"Choose the level of each station.":"Tracks follow existing roads.",14,Muted);
                Txt(R(x,y+51,316,23),"Two stations start a new service.",14,Muted);
            }
            else
            {
                railStation=Clamp(railStation,0,n-1);
                if(Button(R(x,y,38,30),"‹"))railStation=(railStation+n-1)%n;
                if(Button(R(x+275,y,37,30),"›"))railStation=(railStation+1)%n;
                int id=line.stops[railStation];
                int wait=rail.UntilDeparture(networkIndex,railStation);
                string timing=wait<0?"No service":wait==0?"Boarding":"Next in "+wait+" min";
                Txt(R(x+43,y,227,30),"Station "+(railStation+1)+" / "+n+"   ·   "+timing,14,White,true,1);
                if(Button(R(x,y+38,151,32),"Locate station"))
                {goal=rail.Station(networkIndex,railStation);goalDistance=157;goalTilt=44;
                    if(metro&&line.Elevated(railStation))goal.y=MetroProfile.Deck;}
                if(Button(R(x+159,y+38,153,32),"Remove station")){ChangeStation(id);return;}
            }
            y+=83;
            if(Button(R(x,y,96,34),"Fit line"))FocusRail();
            if(Button(R(x+103,y,106,34),line.paused?"Resume":"Suspend"))ChangeFrequency(line.paused?line.minutes:0);
            if(Button(R(x+216,y,96,34),"Clear line") && n>0)
            {
                var before=rail.Snapshot();rail.Clear(networkIndex);FinishRail(before,0);return;
            }
            y+=39;
            if(Button(R(x,y,151,34),"Meet a rider")){FindRider(networkIndex,true);return;}
            if(Button(R(x+159,y,153,34),"Watch boarding",true)){WatchLine(network);return;}
            y+=40;
            if(metro&&n>0){
                if(LevelControl(x,y,railStation,line.Elevated(railStation)))ChangeLevel(true);
            }else Txt(R(x,y,318,22),metro?"$1,400 per station  +  $3/m of track":"$2,400 per station  +  $5/m of track",13,Muted);
            if(hover>=0 && !OverHud(Input.mousePosition))
            {
                string issue=rail.Check(networkIndex,hover,out int price);
                if(price>wallet.Money && price>0)issue="Insufficient funds";
                string hint=issue??(rail.IsStation(networkIndex,hover)?"Remove station":"Add station    $"+price.ToString("N0"));
                float w=Max(145,Min(421,hint.Length*7.56f+29));
                Rect box=R(Clamp(mouseUI.x+17,8,W-w-11),Clamp(mouseUI.y+22,80,H-153),w,34);
                Fill(box,Ink,9);Txt(box,hint,13,issue!=null?Rose:Mint,true,1);
            }
        }
    }
}
