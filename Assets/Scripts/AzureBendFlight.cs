using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator AzureBendFlight(Func<string,IEnumerator> shot,string dir){
            int errors=0;
            void Check(bool ok,string message){
                if(ok)Debug.Log("Azure14 passed "+message);
                else{errors++;Debug.LogError("Azure14 failed "+message);}
            }
            void Aim(Vector3 at,float range,float pitch,float yaw){
                focus=goal=at;distance=goalDistance=range;tilt=goalTilt=pitch;angle=goalAngle=yaw;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Reload(){
                string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                try{WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));SetSpeed(0);Close();}
                finally{if(File.Exists(path))File.Delete(path);}
            }
            SetSpeed(0);Close();clock=11;cycle=false;compactHud=true;largerText=Screen.width<=1280;
            Aim(Pos(54,56)+Vector3.up*4,376,38,-23);yield return null;
            Check(AuditFrontages("Frontages",dir),"Port Azure frontage audit");
            var types=new HashSet<string>();
            var mesh=new Geo();
            using(var file=new StreamWriter(Path.Combine(dir,"BuildingRoles.csv"))){
                file.WriteLine("role,design,private,seed,near,far,vertices");
                void Role(Kind kind,int design,string expected,bool independent=false){
                    var t=new Tile{kind=kind,design=design,level=2,privateSchool=independent,decks=1};
                    string near=null,far=null;int seed=1;
                    for(;seed<=48;seed++){
                        mesh.Clear();mesh.outlet=null;mesh.low=false;Architecture.Draw(mesh,t,seed);
                        near=mesh.buildingKit;
                        if(near!=null||expected==null)break;
                    }
                    mesh.Clear();mesh.outlet=null;mesh.low=true;Architecture.Draw(mesh,t,seed);far=mesh.buildingKit;
                    file.WriteLine($"{kind},{design},{independent},{seed},{near??"local"},{far??"local"},{mesh.Count}");
                    Check(near==far&&mesh.Count>0&&(expected==null?near==null:near!=null&&near.Contains(expected)),
                        $"{kind} {design} {(independent?"private":"")} {near??"local"} / {far??"local"}");
                }
                Role(Kind.Parking,3,"Depot");Role(Kind.Industry,1,"Any");
                Role(Kind.School,1,"Elementary");Role(Kind.School,1,"PrivateElementary",true);
                Role(Kind.School,2,"HighSchool");Role(Kind.School,2,"PrivateHighSchool",true);
                Role(Kind.School,5,"University");Role(Kind.Police,1,"Police");Role(Kind.Clinic,1,"Hospital");
                Role(Kind.Waste,2,"Recycling");Role(Kind.Waste,4,"Landfill");Role(Kind.Power,5,"Gas");
                Role(Kind.Water,1,"Pump");Role(Kind.Water,3,null);Check(mesh.outlet.HasValue,"treatment aerator retained");
                Role(Kind.Water,2,null);Role(Kind.Power,2,null);Role(Kind.Fire,1,null);
            }
            using(var file=new StreamWriter(Path.Combine(dir,"Houses.csv"))){
                file.WriteLine("lot,detail,kind,family,requested,resolved,surface,result");
                int homes=0,placed=0;
                for(int i=0;i<sim.BuildingCount;i++){
                    int lot=sim.BuildingId(i);var t=tiles[lot];if(t.kind!=Kind.Homes||t.build!=0)continue;
                    for(int detail=0;detail<=1;detail++){
                        var g=new Geo{survey=new FrontageAudit(),low=detail!=0,origin=Footprint.At(lot,t).Center};
                        Architecture.Draw(g,t,StyleSeed(lot%N,lot/N),tiles);
                        if(g.buildingKit==null||!g.buildingKit.Contains("House"))break;
                        if(detail==0){homes++;placed+=g.survey.installed.GetValueOrDefault("Facade")+g.survey.installed.GetValueOrDefault("Balcony");}
                        foreach(var r in g.survey.records)file.WriteLine($"{lot},{detail},{r}");
                    }
                }
                Check(homes>0&&placed>0,$"replayed {homes} houses with {placed} wall fittings");
            }
            // Azure 9's 16 houses with Facade markers. Some have since moved
            // to local designs. Replay the archived 1x2, 3x1 and 3x2 modules
            // in isolation, without changing the current addresses.
            using(var file=new StreamWriter(Path.Combine(dir,"OriginalHouses.csv"))){
                file.WriteLine("lot,detail,kind,family,requested,resolved,surface,result");
                int markers=0,fitted=0;
                foreach(int lot in new[]{25139,25140,25142,25146,26169,27177,30767,30775,
                                         30782,32808,34347,34362,34365,35371,35385,36407}){
                    bool narrow=lot<=26169&&lot!=25146;
                    int tier=narrow?2:1;
                    var t=new Tile{kind=Kind.Homes,level=2,income=tier};
                    for(int i=0;i<=1;i++){
                        var g=new Geo{low=i>0,survey=new FrontageAudit()};
                        var house=new Lot(g,StyleSeed(lot%N,lot/N),2,0,tier);
                        house.Modules(t,0,0,narrow?6:15,lot==25146?6:12,2,3.04f,true);
                        foreach(var r in g.survey.records)file.WriteLine($"{lot},{i},{r}");
                        if(i!=0)continue;
                        markers+=g.survey.offered.GetValueOrDefault("Facade");
                        fitted+=g.survey.installed.GetValueOrDefault("Facade");
                    }
                }
                Check(markers==66&&fitted>0,$"archived walls {fitted}/{markers}");
            }
            var original=Architecture.StreetKit;
            try{
                Architecture.StreetKit=false;
                mesh.Clear();var house=new Tile{kind=Kind.Homes,design=3,income=2,level=5};
                Architecture.Draw(mesh,house,122);
                Check(mesh.Count>0&&mesh.buildingKit==null,"local fallback with model library disabled");
            }finally{Architecture.StreetKit=original;}
            int approved=0,blocked=0,custom=0,garages=0;
            for(int seed=1;seed<=28;seed++){
                var t=new Tile{kind=Kind.Homes,level=2,income=1+(seed%3)};
                for(int option=0;option<3;option++){
                    mesh.Clear();mesh.low=false;mesh.survey=new FrontageAudit();
                    t.style=option==1?new BuildingStyle{bands=1}:default;
                    if(option==2){t.wings.site.floors=1;t.wings.site[0,0]=SiteUse.Parking;}
                    var key=new Lot(mesh,seed,2,0,t.income);
                    if(!key.Modules(t,0,0,15,11,2,3.04f,true))continue;
                    if(option==2){
                        foreach(var pair in mesh.survey.rejected)if(pair.Key.EndsWith("/garage"))garages+=pair.Value;
                    }else if(option==1)custom+=mesh.survey.rejected.GetValueOrDefault("Facade/custom glazing");
                    else{
                        approved+=mesh.survey.installed.GetValueOrDefault("Facade");
                        blocked+=mesh.survey.rejected.GetValueOrDefault("Roof/slope or void");
                    }
                }
            }
            Check(approved>0&&blocked>0&&custom>0,$"wall {approved} slope exclusions {blocked} custom glazing exclusions {custom}");
            Check(garages>0,$"garage exclusions {garages}");
            mesh.survey=null;
            // Run real overnight bidding in a small serviced district. Only the
            // initial occupied homes are seeded. Subsequent levels belong to CitySim.
            const int n=128;
            var town=new Tile[n*n];var roots=new List<int>();
            for(int x=2;x<108;x++){
                int road=x+8*n;town[road].kind=Kind.Road;
                for(int k=-4;k<=4;k++){
                    if(Abs(k)<2)continue;
                    int loc=road+k*n;
                    town[loc]=Abs(k)==3||x==2||x==107?new Tile{kind=Kind.Road}:
                         new Tile{kind=Kind.Shops,design=1,level=2};
                }
                if(x==2||x==107){town[road-n].kind=town[road+n].kind=Kind.Road;continue;}
                if(x%16<2){town[road+n]=new Tile{kind=x%16==0?Kind.Power:Kind.Water,level=1};continue;}
                if(x%16<5){town[road+n]=new Tile{kind=x%16==2?Kind.School:x%16==3?Kind.Clinic:Kind.Park,level=1};continue;}
                town[road+n]=new Tile{kind=x%4==1?Kind.Offices:Kind.Shops,level=4};
                if(x%2==1){town[road-n]=new Tile{kind=Kind.Shops,level=3};continue;}
                int id=road-n;var t=new Tile{kind=Kind.Homes,design=6,income=2+x/2%2,level=3,age=240,quality=3};
                t.people=Catalog.Capacity(t);town[id]=t;roots.Add(id);
            }
            using(var district=new CitySim(town,n,new CityState{Money=3000000,HousingRate=300})){
                for(int day=0;day<120&&types.Count<4;day++){
                    district.Step();
                    foreach(int id in roots){
                        var t=town[id];if(t.level<4||t.people<=0)continue;
                        int address=StyleSeed(id%n,id/n);
                        mesh.Clear();mesh.low=false;Architecture.Draw(mesh,t,address);
                        string family=mesh.buildingKit;
                        if(family==null||!family.Contains("HighRise")||!types.Add(family))continue;
                        mesh.Clear();mesh.low=true;Architecture.Draw(mesh,t,address);
                        Check(mesh.buildingKit==family,$"growth day {day+1} lot {id} {t.people} residents {family}");
                    }
                    if(day%30==0)yield return null;
                }
                if(types.Count<4)foreach(int id in roots)Debug.Log($"Azure14 growth {id} level {town[id].level} residents {town[id].people} tier {town[id].income} value {town[id].value} mood {town[id].mood} {district.NextLevel(id,out _)}");
                Check(types.Count==4,"tower families through growth "+types.Count);
            }
            wallet.Money=500000;PickTool(CurveTool);
            int start=Index(99,58);
            foreach(int id in new[]{start,Index(107,62),Index(116,58)}){hover=id;ClickCurve();}
            PickTool(0);
            for(int x=90;x<=98;x++)tiles[Index(x,58)]=new Tile{kind=Kind.Road,level=1};
            tiles[Index(97,57)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(96,57)]=new Tile{kind=Kind.Water,level=1};
            sim.Refresh();view.Changed(true);
            int middle=Index(107,60);
            for(int z=57;z<=63;z++)if(Curves.Curved(tiles[Index(107,z)]))middle=Index(107,z);
            Check(Curves.Curved(tiles[middle]),"bend exists");
            if(!Curves.Curved(tiles[middle]))yield break;
            int balconyCount=0;
            var ids=new List<int>();var signatures=new Dictionary<int,string>();
            bool testedBank=false,testedWay=false;
            foreach(int side in new[]{1,-1}){
                var f=new Curves.Front(default,Vector3.forward*side,middle,.5f);
                var run=new Curves.FrontRun(tiles,f,f,1);
                float origin=run.Length*.5f-72;
                var plots=new List<CurveParcel>();bool same=true;
                for(int j=0;j<8;j++){
                    float a=origin+j*18,b=a+18;
                    var p=run.Slice(tiles,a,b,2400);var reverse=run.Slice(tiles,b,a,2400);
                    if(p==null||reverse==null){same=false;break;}
                    if(j>0)same&=plots[j-1].ring[plots[j-1].Last]==p.ring[0]&&plots[j-1].ring[plots[j-1].Last+1]==p.ring[^1];
                    same&=Array.TrueForAll(p.ring,q=>Array.IndexOf(reverse.ring,q)>=0);
                    plots.Add(p);
                }
                Check(same&&plots.Count==8,"reversed bend "+side+" shared edges");
                if(plots.Count<8)continue;
                var graded=new List<int>();
                foreach(var p in plots){
                    foreach(int cell in p.cells)if(earth.Open(cell)&&!graded.Contains(cell)){
                        var g=earth.GradeAt(cell);g.shift=graded.Count%2==0?.5f:-.75f;earth.Set(g);graded.Add(cell);break;
                    }
                }
                view.Regrade(graded);sim.Refresh();
                int spent=0;
                for(int phase=0;phase<2;phase++){
                    PickTool(2);rowLots=followRoad=true;paintLots=false;preferredSize[2]=Vector2Int.one;
                    lotSettings[2]=LotRules.Preset(2);design[2]=2;
                    frontParcels.Clear();brush.Clear();bendGaps.Clear();
                    for(int j=phase*4;j<phase*4+4;j++){
                        var p=plots[j];
                        string error=AllocateParcel(p,ParcelBook.For(tiles));
                        if(error!=null){Debug.LogError($"Azure14 failed allocate {p.from} {error}");errors++;break;}
                        frontParcels.Add(p);brush.Add(p.address);
                    }
                    if(frontParcels.Count!=4)break;
                    HoldRow();seamUnlocked=true;
                    if(phase==1){
                        string conflict=ParcelConflict(tiles,ParcelBook.For(tiles),plots[0]);
                        Check(conflict!=null&&tiles[plots[0].address].kind==Kind.Homes,"occupied corner protected");
                        float edge=origin+144;
                        if(side<0){
                            var dryTest=run.Slice(tiles,edge,edge+18,2400);
                            Check(dryTest!=null&&ParcelConflict(tiles,ParcelBook.For(tiles),dryTest)=="Waterfront",
                                "waterfront remainder protected");
                            edge=origin;
                        }
                        var end=new Curves.Front(default,Vector3.forward*side,middle,side>0?.92f:run.ParameterAt(edge-25));
                        var rest=new Curves.FrontRun(tiles,f,end,side);
                        var points=rest.Margin(edge,24);
                        heldBends.Add((points,RoundToInt(Abs(rest.target-edge)),Abs(rest.target-edge)*24,"Test remainder",rest,edge));
                        int originalCount=reviewSites.Count;
                        FitBend(0);
                        bool fit=reviewSites.Count==originalCount+1;
                        if(fit)undoStreet();else Debug.Log($"Azure14 gap {rest.target-edge} m on side {side}: {notice}");
                        Check(fit&&reviewSites.Count==originalCount,"residual plot and undo");
                        foreach(bool plant in new[]{false,true}){
                            bool reserved=ReserveBend(0,plant);
                            if(reserved){
                                if(plant)testedBank=true;else testedWay=true;
                                Check(plant?bankPoints.Count>0:crossing!=null&&!PathConflict(),"reserved "+(plant?"bank":"passage"));
                                undoStreet();
                            }else Debug.Log("Azure14 no clearance for "+(plant?"bank":"passage"));
                        }
                    }
                    Debug.Log($"Azure14 quote side {side} stage {phase} bill {rowBill} earth {bendCost} error {rowError}");
                    Aim(plots[phase*4+2].Portal,161,55,-16);yield return shot($"Row{side}-{phase}");
                    int before=wallet.Money,due=rowBill;spent+=bendCost;
                    if(phase==1)heldBends.Clear();
                    ApplyRow();Check(!reviewingRow&&before-wallet.Money==due,"four titles debit");
                    if(reviewingRow){Close();break;}
                    for(int j=phase*4;j<phase*4+4;j++)ids.Add(plots[j].address);
                    if(phase==0){Reload();Check(ParcelBook.For(tiles).sites[plots[0].address].SameQuote(plots[0]),"first four survive reload");}
                }
                Check(spent>0&&graded.TrueForAll(id=>!earth.grades.ContainsKey(id)),"earthwork paid once "+spent);
            }
            Check(testedBank&&testedWay,"bank and passage proposals");
            Check(ids.Count==16,"two occupied rows");
            if(ids.Count==16){
                foreach(int id in ids){
                    var t=tiles[id];t.level=3;t.rules.SetHeight(ref t.wings,t.level);
                    t.people=Min(14,Catalog.Capacity(t));tiles[id]=t;
                }
                sim.Refresh();view.Changed(true);
                int bank=Index(107,65);earth.pools[bank]=new Pool{id=bank,flow=1,remaining=7};
                for(int j=0;j<14;j++)earth.Step();
                earth.Measure();SyncFlood();view.DrawRunoff();
                Check(earth.volume>0&&ids.TrueForAll(id=>tiles[id].power&&tiles[id].water&&tiles[id].connected&&earth.Water(id)==0),"storm and utilities");
                bool DryWalk(int id){
                    var p=ParcelBook.For(tiles).sites[id];
                    var access=new ParkingLot(id,tiles[id],p.street,p.fit.yaw,p,entranceOnly:true);
                    if(access.fromStreet==null)return false;
                    bool Dry(Vector3 at)=>earth.Water(Index(RoundToInt(at.x/Size),RoundToInt(at.z/Size)))==0;
                    for(float d=0;d<access.fromStreet.Length;d+=.5f)
                        if(!Dry(access.fromStreet.Point(d)))return false;
                    return Dry(access.entrance)&&Dry(access.fromStreet.Last);
                }
                Check(ids.TrueForAll(DryWalk),"dry access to each entrance");
                string Identity(int id,bool low){
                    var t=tiles[id];var p=ParcelBook.For(tiles).sites[id];
                    var g=new Geo{survey=new FrontageAudit(),low=low,origin=p.fit.Center,yaw=p.fit.yaw};
                    Architecture.Draw(g,t,StyleSeed(id%N,id/N),tiles);
                    var e=p.Envelope(t);
                    int rails=g.survey.installed.GetValueOrDefault("Balcony");
                    if(!low)balconyCount+=rails;
                    return $"{id} {t.people} {p.street} {e?.doorX:F2}/{e?.doorZ:F2} {g.buildingKit} {string.Join("/",g.survey.sequence)} rails={rails}";
                }
                foreach(int id in ids)signatures[id]=Identity(id,false);
                Check(balconyCount>0,$"fitted balconies on bend {balconyCount}");
                Reload();hideUI=true;cycle=false;
                using var log=new StreamWriter(Path.Combine(dir,"Bends.txt"));
                bool matches=true;int repeated=0;
                foreach(int m in new[]{33,125,376}){
                    string previous=null;
                    foreach(int id in ids){
                        var p=ParcelBook.For(tiles).sites[id];
                        var signature=Identity(id,m==376);log.WriteLine($"{m} {signature}");
                        matches&=signature==signatures[id]&&sim.Frontage(id)==p.street;
                        var family=signature.Substring(signature.IndexOf('/')+1);family=family.Substring(family.IndexOf(' ')+1);
                        family=family.Substring(0,family.LastIndexOf(" rails="));
                        if(previous==family)repeated++;previous=family;
                    }
                    var center=ParcelBook.For(tiles).sites[ids[4]];
                    Aim(center.Portal+Vector3.up*(m==33?5:7),m,m==33?4:38,center.fit.yaw-(m==33?69:23));
                    clock=12;yield return shot("Bend"+m);
                    clock=17.5f;yield return shot("Dusk"+m);
                }
                Check(matches&&repeated==0,$"three ranges reload and local variation repeats {repeated}");
            }
            clock=17.5f;hideUI=true;
            foreach(int lot in new[]{25139,26170}){
                if(tiles[lot].kind!=Kind.Homes)continue;
                foreach(int range in new[]{33,125}){
                    Aim(Footprint.At(lot,tiles[lot]).Center+Vector3.up*3,range,range==33?23:38,view.LotFacing(lot,tiles[lot])-21);
                    yield return shot($"House{lot}-{range}");
                }
            }
            Debug.Log("Azure14 finished "+errors+" errors");
        }
    }
}
