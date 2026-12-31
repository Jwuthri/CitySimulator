using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Measured once on the full resolution part, before district jobs are started.
    // All distances are in unscaled module metres. Heights are relative to this part.
    internal readonly struct SocketSupport
    {
        internal readonly Vector3 normal,wall;
        internal readonly float span,deck,tilt,overlap;
        internal readonly bool flat;
        internal SocketSupport(CityKits.Part part,Vector3 marker,float turn,float size,string kind){
            var face=Lot.SocketNormal(marker,turn);
            var axis=Vector3.Cross(face,Vector3.up);
            var probe=marker+Vector3.up*(kind=="Balcony"?.23f:0);
            bool found=Hit(part,probe,face,out var contact,out var n);
            normal=found?n:face;
            wall=found?marker+face*Vector3.Dot(contact-marker,face):marker;
            float max=Min(2.32f,2.91f-Abs(Vector3.Dot(wall,axis)));
            span=0;
            if(found&&Vector3.Dot(n,face)>.96f&&Vector3.Dot(contact,face)>2.25f){
                foreach(float s in Widths){
                    if(s>max)break;
                    if(!Support(part,contact+axis*s,face)||!Support(part,contact-axis*s,face))break;
                    span=2*s;
                }
            }
            bool hit=Hit(part,marker,Vector3.up,out var roof,out var slope);
            if(kind=="Roof")normal=hit?slope:Vector3.zero;
            deck=hit?roof.y:0;tilt=hit?slope.y:0;
            overlap=hit?deck-marker.y:float.NaN;
            float r=Min(.86f,size*.36f);
            flat=hit&&tilt>.98f&&Abs(overlap)<.45f&&r>0;
            if(flat)for(int i=0;i<4;i++){
                var corner=marker+new Vector3((i&1)==0?r:-r,0,i<2?r:-r);
                if(!Support(part,new Vector3(corner.x,deck,corner.z),Vector3.up)){flat=false;break;}
            }
        }
        static readonly float[] Widths={.46f,.64f,.88f,1.1f,1.35f,1.62f,1.9f,2.2f};
        static bool Support(CityKits.Part part,Vector3 point,Vector3 face)=>
            Hit(part,point,face,out var p,out var n)&&Vector3.Dot(face,n)>.96f&&Abs(Vector3.Dot(p-point,face))<.13f;
        // Intersect the outermost triangle on this line. A closed roof can be
        // over a perfectly usable wall. Test the two directions independently.
        static bool Hit(CityKits.Part part,Vector3 p,Vector3 axis,out Vector3 hit,out Vector3 normal){
            hit=normal=default;
            float best=float.NegativeInfinity;
            var triangles=part.triangles;var vertices=part.vertices;
            var u=axis.y==1?Vector3.right:Vector3.up;var v=Vector3.Cross(axis,u);
            for(int i=0;i<triangles.Length;i+=3){
                var a=vertices[triangles[i]].point;
                var b=vertices[triangles[i+1]].point-a;var c=vertices[triangles[i+2]].point-a;
                float x=Vector3.Dot(p-a,u),y=Vector3.Dot(p-a,v);
                float bx=Vector3.Dot(b,u),by=Vector3.Dot(b,v),cx=Vector3.Dot(c,u),cy=Vector3.Dot(c,v);
                float det=bx*cy-by*cx;
                if(Abs(det)<.00001f)continue;
                float s=(x*cy-y*cx)/det,t=(bx*y-by*x)/det;
                if(s<-.0001f||t<-.0001f||s+t>1.0001f)continue;
                var q=a+s*b+t*c;float d=Vector3.Dot(q,axis);
                if(d<=best)continue;
                best=d;hit=q;normal=Vector3.Cross(b,c).normalized*Sign(det);
            }
            return !float.IsNegativeInfinity(best);
        }
    }
}
