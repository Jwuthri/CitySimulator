using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    // An unpurchased plan is never registered in the parcel book. Keep
    // optional details normally written into the city's sparse site tables.
    [Serializable] public sealed class DeferredTitle {
        public int id;
        public bool grid,painted;
        [SerializeField] internal CurveParcel shape;
        public Tile plan;
        public byte finish,facade;
        public Unity.Mathematics.uint4x4 planting,species;
    }
    public sealed partial class Mayor {
        int resumedFrom,conflictIndex;
        readonly List<string> stageConflicts=new();
        DeferredTitle[] DeferredLots(){
            var list=new List<DeferredTitle>();
            if(resumedFrom>0)list.AddRange(heldConflicts);
            if(skipped.Count==0&&list.Count==0)return null;
            foreach(var (p,box,t,at) in skipped){
                int id=p?.address??box.Address;
                list.Insert(Math.Min(at,list.Count),new DeferredTitle{
                    id=id,grid=p==null,shape=p,plan=t,finish=t.finish,facade=t.facade,
                    painted=drawnSites.Contains(id),planting=t.wings.site.planting,species=t.wings.site.species
                });
            }
            list.Sort((a,b)=>a.id.CompareTo(b.id));
            return list.ToArray();
        }
        bool HasStage(BlockSale row)=>row.deferred?.Length>0&&!Array.Exists(wallet.rows,b=>b.parentBlock==row.number&&!b.replacement);
        void DismissOffers(int page){
            var rows=(BlockSale[])wallet.rows.Clone();
            rows[page].stageNotice=null;rows[page].changedOffers=null;wallet.rows=rows;
        }
        // Preserve the observed cause per title. Old saves have no baseline,
        // so their first observation never generates an alert.
        bool ReadOffers(ref BlockSale row){
            var entries=row.deferred;
            var next=new int[entries.Length];
            var order=new List<int>();
            for(int i=0;i<entries.Length;i++){
                var d=entries[i];
                if((uint)d.id>=Count||tiles[d.id].kind!=Kind.Empty||
                   (d.grid?CheckSite(Footprint.At(d.id,d.plan))!=null:
                    d.shape==null||Curves.Restore(d.shape,tiles,d.plan.wings) is not CurveParcel shape||
                    tiles[shape.street].kind!=Kind.Road||ParcelConflict(tiles,ParcelBook.For(tiles),shape)!=null)){
                    next[i]=-1;continue;
                }
                order.Add(i);
            }
            order.Sort((a,b)=>DraftRank(entries[a].plan,entries[a].id).CompareTo(DraftRank(entries[b].plan,entries[b].id)));
            drafts.Clear();
            foreach(int i in order){
                var d=entries[i];
                next[i]=(int)DraftPermit(d.plan,Footprint.At(d.id,d.plan),out _,out _,out _);
            }
            return ObserveOffers(ref row,next);
        }
        bool ObserveOffers(ref BlockSale row,int[] next){
            var entries=row.deferred;var prior=row.lastOffers;
            row.lastOffers=next;
            if(prior==null||prior.Length!=entries.Length)return false;
            string message=null;int count=0;List<int> changes=null;
            for(int i=0;i<next.Length;i++){
                if(prior[i]==next[i])continue;
                bool recovery=next[i]>=0&&Eligible((Permit)next[i])&&(prior[i]<0||!Eligible((Permit)prior[i]));
                if(!recovery&&next[i]>=0&&prior[i]>=0)continue;
                string old=prior[i]<0?"Land":Short((Permit)prior[i]);
                string current=next[i]<0?"Land changed":Short((Permit)next[i]);
                (changes??=new()).Add(entries[i].id);
                message??=$"{old} → {current}"+(next[i]<0?"":" · "+Money(Catalog.Price(entries[i].plan)));
                count++;
            }
            if(message==null){
                for(int i=0;i<next.Length;i++)if(prior[i]!=next[i]){row.stageNotice=null;row.changedOffers=null;break;}
                return false;
            }
            row.changedOffers=changes.ToArray();
            row.stageNotice=message+(count>1?$"  +{count-1}":"")+"  ›";return true;
        }
        void CheckDeferred(){
            if(wallet.rows==null||!Array.Exists(wallet.rows,HasStage))return;
            var rows=(BlockSale[])wallet.rows.Clone();
            for(int i=0;i<rows.Length;i++)if(HasStage(rows[i])&&ReadOffers(ref rows[i]))
                Notify($"Projects · Block {rows[i].number}   {rows[i].stageNotice}");
            wallet.rows=rows;
        }
        readonly List<DeferredTitle> heldConflicts=new();
        readonly HashSet<int> changedDrafts=new();
        bool ResumeStage(BlockSale row){
            if(!HasStage(row))return false;
            var lots=new List<CurveParcel>();var boxes=new List<Footprint>();var plans=new List<Tile>();var kept=new List<DeferredTitle>();
            stageConflicts.Clear();conflictIndex=0;
            heldConflicts.Clear();changedDrafts.Clear();
            if(row.changedOffers!=null)changedDrafts.UnionWith(row.changedOffers);
            foreach(var entry in row.deferred){
                int id=entry.id;
                if((uint)id>=Count||tiles[id].kind!=Kind.Empty){stageConflicts.Add((id>=0&&id<Count?Location(id):"Missing")+" · Occupied");continue;}
                Tile t=entry.plan;t.finish=entry.finish;t.facade=entry.facade;
                t.wings.site.planting=entry.planting;t.wings.site.species=entry.species;
                if(entry.grid){
                    var box=Footprint.At(id,t);
                    string issue=CheckSite(box);
                    if(issue!=null){stageConflicts.Add(Location(id)+" · "+issue);continue;}
                    boxes.Add(box);
                }else{
                    var p=Curves.Restore(entry.shape,tiles,t.wings);
                    if(p==null){stageConflicts.Add(Location(id)+" · Frontage changed");continue;}
                    string issue=ParcelConflict(tiles,ParcelBook.For(tiles),p);
                    if(lots.Exists(q=>p.Overlaps(q)))issue="Draft boundaries overlap";
                    if(issue!=null){stageConflicts.Add(Location(id)+" · "+issue);continue;}
                    t.parcel=p.fit;lots.Add(p);
                }
                plans.Add(t);kept.Add(entry);
            }
            foreach(var d in row.deferred)if(!kept.Contains(d))heldConflicts.Add(d);
            string blocked=stageConflicts.Count>0?stageConflicts[0]:null;
            if(plans.Count==0){Notify("Draft kept  ·  "+blocked);return false;}
            PickTool((int)plans[0].kind);
            gridReview=lots.Count==0;reviewFollow=followRoad=!gridReview;
            heldFace=null;paintLots=reviewFill=false;rowLots=holdNextRow=true;
            rowBase=plans[0];rowBase.parcel=default;
            resetSites.Clear();resetSites.AddRange(lots);resetBoxes.Clear();resetBoxes.AddRange(boxes);
            initialGaps.Clear();bendGaps.Clear();rowStop=null;
            reviewingRow=true;streetStudy=finishesOpen=choosingForm=false;
            ResetRow();frontageEdit=null;resumedFrom=row.number;
            for(int i=0;i<plans.Count;i++){
                reviewTiles[i]=plans[i];
                if(kept[i].painted)drawnSites.Add(RowId(i));
            }
            int first=-1;
            for(int j=0;j<kept.Count;j++)if(changedDrafts.Contains(kept[j].id)&&Eligible(QuotePermit(j))){first=j;break;}
            if(first<0)first=kept.FindIndex(d=>changedDrafts.Contains(d.id));
            if(first>=0)rowIndex=first;
            blockTab=12;ReviewQuote();initialBill=rowBill;initialCapacity=reviewCapacity;
            if(blocked!=null)Notify(blocked+"  ·  Reviewing "+kept.Count+" available lots");
            return true;
        }
        void OfferSheet(float x,float y){
            int ready=0,review=0,changed=0,subtotal=0;
            for(int i=0;i<reviewTiles.Count;i++){
                var p=QuotePermit(i);
                if(Eligible(p))subtotal+=Catalog.Price(reviewTiles[i]);
                if(p==Permit.Ready)ready++;
                if(p==Permit.Review)review++;
                if(changedDrafts.Contains(RowId(i)))changed++;
            }
            Txt(R(x,y,300,26),"Block "+resumedFrom+"   ·   Deferred land",17,TypeInk,true);
            Txt(R(x,y+30,300,23),$"{changed} changed   ·   {reviewTiles.Count-changed} unchanged   ·   {heldConflicts.Count} lost",13,SecondaryInk);
            Txt(R(x,y+55,300,24),$"{ready} eligible   ·   {review} review   ·   {reviewTiles.Count-ready-review} blocked",14,AccentInk,true);
            if(PlannerButton(R(x,y+89,44,31),"‹")){rowIndex=(rowIndex+reviewTiles.Count-1)%reviewTiles.Count;ReviewQuote();}
            if(PlannerButton(R(x+256,y+89,44,31),"›")){rowIndex=(rowIndex+1)%reviewTiles.Count;ReviewQuote();}
            Txt(R(x+45,y+89,210,31),$"Lot {rowIndex+1}   ·   "+Short(QuotePermit(rowIndex)),14,TypeInk,true,1);
            Txt(R(x,y+127,300,24),heldConflicts.Count>0?stageConflicts[conflictIndex]:marketLine,13,SecondaryInk);
            if(PlannerButton(R(x,y+163,300,34),"Only this lot   ·   "+Money(Catalog.Price(reviewTiles[rowIndex]))))FirstStage(true);
            if(PlannerButton(R(x,y+204,300,34),"Eligible + review   ·   "+Money(subtotal)))FirstStage();
            if(PlannerButton(R(x,y+245,300,34),"All available   ·   "+Money(rowBill)))blockTab=6;
            Txt(R(x,y+294,300,55),"Choose a set to review its final quote.\nOther addresses stay unreserved.",13,SecondaryInk);
        }
        void LowerStage(){
            var t=reviewTiles[rowIndex];
            if(t.rules.minFloors<=Math.Max(1,(int)t.district.min)||FixedTitle(rowIndex)){Notify("Keep painted, pinned and minimum floors");return;}
            RememberStreet();t.rules.minFloors--;
            FitFloors(ref t,t.rules.minFloors);reviewTiles[rowIndex]=t;ReviewQuote();
            if(rowError!=null){undoStreet();Notify("This shape needs its existing floors");}
        }
        // Replaying an alternative must not consume the player's undo action.
        Action originalMix,otherMix;
        string mixReceipt;
        bool alternative;
        int mixRevision;
        readonly string[] mixLines=new string[2];
        Action SaveMix(){
            var restore=StreetSnapshot();
            return ()=>{restore();ReviewQuote();};
        }
        string MixStamp(){
            var value=new System.Text.StringBuilder(rowError);
            value.Append('|').Append(PlannedRate).Append('|').Append(PlannedPayment).Append('|').Append(works.crew)
                .Append('|').Append(orderQuote.crewCost).Append('|').Append(orderQuote.pickups);
            foreach(var c in orderQuote.candidates)value.Append('|').Append(c.Id).Append('/').Append(c.Work);
            value.Append('|').Append(rowBill).Append('|').Append(reviewDoors).Append('|').Append(usableBays);
            for(int i=0;i<reviewTiles.Count;i++)value.Append('|').Append(RowId(i)).Append('=').Append((int)QuotePermit(i));
            if(works.active){
                var o=orderQuote;
                value.Append('|').Append(o.price).Append('|').Append(o.monthly).Append('|').Append(o.extraStaff)
                    .Append('|').Append(o.rounds[0]).Append('|').Append(o.rounds[1]).Append('|').Append(o.rounds[2])
                    .Append('|').Append(pAfter).Append('|').Append(wAfter);
                foreach(var site in o.services)value.Append('|').Append(site.id).Append('/').Append(site.model.jobs)
                    .Append('/').Append(site.model.parcel.street).Append('/').Append(site.model.serviceCut)
                    .Append('/').Append(site.model.wings.Key);
                foreach(var cell in o.alignment)value.Append('|').Append(cell);
            }
            return value.ToString();
        }
        string MixLine(){
            int ready=0,pending=0,homes=0,jobs=0;
            string reason=null;
            for(int i=0;i<reviewTiles.Count;i++){
                var plan=reviewTiles[i];plan.level=1;
                if(plan.kind==Kind.Homes)homes+=Catalog.Capacity(plan);
                jobs+=Catalog.JobCapacity(plan);
                var p=QuotePermit(i);
                if(p==Permit.Ready)ready++;else if(p==Permit.Review)pending++;else reason??=Short(p);
            }
            int blocked=reviewTiles.Count-ready-pending;
            return $"{ready} eligible   {pending} review   {blocked} blocked   {skipped.Count} later\n"+
                $"{homes} residents   {jobs} jobs   ·   {Money(EstimateStage(0).capital)}\n"+
                (rowError??($"{reviewDoors} doors   {usableBays} bays   ·   "+(reason??"Clear")));
        }
        readonly Dictionary<int,(Kind use,int floors)> mixBase=new();
        void ShowMixChanges(float right){
            if(Event.current.type!=EventType.Repaint)return;
            foreach(var pair in mixBase){
                int id=pair.Key,i=0;
                while(i<reviewTiles.Count&&RowId(i)!=id)i++;
                bool later=i==reviewTiles.Count;
                if(later||pair.Value==(reviewTiles[i].kind,(int)reviewTiles[i].rules.minFloors))continue;
                var target=reviewSites[i];
                var at=Project(target?.fit.Center??Pos(id%N,id/N));
                if(at.x<49||at.x>right-52||at.y<102||at.y>H-115)continue;
                var tag=R(at.x-44,at.y-14,88,27);
                if(PlanObstructed(tag))continue;
                Fill(tag,Gold,7);
                Txt(tag,pair.Value.use!=reviewTiles[i].kind?Names[(int)reviewTiles[i].kind]:reviewTiles[i].rules.minFloors+" floors",13,Ink,true,1);
            }
        }
        void BeginMix(){
            if(originalMix!=null){RefreshMix();return;}
            mixBase.Clear();
            for(int i=0;i<reviewTiles.Count;i++)mixBase[RowId(i)]=(reviewTiles[i].kind,reviewTiles[i].rules.minFloors);
            originalMix=otherMix=SaveMix();alternative=true;RefreshMix();
        }
        void RefreshMix(){
            blockTab=9;
            if(alternative)otherMix=SaveMix();else originalMix=SaveMix();
            // Replay both queues with fresh funds and applicant competition.
            for(int i=0;i<2;i++){
                bool useB=(i==1)==alternative;
                (useB?otherMix:originalMix)();
                mixLines[useB?1:0]=MixLine();
            }
            mixRevision=sim.Revision;mixReceipt=MixStamp();
        }
        void SwitchMix(){
            if(alternative)otherMix=SaveMix();else originalMix=SaveMix();
            undoStreet=null;
            alternative=!alternative;(alternative?otherMix:originalMix)();RefreshMix();
        }
        void MixSheet(float x,float y){
            if(mixRevision!=sim.Revision)RefreshMix();
            for(int i=0;i<2;i++){
                float top=y+98*i;
                bool active=alternative==(i==1);
                if(PlannerButton(R(x,top,300,28),i==0?"A   ·   Original":"B   ·   Alternative",active)&&!active){SwitchMix();return;}
                Txt(R(x+4,top+29,296,66),mixLines[i],13,active?AccentInk:TypeInk);
            }
            if(PlannerButton(R(x,y+200,42,30),"‹")){rowIndex=(rowIndex+reviewTiles.Count-1)%reviewTiles.Count;ReviewQuote();}
            if(PlannerButton(R(x+258,y+200,42,30),"›")){rowIndex=(rowIndex+1)%reviewTiles.Count;ReviewQuote();}
            Txt(R(x+45,y+200,210,30),$"Lot {rowIndex+1}  ·  {reviewTiles[rowIndex].kind}  ·  {QuotePermit(rowIndex)}",13,TypeInk,true,1);
            if(alternative){
                for(int i=0;i<streetUses.Length;i++){
                    var use=streetUses[i];
                    if(PlannerButton(R(x+i*75,y+236,73,31),Names[(int)use],reviewTiles[rowIndex].kind==use)){
                        ChangeDraftUse(use);RefreshMix();return;
                    }
                }
                if(PlannerButton(R(x,y+272,97,30),"Lower")){LowerStage();RefreshMix();return;}
                if(PlannerButton(R(x+101,y+272,97,30),"Defer")){SkipLot();RefreshMix();return;}
                if(PlannerButton(R(x+202,y+272,98,30),"Reset B")){undoStreet=null;originalMix();RefreshMix();return;}
            }else Txt(R(x,y+240,300,40),"Select B to change this plan.",14,SecondaryInk);
            if(alternative&&PlannerButton(R(x,y+354,146,29),"Edit works")){blockTab=4;return;}
            if(alternative&&PlannerButton(R(x+152,y+354,148,29),"Draw service")){StartBlockSite();return;}
            if(PlannerButton(R(x,y+315,82,33),"Stage"))blockTab=6;
            if(PlannerButton(R(x+86,y+315,105,33),"Balance"))blockTab=13;
            if(PlannerButton(R(x+195,y+315,105,33),"School costs")){QuoteSchool();blockTab=10;}
        }
        void BidSheet(float x,float y){
            var p=QuotePermit(rowIndex);var t=reviewTiles[rowIndex];
            bool home=t.kind==Kind.Homes;
            Txt(R(x,y,300,26),"Lot "+(rowIndex+1)+"   ·   "+Short(p),17,TypeInk,true);
            Txt(R(x,y+36,300,24),rowStatus,13,TypeInk);
            Txt(R(x,y+64,300,28),marketLine,14,AccentInk,true);
            if(home&&sim.BidFrozen(RowId(rowIndex))&&p==Permit.Costs)
                Txt(R(x,y+110,300,54),"Grants cannot clear this hold.\nDefer this address or review another use.",14,TypeInk);
            else if(!IncludesWorks&&home&&p==Permit.Costs){
                Txt(R(x,y+105,300,23),"At current demand   ·   grant test",14,TypeInk,true);
                Txt(R(x,y+130,300,26),sim.HousingBidTest(RowId(rowIndex),t,DraftGroup(t,RowId(rowIndex)),bidDemand),14,AccentInk,true);
                Txt(R(x,y+165,300,44),"Fewer floors alone keep the same ratio.\nHousing policy affects the whole city.",13,SecondaryInk);
            }else Txt(R(x,y+110,300,66),Remedy(p,t.kind),14,TypeInk);
            Txt(R(x,y+220,300,55),home?"Initial bid only. Permit levies and reserved\nhomes are checked again at filing.":"A bid still needs a place in the local queue.",13,SecondaryInk);
            if(PlannerButton(R(x,y+282,145,32),"Compare uses"))blockTab=7;
            if(PlannerButton(R(x+151,y+282,149,32),"Defer lot")){SkipLot();blockTab=6;}
            if(PlannerButton(R(x,y+320,300,32),"Keep draft unchanged"))blockTab=6;
        }
        void OpenStage(){
            zoneAdvanced=true;blockTab=6;works.pick=0;foldBlock=false;ReviewQuote();
        }
        void StageSheet(float x,float y){
            int count=reviewSites.Count;
            Txt(R(x,y,300,24),resumedFrom==0?"Build in stages":"Continuing block "+resumedFrom,17,TypeInk,true);
            var prior=RecentFrontage();
            int later=0;foreach(var d in skipped)later+=Catalog.Price(d.plan);
            int paid=resumedFrom>0?Summarize(resumedFrom).paid:frontageEdit?.price??0;
            int ready=0,review=0;
            for(int i=0;i<count;i++){
                if(QuotePermit(i)==Permit.Ready)ready++;
                if(QuotePermit(i)==Permit.Review)review++;
            }
            Txt(R(x,y+30,300,24),$"{ready} eligible  ·  {review} in review  ·  {count-ready-review} blocked",14,AccentInk,true);
            Txt(R(x,y+56,300,24),$"{skipped.Count} deferred  {Money(later)}   ·   Paid {Money(paid)}",13,TypeInk);
            Txt(R(x,y+83,300,24),$"Walk {Money(crossing?.Price??0)}   ·   Works {Money(works.active?orderQuote.price:0)}",14,TypeInk,true);
            if(PlannerButton(R(x,y+116,48,33),"‹")){rowIndex=(rowIndex+count-1)%count;ReviewQuote();}
            if(PlannerButton(R(x+252,y+116,48,33),"›")){rowIndex=(rowIndex+1)%count;ReviewQuote();}
            Txt(R(x+48,y+116,204,33),$"{rowIndex+1}  {Names[(int)reviewTiles[rowIndex].kind]}  ·  {QuotePermit(rowIndex)}",14,TypeInk,true,1);
            var t=reviewTiles[rowIndex];
            Txt(R(x,y+154,300,24),!IncludesWorks&&(QuotePermit(rowIndex)==Permit.Costs||QuotePermit(rowIndex)==Permit.Credit)?rowStatus:rowDetail,13,TypeInk);
            Txt(R(x,y+181,300,24),!IncludesWorks&&(QuotePermit(rowIndex)==Permit.Costs||QuotePermit(rowIndex)==Permit.Credit)?marketLine:$"{Catalog.AllowedTiers(t)} · {CitySim.OpeningSize(t)} need / {selectedRoom} open",14,TypeInk);
            if(PlannerButton(R(x,y+213,148,33),"Defer lot"))SkipLot();
            var status=QuotePermit(rowIndex);
            if(PlannerButton(R(x+153,y+213,147,33),status==Permit.Size?"Try smaller":Eligible(status)?"Lower minimum":"Check bid")){
                if(status==Permit.Size)blockTab=8;else if(Eligible(status))LowerStage();else blockTab=11;
            }
            if(PlannerButton(R(x,y+251,112,33),"Stage options"))blockTab=8;
            if(PlannerButton(R(x+117,y+251,112,33),"Two plans")){BeginMix();return;}
            if(PlannerButton(R(x+234,y+251,66,33),"Undo")&&undoStreet!=null)undoStreet();
            if(PlannerButton(R(x,y+291,146,33),"Compare uses"))blockTab=7;
            if(PlannerButton(R(x+153,y+291,147,33),streetStudy?(showFuture?"Painted plan":"Full build-out"):"First openings")){
                if(streetStudy&&!showFuture)showFuture=true;
                else{streetStudy=!streetStudy;showFuture=false;}
                ReviewQuote();
            }
            if(resumedFrom!=0&&stageConflicts.Count>0){
                if(PlannerButton(R(x,y+330,300,30),$"{conflictIndex+1}/{stageConflicts.Count} blocked · {stageConflicts[conflictIndex]}  ›"))
                    conflictIndex=(conflictIndex+1)%stageConflicts.Count;
            }else if(prior!=null){
                if(PlannerButton(R(x,y+330,300,30),frontageEdit==prior?"Detach paid frontage":"Link paid frontage   "+Money(prior.price)))frontageEdit=frontageEdit==prior?null:prior;
            }else Txt(R(x,y+330,300,23),"Deferred lots stay unreserved until bought.",13,SecondaryInk);
        }
    }
}
