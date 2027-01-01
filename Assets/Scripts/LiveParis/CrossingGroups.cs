using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class ParisWalks
    {
        internal ParisFlow flow;
        internal readonly List<StreetActor> crossingPeople=new(96);
        sealed class CrossingGroup
        {
            internal Vector3 origin,along;
            internal float half;
            internal int arm=-1,seed,count;
            internal double departure;
            internal bool informal;
        }
        readonly List<CrossingGroup> crossings=new();
        readonly List<int> controls=new();
        void GatherCrossings(Vector3 center){
            crossings.Clear();
            if(flow==null||pulse.atlas?.life is not DistrictLife life)return;
            void Add(Vector3 p,int k,bool informal){
                if(k<0||crossings.Count>=28)return;
                ref var s=ref map.spans[k];
                if(s.underpass||s.y>.14f||s.half>8||(life.Features(k)&(DistrictLife.NoWalk|DistrictLife.Express|DistrictLife.Link))!=0)return;
                foreach(var group in crossings)if((group.origin-p).sqrMagnitude<64)return;
                var across=Right(s.dir)*(s.half+.79f);
                if(MappedArt.InsideBuilding(p+across)||MappedArt.InsideBuilding(p-across))return;
                var g=new CrossingGroup{origin=p,along=s.dir,half=s.half+.65f,informal=informal,
                    seed=(int)(Geo.Hash((uint)Node(p))%1000000)};
                flow.Lights.Nearby(p,17,controls);
                float best=400;
                foreach(int j in controls){
                    var a=flow.Lights.Arms[j];
                    float d=(a.center-p).sqrMagnitude;
                    if(a.sign!=RoadSign.Lights||Abs(Vector3.Dot(a.approach,s.dir))<.82f||d>=best)continue;
                    best=d;g.arm=j;
                }
                if(informal&&g.arm>=0)return;
                crossings.Add(g);
            }
            foreach(var row in life.Nearby(center)){
                if(row.kind!=12||(row.p-center).sqrMagnitude>150*150)continue;
                int k=life.Near(row.p,9,out var p);Add(p,k,false);
            }
            // Occasional mid-block crossing only on a narrow, quiet street.
            int x=RoundToInt(center.x/16),z=RoundToInt(center.z/16);
            for(int j=Max(0,z-5);j<=Min(Grid.N-1,z+5);j++)
            for(int i=Max(0,x-5);i<=Min(Grid.N-1,x+5);i++)
            for(int k=map.streets[Grid.Index(i,j)];k>=0;k=map.spans[k].link){
                ref var s=ref map.spans[k];
                if(s.path||s.length<15||s.half>3.45f||Geo.Hash((uint)k)%19!=0)continue;
                var p=s.origin+s.dir*(s.length*.5f);p.y=s.y;
                Add(p,k,true);
            }
        }

        void CrossGroups(DateTimeOffset t,bool umbrellas,StreetFlood flood,SnowPrints prints,WeatherCover cover){
            double now=t.ToUnixTimeMilliseconds()*.001;
            float seconds=(float)t.TimeOfDay.TotalSeconds;
            foreach(var g in crossings){
                if(flood!=null&&flood.At(g.origin)>=StreetFlood.Crossing)continue;
                float duration=g.half*2/1.41f;
                int cycle=(g.informal?97:36)+(t.Hour<6?123:0);
                double age=(now+g.seed)%cycle;
                if(g.departure==0||now<g.departure||now-g.departure>cycle-.01){
                    // A replay can first open midway through a crossing.
                    // Recover that group's phase only on initial sampling or
                    // a clock jump. A live arrival still waits for a safe gap.
                    float elapsedAtLoad=g.departure==0||now<g.departure||
                        !double.IsInfinity(g.departure)&&now-g.departure>cycle+2?(float)age:0;
                    g.departure=double.NegativeInfinity;
                    if(age>duration+5||elapsedAtLoad>duration)continue;
                    if(g.arm>=0){
                        var a=flow.Lights.Arms[g.arm];
                        float start=seconds-elapsedAtLoad;
                        if(a.Light(start)!=Lamp.Red||a.Light(start+duration+1.1f)!=Lamp.Red)continue;
                    }
                    if(!flow.Gap(g.origin,g.along,g.half))continue;
                    g.departure=now-elapsedAtLoad;
                    g.count=g.informal?1:1+g.seed%4;
                }
                float elapsed=(float)(now-g.departure);
                if(elapsed>duration+1.3f)continue;
                var dir=Right(g.along)*(g.seed%2==0?1:-1);
                for(int j=0;j<g.count;j++){
                    int id=g.seed*4+j,style=id%8,slot=TransitModels.Riders+style;
                    int count=submitted[slot];
                    if(count>=batches[slot].Length)continue;
                    float step=(elapsed-j*.38f)*1.41f;
                    if(step>2*g.half)continue;
                    var p=g.origin+dir*(Max(0,step)-g.half)+g.along*((j%3-1)*.64f);
                    submitted[slot]++;
                    batches[slot][count]=Matrix4x4.TRS(p,Quaternion.LookRotation(dir),Vector3.one);
                    bool open=umbrellas&&id%4!=0&&cover?.Under(p)!=true;
                    var motion=StreetModels.Stride((int)(step/1.48f%1*48));
                    if(open)motion=new Vector4(step<=0?-1:motion.x,0,1,8);
                    else if(step<=0)motion=new Vector4(0,0,.056f,-3);
                    strides[style][count]=StreetModels.Dress(motion,id);
                    coveredByUmbrella[style][count]=open;
                    if(step>0)prints?.Trace(5000000+id,p,dir,true);
                    if(step>0)crossingPeople.Add(new StreetActor{Kind=StreetKind.Walker,Id=5000000+id,Position=p,Forward=dir,Speed=1.41f});
                }
            }
        }
    }
}
