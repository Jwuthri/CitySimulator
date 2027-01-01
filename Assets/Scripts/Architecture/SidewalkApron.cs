using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Front vertices are shared by adjacent pieces of the strip. Clip
        // its ends against the side boundaries instead of extending a box
        // along the overall parcel yaw, which leaves wedges on inside bends.
        // The free-lot triangulation is absent on arc strips. Use the
        // surveyed ring directly for both types, including concave corners.
        internal static bool InApron(CurveParcel p,Vector3 q){
            bool inside=false;
            var a=p.Point(p.ring.Length-1);
            for(int i=0;i<p.ring.Length;i++){
                var b=p.Point(i);
                if((a.z>q.z)!=(b.z>q.z)&&q.x<(b.x-a.x)*(q.z-a.z)/(b.z-a.z)+a.x)inside=!inside;
                a=b;
            }
            return inside;
        }
        internal static Vector3 WalkJoint(CurveParcel p,int i,float width){
            int n=p.ring.Length;
            var point=p.Point(i);
            var u=(point-p.Point((i+n-1)%n)).normalized;
            var v=(p.Point((i+1)%n)-point).normalized;
            var tangent=(u+v).normalized;
            var normal=new Vector3(-tangent.z,0,tangent.x);
            if(p.free?p.winding<0:Vector3.Dot(p.fit.Center-point,normal)<0)normal=-normal;
            var inset=normal*(width/Max(.65f,Vector3.Dot(tangent,v)));
            for(int j=0;j<4;j++){
                if(InApron(p,point+inset))return point+inset;
                inset*=.5f;
            }
            return point;
        }

        void WalkApron(CurveParcel p,BlockEnvelope block){
            float width=Min(.76f,p.fit.Depth*.13f);
            var slab=C(0xcac5b5);
            var lip=C(0xeee2c9);
            var prev=WalkJoint(p,0,width);
            var lift=Vector3.up*.066f;
            var facing=Quaternion.Euler(0,p.fit.yaw+(block?.doorAngle??0),0)*Vector3.back;
            var door=p.fit.Center+Quaternion.Euler(0,p.fit.yaw,0)*
                V(block?.doorX??0,0,block?.doorZ??0);
            float nearest=20;
            Vector3 join=default;
            for(int i=0;i<p.Last;i++){
                var a=p.Point(i);var b=p.Point(i+1);
                var next=WalkJoint(p,i+1,width);
                var mid=(a+b+next+prev)*.25f;
                if(InApron(p,mid)){
                    var left=Vector3.Lerp(a,prev,.12f);var right=Vector3.Lerp(b,next,.12f);
                    if(Vector3.Cross(b-a,mid-a).y>0){
                        g.Quad(a+lift,b+lift,right+lift,left+lift,lip);
                        g.Quad(left+lift,right+lift,next+lift,prev+lift,slab);
                    }else{
                        g.Quad(a+lift,left+lift,right+lift,b+lift,lip);
                        g.Quad(left+lift,prev+lift,next+lift,right+lift,slab);
                    }
                }
                if(block!=null){
                    var edge=next-prev;
                    var right=new Vector3(facing.z,0,-facing.x);
                    float denom=Vector3.Dot(edge,right);
                    if(Abs(denom)>.001f){
                        float t=Vector3.Dot(door-prev,right)/denom;
                        var meet=prev+edge*t;
                        float length=Vector3.Dot(meet-door,facing);
                        if(t>=0&&t<=1&&length>.1f&&length<nearest){nearest=length;join=meet;}
                    }
                }
                prev=next;
            }
            if(block==null||nearest>=20)return;
            var half=new Vector3(facing.z,0,-facing.x)*.78f;
            if(!InApron(p,join+half)||!InApron(p,join-half)||!InApron(p,(door+join)*.5f))return;
            g.Quad(door-half+lift,join-half+lift,join+half+lift,door+half+lift,slab);
        }
    }
}
