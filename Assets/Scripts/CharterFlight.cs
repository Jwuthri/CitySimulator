using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static void CharterCheck(bool good,string text){
            if(!good)Debug.LogError("Charter FAIL "+text);
            else Debug.Log("Charter PASS "+text);
        }

        // An isolated simulation world in this same player. No save slots or
        // scene data are used by the two-grid conservation test.
        static void TunnelTrial(){
            const int n=32,first=8*n+4,last=8*n+26;
            var cells=new Tile[n*n];
            for(int j=0;j<5;j++){
                cells[first+j].kind=Kind.Road;cells[last-j].kind=Kind.Road;
            }
            cells[first+n]=new Tile{kind=Kind.Power,level=1};
            cells[first+n+1]=new Tile{kind=Kind.Water,level=1};
            cells[last+n]=new Tile{kind=Kind.Homes,level=1,people=6};
            using var world=new CitySim(cells,n);
            using var tubes=new MetroNetwork(world,null,false);
            CharterCheck(tubes.Add(0,first)==null&&tubes.Add(0,last)==null,"two stations purchased");
            world.Refresh();
            var route=tubes.Lines[0];
            int ga=cells[first].group,gb=cells[last].group;
            world.SiteSupply(ga,out int pa,out int wa);world.SiteSupply(gb,out int pb,out int wb);
            CharterCheck(ga!=gb&&!cells[last+n].power&&!cells[last+n].water,"isolated grid");
            int normal=route.Cost;
            route.mains=true;tubes.Refresh();world.Refresh();
            world.SiteSupply(ga,out int a,out int b);world.SiteSupply(gb,out int c,out int d);
            CharterCheck(a+c==pa+pb&&b+d==wa+wb&&pa-a==300&&wa-b==300,"power and water conserved");
            CharterCheck(cells[last+n].power&&cells[last+n].water&&cells[first].group!=cells[last].group&&
                world.Stats.MetroExpense==normal+route.Contract,"utility access and billed contract");
            var flow=world.TunnelFlow(0);
            CharterCheck(flow.x==300&&flow.y==300,"terminal meters show measured flow");
            world.Step();
            world.SiteSupply(ga,out int after,out _);
            CharterCheck(after==a&&world.TunnelFlow(0).x==300,"no second transfer on cached day");
            cells[first]=default;tubes.Refresh();world.Refresh();
            CharterCheck(!route.Active&&world.TunnelFlow(0).x==0&&!cells[last+n].water&&world.State.MetroCost==0,"broken line suspends service");
            CharterCheck(NetworkJob.Transfer(5,-300)==5&&NetworkJob.Transfer(-400,0)==0&&
                NetworkJob.Transfer(-20,12)==-12,"no export from a deficit");
        }

        static void LetterTrial(){
            const int n=16,home=7*n+8;
            var cells=new Tile[n*n];
            cells[home]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=12};
            for(int j=3;j<13;j++)cells[8*n+j].kind=Kind.Road;
            using var town=new CitySim(cells,n);
            for(int i=0;i<3;i++)town.Step();
            var opened=town.State.letter;
            CharterCheck(opened.author>0&&opened.issue==LetterTopic.Park,"park request opened");
            cells[home-1]=new Tile{kind=Kind.Park,level=1};town.Refresh();
            for(int i=0;i<5;i++)town.Step();
            CharterCheck(town.State.letter.clearDays==5&&town.State.lettersResolved==0,"letter pending during service trial");
            cells[home-1]=default;town.Refresh();town.Step();
            CharterCheck(town.State.letter.clearDays==0,"interrupted service resets streak");
            cells[home-1]=new Tile{kind=Kind.Park,level=1};town.Refresh();
            for(int i=0;i<7;i++)town.Step();
            CharterCheck(town.State.lettersResolved==1&&town.State.letter.author==0,"one resolution after seven continuous days");
        }

        IEnumerator CharterFlight(Func<string,IEnumerator> photo){
            SetSpeed(0);Close();noticeEnd=0;
            if(Screen.width<=1280)largerText=true;
            TunnelTrial();LetterTrial();
            var last=new CityCharter{signed=true,chapter=6};
            bool CloseMonth(int day,int cash)=>last.Advance(day,new CityStats{Population=100},51,0,0,0,false,default,0,cash);
            CharterCheck(!CloseMonth(30,100)&&!CloseMonth(30,100)&&last.streak==1&&!CloseMonth(60,-1)&&last.streak==0&&
                !CloseMonth(90,0)&&!CloseMonth(120,0)&&CloseMonth(150,0)&&!CloseMonth(180,0)&&last.finish==150,
                "deficit resets final streak and completion is permanent");
            var large=CityCharter.Proposal(new CityStats{Population=1000000,Employed=600000});
            large.signed=true;
            CharterCheck(large.BlockTarget==240&&large.StreetTarget==900000&&large.JobTarget==540000&&
                large.FinalTarget==900000&&!large.Advance(30,default,100,0,0,239,false,default,0,0)&&
                large.Advance(60,default,100,0,0,240,false,default,0,0)&&
                !large.Advance(90,new CityStats{Population=900000,Employed=539999},100,0,0,0,false,default,0,0),
                "large city floors and exact boundary");
            var small=CityCharter.Proposal(default);
            CharterCheck(small.BlockTarget==24&&small.StreetTarget==50&&small.JobTarget==20&&small.FinalTarget==100,
                "new towns and legacy charter minimums");
            var fire=new CivicLife();
            int calls=0;
            for(int d=1;d<=360;d++)if(fire.FireDue(d,100)){calls++;fire.fireDay=d;}
            CharterCheck(calls==1&&fire.fireDay==134,"100 residents generate one call in the first year");
            var ballot=new CityState{Day=120,charter=new CityCharter{signed=true,chapter=3},civic=new CivicLife{due=360}};
            CharterCheck(!ballot.CallVote(),"early poll requires a pledge");
            ballot.civic.Campaign(1,default);
            CharterCheck(ballot.CallVote()&&ballot.civic.due==180&&ballot.civic.target==5,"60 day vote keeps pledge");
            ballot.civic.Election(180,default);ballot.civic.Campaign(0,default);ballot.Day=180;
            CharterCheck(!ballot.CallVote()&&ballot.civic.due==540,"loss restores normal term with no second shortcut");
            var council=new CityState{Day=600,economy=new LocalEconomy{phase=2},charter=new CityCharter{signed=true},civic=new CivicLife{wins=1}};
            CharterCheck(council.RenewalDiscount==35,"recession and mandate combine");
            council.civic.lost=true;
            CharterCheck(council.RenewalDiscount==15,"loss ends mandate discount");
            CharterCheck(DevelopmentJob.FrontagePace(10,true,0,0)>DevelopmentJob.FrontagePace(0,false,60,20),"infill preference");
            var mesh=new Mesh();var g=new Geo();
            Transit.SignalCrew(g,0,1);g.Write(mesh);var still=mesh.vertices;
            g.Clear();Transit.SignalCrew(g,1,1);g.Write(mesh);var signal=mesh.vertices;
            int changed=0;
            for(int i=0;i<still.Length;i++)if(still[i]!=signal[i])changed++;
            CharterCheck(changed>20&&changed<still.Length,"animated signal and planted boots");
            Destroy(mesh);
            Open(Panel.Goals);yield return null;yield return null;
            yield return Press(W-297,130);
            CharterCheck(reportTab==6&&!wallet.charter.signed,"open charter from goals");
            yield return photo("Opening");
            yield return Press(W-192,638);
            CharterCheck(wallet.charter.Running,"sign with pointer");
            if(!wallet.charter.signed){Debug.LogError("Charter FAIL cannot continue");yield break;}
            CharterCheck(Unsaved,"paused charter marks city dirty");
            int initialPeople=sim.Stats.Population;
            if(sim.TryScheduled(0,out var founder,out _))sim.TrackLine(founder);
            wallet.civic.Campaign(2,sim.Stats);
            for(int j=0;j<3;j++)sim.Step();
            OpenCharter(1);yield return photo("Letter");
            int author=wallet.letter.author;
            CharterCheck(author>0,"dated service request");
            Close();Open(Panel.Metro);ChooseMetro(1);railExpanded=true;
            var line=metro.Lines[1];
            int cost=wallet.MetroCost,wait=line.Headway,oldFleet=line.Fleet;
            SetService(2,true);
            CharterCheck(line.Fleet>oldFleet&&line.Headway<wait&&wallet.MetroCost==cost+line.Contract+72*(line.Fleet-oldFleet)&&
                sim.MetroHeadways[1]==line.Headway,"timetable and monthly charges");
            serviceSheet=true;yield return photo("Metro");
            yield return Press(W-300,420);
            CharterCheck(line.service==1&&line.Headway>=wait,"economy service pointer");
            UndoEdit();
            UndoEdit();
            CharterCheck(!line.mains&&line.service==0&&wallet.MetroCost==cost,"undo metro contract");
            SetService(2,true);Close();
            var path=System.IO.Path.Combine(Application.temporaryCachePath,"charter-flight-"+Guid.NewGuid().ToString("N")+".tide");
            try{
                WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);
                CharterCheck(wallet.charter.Running&&wallet.charter.foundingPopulation==initialPeople&&wallet.letter.author==author&&metro.Lines[1].Linked&&
                    metro.Lines[1].service==2,"save and load in progress");
                for(int j=wallet.Day;j<30;j++)sim.Step();
                OpenCharter();yield return photo("Campaign");
                OpenCharter(2);yield return photo("Assets");
                CharterCheck(wallet.lineage?.Length==1&&wallet.charter.chapter==1,"family ledger and first checkpoint");
                Close();
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-wholeCharter")>=0){
                    bool snap=Array.IndexOf(Environment.GetCommandLineArgs(),"-earlyVote")>=0;
                    int limit=720;
                    for(int i=wallet.Day;i<limit&&wallet.charter.Running&&!wallet.Insolvent;i++){
                        sim.Step();
                        if(wallet.Day%15==0)yield return null;
                        if(wallet.Day%30!=0)continue;
                        var s=sim.Stats;var v=wallet.civic;var m=wallet.MonthlyAccounts[^1];
                        Debug.Log($"Charter day {wallet.Day} stage {wallet.charter.chapter} residents {s.Population} jobs {s.Employed} park {s.ParkCoverage} letters {wallet.lettersResolved} approval {v.approval} wins {v.wins} balance {m.paid-m.service} owners {sim.Market.Owners}/{sim.Market.Households}");
                        if(wallet.charter.chapter==3&&wallet.CanCallVote&&snap){
                            OpenCharter();noticeEnd=0;yield return photo("Ballot");
                            int vote=wallet.Day+60;
                            yield return Press(W-427,638);
                            CharterCheck(wallet.civic.due==vote&&wallet.charter.earlyVote==vote,"early election pointer");
                            Close();
                            WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);
                            CharterCheck(wallet.civic.due==vote&&!wallet.CanCallVote&&wallet.civic.pledge!=0,"early vote persists");
                        }
                        if(wallet.charter.chapter==6&&wallet.charter.streak==2){
                            OpenCharter();noticeEnd=0;yield return photo("Review");Close();
                        }
                        if(wallet.charter.chapter==4&&sim.CharterBlocks().repaired<0){
                            for(int j=0;j<sim.BuildingCount;j++){
                                int lot=sim.BuildingId(j);
                                if(tiles[lot].kind==Kind.Homes&&OrderWork(lot,Intervention.Repair))break;
                            }
                        }
                    }
                    OpenCharter();noticeEnd=0;yield return photo("Final");
                    CharterCheck(wallet.charter.chapter==7,"complete campaign");
                    CharterCheck(snap?wallet.charter.earlyVote>0&&wallet.charter.finish<510:
                        wallet.charter.earlyVote==0&&wallet.charter.completed?[3]==360,"selected election calendar");
                    WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));SetSpeed(0);
                    CharterCheck(wallet.charter.finish>0&&wallet.charter.completed?.Length==7,"final report reload");
                }
            }finally{System.IO.File.Delete(path);}
            Debug.Log("Charter finished");
        }
    }
}
