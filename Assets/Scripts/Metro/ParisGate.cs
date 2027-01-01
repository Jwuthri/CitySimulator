using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        // A validation at a stadium station is an entry, mostly on the way
        // home. It does not measure the number arriving on an inbound train.
        internal int gateBoarded,gateWaiting;
        void PlanGates(ParisMobility plan){
            gateBoarded=gateWaiting=0;
            entries.Select(plan.date);
            foreach(var g in demand.gates){
                float normal=0;
                for(int h=0;h<24;h++)normal+=g.hourly[24*entries.Category+h];
                g.entries=RoundToInt(normal);g.visitors=0;
                foreach(var w in plan.today){
                    if(!ParisMobility.Parc(w))continue;
                    int start=RoundToInt(w.end)+Max(3,demand.walk[g.hub]/60);
                    // Triangular egress waves. Split across midnight only once.
                    int Admitted(int m){
                        float f=Clamp01((m-start)/75f);
                        return RoundToInt(g.extra*(1-(1-f)*(1-f)));
                    }
                    int initial=Admitted(0),accepted=initial;
                    int added=Admitted(1440)-initial;
                    if(added==0)continue;
                    g.entries+=added;g.visitors+=added;
                    var departures=new List<Leg>();
                    foreach(var leg in hubs[g.hub].departures)
                        if(trains[leg.train].line==g.line)departures.Add(leg);
                    departures.Sort((a,b)=>(Start(a)%86400).CompareTo(Start(b)%86400));
                    foreach(var leg in departures){
                        int time=Start(leg)%86400/60;
                        int n=Admitted(time)-accepted;
                        if(n<=0)continue;
                        var t=trains[leg.train];
                        int end=Min(leg.to,leg.from+7);
                        for(int j=leg.from;j<end;j++){
                            var c=t.calls[j];
                            n=Min(n,t.Capacity-c.unavailable-c.load);
                        }
                        if(n<=0)continue;
                        for(int j=leg.from;j<end;j++){
                            t.calls[j].visitors+=n;t.calls[j].load+=n;plan.regional+=n;
                        }
                        accepted+=n;
                        gateBoarded+=n;hubs[g.hub].boardings+=n;lines[g.line].boardings+=n;
                    }
                    gateWaiting+=added-(accepted-initial);
                }
            }
        }
    }
}
