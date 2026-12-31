using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        internal static void CheckCompact(){
            void Require(bool ok,string step){if(!ok)throw new InvalidOperationException("Compact "+step);}
            Require(CitySim.PopulationCapacity(1000000)>=1051000&&CitySim.PopulationCapacity(1048577)<1200000&&
                CitySim.PopulationCapacity(0,512)==512,"resident and ledger growth");
            var underpass=new RaisedSpan{axis=0,radius=6,height=13,start=2,end=2,tunnel=true};
            var savedSpan=JsonUtility.FromJson<RaisedSpan>(JsonUtility.ToJson(underpass));
            Require(savedSpan.tunnel&&savedSpan.Elevation(0)==-6.5f&&savedSpan.Elevation(6)==0&&
                savedSpan.Grade<=10&&savedSpan.Clearance>=5.1f,"tunnel profile");
            var employer=new Operations{Capital=5000,LastMonth=new OperatingTotals{Days=30,Profit=800},
                Today=new OperatingTotals{Days=1,Profit=-10}};
            Require(CitySim.SuspendedPosts(100,15,92,employer)==10,"profitable employer reopening");
            Require(CitySim.SuspendedPosts(100,0,70,employer)==25,"deep contraction");
            employer.LastMonth.Profit=-1000;
            Require(CitySim.SuspendedPosts(100,15,92,employer)==18,"loss-making employer");
            var leases=new HousingJob{MapSide=16,LeaseWard=1,CenterX=8,CenterZ=8};
            var tenant=new Household{Home=1,Unit=1,Tenure=2,Income=1200,Savings=900,Arrears=1};
            Require(!leases.TryWardLease(ref tenant,1200),"arrears");
            tenant.Arrears=0;tenant.Home=13;
            Require(!leases.TryWardLease(ref tenant,1200),"ward boundary");
            tenant.Home=1;
            Require(leases.TryWardLease(ref tenant,1200)&&tenant.Savings==100&&tenant.Paid==800&&
                tenant.MonthsLeft==12&&!tenant.Homeless,"shared lease deposit");
            var city=new CityState{Money=100000};
            city.civic.population=new[]{100,100,100,100};
            city.civic.support=new[]{65,60,60,70};
            var stats=new CityStats{Population=400,Employed=240,Adults=300,ParkCoverage=80,FestivalGuests=30};
            ref var c=ref city.compact;
            Require(!c.Active&&c.Housing(0,1)==0&&c.Orders(0,1)==0,"legacy defaults");
            c=RegionalCompact.Begin(0,65,90);
            c.partner=1;
            Require(c.Schedule(city,400,3)&&!c.Schedule(city,400,3),"no duplicate readiness");
            for(int day=1;day<=120;day++){
                city.Day=day;
                int orders=c.Orders(100,day),homes=c.Housing(100,day);
                c.Close(city,stats);
                Require(orders==c.Orders(100,day)&&homes==c.Housing(100,day),"reload pricing");
                var before=city.Money;
                c.Close(city,stats);
                Require(before==city.Money,"duplicate settlement");
                if(day==30)Require(c.chapter==1&&c.Schedule(city,400,0),"trade");
                if(day==33)Require(c.chapter==2&&c.Schedule(city,400,1,2),"festival");
                if(day==40)Require(c.chapter==3&&c.WardEffect(day,2)>0&&c.WardEffect(day,0)==0,"vote");
                if(day==60)city.compact=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city)).compact;
                if(day==90)Require(city.compact.avoided>0&&city.compact.chapter==4&&c.WeatherKind(90)==1&&c.WeatherKind(91)==0,"shelter");
            }
            Require(city.compact.chapter==5&&city.compact.disasters==1,"completion");
            Require(city.Money-100000==city.compact.earnings-city.compact.expenses&&
                city.Money-100000==city.civicReceipts,"balances");
            city.civic.support=new[]{15,15,15,15};
            Require(city.compact.Schedule(city,400,1,1),"repeat ballot");
            city.Day+=7;city.compact.Close(city,stats);
            Require(city.compact.passed==1&&city.compact.yes<5000,"opposition");
            c.integrity=20;
            c.Poll(city.civic,stats);
            Require(c.Seats==12&&c.Opposition(0)!=0&&c.Ayes<=6&&c.VoteLeases(city,400)&&c.ordinanceUntil==0,"assembly opposition");
            city.Day+=30;c.integrity=100;
            Require(c.VoteLeases(city,400)&&c.Grant(city.Day+30)==5&&c.Grant(city.Day+31)==0&&!c.VoteLeases(city,400),"binding ordinance");
            stats.TrainRiders=50;c.recurring=true;c.festivalInterval=30;c.holiday=city.Day-26;
            city.Day++;c.Close(city,stats);
            Require(c.holiday==city.Day+3,"repeat invitations");
            city.Day=180;c.Close(city,stats);
            Require(c.railCredit==40&&c.fees==135&&(c.medals&5)==5,"rail credit and awards");
            var m=new CommuteMemory{FailedLeg=3};
            m.EndDay();
            Require(m.Detour==3&&m.FailedLeg==0,"transfer memory");
            for(int i=0;i<4;i++)m.EndDay();
            Require(m.Detour==0,"transfer recovery");
            Debug.Log("Compact checks passed");
        }

        IEnumerator CompactFlight(){
            CheckCompact();
            rate=0;fastDays=true;
            var root=Path.GetDirectoryName(Application.consoleLogPath);
            IEnumerator Picture(string name){
                yield return null;yield return new WaitForEndOfFrame();
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(root,name+".png"),image.EncodeToPNG());
                Destroy(image);
                yield return null;
            }
            OpenHall();
            var preview=Picture("invitation");while(preview.MoveNext())yield return preview.Current;
            Close();
            wallet.compact=RegionalCompact.Begin(wallet.Day,65,90);
            wallet.compact.partner=2;
            if(!wallet.compact.Schedule(wallet,sim.Stats.Population,3))throw new InvalidOperationException("No shelter budget");
            for(int d=1;d<=121;d++){
                localTime=23;rate=3;TickClock(1f/64,true);rate=0;
                do{yield return null;}while(midnightPending||midnightRequested);
                var c=wallet.compact;
                if(c.stamp!=d||wallet.Day!=d)throw new InvalidOperationException("Compact day drift");
                if(d==30&&!wallet.compact.Schedule(wallet,sim.Stats.Population,0))
                    throw new InvalidOperationException("No festival budget");
                if(d==33){
                    int ward=0;
                    for(int i=1;i<4;i++)if(c.ForecastVote(wallet.civic,i)>c.ForecastVote(wallet.civic,ward))ward=i;
                    if(!wallet.compact.Schedule(wallet,sim.Stats.Population,1,ward))throw new InvalidOperationException("Missing voters");
                }
                if(d%30==0||d==33||d==40){
                    Debug.Log($"Compact day {d} chapter {c.chapter} guests {c.lastGuests} yes {c.yes} fees {c.fees} savings {c.avoided} cash {wallet.Money}");
                    if(!CheckRideSeats())throw new InvalidOperationException("Compact seat audit");
                }
                if(d==90||d==94){
                    int displaced=0;
                    foreach(var stay in wallet.evacuees??Array.Empty<Evacuation>())
                        if(stay.until>0){
                            if(!stay.shelter||stay.host<0)throw new InvalidOperationException("Missing climate shelter");
                            displaced+=stay.members;
                        }
                    if(c.displaced==0||displaced!=(d==90?c.displaced:0))throw new InvalidOperationException("Shelter roster drift");
                    Debug.Log($"Compact shelters day {d} residents {displaced}");
                }
                if(d==90){
                    OpenHall();
                    for(hallTab=0;hallTab<8;hallTab++){
                        var shot=Picture("hall-"+hallTab);while(shot.MoveNext())yield return shot.Current;
                    }
                    Close();
                }
            }
            if(wallet.compact.chapter!=5||wallet.compact.lastGuests==0||wallet.compact.avoided==0)
                throw new InvalidOperationException("Compact goals incomplete");
            Debug.Log("Compact finished");Application.Quit();
        }
    }
}

