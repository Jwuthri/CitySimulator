using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParisCrimeFlight(){
            SetSpeed(0);SetSun(14);
            while(preparing!=0||midnightPending||midnightRequested)yield return null;
            localTime=14.25f;
            bool failed=false;
            void Check(bool value,string what){
                if(!value){Debug.LogError("Paris crime failure · "+what);failed=true;}
            }
            yield return null;
            float top=(CityBarVisible?16:88)+50,body=top+37,left=W-364;
            var p=sim.mobility;
            yield return Press(W-228,top+16);
            Check(ParisPlaying&&CrimeVisible&&!p.open&&crime!=null,"open Crime");
            if(crime==null){Application.Quit(1);yield break;}
            int beat=sim.PatrolDestination(14),district=p.PatrolDistrict;
            Check(beat>=0&&district>=0&&crime.data.districts[district].Contains(Grid.Pos(beat%Grid.N,beat/Grid.N))&&
                sim.VehicleGroup(beat)!=0&&beat==sim.PatrolDestination(14),"routable patrol in priority district");
            int[] count=new int[20];
            foreach(var a in crime.alerts)if(a.minute>=780&&a.minute<840)count[a.district]++;
            Check(district>=0&&count[district]>0,"simulated reports in prior hour");
            for(int i=0;i<count.Length&&district>=0;i++)
                if(count[i]>count[district])Check(sim.BeatRoad(crime.data.districts[i])<0,"higher demand outside playable grid");
            try{
                var trains=new ParisTransit(Path.Combine(Application.streamingAssetsPath,"Regions","ParisMainline.bin"));
                new ParisMobility(sim).CheckDisplacements(trains,Check);
            }catch(Exception ex){Check(false,"mobility fixture "+ex);}
            var expected=new[]{94924,7072,7268,18877,3648,13902,2065,25014};
            for(int k=0;k<expected.Length;k++)Check(crime.totals[k]==expected[k],"source totals "+k);
            Check(crime.data.districts[0].current[0]==4710&&crimeMesh&&crimeMesh.vertexCount>500,"source and mesh");
            yield return LiveShot("crime");
            yield return Press(CrimeLabel(7));
            Check(crimeDistrict==7,"select Élysée on map");
            yield return Press(left+80,body+142);
            Check(crimeKind==1&&paintedKind==1,"map burglaries");
            yield return Press(left+241,body+414);
            Check((focus-crime.data.districts[7].Center).magnitude<2,"visit district");
            yield return LiveShot("crime-district");
            var totals=new int[20,8];
            for(int day=0;day<365;day++){
                crime.Schedule(day);
                foreach(var a in crime.alerts)if(a.minute>=0)totals[a.district,a.kind]++;
            }
            for(int i=0;i<20;i++)for(int k=0;k<8;k++)
                Check(totals[i,k]==(crime.data.series[k].simulate?crime.data.districts[i].current[k]:0),"annual calibration");
            crime.Schedule(sim.State.Day);
            var latest=crime.alerts.FindLast(a=>a.minute<=855);
            yield return Press(left+78,body+414);
            yield return Press(left+232,body+19);
            Check(crimeAlerts&&paintedKind==-1,"switch to simulated alerts");
            yield return LiveShot("crime-alerts");
            yield return Press(left+91,body+143);
            Check(crimeDistrict==latest.district&&crimeKind==latest.kind&&
                (focus-crime.data.districts[latest.district].Center).magnitude<2,"open recent report");
            yield return Press(W-97,top+16);
            Check(p.open&&!p.crimeOpen&&!CrimeVisible,"switch to Events");
            Debug.Log("Paris crime QA "+(failed?"failed":"passed")+" · 20 districts · 8 series · 365 game days");
            Application.Quit(failed?1:0);
        }
    }

    // Use an installed outbound service rather than pinning a train number to a
    // particular release of the rolling timetable. Never alter the live session.
    internal sealed partial class ParisTransit
    {
        internal (DateTime day,CityPulse.Row update) TestDeparture(){
            for(var day=first;day<=last;day=day.AddDays(1)){
                ulong mask=1UL<<(day-epoch).Days;
                foreach(var t in trips){
                    if(t.path.inbound||t.path.line.mode==Eurostar||(t.days&mask)==0||
                        t.start<9*3600||t.start>16*3600)continue;
                    int number=BitConverter.ToInt32(raw,t.times-8);
                    var point=t.path.points[0];
                    if(number<=0||point.x<500||point.z<500||point.x>7500||point.z>7500)continue;
                    return (day,new CityPulse.Row{day=day.Year*10000+day.Month*100+day.Day,train=number,delay=900});
                }
            }
            throw new InvalidDataException("Missing daytime SNCF fixture");
        }
    }

    internal sealed partial class ParisMobility
    {
        internal void CheckDisplacements(ParisTransit trains,Action<bool,string> check){
            var (day,delay)=trains.TestDeparture();
            trains.Observe(new CityPulse.Sheet{adjust=new[]{delay}});
            trains.Departures(day,disruptions);
            check(disruptions.Count==1,"match delayed departure");
            var train=disruptions[0];
            int now=train.start+10;
            ApplyDiversions(now);
            check(AffectedTrains==1&&train.end==now+15&&pickupTraffic.Count>0,"delay adds station traffic");
            var cancel=new CityPulse.Row{train=delay.train,day=delay.day,cancel=true};
            trains.Observe(new CityPulse.Sheet{adjust=new[]{cancel,delay}});
            trains.Departures(day,disruptions);
            check(disruptions.Count==1&&disruptions[0].pressure>train.pressure,"cancellation counted once");
            ApplyDiversions(now+30);
            check(AffectedTrains==0&&pickupTraffic.Count==0,"station traffic ends");
            trains.Departures(day.AddDays(2),disruptions);
            check(disruptions.Count==0,"no other service date");
            trains.Observe(null);
            trains.Departures(day,disruptions);
            check(disruptions.Count==0,"expired feed clears disruption");

            var a=train.station;
            var b=a+Vector3.right*1200;
            var docks=new[]{
                new ParisVelib.Dock{position=a,routes=new[]{new ParisVelib.Option{to=1,length=1300}}},
                new ParisVelib.Dock{position=b,routes=Array.Empty<ParisVelib.Option>()}};
            const long stamp=10000;
            int Traffic(int bikes,int slots,int age,int flags=7){
                var frame=new ParisVelib.Snapshot(2){time=stamp};
                frame.Set(0,new ParisVelib.Stock{classic=bikes,reported=stamp,flags=7});
                frame.Set(1,new ParisVelib.Stock{free=slots,reported=stamp-age,flags=flags});
                bikeChoices.Read(docks,frame,stamp);
                ApplyDiversions(now);
                check(BikeSwitches+RoadSwitches==18&&WalkSwitches==6,"conserve displaced riders");
                int total=0;
                foreach(int value in pickupTraffic.Values)total+=value;
                return total;
            }
            Divert(a,now,9,3,goal:b);Divert(a,now,9,3,goal:b);
            int baseline=Traffic(0,6,0);
            check(BikeSwitches==0&&baseline>0,"empty origin");
            check(Traffic(8,4,0)<baseline&&BikeSwitches==4,"shared return slots reduce taxi pressure");
            check(Traffic(3,8,0)<baseline&&BikeSwitches==3,"shared bikes");
            check(Traffic(8,0,0)==baseline&&BikeSwitches==0,"full return dock");
            check(Traffic(8,8,0,3)==baseline&&BikeSwitches==0,"returns closed");
            check(Traffic(8,8,600)==baseline&&BikeSwitches==0,"stale destination");
            Debug.Log("Paris travel fixtures finished · SNCF departures, Vélib’ stock, taxi pressure");
        }
    }
}
