using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class HarborView
    {
        // The quay is 1.45 m above sea level. A second clipping plane at
        // paving height lets the street reflect facades even on inland blocks.
        const float PavingPlane=.068f;
        static readonly int StreetImage=Shader.PropertyToID("_StreetMirror");
        static readonly int StreetMatrix=Shader.PropertyToID("_StreetMirrorVP");
        static readonly int StreetWeight=Shader.PropertyToID("_StreetMirrorWeight");
        RenderTexture pavement;
        Matrix4x4 pavementVP;
        Vector3 pavementEye;
        Quaternion pavementTurn;
        float pavementTime=-1,pavementFov,pavementAspect,pavementNight,wetness;
        internal int StreetCaptures {get;private set;}

        void ReflectPaving(float distance,float night,bool inside,Transit traffic){
            Shader.SetGlobalFloat(StreetWeight,0);
            if(inside||skipProfileMirror||!SceneDetail.Reflections(quality)||wetness<=.09f||
               cam.orthographic||cam.cullingMask==0||distance>=133||cam.transform.position.y<=.23f)return;
            var basis=cam.transform;
            float fade=SmoothStep(1,0,InverseLerp(67,133,distance))*SmoothStep(0,1,InverseLerp(.09f,.46f,wetness));
            if(!pavement){
                pavement=new RenderTexture(640,360,16,RenderTextureFormat.ARGB32){
                    name="Street reflection",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            }
            // Reproject between captures. At walking height the acceptable
            // parallax is much smaller than in the overview.
            float travel=Max(.093f,basis.position.y*.037f);
            float budget=traffic?.StreetQuality??1;
            // Low wetness, distant views and partial fades contribute little
            // to the final image. Keep reprojection and the cut test active.
            float weight=SmoothStep(0,1,InverseLerp(.08f,.76f,fade));
            float cadence=(traffic!=null&&distance<53?.067f:.18f)*Lerp(1.85f,1,budget)*Lerp(2.75f,1,weight);
            // Panning can exceed the old position threshold every frame.
            // Cap wet-road captures, but invalidate immediately on cuts.
            float moved=(basis.position-pavementEye).sqrMagnitude;
            float turn=Quaternion.Angle(basis.rotation,pavementTurn);
            bool cut=moved>Max(4,travel*travel*49)||turn>12;
            bool due=Time.unscaledTime-pavementTime>Lerp(.048f,.022f,budget)*Lerp(1.8f,1,weight);
            // Keep rolling traffic current but give the primary view priority.
            // Translation and rotation always invalidate stale projections.
            if(!pavement.IsCreated()||pavementTime<0||Time.unscaledTime-pavementTime>cadence||
               cut||due&&(moved>travel*travel||turn>cam.fieldOfView*.048f)||
               Abs(pavementNight-night)>.009f||cam.aspect!=pavementAspect||cam.fieldOfView!=pavementFov){
                Shader.SetGlobalTexture(StreetImage,Texture2D.blackTexture);
                mirror.CopyFrom(cam);
                mirror.enabled=false;mirror.allowMSAA=false;mirror.depthTextureMode=DepthTextureMode.None;
                mirror.targetTexture=pavement;
                mirror.cullingMask=cam.cullingMask&~((1<<4)|(1<<30));
                mirror.aspect=cam.aspect;
                mirror.farClipPlane=Min(cam.farClipPlane,Max(123,distance+119));
                mirror.fieldOfView=2*Rad2Deg*Atan(1.12f*Tan(cam.fieldOfView*Deg2Rad*.5f));
                mirror.ResetProjectionMatrix();
                var flip=Matrix4x4.Scale(new Vector3(1,-1,1));flip.m13=PavingPlane*2;
                mirror.transform.position=flip.MultiplyPoint3x4(basis.position);
                mirror.worldToCameraMatrix=cam.worldToCameraMatrix*flip;
                mirror.cullingMatrix=mirror.projectionMatrix*mirror.worldToCameraMatrix;
                pavementVP=mirror.projectionMatrix*cam.worldToCameraMatrix;
                var point=mirror.worldToCameraMatrix.MultiplyPoint3x4(Vector3.up*.184f);
                var up=mirror.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
                mirror.projectionMatrix=mirror.CalculateObliqueMatrix(new Vector4(up.x,up.y,up.z,-Vector3.Dot(point,up)));
                bool invert=GL.invertCulling;
                var shadows=sun.shadows;
                try{
                    sun.shadows=LightShadows.None;
                    GL.invertCulling=!invert;
                    traffic?.ReflectStreet(mirror);
                    mirror.Render();
                    StreetCaptures++;
                }finally{
                    GL.invertCulling=invert;
                    sun.shadows=shadows;
                }
                pavementTime=Time.unscaledTime;
                pavementNight=night;pavementEye=basis.position;pavementTurn=basis.rotation;
                pavementFov=cam.fieldOfView;pavementAspect=cam.aspect;
            }
            Shader.SetGlobalTexture(StreetImage,pavement);
            Shader.SetGlobalMatrix(StreetMatrix,pavementVP);
            Shader.SetGlobalFloat(StreetWeight,fade);
        }

        void ReleaseStreetMirror(){
            if(!pavement)return;
            if(Shader.GetGlobalTexture(StreetImage)==pavement){
                Shader.SetGlobalFloat(StreetWeight,0);
                Shader.SetGlobalTexture(StreetImage,Texture2D.blackTexture);
            }
            pavement.Release();Object.Destroy(pavement);
        }
    }
}
