using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        enum WorkPage { Summary, Jobs, People, Wages, Housing }
        static readonly string[] WorkTabs={"Overview","Jobs","Workers","Wages","Housing"};
        static readonly string[] Sectors={"All","Shops","Offices","Industry"};
        static readonly Kind[] Trades={Kind.Empty,Kind.Shops,Kind.Offices,Kind.Industry};
        sealed class WorkView {
            internal WorkPage page;
            internal int end,index,sector,span=3600,resident=-2;
            internal (int,int,int,int) key;
            internal readonly List<PayrollChange> doors=new();
            internal readonly Rect[] markers=new Rect[64];
            internal void Filter(WorkRecord log,int zone,int from,int to){
                var next=(zone,from,to,sector);
                if(key==next)return;
                key=next;doors.Clear();
                if(log!=null)for(int i=log.changes.Count-1;i>=0;i--){
                    var change=log.changes[i];
                    if(change.day<=from)break;
                    if(change.day>to||change.zone!=zone)continue;
                    if(sector==0||change.before.sector==Trades[sector]||change.after.sector==Trades[sector])doors.Add(change);
                }
                index=Clamp(index,0,Max(0,doors.Count-1));
            }
        }
        static string CountShare(int count,int total)=>total<=0?"—":$"{count:N0} · {100.0*count/total:0.#}%";
        static string Filled(NeighborhoodPoint p)=>p.posts==0?"0 / 0   —":$"{p.staff:N0} / {p.posts:N0}";
        void CompareStreet(float x,float y){
            var r=rewind;var v=r.work;
            for(int i=0;i<WorkTabs.Length;i++){
                if(HudTab(R(x+70*i,y+48,70,28),WorkTabs[i],(int)v.page==i,null,12))v.page=(WorkPage)i;
            }
            void Range(float offset,int days,string title){
                if(HudTab(R(x+offset,y+81,57,27),title,v.span==days,"Look back from the right-hand date",12)){
                    v.span=days;v.index=0;
                }
            }
            Range(0,30,"1 mo");Range(58,360,"1 yr");Range(116,3600,"10 yrs");
            void End(int i){v.end=Clamp(i,0,r.story.Count-1);v.index=0;r.playing=false;r.day=Max(r.city.First,r.story[v.end].day);}
            if(Button(R(x+189,y+81,32,27),"‹"))End(v.end-1);
            if(HudTab(R(x+222,y+81,95,27),"Latest",v.end==r.story.Count-1))End(r.story.Count-1);
            if(Button(R(x+318,y+81,32,27),"›"))End(v.end+1);
            int first=CitySim.ComparisonStart(r.story,v.end,v.span);
            var a=r.story[first];var b=r.story[v.end];
            int span=b.day-a.day;
            Txt(R(x,y+113,119,28),span==0?"One close":$"{span/30} months",13,span<v.span?Gold:Muted);
            void Jump(float left,int day){
                var box=R(left,y+113,112,28);
                if(day<r.city.First||day>r.city.Last)Txt(box,DateText(day),12,Muted,false,1);
                else if(HudTab(box,DateText(day),r.city.Day==day,"View this date on the map",12)){
                    r.playing=false;r.day=day;
                }
            }
            Jump(x+120,a.day);Jump(x+238,b.day);
            void Row(int i,string label,string start,string finish){
                float top=y+146+28*i;
                if(i%2==0)Fill(R(x-4,top,358,27),Soft,5);
                Txt(R(x+2,top,119,27),label,13,Pearl);
                Txt(R(x+120,top,108,27),start,13,Muted,false,2);
                Txt(R(x+238,top,108,27),finish,13,White,true,2);
            }
            void Pair(int i,string label,Func<NeighborhoodPoint,string> get)=>Row(i,label,get(a),get(b));
            void Line(int i,string text,Color tone)=>Txt(R(x,y+146+28*i,350,27),text,13,tone,true);
            void CountRow(int i,string label,Func<WorkClose,int> read)=>Pair(i,label,p=>p.work.known?read(p.work).ToString("N0"):"—");
            void Wage(int i,string label,Func<WorkClose,string> read)=>Pair(i,label,p=>p.work.linked?read(p.work):"—");
            if(v.page==WorkPage.Summary){
                Pair(0,"People",p=>p.people.ToString("N0"));
                Pair(1,"Homes",p=>p.homes.ToString("N0"));
                Pair(2,"Buildings",p=>p.buildings.ToString("N0"));
                Pair(3,"Business jobs ›",Filled);
                if(Action(R(x,y+230,350,27),"See posts and affected employers"))v.page=WorkPage.Jobs;
                Pair(4,"Closed firms",p=>$"{p.closed:N0} / {p.firms:N0}");
                Pair(5,"Mean rent",p=>p.homes>0?Money(p.rent):"—");
                Pair(6,"Mean income",p=>p.households>0?Money(p.income):"—");
                Line(7,span<v.span?"Showing available closes only.":"Choose a date to view the map.",Muted);
            }else if(v.page==WorkPage.Jobs){
                Pair(0,"Filled / posts",Filled);
                Pair(1,"Vacant",p=>(p.posts-p.staff).ToString("N0"));
                Line(2,$"Filled {Signed(b.staff-a.staff)}   ·   Posts {Signed(b.posts-a.posts)}   ·   Closed firms {Signed(b.closed-a.closed)}",Mint);
                var log=wallet.WorkHistory;
                int gains=0,losses=0,added=0,cut=0;
                bool complete=span>0&&span==(v.end-first)*30;
                for(int j=first+1;j<=v.end;j++){
                    var w=r.story[j].work;
                    complete&=w.linked;
                    gains+=w.gained;losses+=w.lost;added+=w.added;cut+=w.cut;
                }
                int missing=b.staff-a.staff-gains+losses,unexplained=b.posts-a.posts-added+cut;
                Line(3,!complete?"Detailed history incomplete":missing!=0||unexplained!=0?
                    $"Unexplained {Signed(missing)} staff · {Signed(unexplained)} posts":
                    $"Staff +{gains} / −{losses}    ·    Posts +{added} / −{cut}",complete&&missing==0&&unexplained==0?Pearl:Gold);
                if(log==null||b.day<=log.first||span==0){
                    Line(4,"No address evidence for this interval.",Gold);
                    if(log!=null&&log.day>log.first&&r.story[^1].day>log.first&&Button(R(x,y+308,350,30),"See latest recorded year")){v.span=360;End(r.story.Count-1);}
                    return;
                }
                for(int i=0;i<Sectors.Length;i++)if(HudTab(R(x+i*87,y+258,86,26),Sectors[i],v.sector==i,"Filter addresses only",12)){
                    v.sector=i;v.index=0;
                }
                v.Filter(log,r.zone,a.day,b.day);
                Line(5,$"Doors since {DateText(Max(log.first,a.day))}   ·   + gain / − loss",a.day<log.first?Gold:Muted);
                if(v.doors.Count==0){
                    Line(6,"No matching recorded changes.",Pearl);
                    if(b.day==log.day&&b.posts>b.staff){
                        foreach(var vacancy in log.firms.Values){
                            if(vacancy.closed||vacancy.posts<=vacancy.staff||sim.NeighborhoodOf(vacancy.lot)!=r.zone||
                                v.sector!=0&&vacancy.sector!=Trades[v.sector]||sim.VacancyBlock(vacancy.lot)!=null)continue;
                            if(!vacancy.Same(EmployerClose.At(vacancy.lot,tiles[vacancy.lot],sim.Report(vacancy.lot))))continue;
                            EmployerAction(x,y+356,new PayrollChange{after=vacancy});
                            break;
                        }
                    }
                    return;
                }
                int previous=v.index;
                if(Button(R(x,y+314,32,27),"‹"))v.index=(v.index+v.doors.Count-1)%v.doors.Count;
                if(Button(R(x+318,y+314,32,27),"›"))v.index=(v.index+1)%v.doors.Count;
                var e=v.doors[v.index];
                if(previous!=v.index)LocateChange(e,e.Staff<0||!e.after.Exists);
                bool earlier=r.city.Day==e.day-30&&e.before.Exists;
                var f=earlier||!e.after.Exists?e.before:e.after;
                string market=f.market==0?"Any":f.market==2?"Advanced":"Basic";
                Txt(R(x+32,y+314,286,27),$"{v.index+1}/{v.doors.Count}   {DateText(e.day)}   ·   {market} {f.sector}",12,White,true,1);
                var detail=R(x,y+341,350,23);
                string change=e.Replaced?$"{e.before.staff}/{e.before.posts} → {e.after.staff}/{e.after.posts} filled":
                    $"{Signed(e.Staff)} staff  ·  {Signed(e.Posts)} posts";
                Txt(detail,$"#{e.Lot}  {e.Reason}  ·  {change}",13,Pearl,true);
                if(detail.Contains(mouseUI)&&(earlier||r.city.Day==e.day&&e.after.Exists))
                    tip=PastEmployer(f,r.city.Tiles[e.Lot]);
                if(HudTab(R(x,y+368,80,28),"Before",r.city.Day==e.day-30))LocateChange(e,true);
                if(HudTab(R(x+81,y+368,80,28),"After",r.city.Day==e.day))LocateChange(e,false);
                EmployerAction(x+164,y+368,e);
                ChangePins(r,e,x,y);
            }else if(v.page==WorkPage.People){
                CountRow(0,"Employed",w=>w.Employed);
                CountRow(1,"Work locally",w=>w.local);
                CountRow(2,"Commute out",w=>w.outbound);
                CountRow(3,"Regional work",w=>w.external);
                CountRow(4,"Of these, public",w=>w.publicJobs);
                CountRow(5,"Seeking work",w=>w.seeking);
                CountRow(6,"Commute in",w=>w.incoming);
                // The simulation stays paused throughout rewind.
                if(v.resident==-2)v.resident=SeekingHome(r.zone);
                if(!b.work.known)Line(7,"Resident roster unavailable",Gold);
                else if(v.resident<0)Line(7,"No eligible jobseeker here today",Muted);
                else if(HudLink(R(x,y+353,350,35),"Find work for a resident today  ›",Mint)){
                    int home=SeekingHome(r.zone);
                    if(home<0)return;
                    RememberWork();InspectLot(home);BeginJobs(home,true);GoToLot(home);
                }
            }else if(v.page==WorkPage.Wages){
                Wage(0,"Low → middle",w=>CountShare(w.lowMiddle,w.low));
                Wage(1,"Low → high",w=>CountShare(w.lowHigh,w.low));
                Wage(2,"Middle → high",w=>CountShare(w.middleHigh,w.middle));
                Wage(3,"Down a band",w=>CountShare(w.down,w.middle+w.high));
                Wage(4,"Low / mid / high",w=>$"{w.low} / {w.middle} / {w.high}");
                Pair(5,"Pending",p=>p.work.linked?(p.households-p.work.Eligible).ToString("N0"):"—");
                Wage(6,"Arrived / left",w=>$"{w.arrivals} / {w.departures}");
                Line(7,"Three closes · arrivals and exits in final month",Muted);
            }else{
                Pair(0,"Households",p=>p.households.ToString("N0"));
                Pair(1,"Over 30% cost",p=>CountShare(p.burdened,p.households));
                Pair(2,"Insecure",p=>CountShare(p.insecure,p.households));
                var d=DisplacedBetween(wallet,r.zone,a.day,b.day);
                if(span==0||a.day<wallet.Day-CitySim.MonthlyFor||!a.work.known||!b.work.known)Line(4,"Displacement history incomplete",Gold);
                else{
                    Line(4,$"Priced out during period   ·   {d.Total:N0}",Mint);
                    Line(5,$"{d.moved:N0} moved   ·   {d.evicted:N0} evicted   ·   {d.left:N0} left city",Pearl);
                }
                if(!sim.Neighborhood(r.zone,out var current)||current.households==0)Line(7,"No households here today",Muted);
                else if(HudLink(R(x,y+350,350,36),"Housing options today  ›",Mint)){
                    int zone=r.zone;RememberWork();ShowMarket(0);OpenPlace(zone);
                }
            }
        }
        internal static Displacement DisplacedBetween(CityState city,int zone,int from,int to){
            var result=new Displacement{zone=zone};
            foreach(var d in city.Displacements??Array.Empty<Displacement>())
                if(d.zone==zone&&d.day>from&&d.day<=to){
                    result.moved+=d.moved;result.evicted+=d.evicted;result.left+=d.left;
                }
            return result;
        }
        void LocateChange(PayrollChange e,bool before){
            int day=e.day-(before?30:0);
            if(day<rewind.city.First||day>rewind.city.Last){Notify("Map not recorded for that date");return;}
            rewind.playing=false;rewind.day=day;
            goal=Pos(e.Lot%N,e.Lot/N);
        }
        static string PastEmployer(EmployerClose firm,Tile historical){
            if(!firm.Exists)return "No business";
            int brand=firm.home==0?0:FirmNames.Brand(firm.home-1,firm.since);
            return FirmNames.Name(firm.lot,historical,brand)+(firm.closed?" · closed":$" · {firm.staff}/{firm.posts} filled");
        }
        void ChangePins(Rewind r,PayrollChange chosen,float x,float y){
            // Only the two closes around a selected event have matching
            // address evidence. Never use today's building position in rewind.
            if(r.backlog>0||r.city.Day!=chosen.day&&r.city.Day!=chosen.day-30)return;
            var v=r.work;
            int drawn=0;
            for(int i=0;i<v.doors.Count&&drawn<64;i++){
                int index=(v.index+i)%v.doors.Count;
                var e=v.doors[index];
                if(e.day!=chosen.day)continue;
                var t=r.city.Tiles[e.Lot];
                var center=t.parcel.Active?t.parcel.Center:Pos(e.Lot%N,e.Lot/N);
                var p=cam.WorldToScreenPoint(center+Vector3.up*4);
                float left=p.x/scale-31,top=H-p.y/scale-12;
                if(p.z<=0||left<0||left+62>W||top<5||top>H-168||
                    left+62>x-20&&top+24>=y&&top<y+406)continue;
                var box=R(left,top,62,24);
                bool overlap=false;
                for(int j=0;j<drawn;j++)if(box.Overlaps(v.markers[j])){overlap=true;break;}
                if(overlap)continue;
                v.markers[drawn++]=box;
                bool before=r.city.Day==e.day-30;
                var firm=before?e.before:e.after;
                int staff=e.Replaced?(before?-firm.staff:firm.staff):e.Staff;
                int posts=e.Replaced?(before?-firm.posts:firm.posts):e.Posts;
                int delta=staff!=0?staff:posts;
                Card(box,6);
                Txt(box,delta==0?"↻":Signed(delta)+(staff==0?" posts":""),12,delta==0?Gold:delta>0?Mint:Rose,true,1);
                if(i==0)Outline(box,White,6);
                if(box.Contains(mouseUI))tip=PastEmployer(firm,t)+" · "+e.Reason;
                if(Action(box)){
                    v.index=index;return;
                }
            }
        }
        void OpenWorkHistory(int lot,bool residents){
            OpenHistory(sim.NeighborhoodOf(lot));
            if(rewind==null||rewind.zone<0)return;
            rewind.compare=true;rewind.work.span=360;
            rewind.work.page=residents?WorkPage.People:WorkPage.Jobs;
        }

        // Retain only the controls and camera, never a second copy of PastCity.
        sealed class WorkBookmark {
            internal CitySim city;
            internal int zone,span,end,sector,index,day;
            internal WorkPage page;
            internal (Vector3,Vector3,float,float,float,float,float,float) camera;
        }
        WorkBookmark workBack;
        void RememberWork(){
            var v=rewind.work;RememberCardCamera();
            workBack=new WorkBookmark{city=sim,zone=rewind.zone,span=v.span,end=rewind.story[v.end].day,sector=v.sector,
                index=v.index,day=rewind.city.Day,page=v.page,camera=cardCamera};
            LeaveHistory();
        }
        void ComparisonReturn(){
            var saved=workBack;
            if(saved==null)return;
            if(saved.city!=sim){workBack=null;return;}
            float x=W*.5f-113;
            Card(R(x,94,226,34),8);
            if(Sym(R(x+194,96,30,30),24,"Dismiss return link")){workBack=null;return;}
            if(!HudLink(R(x+3,95,191,32),"‹  Back to comparison",Mint))return;
            if(ComparingJobs)LeaveJobs(false);
            OpenHistory(saved.zone);
            if(rewind==null||rewind.zone<0)return;
            workBack=null;
            var v=rewind.work;
            int end=rewind.story.FindIndex(p=>p.day==saved.end);
            if(end<0)Notify("Original close is no longer available");
            else v.end=end;
            rewind.compare=true;v.page=saved.page;v.span=saved.span;v.index=saved.index;v.sector=saved.sector;
            rewind.day=Clamp(saved.day,rewind.city.First,rewind.city.Last);
            cardCamera=saved.camera;ResumeCardCamera();
        }
        void EmployerAction(float x,float y,PayrollChange e){
            int lot=e.Lot;
            var firm=sim.Report(lot);
            bool same=e.after.Same(EmployerClose.At(lot,tiles[lot],firm))&&Catalog.Business(firm.Kind)&&
                tiles[lot].lotParent==0&&tiles[lot].build==0;
            bool hire=same&&!e.after.closed&&!e.Replaced&&sim.VacancyBlock(lot)==null;
            ClosedFirm? exit=null;
            if(e.before.Exists&&(e.after.closed||!e.after.Exists||e.Replaced)){
                foreach(var f in wallet.ClosedFirms??Array.Empty<ClosedFirm>()){
                    if(f.Lot!=lot||f.Opened!=e.before.opened||f.Day>e.day||f.Day<=e.day-30)continue;
                    exit=f;break;
                }
            }
            if(!HudLink(R(x,y,186,28),exit.HasValue?"Follow former staff  ›":hire?"Find staff today  ›":same?"Firm history today  ›":"Closed firms  ›",Mint))return;
            RememberWork();
            if(exit.HasValue){OpenBusinesses(5);closureView=exit;GoToLot(lot);return;}
            if(!same){OpenBusinesses(5);return;}
            if(hire){InspectLot(lot);BeginJobs(lot,false);}
            else ShowBusiness(lot);
            GoToLot(lot);
        }
        int SeekingHome(int zone){
            foreach(ref readonly var c in sim.ScheduledRoster){
                if(!c.SeekingWork||sim.NeighborhoodOf(c.Home)!=zone||sim.ApplicantBlock(tiles[c.Home].group,c)!=null)continue;
                return c.Home;
            }
            return -1;
        }
    }
}
