using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Transit
    {
        internal bool SkipPromenades;
        internal int Promenades {get;private set;}

        // Only animate a school's actual arrival and dismissal windows.
        // Nearby stops can attract a walk without routing across a platform.
        internal static float Bell(int minute,int start,int end)=>
            Clamp01(1-Min(Abs(minute-start),Abs(minute-end))/24f);
        float StreetInterest(int road,int step,int side){
            var map=sim.Tiles;
            float interest=0;
            for(int k=-1;k<=1;k++){
                int id=road+k*step;
                if((uint)id>=map.Length||Abs(id%N-road%N)>1||map[id].kind!=Kind.Road)continue;
                ref var stop=ref map[id];
                if(stop.busMask!=0||stop.metroStop)
                    interest=Max(interest,stop.riders>0?.7f:.18f);
                int near=id+side;
                if((uint)near>=map.Length||Abs(near%N-id%N)>1)continue;
                int root=Footprint.Owner(map,near);
                ref var dest=ref map[root];
                if(dest.build>0||root==Draft)continue;
                if((dest.kind==Kind.Shops||Catalog.Mixed(dest))&&Serving(dest,sim.Report(root),hour))
                    interest=Max(interest,.58f);
                if(dest.kind!=Kind.School||!firstVisit.TryGetValue(root,out int cursor))continue;
                for(int i=0;i<12&&cursor!=0;i++){
                    var v=visits[cursor-1];cursor=v.previous;
                    if(v.activity==StreetActivity.School)interest=Max(interest,Bell((int)(hour*60),v.start,v.end));
                }
            }
            return interest;
        }

        // These are local poses for residents at home or on a work break.
        // Keep leisure walks on one continuous sidewalk. Trips, appointments,
        // garden bookings and emergency duties all get first use of a resident.
        void NeighbourWalks(Vector3 target){
            Promenades=0;
            if(SkipPromenades||hour<6||hour>=22||!SpaceForPerson)return;
            float daylight=Clamp01((hour-6)*.55f)*Clamp01((22-hour)*.5f);
            float peak=Max(Clamp01(1-Abs(hour-12.5f)*.55f),Clamp01(1-Abs(hour-18)*.4f));
            float chance=daylight*(.24f+.24f*peak)*Lerp(1,.27f,Rain)*SceneDetail.Crowds;
            var map=sim.Tiles;
            int cx=RoundToInt(target.x/Size),cz=RoundToInt(target.z/Size);
            int budget=RoundToInt(66*SceneDetail.Crowds);
            extraLimit+=budget;
            int probes=0;
            for(int r=0;r<=6&&SpaceForPerson;r++)
            for(int k=0;k<Max(1,8*r)&&SpaceForPerson;k++){
                if(Promenades>=budget||probes>=380)return;
                int x=cx+(k<2*r?k-r:k<4*r?r:k<6*r?5*r-k:-r);
                int z=cz+(k<2*r?-r:k<4*r?k-3*r:k<6*r?r:7*r-k);
                if(x<=0||x>=N-1||z<=0||z>=N-1)continue;
                int lot=Index(x,z);
                ref var home=ref map[lot];
                if(lot==Draft||home.build!=0||home.mapped||home.lotParent!=0)continue;
                bool work=home.kind==Kind.Shops||home.kind==Kind.Offices;
                int cursor=0;
                if(work){
                    if(!firstVisit.TryGetValue(lot,out cursor))continue;
                }else if(home.kind!=Kind.Homes||home.people<1)continue;
                int road=Access!=null?Access(lot):sim.Frontage(lot);
                if((uint)road>=(uint)map.Length||road==Draft)continue;
                ref var t=ref map[road];
                if(t.kind!=Kind.Road||t.mapped||t.submergedRoad||t.RoadWidth!=16||t.lanes!=0||t.slip!=0||
                   t.roundabout||Curves.Curved(t)||t.metroStop||t.land==Land.Sea||t.Median!=0)continue;
                int rx=road%N,rz=road/N,mask=Streets.Links(map,rx,rz);
                if(mask!=10&&mask!=5)continue;
                var normal=mask==10?Vector3.forward:Vector3.right;
                var along=mask==10?Vector3.right:Vector3.forward;
                var center=Pos(rx,rz);
                float side=Vector3.Dot((home.parcel.Active?home.parcel.Center:Pos(x,z))-center,normal);
                if(Abs(side)<1||!GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*23)))continue;
                normal*=Sign(side);
                float interest=StreetInterest(road,mask==10?1:N,(side>0?1:-1)*(mask==10?N:1));
                float localChance=chance*(1+.9f*interest);
                int added=0;
                int count=work?44:Min(22,home.people);
                for(int i=0;i<count&&added<(work?3:4)&&SpaceForPerson;i++){
                    probes++;
                    int slot=i;
                    Citizen c;
                    if(work){
                        if(cursor==0)break;
                        var appointment=visits[cursor-1];cursor=appointment.previous;
                        float elapsed=hour*60-appointment.start;
                        if(appointment.activity!=StreetActivity.Break||elapsed<30||hour*60>=appointment.end-15)continue;
                        // Take the outside portion of a staggered break. Staff
                        // already serving tables or chatting are onScreen.
                        float interval=Repeat(elapsed+appointment.person*7,120);
                        if(interval<48||interval>48+(elapsed>=192&&elapsed<287?24:9))continue;
                        if(!sim.TravelPlan(appointment.person,out c,out slot)||!c.Working((int)(hour*60)))continue;
                    }else if(!sim.TryResident(lot,slot,out c)||c.Working((int)(hour*60)))continue;
                    uint seed=Geo.Hash((uint)c.Id+15731u);
                    if((seed&65535)>(work?Min(1,localChance*2.9f):localChance)*65535||c.Age<16||c.Health<40||
                       c.Visit.Emergency||c.CurrentOuting(hour).Valid||!Available(ref c,lot))continue;
                    bool outer=(seed&65536)!=0;
                    float strip=CycleTracks.Active(t)?(outer?7.24f:6.43f):
                        t.busMask!=0?7.18f:(outer?5.5f:4.86f);
                    var path=center+normal*strip;
                    float left=4.4f+((seed>>17)&31)*.094f,right=4.5f+((seed>>22)&31)*.093f;
                    var start=path-along*left;
                    var end=path+along*right;
                    if(!sim.Geometry.Dry(start)||!sim.Geometry.Dry(end)||!sim.Geometry.Check(start,end))continue;
                    float speed=c.Age>=68?.86f:1.04f+(seed>>27)*.016f;
                    float duration=(left+right)/speed;
                    // Do not change the stride phase as a bell window fades.
                    float pause=2.2f+((seed>>12)&7);
                    float phase=Repeat(hour*3600+(seed%827),2*(duration+pause));
                    bool returning=phase>=duration+pause;
                    if(returning)phase-=duration+pause;
                    float progress=Clamp01(phase/duration);
                    bool stop=phase>=duration;
                    var point=Vector3.Lerp(start,end,returning?1-progress:progress);
                    var forward=returning?-along:along;
                    var activity=stop?((seed&8)==0?StreetActivity.Phone:StreetActivity.Watch):StreetActivity.Stroll;
                    var person=PersonAt(c,slot,lot,activity,point,stop?(normal*(interest>.5f?1:-1)+forward*.45f).normalized:forward);
                    if(work&&!stop)person.Activity=StreetActivity.BreakWalk;
                    person.GardenStop=stop;
                    person.Speed=stop?0:speed;
                    if(PlacePerson(person,phase*speed*6.4f)){added++;Promenades++;}
                }
            }
        }
    }
}
