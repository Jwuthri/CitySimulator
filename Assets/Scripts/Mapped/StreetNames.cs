using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal struct StreetSign {
            internal Vector3 point,along;
            internal int lot;
            internal float width;
        }
        internal readonly List<StreetSign>[] signs=new List<StreetSign>[Chunks];

        // A name belongs to a sampled cell, not an entire polyline. A road can
        // change names, and a junction can have the cross street's label.
        internal void IndexStreet(MapFeature road){
            if(road.width<4 || road.height<0)return;
            int first=-1,last=-1;
            Vector3 start=default,end=default;
            void Finish(){
                // Short spans through intersections can be named after a
                // perpendicular road. Require more than one cell diagonal.
                if(first==last || (end-start).sqrMagnitude<24*24)return;
                var point=(start+end)*.5f;
                int lot=MappedStreets.TileAt(point);
                if(lot<0 || streets[lot]!=streets[first])lot=last;
                (signs[Chunk(lot)]??=new List<StreetSign>()).Add(new StreetSign{
                    point=point+Vector3.up*.35f,along=(end-start).normalized,lot=lot,width=road.width});
            }
            for(int j=1;j<road.points.Length;j++){
                var a=road.points[j-1];var delta=road.points[j]-a;
                int steps=Max(1,CeilToInt(delta.magnitude/7));
                for(int k=j==1?0:1;k<=steps;k++){
                    var p=a+delta*(k/(float)steps);
                    int lot=MappedStreets.TileAt(p);
                    if(lot<0||streets[lot]==null){Finish();first=last=-1;continue;}
                    if(first<0||streets[lot]!=streets[first]||(p-start).sqrMagnitude>64*64){
                        Finish();first=lot;start=p;
                    }
                    end=p;last=lot;
                }
            }
            Finish();
        }

        internal string NearbyStreet(Vector3 point){
            int x=RoundToInt(point.x/Size),z=RoundToInt(point.z/Size);
            float best=80*80;
            string result=null;
            for(int v=Max(0,z-5);v<=Min(N-1,z+5);v++)
            for(int u=Max(0,x-5);u<=Min(N-1,x+5);u++){
                int i=Index(u,v);
                if(streets[i]==null)continue;
                float d=(centers[i]-new Vector2(point.x,point.z)).sqrMagnitude;
                if(d>=best)continue;
                best=d;result=streets[i];
            }
            return result;
        }
    }

    internal sealed partial class WalkField
    {
        // Clip the camera ray to each building's vertical extent, then test
        // the actual survey rings. A label behind a tower can move down the
        // same street to another visible segment.
        internal bool StreetVisible(Vector3 road,Vector3 eye){
            if(starts==null||eye.y<=road.y)return false;
            var delta=eye-road;
            int steps=Max(1,CeilToInt(Max(Abs(delta.x),Abs(delta.z))/24));
            Vector3 a=road;
            for(int step=1;step<=steps;step++){
                var b=Vector3.Lerp(road,eye,step/(float)steps);
                int minX=Cell(Min(a.x,b.x)),maxX=Cell(Max(a.x,b.x));
                int minZ=Cell(Min(a.z,b.z)),maxZ=Cell(Max(a.z,b.z));
                for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
                    int id=Index(x,z);
                    for(int k=starts[id];k<starts[id+1];k++){
                        var f=buildings[entries[k]];
                        if(f.height<a.y||f.minHeight>b.y||!map[f.tile].mapped)continue;
                        var p=f.minHeight<=a.y?a:road+delta*((f.minHeight-road.y)/delta.y);
                        var q=f.height>=b.y?b:road+delta*((f.height-road.y)/delta.y);
                        if(Hit(f,p,q,Min(p.x,q.x),Min(p.z,q.z),Max(p.x,q.x),Max(p.z,q.z),0))return false;
                    }
                }
                a=b;
            }
            return true;
        }
    }

    public sealed partial class Mayor
    {
        const string StreetNameKey="HUD.StreetNames";
        bool showStreetNames=true;
        void ToggleStreetNames(){
            showStreetNames=!showStreetNames;
            if(!diagnostic)PlayerPrefs.SetInt(StreetNameKey,showStreetNames?1:0);
        }

        string SurveyAddress(Tile t){
            var map=RealRegion.Current;
            if(t.kind==Kind.Road)return map.streets[selected]??"Unnamed road";
            var f=photoPart??view.SurveyBuilding(selected);
            string street;
            if(f!=null&&f.frontage>=0){
                PhotoFacade.Facing(f,f.frontage,out var mid,out var normal);
                street=map.NearbyStreet(mid+normal*5);
            }else street=f!=null?map.NearbyStreet(f.pickBounds.center):map.Street(selected);
            return KindName(t.kind)+(street==null?"   ·   "+city:" near "+street);
        }

        struct Caption {
            internal string text;
            internal Vector3 road;
            internal Vector2 point,axis;
            internal float rank;
        }
        readonly List<Caption> streetCandidates=new();
        readonly Rect[] occupiedSigns=new Rect[12];
        readonly string[] drawnSigns=new string[12];
        int signCount;

        void StreetNames(){
            if(Event.current.type!=EventType.Repaint)return;
            signCount=0;
            if(!RealRegion.Active||!showStreetNames||tool!=0||layer!=Layer.Natural||
               (panel!=Panel.None&&panel!=Panel.Inspect)||typing||dockMenu>=0||demandPinned||
               profile==ProfilePage.Architecture||profile==ProfilePage.Studio||distance>1150||tilt<24)return;
            var map=RealRegion.Current;
            float right=panel==Panel.Inspect?W-390:W-24;
            float bottom=H-(CityBarVisible?84:145);
            float top=CityBarVisible?56:110;
            streetCandidates.Clear();
            const int step=RealRegion.Span*Size;
            float range=distance*1.45f+100;
            var eye=cam.transform.position;
            for(int z=Max(0,(int)((focus.z-range)/step));z<=Min(RealRegion.Across-1,(int)((focus.z+range)/step));z++)
            for(int x=Max(0,(int)((focus.x-range)/step));x<=Min(RealRegion.Across-1,(int)((focus.x+range)/step));x++){
                var list=map.signs[x+RealRegion.Across*z];
                if(list==null)continue;
                foreach(var sign in list){
                    if(!tiles[sign.lot].mapped||sign.width<distance*.007f)continue;
                    var pos=cam.WorldToScreenPoint(sign.point);
                    if(pos.z<1||pos.z>distance*1.45f+38||pos.z>eye.y*2.6f)continue;
                    var center=new Vector2(pos.x/scale,H-pos.y/scale);
                    if(center.x<25||center.x>right||center.y<top||center.y>bottom)continue;
                    var tip=cam.WorldToScreenPoint(sign.point+sign.along*4);
                    var axis=new Vector2(tip.x-pos.x,pos.y-tip.y).normalized;
                    if(axis.x<0)axis=-axis;
                    float offset=(center-new Vector2(W*.5f,H*.5f)).sqrMagnitude;
                    streetCandidates.Add(new Caption{text=map.streets[sign.lot],road=sign.point,point=center,axis=axis,
                        rank=sign.width-offset*.000009f});
                }
            }
            streetCandidates.Sort((a,b)=>b.rank.CompareTo(a.rank));
            int limit=distance<110?4:distance<320?7:10;
            var original=GUI.matrix;
            int probes=0;
            foreach(var candidate in streetCandidates){
                int i=0;
                for(;i<signCount;i++)if(drawnSigns[i]==candidate.text)break;
                if(i<signCount)continue;
                var axis=candidate.axis;
                label.font=bold;label.fontSize=largerText?15:13;
                measuredLabel.text=candidate.text;
                float width=Ceil(label.CalcSize(measuredLabel).x)+20;
                float dx=Abs(axis.x)*width*.5f+Abs(axis.y)*12;
                float dy=Abs(axis.y)*width*.5f+Abs(axis.x)*12;
                var p=candidate.point;
                if(p.x-dx<24||p.x+dx>right||p.y-dy<top||p.y+dy>bottom)continue;
                var bounds=R(p.x-dx-32,p.y-dy-23,2*dx+64,2*dy+46);
                for(i=0;i<signCount;i++)if(bounds.Overlaps(occupiedSigns[i]))break;
                if(i<signCount)continue;
                var face=R(p.x-dx-5,p.y-dy-5,2*dx+10,2*dy+10);
                for(i=0;i<hitCount;i++)if(face.Overlaps(hits[i]))break;
                if(i<hitCount)continue;
                if(++probes>64)break;
                if(!sim.Geometry.StreetVisible(candidate.road,eye))continue;
                occupiedSigns[signCount]=bounds;drawnSigns[signCount++]=candidate.text;
                var rotation=Quaternion.Euler(0,0,Atan2(axis.y,axis.x)*Rad2Deg);
                GUI.matrix=original*Matrix4x4.TRS(p,rotation,Vector3.one);
                var r=R(-width*.5f,-12,width,24);
                Fill(r,Solid(0x10212c,highContrast?(byte)248:(byte)199),7);
                Txt(r,candidate.text,13,White,true,1);
                GUI.matrix=original;
                if(signCount==limit)break;
            }
        }
    }
}
