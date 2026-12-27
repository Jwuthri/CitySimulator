using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    internal sealed partial class CabinView
    {
        // One extra standing mesh per outfit, shared by everyone conversing.
        // UV0 encodes shoulder, elbow and neck influences for the cutaway pass.
        // The original street meshes stay immutable, including the walking frames.
        Mesh[] talking;
        MaterialPropertyBlock gestures;
        static readonly int PoseUniform=Shader.PropertyToID("_Conversation");
        static readonly int BubbleUniform=Shader.PropertyToID("_Bubbles");
        static readonly int BubbleSize=Shader.PropertyToID("_BubbleSize");
        MeshRenderer balloons;
        Mesh balloonMesh;
        Material balloonPaint;
        Vector4[] bubbles;
        int bubbleCount;
        internal int VisibleBubbles=>visible&&balloons!=null&&balloons.enabled?bubbleCount:0;

        Mesh ConversationModel(int style)
        {
            if(talking==null){
                talking=new Mesh[8];
                gestures=new MaterialPropertyBlock();
            }
            if(talking[style]!=null)return talking[style];
            g.Clear();
            StreetPeople.Build(g,style,StreetPeople.Standing);
            var mesh=g.Bake();
            var points=mesh.vertices;
            var weights=new Vector3[points.Length];
            float invHeight=1/Height[style];
            int arm=0;
            // StreetPeople emits each disconnected sleeve as one run of faces
            // from fingertips up to the shoulder. Follow the runs, so sleeves
            // can overlap the jacket without also pulling its front panels.
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                float y=p.y*invHeight;
                if(arm!=0&&(p.x*arm<0||y>1.34f))arm=0;
                if(Abs(y-.624f)<.0001f&&Abs(p.x)>.14f)arm=p.x>0?1:-1;
                if(arm!=0)
                    weights[i]=new Vector3(arm*(1-InverseLerp(1.25f,1.325f,y)),
                        1-InverseLerp(.923f,1.079f,y),0);
                else if(y>1.37f)
                    weights[i]=new Vector3(0,0,InverseLerp(1.37f,1.425f,y));
            }
            mesh.SetUVs(0,weights);
            mesh.bounds=new Bounds(new Vector3(0,.92f,.12f),new Vector3(1.58f,2,1.52f));
            mesh.name="Conversation pose";
            mesh.UploadMeshData(true);
            talking[style]=mesh;
            return mesh;
        }

        float AnimateTalk(ref IndoorModelSlot slot,in IndoorNeighbor n,int style,uint seed,float phase)
        {
            if(n.Partner<=0||n.Moving){
                if(slot.talking){
                    slot.actor.SetPropertyBlock(null);
                    slot.talking=false;
                }
                return 0;
            }
            float rhythm=indoorClock*3.1f+phase;
            float gesture=n.Speaking?Clamp01(n.Gesture):0;
            float strong=.055f+gesture*(.89f+.11f*Sin(rhythm*1.9f));
            float weak=.045f+.21f*gesture*(.63f+.37f*Sin(rhythm-.6f));
            bool left=(seed&16)!=0;
            // Listener gives a short, double nod. Speakers keep their gaze
            // near their partner while gesturing with their dominant arm.
            float nod=n.Speaking?.042f*Sin(rhythm):.015f+.106f*Max(0,Cos(rhythm*.51f))*Sin(rhythm*2.36f);
            gestures.SetVector(PoseUniform,new Vector4(left?strong:weak,left?weak:strong,nod,Height[style]));
            slot.actor.SetPropertyBlock(gestures);
            slot.talking=true;
            return nod;
        }

        void NewBalloons()
        {
            bubbles=new Vector4[PeopleLimit/2];
            var shader=Resources.Load<Shader>("Speech");
            if(shader==null||!shader.isSupported)return;
            balloonPaint=new Material(shader);
            g.Clear();
            for(int i=0;i<bubbles.Length;i++){
                g.Quad(new Vector3(-1,i,-1),new Vector3(-1,i,1),
                       new Vector3(1,i,1),new Vector3(1,i,-1),White);
            }
            balloonMesh=g.Bake();
            balloonMesh.bounds=new Bounds(Vector3.zero,Vector3.one*360);
            balloonMesh.UploadMeshData(true);
            balloons=Part("Speaking residents",balloonMesh);
            balloons.sharedMaterial=balloonPaint;
        }

        // Orthographic camera space. Keep the same readable dot size on
        // large plans and cap it on close-ups. Never cover another bubble.
        void AddBubble(Vector3 view,float rise,float half,float width,float phase)
        {
            if(bubbles==null)NewBalloons();
            if(balloons==null||bubbleCount==bubbles.Length)return;
            float u=half*lens.aspect;
            float x=view.x;
            float y=view.y+rise+width*(.423f+.028f*Sin(phase));
            if(Abs(x)+width*.52f>=u||y+width*.33f>=half||y< -half+width*.4f)return;
            for(int i=0;i<bubbleCount;i++){
                var other=bubbles[i];
                if(Abs(other.x-x)<width&&Abs(other.y-y)<width*.65f)return;
            }
            bubbles[bubbleCount++]=new Vector4(x,y,view.z-1.64f,phase);
        }

        void PaintBalloons(Vector3 eye,Quaternion rotation,float width)
        {
            if(balloons==null)return;
            balloons.enabled=bubbleCount>0;
            if(bubbleCount==0)return;
            for(int i=bubbleCount;i<bubbles.Length;i++)bubbles[i]=default;
            balloons.transform.SetLocalPositionAndRotation(eye+rotation*(Vector3.forward*150),rotation);
            balloonPaint.SetVectorArray(BubbleUniform,bubbles);
            balloonPaint.SetFloat(BubbleSize,width);
        }

        void DisposeTalk()
        {
            if(talking!=null)foreach(var m in talking)if(m!=null)Object.Destroy(m);
            if(balloonMesh!=null)Object.Destroy(balloonMesh);
            if(balloonPaint!=null)Object.Destroy(balloonPaint);
        }
    }
}
