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
            bool whole=Array.IndexOf(Environment.GetCommandLineArgs(),"-wholeBuildingQA")>=0;
            if(whole||Array.IndexOf(Environment.GetCommandLineArgs(),"-finePaintQA")>=0){
                bool masks=true;
                for(int mask=0;mask<16;mask++){
                    var grid=new SiteGrid{floors=3};
                    grid.PlantAt(15,15,PlantChoice.Tree,3);
                    int quarters=0;
                    for(int bit=0;bit<4;bit++)if((mask&(1<<bit))!=0){
                        grid.PaintQuarter(30+(bit&1),30+bit/2,true);quarters++;
                    }
                    masks&=grid.FootprintMask(15,15)==mask&&grid.QuarterUnits==3*quarters;
                    if(mask!=0)masks&=grid.At(15,15)==PlantChoice.Auto&&grid.HasDetail==(mask!=15);
                    var pieces=new SitePatches(grid,34,34);
                    float sum=0;
                    while(pieces.Next(SiteUse.Building,out var piece))sum+=piece.width*piece.height;
                    masks&=sum==quarters;
                    var example=new Tile{kind=Kind.Shops,design=1,level=1,lotWidth=4,lotDepth=4,rules=LotRules.Preset(1)};
                    example.wings[0]=new BuildingWing(2,2,3,3,1);
                    example.wings.site=grid;
                    masks&=Catalog.PhysicalCapacity(example)==12+quarters;
                }
                check(masks,"all quarter masks including high bits and old full cells");
                PickTool(3);ZoneMode(3);
                Vector2Int Point(int x,int z)=>new((50*16-8+x)*100,(58*16+8+z)*100);
                corners.AddRange(new[]{Point(0,0),Point(32,0),Point(32,32),Point(0,32)});
                FinishOutline();
                check(reviewingRow,"fine parcel "+problem);
                if(!reviewingRow)yield break;
                BeginBrush(0);
                check(ZonePainting&&PaintSize==32,"building defaults to 32");
                if(!ZonePainting)yield break;
                distance=goalDistance;angle=goalAngle;tilt=goalTilt;focus=goal;PlaceCamera();
                var original=draftWings;
                var size=DesignSize;
                int u=-1,v=-1;
                for(int z=14;z>=0&&u<0;z--)for(int x=0;x<15;x++)
                    if(draftWings.Owner(x,z)<0&&draftWings.Owner(x+1,z)<0&&draftWings.Owner(x,z+1)<0&&draftWings.Owner(x+1,z+1)<0){u=2*x;v=2*z;break;}
                check(u>=0,"clear brush area");
                if(u<0)yield break;
                Vector2Int Hit(int x,int z)=>MapCell(cam.WorldToScreenPoint(draft.Center+DesignRotation*
                    new Vector3((x-15.5f)*(size.x-2)/32,.32f,(z-15.5f)*(size.y-2)/32)));
                check(Hit(u,v)==new Vector2Int(u,v)&&Hit(u+1,v+1)==new Vector2Int(u+1,v+1),"adjacent subtiles pick independently");
                if(whole){
                    yield return photo("WholePreset");
                    yield return Press(DockX+150,H-184);
                    var main=original[0];
                    check(draftWings.HandDrawn&&draftWings.Count==0&&draftWings.site.BuiltAt(main.x*2,main.z*2),"editable main building");
                    if(!draftWings.HandDrawn)yield break;
                    ChooseBrush(3);StartStroke(Hit(main.x*2,main.z*2),false);EndGrip(false);
                    check(!draftWings.site.BuiltAt(main.x*2,main.z*2)&&draftWings.site.BuiltAt(main.x*2+1,main.z*2),"erase one quarter from main wing");
                    RecallDesign();RecallDesign();check(draftWings.Same(original),"undo restores rectangular wings");
                    yield return Press(DockX+250,H-184);
                    check(draftWings.HandDrawn&&draftWings.site.Units==0&&draftWings.Count==0&&PaintSize==32,"blank with no locked cells");
                    var fundsBefore=wallet.Money;
                    FinishPlan(true);check(ZonePainting&&fundsBefore==wallet.Money,"empty footprint cannot be bought");
                    if(!ZonePainting)yield break;
                    noticeEnd=0;yield return photo("WholeBlank");
                    rectanglePaint=true;
                    void PaintBox(int left,int front,int right,int back){
                        StartStroke(Hit(left,front),false);Stroke(Hit(right,back));EndGrip(false);
                    }
                    PaintBox(4,5,26,13);PaintBox(4,14,10,26);PaintBox(20,14,26,22);
                    ChooseBrush(3);PaintBox(4,5,6,6);ChooseBrush(0);
                    yield return Press(DockX+492,H-184);
                    var hand=draftWings;
                    check(hand.site.floors==2&&hand.QuarterUnits==2*(23*9+7*13+7*9-6),"precise hand-drawn area and floors");
                    check(hand.Entrance(size.x,size.y).width>15,"street-facing door");
                    yield return photo("WholeFootprint");
                    FinishPlan(true);
                    check(reviewingRow&&reviewTiles[0].wings.Same(hand)&&rowError==null,"keep whole building "+problem+" "+rowError);
                    if(!reviewingRow)yield break;
                    int lot=reviewSites[0].address;
                    yield return photo("WholeReview");
                    BuyBatch();
                    check(!HasBatch&&tiles[lot].wings.Same(hand)&&Footprint.ValidMap(tiles),"buy hand-drawn footprint");
                    if(HasBatch)yield break;
                    string save=Application.temporaryCachePath+"/whole-building-qa.tide";
                    try{
                        WriteSave(save,SnapshotNow());Begin(false,ReadSave(save));Close();SetSpeed(0);
                        check(tiles[lot].wings.Same(hand)&&Footprint.ValidMap(tiles),"whole building survives reload");
                        // A vacant zone opens Projects. Complete this fixture
                        // after checking the purchased zoning survived reload.
                        tiles[lot].level=1;tiles[lot].build=0;sim.Refresh();view.Changed();
                        Pose(tiles[lot].parcel.Center,82);
                        yield return photo("WholePreview");
                        InspectLot(lot);
                        check(selected==lot,"completed lot opens inspector");
                        if(selected!=lot)yield break;
                        BeginRenovation();StartDesigner();
                        check(draftWings.Same(hand)&&paintSite&&BrushScale==2,"reopens in fine paint mode");
                        yield return photo("WholeReopen");
                    }finally{System.IO.File.Delete(save);}
                    yield break;
                }
                yield return Press(DockX+176,H-114);
                check(PaintSize==16,"full brush toggle");
                yield return Press(DockX+176,H-114);
                check(PaintSize==32,"fine brush toggle");
                StartStroke(Hit(u,v),false);EndGrip(false);
                check(draftWings.site.FootprintMask(u/2,v/2)==1,"single quarter");
                RecallDesign();check(draftWings.Same(original),"fine undo");
                rectanglePaint=true;
                StartStroke(Hit(u,v),false);Stroke(Hit(u+3,v+2));EndGrip(false);
                ChooseBrush(3);StartStroke(Hit(u+1,v+1),false);EndGrip(false);
                check(draftWings.site.FootprintMask(u/2,v/2)==7&&draftWings.site.FootprintMask(u/2+1,v/2+1)==3,"fine rectangle and notch");
                ChooseBrush(0);yield return photo("FineBrush");
                var priorToggle=draftWings;
                ToggleDetail();yield return photo("FullBrush");ToggleDetail();
                check(priorToggle.Same(draftWings),"switching grid preserves the notch");
                var fine=draftWings.site;
                var patches=new SitePatches(fine,size.x,size.y);
                float area=0;
                while(patches.Next(SiteUse.Building,out var part))area+=part.width*part.height;
                check(Mathf.Abs(area-fine.QuarterUnits*(size.x-2)*(size.y-2)/(1024f*fine.floors))<.01f,"exact painted roof area");
                FinishPlan(true);
                check(reviewingRow&&reviewTiles[0].wings.site.Same(fine),"keep detail "+problem);
                if(!reviewingRow)yield break;
                int address=reviewSites[0].address;
                BuyBatch();check(!HasBatch&&tiles[address].wings.site.Same(fine),"buy detail "+rowError);
                string file=Application.temporaryCachePath+"/fine-brush-qa.tide";
                try{
                    WriteSave(file,SnapshotNow());Begin(false,ReadSave(file));Close();SetSpeed(0);
                    check(tiles[address].wings.site.Same(fine)&&Footprint.ValidMap(tiles),"detail survives save and reload");
                }finally{System.IO.File.Delete(file);}
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-drawCornerQA")>=0){
                anchor=Index(50,58);hover=Index(50,65);Commit();anchor=-1;
                Pose(Pos(51,59),145);
                Vector2Int Dot(int x,int y)=>new((50*16+8+x)*100,(58*16+8+y)*100);
                PickTool(2);ZoneMode(3);
                corners.AddRange(new[]{Dot(9,0),Dot(21,0),Dot(21,20),Dot(9,20)});
                FinishOutline();
                check(reviewingRow,"adjacent home "+problem);
                if(!reviewingRow)yield break;
                BuyBatch();
                PickTool(3);ZoneMode(3);
                int before=wallet.Money;
                corners.AddRange(new[]{Dot(0,0),Dot(9,0),Dot(9,20),Dot(28,20),Dot(28,36),Dot(0,36)});
                hover=Index(53,57);Preview();
                check(frontParcels.Count==1&&frontParcels[0].ring.Length==6&&problem==null,"cursor does not add a diagonal "+problem);
                yield return photo("CornerDraw");
                yield return Click(76,-33);
                check(reviewingRow&&wallet.Money==before,"check closes L without buying "+problem);
                if(!reviewingRow)yield break;
                var shop=reviewSites[0];
                check(shop.street%N==50&&shop.street/N>58&&shop.ring.Length==6&&shop.fit.area==628&&rowError==null,"side street and exact notch "+rowError);
                yield return photo("CornerReview");
                yield return Click(76,-33);
                check(!HasBatch&&tiles[shop.address].kind==Kind.Shops&&Footprint.ValidMap(tiles),"shop purchase beside home");
                UndoEdit();
                check(wallet.Money==before&&ParcelBook.For(tiles).sites.Count==1,"undo leaves adjacent home");
                PickTool(3);ZoneMode(3);
                corners.AddRange(new[]{Dot(0,0),Dot(28,0),Dot(28,36),Dot(0,36)});
                FinishOutline();
                check(!reviewingRow&&problem!=null&&corners.Count==4,"overlap rejected without losing corners");
                corners.Clear();
                corners.AddRange(new[]{Dot(0,24),Dot(6,24),Dot(12,24),Dot(12,36),Dot(0,36)});
                FinishOutline();
                check(reviewingRow&&reviewSites[0].ring.Length==4,"12 m square with extra straight dot "+problem);
                if(reviewingRow)yield return Click(160,-33);
                PickTool(3);ZoneMode(3);
                corners.AddRange(new[]{Dot(0,24),Dot(16,40),Dot(0,40),Dot(16,24)});
                FinishOutline();
                check(!reviewingRow&&problem!=null&&corners.Count==4,"crossing edges still rejected");
                corners.Clear();
                corners.AddRange(new[]{Dot(0,24),Dot(16,24),Dot(16,40),Dot(0,40)});
                hover=Index(51,60);frontCursor=FrontageStudy.Position(corners[0]);
                ClickCorner();
                check(reviewingRow&&reviewSites[0].street%N==50,"first dot closes using side street "+problem);
                yield break;
            }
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
