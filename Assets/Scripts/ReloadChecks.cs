#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    // A loaded city must live exactly the days of the one that kept running.
    public sealed partial class Mayor
    {
        public static void VerifyReload(){
            var region=RealRegion.Current;var generated=Bay.Generated;bool delta=Bay.Delta;int world=Bay.World;
            try{
                Bay.Generated=null;Bay.Delta=false;Bay.World=0;RealRegion.Current=null;
                Reload("the starter city",Bay.Generate(true),null,44,40);
                // An evening whose moves would shift the noise of a few streets.
                Reload("the starter city",Bay.Generate(true),null,45,12);
                // Paris takes two seconds a day. Save it soon after its first
                // weekly moves, on a quiet day with deals still open.
                Bay.World=5;RealRegion.Current=new RealRegion(5);
                Reload("Paris",Bay.Generate(true),RealRegion.Current.Buses(),10,25);
            }finally{RealRegion.Current=region;Bay.Generated=generated;Bay.Delta=delta;Bay.World=world;}
        }
        static void Reload(string name,Tile[] map,BusLine[] lines,int days,int replay){
            void Check(bool valid,string text){if(!valid)throw new InvalidOperationException("Reload check failed in "+name+". "+text);}
            using var city=new CitySim(map,N);
            var buses=new BusNetwork(city,null,false,lines);var metro=new MetroNetwork(city,null,!RealRegion.Active);
            // A failed job is only logged, so listen for it.
            string failure=null;
            Application.LogCallback listen=(text,_,type)=>{if(type==LogType.Exception||type==LogType.Error)failure??=text;};
            Application.logMessageReceivedThreaded+=listen;
            try{city.Refresh();}finally{Application.logMessageReceivedThreaded-=listen;}
            Check(failure==null,"Opening the city failed. "+failure);
            for(int d=0;d<days;d++)city.Step();
            var file=Reopen(city,buses,metro);
            using var loaded=Resume(file);
            string Digest(CitySim c)=>c.Homes.Digest();
            void Same(string when){string a=Digest(city),b=Digest(loaded);Check(a==b,when+" differs after a reload\n"+a+"\n"+b);}
            void Prices(){for(int i=0;i<Count;i++){
                var p=city.Property(i);var q=loaded.Property(i);
                Check(p.Price==q.Price&&p.Rent==q.Rent&&p.Area==q.Area&&p.MarketPressure==q.MarketPressure,$"Home {i} was appraised again, {p.Price} to {q.Price}");
            }}
            // Empty land too. The land value and pollution maps show it.
            void Lots(string when){for(int i=0;i<Count;i++){
                ref var a=ref city.Tiles[i];ref var b=ref loaded.Tiles[i];
                Check(a.pollution==b.pollution&&a.value==b.value&&a.mood==b.mood,
                    $"{when} differs at {i%N},{i/N} ({a.kind}). Pollution {a.pollution} to {b.pollution}, value {a.value} to {b.value}, mood {a.mood} to {b.mood}");
            }}
            Prices();Lots("The day of the save");
            Same("The day of the save");
            for(int d=1;d<=replay;d++){
                city.Step();loaded.Step();
                // Any difference stays in the ledgers, so a few looks are enough.
                if(d==1||d%10==0||d==replay)Same("Day "+city.State.Day);
                Lots("Day "+city.State.Day);
            }
            Prices();
            Debug.Log($"Reload checks passed for {name}. {city.Stats.Population:N0} residents replay {replay} days after day {days}.");
            if(RealRegion.Active)return;
            // A real change next door still reaches the appraisal at once.
            using var edited=Resume(Reopen(city,buses,metro));
            int homes=0;
            for(int i=0;i<Count;i++)if(edited.Tiles[i].kind==Kind.Park&&edited.Tiles[i].lotParent==0)edited.Tiles[i]=default;
            edited.Refresh();
            for(int i=0;i<Count;i++)if(edited.Property(i).Price!=city.Property(i).Price)homes++;
            Check(homes>0,"An edit no longer changes any price");
            Debug.Log($"Reload checks passed for an edit after loading. It reprices {homes} homes.");
        }
        static CitySim Resume(Snapshot file){
            if(file.source!=null)RealRegion.Current=file.source;
            var sim=new CitySim(file.tiles,N,file.state);
            new BusNetwork(sim,null,false,file.lines);new MetroNetwork(sim,null,false,file.subway);
            sim.Refresh();
            return sim;
        }
        // Through a real save file, with the parts of the map that the game stores.
        static Snapshot Reopen(CitySim sim,BusNetwork buses,MetroNetwork metro){
            var ids=new List<int>();var walks=new List<int>();var waste=new List<int>();
            for(int i=0;i<Count;i++){
                ref var t=ref sim.Tiles[i];
                bool keep=t.kind!=Kind.Empty;
                if(RealRegion.Active){
                    ref var first=ref RealRegion.Current.template[i];
                    keep=t.spanRoot>0||t.district.Active||t.groundPlants!=0||
                        (t.mapped?t.kind==Kind.Homes&&t.people!=first.people:t.kind!=Kind.Empty||first.mapped);
                    if(!keep&&t.mapped&&t.refuse>0){waste.Add(i);waste.Add(t.refuse);}
                }
                if(!keep)continue;
                ids.Add(i);
                if(t.kind==Kind.Homes&&t.homeWalk>0)walks.Add(i<<3|t.homeWalk);
            }
            var data=new Snapshot{ids=ids.ToArray(),tiles=ids.ConvertAll(i=>sim.Tiles[i]).ToArray(),homeWalks=walks.ToArray(),
                mappedWaste=waste.ToArray(),streetFronts=true,streetWorksVersion=1,world=Bay.World,delta=Bay.Delta,
                mixedMap=RealRegion.Active&&RealRegion.Current.mixedUse,state=sim.CaptureState(),lines=buses.Capture(),subway=metro.Capture()};
            var book=ParcelBook.For(sim.Tiles);
            if(book.sites.Count>0){data.version=9;data.parcels=book.Capture();data.finishes=Array.Empty<int>();}
            data.gardens=Gardens.For(sim.Tiles).Capture(sim.Tiles);data.paths=PublicPaths.For(sim.Tiles).lines;
            data.lanePlans=LaneConnections.For(sim.Tiles).Capture(sim.Tiles);
            var plants=new List<PlantRecord>();
            for(int j=0;j<data.tiles.Length;j++){
                var site=data.tiles[j].wings.site;
                if(site.Active&&!site.planting.Equals(default(Unity.Mathematics.uint4x4)))
                    plants.Add(new PlantRecord{index=j,cells=site.planting,species=site.species});
            }
            data.planting=plants.ToArray();
            string path=Path.Combine(Application.temporaryCachePath,"reload-check-"+Guid.NewGuid().ToString("N")+".tide"); // Other sessions check at the same time.
            try{
                using(var zip=new GZipStream(File.Create(path),System.IO.Compression.CompressionLevel.Fastest))
                using(var text=new StreamWriter(zip))text.Write(JsonUtility.ToJson(data));
                return ReadSave(path);
            }finally{File.Delete(path);}
        }
    }
}
#endif
