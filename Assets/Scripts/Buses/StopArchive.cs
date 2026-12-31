using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class Passengers
    {
        // Keep distinct stop indices even if two directions use the same street.
        readonly Dictionary<(int day,int line,int route,int stop,int hour),StopHour> stopLog=new();
        int prunedDay=-1;
        void PruneStops(){
            int today=sim.State.Day;
            if(prunedDay==today)return;
            prunedDay=today;
            var old=new List<(int,int,int,int,int)>();
            foreach(var key in stopLog.Keys)if(key.day<today-7||key.day>today)old.Add(key);
            foreach(var key in old)stopLog.Remove(key);
        }
        void ArchiveStop(StopHour row){
            PruneStops();
            stopLog[(row.day,row.line,row.route,row.stop,row.hour)]=row;
        }
        internal StopHour[] CompletedStops(){
            PruneStops();
            var result=new List<StopHour>();
            foreach(var h in stopLog.Values)if(h.day<sim.State.Day||buses.Lines[h.line].signature!=h.route)result.Add(h);
            return result.ToArray();
        }
        internal void RestoreStops(StopHour[] data){
            if(data==null)return;
            foreach(var h in data){
                if(h.day<sim.State.Day-7||h.day>sim.State.Day||(uint)h.line>=M||(uint)h.stop>=BusNetwork.MaxStops||
                    (uint)h.hour>=24||h.calls<=0||h.vehicles<=0||!float.IsFinite(h.last)||(int)(h.last/60)!=h.hour||
                    !float.IsFinite(h.longest)||!float.IsFinite(h.delay))continue;
                ArchiveStop(h);
            }
        }
        internal StopHour Past(int day,int line,int route,int stop,int hour)=>
            stopLog.TryGetValue((day,line,route,stop,hour),out var row)?row:default;
        internal void Versions(int line,int stop,List<int> result){
            PruneStops();result.Clear();
            result.Add(buses.Lines[line].signature);
            foreach(var r in stopLog.Values)if(r.day<sim.State.Day&&r.line==line&&r.stop==stop&&!result.Contains(r.route))result.Add(r.route);
        }
    }
    public sealed partial class Mayor
    {
        readonly List<int> stopVersions=new();
        int archiveVersion,archiveDay=-1,archiveLine=-1,archiveStop=-1;
        void HistoryStrip(BusLine line,int stop,int hour){
            float x=22,y=Max(83,BarTop-422);
            if(archiveLine!=busIndex||archiveStop!=stop){archiveLine=busIndex;archiveStop=stop;archiveVersion=0;archiveDay=-1;}
            passengers.Versions(busIndex,stop,stopVersions);
            archiveVersion=Clamp(archiveVersion,0,stopVersions.Count-1);
            int route=stopVersions[archiveVersion],seen=0,calls=0,left=0,transfers=0;
            int worst=-1,rank=-1,place=-1;float gap=0;
            StopHour sample=default;
            Card(R(x,y,466,401));x+=16;y+=12;
            Txt(R(x,y,283,32),$"Stop {stop+1}    /    {hour:00}:00 – {hour:00}:59",18,White,true);
            if(LotTab(R(x+285,y,149,31),archiveVersion==0?"Current route":"Earlier route "+archiveVersion,true)){
                archiveVersion=(archiveVersion+1)%stopVersions.Count;archiveDay=-1;return;
            }
            for(int j=0;j<7;j++){
                int day=wallet.Day-7+j;
                var h=passengers.Past(day,busIndex,route,stop,hour);
                bool known=h.calls>0;
                var rect=R(x+62*j,y+46,58,66);
                Fill(rect,day==archiveDay?Selected:Soft,6);
                Txt(R(rect.x,rect.y+3,58,22),day<0?"—":"D"+day,12,Muted,true,1);
                Txt(R(rect.x,rect.y+25,58,21),known?h.calls.ToString():"—",15,White,true,1);
                Txt(R(rect.x,rect.y+45,58,18),known?h.left+" left":"no data",11,h.left>0?Gold:Muted,false,1);
                if(!known)continue;
                if(Action(rect,"Inspect completed day"))archiveDay=day==archiveDay?-1:day;
                place=h.tile;
                if(archiveDay>=0&&archiveDay!=day)continue;
                seen++;calls+=h.calls;left+=h.left;transfers+=h.transfers;
                if(h.gaps>0)gap=Max(gap,h.longest);
                if(h.left>rank){sample=h;rank=h.left;worst=day;}
            }
            void Line(int i,string title,string value,Color tone){
                float top=y+125+27*i;
                Txt(R(x,top,209,25),title,14,Muted);
                Txt(R(x+178,top,255,25),value,14,tone,true,2);
            }
            Line(0,place>=0?"Observed at "+Location(place):"Completed days",seen+" days  ·  "+calls+" calls",White);
            Line(1,"Longest observed gap",gap==0?"—":BusDuration(RoundToInt(gap)),White);
            Line(2,"Left / transfer waits",seen==0?"—":left+" events   /   "+transfers+" transfers",left>0?Gold:Mint);
            var p=line.pattern;
            if(archiveVersion==0){
                int max=buses.AvailableCoaches(busIndex);
                string duration=p==null?"—":BusDuration(RoundToInt(p.Interval*60));
                Line(3,"Scheduled interval",duration+"    ·    "+line.Fleet+" coaches",White);
                Line(4,"Extra coach",max<=line.Fleet||p==null?"No spare coach":BusDuration(RoundToInt(p.period*60/(line.Fleet+1)))+"   ·   +$32 / month",Mint);
                int loads=0,held=0,near=-1;
                for(int j=0;j<sim.DeliveryCount;j++){
                    var d=sim.DeliveryAt(j);
                    int at=sim.Frontage(d.Shop);
                    if(at<0||Journey.Blocks(at,line.stops[stop],Grid.N)>3)continue;
                    if(near<0||d.Bay>0)near=at;
                    if(d.Unload/60==hour)loads++;
                    if(d.Bay>0&&d.Unload<9*60)held++;
                }
                Line(5,"Nearby loads this hour",loads+"   ·   "+held+" before 09:00*",White);
                Txt(R(x,y+288,434,25),"* Reserved loads that a 09:00 opening would delay today.",12,Muted);
                if(near>=0&&LotTab(R(x+289,y+328,145,36),"Curb hours",false)){OpenStreetTask(near,0);return;}
            }else{
                Line(3,"Archived route",route.ToString("X8"),White);
                Txt(R(x,y+237,432,29),"Fleet comparisons use the current route only.",14,Muted);
            }
            if(sample.person>0)Txt(R(x,y+309,434,18),$"Sample   ·   D{worst}   ·   trip {sample.trip}   ·   rider #{sample.person}",12,Mint);
            if(sample.person>0&&sim.TryResident(sample.home,sample.member,out var c)&&c.Id==sample.person){
                if(LotTab(R(x,y+328,143,36),"Rider D"+worst,false)){ShowPerson(sample.home,sample.member);return;}
            }else Txt(R(x,y+328,139,36),"No matched rider",13,Muted);
            if(LotTab(R(x+145,y+328,140,36),"Compare trials",false)){OpenLineLab(busIndex,stop);return;}
        }
    }
}
