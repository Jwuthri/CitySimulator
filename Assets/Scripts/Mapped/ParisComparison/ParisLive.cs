using System;
using System.Collections;
using UnityEngine;
namespace Haven
{
    internal enum ComparisonModel : byte { Original, Photo, Astra, Luna, Sol, Haiku, Sonnet, Opus }

    public sealed partial class Geo
    {
        internal int ReviewTriangles=>indices.Count/3;
    }
    public sealed partial class HarborView
    {
        internal void ShowVariant(MapFeature part, PhotoFacade fit, int mode){
            var old=part.photo;
            part.reviewModel=(ComparisonModel)mode;
            if(!DisplayPhoto(part,part.reviewModel==ComparisonModel.Photo?fit:null))throw new InvalidOperationException("Photo unavailable");
            if(old==part.photo)region.Invalidate(part.tile);
        }
    }
    public sealed partial class Mayor
    {
        bool reviewActive,reviewClean=false,reviewSource;
        int reviewMode=(int)ComparisonModel.Sol,reviewIndex=2;
        string[] reviewCameras;
        Texture2D reviewPhoto;
        void DrawReview(){
            if(reviewClean)return;
            if(label==null)label=new GUIStyle{clipping=TextClipping.Clip,richText=false};
            scale=Mathf.Min(Screen.width/1420f,Screen.height/830f,2.5f);
            W=Screen.width/scale;H=Screen.height/scale;
            var old=GUI.matrix;
            mouseUI=Event.current.mousePosition/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            hitCount=0;
            if(reviewGroup>=0){DrawReviewGallery();GUI.matrix=old;return;}
            Card(R(24,24,281,85));
            Txt(R(43,35,252,35),"29 avenue Rapp",22,White,true);
            Txt(R(43,70,250,24),"Immeuble Lavirotte   /   Paris 7e",14,Mint);
            Card(R(W-302,24,278,104));
            Txt(R(W-283,34,246,25),"Drag to orbit   /   Scroll to zoom",14,White,true);
            Txt(R(W-283,62,252,22),"H   Hide controls         Esc   Exit",14,Muted);
            if(Button(R(W-287,88,248,29),reviewSource?"Close photo    P":"Reference photo    P",reviewSource))reviewSource=!reviewSource;
            if(reviewSource&&reviewPhoto){
                float h=Mathf.Min(H-285,502),w=h*.75f;
                Card(R(W-46-w,142,w+22,h+70));
                GUI.DrawTexture(R(W-35-w,153,w,h),reviewPhoto);
                Txt(R(W-35-w,h+158,w,18),"Photo by Marc Baronnet, 2007",13,White,true,1);
                Txt(R(W-35-w,h+181,w,16),"Wikimedia Commons   /   CC BY-SA 2.5",12,Muted,false,1);
            }
            Card(R(24,120,281,633));
            Txt(R(43,133,245,21),"Building",14,Muted,true);
            for(int i=0;i<ModelNames.Length;i++){
                if(Button(R(41,164+i*38,247,33),(i+1)+"   "+ModelNames[i],i==reviewMode))reviewMode=i;
            }
            if(reviewMode>=2)Txt(R(41,470,247,30),ReviewPrice(reviewMode)+"   ·   "+ReviewTris(reviewMode),15,Mint,true,1);
            else Txt(R(41,470,247,30),ReviewTris(reviewMode),15,Mint,true,1);
            if(Button(R(41,508,247,37),"Compare models     C"))reviewGroup=0;
            Fill(R(41,562,247,1),Line);
            Txt(R(43,571,245,24),"Camera",14,Muted,true);
            for(int i=2;i<reviewCameras.Length;i++){
                if(Button(R(41+(i-2)%2*127,601+(i-2)/2*38,120,32),reviewCameras[i].Split(' ')[0],reviewIndex==i)){
                    reviewIndex=i;reviewReset=true;
                }
            }
            GUI.matrix=old;
        }
        bool reviewReset;
        IEnumerator ReviewLoop(MapFeature target,PhotoFacade fit,Action<int> pose,Func<string,IEnumerator> shot,bool test){
            reviewActive=true;hideUI=true;
            reviewGroup=test?-1:0;
            int lastMode=-1,lastIndex=-1;
            var aim=Vector3.zero;
            float yaw=0, pitch=0, radius=30, zoom=1;
            bool drag=false;
            for(int frame=0;;frame++){
                if(Input.GetKeyDown(KeyCode.Escape)){Application.Quit();yield break;}
                if(Input.GetKeyDown(KeyCode.C)){reviewGroup=reviewGroup<0?0:-1;reviewClean=false;}
                if(Input.GetKeyDown(KeyCode.H)&&reviewGroup<0)reviewClean=!reviewClean;
                if(Input.GetKeyDown(KeyCode.P)){reviewGroup=-1;reviewClean=false;reviewSource=!reviewSource;}
                for(int k=0;k<ModelNames.Length;k++)if(Input.GetKeyDown(KeyCode.Alpha1+k)){if(reviewGroup>=0)InspectModel(k);else reviewMode=k;}
                if(Input.GetKeyDown(KeyCode.LeftArrow)){if(reviewGroup>=0)reviewGroup=(reviewGroup+ReviewTabs.Length-1)%ReviewTabs.Length;else reviewMode=(reviewMode+ModelNames.Length-1)%ModelNames.Length;}
                if(Input.GetKeyDown(KeyCode.RightArrow)){if(reviewGroup>=0)reviewGroup=(reviewGroup+1)%ReviewTabs.Length;else reviewMode=(reviewMode+1)%ModelNames.Length;}
                if(test){
                    if(frame==28){yield return shot("Viewer");reviewMode=0;}
                    if(frame==52){yield return shot("LiveOriginal");reviewMode=1;}
                    if(frame==76){yield return shot("LiveLocal");reviewMode=2;reviewIndex=5;reviewSource=true;}
                    if(frame==103){yield return shot("LiveRoof");reviewMode=3;}
                    if(frame==130){yield return shot("LiveRoofLuna");reviewMode=4;}
                    if(frame==153){yield return shot("LiveRoofSol");reviewMode=5;}
                    if(frame==176){yield return shot("LiveRoofHaiku");reviewMode=6;}
                    if(frame==199){yield return shot("LiveRoofSonnet");reviewMode=7;}
                    if(frame==222){
                        yield return shot("LiveRoofOpus");
                        for(int group=0;group<ReviewTabs.Length;group++){
                            reviewGroup=group;yield return shot(new[]{"PhotoMethods","OpenAI","Claude","AllModels","Guide"}[group]);
                        }
                        yield break;
                    }
                }
                if(lastMode!=reviewMode){
                    view.ShowVariant(target,fit,reviewMode);
                    lastMode=reviewMode;
                    Debug.Log("ParisQA live "+(reviewMode+1)+"   "+ModelNames[reviewMode]);
                }
                if(lastIndex!=reviewIndex||reviewReset){
                    lastIndex=reviewIndex;reviewReset=false;pose(reviewIndex);
                    aim=focus;radius=distance;yaw=angle;pitch=Mathf.DeltaAngle(0,tilt);zoom=cam.fieldOfView;
                }
                if(reviewGroup>=0){drag=false;yield return null;continue;}
                if(Input.GetMouseButtonDown(0)){
                    var m=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/Mathf.Max(.01f,scale);
                    drag=reviewClean||!(m.x<308&&m.y<755||m.x>W-305&&m.y<130||reviewSource&&m.x>W-446&&m.y<723);
                }
                if(!Input.GetMouseButton(0))drag=false;
                if(drag){
                    yaw+=Input.GetAxis("Mouse X")*2.4f;
                    pitch=Mathf.Clamp(pitch-Input.GetAxis("Mouse Y")*2,-45,85);
                }
                zoom=Mathf.Clamp(zoom*UnityEngine.Mathf.Exp(-.085f*Input.mouseScrollDelta.y),11,95);
                var rotation=Quaternion.Euler(pitch,yaw,0);
                var eye=aim-rotation*Vector3.forward*radius;
                if(eye.y<1.7f){eye.y=1.7f;rotation=Quaternion.LookRotation(aim-eye);}
                cam.transform.SetPositionAndRotation(eye,rotation);cam.fieldOfView=zoom;
                yield return null;
            }
        }
    }
}
