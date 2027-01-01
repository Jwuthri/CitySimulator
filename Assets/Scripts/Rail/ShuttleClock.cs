using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Both operators use the same arrival clock for dispatch, boarding and drawing.
    // Distances are measured on each line's actual curved alignment.
    internal static class ShuttleClock
    {
        internal static ServicePattern Create(int[] stops,int fleet,int capacity,float headway,float[] distance)
        {
            int last=stops.Length-1;
            float period=headway*fleet;
            var service=new ServicePattern(stops,fleet,capacity,false,period);
            float half=period*.5f;
            float dwell=Min(.32f,half*.42f/last);
            // The fixed allowance gives each leg time to brake and accelerate.
            const float allowance=42;
            float perMetre=(half-last*dwell)/(distance[last]-distance[0]+last*allowance);
            for(int j=0;j<service.arrival.Length;j++)
            {
                int stop=j<=last?j:2*last-j;
                float at=stop*dwell+(distance[stop]-distance[0]+stop*allowance)*perMetre;
                service.arrival[j]=j==last?half:j<last?at:period-at;
                service.dwell[j]=dwell;
            }
            return service;
        }

        internal static float Position(ServicePattern t,float minute,int vehicle,float[] distance,
            out int sign,out int station,out float doors)
        {
            float phase=Repeat(minute+vehicle*t.Interval,t.period);
            // SeatAt samples exact arrivals. Absorb roundoff at interval boundaries.
            const float tolerance=.00012f;
            if(t.period-phase<tolerance)phase=0;
            int visit=0,last=t.stops.Length-1;
            int run=0;
            if(t.extraDwell!=null){
                run=t.VehicleRun(vehicle,minute);
                visit=t.Visit(run,minute);phase=minute;
            }else while(visit+1<t.arrival.Length && t.arrival[visit+1]<=phase+tolerance)visit++;
            sign=visit<last?1:-1;
            int stop=visit<=last?visit:2*last-visit;
            float elapsed=phase-t.Arrival(run,visit),dwell=t.Dwell(run,visit);
            if(elapsed<=dwell)
            {
                station=stop;
                float blend=Clamp01(Min(elapsed,dwell-elapsed)/(dwell*.07f));
                doors=blend*blend*(3-2*blend);
                return distance[stop];
            }
            station=-1;doors=0;
            float next=visit+1==t.arrival.Length?t.Arrival(run+t.fleet,0):t.Arrival(run,visit+1);
            float u=Clamp01((elapsed-dwell)/Max(.0001f,next-t.Arrival(run,visit)-dwell));
            const float ramp=.19f;
            float eased=u<ramp?u*u/(2*ramp):u>1-ramp?
                1-ramp-(1-u)*(1-u)/(2*ramp):u-ramp*.5f;
            return Lerp(distance[stop],distance[stop+sign],eased/(1-ramp));
        }

        internal static int Sum(int[] values)
        {
            int n=0;
            for(int i=0;i<values.Length;i++)n+=values[i];
            return n;
        }

        // A seat stays in the same physical coach when the train reverses.
        internal static RidePose Places(Vector3 p,Vector3 forward,int seat,int seatsPerCar,
            float doorZ,float doorX,float floor,float step,int sign)
        {
            var right=new Vector3(forward.z,0,-forward.x).normalized;
            float f=(seat%seatsPerCar+.5f)/seatsPerCar;
            var door=p+forward*(sign*(f>.5f?doorZ:-doorZ))+right*doorX+Vector3.up*floor;
            var center=p+forward*(sign*(f-.5f)*8.5f)+right*(sign*(seat%4-1.5f)*.48f)+Vector3.up*floor;
            return new RidePose(center,forward,door,door+right*step);
        }
    }

    public sealed partial class MetroNetwork
    {
        readonly ServicePattern[] services=new ServicePattern[LineCount];
        readonly bool[] clocked=new bool[LineCount];
        readonly float[] minuteNow=new float[LineCount];

        internal ServicePattern Timetable(int line)
        {
            if((uint)line>=LineCount)return null;
            var l=Lines[line];
            clocked[line]=false;
            return services[line]=l.Active?ShuttleClock.Create(l.stops,l.Fleet,
                l.Seats,l.Headway,l.track.Station):null;
        }

        internal void Dispatch(int line,ServicePattern table,float minute)
        {
            if((uint)line>=LineCount)return;
            var l=Lines[line];
            services[line]=table;
            clocked[line]=true;
            minuteNow[line]=minute;
            l.Riders=sim.MetroRiders[line];
            l.Waiting=table==null?0:ShuttleClock.Sum(table.waiting);
            l.Onboard=table==null?0:ShuttleClock.Sum(table.load);
            l.Entering=table==null?0:ShuttleClock.Sum(table.entered);
            l.Exiting=table==null?0:ShuttleClock.Sum(table.exited);
            l.Boarded=table?.boarded??0;
            if(table!=null)l.phase=Repeat(minute,table.period)/table.period;
        }

        static Vector3 MetroCoach(MetroTrack track,float center,int sign,int coach,out Vector3 forward)
        {
            float distance=center+coach*10.93f;
            var front=track.Rail(distance+3.44f*sign,sign);
            var back=track.Rail(distance-3.44f*sign,sign);
            forward=(front-back).normalized;
            return (front+back)*.5f;
        }

        internal RidePose Seat(int line,int vehicle,int seat) =>
            (uint)line<LineCount?SeatAt(line,vehicle,seat,minuteNow[line]):default;

        internal RidePose SeatAt(int line,int vehicle,int seat,float minute)
        {
            if((uint)line>=LineCount || !Lines[line].Active)return default;
            var table=services[line];
            if(table==null || (uint)vehicle>=table.fleet)return default;
            var track=Lines[line].track;
            float m=ShuttleClock.Position(table,minute,vehicle,track.Station,out int sign,out _,out _);
            seat=Clamp(seat,0,table.seats-1);
            int coach=table.seats==54?0:seat/54-1;
            var p=MetroCoach(track,m,sign,coach,out var forward);
            return ShuttleClock.Places(p,forward,seat,54,2.78f,1.55f,.8f,track.Lane(m)<.01f?1.27f:1.17f,sign);
        }
    }

    public sealed partial class RailNetwork
    {
        readonly ServicePattern[] services=new ServicePattern[LineCount];
        readonly bool[] clocked=new bool[LineCount];
        readonly float[] minuteNow=new float[LineCount];

        internal ServicePattern Timetable(int line)
        {
            if((uint)line>=LineCount)return null;
            var l=Lines[line];
            clocked[line]=false;
            return services[line]=l.Active?ShuttleClock.Create(l.stops,l.Fleet,
                Seats(line),l.minutes,paths[line].station):null;
        }

        internal void Dispatch(int line,ServicePattern table,float minute)
        {
            if((uint)line>=LineCount)return;
            var l=Lines[line];
            services[line]=table;
            clocked[line]=true;
            minuteNow[line]=minute;
            l.Riders=sim.RailRiders[line];
            l.Waiting=table==null?0:ShuttleClock.Sum(table.waiting);
            l.Onboard=table==null?0:ShuttleClock.Sum(table.load);
            l.Entering=table==null?0:ShuttleClock.Sum(table.entered);
            l.Exiting=table==null?0:ShuttleClock.Sum(table.exited);
            l.Boarded=table?.boarded??0;
            if(table!=null)l.phase=Repeat(minute,table.period)/table.period*cycle[line];
        }

        // Ease onto a shared terminal track before reversing. Preserve each
        // intermediate platform position and use the full duration of every leg.
        float TrainCenter(int line,float metres)
            =>TrainCenter(paths[line],Lines[line].stops.Length,line<Modes,metres);

        static float TrainCenter(RailPath path,int count,bool metro,float metres)
        {
            int last=count-1;
            var stops=path.station;
            float half=Min(path.Length*.38f,metro?15.36f:20.48f);
            if(last==1)return Lerp(half,path.Length-half,InverseLerp(stops[0],stops[1],metres));
            if(metres<stops[1])return Lerp(half,stops[1],InverseLerp(stops[0],stops[1],metres));
            if(metres>stops[last-1])return Lerp(stops[last-1],path.Length-half,InverseLerp(stops[last-1],stops[last],metres));
            return metres;
        }

        Vector3 CoachCenter(int line,float metres,int sign,int coach,out Vector3 forward)
        {
            int cars=line<Modes?3:4;
            var path=paths[line];
            float center=TrainCenter(line,metres);
            float d=center+(coach-(cars-1)*.5f)*10.24f;
            var front=path.At(d+sign*3.27f,out _);
            var back=path.At(d-sign*3.27f,out _);
            forward=(front-back).normalized;
            int last=Lines[line].stops.Length-1;
            float distanceToTurn=sign>0?path.station[last]-metres:metres-path.station[0];
            float crossover=SmoothStep(-1.72f,1.72f,Clamp01(distanceToTurn/27f));
            var p=(front+back)*.5f;
            // The station is straight even where the surveyed road curves.
            // Ease into the same tangent as the platform before opening doors.
            float nearest=36,at=0;
            for(int k=0;k<=last;k++){
                float delta=Abs(metres-path.station[k]);
                if(delta>=nearest)continue;
                nearest=delta;at=path.station[k];
            }
            if(nearest<36){
                float weight=SmoothStep(1,0,nearest/36f);
                float mid=TrainCenter(line,at);
                Vector3 origin=path.At(mid,out var axis);
                p=Vector3.Lerp(p,origin+axis*(d-mid),weight);
                forward=Vector3.Slerp(forward,axis*sign,weight).normalized;
            }
            p+=Side(forward)*crossover;
            if(line<Modes){
                float a=path.profile.Height(d-sign*3.27f),b=path.profile.Height(d+sign*3.27f);
                p.y=(a+b)*.5f;
                forward=(forward+Vector3.up*((b-a)/6.54f)).normalized;
            }else p.y=DeckHeight+.21f;
            return p;
        }

        internal RidePose Seat(int line,int vehicle,int seat) =>
            (uint)line<LineCount?SeatAt(line,vehicle,seat,minuteNow[line]):default;

        internal RidePose SeatAt(int line,int vehicle,int seat,float minute)
        {
            if((uint)line>=LineCount || !Lines[line].Active)return default;
            var t=services[line];
            if(t==null || (uint)vehicle>=t.fleet)return default;
            float m=ShuttleClock.Position(t,minute,vehicle,paths[line].station,out int sign,out _,out _);
            seat=Clamp(seat,0,t.seats-1);
            int seats=line<Modes?54:61;
            Vector3 p=CoachCenter(line,m,sign,seat/seats,out var forward);
            return ShuttleClock.Places(p,forward,seat,seats,3.06f,1.49f,.81f,line<Modes?1.33f:1.35f,sign);
        }
    }
}
