using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator ShopAccessFlight(System.Func<string,IEnumerator> photo,System.Action<bool,string> Check,
            System.Action<float,float,float> Pose,System.Action Reload){
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(1);editLanes=true;draftWidth=6;draftLanes=0x1111;design[1]=0;resurface=false;
            anchor=Index(47,58);hover=Index(59,58);Preview();int cost=price;
            Pose(224,850,929);yield return photo("Eleven68Walk");Commit();PickTool(0);Reload();
            int front=Index(50,58);
            Check(tiles[front].RoadWidth==6&&tiles[front].design==Catalog.Pedestrian&&cost>0,"68 street "+tiles[front].RoadWidth+" cost "+cost);
            Check(sim.LoadingPoint(front,out _)<0,"68 isolated");
            PickTool(1);editLanes=resurface=false;design[1]=0;anchor=Index(46,55);hover=Index(46,60);Preview();Commit();PickTool(0);
            int unload=sim.LoadingPoint(front,out int walk);
            Check(unload==Index(46,58)&&walk==4,"68 unloading "+unload+" steps "+walk);
            int garage=Index(45,58);
            tiles[garage]=new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2};
            sim.Refresh();traffic.Refresh();view.Changed(true);yield return null;yield return null;
            PickTool(3);design[3]=1;freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
            lotSettings[3]=LotRules.Preset(2);lotSettings[3].parking=0;
            FixMetres(new Vector2Int(18,32));anchor=Index(48,59);hover=Index(52,59);Preview();Commit();
            Check(reviewingRow&&walkShop&&loadingStreet>=0,"68 shop "+problem);
            Pose(196,792,935);yield return photo(SixteenQA?"Sixteen108":"Eleven68");
            if(reviewingRow){
                ApplyRow();PickTool(1);resurface=editLanes=true;draftLanes=LaneLayout.Default;draftWidth=12;
                anchor=Index(47,58);hover=Index(59,58);Preview();
                Check(problem!=null,"68 widening conflicts "+problem);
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
                if(SixteenQA)Reload();
                var book=traffic.Parking;
                int house=Index(45,59);
                tiles[house]=new Tile{kind=Kind.Homes,design=1,level=1};sim.Refresh();
                var driver=new Citizen{Id=8811,Travel=TravelMode.Car,Home=house,Work=shop,StartMinute=720,EndMinute=780,Commute=20};
                book.Begin();book.Request(driver,0,true);book.Finish();
                var paid=book.Stay(driver.Id,false);
                Check(paid!=null&&!paid.Missed&&paid.lot.id==garage&&paid.Walk.Length>16,
                    "68 paid visit "+paid?.Walk?.Length+" route "+ParkingRoute(driver)+" garage "+book.facilities.Count);
                if(paid!=null&&!paid.Missed){
                    int money=wallet.Money;wallet.parkingThrough=paid.arrival-.01f;
                    CollectParking(paid.arrival+.01f);CollectParking(paid.arrival+.01f);
                    Check(wallet.Money==money+2,"68 one fee");
                    book.Begin();foreach(var bay in book.Lot(garage).bays)bay.calendar.Add(new ParkingVisit{arrival=0,departure=1440});
                    book.Request(driver,0,true);book.Finish();
                    Check(book.Stay(driver.Id,false)==null&&book.missedByAddress.ContainsKey(shop),"68 no phantom bay");
                }
                int goods=0,local=0;
                for(int day=0;day<18;day++){
                    sim.Step();goods+=sim.Report(shop).Delivered;local+=sim.Report(shop).LocalCases;
                }
                if(SixteenQA){
                    int row=System.Array.FindIndex(wallet.rows,r=>System.Array.IndexOf(r.lots,shop)>=0);
                    if(row>=0){
                        OpenProjects();streetFocus=true;blockPage=row;blockTitle=System.Array.IndexOf(wallet.rows[row].lots,shop);
                        Pose(143,798,947);yield return photo("Sixteen108Shop");
                        detailAddress=shop;traceMode=1;yield return photo("Sixteen108Goods");
                        detailAddress=-1;streetFocus=false;Close();
                    }
                }
                Check(goods>0,"68 stocked "+goods+" local cases "+local+" staff "+Catalog.FilledJobs(tiles[shop]));
                var cut=Index(47,58);var road=tiles[cut];tiles[cut]=default;sim.Refresh();sim.Step();
                Check(sim.LoadingPoint(front,out _)<0&&sim.Report(shop).Delivered==0,"68 closure");
                tiles[cut]=road;sim.Refresh();Check(sim.LoadingPoint(front,out _)>=0,"68 restored");
            }
        }
        IEnumerator PhaseElevenFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Eleven "+(ok?"PASS ":"FAIL ")+label);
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
            string path=Application.temporaryCachePath+"/phase11-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Lots(int start,int end,int width=21,int depth=29,int kind=2,bool follow=true){
                PickTool(kind);design[kind]=2;paintLots=false;rowLots=true;followRoad=follow;holdNextRow=true;
                lotSettings[kind]=LotRules.Preset(2);lotSettings[kind].parking=0;
                FixMetres(new Vector2Int(width,depth));anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            Road();
            void Stretch(int count,bool reverse=false){
                int startCell=count==24?44:48;
                Lots(reverse?56:startCell,reverse?48:startCell+Mathf.RoundToInt(count*10/16f),10,36);
                frontPress=new Vector3(reverse?888:startCell*16,0,944);frontCursor=new Vector3(reverse?768:startCell*16+count*10,0,944);
                var start=Time.realtimeSinceStartupAsDouble;
                Preview();
                Debug.Log($"Eleven preview {count} fronts {(Time.realtimeSinceStartupAsDouble-start)*1000:0.0} ms");
                Check(frontParcels.Count==count,"63 fronts "+frontParcels.Count+" reverse "+reverse+" roads "+frontage.Count+" unused "+unusedStreet+" "+frontageStop);
            }
            Lots(48,63,10,36);frontPress=new Vector3(768,0,944);frontCursor=new Vector3(1008,0,944);Preview();
            Debug.Log($"Eleven original strip roads {frontage.Count} at 63 {tiles[Index(63,58)].land} titles {frontParcels.Count} leftover {unusedStreet}");
            Stretch(8);Stretch(24);Stretch(12,true);Stretch(12);
            int cost=price;int cash=wallet.Money;Commit();
            Check(reviewingRow&&rowBill==cost,"63 review "+rowBill);
            if(reviewingRow){
                Pose(208,862,952);yield return photo("Eleven63");
                var button=Project(reviewSites[3].fit.Center);yield return Press(button.x,button.y);
                Check(rowIndex==3&&wallet.Money==cash,"63 select "+rowIndex);
                rowIndex=3;SkipLot();Check(reviewSites.Count==11&&rowBill<cost,"64 skip");
                yield return photo("Eleven64");ReturnLot(0);Check(rowBill==cost,"64 restore");
                seamUnlocked=true;rowIndex=0;
                bool joined=ShareTerrace();Check(joined&&reviewSites.Count==11,"65 share");
                if(joined){
                    var p=reviewSites[0];var shell=p.Envelope(reviewTiles[0]);
                    Check(shell!=null&&shell.secondDoor-shell.doorX>5,"65 separate thresholds");
                    Pose(110,805,944);yield return photo("Eleven65");
                    ApplyRow();Reload();Check(tiles[p.address].blockForm==4&&wallet.rows[0].lots.Length==11,"65 reload");
                }
            }
            Road();Lots(48,53,21,29);Commit();
            if(reviewingRow&&heldGaps.Count>0){
                int before=reviewSites.Count;seamUnlocked=true;FitGap(0);
                Check(reviewSites.Count==before+1,"64 fit end "+reviewSites.Count);
                if(undoStreet!=null){undoStreet();Check(reviewSites.Count==before,"64 undo");}
                seamUnlocked=true;
                Check(SpreadGap(0)&&heldGaps.Count==0,"64 spread");
                Pose(166,837,944);yield return photo("Eleven64Spread");
            }
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(CurveTool);design[1]=0;editLanes=false;
            foreach(int cell in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=cell;ClickCurve();}
            Lots(46,55,10,28);anchor=Index(46,61);hover=Index(55,61);Preview();Commit();
            Check(reviewingRow&&frontParcels.Count>8,"63 bend "+frontParcels.Count+" "+problem);
            Pose(221,860,973);yield return photo("Eleven63Bend");
            yield return ShopAccessFlight(photo,Check,Pose,Reload);
            Road();Lots(48,54,25,34);Commit();
            if(reviewingRow){
                StyleRow(true);
                rowIndex=1;Check(ChooseForm(1),"66 bar");rowIndex=2;Check(ChooseForm(2),"66 L");
                rowIndex=3;Check(ChooseForm(3),"66 court");rowIndex=0;finishesOpen=true;
                var first=reviewTiles[0];var style=first.style;style.roof=RoofStyle.Solar;
                first.style=style;reviewTiles[0]=first;ReviewQuote();int due=rowBill;
                StoreLayout();Check(savedLayouts[tool].palette.Length==reviewTiles.Count,"66 palette");
                Pose(171,833,951);yield return photo("Eleven66");
                PaintAddress();plantTool=PlantChoice.Tree;int count=0;
                for(int i=0;i<16;i+=3)for(int j=15;j>=0;j-=3){
                    plantVariety=count%3+1;PaintCell(ref draftWings.site,i,j);
                    if(draftWings.site.Variety(i,j)!=0)count++;
                }
                DisplayDesign();Pose(77,draft.Center.x+10,draft.Center.z);yield return photo("Eleven67");
                var grid=draftWings.site;int title=reviewSites[0].address;
                FinishPlan(true);Check(reviewingRow&&count>=3,"67 planting "+count);
                if(!reviewingRow)FinishPlan(false);
                finishesOpen=false;StoreLayout();
                Check(savedLayouts[tool].ground?.Length>0,"67 saved marks");
                CopyGround(false);Check(drawnSites.Count>1,"67 repeated "+drawnSites.Count);
                streetStudy=false;ReviewQuote();Pose(164,831,950);yield return photo("Eleven67Street");
                Check(likelyStarts==0&&permitList.Count==4,"69 utility blockers");
                tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                sim.Refresh();ReviewQuote();rowIndex=3;ReviewQuote();
                Check(likelyStarts>0&&likelyStarts<4,"69 limited demand "+likelyStarts+" "+rowStatus);
                yield return photo("Eleven69");
                streetStudy=true;rowIndex=0;ReviewQuote();
                ApplyRow();Reload();
                Check(tiles[title].style.roof==RoofStyle.Solar&&due==rowBill,"66 reload");
                Check(tiles[title].wings.site.species.Equals(grid.species)&&count>0,"67 saved species");
                tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                for(int i=48;i<=56;i++)tiles[Index(i,57)]=new Tile{kind=Kind.Shops,level=1,design=1};
                sim.Refresh();
                for(int day=0;day<120;day++){
                    sim.Step();
                    if(day==44){int total=wallet.rows[0].now.receipts;Reload();Check(wallet.rows[0].now.receipts==total,"70 reload");}
                    if(day%15==0)yield return null;
                }
                var r=wallet.rows[0];
                long closing=r.opening-r.cost+wallet.paidOperations-r.operating+(wallet.Debt-r.debt)-(wallet.paidInterest-r.interest)+r.reserve-wallet.Reserve+wallet.landProceeds-r.landSales;
                Check(wallet.Money==closing,"70 reconcile "+closing+" actual "+wallet.Money);
                Check(r.now.sold==r.quarter.sold&&r.now.receipts==r.quarter.receipts,"70 no duplicates");
                Check(r.quarter.sold>0&&r.quarter.receipts<=r.cost/4&&r.month.sold<=r.quarter.sold,"70 sold "+r.quarter.sold+" receipts "+r.quarter.receipts+" cost "+r.cost);
                view.Changed(true);OpenProjects();Pose(225,830,950);yield return photo("Eleven70");
                Close();Pose(150,818,951);yield return photo("Eleven66Built");
                Pose(67,789,962);yield return photo("Eleven67Yard");
            }else Check(false,"66 review missing "+problem);
            // Keep utility-free sites waiting for the entire recovery window.
            int singlePrice=-1;
            for(int mode=0;mode<3;mode++){
                Road();Lots(48,49,16,32);holdNextRow=mode==2;
                frontPress=new Vector3(768,0,944);frontCursor=new Vector3(784,0,944);
                if(mode==0){rowLots=followRoad=false;frontCursor=new Vector3(784,0,968);}
                Preview();int quotePrice=price;int opening=wallet.Money;Commit();
                if(reviewingRow)ApplyRow();
                if(wallet.rows==null||wallet.rows.Length!=1){Check(false,"70 missing mode "+mode+" "+problem);continue;}
                if(mode==0)singlePrice=quotePrice;
                Check(quotePrice==singlePrice&&opening-wallet.Money==quotePrice&&wallet.rows[0].lots.Length==1,"70 order "+mode+" cost "+quotePrice+" "+singlePrice);
                int lot=wallet.rows[0].lots[0];
                for(int day=1;day<=120;day++){
                    if(day==91){
                        tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                        tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                        sim.Refresh();
                    }
                    sim.Step();
                    if(day%20==0)yield return null;
                }
                var sale=wallet.rows[0];
                Check(sale.quarter.sold==0&&sale.now.sold==1&&sale.now.receipts==0,"70 late sale "+mode+" sold "+sale.now.sold+" cash "+sale.now.receipts+" level "+tiles[lot].level);
            }
            Debug.Log("Eleven finished");
        }
    }
}
