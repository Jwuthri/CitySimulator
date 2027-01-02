#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Phase29(){
            Guard26();
            var t=new Tile{kind=Kind.Shops,level=3,power=true,constructionEra=1};
            var kit=new Haven.Lot(new Geo(),321,3);
            var old=kit.Plate(t);
            var recent=t;recent.constructionEra=3;
            var next=kit.Plate(recent);
            Check(old.pitch>next.pitch&&old.floors==next.floors&&old.width==next.width,"207 stable floor count");
            Check(kit.Plate(t.Finished(new BuildingStyle{wall=2})).pitch==old.pitch,"207 paint");
            CheckGeometry27();
            int lot=Grid.Index(63,60);
            var map=new Tile[Grid.Count];
            for(int i=-1;i<=1;i++){
                map[lot+i]=t;map[lot+i-Grid.N]=new Tile{kind=Kind.Road,level=1};
            }
            Check(StreetCharacter.Joins(map,lot,0,t)==10&&StreetCharacter.Joins(map,lot+1,0,t)==8,"208 mirrored join");
            map[lot-1].build=2;map[lot+1].turns=1;
            Check(StreetCharacter.Joins(map,lot,0,t)==0,"208 exclude rotated or unfinished");
            map[lot+1]=map[lot-Grid.N];map[lot-1]=t;
            Check(Architecture.SideStreets(map,lot,0)==2&&StreetCharacter.Joins(map,lot,0,t)==8,"208 corner");
            foreach(bool far in new[]{true,false}){
                var g=new Geo{low=far,origin=Grid.Pos(63,60)};
                Architecture.Draw(g,t,321,map);
                var mesh=g.Bake();
                try{Check(mesh.vertexCount>0&&mesh.bounds.extents.y>1,"208 mesh");}
                finally{UnityEngine.Object.DestroyImmediate(mesh);}
            }
            int beds=0,tables=0;
            foreach(int width in new[]{26,32,38})foreach(bool tapered in new[]{false,true}){
                var p=CurveParcel.Rectangle(new Vector2Int(808,936),Vector2Int.right,Vector2Int.up,width,34,Grid.Index(51,58));
                if(tapered){p.streetLot=false;p.ring[2].x-=175;}
                Check(p.SurveyShape()==null,"209 survey");p.Assign(p.cells[0]);
                foreach(bool retail in new[]{false,true}){
                    var plan=p.Plan(new Tile{kind=retail?Kind.Shops:Kind.Homes,design=retail?0:2,level=2,
                        blockForm=3,district=new DistrictPlan{min=2,max=4,setback=4}});
                    var shape=p.Envelope(plan);
                    Check(shape!=null&&shape.court&&shape.RoofSupported(),"209 court roof");
                    if(shape.beds!=0){
                        beds++;
                        var bed=shape.Bed((shape.beds&1)!=0?-1:1);
                        Check(shape.Plantable(bed)&&shape.Clearance(bed)>1,"209 planting");
                        var painted=plan;
                        int x=Mathf.FloorToInt(8+16*bed.x/(plan.parcel.Width-2));
                        int z=Mathf.FloorToInt(8+16*bed.y/(plan.parcel.Depth-2));
                        painted.wings.site.PlantAt(x,z,PlantChoice.Clear);
                        Check(!BlockEnvelope.Room(painted,bed,.48f,.91f,true),"209 painted exclusion");
                    }
                    if(shape.hasCafe){
                        tables++;
                        Check(retail&&Transit.LiveTerrace(plan)&&!shape.Inside(shape.cafe)&&
                            BlockEnvelope.Room(plan,shape.cafe,1.43f,.96f,false),"210 measured terrace");
                    }
                    var g=new Geo();
                    new Haven.Lot(g,311,2,plan.design).BlockBuilding(shape,plan,false,p);
                    var mesh=g.Bake();UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
            Debug.Log($"Phase29 fitted {beds} gardens and {tables} terraces across 12 sites");
            Check(beds>0&&tables>0,"209–210 usable space");
            var firm=new Operations{firstShift=32,lastShift=68,Crew=new Workforce{Hired=2}};
            Check(Transit.Serving(t,firm,12)&&!Transit.Serving(t,firm,18)&&Transit.TerraceOpening(0,1,0)==0,"210 service");
            firm.Crew.Absent=2;Check(!Transit.Serving(t,firm,12),"210 no staff");
            Check(Transit.Bell(480,480,900)==1&&Transit.Bell(904,480,900)>.8f&&Transit.Bell(600,480,900)==0,"211 school");
            Check(StreetCharacter.Palette(Grid.Pos(40,54))==StreetCharacter.Palette(Grid.Pos(41,54))&&
                StreetCharacter.Palette(Grid.Pos(40,54))!=StreetCharacter.Palette(Grid.Pos(72,54)),"212 local palette");
            for(byte era=1;era<=3;era++){
                int day=era==1?1:era==2?1080:2520;
                var plots=NewBuildingChecks.Plots();
                int shop=Array.FindIndex(plots,p=>p.kind==Kind.Shops);
                plots[shop].build=1;plots[shop].level=1;
                using var town=new CitySim(plots,64,new CityState{Money=50000000,Day=day-1});
                town.Step();
                Check(town.Tiles[shop].build==0&&town.Tiles[shop].constructionEra==era,"212 completion "+day);
            }
            var history=new MapHistory(4);
            var looks=new Tile[4];
            for(byte i=0;i<4;i++){looks[i]=t;looks[i].constructionEra=i;looks[i].shellSetback=2;}
            history.NoteAll(looks,0);
            var copy=MapHistory.Open(history.Pack(),4);
            for(int i=0;i<4;i++){
                var read=copy.Build(copy.Standing()[i],i,out _);
                Check(read.constructionEra==i&&read.shellSetback==2,"212 history");
            }
            Check(JsonUtility.FromJson<Tile>("{}").constructionEra==0,"212 old save");
            t.value=85;
            Check(StreetCharacter.Upkeep(t)==StreetCharacter.State.Thriving,"213 thriving");
            t.condition.damage=20;
            Check(StreetCharacter.Upkeep(t)==StreetCharacter.State.Faded,"213 damage");
            t.condition.damage=0;t.condition.repaired=true;
            Check(StreetCharacter.Upkeep(t)==StreetCharacter.State.Restored,"213 repair");
            t.condition.finishMonths=12;
            Check(StreetCharacter.Upkeep(t)==StreetCharacter.State.Thriving,"213 finish ageing");
            var shortLog=new System.Collections.Generic.List<NeighborhoodPoint>{new(){day=90},new(){day=210}};
            Check(CitySim.ComparisonStart(shortLog)==0,"214 young town");
            shortLog.Add(new NeighborhoodPoint{day=3810});
            Check(CitySim.ComparisonStart(shortLog)==1,"214 full decade");
            var wall=Geo.C(0x906d4e,25);var trim=Geo.C(0x243647,19);
            StreetCharacter.Finish(t,Vector3.zero,ref wall,ref trim);
            Check(wall.a==25&&trim.a==19&&!StreetCharacter.Local(t.Finished(new BuildingStyle{wall=3})),
                "213 material tags and custom paint");
            NeighborhoodChecks.Run();
            HistoryChecks.Run();
            Debug.Log("Phase29 architecture, activity and history checks passed");
        }
        public static void Decade29(){
            Guard26();
            var old=Bay.Generated;
            var host=new GameObject("Inactive neighbourhood history study");
            host.SetActive(false);
            try{
                var mayor=host.AddComponent<Mayor>();
                string folder=Environment.GetEnvironmentVariable("TIDE29")??Folder;
                Directory.CreateDirectory(folder);
                using var log=new StreamWriter(Path.Combine(folder,"decade.csv")){AutoFlush=true};
                log.WriteLine("layout,zone,day,people,homes,households,buildings,levels,firms,closed,staff,posts,rent,income,cash,residual");
                foreach(bool homes in new[]{false,true})mayor.Observe29(homes,log);
                Debug.Log("Phase29 decade checks passed");
            }finally{Bay.Generated=old;UnityEngine.Object.DestroyImmediate(host);}
        }
    }

    public sealed partial class Mayor {
        internal void Observe29(bool homes,StreamWriter log,Action<CitySim,int> monthly=null){
            Bay.Generated=new GeneratedMap(new Landscape{version=1,seed=182,layout=3});
            using var town=new CitySim(Bay.Generated.tiles,Grid.N,CityState.Founded());
            sim=town;earth=EarthField.For(tiles);works=new WorkPlan();heldServices.Clear();
            brush.Clear();frontParcels.Clear();
            using var tube=new MetroNetwork(town,null,false);metro=tube;
            using var trains=new RailNetwork(town,null,false);rail=trains;
            Construct26(true,homes,16,out _,out _);
            var basis=CashBasis.At(wallet);
            int zone=town.NeighborhoodOf(At26(12,21));
            for(int day=1;day<=3630;day++){
                town.Step();
                if(day%30==0)monthly?.Invoke(town,zone);
                if(day%360!=30)continue;
                Verify26(town.Neighborhood(zone,out var p)&&p.day==day,"Missing close "+day);
                log.WriteLine($"{(homes?"homes":"mixed")},{zone},{p.day},{p.people},{p.homes},{p.households},{p.buildings},{p.floors},{p.firms},{p.closed},{p.staff},{p.posts},{p.rent},{p.income},{wallet.Money},{basis.Unexplained(wallet)}");
                Verify26(basis.Unexplained(wallet)==0,"Cash mismatch "+day);
            }
            var history=town.NeighborhoodHistory(zone);
            Verify26(history[CitySim.ComparisonStart(history)].day==30&&history[^1].day==3630,"Decade endpoints");
        }
    }
}
#endif
