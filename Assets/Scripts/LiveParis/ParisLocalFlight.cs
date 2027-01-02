using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParisLocalFlight(){
            SetSpeed(0);SetSun(14);
            while(preparing!=0||midnightPending||midnightRequested)yield return null;
            localTime=14.25f;
            yield return null;
            int failures=0,checks=0;
            void Check(bool ok,string label){
                checks++;
                if(!ok){failures++;Debug.LogError("Paris districts QA failure · "+label);}
            }
            var d=sim.localParis;
            Check(d!=null&&emergency!=null&&Array.TrueForAll(d.layers,l=>l!=null),"installed district layers");
            if(failures>0){Application.Quit(1);yield break;}
            var basis=CashBasis.At(wallet);
            foreach(var l in d.layers){
                try{l.Check(Check);}
                catch(Exception ex){Debug.LogException(ex);Check(false,l.source+" checks");}
                Debug.Log($"Paris districts QA · {l.source} · {l.points.Count} sites · {l.status}");
            }
            float x=W-378,y=(CityBarVisible?16:88)+87;
            yield return Press(x-58,y-21);
            Check(LocalVisible,"open districts");
            int first=districtSite;
            if(districtTestPin.width>0)yield return Press(districtTestPin);
            Check(first!=districtSite,"inspect a marker");
            float crashes=d.Risk.DailyCrashes(0);
            for(int i=0;i<5;i++){
                yield return Press(x+45+i*66,y+60);
                var l=d.layers[i];
                Check(LocalVisible&&districtTab==i&&!string.IsNullOrEmpty(l.title)&&!string.IsNullOrEmpty(l.summary),"select "+districtTabs[i]);
                int site=districtSite;
                yield return Press(x+194,y+289);
                Check(districtSite==(site+1)%l.points.Count,"next "+districtTabs[i]);
                yield return Press(x+38,y+289);
                Check(districtSite==site,"previous "+districtTabs[i]);
                yield return Press(x+165,y+359);
                Check(l.policy&&wallet.districtPolicies==(2<<i)-1,"toggle "+l.action);
                yield return LiveShot("districts-"+i);
            }
            yield return Press(x+284,y+289);
            Check(Mathf.Abs(goalDistance-980)<1,"locate");
            Check(wallet.districtSpending==0&&d.Daily==340,"paused policies");
            Check(d.Risk.DailyCrashes(0)<crashes,"calming changes crash generator");
            var c=d.Cooling;
            var health=emergency.health;
            float Hot(bool policy){
                c.policy=policy;
                c.Tick(1140,1798912800,38,0,false);
                health.Update(null,1798912800,sim.mobility.date,38,0,0,true,c.HeatRelief);
                return health.HeatDemand;
            }
            float heat=Hot(false),cool=Hot(true);
            Debug.Log($"Paris districts QA · 38 C at 19h · heat demand increment {heat:P2} to {cool:P2}");
            Check(heat>cool&&cool>0,"cooling reduces heat calls");
            health.Update(null,1798912800,sim.mobility.date,38,0,0,false,c.HeatRelief);
            Check(health.HeatDemand==0,"rescue baseline excludes live heat");
            for(int i=1;i<=24;i++){
                localTime=14.25f+i/12f;
                yield return null;
            }
            yield return null;
            int affected=0;
            foreach(var l in d.layers)foreach(var p in l.pressure)
                if(p.Value>0&&sim.mobility.pressure.TryGetValue(p.Key,out int value)&&value>=p.Value)affected++;
            Check(affected>0,"street or charging queues contribute to traffic");
            var s=liveParis;
            float basePower=s.power.Recent(s.data.now)?s.power.demand/s.utilities.regionalMW:s.utilities.Factor(false,localTime);
            Check(d.Charging.PowerKW>0&&ParisFactor(false)>basePower&&ParisFactor(true)==s.utilities.Factor(true,localTime),"EV cable demand");
            Debug.Log($"Paris districts QA · {affected} pressure contributions · {d.Charging.PowerKW:F1} kW · {d.Charging.status} · paid {wallet.districtSpending} · gap {basis.Unexplained(wallet)}");
            Check(wallet.districtSpending==d.Daily*120/1440&&wallet.districtFraction==d.Daily*120%1440,"120 minutes proportional charge");
            Check(basis.Unexplained(wallet)==0,"balanced city cash");
            try{CheckDistrictSave(Check);}
            catch(Exception ex){Debug.LogException(ex);Check(false,"district save failed");}
            long spent=wallet.districtSpending;
            localTime-=.25f;yield return null;
            localTime+=.25f;yield return null;
            Check(wallet.districtSpending==spent,"rewind cannot charge twice");
            yield return Press(x+48,y-21);
            Check(!LocalVisible&&EmergencyVisible,"switch to Rescue");
            yield return Press(x+48,y-21);
            Open(Panel.Budget);showCash=true;previousMonth=false;
            yield return LiveShot("districts-cash");
            showCash=false;Close();
            yield return Press(W-694,(CityBarVisible?16:88)+22);
            for(int j=0;j<10&&!LiveViewer;j++)yield return null;
            yield return Press(HealthTab(W-HealthWidth-16,4));
            Check(s.health.group==4&&s.health.open&&LiveViewer&&s.health.rows.Count==6,"district source panel");
            yield return Press(W-HealthWidth+80,220+Mathf.Min(48,(H-415)/10)*5.5f);
            Check(s.health.selected==5,"inspect connector freshness");
            yield return LiveShot("districts-data");
            Debug.Log($"Paris districts QA · {checks-failures}/{checks} passed · {failures} failed");
            Application.Quit(failures==0?0:1);
        }
        void CheckDistrictSave(Action<bool,string> check){
            var sample=new CityState{Citizens=new CitizenRecord[1],districtPolicies=wallet.districtPolicies,districtThrough=wallet.districtThrough,
                districtSpending=wallet.districtSpending,districtFraction=wallet.districtFraction};
            using var stream=new MemoryStream();
            LargeCitySave.Write(stream,new Snapshot{state=sample});
            stream.Position=0;
            var read=LargeCitySave.Read(stream).state;
            check(read.districtPolicies==31&&read.districtThrough==sample.districtThrough&&
                read.districtSpending==sample.districtSpending&&read.districtFraction==sample.districtFraction,"compact district save");
        }
    }
}
