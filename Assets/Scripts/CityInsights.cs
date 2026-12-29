using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal Household Account(int index)=>households[index];
    }

    public sealed partial class Mayor
    {
        bool extraLayers,wageMap;
        int continuing,raised,lowered;
        int insightRevision=-1;
        Layer measured;
        readonly Dictionary<int,MetricSample> insights=new();
        static readonly string[] AssetLabels={"Debt","$0–5k","$5–25k","$25–100k","$100k+"};
        static readonly string[] TimeLabels={"0–9 m","10–19 m","20–29 m","30–44 m","45+ m"};
        string[] InsightLabels=>layer==Layer.Wealth?AssetLabels:layer==Layer.Duration?TimeLabels:layer==Layer.Noise?ScoreLabels:PercentLabels;
        struct MetricSample
        {
            public long total,extra;
            public int count;
            public bool wages;
            public int Mean=>(int)(total/Max(1,count));
            public int Score(Layer mode)=>mode switch{
                Layer.Wealth=>Mean<0?0:Mean<5000?22:Mean<25000?49:Mean<100000?70:100,
                Layer.Duration=>Mean<10?0:Mean<20?23:Mean<30?44:Mean<45?67:100,
                _=>Clamp(Mean,0,100)
            };
            public string Value(Layer mode)=>mode==Layer.Wealth?Money(Mean):mode==Layer.Duration?Mean+" min":mode==Layer.Noise?Mean+" / 100":Mean+"%";
            public string Note(Layer mode,Tile t)=>mode switch{
                Layer.Employment=>total/100+" / "+count+(t.kind==Kind.Homes?" working-age adults":" positions filled"),
                Layer.Productivity=>count+" posts   ·   "+extra+" absent today",
                Layer.Wealth=>count+" families   ·   "+Money((int)(extra/count))+" left / mo",
                Layer.Duration=>count+(t.kind==Kind.Homes?" commutes":" scheduled deliveries"),
                Layer.Noise=>extra==1?"Main source   ·   Traffic":extra==2?"Main source   ·   Industry":extra==3?"Main source   ·   Rail":"Quiet surroundings",
                Layer.Mobility when wages=>$"{count} households · {total/100} up · {extra} down",
                _=>count+" families   ·   "+total/100+" gained assets"
            };
        }
        Color32 InsightColor(int id,Tile t)=>insights.TryGetValue(id,out var sample)?MapColor(LayerScale[BandIndex(sample.Score(layer))],t):default;
        void MeasureInsight(){
            if(insightRevision!=sim.Revision||measured!=layer){
                continuing=raised=lowered=0;
                insights.Clear();measured=layer;insightRevision=sim.Revision;
                void Add(int id,int value,long extra=0){
                    insights.TryGetValue(id,out var s);
                    s.count++;s.total+=value;s.extra+=extra;insights[id]=s;
                }
                if(layer==Layer.Employment||layer==Layer.Duration){
                    for(int i=0;i<sim.Stats.Population;i++){
                        if(!sim.TravelPlan(i,out var c,out _)||c.Age<18||c.Age>=65)continue;
                        bool employed=c.Work>=0||c.RegionalJob!=0;
                        if(layer==Layer.Employment)Add(c.Home,employed?100:0);
                        else if(employed)Add(c.Home,(c.Outbound+c.ReturnTime+1)/2);
                    }
                    if(layer==Layer.Duration)for(int i=0;i<sim.DeliveryCount;i++){
                        var d=sim.DeliveryAt(i);Add(d.Shop,Max(0,d.Arrival-d.Departure));
                    }
                }
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);var t=tiles[id];
                    if(t.build>0)continue;
                    if(layer==Layer.Productivity){
                        var crew=sim.Report(id).Crew;
                        if(crew.Positions>0)insights[id]=new MetricSample{count=crew.Positions,total=crew.Output,extra=crew.Absent};
                    }else if(layer==Layer.Employment&&t.kind!=Kind.Homes){
                        int jobs=Catalog.JobCapacity(t);
                        if(jobs>0)insights[id]=new MetricSample{count=jobs,total=100L*Catalog.FilledJobs(t)};
                    }else if((layer==Layer.Wealth||layer==Layer.Mobility)&&t.kind==Kind.Homes){
                        var q=sim.Property(id);
                        for(int i=0;i<q.Households;i++){
                            var h=sim.Account(q.Start+i);
                            if(layer==Layer.Wealth)Add(id,h.NetAssets,h.Balance);
                            else if(wageMap){
                                if(h.Trend.months<3)continue;
                                int move=h.Trend.Crossing;
                                Add(id,move>0?100:0,move<0?1:0);
                            }
                            else if(h.AssetHistory!=0)Add(id,h.NetAssets>h.PriorAssets?100:0);
                        }
                        if(layer==Layer.Mobility&&insights.TryGetValue(id,out var s)){
                            if(s.count<3)insights.Remove(id);
                            else if(wageMap){
                                s.wages=true;insights[id]=s;
                                continuing+=s.count;raised+=(int)(s.total/100);lowered+=(int)s.extra;
                            }
                        }
                    }else if(layer==Layer.Noise&&t.kind==Kind.Homes){
                        int roads=0,works=0,railway=0;
                        for(int dx=-3;dx<=3;dx++)for(int dz=-3;dz<=3;dz++){
                            int x=id%N+dx,z=id/N+dz;
                            if(!Inside(x,z))continue;
                            var u=tiles[Index(x,z)];int r=dx*dx+dz*dz;
                            if(u.kind==Kind.Road)roads=Max(roads,(21+u.traffic)*3/(3+r));
                            if(u.kind==Kind.Industry&&u.level>0)works=Max(works,240/(3+r));
                            if(u.metroMask!=0||u.metroStop)railway=Max(railway,120/(3+r));
                        }
                        Add(id,Min(100,roads+works+railway),roads+works+railway==0?0:roads>=Max(works,railway)?1:works>=railway?2:3);
                    }
                }
            }
            int worst=int.MinValue;
            foreach(var pair in insights){
                int need=layer==Layer.Noise||layer==Layer.Duration?pair.Value.Mean:-pair.Value.Mean;
                if(need<=worst)continue;
                worst=need;layerTarget=pair.Key;
            }
            layerSummary=insights.Count==0?"No samples yet":insights.Count.ToString("N0")+" lots with data";
        }
        void InsightSheet(float x,float top){
            Txt(R(x+16,top,310,24),"PEOPLE & ECONOMY",12,Muted,true);
            for(int i=0;i<6;i++){
                var mode=Layer.Employment+i;
                var r=R(x+16+163*(i%2),top+28+48*(i/2),155,40);
                if(Button(r,Layers[(int)mode],layer==mode)){layer=mode;RefreshMap();}
            }
            if(layer==Layer.Mobility){
                bool prior=wageMap;
                if(LotTab(R(x+16,top+182,155,32),"Net assets",!wageMap))wageMap=false;
                if(LotTab(R(x+179,top+182,155,32),"Wage bands",wageMap))wageMap=true;
                if(prior!=wageMap){insightRevision=-1;RefreshMap();}
                if(wageMap){
                    Txt(R(x+17,top+222,314,24),$"{continuing} households   ·   {raised} up   ·   {lowered} down",14,Mint,true);
                    Txt(R(x+17,top+251,318,22),"Color shows the share moving up.",13,White);
                    Txt(R(x+17,top+275,318,22),"Monthly household wages · $3,600 / $6,100",13,White);
                    Txt(R(x+17,top+299,318,22),"Both recent months must beat month one",13,Pearl);
                    Txt(R(x+17,top+322,318,22),"or fall below it by at least one band.",13,Pearl);
                    Txt(R(x+17,top+346,318,22),"Needs 3 continuing households per lot.",13,Muted);
                    return;
                }
            }else Txt(R(x+17,top+188,315,26),"How to read these layers",15,White,true);
            string help=layer switch{
                Layer.Employment=>"Homes show employed adults aged 18–64. Workplaces show filled posts.",
                Layer.Productivity=>"Daily crew output divided by positions. Absence and training affect output.",
                Layer.Wealth=>"Mean savings plus home equity less arrears per household. Hover for the monthly balance.",
                Layer.Duration=>"Homes show mean planned commute minutes per leg. Shops show scheduled delivery times.",
                Layer.Noise=>"An estimate based on nearby traffic, industry and rail access. Values are relative, in points.",
                Layer.Mobility=>"Families with rising net assets since the last settlement. Requires three continuing households.",
                _=>"Choose a layer to see the pattern across the city. Hover over any colored lot for figures."
            };
            label.wordWrap=true;
            Txt(R(x+17,top+222,311,100),help,14,White);
            label.wordWrap=false;
            Txt(R(x+17,top+344,310,24),"Uncolored lots have no qualifying sample.",13,Muted);
        }
    }
}
