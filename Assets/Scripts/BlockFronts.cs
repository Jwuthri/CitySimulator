using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven {
    public sealed partial class Mayor {
        bool pickingFront,paired;
        int frontOption;
        Promenade crossing;
        // Project both ends of each rear seam onto the chosen curb. Preserve the
        // first row, including any individually painted lots, as fixed boundaries.
        bool OppositeFront(int street,int option){
            if(gridReview||paired||(uint)street>=Count||tiles[street].kind!=Kind.Road)return false;
            var road=tiles[street];var origin=Curves.Center(tiles,street);
            var axis=Curves.Curved(road)?
                (Pos(road.curveB%N,road.curveB/N)-Pos(road.curveA%N,road.curveA/N)).normalized:
                (Streets.Links(tiles,street%N,street/N)&10)!=0?Vector3.right:Vector3.forward;
            bool curved=Curves.Curved(road)&&road.curveC!=road.curveA;
            var normal=new Vector3(axis.z,0,-axis.x);
            int original=reviewSites.Count;
            var oldUndo=undoStreet;
            RememberStreet();
            if(option==2&&!ReserveWalk(origin,normal,road.RoadWidth*.5f,road,curved)){
                undoStreet();undoStreet=oldUndo;return false;
            }
            surveyLand=TitleArea()+passageArea;
            fittingGap=true;
            try{
                for(int i=0;i<original;i++){
                    var p=reviewSites[i];
                    var l=p.Point(p.ring.Length-1);var r=p.Point(p.Last+1);
                    if(p.free&&p.ring.Length>4){
                        // Project the deepest usable rear segment, excluding
                        // chamfers and side edges at the corner.
                        var front=(p.Point(1)-p.Point(0)).normalized;
                        var into=Vector3.ProjectOnPlane(p.frame-p.Portal,front).normalized;
                        float best=0;
                        for(int k=2;k<p.ring.Length-1;k++){
                            var u=p.Point(k);var v=p.Point(k+1);
                            float depth=Min(Vector3.Dot(u-p.Portal,into),Vector3.Dot(v-p.Portal,into));
                            if(depth<=best||Vector3.Dot(u-v,front)<12)continue;
                            best=depth;r=u;l=v;
                        }
                        if(best==0)continue;
                    }
                    var dir=((l+r)-(p.Point(0)+p.Point(p.Last))).normalized;
                    if(option==2&&p.free&&!p.RectangleShape){
                        // The rear midpoint of a tapered property is off axis.
                        // Project along the passage so the back row stays clear.
                        var edge=p.Point(1)-p.Point(0);
                        dir=Vector3.ProjectOnPlane(dir,edge).normalized;
                    }
                    float dot=Vector3.Dot(normal,dir);
                    if(Abs(dot)<.65f)continue;
                    float curb=road.RoadWidth*.5f+(Curves.Curved(road)?.2f:0);
                    Vector3 ProjectEnd(Vector3 q)=>q+dir*((Vector3.Dot(origin-q,normal)-Sign(dot)*curb)/dot);
                    var a=ProjectEnd(l);var b=ProjectEnd(r);
                    if(curved&&(!CurbHit(road,l,dir,out a)||!CurbHit(road,r,dir,out b)))continue;
                    if(Min(Vector3.Dot(a-l,dir),Vector3.Dot(b-r,dir))<12)continue;
                    // A return row may already own part of this strip.
                    // Clip its projection along the adjoining title boundary.
                    var across=(r-l).normalized;
                    for(int k=0;k<original;k++){
                        if(k==i)continue;
                        var neighbor=reviewSites[k];
                        float lo=float.MaxValue,hi=float.MinValue,near=float.MaxValue,far=float.MinValue;
                        foreach(var point in neighbor.ring){
                            var v=new Vector3(point.x*.01f,0,point.y*.01f)-l;
                            float along=Vector3.Dot(v,across),deep=Vector3.Dot(v,dir);
                            lo=Min(lo,along);hi=Max(hi,along);near=Min(near,deep);far=Max(far,deep);
                        }
                        float span=(r-l).magnitude;
                        if(far<.1f||near>Vector3.Distance(a,l)||hi<=.01f||lo>=span-.01f)continue;
                        if(lo<=.01f&&hi>=span-.01f){l=r;break;}
                        if(lo<=.01f){float t=Clamp01(hi/span);l=Vector3.Lerp(l,r,t);a=Vector3.Lerp(a,b,t);}
                        else if(hi>=span-.01f){float t=Clamp01(lo/span);r=Vector3.Lerp(l,r,t);b=Vector3.Lerp(a,b,t);}
                    }
                    if((l-r).sqrMagnitude<.01f)continue;
                    surveyLand+=RoundToInt((Vector3.Cross(a-l,r-l).magnitude+Vector3.Cross(r-b,a-b).magnitude)*.5f);
                    if(option==3&&i==rowIndex){
                        if(FixedTitle(i)||curved)continue;
                        var path=new List<Vector2Int>();
                        JoinPath(tiles,path,Promenade.Snap(p.Portal-dir*2));
                        JoinPath(tiles,path,Promenade.Snap((a+b)*.5f+dir*2));
                        var way=new Promenade{points=path.ToArray()};
                        if(way.Survey(tiles)==null){crossing=way;passageArea=RoundToInt(p.FrontMetres*Vector3.Distance(a,p.Point(0)));}
                        continue;
                    }
                    int parts=option==0&&p.FrontMetres>=28?2:1;
                    for(int j=0;j<parts;j++){
                        Vector2Int Cut(Vector3 u,Vector3 v,int k)=>FrontageStudy.Cm(Vector3.Lerp(u,v,k/(float)parts));
                        var ring=new[]{Cut(a,b,j+1),Cut(a,b,j),Cut(l,r,j),Cut(l,r,j+1)};
                        var lot=new CurveParcel{free=true,ring=ring};
                        if(!EndFits(lot,rowBase)||crossing!=null&&crossing.Overlaps(lot))continue;
                        var attached=tiles[lot.street];
                        if(Curves.Curved(road)?!lot.Parent(road):Curves.Curved(attached)||
                           Abs(Vector3.Dot(Curves.Center(tiles,lot.street)-origin,normal))>.1f)continue;
                        var model=lot.DistrictModel(tiles,rowBase);
                        var access=new ParkingLot(lot.address,model,lot.street,lot.fit.yaw,lot);
                        if(access.fromStreet==null||access.bays.Count!=access.usable)continue;
                        reviewSites.Add(lot);reviewTiles.Add(model);
                    }
                }
            }finally{fittingGap=false;}
            if(reviewSites.Count==original||option>=2&&crossing==null){
                undoStreet();undoStreet=oldUndo;return false;
            }
            if(crossing!=null){
                if(option==3){reviewSites.RemoveAt(rowIndex);reviewTiles.RemoveAt(rowIndex);}
                if(PathConflict()){undoStreet();undoStreet=oldUndo;return false;}
            }
            paired=true;rowIndex=reviewSites.Count-1;ReviewQuote();return true;
        }
        bool PathConflict(){
            if(crossing==null)return false;
            if(crossing.Survey(tiles)!=null)return true;
            foreach(var site in reviewSites)if(crossing.Overlaps(site))return true;
            return false;
        }

        int surveyLand;
        int GapLand(out int protectedLand){
            protectedLand=0;int area=0;
            foreach(var gap in heldGaps){
                int m=RoundToInt((gap.a-gap.b).magnitude*gap.depth.magnitude);
                area+=m;
                if(gap.reason=="Occupied frontage"||gap.reason=="Existing street or building"||gap.reason=="Protected landmark")protectedLand+=m;
            }
            foreach(var bend in heldBends)area+=RoundToInt(bend.area);
            return area;
        }
        // Recess the garden behind the original front edge. The frontage
        // and the inscribed building rectangle keep their original dimensions.
        bool YardFits(int i,CurveParcel garden){
            if(garden==null||bankPoints.Exists(q=>garden.Contains(Promenade.World(q)))||heldFace!=null&&!heldFace.Allows(garden,tiles)||FixedTitle(i)||reviewTiles[i].kind!=Kind.Homes||
               ParcelConflict(tiles,ParcelBook.For(tiles),garden)!=null||
               reviewSites.Exists(s=>s!=reviewSites[i]&&garden.Overlaps(s))||
               skipped.Exists(s=>s.site!=null&&garden.Overlaps(s.site))||
               garden.cells.Exists(c=>metro.Overhead(c)||rail.Overhead(c)||tiles[c].metroStop))return false;
            var t=reviewTiles[i];t.parcel=garden.fit;
            return BoundaryIssue(garden,t)==null;
        }
        int[] yardAreas;
        CurveParcel TryGarden(int index,int side){
            if(FixedTitle(index))return null;
            for(int width=8;width>=4;width-=2){
                var garden=reviewSites[index].WithYard(tiles,width,side,1);
                if(YardFits(index,garden))return garden;
            }
            return null;
        }
        bool YardEdit(int gapIndex=-1,bool share=false,int side=0){
            if(gridReview||paired||crossing!=null)return false;
            var changes=new List<(int index,CurveParcel site)>();
            int i=rowIndex;
            if(gapIndex<0){
                var old=reviewSites[i];CurveParcel garden=null;
                if(old.yardOrigin!=null){
                    garden=old.yardOrigin.WithYard(tiles,old.yardWidth,old.yardSide,(byte)((old.yardPlant+1)%3));
                    if(garden==null)return false;
                }else{
                    garden=TryGarden(i,side);
                    if(garden==null)return false;
                }
                changes.Add((i,garden));
            }else{
                var gap=heldGaps[gapIndex];var delta=gap.b-gap.a;
                int span=RoundToInt(delta.magnitude);
                if(span<2||span>32||share&&span<4)return false;
                for(int step=0;step<reviewSites.Count;step++){
                    i=(rowIndex+step)%reviewSites.Count;
                    var old=reviewSites[i];if(!old.RectangleShape)continue;
                    int sign=old.ring[1]==gap.a*100?1:old.ring[0]==gap.b*100?-1:0;
                    if(sign==0||Vector2.Dot(old.ring[1]-old.ring[0],delta)<=0||
                       Vector2.Dot(old.ring[2]-old.ring[1],gap.depth)<=0)continue;
                    int width=share?(sign>0?span/2:span-span/2):span;
                    var garden=old.WithYard(tiles,width,sign,1);
                    if(!YardFits(i,garden)||changes.Exists(c=>garden.Overlaps(c.site)))continue;
                    changes.Add((i,garden));if(!share||changes.Count==2)break;
                }
                if(changes.Count!=(share?2:1))return false;
            }
            RememberStreet();
            if(gapIndex>=0)heldGaps.RemoveAt(gapIndex);
            foreach(var (index,site) in changes){
                var t=reviewTiles[index];t.parcel=site.fit;reviewSites[index]=site;reviewTiles[index]=t;
            }
            rowIndex=changes[0].index;ReviewQuote();
            if(rowError!=null){undoStreet();return false;}
            return true;
        }
        bool JoinGarden(int index)=>YardEdit(index);
        bool PaintYard(int point){
            var old=reviewSites[rowIndex];
            var p=old.yardOrigin.WithYard(tiles,old.yardWidth,old.yardSide,old.yardPlant);
            if(p==null||p.gardenPoints.Length!=old.gardenPoints.Length)return false;
            p.yardMarks=new byte[p.gardenPoints.Length];
            for(int i=0;i<p.yardMarks.Length;i++)p.yardMarks[i]=old.YardAt(i);
            p.yardMarks[point]=(byte)((old.YardAt(point)+1)%3);
            RememberStreet();reviewSites[rowIndex]=p;
            ReviewQuote();return true;
        }
        int fillStart,fillEnd;
        (int total,int titles,int streets,int protectedArea,int open)? fillArea;
        // Classify centres on a one-metre grid. Two overlapping gap annotations
        // can describe one piece of ground, so adding their areas is unsafe.
        (int total,int titles,int streets,int protectedArea,int open) MeasureFill(){
            if(fillArea.HasValue)return fillArea.Value;
            var lo=Vector2Int.Min(Coord(fillStart),Coord(fillEnd));
            var hi=Vector2Int.Max(Coord(fillStart),Coord(fillEnd));
            int total=0,land=0,roads=0,blocked=0;
            var cells=new HashSet<int>();var book=ParcelBook.For(tiles);
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++)cells.Add(Index(x,z));
            foreach(var p in reviewSites)foreach(int cell in p.cells)cells.Add(cell);
            var owned=new HashSet<int>();
            void Cover(CurveParcel p){
                var ring=System.Array.ConvertAll(p.ring,q=>new Vector3(q.x*.01f,0,q.y*.01f));
                foreach(int cell in p.cells){
                    var middle=Pos(cell%N,cell/N);
                    for(int i=0;i<256;i++){
                        var q=middle+new Vector3(i%16-7.5f,0,i/16-7.5f);
                        if(InWedge(ring,q,0))owned.Add(cell*256+i);
                    }
                }
            }
            foreach(var p in reviewSites)Cover(p);
            var titleCells=owned;owned=new HashSet<int>();
            var visited=new HashSet<int>();
            foreach(int cell in cells)if(book.At(cell,out var sites))foreach(var site in sites)if(visited.Add(site.address))Cover(site);
            foreach(int cell in cells){
                var t=tiles[cell];int x=cell%N,z=cell/N;
                bool inside=heldFace!=null?heldFace.land.Contains(cell):x>=lo.x&&x<=hi.x&&z>=lo.y&&z<=hi.y;
                bool unavailable=t.land!=Land.Plain||t.kind!=Kind.Empty&&t.kind!=Kind.Road&&!t.parcel.Active||Bay.Protected(cell);
                for(int i=0;i<256;i++){
                    int key=cell*256+i;
                    if(titleCells.Contains(key)){land++;total++;continue;}
                    if(!inside)continue;
                    total++;
                    if(unavailable||owned.Contains(key))blocked++;
                    else if(t.kind==Kind.Road)roads++;
                }
            }
            fillArea=(total,land,roads,blocked,total-land-roads-blocked);
            return fillArea.Value;
        }
        void LandSheet(float x,float y){
            int land=TitleArea(),gap=GapLand(out int reserved);
            int total=(paired?surveyLand:land+passageArea)+gap;
            void Amount(int k,string label,int metres){
                Txt(R(x,y+k*32,175,26),label,14,TypeInk);
                Txt(R(x+165,y+k*32,132,26),$"{metres:N0} m²",15,AccentInk,true,2);
            }
            if(reviewFill&&!gridReview&&fillStart>=0&&fillEnd>=0&&!paired&&crossing==null){
                var area=MeasureFill();
                Amount(0,"Fill · 1 m samples",area.total);
                Amount(1,"Private titles",area.titles);Amount(2,"Road reserve",area.streets);
                Amount(3,"Existing / protected",area.protectedArea);Amount(4,"Open ground",area.open);
            }else{
            Amount(0,"Surveyed incl. gaps",total);
            Amount(1,"Private titles",land);Amount(2,"Public passage",passageArea);
            Amount(3,"Protected gaps",reserved);
            Amount(4,"Unused (estimate)",Max(0,total-land-passageArea-reserved));
            }
            if(crossing!=null)Txt(R(x,y+168,300,28),$"{crossing.Breadth} m walk · {passageArea} m² reserved · {Money(crossing.Price)}",14,TypeInk);
            if(!gridReview&&!paired&&crossing==null&&reviewTiles[rowIndex].kind==Kind.Homes){
                var yard=reviewSites[rowIndex];
                if(yard.gardenPoints!=null){
                    for(int i=0;i<yard.gardenPoints.Length;i++){
                        var v=Project(yard.gardenPoints[i]);
                        if(v.x<24||v.x>x-30||v.y<100||v.y>H-98)continue;
                        byte mark=yard.YardAt(i);
                        var dot=R(v.x-7,v.y-7,14,14);
                        Fill(dot,mark==1?Mint:mark==2?Gold:Ink,7);Outline(dot,White,7);
                        if(Action(dot,"Change planting · Tree / shrub / lawn")){PaintYard(i);return;}
                    }
                }
                if(yard.yardOrigin!=null){
                    if(PlannerButton(R(x,y+165,300,32),$"Lot {rowIndex+1}  +{yard.fit.area-yard.yardOrigin.fit.area} m²  ·  {yard.gardenPoints.Length} planting spots  ›"))YardEdit();
                }else if(FixedTitle(rowIndex))Txt(R(x,y+165,300,32),"Fixed boundary · keep ground open",14,SecondaryInk);
                else{
                    if(yardAreas==null){
                        yardAreas=new int[3];
                        for(int side=-1;side<=1;side++){
                            var garden=TryGarden(rowIndex,side);
                            if(garden!=null)yardAreas[side+1]=garden.fit.area-yard.fit.area;
                        }
                    }
                    int available=(yardAreas[0]>0?1:0)+(yardAreas[1]>0?1:0)+(yardAreas[2]>0?1:0);
                    if(available==0)Txt(R(x,y+165,300,32),"No clear yard edge · keep ground open",14,SecondaryInk);
                    int at=0;
                    for(int k=0;k<3;k++){
                        if(yardAreas[k]==0)continue;
                        string edge=k==0?"Left":k==1?"Rear":"Right";
                        float width=303f/available;
                        if(PlannerButton(R(x+at++*width,y+165,width-3,32),$"{edge} +{yardAreas[k]} m²")){
                            if(!YardEdit(side:k-1))Notify("Ground changed · review boundary");
                            return;
                        }
                    }
                }
            }
            if(heldGaps.Count>0){
                int i=heldGaps.Count-1;
                Txt(R(x,y+204,300,24),$"{(heldGaps[i].a-heldGaps[i].b).magnitude:0} m · {heldGaps[i].reason}",14,TypeInk,true);
                if(PlannerButton(R(x,y+237,143,33),"Fit a title")){seamUnlocked=true;FitGap(i);return;}
                if(PlannerButton(R(x+150,y+237,150,33),"Attach garden")){
                    if(!JoinGarden(i))Notify("Need a clear strip beside an unlocked home");return;
                }
                if(!paired&&PlannerButton(R(x+150,y+276,150,33),"Split garden")){
                    if(!YardEdit(i,true))Notify("Need two unlocked homes");return;
                }
                if(!paired&&PlannerButton(R(x,y+276,143,33),"Spread width")){
                    seamUnlocked=true;if(!SpreadGap(i))Notify("Keep two unpainted neighbors clear");
                }
            }
            if(PlannerButton(R(x,y+320,300,33),heldGaps.Count>0?"Keep gap open  ·  Return":"Keep layout  ·  Return to lots"))blockTab=0;
        }
        int TitleArea(){
            int area=0;
            foreach(var p in reviewSites)if(p!=null)area+=p.fit.area;
            return area;
        }
        bool issueList;
        int issuePage,issueGroup,reviewUpkeep;
        readonly List<int> matchingTitles=new();
        int TitleState(int i)=>i==rowProblem?2:QuotePermit(i) switch{
            Permit.Ready or Permit.Review=>0,var p=>NoMarket(p)?1:2};
        int blockTab;
        bool foldBlock;
        bool BlockInspector(float x,float y){
            int n=reviewSites.Count;
            PlannerSheet(R(x,y,328,foldBlock?104:545));
            x+=14;
            Txt(R(x,y+6,251,25),$"Buying {n}   ·   {Money(rowBill+(works.active?orderQuote.price:0))}",16,TypeInk,true);
            int people=0,jobs=0;
            foreach(var plan in reviewTiles){
                var live=plan;live.level=1;
                if(live.kind==Kind.Homes)people+=Catalog.Capacity(live);
                jobs+=Catalog.JobCapacity(live);
            }
            Txt(R(x,y+32,268,25),$"Capacity  {people} residents · {jobs} jobs · {Money(reviewUpkeep+(works.active?orderQuote.monthly:0))}/mo",13,SecondaryInk);
            if(PlannerButton(R(x+252,y+13,48,35),foldBlock?"Open":"Hide"))foldBlock=!foldBlock;
            if(foldBlock){
                if(PlannerButton(R(x,y+61,300,32),rowError==null?"Review purchase":"Resolve · "+rowError)){
                    foldBlock=false;blockTab=rowError==null?6:1;issueGroup=2;issuePage=0;
                }
                return true;
            }
            if(PlannerButton(R(x+240,y+61,60,31),"Stage",blockTab==6)){blockTab=6;works.pick=0;}
            for(int k=0;k<4;k++)
                if(PlannerButton(R(x+k*60,y+61,59,31),k==0?"Lots":k==1?"Issues":k==2?"Supply":"Costs",blockTab==k)){
                    blockTab=k;issueList=k==1;
                }
            y+=101;
            if(blockTab==0)return false;
            if(blockTab==1){
                matchingTitles.Clear();
                for(int i=0;i<n;i++)if(TitleState(i)==issueGroup)matchingTitles.Add(i);
                for(int k=0;k<3;k++){
                    int count=0;for(int i=0;i<n;i++)if(TitleState(i)==k)count++;
                    string label=k==0?"Fit":k==1?"Market":"Blocked";
                    if(PlannerButton(R(x+k*101,y,98,34),label+" "+count,issueGroup==k)){
                        issueGroup=k;issuePage=0;return true;
                    }
                }
                int pages=Max(1,(matchingTitles.Count+4)/5);
                issuePage=Clamp(issuePage,0,pages-1);
                for(int k=0;k<5&&issuePage*5+k<matchingTitles.Count;k++){
                    int i=matchingTitles[issuePage*5+k];
                    string name=i==rowProblem?"Check site":QuotePermit(i)==Permit.Both?"Power and water":QuotePermit(i).ToString();
                    if(PlannerButton(R(x,y+45+38*k,300,35),$"Lot {i+1}    ·    {name}",i==rowIndex)){
                        rowIndex=i;ReviewQuote();
                    }
                }
                if(PlannerButton(R(x,y+240,46,32),"‹"))issuePage=Max(0,issuePage-1);
                Txt(R(x+52,y+240,195,32),matchingTitles.Count==0?"No matching lots":$"Page {issuePage+1} / {pages}",14,TypeInk,true,1);
                if(PlannerButton(R(x+254,y+240,46,32),"›"))issuePage=Min(pages-1,issuePage+1);
                if(PlannerButton(R(x,y+288,146,34),"Find lot "+(rowIndex+1)))FindProposal();
                if(PlannerButton(R(x+152,y+288,148,34),"Edit lot"))blockTab=0;
                Txt(R(x,y+331,300,25),rowDetail,14,TypeInk);
            }else if(blockTab==2)SupplySheet(x,y);
            else if(blockTab==5)LandSheet(x,y);
            else if(blockTab==8)FitSheet(x,y);
            else if(blockTab==9)MixSheet(x,y);
            else if(blockTab==10)SchoolSheet(x,y);
            else if(blockTab==11)BidSheet(x,y);
            else if(blockTab==12)OfferSheet(x,y);
            else if(blockTab==13)PlanBalance(x,y);
            else if(blockTab==14)FitUtilities(x,y);
            else if(blockTab==15)CrewSheet(x,y);
            else if(blockTab==16)Assumptions(x,y);
            else if(blockTab==6)StageSheet(x,y);
            else if(blockTab==7)CompareUses(x,y,RowId(rowIndex),reviewTiles[rowIndex],reviewSites[rowIndex],true);
            else if(blockTab==4)WorksSheet(x,y);
            else CostSheet(x,y);
            if(rowError!=null&&blockTab!=4&&blockTab!=9)Txt(R(x,y+364,300,24),rowError,13,ErrorInk);
            if(blockTab==12){
                if(PlannerButton(R(x,y+392,300,35),"Leave all deferred"))PickTool(0);
                return true;
            }
            if(PlannerButton(R(x,y+392,146,35),"Cancel"))PickTool(0);
            if(PlannerButton(R(x+152,y+392,148,35),PlannedPayment>0||PlannedRate!=wallet.LandRate?"City choices":works.active?"Buy both":n==1?"Buy lot":"Buy row",rowError==null))ApplyRow();
            return true;
        }
        void FindProposal(){
            goal=reviewSites[rowIndex]?.fit.Center??reviewBoxes[rowIndex].Center;
            goalDistance=Clamp(goalDistance,95,210);
        }
    }
}
