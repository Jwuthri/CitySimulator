using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ZoneDockFlight(Func<string,IEnumerator> photo,Action<bool,string> check){
            bool surveyMap=Array.IndexOf(Environment.GetCommandLineArgs(),"-surveyMapQA")>=0;
            void CheckSurvey(string state){
                Debug.Log($"Map survey {state} · {streetMarks} street rings, {parcelMarks} parcel marks, {activeStakes} stakes");
                check(guideMode==3&&streetMarks>0&&parcelMarks>=4&&activeStakes>=4&&guideRibbon.vertexCount>0,state+" survey marks");
            }
            void Pose(Vector3 where,float range){
                focus=goal=where+Vector3.up*3;tilt=goalTilt=49;angle=goalAngle=-23;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            IEnumerator Click(float dx,float dy)=>Press(DockX+dx,DockY+dy);
            IEnumerator Slide(float dx,float dy){
                yield return Click(dx,dy);
                testDirectoryKey=new Event{type=EventType.MouseUp,button=0,mousePosition=new Vector2(DockX+dx,DockY+dy)*scale};
                for(int k=0;k<5&&testDirectoryKey!=null;k++)yield return null;
                yield return null;
            }
            PickTool(2);ZoneMode(0);design[2]=1;lotSettings[2]=LotRules.Preset(1);preferredSize[2]=default;
            anchor=Index(44,47);hover=Index(37,48);Preview();Commit(true);
            if(reviewingRow){
                Pose(Pos(42,48),179);yield return photo("DockBend");
                if(surveyMap){
                    CheckSurvey("bend");
                    rowIndex=2;ReviewQuote();Pose(reviewSites[2].fit.Center,120);
                    clock=localTime=21.75f;yield return photo("SurveyMapBend");
                    clock=localTime=10.5f;
                }
                yield return Click(406,31);
                check(streetStudy,"one-click buildings");
                yield return photo("DockBuildings");
                yield return Click(406,31);yield return Click(160,-33);
                check(!HasBatch&&ZoneCompact,"clear without leaving tool");
            }
            Begin(false);Close();SetSpeed(0);cycle=false;clock=localTime=10.5f;
            PickTool(1);design[1]=0;anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            yield return Press(BarKey(ZoneMenu));
            if(tool!=2)yield return Press(DockX+122,DockY+190);
            check(ZoneCompact&&FollowRoad,"zone menu opens multi");
            if(!ZoneCompact)yield break;
            yield return Click(34,85);check(SingleLot,"single brush");
            yield return Click(34,135);check(Painting,"fill brush");
            yield return Click(34,188);check(FreeLot,"manual brush");
            yield return Click(34,32);check(FollowRoad,"multi brush");
            yield return Click(151,30);check(lotSettings[2].maxFloors==8,"medium preset");
            yield return Slide(228,143);check(MetreSize&&fixedMetres[2].x>20,"width slider");
            yield return Click(488,31);check(AutoSize,"automatic dimensions");
            design[2]=2;anchor=Index(46,59);hover=Index(52,59);Preview();
            Pose(Pos(52,58),202);yield return photo("DockDraw");
            if(surveyMap)CheckSurvey("drag");
            int funds=wallet.Money;Commit(true);
            check(reviewingRow&&reviewSites.Count>1&&ZoneCompact,"release opens same menu");
            if(!reviewingRow)yield break;
            int first=reviewSites.Count;
            yield return Click(229,-65);
            check(ZonePainting&&siteTool==SiteUse.Building,"wheel opens compact paint");
            if(ZonePainting){
                yield return Press(DockX+28,H-112);
                check(plantTool==PlantChoice.Tree,"wheel switches brush");
                yield return photo("DockPaint");
                yield return Press(DockX+403,H-125);
                check(reviewingRow&&ZoneCompact&&wallet.Money==funds,"cancel paint returns to same batch");
            }
            yield return Click(152,30);
            yield return Slide(283,73);
            check(reviewTiles.TrueForAll(t=>t.rules.maxFloors==9)&&wallet.Money==funds,"edit floors across row");
            yield return Click(289,31);check(reviewTiles.TrueForAll(t=>t.style.wall==2),"row colors");
            var old=reviewSites[rowIndex];
            int originalDepth=StreetDepth(old);
            yield return Slide(408,142);
            check(StreetDepth(reviewSites[rowIndex])!=originalDepth,"rear slider updates parcel");
            yield return Click(120,-33);
            check(reviewSites[rowIndex]==old,"undo resize from dock");
            yield return Click(239,190);
            check(addingLots&&tool==3,"queue shops without spending");
            if(!addingLots)yield break;
            anchor=Index(46,57);hover=Index(51,57);Preview();
            yield return photo("DockAppend");
            Commit(true);
            check(reviewingRow&&reviewSites.Count>first&&reviewTiles[first].kind==Kind.Shops&&reviewTiles[0].kind==Kind.Homes,"two uses in one plan");
            if(!reviewingRow||reviewSites.Count<=first)yield break;
            int count=reviewSites.Count;
            yield return Click(120,-33);check(reviewSites.Count==first,"undo second street");
            yield return Click(31,-33);anchor=Index(46,57);hover=Index(51,57);Preview();Commit(true);
            check(reviewSites.Count==count&&wallet.Money==funds,"add street again");
            yield return photo("DockBatch");
            if(surveyMap){
                CheckSurvey("review");
                rowIndex=2;ReviewQuote();
                Pose(reviewSites[rowIndex].fit.Center+Vector3.right*8,95);
                yield return photo("SurveyMapDay");
                clock=localTime=22.25f;angle=goalAngle=36;tilt=goalTilt=40;PlaceCamera();
                yield return photo("SurveyMapNight");CheckSurvey("night");
                int pins=parcelMarks;
                Pose(Pos(52,58),362);yield return photo("SurveyMapWide");
                check(parcelMarks<pins&&wallet.Money==funds,"zoom reduces marker density without purchasing");
                clock=localTime=10.5f;Pose(Pos(52,58),202);
            }
            yield return Click(488,-33);check(zoneAdvanced,"open details");
            yield return Press(W-421,115);check(ZoneCompact,"back to dock");
            yield return Click(495,31);check(reviewSites.Count==count-1,"delete selected");
            yield return Click(120,-33);check(reviewSites.Count==count,"undo delete");
            int bill=rowBill;Debug.Log($"Dock purchase {count} for {bill} · {rowError}");
            yield return Click(76,-33);
            check(!HasBatch&&wallet.Money==funds-bill&&ParcelBook.For(tiles).sites.Count==count&&Footprint.ValidMap(tiles),"one check purchases the entire plan");
            if(HasBatch)yield break;
            UndoEdit();check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"one undo refunds batch");
        }
    }
}
