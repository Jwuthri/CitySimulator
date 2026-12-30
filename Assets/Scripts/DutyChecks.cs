using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Small deterministic test independent of the selected city's opening census.
        static bool DutyChecks(){
            var job=new DutyJob{
                people=new NativeArray<Citizen>(3,Allocator.TempJob),
                sites=new NativeArray<Site>(64,Allocator.TempJob),
                map=new NativeArray<Tile>(64,Allocator.TempJob),
                buildings=new NativeArray<int>(1,Allocator.TempJob),
                homes=new NativeArray<Household>(1,Allocator.TempJob),
                totals=new NativeArray<CityStats>(1,Allocator.TempJob),
                relatives=new NativeHashMap<int,FamilyMember>(4,Allocator.TempJob),
                market=new NativeArray<MarketReport>(1,Allocator.TempJob),size=8,count=1,population=3
            };
            try{
                var child=new Citizen{Id=2,Home=8,Age=8,School=12,Work=-1,Park=-1,Travel=TravelMode.Walk,Commute=6,StartMinute=485,EndMinute=865};
                var parent=new Citizen{Id=1,Home=8,Age=35,School=-1,Work=-1,Park=-1};
                var worker=new Citizen{Id=3,Home=9,Age=30,School=-1,Work=23,Park=-1,Travel=TravelMode.Car,Commute=10,
                    Employer=Kind.Industry,StartMinute=480,ShiftStart=480,EndMinute=960};
                if(worker.Activity(11)!="At work"||child.Activity(11)!="In class"||worker.Activity(2)!="Sleeping")return false;
                var commuter=worker;commuter.Travel=TravelMode.Bicycle;
                bool bike=false,scooter=false;
                for(int id=1;id<=128;id++){
                    commuter.Id=id;bike|=commuter.Mode=="Bicycle";scooter|=commuter.Mode=="E-scooter";
                }
                if(!bike||!scooter)return false;
                job.market[0]=new MarketReport{Households=1};
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.sites[23]=job.sites[19]=new Site{Group=1};
                job.map[19]=new Tile{kind=Kind.Homes,build=3};
                job.buildings[0]=19;
                job.homes[0]=new Household{Home=8,Members=2};
                job.relatives.Add(2,new FamilyMember{Id=2,Parent=1});
                job.Plan(default).Complete();
                var adult=job.people[0];var crew=job.people[2];
                var s=job.totals[0];
                bool Leg(Citizen c,int a,int b,float minute){
                    return Transit.StreetTrip(ref c,minute/60,out int from,out int to,out float progress,out _)&&
                        from==a&&to==b&&Mathf.Abs(progress-.5f)<.003f;
                }
                var trip=crew.Duty;
                if(s.SchoolEscorts!=1||s.SiteCommutes!=1||s.ExtraWalkingLegs!=4||s.DutyWalkMinutes!=12+trip.Walk*2||
                   !Leg(adult,8,12,482)||!Leg(child,8,12,482)||adult.Destination(486f/60)!=12||
                   !Leg(adult,12,8,491)||adult.Destination(495f/60)!=8||
                   !Leg(crew,23,19,trip.Depart+trip.Walk*.5f)||!Leg(crew,19,23,trip.End+trip.Walk*.5f)||
                   crew.Destination(10)!=19||crew.Destination(15)!=23||crew.Work!=23||!Leg(crew,9,23,475))return false;
                parent.parkVisit=new Outing(15,1080,30,6,false);
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.Plan(default).Complete();
                if(job.totals[0].FamilyOutings!=1||job.people[0].ParkPartner!=2||job.people[1].ParkPartner!=-1||
                   !Leg(job.people[1],8,15,1077)||!Leg(job.people[0],15,8,1113))return false;
                parent.parkVisit=new Outing(15,600,30,6,false);
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.Plan(default).Complete();
                if(job.totals[0].FamilyOutings!=0)return false;
                parent.parkVisit=default;
                parent.shopVisit=new Outing(14,483,12,4,true);
                job.market[0]=new MarketReport{Households=1};
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.sites[19]=new Site{Group=2};
                job.Plan(default).Complete();
                if(job.totals[0].ExtraWalkingLegs!=0)return false;
                parent.shopVisit=default;parent.Health=88;child.Age=14;child.Travel=TravelMode.Bicycle;
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.Plan(default).Complete();
                s=job.totals[0];
                bool cycle=s.SchoolEscorts==1&&s.BikeEscorts==1&&s.ExtraWalkingLegs==0&&s.DutyWalkMinutes==0&&
                    s.DutyCycleMinutes==12&&job.people[0].BikeEscort&&Leg(job.people[0],8,12,482)&&Leg(job.people[0],12,8,491);
                child.Age=10;child.Travel=TravelMode.Car;
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.Plan(default).Complete();
                adult=job.people[0];s=job.totals[0];
                if(!cycle||s.CarEscorts!=1||s.ExtraWalkingLegs!=0||s.DutyDriveMinutes!=24||
                    !adult.CarEscort||!job.people[1].RidingToSchool||!Leg(adult,8,12,482)||!Leg(adult,12,8,491)||
                    !Leg(adult,8,12,859)||!Leg(adult,12,8,868))return false;
                parent.shopVisit=new Outing(14,862,15,4,true);
                job.people[0]=parent;job.people[1]=child;job.people[2]=worker;
                job.Plan(default).Complete();
                return job.totals[0].CarEscorts==0;
            }finally{
                job.people.Dispose();job.sites.Dispose();job.map.Dispose();job.buildings.Dispose();
                job.market.Dispose();job.homes.Dispose();job.totals.Dispose();job.relatives.Dispose();
            }
        }
    }
}
