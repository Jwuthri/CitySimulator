using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A build tool has its own cached layer. Never overwrite 'surface',
        // the map and minimap the player will return to after placement.
        Color32[] contextColors;
        int contextRevision=-1,contextMinute=-1;
        Layer cachedContext;
        bool contextVisible=true,zoneMap;
        bool ContextVisible=>Zoned((Kind)tool)&&!districtBrush?zoneMap:contextVisible;
        Layer zoneContext=Layer.Zones;
        Layer SuggestedLayer(){
            if(reviewingRow||!CityBarVisible||tool==0||tool==10||Editing||housingLayer!=0||PlacingItem||GroundBrush||tracingPark||sculpt||pathMode)return Layer.Natural;
            if(tool==1||tool==CurveTool||tool==12)return Layer.Traffic;
            if(Zoned((Kind)tool))return zoneContext;
            if(Catalog.Response((Kind)tool))return Layer.Waste+((Kind)tool-Kind.Waste);
            return (Kind)tool switch{
                Kind.Power=>Layer.Power,Kind.Water=>Layer.Water,Kind.School=>Layer.Education,
                Kind.Clinic=>Layer.Health,Kind.Park=>Layer.Parks,_=>Layer.Natural
            };
        }

        Color32[] PlanningSurface(){
            var mode=ContextVisible?SuggestedLayer():Layer.Natural;
            Shader.SetGlobalFloat("_DataLayer",mode!=Layer.Natural?(int)mode:housingLayer==0&&tool==0?(int)layer:0);
            if(mode==Layer.Natural)return tool==0||!CityBarVisible?surface:ClearContext();
            int minute=mode==Layer.Traffic?(int)(cityHours*12):-1;
            if(contextRevision==sim.Revision&&cachedContext==mode&&minute==contextMinute)return contextColors;
            ClearContext();
            contextRevision=sim.Revision;cachedContext=mode;contextMinute=minute;
            for(int j=0;j<sim.OccupiedCount;j++){
                int id=sim.OccupiedId(j);
                ref var t=ref tiles[id];
                if(t.lotParent!=0)continue;
                Color32 color;
                if(mode==Layer.Traffic){
                    if(t.kind!=Kind.Road)continue;
                    color=MapColor(sim.CrashMinutes(id,localTime*60)>0?0xff41a0:TrafficScale[BandIndex(sim.Congestion(id,localTime*60))],t);
                }else if(mode==Layer.Zones)color=MapColor(UseScale[UseIndex(t.kind)],t);
                else color=ServiceColor(t,mode);
                contextColors[id]=color;
                if(t.Area==1)continue;
                var box=Footprint.At(id,t);
                for(int n=0;n<box.Area;n++)if(Footprint.Owner(tiles,box.Cell(n))==id)contextColors[box.Cell(n)]=color;
            }
            return contextColors;
        }
        Color32[] ClearContext(){
            if(contextColors==null)contextColors=new Color32[Count];
            else if(cachedContext!=Layer.Natural)System.Array.Clear(contextColors,0,Count);
            cachedContext=Layer.Natural;
            return contextColors;
        }

        void ContextKey(){
            if(ZoneCompact)return;
            var mode=SuggestedLayer();
            if(mode==Layer.Natural||panel!=Panel.None)return;
            bool zone=Zoned((Kind)tool);
            float x=UsesShelf?22:W-356,y=100;
            bool response=mode>=Layer.Waste;
            int height=!ContextVisible?55:zone?133:99;
            bool singleReview=zone&&SingleLot&&!brushNext&&!districtBrush;
            PlannerSheet(R(x,y,singleReview?408:334,height));
            if(singleReview)ReviewToggle(x+326,y+11);
            bool survey=zone&&!districtBrush;
            if(survey){
                if(PlannerButton(R(x+10,y+11,79,31),"Plan",!view.zoneBuildings,"Show surveyed footprints and entrances   ·   Z to switch")){
                    view.zoneBuildings=false;Preview();return;
                }
                if(PlannerButton(R(x+91,y+11,114,31),"Buildings",view.zoneBuildings,"Preview opening buildings   ·   Z to switch while dragging")){
                    view.zoneBuildings=true;Preview();return;
                }
                Fill(R(x+215,y+14,1,25),RuleInk);
            }else{
                Icon(LayerIcons[(int)mode],x+28,y+27,19,AccentInk);
                Txt(R(x+49,y+10,177,33),Layers[(int)mode]+" map",16,TypeInk,true);
            }
            if(PlannerButton(R(x+228,y+11,92,31),ContextVisible?"Hide map":"Show map",false)){
                if(survey)zoneMap=!zoneMap;
                else contextVisible=!contextVisible;
                Preview();return;
            }
            if(!ContextVisible)return;
            if(zone){
                if(quote.sites>0 && quote.street>=0 && problem==null)
                    NetworkCard(x,y+146,quote.street,true);
                Layer[] options={Layer.Zones,Layer.Value,Layer.Pollution,Layer.Traffic};
                for(int j=0;j<options.Length;j++){
                    var item=options[j];
                    if(PlannerButton(R(x+14+j*77,y+51,75,29),j==0?"Land use":j==1?"Value":j==2?"Pollution":"Traffic",mode==item)){
                        zoneContext=item;Preview();return;
                    }
                }
                y+=34;
            }
            if(mode==Layer.Zones){
                for(int i=0;i<4;i++){
                    int index=i==2?7:i==3?3:i+1;
                    Fill(R(x+17+i*77,y+62,9,9),Solid(UseScale[index]),4);
                    Txt(R(x+31+i*77,y+49,64,35),Uses[index],12,SecondaryInk,true);
                }
            }else if(mode==Layer.Value||mode==Layer.Pollution||mode==Layer.Traffic){
                var ramp=mode==Layer.Value?ValueScale:mode==Layer.Traffic?TrafficScale:PollutionScale;
                for(int i=0;i<5;i++)Fill(R(x+16+i*61,y+55,58,7),Solid(ramp[i]),3);
                Txt(R(x+16,y+65,140,22),mode==Layer.Value?"Low value":mode==Layer.Traffic?"Free flow":"Clean",12,SecondaryInk);
                Txt(R(x+175,y+65,140,22),mode==Layer.Value?"High value":mode==Layer.Traffic?"Congested":"Polluted",12,SecondaryInk,false,2);
            }else{
                for(int i=0;i<(response||Care(mode)?3:2);i++){
                    Fill(R(x+17+i*103,y+63,10,10),Solid(ResponseScale[i]),5);
                    Txt(R(x+34+i*103,y+49,92,36),(Care(mode)?CareLabels:ResponseLabels)[i],13,SecondaryInk,true);
                }
            }
        }
        // Utilities are shared by a road network. School and clinic capacity
        // depends on staffing and describes seats or rooms, not a radius.
        Tile ServicePreview()=>FreeLot?FreePlan(frontParcels[0],Choice()):previewLot.SizeTile(Choice(),previewLot.Address);
        int ServiceGroup(Tile t,Footprint box)=>t.parcel.Active?
            sim.SiteGroup(new Footprint(t.parcel.street%N,t.parcel.street/N,1,1)):sim.SiteGroup(box);

        void ServiceOutline(float x,float y,bool dark){
            var ink=dark?White:TypeInk;
            if(frontParcels.Count==0||hover<0){
                Txt(R(x,y,440,26),problem??"Start along the street, then outline the site.",14,ink,true);
                Txt(R(x,y+24,440,24),"Close the outline to paint before buying.",13,dark?Muted:SecondaryInk);return;
            }
            var t=ServicePreview();
            Txt(R(x,y,440,25),$"{Money(price)}   ·   {t.LandSize}   ·   {Output(t)}",14,ink,true);
            Txt(R(x,y+25,440,23),$"{t.wings.Area(t):N0} m² floor area   ·   {Money(Catalog.FullUpkeep(t))} / month",13,dark?Muted:SecondaryInk);
        }

        CitySim forecastCity;
        int staffRevision,staffGroup,localSeekers;
        void ServiceForecast(Tile t){
            int group=ServiceGroup(t,draft);
            if(forecastCity!=sim||staffRevision!=sim.Revision||staffGroup!=group){
                forecastCity=sim;staffRevision=sim.Revision;staffGroup=group;
                localSeekers=sim.LocalApplicants(group);
            }
            sim.SiteSupply(group,out int power,out int water);
            power+=(t.kind==Kind.Power?Catalog.Supply(t):0)-Catalog.PowerLoad(t);
            water+=(t.kind==Kind.Water?Catalog.Supply(t):0)-Catalog.WaterLoad(t);
            bool staffed=Catalog.StaffLimited(t),school=t.kind==Kind.School,clinic=t.kind==Kind.Clinic;
            int posts=Catalog.JobCapacity(t);
            int hires=group!=0&&power>=0&&water>=0?Min(posts,localSeekers):0;
            int Units(int staff)=>school?staff*Catalog.PupilsPerTeacher:clinic?(staff+2)/3:staff*Catalog.UnitsPerWorker(t.kind);
            string unit=school?" seats":clinic?" rooms":" units";
            float x=38,y=152;
            LotCard(R(x-16,y-12,300,staffed?236:184));
            Txt(R(x,y,268,28),Catalog.Choice(t.kind,t.design),18,White,true);
            y+=34;
            void Row(string label,string value,Color tone){
                Txt(R(x,y,143,25),label,13,Muted);
                Txt(R(x+139,y,129,25),value,14,tone,true,2);y+=26;
            }
            Row("Floor area",$"{t.wings.Area(t):N0} m²",White);
            Row("Full capacity",staffed?$"{Units(posts):N0}"+unit:$"{Catalog.Supply(t):N0} units",White);
            if(staffed){
                Row("Staffed estimate",$"{Units(hires):N0}"+unit,hires<posts?Gold:Mint);
                Row(school?"Local teacher hires":"Local hires",$"{hires} / {posts}",White);
            }
            Row("Spare power / water",$"{power:+#;-#;0} / {water:+#;-#;0}",power<0||water<0?Rose:Mint);
            t.jobs=posts;
            Row("At funded limit",Money(Catalog.Upkeep(t)),White);
            Txt(R(x,y+2,268,22),group==0?"No road connection":staffed?"Based on local job seekers and utilities.":$"{Catalog.Duration(t)} days to build",12,Muted);
        }

        void SupplyCard(){
            if(!SingleLot||hover<0||problem!=null||brush.Count==0)return;
            var kind=(Kind)tool;
            bool utility=kind==Kind.Power||kind==Kind.Water;
            if(!utility&&kind!=Kind.School&&kind!=Kind.Clinic)return;
            var t=Choice();int group=sim.SiteGroup(previewLot);
            sim.SiteSupply(group,out int p,out int w);
            int dp=(kind==Kind.Power?Catalog.Supply(t):0)-Catalog.PowerLoad(t);
            int dw=(kind==Kind.Water?Catalog.Supply(t):0)-Catalog.WaterLoad(t);
            float x=22,y=contextVisible?211:165;
            PlannerSheet(R(x,y,334,177));x+=16;y+=12;
            string headline=utility?"NETWORK AFTER OPENING":kind==Kind.School?
                $"{Catalog.JobCapacity(t)*Catalog.PupilsPerTeacher} SEATS WITH STAFF":$"{Catalog.Rooms(t)} ROOMS WITH STAFF";
            Txt(R(x,y,302,24),headline,13,AccentInk,true);
            if(group==0)Txt(R(x,y+34,302,42),"No road connection at this site",15,Rose,true);
            else{
                void Net(float top,string name,int current,int added){
                    Txt(R(x,top,121,26),name,14,SecondaryInk);
                    Txt(R(x+113,top,188,26),$"{current:N0}   →   {current+added:N0}",15,current+added<0?ErrorInk:PositiveInk,true,2);
                }
                Net(y+32,"Spare power",p,dp);Net(y+63,"Spare water",w,dw);
            }
            Fill(R(x,y+99,302,1),Line);
            t.jobs=Catalog.JobCapacity(t);
            Txt(R(x,y+107,302,24),$"{Catalog.Duration(t)} days   ·   {Money(Catalog.Upkeep(t))} / mo at funded limit",13,SecondaryInk);
            Txt(R(x,y+133,302,24),Money(wallet.Money-price)+" after construction",14,TypeInk,true);
        }
    }
}
