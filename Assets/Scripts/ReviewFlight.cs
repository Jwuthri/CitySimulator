using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ReviewFlight(Func<string,IEnumerator> shot){
            int errors=0;
            void Check(bool ok,string label){
                if(ok)Debug.Log("Review passed "+label);
                else {errors++;Debug.LogError("Review failed "+label);}
            }
            string folder=Path.Combine(Application.temporaryCachePath,"Review-"+Guid.NewGuid().ToString("N"));
            string path=Path.Combine(folder,"control.tide");
            void Write(string file){
                var data=SnapshotNow();
                WriteSave(file,data);StoreCard(file,DescribeSave(data));
            }
            void Reopen(string file){Begin(false,ReadSave(file));SetSpeed(0);Close();}
            SetSpeed(0);cycle=hideUI=false;compactHud=largerText=true;clock=12;wallet.Money=1000000;
            string root=wallet.ReviewOrigin;
            try{
                Open(Panel.Goals);reportTab=4;
                Check(!PendingReview&&LastReview==0,"first year has no completed review");
                yield return shot("ReviewFirst");Close();
                int id=Array.FindIndex(tiles,t=>LocalStyle.Eligible(t));
                int pack=catalog.FindIndex(p=>p.id=="pier");
                Check(id>=0&&pack>0&&catalog[pack].issue==null,"installed style dependencies "+(pack<0?"missing":catalog[pack].issue));
                if(id<0||pack<=0)yield break;
                int cash=wallet.Money,access=sim.Frontage(id),identity=tiles[id].style.Key;
                focus=goal=Pos(id%N,id/N)+Vector3.up*4;
                distance=goalDistance=72;tilt=goalTilt=32;angle=goalAngle=38;PlaceCamera();
                OpenStyles();oneStyleBlock=true;PreviewStyle(pack);view.Rebuild(true);
                Check(view.PackAt(id)!=null&&view.PackAt(Count-1)==null&&SnapshotNow().stylePack==null,"preview one block without changing the save");
                yield return shot("ReviewStyle");
                var custom=tiles[id];custom.style=new BuildingStyle{wall=4};
                Check(view.Dressed(custom).style.wall==4&&view.Dressed(tiles[id]).style.Key!=identity,"paid finish has priority");
                var missing=JsonUtility.FromJson<LocalStyle>(JsonUtility.ToJson(catalog[pack]));missing.props="missing@1";
                Check(missing.Support()!=null,"unresolved prop collection");
                FinishStyle(true);
                Check(view.PackAt(Count-1)!=null&&wallet.Money==cash&&sim.Frontage(id)==access&&tiles[id].style.Key==identity&&
                    view.localStyle.Paint(5,9)==0,"apply keeps identity, service fleet, access and money");
                Write(path);Reopen(path);
                Check(activePack=="pier"&&wallet.ReviewOrigin==root,"reopen active pack and lineage");
                var old=ReadSave(path);old.stylePack="missing-pack";
                Begin(false,old);SetSpeed(0);
                Check(unavailablePack&&view.localStyle==null&&wallet.Money==cash&&tiles[id].style.Key==identity,"missing pack fallback");
                OpenGraphics();int prior=SceneDetail.value;
                for(int f=0;f<36;f++)yield return null;
                baselineTime=frameText;
                var eye=cam.transform.position;
                SetGraphics(0);
                for(int f=0;f<36;f++)yield return null;
                Check(historyCount>=24&&cam.transform.position==eye&&wallet.Money==cash&&sim.Frontage(id)==access,"frame sampling on fixed street");
                yield return shot("ReviewGraphics");
                FinishGraphics(false);Close();
                Check(SceneDetail.value==prior,"graphics revert");
                wallet.Tax++;sim.Refresh();
                int corner=-1;
                for(int j=0;j<tiles.Length-1;j++){
                    if(j%N<N-1&&tiles[j].kind==Kind.Empty&&tiles[j+1].kind==Kind.Empty&&
                       earth.Open(j)&&earth.Open(j+1)&&tiles[j].land==Land.Plain&&tiles[j+1].land==Land.Plain&&sim.Frontage(j)>=0){
                        corner=j;break;
                    }
                }
                Check(corner>=0,"clear service site");
                if(corner<0)yield break;
                tiles[corner+1]=new Tile{kind=Kind.Road};
                ApplyEdit(new Edit{street=true});
                string fork=Path.Combine(folder,"fork.tide");
                int repair=-1;
                for(int day=1;day<=359;day++){
                    if(day==43){
                        tiles[corner]=new Tile{kind=Kind.School,level=1,build=2};
                        sim.Refresh();view.Changed();
                    }
                    if(day==331){
                        for(int j=0;j<sim.BuildingCount;j++){
                            int lotId=sim.BuildingId(j);var t=tiles[lotId];
                            if(t.kind!=Kind.Homes||t.people<1||Catalog.Capacity(t)<=t.people||PriceWork(lotId,Intervention.Repair).error!=null)continue;
                            repair=lotId;break;
                        }
                        Check(repair>=0,"occupied home for branch comparison");
                        if(repair<0)yield break;
                        tiles[repair].condition.closed=1;tiles[repair].condition.valueDays=120;
                        sim.Refresh();TrackStreet(repair);Write(fork);
                    }
                    AdvanceCityDay();
                    if(day%12==0)yield return null;
                }
                Check(!PendingReview&&wallet.MonthlyAccounts.Length==11,"no early review");
                Write(path);Reopen(path);
                AdvanceCityDay();noticeEnd=0;
                var a=new AnnualReview(wallet.MonthlyAccounts,360);
                long sum=0;foreach(var m in wallet.MonthlyAccounts)sum+=m.paid;
                Check(PendingReview&&a.complete==12&&a.paid==sum&&a.changes.Count>=3,"12 closes, operating total and changes");
                Check((a.rows[0].markers&ReviewRules.Budget)!=0,"budget marker");
                Check((a.rows[0].markers&ReviewRules.Road)!=0&&(a.rows[1].markers&ReviewRules.Service)!=0,"road edit and service opening markers");
                Debug.Log($"Review year {a.complete} complete, operating {a.paid}, debt payments {a.service}, sales {a.sales}");
                yield return shot("ReviewNotice");
                Open(Panel.Goals);reportTab=4;yield return shot("ReviewYear");Close();
                string after=Path.Combine(folder,"year.tide");
                Write(after);Reopen(after);
                Check(PendingReview,"pending review restored");
                DismissReview();Write(after);Reopen(after);
                Check(!PendingReview&&LastReview==360,"dismissal persists");
                long stamp=File.GetLastWriteTimeUtc(after).Ticks;
                var control=ReadSummary(after,"Control",1,false);
                Check(control.history!=null&&control.history.Problem(root,360,out var close)==null&&close.people==sim.Stats.Population,"preview summary matches residents");
                var h=control.history;
                if(h==null)yield break;
                Check(h.Problem("other",360,out _)!=null&&h.Problem(root,390,out _)!=null,"different city and missing month");
                h.calendar=365;Check(h.Problem(root,360,out _)!=null,"different calendar");h.calendar=360;
                var end=h.rows[11];
                h.rows[11].people=0;Check(h.Problem(root,360,out _)!=null,"empty population");
                h.rows[11]=end;h.rows[11].rules++;Check(h.Problem(root,360,out _)!=null,"different rules");
                h.rows[11]=end;h.rows[11].measuredDays=7;
                Check(h.Problem(root,360,out _)!=null&&new AnnualReview(h.rows,360).complete==11,"incomplete month excluded");
                h.rows[11]=end;
                Reopen(fork);
                Check(OrderWork(repair,Intervention.Repair),"branch repair ordered");
                for(int d=0;d<30;d++)AdvanceCityDay();
                Check(tiles[repair].condition.repaired&&Watched(repair)>=0,"repair completed with saved baseline");
                cash=wallet.Money;
                branches.Clear();branches.Add("");branches.Add("Control");
                recentSaves.Clear();recentSaves.Add(control);
                Open(Panel.Branches);branchIndex=0;branchAuto=false;slot=null;
                yield return shot("ReviewRecent");OpenComparison();
                Check(compareDay==360&&comparison.Count==2&&comparison.TrueForAll(c=>c.problem==null)&&wallet.Money==cash&&
                      File.GetLastWriteTimeUtc(after).Ticks==stamp,"read-only control comparison at common close");
                yield return shot("ReviewCompare");
                ShowStreetComparison(Watched(repair));
                var tracked=streetReadings[compareSite];
                var myStreet=comparison.Find(c=>c.index<0).history;
                Check(SiteProblem(h,root,tracked,360,out var unpaid)==null&&unpaid.paid==0&&
                      SiteProblem(myStreet,root,tracked,360,out var paid)==null&&paid.paid>0,"tracked works across branches");
                yield return shot("ReviewStreet");
                Check(SiteProblem(null,root,tracked,360,out _)!=null,"no street preview");
                var alternate=tracked.Copy();alternate.baseline++;
                Check(SiteProblem(h,root,alternate,360,out _)=="Different baseline","unrelated street baseline");
                int at=Array.FindIndex(h.street,s=>s.day==360&&s.id==repair);
                var original=h.street[at];h.street[at].days=14;
                Check(SiteProblem(h,root,tracked,360,out _)!=null,"partial street close");
                h.street[at].mask=-1;
                Check(SiteProblem(h,root,tracked,360,out _).StartsWith("Site replaced"),"replaced site excluded");
                h.street[at]=original;compareSite=-1;
                // Force a tie, then change just the preview in memory to check both sort directions.
                var live=ReviewRules.Month(wallet.MonthlyAccounts,360);
                h.rows[11]=live;RankBranches();
                Check(comparison.TrueForAll(r=>r.rank==1),"equal readings share first place");
                h.rows[11].people++;h.rows[11].gaps++;
                compareSort=0;RankBranches();
                Check(comparison[0]==control&&comparison[1].rank==2,"population ranks higher first");
                compareSort=3;RankBranches();
                Check(comparison[1]==control&&control.rank==2,"service gaps rank lower first");
                h.rows[11]=end;compareSort=4;Close();
                var staged=StageCity("Control",false,()=>ReadSave(after),validating:true);
                int stages=0;
                while(staged.MoveNext()){
                    stages++;
                    if(loadStage=="Connecting roads and transit")yield return shot("ReviewLoading");
                    yield return staged.Current;
                }
                Check(stages==5,"five loading stages rendered");
                SetSpeed(0);
                Check(loadStage==null&&wallet.Day==360&&wallet.ReviewOrigin==root,"staged save load");
                var map=new GeneratedMap(new Landscape{version=1,layout=3,seed=19,water=38,forest=46,ridges=40});
                int lot=map.center;
                map.tiles[lot]=new Tile{kind=Kind.Homes,level=2};
                map.tiles[lot+1]=new Tile{kind=Kind.Road};
                Begin(false,new Snapshot{generated=map,landscape=map.settings,tiles=map.tiles,city="Inlet",
                    focus=Pos(lot%N,lot/N),distance=99,angle=35,tilt=45,localTime=9});
                SetSpeed(0);Close();OpenStyles();PreviewStyle(catalog.FindIndex(p=>p.id=="pier"));FinishStyle(true);
                Check(activePack=="pier"&&LocalStyle.CurrentCity=="generated","generated map opt-in");
                OpenStyles();PreviewStyle(0);FinishStyle(true);Write(after);Reopen(after);
                Check(view.localStyle==null&&activePack==null&&Bay.Generated!=null,"generated city reset and reload");
                Debug.Log("Review finished "+errors+" errors");
            }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
        }
    }
}
