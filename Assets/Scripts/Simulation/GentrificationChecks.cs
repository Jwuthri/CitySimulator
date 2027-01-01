#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.GentrificationChecks.Run
    public static class GentrificationChecks
    {
        const int n=96,Start=1080,Years=3;
        static bool West(int lot)=>lot%n<47;
        static void Check(bool ok,string what){if(!ok)throw new InvalidOperationException("Gentrification check failed. "+what);}
        static CityState Copy(CitySim sim)=>JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));

        // The same town twice: parks, schools and clinics come back to its west
        // or stay away. Then the first protest gets every possible answer.
        public static void Run(){
            HousingBook.Proof=true;
            try{Verify();}finally{HousingBook.Proof=false;}
        }
        static CitySim Draft(out Tile[] better){
            using var plain=FortuneChecks.Town(28,out _);
            var map=(Tile[])plain.Tiles.Clone();
            for(int i=0;i<map.Length;i++)if(map[i].kind==Kind.Park||map[i].kind==Kind.School||map[i].kind==Kind.Clinic)map[i]=default;
            var draft=new CitySim(map,n,Copy(plain));
            for(int d=0;d<Start;d++)draft.Step();
            better=(Tile[])draft.Tiles.Clone();
            for(int i=0;i<better.Length;i++)if(West(i)&&better[i].kind==0&&plain.Tiles[i].kind!=0)better[i]=plain.Tiles[i];
            return draft;
        }
        static string Print(CitySim sim)=>JsonUtility.ToJson(sim.CaptureState());
        static void Verify(){
            using var draft=Draft(out var better);
            using var alone=new CitySim((Tile[])draft.Tiles.Clone(),n,Copy(draft));
            using var town=new CitySim(better,n,Copy(draft));
            var seen=new HashSet<NeighborhoodStage>();
            int zone=0;Protest first=default;
            // Who lives in the improved west, and what those who came and left earn.
            var home=new Dictionary<int,(bool west,int net)>();var came=new List<int>();var left=new List<int>();
            void Watch(CitySim sim){
                var now=new Dictionary<int,(bool west,int net)>();
                for(int i=0;i<sim.Homes.Households;i++){var h=sim.Homes.At(i);now[h.Id]=(sim.Homes.MarketZone(sim.Homes.AddressOf(i))%3==1&&!h.Homeless,h.NetIncome);}
                if(home.Count>0){
                    foreach(var (id,h) in now)if(h.west&&!(home.TryGetValue(id,out var was)&&was.west))came.Add(h.net);
                    foreach(var (id,h) in home)if(h.west&&!(now.TryGetValue(id,out var then)&&then.west))left.Add(h.net);
                }
                home=now;
            }
            for(int d=0;d<Years*360&&zone==0;d++){
                town.Step();alone.Step();Watch(town);
                foreach(var p in town.NeighborhoodsNow)if(p.zone%3==1)seen.Add(town.LifeOf(p.zone).stage);
                foreach(var p in town.State.Protests??Array.Empty<Protest>())if(p.Active){zone=p.zone;first=p;}
            }
            Check(zone>0,"No protest in the improved town. Stages: "+string.Join(", ",seen));
            Check(seen.Contains(NeighborhoodStage.Gentrifying)||seen.Contains(NeighborhoodStage.UpAndComing),"The improved side never rose: "+string.Join(", ",seen));
            Check(alone.State.Protests==null||alone.State.Protests.Length==0,"A protest in the town left alone");
            Check(town.Opposition(Lot(town,zone))>=25&&alone.Opposition(Lot(alone,zone))<25,"Residents oppose building only where they march");
            var story=town.StoryOf(Lot(town,zone));
            Check(story.demand!=null&&story.protesters==first.size&&story.identity.Length>10,"The story of a place");
            Debug.Log($"Gentrification day {first.start}: {first.size} march in {story.name}, {story.stage}, {story.demand}, {story.displaced} displaced");

            // The families whose homes the city would buy, followed under each answer.
            var risky=town.Book.AtRisk(zone).ToDictionary(r=>town.Homes.At(r.i).Id,r=>town.Homes.At(r.i).Home);
            var results=new Dictionary<ProtestAnswer,(int rent,int gone,int size,long spent,int mood,int people,int stayed)>();
            foreach(ProtestAnswer answer in Enum.GetValues(typeof(ProtestAnswer))){
                using var sim=new CitySim((Tile[])town.Tiles.Clone(),n,Copy(town));
                sim.State.Money=Math.Max(sim.State.Money,50000000);
                if(answer!=ProtestAnswer.None)Check(sim.Answer(zone,answer)==null,"The city can answer "+answer);
                int gone=sim.DisplacedFrom(zone,100000).Total,crowd=0,mood=0;long aid=sim.State.HousingSpending,help=0;
                CitySim copy=null;
                for(int d=0;d<360;d++){
                    sim.Step();if(answer==ProtestAnswer.None){Watch(sim);alone.Step();}
                    if(sim.ProtestIn(zone,out var p))crowd+=p.size;
                    mood+=sim.Stats.Happiness;help+=sim.Market.AidPaid;
                    // A save in the middle of a freeze ends in the same city.
                    if(answer==ProtestAnswer.Freeze&&d==60)copy=new CitySim((Tile[])sim.Tiles.Clone(),n,Copy(sim));
                    else if(d>60&&d<=120)copy?.Step();
                    if(d==120&&copy!=null)using(copy)Check(Print(copy)==Print(sim),"A reload replays to another city");
                }
                Check(sim.Neighborhood(zone,out var now),"The neighborhood is still there");
                int stayed=Enumerable.Range(0,sim.Homes.Households).Select(i=>sim.Homes.At(i)).Count(h=>!h.Homeless&&risky.TryGetValue(h.Id,out int was)&&was==h.Home);
                results[answer]=(now.rent,sim.DisplacedFrom(zone,100000).Total-gone,crowd/360,sim.State.HousingSpending-aid+help*250/30,mood,now.people,stayed);
                var r=results[answer];
                Debug.Log($"Gentrification {answer}: rent {now.rent}, pay {now.income}, {now.people} people, {r.gone} displaced, {r.size} marching on average, ${r.spent:N0} spent, mood {r.mood/360f:F1}, {sim.DisplacedFrom(zone,390).evicted} evicted, {sim.State.Protests.First(p=>p.zone==zone).homes} homes bought, {r.stayed} of {risky.Count} tenants at risk stayed");
            }
            alone.Neighborhood(zone,out var same);
            Debug.Log($"Gentrification: {came.Count} came on {came.Average():F0}, {left.Count} left on {left.Average():F0}; left alone rent {same.rent}, pay {same.income}");
            Check(came.Average()>left.Average(),"Those who came earn less than those who left");
            Check(alone.State.Protests==null||alone.State.Protests.Length==0,"A protest in the town left alone");
            var none=results[ProtestAnswer.None];
            foreach(var a in new[]{ProtestAnswer.Freeze,ProtestAnswer.Homes,ProtestAnswer.Support})
                Check(results[a].size<none.size,a+" does not calm the crowd");
            Check(results[ProtestAnswer.Freeze].rent<none.rent,"A freeze does not hold rents");
            Check(results[ProtestAnswer.Homes].spent>none.spent&&results[ProtestAnswer.Support].spent>=none.spent,"Homes and support cost nothing");
            // The rent allowance leaves few to price out, so bought homes show in who stays there.
            Check(results[ProtestAnswer.Support].gone<none.gone,"Support keeps nobody");
            Check(results[ProtestAnswer.Homes].stayed>none.stayed,"Bought homes keep nobody");
            Check(results[ProtestAnswer.Refuse].size>none.size&&results[ProtestAnswer.Refuse].mood<none.mood,"A refusal has no price");
            Check(results[ProtestAnswer.Refuse].people*10>=results[ProtestAnswer.Freeze].people*9,"A protest empties homes");
            Debug.Log("Gentrification checks passed.");
        }
        static int Lot(CitySim sim,int zone){for(int i=0;i<sim.BuildingCount;i++)if(sim.NeighborhoodOf(sim.BuildingId(i))==zone)return sim.BuildingId(i);return -1;}
    }
}
#endif
