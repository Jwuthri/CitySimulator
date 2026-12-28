using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        int personId=-1,personLot=-1,personSlot;
        void Record(Edit edit){
            if(history.Count>=20)history.RemoveAt(0);
            history.Add(edit);
        }
        string CurveHint=>firstPoint<0?"1 / 3    Choose the start":bend<0?"2 / 3    Place the bend handle":"3 / 3    Choose the end";
        readonly List<int> roadStroke=new List<int>();
        readonly Dictionary<int,Tile> upgrades=new Dictionary<int,Tile>();
        bool reverseRoad;
        byte edgeChoice;
        bool EdgeOptions=>(tool==1||tool==CurveTool)&&design[1]<=4;
        byte RoadEdge=>EdgeOptions?edgeChoice:(byte)0;

        byte RoadTurns(List<int> path,int j){
            int prev=j>0?j-1:0,next=Mathf.Min(path.Count-1,j+1);
            int enter=CommuteDirection(path[prev],path[prev+1]);
            int exit=CommuteDirection(path[next-1],path[next]);
            return (byte)(reverseRoad?((exit^2)<<2)|(enter^2):(enter<<2)|exit);
        }

        void UpgradePreview(int design){
            upgrades.Clear();
            for(int j=0;j<roadStroke.Count;j++){
                int i=roadStroke[j];
                var t=tiles[i];
                if(t.kind!=Kind.Road||t.mapped||Bay.Protected(i)){
                    problem="Stay on adjoining city roads";
                    preview[i]=Rose;continue;
                }
                if(design==Catalog.Pedestrian && (t.metroStop||t.Median!=0)){
                    problem="Leave the station approach open";
                    preview[i]=Rose;continue;
                }
                byte turns=design==Catalog.OneWay&&roadStroke.Count>1?RoadTurns(roadStroke,j):(byte)0;
                byte edge=RoadEdge;
                if(t.design==design){
                    if(t.layout==edge && (design!=Catalog.OneWay||turns==t.turns))continue;
                }else price+=Catalog.RoadCost(design)*(t.land==Land.Sea?5:1);
                t.design=design;t.turns=turns;t.layout=edge;
                upgrades.Add(i,t);brush.Add(i);preview[i]=Mint;
            }
            if(problem==null && brush.Count>0 && (design==Catalog.Pedestrian||design==Catalog.OneWay) &&
               !buses.PreservesLines(upgrades))problem="Keep a route open between all bus stops";
        }

        void CurvePreview(){
            if(firstPoint>=0)preview[firstPoint]=Mint;
            if(bend>=0)preview[bend]=Gold;
            if(hover<0)return;
            if(firstPoint<0||bend<0){
                if(firstPoint<0&&(tiles[hover].land==Land.Ridge||tiles[hover].kind!=Kind.Empty&&tiles[hover].kind!=Kind.Road))problem="Start on open land or a street";
                if(hover==firstPoint)problem="Move the bend away from the start";
                preview[hover]=problem!=null?Rose:firstPoint<0?Mint:Gold;
                return;
            }
            if(Curves.Plan(tiles,firstPoint,bend,hover,brush,out problem)){
                foreach(int id in brush)if(tiles[id].kind==Kind.Empty)price+=Catalog.RoadCost(design[1])*(tiles[id].land==Land.Sea?5:1);
                foreach(int id in brush)if(Bay.Protected(id))problem="Protected landmark";
                if(RealRegion.Active)foreach(int i in brush){
                    int owner=RealRegion.Current.owners[i];
                    if(owner>=0&&tiles[owner].mapped&&tiles[i].kind!=Kind.Road)problem="Clear mapped buildings first";
                    if(tiles[i].mapped&&i!=firstPoint&&i!=hover)problem="End the curve at the mapped street";
                }
                if(price>wallet.Money)problem="Insufficient funds";
            }
            foreach(int id in brush)preview[id]=problem==null?Solid(0x69f4dc,62):Solid(0xff7866,115);
            preview[hover]=problem==null?Mint:Rose;
        }
        void ClickCurve(){
            if(hover<0)return;
            Preview();
            if(problem!=null){Notify(problem);return;}
            if(firstPoint<0)firstPoint=hover;
            else if(bend<0)bend=hover;
            else{
                var edit=new Edit{price=price,street=true};
                foreach(int i in brush){edit.ids.Add(i);edit.before.Add(tiles[i]);}
                Curves.Apply(tiles,brush,firstPoint,bend,hover);
                for(int j=0;j<edit.ids.Count;j++)
                    if(edit.before[j].kind==Kind.Empty){
                        ref Tile road=ref tiles[edit.ids[j]];
                        road.design=design[1];
                        road.layout=RoadEdge;
                        if(road.design==Catalog.OneWay)road.turns=RoadTurns(brush,j);
                    }
                firstPoint=bend=-1;wallet.Money-=price;
                Record(edit);ApplyEdit(edit);PlayBuild();
            }
            Preview();
        }
        void ChangeStop(int tile){
            var stops=buses.Lines[busIndex].stops;
            bool remove=Array.IndexOf(stops,tile)>=0;
            if(tile<0&&stops.Length==0)return;
            var edit=new Edit{bus=busIndex,busBefore=buses.Lines[busIndex].Snapshot(),price=remove||tile<0?0:BusNetwork.StopPrice};
            if(tile<0)buses.Clear(busIndex);
            else{
                string error=remove?buses.Remove(busIndex,tile):buses.Add(busIndex,tile);
                if(error!=null){Notify(error);return;}
            }
            Record(edit);ApplyEdit(edit);PlayBuild();
        }
    }
}
