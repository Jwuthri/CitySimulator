using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Explicit opt-in also isolates both normal and automatic saves.
        readonly bool liveControl=Array.IndexOf(Environment.GetCommandLineArgs(),"-liveControl")>=0;
        int trackedCitizen;
        readonly Queue<string> liveHistory=new Queue<string>();

        [Serializable] sealed class Overview {
            public CityStats stats;
            public int money,debt,speed,side,following;
            public float[] taxPercent=new float[9];
            public bool transit_pass,filters,outreach,housing_aid,control;
            public string panel;
        }
        [Serializable] sealed class Resident {
            public int id,home,work,school,age,health,happiness,lot,commute;
            public string name,job,activity,travel;
        }
        [Serializable] sealed class Cell {
            public int lot,x,y,people,jobs,traffic,level,owner,daysLeft;
            public string name,kind,terrain;
            public bool connected,power,water,stationSite;
        }
        [Serializable] sealed class Area { public List<Cell> cells=new List<Cell>(); }
        [Serializable] sealed class Service {
            public int line,minutes,riders;
            public bool active,paused,broken;
            public int[] stops;
        }
        [Serializable] sealed class Network { public List<Service> lines=new List<Service>(); }
        [Serializable] sealed class Calendar {
            public string[] history;
            public List<LiveVisit> venues=new List<LiveVisit>();
        }
        [Serializable] sealed class LiveVisit { public int lot,startMinute,endMinute,attendance,capacity; public string name; }
        [Serializable] sealed class Receipt { public int cost,lot; public bool preview; public string action; }

        void LogLiveEvent(string message){
            if(liveInbox==null||sim==null)return;
            if(liveHistory.Count>=64)liveHistory.Dequeue();
            liveHistory.Enqueue(wallet.Day+" "+ClockText((int)(localTime*60))+" "+message);
        }
        void TrackLiveCitizen(){
            if(trackedCitizen==0)return;
            if(!SearchAvailable||Input.GetKeyDown(KeyCode.Escape)||Input.GetMouseButtonDown(0)||
                !sim.TryCitizen(trackedCitizen,out var c)){trackedCitizen=0;return;}
            if(c.OutingTrip(localTime,out int from,out int to,out float progress)||
                c.Trip(localTime,out from,out to,out progress))
                goal=traffic.AtTime(c,localTime,FastRouteRevision,out var actor)?actor.Position:
                    Vector3.Lerp(SearchPosition(from),SearchPosition(to),progress);
            else goal=SearchPosition(c.Destination(localTime));
        }
        Overview LiveStatus(){
            var s=new Overview{stats=sim.Stats,money=wallet.Money,debt=wallet.Debt,speed=Pace,side=N,
                following=trackedCitizen,control=liveControl,panel=panel.ToString(),transit_pass=wallet.TransitPass,
                filters=wallet.Filters,outreach=wallet.Outreach,housing_aid=wallet.HousingAid};
            for(int i=0;i<9;i++)s.taxPercent[i]=wallet.Rates[i]*.5f;
            return s;
        }
        Cell LiveCell(int i){
            var t=tiles[i];
            int owner=Footprint.Owner(tiles,i);
            return new Cell{lot=i,x=i%N,y=i/N,owner=owner,kind=t.kind.ToString(),terrain=t.land.ToString(),
                people=t.people,jobs=t.jobs,traffic=t.traffic,connected=t.connected,power=t.power,water=t.water,
                stationSite=rail.Suitable(i),level=t.level,daysLeft=t.build,
                name=tiles[owner].kind>=Kind.Homes?LotTitle(owner):t.kind.ToString()};
        }
        static void CheckLive(bool valid,string error){
            if(!valid)throw new ArgumentException(error);
        }
        void ApplyLiveControl(LiveRequest r,LiveReply reply){
            CheckLive(preparing==0,"Wait for the map to finish loading.");
            CheckLive((uint)r.tile<Count && (uint)r.line<rail.Lines.Length,"Invalid tile or rail line.");
            object result;
            switch(r.action){
                case "status":case "economy":result=LiveStatus();break;
                case "person":
                    if(r.id<=0||!sim.TryCitizen(r.id,out var c))throw new ArgumentException("Unknown resident.");
                    result=new Resident{id=c.Id,name=c.Name,age=c.Age,home=c.Home,work=c.Work,school=c.School,
                        health=c.Health,happiness=c.Happiness,job=c.Occupation,activity=ActivityAt(c),
                        lot=c.Destination(localTime),travel=c.Travel.ToString(),commute=c.Commute};
                    break;
                case "building":result=LiveCell(r.tile);break;
                case "area":
                    CheckLive((uint)r.radius<=10,"Radius must be 0..10.");
                    var area=new Area();
                    for(int y=r.tile/N-r.radius;y<=r.tile/N+r.radius;y++)
                        for(int x=r.tile%N-r.radius;x<=r.tile%N+r.radius;x++)
                            if(Inside(x,y))area.cells.Add(LiveCell(Index(x,y)));
                    result=area;break;
                case "events":
                    var calendar=new Calendar{history=liveHistory.ToArray()};
                    foreach(var e in sim.Events)calendar.venues.Add(new LiveVisit{lot=e.lot,name=LotTitle(e.lot),
                        startMinute=e.start,endMinute=e.End,attendance=e.attendance,capacity=e.capacity});
                    result=calendar;break;
                case "rail":
                    var network=new Network();
                    for(int i=0;i<rail.Lines.Length;i++){
                        var l=rail.Lines[i];
                        network.lines.Add(new Service{line=i,minutes=l.minutes,riders=sim.RailRiders[i],
                            active=l.Active,paused=l.paused,broken=l.Broken,stops=l.stops});
                    }
                    result=network;break;
                default:
                    CheckLive(liveControl,"Launch Tidehaven with -liveControl to enable actions.");
                    CheckLive(SearchAvailable&&!moving&&!Editing,"Return to Inspect on the city map first.");
                    result=LiveAction(r);break;
            }
            reply.data=JsonUtility.ToJson(result);
            reply.city=city;reply.day=wallet.Day;reply.at=ClockText((int)(localTime*60));reply.paused=Pace==0;
        }

        object LiveAction(LiveRequest r){
            string message;
            var line=rail.Lines[r.line];
            int cost=0,lot=r.tile;
            switch(r.action){
                case "speed":
                    int index=Array.IndexOf(Rates,r.value);
                    CheckLive(index>=0,"Speed must be 0, 1, 3 or 8.");
                    SetSpeed(index);fastDays=false;message="Speed "+Pace+"x";break;
                case "advance":
                    CheckLive(r.value>=1&&r.value<=1440,"Advance 1..1440 minutes.");
                    SetSpeed(0);
                    cityHours+=r.value/60.0;
                    if(cityHours>=24){cityHours-=24;AdvanceCityDay();}
                    sim.CollectTickets(localTime*60);CollectParking(localTime*60);
                    if(query!=null)RefreshSearch(true);
                    message="Advanced "+r.value+" min";break;
                case "follow":
                    if(r.id==0){trackedCitizen=0;message="Stopped following";break;}
                    if(r.id<0||!sim.TryCitizen(r.id,out var c))throw new ArgumentException("Unknown resident.");
                    Close();trackedCitizen=r.id;GoToLot(c.Destination(localTime),130);
                    message="Following "+c.Name;break;
                case "focus":
                    CheckLive(r.value>=50&&r.value<=12000,"Camera distance must be 50..12000.");
                    trackedCitizen=0;Close();GoToLot(lot,r.value);message="Viewing lot "+lot;break;
                case "tax":
                    CheckLive((uint)r.value<=20,"Tax must be 0..20 percent.");
                    wallet.Tax=r.value;wallet.TaxOffsets=default;sim.Refresh();RefreshMap();
                    message="All tax rates "+r.value+"%";break;
                case "policy":
                    CheckLive((uint)r.value<=1,"Invalid policy value.");
                    bool enabled=r.value==1;
                    switch(r.option){
                        case "transit_pass":wallet.TransitPass=enabled;break;
                        case "filters":wallet.Filters=enabled;break;
                        case "outreach":wallet.Outreach=enabled;break;
                        case "housing_aid":wallet.HousingAid=enabled;break;
                        default:throw new ArgumentException("Unknown policy.");
                    }
                    sim.Refresh();RefreshMap();message=r.option+(enabled?" on":" off");break;
                case "headway":
                    CheckLive(line.stops.Length>=2&&!line.Broken,"Choose an intact line with at least two stops.");
                    CheckLive(r.value==0||r.value>=3&&r.value<=30,"Use 3..30 minutes or 0 to pause.");
                    networkIndex=r.line;ChangeFrequency(r.value);trackedCitizen=0;FocusRail();
                    message="Line "+r.line+(r.value==0?" paused":" every "+r.value+" min");break;
                case "station":
                    CheckLive(Array.IndexOf(line.stops,lot)<0,"Station already exists.");
                    var issue=rail.Check(r.line,lot,out cost);
                    CheckLive(issue==null,issue);
                    CheckLive(cost<=wallet.Money,"Insufficient funds.");
                    CheckMayorPrice(r,cost);
                    if(!r.preview){
                        var before=rail.Snapshot();
                        issue=rail.Change(r.line,lot,out cost);
                        CheckLive(issue==null,issue);
                        networkIndex=r.line;FinishRail(before,cost);
                    }
                    message="Line "+r.line+" station at "+lot;break;
                case "build":
                    int kind=Array.IndexOf(new[]{"","road","homes","shops","industry","park","power","water","school","clinic","parking","offices"},r.option);
                    CheckLive(kind>0,"Unknown construction type.");
                    bool painting=paintLots,rows=rowLots;
                    try{
                        rowLots=paintLots=false;PickTool(kind==10?12:kind);hover=lot;Preview();
                        CheckLive(problem==null&&brush.Count>0,problem??"Invalid placement.");
                        cost=price;
                        CheckMayorPrice(r,cost);
                        if(SingleLot)lot=singleBend?frontParcels[0].address:previewLot.Address;
                        if(!r.preview)Commit();
                    }finally{rowLots=rows;paintLots=painting;PickTool(0);}
                    message=r.option+" at "+lot;break;
                case "save":
                    FinishSave();WriteSave(FileName(),SnapshotNow());message="Saved Agent.tide";break;
                default:throw new ArgumentException("Unknown live action.");
            }
            if(r.action=="build"||r.action=="station"){
                if(!r.preview){trackedCitizen=0;GoToLot(lot,230);Notify("Agent · "+message+" · $"+cost);}
                return new Receipt{action=message,lot=lot,cost=cost,preview=r.preview};
            }
            Notify("Agent · "+message);
            return LiveStatus();
        }
    }
}
