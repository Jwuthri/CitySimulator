using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParcelToolsFlight(Func<string,IEnumerator> photo,Action<bool,string> check){
            void Pose(Vector3 center,float range){
                focus=goal=center;tilt=goalTilt=52;angle=goalAngle=-16;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            IEnumerator Pointer(EventType type,Vector2 ui){
                testDirectoryKey=new Event{type=type,button=0,mousePosition=ui*scale};
                if(type==EventType.MouseDrag)check(ZoneGesture(testDirectoryKey),"HUD routes drag during map action");
                for(int frame=0;frame<6&&testDirectoryKey!=null;frame++)yield return null;
                yield return null;
            }
            IEnumerator ButtonFor(ParcelTool tool){
                var r=ParcelBar();
                yield return Pointer(EventType.MouseDown,new Vector2(r.x+32+56*((int)tool-1),r.center.y));
            }
            IEnumerator Drag(Vector3 a,Vector3 b,string image=null){
                yield return Pointer(EventType.MouseDown,Project(a));
                yield return Pointer(EventType.MouseDrag,Project(b));
                Debug.Log($"Parcel action {parcelTool} · {layoutHint} · {parcelPreview?.issue} · {parcelPreview?.sites.Count}");
                if(image!=null)yield return photo(image);
                yield return Pointer(EventType.MouseUp,Project(b));
            }

            PickTool(2);ZoneMode(0);design[2]=1;lotSettings[2]=LotRules.Preset(1);
            preferredSize[2]=default;anchor=Index(44,47);hover=Index(37,48);Preview();Commit(true);
            if(reviewingRow&&!gridReview){
                bool found=false;
                for(int i=0;i<reviewSites.Count&&!found;i++)for(int j=i+1;j<reviewSites.Count&&!found;j++){
                    if(reviewSites[i].free||reviewSites[j].free)continue;
                    rowIndex=i;var merge=CombinePlan(j);
                    if(merge.issue!=null)continue;
                    var joined=merge.sites[0];AcceptLayout(merge);
                    var sliced=Partition(joined,2);
                    found=sliced.issue==null&&sliced.sites[0].to==sliced.sites[1].from;
                    Debug.Log($"Parcel bend cut {sliced.issue}");
                    undoStreet();
                }
                check(found,"merge and split a curved frontage");
            }
            Begin(false);Close();SetSpeed(0);cycle=false;clock=localTime=10.5f;
            PickTool(1);design[1]=0;anchor=Index(42,58);hover=Index(63,58);Commit();anchor=-1;
            PickTool(2);ZoneMode(1);design[2]=1;lotSettings[2]=LotRules.Preset(1);
            FixMetres(new Vector2Int(48,24));hover=Index(49,59);
            frontCursor=frontPress=Pos(49,59);Preview();Commit(true);
            check(LayoutTools&&reviewSites.Count==1,"map toolbar on selected parcel");
            if(!LayoutTools)yield break;
            int funds=wallet.Money,originalBill=rowBill;
            var source=reviewSites[0];var c=source.fit.Center;
            Pose(c+Vector3.right*10,118);yield return photo("ToolsReady");
            yield return ButtonFor(ParcelTool.Split);
            yield return Drag(c-Vector3.right*4,c-Vector3.right*4,"ToolsSplit");
            check(reviewSites.Count==2&&StreetWidth(reviewSites[0])==20&&StreetWidth(reviewSites[1])==28&&
                reviewSites[0].fit.area+reviewSites[1].fit.area==source.fit.area,"place a 20 m cut");
            if(reviewSites.Count!=2)yield break;
            yield return ButtonFor(ParcelTool.Merge);
            var next=reviewSites[1].fit.Center;
            yield return Drag(next,next,"ToolsMerge");
            check(reviewSites.Count==1&&reviewSites[0].fit.area==source.fit.area,"merge neighbours");
            if(reviewSites.Count!=1)yield break;
            yield return ButtonFor(ParcelTool.Auto);
            check(reviewSites.Count==3&&reviewSites.TrueForAll(p=>StreetWidth(p)==16),"auto divides the complete frontage");
            if(reviewSites.Count!=3)yield break;
            rowIndex=2;ReviewQuote();
            Pose(c+Vector3.right*30+Vector3.back*9,155);yield return photo("ToolsAuto");
            var starter=reviewSites[2];
            yield return ButtonFor(ParcelTool.Repeat);
            yield return Drag(starter.fit.Center,starter.fit.Center+Vector3.right*46,"ToolsRepeat");
            check(reviewSites.Count==6&&wallet.Money==funds&&rowError==null,"repeat three lots without spending");
            if(reviewSites.Count!=6)yield break;
            yield return photo("ToolsBatch");
            yield return ButtonFor(ParcelTool.Undo);
            check(reviewSites.Count==3,"undo run together");
            yield return ButtonFor(ParcelTool.Undo);
            check(reviewSites.Count==1,"undo subdivision");
            yield return ButtonFor(ParcelTool.Undo);
            check(reviewSites.Count==2,"undo merge");
            yield return ButtonFor(ParcelTool.Undo);
            check(reviewSites.Count==1&&rowBill==originalBill&&reviewSites[0]==source,"undo split restores survey and bill");
            Pose(c+Vector3.right*8,119);yield return null;
            yield return ButtonFor(ParcelTool.Split);
            yield return Drag(c-Vector3.forward*12,c+Vector3.forward*12+Vector3.right*4,"ToolsDiagonal");
            check(reviewSites.Count==2&&!reviewSites[0].RectangleShape&&!reviewSites[0].Overlaps(reviewSites[1]),"angled split");
            if(reviewSites.Count!=2)yield break;
            var combined=CombinePlan(1);
            check(combined.issue==null&&combined.sites[0].fit.area==source.fit.area,"merge preserves angled boundary area");
            var before=reviewSites.Count;
            var blocked=CopyAlongStreet(reviewSites[0],1,null);
            check(blocked.issue!=null&&reviewSites.Count==before&&wallet.Money==funds,"reject a copy over a neighbour");
            int bill=rowBill;var saved=reviewSites.ToArray();
            BuyBatch();
            check(!HasBatch&&wallet.Money==funds-bill&&ParcelBook.For(tiles).sites.Count==2,"buy final edited lots in one transaction");
            check(Array.TrueForAll(saved,p=>Curves.Restore(p,tiles)?.SameQuote(p)==true),"restore all edited lots");
            UndoEdit();check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"undo entire edited purchase");
        }
    }
}
