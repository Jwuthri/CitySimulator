using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;
using Drains=Haven.LiveDrainage;

namespace Haven
{
    public sealed partial class Mayor
    {
        void OpenDrainage(LiveParisSession s){
            if(s.map||s.tracking)LiveHome();
            s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();s.layers?.Clear();
            s.road=null;s.incident=s.flight=null;s.pan=false;s.tab=9;s.page=0;
            s.drains.overlay=true;s.drains.selected=-1;
            s.drains.storm.active=s.drains.storm.playing=false;
            if(s.playing)s.browse=true;
        }
        void DrainageLook(LiveParisSession s,int index,bool close){
            var d=s.drains;
            if(index<0)return;
            ref var f=ref d.items[index];
            var p=f.Nearest(focus);
            if(!LiveSurveyed(p))return;
            d.selected=index;
            d.overlay=!close;
            s.map=s.pan=false;destination=null;
            float range=close?9:f.Point?66:275;
            s.pulse.Terrain(range);
            LiveLook(p,range,close?27:0,close?61:76);
        }
        void DrainageBoard(LiveParisSession s,float x,float y){
            var d=s.drains;
            Txt(R(x,y,224,32),"Sewers & drains",19,White,true);
            if(!s.map&&Button(R(x+226,y,116,32),"Overview")){LiveHome();d.overlay=true;d.selected=d.storm.selected=-1;}
            y+=39;
            var storm=d.storm;
            if(HudTab(R(x,y-4,165,28),"Mapped assets",!storm.active)){
                storm.active=storm.playing=false;d.overlay=true;
            }
            if(HudTab(R(x+170,y-4,172,28),"Rain & flooding",storm.active)){
                storm.active=true;d.overlay=true;d.selected=-1;
            }
            y+=27;
            if(s.map){
                if(Button(R(x,y,342,35),"View drainage in 3D"))LiveMap(false);
                return;
            }
            if(storm.active){StormBoard(s,x,y);return;}
            Txt(R(x,y,342,21),"Partial survey",13,Mint,true);
            Txt(R(x+222,y,118,21),"Go to nearest",13,Mint,true,2);
            y+=25;
            for(int i=0;i<d.counts.Length;i++){
                if(d.counts[i]==0)continue;
                var c=Drains.Colors[i];
                bool node=i>=(int)Drains.Kind.Access;
                Fill(R(x+2,y+(node?11:15),node?12:18,node?12:4),c,node?6:2);
                Txt(R(x+27,y,161,33),Drains.Labels[i],14,White,true);
                string total=node?d.counts[i].ToString("N0"):d.lengths[i]<1000?$"{d.lengths[i]:N0} m":$"{d.lengths[i]/1000:N1} km";
                Txt(R(x+165,y,99,33),total,13,LiveMuted,true,2);
                if(Button(R(x+273,y+2,68,30),"Find"))DrainageLook(s,d.Nearest(i,focus),false);
                y+=36;
            }
            y+=9;
            Fill(R(x,y,342,1),Line);
            y+=12;
            if(d.selected<0){
                Txt(R(x,y,342,24),d.overlay?"Click a line or dot to inspect it.":"Enable the overlay to inspect features.",14,White,true);
                Txt(R(x,y+26,342,24),s.Paris?"Paris · OSM and Hauts-de-Seine collectors":
                    s.place.id==12?"Waternet · Amsterdam":s.place.id==6?"SFPUC and OpenStreetMap":
                    s.place.id==7?"NYC DEP and OpenStreetMap":"© OpenStreetMap contributors",13,LiveMuted);
                if(d.counts[(int)Drains.Kind.Unknown]>0)
                    Txt(R(x,y+52,342,24),"Unclassified covers may serve other utilities.",13,LiveMuted);
                return;
            }
            ref var f=ref d.items[d.selected];
            Txt(R(x,y,342,25),Drains.Labels[(int)f.kind],16,Drains.Colors[(int)f.kind],true);
            Txt(R(x,y+26,342,23),ParisShort(f.label,43),14,White,true);
            Txt(R(x,y+51,342,23),Drains.Sources[f.source],13,LiveMuted);
            Txt(R(x,y+76,342,23),s.place.Coordinates(f.Center),13,LiveMuted);
            if(Button(R(x,y+106,164,32),"Locate"))DrainageLook(s,d.selected,false);
            if(Button(R(x+171,y+106,171,32),"Street view"))DrainageLook(s,d.selected,true);
        }
        IEnumerator DrainageFlight(LiveParisSession s){
            var d=s.drains;
            if(d==null){
                Debug.Log("Drainage unavailable · "+s.place.name);
                Application.Quit(s.place.id==11?0:1);yield break;
            }
            yield return null;
            s.daylight=true;
            yield return Press(W-LiveWidth+151,115);
            bool ok=s.Drainage;
            if(s.Paris){
                ResumeParis(s);
                yield return null;
                float y=CityBarVisible?38:110;
                yield return Press(W-410,y);
                yield return Press(W-245,Max(100,y+30)+345);
                yield return null;
                Debug.Log($"Drainage QA · Water shortcut · {s.Drainage&&!s.playing}");
                ok&=s.Drainage&&!s.playing;
                if(s.playing)BrowseParis(s);
                OpenDrainage(s);
            }
            int row=0;
            for(int i=0;i<d.counts.Length;i++){
                if(d.counts[i]==0)continue;
                yield return Press(W-LiveWidth+302,304+row++*36);
                yield return null;
                bool found=d.selected>=0&&(int)d.items[d.selected].kind==i&&d.Visible>0;
                Debug.Log($"Drainage QA · {s.place.name} · {Drains.Labels[i]} · {d.counts[i]} · {d.Visible} drawn · found {found}");
                ok&=found;
                if(found&&(i==0||i==6))yield return LiveShot("drainage-"+i);
            }
            int nearest=d.Nearest((int)Drains.Kind.Inlet,focus);
            if(nearest<0)nearest=d.Nearest((int)Drains.Kind.Unknown,focus);
            if(nearest>=0){
                DrainageLook(s,nearest,false);
                yield return null;yield return null;
                var p=d.items[nearest].a;
                var at=cam.WorldToScreenPoint(s.pulse.atlas?.life?.Raised(p)??p);
                ok&=d.Pick(cam,s.pulse.atlas?.life,at,10)>=0;
                DrainageLook(s,nearest,true);
                yield return LiveShot("drainage-street");
            }
            yield return Press(W-LiveWidth+245,244);
            var storm=d.storm;
            float deadline=Time.realtimeSinceStartup+35;
            while(storm.active&&storm.result==null&&storm.issue==null&&Time.realtimeSinceStartup<deadline)yield return null;
            ok&=storm.Current!=null;
            if(storm.Current!=null){
                var m=storm.result;var f=storm.Current;
                Debug.Log($"Storm QA · {s.place.name} · {m.links} links · {m.roads.Length} roads · peak {m.peak} · {f.overflow} overflows · {f.flooded} pools · {f.surface:F2} m3 · {m.residual:E2} balance error");
                ok&=m.frames[29].runoff>0&&storm.step==m.peak;
                foreach(var sample in m.frames){
                    ok&=sample.surface<=f.surface&&sample.peak<=.1501f;
                    for(int j=0;j<m.nodes.Length;j++)
                        ok&=sample.flux[j]>=0&&sample.flux[j]<=m.nodes[j].capacity*1.0001f&&
                            sample.spill[j]>=0&&sample.depth[j]>=0;
                }
                if(s.Paris){
                    ok&=f.flooded>0&&f.overflow>0&&f.surface>m.frames[29].surface;
                    var dry=new StormFlow.Rain{city=s.place.id,start=m.rain.start,minutes=60,
                        gauges=new[]{new StormFlow.Gauge{mm=new float[3]}}};
                    var control=new StormFlow(d,MappedStreets.For(RealRegion.Current),s.pulse.atlas?.life,s.place,dry);
                    foreach(var frame in control.frames)
                        ok&=frame.runoff==0&&frame.outflow==0&&frame.surface==0&&frame.overflow==0;
                }
                yield return Press(W-LiveWidth+6,375);
                ok&=storm.step==0;
                yield return Press(W-LiveWidth+175,434);
                ok&=storm.step==1;
                yield return Press(W-LiveWidth+270,434);
                ok&=storm.step==m.peak;
                if(storm.hotspots.Count>0){
                    yield return Press(W-LiveWidth+60,580);
                    ok&=storm.selected>=0;
                }else if(m.links>0){
                    int j=System.Array.FindIndex(f.flux,v=>v>0);
                    if(j>=0)StormLook(s,j);
                }
                yield return LiveShot("storm-peak");
                ok&=d.Visible>0;
                if(storm.selected>=0){
                    var point=storm.Position(storm.selected);
                    var screen=cam.WorldToScreenPoint(s.pulse.atlas?.life?.Raised(point)??point);
                    ok&=d.Pick(cam,s.pulse.atlas?.life,screen,10)>=0;
                }
                if(s.Paris){
                    s.pulse.Terrain(850);
                    LiveLook(focus,850,0,76);
                    yield return LiveShot("storm-area");
                }
                if(f.flooded>0){
                    yield return Press(W-LiveWidth+184,580);
                    yield return LiveShot("storm-street");
                    var water=storm.flood;
                    int drivers=0,walkers=0,stops=0,waiting=0,wakes=0;
                    for(int tick=0;tick<75;tick++){
                        drivers=Max(drivers,water.cars);walkers=Max(walkers,water.walkers);
                        stops=Max(stops,water.stopped);waiting=Max(waiting,water.waiting);
                        wakes=Max(wakes,water.Wakes);yield return null;
                    }
                    Debug.Log($"Flood street QA · {s.place.name} · patches {water.patches} · cars {drivers} · stops {stops} · pedestrians {walkers} · waiting {waiting} · wakes {wakes} · water {water.At(focus):F3} m");
                    ok&=!d.overlay&&distance<20&&water.patches>0&&water.At(focus)>=.01f;
                    yield return Press(W-LiveWidth+297,580);
                    yield return LiveShot("storm-next");
                    yield return Press(W-LiveWidth+184,580);
                    ok&=d.overlay&&distance>100;
                    yield return Press(W-LiveWidth+66,244);
                    ok&=!storm.active;
                }
            }else Debug.LogError("Storm QA missing · "+storm.issue);
            if(ok&&traffic.gauge is RainGauge gauge){
                // Check the live interval separately from the archive and
                // without depending on whether the station is wet today.
                gauge.latest=new RainGauge.Reading(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),1.25f);
                storm.active=true;storm.Switch(true);
                deadline=Time.realtimeSinceStartup+25;
                while(storm.Current==null&&Time.realtimeSinceStartup<deadline)yield return null;
                ok&=storm.Current!=null&&storm.result.rain.observation&&
                    storm.result.frames.Length*storm.result.rain.StepMinutes==gauge.minutes&&
                    Approximately(storm.Current.rain,1.25f*60/gauge.minutes);
                Debug.Log($"Gauge viewer QA · {s.place.name} · {gauge.minutes} min · {ok}");
            }
            ExitLiveParis();
            Debug.Log($"Drainage QA finished · {s.place.name} · {(ok?"passed":"failed")}");
            Application.Quit(ok?0:1);
        }
    }
}
