using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Each Mac player has its own private inbox. Python publishes complete
        // requests by rename. Only the Unity thread touches the active city.
        [Serializable] sealed class LiveRequest {
            public string action="",question="";
            public int limit=0, value, id, line, tile, radius;
            public string option,mandate;
            public bool preview;
            public long expires=0;
        }
        [Serializable] sealed class LiveReply {
            public string error="",city,at,query,data;
            public int day,total;
            public bool paused;
            public List<ResearchSearch.Hit> results=new List<ResearchSearch.Hit>();
        }

        string liveInbox;
        float nextLivePoll;

#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        [DllImport("libSystem.B.dylib",EntryPoint="mkdir",SetLastError=true)]
        static extern int MakeLiveDirectory(string path,int mode);
#endif
        void StartLiveSearch(){
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            if(diagnostic||Application.isBatchMode||Array.IndexOf(Environment.GetCommandLineArgs(),"-noLiveSearch")>=0)return;
            try{
                var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".citysim","live");
                Directory.CreateDirectory(root);
                using var process=System.Diagnostics.Process.GetCurrentProcess();
                string folder=Path.Combine(root,process.Id+"-"+Guid.NewGuid().ToString("N"));
                if(MakeLiveDirectory(folder,448)!=0)throw new IOException("Cannot create private session folder");
                liveInbox=folder;
                File.WriteAllText(Path.Combine(folder,"version"),liveControl?"control-1":"read-1");
            }catch(Exception ex){Debug.LogWarning("Live search unavailable: "+ex.Message);}
#endif
        }

        void StopLiveSearch(){
            EndMandate("Stopped");
            if(liveInbox==null)return;
            try{Directory.Delete(liveInbox,true);}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            liveInbox=null;
        }

        void PollLiveSearch(){
            if(liveInbox==null||Time.unscaledTime<nextLivePoll)return;
            nextLivePoll=Time.unscaledTime+.1f;
            try{
                // One request per poll bounds work even if multiple clients submit.
                foreach(string file in Directory.EnumerateFiles(liveInbox,"*.request")){
                    if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file),"N",out _))continue;
                    string reply=Path.ChangeExtension(file,"reply"),temp=reply+".tmp";
                    var response=new LiveReply();
                    try{
                        if(new FileInfo(file).Length>8192)throw new ArgumentException();
                        var request=JsonUtility.FromJson<LiveRequest>(File.ReadAllText(file));
                        if(request==null||request.expires<=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())continue;
                        CheckMandate(request);
                        if(request.action=="search"||request.action=="clear"||request.action=="current")
                            ApplyLiveSearch(request,response);
                        else ApplyLiveControl(request,response);
                        RecordMayorAction(request,response);
                    }catch(ArgumentException e){response.error=e.Message;}
                    catch(Exception e){Debug.LogException(e);response.error="Live command failed. Check the player log before retrying.";}
                    finally{File.Delete(file);}
                    File.WriteAllText(temp,JsonUtility.ToJson(response));
                    File.Move(temp,reply);
                    break;
                }
            }catch(IOException){nextLivePoll=Time.unscaledTime+1;}
            catch(UnauthorizedAccessException){liveInbox=null;}
        }

        void ApplyLiveSearch(LiveRequest request,LiveReply reply){
            if(preparing!=0||!SearchAvailable){
                reply.error="Return to the visible city map in Inspect mode before searching.";return;
            }
            if(request.limit<1||request.limit>1000)throw new ArgumentException();
            switch(request.action){
                case "search":
                    trackedCitizen=0;
                    string text=request.question?.Trim();
                    if(string.IsNullOrEmpty(text)||text.Length>256||Array.Exists(text.ToCharArray(),char.IsControl))
                        throw new ArgumentException();
                    ResetSearch();
                    searchedCity=sim;
                    searchText=text;
                    query=new CityQuery(text);
                    RefreshSearch(true);
                    break;
                case "clear":trackedCitizen=0;ResetSearch();break;
                case "current":
                    if(query!=null&&(searchMinute!=(int)(localTime*60)||searchRevision!=sim.Revision))
                        RefreshSearch(true);
                    break;
                default:throw new ArgumentException();
            }
            reply.city=city;reply.at=ClockText((int)(localTime*60));reply.day=sim.State.Day;
            reply.paused=Pace==0;reply.query=searchText;reply.total=results.Count;
            for(int i=0;i<Math.Min(request.limit,results.Count);i++){
                var hit=results[i];
                if(hit.place!=null){
                    reply.results.Add(new ResearchSearch.Hit{type="place",name=hit.place.name,lot=hit.lot});
                }else if(hit.id==0){
                    reply.results.Add(new ResearchSearch.Hit{type="building",name=LotTitle(hit.lot),lot=hit.lot});
                }else if(sim.TryCitizen(hit.id,out var c)){
                    bool traveling=c.OutingTrip(localTime,out _,out _,out _)||c.Trip(localTime,out _,out _,out _);
                    reply.results.Add(new ResearchSearch.Hit{type="resident",id=c.Id,name=c.Name,age=c.Age,
                        job=c.Occupation,activity=ActivityAt(c),lot=hit.lot,traveling=traveling});
                }
            }
        }
    }
}
