using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RailNetwork
    {
        const int MaxFleet=20;
        const float Dwell=2.1f;
        readonly float[] cycle=new float[LineCount];

        // A sample service runs at street scale while the economy advances at
        // city scale. Each train serves both directions, reversing at termini.
        void Schedule(int index)
        {
            var line=Lines[index];
            int n=line.stops.Length;
            bool metro=index<Modes;
            float nominal=2*(line.Metres/(metro?12.8f:17.7f)+Max(0,n-1)*Dwell);
            line.Fleet=line.Active?Clamp(CeilToInt(nominal/(4*line.minutes)),1,MaxFleet):0;
            cycle[index]=Max(nominal,line.Fleet*4f*line.minutes);
            line.Cost=line.Active?(metro?24:34)*line.Fleet+(metro?8:13)*n+line.Metres/(metro?42:35):0;
            int stamp=unchecked(line.minutes*673+line.Metres);
            foreach(int tile in line.stops)stamp=unchecked(stamp*31+tile);
            if(line.fingerprint!=stamp || line.queue?.Length!=n*n || line.manifest?.Length!=line.Fleet*n ||
               line.served?.Length!=line.Fleet)
            {
                line.phase=cycle[index]*(.11f+.07f*index);
                line.queue=new float[n*n];
                for(int k=0;k<n*n;k++)line.queue[k]=(Geo.Hash((uint)k+192u)%1000)*.001f;
                line.manifest=new int[line.Fleet*n];
                line.served=new int[line.Fleet];
                Array.Fill(line.served,-1);
                line.fingerprint=stamp;line.started=false;
            }
            line.Riders=line.Waiting=line.Onboard=line.Boarded=line.Entering=line.Exiting=0;
        }

        public int[] Trips(int index)=>index<Modes?sim.MetroTrips[index]:sim.TrainTrips[index-Modes];
        public int Revenue(int index)=>sim.State.TransitPass?0:sim.FareRiders(Passengers.S+index)*(index<Modes?2:4);

        // Include both directions at through stations. A train is available
        // for boarding throughout its dwell interval.
        public int UntilDeparture(int index,int stop)
        {
            var l=Lines[index];
            if(!l.Active || (uint)stop>=l.stops.Length)return -1;
            var path=paths[index];
            int last=l.stops.Length-1;
            if(clocked[index] && services[index]!=null)
            {
                var table=services[index];
                float nextVisit=table.Interval;
                for(int visit=0;visit<table.arrival.Length;visit++)
                {
                    if((visit<=last?visit:2*last-visit)!=stop)continue;
                    float remain=Repeat(table.arrival[visit]+table.dwell[visit]-minuteNow[index],table.Interval);
                    if(remain<=table.dwell[visit]+.0001f)return 0;
                    nextVisit=Min(nextVisit,remain);
                }
                return CeilToInt(nextVisit);
            }
            float half=cycle[index]*.5f;
            float perMetre=(half-last*Dwell)/Max(1,path.Length);
            float outward=stop*Dwell+path.station[stop]*perMetre;
            float spacing=cycle[index]/l.Fleet;
            float next=stop<last?Repeat(outward+Dwell-l.phase,spacing):spacing;
            if(stop>0)next=Min(next,Repeat(cycle[index]-outward+Dwell-l.phase,spacing));
            return next<=Dwell?0:CeilToInt(l.minutes*next/spacing);
        }

        public void TrainStatus(int index,int train,out float metres,out int direction,out int station)
        {
            var line=Lines[index];
            var path=paths[index];
            metres=0;direction=1;station=-1;
            if(!line.Active || (uint)train>=line.Fleet)return;
            if(clocked[index] && services[index]!=null)
            {
                metres=ShuttleClock.Position(services[index],minuteNow[index],train,path.station,out direction,out station,out _);
                return;
            }
            int n=line.stops.Length;
            float period=cycle[index],half=period*.5f;
            float time=Repeat(line.phase+train*period/line.Fleet,period);
            if(time>=half){direction=-1;time-=half;}
            float secondsPerMetre=(half-(n-1)*Dwell)/Max(1,path.Length);
            for(int j=0;j<n-1;j++)
            {
                int s=direction>0?j:n-1-j;
                float a=path.station[s],b=path.station[s+direction];
                if(time<Dwell){station=s;metres=a;return;}
                time-=Dwell;
                float travel=Max(.01f,Abs(b-a)*secondsPerMetre);
                if(time<travel || j==n-2)
                {
                    // Ease only the first and last 15% of a leg, with a
                    // constant cruising speed between acceleration phases.
                    float t=Clamp01(time/travel);
                    const float ramp=.15f;
                    float eased=t<ramp?t*t/(2*ramp):t>1-ramp?
                        1-ramp-(1-t)*(1-t)/(2*ramp):t-ramp*.5f;
                    metres=Lerp(a,b,eased/(1-ramp));
                    return;
                }
                time-=travel;
            }
        }

        internal static int Seats(int line)=>line<Modes?162:244;

        void Advance(int index,float dt)
        {
            var l=Lines[index];
            if(!l.Active || clocked[index])return;
            l.Riders=sim.RailRiders[index];
            int n=l.stops.Length;
            int[] od=Trips(index);
            int seats=Seats(index);
            float fraction=dt/cycle[index]*Min(1,seats*l.Fleet/(float)Max(1,l.Riders));
            for(int i=0;i<l.queue.Length;i++)
            {
                int demand=od[i];
                l.queue[i]=demand==0?0:Min(seats*2,l.queue[i]+fraction*demand);
            }
            l.phase=Repeat(l.phase+dt,cycle[index]);
            int onboard=0,waiting=0;
            for(int train=0;train<l.Fleet;train++)
            {
                TrainStatus(index,train,out _,out int direction,out int at);
                int row=train*n;
                int load=0;
                for(int d=0;d<n;d++)load+=l.manifest[row+d];
                if(at>=0 && at!=l.served[train] && dt>0)
                {
                    load-=l.manifest[row+at];
                    l.manifest[row+at]=0;
                    for(int d=at+direction;(uint)d<n;d+=direction)
                    {
                        int boarded=Min(seats-load,(int)l.queue[at*n+d]);
                        l.manifest[row+d]+=boarded;
                        l.queue[at*n+d]-=boarded;
                        load+=boarded;
                    }
                    l.served[train]=at;
                }
                onboard+=load;
            }
            foreach(float passengers in l.queue)waiting+=(int)passengers;
            l.Onboard=onboard;l.Waiting=waiting;
        }

        public void Tick(float dt,Camera camera,int selected=-1,int hover=-1)
        {
            // Populate each new line from its real origin-destination matrix.
            // Run one service cycle before presenting a prebuilt city, including
            // when the player opens the service panel while paused.
            for(int i=0;i<LineCount;i++)
            {
                var l=Lines[i];
                if(clocked[i] || l.started || !l.Active || sim.RailRiders[i]==0)continue;
                l.started=true;
                float phase=l.phase;
                int steps=Clamp(CeilToInt(cycle[i]/1.5f),12,640);
                for(int j=0;j<steps;j++)Advance(i,cycle[i]/steps);
                l.phase=phase;
            }
            float remaining=Max(0,dt);
            do
            {
                float step=Min(.65f,remaining);
                for(int i=0;i<LineCount;i++)Advance(i,step);
                remaining-=step;
            }while(remaining>.001f);
            if(camera!=null && street!=null)Draw(camera,selected,hover);
        }
    }
}
