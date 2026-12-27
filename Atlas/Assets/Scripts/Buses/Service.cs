using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.BusLine;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // The city clock advances one day per second. Vehicles show a sample
        // of the actual daily OD matrix at street scale, where a route may take
        // over a minute. Seats, queues and destinations remain discrete.
        readonly int[] touchedLanes = new int[LineCount*MaxFleet*3];
        int touched;

        void ClearLanes()
        {
            for(int i=0;i<touched;i++) Traffic[touchedLanes[i]]=false;
            touched=0;
        }

        static int Key(Leg leg) => leg.tile*4+leg.enter;
        void Mark(Leg leg)
        {
            int key=Key(leg);
            if(Traffic[key]) return;
            Traffic[key]=true;
            touchedLanes[touched++]=key;
        }

        void Demand(int number,BusLine line,float dt)
        {
            int today=sim.State.Day;
            if(today!=line.date)
            {
                if(today<line.date || today-line.date>=30) Array.Clear(line.daily,0,30);
                else for(int i=line.date+1;i<=today;i++) line.daily[i%30]=0;
                line.date=today;
            }
            int[] trips=sim.BusTrips;
            int baseSlot=number*MaxStops*MaxStops;
            int n=line.stops.Length;
            int total=0;
            for(int s=0;s<n;s++)
                for(int d=0;d<n;d++)
                    total+=trips[baseSlot+s*MaxStops+d];
            line.Riders=total;
            float cycle=Max(5,line.Metres/8.1f+n*1.4f);
            float share=Min(1,Seats*line.Fleet*1.18f/Max(1,total));
            float fraction=dt*share/cycle;
            for(int s=0;s<n;s++)
            {
                for(int d=0;d<n;d++)
                {
                    int slot=s*n+d;
                    int daily=trips[baseSlot+s*MaxStops+d];
                    // Fractional arrivals carry forward across frames. Cap a
                    // queue at two service cycles if a route is overcrowded.
                    if(daily<=0) line.queue[slot]=0;
                    else line.queue[slot]=Min(Max(2,daily*share*2),line.queue[slot]+daily*fraction);
                }
            }
        }

        void Exchange(BusLine line,Coach bus,int stop)
        {
            int departed=bus.cargo[stop];
            bus.cargo[stop]=0;
            bus.load-=departed;
            int n=line.stops.Length;
            int entered=0;
            // Round-robin between destinations at this platform.
            bool changed=true;
            while(bus.load<Seats && changed)
            {
                changed=false;
                for(int j=1;j<n && bus.load<Seats;j++)
                {
                    int dest=(stop+j)%n;
                    int i=stop*n+dest;
                    if(line.queue[i]<1) continue;
                    line.queue[i]-=1;
                    bus.cargo[dest]++;
                    entered++;
                    bus.load++;
                    changed=true;
                }
            }
            line.daily[line.date%30]+=entered;
            bus.leaving=departed;
            bus.entering=entered;
            bus.dwell=bus.dwellSpan=Min(3.6f,.92f+(departed+entered)*.078f);
            bus.served=true;
        }

        static int Next(BusLine line,Coach bus) => bus.leg+1==line.route.Length ? 0 : bus.leg+1;

        void Move(BusLine line,Coach bus,float dt)
        {
            // Integrate at most one tile transition per substep. This also
            // resolves very short clipped portions of a hand-drawn curve.
            for(int iteration=0;iteration<30 && dt>0;iteration++)
            {
                if(bus.dwell>0)
                {
                    float held=Min(dt,bus.dwell);
                    bus.dwell-=held;
                    dt-=held;
                    continue;
                }
                Leg step=line.route[bus.leg];
                float speed=11.1f*(1-.0047f*tiles[step.tile].traffic);
                if(step.enter!=step.exit) speed*=.66f;
                bool arriving=!bus.served && step.stop>=0;
                float target=arriving ? step.arrival : 1;
                if(arriving) speed*=Lerp(.35f,1,Clamp01((target-bus.t)*step.length/6));
                int next=Next(line,bus);
                // Several short measured edges can occupy the same grid
                // lane. The bus must not queue behind its own reservation.
                bool blocked=Traffic[Key(line.route[next])] && Key(step)!=Key(line.route[next]);
                if(blocked && target>.63f) target=Max(bus.t,.63f);
                float delta=Max(0,target-bus.t)*step.length/speed;
                if(delta>dt)
                {
                    bus.t+=dt*speed/step.length;
                    return;
                }
                dt-=delta;
                bus.t=target;
                if(arriving)
                {
                    Exchange(line,bus,step.stop);
                    continue;
                }
                if(blocked) return;
                bus.t=0;
                bus.leg=next;
                bus.served=false;
            }
        }

        void UpdateTrips(float dt)
        {
            ClearLanes();
            foreach(var line in Lines)
                if(line.Active)
                    foreach(var bus in line.vehicles) Mark(line.route[bus.leg]);

            for(int i=0;i<LineCount;i++)
            {
                BusLine line=Lines[i];
                if(!line.Active) continue;
                Demand(i,line,dt);
                line.Onboard=line.Waiting=line.Boarded=0;
                foreach(var bus in line.vehicles)
                {
                    Move(line,bus,dt);
                    Mark(line.route[bus.leg]);
                    if(bus.t>.55f) Mark(line.route[Next(line,bus)]);
                    line.Onboard+=bus.load;
                }
                foreach(int count in line.daily) line.Boarded+=count;
                int n=line.stops.Length;
                for(int j=0;j<n;j++)
                {
                    int waiting=0;
                    for(int d=0;d<n;d++) waiting+=FloorToInt(line.queue[j*n+d]);
                    line.Waiting+=waiting;
                    if(waiting>0 && street!=null) QueuePeople(line.platforms[j],waiting,i);
                }
            }
        }

        public void Tick(float dt,Camera cam,bool overlay,int activeLine=-1,int hover=-1)
        {
            peopleCount=0;
            if(cam!=null) eye=cam.transform.position;
            UpdateTrips(Clamp(dt,0,1));
            if(cam!=null && street!=null) Render(cam,overlay,activeLine,hover);
        }
    }
}
