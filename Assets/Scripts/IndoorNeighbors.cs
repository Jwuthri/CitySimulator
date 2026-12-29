using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal struct IndoorNeighbor
    {
        public Citizen Person;
        public int Room,Slot;
        public Vector3 Position,Forward;
        public bool Moving;
        public float Stride;
        public int Partner;
        public float Gesture;
        public bool Speaking;
    }

    public sealed partial class CitySim
    {
        internal void FamilyKeys(int lot,int[] keys)
        {
            Array.Clear(keys,0,map[lot].people);
            var q=Property(lot);
            for(int i=0;i<q.Households;i++){
                var h=households[q.Start+i];
                for(int k=0;k<h.Members;k++)keys[h.FirstSlot+k]=h.Id;
            }
        }
    }

    public sealed partial class Mayor
    {
        // This directory only exists for the building under inspection.
        // Its entries are indices into today's schedule, never cloned plans
        // per visitor. A mixed-use address can have two entries per resident.
        struct AddressEntry:IComparable<AddressEntry>
        {
            internal int Index,Id,Wing,Floor,Room;
            internal bool Home;
            public int CompareTo(AddressEntry other)=>Id.CompareTo(other.Id);
        }
        const int NeighborLimit=32;
        readonly IndoorNeighbor[] neighbors=new IndoorNeighbor[NeighborLimit];
        readonly List<AddressEntry> directory=new List<AddressEntry>(128);
        readonly List<AddressEntry> floorGuests=new List<AddressEntry>(64);
        int[] familyKeys=Array.Empty<int>();
        CitySim addressCity;
        int addressLot=-1,addressRevision=-1,guestMinute=-1,guestWing=-1,guestOwner=-1;
        int conversationCount,neighborCount,neighborHighlight,neighborRevision,neighborFloor=-1;
        bool neighborMotion;
        float neighborSeconds,neighborStep=-1;

        static FloorPlan[] Plates(FloorPlan plan)
        {
            var parts=new FloorPlan[plan.WingCount];
            for(int i=0;i<parts.Length;i++)parts[i]=plan.ForWing(i);
            return parts;
        }

        void IndexAddress(int lot)
        {
            if(addressCity==sim&&addressLot==lot&&addressRevision==sim.Revision)return;
            addressCity=sim;addressLot=lot;addressRevision=sim.Revision;
            guestMinute=-1;directory.Clear();
            bool housing=tiles[lot].kind==Kind.Homes;
            var home=housing?Plates(PlanAt(default,lot,true)):null;
            var day=!housing||Catalog.Mixed(tiles[lot])?Plates(PlanAt(default,lot,false)):null;
            if(housing){
                int people=tiles[lot].people;
                if(familyKeys.Length<people)Array.Resize(ref familyKeys,NextPowerOfTwo(people));
                sim.FamilyKeys(lot,familyKeys);
            }
            void Add(int i,in Citizen person,bool atHome,int identity){
                var plans=atHome?home:day;
                int wing=plans[0].WingFor(identity);
                plans[wing].AddressFor(person,identity,out int floor,out int room);
                directory.Add(new AddressEntry{Index=i,Id=person.Id,Home=atHome,Wing=wing,Floor=floor,Room=room});
            }
            for(int i=0;sim.TryScheduled(i,out var c,out int slot);i++){
                if(housing&&c.Home==lot)Add(i,c,true,familyKeys[slot]!=0?familyKeys[slot]:c.Id);
                if(day!=null&&(c.Daytime==lot||c.Shopping.Valid&&c.Shopping.Lot==lot))Add(i,c,false,c.Id);
            }
            directory.Sort();
        }

        bool AtAddress(in AddressEntry e,out Citizen c,out int member)
        {
            if(!sim.TryScheduled(e.Index,out c,out member)||c.Id!=e.Id||
               c.Destination(localTime)!=addressLot||BetweenStops(c)||LeisureVisit(c))return false;
            return e.Home==(c.Home==addressLot&&!(c.Work==c.Home&&c.Working((int)(localTime*60))));
        }

        struct Encounter
        {
            public int Person,Partner,Day;
            public float Since;
            public bool Credited;
        }
        readonly Encounter[] encounters=new Encounter[NeighborLimit];

        void RecordConversations(int count)
        {
            // One listener can change position in the roster after a shift.
            // Require the same two IDs in uninterrupted, unpaused contact.
            for(int i=0;i<count;i++){
                ref var actor=ref neighbors[i];
                ref var e=ref encounters[i];
                if(actor.Partner<=actor.Person.Id){e=default;continue;}
                if(actor.Person.Id!=e.Person||actor.Partner!=e.Partner||e.Day!=wallet.Day)
                    e=new Encounter{Person=actor.Person.Id,Partner=actor.Partner,Day=wallet.Day,Since=neighborSeconds};
                if(!neighborMotion||e.Credited||neighborSeconds-e.Since<1.25f)continue;
                e.Credited=true;
                if(ParisIndoor){
                    for(int j=0;j<count;j++)if(neighbors[j].Person.Id==e.Partner){
                        sim.Region.Conversation(actor.Slot,neighbors[j].Slot);break;
                    }
                }else sim.Conversation(e.Person,e.Partner);
            }
            if(neighborCount>count)Array.Clear(encounters,count,neighborCount-count);
        }

        void RefreshNeighbors(int floor)
        {
            if(floor<0||tourPlan==null){
                if(neighborFloor>=0){neighborRevision++;Array.Clear(encounters,0,encounters.Length);}
                floorGuests.Clear();conversationCount=neighborCount=0;neighborFloor=-1;neighborMotion=false;
                neighborHighlight=neighborPick=0;guestMinute=-1;
                return;
            }
            if(!ParisIndoor)IndexAddress(tourPlan.Lot);
            int owner=tourHasPerson?tourOwner:0;
            int minute=FloorToInt(localTime*60);
            bool rebuild=guestMinute!=minute||guestWing!=tourPlan.WingIndex||floor!=neighborFloor||owner!=guestOwner;
            if(rebuild){
                if(guestWing!=tourPlan.WingIndex||floor!=neighborFloor||owner!=guestOwner||guestMinute<0){
                    neighborPick=neighborHighlight=0;neighborPage=0;Array.Clear(encounters,0,encounters.Length);
                }
                guestMinute=minute;guestWing=tourPlan.WingIndex;neighborFloor=floor;guestOwner=owner;
                floorGuests.Clear();
                if(ParisIndoor)ParisGuests(floor);
                else foreach(var e in directory){
                    if(e.Id==owner||e.Floor!=floor||e.Wing!=guestWing||!AtAddress(e,out _,out _))continue;
                    floorGuests.Add(e);
                }
            }
            neighborMotion=Pace>0&&floorGuests.Count>0;
            // Keep the city clock authoritative for attendance. Local movement
            // uses human-scale seconds and a bounded animation update rate.
            if(neighborMotion)neighborSeconds+=Min(.1f,Time.unscaledDeltaTime)*Min(Pace,3);
            if(!rebuild&&(!neighborMotion||neighborSeconds-neighborStep<1f/30))return;
            neighborStep=neighborSeconds;
            int count=0;
            bool changed=false;
            foreach(var e in floorGuests){
                if(count==NeighborLimit)break;
                if(!CrowdLayout.TryPlace(tourPlan,floor,e.Room,e.Id,neighborSeconds,tourPose,tourHasPerson,neighbors,count,out var actor))continue;
                if(!GuestAt(e.Index,out actor.Person,out actor.Slot)||actor.Person.Id!=e.Id)continue;
                ref var prior=ref neighbors[count];
                if(prior.Person.Id!=e.Id||prior.Position!=actor.Position||prior.Forward!=actor.Forward||prior.Moving!=actor.Moving)changed=true;
                prior=actor;count++;
            }
            int pairs=IndoorSocial.Update(tourPlan,floor,neighbors,count,neighborSeconds);
            RecordConversations(count);
            if(changed||count!=neighborCount||rebuild||pairs>0||conversationCount>0)neighborRevision++;
            conversationCount=pairs;
            neighborCount=count;
        }

        // This shortcut finds a live building from today's ledger. Selecting
        // a busy room does not manufacture extra residents or advance time.
        void VisitBusyFloor()
        {
            var totals=new Dictionary<int,int>();
            int best=-1,busiest=0;
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                if(BetweenStops(c)||LeisureVisit(c))continue;
                int lot=c.Destination(localTime);
                if((uint)lot>=Grid.Count||tiles[lot].kind<Kind.Homes)continue;
                totals.TryGetValue(lot,out int n);
                totals[lot]=++n;
                int score=n+(n>=8&&tiles[lot].wings.Count>1?500:0);
                if(score>busiest&&ValidBuilding(lot)){best=lot;busiest=score;}
            }
            if(best<0){Notify("No occupied buildings at this hour");return;}
            IndexAddress(best);
            var groups=new Dictionary<int,int>();
            int key=0,top=0;
            foreach(var e in directory){
                if(!AtAddress(e,out _,out _))continue;
                int id=e.Wing*256+e.Floor;
                groups.TryGetValue(id,out int n);groups[id]=++n;
                if(n>top){top=n;key=id;}
            }
            InspectLot(best);
            if(!BeginTour(default,best,tiles[best].kind==Kind.Homes,IndoorVisit.Browse))return;
            var plan=tourPlan.ForWing(key/256);
            VisitRoom(plan,key%256,0,false);
            neighborList=false;
        }
    }
}
