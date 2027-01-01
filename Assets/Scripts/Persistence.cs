using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        Task saveTask,saveCapture;
        long saveWriteMilliseconds;
        bool writingManual;

        // During the roster copy the simulation is read-only. Rendering uses
        // the same cached scene as a pending census. The disk writer keeps
        // its own snapshot and need not finish before the clock resumes.
        void JoinCapture(){
            var reader=saveCapture;
            saveCapture=null;
            midnightPending=false;
            try{reader.GetAwaiter().GetResult();}
            catch(Exception){FinishSave();} // Observe and report via the normal save failure path.
        }
        string PreviousPath(string key,bool auto)=>Path.Combine(Path.GetDirectoryName(FileName()),key+(auto?"-auto":"")+".tide");
        string WorkshopPath(bool automatic)=>PreviousPath("Metro",automatic);
        static bool HasSlot(string path)=>File.Exists(path)||File.Exists(path+".bak");
        bool HasPrevious(string key)=>HasSlot(PreviousPath(key,false))||HasSlot(PreviousPath(key,true));
        bool HasLegacy=>HasPrevious("Harbor");
        bool HasWorkshop=>HasPrevious("Metro");
        [Serializable] struct PlantRecord{
            public int index;
            public Unity.Mathematics.uint4x4 cells,species;
        }
        Snapshot SnapshotNow(bool deferState=false){
            DrainResponses();
            int n=0;
            // Surveyed buildings normally come from the original map. Keep
            // their collection balances without serializing every whole tile.
            System.Collections.Generic.List<int> mappedWaste=null;
            bool Changed(int i){
                ref var t=ref tiles[i];
                if(t.spanRoot>0||t.district.Active||t.groundPlants!=0)return true;
                if(!RealRegion.Active)return t.kind!=Kind.Empty;
                ref var initial=ref RealRegion.Current.template[i];
                // A surveyed home keeps its original model when someone
                // moves. Its changed population must still survive reload.
                return t.mapped?t.kind==Kind.Homes&&t.people!=initial.people:t.kind!=Kind.Empty||initial.mapped;
            }
            for(int i=0;i<Count;i++){
                if(Changed(i))n++;
                else if(RealRegion.Active&&tiles[i].mapped&&tiles[i].refuse>0){
                    mappedWaste??=new System.Collections.Generic.List<int>();
                    mappedWaste.Add(i);
                    mappedWaste.Add(tiles[i].refuse);
                }
            }
            var data=new Snapshot{stylePack=activePack,codes=localCodes.ToArray(),tiles=new Tile[n],ids=new int[n],state=deferState?wallet:sim.CaptureState(),railLines=rail.Snapshot(),mixedMap=RealRegion.Active&&RealRegion.Current.mixedUse,unionSquare=RealRegion.Active&&RealRegion.Current.unionSquare,subway=metro.Capture(),lines=buses.Capture(),city=city,
                focus=focus,angle=angle,tilt=tilt,distance=distance,clock=clock,followSun=cycle,localTime=localTime,world=Bay.World,delta=Bay.Delta,landscape=Bay.Generated?.settings??default};
            data.mappedWaste=mappedWaste?.ToArray();
            for(int i=0,k=0;i<Count;i++)if(Changed(i)){
                data.ids[k]=i;data.tiles[k++]=tiles[i];
            }
            // Store only granted rights of way. Reloading after a road
            // demolition cannot create a new path through a neighbor.
            data.streetFronts=true;
            var walks=new System.Collections.Generic.List<int>();
            for(int i=0;i<n;i++){
                var t=data.tiles[i];
                if(t.kind==Kind.Homes&&t.homeWalk>0)walks.Add((data.ids[i]<<3)|t.homeWalk);
            }
            if(walks.Count!=0)data.homeWalks=walks.ToArray();
            int count=0;bool bands=false;
            for(int i=0;i<n;i++)if(data.tiles[i].style.Key!=0){
                count++;bands|=data.tiles[i].facade!=0;
            }
            if(count>0){
                // v7 remains sufficient for every city without an explicit finish.
                data.version=8;data.finishes=new int[count];
                if(bands)data.floorStyles=new byte[count];
                for(int j=0,k=0;j<n;j++)if(data.tiles[j].style.Key!=0){
                    if(bands)data.floorStyles[k]=data.tiles[j].facade;
                    data.finishes[k++]=(data.ids[j]<<8)|data.tiles[j].finish;
                }
            }
            var planting=new System.Collections.Generic.List<PlantRecord>();
            for(int j=0;j<n;j++){
                var grid=data.tiles[j].wings.site;
                if(grid.Active&&!grid.planting.Equals(default(Unity.Mathematics.uint4x4)))
                    planting.Add(new PlantRecord{index=j,cells=grid.planting,species=grid.species});
            }
            if(planting.Count>0)data.planting=planting.ToArray();
            data.photos=CapturePhotos();
            if(studioBids.Count>0)data.designVotes=studioBids.ToArray();
            data.waste=sim.LastWaste;data.streetDirt=sim.Cleaning.Save();data.parks=SaveParks();data.gardens=Gardens.For(tiles).Capture(tiles);data.paths=PublicPaths.For(tiles).lines;
            data.lanePlans=LaneConnections.For(tiles).Capture(tiles);
            data.grades=earth.CaptureGrades();data.runoff=earth.CapturePools();data.runoffMeter=earth.Meter;data.waterPhase=waterClock;
            data.rainState=traffic?.SaveRain();
            data.streetReadings=CaptureStreet();
            data.values=SaveValues();data.decisions=CopyDecisions();
            data.streetWorksVersion=1;data.stopHours=passengers.SaveHours();data.stopArchive=passengers.CompletedStops();data.transitDays=CaptureLineDays();data.trials=trials.ToArray();data.alerts=CaptureAlerts();data.mayor=mayorMemory.Copy();data.mutedAlerts=(int[])quietUntil.Clone();
            var book=ParcelBook.For(tiles);
            if(book.sites.Count>0){
                data.version=9;data.parcels=book.Capture();
                data.finishes??=Array.Empty<int>();
            }
            return data;
        }
        // Never rotate a known unreadable primary over the copy we recovered.
        // WriteSave can run on the autosave worker.
        readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> rejectedSaves=new();
        // Keep a single gzip JSON document. Whitespace tells the reader where
        // to split the largest arrays without expanding the entire roster at
        // once. Older readers can still deserialize the file as one Snapshot.
        [Serializable] sealed class SaveRows<T> { public T[] items; }
        const int SaveBatch=4096;
        const string RowPrefix="{\"items\":[";
        static void WriteRows<T>(TextWriter writer,T[] source){
            var batch=new SaveRows<T>();
            for(int offset=0;offset<source.Length;offset+=SaveBatch){
                int count=Math.Min(SaveBatch,source.Length-offset);
                if(batch.items?.Length!=count)batch.items=new T[count];
                Array.Copy(source,offset,batch.items,0,count);
                string json=JsonUtility.ToJson(batch);
                if(!json.StartsWith(RowPrefix,StringComparison.Ordinal)||!json.EndsWith("]}",StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected save row layout");
                if(offset!=0)writer.Write(',');
                writer.WriteLine(json.Substring(RowPrefix.Length,json.Length-RowPrefix.Length-2));
            }
        }
        static void WriteSnapshot(TextWriter writer,Snapshot data,bool forceTables=false){
            var city=data.state;
            if(city?.Citizens==null||(!forceTables&&city.Citizens.Length<100000)){writer.Write(JsonUtility.ToJson(data));return;}
            var shell=city.Copy();
            shell.Citizens=Array.Empty<CitizenRecord>();shell.Accounts=Array.Empty<HouseholdRecord>();
            shell.Bonds=Array.Empty<SocialBond>();shell.Families=Array.Empty<FamilyMember>();
            string json;
            try{data.state=shell;json=JsonUtility.ToJson(data);}
            finally{data.state=city;}
            var fields=new System.Collections.Generic.SortedDictionary<int,Action>();
            void Field<T>(string name,T[] records){
                if(records==null||records.Length==0)return;
                string key="\""+name+"\":[]";
                int index=json.IndexOf(key,StringComparison.Ordinal);
                if(index<0||index!=json.LastIndexOf(key,StringComparison.Ordinal))
                    throw new InvalidDataException("Missing or ambiguous table "+name);
                fields.Add(index+key.Length-1,()=>WriteRows(writer,records));
            }
            Field(nameof(city.Citizens),city.Citizens);Field(nameof(city.Accounts),city.Accounts);
            Field(nameof(city.Bonds),city.Bonds);Field(nameof(city.Families),city.Families);
            writer.WriteLine("\t\t");
            int cursor=0;
            foreach(var field in fields){
                writer.WriteLine(json.Substring(cursor,field.Key-cursor));
                field.Value();
                cursor=field.Key;
            }
            writer.Write(json.Substring(cursor));
        }
        static T[] ReadRows<T>(TextReader reader){
            var blocks=new System.Collections.Generic.List<T[]>();
            int count=0;
            while(reader.Peek()!=']'){
                string line=reader.ReadLine()??throw new EndOfStreamException();
                if(count!=0){
                    if(!line.StartsWith(",",StringComparison.Ordinal))throw new InvalidDataException("Missing row separator");
                    line=line.Substring(1);
                }
                var rows=JsonUtility.FromJson<SaveRows<T>>(RowPrefix+line+"]}").items;
                if(rows==null||rows.Length==0||rows.Length>SaveBatch)throw new InvalidDataException("Invalid save table");
                blocks.Add(rows);count=checked(count+rows.Length);
            }
            var result=new T[count];
            int cursor=0;
            foreach(var block in blocks){block.CopyTo(result,cursor);cursor+=block.Length;}
            return result;
        }
        static Snapshot ReadSnapshot(TextReader reader){
            if(reader.Peek()!='\t')return JsonUtility.FromJson<Snapshot>(reader.ReadToEnd());
            string marker=reader.ReadLine();
            if(marker!="\t\t")return JsonUtility.FromJson<Snapshot>(marker+reader.ReadToEnd());
            var shell=new System.Text.StringBuilder();
            CitizenRecord[] people=null;HouseholdRecord[] homes=null;SocialBond[] bonds=null;FamilyMember[] families=null;
            string line;
            while((line=reader.ReadLine())!=null){
                shell.Append(line);
                if(line.EndsWith("\"Citizens\":[",StringComparison.Ordinal))people=ReadRows<CitizenRecord>(reader);
                else if(line.EndsWith("\"Accounts\":[",StringComparison.Ordinal))homes=ReadRows<HouseholdRecord>(reader);
                else if(line.EndsWith("\"Bonds\":[",StringComparison.Ordinal))bonds=ReadRows<SocialBond>(reader);
                else if(line.EndsWith("\"Families\":[",StringComparison.Ordinal))families=ReadRows<FamilyMember>(reader);
                else if(!line.EndsWith("}",StringComparison.Ordinal)||reader.Peek()!=-1)throw new InvalidDataException("Incomplete save");
            }
            var data=JsonUtility.FromJson<Snapshot>(shell.ToString());
            if(data?.state==null||people==null)throw new InvalidDataException("Missing saved population");
            data.state.Citizens=people;
            if(homes!=null)data.state.Accounts=homes;
            if(bonds!=null)data.state.Bonds=bonds;
            if(families!=null)data.state.Families=families;
            return data;
        }
        void WriteSave(string path,Snapshot data){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var file=File.Create(path+".tmp")){
                if(data.state?.Citizens?.Length>=100000)LargeCitySave.Write(file,data);
                else{
                    using var zip=new GZipStream(file,System.IO.Compression.CompressionLevel.Fastest);
                    using var writer=new StreamWriter(zip,new System.Text.UTF8Encoding(false),65536);
                    WriteSnapshot(writer,data);
                }
            }
            if(File.Exists(path))File.Replace(path+".tmp",path,rejectedSaves.ContainsKey(path)?null:path+".bak");
            else File.Move(path+".tmp",path);
            rejectedSaves.TryRemove(path,out _);
        }
        void RequestCitySave(){
            if(saveTask!=null&&!saveTask.IsCompleted){Notify("Save in progress");return;}
            if(!diagnostic&&panel==Panel.City)Close();
            if(CanStreamSnapshot)manualRequested=true;
            else Save(false,!diagnostic);
        }

        bool Save(bool automatic=false,bool allowReplay=false){
            if(!automatic&&panel==Panel.City)Close();
            try{
                string path=FileName(automatic);
                if(saveTask!=null){if(automatic&&!saveTask.IsCompleted)return false;FinishSave();}
                bool stream=allowReplay&&CanStreamSnapshot;
                var data=SnapshotNow(stream);
                var card=DescribeSave(data);
                slotPath=null;
                void Store(){
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    WriteSave(path,data);StoreCard(path,card);
                    saveWriteMilliseconds=clock.ElapsedMilliseconds;
                }
                var mark=new CityMark(this);
                if(stream){
                    IndexProjects();
                    var owner=sim;
                    writing=mark;writingManual=!automatic;
                    saveCapture=Task.Run(()=>{data.state=owner.CaptureState();});
                    midnightPending=true;
                    async Task WriteAfterCapture(Task reader){
                        await reader.ConfigureAwait(false);
                        await Task.Run(Store).ConfigureAwait(false);
                    }
                    saveTask=WriteAfterCapture(saveCapture);
                }
                else if(automatic||allowReplay&&data.state?.Citizens?.Length>=100000){
                    // An open inspector needs a synchronous snapshot, but the
                    // disk write is independent. Save-and-exit still waits.
                    writing=mark;writingManual=!automatic;saveTask=Task.Run(Store);
                }
                else{Store();Saved(mark,DateTime.Now,false);Notify(city+" saved");}
                return true;
            } catch(Exception e){Debug.LogWarning(e.Message);Notify("Could not save the city. Check free space.");return false;}
        }
        void FinishSave(){
            if(saveTask==null)return;
            try{
                saveTask.GetAwaiter().GetResult();
                Saved(writing,DateTime.Now,!writingManual);
                if(writingManual)Notify(city+" saved");
            }
            catch(Exception e){Debug.LogWarning(e.Message);Notify(writingManual?"Save failed. Check free space.":"Autosave failed. Check free space.");}
            finally{saveTask=null;writing=default;writingManual=false;}
        }
        // Streets and Atlas both wrote version 3. A missing JSON array may
        // deserialize as null or an empty array, even when no lines were built.
        static int SavedSide(Snapshot data,string path)
        {
            switch(data.version){
                case 1:return 128;
                case 2:return 256;
                case 3:
                    if(data.world>=5 || data.railLines?.Length>0)return N;
                    if(data.subway?.Length>0)return 256;
                    // Older exports may omit all network data. A map outside
                    // the small grid or the Atlas filename identifies its stride.
                    if(Path.GetFileName(path).StartsWith("Atlas",StringComparison.OrdinalIgnoreCase))return N;
                    if(data.ids!=null)foreach(int id in data.ids)if(id>=256*256)return N;
                    return 256;
                case 4:case 5:case 6:case 7:case 8:case 9:return N;
                default:throw new InvalidDataException("Unsupported city version");
            }
        }

        static float SavedHour(float hour)
        {
            if(!(hour>=0 && hour<=24))throw new InvalidDataException("Invalid city time");
            return hour==24?0:hour;
        }

        static Snapshot ReadSave(string path)
        {
            Snapshot data;
            using(var file=File.OpenRead(path)){
                int first=file.ReadByte();file.Position=0;
                if(first=='T'){
                    try{data=LargeCitySave.Read(file);}
                    catch(AggregateException e){throw new InvalidDataException("Invalid large city save",e.GetBaseException());}
                }else{
                    using var zip=new GZipStream(file,CompressionMode.Decompress);
                    using var reader=new StreamReader(zip,System.Text.Encoding.UTF8,true,65536);
                    data=ReadSnapshot(reader);
                }
            }
            if(data?.state==null||data.tiles==null||data.tiles.Length>Count)throw new InvalidDataException();
            int side=SavedSide(data,path);
            bool legacy=data.version==1;
            if(legacy){
                if(data.tiles.Length!=side*side)throw new InvalidDataException();
                data.delta=false;data.localTime=7.25f;
            }else if(data.ids?.Length!=data.tiles.Length || data.tiles.Length>side*side)throw new InvalidDataException();
            if(data.world<0||data.world>=5+Regions.Length||(data.world>=5&&side!=N))
                throw new InvalidDataException("Unknown region");
            if(data.landscape.version!=0&&(data.world!=0||data.delta||data.version<7||!data.landscape.Valid))
                throw new InvalidDataException("Invalid landscape");
            data.clock=SavedHour(data.clock);
            data.localTime=SavedHour(data.localTime);

            // An older city without a particular service has no lines on it.
            // Do not accidentally generate a starter network with new upkeep.
            data.lines??=Array.Empty<BusLine>();
            data.subway??=Array.Empty<MetroLine>();
            data.railLines??=Array.Empty<RailLine>();

            int Lot(int id){
                if((uint)id>=side*side)throw new InvalidDataException("Invalid lot address");
                return side==N?id:Index(id%side,id/side);
            }
            void Stops(int[] stops){
                if(stops==null)return;
                for(int k=0;k<stops.Length;k++)stops[k]=Lot(stops[k]);
            }
            foreach(var line in data.lines){
                Stops(line?.stops);
                Stops(line?.localStops);
            }
            foreach(var line in data.subway)Stops(line?.stops);
            foreach(var line in data.railLines)Stops(line?.stops);
            var homes=data.state.Properties;
            if(homes!=null)for(int k=0;k<homes.Length;k++)homes[k].Home=Lot(homes[k].Home);
            var markets=data.state.Markets;
            if(markets!=null)for(int k=0;k<markets.Length;k++)markets[k].Home=Lot(markets[k].Home);
            var accounts=data.state.Accounts;
            if(accounts!=null)for(int k=0;k<accounts.Length;k++)accounts[k].Home=Lot(accounts[k].Home);
            var records=data.state.Citizens;
            if(records!=null)for(int j=0;j<records.Length;j++){
                records[j].Home=Lot(records[j].Home);
                if(records[j].Work>=0)records[j].Work=Lot(records[j].Work);
            }

            // Validate all overrides before allocating a new region or changing
            // any global map context. Version 1 stored all cells in row order.
            if(data.planting!=null)foreach(var row in data.planting){
                if((uint)row.index>=data.tiles.Length||!data.tiles[row.index].wings.site.Active)
                    throw new InvalidDataException("Invalid planting record");
                data.tiles[row.index].wings.site.planting=row.cells;
                data.tiles[row.index].wings.site.species=row.species;
            }
            if((uint)data.streetWorksVersion>1)throw new InvalidDataException("Unsupported street works version");
            if(legacy)data.ids=new int[data.tiles.Length];
            var seen=new bool[Count];
            for(int j=0;j<data.tiles.Length;j++){
                int i=Lot(legacy?j:data.ids[j]);
                ref var t=ref data.tiles[j];
                // Secondary cells store the address plus one. Migrate their
                // row stride just like a home, workplace or transit stop.
                if(t.lotParent!=0)t.lotParent=Lot(t.lotParent-1)+1;
                if(t.serviceCurb!=0)t.serviceCurb=Lot(t.serviceCurb-1)+1;
                if(t.loadingMate!=0)t.loadingMate=Lot(t.loadingMate-1)+1;
                if(t.spanRoot!=0)t.spanRoot=Lot(t.spanRoot-1)+1;
                if(t.raised.radius!=0&&(t.kind!=Kind.Road||t.spanRoot!=i+1||!t.raised.Fits(i)||
                    t.raised.Grade>10.001f||t.raised.Clearance<5.1f))
                    throw new InvalidDataException("Invalid raised span");
                if(!t.district.Valid||seen[i] || t.kind>Kind.Offices && !Catalog.Response(t.kind) || t.kind==Kind.Parking && t.lotParent==0 && (t.decks<1||t.decks>8||t.parkingFee>30) || (uint)t.land>2 || (uint)t.design>Catalog.LastDesign(t.kind) ||
                    t.kind==Kind.Offices && !Catalog.Offered(t.kind,t.design) ||
                    (uint)t.income>3 || (uint)t.level>5 || (uint)t.build>255)throw new InvalidDataException("Invalid parcel");
                if(t.curveTo>0){
                    t.curveA=Lot(t.curveA);t.curveB=Lot(t.curveB);t.curveC=Lot(t.curveC);
                }
                seen[i]=true;
                data.ids[j]=i;
            }
            int oldWorld=Bay.World;
            bool previous=Bay.Delta;
            var oldRegion=RealRegion.Current;
            var oldLandscape=Bay.Generated;
            Tile[] all;
            try{
                Bay.World=data.world;Bay.Delta=data.delta;
                RealRegion.Current=null;Bay.Generated=null;
                if(data.world>=5){
                    data.source=new RealRegion(data.world,data.version>=4&&data.mixedMap,data.unionSquare);
                    all=(Tile[])data.source.template.Clone();
                }else if(data.landscape.version!=0){
                    data.generated=new GeneratedMap(data.landscape);
                    all=data.generated.tiles;
                }else all=Bay.Generate(false);
                for(int j=0;j<data.tiles.Length;j++)all[data.ids[j]]=data.tiles[j];
                if(data.streetWorksVersion>0)foreach(int id in data.ids){
                    ref var t=ref all[id];
                    if(t.loadingMate>0&&all[t.loadingMate-1].loadingMate!=id+1){
                        t.loadingMate=0;t.loadingStart=t.loadingEnd=t.loadingSide=0;
                    }
                    if(t.spanRoot<=0)continue;
                    int root=t.spanRoot-1;
                    var deck=all[root].raised;
                    if(!deck.Fits(root)||(id-root)%deck.Step!=0||System.Math.Abs(id-root)>deck.radius*deck.Step)
                        throw new InvalidDataException("Invalid span reservation");
                    if(id==root)for(int j=-deck.radius;j<=deck.radius;j++)
                        if(all[root+j*deck.Step].spanRoot!=root+1)throw new InvalidDataException("Incomplete span");
                }
                if(data.mappedWaste is {Length:>0} balances){
                    if(data.source==null||balances.Length>2*Count||balances.Length%2!=0)
                        throw new InvalidDataException("Invalid waste balances");
                    for(int j=0;j<balances.Length;j+=2){
                        int id=balances[j],amount=balances[j+1];
                        if((uint)id>=Count||seen[id]||!all[id].mapped||amount<=0||amount>100000000)
                            throw new InvalidDataException("Invalid waste balance");
                        seen[id]=true;
                        all[id].refuse=amount;
                    }
                }
                if(data.version==9)RestoreParcels(all,data.parcels);
                Gardens.Restore(all,data.gardens);
                RealRegion.Current=data.source;Bay.Generated=data.generated;
                LaneConnections.Restore(all,data.lanePlans);
                if(!data.streetFronts){
                    RealRegion.Current=data.source;
                    HomeFronts.RetainHomes(all);
                }
                else if(data.homeWalks!=null)foreach(int packed in data.homeWalks){
                    int id=packed>>3,dir=packed&7;
                    if((uint)id>=Count||dir<1||dir>4||all[id].kind!=Kind.Homes)
                        throw new InvalidDataException("Invalid home access path");
                    all[id].homeWalk=(byte)dir;
                }
                EarthField.For(all).Load(data.grades,data.runoff);
                EarthField.For(all).RestoreMeter(data.runoffMeter);
                PublicPaths.For(all).Restore(all,data.paths);
            }finally{
                Bay.Generated=oldLandscape;
                RealRegion.Current=oldRegion;
                Bay.World=oldWorld;Bay.Delta=previous;
            }
            if(data.version>=8){
                if(data.finishes==null||data.finishes.Length>data.tiles.Length)throw new InvalidDataException("Invalid appearance list");
                bool bands=data.floorStyles!=null&&data.floorStyles.Length>0;
                if(bands&&data.floorStyles.Length!=data.finishes.Length)throw new InvalidDataException("Invalid floor styles");
                for(int j=0;j<data.finishes.Length;j++){
                    int packed=data.finishes[j],id=packed>>8;
                    var look=new BuildingStyle{finish=(byte)(packed&255),bands=bands?data.floorStyles[j]:(byte)0};
                    if((uint)id>=Count||all[id].mapped||all[id].lotParent!=0||all[id].kind<Kind.Homes||all[id].style.Key!=0||
                       look.Key==0||!look.Valid)throw new InvalidDataException("Invalid appearance");
                    all[id].style=look;
                }
            }
            if(!Footprint.ValidMap(all))throw new InvalidDataException("Invalid building footprint");
            ValidateLineDays(data.transitDays,data.state.Day);
            ValidateQuay(data.state.quay);
            data.tiles=all;
            return data;
        }

        Snapshot ReadSlot(bool automatic,string prior,out bool backup,out bool autosave,string selectedBranch=null)
        {
            // An import button covers both old slots. Fusion's Load and Restore
            // actions each refer to one explicit slot plus its previous backup.
            Exception last=null;
            for(int slot=0;slot<(prior==null?1:2);slot++){
                autosave=prior==null?automatic:slot==1;
                string path=prior==null?BranchFile(selectedBranch??branch,autosave):PreviousPath(prior,autosave);
                for(int copy=0;copy<2;copy++){
                    backup=copy!=0;
                    string candidate=backup?path+".bak":path;
                    if(!File.Exists(candidate))continue;
                    try{
                        var loaded=ReadSave(candidate);
                        loaded.written=File.GetLastWriteTime(candidate);loaded.automatic=autosave;
                        if(!backup)rejectedSaves.TryRemove(path,out _);
                        return loaded;
                    }
                    catch(Exception e)when(e is IOException || e is InvalidDataException ||
                        e is UnauthorizedAccessException || e is ArgumentException || e is FormatException){
                        if(!backup&&prior==null)rejectedSaves[path]=0;
                        last=e;
                    }
                }
            }
            throw last??new FileNotFoundException("No saved city found");
        }

        void LoadCity(bool automatic,bool legacy=false,bool workshop=false,string prior=null)
        {
            FinishSave();
            prior??=workshop?"Metro":legacy?"Harbor":null;
            if(!diagnostic){LoadWithStages(automatic,prior,branch);return;}
            try{
                var data=ReadSlot(automatic,prior,out bool backup,out bool autosave);
                Begin(false,data);
                if(prior!=null)Notify("Imported "+city+(backup?" from backup":autosave?" from autosave":""));
                else Notify(unavailablePack?"Local style missing. City originals restored.":backup?"Restored the previous backup":city+" loaded");
            }catch(Exception e){Debug.LogWarning(e.Message);Close();Notify("No compatible city found. Your saves are unchanged.");}
        }
    }
}
