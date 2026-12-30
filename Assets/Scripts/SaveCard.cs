using System;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A small, optional map thumbnail next to the save. Do not deserialize
        // a whole city to show the Load dialog or depend on this file to load.
        const int MapPixels=144;
        sealed class SaveCard
        {
            internal string name;
            internal int day,population,money,net,version;
            internal byte[] pixels;
            internal ReviewHistory history;
        }
        SaveCard DescribeSave(Snapshot data){
            int left=N,right=0,bottom=N,top=0;
            foreach(int address in data.ids){
                int x=address%N,z=address/N;
                left=Math.Min(x,left);right=Math.Max(x,right);
                bottom=Math.Min(z,bottom);top=Math.Max(z,top);
            }
            if(RealRegion.Active){left=bottom=0;top=right=N-1;}
            int span=Math.Clamp(Math.Max(top-bottom,right-left)+12,48,N);
            int x0=Math.Clamp((left+right-span)/2,0,N-span),z0=Math.Clamp((bottom+top-span)/2,0,N-span);
            var pixels=new byte[MapPixels*MapPixels*3];
            for(int z=0,i=0;z<MapPixels;z++)
            for(int x=0;x<MapPixels;x++){
                var t=tiles[Index(x0+x*span/MapPixels,z0+z*span/MapPixels)];
                var c=t.kind!=Kind.Empty?Solid(UseScale[UseIndex(t.kind)]):Solid(t.land==Land.Sea?0x20465a:t.land==Land.Ridge?0x475a46:0x274140);
                pixels[i++]=c.r;pixels[i++]=c.g;pixels[i++]=c.b;
            }
            var stats=sim.Stats;
            return new SaveCard{version=data.version,name=city,day=wallet.Day,population=stats.Population,money=wallet.Money,net=stats.Net,pixels=pixels,history=ReviewHistory.Capture(data.state,StreetSnapshot(data.streetReadings))};
        }
        static void StoreCard(string path,SaveCard data){
            try{
                using var file=new BinaryWriter(File.Create(path+".preview"));
                file.Write(File.GetLastWriteTimeUtc(path).Ticks);file.Write(data.name);
                file.Write(data.day);file.Write(data.population);file.Write(data.money);file.Write(data.net);
                file.Write(data.pixels);file.Write(data.version);
                data.history?.Write(file);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        Texture2D saveThumbnail;
        SaveCard slot;
        string slotPath;
        long slotTime;
        void ReadCard(string path){
            slot=null;slotPath=path;
            try{
                if(!File.Exists(path)||!File.Exists(path+".preview"))return;
                slotTime=File.GetLastWriteTimeUtc(path).Ticks;
                using var r=new BinaryReader(File.OpenRead(path+".preview"));
                if(r.BaseStream.Length>MaxPreview||r.ReadInt64()!=slotTime)return;
                var card=new SaveCard{name=r.ReadString(),day=r.ReadInt32(),population=r.ReadInt32(),money=r.ReadInt32(),net=r.ReadInt32()};
                var rgb=r.ReadBytes(MapPixels*MapPixels*3);
                if(rgb.Length!=MapPixels*MapPixels*3)return;
                if(!saveThumbnail)saveThumbnail=new Texture2D(MapPixels,MapPixels,TextureFormat.RGB24,false){filterMode=FilterMode.Point};
                saveThumbnail.LoadRawTextureData(rgb);saveThumbnail.Apply(false);
                if(r.BaseStream.Length-r.BaseStream.Position>=4)card.version=r.ReadInt32();
                slot=card;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(FormatException){}
        }
        void SlotCard(float x,float y){
            GUI.DrawTexture(R(x,y,134,134),saveThumbnail);
            x+=151;
            Txt(R(x,y+2,218,27),slot.name,18,Mint,true);
            Txt(R(x,y+34,218,22),$"Day {slot.day+1:N0}    ·    {slot.population:N0} residents",13,Pearl);
            Txt(R(x,y+59,218,22),Money(slot.money)+" in treasury",14,White,true);
            Txt(R(x,y+83,218,22),Money(slot.net)+" / month",13,slot.net<0?Rose:Mint);
            Txt(R(x,y+110,218,22),new DateTime(slotTime,DateTimeKind.Utc).ToLocalTime().ToString("d MMM yyyy   HH:mm"),13,Muted);
        }
    }
}
