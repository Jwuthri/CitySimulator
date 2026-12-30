using static System.Math;
using UnityEngine;

namespace Haven
{
    [System.Serializable] public struct FireFront {public int lot,start,loss;}
    public sealed partial class CitySim
    {
        // The ticket belongs to the building. Demolishing it before settlement
        // must not charge a replacement at the same address.
        internal static bool Exposed(int id,in Tile t)=>Grid.Zoned(t.kind)&&t.lotParent==0&&t.level>0&&
            !Bay.Protected(id)&&!Architecture.RegionalHome(t,Bay.World)&&
            t.build==0&&!Viability.Protected(t)&&t.condition.daysLeft==0&&t.condition.damage==0;

        internal static int FireSeverity(int engine,int minutes,bool hydrant,bool repaired){
            int severity=engine<0?58:12+Min(42,minutes*2);
            return Clamp(severity+(hydrant?0:20)-(repaired?8:0),8,80);
        }

        // Parcel rings use surveyed centimetres. A point contact or a path
        // separating two façades is a firebreak, even on adjacent grid anchors.
        internal static bool SharedBoundary(Vector2Int[] first,Vector2Int[] second){
            for(int i=0;i<first.Length;i++){
                var a=first[i];var edge=first[(i+1)%first.Length]-a;
                long Project(Vector2Int v)=>(long)v.x*edge.x+(long)v.y*edge.y;
                long Cross(Vector2Int v)=>(long)v.x*edge.y-(long)v.y*edge.x;
                long length2=Project(edge);
                if(length2<40000)continue;
                for(int j=0;j<second.Length;j++){
                    var start=second[j]-a;var end=second[(j+1)%second.Length]-a;
                    if(Cross(start)!=0||Cross(end)!=0)continue;
                    long l=Project(start),r=Project(end);
                    long overlap=Min(length2,Max(l,r))-Max(0,Min(l,r));
                    if(overlap>=200*Sqrt(length2))return true;
                }
            }
            return false;
        }
        int AdjoiningRow(int id,in Tile t){
            var book=ParcelBook.For(Tiles);
            if(!t.district.continuous||!book.sites.TryGetValue(id,out var origin))return -1;
            int chosen=-1;
            foreach(var site in book.sites.Values){
                int to=site.address;
                if(to==id||chosen>=0&&to>=chosen)continue;
                ref var other=ref Tiles[to];
                if(!other.district.continuous||other.group!=t.group||other.condition.repaired||
                   !Exposed(to,other)||Frontage(to)<0)continue;
                if(SharedBoundary(origin.ring,site.ring))chosen=to;
            }
            return chosen;
        }
        // Advance in event order, including when the clock jumps across the
        // whole incident. A published array may belong to an autosave.
        void SettleFire(){
            // A whole-day jump must book a newly rescued patient before the
            // overnight handover rolls today's visits into tomorrow.
            if(AdvanceFire(1440)&&State.civic.rescue.Today(State.Day)&&State.civic.rescue.arrival>0)
                Refresh();
        }
        internal bool AdvanceFire(int minute){
            ref var v=ref State.civic;
            if(dayQueued||v.fireDay<=0||v.fireDay!=State.Day||minute<600||
               (uint)v.fireLot>=Tiles.Length)return false;
            if(v.lossDay==State.Day){
                if(v.order.id==v.fireDay&&v.order.Active)RunOrder(ref v,minute);
                return false;
            }
            if((v.fronts==null||v.fronts.Length==0)&&
               (Tiles[v.fireLot].condition.fireCall!=State.Day||!Exposed(v.fireLot,Tiles[v.fireLot]))){
                v.lossDay=State.Day;return false;
            }
            bool awaiting=v.rescue.Today(State.Day)&&v.engine>=0&&v.order.arrival==0;
            RunOrder(ref v,minute);
            int day=State.Day,end=v.FireEnd;
            bool changed=awaiting&&v.engine<0;
            if(v.fronts==null||v.fronts.Length==0){
                int id=v.fireLot;
                var t=Tiles[id];
                v.loss=FireSeverity(v.engine,v.minutes,v.hydrant,t.condition.repaired);
                v.fronts=new[]{new FireFront{lot=id,start=600,loss=v.loss}};
                Damage(id,v.loss,600);
                string response=v.engine<0?"No engine":$"{v.minutes} min ETA";
                CivicLife.Add(ref v.paper,day,"Fire reported at 10:00",
                    $"{response}   ·   {v.loss}% damage   ·   "+(v.hydrant?"Water available":"Low water pressure"),id);
                changed=true;
                v.nextSpread=600+(v.hydrant?15:9);
            }
            // A spread check at the precise minute of arrival precedes deployment.
            float stop=v.engine<0?end:Min(end,600+v.minutes+(v.hydrant?CivicLife.DeploySeconds/60f:6));
            while(v.nextSpread>0&&v.nextSpread<=minute&&v.nextSpread<stop&&v.fronts.Length<6){
                int at=v.nextSpread;
                v.nextSpread+=v.hydrant?15:9;
                int to=-1,parent=0;
                // One new exposure per interval. Prefer the newest flame front,
                // then try the other side of an earlier building in the row.
                for(int j=v.fronts.Length-1;j>=0;j--){
                    var origin=v.fronts[j];
                    if(origin.loss<20||Tiles[origin.lot].condition.fireCall!=day)continue;
                    to=Neighbour(origin.lot);
                    if(to>=0){parent=origin.loss;break;}
                }
                if(to<0){v.nextSpread=0;break;}
                var t=Tiles[to];
                int loss=Clamp(parent*3/4+(t.water?0:10),12,80);
                var next=new FireFront[v.fronts.Length+1];
                System.Array.Copy(v.fronts,next,v.fronts.Length);
                next[next.Length-1]=new FireFront{lot=to,start=at,loss=loss};
                v.fronts=next;
                Damage(to,loss,at);
                CivicLife.Add(ref v.paper,day,$"Fire spreads at {at/60:00}:{at%60:00}",
                    $"Building {next.Length}   ·   {loss}% damage   ·   Inspect the repair quote",to);
                changed=true;
            }
            if(StartRescue(ref v))changed=true;
            ref var rescue=ref v.rescue;
            if(rescue.Today(day)&&rescue.arrival>0&&!rescue.rescued&&rescue.Seconds(minute)>=FireRescue.ReachGround){
                rescue.rescued=true;
                string name=Names.FullName(rescue.resident);
                string result=name+" reached safety"+(rescue.clinic>=0?" · Emergency care requested":" · Temporary shelter arranged");
                CivicLife.Add(ref v.paper,day,"Firefighters bring a resident down by ladder",result,rescue.home);
                if(v.tracked==rescue.resident)CivicLife.Add(ref v.album,day,"Rescued from a fire",result,rescue.home);
            }
            if(minute>=end){
                v.lossDay=day;
                CivicLife.Add(ref v.paper,day,$"Fire contained at {end/60:00}:{end%60:00}",
                    $"{v.fronts.Length} sites affected   ·   Review repairs in Dispatch",v.fireLot);
            }
            return changed;
        }
        int Neighbour(int id){
            var t=Tiles[id];
            if(t.parcel.Active)return AdjoiningRow(id,t);
            if(t.Area!=1)return -1;
            for(int k=0;k<4;k++){
                int x=id%size+(k==0?1:k==1?-1:0),z=id/size+(k==2?1:k==3?-1:0);
                if((uint)x>=size||(uint)z>=size)continue;
                int to=x+z*size;var next=Tiles[to];
                if(next.Area!=1||next.parcel.Active||!Exposed(to,next)||Frontage(to)<0||
                   next.group!=t.group||next.condition.repaired)continue;
                if(t.district.continuous&&next.district.continuous||!next.water||next.age>=180||
                   (t.kind==Kind.Homes&&next.kind==Kind.Homes&&next.level>=2))return to;
            }
            return -1;
        }
        void Damage(int id,int severity,int minute){
            var t=Tiles[id];
            int capacity=Catalog.PhysicalCapacity(t);
            var loss=t.condition;
            loss.fireCall=State.Day;loss.damage=severity;loss.repaired=false;loss.relief=0;
            // Close only spare housing. Commercial vacancies and occupied
            // workspaces are both exposed to the next employment pass.
            int spare=t.kind==Kind.Homes?Max(0,capacity-t.people):capacity;
            loss.unsafeSpace=Min(spare,Min(capacity/2,Max(1,capacity*severity/100)));
            t.condition=loss;
            Tiles[id]=map[id]=t;
            stableParcels=false;
            if(t.kind==Kind.Homes&&t.people>0){
                AwaitLadder(id,minute);
                Evacuate(id,minute);
            }
            ref var v=ref State.civic;
            if(v.tracked>0&&(v.home==id||v.employer==id))
                CivicLife.Add(ref v.album,State.Day,v.name+(v.home==id?" faced a home fire":" faced a workplace fire"),
                    severity+"% damage   ·   "+(loss.unsafeSpace+(t.kind==Kind.Homes?t.people:0))+" spaces closed",id);
        }
        void CountLosses(ref CivicLife v){
            int prior=v.damagedBuildings;
            v.damagedBuildings=operating.damagedBuildings;
            v.damagedSpace=operating.damagedSpace;
            v.worst=operating.worstFire;
            if(prior>0&&v.damagedBuildings<prior)
                CivicLife.Add(ref v.paper,State.Day,"Fire damage register shrinks",
                    $"{v.damagedBuildings} affected buildings remain   ·   {v.damagedSpace} unsafe spaces");
        }
    }
}
