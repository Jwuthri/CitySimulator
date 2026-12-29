using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator PhaseTenFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Ten "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float range,float x=828,float z=944){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=55;angle=goalAngle=-16;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Road(){
                Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
                PickTool(1);anchor=Index(43,58);hover=Index(65,58);Preview();Commit();anchor=-1;PickTool(0);
            }
            string legacy=System.Environment.GetEnvironmentVariable("PHASE8_LEGACY");
            if(!string.IsNullOrEmpty(legacy)){
                try{Begin(false,ReadSave(legacy));Check(wallet.educationCut==0,"legacy funding");}
                catch(System.Exception e){Check(false,"legacy "+e.Message);}
            }
            string path=Application.temporaryCachePath+"/phase10-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Lots(int start,int end,int width=21,int depth=29,int kind=2,bool follow=true){
                PickTool(kind);design[kind]=2;paintLots=false;rowLots=true;followRoad=follow;holdNextRow=true;
                lotSettings[kind]=LotRules.Preset(2);lotSettings[kind].parking=0;
                FixMetres(new Vector2Int(width,depth));anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            Road();int balance=wallet.Money;
            Lots(48,53,21,29,2,false);int cost=price;Commit();
            Check(reviewingRow&&rowBill==cost&&heldGaps.Count>0,"55 row "+rowBill+" gaps "+heldGaps.Count);
            Pose(176,822,948);yield return photo("Ten55");
            PickTool(0);Check(wallet.Money==balance,"55 cancel");
            PickTool(2);paintLots=true;rowLots=followRoad=false;holdNextRow=true;
            anchor=Index(48,59);hover=Index(55,60);Preview();cost=price;Commit();
            Check(reviewingRow&&rowBill==cost,"55 fill "+cost+" "+rowBill);
            if(reviewingRow){
                ApplyRow();Check(wallet.Money==balance-cost,"55 purchase");
                int id=wallet.rows[0].lots[0];var original=tiles[id];
                var removal=new Edit();removal.ids.Add(id);removal.before.Add(original);
                tiles[id]=default;UpdateTitles(removal,false);tiles[id]=original;
                Check(wallet.rows[0].fees[0]<0,"62 retire before address reuse");
                UpdateTitles(removal,true);Check(wallet.rows[0].fees[0]>0,"62 restore claim");
                UndoEdit();Check(wallet.rows.Length==0&&wallet.Money==balance,"62 undo");
            }
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(CurveTool);design[1]=0;editLanes=false;
            foreach(int cell in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=cell;ClickCurve();}
            Lots(46,55);anchor=Index(46,61);hover=Index(55,61);Preview();Commit();
            bool changed=false;
            if(reviewingRow){
                seamUnlocked=true;
                for(int j=0;j+1<reviewSites.Count&&!changed;j++){
                    rowIndex=j;changed=MoveSeam(1)||MoveSeam(-1);
                }
                if(changed){
                    var a=reviewSites[rowIndex];var b=reviewSites[rowIndex+1];
                    Check(!a.Overlaps(b)&&(a.to==b.from||a.from==b.to),"56 common seam");
                }
            }
            Check(changed,"56 bend "+frontParcels.Count+" "+problem);Pose(205,841,979);yield return photo("Ten56");
            if(changed){undoStreet();Check(reviewSites[0]==resetSites[0],"56 undo");}
            PickTool(0);Lots(46,55,10,28);anchor=Index(46,61);hover=Index(55,61);Preview();
            Check(frontParcels.Count>=6,"57 bend "+frontParcels.Count+" "+frontageStop);
            Road();Lots(48,52,8,36);Check(frontParcels.Count>=6,"57 eight metre "+frontParcels.Count);
            Lots(48,52,10,36);
            frontPress=new Vector3(768,0,944);frontCursor=new Vector3(828,0,944);Preview();Commit();
            Check(reviewingRow&&reviewSites.Count==6,"57 fronts "+reviewSites.Count+" "+problem+" "+frontageStop);
            if(reviewingRow){
                StyleRow(true);Pose(125,813,948);yield return photo("Ten57");
                int n=reviewSites.Count;
                ApplyRow();Reload();Check(ParcelBook.For(tiles).sites.Count==n,"57 independent titles after reload");
            }
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(CurveTool);editLanes=true;draftWidth=6;draftLanes=0x1111;design[1]=0;
            int startPath=Index(43,58);
            foreach(int cell in new[]{startPath,Index(51,62),Index(60,58)}){hover=cell;ClickCurve();}
            Check(tiles[startPath].RoadWidth==6&&tiles[startPath].design==Catalog.Pedestrian,"58 curved walk "+tiles[startPath].RoadWidth);
            PickTool(0);Pose(268,824,957);yield return photo("Ten58Bend");UndoEdit();
            Check(tiles[startPath].kind==Kind.Empty,"58 undo walk");
            PickTool(1);editLanes=true;draftWidth=6;draftLanes=0x1111;design[1]=0;resurface=false;
            anchor=Index(47,58);hover=Index(59,58);Preview();cost=price;
            Pose(224,850,929);yield return photo("Ten58");Commit();PickTool(0);Reload();
            int front=Index(50,58);
            Check(tiles[front].RoadWidth==6&&tiles[front].design==Catalog.Pedestrian&&cost>0,"58 street "+tiles[front].RoadWidth+" cost "+cost);
            Check(sim.LoadingPoint(front,out _)<0,"59 isolated");
            PickTool(1);editLanes=resurface=false;design[1]=0;anchor=Index(46,55);hover=Index(46,60);Preview();Commit();PickTool(0);
            int unload=sim.LoadingPoint(front,out int walk);
            Check(unload==Index(46,58)&&walk==4,"59 unloading "+unload+" steps "+walk);
            int garage=Index(45,58);
            tiles[garage]=new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2};
            sim.Refresh();traffic.Refresh();view.Changed(true);yield return null;yield return null;
            Lots(48,52,18,32,3);Commit();
            Check(reviewingRow&&walkShop&&loadingStreet>=0,"59 shop "+problem);
            Pose(196,792,935);yield return photo("Ten59");
            if(reviewingRow){
                ApplyRow();PickTool(1);resurface=editLanes=true;draftLanes=LaneLayout.Default;draftWidth=12;
                anchor=Index(47,58);hover=Index(59,58);Preview();
                Check(problem!=null,"58 widening conflicts "+problem);
            }
            PickTool(0);
            if(reviewSites.Count>0&&tiles[reviewSites[0].address].kind==Kind.Shops){
                int shop=reviewSites[0].address;
                tiles[shop].level=1;tiles[shop].build=0;
                tiles[Index(45,56)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(45,57)]=new Tile{kind=Kind.Water,level=1};
                tiles[Index(45,60)]=new Tile{kind=Kind.Industry,level=2,design=1};
                for(int j=47;j<=56;j++)tiles[Index(j,57)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                sim.Refresh();
                int goods=0,local=0;
                for(int day=0;day<18;day++){
                    sim.Step();goods+=sim.Report(shop).Delivered;local+=sim.Report(shop).LocalCases;
                }
                Check(goods>0,"59 stocked "+goods+" local cases "+local+" staff "+tiles[shop].jobs);
                var cut=Index(47,58);var road=tiles[cut];tiles[cut]=default;sim.Refresh();sim.Step();
                Check(sim.LoadingPoint(front,out _)<0&&sim.Report(shop).Delivered==0,"59 closure");
                tiles[cut]=road;sim.Refresh();Check(sim.LoadingPoint(front,out _)>=0,"59 restored");
            }
            Road();Lots(48,54,25,34);Commit();
            if(reviewingRow){
                StyleRow(true);var first=reviewTiles[0];var style=first.style;style.roof=RoofStyle.Solar;
                first.style=style;reviewTiles[0]=first;ReviewQuote();int due=rowBill;
                StoreLayout();Check(savedLayouts[tool].palette.Length==reviewTiles.Count,"60 palette");
                Pose(171,833,951);yield return photo("Ten60");
                PaintAddress();plantTool=PlantChoice.Tree;int count=0;
                for(int i=0;i<16;i+=3)for(int j=15;j>=0;j-=3){
                    plantVariety=count%3+1;PaintCell(ref draftWings.site,i,j);
                    if(draftWings.site.Variety(i,j)!=0)count++;
                }
                DisplayDesign();Pose(77,draft.Center.x+10,draft.Center.z);yield return photo("Ten61");
                var grid=draftWings.site;int title=reviewSites[0].address;
                FinishPlan(true);Check(reviewingRow&&count>=3,"61 planting "+count);
                if(!reviewingRow)FinishPlan(false);
                Pose(164,831,950);yield return photo("Ten61Street");
                ApplyRow();Reload();
                Check(tiles[title].style.roof==RoofStyle.Solar&&due==rowBill,"60 reload");
                Check(tiles[title].wings.site.species.Equals(grid.species)&&count>0,"61 saved species");
                tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                for(int i=48;i<=56;i++)tiles[Index(i,57)]=new Tile{kind=Kind.Shops,level=1,design=1};
                sim.Refresh();
                for(int day=0;day<90;day++){
                    sim.Step();
                    if(day==44){int total=wallet.rows[0].now.receipts;Reload();Check(wallet.rows[0].now.receipts==total,"62 reload");}
                    if(day%15==0)yield return null;
                }
                var r=wallet.rows[0];
                Check(r.quarter.sold>0&&r.quarter.receipts<=r.cost/4&&r.month.sold<=r.quarter.sold,"62 sold "+r.quarter.sold+" receipts "+r.quarter.receipts+" cost "+r.cost);
                view.Changed(true);OpenProjects();Pose(225,830,950);yield return photo("Ten62");
                Close();Pose(150,818,951);yield return photo("Ten60Built");
                Pose(67,789,962);yield return photo("Ten61Yard");
            }else Check(false,"60 review missing "+problem);
            Debug.Log("Ten finished");
        }
    }
}
