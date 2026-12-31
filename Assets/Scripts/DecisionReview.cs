using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        [Serializable] struct DecisionPoint
        {
            public int date,gaps,used,space,starts;
            public long receipts;
            public bool observed;
            public bool waiting;
            public string permit,crew;
            internal DecisionPoint(int day,Tile t){
                starts=0;receipts=0;observed=false;
                date=day+1;gaps=MissingServices(t);permit=crew=null;
                waiting=Catalog.ForSale(t)||t.build>0;
                used=waiting?0:t.kind==Kind.Homes?t.people:Catalog.FilledJobs(t);
                space=waiting?0:t.kind==Kind.Homes?Catalog.Capacity(t):Catalog.JobCapacity(t);
            }
            internal string Reading=>date==0?"Pending":waiting?"Awaiting opening":$"{used}/{space} occupied";
        }
        [Serializable] sealed class Decision
        {
            public int key,lot,day,block,title,cash,monthly,count,retired=-1;
            public long baseline;
            public Kind use,facility;
            public int provider; // address plus one, zero for a decision without a station
            public string question;
            public DecisionPoint start,opened,week,month;
            public DoorReading[] doors,results;
            public int closedDay;
            internal Decision Copy()=>(Decision)MemberwiseClone();
        }
        readonly List<Decision> decisions=new();
        int nextReview,decisionIndex;
        Decision[] CopyDecisions()=>decisions.Count==0?null:decisions.ConvertAll(d=>d.Copy()).ToArray();
        void RestoreReview(Snapshot data){
            LoadValues(data?.values);paperDate=-1;combinedPaper=recentPaper=null;
            decisions.Clear();nextReview=decisionIndex=0;
            if(data?.decisions==null)return;
            foreach(var d in data.decisions){
                if(d==null||d.day<0||d.day>wallet.Day||d.key<=0||d.key==int.MaxValue||
                    (uint)d.lot>=Count||d.provider<0||d.provider>Count||d.provider>0&&!Catalog.Response(d.facility)||d.count<=0||d.question==null||d.question.Length>150)continue;
                decisions.Add(d.Copy());nextReview=Max(nextReview,d.key);
                if(decisions.Count>=256)break;
            }
        }
        static bool Replaced(Edit edit,int id,Tile now,Tile old)=>
            id==edit.divided||now.kind!=old.kind||now.lotParent!=old.lotParent||
            (Catalog.ForSale(now)&&!Catalog.ForSale(old));
        // Only references changed by this edit are restored on undo. Earlier observations keep their dates.
        void ReviewDecision(Edit edit,bool undo){
            paperDate=-1;
            if(undo){
                if(edit.reviewId>0)decisions.RemoveAll(d=>d.key==edit.reviewId);
                if(edit.retiredReviews!=null)foreach(var d in edit.retiredReviews)d.retired=-1;
                if(edit.lostValues!=null&&edit.valueDate==valueDay)
                    for(int i=0;i<edit.lostValues.Count;i+=2)priorValues[edit.lostValues[i]]=edit.lostValues[i+1];
                return;
            }
            if(edit.ids.Count==0)return;
            int monthly=0;
            var targets=new List<int>();
            var changed=new HashSet<int>();
            for(int j=0;j<edit.ids.Count;j++){
                int id=edit.ids[j];var t=tiles[id];var old=edit.before[j];
                if(!changed.Add(id))continue;
                if(Replaced(edit,id,t,old)){
                    if(priorValues.TryGetValue(id,out int score)){
                        edit.valueDate=valueDay;
                        (edit.lostValues??=new()).Add(id);edit.lostValues.Add(score);priorValues.Remove(id);
                    }
                    foreach(var d in decisions)if(d.retired<0&&d.lot==id){
                        (edit.retiredReviews??=new()).Add(d);d.retired=wallet.Day;
                    }
                    if(id==compareLot)compareLot=-1;
                    if(panel==Panel.Inspect&&selected==id){cardsOpen=false;selected=-1;panel=Panel.None;serviceTab=-1;}
                }
                if(t.lotParent==0&&t.kind!=Kind.Empty)monthly+=Catalog.FullUpkeep(t);
                if(old.lotParent==0&&old.kind!=Kind.Empty)monthly-=Catalog.FullUpkeep(old);
                if(t.lotParent==0&&Zoned(t.kind)&&(Catalog.ForSale(t)||edit.price>0))targets.Add(id);
            }
            if(edit.price<=0&&edit.saleNumber<=0)return;
            foreach(var r in streetReadings){
                if(!SameSite(r)||targets.Contains(r.id))continue;
                if(edit.ids.Exists(i=>Abs(i%N-r.id%N)<=4&&Abs(i/N-r.id/N)<=4||
                    (tiles[i].kind==Kind.Power||tiles[i].kind==Kind.Water)&&tiles[r.id].group>0&&
                    sim.SiteGroup(Footprint.At(i,tiles[i]))==tiles[r.id].group))targets.Add(r.id);
            }
            // Keep the original alert cohort even when a station is outside the four-tile street watch.
            foreach(var c in journal){
                if(c.closed)continue;
                bool relevant=edit.ids.Exists(id=>c.Service?id==c.station&&tiles[id].kind==c.Facility:
                    tiles[id].kind switch{
                        Kind.Road=>c.issue==BuildingIssue.Road,
                        Kind.Power=>c.issue==BuildingIssue.Power||c.issue==BuildingIssue.Both,
                        Kind.Water=>c.issue==BuildingIssue.Water||c.issue==BuildingIssue.Both,
                        Kind.Clinic=>c.issue==BuildingIssue.Clinic,
                        Kind.School=>c.issue==BuildingIssue.School,
                        _=>false});
                if(!relevant)continue;
                for(int k=0;k<c.lots.Length;k++){
                    int lot=c.lots[k];
                    if(CardLot(lot)&&tiles[lot].kind==c.uses[k]&&!targets.Contains(lot))targets.Add(lot);
                }
            }
            if(targets.Count==0)return;
            int key=edit.reviewId=++nextReview;
            foreach(int id in targets){
                var t=tiles[id];int i=Watched(id),j=edit.ids.IndexOf(id);
                int provider=0;
                foreach(var c in journal)if(c.Service&&!c.closed&&c.station>=0&&changed.Contains(c.station)&&
                    tiles[c.station].kind==c.Facility&&Array.IndexOf(c.lots,id)>=0){provider=c.station+1;break;}
                var start=j>=0&&edit.before[j].kind==t.kind?edit.before[j]:t;
                bool project=Catalog.ForSale(t)&&j>=0;
                int title=-1;
                if(project&&edit.saleNumber>0&&wallet.rows!=null)
                    foreach(var row in wallet.rows)if(row.number==edit.saleNumber){title=Array.IndexOf(row.lots,id);break;}
                decisions.Insert(0,new Decision{key=key,lot=id,day=wallet.Day,block=title>=0?edit.saleNumber:0,title=title,
                    provider=provider,facility=provider==0?Kind.Empty:tiles[provider-1].kind,
                    cash=edit.price,monthly=monthly,count=targets.Count,use=t.kind,
                    baseline=i>=0&&SameSite(streetReadings[i])?streetReadings[i].baseline:0,
                    question=project?"Will this permit open and fill?":edit.rescueDay>=0?"Will occupied space recover?":
                        edit.street?"Will street access improve?":"Will service gaps fall?",
                    doors=edit.rescueDay>=0&&start.kind==Kind.Homes&&j>=0?sim.ReadDoors(id):null,
                    start=new DecisionPoint(wallet.Day,start)});
            }
            if(decisions.Count>256)decisions.RemoveRange(256,decisions.Count-256);
        }
        DecisionPoint ObserveDecision(int lot){
            var t=tiles[lot];
            var point=new DecisionPoint(wallet.Day,t);
            if(!point.waiting&&(t.kind==Kind.Shops||t.kind==Kind.Clinic)){
                var daily=sim.Report(lot).Today;
                point.starts=daily.Starts;point.receipts=daily.Revenue;point.observed=true;
            }
            if(Catalog.ForSale(t)){
                var permit=sim.WaitingOn(lot,out int local);
                point.permit=permit==Permit.Review?"Permit in review":permit==Permit.Ready?"Permit ready":Issue(permit,local,lot);
            }else if(t.build>0)point.permit=NeedsStreet(t)?"Waiting for access":t.build+" construction days left";
            return point;
        }
        // Utilities for a new plot only become meaningful after the simulation rebuilds the network.
        void ReadPermitStart(int key){
            foreach(var d in decisions)if(d.key==key&&d.start.waiting)d.start=ObserveDecision(d.lot);
        }
        void UpdateDecisions(){
            int day=wallet.Day;
            foreach(var d in decisions){
                ReadResidents(d,day);
                if(d.retired>=0)continue;
                var t=tiles[d.lot];
                if(t.kind!=d.use||t.lotParent!=0){d.retired=day;continue;}
                if(d.block>0&&wallet.rows!=null){
                    foreach(var row in wallet.rows)if(row.number==d.block&&
                       ((uint)d.title>=row.lots.Length||row.lots[d.title]!=d.lot||row.fees[d.title]==-1))d.retired=day;
                    if(d.retired>=0)continue;
                }
                if(d.week.date>0&&d.month.date>0&&(!d.start.waiting||d.opened.date>0))continue;
                var point=ObserveDecision(d.lot);
                if(d.provider>0&&d.provider<=Count){
                    var station=tiles[d.provider-1];
                    point.crew=station.kind!=d.facility?"Removed":station.build>0?"Building":
                        $"{station.jobs}/{Catalog.JobCapacity(station)} staff";
                }
                if(d.start.waiting&&!point.waiting&&d.opened.date==0)d.opened=point;
                if(day==d.day+7&&d.week.date==0)d.week=point;
                if(day>d.day&&day%30==0&&d.month.date==0)d.month=point;
            }
        }
        // The Gazette renders dated entries directly from saved observations. Viewing never posts a payment or story.
        CityStory[] recentPaper,combinedPaper;
        int paperDate=-1;
        CityStory[] DecisionNews(CityStory[] source){
            if(decisions.Count==0)return source;
            if(paperDate==wallet.Day&&source==recentPaper)return combinedPaper;
            paperDate=wallet.Day;recentPaper=source;
            var stories=new List<CityStory>(source??Array.Empty<CityStory>());
            var seen=new HashSet<int>();
            foreach(var d in decisions){
                if(d.retired>=0||d.week.date==0&&d.month.date==0||!seen.Add(d.key))continue;
                var point=d.month.date>=d.week.date?d.month:d.week;
                string period=point.date==d.month.date?"Month close":"Seven days";
                stories.Add(new CityStory{reviewKey=d.key,day=point.date-1,location=d.lot+1,
                    title=period+"   /   "+Location(d.lot)+"   ·   "+point.Reading,
                    body=$"Changed after order {d.key}   ·   {GapCount(point.gaps)} gaps   ·   ${d.cash:N0} paid for {d.count} {(d.count==1?"site":"sites")}"});
            }
            stories.Sort((a,b)=>a.day!=b.day?b.day.CompareTo(a.day):b.reviewKey.CompareTo(a.reviewKey));
            return combinedPaper=stories.ToArray();
        }
        void DecisionSheet(float x,float y){
            Txt(R(x,y,465,36),"Street decisions   /   Follow-ups",21,White,true);
            if(Button(R(x+534,y,124,34),"‹ Streets")){Gazette(5);return;}
            if(decisions.Count==0){
                Txt(R(x,y+69,663,36),"Buy a title or track an address before paying for nearby works.",16,Pearl);return;
            }
            decisionIndex=Clamp(decisionIndex,0,decisions.Count-1);
            if(Button(R(x+450,y,36,34),"‹"))decisionIndex=(decisionIndex+decisions.Count-1)%decisions.Count;
            if(Button(R(x+491,y,36,34),"›"))decisionIndex=(decisionIndex+1)%decisions.Count;
            var d=decisions[decisionIndex];
            string title=d.block>0?$"Block {d.block} · Title {d.title+1}":"Work "+d.key;
            Txt(R(x,y+40,664,28),$"{decisionIndex+1}/{decisions.Count}   ·   {title}   /   {Location(d.lot)}   ·   Day {d.day}   ·   {Names[(int)d.use]}",14,Mint,true);
            Txt(R(x,y+71,664,29),d.question,18,White,true);
            Txt(R(x,y+101,664,27),$"Whole order   ·   ${d.cash:N0} paid   ·   {WatchSigned(d.monthly)} $/mo at full operation   ·   {d.count} {(d.count==1?"address":"addresses")}",14,Pearl);
            void Point(int i,string label,DecisionPoint p){
                float top=y+133+i*37;
                Fill(R(x,top,663,34),Recess,5);
                Txt(R(x+9,top,185,34),label,13,White,true);
                Txt(R(x+198,top,198,34),p.date==0?d.retired>=0?"Closed":"Pending":$"D{p.date-1} · {p.Reading}",13,Pearl,true);
                string service=!string.IsNullOrEmpty(p.permit)?p.permit:p.gaps==0?"All checks passed":GapList(p.gaps);
                if(p.date>0)Txt(R(x+398,top,255,34),service,13,p.waiting?Pearl:p.gaps==0?Mint:Gold,true);
                if(p.date>0&&R(x,top,663,34).Contains(mouseUI))tip=service;
            }
            Point(0,"At decision",d.start);
            Point(1,"Opening baseline",d.start.waiting?d.opened:d.start);
            Point(2,"Seven days later",d.week);
            Point(3,d.day%30==0?"Month close":"Partial · "+(30-d.day%30)+" days",d.month);
            int index=Watched(d.lot);
            bool same=index>=0&&d.baseline!=0&&streetReadings[index].baseline==d.baseline;
            Txt(R(x,y+288,664,28),d.retired>=0?"Title replaced on day "+d.retired+" · follow-up closed":
                "Changed after the order   ·   "+(same?"Compare a saved branch with the same baseline":"No matched control baseline"),14,d.retired>=0?Gold:Pearl,true);
            if(d.provider>0&&d.provider<=Count)
                Txt(R(x,y+316,665,26),$"Expected fewer gaps   ·   {Names[(int)d.facility]} {Location(d.provider-1)}   ·   D7 {d.week.crew??"…"}   ·   Close {d.month.crew??"…"}",13,Pearl);
            else Txt(R(x,y+316,665,26),"Expected   ·   "+(d.start.waiting?"Permit clears, then occupancy rises":"Fewer gaps or more occupied spaces"),13,Muted);
            if(d.retired<0&&Button(R(x,y+362,210,38),"Visit "+Location(d.lot))){
                Close();GoToLot(d.lot,86);StreetCard(d.lot);return;
            }
            if(d.retired<0&&!same&&CardLot(d.lot)&&Button(R(x+222,y+362,210,38),"Track from today")){
                if(index<0||!SameSite(streetReadings[index]))TrackStreet(d.lot);
                index=Watched(d.lot);if(index>=0)d.baseline=streetReadings[index].baseline;
            }
            if(Button(R(x+444,y+362,216,38),same?"Compare streets":"Compare city saves")){
                OpenBranches();OpenComparison();if(same)ShowStreetComparison(index);
            }
        }
    }
}
