using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool nearPlatform,showConnections;
        void DistrictView(float edge,int now){
            var g=sim.Region;var h=g.hubs[hubId];
            var visit=g.AtPlatform(hubId,parisPage,now);
            var t=g.trains[visit.service];
            if(Event.current.type==EventType.Repaint){
                g.scene??=new ParisRegion.PlatformScene();
                var picture=g.scene.Draw(hubId,parisPage,g.Levels(hubId),RouteInk(parisPage),visit,view.streetLibrary,now,nearPlatform);
                GUI.DrawTexture(R(0,0,edge,H),picture,ScaleMode.ScaleAndCrop);
            }
            Card(R(18,93,Min(edge-250,523),77));
            Txt(R(35,101,472,29),RegionCode(parisPage)+"    /    "+ParisShort(h.name,34),20,White,true);
            string call=visit.ordinal==t.calls.Length-1?"Arrives "+ClockText(visit.call.arr/60):"Departs "+ClockText(visit.call.dep/60);
            Txt(R(35,134,482,25),call+$"    ·    {visit.Board} boarding    ·    {visit.Exit} leaving",15,Mint,true);
            if(Button(R(edge-192,95,174,37),"‹   Regional map",true))showDistrict=false;
            if(Button(R(edge-192,141,174,37),nearPlatform?"District view":"Platform view"))nearPlatform=!nearPlatform;
            Card(R(18,H-76,edge-36,58));
            Txt(R(35,H-68,edge-255,41),"Station model    /    "+ParisShort(g.hubs[t.calls[0].hub].name,26)+"   →   "+
                ParisShort(g.hubs[t.calls[t.calls.Length-1].hub].name,26),15,White,true);
            if(Button(R(edge-185,H-65,148,37),"Inspect train"))InspectTrain(visit.service);
        }

        void RegionHud(){
            var g=sim.Region;
            int now=ParisRegion.Seconds(localTime);
            AtlasNetwork(now,out int movingCount,out int load);
            float edge=W-GreaterParisWidth;
            if(showDistrict)DistrictView(edge,now);
            Card(R(18,16,edge-36,62));
            if(Button(R(32,28,131,38),"‹   Paris streets")){regionShown=false;return;}
            Txt(R(186,21,250,30),"Greater Paris",21,White,true);
            Txt(R(186,49,250,19),$"{g.hubs.Length} stations   /   Weekday service",13,Pearl);
            Txt(R(430,22,230,26),$"{g.inbound:N0} into Paris",16,Mint,true);
            Txt(R(430,47,230,20),$"{g.outbound:N0} out   ·   {g.outer:N0} outer",13,Pearl);
            Txt(R(edge-314,27,88,40),ClockText(now/60),22,White,true,1);
            for(int i=0;i<4;i++)if(Sym(R(edge-212+i*45,29,40,36),13+i,SpeedHint(i),rate==i))SetSpeed(i);
            if(!showDistrict){
            if(Button(R(edge-62,98,41,39),"+"))atlasScale=Min(.48f,atlasScale*1.65f);
            if(Button(R(edge-62,143,41,39),"−"))atlasScale=Max(.00075f,atlasScale/1.65f);
            if(Button(R(edge-62,188,41,39),"Fit"))FitRegion();
            if(Button(R(edge-62,233,41,39),"All",showConnections))showConnections=!showConnections;
            Card(R(18,H-60,edge-36,44));
            Fill(R(36,H-43,10,10),White,5);
            Txt(R(54,H-56,90,36),"Station",14,White,true);
            Fill(R(134,H-43,10,10),Gold,3);
            Txt(R(152,H-56,65,36),"Train",14,White,true);
            Txt(R(222,H-56,418,36),"Scroll to zoom   /   Right-drag to pan   /   Click to inspect",13,Muted);
            float km=Pow(10,Floor(Log10(125/(atlasScale*1000))));
            if(km*atlasScale*1000<25)km*=5;
            else if(km*atlasScale*1000<60)km*=2;
            float bar=km*1000*atlasScale;
            Fill(R(edge-179-bar,H-39,bar,2),Mint);
            Txt(R(edge-168,H-55,135,32),km>=1?km.ToString("0")+" km":RoundToInt(km*1000)+" m",14,White,true);
            Txt(R(0,H-17,edge-20,16),"© OpenStreetMap contributors   ·   OpenFreeMap   /   Île-de-France Mobilités   ·   SNCF",11,Muted,false,2);

            }
            Fill(R(edge,0,GreaterParisWidth,H),Solid(0x121c24));
            float x=edge+21;
            int mode=parisPage<17?0:parisPage<22?1:parisPage<31?2:3;
            float left=x;
            for(int i=0;i<4;i++){
                float width=i==2?113:i==0?86:70;
                if(Button(R(left,25,width,38),ParisTabs[i],i==mode)){ShowRegion(modeStarts[i]);return;}
                left+=width+7;
            }
            if(mode==3)Txt(R(x,80,360,32),"Regional trains   /   Paris terminals",17,White,true);
            else for(int i=modeStarts[mode];i<modeStarts[mode+1];i++){
                int n=i-modeStarts[mode];
                var r=R(x+40*(n%9),79+40*(n/9),34,34);
                if(i==parisPage||r.Contains(mouseUI))Fill(R(r.x-3,r.y-3,40,40),White,11);
                var color=RouteInk(i);
                Fill(r,color,9);
                string code=metro.paris.routes[i].name.Substring(ParisKinds[mode].Length);
                Txt(r,code,code.Length>2?12:17,color.grayscale>.55f?Ink:Color.white,true,1);
                if(Action(r)){ShowRegion(i);return;}
            }
            float y=mode==0?171:129;
            var line=g.lines[parisPage];
            Fill(R(x,y,5,50),RouteInk(parisPage),2);
            Txt(R(x+17,y-3,340,28),$"{RegionCode(parisPage)}    /    {line.stops.Count} stops    ·    {line.trains.Count:N0} runs",18,White,true);
            Txt(R(x+17,y+25,350,25),$"{movingCount} running    ·    {load:N0} aboard    ·    {line.boardings:N0} rides",14,Pearl);
            y+=68;
            Fill(R(x,y,360,1),Line);
            if(express<0)DistrictPanel(x,y+15,now);
            else TrainPanel(x,y+15,now);
            Txt(R(x,H-41,360,25),(g.simulated&(1<<parisPage))!=0?"Simulated service   /   Every 8 minutes":"8 Jan 2027   /   Repeating weekday timetable",13,Muted,false,1);
        }

        void DistrictPanel(float x,float y,int now){
            var g=sim.Region;var h=g.hubs[hubId];
            var stops=g.lines[parisPage].stops;
            int k=stops.IndexOf(hubId);
            Txt(R(x,y,130,26),$"STOP   {k+1} / {stops.Count}",13,Mint,true);
            if(Button(R(x+133,y,133,31),"Visit in 3D",true)){TravelTo(hubId);return;}
            if(Button(R(x+277,y,37,31),"‹")){SelectDistrict(stops[(k+stops.Count-1)%stops.Count],true);return;}
            if(Button(R(x+322,y,37,31),"›")){SelectDistrict(stops[(k+1)%stops.Count],true);return;}
            Txt(R(x,y+36,360,34),ParisShort(h.name,29),21,White,true);
            Txt(R(x,y+73,360,24),$"{h.leaving:N0} travelling from home    ·    {h.visiting:N0} visitors",14,Pearl);
            Txt(R(x,y+98,360,24),$"{h.homes:N0} residents    /    {h.jobs:N0} jobs in catchment",14,Muted);
            y+=136;
            if(h.city){
                if(h.tile>=0&&Button(R(x,y,360,36),"Visit in Paris",true)){
                    regionShown=false;GoToLot(h.tile,132);return;
                }
                if(h.tile<0)Txt(R(x,y,360,36),"Regional terminal",15,Gold,true);
            }else{
                for(int i=0;i<2;i++){
                    int level=i==0?g.Levels(hubId)%10:g.Levels(hubId)/10;
                    string title=i==0?"homes":"jobs";
                    var r=R(x+i*184,y,176,36);
                    if(level>=4)Txt(r,"Max "+title,14,Muted,true,1);
                    else if(Button(r,$"+200 {title}   $1,600",wallet.Money>=ParisRegion.Price)){
                        g.Build(hubId,i==1);return;
                    }
                }
                Txt(R(x,y+40,360,22),$"City funds   ${wallet.Money:N0}   /   Station district",13,wallet.Money<ParisRegion.Price?Rose:Muted);
            }
            y+=75;
            float next=x;
            for(int i=0;i<g.lines.Length;i++){
                if(i==parisPage)continue;
                int other=(h.mask&(1u<<i))!=0?hubId:h.concourse;
                if(other<0||(g.hubs[other].mask&(1u<<i))==0)continue;
                var chip=R(next,y,53,27);
                Color ink=RouteInk(i);
                Fill(chip,ink,6);
                Txt(chip,RegionCode(i),12,ink.grayscale>.55f?Ink:Color.white,true,1);
                if(Action(chip)){ShowRegion(i,other);return;}
                next+=59;
                if(next>x+310){next=x;y+=32;}
            }
            if(next>x)y+=36;
            upcoming.Clear();
            for(int pass=0;pass<2;pass++)foreach(var l in h.departures){
                if(g.trains[l.train].line==parisPage&&(ParisRegion.ServiceTime(g.Start(l))<now)==(pass==1))upcoming.Add(l);
            }
            int rows=Max(1,FloorToInt((H-y-93)/36));
            if(departPage>=upcoming.Count)departPage=0;
            Txt(R(x,y,145,30),"Departures",17,White,true);
            if(Button(R(x+142,y,106,30),showDistrict?"Map":"Platform"))showDistrict=!showDistrict;
            if(upcoming.Count>rows&&Button(R(x+254,y,106,30),departPage+rows<upcoming.Count?"Later   ›":"Earliest"))
                departPage=departPage+rows<upcoming.Count?departPage+rows:0;
            y+=40;
            for(int i=departPage;i<Min(departPage+rows,upcoming.Count);i++){
                var leg=upcoming[i];
                int t=ParisRegion.ServiceTime(g.Start(leg));
                var row=R(x,y,360,34);
                Fill(row,row.Contains(mouseUI)?Soft:Solid(0x1c2933),5);
                Txt(R(x+8,y,77,34),ClockText(t/60)+(t+(t<now?86400:0)>=(now/86400+1)*86400?" +1":""),14,Mint,true);
                Txt(R(x+87,y,214,34),ParisShort(g.hubs[g.Destination(leg)].name,25),14,White,true);
                Txt(R(x+299,y,53,34),g.trains[leg.train].calls[leg.from].load+"  ›",14,Gold,true,2);
                if(Action(row)){InspectTrain(leg.train);return;}
                y+=36;
            }
            if(upcoming.Count==0)Txt(R(x,y,360,32),"Arrivals only",15,Muted);
        }

        void TrainPanel(float x,float y,int now){
            var g=sim.Region;var t=g.trains[express];var c=t.calls;
            int at=t.At(now);
            int j=at>=0?at:0;
            if(Button(R(x,y,138,34),"‹   Station")){SelectDistrict(hubId,false);return;}
            if(Button(R(x+241,y,119,34),"3D train",true)){StartParisRide(express);return;}
            if(at>=0&&Button(R(x+146,y,87,34),"Track",regionTrack)){
                regionTrack=!regionTrack;
                if(regionTrack)atlasScale=Max(.065f,atlasScale);
            }
            y+=49;
            void Stop(int index,int when){
                var row=R(x,y,360,29);
                Txt(R(x,y,64,29),ClockText(when/60),16,Mint,true);
                Txt(R(x+70,y,290,29),ParisShort(g.hubs[c[index].hub].name,30),16,White,true);
                if(Action(row))SelectDistrict(c[index].hub,true);
                y+=30;
            }
            Stop(0,c[0].dep);Stop(c.Length-1,c[c.Length-1].arr);
            if(express<0)return;
            y+=10;
            Txt(R(x,y,360,26),at<0?"Scheduled   /   "+c.Length+" stops":"Next   /   "+ParisShort(g.hubs[c[Min(j+1,c.Length-1)].hub].name,31),15,Pearl,true);
            Txt(R(x,y+30,360,23),$"{c[j].load} / {t.Capacity} "+(at<0?"at origin":"aboard")+$"    ·    +{c[j].board} on    −{c[j].exit} off",14,Muted);
            Fill(R(x,y+62,360,6),Soft,3);Fill(R(x,y+62,360*c[j].load/(float)t.Capacity,6),Mint,3);
            y+=94;
            int n=t.manifest.Count;
            if(n==0){Txt(R(x,y,360,26),"No regional passengers booked",15,Muted);return;}
            manifestPage%=n;
            if(Button(R(x+274,y,38,31),"‹"))manifestPage=(manifestPage+n-1)%n;
            if(Button(R(x+322,y,38,31),"›"))manifestPage=(manifestPage+1)%n;
            int person=t.manifest[manifestPage];
            var rider=g.people[person];
            int id=rider.trip;
            var b=g.bookings[id];
            Txt(R(x,y,146,29),ParisShort(rider.Name,15),16,White,true);
            if(Button(R(x+148,y,115,31),"Follow in 3D",true)){StartParisRide(express,id,person);return;}
            float moment=ParisRegion.Today(rider,now);
            string phase=moment<rider.leave||moment>=rider.finish?"At home":
                moment<rider.arrive?"To work":moment<rider.back?"At work":"Going home";
            foreach(var leg in b.legs)
                if(moment>=g.Start(leg)&&moment<g.End(leg))phase="On "+RegionCode(g.trains[leg.train].line);
            Txt(R(x,y+33,360,23),$"Passenger {manifestPage+1} of {n}   /   {phase}",14,Pearl);
            y+=67;
            for(int i=0;i<b.legs.Length;i++){
                var l=b.legs[i];
                if(i==0||i==b.legs.Length/2){
                    Txt(R(x,y,360,24),(i==0?"OUTBOUND    /    ":"RETURN    /    ")+ParisShort(g.hubs[g.Origin(l)].name,31),12,Muted,true);y+=25;
                }
                var row=R(x,y,360,35);
                Fill(row,l.train==express?Selected:Soft,5);
                Txt(R(x+8,y,55,35),RegionCode(g.trains[l.train].line),14,Mint,true);
                Txt(R(x+65,y,111,35),ClockText(g.Start(l)/60)+" – "+ClockText(g.End(l)/60),13,White,true);
                Txt(R(x+181,y,172,35),ParisShort(g.hubs[g.Destination(l)].name,21),13,White);
                if(Action(row)){
                    int next=g.trains[l.train].line;
                    ShowRegion(next,g.Origin(l));InspectTrain(l.train);
                    manifestPage=g.trains[l.train].manifest.IndexOf(person);return;
                }
                y+=38;
            }
        }
    }
}
