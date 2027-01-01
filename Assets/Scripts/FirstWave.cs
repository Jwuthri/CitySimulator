using System.Collections.Generic;
using UnityEngine;
namespace Haven {
    public sealed partial class Mayor {
        // Try each title once. All successful divisions form one undo step.
        void NarrowHomes(){
            int selectedId=RowId(rowIndex),count=reviewTiles.Count;
            var last=undoStreet;RememberStreet();var restore=undoStreet;
            for(int i=count-1;i>=0&&reviewTiles.Count<FollowLimit;i--){
                if(reviewTiles[i].kind!=Kind.Homes||FixedTitle(i)||reviewSites[i]==null||
                   reviewSites[i].FrontMetres<24||reviewSites[i].painted||reviewTiles[i].district.historic)continue;
                int before=reviewTiles.Count;
                rowIndex=i;DivideDraft();
                if(reviewTiles.Count==before)continue;
                for(int j=i;j<=i+1;j++){
                    var t=reviewTiles[j];var p=reviewSites[j];
                    if(t.rules.minFloors<=Mathf.Max(1,(int)t.district.min)||t.rules.minFloors==t.rules.maxFloors)continue;
                    t.rules.minFloors=(byte)Mathf.Max(1+(j%2),(int)t.district.min);
                    FitFloors(ref t,t.rules.minFloors);t=p.Measure(t);
                    if(BoundaryIssue(p,t)==null)reviewTiles[j]=t;
                }
            }
            rowIndex=0;
            for(int i=0;i<reviewTiles.Count;i++)if(RowId(i)==selectedId)rowIndex=i;
            if(reviewTiles.Count==count)Notify("No safe divisions on this frontage");
            else Notify($"{reviewTiles.Count-count} divisions · remaining titles kept");
            undoStreet=reviewTiles.Count==count?last:restore;blockTab=6;ReviewQuote();
        }
        void FirstStage(bool selectedOnly=false){
            var keep=new HashSet<int>(pinnedLots);
            if(selectedOnly)keep.Add(RowId(rowIndex));
            else for(int i=0;i<reviewTiles.Count;i++)if(Eligible(QuotePermit(i)))keep.Add(RowId(i));
            if(keep.Count==0){Notify("Pin an anchor or try a smaller lot first");return;}
            RememberStreet();var restore=undoStreet;
            for(int i=reviewTiles.Count-1;i>=0;i--){
                if(keep.Contains(RowId(i)))continue;
                rowIndex=i;DeferTitle();
            }
            undoStreet=restore;rowIndex=0;blockTab=6;ReviewQuote();
        }
        void StageOptions(float x,float y){
            int id=RowId(rowIndex);bool pin=pinnedLots.Contains(id);
            Txt(R(x,y,300,24),$"{pinnedLots.Count} pinned   ·   {QuoteStarts} ready or in review",14,TypeInk,true);
            if(PlannerButton(R(x,y+31,147,33),pin?"Unpin lot":"Pin lot",pin)){
                if(pin)pinnedLots.Remove(id);else pinnedLots.Add(id);
            }
            if(PlannerButton(R(x+153,y+31,147,33),"Narrow homes")){NarrowHomes();return;}
            if(PlannerButton(R(x,y+72,300,33),"Keep pins and eligible lots")){FirstStage();return;}
            if(PlannerButton(R(x,y+113,147,33),"Restore last")&&skipped.Count>0)ReturnLot(skipped.Count-1);
            if(PlannerButton(R(x+153,y+113,147,33),"Restore all")){
                RememberStreet();var restore=undoStreet;
                for(int i=skipped.Count-1;i>=0;i--)ReturnLot(i);
                undoStreet=restore;
            }
            if(PlannerButton(R(x,y+154,300,30),"Paint first purchase"))BeginStageBrush();
        }
    }
}
