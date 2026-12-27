using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Enter through the population panel and let the ordinary follow
        // camera keep the same person across both changes of vehicle.
        IEnumerator TransferFlight(Func<string,IEnumerator> photo,bool mapped)
        {
            bool previousCabin=preferCabin;
            bool express=city=="Crossbay";
            string prefix=express?"Crossbay":mapped?"Mapped":"";
            try{
                SetSpeed(0);localTime=5;
                Open(Panel.People);
                yield return Press(W-119,566);
                SetSpeed(0);preferCabin=true;
                if(panel!=Panel.Street||!following||!subjectVisible||!sim.TryCitizen(personId,out var c)||!c.Transfer||
                   !LiveRide(c,out var a)||!passengers.Find(c,a.back,out var b,true)){
                    Debug.LogError($"QA {city} transfer shortcut failed with {sim.Stats.TransferRiders} commuters");
                    yield break;
                }
                bool reverse=passengers.Find(c,!a.back,out _);
                if(express&&(c.LegCount!=3||!UsesMode(c,TravelMode.Bus)||!UsesMode(c,TravelMode.Metro)||
                    !UsesMode(c,TravelMode.Train)||!reverse))Debug.LogError("Crossbay three-service booking failed");
                var legs=new Ticket[c.LegCount];
                for(int leg=0;leg<legs.Length;leg++){
                    int expected=a.back?legs.Length-1-leg:leg;
                    bool home=passengers.Find(c,!a.back,out var r,legs.Length-leg-1);
                    if(!passengers.Find(c,a.back,out var trip,leg)||trip.leg!=leg||trip.id!=c.Id||
                       trip.network!=c.ServiceAt(expected)||trip.more!=(leg+1<legs.Length)||
                       leg>0&&(trip.start!=legs[leg-1].clear||trip.network==legs[leg-1].network)||
                       home!=reverse||home&&(r.network!=trip.network||r.from!=trip.to||r.to!=trip.from)){
                        Debug.LogError($"QA {city} passenger {c.Id} connection {leg} failed");
                        yield break;
                    }
                    legs[leg]=trip;
                }
                foreach(var t in legs){
                    var steps=new[]{
                        (t.second?RidePhase.Transfer:RidePhase.ToStop,t.start,t.queue),
                        (RidePhase.Waiting,t.queue,t.doors),(RidePhase.Boarding,t.enter,t.aboard),
                        (RidePhase.Riding,t.aboard,t.arrive),(RidePhase.Alighting,t.exit,t.clear),
                        (RidePhase.LastWalk,t.clear,t.finish)
                    };
                    foreach(var (phase,start,end) in steps){
                        if(t.more&&phase==RidePhase.LastWalk)continue;
                        localTime=(start+end)/120f;
                        float minute=localTime*60;
                        yield return null;
                        angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
                        yield return null;yield return null;
                        bool pose=phase==RidePhase.Transfer?
                            subject.Kind==StreetKind.Walker&&subject.Phase==phase&&subject.Id==c.Id&&
                            subject.Network==t.network&&ValidRidePoint(subject.Position):
                            CheckRidePose(t,subject,phase,minute);
                        if(!pose||panel!=Panel.Street||!following||!subjectVisible||personId!=c.Id||
                           cabinActive!=(phase==RidePhase.Riding)||!LiveRide(c,out var active)||
                           active.network!=t.network||active.seat!=t.seat||active.vehicle!=t.vehicle||
                           active.Phase(minute)!=phase||!CheckManifest(t,phase,minute)){
                            Debug.LogError($"QA {city} passenger {c.Id} failed {phase} on {t.network}, return {t.back}, saw {subject.Id}/{subject.Network} {subject.Phase}, cabin {cabinActive}");
                            yield break;
                        }
                        if(t.more&&phase==RidePhase.Alighting)yield return photo(prefix+(t.leg==0?"Interchange":"ChangeAgain"));
                        if(phase==RidePhase.Transfer)yield return photo(prefix+(t.leg==1?"TransferWalk":"SecondWalk"));
                        if(t.second&&phase==RidePhase.Riding)yield return photo(prefix+(t.leg==1?"Connection":"ThirdRide"));
                    }
                }
                Debug.Log($"QA {city} followed {c.Id} on {CommuteService(c)}, {legs.Length} legs, reverse booked {reverse}, all cabins, manifests and exits, {sim.Stats.TransferRiders} connecting riders, {sim.Stats.MultiTransferRiders} with two changes");
            }finally{
                preferCabin=previousCabin;
                Close();following=subjectVisible=false;
            }
        }
    }
}
