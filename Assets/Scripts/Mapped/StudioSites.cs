using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        // Measure above the sidewalk in the local frame of the lot. Stay
        // inside the buildable rectangle even if a tree overhangs the street.
        internal MapFeature MeasureSite(int id,int seed,Vector3 center,int heading,float width,float depth){
            var q=Quaternion.Euler(0,heading,0);
            var inverse=Quaternion.Inverse(q);
            float x=width,z=depth,r=-width,b=-depth,h=Max(exteriorTop,TopSince(0));
            foreach(var v in verts){
                if(v.y<Min(2,h*.6f))continue;
                var p=inverse*(v-center);
                x=Min(x,p.x);r=Max(r,p.x);z=Min(z,p.z);b=Max(b,p.z);
            }
            if(r-x<1||b-z<1){x=-width*.36f;r=-x;z=-depth*.36f;b=-z;}
            x=Max(x,-width*.47f);r=Min(r,width*.47f);z=Max(z,-depth*.47f);b=Min(b,depth*.47f);
            if(r-x<1||b-z<1)return null;
            Vector3 P(float u,float v)=>center+q*new Vector3(u,0,v);
            return new MapFeature{tile=id,seed=seed,type=1,generated=true,frontage=0,height=Max(3,h),
                points=new[]{P(x,z),P(r,z),P(r,b),P(x,b)},rings=new[]{0},triangles=new[]{0,1,2,0,2,3}};
        }

        internal void StudioShell(MapFeature f,bool signsOnly){
            var pivot=origin;float heading=yaw;
            origin=default;yaw=0;
            int start=Count;
            if(signsOnly)MappedArt.ShopOnly(this,f,f.photo);
            else MappedArt.PhotoBuilding(this,f,f.photo,low?2:0);
            // District and survey shaders have different material codes.
            // Negative kit slices carry facade UVs in generated city blocks.
            for(int i=start;i<Count;i++){
                var c=colors[i];
                if(c.a>=1&&c.a<=3){
                    kitUv??=new List<Vector3>();
                    while(kitUv.Count<i)kitUv.Add(default);
                    kitUv.Add(new Vector3(c.r/255f,c.g/255f,(c.a==1?-257:-1)-c.b));
                    colors[i]=c.a==3?C(0xacaeaf):C(0xffffff);
                }else if(urbanSurfaces&&c.a>=8&&c.a<=11){
                    // Preserve generated window UVs for the occupancy shader.
                    continue;
                }else if(c.a>0&&c.a<100){
                    c.a=0;colors[i]=c;
                }
            }
            origin=pivot;yaw=heading;
        }
    }

    public sealed partial class HarborView
    {
        readonly Dictionary<int,MapFeature> studioSites=new();
        readonly Geo siteMeasure=new();
        bool Built(int id){
            var t=map[id];
            return LocalBuilding(id)&&!Bay.Protected(id)&&t.lotParent==0&&t.build==0&&
                t.kind!=Kind.Park&&!Catalog.ForSale(t);
        }
        int SiteKey(int id){
            var t=map[id];
            return unchecked((((int)t.kind*397+t.design)*397+t.Width)*397+t.Depth);
        }
        internal bool StillPresent(MapFeature f)=>f.generated?
            Built(f.tile)&&SiteKey(f.tile)==f.seed:map[f.tile].mapped;
        internal MapFeature StudioPart(int id,int? seed=null){
            if((uint)id>=Count||Bay.Protected(id))return null;
            var t=map[id];
            if(t.mapped){
                if(region==null)return null;
                if(!seed.HasValue)return SurveyBuilding(id);
                var district=RealRegion.Current.regions[RealRegion.Chunk(id)];
                if(district!=null)foreach(var feature in district)
                    if(feature.tile==id&&feature.type==1&&feature.seed==seed.Value)return feature;
                return null;
            }
            if(!Built(id))return null;
            int key=SiteKey(id);
            if(seed.HasValue&&key!=seed.Value)return null;
            if(studioSites.TryGetValue(id,out var prior)&&prior.seed==key)return prior;
            var lot=Footprint.At(id,t);
            int yaw=LotFacing(id,t);
            var center=t.parcel.Active?t.parcel.Center:lot.Center;
            bool turn=yaw%180!=0;
            float width=t.parcel.Active?t.parcel.Width:(turn?t.Depth:t.Width)*Size;
            float depth=t.parcel.Active?t.parcel.Depth:(turn?t.Width:t.Depth)*Size;
            var g=siteMeasure;
            g.Clear();g.low=false;g.origin=center;g.yaw=yaw;
            Architecture.Draw(g,Dressed(t,id),StyleSeed(id%N,id/N),map);
            var f=g.MeasureSite(id,key,center,yaw,width,depth);
            if(f!=null)studioSites[id]=f;
            return f;
        }

        bool DrawStudio(Geo g,int id){
            if(!studioSites.TryGetValue(id,out var f)||f.photo==null||!StillPresent(f))return false;
            if(f.photo.BaseWall()==null){g.StudioShell(f,true);return false;}
            if(map[id].walkEdges!=0){
                float bearing=g.yaw;g.yaw=0;HomeFronts.Pave(g,map[id]);g.yaw=bearing;
            }
            g.StudioShell(f,false);
            return true;
        }
    }
}
