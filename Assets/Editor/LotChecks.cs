using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class LotChecks
    {
        static void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException("Lot check failed. "+label);
        }
        static void Planning(){
            var rules=LotRules.Preset(1);
            rules.bands=5; // Low and high income.
            var t=new Tile{kind=Kind.Homes,design=6,rules=rules,wings=rules.Layout(1,6)};
            Check(t.wings.Valid() && ParkingRows.Count(t.wings.site,16,16)>0,"usable parking beside wings");
            var saved=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(t));
            Check(saved.rules.maxFloors==3 && saved.rules.bands==5 && saved.wings.Same(t.wings),"save lot rules");
            Check(default(LotRules).Levels==5,"legacy growth");
            const int n=24,home=11*n+11;
            var town=new Tile[n*n];
            town[home]=saved;
            for(int x=2;x<22;x++){
                town[12*n+x].kind=Kind.Road;
                if(x>=7 && x<=15){
                    town[13*n+x]=new Tile{kind=Kind.Shops,level=4};
                    if(x!=11)town[11*n+x]=new Tile{kind=Kind.Shops,level=4};
                }
            }
            town[home-6].kind=Kind.Power;town[home-5].kind=Kind.Water;
            town[home+n*3].kind=Kind.Park;town[home+n*3+1].kind=Kind.School;
            using var sim=new CitySim(town,n);
            int peak=0,seen=0;var met=new HashSet<int>();
            for(int day=0;day<720;day++){
                sim.Step();
                var h=town[home];
                Check(h.level<=3 && h.potential<=3 && h.wings.Tallest<=3 && Architecture.Storeys(h)<=3,"three-storey limit");
                peak=Math.Max(peak,h.level);
                // Who moves in counts. A promotion at work can come later.
                for(int j=0;j<h.people;j++)if(sim.TryResident(home,j,out var c)&&met.Add(c.Id))seen|=1<<(c.IncomeTier-1);
            }
            Check(peak==3 && seen==5,$"growth and income mix (level {peak}, mask {seen})");
            Debug.Log("Haven lot planning checks passed. 720 days, high-rise capped at three, income mask and save verified.");
        }
        static void Styles(){
            var geo=new Geo();
            var look=new BuildingStyle{wall=1,trim=2,roof=RoofStyle.Hip,ground=Facade.Piers,middle=Facade.Ribbon,top=Facade.Frames};
            Check(default(Tile).style.Key==0 && look.Valid && look.Floor(0,1)==Facade.Piers &&
                look.Floor(1,3)==Facade.Ribbon && look.Floor(2,3)==Facade.Frames,"floor styles and legacy defaults");
            foreach(var kind in new[]{Kind.Homes,Kind.Shops,Kind.Offices,Kind.Industry,Kind.School,Kind.Clinic})
            foreach(bool small in new[]{false,true}){
                var tile=new Tile{kind=kind,design=2,level=3};
                if(!small){
                    tile.lotWidth=2;tile.lotDepth=3;
                    tile.rules=LotRules.Preset(2);tile.wings=tile.rules.Layout(5,2);
                }
                var original=tile;
                tile.style=look;
                Check(original.style.Key==0 && tile.style.Key==look.Key && Catalog.Capacity(tile)==Catalog.Capacity(original)
                    && tile.wings.Same(original.wings),"independent finishes on "+kind);
                foreach(bool low in new[]{false,true}){
                    geo.Clear();geo.low=low;
                    Architecture.Draw(geo,original,135);
                    int count=geo.Count;
                    geo.Clear();Architecture.Draw(geo,tile,135);
                    Check(geo.Count>0 && geo.Count!=count,"styled mesh on "+kind);
                    var mesh=geo.Bake();var bounds=mesh.bounds;UnityEngine.Object.DestroyImmediate(mesh);
                    Check(bounds.size.x<tile.Width*16+1 && bounds.size.z<tile.Depth*16+1,"style fits "+kind+" "+bounds);
                }
            }
            Debug.Log("Haven style checks passed. Six uses, compact and planned lots at both detail levels.");
        }
        static void Collection(){
            var geo=new Geo();
            Bounds BoundsOf(Tile tile,int seed,bool low,int turn){
                geo.Clear();geo.low=low;geo.yaw=turn*90;
                Architecture.Draw(geo,tile,seed);
                var mesh=geo.Bake();
                try{return mesh.bounds;}
                finally{UnityEngine.Object.DestroyImmediate(mesh);}
            }
            int world=Bay.World;
            try{
                for(int i=1;i<=4;i++){
                    Bay.World=i;
                    var local=new Tile{kind=Kind.Homes,level=i==1||i==3?3:2};
                    Check(Architecture.RegionalHome(local,i)&&!Architecture.CanFinish(local),"regional housing "+i);
                }
            }finally{Bay.World=world;}
            foreach(var kind in new[]{Kind.Offices,Kind.Homes,Kind.School,Kind.Clinic}){
                var t=new Tile{kind=kind,design=kind==Kind.Offices?2:kind==Kind.Homes?3:0,level=5};
                Check(Architecture.CanFinish(t),"shared model "+kind);
                var mapped=t;mapped.mapped=true;
                Check(!Architecture.CanFinish(mapped),"survey protection "+kind);
                for(int turn=0;turn<4;turn++){
                    int seed=StyleSeed(52+turn,59);
                    var near=BoundsOf(t,seed,false,turn);
                    var far=BoundsOf(t,seed,true,turn);
                    Check(near.size.x<=16.4f&&near.size.z<=16.4f&&far.size.x<=16.4f&&far.size.z<=16.4f,
                        "compact footprint "+kind+" "+near);
                    Check(Mathf.Abs(near.max.y-far.max.y)<.36f,"roof height "+kind+" "+near+" "+far);
                }
            }
            Debug.Log("Collection checks passed. Four regions and sixteen compact sites at both detail levels.");
        }
        public static void Run(){
            Collection();
            CurveParcelChecks.Run();
            Styles();
            Planning();
            var model=new Geo();
            for(Kind k=Kind.Homes;k<=Kind.Clinic;k++){
                for(int d=1;d<=Catalog.LastDesign(k);d++){
                    var size=Footprint.DefaultSize(k,d);
                    var t=new Tile{kind=k,design=d,level=1,lotWidth=(byte)size.x,lotDepth=(byte)size.y};
                    Check(Catalog.Price(t)>0 && Catalog.Duration(t)>0 && Catalog.Duration(t)<=16,Catalog.Choice(k,d));
                    model.Clear();Architecture.Draw(model,t,23);
                    Check(model.Count>0,"missing model "+Catalog.Choice(k,d));
                }
            }
            var map=new Tile[Count];
            for(int x=1;x<=50;x++)map[Index(x,12)]=new Tile{kind=Kind.Road,level=1};
            map[Index(1,13)]=new Tile{kind=Kind.Power,level=1,design=2};
            map[Index(2,13)]=new Tile{kind=Kind.Water,level=1,design=2};
            var box=new Footprint(15,13,4,5);
            int id=box.Address;
            box.Place(map,id,new Tile{kind=Kind.Clinic,level=1,design=2,build=1});
            var zone=new Footprint(22,13,3,5);
            zone.Place(map,zone.Address,new Tile{kind=Kind.Homes,design=2,level=1});
            int near=Index(30,13),far=Index(31,13);
            map[near]=map[far]=new Tile{kind=Kind.Homes,level=1};
            using var sim=new CitySim(map,N);
            var building=new List<int>();var waiting=new List<int>();
            sim.ReadProjects(building,waiting);
            Check(building.Count==1 && waiting.Count==0 && building[0]==id,"one site, one project");
            map[Index(5,12)].design=4;
            sim.Refresh();
            Check(sim.Stats.Expenses-sim.Market.Benefits==53+135+95+Catalog.Upkeep(map[id]),"arterial maintenance after replacement");
            map[Index(5,12)].design=0;
            sim.Refresh();
            Check(map[id].connected && sim.Frontage(id)/N==12,"frontage across five rows");
            Check(!map[near].health,"no coverage while building");
            sim.Step();
            Check(map[near].health && !map[far].health,"even-width radial center");
            Check(sim.Stats.Expenses-sim.Market.Benefits==50+135+95+Catalog.Upkeep(map[id]),"single operating budget");
            Check(sim.Stats.Homes==Catalog.Capacity(map[zone.Address])+20,"no duplicate capacity");
            map[id].quality=1;sim.Refresh();
            Check(map[far].health,"service upgrade");
            var sample=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(map[id]));
            Check(sample.Width==4 && sample.Depth==5 && sample.quality==1,"round trip");
            Check(Footprint.ValidMap(map),"valid footprint");
            map[box.Cell(0)]=default;
            Check(!Footprint.ValidMap(map),"reject incomplete footprint");
            var geo=new Geo();
            for(int kind=2;kind<=9;kind++)
            for(byte layout=0;layout<3;layout++)
            for(int turn=0;turn<4;turn++){
                var tile=new Tile{kind=(Kind)kind,design=2,level=3,lotWidth=4,lotDepth=2,layout=layout,quality=2};
                geo.Clear();geo.yaw=turn*90;
                Architecture.Draw(geo,tile,75);
                var mesh=geo.Bake();
                var b=mesh.bounds;UnityEngine.Object.DestroyImmediate(mesh);
                Check(b.size.x>=63 && b.size.z>=31 && b.size.y>1 && b.size.x<65 && b.size.z<33,
                    $"footprint bounds for {tile.kind} layout {layout} turn {turn} {b}");
            }
            var study=new Tile{kind=Kind.Homes,level=2,design=2,lotWidth=1,lotDepth=1};
            var plan=WingPlan.From(study);
            while(plan.Count<WingPlan.Limit)Check(plan.Add(0) && plan.Valid(),"pack available space");
            Check(!plan.Add(0),"limit additions");
            var overlap=plan;overlap[1]=overlap[0];
            Check(!overlap.Valid(),"overlap rejected");
            var gap=plan;gap[2]=default;
            Check(!gap.Valid(),"missing wing rejected");
            var outside=plan;outside[0]=new BuildingWing(14,14,4,5,8);
            Check(!outside.Valid(),"outside lot rejected");
            var tall=plan[0];tall.floors=24;plan[0]=tall;
            study.wings=plan;
            Check(JsonUtility.FromJson<Tile>(JsonUtility.ToJson(study)).wings.Same(plan),"custom save");
            foreach(var kind in new[]{Kind.Homes,Kind.School,Kind.Shops,Kind.Clinic,Kind.Industry}){
                study.kind=kind;
                for(int turn=0;turn<4;turn++){
                    geo.Clear();geo.yaw=turn*90;
                    Architecture.Draw(geo,study,78);
                    var mesh=geo.Bake();
                    var b=mesh.bounds;UnityEngine.Object.DestroyImmediate(mesh);
                    Check(b.size.x<16.3f && b.size.z<16.3f && b.size.y>=WingPlan.Pitch(kind)*24,
                        $"six wings on a small site {kind} turn {turn} {b}");
                }
            }
            var painted=new SiteGrid{floors=4};
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)painted[x,z]=(SiteUse)((x+z)%4);
            Check(painted.Units==64*4 && JsonUtility.FromJson<SiteGrid>(JsonUtility.ToJson(painted)).Same(painted),"four ground types and floor count");
            var rooms=new WingPlan();rooms[0]=new BuildingWing(4,4,9,8,3);
            rooms.site=painted;Check(!rooms.Valid(),"reject hidden paint");
            rooms.site.ClearUnder(rooms[0]);
            Check(rooms.Valid() && rooms.site.Units==(64-18)*4,"clear under a wing");
            var row=new SiteGrid{floors=1};
            row[0,0]=SiteUse.Parking;
            Check(ParkingRows.Count(row,16,16)==0,"one small cell cannot fit a vehicle");
            for(int z=0;z<16;z++)for(int x=0;x<3;x++)row[x,z]=SiteUse.Parking;
            Check(ParkingRows.Count(row,16,16)==2,"narrow driveway on a single tile");
            Check(ParkingRows.Count(row,48,48)>ParkingRows.Count(row,16,16),"larger parking area");
            study.wings=rooms;
            for(int turn=0;turn<4;turn++){
                geo.Clear();geo.yaw=turn*90;
                Architecture.Draw(geo,study,133);
                var mesh=geo.Bake();var b=mesh.bounds;UnityEngine.Object.DestroyImmediate(mesh);
                Check(b.size.x<16.3f && b.size.z<16.3f && b.size.y>=4*WingPlan.Pitch(study.kind),"paint stays inside the site");
            }
            Debug.Log("Haven site checks passed. Ground types, extra floors, parking capacity, bounds and persistence.");
            Debug.Log("Haven wing checks passed. Six wings, rejection of invalid plans and 20 tall building orientations.");
            Debug.Log("Haven lot checks passed. Footprint ownership, service reach, budgets, capacity and 96 layout orientations.");
        }
    }
}
