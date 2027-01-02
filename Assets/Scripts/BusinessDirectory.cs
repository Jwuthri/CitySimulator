using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Every business in the city by size, profit or trouble, and one page about
    // each of them.
    public sealed partial class Mayor
    {
        // Outside the shared list, where other panels are being added. Everything
        // from Panel.New up is a dialog that stops the city, so this goes below it.
        const Panel BusinessesPanel=(Panel)(-1);
        struct FirmLine { internal int lot; internal ClosedFirm closure; internal string name,about,value; internal Color tint; }
        static readonly string[] FirmLists={"Largest","Top profit","Growing","In trouble","New","Closed"};
        const int FirmRows=8,FirmsListed=48;
        int firmList,firmPage,firmLot=-1,firmsDay=-1,firmsShown=-1,firmPageLot=-1,firmPageRevision=-1;
        CitySim firmsCity,firmPageCity;
        readonly List<FirmLine> firmLines=new();
        readonly List<int> firmRivals=new(),firmSites=new();
        Business firmCard;
        string firmPlace,firmOwner,firmFormer;

        void OpenBusinesses(int list=0){
            if(panel!=BusinessesPanel)Open(BusinessesPanel);
            firmList=list;firmPage=0;firmLot=-1;tradeDetail=false;closureView=null;
        }
        // The page keeps the building selected, so its other panels are one click away.
        void ShowBusiness(int lot){
            InspectLot(lot);
            if(selected<0||!Catalog.Business(sim.Report(selected).Kind))return;
            firmLot=selected;panel=BusinessesPanel;tradeDetail=false;closureView=null;
        }
        static float Fit(string s,float width,float most)=>Clamp(width/(Max(1,s.Length)*.56f),11,most);
        static string OfOrders(int share)=>(share/1000f).ToString(share<10000?"0.0":"0")+"%";
        string PlaceOf(int lot)=>sim.NeighborhoodName(sim.NeighborhoodOf(lot));

        void ReadFirms(){
            // The figures change with the monthly books and the weekly review.
            int day=firmList==3?sim.Revision:firmList>=4?wallet.Day:wallet.Day/7;
            if(firmsCity==sim&&firmsDay==day&&firmsShown==firmList)return;
            firmsCity=sim;firmsDay=day;firmsShown=firmList;
            firmLines.Clear();
            void Add(int lot,string about,string value,Color tint){
                var firm=sim.Business(lot);
                firmLines.Add(new FirmLine{lot=lot,name=firm.Name,about=(about??firm.Trade)+"   ·   "+PlaceOf(lot),value=value,tint=tint});
            }
            if(firmList==5){
                foreach(var f in wallet.ClosedFirms??System.Array.Empty<ClosedFirm>()){
                    if(firmLines.Count==FirmsListed)break;
                    firmLines.Add(new FirmLine{lot=f.Lot,closure=f,name=f.Name,about=(f.Branch?"Branch":f.Trade)+"   ·   "+f.Jobs+(f.Jobs==1?" job lost":" jobs lost"),value="Day "+f.Day,tint=Muted});
                }
                return;
            }
            if(firmList==4){
                var opened=new List<(int day,int lot)>();
                for(int i=0;i<sim.BuildingCount;i++){
                    var r=sim.Report(sim.BuildingId(i));
                    if(Catalog.Business(r.Kind)&&!r.Bankrupt&&r.Opened>0&&wallet.Day-r.Opened<90)opened.Add((r.Opened,r.Lot));
                }
                opened.Sort((a,b)=>a.day!=b.day?b.day.CompareTo(a.day):a.lot.CompareTo(b.lot));
                for(int i=0;i<opened.Count&&i<FirmsListed;i++)
                    Add(opened[i].lot,sim.Report(opened[i].lot).Branch?"Branch":null,"Day "+opened[i].day,Mint);
                return;
            }
            if(firmList==3){
                // The loss can be at a branch even when the chain is profitable.
                var troubled=new List<(int lot,int score,int weeks)>();
                for(int i=0;i<sim.BuildingCount;i++){
                    int lot=sim.BuildingId(i);
                    var r=sim.Report(lot);
                    if(Catalog.Business(r.Kind)&&r.Troubled)troubled.Add((lot,r.TradingScore,r.LossWeeks));
                }
                troubled.Sort((a,b)=>a.score!=b.score?a.score.CompareTo(b.score):
                    a.weeks!=b.weeks?b.weeks.CompareTo(a.weeks):a.lot.CompareTo(b.lot));
                foreach(var entry in troubled){
                    var r=sim.Report(entry.lot);
                    Add(entry.lot,r.TradingState,Money(r.Capital),r.CashRisk?Rose:Gold);
                    if(firmLines.Count==FirmsListed)break;
                }
                return;
            }
            var firms=sim.Firms();
            if(firmList==2)firms.RemoveAll(f=>f.Growth<=0);
            long Rank(FirmRow f)=>firmList switch{0=>f.Staff,1=>f.Profit,2=>f.Growth,_=>-f.Profit};
            firms.Sort((a,b)=>Rank(a)!=Rank(b)?Rank(b).CompareTo(Rank(a)):a.Lot.CompareTo(b.Lot));
            for(int i=0;i<firms.Count&&i<FirmsListed;i++){
                var f=firms[i];
                Add(f.Lot,f.Sites>1?f.Sites+" addresses":null,firmList==0?f.Staff+(f.Staff==1?" job":" jobs"):firmList==2?"+"+f.Growth+"%":Money((int)Clamp(f.Profit,-2e9f,2e9f)),
                    firmList==0?White:f.Profit<0?Rose:Mint);
            }
        }

        void BusinessPanel(float x,float y){
            Card(R(x,y,351,580));
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            if(closureView.HasValue){ClosurePage(x+22,y,closureView.Value);return;}
            if(firmLot>=0){BusinessPage(x+22,y);return;}
            Txt(R(x+22,y+13,265,37),"Businesses",18,White,true);
            x+=22;y+=63;
            for(int i=0;i<FirmLists.Length;i++)
                if(Button(R(x+i%3*103,y+i/3*38,100,33),FirmLists[i],firmList==i)&&firmList!=i){firmList=i;firmPage=0;}
            ReadFirms();
            y+=84;
            Txt(R(x,y,306,22),firmList switch{0=>"By people employed",1=>"Profit last month",2=>"Sales against the month before",
                3=>"At-risk addresses   ·   cash remaining",4=>"Opened in the last 90 days",_=>"The premises are to let or have a new firm"},13,Muted);
            y+=27;
            if(firmLines.Count==0)Txt(R(x,y+90,306,30),firmList==3?"No business is in trouble":"None yet",14,Muted,false,1);
            int pages=Max(1,(firmLines.Count+FirmRows-1)/FirmRows);
            firmPage=Clamp(firmPage,0,pages-1);
            for(int k=0;k<FirmRows&&firmPage*FirmRows+k<firmLines.Count;k++){
                var f=firmLines[firmPage*FirmRows+k];
                var r=R(x-6,y+k*45,318,43);
                ListRow(r);
                Txt(R(x+2,y+k*45+2,218,21),f.name,Fit(f.name,218,14),White,true);
                Txt(R(x+2,y+k*45+22,218,18),f.about,Fit(f.about,218,12),Muted);
                Txt(R(x+216,y+k*45+2,90,39),f.value,Fit(f.value,90,14),f.tint,true,2);
                if(Action(r,"Visit "+f.name)){
                    if(firmList==5)closureView=f.closure;
                    else if(Catalog.Business(sim.Report(f.lot).Kind)){
                        ShowBusiness(f.lot);
                        if(firmList==3&&firmLot==f.lot)StartReview();
                    }else InspectLot(f.lot);
                    GoToLot(f.lot);return;
                }
            }
            y+=FirmRows*45+7;
            if(pages>1){
                if(Button(R(x,y,92,30),"‹  Back")&&firmPage>0)firmPage--;
                Txt(R(x+96,y,114,30),firmPage+1+" / "+pages,13,Muted,false,1);
                if(Button(R(x+214,y,92,30),"Next  ›")&&firmPage<pages-1)firmPage++;
            }
        }

        void ReadBusiness(int lot){
            if(firmPageCity==sim&&firmPageLot==lot&&firmPageRevision==sim.Revision)return;
            firmPageCity=sim;firmPageLot=lot;firmPageRevision=sim.Revision;
            var r=sim.Report(lot);
            firmCard=sim.Business(lot);
            firmPlace=PlaceOf(lot);firmOwner=FirmNames.Owner(r.Brand);
            firmFormer=r.Former==0?null:FirmNames.Name(lot,tiles[lot],r.Former);
            sim.Rivals(lot,firmRivals);sim.Branches(lot,firmSites);
        }
        static string FirmNote(FirmEvent what,int size)=>what switch{
            FirmEvent.Opened=>"Opened here",FirmEvent.OpenedBranch=>"Opened another branch",FirmEvent.ClosedBranch=>"Closed its weakest branch",
            FirmEvent.Failed=>"Failed with "+size+(size==1?" job":" jobs"),FirmEvent.GaveUp=>"Closed, lost to rivals",FirmEvent.Raised=>"Raised pay "+size+"%",
            FirmEvent.Lowered or FirmEvent.Eased=>"Lowered pay "+size+"%",FirmEvent.Trimmed=>"Closed "+size+(size==1?" post":" posts"),
            FirmEvent.Paused=>"Paused recruitment for "+size+(size==1?" post":" posts"),
            FirmEvent.Reopened=>"Reopened "+size+(size==1?" post":" posts"),_=>""};
        static string StateName(FirmState s)=>s switch{FirmState.New=>"New",FirmState.Growing=>"Gaining customers",FirmState.Struggling=>"In trouble",FirmState.ToLet=>"To let",_=>"Steady"};
        static Color StateTint(FirmState s)=>s switch{FirmState.Struggling or FirmState.ToLet=>Rose,FirmState.Steady=>Pearl,_=>Mint};
        // The share now, and where it stood one or two months ago.
        static string ShareText(in Operations r)=>OfOrders(r.Share)+(r.ShareBefore==0?"":", was "+OfOrders(r.ShareBefore));
        static Color ShareTint(in Operations r)=>r.ShareBefore==0||OfOrders(r.Share)==OfOrders(r.ShareBefore)?White:r.Share>r.ShareBefore?Mint:Rose;

        void BusinessPage(float x,float y){
            var r=sim.Report(firmLot);
            if(!Catalog.Business(r.Kind)){firmLot=-1;return;}
            ReadBusiness(firmLot);
            if(tradeDetail){
                if(!r.Bankrupt&&reviewIdentity.Same(EmployerClose.At(firmLot,tiles[firmLot],r))){
                    TradeReview(x,y,r);return;
                }
                tradeDetail=false;
                if(!r.Bankrupt){firmLot=-1;Notify("Tenant changed. Choose the new firm.");return;}
            }
            var f=firmCard;float bottom=y+530;
            Txt(R(x,y+13,270,37),f.State==FirmState.ToLet?"Premises to let":f.Name,Fit(f.Name,270,18),White,true);
            y+=56;
            void Pair(string label,string value,Color? tint=null){
                Txt(R(x,y,150,25),label,14,Muted);
                Txt(R(x+110,y,196,25),value,Fit(value,196,14),tint??White,true,2);
                y+=26;
            }
            void Head(string title){Fill(R(x,y+5,306,1),Line);Txt(R(x,y+10,306,23),title,13,Gold,true);y+=34;}
            if(f.State==FirmState.ToLet){
                Txt(R(x,y,306,24),firmPlace,14,Pearl);y+=30;
                Pair("Last tenant",f.Name);
                Pair("Trade",f.Trade);
                Pair("Closed","Day "+r.FailedDay);
                Pair("Jobs lost",r.LastLayoffs.ToString());
                Pair("Failures here",r.Failures.ToString(),r.FailedAgain?Rose:White);
                bool refused=tiles[firmLot].declineCause==Viability.NoTenant;
                Head(r.Lease!=0?"Taken":refused?"No tenant yet":"Next tenant");
                if(r.Lease!=0)Pair("Branch of",sim.Business(r.Lease-1).Name,Mint);
                Pair("Next viewing","Day "+r.ClosedUntil,Mint);
                Txt(R(x,y+3,306,24),refused?r.ViewingNote:"Subject to a successful viewing",13,Muted);
                y+=30;
                foreach(var prior in wallet.ClosedFirms??System.Array.Empty<ClosedFirm>()){
                    if(prior.Lot!=firmLot||prior.Day!=r.FailedDay)continue;
                    if(HudLink(R(x,y,306,28),"Former staff and recovery  ›",Mint))closureView=prior;
                    y+=30;break;
                }
            }else{
                Txt(R(x,y,190,24),f.Trade,14,Pearl);
                Txt(R(x+150,y,156,24),StateName(f.State),14,StateTint(f.State),true,2);y+=25;
                if(HudLink(R(x,y,306,26),r.TradingState+"   ·   Review costs and pay  ›",r.Troubled?Gold:Mint)){
                    StartReview();return;
                }
                y+=26;
                Pair("Owner",firmOwner);
                Pair("Here since",f.Age<0?"Before records":"Day "+r.Opened+"   ·   "+f.Age+(f.Age==1?" day":" days"));
                Pair("Team",r.Crew.Hired+" / "+r.Crew.Positions,r.Crew.Vacancies*5>r.Crew.Positions?Gold:White);
                Pair("Cash",Money(r.Capital),r.Capital<0?Rose:White);
                Pair("Rent",r.Rent==0?"—":Money(r.Rent*30)+" a month");
                Pair("Sales last month",r.LastMonth.Days==0?"—":Money((int)Min(r.LastMonth.Revenue,int.MaxValue)));
                Pair("Profit last month",r.LastMonth.Days==0?"—":Money((int)Clamp(r.LastMonth.Profit,-2e9f,2e9f)),r.LastMonth.Profit<0?Rose:Mint);
                Head(firmPlace+"   ·   "+(r.Kind==Kind.Shops?"shoppers":r.Kind==Kind.Offices?"clients":"factory orders"));
                Pair("Its share",ShareText(r),ShareTint(r));
                if(firmRivals.Count==0){Txt(R(x,y,306,25),"No rival in the neighborhood",14,Muted);y+=26;}
                foreach(int id in firmRivals){
                    var rival=sim.Report(id);
                    var row=R(x-6,y,318,25);
                    ListRow(row);
                    string name=FirmNames.Name(id,tiles[id],rival.Brand);
                    Txt(R(x,y,170,25),name,Fit(name,170,14),White);
                    string share=ShareText(rival);
                    Txt(R(x+160,y,146,25),share,Fit(share,146,13),ShareTint(rival),false,2);
                    if(Action(row,"Visit "+name)){ShowBusiness(id);GoToLot(id);return;}
                    y+=26;
                }
            }
            if(firmSites.Count>1){
                Fill(R(x,y+5,306,1),Line);y+=10;
                Txt(R(x,y,190,30),firmSites.Count+" addresses"+(r.Branch?"   ·   a branch":"   ·   the first"),14,White);
                if(Button(R(x+214,y,92,28),"Next  ›")){
                    int next=firmSites[(firmSites.IndexOf(firmLot)+1)%firmSites.Count];
                    ShowBusiness(next);GoToLot(next);return;
                }
                y+=30;
            }
            Head(firmFormer==null||f.State==FirmState.ToLet?"History":"History   ·   formerly "+firmFormer);
            for(int i=0;i<8&&y+20<bottom;i++){
                var note=r.Recall(i);
                if(note.day==0&&note.what==FirmEvent.None)break;
                Txt(R(x,y,66,20),"Day "+note.day,12,Muted);
                Txt(R(x+70,y,236,20),note.what==FirmEvent.Opened&&r.Branch?"Opened as a branch":FirmNote(note.what,note.size),13,Pearl);
                y+=20;
            }
            if(Button(R(x,bottom+5,98,36),"All firms")){firmLot=-1;return;}
            if(Button(R(x+104,bottom+5,98,36),"Building")){InspectLot(firmLot);return;}
            if(PrimaryButton(R(x+208,bottom+5,98,36),"Books")){int id=firmLot;InspectLot(id);OpenReports();}
        }
    }
}
