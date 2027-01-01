using System;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven {
    public sealed partial class Mayor {
        // Each step is a change in spare capacity from the current network.
        // Equal-day openings are simultaneous. No advance credit for a future plant.
        internal sealed class UtilitySteps {
            readonly SortedDictionary<int,int> changes=new();
            internal void Add(int day,int delta){changes.TryGetValue(day,out int initial);changes[day]=initial+delta;}
            internal (int first,int worst,int end) Check(int day,int supply){
                int value=0,first=-1,worst=int.MaxValue;
                foreach(var step in changes){
                    value+=step.Value;
                    int spare=value+(step.Key>=day?supply:0);
                    worst=Min(worst,spare);
                    if(spare<0&&first<0)first=step.Key;
                }
                return (first,worst,value+supply);
            }
            internal int Minimum(Tile model,int day){
                for(int step=10;step<=100;step+=10){
                    model.serviceCut=(byte)(100-step);
                    if(Check(day,Catalog.Supply(model)).first<0)return step;
                }
                return 0;
            }
        }
        readonly UtilitySteps[] utilityFit=new UtilitySteps[2];
        void MeasureUtilities(){
            var o=orderQuote;
            for(int k=0;k<2;k++){
                Kind kind=k==0?Kind.Power:Kind.Water;
                var steps=utilityFit[k]=new UtilitySteps();
                int Load(Tile t)=>k==0?Catalog.PowerLoad(t):Catalog.WaterLoad(t);
                foreach(int g in o.groups){
                    if(g==0)continue;
                    sim.SiteSupply(g,out int p,out int w);
                    steps.Add(0,k==0?p:w);
                }
                for(int i=0;i<sim.BuildingCount;i++){
                    var t=tiles[sim.BuildingId(i)];
                    if(t.build<=0||t.mapped||!o.groups.Contains(t.group))continue;
                    steps.Add(t.build,(t.kind==kind?Catalog.Supply(t):0)-Load(t));
                }
                foreach(var s in o.services){
                    var prior=tiles[s.id];
                    bool expand=prior.kind==s.model.kind;
                    if(expand)steps.Add(0,Load(prior)-(prior.kind==kind?Catalog.Supply(prior):0));
                    steps.Add(expand?0:Catalog.Duration(s.model),-Load(s.model));
                }
                for(int i=0;i<reviewTiles.Count;i++){
                    if(!o.groups.Contains(PlanGrid(i)))continue;
                    var t=reviewTiles[i];t.level=1;
                    steps.Add(Catalog.Duration(t),-Load(t));
                }
            }
        }
        void FitUtilities(float x,float y){
            if(PlannerButton(R(x,y,144,30),"‹ Works")){blockTab=4;return;}
            if(PlannerButton(R(x+150,y,150,30),"Two plans")){BeginMix();return;}
            if(orderQuote.error!=null){Txt(R(x,y+48,300,44),orderQuote.error,14,ErrorInk);return;}
            for(int k=0;k<2;k++){
                Kind kind=k==0?Kind.Power:Kind.Water;
                float top=y+36+k*130;
                var site=orderQuote.services.Find(s=>s.model.kind==kind);
                var steps=utilityFit[k];var t=site.model;
                int day=t.kind==kind&&tiles[site.id].kind!=kind?Catalog.Duration(t):0;
                int min=steps.Minimum(t,day);
                var (first,worst,end)=steps.Check(day,Catalog.Supply(t));
                Txt(R(x,top,300,24),$"{kind}   ·   After {end:+#;-#;0}   ·   Lowest {worst:+#;-#;0}",14,first>=0?ErrorInk:TypeInk,true);
                string when=first>=0?$"Gap from day {first}":"No opening gap";
                bool exists=t.kind==kind&&tiles[site.id].kind==kind;
                if(exists){
                    bool only=works.FundingOnly(kind);
                    if(PlannerButton(R(x,top+22,136,23),only?"Budget only ⇄":"Expand ⇄",only)){
                        if(only&&tiles[site.id].quality>=3){Notify("Already fully expanded");return;}
                        RememberStreet();
                        if(k==0)works.powerOnly=!only;else works.waterOnly=!only;
                        ReviewQuote();return;
                    }
                    int delta=Catalog.Upkeep(t)-Catalog.Upkeep(tiles[site.id]);
                    Txt(R(x+143,top+22,157,23),first>=0?when:$"Change {Signed(delta)}/mo",13,first>=0?ErrorInk:SecondaryInk);
                }else Txt(R(x,top+23,300,22),when+(day>0?$"   ·   Online day {day}":""),13,SecondaryInk);
                if(t.kind==kind){
                    int now=Catalog.Funding(t);
                    Txt(R(x,top+45,300,23),$"{now}% · {Catalog.Supply(t)} units · {Money(Catalog.Upkeep(t))}/mo",13,TypeInk,true);
                    int step=PlannerButton(R(x,top+70,53,30),"−10")?-10:PlannerButton(R(x+58,top+70,53,30),"+10")?10:0;
                    int target=step==0?now:Clamp(now+step,10,100-t.departmentCut);
                    if(min>0&&PlannerButton(R(x+116,top+70,184,30),$"Fit at {min}%",now==min))target=min;
                    if(min==0)Txt(R(x+118,top+70,182,30),"Needs more supply",13,ErrorInk);
                    if(target<now&&(min==0||target<min)){
                        Notify("Keep enough capacity through opening day");return;
                    }
                    if(target!=now){
                        RememberStreet();works.active=true;
                        if(k==0)works.powerBudget=target;else works.waterBudget=target;
                        ReviewQuote();return;
                    }
                    var reduced=t;reduced.serviceCut=(byte)Min(100,100-now+10);
                    int risk=steps.Check(day,Catalog.Supply(reduced)).first;
                    Txt(R(x,top+101,300,22),now<=10?"Lowest open setting":risk<0?$"{now-10}% saves {Money(Catalog.Upkeep(t)-Catalog.Upkeep(reduced))}/mo · covered":$"{now-10}% leaves a gap on day {risk}",13,SecondaryInk);
                }else if(PlannerButton(R(x,top+54,300,32),"Choose land or a plant")){
                    works.pick=k==0?3:4;blockTab=4;return;
                }
            }
            if(PlannerButton(R(x,y+300,147,30),"Draw power")){StartBlockSite(Kind.Power);return;}
            if(PlannerButton(R(x+153,y+300,147,30),"Draw water")){StartBlockSite(Kind.Water);return;}
            Txt(R(x,y+333,300,26),"Linked grid · earliest build dates · day 0 is now",12,SecondaryInk);
        }
    }
}
