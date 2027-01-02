using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        // Vertical intersection with the actual close-detail asphalt triangles,
        // including lane subdivisions and paint-mask boundaries.
        internal float WheelSurface(Vector3 p,byte[] data){
            float highest=float.NegativeInfinity;
            for(int i=0;i<indices.Count;i+=3){
                int j=indices[i];
                if(colors[j].a<68||colors[j].a>=84)continue;
                var a=verts[j];var b=verts[indices[i+1]];var c=verts[indices[i+2]];
                if(Abs(a.y-p.y)>.04f)continue;
                float det=Vector3.Cross(b-a,c-a).y;
                if(Abs(det)<.000001f)continue;
                float u=Vector3.Cross(p-a,c-a).y/det,v=Vector3.Cross(b-a,p-a).y/det;
                if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;
                float H(Vector3 x)=>x.y+CityGrade.Sample(data,x);
                highest=Max(highest,H(a)*(1-u-v)+H(b)*u+H(c)*v);
            }
            return highest;
        }
    }

    public sealed partial class Mayor
    {
        readonly struct WheelHill{
            internal readonly Vector3 p,dir;
            internal readonly float slope;
            internal readonly MapFeature road;
            internal WheelHill(Vector3 p,Vector3 dir,float slope,MapFeature road){
                this.p=p;this.dir=dir;this.slope=slope;this.road=road;
            }
        }

        static List<WheelHill> WheelHills(RealRegion region){
            var graph=MappedStreets.For(region);
            var best=new Dictionary<MapFeature,WheelHill>();
            // Search both legal lanes on the original survey geometry, before
            // graph splitting. Allow a full 12 m coach plus 2 m travel each way.
            for(int e=0;e<graph.spans.Length*2;e++){
                ref var span=ref graph.spans[e>>1];
                if(!graph.CanDrive(e)||span.road.height!=0||span.half<2.8f)continue;
                var f=span.road;int j=span.segment;
                if(span.origin!=f.points[j-1])continue;
                var d=graph.Dir(e);float length=(f.points[j]-f.points[j-1]).magnitude;
                var start=f.points[(e&1)==0?j-1:j]+MappedStreets.Right(d)*graph.Offset(e,false,0)+Vector3.up*span.y;
                for(float m=8;m<=length-8;m+=1){
                    var p=start+d*m;
                    if(Min(Min(p.x,p.z),Min(8176-p.x,8176-p.z))<24)continue;
                    float slope=(CityGrade.Sample(region.grade,p+d*6)-CityGrade.Sample(region.grade,p-d*6))/12;
                    if(best.TryGetValue(f,out var prior)&&Abs(prior.slope)>=Abs(slope))continue;
                    if(region.AtCut(p))continue;
                    best[f]=new WheelHill(p,d,slope,f);
                }
            }
            return best.Values.OrderByDescending(h=>Abs(h.slope)).Take(10).ToList();
        }

        // Use the player mesh wheel tags, not a bounding box. Take the
        // lowest tread vertex after rolling at each quarter-metre station.
        Vector3[,,] WheelTreads(Mesh bus,bool live){
            var result=new Vector3[9,17,4];
            for(int kind=0;kind<=8;kind++){
                var mesh=kind==8?bus:view.streetLibrary[kind].near;
                var points=mesh.vertices;
                var tags=new List<Vector4>();
                mesh.GetUVs(kind==8?3:1,tags);
                for(int station=0;station<17;station++){
                    float spin=kind==8?0:(station-8)*.25f/CarMotion.Radius(kind);
                    float co=Cos(spin),si=Sin(spin);
                    for(int k=0;k<4;k++)result[kind,station,k]=Vector3.up*100;
                    for(int i=0;i<points.Length;i++){
                        var tag=tags[i];
                        if(kind==8?tag.y==0:tag.x<=0)continue;
                        var v=points[i];
                        int k=(tag.y>0?2:0)+(v.x>0?1:0);
                        if(kind==8){
                            if(live)v.z*=12/8.5f;
                        }else{
                            var radial=new Vector2(v.y-tag.x,v.z-tag.y);
                            float r=Max(.0001f,radial.magnitude);
                            radial*=Lerp(1,tag.x/r,(r/tag.x-.74f)/.12f);
                            v.y=tag.x+radial.x*co-radial.y*si;
                            v.z=tag.y+radial.x*si+radial.y*co;
                        }
                        if(v.y<result[kind,station,k].y)result[kind,station,k]=v;
                    }
                }
            }
            return result;
        }

        static void CheckWheels(RealRegion region,List<WheelHill> sites,bool live,Vector3[,,] tread){
            var road=new Geo();
            int missed=0,total=0;
            float worst=0,low=0;
            foreach(var site in sites){
                road.Clear();MappedArt.Draw(road,site.road,region.world);
                var side=MappedStreets.Right(site.dir);
                for(int kind=0;kind<=8;kind++){
                    var z=kind==8?new Vector2(-1,1)*2.62f*(live?12/8.5f:1):CarMotion.Axles[kind];
                    float track=kind==8?1.125f:CarMotion.TrackHalf[kind];
                    for(int i=-8;i<=8;i++){
                        var p=site.p+site.dir*(i*.25f);
                        float H(float x,float y)=>CityGrade.Sample(region.grade,p+side*x+site.dir*y);
                        float a=H(-track,z.x),b=H(track,z.x),c=H(-track,z.y),d=H(track,z.y);
                        var n=(Vector3.up-side*((b+d-a-c)/(4*track))-site.dir*((c+d-a-b)/(2*(z.y-z.x)))).normalized;
                        var rot=Quaternion.FromToRotation(Vector3.up,n);
                        for(int k=0;k<4;k++){
                            var patch=p+rot*(side*((k&1)==0?-track:track)+site.dir*(k<2?z.x:z.y));
                            var point=tread[kind,i+8,k];
                            var tyre=p+rot*(side*point.x+Vector3.up*point.y+site.dir*point.z);
                            float baseHeight=p.y+CityGrade.Sample(region.grade,patch);
                            float bottom=baseHeight+tyre.y-patch.y;
                            tyre.y=p.y;
                            float surface=road.WheelSurface(tyre,region.grade);
                            total++;
                            if(!float.IsFinite(surface)){missed++;continue;}
                            float gap=bottom-surface;
                            worst=Max(worst,gap);low=Min(low,gap);
                        }
                    }
                }
            }
            var first=sites[0];
            Debug.Log($"Wheel QA id={region.world} live={live} focus={first.p} grade={first.slope*100:F2}% roads={sites.Count} contacts={total} missing={missed} maxGap={worst:F4} minGap={low:F4} name={first.road.name}");
        }

        IEnumerator WheelFlight(RealRegion region,bool live){
            var sites=WheelHills(region);
            var bus=BusArt.CoachMesh(new Geo(),0,1,"7");
            CheckWheels(region,sites,live,WheelTreads(bus,live));
            var hill=sites[0];
            var d=hill.dir;var p=hill.p;
            var side=MappedStreets.Right(d);
            side*=-MappedStreets.For(region).side;
            float yaw=Atan2(d.x,d.z)*Rad2Deg;
            LiveLook(p,55,yaw-36,29);
            for(int i=0;i<44;i++)yield return null;
            var probe=new GameObject("Wheel contact audit");
            var filter=probe.AddComponent<MeshFilter>();
            var renderer=probe.AddComponent<MeshRenderer>();
            foreach(int kind in new[]{0,6,8}){
                bool coach=kind==8;
                float scale=coach&&live?12/8.5f:1;
                var model=coach?null:view.streetLibrary[kind];
                filter.sharedMesh=coach?bus:model.near;
                renderer.sharedMaterial=coach?view.material:model.material;
                probe.transform.localScale=new Vector3(1,1,scale);
                float range=coach?6.3f*scale:kind==6?4.5f:3.4f;
                var offset=side*Min(4.6f,range*.88f)+d*range*.55f;
                if(coach)offset=side*Min(hill.road.width*.5f+1.6f,range*.88f)+d*range*.24f;
                foot=p+offset;
                foot.y=CityGrade.Sample(region.grade,p)-CityGrade.Sample(region.grade,foot)+.04f;
                walkYaw=Atan2(-offset.x,-offset.z)*Rad2Deg;
                walkPitch=Atan2(coach?.28f:.86f,offset.magnitude)*Rad2Deg;
                hillStreetCamera=true;SetWalkEye();
                var props=new MaterialPropertyBlock();
                for(int frame=0;frame<=20;frame++){
                    float dist=(frame-20)*.1f;
                    probe.transform.SetPositionAndRotation(p+d*dist+Vector3.up*.006f,Quaternion.LookRotation(d));
                    if(!coach){
                        props.SetVector("_ActorMotion",CarMotion.State(kind,dist,false));
                        renderer.SetPropertyBlock(props);
                    }
                    yield return null;
                }
                yield return LiveShot(coach?"bus":kind==6?"truck":"car");
            }
            Destroy(probe);Destroy(bus);
            Debug.Log("Wheel QA complete");
            Application.Quit();
        }
    }
}
