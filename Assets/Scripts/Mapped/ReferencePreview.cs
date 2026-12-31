using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Playable photo preview. Importing a reference alone stays offline.
        // Only the explicit -studioGenerateSol switch authorizes a live request.
        IEnumerator ReferencePreview(){
            var args=Environment.GetCommandLineArgs();
            string Option(string name){
                int i=Array.IndexOf(args,name);
                return i>=0&&i+1<args.Length?args[i+1]:null;
            }
            string source=Option("-studioReference"),replay=Option("-studioReplay");
            bool capture=Array.IndexOf(args,"-studioProof")>=0;
            if(!File.Exists(source)||new FileInfo(source).Length>16*1024*1024){
                Debug.LogWarning("Studio reference missing or larger than 16 MB");yield break;
            }
            if(int.TryParse(Option("-studioWall"),out var face)&&(uint)face<PhotoFacade.Faces(photoPart))studioFace=face;
            var corners=Option("-studioCrop")?.Split(',');
            SetPhotoSource(File.ReadAllBytes(source),true);
            if(!photoSource)yield break;
            if(corners!=null){
                if(corners.Length!=8)yield break;
                for(int j=0;j<8;j++){
                    if(!float.TryParse(corners[j],NumberStyles.Float,CultureInfo.InvariantCulture,out float v)||
                       !(v>=0&&v<=1))yield break;
                    facadeCorners[j/2][j%2]=v;
                }
            }
            if(!FitPhoto(photoSource))yield break;
            var draft=photoDraft;
            FramePhoto();
            // A lower angle keeps the projected balconies clear of the sills.
            goalTilt=10;focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;
            PlaceCamera();
            var folder=Path.GetDirectoryName(Application.consoleLogPath);
            void Shot(string file){
                var pic=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                try{
                    CaptureFrame(pic);pic.Apply();
                    File.WriteAllBytes(Path.Combine(folder,file+".png"),pic.EncodeToPNG());
                }finally{Destroy(pic);}
            }
            for(int j=0;j<20;j++)yield return null;
            yield return new WaitForEndOfFrame();
            if(photoDraft!=draft)yield break;
            Debug.Log($"Studio fit wall {draft.face}, width {PhotoFacade.Width(photoPart,draft.face)} m, height {photoPart.height} m");
            if(capture){
                Shot("ReferenceLocal");
                File.WriteAllBytes(Path.Combine(folder,"ReferenceCrop.jpg"),Convert.FromBase64String(draft.jpeg));
            }
            if(replay!=null){
                if(!File.Exists(replay)||new FileInfo(replay).Length>524288)yield break;
                var plan=JsonUtility.FromJson<FacadePlan>(File.ReadAllText(replay));
                if(plan?.Valid()!=true)yield break;
                SelectMethod(PhotoMethod.Sol);
                photoRequest=Task.FromResult(plan);
            }else if(Array.IndexOf(args,"-studioGenerateSol")>=0){
                SelectMethod(PhotoMethod.Sol);
                RequestDesign();
                if(photoRequest==null){Debug.LogWarning("Studio request did not start. Check the session key.");yield break;}
                Debug.Log("Studio Sol request started");
            }else yield break;
            while(photoDraft==draft&&photoMethod==PhotoMethod.Sol&&photoRequest!=null)yield return null;
            if(photoDraft!=draft||photoMethod!=PhotoMethod.Sol)yield break;
            var result=SelectedPhoto;
            if(result==null){Debug.LogWarning("Studio preview unavailable. "+photoStatus);yield break;}
            Debug.Log($"Studio Sol preview on {LotTitle(selected)}, {result.plan.parts.Length} parts, {result.plan.material}, {result.plan.roof}");
            if(Array.IndexOf(args,"-studioMansard")>=0&&PhotoFacade.CanPitch(photoPart)){
                result.mansard=true;result.roof=2;RefreshCraft();
            }
            if(!capture)yield break;
            File.WriteAllText(Path.Combine(folder,"ReferencePlan.json"),JsonUtility.ToJson(result.plan,true));
            for(int j=0;j<25;j++)yield return null;
            yield return new WaitForEndOfFrame();
            if(SelectedPhoto!=result)yield break;
            Shot("ReferenceSol");
            if(Array.IndexOf(args,"-studioStreetAngle")<0)yield break;
            float savedLight=clock;
            bool controls=hideUI;
            var originalFocus=goal;
            var heading=goalAngle;
            float initialDistance=goalDistance;
            Debug.Log($"Studio viewing angle {heading}, distance {initialDistance}");
            try{
                hideUI=true;
                goalAngle=angle=heading-3;goalTilt=tilt=13;
                goalDistance=distance=initialDistance*.835f;
                focus=goal=originalFocus;PlaceCamera();
                for(int pass=0;pass<3;pass++){
                    clock=pass==0?15.8f:pass==1?18.25f:savedLight;
                    for(int j=0;j<14;j++)yield return null;
                    yield return new WaitForEndOfFrame();
                    if(SelectedPhoto!=result)yield break;
                    Shot(pass==0?"StreetAngle":pass==1?"Evening":"Morning");
                }
            }finally{
                clock=savedLight;hideUI=controls;
                if(SelectedPhoto==result){
                    // Leave the preview on the sunlit side without advancing the simulation.
                    if(Array.IndexOf(args,"-studioAfternoon")>=0)clock=15.8f;
                    goalAngle=heading;goalTilt=12;goalDistance=initialDistance;
                    goal=originalFocus+Quaternion.Euler(0,goalAngle,0)*Vector3.right*3.1f;
                }
            }
            for(int j=0;j<65&&SelectedPhoto==result;j++)yield return null;
            yield return new WaitForEndOfFrame();
            if(SelectedPhoto==result)Shot("Studio");
        }
    }
}
