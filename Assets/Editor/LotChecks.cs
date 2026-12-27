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
        public static void Run(){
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
            Check(map[id].connected && sim.Frontage(id)/N==12,"frontage across five rows");
            Check(!map[near].health,"no coverage while building");
            sim.Step();
            Check(map[near].health && !map[far].health,"even-width radial center");
            Check(sim.Stats.Expenses==50+135+95+Catalog.Upkeep(map[id]),"single operating budget");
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
            Debug.Log("Haven wing checks passed. Six wings, rejection of invalid plans and 20 tall building orientations.");
            Debug.Log("Haven lot checks passed. Footprint ownership, service reach, budgets, capacity and 96 layout orientations.");
        }
    }
}
