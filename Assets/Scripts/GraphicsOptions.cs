using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The packed preference belongs to the local player, never to a city save.
    internal static class SceneDetail
    {
        internal const string Key="Tidehaven.SceneDetail.1";
        internal const int Default=0b01_01_01_01_01;
        internal static int value=Default;
        internal static int Level(int row)=>Min(2,(value>>(row*2))&3);
        internal static bool LensPressure(bool compact,float dt,ref int over,ref int under){
            // Do not change quality on the first slow frame of a camera cut.
            // Re-enable detail only after sustained headroom.
            over=dt>.0115f?Min(24,over+1):Max(0,over-2);
            under=dt<.0092f?Min(96,under+1):Max(0,under-3);
            return compact?under<96:over>=24;
        }
        static float Range(int row)=>Level(row) switch{0=>.54f,2=>1.28f,_=>1f};
        internal static float Shadows=>Range(0);
        internal static float Trees=>Range(1);
        internal static float Facades=>Range(2);
        internal static bool Reflections(bool high)=>Level(3)==2||Level(3)==1&&high;
        internal static float Crowds=>Range(4);
        internal static int Lens=>Level(5);
        internal static float Exposure=>Level(6) switch{1=>-.29f,2=>.29f,_=>0};
    }

    public sealed partial class HarborView
    {
        internal void RefreshDetail(){pending=true;lastMirror=-1;}
    }

    public sealed partial class Mayor
    {
        int previousGraphics;
        bool restoreCounter,streetSample;
        Vector3 sampleFocus;
        float sampleAngle,sampleTilt,sampleDistance;
        string baselineTime,streetIssue;
        static readonly string[] detailNames={"Shadow reach","Tree detail","Façade distance","Water reflections","Moving crowds","Depth of field","Exposure"};
        static readonly string[] lensNames={"Off","Street","Macro"},exposures={"Neutral","−0.3","+0.3"};
        // Use the current orbit target as the focal plane. Foot-level views
        // use a pedestrian distance instead of the orbit camera's radius.
        float subjectDepth=5,focusTarget=5,focusSampleAt;
        static readonly int sunShafts=Shader.PropertyToID("_StreetSun");
        int expensiveFrames,spareFrames;
        bool compactLens;
        float movingLens;
        void SetLens(bool steady,bool moving){
            float focusDepth=onFoot?5:Max(2,Vector3.Dot(focus-cam.transform.position,cam.transform.forward));
            float slope=2*Tan(cam.fieldOfView*Deg2Rad*.5f);
            float budget=traffic?.StreetQuality??1;
            // Count the actual render target, including off-screen captures.
            // Keep native resolution and the full close-up contact filter.
            if(cinematic&&!quick){
                float pixels=(float)cam.pixelWidth*cam.pixelHeight;
                compactLens=SceneDetail.LensPressure(compactLens,Time.unscaledDeltaTime,ref expensiveFrames,ref spareFrames);
                float cap=Lerp(1f,.806f,InverseLerp(3840000,8294400,pixels));
                if(compactLens)cap=Min(pixels>=3500000?.764f:.806f,cap);
                // Ease back after a pan instead of alternating between lens
                // kernels on immediately adjacent frames at the ends of a turn.
                movingLens=moving?1:MoveTowards(movingLens,0,Time.unscaledDeltaTime*3);
                float motionCap=Lerp(.806f,.705f,InverseLerp(3840000,8294400,pixels));
                budget=Min(budget,Lerp(cap,Min(cap,motionCap),movingLens));
            }
            // Sample the visible street index, never the entire population.
            // Reuse the orbit target outside the first-person camera.
            if(steady&&onFoot&&cinematic&&!quick&&SceneDetail.Lens>0&&traffic!=null){
                if(Time.unscaledTime>=focusSampleAt){
                    var ray=new Ray(cam.transform.position,cam.transform.forward);
                    focusTarget=traffic.Street.Pick(ray,out var actor,out float range)&&
                        (actor.Person||actor.Vehicle)&&range<14?
                        Clamp(Vector3.Dot(actor.Center-ray.origin,ray.direction),1.1f,14):5;
                    focusSampleAt=Time.unscaledTime+.104f;
                }
                subjectDepth=Lerp(subjectDepth,focusTarget,1-Exp(-8*Time.unscaledDeltaTime));
                focusDepth=subjectDepth;
            }else{focusSampleAt=0;subjectDepth=5;}
            // Project the actual sun once. Reject high, obscured and
            // behind-camera light before processing the depth buffer.
            var shaft=Vector4.zero;
            if(steady&&cinematic&&!quick&&budget>.75f&&!cam.orthographic){
                Vector3 sun=Shader.GetGlobalVector("_HarborSun");
                var light=cam.transform.InverseTransformDirection(sun);
                if(light.z>.52f&&sun.y>.01f&&sun.y<.58f){
                    float gain=SmoothStep(0,1,InverseLerp(.01f,.12f,sun.y))*InverseLerp(.58f,.18f,sun.y);
                    shaft=new Vector4(.5f+light.x/(cam.aspect*slope*light.z),.5f+light.y/(slope*light.z),
                        gain*InverseLerp(.75f,.95f,budget),cam.aspect);
                }
            }
            Shader.SetGlobalVector(sunShafts,shaft);
            Shader.SetGlobalVector("_Lens",new Vector4(focusDepth,steady&&!quick?SceneDetail.Lens:0,
                SceneDetail.Exposure,budget));
            Shader.SetGlobalVector("_FrustumScale",new Vector4(cam.aspect*slope,slope,Grid.SeaLevel,SceneDetail.Level(3)==0?0:1));
            var up=cam.transform.InverseTransformDirection(Vector3.up);
            Shader.SetGlobalVector("_CityVertical",new Vector4(up.x,up.y,up.z,cam.transform.position.y));
        }
        static readonly string[] ranges={"Short","Normal","Long"},mirrors={"Off","Auto","On"};
        void OpenGraphics(){
            previousGraphics=SceneDetail.value;
            sampleFocus=focus;sampleAngle=angle;sampleTilt=tilt;sampleDistance=distance;
            restoreCounter=performanceVisible;streetSample=false;streetIssue=null;
            Open(Panel.GraphicsOptions);StartCounting();baselineTime=null;
        }
        void SetGraphics(int value){
            SceneDetail.value=value;view.RefreshDetail();
            frameText=null;StartCounting();
        }
        void SampleStreet(bool street){
            streetIssue=null;
            if(street){
                if(!WalkLanding(sampleFocus,out var footAt,out var yaw)){streetIssue="Move closer to a street first.";return;}
                focus=footAt+Vector3.up*1.45f;distance=33;angle=yaw;tilt=26;
            }else{focus=sampleFocus;angle=sampleAngle;tilt=sampleTilt;distance=sampleDistance;}
            streetSample=street;PlaceCamera();baselineTime=null;StartCounting();
        }
        void FinishGraphics(bool apply){
            if(!apply)SetGraphics(previousGraphics);
            else if(!diagnostic){PlayerPrefs.SetInt(SceneDetail.Key,SceneDetail.value);PlayerPrefs.Save();}
            if(streetSample)SampleStreet(false);
            performanceVisible=restoreCounter;Open(Panel.City);citySettings=true;
        }
        void GraphicsSheet(){
            float x=W-469,y=(H-558)/2;
            Card(R(x,y,446,558),18);x+=21;
            Txt(R(x,y+14,342,36),"Graphics   /   "+(quick?"Fast":cinematic?"Cinematic":"High"),21,White,true);
            if(Sym(R(x+368,y+14,36,36),24,"Revert and close")){FinishGraphics(false);return;}
            Txt(R(x,y+57,398,24),"The city is paused. Changes affect rendering only.",14,Muted);
            for(int i=0;i<detailNames.Length;i++){
                float top=y+79+i*36;
                var choices=i==3?mirrors:i==5?lensNames:i==6?exposures:ranges;
                Txt(R(x,top,161,32),detailNames[i],14,Pearl,true);
                for(int j=0;j<3;j++)
                    if(LotTab(R(x+162+j*81,top,78,31),choices[j],SceneDetail.Level(i)==j))
                        SetGraphics((SceneDetail.value&~(3<<(2*i)))|(j<<(2*i)));
            }
            Fill(R(x,y+333,404,1),Line);
            Txt(R(x,y+343,250,26),"FRAME TIME    /    FIXED VIEW",12,Mint,true);
            if(Button(R(x+246,y+340,157,35),streetSample?"Original view":"Street view"))SampleStreet(!streetSample);
            Txt(R(x,y+376,401,30),historyCount<12?"Measuring…":frameText,17,White,true);
            Txt(R(x,y+408,401,24),streetIssue??(baselineTime==null?"Pin a reading, then change one setting.":"Pinned   "+baselineTime),13,Muted);
            if(Button(R(x,y+445,191,34),"Pin reading")&&historyCount>=12)baselineTime=frameText;
            if(Button(R(x+208,y+445,196,34),"Reset defaults"))SetGraphics(SceneDetail.Default);
            if(Button(R(x,y+494,191,42),"Revert"))FinishGraphics(false);
            if(PrimaryButton(R(x+204,y+494,200,42),"Keep settings"))FinishGraphics(true);
        }
    }
}
