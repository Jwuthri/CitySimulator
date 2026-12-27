using System.Collections;
using UnityEngine;

namespace Haven
{
    internal sealed partial class CabinView
    {
        internal bool HasRoom(Citizen who,float hour)=>visible&&selectedId==who.Id&&scene==Current(who,hour)&&
            film!=null&&film.IsCreated()&&roomBody!=null&&roomBody.vertexCount>0&&shell.vertexCount>0;
    }

    public sealed partial class Mayor
    {
        IEnumerator RoomFlight(System.Func<string,IEnumerator> photo)
        {
            float oldTime=localTime,oldClock=clock,oldZoom=goalDistance,oldTilt=goalTilt,oldAngle=goalAngle;
            Vector3 oldGoal=goal;
            int oldRate=rate,oldResume=resume,oldPerson=personId,oldLot=personLot,oldSlot=personSlot;
            bool oldFast=fastDays,oldWorker=workerProfile;
            rate=0;fastDays=false;
            try{
                for(int mode=0;mode<3;mode++){
                    string shot=mode==0?"RoomHome":mode==1?"RoomWork":"RoomSchool";
                    bool found=false;
                    for(int index=0;sim.TryScheduled(index,out var c,out int slot);index++){
                        if(mode==0&&(c.Age<18||c.Age>=65)||mode==1&&c.Work<0||mode==2&&c.School<0)continue;
                        float hour=mode==0?17.42f:(c.StartMinute+c.EndMinute)/120f;
                        if(!CanViewRoom(c,hour))continue;
                        string activity=c.Activity(hour);
                        if(mode==0&&activity!="At home"||mode==1&&activity!="At work"&&activity!="Working downstairs"||
                           mode==2&&activity!="In class")continue;
                        found=true;localTime=hour;
                        ShowPerson(c.Home,slot);
                        // Let the profile latch its owner before pressing Inside.
                        yield return null;
                        yield return Press(W-81,494);
                        if(!roomActive||panel!=Panel.Person||personId!=c.Id||roomStudio==null||
                           !roomStudio.HasRoom(c,hour)||cabinActive){
                            Debug.LogError($"Room entry failed for {shot}, resident {c.Id}, {activity}");
                            break;
                        }
                        yield return photo(shot);
                        yield return Press(W-81,494);
                        if(roomActive||roomRequested||panel!=Panel.Person||personId!=c.Id)
                            Debug.LogError($"Room exit failed for {shot}, resident {c.Id}");
                        else Debug.Log($"QA {shot} inside and outside for resident {c.Id}, {activity}");
                        break;
                    }
                    if(!found)Debug.LogError("No scheduled resident for "+shot);
                    Close();roomRequested=false;
                    yield return null;
                }
            }finally{
                Close();roomRequested=roomActive=false;
                roomStudio?.Hide();insideOrbit=0;
                localTime=oldTime;clock=oldClock;
                goal=oldGoal;goalDistance=oldZoom;goalTilt=oldTilt;goalAngle=oldAngle;
                rate=oldRate;resume=oldResume;fastDays=oldFast;
                personId=oldPerson;personLot=oldLot;personSlot=oldSlot;workerProfile=oldWorker;
                passengers.Dispatch(localTime*60,FastRouteRevision);
            }
        }
    }
}
