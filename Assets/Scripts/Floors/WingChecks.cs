using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class WingJourney
    {
        static Vector3 Endpoint(FloorPlan p,int floor,int room)=>
            p.World(room<0?p.Entrance-Vector3.forward*1.22f:p.Rooms[room].Target+Vector3.up*(floor*p.Pitch));

        // Diagnostics only. Check every segment and opening of both indoor
        // legs, then both coordinate frame changes and the full platform run.
        public string Check()
        {
            if(!(Duration>0)||StartPlan.Lot!=EndPlan.Lot)return "Invalid wing journey";
            if(StartRoom<0&&StartPlan.WingIndex!=0||EndRoom<0&&EndPlan.WingIndex!=0)
                return "A side wing was used as the street entrance";
            if((Endpoint(StartPlan,StartFloor,StartRoom)-Sample(0).WorldPosition).sqrMagnitude>.0001f||
               (Endpoint(EndPlan,EndFloor,EndRoom)-Sample(1).WorldPosition).sqrMagnitude>.0001f)
                return "Wing endpoint mismatch";
            string error=first.Check()??last?.Check();
            if(error!=null)return error;
            if(Passage==null){
                if(StartPlan.WingIndex!=EndPlan.WingIndex||ConcourseStart>=0||ConcourseEnd>=0)
                    return "Missing concourse";
                return null;
            }
            if(Passage.Length!=2||length<3.795f||ConcourseStart<=0||ConcourseStart>=ConcourseEnd||
                ConcourseEnd>=1||Abs(Passage[0].y-Basement)>.002f||Abs(Passage[1].y-Basement)>.002f)
                return "Unsafe platform spacing";
            if((StartPlan.World(first.Sample(1).Position)-Sample(ConcourseStart).WorldPosition).sqrMagnitude>.0001f||
               (EndPlan.World(last.Sample(0).Position)-Sample(ConcourseEnd).WorldPosition).sqrMagnitude>.0001f)
                return "Broken concourse connection";
            float prior=-1;
            for(int j=0;j<=96;j++){
                var pose=Sample(j==96?ConcourseEnd:Lerp(ConcourseStart,ConcourseEnd,j/96f));
                var p=pose.Pose;
                if(!pose.Concourse||!(pose.WorldForward.sqrMagnitude>.98f)||
                   p.Position.y<Basement-.002f||p.Position.y>.002f||Abs(p.Position.y-p.LiftY)>.002f)
                    return "Invalid lift position";
                if(pose.Distance<prior-.001f||pose.Distance>length+.001f)return "Disconnected passage";
                var expected=Passage[0]+forward*pose.Distance;
                expected.y=p.LiftY;
                if((expected-p.Position).sqrMagnitude>.0001f)return "Left connector centerline";
                if(p.Moving&&(p.Phase!=IndoorPhase.Concourse||p.DoorOpen<.999f||Abs(p.LiftY-Basement)>.001f))
                    return "Crossed a closed gate";
                if(!p.Moving&&Min(pose.Distance,length-pose.Distance)>.002f)return "Stranded between platforms";
                if(p.LiftY>Basement+.002f&&p.DoorOpen>.001f)return "Unsecured platform";
                prior=pose.Distance;
            }
            return null;
        }
    }
}
