using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Haven
{
    // One rolling log per map. Timestamps are UTC receipt times. The rightmost
    // observation at or before the cursor is eligible, never a future sample.
    internal sealed class ParisHistory
    {
        internal const int Window=7*86400;
        internal readonly string folder;
        readonly Dictionary<string,List<long>> logs=new();
        internal double cursor;
        internal bool Replay=>cursor>0;
        internal int speed=10,seek;
        internal bool playing,drag;
        internal bool failed;
        internal void Seek(double time,double now){
            cursor=time<=0?0:Math.Clamp(time,now-Window,now);
            playing=false;seek++;
        }
        internal void Advance(double now,float delta){
            if(!Replay)return;
            if(playing)cursor+=speed*delta;
            if(playing&&cursor>=now)Seek(0,now);
            else cursor=Math.Max(now-Window,cursor);
        }
        internal ParisHistory(string path){
            folder=path;
            try{
                Directory.CreateDirectory(path);
                long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                foreach(string file in Directory.GetFiles(path,"*.gz")){
                    var parts=Path.GetFileNameWithoutExtension(file).Split('-');
                    if(parts.Length!=2||!long.TryParse(parts[1],out long at))continue;
                    if(at<now-Window||at>now+1){File.Delete(file);continue;}
                    Log(parts[0]).Add(at);
                }
                foreach(var log in logs.Values)log.Sort();
            }catch(Exception e){failed=true;Debug.LogWarning("Live history · "+e.Message);}
        }
        internal List<long> Log(string key){
            if(!logs.TryGetValue(key,out var log))logs[key]=log=new();
            return log;
        }
        internal long Find(string key,int age,int back=0){
            if(!Replay)return 0;
            var log=Log(key);
            int i=log.BinarySearch((long)cursor);
            if(i<0)i=~i-1;
            i-=back;
            return i>=0&&cursor-log[i]<=age?log[i]:0;
        }
        string FileAt(string key,long at)=>Path.Combine(folder,key+"-"+at+".gz");
        // Compress on the feed decoder thread. Commit a complete, validated
        // sample under its final name before advertising it on the timeline.
        internal static byte[] Pack(string raw){
            using var buffer=new MemoryStream();
            using(var gz=new GZipStream(buffer,System.IO.Compression.CompressionLevel.Fastest,true)){
                byte[] bytes=Encoding.UTF8.GetBytes(raw);
                gz.Write(bytes,0,bytes.Length);
            }
            return buffer.ToArray();
        }
        internal void Record(string key,double clock,byte[] bytes){
            long at=(long)clock;
            var log=Log(key);
            if(log.Count>0&&at<=log[^1])return;
            try{
                string file=FileAt(key,at);
                File.WriteAllBytes(file+".part",bytes);
                File.Move(file+".part",file);
                log.Add(at);
                while(log.Count>0&&at-log[0]>Window){
                    File.Delete(FileAt(key,log[0]));log.RemoveAt(0);
                }
            }catch(Exception e){if(!failed)Debug.LogWarning("Live history · "+e.Message);failed=true;}
        }
        internal string Read(string key,long time){
            using var input=File.OpenRead(FileAt(key,time));
            using var gz=new GZipStream(input,CompressionMode.Decompress);
            using var buffer=new MemoryStream();
            byte[] block=new byte[16384];int n;
            while((n=gz.Read(block,0,block.Length))>0){
                if(buffer.Length+n>16000000)throw new InvalidDataException("Bad archive size");
                buffer.Write(block,0,n);
            }
            return Encoding.UTF8.GetString(buffer.ToArray());
        }
        // The response for national roads covers all of France. Retain only
        // the local, public geometry and bulletin fields used by the game.
        [Serializable] sealed class Events {public Item[] rows;}
        [Serializable] sealed class Item {
            public string key,kind,road,note,provider;
            public long from,until;
            public Vector3[] points;
            public Vector3 position;
            public bool both;
        }
        internal static byte[] Pack(List<ParisIncident> reports){
            var rows=reports.ConvertAll(r=>new Item{key=r.key,kind=r.kind,road=r.road,note=r.note,provider=r.provider,
                from=r.from.UtcDateTime.Ticks,until=r.until.UtcDateTime.Ticks,points=r.points,position=r.position,both=r.both});
            return Pack(JsonUtility.ToJson(new Events{rows=rows.ToArray()}));
        }
        internal sealed class Channel {
            internal long stamp;
            internal List<ParisIncident> rows=new();
            internal bool Load(ParisHistory h,string key,int age){
                long at=h.Find(key,age);
                if(at==stamp)return false;
                rows.Clear();stamp=at;
                if(at!=0)try{
                    foreach(var r in JsonUtility.FromJson<Events>(h.Read(key,at)).rows)
                        rows.Add(new ParisIncident{key=r.key,kind=r.kind,road=r.road,note=r.note,provider=r.provider,
                            from=new DateTimeOffset(r.from,TimeSpan.Zero),until=new DateTimeOffset(r.until,TimeSpan.Zero),
                            points=r.points,position=r.position,both=r.both});
                }catch(Exception){rows.Clear();h.failed=true;}
                return true;
            }
        }
    }
}
