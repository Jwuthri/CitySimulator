using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Walls and roofs at midday: -liveParisQA -mappedWalkQA -materialsQA -liveMapTest <city>
        IEnumerator MaterialsFlight(LiveParisSession s){
            LiveHome();s.tab=0;s.collapsed=true;hideUI=true;s.daylight=true;
            s.history.Seek(Math.Floor(s.data.now-(s.data.local.TimeOfDay.TotalSeconds+86400-45000)%86400),s.data.now);
            yield return null;
            (string name,double lat,double lon)[] places=s.place.id switch{
                5=>new[]{("opera",48.8719,2.3316),("montmartre",48.8858,2.3385),("marais",48.8575,2.3590)},
                8=>new[]{("soho",51.5136,-.1331)},
                10=>new[]{("gothic",41.3839,2.1763)},
                _=>new[]{("centre",s.place.lat,s.place.lon)}};
            foreach(var (name,lat,lon) in places){
                var at=s.place.World(lat,lon);at.y=0;
                foreach(var (view,up,range,yaw,pitch) in new[]{("street",5f,34f,40f,4f),("roofs",18f,105f,40f,38f),("block",12f,62f,220f,17f)}){
                    s.pulse.Terrain(range);
                    LiveLook(at+Vector3.up*up,range,yaw,pitch);
                    yield return LiveShot("materials-"+name+"-"+view);
                }
            }
            Debug.Log("Materials flight finished");
            Application.Quit();
        }
    }
}
