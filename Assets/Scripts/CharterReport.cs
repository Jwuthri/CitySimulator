using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int charterPage,assetPage;
        static readonly string[] CharterTabs={"Campaign","Resident letters","Family assets","Care goal"};
        static readonly string[] ChapterActions={"Plan a block","Visit construction","Read the letter","Open the ballot","Renew a building","Open metro","Review budget"};
        void OpenCharter(int page=0){
            if(panel!=Panel.Goals)Open(Panel.Goals);
            reportTab=6;charterPage=page;assetPage=0;
        }

        void CharterNotice(){
            if(wallet.promiseDay==wallet.Day&&wallet.promiseChange!=0){
                bool won=wallet.promiseChange>0;
                if(won){celebrationEnd=Time.unscaledTime+3;celebrationSite=focus;}
                Notify(won?$"Promise kept   ·   Net grant ${wallet.promiseChange}":$"Promise lost   ·   ${-wallet.promiseChange} forfeited");
                return;
            }
            if(wallet.letter.author>0&&wallet.letter.opened==wallet.Day)
                Notify(wallet.letter.signature+" needs help   ·   Resident letters");
            var path=wallet.charter;
            if(!path.signed||wallet.Day<=path.start||wallet.Day%30!=0||path.chapter==0||
                path.completed?[path.chapter-1]!=wallet.Day)return;
            if(!path.Running){
                celebrationEnd=Time.unscaledTime+3;celebrationSite=focus;
                Notify("City charter complete   ·   G for your final report");
            }else Notify("Charter   ·   "+CityCharter.Titles[path.chapter]+"   /   G");
        }

        void CharterSheet(float x,float y){
            for(int j=0;j<CharterTabs.Length;j++)
                if(LotTab(R(x+j*168,y,163,34),CharterTabs[j],charterPage==j)){
                    if(j==3){Neighbourhood(-1,1);return;}
                    charterPage=j;assetPage=0;
                }
            y+=47;
            if(charterPage==1){LetterSheet(x,y);return;}
            if(charterPage==2){FamilyBalances(x,y);return;}
            var c=wallet.charter;var s=sim.Stats;
            if(!c.signed)c=CityCharter.Proposal(s);
            int at=c.chapter;
            bool done=at==CityCharter.Last;
            Txt(R(x,y,425,35),done?"Charter complete":c.signed?"Chapter "+(at+1)+"   /   "+CityCharter.Titles[at]:"The city charter",22,White,true);
            Txt(R(x+423,y,239,35),done?"DAY "+c.finish:c.signed?$"REVIEW IN {30-wallet.Day%30} DAYS":"SEVEN CHAPTERS",13,Gold,true,2);
            for(int i=0;i<CityCharter.Last;i++){
                float top=y+56+41*i;
                bool active=i==at;
                if(active)Fill(R(x,top-2,259,38),Soft,6);
                if(i>0)Fill(R(x+18,top-7,2,9),i<=at?Mint:Soft);
                var color=i<at?Mint:active?Gold:Muted;
                Fill(R(x+7,top+5,24,24),i<at?Mint:active?Gold:Soft,12);
                Txt(R(x+7,top+5,24,24),i<at?"✓":(i+1).ToString(),13,i<=at?Ink:White,true,1);
                Txt(R(x+39,top,155,34),CityCharter.Titles[i],14,color,true);
                if(i<at)Txt(R(x+189,top,61,34),"D"+c.completed[i],12,Muted,true,2);
                if(R(x,top,255,36).Contains(mouseUI))tip=c.Goal(i);
            }
            x+=277;
            Fill(R(x,y+53,387,280),Recess,9);
            void LineAt(int line,string value,bool key=false){
                Txt(R(x+16,y+66+31*line,355,29),value,key?16:14,key?Mint:Pearl,key);
            }
            if(!c.signed){
                CharterSkyline(x+16,y+61);
                LineAt(2,"Build a neighborhood that lasts",true);
                LineAt(3,$"Start with {c.BlockTarget:N0} people near shops.");
                LineAt(4,$"Aim for {c.JobTarget:N0} jobs and {c.StreetTarget:N0} residents.");
                LineAt(5,"Shops and parks attract housing. Traffic deters it.");
                LineAt(6,"Elections and recessions can cut repair costs.");
                LineAt(7,"One review per month. Continue in this save.");
            }else if(done){
                CharterSkyline(x+16,y+61);
                LineAt(2,"All seven chapters passed",true);
                LineAt(3,$"Day {c.start} to day {c.finish}   ·   {c.finish-c.start} days");
                LineAt(4,$"{c.finalPopulation:N0} residents   ·   {c.finalApproval}% approval");
                LineAt(5,Money(c.finalBalance)+" after debt service");
                LineAt(6,"Your city continues in free play.",true);
                LineAt(7,"The charter incentives have ended.");
            }else CharterProgress(x+16,y+66,c,s);
            x-=277;
            if(Button(R(x,y+358,191,42),"Gazette")){Gazette(0);return;}
            if(wallet.CanCallVote){
                if(Button(R(x+199,y+358,174,42),"Vote in 60 days")&&wallet.CallVote()){
                    cityEdits++;Notify("Election called for day "+wallet.civic.due);return;
                }
            }else if(Button(R(x+199,y+358,174,42),"Projects")){OpenProjects();return;}
            if(PrimaryButton(R(x+381,y+358,283,42),done?"Return to city":!c.signed?"Sign charter":ChapterActions[at])){
                if(!c.signed){sim.SignCharter();cityEdits++;return;}
                switch(at){
                    case 0:Gazette(5);break;
                    case 1:VisitWorks();break;
                    case 2:charterPage=1;break;
                    case 3:Gazette(1);break;
                    case 4:OpenWatch(-1);break;
                    case 5:Open(Panel.Metro);ChooseMetro(0);railExpanded=true;serviceSheet=false;break;
                    case 6:DirectoryBudget();break;
                    default:Close();break;
                }
            }
        }

        // A small waterfront cut from the report palette. No texture or
        // per-frame mesh allocation, and no animation on a paused dashboard.
        void CharterSkyline(float x,float y){
            if(Event.current.type!=EventType.Repaint)return;
            Fill(R(x,y,355,57),Solid(0x243c49),6);
            Fill(R(x+268,y+6,42,42),Gold,21);
            for(int j=0;j<27;j++){
                float h=8+(j*17)%23;
                Fill(R(x+3+j*13,y+46-h,11,h),Solid(0x477381));
            }
            for(int j=0;j<16;j++){
                float h=j==5?40:9+(j*13)%24,left=x+6+22*j;
                Fill(R(left,y+46-h,18,h),Solid(0x102731));
                if(j==5)Fill(R(left+8,y+1,2,9),Mint);
                for(int k=0;k<3;k++)
                    if(h>12+k*7)Fill(R(left+4,y+38-k*7,10,2),j%4==0?Gold:Mint);
            }
            Fill(R(x,y+46,355,2),Mint);
            for(int j=0;j<10;j++)Fill(R(x+5+j*34,y+50+j%3,19,1),j==8?Gold:Muted);
        }

        void CharterProgress(float x,float y,CityCharter c,CityStats s){
            var v=wallet.civic;
            var blocks=sim.CharterBlocks();
            void Row(int i,string label,int now,int target,string suffix=""){
                float top=y+36+i*55;
                var color=now>=target?Mint:Gold;
                Txt(R(x,top,166,26),label,14,White,true);
                Txt(R(x+168,top,187,26),$"{now:N0}{suffix}  /  {target:N0}{suffix}",14,color,true,2);
                Fill(R(x,top+31,355,6),Soft,3);
                if(now>0)Fill(R(x,top+31,Max(5,355*Clamp01((float)now/target)),6),color,3);
            }
            string title,advice;
            switch(c.chapter){
                case 0:
                    title="Connect homes near shops";
                    Row(0,"Served residents",blocks.people,c.BlockTarget);
                    Row(1,"Residents in town",s.Population,c.BlockTarget);
                    advice="Connect the street to both power and water.";break;
                case 1:
                    title="Keep people living and working here";
                    Row(0,"Filled jobs",s.Employed,c.JobTarget);
                    Row(1,"Residents",s.Population,c.StreetTarget);
                    advice="Connect employers to homes by road or transit.";break;
                case 2:
                    title="Meet either service goal";
                    Row(0,"Letters resolved",wallet.lettersResolved-c.lettersAtStart,1);
                    Row(1,"Park access",s.ParkCoverage,75,"%");
                    advice="Maintain service for seven consecutive days.";break;
                case 3:
                    title=$"Election on day {v.due}";
                    Row(0,"Election wins",v.wins-c.winsAtStart,1);
                    Row(1,"Approval poll",v.approval,51,"%");
                    advice=wallet.CanCallVote?"An early vote keeps your pledge. One per charter.":
                        v.pledge==0&&c.earlyVote==0&&v.due>wallet.Day+60?"Sign a pledge to unlock an early vote.":
                        "Over 50% wins. Pledges add 8 or cost 10 points.";break;
                case 4:
                    title="Meet either renewal goal";
                    Row(0,"Completed repair",blocks.repaired>=0?1:0,1);
                    Row(1,"Home ownership",CityScores.Percent(sim.Market.Owners,sim.Market.Households),30,"%");
                    advice="Repair costs reflect the current council discount.";break;
                case 5:
                    title="Connect two streets underground";
                    Row(0,"Local tunnel lines",sim.LocalTunnels,1);
                    Txt(R(x,y+92,355,28),"Use underground stops along the entire route.",14,Pearl);
                    advice="Train frequency changes wait times and costs.";break;
                default:
                    title="Balance three months in a row";
                    Row(0,"Monthly closes",c.streak,3);
                    Row(1,"Residents",s.Population,c.FinalTarget);
                    advice=$"Approval {v.approval}%  /  51%    ·    Break even after debt";
                    break;
            }
            Txt(R(x,y,355,28),title,17,White,true);
            Txt(R(x,y+143,355,26),advice,14,Pearl);
            Fill(R(x,y+181,355,1),Soft);
            if(c.chapter==6&&wallet.MonthlyAccounts?.Length>0){
                var last=wallet.MonthlyAccounts[^1];
                int paid=last.paid-last.service;
                Txt(R(x,y+193,355,26),"Last close after debt     "+Money(paid),15,paid>=0?Mint:Rose,true);
                Txt(R(x,y+224,355,25),"Current forecast     "+Money(s.Net)+" / month",14,Muted);
            }else{
                string discount=wallet.RenewalDiscount>0?wallet.RenewalDiscount+"% off renewal":"Standard repair costs";
                Txt(R(x,y+193,355,26),wallet.economy.Label+"    ·    "+discount,15,Mint,true);
                Txt(R(x,y+224,355,25),$"Cash {Money(wallet.Money)}    ·    Debt {Money(wallet.Debt)}",14,Muted);
            }
        }

        void VisitWorks(){
            int best=-1;float distance2=float.MaxValue;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);ref var t=ref tiles[id];
                if(t.build<=0||t.mapped||t.kind==Kind.Park||Catalog.Stage(t)>=3)continue;
                float d=(SearchPosition(id)-focus).sqrMagnitude;
                if(d<distance2){distance2=d;best=id;}
            }
            if(best<0){OpenProjects();Notify("No active building site   ·   Check permits");return;}
            Close();GoToLot(best,45);goalTilt=28;
            Notify(Catalog.Phase(tiles[best])+"   ·   "+tiles[best].build+" days remaining");
        }

        void LetterPin(){
            var l=wallet.letter;
            if(l.author<=0||!CityBarVisible||SearchExpanded||dockMenu>=0||InteriorBar||
               demandPinned||QuayActive||RealRegion.Active||performanceVisible||PendingReview||midnightPending)return;
            if(l.Pledged&&distance<430){
                // Numbered markers match the three address buttons in the letter.
                // They are passive while building so the tool still owns the click.
                for(int i=0;i<(l.Street?3:1);i++){
                    int id=i==0?l.home:i==1?l.otherA:l.otherB;
                    if((uint)id>=tiles.Length)continue;
                    var t=tiles[id];
                    var point=t.parcel.Active?t.parcel.Center+Vector3.up*(view.heights[id]+1):SearchPosition(id);
                    var pixel=cam.WorldToScreenPoint(point);
                    float x=pixel.x/scale,y=H-pixel.y/scale-38;
                    if(pixel.z<=0||x<22||x>W-22||y<90||y>BarTop-76)continue;
                    var ink=sim.ServiceReaches(id,l.issue)?Mint:Gold;
                    Fill(R(x-1,y+12,2,24),ink);Fill(R(x-14,y-14,28,28),Ink,14);
                    Txt(R(x-13,y-13,26,26),(i+1).ToString(),14,ink,true,1);
                }
            }
            if(!PassiveCity)return;
            var rect=R(20,BarTop-60,310,44);
            for(int i=0;i<hitCount;i++)if(hits[i].Overlaps(rect))return;
            Card(rect,12);
            string line=l.Pledged?$"{l.issue}   ·   {l.clearDays}/7   ·   {l.due-wallet.Day} days left":
                $"Letter   ·   {l.signature}   ·   {l.issue}";
            if(HudLink(R(rect.x+12,rect.y+3,286,38),line+"    ›",l.Pledged?Gold:Mint))OpenCharter(1);
        }

        void LetterSheet(float x,float y){
            var l=wallet.letter;
            Txt(R(x,y,444,35),"Letters to the mayor",22,White,true);
            Txt(R(x+445,y,216,35),wallet.lettersResolved+" RESOLVED",13,Mint,true,2);
            var paper=Solid(0xeee6d1);var type=Solid(0x24383c);var accent=Solid(0x964331);
            Fill(R(x,y+49,664,224),paper,7);
            bool active=l.author>0;
            Txt(R(x+26,y+68,612,28),active?$"RECEIVED   /   DAY {l.opened}      ·      LOT {Location(l.home)}      ·      {l.issue.ToString().ToUpperInvariant()}":"CORRESPONDENCE   /   CITY HALL",13,accent,true);
            Fill(R(x+26,y+105,610,1),accent);
            Txt(R(x+26,y+116,612,40),active?l.Request:"No outstanding letter",22,type,true);
            Txt(R(x+26,y+168,612,29),active?l.signature:"The Gazette checks local homes every week.",16,type,true);
            if(active&&!l.Pledged&&HudLink(R(x+439,y+164,195,33),"Set aside request",accent)){
                if(sim.PassLetter()){cityEdits++;Close();Notify("Next letter at the weekly review");}
                return;
            }
            string check=active?$"Service confirmed for {l.clearDays} of 7 consecutive days.":"Letters and follow-ups appear in the Gazette.";
            if(active&&l.issue==LetterTopic.Safety)check=$"Full police coverage   ·   {l.clearDays}/7 days   ·   Staff a nearby police post.";
            Txt(R(x+26,y+221,612,28),check,14,type);
            for(int d=0;active&&d<7;d++)Fill(R(x+26+d*88,y+204,82,6),d<l.clearDays?accent:Solid(0xd4c8b3),3);
            if(!active)Txt(R(x,y+288,665,28),$"Promises kept   {wallet.promisesKept}      ·      Lost   {wallet.promisesLost}",14,Muted);
            else if(l.Pledged){
                Txt(R(x,y+272,664,25),$"{l.Scope}   ·   {l.due-wallet.Day} days left   ·   ${l.bond} at stake   ·   ${l.Prize} payout",15,Gold,true);
                if(l.Street){
                    int[] lots={l.home,l.otherA,l.otherB};
                    for(int i=0;i<lots.Length;i++){
                        int lot=lots[i];
                        string state=sim.ServiceReaches(lot,l.issue)?"Served":"Needs help";
                        if(Button(R(x+i*223,y+303,215,36),(i+1)+"    "+Location(lot)+"    "+state)){
                            Close();GoToLot(lot,85);StreetCard(lot);return;
                        }
                    }
                }else Txt(R(x,y+306,662,30),"Keep the writer at home with seven uninterrupted days of service.",14,Pearl);
            }else if(!l.tried&&ResidentLetter.Missing(l.issue,tiles[l.home])){
                bool street=sim.StreetPartners(out _,out _);
                Txt(R(x,y+273,665,24),"Optional pledge   ·   Lose the stake if the writer moves or you miss the deadline.",14,Pearl);
                void Accept(bool block){
                    if(!sim.MakePromise(block)){Notify("Check funds and service coverage");return;}
                    cityEdits++;Close();GoToLot(l.home,160);Notify("Promise made to "+l.signature);
                }
                if(Button(R(x,y+301,323,40),"One home    $100 → $320    30 days")){Accept(false);return;}
                if(street){
                    if(PrimaryButton(R(x+331,y+301,333,40),"Three homes    $300 → $950    45 days")){Accept(true);return;}
                }else Txt(R(x+337,y+302,324,38),"No matching pair of nearby homes",13,Muted);
            }else Txt(R(x,y+286,664,32),l.tried?"Deadline missed. You can still resolve the letter.":"Keep the service running to resolve the letter.",14,Pearl);
            if(Button(R(x,y+354,171,42),"Gazette")){Gazette(0);return;}
            if(!active)return;
            if(Button(R(x+179,y+354,148,42),"Meet writer")){OpenConnection(l.author,true);return;}
            if(Button(R(x+335,y+354,136,42),"Visit home")){Close();GoToLot(l.home,75);StreetCard(l.home);return;}
            var kind=l.issue switch{LetterTopic.Road=>Kind.Road,LetterTopic.Power=>Kind.Power,LetterTopic.Water=>Kind.Water,
                LetterTopic.School=>Kind.School,LetterTopic.Clinic=>Kind.Clinic,LetterTopic.Safety=>Kind.Police,_=>Kind.Park};
            if(PrimaryButton(R(x+479,y+354,185,42),"Build   ·   "+Names[(int)kind])){GoToLot(l.home,185);PickTool((int)kind);}
        }

        void FamilyBalances(float x,float y){
            var records=wallet.lineage;
            int count=records?.Length??0;
            assetPage=Clamp(assetPage,0,Max(0,count-1));
            Txt(R(x,y,663,34),wallet.civic.name??"Family finances",22,White,true);
            Txt(R(x,y+40,663,25),"Monthly household balances follow the dynasty. Inheritance shows the resident’s lifetime total.",14,Pearl);
            if(count==0){
                Txt(R(x,y+130,663,32),wallet.civic.tracked>0?"Local accounts appear at the next monthly close.":"Follow a local resident in the family chronicle to start the ledger.",16,Gold,true,1);
            }else{
                string[] fields={"Day","Resident","Savings","Home equity","Net assets","Inherited"};
                int[] edges={0,55,230,333,448,558,665};
                for(int i=0;i<6;i++)Txt(R(x+edges[i],y+82,edges[i+1]-edges[i]-5,25),fields[i],13,Mint,true,i<2?0:2);
                for(int i=0;i<6&&i+assetPage<count;i++){
                    var h=records[i+assetPage];
                    float top=y+114+36*i;
                    if(i%2==0)Fill(R(x-2,top,668,34),Recess,5);
                    bool changed=i+assetPage+1<count&&h.person!=records[i+assetPage+1].person;
                    for(int j=0;j<6;j++){
                        string text=j switch{0=>h.day.ToString(),1=>h.name,2=>Money(h.savings),3=>Money(h.equity),4=>AnnualMoney(h.assets),_=>Money(h.received)};
                        Txt(R(x+edges[j],top,edges[j+1]-edges[j]-5,34),text,13,changed?Gold:White,changed,j<2?0:2);
                    }
                }
                Txt(R(x,y+330,663,22),"Net assets include deposits and deduct arrears. Gold marks a change of resident.",13,Muted);
            }
            if(Button(R(x,y+365,216,38),"Family chronicle")){Gazette(3);return;}
            if(count>6){
                if(Button(R(x+232,y+365,130,38),"Newer"))assetPage=Max(0,assetPage-6);
                Txt(R(x+368,y+365,144,38),$"{assetPage+1} – {Min(count,assetPage+6)} / {count}",14,White,true,1);
                if(Button(R(x+526,y+365,138,38),"Older")&&assetPage+6<count)assetPage+=6;
            }
        }
    }
}
