using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        struct ZoneQuote
        {
            internal int sites,review,lo,hi,initial,limit,parking,area,storeJobs,street;
            internal Permit firstBlock;
        }
        ZoneQuote quote;

        void SurveyZoning(){
            quote=new ZoneQuote{lo=100,street=-1};
            if(!Zoned((Kind)tool)||hover<0||brush.Count==0||Editing)return;
            var plan=FollowRoad?FrontPlan():Choice();
            if((FollowRoad||singleBend||FreeLot)&&frontParcels.Count>0){
                foreach(var parcel in frontParcels)
                    QuoteSite(parcel.Plan(plan),new Footprint(parcel.address%N,parcel.address/N,1,1));
            }else if(SingleLot){
                if(previewLot.Fits)QuoteSite(plan,previewLot);
            }else foreach(int address in brush){
                var box=new Footprint(address%N-(plan.Width-1)/2,address/N-(plan.Depth-1)/2,plan.Width,plan.Depth);
                if(box.Fits)QuoteSite(plan,box);
            }
        }
        void QuoteSite(Tile t,Footprint box){
            int id=box.Address;
            var permit=sim.SurveyPermit(t,box,out int demand,out int street);
            quote.sites++;quote.lo=Min(quote.lo,demand);quote.hi=Max(quote.hi,demand);
            if(permit==Permit.Review)quote.review++;
            else if(quote.firstBlock==Permit.Ready)quote.firstBlock=permit;
            if(quote.street<0&&permit!=Permit.Road)quote.street=street;
            quote.area+=t.parcel.Active?t.parcel.area:box.Area*Size*Size;
            t.level=1;
            quote.initial+=Catalog.Capacity(t);
            if(Catalog.Mixed(t))quote.storeJobs+=Catalog.JobCapacity(t);
            if(t.wings.Custom){
                int yaw=t.parcel.Active?t.parcel.yaw:view.LotFacing(id,box.SizeTile(t,id));
                quote.parking+=ParkingRows.Count(t.wings.site,t.SiteWidth(yaw),t.SiteDepth(yaw));
            }
            t.level=t.rules.Levels;
            if(t.rules.Planned)t.rules.SetHeight(ref t.wings,t.level);
            quote.limit+=Catalog.Capacity(t);
            // Waiting lots are still legal purchases. Keep their cost and
            // distinguish them from an invalid, unpurchasable footprint.
            if(problem==null&&permit!=Permit.Review&&!t.parcel.Active)
                ShadeSite(box,Solid(0xffb846,102));
        }
        static string PermitHint(Permit state)=>state switch{
            Permit.Road=>"No street on this site",
            Permit.Both=>"Needs spare power and water",
            Permit.Power=>"Needs spare power",
            Permit.Water=>"Needs spare water",
            Permit.Demand=>"Local demand below "+CitySim.DemandFloor+"%",
            _=>CitySim.ReviewDays+"-day review before sale"
        };

        [System.Serializable] sealed class ZonePreset
        {
            public LotRules rules;
            public int width,depth,model,tier;
            public bool follow,row,paint;
        }
        readonly ZonePreset[] savedLayouts=new ZonePreset[Names.Length];
        void StoreLayout(){
            var size=Preferred(tool);
            var preset=new ZonePreset{rules=lotSettings[tool],width=size.x,depth=size.y,model=design[tool],
                tier=tier[tool],follow=FollowRoad,row=RowLots,paint=Painting};
            savedLayouts[tool]=preset;
            if(!diagnostic)PlayerPrefs.SetString("Planning.Layout."+tool,JsonUtility.ToJson(preset));
            Notify(Names[tool]+" layout saved");
        }
        void RestoreLayout(){
            var preset=savedLayouts[tool];
            if(preset==null&&!diagnostic){
                string json=PlayerPrefs.GetString("Planning.Layout."+tool);
                if(json.Length>0)try{preset=JsonUtility.FromJson<ZonePreset>(json);}
                catch(System.ArgumentException){preset=null;}
            }
            if(preset==null){Notify("Save a "+Names[tool].ToLowerInvariant()+" layout first");return;}
            var rule=preset.rules;
            if(preset.width<1||preset.width>Footprint.MaxSide||preset.depth<1||preset.depth>Footprint.MaxSide||
               preset.tier<0||preset.tier>3||preset.model<0||preset.model>Catalog.LastDesign((Kind)tool)||
               !Catalog.Offered((Kind)tool,preset.model)||rule.bands>7||
               rule.Planned&&(rule.minFloors<1||rule.maxFloors>BuildingWing.MaxFloors||rule.maxFloors<rule.minFloors||
               rule.building<15||rule.building>80||rule.building+rule.parking>90)){Notify("This layout needs to be saved again");return;}
            corners.Clear();freeShape=brushNext=false;copiedStyle=default;
            design[tool]=preset.model;tier[tool]=preset.tier;lotSettings[tool]=rule;
            preferredSize[tool]=new Vector2Int(preset.width,preset.depth);
            paintLots=preset.paint;rowLots=!paintLots&&preset.row;followRoad=rowLots&&preset.follow;
            Cancel();Notify(Names[tool]+" layout restored");
        }

        void ZoneSurveyCard(){
            float x=ShelfX,y=ShelfY-197;
            var q=quote;var c=Choice();
            int cityDemand=sim.Stats.Demand.For(c);
            LotCard(R(x,y,472,187));
            x+=16;y+=11;
            Txt(R(x,y,223,30),"Development outlook",17,White,true);
            if(LotTab(R(x+232,y,101,30),"Save layout",false,"Remember this zone's type, size, tiers and density"))StoreLayout();
            if(LotTab(R(x+339,y,101,30),"Use saved",false,"Recall the last layout for this use")){RestoreLayout();return;}
            bool active=hover>=0&&q.sites>0;
            string range=q.lo==q.hi?q.lo+"%":q.lo+"–"+q.hi+"%";
            void Meter(float left,string label,string value,int amount,Color tone){
                Txt(R(left,y+39,125,24),label,13,Pearl,true);
                Txt(R(left+112,y+38,98,25),value,16,tone,true,2);
                Fill(R(left,y+68,210,6),Recess,3);
                if(amount>0)Fill(R(left,y+68,2.1f*amount,6),tone,3);
            }
            Meter(x,"City demand",cityDemand+"%",cityDemand,Mint);
            Meter(x+230,"Local demand",active?range:"—",active?q.lo:0,active&&q.lo<CitySim.DemandFloor?Gold:Mint);
            if(!active){
                Txt(R(x,y+88,440,28),problem??(FreeLot?"Close the outline to survey this site.":"Point at a block to check local permits."),15,problem!=null?Rose:White,true);
                Txt(R(x,y+121,440,25),"Demand reflects the selected income or business tier.",13,Pearl);
                return;
            }
            string unit=(Kind)tool==Kind.Homes?"residents":"jobs";
            string cap=q.initial==q.limit?$"{q.initial:N0}":$"{q.initial:N0}–{q.limit:N0}";
            Txt(R(x,y+85,216,26),$"{q.sites:N0} {(q.sites==1?"site":"sites")}    ·    {q.area:N0} m²",15,White,true);
            Txt(R(x+183,y+85,257,26),$"{cap} {unit} capacity",15,White,true,2);
            string bays=q.storeJobs>0?$"{q.storeJobs:N0} shop jobs":$"{q.parking:N0} marked bays";
            Txt(R(x,y+111,262,24),$"{q.review:N0} / {q.sites:N0} clear for review    ·    "+bays,13,Pearl);
            Txt(R(x+255,y+111,185,24),$"${price:N0} total",14,Gold,true,2);
            Txt(R(x,y+138,440,26),problem??PermitHint(q.firstBlock),14,problem!=null?Rose:q.review<q.sites?Gold:Mint,true);
        }
    }
}
