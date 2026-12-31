using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        readonly List<(int id,Tile plan)> changesToReview=new();
        readonly HashSet<int> keepListing=new();
        readonly Dictionary<int,Kind> listingUses=new();
        readonly Dictionary<int,string> listingErrors=new();
        void ChooseListing(BlockSale row,int id,Kind use){
            keepListing.Remove(id);
            if(use==tiles[id].kind){listingUses.Remove(id);keepListing.Add(id);}
            else listingUses[id]=use;
            PriceListings(row);
        }
        int listingOrder,listingRevision,listingBill;

        void ReviewStreet(int page){
            blockPage=page;streetFocus=true;choiceLot=watchLot=-1;
            SetSpeed(0);keepListing.Clear();listingUses.Clear();PriceListings(wallet.rows[page]);
        }
        void PriceListings(BlockSale row){
            listingOrder=row.number;listingRevision=sim.Revision;listingBill=0;
            changesToReview.Clear();listingErrors.Clear();
            SmallerListings(row,-1,changesToReview,keepListing);
            foreach(var (id,plan) in changesToReview)listingBill+=RevisionCost(tiles[id],plan);
        }
        bool ApplyListings(BlockSale row){
            if(listingOrder!=row.number||changesToReview.Count==0){Notify("No revisions selected");return false;}
            if(wallet.rows==null||(uint)blockPage>=wallet.rows.Length||wallet.rows[blockPage].number!=listingOrder)return false;
            row=wallet.rows[blockPage];
            var fresh=new List<(int id,Tile plan)>();
            SmallerListings(row,-1,fresh,keepListing);
            if(sim.Revision!=listingRevision||fresh.Count!=changesToReview.Count||!fresh.TrueForAll(p=>changesToReview.Contains(p))){
                PriceListings(row);Notify("Street changed · check the new quote");return false;
            }
            var edit=new Edit{rescueDay=wallet.Day};
            foreach(var (id,plan) in fresh){
                var t=tiles[id];
                if(!Catalog.ForSale(t)||t.build!=0||t.level!=0||t.lotParent!=0)return false;
                if(t.kind!=plan.kind&&sim.RecentFailure(id,out var past))(edit.failedBids??=new()).Add(past);
                edit.price+=RevisionCost(t,plan);
                edit.ids.Add(id);edit.before.Add(t);
            }
            if(edit.price!=listingBill||edit.price>wallet.Money){Notify("Check the total and available cash");return false;}
            foreach(var (id,plan) in fresh)tiles[id]=plan;
            wallet.Money-=edit.price;Record(edit);ApplyEdit(edit);PlayBuild();listingOrder=0;return true;
        }
        void ListingCard(BlockSale row){
            var ids=new List<int>();int n=row.lots.Length;
            for(int i=0;i<n;i++){
                int id=row.lots[i];
                if((uint)id>=Count||row.fees[i]==-1||tiles[id].kind!=row.Use(i)||!Catalog.ForSale(tiles[id]))continue;
                ids.Add(i);
                var center=tiles[id].parcel.Active?tiles[id].parcel.Center:Footprint.At(id,tiles[id]).Center;
                var p=Project(center);if(p.x<380||p.x>W-24||p.y<102||p.y>H-104)continue;
                var badge=R(p.x-16,p.y-16,32,32);
                Fill(badge,i==blockTitle?White:changesToReview.Exists(k=>k.id==id)?Mint:Gold,16);
                Txt(badge,(i+1).ToString(),14,Ink,true,1);
                if(Action(badge,"Review listing"))blockTitle=i;
            }
            float x=37,y=108;
            Card(R(x-15,y-14,338,461));
            if(Button(R(x,y,138,32),"‹  Keep listings")||ids.Count==0){listingOrder=0;return;}
            Txt(R(x+144,y,165,32),ids.Count+" waiting",16,White,true,2);
            int step=TitleKey();
            if(Button(R(x,y+46,42,32),"‹"))step=-1;
            if(Button(R(x+264,y+46,42,32),"›"))step=1;
            blockTitle=ids[(Mathf.Max(0,ids.IndexOf(blockTitle))+ids.Count+step)%ids.Count];
            int selectedId=row.lots[blockTitle];var old=tiles[selectedId];
            Txt(R(x+46,y+46,214,32),$"Lot {blockTitle+1}   ·   {Location(selectedId)}",16,White,true,1);
            var offer=changesToReview.Find(c=>c.id==selectedId).plan;bool fit=offer.rules.Planned;
            var cause=sim.WaitingOn(selectedId,out int demand);
            bool size=cause==Permit.Size;
            Txt(R(x,y+88,308,24),Issue(cause,demand,selectedId),14,Pearl);
            Txt(R(x,y+116,308,24),listingErrors.TryGetValue(selectedId,out var error)?error:fit?$"{Names[(int)offer.kind]} · {offer.rules.minFloors} fl · {CitySim.OpeningSize(offer)} places · {Money(RevisionCost(old,offer))}":
                !size?Advice(selectedId,cause,demand):keepListing.Contains(selectedId)?"Keeping this listing":"No smaller fit in this market",13,Mint,true);
            if(!size){
                if(Button(R(x,y+153,148,34),"Find entrance"))GoToLot(selectedId,136);
                if(Button(R(x+155,y+153,151,34),"View evidence")){
                    listingOrder=0;streetFocus=false;Watch(selectedId);return;
                }
            }else{
            if(Button(R(x,y+153,148,34),keepListing.Contains(selectedId)?"Reconsider":"Leave as is")){
                listingUses.Remove(selectedId);if(!keepListing.Add(selectedId))keepListing.Remove(selectedId);
                PriceListings(row);
            }
            if(Button(R(x+155,y+153,151,34),"Review split")){
                listingOrder=0;Revise(selectedId);division=50;return;
            }
            }
            Txt(R(x,y+203,307,25),"Revisions   ·   "+changesToReview.Count+" selected",16,White,true);
            Txt(R(x,y+233,307,26),sim.Revision!=listingRevision?"Street changed · refresh first":displaced>0?$"{displaced} other bids would lose room":"No other bids displaced",13,Pearl);
            if(sim.Revision==listingRevision&&changesToReview.Count==0){
                if(Button(R(x,y+275,307,36),"Keep current plans"))listingOrder=0;
            }else if(Button(R(x,y+275,307,36),sim.Revision!=listingRevision?"Refresh quote":"Apply selected   ·   "+Money(listingBill))){
                if(sim.Revision!=listingRevision)PriceListings(row);else ApplyListings(row);
            }
            string footer="Splits require separate approval.";
            if(fit){
                ParcelBook.For(tiles).sites.TryGetValue(selectedId,out var parcel);
                var access=SurveyAccessForRow(selectedId,offer,sim.Frontage(selectedId),parcel?.fit.yaw??view.LotFacing(selectedId,offer),parcel);
                footer=$"{(access.fromStreet!=null?"Door linked":"No walk")} · {access.usable} bays · Review {Mathf.Max(0,CitySim.ReviewDays-offer.age)}d";
            }else if(!size)footer=Catalog.AllowedTiers(old)+$" · {demand}% local demand";
            Txt(R(x,y+320,307,22),footer,13,Muted);
            string note=cause==Permit.Costs||cause==Permit.Credit?sim.BidDetails(selectedId,old,old.group,demand).inputs:
                listingErrors.Count>0?$"{listingErrors.Count} refused · kept unchanged":"Keep or change use · split separately";
            Txt(R(x,y+352,307,24),note,13,Pearl);
            for(int i=0;i<streetUses.Length;i++){
                var use=streetUses[i];
                if(Button(R(x+i*78,y+386,74,34),use==old.kind?"Keep":use==Kind.Industry?"Industry":Names[(int)use]))
                    ChooseListing(row,selectedId,use);
            }
        }
    }
}
