using System.Collections;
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
}
