using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Keep the inspector and alert selection intact while visiting either end.
        sealed class JobSearch {
            internal CitySim city;
            internal int origin,anchor,worker,post=-1,revision=-1,source,reviewRevision;
            internal bool homes,transfer,review,follow;
            internal Layer layer;
            internal (Vector3,Vector3,float,float,float,float,float,float) camera;
            internal readonly List<Citizen> people=new();
            internal readonly List<int> posts=new();
            internal readonly HashSet<int> markers=new();
            internal string empty;
            internal int person,postIndex,local,accessFor,accessAt=-1,minutes,limit,pay;
            internal readonly List<int> starts=new();
            internal int OnDuty(int minute){
                int n=0;
                foreach(int start in starts)if(minute>=start&&minute<start+480)n++;
                return n;
            }
            internal JobWatch watch;
        }
        JobSearch searchJobs;
        bool ComparingJobs=>searchJobs!=null&&searchJobs.city==sim&&panel==Panel.Inspect&&
            selected==searchJobs.origin&&detail<0;
        void BeginJobs(int lot,bool homes){
            RememberCardCamera();
            searchJobs=new JobSearch{city=sim,origin=selected,anchor=lot,homes=homes,layer=layer,camera=cardCamera};
            int i=Watched(lot);
            if(i>=0&&SameSite(streetReadings[i]))searchJobs.watch=streetReadings[i].job;
            resumeJob=-1;
            layer=Layer.Employment;RefreshMap();
        }
        void LeaveJobs(bool back){
            var q=searchJobs;searchJobs=null;
            if(q==null||q.city!=sim)return;
            if(layer==Layer.Employment){layer=q.layer;RefreshMap();}
            if(back){cardCamera=q.camera;ResumeCardCamera();problemsDirty=true;}
        }
        void ReadJobs(JobSearch q){
            if(q.revision==sim.Revision)return;
            q.revision=sim.Revision;q.markers.Clear();q.people.Clear();q.posts.Clear();q.empty=null;
            var tile=tiles[q.anchor];
            if(q.homes){
                for(int i=0;sim.TryResident(q.anchor,i,out var c);i++){
                    if(!c.SeekingWork)continue;
                    string why=sim.ApplicantBlock(tile.group,c);
                    if(why==null)q.people.Add(c);else q.empty??=why;
                }
                for(int i=0;i<sim.BuildingCount;i++){
                    int id=sim.BuildingId(i);
                    if(tiles[id].group==tile.group&&sim.VacancyBlock(id)==null){
                        q.posts.Add(id);q.markers.Add(id);
                    }
                }
                q.empty=q.people.Count==0?q.empty??"No available jobseekers here":tile.group==0?"No connected street":"No local openings on these streets";
            }else{
                q.post=q.anchor;
                sim.Candidates(q.anchor,q.transfer,q.people);
                foreach(var c in q.people)q.markers.Add(c.Home);
                q.empty=sim.VacancyBlock(q.anchor);
                if(q.empty==null&&q.people.Count==0){
                    foreach(var c in sim.ScheduledRoster){
                        if(c.Home<0||tiles[c.Home].group!=tile.group||c.Work==q.anchor||
                            (c.Work>=0)!=q.transfer||c.Age<18||c.Age>=65)continue;
                        q.empty=sim.ApplicantBlock(tile.group,c);
                        if(q.empty!=null)break;
                    }
                    q.empty??=q.transfer?"No local transfers":"No available local applicants";
                }
            }
            // A reviewed offer never silently switches to the next person.
            if(!q.review){
                if(!q.people.Exists(c=>c.Id==q.worker))q.worker=q.people.Count>0?q.people[0].Id:0;
                if(q.homes&&(q.post<0||!CardLot(q.post)))q.post=q.posts.Count>0?q.posts[0]:-1;
            }
            q.accessAt=-1;
            q.local=q.homes?sim.LocalApplicants(tile.group):q.people.Count;
        }
        void ReadPair(JobSearch q,int lot,Citizen c){
            if(lot<0||q.accessAt==lot&&q.accessFor==c.Id)return;
            if(q.accessAt!=lot){
                q.postIndex=q.posts.IndexOf(lot);
                q.starts.Clear();
                foreach(var worker in sim.ScheduledRoster)
                    if(worker.Work==lot&&!worker.Absent)q.starts.Add(worker.ShiftStart);
            }
            q.accessAt=lot;q.accessFor=c.Id;
            if(c.Id==0||sim.VacancyBlock(lot)!=null)return;
            (q.minutes,q.limit)=sim.JobAccess(lot,c);
            q.pay=sim.Offer(lot,c).Salary;
        }
        void SelectJobEnd(int lot){
            var q=searchJobs;
            if(q.review||q.watch!=null||midnightPending)return;
            lot=Footprint.Owner(tiles,lot);
            if(q.homes){
                if(Catalog.ForSale(tiles[lot])){LeaveJobs(false);StreetCard(lot);return;}
                if(!CardLot(lot)){Notify("Choose a workplace");return;}
                q.post=lot;
            }else{
                var person=q.people.Find(c=>c.Home==lot);
                if(person.Id==0){
                    Notify(tiles[lot].group!=tiles[q.anchor].group?"Disconnected streets":"No eligible person here in this group");return;
                }
                q.worker=person.Id;
            }
        }
        void JobMarkers(JobSearch q,int home,int job){
            if(Event.current.type!=EventType.Repaint)return;
            void Mark(int id,Color color,int r){
                if(id<0)return;
                var p=cam.WorldToScreenPoint(SearchPosition(id));
                float x=p.x/scale,y=H-p.y/scale;
                if(p.z<=0||x<10||x>W-10||y<80||y>BarTop-14)return;
                Fill(R(x-r,y-r,r*2,r*2),Ink,r);
                Fill(R(x-r+2,y-r+2,r*2-4,r*2-4),color,r-2);
            }
            if(q.watch==null&&!q.review){
                // Bound projection work on large cities. Mark the current page
                // around the chosen address, retaining the complete search list.
                int count=q.homes?q.posts.Count:q.people.Count;
                int offset=Max(0,q.homes?q.postIndex:q.person)/128*128;
                if(q.markers.Count<=128){
                    foreach(int id in q.markers)if(id!=home&&id!=job)Mark(id,Pearl,5);
                }else for(int i=offset;i<Min(offset+128,count);i++){
                    int id=q.homes?q.posts[i]:q.people[i].Home;
                    if(id!=home&&id!=job)Mark(id,Pearl,5);
                }
            }
            Mark(home,Mint,10);Mark(job,Gold,home==job?6:10);
        }

        void JobsCard(){
            var q=searchJobs;
            float x=36,y=100;
            void Label(int dy,string label,Color ink)=>Txt(R(x,y+dy,324,24),label,14,ink,true);
            if(midnightPending){Card(R(x-14,y-10,352,48));Label(0,"Updating shifts…",Pearl);return;}
            if(q.watch!=null){JobFollowUp(q,x,y);return;}
            ReadJobs(q);
            if(q.person<0||q.person>=q.people.Count||q.people[q.person].Id!=q.worker)
                q.person=q.people.FindIndex(c=>c.Id==q.worker);
            int i=q.person;
            var c=i<0?default:q.people[i];
            int home=q.homes?q.anchor:i<0?-1:c.Home;
            int lot=q.post;
            ReadPair(q,lot,c);
            JobMarkers(q,home,lot);
            Card(R(x-14,y-10,352,380));
            if(Button(R(x,y,74,32),"Back")){
                if(q.review){q.review=false;q.revision=-1;}else LeaveJobs(true);return;
            }
            if(q.review){
                Label(41,"Review offer",Mint);
                if(i<0||c.Work!=q.source||q.reviewRevision!=sim.Revision||sim.VacancyBlock(lot)!=null||sim.ApplicantBlock(tiles[lot].group,c)!=null){
                    Label(82,"Offer changed. Review the latest list.",Gold);return;
                }
                Txt(R(x+85,y,236,32),c.Name,16,White,true);
                OfferDetails(x,y+73,lot,c);
                FollowOption(x,y+267,lot,ref q.follow);
                if(Button(R(x,y+313,150,38),"Wait")){q.review=false;return;}
                if(PrimaryButton(R(x+158,y+313,166,38),c.Work>=0?"Transfer":"Hire")){
                    if(sim.Recruit(lot,c.Id,q.source)){
                        if(q.follow)q.watch=WatchHire(lot,c);view.Changed();RefreshMap();
                        Notify(q.watch==null?"Hired":"Hired · first shift tracked");
                    }else Notify("Staffing changed · review again");
                    q.revision=-1;q.review=false;
                }
                return;
            }
            bool mixed=Catalog.Mixed(tiles[q.anchor]);
            if(Button(R(x+82,y,119,32),"Find work",q.homes)&&(home>=0||mixed)){
                if(mixed&&!q.homes&&home<0)home=q.anchor;
                q.anchor=home;q.homes=true;q.transfer=false;q.revision=-1;return;
            }
            if(Button(R(x+207,y,117,32),"Find staff",!q.homes)&&(lot>=0||mixed)){
                if(mixed&&lot<0)lot=q.anchor;
                q.anchor=lot;q.homes=false;q.revision=-1;return;
            }
            Label(41,q.homes?$"{q.people.Count} available here  ·  {q.posts.Count} workplaces":
                $"{q.people.Count} eligible  ·  "+(q.transfer?"Transfers":"Jobseekers"),Pearl);
            if(!q.homes&&Button(R(x+204,y+40,120,29),q.transfer?"Jobseekers":"Transfers")){
                q.transfer=!q.transfer;q.worker=0;q.revision=-1;return;
            }
            bool Step(int dy,string text,int id,Color color,int count,int pos,out int next){
                next=pos;
                var field=R(x+41,y+dy,241,35);
                Fill(field,Recess,6);Txt(field,text,14,color,true,1);
                if(id>=0&&Action(field,"Locate on map"))GoToLot(id,105);
                if((count<2&&pos>=0)||count==0)return false;
                if(Button(R(x,y+dy,36,35),"‹"))next=pos<=0?count-1:pos-1;
                if(Button(R(x+288,y+dy,36,35),"›"))next=(pos+1)%count;
                return next!=pos;
            }
            if(Step(80,i<0?"Home":c.Name+"  ·  "+(i+1)+"/"+q.people.Count,home,Mint,q.people.Count,i,out var person)){
                q.worker=q.people[person].Id;GoToLot(q.people[person].Home,105);return;
            }
            if(Step(124,lot<0?"Choose a workplace":LotTitle(lot)+"  ·  "+Location(lot),lot,Gold,q.posts.Count,q.postIndex,out var post)){
                q.post=q.posts[post];GoToLot(q.post,105);return;
            }
            var r=lot<0?default:sim.Report(lot);
            int local=lot<0?0:sim.LocalVacancies(lot,r);
            string closed=lot<0?q.empty:sim.VacancyBlock(lot);
            int open=closed==null?local:0;
            if(lot>=0){
                Label(166,$"{r.Crew.Hired} hired   ·   {r.Crew.Vacancies-local} reserved   ·   {open} open",White);
                Label(190,$"{q.OnDuty((int)(localTime*60))} on duty   ·   "+(r.ManualHiring?"Manual":"Automatic")+" hiring",Pearl);
            }
            string block=closed??(i<0?q.empty:sim.ApplicantBlock(tiles[lot].group,c));
            if(block!=null){
                if(lot>=0&&r.Crew.Vacancies==0&&tiles[lot].condition.suspended>0)block="Posts on hold · "+tiles[lot].condition.suspended;
                if(r.Bankrupt&&r.Lease!=0)block="Incoming tenant · day "+r.ClosedUntil;
                Label(224,block,Gold);
                if(lot>=0&&tiles[lot].condition.damage>0&&Grid.Zoned(tiles[lot].kind)&&!tiles[lot].mapped){
                    if(Button(R(x,y+313,324,37),"Review recovery")){
                        LeaveJobs(false);StreetCard(lot);addressTab=3;streetPageLot=lot;chosenWork=Intervention.Repair;
                    }
                }else if(lot>=0&&r.Crew.Positions>0&&r.ManualHiring&&!r.Bankrupt){
                    if(Button(R(x,y+313,324,37),"Hiring settings")){LeaveJobs(false);InspectLot(lot);ListOccupants(true);hiring=true;}
                }else Label(259,"Select a different address or wait.",Pearl);
                return;
            }
            int minutes=q.minutes,limit=q.limit;
            Label(219,Money(q.pay)+" / month   ·   "+(minutes==0?"No trip estimate":$"~{minutes} min one way"),White);
            bool far=minutes>limit;
            Label(245,c.Work>=0?"Transfer · voluntary moves use other rules":minutes==0?"No automatic route estimate":
                $"Automatic limit {limit} min   ·   "+(far?"Too far":"Within reach"),far?Gold:Mint);
            Label(271,r.ManualHiring?"Only a manual offer can fill this post":c.Work>=0?"Current job  ·  "+Location(c.Work):
                q.local>open?$"{q.local} candidates · {open} openings":
                $"{q.local} local applicants · {open} openings",Pearl);
            if(Button(R(x,y+313,132,38),"Wait")){LeaveJobs(true);return;}
            if(PrimaryButton(R(x+140,y+313,184,38),"Review offer")){
                q.follow=NewWatch(lot);q.review=true;q.source=c.Work;q.reviewRevision=sim.Revision;
            }
        }
    }
}
