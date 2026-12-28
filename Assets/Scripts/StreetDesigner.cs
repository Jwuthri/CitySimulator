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
        bool streetPalette;
        static readonly string[] StreetItems={"Auto","Trees","Parking","Benches","Lamps","Planters","Bike racks","Bins"};
        void StreetPalette(){
            float x=W-356,y=213;
            LotCard(R(x,y,334,432));
            x+=16;y+=12;
            Txt(R(x,y,254,30),"Street furniture",17,White,true);
            if(Sym(R(x+270,y,30,30),24,"Close"))streetPalette=false;
            Txt(R(x,y+38,306,24),"Use Upgrade to change an existing street.",13,Pearl);
            for(byte i=0;i<StreetItems.Length;i++){
                var r=R(x+(i%2)*154,y+73+(i/2)*68,148,61);
                bool on=EdgeOptions&&edgeChoice==i;
                Fill(r,on?Selected:r.Contains(mouseUI)?Soft:Recess,8);
                if(on)Outline(r,Mint,8);
                if(i==0||i==Streets.Parking)Icon(i==0?1:42,r.x+32,r.center.y,25,Gold);
                else if(Event.current.type==EventType.Repaint)
                    GUI.DrawTexture(R(r.x+4,r.y+3,56,55),cards.Furniture(i),ScaleMode.ScaleToFit,true);
                Txt(R(r.x+61,r.y,85,61),StreetItems[i],13,on?Mint:White,true);
                if(Action(r,"Apply to clear pavement on this street")){
                    if(!EdgeOptions)design[1]=0;
                    edgeChoice=i;Preview();
                }
            }
            Txt(R(x,y+350,304,23),EdgeOptions?"Included in the street price.":"Choosing a finish sets a two-lane street.",13,Gold,true);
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
            Txt(R(x,y+50,346,22),$"{Size} m wide   ·   {Catalog.RoadSpeed(d)} km/h   ·   ${Catalog.RoadCost(d)} / tile   ·   ${Catalog.FullUpkeep(Choice())} / mo",13,Pearl,true,1);
        }

        struct StreetQuote
        {
            internal int count,metres,upkeep,bridges,lost,gained,drives,stops;
        }
        StreetQuote streetQuote;
        void SurveyStreet(){
            streetQuote=default;
            if((tool!=1&&tool!=CurveTool)||hover<0||brush.Count==0)return;
            bool curve=tool==CurveTool;
            var choice=Choice();
            foreach(int id in brush){
                ref var old=ref tiles[id];
                if(curve&&old.kind!=Kind.Empty)continue;
                var road=resurface&&upgrades.TryGetValue(id,out var planned)?planned:choice;
                streetQuote.count++;
                streetQuote.upkeep+=Catalog.FullUpkeep(road);
                if(old.land==Land.Sea)streetQuote.bridges++;
                if(!curve)streetQuote.metres+=Curves.Curved(old)?Curves.Length(old):Size;
                if(Streets.Driveways(tiles,id%N,id/N)!=0)streetQuote.drives++;
                if(old.busMask!=0||old.metroStop)streetQuote.stops++;
                if(!resurface)continue;
                streetQuote.upkeep-=Catalog.FullUpkeep(old);
                // The parking search uses these same functional curb bays.
                bool before=Streets.CurbDirection(tiles,id)>=0,after=Streets.CurbDirection(tiles,id,road)>=0;
                if(before&&!after){streetQuote.lost++;if(problem==null)preview[id]=Gold;}
                if(!before&&after)streetQuote.gained++;
            }
            if(curve&&firstPoint>=0&&bend>=0)streetQuote.metres=Curves.SurveyLength(firstPoint,bend,hover);
        }

        void StreetEstimate(float x,float y){
            var q=streetQuote;
            Fill(R(x,y,346,80),Recess,8);
            x+=11;y+=4;
            if(q.count==0||problem!=null){
                Txt(R(x,y,325,24),problem??(tool==CurveTool?CurveHint:resurface?"Choose a street to upgrade":"Drag to measure a new street"),14,problem==null?Mint:Rose,true);
                Txt(R(x,y+25,326,21),resurface?"Gold marks lost parking on upgraded roads.":"Click a lane above to change the profile.",13,White);
                Txt(R(x,y+47,326,21),"Bridges cost 5×   ·   Driveways stay clear",12,Muted);
                return;
            }
            Txt(R(x,y,195,24),$"{q.metres:N0} m   ·   {q.count} tiles",15,White,true);
            Txt(R(x+181,y,142,24),$"${price:N0}",16,Gold,true,2);
            Txt(R(x,y+25,325,21),$"Upkeep {q.upkeep:+#,0;-#,0;0} / mo    ·    ${wallet.Money-price:N0} left",13,Mint,true);
            string detail=resurface?$"Curb bays +{q.gained} / −{q.lost}   ·   {q.stops} stop tiles":
                $"{q.bridges} bridge tiles   ·   {q.drives} driveway frontages";
            Txt(R(x,y+47,326,21),detail,12,q.lost>0?Gold:Pearl);
        }
    }
}
