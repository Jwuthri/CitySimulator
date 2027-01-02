using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        void CheckRoadDrag(Action<bool,string> check){
            int cash=wallet.Money,start=Index(46,58),corner=start+4,end=corner+3*N;
            streetDrag.Begin(anchor=start);
            streetDrag.Move(corner);
            streetDrag.Move(hover=end);
            Preview();
            check(problem==null&&!diagonal&&streetQuote.count==8&&roadStroke[4]==corner,
                "draw follows a corner across skipped input frames");
            streetDrag.Move(hover=end-N);
            Preview();
            check(streetQuote.count==7&&!brush.Contains(end),"backtracking shortens the road");
            int block=corner+N;
            var before=tiles[block];
            tiles[block].publicPath=true;
            Commit(true);
            check(blockedRoadCell==block&&problem=="Public path in the way"&&
                  wallet.Money==cash&&tiles[start].kind==Kind.Empty,"blocked drag is atomic");
            tiles[block]=before;
            Preview();
            int quotePrice=price;
            Commit(true);
            check(quotePrice>0&&wallet.Money==cash-quotePrice&&tiles[corner].kind==Kind.Road&&
                  tiles[hover].kind==Kind.Road&&tiles[end].kind==Kind.Empty,"one purchase for the stroke");
            Cancel();UndoEdit();
            check(wallet.Money==cash&&tiles[start].kind==Kind.Empty&&tiles[corner].kind==Kind.Empty&&
                  tiles[end-N].kind==Kind.Empty,"one undo restores the whole stroke");
        }

        IEnumerator CheckLineHistory(Func<string,IEnumerator> photo,int id,Action<bool,string> check){
            PickTool(0);SetSpeed(0);
            int day=wallet.Day;
            for(int n=0;n<8;n++){
                if(n>0)AdvanceCityDay();
                foreach(float time in new[]{7.92f,8.42f,12.55f,17.27f,18.08f,22.94f}){
                    localTime=time;passengers.Dispatch(time*60,FastRouteRevision);ObserveTransit();
                }
            }
            var first=LineReading(id,7);var last=LineReading(id,0);
            check(first.day==day&&first.peak>0&&last.samples>0&&last.boarded>0,"daily line observations");
            ObserveTransit();check(LineReading(id,0).boarded==last.boarded,"no duplicated boardings while paused");
            yield return Press(BarKey(TransitMenu));
            historyLine=id;historyMetric=0;historyOffset=0;noticeEnd=0;
            yield return photo("LineHistory");
            historyMetric=1;historyOffset=7;yield return photo("PeakHistory");
            Close();Save();FinishSave();LoadCity(false);SetSpeed(0);
            check(LineReading(id,7).peak==first.peak&&LineReading(id,7).stop==first.stop&&LineReading(id,0).boarded==last.boarded,"line history survives city reload");
        }
        IEnumerator CheckStreetTools(Func<string,IEnumerator> photo,Action<bool,string> check){
            int road=Index(51,58),cash=wallet.Money;
            void PoseRoad(float distanceToStreet){
                focus=goal=Pos(51,58)+Vector3.up;
                tilt=goalTilt=47;angle=goalAngle=-26;distance=goalDistance=distanceToStreet;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Stretch(){
                anchor=Index(47,58);hover=Index(55,58);Preview();
            }
            PickTool(1);design[1]=0;resurface=true;contextVisible=false;
            yield return Press(R(RoadX,RoadY+85,131,28));
            check(editLanes,"open lane editor");
            yield return Press(R(RoadX+8,RoadY+141,81,107));
            yield return Press(R(RoadX,RoadY+337,112,36));
            check(draftLanes==0x1324,"assign left cycle lane");
            draftLanes=0x1231;
            Stretch();Commit();anchor=-1;
            check(problem!=null&&tiles[road].lanes==0&&wallet.Money==cash,"reject opposing lanes without charge");
            draftLanes=0x3331;
            Stretch();Commit();anchor=-1;
            check(Catalog.CanDrive(tiles[road],tiles[road+1],1)&&!Catalog.CanDrive(tiles[road+1],tiles[road],3),"custom one way routing");
            UndoEdit();
            draftLanes=0x1222;
            Stretch();Commit();anchor=-1;
            check(Catalog.CanDrive(tiles[road+1],tiles[road],3)&&!Catalog.CanDrive(tiles[road],tiles[road+1],1),"backward one way routing");
            UndoEdit();
            draftLanes=0x3322;Stretch();Commit();anchor=-1;
            Curves.Sample(tiles,road,1,1,.5f,1.74f,out var a,out _,false,0);
            Curves.Sample(tiles,road,1,1,.5f,1.74f,out var b,out _,false,1);
            check(Mathf.Abs(Vector3.Distance(a,b)-3)<.002f&&Catalog.RoadFlow(tiles[road])==192,"parallel vehicle lanes and flow");
            for(int i=46;i<=55;i++){
                Curves.Sample(tiles,Index(i,58),1,1,1,1.74f,out a,out _,false,0);
                Curves.Sample(tiles,Index(i+1,58),1,1,0,1.74f,out b,out _,false,0);
                if(Vector3.Distance(a,b)>.002f)check(false,"lane seam");
            }
            UndoEdit();check(wallet.Money==cash&&tiles[road].lanes==0,"custom asphalt undo");
            draftLanes=0x5324;Stretch();
            int cost=price;Commit();anchor=-1;
            check(tiles[road].lanes==draftLanes&&Streets.CurbDirection(tiles,road)==1&&LaneLayout.BikeFor(tiles[road],3)&&!LaneLayout.BikeFor(tiles[road],1)&&wallet.Money==cash-cost,"asymmetric cycling and functional parking");
            draftLanes=LaneLayout.Default;copyLanes=true;hover=road;Commit();
            check(draftLanes==0x5324&&resurface&&!copyLanes,"copy street cross section");
            anchor=Index(56,58);hover=Index(59,58);Preview();
            check(streetQuote.count==4&&tiles[hover].lanes==0,"live extension preview without purchase");
            PoseRoad(108);yield return photo("CustomLanes");anchor=-1;
            yield return Press(R(RoadX+205,RoadY,97,34));
            yield return Press(R(W-356+16+154,213+12+36,146,30));
            check(PlacingItem,"open individual placement");
            pickedItem=Streets.Benches;flipItem=false;
            int paid=wallet.Money;
            hover=road;itemSlot=0;
            Pavement.Position(tiles,road,tiles[road],2,out var point,out _);AimItem(point);
            check(itemSlot==2&&hover==road,"pointer snaps within one tile");
            Commit();uint one=tiles[road].furniture;
            check(Pavement.Read(one,2)==Streets.Benches&&wallet.Money==paid-ItemCosts[Streets.Benches],"individual bench charged once");
            Commit();check(wallet.Money==paid-ItemCosts[Streets.Benches],"prevent duplicate charge");
            flipItem=true;Commit();
            check(Pavement.Read(tiles[road].furniture,2)==(Streets.Benches|8),"turn individual item");
            UndoEdit();check(tiles[road].furniture==one,"undo rotation");
            itemSlot=4;flipItem=false;pickedItem=Streets.Lamps;Commit();
            uint two=tiles[road].furniture;
            check(Pavement.Read(two,4)==Streets.Lamps&&Pavement.Read(two,2)==Streets.Benches,"opposite sidewalk kept independent");
            pickedItem=0;Commit();check(tiles[road].furniture==one,"remove only selected lamp");
            UndoEdit();check(tiles[road].furniture==two,"undo single removal");
            itemSlot=7;pickedItem=Streets.Planters;Preview();PoseRoad(45);yield return photo("SingleItem");
            Commit();
            uint placed=tiles[road].furniture;
            PickTool(0);PoseRoad(54);yield return photo("StreetDetail");
            AdvanceCityDay();
            check(tiles[road].furniture==placed&&tiles[road].lanes==0x5324,"lanes and furniture across midnight");
            int balance=wallet.Money;
            Save();FinishSave();LoadCity(false);SetSpeed(0);
            check(tiles[road].lanes==0x5324&&tiles[road].furniture==placed&&wallet.Money==balance,"combined lanes and furniture reload");
            contextVisible=true;
        }
    }
}
