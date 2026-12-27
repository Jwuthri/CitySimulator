using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // In a batch player the system framebuffer can be absent. Submit
        // one complete city render per simulated frame when profiling.
        RenderTexture replayTarget;
        void BeginReplayCamera(){
            var args=System.Environment.GetCommandLineArgs();
            int samples=ScaleTarget!=0||System.Array.IndexOf(args,"-havenStress")>=0?2:4;
            replayTarget=new RenderTexture(1600,960,24){antiAliasing=samples,name="Camera replay"};
            cam.enabled=false;
            cam.targetTexture=replayTarget;
            Debug.Log($"Replay camera 1600x960, {samples}x MSAA, explicit render each frame");
        }
        void EndReplayCamera(){
            if(!replayTarget)return;
            if(cam)cam.targetTexture=null;
            replayTarget.Release();Destroy(replayTarget);
        }
        // QA stills normally include the window UI. In batch mode render
        // the scene directly at the requested resolution, without GUI.
        void CaptureFrame(Texture2D image){
            var old=RenderTexture.active;
            var prior=cam.targetTexture;
            RenderTexture scratch=null;
            try{
                if(Application.isBatchMode){
                    scratch=RenderTexture.GetTemporary(image.width,image.height,24,RenderTextureFormat.ARGB32);
                    cam.targetTexture=scratch;
                    cam.Render();
                    RenderTexture.active=scratch;
                }
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
            }finally{
                if(scratch){
                    cam.targetTexture=prior;
                    RenderTexture.active=old;
                    RenderTexture.ReleaseTemporary(scratch);
                }
            }
        }
    }
}
