using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.BusLine;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // Running costs measure the path in metres, with extra time for turns.
        // Build this prefix once per revision. Vehicle and passenger sampling
        // only need binary searches over the station and lane breakpoints.
        static float StopCost(BusLine line,int stop)
        {
            int j=line.stopLeg[stop];
            return Lerp(line.costs[j],line.costs[j+1],line.route[j].arrival);
        }

        internal ServicePattern Timetable(int line)
        {
            if((uint)line>=LineCount || !Lines[line].Active)return null;
            var l=Lines[line];
            int n=l.stops.Length;
            if(l.costs==null||l.costs.Length!=l.route.Length+1)l.costs=new float[l.route.Length+1];
            for(int j=0;j<l.route.Length;j++){
                var leg=l.route[j];
                float factor=leg.enter==leg.exit?1:(leg.enter^2)==leg.exit?1.61f:1.27f;
                l.costs[j+1]=l.costs[j]+Max(.1f,leg.length*factor);
            }
            float length=l.costs[l.route.Length];
            float dwell=.51f+(n-1)*.36f;
            float period=Max(dwell+.12f*n,Clamp(dwell+.12f*n+length/122f,2.1f*l.Fleet,6*l.Fleet));
            var table=new ServicePattern(l.stops,l.Fleet,Seats,true,period);
            float scale=Max(0,period-dwell-.12f*n)/length;
            l.Riders=0;
            int first=line*MaxStops*MaxStops;
            for(int j=0;j<n;j++){
                table.dwell[j]=j==0?.51f:.36f;
                if(j>0)table.arrival[j]=table.arrival[j-1]+table.dwell[j-1]+.12f+
                    (StopCost(l,j)-StopCost(l,j-1))*scale;
                for(int k=0;k<n;k++)l.Riders+=sim.BusTrips[first+j*MaxStops+k];
            }
            l.pattern=table;
            return table;
        }

        // Integrate a trapezoidal speed profile over each pair of stops. The
        // bus reaches zero speed exactly at the scheduled curb position.
        CoachPose PoseAt(BusLine l,ServicePattern table,int vehicle,float minute)
        {
            float phase=Repeat(minute+vehicle*table.Interval,table.period);
            // Avoid classifying a nominal arrival as a moving vehicle when
            // float phase arithmetic cancels out a large clock offset.
            if(phase>=table.period-.0003f)phase=0;
            int stop=Array.BinarySearch(table.arrival,phase);
            if(stop<0){
                int visit=~stop;
                if(visit<table.arrival.Length&&table.arrival[visit]-phase<.0003f){
                    stop=visit;
                    phase=table.arrival[stop];
                }else stop=Max(0,visit-1);
            }
            int leg=l.stopLeg[stop];
            var pose=new CoachPose{stop=stop,leg=leg,t=l.route[leg].arrival};
            float departure=table.arrival[stop]+table.dwell[stop];
            if(phase<departure){
                pose.dwell=table.dwell[stop];
                pose.remaining=departure-phase;
            }else{
                int next=(stop+1)%table.arrival.Length;
                float duration=(next==0?table.period:table.arrival[next])-departure;
                float u=Clamp01((phase-departure)/duration);
                float a=StopCost(l,stop),b=StopCost(l,next);
                float length=l.costs[l.route.Length];
                if(next==0)b+=length;
                float span=b-a;
                float ramp=Clamp(11f/span,.065f,.36f);
                float v=1-u;
                float fraction=(u<ramp?.5f*u*u/ramp:v<ramp?1-ramp-.5f*v*v/ramp:u-.5f*ramp)/(1-ramp);
                float distance=a+span*fraction;
                if(distance>=length)distance-=length;
                leg=Array.BinarySearch(l.costs,distance);
                leg=Clamp(leg<0?~leg-1:leg,0,l.route.Length-1);
                float cost=l.costs[leg+1]-l.costs[leg];
                pose.stop=-1;pose.leg=leg;
                pose.t=Clamp01((distance-l.costs[leg])/cost);
                pose.speed=Min(1,Min(u,v)/ramp)*span*l.route[leg].length/
                    ((1-ramp)*duration*60*cost);
            }
            SampleLeg(l.route[leg],pose.t,Lane,out pose.position,out pose.forward);
            return pose;
        }

        internal void Dispatch(int line,ServicePattern table,float minute)
        {
            if((uint)line>=LineCount||table==null)return;
            var l=Lines[line];
            if(!l.Active||l.pattern!=table)return;
            l.scheduled=true;
            l.Onboard=l.Waiting=0;
            l.Boarded=table.boarded;
            l.date=sim.State.Day;
            l.daily[l.date%30]=l.Boarded;
            for(int j=0;j<table.waiting.Length;j++)l.Waiting+=table.waiting[j];
            for(int k=0;k<table.fleet;k++){
                var pose=l.poses[k]=PoseAt(l,table,k,minute);
                var coach=l.vehicles[k];
                coach.leg=pose.leg;coach.t=pose.t;
                coach.load=table.load[k];
                coach.dwellSpan=pose.dwell;
                coach.dwell=pose.remaining;
                coach.served=pose.stop>=0||pose.t>=l.route[pose.leg].arrival;
                coach.entering=table.entered[k];
                coach.leaving=table.exited[k];
                l.Onboard+=coach.load;
            }
        }

        RidePose PassengerPose(BusLine l,CoachPose pose,int seat)
        {
            var right=Side(pose.forward);
            var curb=right*(measured?.side??1);
            seat=Clamp(seat,0,Seats-1);
            bool upper=(Bay.World==8||Bay.World==4)&&seat>=26;
            int row=(Bay.World==8||Bay.World==4)?seat%26:seat;
            float z=(Bay.World==8||Bay.World==4)?2.55f-(row/4)*.94f:2.75f-(row/4)*.49f;
            var center=pose.position+pose.forward*z+right*((row%4-1.5f)*.49f)+Vector3.up*(upper?2.55f:.49f);
            var door=pose.position+curb*1.34f+pose.forward*BusArt.FrontDoor+Vector3.up*.34f;
            var platform=pose.position+curb*3.85f+pose.forward*BusArt.FrontDoor;
            if(pose.stop>=0){
                var shelter=l.platforms[pose.stop];
                // Stand between the curb and the glass, leaving the bench clear.
                platform=shelter.center-Side(shelter.heading)*(1.27f*(measured?.side??1));
                if(!tiles[l.stops[pose.stop]].mapped)platform.y+=.075f;
            }
            return new RidePose(center,pose.forward,door,platform);
        }

        internal RidePose Seat(int line,int vehicle,int seat)
        {
            if((uint)line>=LineCount)return default;
            var l=Lines[line];
            if(!l.scheduled||(uint)vehicle>=l.Fleet)return default;
            return PassengerPose(l,l.poses[vehicle],seat);
        }

        internal RidePose SeatAt(int line,int vehicle,int seat,float minute)
        {
            if((uint)line>=LineCount)return default;
            var l=Lines[line];
            if(l.pattern==null||(uint)vehicle>=l.Fleet)return default;
            return PassengerPose(l,PoseAt(l,l.pattern,vehicle,minute),seat);
        }
    }
}
