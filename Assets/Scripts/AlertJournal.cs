using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A city block keeps the same cohort after the camera moves. Recheck
        // service demand directly: the pin system shows only one gap per block.
        [System.Serializable]
        sealed class AlertCase
        {
            public BuildingIssue issue;
            public int start,day,initial,current,remaining,removed,station=-1,projected=-1;
            public int[] lots;
            public Kind[] uses;
            public bool closed;
            public AlertCase Copy()=>(AlertCase)MemberwiseClone(); // arrays are fixed at opening
            public bool Service=>issue>=BuildingIssue.Waste;
            public Kind Facility=>(Kind)((int)Kind.Waste+(issue-BuildingIssue.Waste));
        }
        const int MaxCases=8;
        readonly List<AlertCase> journal=new();
        readonly int[] quietUntil=new int[System.Enum.GetValues(typeof(BuildingIssue)).Length];
        int alertRevision=-1,bulletin=-1;
        bool showJournal;
        AlertCase[] CaptureAlerts()=>journal.ConvertAll(entry=>entry.Copy()).ToArray();
        void RestoreAlerts(AlertCase[] saved,int[] muted){
            journal.Clear();showJournal=false;
            System.Array.Clear(quietUntil,0,quietUntil.Length);
            if(muted!=null)for(int i=0;i<Min(muted.Length,quietUntil.Length);i++)
                if(muted[i]>wallet.Day&&muted[i]-wallet.Day<=7)quietUntil[i]=muted[i];
            bulletin=alertRevision=-1;
            if(saved==null)return;
            foreach(var c in saved){
                if(c==null||(uint)c.issue>=IssueTitles.Length||c.lots==null||c.lots.Length==0||c.lots.Length>36||
                   c.uses==null||c.uses.Length!=c.lots.Length||System.Array.Exists(c.lots,id=>(uint)id>=Count)||
                   c.station>=Count||c.station< -1)continue;
                journal.Add(c.Copy());
                if(journal.Count==MaxCases)break;
            }
        }
        int RemainingAt(int id,BuildingIssue issue){
            var t=tiles[id];
            if(issue>=BuildingIssue.Waste){
                var kind=(Kind)((int)Kind.Waste+(issue-BuildingIssue.Waste));
                if(kind==Kind.Waste&&t.refuse>0)return System.Math.Max(t.refuse,Shortfall(t,kind));
                return Catalog.ServiceDemand(t,kind)>0?Shortfall(t,kind):-1;
            }
            var r=sim.Report(id);
            return issue switch{
                BuildingIssue.Road=>t.connected?0:1,
                BuildingIssue.Power=>t.power?0:1,
                BuildingIssue.Water=>t.water?0:1,
                BuildingIssue.Both=>(t.power?0:1)+(t.water?0:1),
                BuildingIssue.School=>r.TurnedAway,
                BuildingIssue.Clinic=>r.Today.Late,
                BuildingIssue.Staff=>r.Bankrupt||r.Crew.Positions<=0?-1:r.Crew.Vacancies,
                BuildingIssue.Parking=>traffic.Parking.missedByAddress.TryGetValue(id,out var n)?n:0,
                _=>sim.JobSeekersAt(id)
            };
        }
        void MeasureCase(AlertCase c){
            if(c.closed)return;
            c.current=c.remaining=c.removed=0;
            for(int i=0;i<c.lots.Length;i++){
                int id=c.lots[i];
                var t=tiles[id];
                int missing=t.kind!=c.uses[i]||t.lotParent!=0||t.build>0||Catalog.Funding(t)==0||
                    Zoned(t.kind)&&t.level==0?-1:RemainingAt(id,c.issue);
                if(missing<0){c.removed++;continue;}
                if(missing>0)c.remaining++;
                c.current+=missing;
            }
            c.day=wallet.Day;
            c.closed=c.remaining==0;
        }
        void FollowAlert(int lot,BuildingIssue issue){
            if(midnightPending||!CardLot(lot)||RemainingAt(lot,issue)<=0)return;
            int k=journal.FindIndex(e=>!e.closed&&e.issue==issue&&System.Array.IndexOf(e.lots,lot)>=0);
            AlertCase c;
            if(k>=0){c=journal[k];journal.RemoveAt(k);}
            else{
                var ids=new List<int>{lot};
                if(issue>=BuildingIssue.Waste){
                    int x=lot%N/6*6,z=lot/N/6*6;
                    for(int j=z;j<Min(z+6,N);j++)for(int i=x;i<Min(x+6,N);i++){
                        int id=Index(i,j);var t=tiles[id];
                        if(id!=lot&&Zoned(t.kind)&&t.build==0&&t.level>0&&t.lotParent==0&&RemainingAt(id,issue)>0)ids.Add(id);
                    }
                }
                else{
                    int bx=lot%N/6,bz=lot/N/6;
                    foreach(var p in problems)
                        if(p.issue==issue&&p.lot!=lot&&p.lot%N/6==bx&&p.lot/N/6==bz&&CardLot(p.lot)&&RemainingAt(p.lot,issue)>0)
                            ids.Add(p.lot);
                }
                c=new AlertCase{issue=issue,start=wallet.Day,lots=ids.ToArray(),uses=ids.ConvertAll(id=>tiles[id].kind).ToArray()};
                MeasureCase(c);c.initial=c.current;
            }
            journal.Insert(0,c);
            if(journal.Count>MaxCases){
                int old=journal.FindLastIndex(e=>e.closed);
                journal.RemoveAt(old>0?old:MaxCases);
            }
            quietUntil[(int)issue]=0;cityEdits++;
        }
        void UpdateBulletin(){
            if(midnightPending)return;
            ReadAlerts();
            if(alertRevision==sim.Revision)return;
            alertRevision=sim.Revision;
            foreach(var c in journal)MeasureCase(c);
            SelectBulletin();
        }
        void SelectBulletin(){
            bulletin=-1;
            int score=-1;
            for(int j=0;j<problems.Count;j++){
                var p=problems[j];
                if(quietUntil[(int)p.issue]>wallet.Day)continue;
                int s=(p.issue<=BuildingIssue.Water?3000:p.issue>=BuildingIssue.Waste?2000:1000)+Min(p.amount,999);
                if(s<=score)continue;
                score=s;bulletin=j;
            }
        }
        void OpenCase(AlertCase c){
            var group=new ProblemPin();
            for(int j=0;j<c.lots.Length;j++){
                int id=c.lots[j];
                if(!CardLot(id)||tiles[id].kind!=c.uses[j])continue;
                int gap=RemainingAt(id,c.issue);
                if(gap>0)group.members.Add((id,c.issue,gap));
            }
            if(group.members.Count>0)VisitIssue(group,0);
            else if(CardLot(c.lots[0])){StreetCard(c.lots[0]);GoToLot(c.lots[0]);}
        }
        void Bulletin(){
            if(panel!=Panel.None||tool!=0||layer!=Layer.Natural||typing||query!=null||midnightPending)return;
            AlertCase follow=null;
            foreach(var c in journal){
                if(quietUntil[(int)c.issue]>wallet.Day||c.closed&&wallet.Day-c.day>=3)continue;
                follow=c;break;
            }
            if(follow==null&&(uint)bulletin>=problems.Count)return;
            var item=follow==null?problems[bulletin]:default;
            var issue=follow?.issue??item.issue;
            int k=(int)issue;
            bool done=follow!=null&&follow.closed;
            float x=MetricKey(1).center.x-195,y=BarTop-51;
            var r=R(x,y,390,43);LotCard(r);
            Color accent=done?Mint:IssueColor(issue);
            Icon(IssueIcons[k],x+21,y+21,19,accent);
            string caption=follow==null?Location(item.lot):done?(follow.removed>0?"Sites changed":"Resolved"):
                follow.remaining+" open · "+follow.initial+" → "+follow.current;
            Txt(R(x+40,y+3,172,36),IssueTitles[k],14,White,true);
            Txt(R(x+206,y+3,132,36),caption,13,accent,true,2);
            if(Sym(R(x+349,y+4,33,34),24,"Mute this topic for 7 city days")){
                quietUntil[k]=wallet.Day+7;cityEdits++;SelectBulletin();return;
            }
            if(!Action(R(x,y,343,43),done?"Review recent outcomes":"Track the affected addresses"))return;
            if(done){Open(Panel.Goals);reportTab=1;showJournal=true;return;}
            if(follow!=null){OpenCase(follow);return;}
            FollowAlert(item.lot,issue);
            if(journal.Count>0&&journal[0].issue==issue&&journal[0].lots[0]==item.lot)OpenCase(journal[0]);
            else{var pin=new ProblemPin();pin.members.Add(item);VisitIssue(pin,0);}
        }
        void Journal(float x,float y){
            Txt(R(x,y,314,24),"TRACKED ALERTS   /   RECENT EIGHT",12,Gold,true);
            if(Button(R(x+349,y-5,260,30),resultsOpen?"Back to alerts":"Service outcomes   ›"))resultsOpen=!resultsOpen;
            if(resultsOpen){TrialSheet(x,y+40);return;}
            if(journal.Count==0){
                Txt(R(x,y+46,312,34),"Open the story above the city name",14,White,true);
                Txt(R(x,y+76,312,34),"or choose Compare fixes on an alert.",14,Pearl);
                return;
            }
            for(int i=0;i<journal.Count;i++){
                var c=journal[i];
                float top=y+30+54*i;
                var r=R(x,top,667,50);
                Fill(r,r.Contains(mouseUI)?Selected:Recess,7);
                string status=c.closed?(c.removed>0?"Changed":"Resolved"):c.remaining+" open";
                Txt(R(x+10,top+2,177,24),IssueTitles[(int)c.issue],14,White,true);
                Txt(R(x+184,top+2,140,24),status,13,c.closed&&c.removed==0?Mint:Gold,true,2);
                Txt(R(x+10,top+24,310,22),$"Day {c.start}–{c.day}   ·   {c.lots.Length} sites   ·   {Location(c.lots[0])}",12,Pearl);
                string label=c.Service?"Unserved units":c.issue==BuildingIssue.Staff?"Vacancies":"Unmet needs";
                Txt(R(x+350,top+2,306,24),$"{label}    {c.initial:N0}  →  {c.current:N0}",14,White,true);
                int lot=c.lots[0];
                if(c.Service&&!c.closed)foreach(int id in c.lots)if(Shortfall(tiles[id],c.Facility)>0){lot=id;break;}
                string note=c.removed>0?$"{c.lots.Length-c.remaining-c.removed} cleared   ·   {c.removed} changed use or demand":
                    c.closed?"All tracked needs cleared":c.Service?StationLimit(c.station>=0&&tiles[c.station].kind==c.Facility?c.station:ClosestStation(lot,c.Facility),lot):"Visit to review the remaining need";
                Txt(R(x+350,top+24,306,22),note,12,Pearl);
                if(Action(r,c.projected>=0?"Forecast gap at the original address with full staffing   ·   "+c.projected:"Visit remaining addresses")){OpenCase(c);return;}
            }
        }
    }
}
