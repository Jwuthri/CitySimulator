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
        // Size-blocked titles consumed no openings in the daily allocation.
        // Share what remains across smaller alternatives in address order.
        (int total,int fit,Tile plan) SmallerListings(BlockSale row,int selectedId,List<(int id,Tile plan)> batch=null,HashSet<int> exclude=null){
            int total=0,fit=0;Tile plan=default;
            var left=new Dictionary<int,ZoneDemand>();
            var ids=(int[])row.lots.Clone();System.Array.Sort(ids);
            foreach(int id in ids){
                if((uint)id>=Count||!Catalog.ForSale(tiles[id])||tiles[id].kind!=row.Use(System.Array.IndexOf(row.lots,id))||
                    row.fees[System.Array.IndexOf(row.lots,id)]==-1||sim.WaitingOn(id,out _)!=Permit.Size)continue;
                total++;
                var t=tiles[id];
                if(exclude?.Contains(id)==true||!CanEdit(id)||!t.rules.Planned||t.district.historic||t.mapped||t.build>0)continue;
                ParcelBook.For(tiles).sites.TryGetValue(id,out var p);
                if(!left.TryGetValue(t.group,out var pool))pool=sim.RemainingDemand(t.group);
                var probe=pool;int room=probe.Reserve(t,id,false);
                if(!SmallerPlan(id,t,p,room,out var next,out _))continue;
                pool.Reserve(next,id,false);
                left[t.group]=pool;fit++;batch?.Add((id,next));
                if(id==selectedId)plan=next;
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
            var offer=vacant?SmallerListings(row,id):default;
            string status=t.build>0?"Building   ·   "+DaysLeft(t.build):vacant?sim.WaitingOn(id,out _)==Permit.Size?"For sale   ·   Too large":"For sale   ·   "+Short(sim.WaitingOn(id,out _)):
                StreetOccupancy(t);
            Txt(R(x,y+88,305,26),status,16,Mint,true);
            Txt(R(x,y+116,307,26),offer.total>0?$"Smaller plans fit {offer.fit} of {offer.total}"+(offer.total==1?" lot":" lots"):vacant?Remedy(sim.WaitingOn(id,out _),t.kind):Location(id),13,Pearl);
            if(Button(R(x,y+152,117,34),"Find door"))GoToLot(id,142);
            if(Button(R(x+125,y+152,180,34),offer.plan.rules.Planned?"Review smaller":vacant?"Revise listing":"Inspect lot")){
                if(vacant){Revise(id);if(offer.plan.rules.Planned)revisionRules=offer.plan.rules;}
                else{Open(Panel.Inspect);selected=id;Preview();}
            }
            if(vacant){
                if(Button(R(x,y+193,305,31),"Review waiting lots"))ReviewStreet(blockPage);
            }else Txt(R(x,y+193,304,22),"[  ]   Previous / next lot",13,Muted);
        }
        void ShowAllStages(){
            var outlines=new HashSet<int>();
            if(!showFuture)for(int i=0;i<reviewTiles.Count;i++)
                if(!Eligible(QuotePermit(i)))outlines.Add(RowId(i));
            var plans=new List<Tile>(reviewTiles);
            var all=new List<CurveParcel>(reviewSites);
            var plots=new List<Footprint>(reviewBoxes);
            var ids=new List<int>(gridOwners);
            foreach(var hole in skipped){
                if(!showFuture)outlines.Add(hole.site?.address??hole.box.Address);
                plans.Add(hole.plan);
                if(gridReview){plots.Add(hole.box);ids.Add(hole.box.Address);}
                else all.Add(hole.site);
            }
            view.ShowPlan(default,plans[0],pinInk,row:gridReview?ids:null,plots:gridReview?plots:null,
                parcels:gridReview?null:all,models:plans,buildings:true,outlines:outlines);
        }
    }
}
