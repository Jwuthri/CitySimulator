using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal struct Obstacle
    {
        public float gap, speed;
        public int id;
        public bool pedestrian;
    }

    // All drivers query the same snapshot. The hash stores one link per actor,
    // and every route segment searches only the cells within crossing range.
    internal sealed partial class TrafficProximity
    {
        const int Capacity=2048, Buckets=4096;
        const float Cell=16, Approach=13;
        readonly int[] heads=new int[Buckets];
        readonly Entry[] entries=new Entry[Capacity+1];
        int count;

        struct Entry
        {
            internal int id,x,z,next;
            internal Vector3 p,f;
            internal float speed,half,width;
            internal bool walker,bus,urgent,passing,freight,queued;
        }

        static int Bucket(int x,int z)=>unchecked((x*73856093 ^ z*19349663)&(Buckets-1));
        static int Identity(in StreetActor a)=>a.Kind==StreetKind.Bus?-1-a.Key:a.Id!=0?a.Id:a.Key;
        static float HalfLength(in StreetActor a)=>a.Kind==StreetKind.Bus?5.25f:
            a.Heavy||a.Model>=6?2.72f:a.Model==0?1.97f:2.29f;
        static float HalfWidth(in StreetActor a)=>a.Kind==StreetKind.Bus?1.30f:
            a.Heavy||a.Model>=6?1.07f:.97f;

        internal void Clear()
        {
            Array.Clear(heads,0,heads.Length);
            coachTurns.Clear();
            count=requestCount=urgentCount=0;
        }

        // Coaches and their reserved turns cannot move during a TrafficFrame.
        // Their entries form an immutable prefix. Restore only the bucket links
        // before inserting the next substep's moving actors in the same order.
        readonly int[] coachHeads=new int[Buckets];
        int coachCount,coachUrgent;
        internal void SaveCoaches(){
            Array.Copy(heads,coachHeads,Buckets);
            coachCount=count;coachUrgent=urgentCount;
        }
        internal void RestoreCoaches(){
            Array.Copy(coachHeads,heads,Buckets);
            count=coachCount;urgentCount=coachUrgent;requestCount=0;
        }

        internal void Add(in StreetActor a,float speed,float rearClearance=0)
        {
            bool walker=a.Kind==StreetKind.Walker,bus=a.Kind==StreetKind.Bus;
            if(count>=Capacity || (!walker && !bus && a.Kind!=StreetKind.Driver) || a.AtEntrance ||
               (walker && a.Phase==RidePhase.Waiting))return;
            // Extend only the rear of a stationary loading area. Include the
            // shifted centre in the spatial hash for queue and merge queries.
            float shift=.5f*rearClearance;
            var center=a.Position-a.Forward*shift;
            int x=FloorToInt(center.x/Cell),z=FloorToInt(center.z/Cell);
            int bucket=Bucket(x,z);
            Vector3 f=a.Forward;
            f.y=0;
            if(a.Urgent)urgentCount++;
            entries[++count]=new Entry{
                x=x,z=z,next=heads[bucket],id=Identity(a),p=center,f=f.normalized,
                half=HalfLength(a)+shift,width=HalfWidth(a),speed=Max(0,speed),
                walker=walker,bus=bus,queued=a.Hold==TrafficHold.Queue,urgent=a.Urgent,passing=a.Passing,freight=a.Through&&a.Model>=6
            };
            heads[bucket]=count;
        }

        // Predict the closest approach on the pavement using the published
        // traffic snapshot. Opposing walkers each yield to their own right.
        // This changes the silhouette and pick position, never the trip clock.
        internal float WalkingClearance(in StreetActor a){
            var p=a.Position;
            var f=a.Forward;
            var right=new Vector3(f.z,0,-f.x);
            int x0=FloorToInt((p.x-2.25f)/Cell),x1=FloorToInt((p.x+2.25f)/Cell);
            int z0=FloorToInt((p.z-2.25f)/Cell),z1=FloorToInt((p.z+2.25f)/Cell);
            float offset=0;
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            for(int i=heads[Bucket(x,z)];i!=0;i=entries[i].next){
                ref var b=ref entries[i];
                if(!b.walker||b.x!=x||b.z!=z||b.id==a.Id||b.id==a.Partner)continue;
                var d=b.p-p;
                if(Abs(d.y)>.54f||d.sqrMagnitude>5.0625f)continue;
                float along=Vector3.Dot(f,d);
                if(along<-.83f)continue;
                var relative=b.f*b.speed-f*a.Speed;
                float at=Clamp(-Vector3.Dot(relative,d)/Max(.01f,relative.sqrMagnitude),0,.67f);
                float side=Vector3.Dot(d+relative*at,right);
                if(Abs(side)>.72f)continue;
                float weight=(1-SmoothStep(0,1,Abs(side)/.72f))*
                    (1-SmoothStep(0,1,Abs(along)/(along<0?.83f:2.25f)));
                float sign=Abs(side)>.13f?-Sign(side):Vector3.Dot(f,b.f)<-.45f||a.Id<b.id?1:-1;
                offset+=sign*weight*.314f;
            }
            return Clamp(offset,-.33f,.33f);
        }

        // Check the same frame snapshot as car following. A driver inside the
        // box clears first. Ties on equal approaches go to the N/S axis.
        internal bool GiveWay(in StreetActor car,SignalArm arm,int code){
            int cx=FloorToInt(arm.center.x/Cell),cz=FloorToInt(arm.center.z/Cell);
            for(int z=cz-2;z<=cz+2;z++)
            for(int x=cx-2;x<=cx+2;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||e.walker||e.id==Identity(car))continue;
                var delta=arm.center-e.p;
                if(arm.circle){
                    // Only circulating traffic approaching our merge can hold
                    // us. Waiting vehicles on the other arms never lock us out.
                    if(Abs(delta.y)<2&&delta.sqrMagnitude<48&&Vector3.Dot(delta,arm.approach)>-1&&
                        Vector3.Dot(delta,MappedStreets.Right(arm.approach))>-4.5f)return true;
                    continue;
                }
                if(Abs(Vector3.Dot(e.f,arm.approach))>.7f)continue;
                if(Abs(delta.y)>2 || Abs(Vector3.Dot(delta,MappedStreets.Right(e.f)))>4)continue;
                float along=Vector3.Dot(delta,e.f);
                if(along< -e.half-2)continue;
                if(along-e.half<6)return true;
                int other=(arm.direction+(Vector3.Dot(e.f,MappedStreets.Right(arm.approach))>0?1:3))&3;
                var rank=Junction.Rule(code,other);
                if(!e.bus && (rank<arm.sign || rank==arm.sign&&arm.axis==0))continue;
                if(along-e.half<=Max(10,4*e.speed+3) && (e.speed>.2f||!e.bus&&along-e.half<8))return true;
            }
            return false;
        }

        // Open a gap before the two paths overlap. A car already in the
        // destination lane has priority, including one closing from behind.
        internal bool MergeBusy(in StreetActor car,Vector3 axis,float shift){
            var right=MappedStreets.Right(axis)*Sign(shift);
            int cx=FloorToInt(car.Position.x/Cell),cz=FloorToInt(car.Position.z/Cell);
            for(int z=cz-1;z<=cz+1;z++)
            for(int x=cx-1;x<=cx+1;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||e.walker||e.id==Identity(car)||Vector3.Dot(e.f,axis)<.95f)continue;
                var delta=e.p-car.Position;
                float lateral=Vector3.Dot(delta,right),lead=Vector3.Dot(delta,axis);
                if(Abs(delta.y)>1.45f||lateral<1.8f||lateral>Abs(shift)+1.85f)continue;
                float clearance=HalfLength(car)+e.half+1.4f;
                if(lead>clearance||lead< -clearance-Min(7,Max(0,e.speed-car.Speed)*1.5f))continue;
                // If both streams converge, let the front car in first.
                if(Vector3.Dot(e.f,right)<-.04f&&(lead<-.25f||Abs(lead)<=.25f&&Identity(car)<e.id))continue;
                if(lead<0&&e.speed<.2f&&!e.bus)continue;
                return true;
            }
            return false;
        }

        // Only probe on a straight two-way road. Inspect both lanes for
        // the whole manoeuvre, including the return gap behind the car.
        internal bool ClearPass(in StreetActor car,int target,float sight,out float lead)
        {
            lead=float.NegativeInfinity;
            var f=car.Forward;
            var right=MappedStreets.Right(f);
            var a=car.Position-f*10;
            var b=car.Position+f*sight;
            bool clear=true;
            for(int z=FloorToInt((Min(a.z,b.z)-6)/Cell);z<=FloorToInt((Max(a.z,b.z)+6)/Cell);z++)
            for(int x=FloorToInt((Min(a.x,b.x)-6)/Cell);x<=FloorToInt((Max(a.x,b.x)+6)/Cell);x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||e.id==Identity(car)&&!e.walker)continue;
                var d=e.p-car.Position;
                float along=Vector3.Dot(d,f),side=Vector3.Dot(d,right);
                if(along< -10||along>sight||Abs(d.y)>1.65f||side< -5.2f||side>1.7f)continue;
                if(e.id==target && e.freight && !e.passing && Abs(side)<=.4f && Vector3.Dot(f,e.f)>=.99f)
                    lead=along;
                else clear=false;
            }
            return clear;
        }

        struct Query
        {
            internal int id;
            internal float speed,horizon,half,width;
            internal bool urgent,bus,passing;
            internal List<Vector3> path;
            internal List<float> meters;
            internal int segment;
            internal float distance;
            internal Obstacle best;

            internal void Hold(in Entry e,float travel,float leadSpeed)
            {
                travel=Max(0,travel);
                if(travel>horizon||travel>best.gap)return;
                // A tie at a queue's head should never mask a pedestrian.
                if(travel==best.gap){
                    if(e.walker!=best.pedestrian){if(!e.walker)return;}
                    else if(leadSpeed>best.speed || (leadSpeed==best.speed && e.id>=best.id))return;
                }
                best=new Obstacle{gap=travel,speed=leadSpeed,id=e.id,pedestrian=e.walker};
            }
        }

        internal Obstacle Ahead(in StreetActor car,float speed,List<Vector3> path,List<float> meters,
            float distance,float horizon)
        {
            var q=new Query{
                id=Identity(car),speed=Max(0,speed),path=path,meters=meters,horizon=horizon,
                urgent=car.Urgent,passing=car.Passing,bus=car.Kind==StreetKind.Bus,
                half=HalfLength(car),width=HalfWidth(car),
                best=new Obstacle{gap=float.PositiveInfinity}
            };
            if(count==0 || horizon<0)return q.best;
            // A bus's centre may still be beyond the horizon when its bumper
            // is close enough to matter. Do not shorten queries to centre range.
            float reach=horizon+q.half+7f;
            int n=path==null||meters==null?0:Min(path.Count,meters.Count);
            if(n<2){
                Segment(ref q,car.Position,car.Position+car.Forward.normalized*reach,0,reach);
                return q.best;
            }
            q.distance=distance=Max(0,distance);
            int lo=1,hi=n;
            while(lo<hi){
                int mid=(lo+hi)>>1;
                if(meters[mid]<=distance)lo=mid+1;
                else hi=mid;
            }
            for(int j=lo;j<n;j++){
                float a=meters[j-1],b=meters[j];
                if(a>=distance+reach)break;
                if(b-a<.0001f)continue;
                q.segment=j;
                float start=Max(distance,a),end=Min(distance+reach,b);
                Vector3 p=path[j-1],delta=path[j]-p;
                Segment(ref q,p+delta*((start-a)/(b-a)),p+delta*((end-a)/(b-a)),
                    start-distance,end-start);
            }
            return q.best;
        }

        void Segment(ref Query q,Vector3 a,Vector3 b,float offset,float span)
        {
            float dx=b.x-a.x,dz=b.z-a.z;
            float length=Sqrt(dx*dx+dz*dz);
            if(length<.0001f)return;
            dx/=length;dz/=length;
            float scale=span/length,slope=(b.y-a.y)/length;
            int left=FloorToInt((Min(a.x,b.x)-Approach)/Cell),right=FloorToInt((Max(a.x,b.x)+Approach)/Cell);
            int bottom=FloorToInt((Min(a.z,b.z)-Approach)/Cell),top=FloorToInt((Max(a.z,b.z)+Approach)/Cell);
            for(int z=bottom;z<=top;z++)
            for(int x=left;x<=right;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next)
            {
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||(e.id==q.id&&!e.walker))continue;
                float rx=e.p.x-a.x,rz=e.p.z-a.z;
                float along=rx*dx+rz*dz,side=rx*dz-rz*dx;
                if(Abs(side)>Approach || along< -Approach || along>length+Approach)continue;
                float forward=e.f.x*dx+e.f.z*dz,across=e.f.x*dz-e.f.z*dx;
                bool onSegment=along>=0 && along<=length && Abs(e.p.y-a.y-slope*along)<1.65f;
                float ahead=offset+along*scale;
                if(e.walker){
                    Walker(ref q,e,along,side,forward,across,onSegment,ahead,offset,length,scale,a.y,slope);
                    continue;
                }
                // Compare against the local tangent, including after a bend.
                // Adjacent lanes and opposing traffic pass without queueing.
                if(onSegment && forward>.57f && Abs(side)<q.width+e.width+.08f){
                    if(ahead<.025f && e.id>q.id)continue;
                    float spacing=Max(6.15f,q.half+e.half+1.65f);
                    q.Hold(e,LeaderGap(q,e,ahead,spacing),e.speed);
                    continue;
                }
                // An approaching pass can appear after a camera reseed.
                if(onSegment && forward<-.85f && Abs(side)<2.15f && (e.passing||q.passing)){
                    q.Hold(e,ahead-q.half-e.half-1,0);
                    continue;
                }
                if(Abs(across)<.43f)continue;
                float other=-side/across;
                if(other>Approach || other< -e.half-q.width-1)continue;
                float cross=along+other*forward;
                if(cross<0 || cross>length || Abs(e.p.y-a.y-slope*cross)>1.65f)continue;
                Crossing(ref q,e,offset+cross*scale,other,Abs(across),Abs(forward));
            }
        }

        // On a corner, stopping one car length back along the arc can still
        // put the two bumpers together. Walk back from the leader to the
        // first segment intersecting its clearance circle.
        static float LeaderGap(in Query q,in Entry e,float ahead,float spacing)
        {
            float gap=ahead-spacing;
            if(gap<=0 || q.segment==0 || q.meters[q.segment-1]<=q.distance+gap)return gap;
            float square=spacing*spacing;
            for(int i=q.segment-1;i>0;i--){
                Vector3 near=q.path[i]-e.p;
                if(near.sqrMagnitude>=square)return Min(gap,q.meters[i]-q.distance);
                Vector3 far=q.path[i-1]-e.p;
                if(far.sqrMagnitude>=square){
                    Vector3 back=far-near;
                    float span=back.sqrMagnitude;
                    if(span<.000001f)continue;
                    float dot=Vector3.Dot(near,back);
                    float t=(Sqrt(dot*dot+(square-near.sqrMagnitude)*span)-dot)/span;
                    float contact=Lerp(q.meters[i],q.meters[i-1],t)-q.distance;
                    return Min(gap,contact);
                }
                if(q.meters[i-1]<=q.distance)break;
            }
            return 0;
        }

        static void Walker(ref Query q,in Entry e,float along,float side,float forward,float across,
            bool onSegment,float ahead,float offset,float length,float scale,float y,float slope)
        {
            float hold=q.half+1.85f;
            float width=q.width+.49f;
            // Someone already occupying the swept lane has priority, including
            // a stationary person. Parallel foot traffic outside it is harmless.
            if(onSegment && ahead>.015f && Abs(side)<(Abs(across)<.38f?q.width+.25f:width)){
                q.Hold(e,ahead-hold,0);
                return;
            }
            if(e.speed<.04f || Abs(across)<.38f || side*across>=0 || Abs(side)>6.4f)return;
            float walk=-side/across;
            float cross=along+walk*forward;
            if(cross<0 || cross>length || Abs(e.p.y-y-slope*cross)>1.65f)return;
            float toCross=offset+cross*scale;
            if(toCross<.05f)return;
            // Compare the walker's time inside the lane with the front and rear
            // bumper arrival times. Recheck from the next sample at every step.
            float margin=width/Abs(across);
            float enter=(walk-margin)/e.speed,exit=(walk+margin)/e.speed;
            float pace=Max(1.4f,q.speed);
            if(enter>4.5f || enter>(toCross+q.half)/pace+.45f || exit<(toCross-q.half)/pace-.55f)return;
            q.Hold(e,toCross-hold,0);
        }

        static void Crossing(ref Query q,in Entry e,float ours,float theirs,float sine,float cosine)
        {
            // Project both rectangular footprints into the conflicting lanes.
            float mine=q.half+(e.width+q.width*cosine)/sine;
            float other=e.half+(q.width+e.width*cosine)/sine;
            if(theirs< -other-.25f)return;
            float front=ours-mine,opposing=theirs-other;
            if(opposing<=0){
                // Let the one already deeper into the intersection clear it.
                // An exact tie is resolved identically by both drivers.
                if(front<opposing-.08f || (Abs(front-opposing)<=.08f && q.id<e.id))return;
            }else{
                if(front<=0 || e.speed<.12f)return;
                float myPace=Max(q.speed,1.2f),theirPace=Max(e.speed,1.2f);
                float arrive=front/myPace,approach=opposing/theirPace;
                if(approach>3.4f || approach>(ours+mine)/myPace+.35f ||
                   arrive>(theirs+other)/e.speed+.35f)return;
                // Buses have a fixed timetable. Other pairs agree on a single
                // winner by priority, arrival and lastly a stable identity.
                if(!e.bus){
                    if(q.bus || (q.urgent&&!e.urgent))return;
                    if(e.urgent==q.urgent && (arrive<approach-.43f ||
                       (Abs(arrive-approach)<=.43f && q.id<e.id)))return;
                }
            }
            q.Hold(e,front-.95f,0);
        }
    }
}
