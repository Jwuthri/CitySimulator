using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public partial struct Citizen
    {
        // Rebuilt after reservations. A positive slot identifies the pupil,
        // a negative slot their escort. Both belong to the same household.
        internal int Companion;
        // Signed resident ID, independent of the school escort slot.
        internal int ParkPartner;
        internal bool JoinPark(ref Citizen adult){
            var trip=adult.LeisureTrip;
            if(!trip.Valid||adult.Viewing||adult.ParkPartner!=0||adult.Age<18||adult.Age<Age+15||
                adult.match.mode!=0||adult.Home!=Home||Age<4||Age>=14||ClinicAddress>0||
                RecoveryDay||RegionalJob!=0||match.mode!=0||Duty.Valid||parkVisit.Valid||!Fits(trip))return false;
            if(shopVisit.Valid&&shopVisit.Return>trip.Depart&&shopVisit.Depart<trip.Return)return false;
            parkVisit=trip;ParkPartner=-adult.Id;adult.ParkPartner=Id;
            return true;
        }
        internal bool BikeEscort,CarEscort;
        internal Outing Pickup;
        internal bool RidingToSchool=>Companion<0&&Travel==TravelMode.Car;
        internal bool SchoolDrive(Outing o)=>CarEscort&&OnDutyTrip(o);
        internal Outing Duty;
        internal int JobVariant=>(int)((uint)Id*397u%6);
        internal bool SiteProfessional=>Employer==Kind.Industry||Employer==Kind.Offices&&JobVariant==1;
        internal bool SiteDuty=>Duty.Valid&&Companion==0;
        internal bool OnDutyTrip(Outing o)=>Duty.Valid&&o.Valid&&o.Lot==Duty.Lot&&(o.Start==Duty.Start||Pickup.Valid&&Pickup.Start==o.Start);
        internal int DepartureLot(Outing o)=>SiteDuty&&OnDutyTrip(o)?Work:Home;
        internal bool BackTo(int to,Outing o)=>to==DepartureLot(o);
        internal bool FreeForEscort(Outing visit){
            if(RegionalJob!=0||Age<18||Age>=80||ClinicAddress>0||RecoveryDay||Duty.Valid||match.mode!=0||!Fits(visit))return false;
            var shop=Shopping;var park=LeisureTrip;
            return (!shop.Valid||shop.Return<=visit.Depart||shop.Depart>=visit.Return)&&
                   (!park.Valid||park.Return<=visit.Depart||park.Depart>=visit.Return);
        }
    }

    public partial struct CityStats
    {
        public int FestivalGuests,FamilyOutings,SiteCommutes,SchoolEscorts,DutyWalkMinutes,BikeEscorts,DutyCycleMinutes,CarEscorts,DutyDriveMinutes;
        internal int sampleEscort,sampleCrew;
        public int ExtraWalkingLegs=>2*(SiteCommutes+SchoolEscorts-BikeEscorts-CarEscorts);
    }

    [BurstCompile]
    internal struct DutyJob:IJob
    {
        public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<Household> homes;
        [ReadOnly] public NativeArray<Site> sites;
        [ReadOnly] public NativeArray<Tile> map;
        [ReadOnly] public NativeArray<int> buildings;
        [ReadOnly] public NativeHashMap<int,FamilyMember> relatives;
        [ReadOnly] public NativeArray<MarketReport> market;
        public int count,size,population;
        public bool festival;
        public NativeArray<CityStats> totals;
        public void Execute(){
            var stats=totals[0];
            stats.FamilyOutings=0;stats.SiteCommutes=stats.SchoolEscorts=stats.DutyWalkMinutes=0;
            stats.CarEscorts=stats.DutyDriveMinutes=stats.sampleEscort=stats.sampleCrew=stats.BikeEscorts=stats.DutyCycleMinutes=0;
            int houseCount=market[0].Households;
            for(int i=0;i<houseCount;i++){
                var h=homes[i];
                if(h.Members<2)continue;
                int first=sites[h.Home].Start+h.FirstSlot;
                for(int j=first;j<first+h.Members&&j<population;j++){
                    var child=people[j];
                    bool bike=child.Travel==TravelMode.Bicycle;
                    bool car=child.Travel==TravelMode.Car&&child.ReturnTime>0&&child.ReturnTime<=60;
                    if(child.Home!=h.Home||child.Age>=(bike?16:13)||child.School<0||child.Daytime!=child.School||
                       (!bike&&!car&&child.Travel!=TravelMode.Walk)||child.Outbound<1||child.Outbound>60)continue;
                    var trip=new Outing(child.School,child.StartMinute,3,child.Outbound,false);
                    var pickup=car?new Outing(child.School,child.EndMinute-3,3,child.ReturnTime,false):default;
                    if(car&&(pickup.Depart<trip.Return||pickup.Return>=1440))continue;
                    relatives.TryGetValue(child.Id,out var family);
                    int adult=-1;
                    for(int k=first;k<first+h.Members&&k<population;k++){
                        var a=people[k];
                        if((car&&(a.Health<35||!a.FreeForEscort(pickup)))||(bike&&(a.Health<35||a.Age>66))||a.Home!=h.Home||a.Age<child.Age+16||!a.FreeForEscort(trip))continue;
                        if(family.ParentIs(a.Id)){adult=k;break;}
                        if(family.Parent==0&&family.OtherParent==0&&adult<0)adult=k;
                    }
                    if(adult<0)continue;
                    var escort=people[adult];
                    escort.CarEscort=car;escort.Pickup=pickup;escort.BikeEscort=bike;escort.Duty=trip;escort.Companion=j-sites[h.Home].Start+1;
                    child.Companion=-(adult-sites[h.Home].Start+1);
                    people[adult]=escort;people[j]=child;
                    if(stats.SchoolEscorts==0||!bike&&!car&&stats.BikeEscorts+stats.CarEscorts==stats.SchoolEscorts)stats.sampleEscort=adult;
                    stats.SchoolEscorts++;
                    if(car){stats.CarEscorts++;stats.DutyDriveMinutes+=2*(trip.Walk+pickup.Walk);}
                    else if(bike){stats.BikeEscorts++;stats.DutyCycleMinutes+=trip.Walk*2;}
                    else stats.DutyWalkMinutes+=trip.Walk*2;
                }
                // Share an existing trip only after school and clinic schedules settle.
                for(int j=first;j<first+h.Members&&j<population;j++){
                    var child=people[j];
                    if(child.Home!=h.Home||child.Age<4||child.Age>=14)continue;
                    relatives.TryGetValue(child.Id,out var kin);
                    for(int pass=0;pass<2&&child.ParkPartner==0;pass++)
                    for(int k=first;k<first+h.Members&&k<population;k++){
                        var adult=people[k];
                        if(kin.ParentIs(adult.Id)!=(pass==0)||!child.JoinPark(ref adult))continue;
                        people[k]=adult;people[j]=child;stats.FamilyOutings++;break;
                    }
                }
            }
            // Build the local employer index only on days with active sites.
            bool active=false;
            for(int i=0;i<count;i++)if(map[buildings[i]].build>0||map[buildings[i]].condition.daysLeft>0){active=true;break;}
            if(active){
                var head=new NativeArray<int>(map.Length,Allocator.Temp);
                var next=new NativeArray<int>(population,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                for(int i=0;i<population;i++){
                    var c=people[i];
                    if(!c.SiteProfessional||c.Work<0||c.Daytime!=c.Work||c.Age<18||c.Absent||
                       c.RegionalJob!=0||c.Duty.Valid||c.match.mode!=0||c.ShiftStart>940||c.ShiftStart+480<540)continue;
                    next[i]=head[c.Work];head[c.Work]=i+1;
                }
                for(int i=0;i<count;i++){
                    int lot=buildings[i],group=sites[lot].Group;
                    if(group==0||map[lot].build==0&&map[lot].condition.daysLeft==0)continue;
                    int work=-1,blocks=0;
                    for(int r=1;r<=24&&work<0;r++){
                        for(int k=0;k<4*r;k++){
                            int dx=math.abs(k-2*r)-r,dz=(r-math.abs(dx))*(k<2*r?1:-1);
                            int x=lot%size+dx,z=lot/size+dz;
                            if((uint)x>=size||(uint)z>=size)continue;
                            int p=x+size*z;
                            if(head[p]!=0&&sites[p].Group==group){work=p;blocks=r;break;}
                        }
                    }
                    if(work<0)continue;
                    int index=head[work]-1;head[work]=next[index];
                    var worker=people[index];
                    int walk=1+(blocks*sizeScale+59)/60;
                    int start=math.max(420,worker.ShiftStart)+12+worker.Id%13+walk;
                    int stay=math.min(worker.Employer==Kind.Offices?60:240,math.min(1080,worker.ShiftStart+480)-start-walk-10);
                    if(stay<30)continue;
                    worker.Duty=new Outing(lot,start,stay,walk,false);
                    people[index]=worker;
                    if(stats.SiteCommutes++==0)stats.sampleCrew=index;stats.DutyWalkMinutes+=2*walk;
                }
                next.Dispose();head.Dispose();
            }
            stats.FestivalGuests=0;
            if(festival){
                for(int i=0;i<population;i++){
                    var guest=people[i];
                    var trip=guest.LeisureTrip;
                    if(guest.Viewing||!trip.Valid)continue;
                    if((trip.Start<=720&&trip.End>720)||(trip.Start<=1130&&trip.End>1130))stats.FestivalGuests++;
                }
            }
            totals[0]=stats;
        }
        const int sizeScale=20; // 16 m block plus an allowance for crossings.
    }
}
