#if UNITY_EDITOR
using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class CleaningChecks
    {
        public static void Run(){
            void Check(bool ok,string text){if(!ok)throw new InvalidOperationException("Cleaning check failed. "+text);}
            using(var sim=new CitySim(Bay.Generate(true),N)){
                var book=sim.Cleaning;
                int planned=book.Planned;
                Check(planned>0&&book.CountRuns>0,"Port Azure service");
                int first=book.Route(0).cells[0];
                int start=book.Due[first],before=book.Dirt[first];
                Check(start>0&&book.Current(first,(start-1)/3600f)==before&&book.Current(first,(start+1)/3600f)<before,"service clock");
                int wear=sim.Tiles[first].age;
                var saved=book.Save();
                sim.Refresh();
                Check(book.Due[first]==start&&book.Dirt[first]==before&&sim.Tiles[first].age==wear,"refresh");
                int total=0,expected=0;
                for(int j=0;j<Count;j++)if(book.Due[j]!=0){
                    total++;expected+=book.Dirt[j]-book.Dirt[j]/8;
                }
                Check(total==planned,"unique work");
                sim.Step();
                Check(book.Serviced==planned&&book.Removed==expected,"midnight work");
                Check(book.Dirt[first]>=before/8+2,"next day accumulation");
                book.Restore(saved);
                Check(book.Dirt[first]==before,"save replay");
            }
            var test=new CleaningBook();
            var map=new Tile[Count];
            int road=Index(10,10),lot=road-N;
            for(int i=0;i<12;i++)map[road+i]=new Tile{kind=Kind.Road,design=Catalog.OneWay,turns=5};
            map[road+4].submergedRoad=true;
            map[road+7].noTurns=(ushort)TurnRules.Bit(3,1);
            map[lot]=new Tile{kind=Kind.Waste,jobs=5,level=1,connected=true,water=true,power=true};
            void Plan(){
                test.Open(map,2,false,12);
                for(int i=0;i<12;i++)test.Road(road+i);
                test.Yard(lot,road);test.Dispatch();
            }
            Plan();
            Check(test.CountRuns>0&&test.Route(0).depot==lot&&test.Route(0).cells.Count==4,"yard route and closure");
            for(int j=0;j<test.CountRuns;j++){
                var c=test.Route(j).cells;
                for(int k=1;k<c.Count;k++)Check(c[k]==c[k-1]+1&&c[k]!=road+4&&(k==1||c[k-1]!=road+7),"legal route");
            }
            map[lot].power=false;Plan();
            for(int j=0;j<test.CountRuns;j++)Check(test.Route(j).depot<0,"inactive yard");
            Check(Transit.PairClock(32,11,25)==Transit.PairClock(11,32,25),"shared clock");
            Check((Transit.CatchBall(0,1.4f)-Transit.CatchBall(3,1.4f)).sqrMagnitude<.00001f,"return catch");
            Check(Transit.CatchBall(1.2f,1.4f).y>1.3f,"flight");
            Check(Mathf.Abs(Transit.ParcelGrip(.984f).z-.49f)<.001f,"exchange at midpoint");
            Check(Transit.BinApproach(0)==0&&Transit.BinApproach(.5f)==1&&Transit.BinApproach(1)==0,"bin round trip");
            Check(Transit.BinRise(.23f)==0&&Transit.BinRise(.5f)==1&&Transit.BinRise(.9f)==0,"lift while docked");
            Check(Transit.StopBoard(19,4)&&!Transit.StopBoard(19,12)&&Transit.StopBoard(19,28),"roadwork release");
            Check(Transit.CanopyOpen(0,125)==0&&Transit.CanopyOpen(1,125)>.01f,"rain response");
            float quality=1;int recovery=0;
            for(int i=0;i<48;i++)quality=Transit.Budget(quality,.03f,ref recovery);
            Check(quality>=.48f&&quality<.5f,"performance floor");
            for(int i=0;i<130;i++)quality=Transit.Budget(quality,.01f,ref recovery);
            Check(quality==1,"performance recovery");
            Debug.Log("Street cleaning checks passed. Depot availability, turns, flood, refresh, replay, daily balance and paired gestures.");
        }
    }
}
#endif
