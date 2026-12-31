using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Unity.Collections;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        // An isolated auction with one crew. Exercise the production bid
        // job without introducing a fire or artificial credit in the trials.
        static bool RepairBid(){
            using var map=new NativeArray<Tile>(3,Allocator.Temp);
            using var sites=new NativeArray<Site>(3,Allocator.Temp);
            using var groups=new NativeArray<Haven.Network>(2,Allocator.Temp);
            using var ids=new NativeArray<int>(new[]{1,2},Allocator.Temp);
            using var counts=new NativeArray<int>(5,Allocator.Temp);
            using var zones=new NativeArray<int>(3,Allocator.Temp);
            using var offers=new NativeArray<PropertyQuote>(3,Allocator.Temp);
            using var reports=new NativeHashMap<int,Operations>(2,Allocator.Temp);
            using var started=new NativeList<Commission>(2,Allocator.Temp);
            using var waiting=new NativeList<BidWait>(2,Allocator.Temp);
            var job=new UpgradeJob{Map=map,Sites=sites,Networks=groups,Buildings=ids,Counters=counts,ZoneOf=zones,
                Quotes=offers,Reports=reports,Started=started,Waiting=waiting,Day=20,Rate=400,Appetite=1,
                Builders=new Builders{Credit=1000000000,Rate=400,Day=20}};
            job.Counters[4]=2;
            var net=job.Networks;
            net[1]=new Haven.Network{Generation=500,Supply=500,Demand=new ZoneDemand{Shops=new Unity.Mathematics.int2(80)}};
            var quotes=job.Quotes;
            quotes[2]=new PropertyQuote{Rent=3000,Units=3,Households=3};
            job.Map[1]=new Tile{group=1,kind=Kind.Shops,age=6,connected=true,power=true,water=true};
            job.Map[2]=new Tile{group=1,kind=Kind.Homes,level=1,age=90,connected=true,power=true,water=true,
                condition=new Viability{damage=5,fireCall=1}};
            var inputs=job.Sites;inputs[1]=new Site{Openings=200};
            job.Execute();
            bool lost=waiting.Length==1&&waiting[0].lot==1&&waiting[0].day==20&&waiting[0].repair==2;
            job.Map[2]=new Tile{kind=Kind.Homes,level=1,age=90};
            job.Day++;job.Execute();
            return lost&&waiting.Length==0&&job.Map[1].build>0;
        }

        IEnumerator StreetTrial(Func<string,IEnumerator> photo,string dir,bool twenty=false){
            string log=twenty?"Street20":"Street19";
            void Check(bool b,string what)=>Debug.Log(log+" "+(b?"PASS ":"FAIL ")+what);
            void Aim(float x=852,float z=968,float range=245,float yaw=-16){
                goal=focus=new Vector3(x,1,z);tilt=goalTilt=50;angle=goalAngle=yaw;distance=goalDistance=range;
                SetSun(11);PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            string save=Application.temporaryCachePath+"/"+log+"-"+Screen.width+".tide";
            void Restore(){Begin(false,ReadSave(save));Close();SetSpeed(0);zoneAdvanced=false;SetSun(11);}
            void Road(int a,int b,int c,int d){
                PickTool(1);design[1]=0;editLanes=resurface=false;anchor=Index(a,b);hover=Index(c,d);Preview();
                Check(problem==null,"road "+problem);if(problem==null)Commit();anchor=-1;PickTool(0);
            }
            void Town(){Begin(false);Close();SetSpeed(0);sim.Borrow();Road(43,58,65,58);}
            void Row(bool reverse=false,byte parking=0){
                PickTool(2);freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
                design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=parking;
                FixMetres(new Vector2Int(30,30));anchor=Index(reverse?55:48,59);hover=Index(reverse?48:55,59);
                Preview();Commit();seamUnlocked=true;
            }
            void TrySwitch(BlockSale row){
                foreach(int id in row.lots){
                    if(!Catalog.ForSale(tiles[id])||Eligible(sim.WaitingOn(id,out _)))continue;
                    foreach(var use in streetUses){
                        if(use==tiles[id].kind)continue;
                        ChooseListing(row,id,use);
                        if(changesToReview.Exists(pair=>pair.id==id)){
                            blockTitle=Array.IndexOf(row.lots,id);return;
                        }
                    }
                    ChooseListing(row,id,tiles[id].kind);
                }
            }
            largerText=Screen.width<=1280;
            bool changed=false,control=false;
            bool audit=Array.IndexOf(Environment.GetCommandLineArgs(),"-yearsOnly")<0;
            if(audit){
                if(twenty&&File.Exists(save+".fill")){
                    var recovered=ReadSave(save+".fill");
                    Begin(false,recovered);SetSpeed(0);
                    Check(wallet.rows[0].lots.Length>0&&Array.TrueForAll(wallet.rows[0].lots,id=>ParcelBook.For(tiles).sites.ContainsKey(id)),
                        "136 recovered interrupted survey "+wallet.rows[0].lots.Length);
                }
                Check(RepairBid(),"128 repair wins final crew, shop starts next auction");
                string legacy=Environment.GetEnvironmentVariable("TIDE_OLD");
                if(!string.IsNullOrEmpty(legacy)){
                    Begin(false,ReadSave(legacy));SetSpeed(0);int day=wallet.Day;sim.Step();
                    Check(wallet.Day==day+1,"legacy save day "+day);
                }
                Town();tiles[Index(45,57)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(46,57)]=new Tile{kind=Kind.Water,level=1};sim.Refresh();
                Row();Check(reviewingRow,"127 survey "+problem);
                if(reviewingRow){
                    var t=reviewTiles[0];int group=PlanGrid(0);int cash=wallet.Money;
                    var high=ZoneDemand.Even;high.Homes*=2;
                    var older=t;older.age=3;var active=t;active.build=3;
                    int need=CitySim.OpeningSize(t);
                    foreach(bool reverse in new[]{false,true}){
                        var net=sim.StartRound(group).net;net.openings.Homes=new Unity.Mathematics.int3(need*3,0,0);
                        net.Demand.Homes=new Unity.Mathematics.int3(100);
                        var keys=new List<ulong>{ZoneDemand.Rank(t,1,ZoneDemand.Even),ZoneDemand.Rank(t,2,high),
                            ZoneDemand.Rank(older,3,ZoneDemand.Even),ZoneDemand.Rank(active,4,ZoneDemand.Even)};
                        if(reverse)keys.Reverse();keys.Sort();
                        foreach(var k in keys){
                            int id=(int)(uint)k;net.Admit(k,t,id==2?high:ZoneDemand.Even,Permit.Ready,out int room);
                            Check((id!=1)==(room>=need),"127 priority "+id+" room "+room+" need "+need);
                        }
                    }
                    Check(ZoneDemand.Rank(t,1,high)<ZoneDemand.Rank(t,2,high),"127 address tie");
                    var frozen=new Dictionary<int,Permit>();
                    for(int i=0;i<reviewTiles.Count;i++)frozen[RowId(i)]=QuotePermit(i);
                    int first=0;
                    for(int j=1;j<reviewTiles.Count;j++)if(RowRank(j)<RowRank(first))first=j;
                    Check(sim.Replacement(RowId(first),RowId(first),PlanGrid(first),reviewTiles[first],out _)==QuotePermit(first),
                        "127 first-ranked revision matches");
                    ReviewQuote();Check(cash==wallet.Money&&quote.review==likelyStarts,"127 survey and stage "+quote.review+" / "+likelyStarts);
                    Aim();yield return photo("128-Dock");
                    if(twenty){
                        yield return photo("135-Plan");
                        var b=new Builders{Rate=400,Credit=10000000};int last=-1;
                        for(int demand=0;demand<=50;demand++){
                            var state=b.Ask(t,demand,default,default,default,out int percent);
                            if(percent>=100&&last<100)Check(state==Permit.Ready,$"139 break-even {demand}% · {last} to {percent}");
                            last=percent;
                        }
                        b.Social=50;
                        Check(b.Ask(t,72,default,default,default,out var pct)==Permit.Costs,"139 72% demand covers "+pct+"%");
                        b.Social=0;b.Credit=0;
                        Check(b.Ask(t,72,default,default,default,out _)==Permit.Credit,"139 credit after viability");
                    }
                    yield return Press(DockX+322,DockY-44);
                    Check(blockTab==6&&zoneAdvanced,"128 stage from dock");
                    OpenStage();Aim();yield return photo("127-Market");
                    if(twenty){
                        PickTool(0);Row(false,25);Aim(822,952,136);yield return photo("135-Access");
                    }
                    PickTool(0);Row(true);
                    Check(reviewSites.Count==frozen.Count&&wallet.Money==cash,"127 reversed count");
                    Debug.Log(log+" gaps "+heldGaps.Count+" count "+reviewSites.Count);
                    if(heldGaps.Count==0){PickTool(0);Row();}
                    if(twenty){
                        bool rear=YardEdit();Check(rear,"137 rear yard "+rowError);
                        if(rear){OpenStage();blockTab=5;Aim();yield return photo("137-Rear");undoStreet();}
                    }
                    bool garden=heldGaps.Count>0&&JoinGarden(heldGaps.Count-1);
                    Check(garden,"130 garden "+rowError+" "+seamReason);
                    if(garden){
                        int id=RowId(rowIndex),count=reviewSites.Count;var f=reviewSites[rowIndex].fit;
                        OpenStage();Aim();yield return photo("130-Garden");
                        if(twenty){
                            blockTab=5;yield return photo("137-Garden");
                            var yard=reviewSites[rowIndex];var prior=yard.yardOrigin;
                            if(yard.gardenPoints.Length>0){
                                Check(PaintYard(0)&&reviewSites[rowIndex].YardAt(0)==2,"137 paint shrub");
                                Aim(833,950,136);yield return photo("137-Paint");
                            }
                            Check(prior!=null&&yard.FrontSeed==prior.FrontSeed&&yard.gardenPoints.Length>0,"137 original door and planting");
                        }
                        ApplyRow();WriteSave(save,SnapshotNow());Restore();
                        Check(ParcelBook.For(tiles).sites.TryGetValue(id,out var site)&&site.sideGarden&&site.fit.area==f.area&&(!twenty||site.YardAt(0)==2)&&
                            wallet.rows[0].lots.Length==count,"130 garden reload");
                        if(twenty){
                            wallet.HousingRules.affordableShare=50;sim.Refresh();
                            OpenProjects();blockTitle=0;ReviewStreet(0);Aim();yield return photo("139-Cost");
                            int address=wallet.rows[0].lots[0];
                            var permit=sim.WaitingOn(address,out int demand);
                            Check(permit==Permit.Costs,"139 "+permit+" "+sim.BidDetails(address,tiles[address],tiles[address].group,demand));
                            listingOrder=0;streetFocus=false;Close();Watch(address,false);permitCard=true;
                            Aim();yield return photo("139-Sign");Close();Restore();
                        }
                        OpenProjects();blockTitle=0;ReviewStreet(0);
                        int funds=wallet.Money;
                        if(changesToReview.Count>0){
                            int title=changesToReview[0].id;var original=tiles[title];
                            blockTitle=Array.IndexOf(wallet.rows[0].lots,title);Aim();yield return photo("129-Fit");
                            bool applied=ApplyListings(wallet.rows[0]);
                            if(applied)UndoEdit();
                            Check(applied&&wallet.Money==funds&&tiles[title].wings.Same(original.wings)&&
                                tiles[title].rules.Equals(original.rules),"129 undo restores plan and cash");
                            if(twenty){
                                ReviewStreet(0);
                                var row=wallet.rows[0];int keep=row.lots[^1];
                                ChooseListing(row,keep,tiles[keep].kind);
                                foreach(var use in new[]{Kind.Shops,Kind.Offices,Kind.Industry}){
                                    ChooseListing(row,title,use);
                                    if(changesToReview.Exists(v=>v.id==title&&v.plan.kind==use))break;
                                }
                                Debug.Log(log+" 140 conversion "+listingUses[title]+" "+listingErrors.GetValueOrDefault(title));
                                Aim();yield return photo("140-Mix");
                                bool ok=ApplyListings(row);
                                Check(ok&&tiles[title].kind!=original.kind&&tiles[keep].kind==row.Use(row.lots.Length-1),"140 mixed change and keep");
                                if(ok)UndoEdit();
                                Check(wallet.Money==funds&&wallet.rows[0].number==row.number&&tiles[title].kind==original.kind,"140 undo restores title");
                            }
                            ReviewStreet(0);sim.Step();
                            Check(!ApplyListings(wallet.rows[0]),"129 stale quote");
                        }else Debug.Log(log+" garden market no fit");
                        listingOrder=0;streetFocus=false;Close();
                        if(twenty)for(int treatment=0;treatment<2;treatment++){
                            Restore();
                            for(int day=1;day<=720;day++){
                                if(day==91&&treatment==1){
                                    OpenProjects();blockTitle=0;ReviewStreet(0);
                                    var row=wallet.rows[0];
                                    if(changesToReview.Count==0)TrySwitch(row);
                                    Aim();yield return photo("140-Day90");
                                    Check(ApplyListings(row),"142 approved at day 90");
                                    listingOrder=0;streetFocus=false;Close();
                                }
                                sim.Step();if(day%24==0)yield return null;
                                if(day==30||day==90||day==360||day==720){
                                    int filled=0,residents=0,jobs=0;
                                    foreach(int lot in wallet.rows[^1].lots){
                                        var home=tiles[lot];if(home.people+home.jobs>0)filled++;
                                        if(home.kind==Kind.Homes)residents+=home.people;jobs+=Catalog.FilledJobs(home);
                                    }
                                    Debug.Log(log+$" garden {treatment} day {day} occupied {filled} people {residents} jobs {jobs} cash {wallet.Money}");
                                    if(day==720){Aim();yield return photo("142-Garden"+treatment);}
                                }
                            }
                        }
                        // Add a separate school only after both economic runs end.
                        if(twenty){
                            int schoolLot=Index(52,57);var row=wallet.rows[^1];
                            var originalIds=new Dictionary<int,int>();
                            foreach(int home in row.lots)if(tiles[home].kind==Kind.Homes){
                                for(int k=0;sim.TryResident(home,k,out var c);k++)originalIds[c.Id]=home;
                                TrackStreet(home,Math.Max(0,SchoolMember(home)));
                            }
                            tiles[schoolLot]=new Tile{kind=Kind.School,level=1,design=1};sim.Refresh();
                            for(int day=1;day<=90;day++){
                                sim.Step();if(day%15==0)yield return null;
                                if(day!=30&&day!=90)continue;
                                int moved=0,pupils=0,stayed=0,attended=0,at=-1;
                                foreach(var pair in originalIds){
                                    if(!sim.TryCitizen(pair.Key,out var c)||c.Home!=pair.Value){moved++;continue;}
                                    stayed++;
                                    if(c.School!=schoolLot)continue;
                                    pupils++;if(c.ClinicLot<0)attended++;
                                    if(at<0)at=Array.IndexOf(row.lots,c.Home);
                                }
                                Debug.Log(log+$" cohort {day} same home {stayed} moved or left {moved} original pupils {pupils} present {attended}");
                                if(at<0)continue;
                                OpenProjects();blockPage=wallet.rows.Length-1;blockTitle=at;streetFocus=true;
                                schoolFocus=row.lots[at];
                                Aim(852,942,180);yield return photo("141-Block"+day);schoolFocus=-1;streetFocus=false;Close();
                            }
                        }
                    }
                }
                // The ordinary test junction has homes on the shop side
                // of its passage. Add an across-block catchment for the A/B walk.
                PickTool(0);Town();Road(51,58,51,64);Road(51,64,65,64);
                tiles[Index(45,57)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(46,57)]=new Tile{kind=Kind.Water,level=1};
                int store=Index(55,65);
                tiles[store]=new Tile{kind=Kind.Shops,level=2,design=1};
                for(int i=52;i<=58;i++)tiles[Index(i,57)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                tiles[Index(54,65)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                sim.Refresh();StartPath();pathDraft=new Promenade{width=2};
                JoinPath(tiles,waypoints,new Vector2Int(55*4+1,58*4+3));
                JoinPath(tiles,waypoints,new Vector2Int(55*4+1,64*4));
                PublishPath(false);PickTool(0);Check(Ways.lines.Length==1,"133 public walk "+notice);
                if(Ways.lines.Length==1){
                    var link=Ways.lines[0];var route=new List<Vector3>();
                    Check((Streets.Driveways(tiles,55,58)&1)!=0&&(Streets.Driveways(tiles,55,64)&4)!=0,
                        "133 both passage entrances reserved");
                    float Walk(int home,bool open){
                        link.open=open;route.Clear();
                        if(!AppendWalk(route,home,store,AccessStreet(home),AccessStreet(store),default,default))return -1;
                        float length=0;
                        for(int j=1;j<route.Count;j++)length+=Vector3.Distance(route[j-1],route[j]);
                        return length;
                    }
                    for(int day=0;day<30&&(!changed||!control);day++){
                        sim.Step();
                        for(int pass=0;pass<2;pass++)for(int k=0;;k++){
                            Citizen v;
                            bool staff=pass==1;
                            if(!(staff?sim.TryWorker(store,k,out v):sim.StreetVisitor(store,k,false,out v,out _)))break;
                            if(staff&&(v.Travel!=TravelMode.Walk||v.Daytime!=store||v.Absent))continue;
                            float a=Walk(v.Home,true),b=Walk(v.Home,false);link.open=true;
                            if(day==0&&k<4)Debug.Log(log+$" route {v.Home} to {store} open {a:F1} closed {b:F1} walk {link.open} curb {Walking().Check(link.trace[0],link.trace[0])}/{Walking().Check(link.trace[^1],link.trace[^1])}");
                            if(a<0)continue;
                            if(Math.Abs(a-b)<.1f){control=true;continue;}
                            if(changed||a>b&&b>0)continue;
                            Debug.Log(log+$" traveller {v.Id} minute {(staff?v.StartMinute:v.Shopping.Start)} open {a:F1} closed {b:F1}");
                            changed=true;StreetCard(store);addressTab=1;streetPageLot=store;traceMode=staff?0:2;traceSlot=k;traceRevision=-1;
                            Aim(870,979,230);yield return photo("133-Passage");Close();streetPageLot=-1;
                        }
                    }
                    if(twenty){
                        // Use a walkable catchment. Hold the school, household and
                        // schedule fixed while comparing the two door routes.
                        bool traced=false;
                        foreach(int across in new[]{62,64,61,60}){
                            Town();Road(51,58,51,across);Road(51,across,65,across);store=Index(55,across+1);
                            tiles[Index(45,57)]=new Tile{kind=Kind.Power,level=1};
                            tiles[Index(46,57)]=new Tile{kind=Kind.Water,level=1};
                            for(int i=52;i<=60;i++)tiles[Index(i,57)]=new Tile{kind=Kind.Homes,level=3,people=26,design=2};
                            tiles[store]=new Tile{kind=Kind.School,level=1,design=1};sim.Refresh();
                            StartPath();pathDraft=new Promenade{width=2};
                            JoinPath(tiles,waypoints,new Vector2Int(55*4+1,58*4+3));
                            JoinPath(tiles,waypoints,new Vector2Int(55*4+1,across*4));
                            PublishPath(false);PickTool(0);
                            if(Ways.lines.Length!=1)continue;
                            link=Ways.lines[0];
                            for(int d=0;d<10&&!traced;d++){
                                sim.Step();
                                for(int j=0;sim.StreetVisitor(store,j,true,out var pupil,out _);j++){
                                    if(pupil.Daytime!=store||pupil.Travel!=TravelMode.Walk)continue;
                                    float direct=Walk(pupil.Home,true),detour=Walk(pupil.Home,false);link.open=true;
                                    if(d==1&&j<12)Debug.Log(log+$" school walk {pupil.Home} to {store} {direct:F1} / {detour:F1}");
                                    if(direct<=0||detour<=0)continue;
                                    // Also retain an unchanged control if this passage
                                    // never improves a scheduled pupil's walk.
                                    if(detour<=direct+1&&(across!=60||d<5))continue;
                                    traced=true;
                                    Debug.Log(log+$" pupil {pupil.Id} home {pupil.Home} open {direct:F1} closed {detour:F1}");
                                    StreetCard(store);addressTab=1;streetPageLot=store;traceMode=2;traceSlot=j;traceRevision=-1;
                                    Aim(888,944+8*(across-60),170+15*(across-60));yield return photo("141-Open");
                                    link.open=false;traceRevision=-1;yield return photo("141-Closed");
                                    link.open=true;Close();streetPageLot=-1;break;
                                }
                            }
                            if(traced)break;
                        }
                        Check(traced,"141 scheduled school walk");
                    }
                }
                Town();
                for(int i=45;i<=60;i++)tiles[Index(i,57)]=new Tile{kind=Kind.Homes,level=3,people=26,design=2};
                int donor=Index(47,59);
                tiles[donor]=new Tile{kind=Kind.School,level=1,design=1};
                tiles[Index(44,57)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(43,57)]=new Tile{kind=Kind.Water,level=1};sim.Refresh();
                PickTool(8);design[8]=1;freeShape=true;
                var school=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,54,54,Index(51,58));
                school.streetLot=false;school.painted=true;school.ring[3].x+=700;
                Check(school.SurveyShape()==null&&school.PrepareBrush()&&Curves.AttachShape(tiles,school),"132 irregular school");
                int target=Index(51,60);school.Assign(target);BeginPlan(school);if(!paintSite)ToggleSite();
                plantTool=PlantChoice.Tree;plantVariety=2;var trees=SiteBase(draftWings);
                for(int z=0;z<16;z+=2)for(int x=0;x<16;x+=2)PaintCell(ref trees,x,z);
                draftWings.site=trees;FinishPlan(true);if(Placing)FinishPlan(false);
                Check(tiles[target].kind==Kind.School,"132 purchase "+notice);
                if(tiles[target].kind==Kind.School){
                    tiles[target].serviceCut=95;tiles[donor].serviceCut=90;sim.Refresh();
                    for(int i=0;i<35;i++)sim.Step();
                    Check(sim.SetHiring(target,true)&&sim.SetHiring(donor,true),"132 manual hiring");
                    tiles[target].serviceCut=0;sim.Refresh();
                    Check(tiles[target].jobs<Catalog.JobCapacity(tiles[target]),"132 understaffed "+tiles[target].jobs);
                    WriteSave(save,SnapshotNow());
                    var controlPupils=new Dictionary<int,HashSet<int>>();
                    for(int mode=0;mode<4;mode++){
                        Restore();InspectLot(target);showLotStats=false;Aim(821,948,175);
                        if(mode==0)yield return photo("132-School");
                        if(twenty&&mode==0){
                            yield return photo("141-School");compareSchoolSite=true;
                            yield return photo("141-Second");compareSchoolSite=false;
                        }
                        if(mode==1||mode==2){
                            bool transfer=mode==2;sim.Candidates(target,transfer,applicants);
                            var worker=applicants.Find(c=>!transfer||c.Work==donor);
                            Check(worker.Id>0,"132 candidate "+mode+" pool "+applicants.Count+" donor "+tiles[donor].jobs);
                            if(worker.Id>0){
                                ListOccupants(true);hiring=choosing=true;transfers=transfer;candidateId=worker.Id;candidateRevision=-1;
                                if(transfer)yield return photo("132-Transfer");
                                if(twenty)yield return photo(transfer?"141-Transfer":"141-Hire");
                                Check(twenty?HireCandidate(worker):sim.Recruit(target,worker.Id,worker.Work),"132 recruit "+mode);
                            }
                        }else if(mode==3){
                            if(twenty){
                                int quality=tiles[target].quality;ExpandService();
                                Check(tiles[target].quality>quality,"141 Expand "+notice);
                                InspectLot(target);showLotStats=false;Aim(821,948,175);yield return photo("141-Expanded");
                            }else{tiles[target].quality++;sim.Refresh();}
                        }
                        Close();
                        for(int d=1;d<=90;d++){
                            sim.Step();if(d%15==0)yield return null;
                            if(d!=30&&d!=90)continue;
                            var pupils=new HashSet<int>();
                            for(int i=0;sim.TryScheduled(i,out var child,out _);i++)if(child.School==target||child.School==donor)pupils.Add(child.Id);
                            if(twenty){
                                if(mode==0)controlPupils[d]=pupils;
                                int lost=0;foreach(int key in controlPupils[d])if(!pupils.Contains(key))lost++;
                                Debug.Log(log+$" school {mode} day {d} lost {lost} gained {pupils.Count+lost-controlPupils[d].Count} attendance {sim.Report(target).Today.Attendance+sim.Report(donor).Today.Attendance}");
                            }
                            int local=sim.Report(target).Enrollment,other=sim.Report(donor).Enrollment;
                            Check(pupils.Count==local+other&&trees.species.Equals(tiles[target].wings.site.species),
                                $"132 mode {mode} day {d} served {local}+{other} distinct {pupils.Count} staff {tiles[target].jobs}");
                        }
                    }
                }
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-schoolOnly")>=0){
                if(File.Exists(save))File.Delete(save);
                Debug.Log(log+" focused checks finished");yield break;
            }
            var csv=dir+"years.csv";
            File.WriteAllText(csv,"bend,mode,day,spend,lots,occupied,frontage,residents,jobs,pupils,visits,walkCommutes,vacancies,costPerOccupied,operations,debtService,net,cash,residual"+(twenty?",households,waiting":"")+"\n");
            bool booked=false,freight=false;
            for(int arm=0;arm<2;arm++){
                Begin(false);Close();SetSpeed(0);int tip=-1;
                if(arm==1){
                    PickTool(CurveTool);design[1]=0;resurface=editLanes=false;
                    firstPoint=Index(57,58);bend=Index(57,64);hover=Index(61,70);Preview();
                    Check(problem==null&&brush.Count>4,"130 diagonal road "+problem);
                    if(problem!=null||brush.Count<5)continue;
                    tip=brush[brush.Count-3];ClickCurve();PickTool(0);Road(56,45,56,58);
                }else {Road(56,45,56,68);Road(44,64,56,64);}
                PickTool(1);editLanes=arm==0;draftWidth=6;draftLanes=0x1111;design[1]=0;resurface=false;
                anchor=Index(43,58);hover=Index(55,58);Preview();Commit();PickTool(0);
                int garage=Index(57,arm==0?58:57);
                tiles[garage]=new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2};
                tiles[Index(57,53)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(57,54)]=new Tile{kind=Kind.Water,level=1};
                tiles[Index(57,51)]=new Tile{kind=Kind.Industry,level=2,design=1};
                for(int j=46;j<=55;j++)tiles[j<51?Index(55,j):Index(j,57)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                sim.Refresh();traffic.Refresh();
                for(int i=0;i<30;i++){sim.Step();if(i%10==0)yield return null;}
                WriteSave(save,SnapshotNow());
                void FillArea(bool reverse,bool triangle=false){
                    PickTool(2);freeShape=followRoad=rowLots=false;paintLots=holdNextRow=true;
                    design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
                    int start=Index(48,59),end=triangle?Index(55,68):arm==1?Index(61,70):Index(55,63);
                    anchor=reverse?end:start;hover=reverse?start:end;Preview();Commit();
                }
                for(int mode=0;mode<(twenty?6:5);mode++){
                    Restore();var basis=CashBasis.At(wallet);
                    int shop=-1,slot=-1;bool capture=mode==1;
                    if(mode==5){
                        string Survey(){
                            var rings=reviewSites.ConvertAll(p=>p==null?"grid":p.address+":"+string.Join(";",p.ring));
                            rings.Sort();return rowBill+"/"+string.Join("|",rings);
                        }
                        if(arm==1){
                            int existing=Index(51,59);
                            tiles[existing]=new Tile{kind=Kind.Shops,level=1,design=1};
                            sim.Refresh();FillArea(false);
                            if(reviewingRow){
                                string occupied=Survey();
                                PickTool(0);FillArea(true);
                                Check(reviewingRow&&Survey()==occupied&&reviewSites.TrueForAll(p=>p!=null&&!p.cells.Contains(existing))&&tiles[existing].kind==Kind.Shops,"136 existing shop and reversed boundary");
                                OpenStage();Aim(936,1002,385);yield return photo("136-Shop");
                            }
                            PickTool(0);Begin(false);Close();SetSpeed(0);
                            PickTool(CurveTool);design[1]=0;resurface=editLanes=false;
                            firstPoint=Index(48,59);bend=Index(52,63);hover=Index(55,68);Preview();
                            if(problem==null&&brush.Count>=5){
                                ClickCurve();PickTool(0);Road(56,58,56,68);Road(43,58,55,58);
                                FillArea(false,true);
                                if(reviewingRow){
                                    string triangle=Survey();PickTool(0);FillArea(true,true);
                                    Check(reviewingRow&&triangle==Survey()&&reviewDoors==reviewSites.Count,"136 triangle reversed "+reviewDoors+" doors");
                                    OpenStage();Aim(872,1006,328);yield return photo("136-Triangle");
                                }
                            }else Debug.Log(log+" triangle road "+problem);
                            PickTool(0);Restore();
                        }
                        FillArea(false);
                        bool held=reviewingRow&&reviewSites.Count>0&&!gridReview;
                        Check(held,"136 fill "+arm+" "+problem+" "+rowError);
                        if(!held)continue;
                        string first=Survey();int charge=rowBill;
                        PickTool(0);Restore();FillArea(true);
                        int bends=reviewSites.FindAll(p=>p!=null&&!p.free).Count;
                        Check(reviewingRow&&first==Survey()&&(arm==0||bends>0),"136 reverse "+arm+" bends "+bends+" cost "+charge+" "+rowError);
                        if(!reviewingRow)continue;
                        OpenStage();Aim(arm==1?943:888,arm==1?1012:970,arm==1?387:255);
                        yield return photo("136-Fill"+arm);
                        var area=MeasureFill();
                        Check(area.total==area.titles+area.streets+area.protectedArea+area.open&&area.open>=0&&reviewDoors==reviewSites.Count,"136 land "+area+" doors "+reviewDoors);
                        blockTab=5;yield return photo("136-Land"+arm);
                        int n=reviewSites.Count;ApplyRow();
                        Check(!reviewingRow&&basis.cash-wallet.Money==charge,"136 paid "+arm+" "+rowError);
                        if(reviewingRow)continue;
                        string reload=save+".fill";
                        WriteSave(reload,SnapshotNow());Begin(false,ReadSave(reload));Close();SetSpeed(0);File.Delete(reload);
                        Check(wallet.rows[0].lots.Length==n&&Array.TrueForAll(wallet.rows[0].lots,id=>ParcelBook.For(tiles).sites.ContainsKey(id)),"136 reload "+n);
                        Aim(arm==1?943:888,arm==1?1012:970,arm==1?387:255);yield return photo("136-Bought"+arm);
                    }else if(mode>0){
                        Row();int n=reviewSites.Count;
                        if(!reviewingRow||n<3){Check(false,"130 initial "+problem);break;}
                        bool turn=TurnRow(arm==0?Index(56,63):tip,arm==1);
                        Check(turn,"130 turn "+arm+" "+rowError+" titles "+reviewSites.Count);
                        if(!turn){Aim(900,971,315);yield return photo("130-Blocked");break;}
                        rowIndex=n-1;LowerStage();ChangeDraftUse(Kind.Shops);shop=RowId(rowIndex);
                        if(arm==0){rowIndex=n-2;ReviewQuote();Check(OppositeFront(Index(51,64),2),"130 public passage");}
                        pinnedLots.Add(shop);if(mode<3)NarrowHomes();slot=reviewSites.FindIndex(p=>p.address==shop);
                        rowIndex=slot;OpenStage();
                        if(capture){streetStudy=true;showFuture=true;ReviewQuote();Aim(arm==1?895:852,970,arm==1?324:252);
                            yield return photo(arm==1?"130-Diagonal":"128-Stage");}
                        if(mode==2){FirstStage();rowIndex=slot=reviewSites.FindIndex(p=>p.address==shop);ReviewQuote();}
                        int cost=rowBill;ApplyRow();Check(!reviewingRow&&basis.cash-wallet.Money==cost,"128 purchase "+cost+" "+rowError);
                        if(reviewingRow)break;
                        if(capture&&arm==1){
                            // Restore the identical purchase before advancing the clock.
                            var models=wallet.rows[0].lots;
                            var saved=Array.ConvertAll(models,id=>tiles[id]);
                            for(int stage=0;stage<=4;stage++){
                                foreach(int id in models){
                                    var t=tiles[id];t.level=1;
                                    int days=Catalog.Duration(t);
                                    t.build=stage==0?days:stage==1?days*7/10:stage==2?days*4/10:stage==3?1:0;
                                    tiles[id]=t;
                                }
                                Aim(887,973,244);yield return photo("131-Survey"+stage);
                                if(twenty&&(stage==4||stage==2)){
                                    float start=Time.realtimeSinceStartup;
                                    for(int k=0;k<12;k++){angle=goalAngle=k*3-36;PlaceCamera();yield return null;}
                                    Debug.Log(log+$" orbit stage {stage} {(Time.realtimeSinceStartup-start)*1000/12:F1} ms");
                                    Aim(860,959,121,127);yield return photo("138-Front"+stage);
                                    Aim(870,972,195,-24);tilt=goalTilt=78;PlaceCamera();yield return photo("138-Top"+stage);
                                }
                            }
                            for(int i=0;i<models.Length;i++)tiles[models[i]]=saved[i];view.Changed();
                        }
                        BrowseCurb(shop);if(receivingOptions.Count>0)ChooseCurb(shop,receivingOptions[0]);receivingShop=-1;
                        Check(tiles[shop].serviceCurb>0,"133 service curb "+arm);
                    }
                    int visits=0,walks=0;
                    var stages=new HashSet<int>();
                    for(int d=1;d<=720;d++){
                        if(d==61&&mode==2&&HasStage(wallet.rows[0])){
                            bool ok=ResumeStage(wallet.rows[0]);if(ok)ApplyRow();
                            Check(ok&&!reviewingRow,"128 resume "+rowError);
                        }
                        if(d==61&&arm==1&&mode>0)
                            Check(Array.Exists(wallet.rows,b=>Array.Exists(b.lots,id=>Curves.Curved(tiles[tiles[id].parcel.street]))),
                                "130 purchased diagonal frontage after scheduled purchases");
                        if(d==91&&mode==3){
                            OpenProjects();blockTitle=0;ReviewStreet(0);Aim(861,966,242);
                            if(twenty&&changesToReview.Count==0)TrySwitch(wallet.rows[0]);
                            if(changesToReview.Count>0){
                                blockTitle=Array.IndexOf(wallet.rows[0].lots,changesToReview[0].id);
                                yield return photo("129-Repair"+arm);
                                Check(ApplyListings(wallet.rows[0]),"129 apply");
                            }else{yield return photo("129-Wait"+arm);Debug.Log(log+" no smaller fits "+arm);}
                            listingOrder=0;streetFocus=false;Close();
                        }
                        traffic.EnsureDay(FastRouteRevision);CollectParking(1440);wallet.parkingThrough=0;
                        sim.Step();if(d%18==0)yield return null;
                        if(shop>=0){
                            var report=sim.Report(shop);visits+=report.Today.Customers;
                            for(int j=0;sim.TryWorker(shop,j,out var c);j++)if(!c.Absent&&c.Daytime==shop&&c.Travel==TravelMode.Walk)walks++;
                            if(capture){
                                if(d==1){Watch(shop,false);permitCard=true;Aim(857,959,174);yield return photo("128-Sign"+arm);Close();}
                                int phase=Catalog.Stage(tiles[shop]);
                                if(tiles[shop].level>0&&stages.Add(phase)){
                                    Aim(858,959,146);yield return photo($"131-{arm}-{phase}");
                                    if(phase==4){Aim(858,959,146,142);yield return photo("131-Roof"+arm);}
                                }
                                traffic.EnsureDay(FastRouteRevision);
                                void Trace(int tab,int i){
                                    OpenProjects();streetFocus=true;blockPage=0;blockTitle=slot;detailAddress=shop;
                                    traceMode=tab;traceSlot=i;traceRevision=-1;Aim(866,938,184);
                                }
                                void Leave(){receivingShop=detailAddress=-1;streetFocus=false;Close();}
                                if(!booked)for(int j=0;sim.TryWorker(shop,j,out var c);j++){
                                    var stay=traffic.Parking.Stay(c.Id,false);
                                    if(stay==null||stay.Missed||stay.Walk==null||stay.destination.id!=shop)continue;
                                    Trace(0,j);localTime=stay.Inside/60f;yield return photo("133-Booking");Leave();
                                    Check(stay.Walk.Length>0,"133 bay "+stay.bay.number+" metres "+stay.Walk.Length);booked=true;break;
                                }
                                if(!freight&&report.FreightHead>0){
                                    var load=sim.DeliveryAt(report.FreightHead-1);
                                    if(load.Bay>0){
                                        Trace(1,0);localTime=(load.Arrival+1)/60f;yield return photo("133-Stock");Leave();
                                        Check(sim.ShopStock(shop,1440)==report.ClosingStock,"133 received "+load.Items);freight=true;
                                    }
                                }
                            }
                        }
                        if(d!=30&&d!=90&&d!=360&&d!=720)continue;
                        Check(wallet.Day==basis.day+d,"134 elapsed "+(wallet.Day-basis.day)+" / "+d);
                        if(shop>=0&&Ways.lines.Length>0&&(!changed||!control)){
                            var path=Ways.lines[0];var points=new List<Vector3>();
                            float Length(int home,bool open){
                                path.open=open;points.Clear();
                                if(!AppendWalk(points,home,shop,AccessStreet(home),AccessStreet(shop),default,default))return -1;
                                float m=0;for(int j=1;j<points.Count;j++)m+=Vector3.Distance(points[j-1],points[j]);return m;
                            }
                            for(int j=0;sim.TryScheduled(j,out var c,out _);j++){
                                if(!c.Shopping.Valid||c.Shopping.Lot!=shop)continue;
                                float a=Length(c.Home,true),b=Length(c.Home,false);path.open=true;
                                if(a<=0)continue;
                                if(Math.Abs(a-b)<.1f)control=true;
                                else if(!changed){changed=true;Debug.Log(log+$" trip {c.Id} open {a} closed {b}");}
                            }
                        }
                        int households=0;
                        var refusals=new SortedDictionary<Permit,int>();
                        int frontage=0,filled=0,homes=0,jobs=0,pupils=0,lots=0;
                        if(mode>0)foreach(var order in wallet.rows)for(int j=0;j<order.lots.Length;j++){
                            int id=order.lots[j];var t=tiles[id];if(order.fees[j]==-1||order.Use(j)!=t.kind)continue;
                            if(twenty&&Catalog.ForSale(t)){
                                var cause=sim.WaitingOn(id,out _);
                                refusals[cause]=refusals.GetValueOrDefault(cause)+1;
                            }
                            lots++;if(t.build>0||t.level==0)continue;
                            if(twenty&&t.kind==Kind.Homes)households+=sim.Property(id).Households;
                            if(t.people+t.jobs>0){filled++;frontage+=ParcelBook.For(tiles).sites[id].FrontMetres;}
                            if(t.kind==Kind.Homes)homes+=t.people;jobs+=Catalog.FilledJobs(t);
                        }
                        for(int j=0;sim.TryScheduled(j,out var child,out _);j++)if(child.School>=0&&mode>0&&
                            Array.Exists(wallet.rows,b=>Array.IndexOf(b.lots,child.Home)>=0))pupils++;
                        var month=wallet.MonthlyAccounts[^1];long spend=wallet.editSpend-basis.edits,gap=basis.Unexplained(wallet);
                        string costPer=filled>0?(spend/filled).ToString():"";
                        string extra=twenty?","+households+","+string.Join(" ",System.Linq.Enumerable.Select(refusals,r=>r.Key+"="+r.Value)):"";
                        if(twenty&&mode==1&&(d==360||d==720)){
                            int at=Array.FindIndex(wallet.rows[0].lots,id=>tiles[id].kind==Kind.Homes&&tiles[id].people>0);
                            if(at>=0){
                                int id=wallet.rows[0].lots[at];if(d==360)TrackStreet(id);
                                OpenProjects();streetFocus=true;blockPage=0;blockTitle=at;Aim(855,968,190);
                                yield return photo($"141-Family{arm}-{d}");streetFocus=false;Close();
                            }
                        }
                        File.AppendAllText(csv,$"{arm},{mode},{d},{spend},{lots},{filled},{frontage},{homes},{jobs},{pupils},{visits},{walks},{lots-filled},{costPer},{month.paid},{month.service},{month.paid-month.service},{wallet.Money},{gap}{extra}\n");
                        Check(gap==0,$"134 arm {arm} mode {mode} day {d} occupied {filled}/{lots} residual {gap}");
                        if(d==720&&mode>0){
                            OpenProjects();accountTab=3;blockPage=0;streetFocus=false;Aim(867,970,246);yield return photo($"134-{arm}-{mode}");Close();
                            if(mode==1){
                                var road=tiles[shop].serviceCurb-1;
                                if(road>=0){tiles[road].submergedRoad=true;sim.Refresh();sim.Step();
                                    var r=sim.Report(shop);int i=r.FreightHead-1;
                                    Check(i<0||sim.DeliveryAt(i).Bay!=road+1,"133 blocked bay alternate "+(i<0?"no load":sim.DeliveryAt(i).Items+" items")+" short "+r.Shortfall);}
                            }
                        }
                    }
                }
            }
            Check(booked&&freight,"133 booked "+booked+" received "+freight);
            if(audit)Check(changed&&control,"133 changed "+changed+" control "+control);
            if(File.Exists(save))File.Delete(save);
            Debug.Log(log+" finished");
        }
    }
}
