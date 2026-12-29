using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class CurveParcel
    {
        // Old free lots retain their inset coordinate system. Only the marker
        // is saved. Rebuild the mask from the same centimetre outline on load.
        public bool painted;
        [System.NonSerialized] ushort[] rows;
        [System.NonSerialized] RectInt core;
        internal bool Editable(int x,int z)=>!painted||(rows[z]&(1<<x))!=0;
        internal float FrontX=>(Quaternion.Euler(0,-fit.yaw,0)*(Portal-fit.Center)).x;

        internal bool PrepareBrush(){
            core=default;
            var rotation=Quaternion.Euler(0,fit.yaw,0);
            var inverse=Quaternion.Inverse(rotation);
            var local=new Vector3[ring.Length];
            float left=0,right=0,rear=0;
            for(int i=0;i<local.Length;i++){
                var v=local[i]=inverse*(Point(i)-Portal);
                left=Min(left,v.x);right=Max(right,v.x);rear=Max(rear,v.z);
            }
            if(right-left<10||rear<10)return false;
            fit.span=(ushort)RoundToInt((right-left-2)*100);
            fit.run=(ushort)RoundToInt((rear-2)*100);
            var shift=new Vector3((right+left)/2,0,rear/2);
            frame=Portal+rotation*shift;
            float dx=(fit.Width-2)/16,dz=(fit.Depth-2)/16;
            rows=new ushort[16];
            // A centre test alone misses narrow recesses and diagonal edges.
            // Reject cells touched by a boundary, including room for trim.
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                var c=shift+new Vector3((x-7.5f)*dx,0,(z-7.5f)*dz);
                if(!Contains(Portal+rotation*c))continue;
                int i=0;
                while(i<local.Length&&!WalkField.Box(local[i],local[(i+1)%local.Length],
                    c.x,c.z,dx*.5f+.32f,dz*.5f+.32f))i++;
                if(i==local.Length)rows[z]|=(ushort)(1<<x);
            }
            // Seed the existing layout generator in a clear street-facing
            // rectangle. All other interior cells remain available to paint.
            int span=65535;
            float front=Vector3.Distance(Point(0),Point(1))*.5f;
            for(int x=0;x<16;x++)if(Abs(shift.x+(x-7.5f)*dx)+dx*.5f>front)span&=~(1<<x);
            for(int z=0;z<16;z++){
                span&=rows[z];
                int w=0;
                for(int x=0;x<16;x++){
                    w=(span&(1<<x))!=0?w+1:0;
                    if(w>=3 && z>=2 && w*(z+1)>core.width*core.height)
                        core=new RectInt(x+1-w,0,w,z+1);
                }
            }
            return core.width>0;
        }

        internal WingPlan InitialPlan(LotRules rules,int style,bool mirror){
            int w=core.width,d=core.height;
            var src=rules.Layout(rules.minFloors,style,mirror,200+(fit.span-200)*w/16,200+(fit.run-200)*d/16);
            var plan=new WingPlan();
            plan.site.floors=rules.minFloors;plan.site.parkingAngle=src.site.parkingAngle;
            for(int z=0;z<d;z++)for(int x=0;x<w;x++){
                int u=(2*x+1)*8/w,v=(2*z+1)*8/d;
                plan.site[core.x+x,z]=src.Owner(u,v)>0?SiteUse.Building:src.site[u,v];
            }
            var main=src[0];
            int width=Max(3,RoundToInt(main.w*w/16f)),depth=Max(3,RoundToInt(main.d*d/16f));
            plan[0]=new BuildingWing(core.x+Min(w-width,RoundToInt(main.x*w/16f)),
                Min(d-depth,RoundToInt(main.z*d/16f)),width,depth,main.floors);
            plan.site.ClearUnder(plan[0]);
            return plan;
        }

        internal bool FitsPlan(WingPlan plan){
            if(!painted)return true;
            if(!plan.Custom||!plan.site.Active||!plan.Valid())return false;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if(!Editable(x,z)&&(plan.site[x,z]!=SiteUse.Grass||plan.site.At(x,z)!=PlantChoice.Auto||plan.Owner(x,z)>=0))return false;
            var entry=plan.Entrance(fit.Width,fit.Depth);
            if(Abs(entry.center.x-FrontX)+Min(2.15f,entry.width*.35f)>Vector3.Distance(Point(0),Point(1))*.5f)return false;
            int column=Clamp(FloorToInt(entry.center.x*16/(fit.Width-2)+8),0,15);
            for(int z=0;z<RoundToInt(entry.yMin*16/(fit.Depth-2)+8);z++)
                if(!Editable(column,z)||plan.site[column,z]==SiteUse.Building)return false;
            return true;
        }
    }
}
