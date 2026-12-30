using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator AzureReviewFlight(Func<string,IEnumerator> shot,string dir){
            int errors=0;
            void Check(bool ok,string label){
                if(!ok){Debug.LogError("Azure13 failed "+label);errors++;}
                else Debug.Log("Azure13 passed "+label);
            }
            void Look(int id,float range){
                focus=goal=Pos(id%N,id/N)+Vector3.up*4;tilt=goalTilt=38;angle=goalAngle=-23;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            SetSpeed(0);cycle=hideUI=false;compactHud=true;clock=11;localTime=8;
            largerText=Screen.width<=1280;
            int shop=-1,home=-1,station=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(!CardLot(id)||t.build>0)continue;
                if(t.kind==Kind.Shops&&!Catalog.Office(t)&&shop<0)shop=id;
                if(t.kind==Kind.Homes&&t.people>0&&home<0)home=id;
                if(Catalog.ServiceSite(t.kind)&&station<0)station=id;
            }
            Check(home>=0&&shop>=0&&station>=0,"home, trading shop and station");
            if(home<0||shop<0||station<0)yield break;
            Look(shop,125);StreetCard(shop);yield return shot("Shop");
            Check(ShowingCards&&addressTab==0&&serviceTab<0,"single shop report");
            compareLot=shop;StreetCard(home);Look(home,99);yield return shot("Pin");
            var prior=focus;VisitSource(station);yield return shot("Station");
            Check(RetraceStreet()&&selected==home&&compareLot==shop&&focus==prior&&rate==0,"provider back restores pin and camera");
            compareLot=-1;Close();Look(Index(54,56),376);
            yield return null;
            int cash=wallet.Money;
            var demand=sim.Stats.Demand;
            yield return Press(DialKey(0));yield return shot("Groups");
            yield return Press(404,BarTop-398);
            Check(finderKind==(int)Kind.Homes&&offers.Count>0&&offers.Count<=8,"group finder click");
            yield return shot("Offers");
            for(int i=0;i<4;i++)FindSites(DockGroups[2][i],3,"High");
            FindSites((int)Kind.Homes,1,"Low");
            Check(offers.Count>0&&wallet.Money==cash&&demand.Equals(sim.Stats.Demand),"read-only ranking across uses");
            if(offers.Count==0)yield break;
            var choice=offers[0];int lot=choice.box.Address;
            var testPlan=finderPlan;testPlan.connected=true;testPlan.power=testPlan.water=true;
            var district=new Haven.Network{Generation=100,Supply=0};
            var dry=CitySim.CheckPermit(testPlan,0,district,90,100,Permit.Ready);
            testPlan.connected=false;
            Check(dry==Permit.Water&&CitySim.CheckPermit(testPlan,0,district,90,100,Permit.Ready)==Permit.Road,"same demand separates road from water");
            district.Supply=100;testPlan.connected=true;
            Check(CitySim.CheckPermit(testPlan,0,district,90,100,Permit.Ready)==Permit.Review,"restored supply clears constraint");
            StageOffer(choice);yield return shot("Quote");
            Check(reviewingRow&&RowId(0)==lot&&reviewCapacity==choice.capacity&&rowError==null,"single-title quote "+rowError);
            PickTool(0);Check(wallet.Money==cash&&tiles[lot].kind==Kind.Empty,"cancel leaves site and cash intact");
            Look(home,170);CardLayer(Layer.Value);RecordValues();valueMode=1;RefreshMap();
            yield return shot("Relative");
            var bins=new int[102];bins[69]=2;bins[101]=10;
            int before=Decile(bins,70);bins[69]=7;bins[70]=9;
            int tied=Decile(bins,70);bins[70]=10;
            Check(before==3&&tied==8&&Decile(bins,70)==tied,"rank changes with peers and ties agree");
            Check(priorValues.ContainsKey(home),"occupied home baseline");
            valueMode=2;RefreshMap();yield return shot("Change");
            DismissLayers();Close();layer=Layer.Natural;RefreshMap();
            TrackStreet(home);
            FindSites((int)Kind.Homes,1,"Low");StageOffer(choice);ApplyRow();
            Check(decisions.Exists(d=>d.lot==lot&&d.block>0&&!string.IsNullOrEmpty(d.start.permit))&&Catalog.ForSale(tiles[lot]),"permit linked to title");
            StreetCard(lot);yield return shot("Vacant");Check(permitCard,"vacant permit card");Close();
            UndoEdit();Check(wallet.Money==cash&&tiles[lot].kind==Kind.Empty&&decisions.Count==0,"undo clears follow-up");
            FindSites((int)Kind.Homes,1,"Low");StageOffer(choice);ApplyRow();
            for(int day=0;day<7;day++)AdvanceCityDay();
            Check(decisions.Exists(d=>d.lot==lot&&d.week.date>0),"seven-day observation");
            StreetActor Rider(int id){
                for(int i=0;sim.TryScheduled(i,out var person,out int slot);i++){
                    if(id>0?person.Id!=id:person.Travel!=TravelMode.Bicycle)continue;
                    return new StreetActor{Id=person.Id,Bicycle=person.Travel==TravelMode.Bicycle,Scooter=person.Scooter,
                        Home=person.Home,Style=StreetActor.Look(person),Slot=slot};
                }
                return default;
            }
            var tracked=Rider(0);
            string trackedModel=tracked.Id>0?FleetAudit.Identity(tracked,-1):"";
            var a=new StreetActor{Id=73,Bicycle=true,Model=3,Style=6};
            var b=new StreetActor{Id=74,Bicycle=true,Model=1,Style=6};
            var audit=new FleetAudit();
            audit.Observe(a,-1,33);audit.Observe(b,-1,33);
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));}
            finally{if(File.Exists(path))File.Delete(path);}
            SetSpeed(0);Close();
            var restored=Rider(tracked.Id);
            if(tracked.Id>0)Check(restored.Id==tracked.Id&&restored.Home==tracked.Home&&restored.Bicycle&&
                FleetAudit.Identity(restored,-1)==trackedModel,"scheduled rider "+tracked.Id+" retains "+trackedModel+" on reload");
            else Debug.Log("Azure13 no scheduled rider in this daily sample");
            audit.Observe(a,-1,125);audit.Observe(b,-1,125);
            Check(audit.Save(Path.Combine(dir,"CycleIdentity.csv"))==2&&FleetAudit.Identity(a,-1)=="Bicycle"&&
                FleetAudit.Identity(b,-1)=="Bicycle","cycle keys at 33 and 125 m across reload");
            Check(decisions.Exists(d=>d.lot==lot&&d.week.date>0)&&priorValues.ContainsKey(home),"save restores outcomes and value sample");
            while(wallet.Day%30!=0)AdvanceCityDay();
            int paid=wallet.Money,entries=decisions.Count;
            UpdateDecisions();UpdateDecisions();
            Check(entries==decisions.Count&&decisions.Exists(d=>d.lot==lot&&d.month.date>0)&&wallet.Money==paid,"month close repeated without charging");
            var news=DecisionNews(wallet.civic.paper);
            Check(Array.Exists(news,s=>s.reviewKey>0)&&news==DecisionNews(wallet.civic.paper),"Gazette links and deduplicates dated outcomes");
            decisionIndex=decisions.FindIndex(d=>d.lot==lot);
            Gazette(6);yield return shot("Decisions");Close();
            var removal=new Edit{price=0};
            removal.ids.Add(lot);removal.before.Add(tiles[lot]);
            tiles[lot]=default;ReviewDecision(removal,false);
            Check(decisions.Exists(d=>d.lot==lot&&d.retired==wallet.Day),"cleared title retires follow-up");
            tiles[lot]=removal.before[0];ReviewDecision(removal,true);
            Check(decisions.Exists(d=>d.lot==lot&&d.retired<0&&d.month.date>0),"undo restores title observation");
            Look(Index(54,56),376);yield return null;
            proofProps=new();AuditFrontages("Frontages",dir);
            FleetAudit.current=new FleetAudit();
            try{
                for(int k=0;k<18;k++)yield return null;
                Check(FleetAudit.current.Save(Path.Combine(dir,"Fleet.csv"))>0,"fleet queue captured");
            }finally{FleetAudit.current=null;}
            Check(ModelProof(dir,Array.IndexOf(Environment.GetCommandLineArgs(),"-objectIDs")>=0)==121,"all model contracts");
            proofProps=null;
            Debug.Log($"Azure13 finished {errors} errors");
        }
    }
}
