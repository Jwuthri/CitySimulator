using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The last display lists and vehicle poses are managed. They can be
    // submitted again while the native people, seats and ledger belong to jobs.
    public sealed partial class BusNetwork
    {
        internal void Replay(Camera camera){
            eye=camera.transform.position;
            Render(camera,false,-1,-1);
        }
    }

    public sealed partial class MetroNetwork
    {
        internal void Replay(Camera camera)=>DrawView(camera,false,-1,-1);
    }

    public sealed partial class RailNetwork
    {
        internal void Replay(Camera camera)=>Draw(camera,-1,-1);
    }

    public sealed partial class Mayor
    {
        float heldSeconds;
        int replayedFrames;
        bool deferUntilReady;

        // The plain camera controls only read the cached scene. A pan or turn
        // must not join a whole night's jobs. Keep shortcuts and clicks on
        // the normal input path, including Command-S and simultaneous keys.
        static bool CameraKey(KeyCode key)=>key==KeyCode.W||key==KeyCode.A||key==KeyCode.S||
            key==KeyCode.D||key==KeyCode.Q||key==KeyCode.E||key==KeyCode.LeftShift||
            key==KeyCode.LeftArrow||key==KeyCode.RightArrow||key==KeyCode.UpArrow||key==KeyCode.DownArrow;
        bool NeedsPublishedInput(){
            if(anchor>=0||Input.GetMouseButtonUp(0)||Input.GetMouseButtonUp(1)||Input.GetMouseButtonUp(2))return true;
            if(!Input.anyKeyDown)return false;
            if(onFoot||findingPlace||FieldTyping||mayorEditing||leaveAction!=null||
                Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand)||
                Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))return true;
            bool camera=false;
            foreach(KeyCode key in replayKeys){
                if(!Input.GetKeyDown(key))continue;
                if(!CameraKey(key))return true;
                camera=true;
            }
            return !camera;
        }
        static readonly KeyCode[] replayKeys=(KeyCode[])System.Enum.GetValues(typeof(KeyCode));

        bool ReplayMidnight(float dt){
            if(!midnightPending || !deferUntilReady || !PassiveCity ||
               !traffic.CanReplay || Editing || vessel>=0)return false;
            // A slow market or census must not turn into a blocking wait
            // just because it has crossed a wall-clock threshold.
            double started=Time.realtimeSinceStartupAsDouble;
            StartDaySample(false);
            bool ready=saveCapture!=null?saveCapture.IsCompleted:sim.PollDay();
            if(ready&&saveCapture==null&&sim.StreamHousing){
                // FinishDay is idempotent. The next replay polls the index,
                // and any input that ends replay joins it before inspection.
                // A busy publication can spend the frame budget on services
                // alone. Leave seat publication and street setup for the next
                // frame in that case, even if there are no displaced families.
                double until=started+.004;
                ready=sim.FinishDay(true)&&Time.realtimeSinceStartupAsDouble<until&&
                    RouteResponses(incidentPending?localTime:(float)nextMorning,until)&&
                    Time.realtimeSinceStartupAsDouble<until&&!traffic.WaitForStreetIndex(FastRouteRevision);
                // A daytime fire also publishes a new roster and building
                // lights. Give that refresh the same budget as a new day.
                if(ready){
                    ready=view.PrepareMorningLots(sim,until);
                    if(ready)MidnightProbe.Mark("morningLots");
                }
            }
            EndDaySample(false);
            double joined=MidnightProbe.Active?Time.realtimeSinceStartupAsDouble:0;
            if(ready){MidnightProbe.Frame(started,joined);return false;}
            // A press can start editing or inspecting. Always finish before
            // dispatching input that needs resident or seat data.
            if(!diagnostic){
                if(NeedsPublishedInput())return false;
                Control(dt,true);
            }
            float sun=Cos((clock-12.5f)*PI/12);
            float night=SmoothStep(0,1,Clamp01(.38f-sun*2.5f));
            float dusk=Clamp01(1-Abs(sun-.2f)*2.4f);
            buses.Replay(cam);metro.Replay(cam);rail.Replay(cam);
            traffic.Replay(cam);
            DrawEvents();
            view.Render(distance,night,dusk,0,clock);
            MidnightProbe.Frame(started,joined);
            replayedFrames++;
            // Preserve elapsed time up to the same 100ms catch-up cap
            // as a single long frame. Never skip a calendar boundary.
            if(Pace!=0)heldSeconds=Min(.1f,heldSeconds+dt);
            return true;
        }
    }
}
