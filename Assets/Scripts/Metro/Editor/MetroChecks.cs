using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class MetroChecks
    {
        [Serializable] sealed class Data{public MetroLine[] lines;}
        static void Check(bool ok,string note){
            if(!ok)throw new InvalidOperationException("Metro test failed. "+note);
        }

        [MenuItem("Tidehaven/Verify metro")]
        public static void Run()
        {
            int world=Bay.World;
            bool delta=Bay.Delta;
            try
            {
                Bay.Delta=false;Bay.World=0;
                Corridor();
                for(int id=0;id<=4;id++)
                {
                    Bay.World=id;
                    using var sim=new CitySim(Bay.Generate(true),N);
                    using var metro=new MetroNetwork(sim,null,true);
                    using var bus=new BusNetwork(sim,null,id==0);
                    sim.Refresh();
                    Check(metro.Lines[0].Active&&metro.Lines[1].Active,"Missing starter service "+id);
                    if(id==0){
                        int hub=Index(54,58);
                        Check(metro.Lines[0].Elevated(1)&&!metro.Lines[0].Elevated(4)&&metro.Lines[1].elevated==0,
                            "Port Azure needs visible and tunnel sections");
                        Check(sim.Tiles[hub].metroMask==3,"Interchange coverage");
                        Check(sim.Stats.MetroRiders>0 && sim.Stats.BusRiders>0,"Port Azure transit usage");
                    }
                }
            }
            finally{Bay.Delta=delta;Bay.World=world;}
            Debug.Log("Haven metro checks passed. Verified paid and free trips, access, tunnels, shutdown, recovery and saved routes.");
        }

        static void Corridor()
        {
            // Deliberately cross the old 17-bit tile boundary on the 512 map.
            var tiles=new Tile[Count];
            int a=Index(10,330),b=Index(39,330),h=Index(10,331),work=Index(39,331);
            for(int i=a;i<=b;i++)tiles[i]=new Tile{kind=Kind.Road,level=1};
            tiles[h]=new Tile{kind=Kind.Homes,design=2,level=5,people=66};
            tiles[work]=new Tile{kind=Kind.Shops,design=2,level=5};
            tiles[Index(14,331)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(15,331)]=new Tile{kind=Kind.Water,level=1};
            tiles[Index(10,329)].land=Land.Sea;
            using var sim=new CitySim(tiles,N);
            using var metro=new MetroNetwork(sim,null,false);
            int start=sim.State.Money;
            Check(metro.Add(0,a)==null&&!metro.Lines[0].Active&&tiles[h].metroMask==0,"Incomplete line");
            Check(metro.Add(0,a)!=null&&metro.Add(0,Index(10,329))!=null,"Duplicate or wet stop accepted");
            Check(metro.Add(0,b)==null,"Second station");
            sim.Refresh();metro.Tick(1,null,false);
            var line=metro.Lines[0];
            int riders=sim.Stats.MetroRiders;
            Check(riders>0 && riders==line.Riders&&sim.Stats.LocalMetroRiders==riders,"No direct trips");
            int startAccess=sim.MetroAccess[h*MetroNetwork.LineCount],endAccess=sim.MetroAccess[work*MetroNetwork.LineCount];
            Check((startAccess&524287)==a+1 && (endAccess&524287)==b+1 && ((uint)endAccess>>19)==29,
                "Truncated station address or tunnel distance");
            Check(sim.State.Money==start-2*MetroNetwork.StopPrice-29*MetroNetwork.TunnelPrice,"Construction charge");
            Check(sim.State.MetroFares==2*riders&&sim.Stats.MetroRevenue==2*riders,"Fares");
            Check(sim.Stats.MetroExpense==line.Cost&&line.Cost>0,"Maintenance");
            Check(tiles[Index(10,329)].metroMask==0 && tiles[Index(10,338)].metroMask==1 && tiles[Index(10,339)].metroMask==0,"Walking catchment");
            sim.State.TransitPass=true;sim.Refresh();
            Check(sim.Stats.MetroRiders>0&&sim.State.MetroFares==0,"Fare waiver");
            sim.State.TransitPass=false;
            var path=new List<Vector3>();
            Check(metro.Path(0,b,a,path)&&path.Count>2&&path[0]==Pos(39,330)&&path[path.Count-1]==Pos(10,330),"Reverse trip");
            Check(line.elevated==0,"New metro should start underground");
            line.elevated=2;metro.Refresh();
            var saved=metro.Capture();
            string json=JsonUtility.ToJson(new Data{lines=saved});
            int obstacle=Index(29,330),funds=sim.State.Money;
            var street=tiles[obstacle];
            tiles[obstacle]=new Tile{kind=Kind.Homes,level=4};
            metro.Refresh();
            Check(metro.Add(0,Index(22,330))!=null&&sim.State.Money==funds&&line.stops.Length==2&&line.elevated==2,
                "Blocked extension should leave the original tunnel, station and funds intact");
            tiles[obstacle]=street;metro.Refresh();
            Check(metro.Add(0,Index(22,330))==null&&line.elevated==6,"Extension lost its level");
            Check(metro.Remove(0,a)==null&&line.elevated==3,"Wrong station level after removal");
            line.stops=new[]{a,b};line.elevated=2;
            tiles[Index(21,330)].kind=Kind.Empty;
            metro.Refresh();
            Check(line.Active&&line.Metres==29*Size,"Underground tunnel cut by unrelated road edit");
            tiles[Index(21,330)].kind=Kind.Road;
            tiles[a].kind=Kind.Empty;
            metro.Refresh();sim.Refresh();
            Check(line.Broken && sim.State.MetroCost==0 && sim.Stats.MetroRiders==0 && tiles[h].metroMask==0 &&
                  sim.MetroAccess[h*MetroNetwork.LineCount]==0,"Service still active after losing station road");
            tiles[a].kind=Kind.Road;
            metro.Refresh();sim.Refresh();
            Check(line.Active&&sim.Stats.MetroRiders>0,"Restored station missing");
            metro.Clear(0);
            Check(sim.State.MetroCost==0 && !tiles[b].metroStop,"Line removal");
            using var restored=new MetroNetwork(sim,null,false,JsonUtility.FromJson<Data>(json).lines);
            sim.Refresh();
            Check(restored.Lines[0].Elevated(1)&&!restored.Lines[0].Elevated(0),"Lost station levels on reload");
            Check(restored.Lines[0].Active&&restored.Lines[0].Cost==line.Cost&&sim.Stats.MetroRiders>0,"Reload");
            // Two operators can both run line 1. Suspending one must leave
            // the other intact and never bill a passenger twice.
            using var atlas=new RailNetwork(sim,null,false,new[]{new RailLine{stops=new[]{a,b}}});
            sim.Refresh();
            var stats=sim.Stats;
            Check(stats.MetroRiders==sim.MetroRiders[0]+sim.RailRiders[0] &&
                  stats.MetroRevenue+stats.RailRevenue==2*stats.MetroRiders,"Double-counted trips");
            Check(stats.MetroExpense==restored.Lines[0].Cost&&stats.RailExpense==atlas.Lines[0].Cost,"Service costs");
            Check(restored.Remove(0,b)==null&&tiles[h].metroMask==0,"Withdrawal");
            sim.Refresh();
            Check(sim.Stats.LocalMetroRiders==0&&sim.Stats.AtlasMetroRiders>0&&sim.Stats.MetroExpense==0,
                "Independent subway service");
        }
    }
}
