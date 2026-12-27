using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // One reservation covers a person's entire walk, including both turns.
    // No assignment depends on the current gait frame or who is approaching
    // the door. The caller rebuilds the array in stable resident order.
    internal static class CrowdLayout
    {
        const float RowGap=.965f,EndGap=1.105f,Aisle=1.01f,Body=.401f;

        // Furniture in CabinView.Furnish lies in front and rear bands. Use
        // the deepest object across all bays, including the detailed mesh.
        // The compact and selected variants therefore share the same space.
        static void Insets(IndoorUse use,float w,float d,out float front,out float back)
        {
            float bed=.18f+Min(1.37f,d*.5f-.721f);
            switch(use){
                case IndoorUse.Apartment:front=.82f;back=Max(.84f,bed);break;
                case IndoorUse.Bedroom:front=.65f;back=bed;break;
                case IndoorUse.Living:front=.65f;back=d>=4.32f?1.37f:.84f;break;
                case IndoorUse.Office:front=.65f;back=.91f;break;
                case IndoorUse.Classroom:front=.24f;back=.91f;break;
                case IndoorUse.Retail:case IndoorUse.Library:front=.78f;back=.59f;break;
                case IndoorUse.Storage:front=.81f;back=.59f;break;
                case IndoorUse.Kitchen:front=.85f;back=.77f;break;
                case IndoorUse.Clinic:case IndoorUse.Bathroom:front=.63f;back=.83f;break;
                default:front=.82f;back=.78f;break;
            }
            // The planter and threshold cabinet appear only in wide rooms.
            if(w>3.74f){
                back=Max(back,.91f);
                if(use!=IndoorUse.Classroom)front=Max(front,.70f);
            }
        }

        readonly struct Layout
        {
            public readonly int rows;
            public readonly float side,door,right,target,mid,low,high;
            readonly uint key;
            public Layout(FloorPlan plan,int floor,int room)
            {
                var r=plan.Rooms[room];
                float w=r.Bounds.width,d=r.Bounds.height;
                Insets(plan.Use(floor,room),w,d,out float front,out float rear);
                side=r.Door.x<0?-1:1;
                door=r.Door.x;mid=r.Door.z;
                target=Abs(r.Target.x-door);
                right=w-.579f;
                low=r.Bounds.yMin+front+Body;
                high=r.Bounds.yMax-rear-Body;
                rows=Clamp(1+FloorToInt((high-low)/RowGap),0,10);
                key=Geo.Hash(unchecked((uint)(plan.Lot+room*73+floor*409+plan.WingIndex*617)));
            }
            public float Across(Vector3 p)=>(p.x-door)*side;
            public float Row(int i)=>rows==1?(low+high)*.5f:Lerp(low,high,i/(rows-1f));
            public float Left(float z)=>Abs(z-mid)<Aisle?target+Aisle:.691f;
            public void Lanes(int i,float span,out int n,out float pitch,out bool pace)
            {
                // Alternate quiet workstations and longer walking lanes.
                // Adjacent lanes are disjoint even at full stride extension.
                pace=span>=.84f&&(rows==1?
                    span<EndGap||span>=2.4f||(key&3)==0:
                    ((i+(int)(key&1))&1)==0);
                n=Max(1,FloorToInt((span+EndGap)/(pace?2.31f:EndGap)));
                pitch=(span+EndGap)/n;
            }
        }

        public static bool TryPlace(FloorPlan plan,int floor,int room,int id,float seconds,
            in IndoorPose hero,bool hasHero,IndoorNeighbor[] actors,int count,out IndoorNeighbor result)
        {
            result=default;
            if(plan==null||(uint)floor>=plan.Floors||(uint)room>=plan.Rooms.Length||
               count<0||count>0&&(actors==null||count>actors.Length))return false;
            var grid=new Layout(plan,floor,room);
            if(grid.rows==0)return false;
            uint key=Geo.Hash(unchecked((uint)id*0xdfb8b41du+(uint)(plan.Lot+room*41+floor*269)));
            int start=(int)(key%(uint)grid.rows);
            // Prefer a free place next to an existing resident before
            // spreading another group around a large room. The lane index,
            // unlike the foot position, never changes over a pacing cycle.
            int guests=0,near=-1;
            for(int i=0;i<count;i++)if(actors[i].Room==room){near=i;guests++;}
            if((guests&1)==0)near=-1;
            if(near>=0&&grid.rows>1)
                start=RoundToInt(InverseLerp(grid.low,grid.high,actors[near].Position.z)*(grid.rows-1));
            for(int k=0;k<grid.rows;k++){
                int offset=near<0?k:(k%2==0?-k/2:(k+1)/2);
                int row=(start+offset+grid.rows)%grid.rows;
                float z=grid.Row(row),first=grid.Left(z);
                if(first>grid.right)continue;
                grid.Lanes(row,grid.right-first,out int n,out float pitch,out bool pace);
                // At the widest supported plate a row has fewer than 42
                // lanes. One bit per lane gives bounded, allocation-free
                // probing even when all slots in a crowded room are taken.
                ulong reserved=0;
                for(int i=0;i<count;i++){
                    ref var other=ref actors[i];
                    if(other.Room!=room||Abs(other.Position.z-z)>.92f)continue;
                    float x=grid.Across(other.Position);
                    int col=Clamp(FloorToInt((x-first+EndGap*.5f)/pitch),0,n-1);
                    reserved|=1UL<<col;
                }
                int slot=(int)((key>>8)%(uint)n);
                if(near>=0&&k==0){
                    float x=grid.Across(actors[near].Position);
                    slot=Clamp(FloorToInt((x-first+EndGap*.5f)/pitch),0,n-1);
                }
                int shared=2*Min(slot,n-1-slot);
                for(int j=0;j<n;j++){
                    int col=(slot+j)%n;
                    if(near>=0&&k==0)col=j<=shared?slot+(j%2==0?-j/2:(j+1)/2):
                        slot<n/2?j:n-1-j;
                    if((reserved&(1UL<<col))!=0)continue;
                    float a=first+col*pitch,b=a+pitch-EndGap;
                    if(hasHero&&hero.Floor==floor){
                        float x=grid.Across(hero.Position);
                        float dx=x-Clamp(x,a,b),dz=hero.Position.z-z;
                        if(dx*dx+dz*dz<.983f)continue;
                    }
                    result.Room=room;
                    float u;
                    if(pace){
                        float walking=IndoorSocial.Clock(plan,floor,room,seconds,out float attention);
                        u=Pace(key,walking,a+.068f,b-.068f,grid.side,ref result);
                        if(attention>0)result.Moving=false;
                    }
                    else{
                        // Small transfers of weight stay inside the same
                        // reserved standing space, even while facing someone.
                        float phase=((key>>15)&255)*.02454f;
                        u=(a+b)*.5f+Min(.089f,(b-a)*.42f)*Sin(phase+seconds*.95f);
                        // Paired neighbours face one another. A person
                        // alone looks toward the nearest work surface.
                        float x=n>1?(col%2==0?1:-1)*grid.side:-grid.side*.38f;
                        float gaze=(z<grid.mid?-1:1)*(n>1?.18f:1);
                        result.Forward=new Vector3(x,0,gaze).normalized;
                    }
                    result.Position=new Vector3(grid.door+grid.side*u,0,z);
                    return true;
                }
            }
            return false;
        }

        // Cycle time includes the stationary half-turn. Total arc length
        // increases on both legs and stays fixed while the person turns.
        static float Pace(uint key,float seconds,float a,float b,float side,ref IndoorNeighbor actor)
        {
            float length=b-a,speed=.60f+((key>>11)&127)*.0027f;
            const float ramp=.17f;
            float travel=length/speed+ramp,pause=.76f+((key>>19)&127)*.0053f;
            float half=travel+pause;
            float elapsed=Max(0,seconds)+half*((key>>24)/128f);
            int leg=FloorToInt(elapsed/half);
            float t=elapsed-leg*half;
            bool returning=(leg&1)!=0;
            float edge=Max(0,Min(t,travel-t));
            float arc=speed*(edge<ramp?.5f*edge*edge/ramp:edge-ramp*.5f);
            float progress=t<travel*.5f?arc/length:1-arc/length;
            actor.Stride=(leg+progress)*length;
            actor.Moving=t<travel;
            float dir=returning?-side:side;
            if(actor.Moving)actor.Forward=new Vector3(dir,0,0);
            else{
                float angle=PI*SmoothStep(0,1,(t-travel)/pause);
                actor.Forward=new Vector3(dir*Cos(angle),0,Sin(angle)*(returning?-1:1));
            }
            return returning?Lerp(b,a,progress):Lerp(a,b,progress);
        }

        public static string Check(FloorPlan plan,int floor,IndoorNeighbor[] actors,int count)
        {
            if(plan==null||(uint)floor>=plan.Floors||actors==null||(uint)count>actors.Length)return "Invalid crowd";
            for(int i=0;i<count;i++){
                ref var p=ref actors[i];
                if((uint)p.Room>=plan.Rooms.Length)return "Unknown room";
                var grid=new Layout(plan,floor,p.Room);
                var v=p.Position;
                if(!(Abs(v.y)<.001f&&Abs(p.Forward.y)<.001f&&Abs(p.Forward.sqrMagnitude-1)<.002f&&
                    p.Stride>=0&&p.Stride<float.PositiveInfinity))return "Invalid resident pose";
                float u=grid.Across(v);
                if(!(u>=grid.Left(v.z)-.002f&&u<=grid.right+.002f&&v.z>=grid.low-.002f&&v.z<=grid.high+.002f))
                    return "Resident crossed a furnishing or doorway";
                for(int j=0;j<i;j++)if((v-actors[j].Position).sqrMagnitude<.92f*.92f)
                    return "Overlapping residents";
            }
            return null;
        }

        // Only diagnostics allocate these arrays. Sweep the complete hero
        // path in every room and verify occupancy and gait remain continuous.
        public static string Exercise(FloorPlan plan,int floor)
        {
            if(plan==null||(uint)floor>=plan.Floors)return "Invalid floor";
            var actors=new IndoorNeighbor[10];
            var last=new IndoorNeighbor[actors.Length];
            for(int room=0;room<plan.Rooms.Length;room++){
                var r=plan.Rooms[room];int prior=0;
                for(int j=0;j<32;j++){
                    var hero=new IndoorPose{Floor=floor,Position=Vector3.Lerp(r.Door,r.Target,j/31f)};
                    int count=0;
                    for(int i=0;i<actors.Length;i++){
                        if(!TryPlace(plan,floor,room,173+i,j*.23f,hero,true,actors,count,out var p))continue;
                        if((p.Position-hero.Position).sqrMagnitude<.98f)return "Blocked resident entry";
                        if(j>0&&((p.Position-last[count].Position).sqrMagnitude>.052f||p.Stride<last[count].Stride-.001f))
                            return "Unstable crowd reservation";
                        actors[count++]=p;
                    }
                    if(count==0||j>0&&prior!=count)return "Unstable room capacity";
                    string error=Check(plan,floor,actors,count);
                    if(error!=null)return error;
                    prior=count;
                    var tmp=actors;actors=last;last=tmp;
                }
            }
            return null;
        }
    }
}
