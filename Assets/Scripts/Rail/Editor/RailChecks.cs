using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class RailChecks
    {
        static void Check(bool value,string detail)
        {
            if(!value)throw new InvalidOperationException("Rail service test failed. "+detail);
        }

        [MenuItem("Tidehaven/Verify rail services")]
        public static void Run()
        {
            int world=Bay.World;
            try
            {
                Bay.World=0;
                var map=new Tile[Count];
                int Road(int x)=>Index(x,40);
                for(int x=20;x<=52;x++)map[Road(x)]=new Tile{kind=Kind.Road,level=1};
                using var sim=new CitySim(map,N);
                using var rail=new RailNetwork(sim,null,false);
                Check(rail.Check(0,Index(35,42),out _)!=null,"Station on vacant land");
                foreach(int x in new[]{21,50})
                    Check(rail.Change(0,Road(x),out int cost)==null && cost>=RailNetwork.MetroPrice,"Metro construction");
                foreach(int x in new[]{22,35,48})
                    Check(rail.Change(4,Road(x),out int cost)==null && cost>=RailNetwork.TrainPrice,"Regional construction");
                sim.Refresh();
                var train=rail.Lines[4];
                Check(rail.Lines[0].Active && train.Active && train.Metres>390,"Track alignment");
                Check(sim.State.RailCost==rail.Lines[0].Cost+train.Cost && train.Cost>0,"Operating cost");
                var route=new List<Vector3>();
                Check(rail.Trace(4,Road(48),Road(22),route) && route.Count>20,"Return commute");
                Check(sim.TrainTrips[0].Length==9,"Trip matrix");
                sim.TrainTrips[0][2]=42;
                sim.RailRiders[4]=42;
                bool boarded=false,waiting=false;
                for(int i=0;i<180;i++)
                {
                    rail.Tick(.5f,null);
                    boarded|=train.Onboard>0;
                    waiting|=train.Waiting>0;
                }
                Check(boarded && waiting,"Passengers board from the platform");
                var subway=rail.Lines[0];
                subway.elevated=2;rail.Refresh();
                var street=map[Road(41)];
                map[Road(41)]=new Tile{kind=Kind.Shops,level=4};
                rail.Refresh();
                Check(rail.Change(0,Road(33),out int blocked)!=null&&blocked==0&&subway.stops.Length==2&&subway.elevated==2,
                    "Blocked viaduct extension changed the service");
                map[Road(41)]=street;rail.Refresh();
                var saved=rail.Snapshot();
                saved[0]=JsonUtility.FromJson<RailLine>(JsonUtility.ToJson(saved[0]));
                Check(rail.Change(0,Road(33),out _)==null && subway.elevated==6,"Elevated extension");
                Check(rail.Change(0,Road(21),out _)==null && subway.elevated==3,"Elevated stop removal");
                saved[4]=JsonUtility.FromJson<RailLine>(JsonUtility.ToJson(saved[4]));
                rail.Clear(4);
                Check(!rail.Lines[4].Active && sim.State.RailCost==rail.Lines[0].Cost,"Remove service");
                rail.Restore(saved);
                Check(rail.Lines[0].elevated==2,"Missing mixed subway levels on restore");
                Check(rail.Lines[4].Active && Mathf.Abs(train.phase-rail.Lines[4].phase)<.01f,"Reload service");
                var old=map[Road(30)];
                map[Road(30)]=default;
                rail.Refresh();
                Check(rail.Lines[4].Broken && rail.Lines[0].Active,"Lost viaduct connection");
                map[Road(30)]=old;
                rail.Refresh();
                Check(rail.Lines[4].Active,"Repair connection");
                Debug.Log("Rail checks passed. Verified service, vehicle loads, routing, repairs, costs and reload.");
            }
            finally{Bay.World=world;}
        }
    }
}
