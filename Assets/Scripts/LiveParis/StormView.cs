using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed class StormView : IDisposable
    {
        internal bool active,recent,playing;
        internal int step,selected=-1;
        internal StormFlow result;
        internal StreetFlood flood;
        string failure;
        internal string issue=>failure??(recent&&window==null?stationStatus:null);
        string stationStatus;
        internal readonly List<int> hotspots=new();
        internal StormFlow.Frame Current=>active&&result!=null?result.frames[step]:null;
        StormFlow.Rain archived,window;
        Task<StormFlow> work;
        float next;
        long requested;
        internal void Switch(bool latest){
            flood?.Dispose();flood=null;
            recent=latest;result=null;playing=false;selected=-1;failure=null;hotspots.Clear();
        }
        internal Vector3 Position(int i){
            var b=result.nodes[i];
            return Current.depth[i]>=.01f&&b.lowRoad>=0?result.roads[b.lowRoad].Center:b.p;
        }
        internal void Seek(int index){
            step=Clamp(index,0,result.frames.Length-1);next=Time.unscaledTime+.64f;
            hotspots.Clear();
            var f=Current;
            if(f==null)return;
            for(int i=0;i<f.depth.Length;i++)
                if(f.depth[i]>=.01f||f.spill[i]>.00001f)hotspots.Add(i);
            hotspots.Sort((a,b)=>{
                int depth=RoundToInt(f.depth[b]*1000).CompareTo(RoundToInt(f.depth[a]*1000));
                return depth!=0?depth:f.spill[b].CompareTo(f.spill[a]);
            });
        }
        internal void Tick(LiveDrainage map,LiveLocation city,RealRegion region,RainGauge gauge,bool replay){
            if(!active)return;
            if(recent){
                long end=!replay&&gauge?.Fresh==true?gauge.latest.end:0;
                if(requested!=end){
                    requested=end;window=null;Switch(true);
                }
                if(end==0){
                    stationStatus=replay?"Return to live time for gauge readings":gauge?.Status??"No station coverage";
                    return;
                }
                window??=new StormFlow.Rain{observation=true,city=city.id,source=gauge.station,
                    minutes=gauge.minutes,start=end-gauge.minutes*60,
                    gauges=new[]{new StormFlow.Gauge{mm=new[]{gauge.latest.mm}}}};
            }
            if(work!=null){
                if(!work.IsCompleted)return;
                var done=work;work=null;
                if(done.IsFaulted){
                    failure=done.Exception.GetBaseException().Message;Debug.LogWarning("Storm flow · "+failure);return;
                }
                if(done.Result.rain==(recent?window:archived)){
                    result=done.Result;failure=null;
                    flood=new StreetFlood(result,MappedStreets.For(region));
                    Seek(recent?result.frames.Length-1:result.peak);
                }
            }
            if(result==null){
                if(failure!=null)return;
                if(!recent&&archived==null){
                    try{
                        var file=Path.Combine(Application.streamingAssetsPath,"Regions","StormRain.json");
                        archived=Array.Find(JsonUtility.FromJson<StormFlow.Archive>(File.ReadAllText(file)).storms,x=>x.city==city.id);
                        if(archived==null)throw new InvalidDataException("No recorded storm");
                    }catch(Exception){failure="Storm archive unavailable";return;}
                }
                var series=recent?window:archived;
                work=Task.Run(()=>new StormFlow(map,MappedStreets.For(region),region.atlas?.life,city,series));
            }else if(playing&&Time.unscaledTime>=next){
                Seek(step+1);if(step==result.frames.Length-1)playing=false;
            }
        }
        public void Dispose(){flood?.Dispose();}
    }
}
