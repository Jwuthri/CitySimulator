using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        const int RowsPerPage = 5;
        readonly List<int> building = new List<int>(), waiting = new List<int>();
        int projectRevision = -1, projectPage, watchLot = -1;
        bool showWaiting;
        List<int> VisibleProjects => showWaiting ? waiting : building;

        void IndexProjects()
        {
            if (projectRevision == sim.Revision) return;
            sim.ReadProjects(building, waiting);
            problemsDirty = true;
            projectRevision = sim.Revision;
        }
        void OpenProjects()
        {
            doorDay=0;listingOrder=0;streetFocus=false;
            if(wallet.rows!=null){
                int changed=System.Array.FindIndex(wallet.rows,r=>!string.IsNullOrEmpty(r.stageNotice)&&HasStage(r));
                if(changed>=0)blockPage=changed;
            }
            IndexProjects();
            watchLot = -1;
            projectPage = 0;
            showWaiting = building.Count == 0 && waiting.Count > 0;
            Open(Panel.Projects);
        }
        bool permitCard;
        void Watch(int id,bool focusSite=true)
        {
            permitCard=false;
            if (panel != Panel.Projects) OpenProjects();
            revisionId=-1;
            choiceLot=-1;
            watchLot = id;
            showWaiting = Catalog.ForSale(tiles[id]);
            if (!focusSite) return;
            GoToLot(id, 99);
            goalAngle = -24;
            goalTilt = 32;
        }
        void BackToProjects()
        {
            IndexProjects();
            if (watchLot >= 0 && tiles[watchLot].build > 0) showWaiting = false;
            if (VisibleProjects.Count == 0) showWaiting = !showWaiting;
            int at = VisibleProjects.IndexOf(watchLot);
            if (at >= 0) projectPage = at / RowsPerPage;
            watchLot = -1;
        }
        void SingleDay()
        {
            // Advance the real city with its normal daily rules. Time stays paused.
            SetSpeed(0);
            AdvanceCityDay();
        }
        void ProjectButton()
        {
            IndexProjects();
            ProblemPins();
            float x = 22, y = panel==Panel.Layers?Max(660,H-201):H-201;
            if(ChooseType && tool!=12){x=264;y=H-134;}
            var r = R(x,y,176,44);
            if(ChooseType||panel==Panel.Layers)Card(r,13);
            bool active = panel == Panel.Projects;
            SelectionMark(R(x+4,y+4,168,36),active);
            Icon(35,x+24,y+22,19,Muted);
            Txt(R(x+41,y,67,45),"Projects",14,active?Mint:White,true);
            int count = building.Count + waiting.Count;
            string badge = count == 0 ? "J" : count>999 ? "999+" : count.ToString();
            if(count>0)Fill(R(x+129,y+10,39,25),Gold,5);
            Txt(R(x+129,y+10,39,25),badge,12,count==0?Muted:Ink,true,1);
            if (Action(r,$"{building.Count} building   /   {waiting.Count} waiting     [J]")) OpenProjects();
        }
        static string Location(int id) => $"{id%N+1} / {id/N+1}";
        static bool NeedsStreet(Tile t) => t.kind==Kind.Homes && t.build>0 && !t.connected;
        static string DaysLeft(int n) => n==1?"1 day left":$"{n} days left";
        static string ProjectName(Tile t)
        {
            string type = t.design==0 ? Names[(int)t.kind] : Catalog.Choice(t.kind,t.design);
            if (!Zoned(t.kind)) return type;
            return type+"   ·   "+Catalog.AllowedTiers(t)+(t.kind==Kind.Homes&&t.rules.bands==0?" income":"");
        }
        static string MarketLine(Kind kind,int need,int available)=>
            $"Needs {need} {(kind==Kind.Homes?"residents":"jobs")} · market fits {available}";
        string Issue(Permit permit,int demand,int id)
        {
            switch(permit)
            {
                case Permit.Road: return "No street access";
                case Permit.Power: return "Needs more power";
                case Permit.Water: return "Needs more water";
                case Permit.Both: return "Needs power and water";
                case Permit.Demand: return $"Local demand is {demand}%";
                case Permit.Size: return MarketLine(tiles[id].kind,CitySim.OpeningSize(tiles[id]),sim.Openings(id));
                case Permit.Staff: return "Too few workers in reach";
                case Permit.Customers: return "Too few customers in reach";
                case Permit.Costs: case Permit.Credit: return sim.BidDetails(id,tiles[id],tiles[id].group,demand).line;
                case Permit.Failures: return "Two businesses failed here this year";

                case Permit.Review: return tiles[id].age<0?"Plans rejected   ·   "+DaysLeft(CitySim.ReviewDays-tiles[id].age):"Newly zoned";
                default: return sim.LastBid(id)??$"Eligible to bid   ·   {demand}% demand";
            }
        }
        string Advice(int id,Permit cause,int demand)=>cause==Permit.Costs||cause==Permit.Credit?
            sim.BidDetails(id,tiles[id],tiles[id].group,demand).hint:Remedy(cause,tiles[id].kind);
        static string Remedy(Permit p,Kind k)
        {
            switch(p)
            {
                case Permit.Road: return k==Kind.Homes?"Build a street along the edge of the site.":"Build a street within two lots.";
                case Permit.Power: return "Add power on this street network.";
                case Permit.Water: return "Add water on this street network.";
                case Permit.Both: return "Connect both utilities to these streets.";
                case Permit.Demand: return k==Kind.Homes?"Add jobs nearby or reduce taxes.":"Add nearby homes or reduce taxes.";
                case Permit.Size: return "Lower minimum floors or split the lot.";
                case Permit.Staff: return "Add homes nearby or a faster way to get here.";
                case Permit.Customers: return "Add homes nearby. Other shops serve these residents.";
                case Permit.Costs: return k==Kind.Homes?"Check demand, aid and affordable share.":"Needs more workers and customers nearby.";
                case Permit.Failures: return "Wait a year or zone it for another use.";
                case Permit.Credit: return "Banks lend again as their borrowers repay.";
                case Permit.Review: return "Builders can apply once the wait ends.";
                default: return "Bids compete for crews and credit.";
            }
        }
        void PermitSummary(int id){
            var t=tiles[id];
            var box=AddressRect(0,id);box.height=273;
            AddressAnchor(box,id,Gold);LotCard(box);
            float x=box.x+15,y=box.y+12;
            var permit=sim.WaitingOn(id,out int local);
            Txt(R(x,y,251,25),Names[(int)t.kind]+"   /   "+Location(id),17,White,true);
            if(Sym(R(x+268,y,32,32),24,"Close")){Close();return;}
            if(LatestTitle(id,out int page,out int index,out var stamp)){
                if(LotTab(R(x,y+28,299,24),stamp+"   ·   History ›")){TitleHistory(page,index);return;}
            }else Txt(R(x,y+26,300,21),"FOR SALE   ·   DAY "+wallet.Day,12,Gold,true);
            Txt(R(x,y+55,300,23),"Can it open?",13,Mint,true);
            Txt(R(x,y+77,302,25),Issue(permit,local,id),14,White,true);
            Txt(R(x,y+101,302,24),Advice(id,permit,local),12,Pearl);
            Fill(R(x,y+133,301,1),Line);
            Txt(R(x,y+139,300,23),"Who would move in?",13,Mint,true);
            Txt(R(x,y+161,300,25),Catalog.AllowedTiers(t)+"   ·   "+local+"% local demand",14,White,true);
            Txt(R(x,y+186,300,21),MarketLine(t.kind,CitySim.OpeningSize(t),sim.Openings(id)),13,Pearl);
            if(Button(R(x,y+216,98,34),"Locate"))GoToLot(id,99);
            if(Button(R(x+103,y+216,94,34),"Details"))permitCard=false;
            if(PrimaryButton(R(x+202,y+216,100,34),"Revise")){permitCard=false;Revise(id);}
        }
        void ProjectSheet(float x,float y)
        {
            IndexProjects();
            if (watchLot>=0 && (int)tiles[watchLot].kind<2) BackToProjects();
            if(permitCard&&watchLot>=0&&Catalog.ForSale(tiles[watchLot])&&revisionId<0){
                PermitSummary(watchLot);return;
            }
            if(watchLot>=0){
                var pos=Footprint.At(watchLot,tiles[watchLot]).Center+Vector3.up*(view.heights[watchLot]+1.4f);
                var pixel=cam.WorldToScreenPoint(pos);
                float px=pixel.x/scale, py=H-pixel.y/scale;
                if(pixel.z>0&&px>25&&px<x-20&&py>130&&py<H-104){
                    Fill(R(px-13,py-28,26,26),Ink,13);
                    Icon(37,px,py-14,20,tiles[watchLot].build>0?Gold:Mint);
                }
            }
            if(streetFocus&&revisionId<0&&wallet.rows!=null&&(uint)blockPage<wallet.rows.Length&&wallet.rows[blockPage].lots.Length>0){
                watchLot=-1;StreetCard();return;
            }
            if(watchLot<0)BlockSheet();
            if(watchLot>=0 && revisionId==watchLot){RevisionSheet(x,y);return;}
            Card(R(x,y,351,566));
            Icon(35,x+32,y+32,24,Gold);
            Txt(R(x+54,y+14,232,36),watchLot<0?"Construction":Catalog.ForSale(tiles[watchLot])?"For sale":"Site progress",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=76;
            if (watchLot>=0){
                int id=watchLot;
                if(Catalog.ForSale(tiles[id])){
                    if(Button(R(x+132,y-61,135,34),choiceLot==id?"‹  Progress":"Compare uses"))choiceLot=choiceLot==id?-1:id;
                    if(choiceLot==id){
                        ParcelBook.For(tiles).sites.TryGetValue(id,out var shape);
                        Txt(R(x,y,303,32),ProjectName(tiles[id])+"   ·   "+Location(id),16,White,true);
                        CompareUses(x,y+45,id,tiles[id],shape,false);
                        Txt(R(x,y+326,305,26),"Choose a use to review the change.",14,Pearl);
                        return;
                    }
                }
                ProjectDetail(x,y);return;
            }

            if(Button(R(x,y,149,35),$"Building  {building.Count:N0}",!showWaiting)){showWaiting=false;projectPage=0;}
            if(Button(R(x+158,y,149,35),$"Waiting  {waiting.Count:N0}",showWaiting)){showWaiting=true;projectPage=0;}
            var list=VisibleProjects;
            int last=Max(0,(list.Count-1)/RowsPerPage);
            projectPage=Clamp(projectPage,0,last);
            y+=48;
            if(list.Count==0){
                Icon(35,x+153,y+58,56,Gold);
                Txt(R(x,y+108,307,28),showWaiting?"No vacant zones":"No active sites",18,White,true,1);
                Txt(R(x,y+144,307,24),showWaiting?"New zones wait here until work starts.":"Try a building before you place it.",14,Muted,false,1);
                if(PrimaryButton(R(x+28,y+199,251,40),"Preview a home")){
                    PickTool(2);
                    ToggleStudy();
                }
                if(Button(R(x+28,y+250,251,40),"Open building tools")) PickTool(2);
            }
            for(int j=0;j<RowsPerPage;j++)
            {
                int offset=projectPage*RowsPerPage+j;
                if(offset>=list.Count)break;
                int id=list[offset];
                var t=tiles[id];
                float top=y+j*67;
                Rect row=R(x-5,top,317,61);
                ListRow(row);
                Icon(ToolIcon((int)t.kind),x+18,top+27,21,Palette((int)t.kind));
                Txt(R(x+39,top+5,189,22),ProjectName(t),13,White,true);
                Txt(R(x+224,top+5,76,22),Location(id),12,Muted,false,2);
                if(showWaiting){
                    var cause=sim.WaitingOn(id,out int demand);
                    Txt(R(x+39,top+28,260,24),Issue(cause,demand,id),13,cause==Permit.Ready?Mint:Gold,true);
                }else{
                    Txt(R(x+39,top+26,150,20),Catalog.Phase(t),12,Muted);
                    Txt(R(x+188,top+26,112,20),NeedsStreet(t)?"No street access":DaysLeft(t.build),12,Gold,true,2);
                    Fill(R(x+39,top+49,261,4),Line,2);
                    Fill(R(x+39,top+49,Max(3,2.61f*Catalog.Progress(t)),4),Gold,2);
                }
                if(Action(row)){Watch(id);return;}
            }
            y+=339;
            if(last>0){
                if(Button(R(x,y,77,32),"Prev"))projectPage=Max(0,projectPage-1);
                Txt(R(x+80,y,146,32),$"{projectPage+1} / {last+1}",14,Muted,true,1);
                if(Button(R(x+229,y,78,32),"Next"))projectPage=Min(last,projectPage+1);
            }else if(list.Count!=0)Txt(R(x,y,307,32),"Select a site to follow it on the map.",13,Muted,false,1);
            DayButtons(x,y+46);
        }

        void DayButtons(float x,float y)
        {
            if(Button(R(x,y,149,38),"Step one day"))SingleDay();
            if(HudLink(R(x+158,y,149,38),rate==0?"Resume":"Pause",Mint))SetSpeed(rate==0?resume:0);
        }
        void ProjectDetail(float x,float y)
        {
            int id=watchLot;
            var t=tiles[id];
            if(Button(R(x,y,142,33),"All projects")){BackToProjects();return;}
            if(Button(R(x+152,y,155,33),"Find lot "+Location(id)))Watch(id);
            y+=45;
            Icon(ToolIcon((int)t.kind),x+13,y+17,23,Palette((int)t.kind));
            Txt(R(x+35,y,273,34),ProjectName(t),17,White,true);
            bool planned=Catalog.ForSale(t);
            int stage=planned?-1:Catalog.Stage(t);
            Color color=stage==4?Mint:Gold;
            if(planned){
                var permit=sim.WaitingOn(id,out int demand);
                Txt(R(x,y+36,307,24),Issue(permit,demand,id),15,permit==Permit.Ready?Mint:Gold,true);
                Txt(R(x,y+61,307,24),Advice(id,permit,demand),13,White);
            }else{
                int progress=Catalog.Progress(t);
                Txt(R(x,y+38,210,24),Catalog.Phase(t),14,color,true);
                Txt(R(x+206,y+38,101,24),progress+"%",15,color,true,2);
                Fill(R(x,y+71,307,7),Soft,4);
                if(progress>0)Fill(R(x,y+71,3.07f*progress,7),color,4);
            }
            y+=96;
            for(int j=0;j<5;j++){
                float cy=y+14+j*31;
                if(j<4)Fill(R(x+7,cy,2,31),j<stage?Mint:Line);
                Fill(R(x+2,cy-6,12,12),j==stage?color:j<stage?Mint:Soft,6);
                if(j==stage)Fill(R(x+5,cy-3,6,6),Ink,3);
                Txt(R(x+26,cy-13,159,26),Catalog.Phase(t,j),14,j==stage?color:j<stage?White:Muted,j==stage);
                Txt(R(x+189,cy-13,118,26),j<stage?"Done":j==stage?stage==4?"Open":NeedsStreet(t)?"Paused":"In progress":"",13,j==stage?color:Muted,true,2);
            }
            y+=166;
            Fill(R(x,y,307,1),Line);y+=12;
            string a,b;
            if(planned){
                var state=sim.WaitingOn(id,out int local);
                a=state==Permit.Size?$"{local}% demand · shared across projects":
                    state==Permit.Ready||state==Permit.Review?MarketLine(t.kind,CitySim.OpeningSize(t),sim.Openings(id)):"Waiting for development";
                b=Catalog.Duration(t)+" days to build once work starts.";
            }else if(NeedsStreet(t)){
                a="Construction paused";
                b=t.parcel.Active?"Restore the frontage road.":Remedy(Permit.Road,t.kind);
            }else if(t.build>0){
                int d=wallet.Day+t.build;
                a=$"{DaysLeft(t.build)}   ·   Due {1+d%30} {Months[d/30%12]} {2026+d/360}";
                b="Step one day to advance the whole city.";
            }else{
                a="Construction complete";
                b=!t.connected?Remedy(Permit.Road,t.kind):Zoned(t.kind)?$"{t.people} / {Catalog.Capacity(t)} "+(t.kind==Kind.Homes?"residents":"jobs filled"):"Inspect the lot for service details.";
            }
            Txt(R(x,y,307,24),a,14,color,true);
            if(LatestTitle(id,out int historyPage,out int titleIndex,out var stamp)){
                if(LotTab(R(x,y+25,307,28),stamp+"   ·   History ›")){TitleHistory(historyPage,titleIndex);return;}
            }else Txt(R(x,y+25,307,24),b,13,Muted);
            bool copy=Zoned(t.kind)||Catalog.Civic(t);
            if(Button(R(x,y+61,copy?149:307,34),"Inspect lot")){
                Open(Panel.Inspect);selected=id;Preview();return;
            }
            if(planned){
                ParcelBook.For(tiles).sites.TryGetValue(id,out var site);
                Tile offer=t;
                bool resize=sim.WaitingOn(id,out _)==Permit.Size&&SmallerPlan(id,t,site,sim.Openings(id),out offer,out _);
                if(PrimaryButton(R(x+158,y+61,149,34),resize?"Try smaller":"Revise plan")){
                    Revise(id);
                    if(resize)revisionRules=offer.rules;
                    return;
                }
            }
            if(planned&&wallet.rows!=null){
                int page=System.Array.FindIndex(wallet.rows,r=>{
                    int k=System.Array.IndexOf(r.lots,id);return k>=0&&r.fees[k]!=-1&&r.Use(k)==t.kind;
                });
                if(page>=0&&LotTab(R(x+189,y-127,118,33),"Street")){
                    blockTitle=System.Array.IndexOf(wallet.rows[page].lots,id);
                    ReviewStreet(page);return;
                }
            }
            if(planned && LotTab(R(x+189,y-92,118,33),"Copy lot")){CopyLot(t);return;}
            if(!planned && sim.Book.PlanAt(-1L-id)>=0){
                if(PrimaryButton(R(x+158,y+61,149,34),"Review plans")){OpenPlan(-1L-id);return;}
            }
            else if(!planned && copy && Button(R(x+158,y+61,149,34),"Copy lot")){CopyLot(t);return;}
            DayButtons(x,y+114);
        }
    }
}
