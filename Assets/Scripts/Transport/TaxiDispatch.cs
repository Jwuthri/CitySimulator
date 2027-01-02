using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    internal struct TaxiFare
    {
        public int Number,PreviousLot;
        public float Requested,Dispatched,Pickup,Arrival;
        // The booking holds the cab longer than a short ride takes. Drive at
        // street speed and drop off early instead of crawling the whole way.
        internal float Dropoff(float meters)=>Mathf.Min(Arrival,Pickup+.13f+meters/180);
    }

    internal struct TaxiCounts
    {
        public int Fleet,Waiting,EnRoute,Occupied;
        public int Available=>Fleet-EnRoute-Occupied;
    }

    // One booking per direction. Fleet identity follows the cab, while the
    // resident ID continues to select the trip even before the passenger boards.
    internal sealed class TaxiDesk : IDisposable
    {
        internal const int Ticks=6,Day=1440*Ticks;
        internal NativeHashMap<int,TaxiFare> fares=new NativeHashMap<int,TaxiFare>(64,Allocator.Persistent);
        internal NativeArray<int3> clock=new NativeArray<int3>(Day+1,Allocator.Persistent);
        public TaxiCounts At(float minute){
            var v=clock[math.clamp((int)(minute*Ticks),0,Day-1)];
            return new TaxiCounts{Fleet=clock[Day].x,Waiting=v.x,EnRoute=v.y,Occupied=v.z};
        }
        public TaxiFare Booking(int id,bool back){
            fares.TryGetValue(back?-id:id,out var fare);return fare;
        }
        public void Dispose(){
            if(fares.IsCreated)fares.Dispose();
            if(clock.IsCreated)clock.Dispose();
        }
    }

    public sealed partial class CitySim
    {
        internal JobHandle ScheduleTaxis(TaxiDesk desk,NativeArray<ulong> masks,int words,JobHandle scan){
            return new TaxiPlanJob{people=residents,masks=masks,words=words,fares=desk.fares,clock=desk.clock}.Schedule(scan);
        }
        internal void DispatchTaxis(TaxiDesk desk,NativeArray<ulong> masks,int words){
            if(words==0){
                desk.fares.Clear();
                for(int i=0;i<desk.clock.Length;i++)desk.clock[i]=default;
                return;
            }
            new TaxiPlanJob{people=residents,masks=masks,words=words,fares=desk.fares,clock=desk.clock}.Run();
        }
    }

    [BurstCompile]
    internal struct TaxiPlanJob:IJob
    {
        [ReadOnly] public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<ulong> masks;
        public int words;
        public NativeHashMap<int,TaxiFare> fares;
        public NativeArray<int3> clock;
        const int Side=16,Zones=N/Side,Ticks=TaxiDesk.Ticks;
        struct Request{public int Id,From,To,Finish,Next;}
        struct Unit{public int Number,Lot,Next;}
        static int Zone(int lot)=>lot%N/Side+(lot/N/Side)*Zones;
        static void Insert(NativeArray<int> heads,NativeArray<Request> jobs,ref int count,int id,int from,int to,int start,int end){
            if(start>=1440||end<=0||end<=start)return;
            start=math.max(0,start);
            jobs[++count]=new Request{Id=id,From=from,To=to,Finish=end,Next=heads[start]};
            heads[start]=count;
        }

        // Bucket by minute, then by drop-off district. Examine at most three
        // idle cabs per neighbouring district. Busy units only return to the
        // pool after their current trip has ended. No citywide per-frame scan.
        public void Execute(){
            fares.Clear();
            for(int i=0;i<clock.Length;i++)clock[i]=default;
            int first=(StreetScheduleJob.Periods+1)*words,count=0;
            for(int i=0;i<words;i++)count+=math.countbits(masks[first+i]);
            if(count==0)return;
            int size=2*count+1;
            if(fares.Capacity<size)fares.Capacity=math.ceilpow2(size);
            var jobs=new NativeArray<Request>(size,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            var heads=new NativeArray<int>(1440,Allocator.Temp);
            var releases=new NativeArray<int>(1440,Allocator.Temp);
            var ranks=new NativeArray<int>(Zones*Zones,Allocator.Temp);
            var units=new NativeArray<Unit>(size,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            int n=0;
            for(int i=0;i<words;i++)
            for(ulong set=masks[first+i];set!=0;set&=set-1){
                var c=people[i*64+math.tzcnt(set)];
                Insert(heads,jobs,ref n,c.Id,c.Home,c.Daytime,c.RoadArrival-c.Outbound,c.RoadArrival);
                Insert(heads,jobs,ref n,-c.Id,c.Daytime,c.Home,c.RoadDeparture,c.RoadDeparture+c.ReturnTime);
            }
            // Core fleet plus on-call cabs. A call with no nearby available
            // unit waits for a reserve driver instead of double-booking.
            int fleet=0,regular=math.max(2,(n+11)/12);
            for(int minute=0;minute<1440;minute++){
                int release=releases[minute];
                while(release!=0){
                    var unit=units[release];int zone=Zone(unit.Lot),next=unit.Next;
                    unit.Next=ranks[zone];units[release]=unit;ranks[zone]=release;
                    release=next;
                }
                for(int key=heads[minute];key!=0;key=jobs[key].Next){
                    var r=jobs[key];
                    int zone=Zone(r.From),best=0,parent=0,blocks=math.min(22,2*(r.Finish-minute));
                    for(int z=math.max(0,zone/Zones-1);z<=math.min(Zones-1,zone/Zones+1);z++)
                    for(int x=math.max(0,zone%Zones-1);x<=math.min(Zones-1,zone%Zones+1);x++){
                        int previous=0,id=ranks[z*Zones+x];
                        for(int k=0;k<3 && id!=0;k++){
                            var unit=units[id];
                            int d=math.abs(unit.Lot%N-r.From%N)+math.abs(unit.Lot/N-r.From/N);
                            if(d<=blocks){blocks=d;best=id;parent=previous;}
                            previous=id;id=unit.Next;
                        }
                    }
                    int number,lot=-1,delay=0;
                    if(best!=0){
                        var u=units[best];number=u.Number;lot=u.Lot;
                        if(parent==0)ranks[Zone(lot)]=u.Next;
                        else{var p=units[parent];p.Next=u.Next;units[parent]=p;}
                    }else{
                        number=++fleet;
                        blocks=2+(int)((uint)r.Id%3);
                        if(number>regular)delay=4+(int)((uint)number%6);
                    }
                    if(r.Finish<1440){
                        units[number]=new Unit{Number=number,Lot=r.To,Next=releases[r.Finish]};
                        releases[r.Finish]=number;
                    }
                    int begin=minute*Ticks,end=r.Finish*Ticks;
                    int wait=math.min(math.max(2,(end-begin)*4/10),delay+3+blocks);
                    int send=begin+math.min(delay,wait/2),pickup=begin+wait;
                    fares[r.Id]=new TaxiFare{Number=number,PreviousLot=lot,Requested=minute,
                        Dispatched=send/(float)Ticks,Pickup=pickup/(float)Ticks,Arrival=r.Finish};
                    clock[begin]+=new int3(1,0,0);
                    clock[send]+=new int3(-1,1,0);
                    clock[pickup]+=new int3(0,-1,1);
                    if(end<TaxiDesk.Day)clock[end]-=new int3(0,0,1);
                }
            }
            int3 totals=0;
            for(int i=0;i<TaxiDesk.Day;i++){totals+=clock[i];clock[i]=totals;}
            clock[TaxiDesk.Day]=new int3(math.max(fleet,regular),0,0);
            jobs.Dispose();heads.Dispose();releases.Dispose();ranks.Dispose();units.Dispose();
        }
    }

    public sealed partial class Transit
    {
        readonly TaxiDesk taxiDesk=new TaxiDesk();
        internal TaxiCounts TaxiStatus(float minute)=>taxiDesk.At(minute);
        internal Func<int,int,List<Vector3>,int> TaxiApproach;
    }
}

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<Vector3> pickupLane=new List<Vector3>(64);

        // Search only for taxi journeys admitted by the street LOD budget.
        // Join the curb from the incoming lane. A disconnected former
        // drop-off, or a one-way restriction on a mapped street, uses a
        // local stand instead of interpolating through a building.
        int TaxiPickupRoute(int previous,int lot,List<Vector3> path){
            if(path.Count<2)return 0;
            int target=AccessStreet(lot);
            if((uint)target>=Count)return 0;
            int source=(uint)previous<Count?AccessStreet(previous):-1;
            if(source==target)return 0;
            Vector3 heading=(path[1]-path[0]).normalized;
            int exit=Mathf.Abs(heading.x)>Mathf.Abs(heading.z)?(heading.x>0?1:3):(heading.z>0?0:2);
            int back=exit^2;
            int step=back==0?N:back==1?1:back==2?-N:-1;
            int stand=target;
            for(int i=0;i<3&&Curves.Connected(tiles,stand,back);i++)stand+=step;
            // On a grid use the whole previous route, including a proper turn
            // into the pickup tile. Stop halfway round that tile, not at its edge.
            if(!tiles[target].mapped&&!Curves.Curved(tiles[target])&&Curves.Connected(tiles,target,exit)){
                if(source<0)source=stand;
                var cells=DailyRoads(source,target);
                if(cells==null||cells.Count<2)cells=DailyRoads(source=stand,target);
                if(cells!=null&&cells.Count>=2){
                    pickupLane.Clear();
                    int j=0;
                    for(;j<cells.Count-1;j++){
                        int current=cells[j],to=CommuteDirection(current,cells[j+1]);
                        int from=j==0?to:CommuteDirection(cells[j-1],current);
                        LanePoints(pickupLane,current,from,to,j==0?.5f:0,1,1.74f,false,0,
                            j>=2?CommuteDirection(cells[j-2],cells[j-1]):from,j+2<cells.Count?CommuteDirection(cells[j+1],cells[j+2]):exit);
                    }
                    int enter=CommuteDirection(cells[j-1],target);
                    LanePoints(pickupLane,target,enter,exit,0,.5f,1.74f,false,0,j>=2?CommuteDirection(cells[j-2],cells[j-1]):enter);
                    int stop=pickupLane.Count-1;
                    LanePoints(pickupLane,target,enter,exit,.5f,1,1.74f);
                    // The original leg begins at the pickup's centre and
                    // ends at the same port, even for divided approaches.
                    int through=1;
                    Vector3 port=pickupLane[pickupLane.Count-1];
                    while(through<path.Count&&(path[through]-port).sqrMagnitude>.008f)through++;
                    if(through<path.Count){
                        path.RemoveRange(0,through+1);
                        path.InsertRange(0,pickupLane);
                        return stop;
                    }
                }
            }
            for(int pass=0;pass<2;pass++){
                int start=pass==0?source:stand;
                if(start<0||start==target||pass==1&&start==source)continue;
                pickupLane.Clear();
                if(!RoadLeg(pickupLane,start,target,true)||pickupLane.Count<2)continue;
                int last=pickupLane.Count-1;
                if((pickupLane[last]-path[0]).sqrMagnitude>.5f)continue;
                if(Vector3.Dot(heading,(pickupLane[last]-pickupLane[last-1]).normalized)<.5f)continue;
                pickupLane.RemoveAt(last);path.InsertRange(0,pickupLane);
                return last;
            }
            return 0;
        }

#if UNITY_EDITOR
        public static void VerifyTaxiDispatch(){
            void Check(bool ok,string reason){
                if(!ok)throw new InvalidOperationException("Taxi dispatch: "+reason);
            }
            using var desk=new TaxiDesk();
            using var owner=new NativeArray<Citizen>(6,Allocator.TempJob);
            var people=owner;
            using var masks=new NativeArray<ulong>(StreetScheduleJob.Periods+2,Allocator.TempJob);
            for(int i=0;i<people.Length;i++)
                people[i]=new Citizen{Id=100+i,Home=Index(21+i,25),Work=Index(31,25),Travel=TravelMode.Taxi,
                    StartMinute=490,EndMinute=960,Commute=10};
            new StreetScheduleJob{people=people,count=people.Length,masks=masks,words=1}.Run(1);
            var schedule=new TaxiPlanJob{people=people,masks=masks,words=1,clock=desk.clock,fares=desk.fares};
            schedule.Run();
            Check(desk.At(480).Waiting==4&&desk.At(480).EnRoute==2,"overflow queue");
            Check(desk.At(486).Occupied==6&&desk.At(490).Available==6,"pickup and release");
            var used=new HashSet<int>();
            for(int i=0;i<people.Length;i++){
                var outward=desk.Booking(100+i,false);var inbound=desk.Booking(100+i,true);
                Check(outward.Number>0&&used.Add(outward.Number),"double booking");
                Check(inbound.PreviousLot==Index(31,25)&&inbound.Requested>=outward.Arrival,"return assignment");
                var ride=new TaxiFare{Pickup=510,Arrival=524};
                Check(200/(ride.Dropoff(200)-ride.Pickup-.12f)>150&&ride.Dropoff(90000)==524,"occupied cab crawls or arrives late");
                Check(outward.Requested<=outward.Dispatched&&outward.Dispatched<outward.Pickup&&outward.Pickup<outward.Arrival,"chronology");
            }
            int number=desk.Booking(100,false).Number;
            schedule.Run();
            Check(desk.Booking(100,false).Number==number,"deterministic rebuild");
            Debug.Log("Taxi dispatch checks passed. Simultaneous requests, reserve queue, pickup, fleet reuse and deterministic replay.");
        }
#endif
    }
}
