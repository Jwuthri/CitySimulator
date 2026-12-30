using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public static partial class Curves
    {
        internal static int SurveyLength(int start,int handle,int end){
            var arc=new Arc(start,handle,end);
            var previous=arc.a;float length=0;
            for(int i=1;i<=48;i++){
                var p=arc.Point(i/48f);
                length+=Vector3.Distance(p,previous);previous=p;
            }
            return RoundToInt(length);
        }
    }

    public sealed partial class Mayor
    {
        bool streetPalette,editLanes,copyLanes;
        bool SamplingRoad=>editLanes&&copyLanes&&tool==1&&!singleItem;
        static ushort LanesOf(in Tile t){
            if(t.lanes!=0)return t.lanes;
            if(t.design==Catalog.Pedestrian)return 0x1111;
            if(t.design==Catalog.OneWay)return 0x1331;
            if(t.design==5)return 0x4324;
            if(t.design==4)return 0x3322;
            if(t.layout==Streets.Trees)return 0x6326;
            if(t.layout==Streets.Parking)return 0x5321;
            return LaneLayout.Default;
        }
        void CopyLanes(){
            if(hover<0||tiles[hover].kind!=Kind.Road||tiles[hover].mapped){
                Notify("Select a city-built street");return;
            }
            var t=tiles[hover];
            draftLanes=LanesOf(t);draftWidth=t.corridor;
            if(Curves.Curved(t)){
                Curves.PavementAxis(t,.5f,out _,out var tangent);
                if((t.lanes!=0||t.design==Catalog.OneWay)&&Curves.LaneReverse(t,tangent))draftLanes=LaneLayout.Mirror(draftLanes);
            }
            copyLanes=false;resurface=true;anchor=-1;Preview();
            Notify("Section copied   ·   Edit a lane and apply the upgrade");
        }
        byte draftWidth;
        ushort draftLanes=LaneLayout.Default;
        int laneFocus=2;
        static readonly string[] LaneLabels={"","Walk","Car ↓","Car ↑","Bike","Park","Trees"};
        static readonly int[] LaneTones={0,0x4a6065,0x304250,0x304250,0x187362,0x4c5d73,0x466641};
        void LaneEditor(float x,float y){
            if(LotTab(R(x,y+89,86,31),"‹  Presets",false)){editLanes=copyLanes=false;Preview();return;}
            Txt(R(x+89,y+89,137,31),draftWidth==6?"Walk   /   6 m":draftWidth==12?"Local   /   12 m":draftWidth==20?"Boulevard   /   20 m":"Standard   /   16 m",13,Pearl,true,1);
            if(LotTab(R(x+229,y+89,117,31),copyLanes?"Cancel copy":"Copy street",copyLanes,"Read the lanes of an existing street")){
                if(tool!=1)PickTool(1);
                copyLanes=!copyLanes;Preview();
            }
            Fill(R(x,y+133,346,123),Recess,8);
            for(int i=0;i<4;i++){
                int k=LaneLayout.At(draftLanes,i);
                var r=R(x+8+i*83,y+141,81,107);
                Fill(r,Solid(LaneTones[k]),6);
                bool on=i==laneFocus;
                if(on||r.Contains(mouseUI))Outline(r,on?Mint:Pearl,6);
                Txt(R(r.x,r.y+3,81,22),"0"+(i+1),12,on?Mint:Pearl,true,1);
                string symbol=k==LaneLayout.Up?"↑":k==LaneLayout.Down?"↓":k==LaneLayout.Park?"P":k==LaneLayout.Bike?i==0?"↓":"↑":k==LaneLayout.Green?"●":"···";
                Txt(R(r.x,r.y+21,81,53),symbol,28,White,true,1);
                Txt(R(r.x,r.y+72,81,28),LaneLabels[k],14,White,true,1);
                if(Action(r,"Select this strip to change its use"))laneFocus=i;
            }
            Txt(R(x,y+262,346,31),"LANE 0"+(laneFocus+1)+"    /    CHANGE USE",12,Gold,true);
            for(int i=0;i<6;i++){
                int kind=i+1;
                var r=R(x+i%3*116,y+296+i/3*41,112,36);
                if((kind==LaneLayout.Park||kind==LaneLayout.Bike)&&laneFocus!=0&&laneFocus!=3){
                    Txt(r,LaneLabels[kind],14,Muted,false,1);continue;
                }
                if(Button(r,LaneLabels[kind],LaneLayout.At(draftLanes,laneFocus)==kind)){
                    draftLanes=LaneLayout.Set(draftLanes,laneFocus,kind);Preview();
                }
            }
            if(LotTab(R(x,y+385,109,33),"Mirror",false,"Reverse the section and travel directions")){draftLanes=LaneLayout.Mirror(draftLanes);laneFocus=3-laneFocus;Preview();}
            if(LotTab(R(x+118,y+385,109,33),"Reset",false)){draftLanes=LaneLayout.Default;Preview();}
            if(LotTab(R(x+236,y+385,110,33),"Four lanes",false)){draftLanes=0x3322;Preview();}
            for(int i=0;i<4;i++){
                byte w=(byte)(i==0?12:i==1?0:i==2?20:6);
                if(Button(R(x+87*i,y+425,84,32),i==0?"12 m":i==1?"16 m":i==2?"20 m":"6 m Walk",draftWidth==w)){
                    if(draftWidth==6)draftLanes=LaneLayout.Default;
                    draftWidth=w;
                    if(w==6)draftLanes=0x1111;
                    if(w==12)draftLanes=LaneLayout.Default;
                    if(w==20&&draftLanes==LaneLayout.Default)draftLanes=0x3322;
                    Preview();
                }
            }
            string warning=LaneLayout.Error(draftLanes)??LaneLayout.WidthError(draftLanes,draftWidth);
            var plan=Choice();
            Txt(R(x,y+464,346,29),warning??$"{LaneLayout.Flow(draftLanes)}% flow    ·    ${Catalog.Price(plan)} / 16 m    ·    ${Catalog.FullUpkeep(plan)} / mo",14,warning==null?Mint:Rose,true,1);
        }
        static readonly string[] StreetItems={"Auto","Trees","Parking","Benches","Lamps","Planters","Bike racks","Bins"};
        void StreetPalette(){
            float x=W-356,y=213;
            LotCard(R(x,y,334,432));
            x+=16;y+=12;
            Txt(R(x,y,254,30),"Street furniture",17,White,true);
            if(Sym(R(x+270,y,30,30),24,"Close")){singleItem=streetPalette=false;Preview();return;}
            if(LotTab(R(x,y+36,146,30),"Street edge",!singleItem)){singleItem=false;Preview();}
            if(LotTab(R(x+154,y+36,146,30),"Place one",singleItem)){
                if(tool!=1||resurface)PickTool(1);
                singleItem=streetPalette=true;itemSlot=-1;Preview();
            }
            for(byte i=0;i<StreetItems.Length;i++){
                var r=R(x+(i%2)*154,y+73+(i/2)*68,148,61);
                bool on=singleItem?pickedItem==i:EdgeOptions&&edgeChoice==i;
                if(singleItem&&i==Streets.Parking){Txt(r,"Parking uses lanes",12,Muted,false,1);continue;}
                SelectionMark(r,on);
                if(i==0||i==Streets.Parking)Icon(i==0?1:42,r.x+32,r.center.y,25,Gold);
                else if(Event.current.type==EventType.Repaint)
                    GUI.DrawTexture(R(r.x+4,r.y+3,56,55),cards.Furniture(i),ScaleMode.ScaleToFit,true);
                Txt(R(r.x+61,r.y,85,61),singleItem?ItemNames[i]:StreetItems[i],13,on?Mint:White,true);
                if(Action(r,singleItem?i==0?"Remove one placed item":ItemNames[i]+"   ·   "+Money(ItemCosts[i]):"Apply to clear pavement on this street")){
                    if(singleItem){pickedItem=i;Preview();continue;}
                    editLanes=false;
                    if(!EdgeOptions)design[1]=0;
                    edgeChoice=i;Preview();
                }
            }
            Txt(R(x,y+350,304,23),singleItem?"Click a sidewalk to confirm.":EdgeOptions?"Included in the street price.":"Choosing a finish sets a preset street.",13,Gold,true);
            Txt(R(x,y+378,305,22),"Stops and driveway openings stay clear.",13,Pearl);
        }
        // Plan view of one 16 m right of way. Controls select complete,
        // routable profiles, so the section cannot promise an impossible lane.
        void StreetSection(float x,float y,int d){
            const float width=346;
            float scaleX=width/Size;
            bool bike=d==5,walk=d==Catalog.Pedestrian,one=d==Catalog.OneWay,median=d==Catalog.Avenue;
            void Band(float left,float right,string label,int rgb,int next,string hint){
                var r=R(x+(left+8)*scaleX,y,(right-left)*scaleX-1,47);
                Fill(r,Solid(rgb),4);
                if(r.Contains(mouseUI))Outline(r,Mint,4);
                Txt(r,label,label=="↑"||label=="↓"?21:11,White,true,1);
                if(Action(r,hint)){
                    if(next<0){edgeChoice=(byte)((edgeChoice+1)%3);}
                    else design[1]=next;
                    Preview();
                }
            }
            if(walk)Band(-8,8,"Pedestrian promenade    ·    16 m",0x576f67,0,"Restore two-way traffic");
            else{
                float edge=bike?5.68f:EdgeOptions?6.14f:3.6f;
                Band(-8,-edge,"Walk",0x54696c,Catalog.Pedestrian,"Convert to a pedestrian street");
                Band(edge,8,"Walk",0x54696c,Catalog.Pedestrian,"Convert to a pedestrian street");
                if(bike){
                    Band(-5.68f,-3.6f,"Bike ↓",0x197764,0,"Remove both cycle tracks");
                    Band(3.6f,5.68f,"Bike ↑",0x197764,0,"Remove both cycle tracks");
                }else if(EdgeOptions){
                    Band(-6.14f,-3.6f,"Bikes +",0x2a6259,5,"Add protected cycle tracks");
                    Band(3.6f,6.14f,RoadEdge==Streets.Parking?"Park":RoadEdge==Streets.Racks?"Racks":StreetItems[RoadEdge],
                        RoadEdge==Streets.Trees?0x416b49:0x384e58,-1,"Cycle automatic edges, trees and parking");
                }
                float mid=median?.52f:0;
                if(one)Band(-3.6f,3.6f,reverseRoad?"↓":"↑",0x283e48,0,"Restore two-way traffic");
                else{
                    Band(-3.6f,-mid,"↓",0x283e48,Catalog.OneWay,"Switch to one-way traffic");
                    Band(mid,3.6f,"↑",0x283e48,median?0:Catalog.Avenue,median?"Remove median":"Add a planted median");
                    if(median)Band(-mid,mid,"●",0x49744c,0,"Remove median");
                }
            }
            Txt(R(x,y+50,346,22),$"{Size} m wide   ·   {Catalog.RoadSpeed(d)} km/h   ·   ${Catalog.RoadCost(d)} / 16 m   ·   ${Catalog.FullUpkeep(Choice())} / mo",13,Pearl,true,1);
        }

        void PreviewLanePlan(){
            var road=Choice();
            if(tool==CurveTool||diagonal){
                int firstPoint=StrokeStart,bend=StrokeHandle;
                if(bend<0||firstPoint<0||brush.Count<2)return;
                road.curveA=firstPoint;road.curveC=bend;road.curveB=hover;road.curveTo=1;
                // This is the full stroke, including both tangents. Use a
                // preview-only heading so a long bend keeps the same left edge.
                view.LanePlan(road,brush,null,LaneLayout.Backwards(draftLanes),pinInk);
                return;
            }
            if(!resurface){
                if(roadStroke.Count<2)return;
                upgrades.Clear();
                for(int k=0;k<roadStroke.Count;k++){
                    road.turns=RoadTurns(roadStroke,k);upgrades[roadStroke[k]]=road;
                }
            }
            view.LanePlan(road,brush,upgrades,false,pinInk);
        }
        struct StreetQuote
        {
            internal int count,metres,upkeep,bridges,lost,gained,drives,stops;
        }
        StreetQuote streetQuote;
        readonly System.Collections.Generic.Dictionary<int,(int start,int length)> roadLengths=new();
        void SetRoadLength(ref Tile t,int id){
            if(roadLengths.TryGetValue(id,out var station)){
                t.roadStartCm=station.start;t.roadCm=station.length;
            }
        }
        static int ArcCentimetres(Tile road){
            float length=0;
            var p=Curves.Position(road.curveA,road.curveC,road.curveB,road.curveFrom);
            for(int n=1;n<=4;n++){
                var q=Curves.Position(road.curveA,road.curveC,road.curveB,Lerp(road.curveFrom,road.curveTo,n*.25f));
                length+=Vector3.Distance(p,q);p=q;
            }
            return Max(1,RoundToInt(length*100));
        }
        void MeasureRoadOrder(){
            roadLengths.Clear();
            if(problem!=null||brush.Count==0||(tool!=1&&tool!=CurveTool)||SamplingRoad||PlacingItem)return;
            if(!resurface){
                bool arc=tool==CurveTool||diagonal;
                var route=arc?brush:roadStroke;
                if(arc&&!Curves.CurveForSurvey(brush,StrokeStart,StrokeHandle,hover)){
                    problem="Check the street alignment";return;
                }
                int station=0;long total=0;
                var spec=Choice();
                for(int j=0;j<route.Count;j++){
                    int id=route[j];if(tiles[id].kind!=Kind.Empty)continue;
                    int cm=Size*100;
                    if(arc){
                        var road=spec;Curves.SurveyInterval(ref road,j,StrokeStart,StrokeHandle,hover);
                        cm=ArcCentimetres(road);
                    }else if(route.Count>1&&(j==0||j==route.Count-1))cm/=2;
                    roadLengths[id]=(station,cm);station+=cm;
                    total+=(long)cm*Catalog.Price(spec)*(tiles[id].land==Land.Sea?5:1);
                }
                price=(int)((total+800)/1600);
            }
            if(price>wallet.Money)problem="Insufficient funds";
        }
        void SurveyStreet(){
            streetQuote=default;
            if((tool!=1&&tool!=CurveTool)||hover<0||brush.Count==0)return;
            bool curve=tool==CurveTool||diagonal;
            int firstPoint=StrokeStart,bend=StrokeHandle;
            var choice=Choice();
            int cm=0;
            foreach(int id in brush){
                ref var old=ref tiles[id];
                if(curve&&old.kind!=Kind.Empty)continue;
                var road=resurface&&upgrades.TryGetValue(id,out var planned)?planned:choice;
                if(!resurface)SetRoadLength(ref road,id);
                cm+=road.roadCm>0?road.roadCm:Size*100;
                streetQuote.count++;
                streetQuote.upkeep+=Catalog.FullUpkeep(road);
                if(old.land==Land.Sea)streetQuote.bridges++;
                if(Streets.Driveways(tiles,id%N,id/N)!=0)streetQuote.drives++;
                if(old.busMask!=0||old.metroStop)streetQuote.stops++;
                if(!resurface)continue;
                streetQuote.upkeep-=Catalog.FullUpkeep(old);
                // The parking search uses these same functional curb bays.
                bool before=Streets.CurbDirection(tiles,id)>=0,after=Streets.CurbDirection(tiles,id,road)>=0;
                if(before&&!after){streetQuote.lost++;if(problem==null)preview[id]=Gold;}
                if(!before&&after)streetQuote.gained++;
            }
            streetQuote.metres=RoundToInt(cm*.01f);
        }

        void StreetEstimate(float x,float y){
            var q=streetQuote;
            Fill(R(x,y,346,80),Recess,8);
            x+=11;y+=4;
            if(SamplingRoad){
                Txt(R(x,y,325,32),"Click the street to copy its lanes",15,Mint,true);
                Txt(R(x,y+33,325,28),"This leaves the original street unchanged.",13,Pearl);
                return;
            }
            if(q.count==0||problem!=null){
                Txt(R(x,y,325,24),problem??(tool==CurveTool?CurveHint:resurface?"Choose a street to upgrade":"Drag to measure a new street"),14,problem==null?Mint:Rose,true);
                Txt(R(x,y+25,326,21),resurface?"Gold marks lost parking on upgraded roads.":"Click a lane above to change the profile.",13,White);
                Txt(R(x,y+47,326,21),"Bridges cost 5×   ·   Driveways stay clear",12,Muted);
                return;
            }
            Txt(R(x,y,195,24),$"{q.metres:N0} m   ·   {q.count} tiles",15,White,true);
            Txt(R(x+181,y,142,24),$"${price:N0}",16,Gold,true,2);
            Txt(R(x,y+25,325,21),$"Upkeep {q.upkeep:+#,0;-#,0;0} / mo    ·    ${wallet.Money-price:N0} left",13,Mint,true);
            string detail=diagonal?$"{(Atan2(hover%N-anchor%N,hover/N-anchor/N)*Rad2Deg+360)%360:0}°   ·   "+(tiles[hover].kind==Kind.Road?"Join street":"Grid endpoint"):resurface?$"Curb bays +{q.gained} / −{q.lost}   ·   {q.stops} stop tiles":
                $"{q.bridges} bridge tiles   ·   {q.drives} driveway frontages";
            if(hover==snapEnd&&snapSource>=0&&anchor>=0)
                detail=$"Snap {Vector2Int.Distance(Coord(snapSource),Coord(snapEnd))*Size:0} m · {(Atan2(hover%N-anchor%N,hover/N-anchor/N)*Rad2Deg+360)%360:0}° · {q.drives} drives · Option off";
            Txt(R(x,y+47,326,21),detail,12,q.lost>0?Gold:Pearl);
        }
    }
}
