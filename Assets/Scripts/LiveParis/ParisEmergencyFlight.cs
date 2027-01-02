using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParisEmergencyFlight(){
            SetSpeed(0);SetSun(14);
            while(preparing!=0||midnightPending||midnightRequested)yield return null;
            localTime=14.25f;
            yield return null;
            int failures=0,checks=0;
            void Check(bool ok,string label){
                checks++;
                if(!ok){failures++;Debug.LogError("Paris emergency QA failure · "+label);}
            }
            var e=emergency;
            Check(e!=null,"installed response model");
            if(e==null){Application.Quit(1);yield break;}
            e.CheckDispatch(Check);
            Check(wallet.rescueLedger.active&&wallet.rescueLedger.Spent==0&&wallet.rescueLedger.resolved==0,"no charge for initial dispatch history");
            var basis=CashBasis.At(wallet);
            sim.CheckParisBudget(Check);
            Check(e.stations.Count>=10&&e.hospitals.Count>=6&&e.aeds.Count>=40,"mapped facilities");
            Check(e.hospitals.Exists(h=>h.pediatricOnly&&h.pediatric),"child-only ED");
            Check(e.hospitals.Exists(h=>h.samu&&h.smur&&e.UnitCount(h)==1),"mapped mobile team");
            Check(e.health.HasProfile&&e.demand>0,"seasonal demand");
            float x=W-378,y=(CityBarVisible?16:88)+87;
            yield return Press(x+48,y-21);
            Check(EmergencyVisible,"open Rescue");
            yield return LiveShot("emergency");
            yield return Press(x+136,y+121);
            for(int i=0;i<3;i++){
                yield return Press(x+67+110*i,y+158);
                Check(emergencyTab==1&&emergencyGroup==i&&emergencySite!=null&&RescueSites.Contains(emergencySite),"facility "+i);
                if(i==1){
                    for(int j=0;j<e.hospitals.Count&&emergencySite?.samu!=true;j++)
                        yield return Press(x+324,y+194);
                    Check(emergencySite?.samu==true,"inspect SAMU hospital");
                    yield return LiveShot("emergency-hospitals");
                }
            }
            yield return Press(x+301,y+121);
            Check(emergencyTab==3,"sources");
            yield return LiveShot("emergency-sources");
            for(int pass=0;pass<2;pass++){
                for(int i=0;i<3;i++)yield return Press(x+66+110*i,y+423);
                bool on=pass==0;
                Check(e.live!=on&&e.reinforce==on&&e.extraBeds==on,"scenario switches "+pass);
                if(on)Check(e.storm==0&&e.eventLoad==0&&!e.health.Fresh,"baseline");
            }
            yield return Press(x+67,y+121);
            var kinds=new[]{"Fire","Medical","Crash","Flood"};
            int closed=-1;
            foreach(string kind in kinds){
                int n=e.calls.Count;
                yield return Press(x+54+82*System.Array.IndexOf(kinds,kind),y+363);
                Check(e.calls.Count==n+1&&e.calls[^1].kind==kind,"simulate "+kind);
                if(e.calls.Count<=n)continue;
                var c=e.calls[^1];
                Debug.Log($"Paris emergency exercise · {kind} · {c.stage} · {c.road} · {c.path?.Length??0} points");
                if(kind=="Fire"){
                    closed=c.road;
                    Check(e.blocked.Contains(closed)&&sim.mobility.closed.Contains(closed)&&traffic.Conditions.Avoid(closed),"traffic closure");
                    yield return LiveShot("emergency-fire");
                }
            }
            Check(e.calls.Exists(c=>c.station!=null&&c.path?.Length>5),"street response route");
            // Exercise a second property away from the map-centre riverbank.
            e.ExerciseResidentialFire(sim,Check);
            yield return Press(x+176,y+423);
            yield return Press(x+286,y+423);
            Check(wallet.rescueLedger.Spent==0,"no policy charges while paused");
            int before=e.served,admitted=e.admitted;
            for(int i=1;i<=24;i++){
                localTime=14.25f+i/12f;
                yield return null;
            }
            Debug.Log($"Paris emergency run · {e.served-before} arrivals · {e.admitted-admitted} transfers · {e.missed} missed · {e.meanResponse:0.0} min · {e.health.Status}");
            Check(e.served>before&&e.admitted>admitted&&e.meanResponse>0,"mapped crews and handover");
            Check(e.rescued>0,"secondary fire response");
            Check(closed>=0&&!e.blocked.Contains(closed)&&!sim.mobility.closed.Contains(closed)&&!traffic.Conditions.Avoid(closed),"release street");
            Check(e.hospitals.TrueForAll(s=>s.busy>=0&&s.busy<=e.UnitCount(s)),"SMUR capacity");
            Check(e.stations.TrueForAll(s=>s.busy>=0&&s.busy<=e.UnitCount(s)),"unit conservation");
            var b=wallet.rescueLedger;
            Debug.Log($"Paris impact · {b.resolved} resolved · {b.patients} patients · {b.damaged} properties · {b.claims} claims · loss {b.loss} paid {b.paid} city {b.operations}+{b.coverage} · cash gap {basis.Unexplained(wallet)}");
            Check(b.resolved>0&&b.patients>0&&b.before>b.after,"resident consequences");
            Check(b.damaged>0&&b.loss>0&&b.paid>0&&b.paid<=b.loss,"insured damage from dispatch");
            Check(b.coverage==(CitySim.ParisUnitDaily+CitySim.ParisBedDaily)*120/1440&&b.operations>0,"metered coverage and intervention costs");
            Check(basis.Unexplained(wallet)==0,"treasury reconciliation");
            yield return Press(x+219,y+121);
            Check(emergencyTab==2,"Impact tab");
            yield return Press(x+159,y+369);
            Check(b.lastLoss>0&&Mathf.Abs(goalDistance-560)<2,"locate latest repair");
            yield return LiveShot("emergency-impact");
            yield return Press(x+48,y-21);
            Check(!EmergencyVisible,"close");
            Open(Panel.Budget);
            showCash=true;previousMonth=false;
            yield return LiveShot("emergency-cash");
            showCash=false;Close();
            var s=liveParis;
            yield return Press(W-694,(CityBarVisible?16:88)+22);
            for(int j=0;j<10&&!LiveViewer;j++)yield return null;
            yield return Press(HealthTab(W-HealthWidth-16,3));
            Check(s.health.group==3&&s.health.open&&LiveViewer,"open Emergency from data health");
            s.health.Read(s,traffic.gauge,true);
            Check(s.health.rows.Count==5,"emergency data health");
            yield return LiveShot("emergency-data");
            yield return Press(W-76,119);
            yield return Press(W-135,44);
            for(int j=0;j<10&&!s.playing;j++)yield return null;
            Check(ParisPlaying&&emergency==e,"retain response on resume");
            Check(wallet.rescueLedger.Equals(b),"no duplicate effects during feed browsing");
            try{
                DrainResponses();
                sim.CheckParisDamage(Check);
                sim.CheckParisCare(Check);
                sim.CheckParisInsurance(Check);
                sim.CheckParisMortality(Check);
                CheckRescuePersistence(b,Check);
                e.RunCity(sim,b.through-10);
                e.RunCity(sim,b.through);
                Check(wallet.rescueLedger.Equals(b),"rewind and replay cannot debit twice");
                sim.Step();
                sim.CheckParisMortalityAfterDay(Check);
                if(!b.fatal)Check(sim.TryCitizen(b.patient,out var survivor)&&survivor.Health<=b.after+1,
                    "treated resident retains health after day advance");
                Check(sim.ParisDamagedCount>0,"repair persists across midnight");
            }catch(System.Exception ex){Debug.LogException(ex);Check(false,"outcome checks threw");}
            Debug.Log($"Paris emergency QA · {checks-failures}/{checks} passed · {failures} failed");
            Application.Quit(failures==0?0:1);
        }
        void CheckRescuePersistence(ParisRescueLedger b,System.Action<bool,string> check){
            if(!sim.TryCitizen(b.patient,out var c)){check(false,"patient roster");return;}
            // Exercise the real compact file writer in memory without replacing a save slot.
            var sample=new CityState{Day=wallet.Day,Money=wallet.Money,rescueLedger=b,
                parisCarePatients=wallet.parisCarePatients,parisCareDay=wallet.parisCareDay,
                parisPendingDeaths=wallet.parisPendingDeaths,parisRepairs=wallet.parisRepairs,
                ParisRescueRemainder=wallet.ParisRescueRemainder,Citizens=new[]{new CitizenRecord(c)}};
            using var stream=new MemoryStream();
            LargeCitySave.Write(stream,new Snapshot{state=sample});
            stream.Position=0;
            var read=LargeCitySave.Read(stream).state;
            check(read.rescueLedger.Equals(b)&&read.ParisRescueRemainder==sample.ParisRescueRemainder&&
                read.Citizens[0].Health==b.after&&read.parisPendingDeaths?.Length>0&&
                read.parisRepairs?.Length==sim.ParisDamagedCount&&read.parisCarePatients?.Length==sample.parisCarePatients.Length,
                "compact save carries impact, patient, policies, pending deaths and repairs");
        }
    }

    internal sealed partial class ParisEmergency
    {
        internal void ExerciseResidentialFire(CitySim sim,System.Action<bool,string> check){
            uint seed=Geo.Hash((uint)(Mathf.FloorToInt(now)*117+serial));
            foreach(int road in roads){
                if(traffic.Avoid(road)||(RoadPoint(road)-ParisGeo.Centre).sqrMagnitude>1800*1800||
                    !sim.RescueTestAddress(road,seed))continue;
                var c=NewCall("Fire",road,RoadPoint(road),seed);
                c.current=true;Respond(c);Recount();
                check(true,"residential test address");return;
            }
            check(false,"residential test address");
        }
    }

    public sealed partial class CitySim
    {
        internal bool RescueTestAddress(int road,uint seed){
            int lot=ParisExposure(road,seed);
            return lot>=0&&Tiles[lot].kind==Kind.Homes&&ParisCanRepair(Tiles[lot].condition)&&Property(lot).Households>0;
        }
    }
}
