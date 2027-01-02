using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        bool streetFocus,showFuture;
        static int TitleKey(){
            var e=Event.current;
            if(e.type!=EventType.KeyDown||e.alt||e.control||e.command||e.shift||GUIUtility.keyboardControl!=0)return 0;
            int step=e.keyCode==KeyCode.LeftBracket?-1:e.keyCode==KeyCode.RightBracket?1:0;
            if(step!=0)e.Use();
            return step;
        }
        void TraceDoor(int id,Tile t,CurveParcel p){
            int road=p?.street??sim.SiteFront(Footprint.At(id,t));
            if(road<0)return;
            var lot=SurveyAccessForRow(id,t,road,p?.fit.yaw??view.LotFacing(id,t),p);
            if(lot.fromStreet!=null){
                var walk=lot.fromStreet.points;
                for(int i=1;i<walk.Count;i++)DesignLine(Project(walk[i-1]),Project(walk[i]),4,Mint);
            }
            var q=Project(lot.entrance);
            if(q.x<16||q.x>W-16||q.y<74||q.y>H-84)return;
            Fill(R(q.x-6,q.y-6,12,12),Gold,6);
            float left=q.x<W-204?q.x+25:q.x-191;
            var label=R(left,q.y+21,166,26);
            if(reviewingRow&&(label.xMax>W-351||walkShop&&label.Overlaps(R(22,100,295,145))))return;
            DesignLine(q,new Vector2(left+83,label.y),2,Gold);
            Fill(label,Ink,6);
            Txt(label,(lot.fromStreet==null?"Blocked":"Door")+"   ·   "+lot.usable+"/"+lot.bays.Count+" bays",13,White,true,1);
        }
        // Replay every affected district. A smaller opening can outrank a
        // different listing, including one outside this purchase.
        int displaced;
        (int total,int fit,Tile plan) SmallerListings(BlockSale row,int selectedId,List<(int id,Tile plan)> batch=null,HashSet<int> exclude=null){
            int total=0,fit=0;Tile plan=default;
            var eligible=new HashSet<int>();var groups=new HashSet<int>();
            displaced=0;
            for(int i=0;i<row.lots.Length;i++){
                int id=row.lots[i];
                if((uint)id>=Count||row.fees[i]==-1||!Catalog.ForSale(tiles[id])||tiles[id].kind!=row.Use(i)||
                    (batch==null||!listingUses.ContainsKey(id))&&sim.WaitingOn(id,out _)!=Permit.Size)continue;
                total++;var t=tiles[id];
                if(exclude?.Contains(id)==true||!CanEdit(id)||!t.rules.Planned||t.district.historic||t.mapped||t.build>0)continue;
                eligible.Add(id);groups.Add(t.group);
            }
            foreach(int group in groups){
                var round=sim.StartRound(group);
                var alternatives=new Dictionary<int,Tile>();
                var keys=new List<ulong>(round.queue);
                if(batch!=null)for(int j=0;j<keys.Count;j++){
                    int id=(int)(uint)keys[j];
                    if(!eligible.Contains(id)||!listingUses.TryGetValue(id,out var use))continue;
                    ParcelBook.For(tiles).sites.TryGetValue(id,out var site);
                    var proposal=Alternative(tiles[id],use,site);
                    proposal.age=0;
                    string issue=UseIssue(id,proposal,site);
                    if(issue==null){
                        int road=site?.street??sim.Frontage(id);
                        var access=SurveyAccessForRow(id,proposal,road,site?.fit.yaw??view.LotFacing(id,proposal),site);
                        if(access.fromStreet==null)issue="No entrance walk";
                        else if(access.usable<proposal.district.bays)issue="Too few usable bays";
                    }
                    if(issue!=null){listingErrors[id]=issue;eligible.Remove(id);continue;}
                    alternatives[id]=proposal;keys[j]=sim.Priority(id,proposal,group);
                }
                keys.Sort();
                foreach(ulong key in keys){
                    int id=(int)(uint)key;bool switching=alternatives.TryGetValue(id,out var t);if(!switching)t=tiles[id];var share=sim.ShareAt(id,group);
                    int demand=round.net.DemandFor(t,share);
                    var bid=sim.Offer(id,t,group,round.net,demand);
                    round.net.Admit(key,t,share,bid,out int room);
                    if(switching){
                        var cause=CitySim.CheckPermit(t,t.age,round.net,demand,room,bid);
                        // An oversized offer reserves nothing. Try the legal minimum
                        // in this same position before the next applicant is served.
                        if(cause==Permit.Size){
                            ParcelBook.For(tiles).sites.TryGetValue(id,out var site);
                            if(SmallerPlan(id,t,site,room,out var small,out _)&&sim.Priority(id,small,group)==key){
                                var retry=sim.Offer(id,small,group,round.net,demand);
                                round.net.Admit(key,small,share,retry,out room);
                                cause=CitySim.CheckPermit(small,small.age,round.net,demand,room,retry);t=small;
                            }
                        }
                        if(Eligible(cause)){fit++;batch.Add((id,t));}
                        else listingErrors[id]=cause+" · "+room+" places open";
                        continue;
                    }
                    if(room>=CitySim.OpeningSize(t))continue;
                    if(!eligible.Contains(id)){
                        if(t.build==0&&Eligible(sim.WaitingOn(id,out _)))displaced++;
                        continue;
                    }
                    ParcelBook.For(tiles).sites.TryGetValue(id,out var p);
                    if(!SmallerPlan(id,t,p,room,out var next,out _))continue;
                    var offer=sim.Offer(id,next,group,round.net,round.net.DemandFor(next,share));
                    if(!round.net.Admit(key,next,share,offer,out int open)||open<CitySim.OpeningSize(next))continue;
                    fit++;batch?.Add((id,next));
                    if(id==selectedId)plan=next;
                }
            }
            return(total,fit,plan);
        }
        void StreetCard(){
            var row=wallet.rows[blockPage];
            if(listingOrder==row.number){ListingCard(row);return;}
            int n=row.lots.Length;
            float x=22,y=94;
            Card(R(x,y,338,242));x+=15;y+=13;
            if(Button(R(x,y,135,32),"‹  Block report")){streetFocus=false;accountTab=0;return;}
            if(Sym(R(x+269,y,38,32),24,"Close")){streetFocus=false;Close();return;}
            int step=TitleKey();
            if(Button(R(x,y+46,42,34),"‹"))step=-1;
            if(Button(R(x+264,y+46,42,34),"›"))step=1;
            blockTitle=(Mathf.Clamp(blockTitle,0,n-1)+step+n)%n;
            Txt(R(x+44,y+46,218,34),$"Block {row.number}  ·  Lot {blockTitle+1} / {n}",16,White,true,1);
            int id=row.lots[blockTitle];
            if((uint)id>=Count||row.fees[blockTitle]==-1||tiles[id].kind!=row.Use(blockTitle)){
                Txt(R(x,y+102,302,25),"Title retired",15,Pearl);return;
            }
            var t=tiles[id];var book=ParcelBook.For(tiles);
            book.sites.TryGetValue(id,out var parcel);
            TraceDoor(id,t,parcel);
            bool vacant=Catalog.ForSale(t);
            if(vacant){
                if(Button(R(x+140,y,124,32),choiceLot==id?"Close options":"Compare uses"))choiceLot=choiceLot==id?-1:id;
                if(choiceLot==id){
                    Card(R(x-15,y+231,338,291));CompareUses(x,y+240,id,t,parcel,false);
                }
            }
            if((Catalog.Business(t.kind)||Catalog.Mixed(t))&&!vacant&&t.build==0)
                WorkplaceCard(x,y+235,id,t,row.number);
            if(t.kind==Kind.Homes&&!Catalog.Mixed(t)&&t.people>0&&t.build==0)FamilyOnStreet(x,y+240,id);
            var offer=vacant?SmallerListings(row,id):default;
            string status=t.build>0?"Building   ·   "+DaysLeft(t.build):vacant?sim.WaitingOn(id,out _)==Permit.Size?"For sale   ·   Too large":"For sale   ·   "+Short(sim.WaitingOn(id,out _)):
                StreetOccupancy(t);
            Txt(R(x,y+88,305,26),status,16,Mint,true);
            Txt(R(x,y+116,307,26),offer.total>0?$"Smaller plans fit {offer.fit} of {offer.total}"+(offer.total==1?" lot":" lots"):vacant?Advice(id,sim.WaitingOn(id,out var demand),demand):
                t.build>0?Catalog.Phase(t):$"Next floor · {sim.NextLevel(id,out int local)} · {local}% demand",13,Pearl);
            if(Button(R(x,y+152,117,34),"Find door"))GoToLot(id,142);
            if(Button(R(x+125,y+152,180,34),offer.plan.rules.Planned?"Review smaller":vacant?"Revise listing":"Inspect lot")){
                if(vacant){Revise(id);if(offer.plan.rules.Planned)revisionRules=offer.plan.rules;}
                else{Open(Panel.Inspect);selected=id;Preview();}
            }
            if(vacant){
                if(Button(R(x,y+193,305,31),"Review waiting lots"))ReviewStreet(blockPage);
            }else Txt(R(x,y+193,304,22),"[  ]   Previous / next lot",13,Muted);
        }
        int SchoolMember(int id){
            for(int i=0;i<tiles[id].people;i++)if(sim.TryResident(id,i,out var member)&&member.Age>=6&&member.Age<18)return i;
            return -1;
        }
        int schoolFocus=-1,streetPupil,returnSchool=-1;
        (Vector3 position,float angle,float tilt,float distance) schoolCamera;
        void BackToFamily(){
            int home=schoolFocus;
            returnSchool=-1;traceReturn=-1;
            int at=wallet.rows==null?-1:System.Array.FindIndex(wallet.rows,r=>System.Array.IndexOf(r.lots,home)>=0);
            if(at<0||!sim.TryCitizen(streetPupil,out var pupil)||pupil.Home!=home){
                Notify("Family moved or address changed");return;
            }
            OpenProjects();blockPage=at;blockTitle=System.Array.IndexOf(wallet.rows[at].lots,home);
            streetFocus=true;detailAddress=home;
            (goal,goalAngle,goalTilt,goalDistance)=schoolCamera;
        }
        void PupilOnStreet(float x,float y,Citizen c,int slot){
            int primary=sim.PrimarySchool(c.Home),school=c.School;
            int site=school>=0?school:primary;
            bool medical=c.ClinicLot>=0;
            string status=site<0?"No reachable school":school>=0&&school!=primary?"Alternate school":Admission(site,c,out _);
            void LineAt(int dy,string text,Color tint)=>Txt(R(x,y+dy,306,24),text,Fit(text,306,13),tint);
            LineAt(30,site<0?status:Location(site)+"  ·  "+status,Mint);
            string trip="No school trip";
            if(medical)trip="In medical care · no class today";
            else if(school>=0){
                trip=c.Travel+" · "+c.Outbound+" min out / "+c.ReturnTime+" min back";
                if(c.Daytime==school&&c.Travel==TravelMode.Walk)FootTrace(c.Home,school);
                else if(c.UsesTransit&&c.LegCount>0)trip+=" · "+LineCode(c.ServiceAt(0));
            }
            LineAt(57,trip,Pearl);
            if(site>=0){
                var t=tiles[site];var score=t.siteScore;
                var d=new SchoolDay(t,sim.Report(site));
                LineAt(84,$"{d.Delivered}/{d.present} lessons · {d.waiting} waiting · {d.Care} in care",Pearl);
                LineAt(112,$"Funding {Catalog.Funding(t)}% · "+(score.Rated?$"Site {score.Total}/100 · access {score.access}/30":"Site unrated"),Muted);
                LineAt(138,school<0?"No seat assigned":medical?"Absent · seat retained":$"Today's lesson share   {d.Rate}",Gold);
            }else LineAt(84,"Check roads, school reach and funding",Gold);
            if(Button(R(x,y+167,148,32),"Next pupil")){
                for(int i=1;i<=tiles[c.Home].people;i++){
                    int next=(slot+i)%tiles[c.Home].people;
                    if(sim.TryResident(c.Home,next,out var k)&&k.Age>=6&&k.Age<18){streetPupil=k.Id;break;}
                }
            }
            if(Button(R(x+156,y+167,148,32),"Daily journey")){
                schoolCamera=(goal,goalAngle,goalTilt,goalDistance);traceReturn=c.Home;traceCitizen=c.Id;
                streetFocus=false;ShowPerson(c.Home,slot);return;
            }
            if(Button(R(x,y+206,148,32),"Track family"))TrackStreet(c.Home,slot);
            if(site>=0&&Button(R(x+156,y+206,148,32),"School")){
                schoolCamera=(goal,goalAngle,goalTilt,goalDistance);returnSchool=site;
                streetFocus=false;InspectLot(site);GoToLot(site,130);
            }
        }
        void FamilyOnStreet(float x,float y,int id){
            int index=Watched(id);
            var first=index>=0?streetReadings[index]:null;
            bool tracked=first!=null&&SameSite(first)&&first.firstResident>0;
            bool moved=tracked&&(!sim.TryCitizen(first.firstResident,out var previous)||previous.Home!=id);
            if(!(tracked&&!moved?sim.TryCitizen(first.firstResident,out var c):sim.TryResident(id,0,out c))||
                !sim.TryHousehold(c,out var h))return;
            int pupilSlot=SchoolMember(id);
            bool showPupil=schoolFocus==id&&pupilSlot>=0;
            if(schoolFocus==id&&!showPupil){schoolFocus=-1;streetPupil=0;}
            if(showPupil&&sim.TryResident(id,pupilSlot,out var child)){
                if(streetPupil>0){
                    if(!sim.ScheduledById(streetPupil,out var chosen,out int chosenSlot)||
                        chosen.Home!=id||chosen.Age<6||chosen.Age>=18){
                        schoolFocus=-1;streetPupil=0;Notify("Pupil moved or left school age");return;
                    }
                    child=chosen;pupilSlot=chosenSlot;
                }
                streetPupil=child.Id;
                Card(R(x-15,y-8,338,257));
                Txt(R(x,y,206,26),child.Name+"  ·  "+child.Age,15,White,true);
                if(Button(R(x+212,y,94,26),"Back")){schoolFocus=-1;streetPupil=0;return;}
                PupilOnStreet(x,y,child,pupilSlot);return;
            }
            int pupils=0,attending=0,school=-1,children=0,slot=h.FirstSlot;
            for(int i=0;i<h.Members;i++){
                if(!sim.TryResident(id,h.FirstSlot+i,out var member))continue;
                if(member.Age>=6&&member.Age<18)children++;
                if(member.School>=0){
                    pupils++;if(member.ClinicLot<0)attending++;
                    if(school<0){school=member.School;slot=h.FirstSlot+i;}
                }
                else if(school<0&&member.Work>=0)slot=h.FirstSlot+i;
            }
            int reachable=children==0?-1:school>=0?school:sim.PrimarySchool(id);
            Card(R(x-15,y-8,338,257));
            Txt(R(x,y,206,26),c.Name+"  ·  "+h.Members+" at home",15,White,true);
            if(pupilSlot>=0&&Button(R(x+212,y,94,26),"School age")){
                schoolFocus=id;streetPupil=c.Age>=6&&c.Age<18?c.Id:0;return;
            }
            if(school>=0&&sim.TryResident(id,slot,out var walker)&&walker.Daytime==school&&walker.Travel==TravelMode.Walk)
                FootTrace(id,school);
            Txt(R(x,y+30,306,24),$"Pay {Money(h.NetIncome)}   ·   Housing {Money(h.Housing)}/mo",14,Pearl);
            Txt(R(x,y+57,306,24),$"{h.Workers} working · {pupils}/{children} enrolled · {attending} in class",13,Pearl);
            Txt(R(x,y+84,306,24),children==0?"No school-age children in this family":reachable<0?"No school in reach":$"{Location(reachable)} · {sim.Report(reachable).Instruction} effective seats",13,Mint);
            Txt(R(x,y+112,306,24),moved?"Original resident moved or left":tracked?
                $"Since day {first.day} · Workers {h.Workers-first.firstWorkers:+0;-0;0} · Pupils {pupils-first.firstPupils:+0;-0;0}":"Track this household from today",13,Gold);
            if(tracked&&!moved)Txt(R(x,y+138,306,24),$"Pay change {Money(h.NetIncome-first.firstIncome)} · Housing {Money(h.Housing-first.firstHousing)}",13,Muted);
            if(Button(R(x,y+167,148,32),"Household")){streetFocus=false;OpenAccount(id,h.FirstSlot);return;}
            if(Button(R(x+156,y+167,148,32),"Daily journey")){streetFocus=false;ShowPerson(id,slot);return;}
            if(Button(R(x,y+206,148,32),index>=0?"Reset baseline":"Track family"))TrackStreet(id,ResolveSlot(c,h));
            if(reachable>=0&&Button(R(x+156,y+206,148,32),"School")){streetFocus=false;InspectLot(reachable);}
        }
        enum PreviewForm { Outline, Dots, Building }
        static PreviewForm PreviewFor(Permit state,bool full,bool deferred=false)=>
            full?PreviewForm.Building:deferred?PreviewForm.Outline:state==Permit.Ready?PreviewForm.Building:
            state==Permit.Review?PreviewForm.Dots:PreviewForm.Outline;
        void ShowAllStages(){
            var outlines=new HashSet<int>();
            var pending=new HashSet<int>();
            for(int i=0;i<reviewTiles.Count;i++){
                var form=PreviewFor(QuotePermit(i),showFuture);
                if(form==PreviewForm.Dots)pending.Add(RowId(i));
                if(form!=PreviewForm.Building)outlines.Add(RowId(i));
            }
            var plans=new List<Tile>(reviewTiles);
            var all=new List<CurveParcel>(reviewSites);
            var plots=new List<Footprint>(reviewBoxes);
            var ids=new List<int>(gridOwners);
            foreach(var hole in skipped){
                if(PreviewFor(default,showFuture,true)==PreviewForm.Outline)outlines.Add(hole.site?.address??hole.box.Address);
                plans.Add(hole.plan);
                if(gridReview){plots.Add(hole.box);ids.Add(hole.box.Address);}
                else all.Add(hole.site);
            }
            // Mirror the survey's permitted ceiling on preview copies only.
            if(showFuture)for(int i=0;i<plans.Count;i++){
                var t=plans[i];t.level=t.rules.Levels;
                if(t.rules.Planned)t.rules.SetHeight(ref t.wings,t.level);
                plans[i]=t;
            }
            view.ShowPlan(default,plans[0],pinInk,row:gridReview?ids:null,plots:gridReview?plots:null,
                parcels:gridReview?null:all,models:plans,buildings:true,outlines:outlines,pending:pending);
        }
    }
}
