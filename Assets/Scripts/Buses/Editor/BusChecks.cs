using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class BusChecks
    {
        [Serializable] sealed class FileData { public BusLine[] lines; }

        static void Check(bool ok,string detail)
        {
            if(!ok) throw new InvalidOperationException("Bus service test failed. "+detail);
        }

        [MenuItem("Tidehaven/Verify bus lines")]
        public static void Run()
        {
            bool wasDelta=Bay.Delta;
            try
            {
                Bay.Delta=false;
                CheckStarter();
                CheckService();
                CheckMunicipalDepots();
                BusNetwork.VerifyStopTurns();
                Debug.Log("Bus checks passed. Verified service, bridge cuts, fares, curves and reload.");
            }
            finally { Bay.Delta=wasDelta; }
        }

        static void CheckMunicipalDepots()
        {
            var tiles=new Tile[Count];
            int first=Index(12,20),last=first+23,gate=first-6,depot=gate+N;
            tiles[depot]=new Tile{kind=Kind.Parking,level=1,design=3,decks=1};
            for(int i=gate;i<=last;i++)tiles[i].kind=Kind.Road;
            using var sim=new CitySim(tiles,N,new CityState{MunicipalFleet=true});
            using var bus=new BusNetwork(sim,null,false);
            Check(bus.Add(0,first)==null&&bus.Add(0,last)==null,"Depot route setup");
            var line=bus.Lines[0];
            int served=line.Fleet,bill=sim.State.BusCost;
            Check(served>1&&served<=5,"Connected depot never sent coaches");
            int cut=gate+3;
            tiles[cut]=default;bus.Refresh();
            Check(line.Active&&line.Fleet==1&&sim.State.BusCost<bill,"Disconnected depot supplied a bus line");
            tiles[cut]=new Tile{kind=Kind.Road,design=Catalog.OneWay,turns=5};bus.Refresh();
            Check(line.Fleet==1,"Depot dispatched without a return route");
            tiles[cut]=new Tile{kind=Kind.Road};bus.Refresh();
            Check(line.Fleet==served&&sim.State.BusCost==bill,"Fleet failed to recover after reconnection");
            tiles[gate].design=Catalog.Pedestrian;bus.Refresh();
            Check(bus.DepotCapacity==0&&line.Fleet==1,"Coaches used a pedestrian entrance");
            sim.State.MunicipalFleet=false;bus.Refresh();
            Check(line.Fleet==line.Requested,"Contracted buses depend on a municipal depot");
            Debug.Log("Depot routing checks passed.");
        }

        static void CheckStarter()
        {
            using var sim=new CitySim(Bay.Generate(true),N);
            using var bus=new BusNetwork(sim,null,true);
            sim.Refresh();
            Check(bus.Lines[0].Active && bus.Lines[1].Active,"A starter route is disconnected.");
            Check(sim.Tiles[Index(58,54)].busMask==3,"Interchange missing.");
            Check(sim.Stats.BusExpense==bus.Lines[0].Cost+bus.Lines[1].Cost,"Service expense mismatch.");
            sim.Step();
            bus.Tick(1,null,false);
            int trips=bus.Lines[0].Riders+bus.Lines[1].Riders;
            Check(trips==sim.Stats.BusRiders*2 && trips>0,"Commuter return trips missing.");
            Check(sim.Stats.BusRevenue==sim.State.BusFares,"Fare estimate mismatch.");
            Check(sim.Stats.Cyclists>0&&sim.Stats.TaxiRiders>0,"missing bike or taxi commuters");
            bus.VerifyBusClearance();
            Check(bus.SetService(0,false,1)==null && bus.SetService(1,false,1)==null,"frequent interchange");
            bus.VerifyBusClearance();
            Check(bus.SetService(0,false,0)==null && bus.SetService(1,false,0)==null,"restore interchange");
            CheckExpress(sim,bus);
            Debug.Log($"Starter bus network serves {trips} boardings per day with " +
                      $"{bus.Lines[0].Fleet+bus.Lines[1].Fleet} vehicles.");
        }

        static void CheckExpress(CitySim sim,BusNetwork bus)
        {
            var line=bus.Lines[0];
            var original=(int[])line.stops.Clone();
            int originalFleet=line.Fleet;
            Check(bus.SetService(0,false,1)==null && line.Fleet>originalFleet,"frequent fleet");
            Check(bus.SetService(0,true,1)==null && line.Active && line.Express &&
                line.stops.Length==6 && line.stops[1]==original[2] && line.stops[5]==original[9],"express pattern");
            Check((sim.Tiles[original[1]].busMask&1)==0,"express stopped at skipped address");
            var record=JsonUtility.FromJson<FileData>(JsonUtility.ToJson(new FileData{lines=bus.Capture()}));
            using var restored=new BusNetwork(sim,null,false,record.lines);
            var loaded=restored.Lines[0];
            Check(loaded.Express&&loaded.frequency==1&&loaded.stops.Length==6,"save and reload express");
            Check(restored.SetService(0,false,2)==null&&loaded.Fleet<originalFleet,"reduced fleet");
            Check(Array.TrueForAll(original,i=>Array.IndexOf(loaded.stops,i)==Array.IndexOf(original,i)),"local stop order");
            Check(bus.SetService(0,false,0)==null&&line.Fleet==originalFleet,"restore automatic");
            sim.Refresh();
            Debug.Log($"Phase 2 mobility checks passed. {sim.Stats.Cyclists} cyclists, {sim.Stats.TaxiRiders} taxi riders, express, local and fleet restore.");
        }

        static void CheckService()
        {
            var tiles=new Tile[Count];
            int a=Index(6,6),b=Index(20,6);
            for(int i=a;i<=b;i++) tiles[i].kind=Kind.Road;
            int river=Index(13,6);
            tiles[river].land=Land.Sea;
            using var sim=new CitySim(tiles,N);
            using var bus=new BusNetwork(sim,null,false);
            int funds=sim.State.Money;
            Check(bus.Add(0,a)==null && !bus.Lines[0].Active,"Single stop should await a destination.");
            Check(bus.Add(0,a)!=null && bus.Add(0,river)!=null,"Invalid stop accepted.");
            Check(bus.Add(0,b)==null && bus.Lines[0].Active,"Bridge trip failed.");
            Check(sim.State.Money==funds-2*BusNetwork.StopPrice,"Invalid stop charged.");
            int bill=sim.State.BusCost;
            // A controlled origin and destination pair exercises the animated
            // service even on this unpopulated map, independently of zoning.
            sim.BusTrips[1]=sim.BusTrips[BusNetwork.MaxStops]=64;
            for(int i=0;i<800;i++) bus.Tick(.2f,null,false);
            var line=bus.Lines[0];
            Check(line.Boarded>BusNetwork.Seats*line.Fleet,"No evidence of unloading and reboarding.");
            Check(line.Onboard<=BusNetwork.Seats*line.Fleet,"Vehicle over capacity.");
            string json=JsonUtility.ToJson(new FileData {lines=bus.Capture()});
            using(var second=new BusNetwork(sim,null,false,JsonUtility.FromJson<FileData>(json).lines))
            {
                second.Tick(0,null,false);
                Check(second.Lines[0].Boarded==line.Boarded && second.Lines[0].Onboard==line.Onboard,
                      "Lost passengers on save.");
            }

            tiles[river].design=Catalog.OneWay;
            tiles[river].turns=5; // eastbound
            bus.Refresh();
            Check(line.Broken,"Bus returned against a one-way restriction.");
            tiles[river].design=Catalog.Pedestrian;
            tiles[river].turns=0;
            bus.Refresh();
            Check(line.Broken,"A bus used a footpath.");
            tiles[river].design=Catalog.Avenue;
            bus.Refresh();
            Check(line.Active && tiles[a].busMask==1 && tiles[b].busMask==1,"Avenue lost a stop.");
            tiles[river].kind=Kind.Empty;
            bus.Refresh();
            Check(line.Broken && sim.State.BusCost==0 && tiles[a].busMask==0,"Cut route still in service.");
            tiles[river].kind=Kind.Road;
            bus.Refresh();
            Check(line.Active && sim.State.BusCost==bill,"Bridge restoration failed.");
            var path=new List<int>();
            int start=Index(10,20),control=Index(17,43),end=Index(39,28);
            Check(Curves.Plan(tiles,start,control,end,path,out string error),error);
            Curves.Apply(tiles,path,start,control,end);
            bus.Refresh();
            Check(bus.Add(1,start)==null && bus.Add(1,path[path.Count/2])==null &&
                  bus.Add(1,end)==null && bus.Lines[1].Active,"Cannot serve a curved street.");
            bus.Clear(1);
            Check(sim.State.BusCost==bill && tiles[start].busMask==0,"Deleted line still billed.");
            Check(bus.Remove(0,a)==null && !line.Active && sim.State.BusCost==0,"Stop removal failed.");
        }
    }
}
