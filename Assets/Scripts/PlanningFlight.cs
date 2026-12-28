using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Runs in the isolated diagnostic city. Use the actual placement,
        // inspection and undo paths, including synthetic IMGUI clicks.
        IEnumerator PlanningFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string name){
                if(!ok)Debug.LogError("Planning failed "+name);
                else Debug.Log("Planning passed "+name);
            }
            void Pose(int address,float pitch,float range){
                focus=goal=Pos(address%N,address/N)+Vector3.up*4;
                tilt=goalTilt=pitch;angle=goalAngle=-21;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Close();SetSpeed(0);cycle=false;clock=10.5f;localTime=7.92f;
            Pose(Index(54,56),42,251);
            yield return photo("Harbor");
            int cash=wallet.Money;
            yield return Press(BarKey(TransitMenu));
            var busiest=PeakQueue();
            Check(busiest.count>0,"live queue");
            yield return photo("Queue");
            if(busiest.count>0){
                VisitQueue(busiest.line,busiest.stop);
                Check(panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail,"visit busiest stop");
            }
            Close();noticeEnd=0;Open(Panel.Budget);
            Check(CashOutlook(wallet,sim.Stats.Net,1,0)==(long)cash+sim.Stats.Net,"first month ledger");
            Check(CashOutlook(wallet,sim.Stats.Net,3,100)==CashOutlook(wallet,sim.Stats.Net,3,0)-300,"staffing scenario");
            yield return photo("Outlook");
            Close();
            ReadAlerts();
            int alert=problems.FindIndex(e=>e.issue==BuildingIssue.Fire);
            Check(alert>=0,"fire alert");
            if(alert>=0){
                int id=problems[alert].lot;
                var pin=new ProblemPin();pin.members.Add(problems[alert]);VisitIssue(pin,0);
                yield return Press(109,287);
                Check(panel==Panel.Layers&&layer==Layer.Fire,"coverage shortcut");
                DismissLayers();
                Check(selected==id&&openIssues!=null&&layer==Layer.Natural,"map returns to issue");
                yield return Press(300,287);
                Check(remedyLot==id&&layer==Layer.Fire,"issue opens response options");
                Pose(id,48,280);
                yield return photo("Compare");
                yield return Press(180,428);
                Check(tool==(int)Kind.Fire&&design[tool]==2,"station selection");
                int place=-1;
                for(int r=1;r<=10&&place<0;r++)
                for(int z=-r;z<=r&&place<0;z++)
                for(int x=-r;x<=r;x++){
                    if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
                    var box=new Footprint(id%N+x,id/N+z,1,1);
                    if(CheckSite(box)!=null||sim.SiteGroup(box)!=tiles[id].group)continue;
                    place=box.Address;break;
                }
                Check(place>=0,"connected station site");
                if(place>=0){
                    int before=tiles[id].coverage[2];hover=place;Preview();
                    Check(hasCoverage&&coverageGains>0&&coverageAtLot>=before&&price==4400,"station forecast");
                    int projected=coverageAtLot;
                    yield return photo("Protection");
                    Check(cash==wallet.Money&&tiles[place].kind==Kind.Empty&&tiles[id].coverage[2]==before,"forecast read only");
                    ReturnToIssue();
                    Check(tool==0&&layer==Layer.Natural&&selected==id&&cash==wallet.Money,"cancel and restore");
                    CompareResponse(id,Kind.Fire);
                    yield return Press(180,428);
                    hover=place;Preview();Commit();
                    Check(wallet.Money==cash-4400&&tiles[place].kind==Kind.Fire&&watchResponse==id,"station purchase");
                    UndoEdit();CheckResponse();
                    Check(wallet.Money==cash&&tiles[place].kind==Kind.Empty&&watchResponse<0,"station refund");
                    Debug.Log("Planning target coverage "+before+" to "+projected);
                }
            }
            // Replaying the current provider in its original slot must reproduce
            // the actual district totals, including oversubscribed households.
            const int n=16,home=7*n+4,first=home+1;
            var lots=new Tile[n*n];var scratch=new int[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[first+2*n].kind=Kind.Water;
            for(int j=0;j<3;j++)lots[first+j]=new Tile{kind=(Kind)((int)Kind.Waste+j),level=1,design=1};
            using(var test=new CitySim(lots,n)){
                for(int j=0;j<3;j++){
                    int id=first+j;
                    test.ProjectCoverage(id,lots[id],scratch,false);
                    Check(scratch[home]==80&&scratch[home]==lots[home].coverage[j],lots[id].kind+" replay matches allocation");
                    var outage=lots[id];outage.power=false;
                    test.ProjectCoverage(id,outage,scratch,false);
                    Check(scratch[home]==0&&lots[home].coverage[j]==80,"unpowered draft and live data");
                }
                lots[first+3]=lots[first];test.Refresh();
                test.ProjectCoverage(first+3,lots[first+3],scratch,false);
                Check(scratch[home]==80&&lots[first].coverage.x+lots[first+3].coverage.x==80,"no double coverage");
                lots[8*n+5]=lots[8*n+6]=default;test.Refresh();
                test.ProjectCoverage(first+2,lots[first+2],scratch,false);
                Check(scratch[home]==0&&lots[home].coverage.z==0,"unconnected fire station");
            }
            int model=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(t.kind!=Kind.Homes||Architecture.CustomModel(t)||!Architecture.CanFinish(t)||t.level<3)continue;
                int level=Architecture.InteriorModelLevel(t);
                var lot=new Lot(null,StyleSeed(id%N,id/N),level,t.design,t.income);
                string name=lot.KitName(t,level);
                if(name==null)continue;
                t.style=new BuildingStyle{wall=2,trim=1};
                Check(lot.KitName(t,level)==name,"wall and trim retain "+name);model=id;break;
            }
            Check(model>=0,"loaded modular housing");
            if(model>=0){
                PickTool(0);InspectLot(model);profile=ProfilePage.Architecture;finishLot=model;
                draftStyle=new BuildingStyle{wall=2,trim=1};RefreshFinish();
                Pose(model,21,56);yield return photo("Finishes");
                Check(cards.StudyKit!=null,"selected preview uses actual modules");Close();
            }
            Open(Panel.City);highContrast=largerText=true;yield return photo("Accessibility");Close();
            PickTool((int)Kind.Water);preferredSize[tool]=Vector2Int.one;design[tool]=1;
            for(int i=0;i<Count;i++){
                if(tiles[i].kind!=Kind.Empty)continue;
                var box=new Footprint(i%N,i/N,1,1);
                if(sim.SiteGroup(box)==0||CheckSite(box)!=null)continue;
                hover=i;Preview();Pose(i,48,271);yield return photo("WaterSupply");break;
            }
            highContrast=largerText=false;
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            lotSettings[2]=LotRules.Preset(1);lotSettings[2].parking=10;design[2]=1;preferredSize[2]=new Vector2Int(1,2);
            StoreLayout();design[2]=3;lotSettings[2]=default;RestoreLayout();
            Check(design[2]==1&&lotSettings[2].parking==10&&FollowRoad,"layout restore");
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Check(quote.sites>1&&quote.sites==frontParcels.Count&&quote.area==frontArea&&quote.initial>0&&quote.limit>=quote.initial,"measured parcel quote");
            Pose(Index(43,48),59,232);yield return photo("ParcelReview");
            int current=price,amount=quote.sites;
            contextVisible=false;Preview();
            Check(quote.sites==amount&&price==current,"zoning layer off preserves quote");
            contextVisible=true;Preview();
            Commit();PickTool(0);
            Check(current>0&&wallet.Money==cash-current&&ParcelBook.For(tiles).sites.Count>=amount,"measured purchase");
            UndoEdit();Check(wallet.Money==cash,"row refund");

            Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(1);resurface=true;design[1]=5;anchor=Index(45,58);hover=Index(59,58);Preview();
            Check(streetQuote.count==15&&streetQuote.metres==240&&streetQuote.upkeep==15&&streetQuote.lost==15&&price==720,"cycle track quote");
            Pose(Index(51,58),49,262);yield return photo("StreetDesigner");
            Commit();anchor=-1;
            Check(tiles[Index(50,58)].design==5,"cycle tracks applied");UndoEdit();
            Check(tiles[Index(50,58)].design==0,"street undo");
            PickTool(1);resurface=true;design[1]=0;edgeChoice=Streets.Benches;
            anchor=Index(47,58);hover=Index(54,58);Preview();
            streetPalette=true;Pose(Index(51,58),36,117);yield return photo("Furniture");
            Commit();anchor=-1;streetPalette=false;
            Check(tiles[Index(50,58)].layout==Streets.Benches&&Footprint.ValidMap(tiles),"benches on upgraded street");
            PickTool(0);Save();FinishSave();Open(Panel.Load);
            Check(slot!=null&&slot.money==wallet.Money&&saveThumbnail!=null,"thumbnail and save balance");
            yield return photo("SavedCity");
            Close();LoadCity(false);SetSpeed(0);
            Check(tiles[Index(50,58)].layout==Streets.Benches,"furniture save and reload");
            Begin(false);Close();SetSpeed(0);PickTool(CurveTool);design[1]=0;edgeChoice=Streets.Trees;
            foreach(int tile in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=tile;ClickCurve();}
            int bendId=Index(51,60);
            Check(Curves.Curved(tiles[bendId])&&tiles[bendId].layout==Streets.Trees,"curved edges applied");
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[bendId].layout==Streets.Trees,"curved edge reload");
            Debug.Log("Planning finished");
        }
    }
}
