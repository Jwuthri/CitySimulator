using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        readonly List<(int id,Tile plan)> changesToReview=new();
        readonly HashSet<int> keepListing=new();
        int listingOrder,listingRevision,listingBill;

        void ReviewStreet(int page){
            blockPage=page;streetFocus=true;choiceLot=watchLot=-1;
            SetSpeed(0);keepListing.Clear();PriceListings(wallet.rows[page]);
        }
        void PriceListings(BlockSale row){
            listingOrder=row.number;listingRevision=sim.Revision;listingBill=0;
            changesToReview.Clear();
            SmallerListings(row,-1,changesToReview,keepListing);
            foreach(var (id,plan) in changesToReview)listingBill+=RevisionCost(tiles[id],plan);
        }
        bool ApplyListings(BlockSale row){
            if(listingOrder!=row.number||changesToReview.Count==0){Notify("No smaller plans selected");return false;}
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
            Card(R(x-15,y-14,338,374));
            if(Button(R(x,y,138,32),"‹  Keep listings")||ids.Count==0){listingOrder=0;return;}
            Txt(R(x+144,y,165,32),ids.Count+" waiting",16,White,true,2);
            int step=TitleKey();
            if(Button(R(x,y+46,42,32),"‹"))step=-1;
            if(Button(R(x+264,y+46,42,32),"›"))step=1;
            blockTitle=ids[(Mathf.Max(0,ids.IndexOf(blockTitle))+ids.Count+step)%ids.Count];
            int selectedId=row.lots[blockTitle];var old=tiles[selectedId];
            Txt(R(x+46,y+46,214,32),$"Lot {blockTitle+1}   ·   {Location(selectedId)}",16,White,true,1);
            var offer=changesToReview.Find(c=>c.id==selectedId).plan;bool fit=offer.rules.Planned;
            Txt(R(x,y+88,308,24),$"Keep   ·   {CitySim.OpeningSize(old)} needed / {sim.Openings(selectedId)} open",14,Pearl);
            Txt(R(x,y+116,308,24),fit?$"Try {offer.rules.minFloors} floors · {offer.rules.building}% · {CitySim.OpeningSize(offer)} places":keepListing.Contains(selectedId)?"Keeping this listing":"No smaller fit in remaining demand",14,Mint,true);
            if(Button(R(x,y+153,148,34),keepListing.Contains(selectedId)?"Reconsider":"Leave as is")){
                if(!keepListing.Add(selectedId))keepListing.Remove(selectedId);
                PriceListings(row);
            }
            if(Button(R(x+155,y+153,151,34),"Review split")){
                listingOrder=0;Revise(selectedId);division=50;return;
            }
            Txt(R(x,y+203,307,25),"Smaller plans   ·   "+changesToReview.Count+" selected",16,White,true);
            Txt(R(x,y+233,307,26),sim.Revision!=listingRevision?"Street changed · refresh first":"Other listings keep their plans",13,Pearl);
            if(Button(R(x,y+275,307,36),sim.Revision!=listingRevision?"Refresh quote":"Apply selected   ·   "+Money(listingBill))){
                if(sim.Revision!=listingRevision)PriceListings(row);else ApplyListings(row);
            }
            Txt(R(x,y+320,307,22),"Splits are reviewed separately.",13,Muted);
        }
    }
}
