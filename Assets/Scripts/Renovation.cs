using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim {
        internal bool HoldsHomes(int id,Tile plan){
            if(plan.kind!=Kind.Homes)return true;
            int slots=HousingJob.UnitSize(id,plan);
            int units=(Catalog.Capacity(plan)+slots-1)/slots;
            var q=Property(id);
            for(int j=0;j<q.Households;j++){
                var h=Account(q.Start+j);
                if(!h.Homeless&&h.Unit+h.ExtraUnits>units)return false;
            }
            return true;
        }
    }
    public sealed partial class Mayor
    {
        Footprint draft;
        byte draftLayout,draftTurns;
        bool improve,grow,originalView;
        Kind renovationUse;
        static Tile RestorePlan(Tile live,Tile old){
            live.wings=old.wings;live.turns=old.turns;live.layout=old.layout;
            live.shellSetback=old.shellSetback;live.keepFront=old.keepFront;live.retainShell=old.retainShell;live.shellPlate=old.shellPlate;live.garageArea=old.garageArea;
            live.level=old.level;live.quality=old.quality;
            live.west=old.west;live.south=old.south;live.lotWidth=old.lotWidth;live.lotDepth=old.lotDepth;
            return live;
        }
        string SpaceIssue(int id,Tile t){
            if(t.kind==Kind.Homes&&t.people>Catalog.Capacity(t))return "Add space for "+t.people+" residents";
            if(Catalog.FilledJobs(t)>Catalog.JobCapacity(t))return "Add space for "+Catalog.FilledJobs(t)+" workers";
            if(!sim.HoldsHomes(id,t))return "Keep all occupied flats and extensions";
            return null;
        }
        bool Editing=>panel==Panel.Renovate && selected>=0;
        bool CanEdit(int i)=>i>=0 && tiles[i].kind>=Kind.Homes && !Bay.Protected(i) && view?.fair.Has(i)!=true;

        void OpenDesigner(bool paint){
            BeginRenovation();
            if(Editing)StartDesigner(paint);
        }
        bool DesignButton(Rect box,string label,string hint){
            Fill(box,box.Contains(mouseUI)?Selected:Soft,7);
            Txt(box,label,13,White,true,1);
            return Action(box,hint);
        }
        bool DesignActions(float x,float y,Tile t,bool copy=false){
            float w=copy?77:98;
            if(DesignButton(R(x,y,w,37),t.mapped?"Redevelop":"Lot options","Change the footprint, layout or upgrades")){
                BeginRenovation();return true;
            }
            if(DesignButton(R(x+w+5,y,w,37),"Edit wings","Move and resize buildings or change floors")){
                OpenDesigner(false);return true;
            }
            float left=2*w+10;
            if(DesignButton(R(x+left,y,(copy?236:306)-left,37),"Paint site","Paint buildings, parking, grass, paving and trees")){
                OpenDesigner(true);return true;
            }
            if(copy&&DesignButton(R(x+241,y,65,37),"Copy lot","Place another lot with these settings")){
                CopyLot(t);return true;
            }
            return false;
        }
        void BeginRenovation(){
            if(tiles[selected].condition.daysLeft>0){Notify("Wait for repairs to finish");return;}
            if(tiles[selected].district.historic){Notify("Remove historic protection first");return;}
            if(tiles[selected].garden!=0){Notify("Use the park designer to edit this site");return;}
            if(!CanEdit(selected))return;
            noticeEnd=0;parkingReturn=null;originalView=false;
            var t=tiles[selected];
            ExitDetail();panel=Panel.Renovate;
            renovationUse=t.kind;keepShell=t.retainShell;
            draft=Footprint.At(selected,t);
            draftLayout=t.layout;draftTurns=t.turns;draftWings=t.wings;
            designMode=false;dragPart=Grip.None;
            improve=grow=false;
            Cancel();
        }
        Footprint Expansion(){
            return !DesignTile.parcel.Active&&anchor>=0 && hover>=0?draft.Include(anchor).Include(hover):draft;
        }
        static int UpgradeCost(Tile next)=>Max(150,Catalog.Price(next)/3)*next.quality;
        // Always start with the live building. The city can keep running while
        // the player is comparing designs, with no rollback of residents or age.
        Tile Proposal(Footprint site,out int cost,out string error){
            if(Placing){
                var next=site.SizeTile(placement,selected);
                next.wings=draftWings;next.turns=draftTurns;
                if(paintingRow)next.retainShell=keepShell;
                if(pendingParcel!=null)next=pendingParcel.Measure(next);
                cost=Catalog.Price(next);
                error=pendingParcel==null?CheckSite(site):ParcelConflict(tiles,ParcelBook.For(tiles),pendingParcel);
                if(pendingParcel!=null&&(draftTurns!=0||tiles[selected].kind!=Kind.Empty||
                    !(pendingParcel.a==pendingParcel.b?StraightRoad(pendingParcel.street):
                    tiles[pendingParcel.street].kind==Kind.Road&&pendingParcel.Parent(tiles[pendingParcel.street]))))error="Check the entrance and street frontage";
                if(!next.wings.Valid() || !next.rules.Allows(next.wings))error="Check wing sizes and floors";
                if(pendingParcel!=null&&!pendingParcel.FitsPlan(next.wings))error="Keep the plan inside and the front door clear";
                if(error==null&&pendingParcel!=null&&Catalog.ServiceSite(next.kind)&&!PaintingSite&&DraftAccess().fromStreet==null)
                    error="Clear a path from the street to the service entrance";
                if(error==null&&next.district.Active&&pendingParcel!=null)
                    error=PolicyIssue(selected,pendingParcel,next,pendingParcel.street,pendingParcel.fit.yaw);
                if(paintingRow&&keepShell&&pendingParcel.Envelope(next)==null)error="Reset surface or choose Redesign";
                error??=YardIssue(next,pendingParcel,false);
                if(cost>wallet.Money)error="Insufficient funds";
                if(next.wings.HandDrawn&&next.wings.site.Units==0)error="Draw a building to keep";
                return next;
            }
            var old=tiles[selected];
            var t=old;
            cost=0;
            if(renovationUse!=Kind.Empty&&(old.kind!=renovationUse||old.district.historic||old.condition.daysLeft>0||!CanEdit(selected))){
                error="Site changed · reopen the lot";return old;
            }
            if(old.parcel.Active&&(site.Area!=1||site.Address!=selected||draftTurns!=0)){
                error="Keep the lot boundary and street entrance";return old;
            }
            error=CheckSite(site,selected);
            if(error!=null)return old;
            t=site.SizeTile(t,selected);
            t.layout=draftLayout;t.turns=draftTurns;t.wings=draftWings;
            t.mapped=false;
            if(!t.wings.Same(old.wings)&&old.parcel.Active){
                t.shellSetback=keepShell?old.ExistingSetback:(byte)0;
                t.keepFront=old.NaturalFront&&(keepShell||t.style.Key!=0);
                t.retainShell=keepShell;
                t=ParcelBook.For(tiles).sites[selected].Measure(t);
                if(keepShell){
                    var parcel=ParcelBook.For(tiles).sites[selected];
                    if(parcel.Envelope(t)==null)error="Choose redesign to change the walls";
                    else if(!PaintingSite&&new ParkingLot(selected,t,sim.Frontage(selected),t.parcel.yaw,parcel,entranceOnly:true).fromStreet==null)
                        error="Keep the entrance accessible";
                }
            }
            bool complete=t.build==0 && (!Zoned(t.kind) || t.level>0);
            if(complete && improve && t.quality<3)t.quality++;
            if(complete && grow && Zoned(t.kind) && t.level<t.rules.Levels){
                t.level++;t.age=0;
                if(t.rules.Planned)t.rules.SetHeight(ref t.wings,t.level);
            }
            if(t.rules.Planned && !t.wings.Custom)
                t.wings=t.rules.Layout(Zoned(t.kind)?t.rules.Floors(t.level):old.wings.Tallest,t.layout);
            if(old.parcel.Active&&!ParcelBook.For(tiles).sites[selected].FitsPlan(t.wings))error="Keep the plan inside and the front door clear";
            if(t.wings.HandDrawn&&t.wings.site.Units==0)error="Draw a building to keep";
            if(!t.rules.Allows(t.wings))error="Keep all wings within "+t.rules.minFloors+"–"+t.rules.maxFloors+" floors";
            int basis=Catalog.Price(t);
            cost=Max(0,basis-Catalog.Price(old));
            if(t.quality!=old.quality)cost+=UpgradeCost(t);
            if(t.level!=old.level)cost+=Max(180,basis/2)*t.level;
            // Landscaping alone should not bill the player for rebuilding wings.
            var original=old.wings;
            if(!original.site.planting.Equals(t.wings.site.planting)||!original.site.species.Equals(t.wings.site.species)){
                for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                    var plant=t.wings.site.At(x,z);
                    if(plant!=original.site.At(x,z)||original.site.Variety(x,z)!=t.wings.site.Variety(x,z))cost+=plant==PlantChoice.Tree?GardenPlan.Cost(GardenPlan.Tree):plant==PlantChoice.Shrub?2:1;
                }
                for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                    if(original.site[x,z]==SiteUse.Grass&&t.wings.site[x,z]==SiteUse.Grass)
                        original.site.PlantAt(x,z,t.wings.site.At(x,z),t.wings.site.Variety(x,z));
            }
            bool redesigned=!t.wings.Same(original);
            if(t.layout!=old.layout || t.turns!=old.turns || redesigned)cost+=Max(40,basis/10);
            if(redesigned && t.wings.Custom){
                int extra=Max(0,t.wings.Area(t)-WingPlan.From(old).Area(old));
                cost+=Max(20,t.wings.Count*25)+extra*(Zoned(t.kind)?1:2);
                if(t.wings.site.Active){
                    bool sideways=view.LotFacing(selected,t)%180!=0;
                    cost+=t.wings.site.WorkCost(t.wings,WingPlan.From(old),
                        t.SiteWidth(sideways?90:0),t.SiteDepth(sideways?90:0));
                }
            }
            error??=SpaceIssue(selected,t);
            if(error==null&&redesigned&&!PaintingSite&&(t.people>0||Catalog.FilledJobs(t)>0||ParkingRepair)){
                int front=sim.Frontage(selected);
                if(front<0||new ParkingLot(selected,t,front,view.LotFacing(selected,t),DraftParcel,entranceOnly:true).fromStreet==null)
                    error="Keep a walk from street to entrance";
            }
            if(old.mapped)cost+=basis;
            if(Catalog.Depot(t))error??=YardIssue(t,DraftParcel,true);
            if(redesigned&&t.district.Active&&error==null){
                ParcelBook.For(tiles).sites.TryGetValue(selected,out var parcel);
                error=PolicyIssue(selected,parcel,t,sim.Frontage(selected),view.LotFacing(selected,t));
            }
            if(cost>wallet.Money)error="Insufficient funds";
            return t;
        }
        void ShowExpansion(){
            if(Designing&&originalView&&!Placing){view.ClearDraft();return;}
            var site=Expansion();
            if(Placing){DisplayDesign();if(pendingParcel==null)Outline(site);return;}
            var plan=Proposal(site,out price,out problem);
            if(!Architecture.Outdoor(plan) && site.Fits && CheckSite(site,selected)==null)
                view.ShowDraft(selected,plan);
            else view.ClearDraft();
            if(plan.parcel.Active)return;
            if(problem==null && !Designing)ShowReach(site,plan);
            Outline(site);
            if(Designing)return;
            ShadeSite(site,problem==null?Solid(0x62efd3,150):Solid(0xff654c,159));
            ShadeSite(Footprint.At(selected,tiles[selected]),Solid(0x56e3df,69));
        }
        void ApplyRenovation(){
            var plan=Proposal(draft,out int cost,out string error);
            if(error!=null || cost==0){Notify(error??"Choose a change first");return;}
            bool parking=ParkingRepair;
            var prior=traffic.Parking.AtDoor(selected);
            panel=Panel.Inspect;
            ChargeSite(draft,selected,plan,cost,true);
            if(parking){
                parkingReturn=null;
                parkingFollow=(wallet,selected,wallet.Day,prior.visits,prior.missed,plan.kind);
                StreetCard(selected);addressTab=3;
            }
            Notify("Building updated    ·    "+(plan.parcel.Active?plan.LandSize:draft.Dimensions+" tiles"));
        }
        void RenovationSheet(float x,float y){
            if(!CanEdit(selected)){Close();return;}
            var old=tiles[selected];
            bool zone=Zoned(old.kind);
            var site=Expansion();
            var t=Proposal(site,out int cost,out string error);
            bool complete=t.build==0 && (!Zoned(t.kind) || t.level>0);
            Card(R(x,y,351,578));
            Icon(ToolIcon((int)t.kind),x+32,y+30,23,Palette((int)t.kind));
            Txt(R(x+54,y+11,241,36),old.mapped?"Redevelop lot":"Improve building",19,White,true);
            if(Sym(R(x+299,y+10,38,38),24,"Cancel changes")){DiscardRenovation();return;}
            x+=20;y+=59;
            Fill(R(x,y,311,193),Soft,13);
            if(Event.current.type==EventType.Repaint){
                var model=t;model.build=0;model.level=Max(1,model.level);
                var picture=cards.Study(model,0,StyleSeed(selected%N,selected/N),view.LotFacing(selected,t));
                GUI.DrawTexture(R(x+50,y+1,211,Architecture.Outdoor(t)?191:149),picture,ScaleMode.ScaleToFit,true);
            }
            if(!old.parcel.Active&&Sym(R(x+6,y+148,36,37),26,"Turn building left")){draftTurns=(byte)((draftTurns+3)%4);Preview();}
            if(!old.parcel.Active&&Sym(R(x+269,y+148,36,37),36,"Turn building right")){draftTurns=(byte)((draftTurns+1)%4);Preview();}
            if(!Architecture.Outdoor(t)){
                if(DesignButton(R(x+48,y+151,104,34),"Edit wings","Resize buildings and change floors")){StartDesigner(false);return;}
                if(DesignButton(R(x+158,y+151,105,34),"Paint site","Edit parking, surfaces and planting")){StartDesigner(true);return;}
            }
            y+=200;
            Txt(R(x,y,102,28),"Footprint",14,Muted,true);
            Txt(R(x+99,y,136,28),t.parcel.Active?t.LandSize:site.Dimensions+" tiles",15,Mint,true);
            if(Button(R(x+236,y,75,28),"Reset")){BeginRenovation();return;}
            y+=31;
            Txt(R(x,y,311,24),old.parcel.Active?"Fixed boundary   ·   Edit within this site.":draftWings.Custom?"Custom plan   ·   Drag on map to expand.":"Drag on the map to expand in any direction.",13,Muted);
            y+=31;
            bool outdoor=Architecture.Outdoor(t);
            for(int i=0;i<3;i++){
                string layout=outdoor?(i==0?"Central":i==1?"Side path":"Grove"):(i==0?"Block":i==1?"L-wing":"Courtyard");
                if(Button(R(x+i*106,y,99,34),layout,!draftWings.Custom && draftLayout==i)){draftWings=default;draftLayout=(byte)i;Preview();}
            }
            y+=46;
            void Option(Rect r,string title,ref bool active,bool enabled){
                if(!enabled){Fill(r,Soft,9);Txt(r,title,13,Muted,true,1);return;}
                if(Button(r,title,active)){
                    active=!active;
                    Preview();
                }
            }
            Option(R(x,y,zone?151:311,36),old.quality>=3?"Fully upgraded":"Upgrade  "+t.quality+" / 3",ref improve,complete && old.quality<3);
            if(zone)Option(R(x+160,y,151,36),old.level>=old.rules.Levels?"Max level":"Grow  ·  Lv "+t.level,ref grow,complete && old.level<old.rules.Levels);
            y+=41;
            string benefit=!complete?"Upgrades unlock on completion.":zone?"Each upgrade adds 5 value and 4 mood.":"Max monthly cost    $"+Catalog.FullUpkeep(old)+"  →  $"+Catalog.FullUpkeep(t);
            Txt(R(x,y,311,22),benefit,13,Muted);
            y+=31;
            Fill(R(x,y,311,1),Line);y+=8;
            Txt(R(x,y,83,22),"Current",13,Muted);
            Txt(R(x+75,y,236,22),Output(old),14,White,true,2);
            y+=24;
            Txt(R(x,y,83,22),"Planned",13,Muted);
            Txt(R(x+75,y,236,22),Output(t),14,Mint,true,2);
            y+=24;
            Txt(R(x,y,311,23),error??(old.mapped?"Replaces all mapped parts at this address.":cost>0?"Changes take effect immediately.":"Choose a layout, upgrade or expansion."),13,error!=null?Rose:old.mapped?Gold:Muted);
            y+=29;
            if(Button(R(x,y,89,38),"Back")){DiscardRenovation();return;}
            var apply=R(x+98,y,213,38);
            if(error==null && cost>0){
                if(PrimaryButton(apply,(old.mapped?"Replace":"Apply")+"   ·   $"+cost.ToString("N0")))ApplyRenovation();
            }else{
                Fill(apply,Soft,9);Txt(apply,cost>0?"Apply   ·   $"+cost.ToString("N0"):"Apply changes",14,Muted,true,1);
            }
        }
    }
}
