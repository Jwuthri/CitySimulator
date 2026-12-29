using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class CurveParcel
    {
        internal Tile YardPlan(Tile t){
            t.rules=LotRules.Preset(1);
            t=Plan(t);
            var w=core.width;var d=core.height;
            var office=new BuildingWing(core.x+(w-Min(5,w))/2,d-3,Min(5,w),3,1);
            t.wings=default;t.wings[0]=office;t.wings.site.floors=1;
            for(int z=0;z<d-3;z++)for(int x=core.x;x<core.xMax;x++)t.wings.site[x,z]=SiteUse.Paving;
            return t;
        }
    }

    // A 6 m gate opens on a clear 14 m turning apron. Count only full
    // 4 x 14 m stands reached from this continuous run of pavement.
    internal readonly struct DepotYard
    {
        internal readonly int count;
        internal readonly float left,front,gate;
        internal DepotYard(Tile t){
            count=0;left=front=gate=0;
            if(!t.parcel.Active||!t.wings.Custom)return;
            float w=t.parcel.Width-2,d=t.parcel.Depth-2,dx=w/16,dz=d/16;
            if(d<28||w<14)return;
            gate=t.wings.Entrance(w+2,d+2).center.x;
            int col=FloorToInt((gate+w/2)/dx),lo=col,hi=col;
            int rows=CeilToInt(14/dz);
            bool Clear(int x,int n){
                for(int z=0;z<n;z++)if(t.wings.site[x,z]!=SiteUse.Paving||t.wings.Owner(x,z)>=0)return false;
                return true;
            }
            while(lo>0&&Clear(lo-1,rows))lo--;
            while(hi<16&&Clear(hi,rows))hi++;
            if((hi-lo)*dx<14||lo*dx-w/2>gate-3||hi*dx-w/2<gate+3)return;
            front=-d/2+14;
            for(int start=lo;start<hi;){
                if(!Clear(start,CeilToInt(28/dz))){start++;continue;}
                int end=start+1;
                while(end<hi&&Clear(end,CeilToInt(28/dz)))end++;
                int stands=FloorToInt((end-start)*dx/4);
                if(stands>count){count=stands;left=start*dx-w/2;}
                start=end;
            }
        }
    }

    internal readonly partial struct Lot
    {
        void YardMarkings(Tile t){
            var yard=new DepotYard(t);
            for(int i=0;i<yard.count;i++){
                float x=yard.left+i*4+2,z=yard.front+7;
                Top(x,.083f,z,3.9f,14,Lead);
                Top(x-1.86f,.09f,z,.09f,13.8f,Gold);
                if(i%3==0)ParkService(12,x,z,180);
            }
        }
    }

    public sealed partial class Mayor
    {
        string YardIssue(Tile t,CurveParcel p,bool remodel){
            if(!Catalog.Depot(t)||p==null)return null;
            var yard=new DepotYard(t);
            if(!buses.YardAccess(p.street)||Abs(yard.gate-p.FrontX)+3>Vector3.Distance(p.Point(0),p.Point(1))*.5f)return "Connect a 6 m gate to a bus street";
            if(t.wings.site.HasParking)return "Use paving for coaches, not car bays";
            int spaces=Catalog.DepotSlots(t);
            if(spaces==0)return "Pave a clear 14 m turn and 14 m stands";
            if(remodel&&wallet.MunicipalFleet){
                if(spaces<buses.AssignedAt(selected))
                    return "Reassign buses before removing stands";
            }
            return null;
        }
    }
}
