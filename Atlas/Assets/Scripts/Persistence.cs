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
        Task saveTask;
        string LegacyPath(bool automatic){
            var path=Path.Combine(Path.GetDirectoryName(FileName()),automatic?"Metro-auto.tide":"Metro.tide");
            if(File.Exists(path))return path;
            return Path.Combine(Path.GetDirectoryName(FileName()),automatic?"Harbor-auto.tide":"Harbor.tide");
        }
        bool HasLegacy=>File.Exists(LegacyPath(false))||File.Exists(LegacyPath(true));
        Snapshot SnapshotNow(){
            int n=0;
            bool Changed(int i)=>RealRegion.Active?!tiles[i].mapped&&(tiles[i].kind!=Kind.Empty||RealRegion.Current.template[i].mapped):tiles[i].kind!=Kind.Empty;
            for(int i=0;i<Count;i++)if(Changed(i))n++;
            var data=new Snapshot{sites=RealRegion.Active?RealRegion.Current.CaptureSites():null,tiles=new Tile[n],ids=new int[n],state=sim.CaptureState(),railLines=rail.Snapshot(),lines=buses.Capture(),city=city,
                focus=focus,angle=angle,tilt=tilt,distance=distance,clock=clock,localTime=localTime,world=Bay.World,delta=Bay.Delta};
            for(int i=0,k=0;i<Count;i++)if(Changed(i)){
                data.ids[k]=i;data.tiles[k++]=tiles[i];
            }
            return data;
        }
        static void WriteSave(string path,Snapshot data){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var file=File.Create(path+".tmp"))
            using(var zip=new GZipStream(file,System.IO.Compression.CompressionLevel.Fastest))
            using(var writer=new StreamWriter(zip))writer.Write(JsonUtility.ToJson(data));
            if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");
            else File.Move(path+".tmp",path);
        }
        void Save(bool automatic=false){
            if(!automatic&&panel==Panel.City)Close();
            try{
                string path=FileName(automatic);
                if(saveTask!=null){if(automatic&&!saveTask.IsCompleted)return;FinishSave();}
                var data=SnapshotNow();
                if(automatic)saveTask=Task.Run(()=>WriteSave(path,data));
                else{WriteSave(path,data);Notify(city+" saved");}
            } catch(Exception e){Debug.LogWarning(e.Message);Notify("Could not save the city. Check free space.");}
        }
        void FinishSave(){
            if(saveTask==null)return;
            try{saveTask.GetAwaiter().GetResult();}
            catch(Exception e){Debug.LogWarning(e.Message);Notify("Autosave failed. Check free space.");}
            finally{saveTask=null;}
        }
        static Snapshot ReadSave(string path){
            Snapshot data;
            using(var file=File.OpenRead(path))
            using(var zip=new GZipStream(file,CompressionMode.Decompress))
            using(var reader=new StreamReader(zip))data=JsonUtility.FromJson<Snapshot>(reader.ReadToEnd());
            if(data==null||data.state==null||data.tiles==null||data.tiles.Length>Count)throw new InvalidDataException();
            bool legacy=data.version==1;
            if(legacy){
                if(data.tiles.Length!=128*128)throw new InvalidDataException();
                data.delta=false;data.localTime=7.25f;
            }else if((data.version!=2&&data.version!=3&&data.version!=4)||data.ids?.Length!=data.tiles.Length)throw new InvalidDataException();
            if((uint)data.world>11)throw new InvalidDataException();
            int oldWorld=Bay.World;bool previous=Bay.Delta;
            Tile[] all;
            try{
                Bay.World=data.world;Bay.Delta=data.delta;
                if(data.world>=5){
                    data.source=new RealRegion(data.world);
                    all=(Tile[])data.source.template.Clone();
                }else all=Bay.Generate(false);
            }finally{Bay.World=oldWorld;Bay.Delta=previous;}
            int Shift(int v)=>v<0?v:Index(v%256,v/256);
            if(data.version==2){
                if(data.lines!=null)foreach(var l in data.lines)if(l?.stops!=null)for(int j=0;j<l.stops.Length;j++)l.stops[j]=Shift(l.stops[j]);
                var records=data.state.Citizens;
                if(records!=null)for(int j=0;j<records.Length;j++){
                    records[j].Home=Shift(records[j].Home);records[j].Work=Shift(records[j].Work);
                }
            }
            for(int j=0;j<data.tiles.Length;j++){
                int i=legacy?Index(j%128,j/128):data.ids[j];
                Tile t=data.tiles[j];
                if(data.version==2){
                    i=Shift(i);
                    if(t.curveTo>0){t.curveA=Shift(t.curveA);t.curveB=Shift(t.curveB);t.curveC=Shift(t.curveC);}
                }
                if((uint)i>=Count || (uint)t.kind>9 || (uint)t.design>3 || (uint)t.income>3 || (uint)t.level>5 || (uint)t.build>16)throw new InvalidDataException();
                all[i]=t;
            }
            data.source?.RestoreSites(data.sites,all);
            data.tiles=all;
            return data;
        }
        void LoadCity(bool automatic,bool legacy=false){
            FinishSave();
            string path=legacy?LegacyPath(!File.Exists(LegacyPath(false))):FileName(automatic);
            try{
                Snapshot data;
                bool backup=false;
                try{data=ReadSave(path);}
                catch(Exception)when(File.Exists(path+".bak")){data=ReadSave(path+".bak");backup=true;}
                Begin(false,data);
                Notify(backup?"Restored the previous backup":legacy?"Imported a copy of "+city:city+" loaded");
            }catch(Exception e){Debug.LogWarning(e.Message);Close();Notify("Could not read the city file.");}
        }
    }
}
