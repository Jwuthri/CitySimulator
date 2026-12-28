using System;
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
                    if(edit.before[j].kind==Kind.Empty)tiles[edit.ids[j]].design=design[1];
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
