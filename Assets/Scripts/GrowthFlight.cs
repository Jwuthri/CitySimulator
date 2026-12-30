using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Two firms failed on this lot. Test cities only.
        internal void GrowthTestFailures(int lot,Kind kind)=>reports[lot]=new Operations{Kind=kind,Lot=lot,ClosedUntil=int.MaxValue,
            Failures=2,FailedAgain=true,FailedLevel=1,FailedDay=State.Day};
    }
    public sealed partial class Mayor
    {
        // The panels of the group economy: commutes, labor, benefits, permit
        // reasons and owner repairs. Run with -havenQA -growthQA -auditLayout
        // [-oldSaves folder]. The folder holds copies, never the player's saves.
        IEnumerator GrowthFlight(Func<string,IEnumerator> shot){
            int errors=0;
            void Check(bool ok,string label){
                if(!ok){Debug.LogError("Growth failed "+label);errors++;}
                else Debug.Log("Growth passed "+label);
            }
            void Aim(int at,float range=110){
                focus=goal=Footprint.At(at,tiles[at]).Center+Vector3.up*5;
                tilt=goalTilt=37;angle=goalAngle=view.LotFacing(at,tiles[at])-22;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Calm(){SetSpeed(0);Close();cycle=hideUI=false;compactHud=true;clock=12;localTime=14;noticeEnd=0;}
            var args=Environment.GetCommandLineArgs();
            int from=Array.IndexOf(args,"-oldSaves");
            string biggest=null;int most=0;
            if(from>=0)foreach(var path in Directory.GetFiles(args[from+1],"*.tide")){
                string name=Path.GetFileNameWithoutExtension(path);
                bool open=false;
                try{Begin(false,ReadSave(path));open=true;}
                catch(Exception e){Debug.LogException(e);}
                Check(open&&sim.Stats.Population>0,"open "+name);
                if(!open)continue;
                Calm();
                Debug.Log($"Growth save {name} world={Bay.World} day={wallet.Day} pop={sim.Stats.Population} employed={sim.Stats.Employed} money={wallet.Money}");
                yield return shot("Save-"+name);
                int day=wallet.Day,people=sim.Stats.Population;
                for(int i=0;i<30;i++){AdvanceCityDay();if(i%6==0)yield return null;}
                Check(wallet.Day==day+30&&sim.Stats.Population>people/2,$"{name} lives 30 more days, {people} to {sim.Stats.Population} people");
                Debug.Log($"Growth later {name} pop={sim.Stats.Population} employed={sim.Stats.Employed} jobless={sim.Stats.seekingToday} benefits={sim.Market.Benefits} money={wallet.Money}");
                if(Bay.World==0&&sim.Stats.Population>most){most=sim.Stats.Population;biggest=path;}
            }
            if(biggest!=null)Begin(false,ReadSave(biggest));else{Begin(true);for(int i=0;i<60;i++)AdvanceCityDay();}
            Calm();
            int home=-1,shop=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(!CardLot(id)||t.build>0||t.mapped||!t.connected||!t.power||!t.water||t.condition.damage>0)continue;
                if(t.kind==Kind.Homes&&t.people>0&&(home<0||t.people>tiles[home].people))home=id;
                if(t.kind==Kind.Shops&&!Catalog.Office(t)&&sim.Report(id).Crew.Hired>0&&(shop<0||t.jobs>tiles[shop].jobs))shop=id;
            }
            Check(home>=0&&shop>=0,"occupied home and trading shop");
            if(home<0||shop<0)yield break;

            Aim(home,420);
            foreach(var mode in new[]{Layer.Employment,Layer.Duration})foreach(int lot in new[]{home,shop}){
                DismissLayers();Close();CardLayer(mode);yield return null;ListCommutes(lot);
                yield return shot("Commute-"+mode+(lot==home?"-Homes":"-Jobs"));
                Check(commuteLot>=0&&commuteRows.Count>0,$"{mode} lists {commuteTitle}, {commuteRows.Count} places, {commuteRest}, {commuteWays}");
            }
            DismissLayers();Close();
            string kept=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
            WriteSave(kept,SnapshotNow());
            // Close two workplaces in three, so people lose their jobs.
            int closing=0;
            for(int j=sim.BuildingCount-1;j>=0;j--){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(t.kind is Kind.Shops or Kind.Offices or Kind.Industry&&t.lotParent==0&&t.Area==1&&id!=shop&&closing++%3<2)tiles[id]=default;
            }
            sim.Refresh();view.Changed();
            for(int i=0;i<12;i++)AdvanceCityDay();
            Calm();
            var labor=sim.Stats.Labor;
            Debug.Log($"Growth labor seeking={sim.Stats.seekingToday} open={labor.Open} pay={(labor.Employed>0?labor.Wages/labor.Employed:0)} outOfReach={labor.OutOfReach} benefits={sim.Market.Benefits}");
            Open(Panel.Census);reportTab=3;yield return shot("Census");Close();
            Open(Panel.People);yield return shot("People");Close();
            Open(Panel.Budget);yield return shot("Budget");Close();
            Gazette(2);yield return shot("Economy");Close();
            Check(sim.Market.Benefits>0,"the budget pays benefits "+sim.Market.Benefits);

            // Clear one standing lot at a time and ask what a builder says.
            var wanted=new[]{Permit.Staff,Permit.Customers,Permit.Costs,Permit.Failures,Permit.Credit};
            IEnumerator Card(int lot,Permit reason,string suffix=""){
                sim.Refresh();view.Changed();
                Aim(lot,150);StreetCard(lot);
                Check(sim.WaitingOn(lot,out _)==reason&&permitCard,reason+suffix+" on the vacant lot card");
                yield return shot("Permit-"+reason+suffix);
                permitCard=false;yield return shot("Permit-"+reason+suffix+"-Details");
                Close();
            }
            Tile Bare(Tile t,Kind kind){t.kind=kind;t.level=t.build=0;t.people=t.jobs=0;t.design=0;t.condition=default;t.age=5;return t;}
            int Seek(Permit reason,Kind kind,out Tile old){
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);old=tiles[id];
                    if(!CardLot(id)||!Zoned(old.kind)||old.mapped||old.build>0||old.parcel.Active||old.condition.Active)continue;
                    tiles[id]=Bare(old,kind);
                    bool match=sim.WaitingOn(id,out _)==reason;
                    tiles[id]=old;
                    if(match)return id;
                }
                old=default;return -1;
            }
                foreach(var reason in wanted){
                    bool found=false;
                    foreach(var kind in new[]{Kind.Shops,Kind.Offices,Kind.Industry,Kind.Homes}){
                        if(reason==Permit.Failures&&kind!=Kind.Shops||found&&kind!=Kind.Homes)continue;
                        var data=ReadSave(kept);
                        if(reason==Permit.Credit)for(int b=0;b<data.state.HousingBanks.Length;b++)data.state.HousingBanks[b].cash-=2000000000000L;
                        if(reason==Permit.Costs)data.state.HousingRules.affordableShare=50;
                        Begin(false,data);Calm();
                        // Few homes leave firms without workers. Many shops share the same
                        // customers. Untaxed firms still want to open, so demand is not the reason.
                        if(reason==Permit.Staff||reason==Permit.Customers){
                            int free=-wallet.Tax;var off=wallet.TaxOffsets;off.Shops=off.AdvancedShops=off.Offices=off.AdvancedOffices=off.Industry=off.AdvancedIndustry=free;wallet.TaxOffsets=off;
                            int nth=0;
                            for(int j=sim.BuildingCount-1;j>=0;j--){
                                int id=sim.BuildingId(j);var t=tiles[id];
                                if(t.lotParent!=0||t.mapped)continue;
                                if(reason==Permit.Customers){
                                    if(t.kind is Kind.Offices or Kind.Industry){t.kind=Kind.Shops;t.design=0;tiles[id]=t;}
                                }else if(t.kind==Kind.Homes&&nth++%2==0){
                                    var plot=Footprint.At(id,t);
                                    for(int k=0;k<plot.Area;k++)tiles[plot.Cell(k)]=default;
                                }
                            }
                            sim.Refresh();view.Changed();AdvanceCityDay();AdvanceCityDay();Calm();
                        }
                        int lot;Tile old;
                        if(reason==Permit.Failures){lot=shop;old=tiles[lot];sim.GrowthTestFailures(lot,kind);}
                        else lot=Seek(reason,kind,out old);
                        if(lot<0)continue;
                        found=true;
                        tiles[lot]=Bare(old,kind);
                        yield return Card(lot,reason,"-"+kind);
                    }
                    if(!found){
                        var said=new int[Enum.GetValues(typeof(Permit)).Length];
                        for(int j=0;j<sim.BuildingCount;j++){
                            int id=sim.BuildingId(j);var t=tiles[id];
                            if(!CardLot(id)||!Zoned(t.kind)||t.mapped||t.build>0)continue;
                            tiles[id]=Bare(t,Kind.Shops);said[(int)sim.WaitingOn(id,out _)]++;tiles[id]=t;
                        }
                        Debug.Log($"Growth never saw {reason} in this city. Shops hear {string.Join(" ",said)}");
                    }
                }
                Begin(false,ReadSave(kept));Calm();
                foreach(int lot in new[]{home,shop}){
                    tiles[lot].condition.damage=50;sim.Refresh();view.Changed();
                    Aim(lot);InspectDamage(lot);chosenWork=Intervention.Wait;Aim(lot);
                    yield return shot("Burnt-"+(lot==home?"Home":"Shop"));
                    chosenWork=Intervention.Repair;yield return shot("Burnt-"+(lot==home?"Home":"Shop")+"-Quote");
                    Close();
                }
            }finally{if(File.Exists(kept))File.Delete(kept);}
            Debug.Log($"Growth finished {errors} errors");
        }

        // Frame times as a player meets them: a paused city, the morning rush,
        // and real midnights at normal and full speed. No forced clock steps.
        IEnumerator Standing(int target){
            foreach(bool fast in new[]{false,true}){
                quick=fast;view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;fastDays=false;
                foreach(float range in fast?new[]{395f}:new[]{395f,120f}){
                    tilt=43;angle=-27;distance=range;PlaceCamera();
                    IEnumerator Watch(string name,int speed,float hour,float seconds,int midnights){
                        SetSpeed(0);FinishMidnight();localTime=hour;
                        for(int i=0;i<60;i++)yield return null;
                        var frames=new System.Collections.Generic.List<float>();
                        SetSpeed(speed);
                        int day=wallet.Day,prior=streamedDays,done=0;
                        double start=Time.realtimeSinceStartupAsDouble;
                        while(midnights>0?done<midnights:Time.realtimeSinceStartupAsDouble-start<seconds){
                            yield return null;
                            frames.Add(Time.unscaledDeltaTime*1000);
                            if(midnights>0&&Time.realtimeSinceStartupAsDouble-start>seconds)throw new InvalidOperationException(name+" took too long on day "+wallet.Day);
                            // Two seconds into the new day, go on to the next evening.
                            if(midnights>0&&wallet.Day==day+done+1&&localTime<12&&localTime>hour-24+(24-hour)*2){
                                done++;localTime=hour;
                            }
                        }
                        double span=Time.realtimeSinceStartupAsDouble-start;
                        SetSpeed(0);
                        frames.Sort();int n=frames.Count;
                        Debug.Log($"Standing {target} {(fast?"Fast":"High")} range={range} {name} {cam.pixelWidth}x{cam.pixelHeight} {n/span:F1} FPS, median {frames[n/2]:F1} ms, "+
                            $"p95 {frames[(int)(n*.95)]:F1}, p99 {frames[(int)(n*.99)]:F1}, max {frames[n-1]:F1}, over33 {frames.FindAll(v=>v>33.4f).Count}, over100 {frames.FindAll(v=>v>100).Count} of {n}, "+
                            $"days {wallet.Day-day} streamed {streamedDays-prior}, {sim.Stats.Population} residents");
                    }
                    yield return Watch("paused",0,8,5,0);
                    yield return Watch("rush",1,7.95f,8,0);
                    if(range<200)continue;
                    yield return Watch("nights",1,23.95f,120,fast?2:7);
                    yield return Watch("nights at full speed",3,23.9f,120,2);
                }
            }
            CheckScaleCensus();
            Debug.Log("Standing finished");
        }
    }
}
