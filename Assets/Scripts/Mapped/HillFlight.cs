using System;
using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool hillStreetCamera;
        IEnumerator HillFlight(){
            var args=Environment.GetCommandLineArgs();
            int id=int.Parse(args[Array.IndexOf(args,"-hillsQA")+1]);
            bool live=liveParis!=null;
            if(!live){yield return LaunchRegion(id);rate=0;noticeEnd=0;}
            else{
                var s=liveParis;
                LiveHome();s.tab=0;s.collapsed=true;s.daylight=true;
                s.history.Seek(s.data.now-(s.data.local.TimeOfDay.TotalSeconds+43200)%86400,s.data.now);
            }
            hideUI=true;
            yield return null;
            var r=RealRegion.Current;
            if(r?.world!=id){Debug.LogError("Hill QA wrong city");Application.Quit(1);yield break;}
            if(Array.IndexOf(args,"-wheelQA")>=0){yield return WheelFlight(r,live);yield break;}
            var data=CityGrade.Load(System.IO.Path.Combine(Application.streamingAssetsPath,"Regions"),id);
            // Same focus in the flat reference and both modes. Prefer long, wide streets.
            var center=id switch{
                5=>new Vector2(4960,6660),6=>new Vector2(4110,5570),7=>new Vector2(4500,5780),
                8=>new Vector2(4520,4830),9=>new Vector2(2240,4130),10=>new Vector2(3280,6400),
                _=>new Vector2(3760,3640)};
            float best=-1,yaw=0;
            Vector3 at=r.focal;
            foreach(var span in MappedStreets.For(r).spans){
                if(span.path||span.layer!=0||span.half<2.8f||span.length<11||span.underpass)continue;
                var p=(span.origin+span.end)*.5f;
                float d=(new Vector2(p.x,p.z)-center).magnitude;
                float rise=CityGrade.Sample(data,p+span.dir*36)-CityGrade.Sample(data,p-span.dir*36);
                float score=Min(12,Abs(rise))*Min(span.length/19,1)*Min(span.half/4,1)/(1+d/500);
                if(score<=best)continue;
                at=p;best=score;yaw=Atan2(span.dir.x,span.dir.z)*Rad2Deg+(rise>0?0:180);
            }
            at.y=0;
            LiveLook(at,98,yaw-16,28);
            for(int j=0;j<42;j++)yield return null;
            yield return LiveShot("hill");
            var hit=CityGrade.Ground(cam.ViewportPointToRay(new Vector3(.5f,.5f)));
            Debug.Log($"Hill QA id={id} live={live} focus={at} datum={CityGrade.Datum:F2} pitch={tilt} groundError={(hit-at).magnitude:F3} samples={r.grade?.Length}");
            float oldFov=cam.fieldOfView;
            var oldFoot=foot;
            var axis=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            float localRise=CityGrade.Sample(data,at+axis*8)-CityGrade.Sample(data,at-axis*8);
            foot=at;foot.y=.1f;walkYaw=yaw;walkPitch=Clamp(-Atan(localRise/16)*Rad2Deg+2,-14,10);
            hillStreetCamera=true;
            SetWalkEye();
            yield return LiveShot("street");
            walkYaw+=180;walkPitch=4-walkPitch;SetWalkEye();
            yield return LiveShot("downhill");
            hillStreetCamera=false;foot=oldFoot;cam.fieldOfView=oldFov;
            Debug.Log($"Hill street grade={localRise*6.25f:F2}% stairChunks={r.stairs.Count}");
            if(data.Length!=2097152||(hit-at).magnitude>.3f)Debug.LogError("Hill QA ground projection failed");
            LiveLook(at,id==11?1300:660,yaw+27,id==11?43:25);
            yield return LiveShot("skyline");
            Debug.Log("Hill QA complete");
            Application.Quit();
        }
    }
}
