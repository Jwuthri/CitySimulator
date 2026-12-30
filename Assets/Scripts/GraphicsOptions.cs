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
        static float Range(int row)=>Level(row) switch{0=>.54f,2=>1.28f,_=>1f};
        internal static float Shadows=>Range(0);
        internal static float Trees=>Range(1);
        internal static float Facades=>Range(2);
        internal static bool Reflections(bool high)=>Level(3)==2||Level(3)==1&&high;
        internal static float Crowds=>Range(4);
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
        static readonly string[] detailNames={"Shadow reach","Tree detail","Façade distance","Water reflections","Moving crowds"};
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
            Txt(R(x,y+14,342,36),"Graphics   /   "+(quick?"Fast":"High"),21,White,true);
            if(Sym(R(x+368,y+14,36,36),24,"Revert and close")){FinishGraphics(false);return;}
            Txt(R(x,y+57,398,24),"The city is paused. Changes affect rendering only.",14,Muted);
            for(int i=0;i<5;i++){
                float top=y+93+i*46;
                Txt(R(x,top,161,36),detailNames[i],14,Pearl,true);
                for(int j=0;j<3;j++)
                    if(LotTab(R(x+162+j*81,top,78,34),(i==3?mirrors:ranges)[j],SceneDetail.Level(i)==j))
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
