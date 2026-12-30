using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParcelDragFlight(Func<string,IEnumerator> photo,Action<bool,string> check){
            void Pose(Vector3 center,float range){
                focus=goal=center+Vector3.up*3;tilt=goalTilt=48;angle=goalAngle=-20;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            IEnumerator Pointer(EventType type,Vector3 point){
                testDirectoryKey=new Event{type=type,button=0,mousePosition=Project(point)*scale};
                for(int frame=0;frame<5&&testDirectoryKey!=null;frame++)yield return null;
                yield return null;
            }
            IEnumerator Drag(int edge,int metres,string image=null,bool cancel=false){
                var pt=ParcelGrip(rowIndex,edge,out var axis);
                yield return Pointer(EventType.MouseDown,pt);
                yield return Pointer(EventType.MouseDrag,pt+axis*metres);
                Debug.Log($"Drag {rowIndex} edge {edge} by {metres} at {Project(pt)} captured {parcelDrag?.edge} delta {parcelDrag?.metres} issue {parcelDrag?.issue} quote {rowBill} {rowError}");
                if(image!=null)yield return photo(image);
                if(cancel&&parcelDrag!=null)EndParcelDrag(true);
                else yield return Pointer(EventType.MouseUp,pt+axis*metres);
            }

            PickTool(2);rowLots=followRoad=true;paintLots=false;lotSettings[2]=LotRules.Preset(1);
            design[2]=1;preferredSize[2]=default;anchor=Index(44,47);hover=Index(37,48);Preview();Commit(true);
            check(reviewingRow&&!gridReview&&reviewSites.Count>1,"bend opens review");
            if(reviewingRow&&!gridReview){
                int i=reviewSites.FindIndex(site=>!site.free);
                if(i>=0){
                    rowIndex=i;ReviewQuote();var p=reviewSites[i];Pose(p.fit.Center,114);yield return null;
                    yield return Drag(2,2,"ParcelDragBend");
                    check(reviewSites[i].depth==p.depth+200&&reviewSites[i].from==p.from&&reviewSites[i].to==p.to,"bend preserves frontage");
                    int edge=AdjacentParcel(i,1)>=0?1:0,j=AdjacentParcel(i,edge);
                    if(j>=0){
                        yield return Drag(edge,edge==1?-1:1);
                        check(edge==1?reviewSites[i].to!=p.to&&reviewSites[i].to==reviewSites[j].from:
                            reviewSites[i].from!=p.from&&reviewSites[i].from==reviewSites[j].to,"bend shared station");
                    }
                }
            }
            Begin(false);Close();SetSpeed(0);cycle=false;clock=localTime=10.5f;
            PickTool(1);design[1]=0;anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);preferredSize[2]=default;design[2]=2;lotSettings[2]=LotRules.Preset(2);
            rowLots=followRoad=true;paintLots=false;anchor=Index(46,59);hover=Index(53,59);
            int funds=wallet.Money;
            Preview();int total=price;Commit(true);
            check(reviewingRow&&!gridReview&&reviewSites.Count>=5&&rowBill==total&&wallet.Money==funds,"street release holds original quote");
            if(!reviewingRow||gridReview||reviewSites.Count<5)yield break;
            rowIndex=2;ReviewQuote();Pose(Pos(52,59),168);
            yield return photo("ParcelDragPlan");
            int n=reviewSites.Count,neighbor=AdjacentParcel(2,1);
            check(neighbor>=0,"shared side found");if(neighbor<0)yield break;
            var a=reviewSites[2];var b=reviewSites[neighbor];
            yield return Drag(1,2,"ParcelDragShared");
            check(reviewSites[2].FrontMetres==a.FrontMetres+2&&reviewSites[neighbor].FrontMetres==b.FrontMetres-2&&
                reviewSites[2].ring[1]==reviewSites[neighbor].ring[0]&&!reviewSites[2].Overlaps(reviewSites[neighbor]),"two lots move together without overlap");
            undoStreet?.Invoke();
            check(reviewSites[2]==a&&reviewSites[neighbor]==b&&rowBill==total&&undoStreet==null,"one undo per gesture");
            yield return Drag(2,5,"ParcelDragDepth");
            var resized=reviewSites[2];
            check(resized.RearMetres==a.RearMetres+5&&resized.ring[0]==a.ring[0]&&reviewSites[neighbor]==b,"rear changes one yard only");
            var previous=undoStreet;
            yield return Drag(2,2,null,true);
            check(resized==reviewSites[2]&&previous==undoStreet,"cancel keeps previous undo");
            yield return Drag(1,25);
            check(resized==reviewSites[2]&&reviewSites[neighbor]==b&&previous==undoStreet,"invalid release restores both lots");
            noticeEnd=0;
            yield return Drag(1,1);
            check(reviewSites[2].FrontMetres==a.FrontMetres+1&&reviewSites[2].RearMetres==a.RearMetres+5&&reviewSites[neighbor].RearMetres==b.RearMetres,"unequal depth shared side");
            check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0&&rowError==null,"preview leaves city and funds intact");
            int bill=rowBill;var final=reviewSites[2];
            ApplyRow();
            check(wallet.Money==funds-bill&&ParcelBook.For(tiles).sites.Count==n&&
                ParcelBook.For(tiles).sites[final.address].SameQuote(final),"purchase matches edited plan and total");
            UndoEdit();
            check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"purchase undo");
            PickTool(2);rowLots=followRoad=paintLots=false;FixMetres(new Vector2Int(24,28));
            hover=Index(50,59);Preview();Commit(true);
            check(reviewingRow&&reviewSites.Count==1&&seamUnlocked,"single measured lot opens editable");
            if(reviewingRow&&reviewSites.Count==1){
                var single=reviewSites[0];Pose(single.fit.Center,98);yield return null;
                yield return Drag(0,3,"ParcelDragSingle");
                check(reviewSites[0].FrontMetres==single.FrontMetres-3&&reviewSites[0].ring[1]==single.ring[1],"outer edge moves independently");
                PickTool(0);check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"cancel buys nothing");
            }
        }
    }
}
