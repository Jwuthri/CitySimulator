using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // -liveParisQA -parisGameQA goes through the real map picker and HUD.
        IEnumerator ParisGameFlight(){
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
            yield return LiveShot("game");
            Check(ParisPlaying&&panel==Panel.None&&branch.StartsWith("Live Paris")&&branch!=s.branch&&sim.Region!=null,"game entry");
            var owner=sim;
            float x=W-764,y=CityBarVisible?38:110;
            foreach(var (key,mode) in new[]{(260,Layer.Pollution),(500,Layer.Traffic),(354,Layer.Water),(430,Layer.Power)}){
                yield return Press(x+key,y);
                Check(panel==Panel.Layers&&layer==mode&&Shader.GetGlobalFloat("_DataLayer")==(int)mode,"layer "+mode);
                yield return LiveShot("game-"+mode);
                if(mode==Layer.Pollution)Check(fieldCount>0,"pollution field");
                if(mode==Layer.Traffic)Check(ParisCounters&&s.traffic.matched>0,"road counters");
                else{
                    yield return Press(W-126,mode==Layer.Pollution?196:410);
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
            yield return Press(W-292,410);
            yield return LiveShot("game-mains");
            Check(ParisOpen&&panel==Panel.Metro&&utilitySection&&trench&&trench.vertexCount>0,"utility section");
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
