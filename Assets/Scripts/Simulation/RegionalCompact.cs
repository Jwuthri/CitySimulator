using System;
using static System.Math;

namespace Haven
{
    public sealed partial class CityState
    {
        public RegionalCompact compact;
    }

    [Serializable]
    public struct TradingTown
    {
        public int people,jobs,orders;
        public static TradingTown Create(int residents,int work)=>new TradingTown{people=residents,jobs=work,orders=100};

        // A higher employment rate attracts workers. Imported orders fund
        // openings, with slower hiring than closures during a downturn.
        internal void Close(int localRate,int exports,int cycle){
            int rate=100*jobs/Max(1,people);
            people=Clamp(people+people*Clamp(rate-localRate,-12,12)/1800,1000,500000);
            orders=Clamp(100+cycle+exports+(localRate-rate)/2,72,130);
            jobs=Clamp(jobs+jobs*(orders-100)/(orders>100?2600:1800),people/4,people*3/4);
        }
    }

    [Serializable]
    public struct RegionalCompact
    {
        public int start,stamp,partner,ward,funded,ballot,yes,passed,integrity,scandal;
        public int exports,migration,trade,fees,drills,protectedUntil,loss,avoided,disasters,displaced;
        public int eventDay,hazard,impact,recovery,holiday,festivals,chapter,completed;
        public int goal,term,lastGuests,openingTrade,openingHousing;
        public long earnings,expenses;
        public int civicSeats,greenSeats,labourSeats,ordinanceUntil,rollCall,railCredit;
        public int medals,festivalInterval;
        public bool recurring;
        public int Seats=>civicSeats+greenSeats+labourSeats;
        public int Bloc(int id)=>id==0?civicSeats:id==1?greenSeats:labourSeats;
        public int Opposition(int party){
            int a=(party+1)%3,b=(party+2)%3;
            return Bloc(a)>=Bloc(b)?a:b;
        }

        // Three proportional seats per inhabited ward. The incumbent runs
        // on local approval. Other parties compete on unmet needs.
        internal void Poll(CivicLife v,CityStats s){
            if(!Active||v.population?.Length!=4||v.support?.Length!=4)return;
            civicSeats=greenSeats=labourSeats=0;
            for(int wardId=0;wardId<4;wardId++){
                if(v.population[wardId]==0)continue;
                int poll=Clamp(v.support[wardId],0,100);
                int a=25+(100-integrity)/2+(100-s.Scores.Infrastructure)/3;
                int b=25+(100-s.ParkCoverage)/2;
                int c=25+Min(50,100*v.unemployed/Max(1,v.workforce));
                int sum=Max(1,a+b+c-(v.party==0?a:v.party==1?b:c));
                a=v.party==0?poll*sum:a*(100-poll);
                b=v.party==1?poll*sum:b*(100-poll);
                c=v.party==2?poll*sum:c*(100-poll);
                int x=0,y=0,z=0;
                for(int seat=0;seat<3;seat++){
                    if(a*(1+y)>=b*(1+x)&&a*(1+z)>=c*(1+x))x++;
                    else if(b*(1+z)>=c*(1+y))y++;
                    else z++;
                }
                civicSeats+=x;greenSeats+=y;labourSeats+=z;
            }
        }
        public int Ayes=>labourSeats+(integrity>=70?greenSeats:0)+(integrity>=90?civicSeats:0);
        public bool VoteLeases(CityState city,int people){
            if(!Active||Seats==0||people<=0||ordinanceUntil>0&&ordinanceUntil>=city.Day||rollCall>city.Day)return false;
            int cost=4*Price(people,1);
            if(Ayes*2>Seats&&!Spend(city,cost))return false;
            rollCall=city.Day+30;
            bool won=Ayes*2>Seats;
            if(won)ordinanceUntil=city.Day+30;
            CivicLife.Add(ref city.civic.paper,city.Day,won?"Citywide lease aid adopted":"Lease extension defeated",
                $"{Ayes} of {Seats} seats in favor. "+(won?$"All wards covered through day {ordinanceUntil}.":"Review contract integrity before the next vote."));
            return true;
        }
        internal int Grant(int day)=>!Active||day<=0?0:ordinanceUntil>=day?5:funded>=day?ward+1:0;
        public TradingTown coast,hills;
        public bool Active=>start>0;
        public int Scale(int people)=>Clamp(people/5000+1,1,200);
        public static readonly string[] Partners={"No agreement","Bayport","Highfield"};
        public static readonly string[] Hazards={"Clear","Flood","Heatwave","Drought","Storm"};
        public static readonly string[] Chapters={"Sign a trade agreement","Hold a neighborhood festival","Pass a ward budget","Protect the city","Keep the city working","Compact fulfilled"};
        public static readonly string[] Advice={
            "Select a trading partner and complete a monthly settlement.",
            "Fund a park gathering. Let the event day finish.",
            "Choose a district and win a majority in a public vote.",
            "Prepare shelters before the next severe weather event.",
            "Keep employment above the target for 30 days with cash in hand.",
            "Your agreements stay in effect. You can still change partners and renew district funding."
        };
        public static RegionalCompact Begin(int day,int target,int interval){
            return new RegionalCompact{start=day+1,stamp=day,goal=target,term=interval,integrity=100,
                coast=TradingTown.Create(72000,38600),hills=TradingTown.Create(41500,21400),
                eventDay=day+interval,hazard=1,festivalInterval=360};
        }
        // The close advances the warning to the next event. Reconstruct
        // the same weather on either side of that close, including a reload.
        internal int WeatherKind(int day){
            if(!Active||day<start)return 0;
            if(day==eventDay)return hazard;
            int since=day-(eventDay-term);
            if(disasters==0||since<0)return 0;
            int previous=hazard==1?4:hazard-1;
            return since<(previous==3?5:previous==2?3:1)?previous:0;
        }
        internal float Weather(int period,float regular){
            int weather=WeatherKind(period/4);
            return weather==1||weather==4?Max(regular,.97f):weather==2||weather==3?Min(regular,.14f):regular;
        }
        public int WardEffect(int day,int district){
            if(!Active||day<start)return 0;
            int grant=Grant(day);
            return (grant==5||grant==district+1?6:0)-(scandal>=day&&day>0?8:0)-
                (recovery>=day?impact/3:0);
        }
        internal int Orders(int baseline,int day){
            if(!Active)return baseline;
            return Clamp((baseline==0?100:baseline)+(day==stamp?openingTrade:exports-(day<=recovery?impact:0)),55,155);
        }
        internal int Housing(int baseline,int day){
            if(!Active)return baseline;
            return Clamp((baseline==0?100:baseline)+(day==stamp?openingHousing:migration-(day<=recovery?impact:0)),20,170);
        }

        public bool Spend(CityState city,int cost){
            if(cost<=0||city.Money<=cost)return false;
            expenses-=city.ApplyCash(-cost);
            city.civicReceipts-=cost;
            return true;
        }
        public int Price(int people,int action)=>Scale(people)*(action==0?160:action==1?420:action==2?80:240);
        public bool Schedule(CityState city,int people,int action,int district=0){
            if(!Active||people<=0)return false;
            int day=city.Day;
            switch(action){
                case 0:
                    if(holiday>day||!Spend(city,Price(people,0)))return false;
                    holiday=day+3;return true;
                case 1:
                    if(ballot>0||funded>=day&&funded!=0||district<0||district>3||city.civic.population?.Length!=4||
                        city.civic.population[district]==0)return false;
                    ward=district;ballot=day+7;return true;
                case 2:
                    if(integrity>=100||!Spend(city,Price(people,2)))return false;
                    integrity=Min(100,integrity+25);return true;
                case 3:
                    if(protectedUntil>day||!Spend(city,Price(people,3)))return false;
                    protectedUntil=day+term;drills++;return true;
                default:return false;
            }
        }
        internal int ForecastVote(CivicLife v,int district){
            if(v.population?.Length!=4||v.support?.Length!=4)return 0;
            long votes=0,total=0;
            for(int i=0;i<4;i++){
                int local=v.support[i]+(i==district?15:-7)-(100-integrity)/2;
                votes+=(long)Clamp(local,0,100)*v.population[i];total+=v.population[i];
            }
            return (int)(100*votes/Max(1,total)); // basis points
        }

        internal void Close(CityState city,CityStats s){
            int day=city.Day;
            if(!Active||day<=stamp)return;
            // Refresh and reload must use today's opening terms, even after
            // closing a trade month or assessing damage at the end of the day.
            openingTrade=exports-(day<=recovery?impact:0);
            openingHousing=migration-(day<=recovery?impact:0);
            stamp=day;
            bool settled=false,festival=false,won=false,safe=false;
            int scale=Scale(s.Population);
            if(day%30==0){
                int rate=(int)Clamp(100L*s.Employed/Max(1,s.Population),0,100);
                int cycle=(day/30%6-3)*3;
                coast.Close(rate,partner==1?4:0,cycle);
                hills.Close(rate,partner==2?5:0,-cycle);
                var town=partner==1?coast:hills;
                settled=partner!=0&&s.Employed>0;
                exports=settled?Clamp((town.orders-80)/4,0,12):0;
                migration=settled?Clamp(rate-100*town.jobs/town.people,-10,10):0;
                // A connected rail service earns a share of the joint upkeep.
                railCredit=settled?Min(scale*40,s.RegionalCommuters+s.TrainRiders):0;
                trade=settled?Min(s.Employed/4,scale*(partner==1?60:44))*exports:0;
                fees=partner==0?0:scale*(partner==1?175:90)-railCredit;
                if(trade>0){trade=city.ApplyCash(trade);city.civicReceipts+=trade;earnings+=trade;}
                if(fees>0&&!Spend(city,fees)){
                    fees=partner=exports=migration=0;
                    CivicLife.Add(ref city.civic.paper,day,"Trade pact lapses","The city could not cover its infrastructure contribution.");
                }
                if(Grant(day)!=0||partner!=0)integrity=Max(0,integrity-5);
                if(integrity<50&&partner!=0){
                    scandal=day+30;integrity=65;
                    CivicLife.Add(ref city.civic.paper,day,"Council probes contract favoritism","Public trust drops for thirty days. Audit contracts to restore oversight.");
                }
            }
            if(day==holiday){
                lastGuests=s.FestivalGuests;
                festival=lastGuests>0;
                if(festival)festivals++;
                CivicLife.Add(ref city.civic.paper,day,festival?"Neighborhood parks host a holiday":"Park invitations go unanswered",
                    festival?$"{lastGuests:N0} people made time for the park.":"No one could fit a park trip into the day.");
            }
            if(recurring&&holiday>0&&day==holiday+Max(30,festivalInterval)-3){
                if(!Schedule(city,s.Population,0)){
                    recurring=false;
                    CivicLife.Add(ref city.civic.paper,day,"Festival postponed","No funding. Send new invitations to resume.");
                }
            }
            if(ballot>0&&day>=ballot){
                ballot=0;yes=ForecastVote(city.civic,ward);
                won=yes>5000&&Spend(city,Price(s.Population,1));
                if(won){funded=day+30;passed++;}
                CivicLife.Add(ref city.civic.paper,day,CivicLife.Ward(ward)+(won?" wins funding":yes>5000?" lacks funding":" proposal defeated"),
                    $"{yes/100f:F2}% in favor. "+(won?"Local services funded for 30 days.":yes>5000?"Insufficient treasury balance.":"A majority is required."));
            }
            if(day>=eventDay){
                safe=protectedUntil>=day;
                int risk=hazard switch{
                    1=>100-s.Scores.Infrastructure,
                    2=>100-s.ParkCoverage,
                    3=>100-CityScores.Percent(s.WaterCapacity,s.WaterUsed),
                    _=>100-s.Scores.Environment
                };
                int severity=Clamp(8+risk/6,8,25);
                int exposure=Min(s.Population,scale*severity*4);
                displaced=safe?exposure/4:exposure;
                impact=safe?severity/3:severity;
                recovery=day+(safe?3:10);disasters++;
                int cost=scale*severity*45;
                loss=safe?cost/4:cost;avoided=cost-loss;
                loss=-city.ApplyCash(-loss);city.civicReceipts-=loss;expenses+=loss;
                CivicLife.Add(ref city.civic.paper,day,Hazards[hazard]+(safe?" shelters open":" disrupts services"),
                    $"Emergency repairs ${loss:N0}. Estimated displacement {displaced:N0}. Recovery through day {recovery}.");
                eventDay=day+term;hazard=hazard%4+1;
            }
            int prior=medals;
            if(trade>0&&railCredit>0)medals|=1;
            if(festivals>=3)medals|=2;
            if(passed>0&&ordinanceUntil>0)medals|=4;
            if(safe&&disasters>=4&&integrity>=80)medals|=8;
            if(medals!=prior)CivicLife.Add(ref city.civic.paper,day,"Regional distinction earned","See Awards in City Hall.");
            bool success=chapter switch{
                0=>settled&&partner!=0&&trade>0,1=>festival,2=>won,3=>safe,
                4=>city.Money>0&&s.Adults>0&&100L*s.Employed>=goal*(long)s.Adults,_=>false
            };
            if(chapter==4)completed=success?completed+1:0;
            if(success&&(chapter!=4||completed>=30)){
                CivicLife.Add(ref city.civic.paper,day,"Regional compact milestone",Chapters[chapter]);
                chapter++;
            }
        }
    }
}

