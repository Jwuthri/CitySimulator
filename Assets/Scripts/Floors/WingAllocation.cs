using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class FloorPlan
    {
        // The passage has two platform lifts. A very narrow bay can place
        // its platform farther along the central aisle to clear its neighbour.
        float platformShift;
        public Vector3 Platform=>new Vector3(0,0,Lobby.center.y+platformShift);
        internal float PlatformRange=>
            (Lift?Landing.center.y:Hall.yMax-.48f)-Lobby.center.y;
        internal FloorPlan MovePlatform(float shift)
        {
            if(Abs(shift-platformShift)<.0001f)return this;
            var p=(FloorPlan)MemberwiseClone();
            p.platformShift=Clamp(shift,-.3f,PlatformRange);
            return p;
        }

        // Floor space rather than wing number governs how many occupants
        // use each block. Homes share one key per household. Jobs are tied
        // to the individual and cannot use the apartment floors of a shop.
        int Weight(int index)
        {
            int wing=order[index];
            int n=index==0?Floors:WingFloors[wing];
            if(Mixed)n=Home?Max(0,n-1):1;
            var r=Wings[wing];
            return n*Max(1,RoundToInt(Min(94,r.width)*Min(94,r.height)));
        }

        internal int WingFor(int identity)
        {
            var main=primary??this;
            int index=0;
            if(identity!=0&&WingCount>1){
                int total=0;
                for(int i=0;i<WingCount;i++)total+=main.Weight(i);
                uint key=unchecked(((uint)identity*0xe5b38d71u)^(uint)main.seed^
                    (main.Home?0x5f3557e1u:0x784782a7u));
                int slot=(int)(Geo.Hash(key)%(uint)Max(total,1));
                while(index<WingCount-1&&(slot-=main.Weight(index))>=0)index++;
            }
            return index;
        }

        public FloorPlan Assigned(Citizen c,int household=0)
        {
            var main=primary??this;
            int identity=main.Home&&household!=0?household:c.Id;
            int index=main.WingFor(identity);
            if(WingCount==1&&main.allocationKey==identity&&main.platformShift==0)return main;
            // No edits to the source plan: parallel previews, family members
            // and a person's other trips keep their own selected addresses.
            var root=(FloorPlan)main.MemberwiseClone();
            root.assigned=null;root.platformShift=0;
            var p=root.ForWing(index);
            if(index==0)p.Rooms=(FloorRoom[])p.Rooms.Clone();
            else root.assigned=p;
            p.Allocate(c,identity);
            for(int i=0;i<p.Rooms.Length;i++){
                var r=p.Rooms[i];
                p.Rooms[i]=new FloorRoom(i,r.Bounds,r.Door,r.Target,p.Label(p.TargetFloor,i),p.Use(p.TargetFloor,i));
            }
            p.Unit=p.Rooms[p.TargetRoom].Label;
            return p;
        }
        int allocationKey;
    }
}
