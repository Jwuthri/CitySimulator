using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisWorld
    {
        internal int PickAddress(Ray ray,Vector3 ground){
            int built=region.SitePlace(Address(ground));
            if(built>=0)return built;
            float nearest=float.MaxValue;
            int found=-1;
            foreach(var c in resident){
                if(c.features==null)continue;
                foreach(var f in c.features){
                    if(f.type!=1||removed.Contains(f.seed))continue;
                    var bounds=f.pickBounds;
                    bounds.Expand(new Vector3(0,f.height,0));bounds.center+=Vector3.up*f.height*.5f;
                    if(!bounds.IntersectRay(ray,out float d)||d>=nearest)continue;
                    var p=ray.GetPoint(d+.02f);p.y=0;
                    if(!Contains(f,p)&&!Contains(f,ground))continue;
                    int id=region.FindPlace(f.seed);
                    if(id<0)continue;
                    nearest=d;found=id;
                }
            }
            return found;
        }
    }
    public sealed partial class Mayor
    {
        int inspectArea=-1,inspectPlace=-1,inspectVersion,inspectRow;
        readonly List<int> household=new();
        void InspectSuburb(Ray ray,Vector3 p,bool districtOnly=false){
            var g=sim.Region;
            int person=districtOnly?-1:outskirts.PickCommuter(ray);
            inspectPlace=districtOnly?-1:person>=0?g.people[person].home:outskirts.PickAddress(ray,p);
            InspectAddress(inspectPlace,inspectPlace>=0?g.places[inspectPlace].hub:outskirts.Closest(p),person);
        }
        int inspectCall;
        void InspectAddress(int place,int area,int person=-1){
            var g=sim.Region;
            inspectPlace=place;inspectArea=area;
            inspectVersion=g.version;inspectRow=inspectCall=0;
            var d=g.areas[inspectArea];household.Clear();
            if(inspectPlace>=0){
                var a=g.places[inspectPlace];
                for(int j=0;j<a.residents;j++)household.Add(a.first+j);
                foreach(int n in d.locals)if(g.people[n].work==inspectPlace&&!household.Contains(n))household.Add(n);
                foreach(int n in d.incoming)if(g.people[n].work==inspectPlace&&!household.Contains(n))household.Add(n);
            }else{
                int active=-1,rail=-1;
                foreach(int n in d.locals){
                    var r=g.people[n];float now=ParisRegion.Today(r,ParisTime);
                    if(rail<0&&r.trip>=0)rail=household.Count;
                    if(active<0&&(now>=r.leave&&now<r.arrive||now>=r.back&&now<r.finish))active=household.Count;
                    household.Add(n);
                }
                inspectRow=Max(0,active>=0?active:rail);
            }
            if(person>=0)inspectRow=Max(0,household.IndexOf(person));
            int earliest=int.MaxValue;
            for(int i=0;i<d.dispatches.Count;i++){
                var r=g.runs[d.dispatches[i]];
                int priority=(r.finish<=cityHours*3600?172800:r.dispatch<=cityHours*3600?0:86400)+r.dispatch;
                if(place>=0&&(r.source==place||r.target==place))priority-=300000;
                if(priority<earliest){earliest=priority;inspectCall=i;}
            }
        }
        static readonly Kind[] providerTypes={Kind.Power,Kind.Water,Kind.Clinic,Kind.School,Kind.Police,Kind.Fire,Kind.Waste,Kind.Park};
        string SiteStatus(long key){
            if(sim.Book.PlanAt(key)>=0)return "Plans waiting";
            if(sim.Homes.Building(key,out int days))return $"Building, {days} days left";
            foreach(var s in wallet.ParisSites)if(ParisRegion.SiteKey(s.Cell)==key&&s.empty>0)return $"Plans refused, {Max(1,s.empty-wallet.Day)} days left";
            return "Opens tomorrow";
        }
        void SuburbCard(){
            var g=sim.Region;
            if(inspectVersion!=g.version){InspectSuburb(default,focus,true);return;}
            var d=g.areas[inspectArea];
            float x=W-390,y=82;
            var a=inspectPlace>=0?g.places[inspectPlace]:default;
            bool has=household.Count>0;
            Card(R(x,y,368,(has?447:270)+(inspectPlace>=0?77:0)+(d.dispatches.Count>0?91:29)));
            x+=18;y+=13;
            Txt(R(x,y,286,30),ParisShort(g.hubs[inspectArea].name,29),18,White,true);
            if(Button(R(x+296,y,36,30),"×")){inspectArea=inspectPlace=-1;return;}
            y+=37;
            string title=inspectPlace<0?"Station district":a.kind+"   ·   "+(!a.connected?"No street access":
                !a.powered?"No power":!a.wet?"No water":a.rising?SiteStatus(a.key):a.homes>0?a.residents+" / "+a.homes+" residents":a.filled+" / "+a.posts+" staff");
            Txt(R(x,y,330,23),title,14,Mint,true);
            if(inspectPlace>=0&&a.rising&&sim.Book.PlanAt(a.key)>=0&&PrimaryButton(R(x+222,y-3,110,28),"Review plans")){
                long site=a.key;Open(Panel.Housing);OpenPlan(site);return;
            }
            y+=31;
            void Pair(string first,string second){
                Txt(R(x,y,168,24),first,14,Pearl);Txt(R(x+165,y,170,24),second,14,Pearl);y+=25;
            }
            Pair($"{d.endPerson-d.firstPerson:N0} residents",$"{d.filled:N0} / {g.hubs[inspectArea].jobs:N0} jobs filled");
            Pair($"Power  {d.watts:N0} / {d.power:N0}",$"Water  {d.litres:N0} / {d.water:N0}");
            Pair($"School  {d.pupils} / {d.children}",$"Health cover  {d.ResidentsCovered(d.health)}%");
            Pair($"Police  {d.Coverage(d.police)}%   Fire  {d.Coverage(d.fire)}%",$"Waste  {d.Coverage(d.waste)}%   Parks  {d.ResidentsCovered(d.parks)}%");
            Pair($"{d.drivers:N0} drivers",$"Peak traffic  {d.traffic}%");
            if(inspectPlace>=0){
                var link=g.service[inspectPlace];
                string load=link.capacity>0?$"Provider load   {link.load:N0} / {link.capacity:N0}":"Service providers   ·   Select to locate";
                if(a.kind==Kind.Waste&&Catalog.Landfill(g.Building(inspectPlace)))
                    load=$"Stored {link.refuse:N0} / {Catalog.Storage(g.Building(inspectPlace)):N0}   ·   Load {link.load:N0}";
                else if(link.refuse>0)load=$"Waste awaiting collection   {link.refuse:N0}";
                Txt(R(x,y,332,22),load,13,Mint,true);y+=23;
                for(int i=0;i<providerTypes.Length;i++){
                    int id=g.Connected(inspectPlace,providerTypes[i]);
                    var rect=R(x+(i%4)*84,y+(i/4)*26,80,24);
                    string label=providerTypes[i].ToString();
                    if(id>=0){
                        if(Button(rect,label,id==inspectPlace)){
                            var provider=g.places[id];goal=focus=provider.point;
                            goalDistance=distance=113;PlaceCamera();
                            InspectAddress(id,provider.hub);return;
                        }
                    }else Txt(rect,id< -1?"Grid":label,13,id< -1?Mint:Muted,false,1);
                }
                y+=54;
            }
            int total=d.dispatches.Count;
            Txt(R(x,y,332,27),$"Dispatch   ·   {total} runs   ·   {d.unanswered} unanswered",14,White,true);
            y+=29;
            if(total>0){
                if(Button(R(x+251,y,36,27),"‹"))inspectCall=(inspectCall+total-1)%total;
                if(Button(R(x+296,y,36,27),"›"))inspectCall=(inspectCall+1)%total;
                int id=d.dispatches[inspectCall];var run=g.runs[id];
                Txt(R(x,y,247,27),$"{run.Label} {run.unit}   ·   {TripTime(run.dispatch)}   ›   {TripTime(run.finish)}",14,Mint,true);y+=29;
                bool done=localTime*3600>=run.finish;
                string label=done?(run.person>=0?"Find patient":"Find crew"):"Follow";
                if(Button(R(x,y,332,29),label+"   ·   "+run.Status(localTime*3600))){
                    int n=run.person>=0?run.person:run.crew;
                    if(done)StartParisRide(-1,g.people[n].trip,n);else TrackRun(id);
                    return;
                }
                y+=33;
            }
            y+=9;
            if(Button(R(x,y,332,32),inspectPlace>=0?"Browse district commuters":$"Greater Paris   ·   {g.population+sim.Stats.Population:N0} residents")){
                if(inspectPlace>=0)InspectSuburb(default,a.point,true);
                else {Open(Panel.Census);reportTab=3;}
                return;
            }
            if(!has)return;
            y+=47;
            var person=g.people[household[inspectRow]];
            Txt(R(x,y,245,31),ParisShort(person.Name,25),17,White,true);
            if(Button(R(x+251,y,36,30),"‹"))inspectRow=(inspectRow+household.Count-1)%household.Count;
            if(Button(R(x+296,y,36,30),"›"))inspectRow=(inspectRow+1)%household.Count;
            y+=32;
            Txt(R(x,y,330,24),$"Age {person.age}   ·   Health {person.health}%   ·   {inspectRow+1} of {household.Count:N0}",14,Muted);
            y+=26;
            int service=person.trip>=0?g.bookings[person.trip].legs[0].train:-1;
            string mode=service>=0?RegionCode(g.trains[service].line):person.car?"Drive":"Walk";
            string destination=person.work>=0?(person.visit!=Kind.Empty?"Visit   ·   ":"")+g.places[person.work].kind+"   /   "+g.hubs[g.places[person.work].hub].name:
                person.Adult?"Looking for work":person.age>=65?"Retired":"Home";
            Txt(R(x,y,330,25),ParisShort(destination,41),14,Pearl,true);
            y+=25;
            if(g.cases.TryGetValue(household[inspectRow],out var visit))
                Txt(R(x,y,330,23),visit.Priority+"   ·   "+visit.Status((int)(localTime*60)),14,Mint);
            else if(person.work>=0)Txt(R(x,y,330,23),mode+"   ·   Out "+TripTime(person.leave)+"   ·   Home "+TripTime(person.finish),14,Mint);
            y+=32;
            int resident=household[inspectRow],inside=g.Inside(resident,ParisTime);
            bool enter=RoomAvailable(inside);
            if(PrimaryButton(R(x,y,enter?119:174,36),"Follow in 3D"))StartParisRide(service,person.trip,resident);
            else if(Button(R(x+(enter?125:180),y,enter?120:152,36),"Household")){
                StartParisRide(service,person.trip,resident);residentTab=0;
            }
            else if(enter&&Button(R(x+251,y,81,36),"Inside")){
                StartParisRide(service,person.trip,resident);EnterParisRoom();
            }
        }
    }
}
