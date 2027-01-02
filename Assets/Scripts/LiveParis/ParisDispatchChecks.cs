using System;
using UnityEngine;

namespace Haven
{
    internal sealed partial class ParisEmergency
    {
        // Isolate the state machine from network availability and geometry
        // revisions. The player flight separately drives the actual street map.
        internal void CheckDispatch(Action<bool,string> check){
            bool allowReturn=true;
            bool Streets(int from,int to,bool priority,out Vector3[] path,out float time){
                path=new[]{Vector3.right*from,Vector3.right*to};
                time=priority?4:8;
                return from!=1&&to!=1&&(priority||allowReturn);
            }
            var e=new ParisEmergency(Streets){now=1200};
            var cut=new Site{id="cut",road=1,units=2};
            var station=new Site{id="connected",road=3,units=1,point=Vector3.right*3};
            var adult=new Site{id="adult",road=6,emergency=true,beds=2,point=Vector3.right*6};
            var child=new Site{id="child",road=7,emergency=true,pediatric=true,pediatricOnly=true,beds=1,point=Vector3.right*7};
            e.stations.Add(cut);e.stations.Add(station);
            e.hospitals.Add(adult);e.hospitals.Add(child);
            e.aeds.Add(new Site{point=Vector3.right*20});
            var a=e.NewCall("Medical",0,Vector3.zero,5);
            a.pediatric=a.cardiac=true;
            var b=e.NewCall("Crash",5,Vector3.right*5,6);
            e.Advance();
            check(a.station==station&&cut.busy==0&&a.arrival==1204&&a.aed,"connected crew and AED");
            check(e.waiting==1&&b.stage=="Queued"&&e.blocked.Contains(b.road),"busy crew and road closure");
            check(Along(a,1202)==Vector3.right*1.5f,"interpolation on route");
            e.reinforce=true;e.now+=3;e.Advance();
            check(b.station==station&&station.busy==2&&e.waiting==0,"reinforcement after queue");
            e.now+=1;e.Advance();
            check(e.assisted==1&&e.served==1&&e.meanResponse==4,"first arrival includes queue time");
            e.now+=3;e.Advance();
            check(e.served==2&&e.meanResponse==5.5f,"queued response average");
            e.Occupy(child,1500);
            b.pediatric=false;b.finish=1400;
            e.now=a.finish;e.Advance();
            check(a.stage=="Awaiting bed"&&adult.occupied==0&&e.waiting==1,"pediatric restriction and full hospital");
            e.extraBeds=true;e.now+=3;e.Advance();
            check(a.hospital==child&&child.occupied==2&&e.BedCount(child)==2&&a.stage=="Transport","reserve expanded ED slot");
            e.now=a.finish;e.Advance();
            check(e.admitted==1&&a.stage=="Handover"&&station.busy==2,"hospital handover retains crew");
            e.now=a.finish;e.Advance();
            check(a.stage=="Returning"&&a.finish==e.now+8,"priority ends on return leg");
            e.now=a.finish;e.Advance();
            check(station.busy==1&&!e.calls.Contains(a)&&child.occupied==2,"release crew before treatment ends");
            e.Occupy(adult,1500);e.Occupy(adult,1500);e.extraBeds=false;
            b.finish=e.now;e.Advance();
            check(e.waiting==1&&e.blocked.Contains(b.road),"no overbooking on surge end");
            e.now=1500;e.Discharge();e.Advance();
            check(child.occupied==0&&adult.occupied==1&&b.hospital==adult&&!e.blocked.Contains(b.road),"release and transfer");
            e.now=b.finish;e.Advance();
            allowReturn=false;
            e.now=b.finish;e.Advance();
            check(b.path==null&&b.stage=="Repositioning"&&station.busy==1,"unreachable return");
            e.now=b.finish;e.Advance();
            check(e.calls.Count==0&&station.busy==0,"release reserve crew");
            var f=e.NewCall("Fire",5,Vector3.right*5,13);
            f.evacuate=true;e.Advance();
            e.now=f.finish;e.Advance();
            check(f.stage=="Rescue"&&e.calls.Count==2&&e.calls[1].rescue&&e.calls[1].station==station,"ladder rescue requests second crew");
            e.now=e.calls[1].arrival;e.Advance();
            check(e.rescued==1&&e.blocked.Contains(f.road),"rescue ambulance arrived");
            var isolated=new ParisEmergency(Streets);
            isolated.NewCall("Flood",0,Vector3.zero,12);
            isolated.Advance();isolated.now=60;isolated.Advance();
            check(isolated.missed==1&&isolated.calls.Count==0&&isolated.blocked.Count==0,"unserved timeout clears synthetic closure");
            var separate=new ParisEmergency(Streets);
            separate.hospitals.Add(child);
            var grown=separate.NewCall("Medical",0,Vector3.zero,31);
            grown.pediatric=false;
            check(!separate.Find(grown,true)&&child.occupied==0,"adult excluded from pediatric-only department");
            var critical=new ParisEmergency(Streets);
            var mobile=new Site{kind="hospital",road=9,smur=true,units=1,point=Vector3.right*9};
            critical.hospitals.Add(mobile);
            var urgent=critical.NewCall("Medical",0,Vector3.zero,33);
            urgent.cardiac=true;
            critical.Advance();
            check(urgent.station==mobile&&mobile.busy==1,"mobile SMUR response");
            var second=critical.NewCall("Medical",0,Vector3.zero,34);
            second.cardiac=true;critical.Advance();
            check(second.station==null&&critical.waiting==1,"no double dispatch from a hospital");
            var reroute=new ParisEmergency(Streets);
            reroute.hospitals.Add(new Site{road=7,beds=1,occupied=1,emergency=true,point=Vector3.right*7});
            reroute.hospitals.Add(new Site{road=8,beds=1,emergency=true,point=Vector3.right*8});
            var patient=reroute.NewCall("Medical",0,Vector3.zero,22);
            patient.pediatric=false;
            check(reroute.Find(patient,true)&&patient.hospital.road==8&&reroute.diverted==1,"full ED diverts transfer");
        }
    }
}
