using UnityEngine;
using UnityEngine.Rendering;
namespace Haven
{
    public sealed partial class Transit
    {
        // One instanced ground pass. No additional light, depth or reflection camera.
        readonly Matrix4x4[] contacts=new Matrix4x4[384];
        Material contactInk;
        Mesh contactQuad;
        int contactCount,sprayCount;
        Material sprayInk;
        readonly Matrix4x4[] spray=new Matrix4x4[96];
        void TireMist(in StreetActor a,float sq){
            if(Mathf.Max(Film,Snow)<.16f||a.Kind!=StreetKind.Driver||sq>72*72||a.Speed<2||
               a.Position.y<-.1f||sprayCount+2>spray.Length||Cutaway>=0)return;
            // Powder lifts closer to the wheel than a fan of standing water.
            float strength=Mathf.Max(Film,.55f*Snow)*Mathf.InverseLerp(2,11,a.Speed);
            if(strength<.04f)return;
            var f=a.Forward;
            var right=new Vector3(f.z,0,-f.x);
            var rear=a.Position-f*(a.Model>=6?2.5f:1.67f);
            var rot=Quaternion.LookRotation(f);
            for(int i=-1;i<=1;i+=2){
                var at=rear+right*(i*.78f)-f*(.41f+strength);
                spray[sprayCount++]=Matrix4x4.TRS(at,rot,new Vector3(.14f+.35f*strength,strength,.48f+strength));
            }
        }
        void Contact(in StreetActor a,in Matrix4x4 basis,float sq){
            TireMist(a,sq);
            if(sq>145*145||contactCount>=contacts.Length||a.Position.y<-.05f||a.Position.y>.47f||
               !a.Person&&!a.Vehicle||a.AtEntrance)return;
            float fade=Mathf.Clamp01((21025-sq)/13500);
            float w=(a.Person?.45f:1.47f)*fade;
            float d=(a.Bicycle?1.14f:a.Person?.42f:a.Model>=6?3.48f:2.95f)*fade;
            var m=basis;
            m.m00*=w;m.m20*=w;m.m02*=d;m.m22*=d;
            m.m13=Mathf.Max(.102f,a.Position.y+.021f);
            contacts[contactCount++]=m;
        }
        // Reuse the pedestrian ground pass for outdoor furniture. Furniture
        // sits in pairs of soft footprints under the legs, never on a roof.
        void FurnitureFeet(Vector3 basePoint,Quaternion rotation,float spacing,float depth){
            if(contactCount+2>contacts.Length||basePoint.y<-.05f||basePoint.y>.37f||Cutaway>=0)return;
            float sq=(basePoint-eye).sqrMagnitude;
            float fade=Mathf.InverseLerp(42*42,24*24,sq);
            if(fade<=0)return;
            var delta=rotation*Vector3.right*spacing;
            basePoint.y=Mathf.Max(.099f,basePoint.y+.017f);
            var scale=new Vector3(.44f*fade,1,depth*fade);
            contacts[contactCount++]=Matrix4x4.TRS(basePoint-delta,rotation,scale);
            contacts[contactCount++]=Matrix4x4.TRS(basePoint+delta,rotation,scale);
        }
        void DrawContacts(Camera camera){
            if(contactCount==0||!SystemInfo.supportsInstancing)return;
            if(!contactInk){
                contactInk=new Material(Resources.Load<Shader>("ContactShade")){enableInstancing=true};
                contactQuad=new Mesh{name="Street contacts",vertices=new[]{new Vector3(-1,0,-1),new Vector3(1,0,-1),
                    new Vector3(1,0,1),new Vector3(-1,0,1)},triangles=new[]{0,2,1,0,3,2}};
            }
            var draw=new RenderParams(contactInk){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            Graphics.RenderMeshInstanced(draw,contactQuad,0,contacts,contactCount);
            if(sprayCount>0){
                if(!sprayInk)sprayInk=new Material(Resources.Load<Shader>("TireMist")){enableInstancing=true};
                draw.material=sprayInk;
                Graphics.RenderMeshInstanced(draw,contactQuad,0,spray,sprayCount);
            }
        }
    }
}
