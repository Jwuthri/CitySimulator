using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class IndoorSocial
    {
        const float MinGap=.92f,Range=2.64f,Turn=.39f;

        // The pace clock advances only between conversations. Its value
        // is continuous across a pause, even when a guest joins or leaves.
        // Each room has its own rhythm so the entire floor never resets.
        internal static float Clock(FloorPlan plan,int floor,int room,float seconds,out float attention)
        {
            uint seed=Geo.Hash(unchecked((uint)(plan.Lot+room*701+floor*53+plan.WingIndex*1073)));
            float chat=7.4f+(seed&127)*.016f;
            float walk=4.9f+((seed>>8)&127)*.018f;
            float period=chat+walk;
            float remaining=((room+floor)&1)==0?.62f+((seed>>16)&255)*.0021f:
                                      3.4f+((seed>>16)&255)*.0117f;
            float elapsed=Max(0,seconds)+(chat-remaining);
            int cycle=FloorToInt(elapsed/period);
            float t=elapsed-cycle*period;
            attention=SmoothStep(0,1,Min(t,chat-t)/Turn);
            return cycle*walk+Max(0,t-chat);
        }

        public static int Update(FloorPlan plan,int floor,IndoorNeighbor[] actors,int count,float seconds)
        {
            if(actors==null)return 0;
            count=Min(count,actors.Length);
            for(int i=0;i<count;i++){
                actors[i].Partner=0;
                actors[i].Gesture=0;
                actors[i].Speaking=false;
            }
            if(plan==null||(uint)floor>=plan.Floors||count<2)return 0;
            int pairs=0;
            for(int i=0;i<count;i++){
                ref var a=ref actors[i];
                if(a.Partner!=0||a.Moving||a.Person.Id<=0||(uint)a.Room>=plan.Rooms.Length)continue;
                Clock(plan,floor,a.Room,seconds,out float face);
                if(face<=0)continue;
                int partner=-1;
                float best=Range*Range;
                // Input is the stable, ID-sorted roster for this floor.
                // Both actors are already inside the same furniture-free
                // strip, so a clear sightline cannot cross a wall or bed.
                for(int j=i+1;j<count;j++){
                    ref var b=ref actors[j];
                    if(b.Partner!=0||b.Moving||b.Room!=a.Room||
                       b.Person.Id<=0||b.Person.Id==a.Person.Id)continue;
                    var delta=b.Position-a.Position;
                    float sq=delta.sqrMagnitude;
                    if(sq<MinGap*MinGap||sq>best)continue;
                    if(!Clear(actors,count,i,j,delta,sq))continue;
                    partner=j;best=sq;
                }
                if(partner<0)continue;
                ref var other=ref actors[partner];
                var dir=(other.Position-a.Position).normalized;
                a.Forward=TurnTo(a.Forward,dir,face);
                other.Forward=TurnTo(other.Forward,-dir,face);
                // Reserve a pair during the turn. Publish only after both
                // people have stopped and made eye contact.
                if(face<.9999f){
                    a.Partner=other.Partner=-1;
                    continue;
                }
                a.Partner=other.Person.Id;other.Partner=a.Person.Id;
                uint key=Geo.Hash(unchecked((uint)(Min(a.Person.Id,other.Person.Id)*719+
                    Max(a.Person.Id,other.Person.Id)*17+plan.Lot)));
                float turn=1.83f+((key>>3)&127)*.0059f;
                float beat=Max(0,seconds)/turn+.19f+((key>>12)&255)*.0023f;
                int step=FloorToInt(beat);
                float phase=beat-step;
                bool speaks=((step+(int)(key&1))&1)==0;
                a.Speaking=speaks;other.Speaking=!speaks;
                float wave=.68f+.29f*Sin(phase*PI*4.7f+((key>>21)&31)*.318f);
                float power=wave*SmoothStep(0,1,Min(phase,1-phase)/.16f);
                if(speaks)a.Gesture=power;else other.Gesture=power;
                pairs++;
            }
            for(int i=0;i<count;i++)if(actors[i].Partner<0)actors[i].Partner=0;
            return pairs;
        }

        static Vector3 TurnTo(Vector3 from,Vector3 to,float t)
        {
            if(t>=.9999f)return to;
            float a=Atan2(from.x,from.z)*Rad2Deg,b=Atan2(to.x,to.z)*Rad2Deg;
            float angle=(a+DeltaAngle(a,b)*t)*Deg2Rad;
            return new Vector3(Sin(angle),0,Cos(angle));
        }

        static bool Clear(IndoorNeighbor[] actors,int count,int i,int j,Vector3 delta,float sq)
        {
            if(sq<1.45f*1.45f)return true;
            for(int k=0;k<count;k++){
                if(k==i||k==j||actors[k].Room!=actors[i].Room)continue;
                var relative=actors[k].Position-actors[i].Position;
                float dot=Vector3.Dot(relative,delta);
                if(dot<=0||dot>=sq)continue;
                if(relative.sqrMagnitude-dot*dot/sq<.49f*.49f)return false;
            }
            return true;
        }

        public static string Check(FloorPlan plan,int floor,IndoorNeighbor[] actors,int count)
        {
            string error=CrowdLayout.Check(plan,floor,actors,count);
            if(error!=null)return error;
            for(int i=0;i<count;i++){
                ref var a=ref actors[i];
                if(a.Partner==0){
                    if(a.Speaking||a.Gesture!=0)return "Conversation without a listener";
                    continue;
                }
                int j=0;
                while(j<count&&actors[j].Person.Id!=a.Partner)j++;
                if(j==count||j==i)return "Missing conversation partner";
                ref var b=ref actors[j];
                var delta=b.Position-a.Position;
                if(b.Partner!=a.Person.Id||a.Room!=b.Room||a.Moving||a.Speaking==b.Speaking||
                   !(a.Gesture>=0&&a.Gesture<=1)||!a.Speaking&&a.Gesture!=0)
                    return "Invalid conversation state";
                if(delta.sqrMagnitude>Range*Range+.001f||Vector3.Dot(a.Forward,delta.normalized)<.999f||
                   !Clear(actors,count,i,j,delta,delta.sqrMagnitude))return "Obstructed conversation";
            }
            return null;
        }
    }
}
