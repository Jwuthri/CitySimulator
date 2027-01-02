using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // -liveParisQA -parisGameQA goes through the real map picker and HUD.
        IEnumerator ParisGameFlight(){
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisLocalQA")>=0){
                yield return ParisLocalFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisEmergencyQA")>=0){
                yield return ParisEmergencyFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-dataHealthQA")>=0){
                yield return DataHealthFlight(liveParis);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisCrimeQA")>=0){
                yield return ParisCrimeFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-psgShow")>=0){
                yield return ParisMatchReport();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisEventQA")>=0){
                yield return ParisEventFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rainGameQA")>=0){
                yield return RainGameFlight();yield break;
            }
            var s=liveParis;
            bool failed=false;
            void Check(bool ok,string note){
                if(!ok){failed=true;Debug.LogError("Paris game QA failed · "+note);}
            }
            var sample=ParisPower.Parse(@"{""results"":[
                {""code_insee_region"":""11"",""date_heure"":""2026-12-31T12:00Z"",""consommation"":8500,""ech_physiques"":6700},
                {""code_insee_region"":""11"",""date_heure"":""2026-12-31T08:00Z"",""consommation"":null,""ech_physiques"":0},
                {""code_insee_region"":""11"",""date_heure"":""2026-12-31T07:45Z"",""consommation"":9637,""ech_physiques"":9137}]}",
                new DateTimeOffset(2026,12,31,9,0,0,TimeSpan.Zero).ToUnixTimeSeconds());
            Check(sample.Item1.Hour==8&&sample.Item2==9637&&sample.Item3==9137,"regional power parser");
            var model=s.utilities;
            Check(model!=null,"packaged Paris utilities");
            if(model==null){Application.Quit(1);yield break;}
            if(CityRendering.Measure){yield return CityRenderFlight(true);yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisFlowPerf")>=0){
                yield return ParisFlowPerformance(model);yield break;
            }
            double water=0,grid=0,local=0;
            foreach(var site in model.sites){
                if(site.Water)water+=site.load;
                else if(site.kind==1)grid+=site.load;
                else local+=site.load;
            }
            Check(Math.Abs(water-model.litres)<.1&&Math.Abs(grid-model.kilowatts)<1&&Math.Abs(local-grid)<1,"source balance");
            Check(Math.Abs(water*31.6224-150800)<1&&Math.Abs(grid*8.76-11113120.756)<2,"annual consumption");
            foreach(bool wet in new[]{false,true}){
                float sum=0;
                for(int i=0;i<96;i++)sum+=model.Factor(wet,i*.25f);
                Check(Math.Abs(sum-96)<.001&&model.Factor(wet,8)>model.Factor(wet,3),"daily demand");
            }
            using(var test=new ParisPower{at=sample.Item1,demand=sample.Item2}){
                long at=test.at.ToUnixTimeSeconds();
                Check(!test.Recent(at-1)&&test.Recent(at)&&!test.Recent(at+10801),"RTE time window");
            }
            Debug.Log($"Paris demand QA · {water:F1} L/s · {grid:F1} kW · {local:F1} kW at transformers");
            yield return LiveShot("game");
            Check(ParisPlaying&&panel==Panel.None&&branch.StartsWith("Live Paris")&&branch!=s.branch&&sim.Region!=null,"game entry");
            var owner=sim;
            float x=W-764,y=CityBarVisible?38:110;
            foreach(var (key,mode) in new[]{(260,Layer.Pollution),(500,Layer.Traffic),(354,Layer.Water),(430,Layer.Power)}){
                yield return Press(x+key,y);
                Check(panel==Panel.Layers&&layer==mode&&Shader.GetGlobalFloat("_DataLayer")==(int)mode,"layer "+mode);
                yield return LiveShot("game-"+mode);
                if(Utility(mode)){
                    bool wet=mode==Layer.Water;
                    Check(ParisNetworks&&model.Count>0,"draw "+mode);
                    Debug.Log($"Paris demand QA · {mode} · {model.Count} segments · scale {ParisFactor(wet):F3}");
                    float top=Mathf.Max(100,y+30);
                    yield return Press(W-95,top+174);
                    Check(!ParisNetworks&&model.coverage,"game coverage "+mode);
                    if(wet)yield return LiveShot("game-coverage");
                    yield return Press(W-204,377);
                    Check(ParisNetworks&&!model.coverage,"restore "+mode);
                    var start=focus;
                    float range=distance,yaw=angle,pitch=tilt;
                    yield return Press(273,620);
                    yield return LiveShot("game-local-"+mode);
                    Check(distance<200&&model.Inspect(focus,3,out var line)&&line.Water==wet&&line.load>0,"inspect "+mode);
                    yield return Press(W-218,top+174);
                    int supply=wet?model.waterSite:model.powerSite;
                    Check(supply>=0&&(focus-model.sites[supply].p).sqrMagnitude<1,"locate "+mode);
                    yield return LiveShot("game-source-"+mode);
                    yield return Press(W-292,top+345);
                    yield return LiveShot("game-overview-"+mode);
                    Check(distance>7000&&model.Count>0&&model.Inspect(focus,550,out _),"central overview "+mode);
                    LiveLook(ParisGeo.Centre,14000,0,80);
                    yield return LiveShot("game-wide-"+mode);
                    // This camera includes the central survey and most of
                    // the region. Only blocks outside the frame are omitted.
                    Check(model.Count>model.Total(wet)*.75f,"full network at maximum zoom "+mode);
                    yield return Press(W-126,top+345);
                    yield return LiveShot(wet?"game-ceinture":"game-transformer");
                    Check(wet?distance==875:model.sites[model.powerSite].kind==2,"network detail "+mode);
                    LiveLook(start,range,yaw,pitch);
                    yield return null;
                }
                if(mode==Layer.Pollution)Check(fieldCount>0,"pollution field");
                if(mode==Layer.Traffic)Check(ParisCounters&&s.traffic.matched>0,"road counters");
                else{
                    yield return Press(W-126,Mathf.Max(100,y+30)+(mode==Layer.Pollution?96:310));
                    Check(s.layers?.active!=null&&s.pinLayer==mode,"public catalogue "+mode);
                    float limit=Time.realtimeSinceStartup+10;
                    while(s.layers.feed.Busy&&Time.realtimeSinceStartup<limit)yield return null;
                    yield return LiveShot("game-pins-"+mode);
                    Debug.Log($"Paris game QA · {mode} · {s.layers.places.Count} locations · {s.layers.feed.Status(s.data.now)}");
                    if(s.pins.Count>2&&s.layers.places.Count>0){
                        yield return Press(s.pins[2]);
                        Check(s.layers.selected!=null&&panel==Panel.Layers&&!s.map,"inspect pin "+mode);
                        yield return LiveShot("game-detail-"+mode);
                    }
                }
            }
            Debug.Log($"Paris game QA · {s.power.Reading(s.data.now)} · {s.seine?.GaugeText(s.data.now)} · PM2.5 {s.pulse.air?.value}");
            yield return Press(W-292,Mathf.Max(100,y+30)+310);
            yield return LiveShot("game-mains");
            Check(ParisOpen&&panel==Panel.Metro&&utilitySection&&ParisNetworks&&model.Count>0,"utility section");
            foreach(bool wet in new[]{false,true}){
                var closest=model.Nearby(focus,wet);
                Check((closest-focus).magnitude<distance*.22f&&model.Inspect(closest,2,out var branchLine)&&branchLine.Water==wet,
                    "both utilities in section "+wet);
            }
            yield return Press(W-478,Mathf.Max(100,y+30)+100);
            yield return Press(x+350,y);
            yield return Press(x+177,y);
            Check(ParisOpen&&panel==Panel.Metro&&s.transit.localNetwork.active.Count>0,"metro and timetable");
            yield return LiveShot("game-metro");
            yield return Press(W-575,Mathf.Max(100,y+30)+140);
            SetSpeed(0);
            yield return LiveShot("game-cabin");
            Check(cabinActive&&InsideView&&subject.Network>=Passengers.M&&subject.Network<Passengers.S,"inside metro");
            preferCabin=false;PickTool(0);
            yield return null;yield return null;
            var hours=cityHours;
            yield return Press(x+582,y);
            Check(LiveViewer,"feeds browser");
            yield return LiveShot("game-feeds");
            yield return Press(W-145,45);
            Check(ParisPlaying&&sim==owner&&cityHours==hours,"resume same city and clock");
            yield return Press(x+678,y);
            Check(leaveAction!=null,"unsaved return guard");
            if(leaveAction!=null)DecideLeave(false);
            yield return null;yield return null;
            Check(liveParis==null&&tiles==s.previous.tiles&&city==s.previous.city&&history.Count==s.undo.Length&&branch==s.branch,"restore");
            Debug.Log("Paris game QA finished · "+(failed?"failed":"passed"));
            Application.Quit(failed?1:0);
        }
    }
}
