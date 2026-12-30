using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator CheckVelib(LiveParisSession s,Action<bool,string> check){
            var b=s.velib;
            check(b!=null&&b.stations.Length>1400,"Vélib network");
            b.QueryBackup(s.data.now);
            int total=0;
            foreach(var dock in b.stations)total+=dock.routes.Length;
            check(total>30000,"Vélib routes");
            var single=new ParisVelib.Stock{classic=5,electric=2,free=3,flags=7};
            var removed=new ParisVelib.Stock{classic=4,electric=2,free=4,flags=7};
            check(ParisVelib.Comparable(single,removed),"Vélib withdrawal");
            removed.free=3;
            check(!ParisVelib.Comparable(single,removed),"Vélib dock closure");
            removed.free=4;removed.flags=1;
            check(!ParisVelib.Comparable(single,removed),"Vélib disabled station");
            removed.flags=7;removed.classic=1;removed.free=7;
            check(!ParisVelib.Comparable(single,removed),"Vélib large inventory changes");
            removed.classic=4;removed.electric=3;removed.free=3;
            check(!ParisVelib.Comparable(single,removed),"Vélib bike type change");
            hudTestClick=new Vector2(W-LiveWidth+189,165);
            yield return null;yield return null;
            check(s.Bikes&&s.map,"Vélib activity tab");
            hudTestClick=new Vector2(W-LiveWidth+282,210);
            yield return null;yield return null;
            check(b.replay&&b.manual&&b.visible.Count>15,"Vélib replay");
            Debug.Log($"Live Paris QA · Vélib {b.stations.Length} stations · {total} routes · {b.visible.Count} sample rides");
            yield return LiveShot("velib-map");
            for(int k=0;k<2;k++){
                var ride=b.visible.Find(t=>t.electric==(k==1)&&t.share>.55f&&t.remaining>60&&
                    t.kind[t.edge] is 1 or 2 or 5&&t.speed>2.5f&&ParisGeo.Km(t.position)<3.25f);
                ride??=b.visible.Find(t=>t.electric==(k==1)&&t.remaining>50&&t.speed>2&&ParisGeo.Km(t.position)<4);
                check(ride!=null&&ride.from!=ride.to,"Vélib route endpoints");
                float at=ride.distance;
                s.daylight=k==0;
                BikeFocus(s,ride);
                check(!s.map&&b.follow,"Vélib 3D camera");
                yield return new WaitForSecondsRealtime(1.7f);
                check(ride.distance>at&&ride.distance<=ride.Length&&ride.forward.sqrMagnitude>.95f,"Vélib movement");
                Debug.Log($"Live Paris QA · Vélib {ride.from.name} to {ride.to.name} · {ride.Length:F0} m · {ride.share:P0} on facilities · {ride.position}");
                yield return LiveShot(k==0?"velib-mechanical":"velib-electric");
                LiveMap(true);
                if(k==0)yield return LiveShot("velib-route");
            }
            float limit=Time.realtimeSinceStartup+25;
            while(!b.Ready&&Time.realtimeSinceStartup<limit)yield return null;
            if(b.live!=null){
                check(!b.Accept(b.live,b.now),"Vélib duplicate report");
                check(b.live.count>1100&&b.live.bikes>0,"Vélib public station counts");
                hudTestClick=new Vector2(W-LiveWidth+162,210);
                yield return null;yield return null;
                check(b.showDocks&&!b.replay,"Vélib station mode");
                hudTestClick=new Vector2(W-LiveWidth+110,305);
                yield return null;yield return null;
                check(b.station>=0,"Vélib dock selection");
                yield return LiveShot("velib-stations");
                hudTestClick=new Vector2(W-LiveWidth+52,210);
                yield return null;yield return null;
                check(!b.replay&&!b.showDocks,"Vélib feed mode");
                Debug.Log($"Live Paris QA · Vélib {b.live.count} open · {b.live.bikes} available · {b.live.electric} electric · {b.successive} live intervals · {b.decreases} losses · {b.increases} returns · {b.visible.Count} live estimates");
                yield return LiveShot("velib-live");
                Debug.Log($"Live Paris QA · Vélib backup {b.backup?.count} open · {b.works.Count} cycling notices");
                var estimate=b.visible.Find(t=>t.remaining>35&&t.speed>1&&ParisGeo.Km(t.position)<3.8f);
                if(estimate!=null){
                    s.daylight=true;BikeFocus(s,estimate);
                    float m=estimate.distance;
                    yield return new WaitForSecondsRealtime(1.4f);
                    check(!b.replay&&estimate.distance>m,"Vélib live ride");
                    yield return LiveShot("velib-follow");
                    b.Clear();s.daylight=false;
                }
            }
        }
    }
}
