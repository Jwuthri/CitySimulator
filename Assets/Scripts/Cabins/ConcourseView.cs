using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        WingJourney passage;
        MeshRenderer secondLift;
        float halfRun,linkOrbit,linkZoom=1;

        void LeavePassage()
        {
            passage=null;
            secondLift.enabled=false;
            lining.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            plan=null;
        }

        // Turn the actual straight, surveyed span into an X-axis section.
        // The rider, lift and camera are all sampled from the same clock.
        internal void ShowPassage(WingJourney journey,WingPose sample,Citizen person,bool occupied,
                                  float hour,float orbit,float zoom,bool quick)
        {
            if(doorLeaves==null)NewFloorStudio();
            var path=journey.Passage;
            var along=path[1]-path[0];
            along.y=0;
            bool reset=!visible||passage!=journey;
            if(passage!=journey){
                passage=journey;
                halfRun=along.magnitude*.5f;
                BuildConcourse();
                FloorShadows(halfRun*2+4.8f,5.2f,true);
                BuildPlatform();
                if(secondLift==null)secondLift=Part("Arrival lift",tunnel);
                lining.enabled=secondLift.enabled=true;
                liftOpen=-1;
                previousFeet=default;
            }
            if(reset){linkOrbit=-12;linkZoom=1;}
            var pose=sample.Pose;
            Vector3 delta=pose.Position-path[0];
            along.Normalize();
            var across=Vector3.Cross(along,Vector3.up);
            float x=Clamp(Vector3.Dot(delta,along)-halfRun,-halfRun,halfRun);
            pose.Position=new Vector3(x,delta.y,Vector3.Dot(delta,across));
            pose.Forward=new Vector3(Vector3.Dot(pose.Forward,along),0,Vector3.Dot(pose.Forward,across));
            float rise=Clamp(pose.LiftY-WingJourney.Basement,0,-WingJourney.Basement);
            bool resize=FloorSize(quick,out int w,out int h);
            bool changed=reset||previousFeet!=pose.Position||lastHeading!=pose.Forward||hasWalker!=occupied||
                selectedId!=person.Id||walkingLast!=pose.Moving||Abs(liftOpen-pose.DoorOpen)>.001f||
                Abs(displayFloor-rise)>.001f;
            if(!changed&&!resize&&orbit==0&&zoom==0&&Abs(hour-lastHour)<.045f&&film.IsCreated())return;
            PrepareFloorLens(resize,w,h,quick);
            selectedId=person.Id;
            hasWalker=occupied;
            var feet=pose.Position+Vector3.up*.046f;
            Walker(person,pose,feet,occupied,reset);
            previousFeet=pose.Position;lastHeading=pose.Forward;walkingLast=pose.Moving;
            displayFloor=rise;lastHour=hour;

            lining.transform.SetLocalPositionAndRotation(new Vector3(-halfRun,x<0?rise:0,0),Quaternion.identity);
            secondLift.transform.SetLocalPositionAndRotation(new Vector3(halfRun,x>0?rise:0,0),Quaternion.Euler(0,180,0));
            if(liftOpen!=pose.DoorOpen){
                liftOpen=pose.DoorOpen;
                PassageGates(Clamp01(liftOpen));
            }
            Ambient(hour,feet,occupied);
            linkOrbit=Repeat(linkOrbit+orbit+180,360)-180;
            float tilt=Lerp(31,62,Clamp01(-Cos(linkOrbit*Deg2Rad)*1.5f));
            float dx=Abs(Sin(linkOrbit*Deg2Rad)),dz=Abs(Cos(linkOrbit*Deg2Rad));
            float span=halfRun*2+5;
            float depth=span*dx+5.35f*dz;
            float framed=Max((span*dz+5.35f*dx)/(1.37f*lens.aspect),
                (depth*Sin(tilt*Deg2Rad)+6.63f*Cos(tilt*Deg2Rad))/1.52f);
            // Long campus links track the visitor without making them a
            // speck. Scroll back one step at a time for the complete span.
            float initial=Min(7.15f,framed);
            linkZoom=Clamp(linkZoom*Exp(zoom*.145f),initial/(framed*1.13f),initial/1.88f);
            float half=initial/linkZoom;
            float follow=SmoothStep(0,1,Clamp01((framed-half)/Max(1.5f,framed*.37f)));
            Vector3 center=Vector3.Lerp(new Vector3(0,2.19f,0),feet+Vector3.up*.85f,follow);
            if(half>4.35f)center.y=Lerp(center.y,2.19f,Clamp01((half-4.35f)/2.63f));
            RenderSection(center,Quaternion.Euler(tilt,linkOrbit,0),half);
        }

        void LobbyLift()
        {
            var p=plan.Platform;
            float span=Min(1.55f,plan.Lobby.height-.19f);
            g.Box(p.x,.04f,p.z,1.637f,.038f,span,Cut);
            g.Box(p.x,.062f,p.z,1.55f,.018f,span-.068f,Steel);
            g.Box(p.x,.072f,p.z,1.385f,.012f,span-.198f,Sea);
            for(int s=-1;s<=1;s+=2){
                g.Box(p.x+s*.743f,.083f,p.z,.044f,.014f,span-.16f,Trace);
                g.Box(p.x,.084f,p.z+s*(span*.5f-.069f),1.497f,.014f,.037f,Gold);
                g.Beam(p+new Vector3(s*.247f,.09f,-.098f),
                    p+new Vector3(0,.09f,.104f),.047f,White);
            }
        }
    }
}
