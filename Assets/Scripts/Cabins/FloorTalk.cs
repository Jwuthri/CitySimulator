using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    internal sealed partial class CabinView
    {
        static readonly int BubbleUniform=Shader.PropertyToID("_Bubbles");
        static readonly int BubbleSize=Shader.PropertyToID("_BubbleSize");
        MeshRenderer balloons;
        Mesh balloonMesh;
        Material balloonPaint;
        Vector4[] bubbles;
        int bubbleCount;
        internal int VisibleBubbles=>visible&&balloons!=null&&balloons.enabled?bubbleCount:0;

        float AnimateTalk(in IndoorNeighbor n,float phase)
        {
            if(n.Partner<=0||n.Moving)return 0;
            float rhythm=indoorClock*3.1f+phase;
            return n.Speaking?.042f*Sin(rhythm):.015f+.106f*Max(0,Cos(rhythm*.51f))*Sin(rhythm*2.36f);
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
            if(balloonMesh!=null)Object.Destroy(balloonMesh);
            if(balloonPaint!=null)Object.Destroy(balloonPaint);
        }
    }
}
