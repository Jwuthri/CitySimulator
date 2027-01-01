using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        internal StreetVision.Focus streetFocus;
    }

    internal static partial class StreetVision
    {
        // A district's measured detail set changes less often than the camera.
        // Sample one immutable pose for the entire mesh, including worker jobs.
        internal sealed class Focus
        {
            readonly Vector3 eye;
            internal Focus(Vector3 p){eye=p;}
            internal bool Current(Vector3 p)=>(p-eye).sqrMagnitude<38*38||(eye.y>150&&p.y>150);
            internal bool Affects(float x,float z,float half){
                float u=Max(0,Abs(x-eye.x)-half-44),v=Max(0,Abs(z-eye.z)-half-44);
                return u*u+v*v+eye.y*eye.y<115*115;
            }
            // Keep the same surveyed windows as the camera recedes, but drop
            // shutter slats, balcony scrolls, hardware and separate plant leaves.
            internal bool Fine(Vector3 a,Vector3 b){
                Vector3 d=b-a,delta=eye-a;
                return (delta-d*Clamp01(Vector3.Dot(delta,d)/d.sqrMagnitude)).sqrMagnitude<56*56;
            }
            internal bool Near(MapFeature f,Frontage group){
                if(eye.y>115)return false;
                int end=f.rings.Length>1?f.rings[1]:f.points.Length;
                for(var item=group;item!=null;item=item.otherEdge){
                    var a=f.points[item.edge];
                    var d=f.points[(item.edge+1)%end]-a;
                    var delta=eye-a;
                    float t=Clamp01(Vector3.Dot(delta,d)/d.sqrMagnitude);
                    if((delta-d*t).sqrMagnitude<115*115)return true;
                }
                return false;
            }
        }

        internal sealed partial class ParisIndex
        {
            internal volatile Focus focus;
            internal bool Surveyed(int district)=>districts[district];
        }
    }

    sealed partial class RegionView
    {
        // A street refresh uses the existing asynchronous scheduler. Edits still
        // get their normal synchronous path, and the old geometry stays visible.
        readonly bool[] streetRefresh=new bool[RealRegion.Chunks];
        void MoveStreetSurvey(Vector3 eye){
            var streets=source.surveyedStreets;
            var old=streets.focus;
            if(old!=null&&old.Current(eye))return;
            var next=new StreetVision.Focus(eye);
            streets.focus=next;
            if(old==null)return;
            const float span=RealRegion.Span*Grid.Size;
            for(int i=0;i<detail.Length;i++){
                if(!streets.Surveyed(i))continue;
                float x=(i%RealRegion.Across+.5f)*span-8,z=(i/RealRegion.Across+.5f)*span-8;
                if(!old.Affects(x,z,span/2)&&!next.Affects(x,z,span/2))continue;
                if(pending[i]?.lod==1)CancelDistrict(i);
                if(previousDetail[i]==1)Forget(i);
                if(detail[i]==1)streetRefresh[i]=true;
            }
        }
    }
}
