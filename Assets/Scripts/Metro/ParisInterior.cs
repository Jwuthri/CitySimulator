using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class FloorPlan
    {
        internal static FloorPlan Regional(ParisRegion region,int id,Citizen c,bool home,int family){
            var a=region.places[id];var t=region.Building(id);
            var p=new FloorPlan{Lot=id,Kind=a.kind,Home=home,Origin=a.point,seed=(int)a.key,
                zoneLevel=t.level,design=t.design,income=t.income,Mixed=Catalog.Mixed(t)};
            if(a.built){
                p.Measure(t,0);
                p.Origin=a.point;
            }else{
                var shell=a.key>=300000000L?new ParisRegion.Shell{width=22,depth=19,height=24}:region.shells[a.source];
                float pitch=home?3.1f:3.6f;
                int levels=Clamp(RoundToInt(shell.height/pitch),1,250);
                p.Mapped=p.Schematic=true;
                p.Plate(shell.width,shell.depth,0,0,levels,shell.height/levels);
            }
            p.Layout(c,home?family:c.Id);
            return p.Assigned(c,family);
        }
    }
    internal sealed partial class ParisRegion
    {
        internal int Inside(int n,float time){
            ref var r=ref people[n];
            float now=Today(r,time);
            if(r.work<0||now<r.leave||now>=r.finish)return r.home;
            return now>=r.arrive&&now<r.back&&ActiveDuty(n,time)<0?r.work:-1;
        }
        internal Citizen Occupant(int n){
            ref var r=ref people[n];
            var c=EconomicPerson(n,Building(r.home));
            if(places[r.home].Central&&sim.TryCitizen(r.name,out var local))return local;
            c.SocialMood=MoodJob.Bonus(contacts[n],bonds);
            c.Leisure=Connected(r.home,Kind.Park)>=0?85:52;
            int stress=HouseholdAt(n,out var h)?h.Stress:0;
            c.LocalMood=(byte)Clamp(areas[places[r.home].hub].wellbeing-stress/8,0,100);
            c.Happiness=c.MoodScore;
            if(cases.TryGetValue(n,out var v)){c.Visit=v;c.ClinicAddress=r.work+1;}
            return c;
        }
    }
    public sealed partial class Mayor
    {
        int parisRoom=-1,roomVersion;
        bool ParisIndoor=>parisRoom>=0;
        bool RoomAvailable(int place)=>place>=0&&sim.Region.places[place].kind!=Kind.Park;
        void EnterParisRoom(){
            var g=sim.Region;
            if(followPerson<0||!ResolveFollow())return;
            int place=g.Inside(followPerson,ParisTime);
            if(!RoomAvailable(place))return;
            StopTour();
            parisRoom=place;roomVersion=g.version;
            var c=g.Occupant(followPerson);
            var a=g.places[place];
            bool home=place==c.Home;
            tourPlan=a.Central?PlanAt(c,(int)(-1-a.key),home):FloorPlan.Regional(g,place,c,home,home?g.FamilyKey(followPerson):0);
            tourOwner=c.Id;tourHasPerson=true;tourVisit=IndoorVisit.Browse;
            PlayRoute(WingJourney.Street(tourPlan,true,tourPlan.TargetFloor>=2));
            guestMinute=-1;
        }
        bool StillInRoom()=>followPerson>=0&&sim.Region.version==roomVersion&&
            sim.Region.Inside(followPerson,ParisTime)==parisRoom;
        void ParisGuests(int floor){
            var g=sim.Region;
            var place=g.places[parisRoom];
            var area=g.areas[place.hub];
            void Add(int n){
                if(n==followPerson||g.Inside(n,ParisTime)!=parisRoom)return;
                var person=g.Occupant(n);
                int key=person.Home==parisRoom?g.FamilyKey(n):0;
                var p=tourPlan.Assigned(person,key);
                if(p.WingIndex!=tourPlan.WingIndex)return;
                p.AddressFor(person,key!=0?key:person.Id,out int level,out int room);
                if(level==floor)floorGuests.Add(new AddressEntry{Index=n,Id=person.Id,Room=room,Floor=floor});
            }
            if(place.Central){
                for(int n=0;n<g.personCount;n++){
                    ref var r=ref g.people[n];
                    if(r.home==parisRoom||r.work==parisRoom)Add(n);
                }
                return;
            }
            for(int n=0;n<place.residents;n++)Add(place.first+n);
            foreach(int n in area.locals)if(g.people[n].work==parisRoom&&g.people[n].home!=parisRoom)Add(n);
            foreach(int n in area.incoming)if(g.people[n].work==parisRoom)Add(n);
        }
        bool GuestAt(int index,out Citizen c,out int slot){
            if(!ParisIndoor)return sim.TryScheduled(index,out c,out slot);
            slot=index;c=sim.Region.Occupant(index);return true;
        }
        string GuestName(Citizen c)=>ParisIndoor?Haven.Names.FullName(c.Id):c.Name;
        bool SwitchParisGuest(int n,bool inside){
            if(!StillInRoom()||sim.Region.Inside(n,ParisTime)!=parisRoom)return false;
            var r=sim.Region.people[n];
            StopTour();StartParisRide(-1,r.trip,n);
            if(inside){EnterParisRoom();SampleTour(1);tourRunning=false;}
            return true;
        }
    }
}
