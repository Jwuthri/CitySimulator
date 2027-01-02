using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Process=System.Diagnostics.Process;
using ProcessStartInfo=System.Diagnostics.ProcessStartInfo;

namespace Haven
{
    // The updater publishes a whole set of related files at once. Never look
    // inside a staging directory, or mix streets and indices from different runs.
    internal sealed class ParisUpdates
    {
        [Serializable] internal sealed class Entry {
            public string id,folder,stamp,issue,note;
            public long[] sizes,checks;
            public long retry;
        }
        [Serializable] sealed class Index {public Entry[] entries;public string active;}
        internal static readonly string[] Groups={"transit","trains","boats","counts","layers","bikes","map","footfall"};
        internal static readonly string[] Names={"Public transport","Mainline rail","Boat calendars","Traffic archive","Open data","Vélib’ routes","Streets & buildings","Pedestrian model"};
        static readonly string[][] Files={
            new[]{"ParisTransit.bin"},new[]{"ParisMainline.bin"},new[]{"ParisBoats.json"},
            new[]{"ParisCounts.bin"},new[]{"ParisLayers.json"},new[]{"ParisVelib.bin","ParisVelibSample.bin"},
            new[]{"5.city","ParisWorld.bin","ParisLife.bin","ParisLinks.bin","ParisSeine.json","Paris7.png","Paris9.png","Paris11.png","5.roads","5.fit"},new[]{"ParisFootfall.json"}
        };
        internal readonly string seed=Path.Combine(Application.streamingAssetsPath,"Regions");
        readonly string cache=Path.Combine(Application.persistentDataPath,"LiveParis","v1");
        readonly Dictionary<string,Entry> entries=new();
        internal readonly Dictionary<string,string> loaded=new();
        internal string active,problem;
        static Process worker;
        double next;
        long changed;
        Task<Index> reading;
        internal bool Ready;
        static readonly uint[] crcTable=Table();
        static uint[] Table(){
            var t=new uint[256];
            for(uint i=0;i<256;i++){
                uint v=i;
                for(int k=0;k<8;k++)v=(v>>1)^((v&1)==1?0xedb88320u:0u);
                t[i]=v;
            }
            return t;
        }
        static long Checksum(string path){
            using var file=File.OpenRead(path);
            var bytes=new byte[65536];uint v=uint.MaxValue;
            int n;
            while((n=file.Read(bytes,0,bytes.Length))>0)
                for(int i=0;i<n;i++)v=crcTable[(v^bytes[i])&255]^(v>>8);
            return ~v;
        }
        internal string Folder(string job)=>entries.TryGetValue(job,out var row)&&!string.IsNullOrEmpty(row.folder)?
            Path.Combine(cache,row.folder):seed;
        internal Entry Edition(string job)=>entries.TryGetValue(job,out var entry)?entry:null;
        internal string Info(int i){
            string job=Groups[i];
            if(problem!=null)return problem;
            if(!entries.TryGetValue(job,out var row))return "Installed data";
            string info=Folder(job)==seed?"Installed data":row.stamp;
            if(!string.IsNullOrEmpty(row.issue))return info+" · Update failed";
            if(loaded.TryGetValue(job,out string folder)&&folder!=Folder(job))
                return job=="map"?"Ready · Reopen Live Paris":"Ready to load";
            string prefix=job=="trains"||job=="transit"?"through ":job=="counts"?"week of ":"";
            return info+(string.IsNullOrEmpty(row.note)?"":" · "+prefix+row.note);
        }
        internal bool Running=>worker!=null&&!worker.HasExited;
        internal string Status{
            get{
                if(problem!=null)return "Update unavailable";
                int i=Array.IndexOf(Groups,active);
                if(Running)return i<0?"Checking data…":"Updating "+Names[i].ToLowerInvariant();
                foreach(var row in entries.Values)if(!string.IsNullOrEmpty(row.issue))return "Some updates failed";
                return "Data updates";
            }
        }
        string localRoot;
        Process localWorker;
        internal bool WorldRunning=>localWorker!=null&&!localWorker.HasExited;
        internal string WorldFolder(int id){
            try{
                var pointer=Path.Combine(localRoot,"current.txt");
                if(File.Exists(pointer)){
                    string name=File.ReadAllText(pointer).Trim();
                    if(name.StartsWith($"city{id}-",StringComparison.Ordinal)&&name==Path.GetFileName(name)){
                        string folder=Path.Combine(localRoot,name);
                        if(id is 9 or 10 or 11){
                            var meta=Path.Combine(folder,"edition.json");
                            if(!File.Exists(meta))return seed;
                            string feeds=File.ReadAllText(meta);
                            if(id==9&&!feeds.Contains("toeibus")||id==10&&(!feeds.Contains("amb")||!feeds.Contains("tmb2359")||!feeds.Contains("tmb_current"))||
                               id==11&&!feeds.Contains("express"))return seed;
                        }
                        if(File.Exists(Path.Combine(folder,$"World{id}.bin"))&&File.Exists(Path.Combine(folder,$"Bikes{id}.bin"))&&
                            File.Exists(Path.Combine(folder,$"Places{id}.json")))return folder;
                    }
                }
            }catch(Exception){problem="Cache unavailable";}
            return seed;
        }
        internal void StartWorld(int id){
            localRoot=Path.Combine(Application.persistentDataPath,"LiveParis","World",id.ToString());
            try{
                Directory.CreateDirectory(localRoot);
                string exe=Path.Combine(Application.dataPath,"Helpers","ParisData");
                if(Application.isEditor)exe=Path.GetFullPath(Path.Combine(Application.dataPath,"../Build/inputs/ParisUpdater/bin/ParisData"));
                var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=localRoot};
                info.Arguments=$"\"{localRoot}\" \"{seed}\" --world {id}";
                localWorker=Process.Start(info);
            }catch(Exception e){problem="Update unavailable";Debug.LogWarning(e.Message);}
        }
        internal bool WorldDone;
        internal bool FinishedWorld(){
            if(WorldDone||WorldRunning)return false;
            WorldDone=true;
            if(localWorker!=null&&localWorker.ExitCode!=0)problem="Refresh failed";
            localWorker?.Dispose();localWorker=null;
            return true;
        }
        internal void Start(){
            try{
                Directory.CreateDirectory(cache);
                string exe=Path.Combine(Application.dataPath,"Helpers","ParisData");
                if(Application.isEditor)exe=Path.GetFullPath(Path.Combine(Application.dataPath,"../Build/inputs/ParisUpdater/bin/ParisData"));
                if(!Running){
                    worker?.Dispose();worker=null;
                    string Quote(string path)=>"\""+path.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
                    string options=Array.IndexOf(Environment.GetCommandLineArgs(),"-refreshParisTransit")>=0?" --refresh-transit":"";
                    worker=Process.Start(new ProcessStartInfo(exe,Quote(cache)+" "+Quote(seed)+options){
                        UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cache
                    });
                }
                Debug.Log("Live Paris · automatic data check · "+cache);
            }catch(Exception e){problem="Helper unavailable";Debug.LogWarning("Live Paris · "+e.Message);}
            Poll(0);
        }
        internal void Poll(double now){
            try{
                if(reading!=null){
                    if(!reading.IsCompleted)return;
                    var task=reading;reading=null;Ready=true;
                    var index=task.GetAwaiter().GetResult();
                    active=index.active;
                    foreach(var row in index.entries)entries[row.id]=row;
                }
                if(now<next)return;
                next=now+2;
                if(worker!=null&&worker.HasExited&&worker.ExitCode!=0)problem="Helper stopped";
                string path=Path.Combine(cache,"state.json");
                if(!File.Exists(path)){Ready=true;return;}
                long stamp=File.GetLastWriteTimeUtc(path).Ticks;
                if(stamp==changed)return;
                changed=stamp;
                var trusted=new HashSet<string>();
                foreach(var row in entries.Values)if(!string.IsNullOrEmpty(row.folder))trusted.Add(row.folder);
                reading=Task.Run(()=>{
                    var snapshot=JsonUtility.FromJson<Index>(File.ReadAllText(path));
                    foreach(var row in snapshot.entries){
                        int id=Array.IndexOf(Groups,row.id);
                        if(id<0)throw new InvalidDataException("Unknown Live Paris dataset");
                        if(string.IsNullOrEmpty(row.folder)||trusted.Contains(row.folder))continue;
                        try{
                            int count=Files[id].Length;
                            // Accept either verified legacy layout while the
                            // updater stages the missing map companions.
                            while(row.id=="map"&&count>8&&row.sizes?.Length<count&&
                                  !File.Exists(Path.Combine(cache,row.folder,Files[id][count-1])))count--;
                            if(!row.folder.StartsWith(row.id+"-",StringComparison.Ordinal)||
                               !long.TryParse(row.folder[(row.id.Length+1)..],NumberStyles.None,CultureInfo.InvariantCulture,out _)||
                               row.sizes?.Length!=count||row.checks?.Length!=count)
                                throw new InvalidDataException();
                            for(int j=0;j<count;j++){
                                string file=Path.Combine(cache,row.folder,Files[id][j]);
                                if(new FileInfo(file).Length!=row.sizes[j]||Checksum(file)!=row.checks[j])
                                    throw new InvalidDataException();
                            }
                        }catch(Exception){row.folder="";row.issue="Invalid local copy";}
                    }
                    return snapshot;
                });
            }catch(Exception e){
                Ready=true;problem="Using installed data";Debug.LogWarning("Live Paris · "+e.Message);
            }
        }
    }

    public sealed partial class Mayor
    {
        // Parsing takes place off the render thread. Apply on the main thread,
        // after the user finishes following a vehicle or inspecting a record.
        void RefreshWorld(LiveParisSession s){
            var u=s.updates;
            if(s.loading!=null){
                if(!s.loading.IsCompleted||s.transit?.selected!=null||s.velib?.selected!=null||s.velib?.station>=0)return;
                try{s.loading.GetAwaiter().GetResult()();}
                catch(Exception e){u.problem="Refresh rejected";Debug.LogWarning(e.Message);}
                s.loading=null;
            }
            if(s.place.id==12||!u.FinishedWorld())return;
            int id=s.place.id;
            string folder=u.WorldFolder(id);
            if(folder==s.worldFolder)return;
            s.loading=Task.Run<Action>(()=>{
                var timetable=new ParisTransit(Path.Combine(folder,$"World{id}.bin"),s.place);
                timetable.FitBuses(s.pulse?.atlas?.life?.heavy.Fork());
                var bikes=new ParisVelib(folder,s.place){history=s.history};
                var pois=ParisWalks.Places(folder,id);
                var counts=ParisFeeds.Counts.Read(folder,id);
                return ()=>{
                    s.transit?.Dispose();s.transit=new ParisTransitView(timetable,null){mode=timetable.lines[0].mode};
                    s.velib?.Dispose();s.velib=bikes;s.walks.places=pois;
                    s.nearby.Clear();s.data.volumes=counts;s.data.revision++;s.worldFolder=folder;s.openedNetwork=false;
                };
            });
        }
        void RefreshLiveData(LiveParisSession s){
            var updates=s.updates;
            updates.Poll(s.data.now);
            bool InUse(string job)=>((job=="trains"||job=="transit")&&s.Transit)||job=="bikes"&&s.Bikes||
                job=="layers"&&s.Layers||job=="boats"&&s.Boats||job=="counts"&&s.road!=null;
            if(s.loading!=null){
                if(!s.loading.IsCompleted||InUse(s.loadingJob))return;
                try{
                    s.loading.GetAwaiter().GetResult()();
                    updates.loaded[s.loadingJob]=s.pendingFolder;
                    Debug.Log("Live Paris · applied "+s.loadingJob);
                }catch(Exception e){s.rejectedJob=s.loadingJob;updates.problem="Update rejected";Debug.LogWarning("Live Paris · "+e.Message);}
                s.loading=null;
            }
            foreach(string job in ParisUpdates.Groups){
                string folder=updates.Folder(job);
                if(job=="map"||folder==updates.seed||folder==updates.loaded[job])continue;
                if(InUse(job)||job==s.rejectedJob)continue;
                s.loadingJob=job;
                s.pendingFolder=folder;
                s.loading=Task.Run<Action>(()=>{
                    if(job=="footfall"){
                        var updated=ParisWalks.Load(folder);
                        return ()=>s.walks.Set(updated);
                    }
                    if(job=="boats")return ()=>s.seine?.ReadCalendar(folder);
                    if(job=="layers"){
                        var layers=new ParisLayers(folder,updates.seed);
                        return ()=>{s.layers?.Dispose();s.layers=layers;};
                    }
                    if(job=="bikes"){
                        var bikes=new ParisVelib(folder);
                        return ()=>{s.velib?.Dispose();s.velib=bikes;bikes.history=s.data.history;};
                    }
                    if(job=="counts"){
                        var arcs=ParisArc.Read(Path.Combine(folder,"ParisCounts.bin"),out var monday);
                        return ()=>{
                            s.data.ReplaceArchive(arcs,monday);s.road=null;s.listRevision=-1;
                            s.traffic.Dispose();s.traffic=new ParisFlow(s.data,sim,passengers,view.material);
                        };
                    }
                    var timetable=new ParisTransit(Path.Combine(folder,job=="trains"?"ParisMainline.bin":"ParisTransit.bin"));
                    if(job=="transit")timetable.FitBuses(s.pulse?.atlas?.life?.heavy.Fork());
                    return ()=>{
                        var local=job=="transit"?timetable:s.transit?.localNetwork;
                        var trains=job=="trains"?timetable:s.transit?.mainline;
                        if(local==null)return;
                        var view=new ParisTransitView(local,trains);
                        s.transit?.Dispose();s.transit=view;
                    };
                });
                break;
            }
        }
    }
}
