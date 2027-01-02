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
            internal int usable,doors,need,available,floorArea,houses,workers,policyErrors,bayDeficit;
            internal Permit firstBlock;
        }
        ZoneQuote quote;
        // A survey can repeat as the pointer moves along the same frontage.
        readonly System.Collections.Generic.Dictionary<int,ParkingLot> surveyedAccess=new();

        ParkingLot SurveyAccess(Tile t,Footprint box,int street,CurveParcel parcel=null){
            int id=box.Address;
            t=box.SizeTile(t,id);
            int yaw=view.LotFacing(id,t);
            return SurveyAccessForRow(id,t,street,yaw,parcel);
        }
        ParkingLot SurveyAccessForRow(int id,Tile t,int street,int yaw,CurveParcel parcel){
            if(surveyedAccess.TryGetValue(id,out var lot)&&lot.Matches(street,yaw,t,parcel))return lot;
            if(surveyedAccess.Count>=128)surveyedAccess.Clear();
            return surveyedAccess[id]=new ParkingLot(id,t,street,yaw,parcel);
        }
        readonly System.Collections.Generic.List<(Footprint box,CurveParcel parcel)> surveyOrder=new();
        readonly System.Collections.Generic.List<(ulong key,Tile t,Footprint box,CurveParcel parcel)> pendingSurvey=new();
        void SurveyZoning(){
            if(guideMode==3)guideMode=0;
            surveyOrder.Clear();
            drafts.Clear();
            quote=new ZoneQuote{lo=100,street=-1};
            if(districtBrush||!Zoned((Kind)tool)||hover<0||brush.Count==0||Editing)return;
            var plan=FollowRoad?FrontPlan():Choice();
            if((FollowRoad||singleBend||FreeLot)&&frontParcels.Count>0){
                foreach(var parcel in frontParcels)
                    surveyOrder.Add((new Footprint(parcel.address%N,parcel.address/N,1,1),parcel));
            }else if(subdivision.Count>0){
                foreach(var box in subdivision)surveyOrder.Add((box,null));
            }else if(SingleLot){
                if(previewLot.Fits)surveyOrder.Add((previewLot,null));
            }else foreach(int address in brush){
                var box=new Footprint(address%N-(plan.Width-1)/2,address/N-(plan.Depth-1)/2,plan.Width,plan.Depth);
                if(box.Fits)surveyOrder.Add((box,null));
            }
            if(problem==null)view.SurveyPlants(surveyOrder);
            // Match the permit queue even when dragging backwards or around bends.
            pendingSurvey.Clear();
            foreach(var (box,parcel) in surveyOrder){
                var t=parcel!=null?FreePlan(parcel,plan):box.SizeTile(plan,box.Address);
                t.level=0;
                pendingSurvey.Add((sim.Priority(box.Address,t,sim.DraftGroup(t,box,out _)),t,box,parcel));
            }
            pendingSurvey.Sort((a,b)=>a.key.CompareTo(b.key));
            foreach(var item in pendingSurvey)QuoteSite(item.t,item.box,item.parcel);
        }
        void QuoteSite(Tile t,Footprint box,CurveParcel parcel=null){
            var permit=DraftPermit(t,box,out int demand,out int street,out int available);
            int need=CitySim.OpeningSize(t);
            if(quote.sites==0 || permit==Permit.Size && quote.firstBlock==Permit.Ready){
                quote.need=need;quote.available=available;
            }
            quote.sites++;quote.lo=Min(quote.lo,demand);quote.hi=Max(quote.hi,demand);
            if(permit==Permit.Review)quote.review++;
            else if(quote.firstBlock==Permit.Ready)quote.firstBlock=permit;
            if(street>=0 && permit!=Permit.Road && (quote.street<0 ||
                tiles[street].group!=tiles[quote.street].group &&
                new UtilityRoom(sim,tiles[street].group).Residents<new UtilityRoom(sim,tiles[quote.street].group).Residents))
                quote.street=street;
            quote.area+=t.parcel.Active?t.parcel.area:box.Area*Size*Size;
            t.level=1;
            quote.initial+=need;
            quote.floorArea+=WingPlan.From(t).Area(t);
            if(t.kind==Kind.Homes){int size=HousingJob.UnitSize(box.Address,t);quote.houses+=(Catalog.Capacity(t)+size-1)/size;}
            quote.workers+=Catalog.JobCapacity(t);
            if(t.district.Active&&PolicyIssue(box.Address,parcel,t,street,parcel?.fit.yaw??0)!=null){
                quote.policyErrors++;
                if(parcel!=null)foreach(int id in parcel.cells)preview[id]=Rose;
            }
            if(Catalog.Mixed(t))quote.storeJobs+=Catalog.JobCapacity(t);
            if(t.wings.Custom){
                var lot=SurveyAccess(t,box,street,parcel);
                quote.bayDeficit+=Max(0,t.district.bays-lot.usable);
                quote.parking+=lot.bays.Count;quote.usable+=lot.usable;
                if(lot.fromStreet==null)quote.doors++;
            }
            t.level=t.rules.Levels;
            if(t.rules.Planned)t.rules.SetHeight(ref t.wings,t.level);
            quote.limit+=Catalog.Capacity(t);
            // Waiting lots are still legal purchases. Keep their cost and
            // distinguish them from an invalid, unpurchasable footprint.
            if(problem==null&&permit!=Permit.Review&&!t.parcel.Active)
                ShadeSite(box,Solid(0xffb846,102));
        }
        static bool NoMarket(Permit p)=>p==Permit.Demand||p==Permit.Size||p>=Permit.Staff;
        static string Short(Permit p)=>p switch{Permit.Both=>"No utilities",Permit.Staff=>"Few workers",Permit.Customers=>"Few customers",
            Permit.Costs=>"Does not pay",Permit.Failures=>"Failed before",Permit.Credit=>"No credit",_=>p.ToString()};
        static string PermitHint(Permit state)=>state switch{
            Permit.Road=>"No street on this site",
            Permit.Both=>"Needs spare power and water",
            Permit.Power=>"Needs spare power",
            Permit.Water=>"Needs spare water",
            Permit.Demand=>"Local demand below "+CitySim.DemandFloor+"%",
            Permit.Staff=>"Too few workers in reach",
            Permit.Customers=>"Too few customers in reach",
            Permit.Costs=>"Would not cover its costs",
            Permit.Failures=>"Two businesses failed here this year",
            Permit.Credit=>"Banks cannot lend enough to build",
            _=>CitySim.ReviewDays+"-day review before sale"
        };

        [System.Serializable] sealed class ZonePreset
        {
            public LotRules rules;
            public string title;
            public int zone;
            public DistrictPlan district;
            public byte finish,bands;
            public int[] palette,ground;
            public byte[] forms;
            public int width,depth,model,tier,metresX,metresZ;
            public bool follow,row,paint,adaptive,smallPlots;
        }
        int[] rowPalette;
        readonly ZonePreset[] savedLayouts=new ZonePreset[Names.Length];
        ZonePreset CurrentCode(){
            var size=Preferred(tool);
            return new ZonePreset{zone=tool,smallPlots=!largePlots[tool],district=districtBrush?policy:activeCode,finish=copiedStyle.finish,bands=copiedStyle.bands,rules=lotSettings[tool],width=size.x,depth=size.y,model=design[tool],
                metresX=MetreSize?fixedMetres[tool].x:0,metresZ=MetreSize?fixedMetres[tool].y:0,tier=tier[tool],follow=FollowRoad,row=RowLots,paint=Painting,adaptive=AutoSize};
            }
        void StoreLayout(){
            var preset=CurrentCode();
            if(reviewingRow){
                preset.palette=reviewTiles.ConvertAll(t=>t.style.Key).ToArray();
                preset.forms=reviewTiles.ConvertAll(t=>t.blockForm).ToArray();
                preset.ground=GroundMarks(reviewTiles[rowIndex]);
            }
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
            UsePreset(preset);
        }
        void UsePreset(ZonePreset preset){
            var rule=preset.rules;
            if(preset.width<1||preset.width>Footprint.MaxSide||preset.depth<1||preset.depth>Footprint.MaxSide||
               preset.tier<0||preset.tier>3||preset.model<0||preset.model>Catalog.LastDesign((Kind)tool)||
               !Catalog.Offered((Kind)tool,preset.model)||rule.bands>7||
               rule.Planned&&(rule.minFloors<1||rule.maxFloors>BuildingWing.MaxFloors||rule.maxFloors<rule.minFloors||
               rule.building<15||rule.building>80||rule.building+rule.parking>90)){Notify("This layout needs to be saved again");return;}
            if(!preset.district.Valid||preset.district.historic){Notify("Choose a development code");return;}
            corners.Clear();freeShape=brushNext=districtBrush=false;copiedPaint=default;
            activeCode=preset.district;activeName=preset.title;showCodes=false;
            if(activeCode.Active)policy=activeCode;
            copiedStyle=new BuildingStyle{finish=preset.finish,bands=preset.bands};
            if(!copiedStyle.Valid)copiedStyle=default;
            rowPalette=preset.palette;savedGround=preset.ground;rowForms=preset.forms;
            if(rowPalette?.Length>0)holdNextRow=true;
            design[tool]=preset.model;tier[tool]=preset.tier;lotSettings[tool]=rule;
            // Presets saved before small plots retain their original dimensions.
            largePlots[tool]=!preset.smallPlots;
            preferredSize[tool]=preset.adaptive?default:new Vector2Int(preset.width,preset.depth);
            fixedMetres[tool]=default;
            if(!preset.adaptive&&preset.metresX>=(preset.zone==(int)Kind.Homes?8:12)&&preset.metresX<=96&&preset.metresZ>=12&&preset.metresZ<=96)
                FixMetres(new Vector2Int(preset.metresX,preset.metresZ));
            paintLots=preset.paint;rowLots=!paintLots&&preset.row;followRoad=rowLots&&preset.follow;
            Cancel();Notify(Names[tool]+" layout restored");
        }

        // Keep the estimate attached to the tool as the pointer moves over the map.
        void ZoneSurveyCard(float x,float y,Kind kind){
            var q=quote;
            var c=Choice();
            if(ShowingFigures)BlockFigures();
            bool active=hover>=0&&q.sites>0&&!studyingFront;
            int cityDemand=sim.Stats.Demand.For(c);
            string range=q.lo==q.hi?q.lo+"%":q.lo+"–"+q.hi+"%";
            Fill(R(x,y,440,1),RuleInk);
            void DemandStat(float left,string title,string value,Color ink){
                Txt(R(left,y+9,115,24),title,13,SecondaryInk);
                Txt(R(left+111,y+8,94,26),value,15,ink,true,2);
            }
            DemandStat(x,"City demand",cityDemand+"%",TypeInk);
            DemandStat(x+235,"Local demand",active?range:"—",!active?SecondaryInk:q.lo<CitySim.DemandFloor?CautionInk:PositiveInk);
            Fill(R(x+220,y+13,1,16),RuleInk);
            string summary,detail,status,cost;
            Color tone=SecondaryInk;
            if(active){
                string unit=kind==Kind.Homes?"residents":"jobs";
                string cap=q.initial==q.limit?$"{q.limit:N0}":$"{q.initial:N0}–{q.limit:N0}";
                string bays=(q.storeJobs>0?$"{q.storeJobs:N0} shop jobs   ·   ":"")+
                    (q.parking>0?$"{q.usable:N0}/{q.parking:N0} usable bays":"No on-site bays");
                summary=$"{q.sites:N0} {(q.sites==1?"site":"sites")}   ·   {q.area:N0} m²";
                cost=$"${price:N0}";
                detail=$"{cap} {unit}   ·   {bays}";
                if(kind==Kind.Shops&&q.street>=0&&tiles[q.street].design==Catalog.Pedestrian){
                    int loading=sim.LoadingPoint(q.street,out int steps);
                    detail=loading<0?"No loading point · supplies blocked":$"{cap} jobs   ·   Loading {Location(loading)}   ·   {steps*Size} m walk";
                }
                status=q.review<q.sites?$"{q.review}/{q.sites} in review   ·   "+PermitHint(q.firstBlock):PermitHint(q.firstBlock);
                if(q.firstBlock==Permit.Size)
                    status=(q.sites>1?$"{q.review}/{q.sites} fit   ·   ":"")+MarketLine(kind,q.need,q.available);
                else if(q.sites==1&&q.review==1)status=MarketLine(kind,q.need,q.available)+$"   ·   {CitySim.ReviewDays}-day review";
                tone=q.review<q.sites?CautionInk:PositiveInk;
                if(q.review==q.sites&&(q.doors>0||q.parking>q.usable)){
                    tone=CautionInk;
                    status=q.doors>0?"Entrance blocked   ·   Check street access":
                        $"{q.parking-q.usable} blocked bays   ·   Inspect with Site brush";
                }
            }else{
                summary=studyingFront?"Measuring frontage":FreeLot?"Draw a parcel":Painting?"Fill a block":FollowRoad?"Follow a street":RowLots?"Place a row":"Single lot";
                cost=studyingFront||FreeLot||Painting||AutoSize?"":$"${Catalog.Price(c):N0} / lot";
                detail=studyingFront?FrontHint():FreeLot?"Mark the street edge, then click each corner.":brushNext?"Choose a lot to paint before buying.":Painting?"Drag over a block to divide it into individual lots.":FollowRoad?"Drag along a street. Hold Shift to measure.":RowLots?"Drag along the street to preview a row.":"Click to place a lot or drag to adjust its size.";
                status=FreeLot?"Click the first corner to finish. Esc clears the outline.":$"{Catalog.Duration(c)} days to build after sale";
            }
            Txt(R(x,y+39,298,30),summary,19,TypeInk,true);
            Txt(R(x+294,y+39,146,30),cost,19,TypeInk,true,2);
            Txt(R(x,y+69,440,22),detail,13,SecondaryInk);
            if(problem!=null){tone=ErrorInk;status=problem;}
            var banner=R(x,y+100,440,36);
            Fill(banner,ChoiceBg,9);
            Fill(R(x+13,y+114,8,8),tone,4);
            Txt(R(x+30,y+100,400,36),status,13,tone,true);
            if(banner.Contains(mouseUI))tip=problem==null && q.firstBlock==Permit.Size?status+"\n"+Remedy(Permit.Size,kind):status;
        }
    }
}
