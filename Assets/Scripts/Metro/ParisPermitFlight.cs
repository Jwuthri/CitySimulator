using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven
{
    // New suburban homes from the first stroke to the first residents, with the
    // permits answered by real clicks. The housing audit stays on throughout.
    public sealed partial class Mayor
    {
        IEnumerator ParisPermitFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Metropolis failed "+what);}
            HousingBook.Proof=true;
            var g=sim.Region;
            int hub=g.lines[17].stops.Find(id=>g.hubs[id].name.Contains("Vincennes"));
            TravelTo(hub);focus=goal;distance=goalDistance=300;tilt=goalTilt=46;PlaceCamera();
            for(int j=0;j<600&&!outskirts.Ready(focus);j++)yield return null;
            Check(outskirts.Ready(focus),"station survey");
            var origin=ParisWorld.Address(focus);
            var cells=new List<Vector2Int>();
            var choice=new Tile{kind=Kind.Homes,level=2,income=2};
            int cash=wallet.Money;
            for(int r=0;r<=24&&cells.Count<5;r++)for(int x=-r;x<=r&&cells.Count<5;x++)for(int z=-r;z<=r&&cells.Count<5;z++){
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=r)continue;
                var cell=origin+new Vector2Int(x,z);
                outskirts.Plan(cell,cell,choice,false);
                if(outskirts.Reason!=null||g.StreetAt(ParisWorld.Point(cell),outskirts.Closest(ParisWorld.Point(cell)),80)<0||!outskirts.Apply())continue;
                cells.Add(cell);
            }
            Check(cells.Count==5&&wallet.Money<cash,"five lots for new homes");
            if(cells.Count<5)yield break;
            long Key(int k)=>ParisRegion.SiteKey(cells[k]);
            ParisRegion.Address Place(int k)=>g.places[g.SitePlace(cells[k])];
            ParisSite Site(int k)=>Array.Find(wallet.ParisSites,s=>s.Cell==cells[k]);
            void Alter(int k,int ready,int empty){
                var next=(ParisSite[])wallet.ParisSites.Clone();int i=Array.FindIndex(next,s=>s.Cell==cells[k]);
                next[i].ready=ready;next[i].empty=empty;wallet.ParisSites=next;sim.Refresh();
            }
            for(int k=0;k<5;k++)Check(Place(k).rising&&!Place(k).Open&&Place(k).residents==0,"nobody moves in before the permit");
            // Homes in an older save have no completion day and stay open.
            Alter(4,0,0);
            Check(Place(4).Open&&Place(4).residents>0,"homes from an older save stay open");
            var timer=System.Diagnostics.Stopwatch.StartNew();sim.Step();
            Debug.Log($"Metropolis permits filed in a day of {timer.ElapsedMilliseconds} ms");
            for(int k=0;k<4;k++)Check(sim.Book.PlanAt(Key(k))>=0,"plans filed for suburban lot "+k);
            Check(sim.Book.PlanAt(Key(4))<0,"no plans for homes that already stand");
            // Undo removes the last lots only. The others keep their new dates.
            int kept=Site(0).ready;
            Check(outskirts.Undo()&&outskirts.Undo()&&outskirts.SiteCount==3&&Site(0).ready==kept&&sim.Book.PlanAt(Key(0))>=0,"undo keeps other permits");
            Check(sim.Book.PlanAt(Key(3))<0&&sim.Book.projects.FindAll(p=>p.plan==PlanState.Waiting).Count==3,"plans leave with their lot");

            Open(Panel.Housing);ShowMarket(PlansPage);
            for(int j=0;j<30;j++)yield return null;
            noticeEnd=0;yield return photo("SuburbPermits");
            yield return Press(W-351+100,174+70+68+30+20);
            Check(marketPage==PlanPage&&marketFlat>0,"open a suburban plan");
            long first=marketFlat;
            for(int j=0;j<60;j++)yield return null;
            yield return Press(W-351+291,174+30+30+70+96+8+25+33+14);
            Check(planLevy==HousingBook.LevyStep,"ask a suburban builder for a payment");
            noticeEnd=0;yield return photo("SuburbPlan");
            float buttons=174+30+30+70+96+8+25+66+24+32+30+19;
            yield return Press(W-351+74,buttons);
            Check(sim.Book.projects[sim.Book.PlanAt(first)].plan==PlanState.Approved,"approve a suburban plan");
            int yes=0;while(yes<2&&Key(yes)!=first)yes++;
            int no=(yes+1)%3,quiet=(yes+2)%3;
            MarketBack();OpenPlan(Key(no));yield return null;
            yield return Press(W-351+231,buttons);
            Check(sim.Book.projects[sim.Book.PlanAt(Key(no))].plan==PlanState.Refused,"refuse a suburban plan");
            Close();

            // The answers have to survive a save made before they count.
            string temp=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{WriteSave(temp,SnapshotNow());Begin(false,ReadSave(temp));SetSpeed(0);}
            finally{File.Delete(temp);}
            g=sim.Region;
            Check(sim.Book.projects[sim.Book.PlanAt(Key(yes))].plan==PlanState.Approved&&
                sim.Book.projects[sim.Book.PlanAt(Key(no))].plan==PlanState.Refused&&
                sim.Book.projects[sim.Book.PlanAt(Key(quiet))].plan==PlanState.Waiting&&Place(yes).rising,"reload suburban permits");

            long fees=wallet.housingFlows.permits;
            sim.Step();
            Check(sim.Book.PlanAt(Key(yes))<0&&sim.Homes.Building(Key(yes),out int left)&&left<=Catalog.Duration(choice),"suburban work starts after approval");
            Check(wallet.housingFlows.permits>fees,"the suburban builder pays the city");
            Check(Site(no).empty==wallet.Day+HousingBook.RefusedDays&&sim.Book.PlanAt(Key(no))<0,"a refused suburban plot stays empty");
            sim.Refresh();
            Check(Place(no).homes==0&&!Place(no).Open,"nothing stands on the refused plot");
            focus=goal=Place(no).point;distance=goalDistance=90;PlaceCamera();
            InspectAddress(g.SitePlace(cells[no]),Place(no).hub);
            for(int j=0;j<50;j++)yield return null;
            noticeEnd=0;yield return photo("SuburbRefused");
            inspectArea=inspectPlace=-1;
            int opened=-1;string days="";
            for(int day=0;day<16&&opened<0;day++){
                timer.Restart();sim.Step();days+=" "+timer.ElapsedMilliseconds;yield return null;
                Check(!sim.Homes.Building(Key(yes),out _)||Place(yes).residents==0,"nobody lives on a building site");
                Check(Place(no).homes==0,"the refused plot is still empty");
                if(Place(yes).residents>0&&Place(quiet).residents>0)opened=wallet.Day;
            }
            Check(opened>0,"approved and unanswered suburban homes open");
            Check(sim.Book.BuiltDay(Key(yes))>0&&wallet.HousingBuilt>0,"the builder owns the finished homes");
            focus=goal=Place(yes).point;distance=goalDistance=90;PlaceCamera();
            for(int j=0;j<50;j++)yield return null;
            yield return photo("SuburbOpened");
            // Skip most of the wait, then builders apply for the plot again.
            Alter(no,0,wallet.Day+1);
            sim.Step();
            Check(Site(no).empty==0&&sim.Book.PlanAt(Key(no))>=0,"builders apply again after the wait");
            Debug.Log($"Metropolis permits {wallet.HousingApproved} approved, {wallet.HousingRefused} refused, {wallet.HousingBuilt} homes built, first residents on day {opened}, days took{days} ms");
            HousingBook.Proof=false;
        }
    }
}
