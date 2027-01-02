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
        public static void CheckSaveTables(){
            // Fill every public field, including future additions. A field
            // missing from the compact mapping must fail the legacy comparison.
            int sequence=0;
            object Sample(Type type){
                if(type.IsEnum)return Enum.ToObject(type,1);
                if(type==typeof(bool))return true;
                if(type==typeof(long))return long.MinValue+(++sequence);
                if(type==typeof(uint))return uint.MaxValue-(uint)(++sequence);
                if(type.IsPrimitive)return Convert.ChangeType(++sequence,type);
                object item=Activator.CreateInstance(type);
                foreach(var field in type.GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance))
                    if(!field.IsNotSerialized)field.SetValue(item,Sample(field.FieldType));
                return item;
            }
            var state=new CityState{Citizens=new CitizenRecord[SaveBatch+1],Accounts=new HouseholdRecord[2],
                Bonds=new[]{new SocialBond{A=1,B=2,Partner=true}},Families=new[]{new FamilyMember{Id=2,Parent=3}}};
            state.Citizens[SaveBatch-1].Id=12;state.Citizens[SaveBatch].Trips=long.MaxValue;
            state.Citizens[0]=(CitizenRecord)Sample(typeof(CitizenRecord));
            state.Accounts[0]=(HouseholdRecord)Sample(typeof(HouseholdRecord));
            state.Families[0]=(FamilyMember)Sample(typeof(FamilyMember));
            state.Bonds[0]=(SocialBond)Sample(typeof(SocialBond));
            state.Accounts[1].Arrears=321;
            var file=new Snapshot{state=state,city="New\nCity \"Citizens\":[]"};
            file.tiles=new[]{new Tile{kind=Kind.Homes,level=2,people=3}};
            state.Businesses=new[]{new Operations{Lot=17,Capital=9201,Kind=Kind.Shops}};
            state.Properties=new[]{new PropertyRecord{Home=231,Price=45120,Rent=641}};
            var writer=new StringWriter();
            WriteSnapshot(writer,file,true);
            string json=writer.ToString();
            string expected=JsonUtility.ToJson(file);
            if(JsonUtility.ToJson(ReadSnapshot(new StringReader(json)))!=expected||
                JsonUtility.ToJson(JsonUtility.FromJson<Snapshot>(json))!=expected)
                throw new InvalidDataException("Batched save differs from legacy JSON");
            // Both older versions predate measured lessons. Compare every other field.
            var current=state.Citizens[0].Career;
            state.Citizens[0].Career.RatedDays=state.Citizens[0].Career.LostLessonUnits=0;
            var old=JsonUtility.ToJson(file);
            using var legacy=new MemoryStream();
            LargeCitySave.WriteLegacy(legacy,file);
            legacy.Position=0;
            if(JsonUtility.ToJson(LargeCitySave.Read(legacy))!=old)throw new InvalidDataException("Legacy compact save changed");
            using var chunks=new MemoryStream();
            LargeCitySave.WritePartsVersion(chunks,file,false);chunks.Position=0;
            if(JsonUtility.ToJson(LargeCitySave.Read(chunks))!=old)throw new InvalidDataException("THB2 changed");
            state.Citizens[0].Career=current;
            using var packed=new MemoryStream();
            LargeCitySave.Write(packed,file);
            packed.Position=0;
            if(JsonUtility.ToJson(LargeCitySave.Read(packed))!=expected||JsonUtility.ToJson(file)!=expected)
                throw new InvalidDataException("Compact save changed a record");
            packed.SetLength(packed.Length-1);packed.Position=0;
            try{LargeCitySave.Read(packed);throw new InvalidOperationException("Truncated city accepted");}
            catch(InvalidDataException){}
            state.Citizens=new CitizenRecord[65537];
            state.Citizens[65535].Id=92;state.Citizens[65536].Id=93;
            packed.SetLength(0);packed.Position=0;
            LargeCitySave.Write(packed,file);packed.Position=0;
            var boundary=LargeCitySave.Read(packed).state.Citizens;
            if(boundary.Length!=65537||boundary[65535].Id!=92||boundary[65536].Id!=93)
                throw new InvalidDataException("Split save lost a resident at a range boundary");
            Debug.Log("Save table checks passed");
        }
        public static void VerifyReload(){
            CheckSaveTables();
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
            using var buses=new BusNetwork(city,null,false,lines);
            using var metro=new MetroNetwork(city,null,!RealRegion.Active);
            // A failed job is only logged, so listen for it.
            string failure=null;
            Application.LogCallback listen=(text,_,type)=>{if(type==LogType.Exception||type==LogType.Error)failure??=text;};
            Application.logMessageReceivedThreaded+=listen;
            try{city.Refresh();}finally{Application.logMessageReceivedThreaded-=listen;}
            Check(failure==null,"Opening the city failed. "+failure);
            for(int d=0;d<days;d++)city.Step();
            var file=Reopen(city,buses,metro);
            using var loaded=Resume(file);
            using var loadedBus=new BusNetwork(loaded,null,false,file.lines);
            using var loadedMetro=new MetroNetwork(loaded,null,false,file.subway);
            loaded.Refresh();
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
            var editFile=Reopen(city,buses,metro);
            using var edited=Resume(editFile);
            using var editedBus=new BusNetwork(edited,null,false,editFile.lines);
            using var editedMetro=new MetroNetwork(edited,null,false,editFile.subway);
            edited.Refresh();
            int homes=0;
            for(int i=0;i<Count;i++)if(edited.Tiles[i].kind==Kind.Park&&edited.Tiles[i].lotParent==0)edited.Tiles[i]=default;
            edited.Refresh();
            for(int i=0;i<Count;i++)if(edited.Property(i).Price!=city.Property(i).Price)homes++;
            Check(homes>0,"An edit no longer changes any price");
            Debug.Log($"Reload checks passed for an edit after loading. It reprices {homes} homes.");
        }
        static CitySim Resume(Snapshot file){
            if(file.source!=null)RealRegion.Current=file.source;
            return new CitySim(file.tiles,N,file.state);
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
