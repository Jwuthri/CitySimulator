using System;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void StormLook(LiveParisSession s,int j,bool street=false){
            var d=s.drains;
            var storm=d.storm;
            storm.selected=j;storm.playing=false;d.overlay=true;
            s.pan=false;destination=null;
            var model=storm.result;
            int low=model.nodes[j].lowRoad;
            if(street&&low>=0){
                ref var road=ref model.roads[low];
                var heading=road.b-road.a;
                float yaw=Atan2(heading.x,heading.z)*Rad2Deg;
                d.overlay=false;
                s.pulse.Terrain(13);
                LiveLook(road.Center+Vector3.up*.28f,13,yaw+7,14);
                return;
            }
            s.pulse.Terrain(155);
            LiveLook(storm.Position(j),155,0,74);
        }

        void StormBoard(LiveParisSession s,float x,float y){
            var storm=s.drains.storm;
            y+=6;
            if(Button(R(x,y,167,32),"Recorded storm",!storm.recent)&&storm.recent)storm.Switch(false);
            if(Button(R(x+173,y,169,32),"Live gauge",storm.recent)&&!storm.recent)storm.Switch(true);
            y+=36;
            var f=storm.Current;
            if(f==null){
                Txt(R(x,y,342,35),storm.issue??"Routing runoff through mapped drains…",14,LiveMuted);
                return;
            }
            var m=storm.result;
            var series=m.rain;
            string Local(int i,string format){
                var t=DateTimeOffset.FromUnixTimeSeconds(series.start+i*series.StepMinutes*60);
                return s.place.Local(t).ToString(format,CultureInfo.InvariantCulture);
            }
            Txt(R(x,y,342,22),$"{series.source}   ·   {series.minutes} min data",13,LiveMuted);
            y+=24;
            Txt(R(x,y,208,24),Local(storm.step+1,"d MMM yyyy  HH:mm"),16,White,true);
            Txt(R(x+207,y,135,24),$"{f.rain:N1} mm/h",16,AirBlue,true,2);
            y+=27;
            float maxRain=1;
            foreach(var sample in m.frames)maxRain=Max(maxRain,sample.rain);
            int count=m.frames.Length;
            float bar=342f/count;
            for(int i=0;i<count;i++){
                float left=x+bar*i;
                float h=2+34*m.frames[i].rain/maxRain;
                if(i==storm.step)Fill(R(left,y,bar-1,41),Selected,2);
                Fill(R(left+1,y+39-h,bar-3,h),i==storm.step?Mint:AirBlue,1);
                if(Action(R(left,y,bar,41),Local(i+1,"HH:mm")+$" · {m.frames[i].rain:F1} mm/h")){
                    storm.playing=false;storm.Seek(i);
                }
            }
            y+=42;
            Txt(R(x,y,79,18),Local(0,"HH:mm"),12,LiveMuted);
            Txt(R(x+77,y,188,18),storm.recent?"Interval mean · local time":series.gauges.Length>1?"Gauge mean · local time":"Rainfall · local time",12,LiveMuted,false,1);
            Txt(R(x+266,y,76,18),Local(count,"HH:mm"),12,LiveMuted,false,2);
            y+=22;
            if(Button(R(x,y,105,31),storm.playing?"Pause":"Play")){
                if(storm.step==count-1)storm.Seek(0);
                storm.playing=!storm.playing;
            }
            if(Button(R(x+110,y,51,31),$"–{series.StepMinutes}m")){storm.playing=false;storm.Seek(storm.step-1);}
            if(Button(R(x+166,y,51,31),$"+{series.StepMinutes}m")){storm.playing=false;storm.Seek(storm.step+1);}
            if(Button(R(x+222,y,120,31),"Peak water")){storm.playing=false;storm.Seek(m.peak);}
            y+=41;
            f=storm.Current;
            Fill(R(x,y,342,1),Line);
            y+=8;
            var red=Solid(0xff7964);
            Txt(R(x,y,170,24),$"{f.overflow:N0} overflowing",15,red,true);
            Txt(R(x+171,y,171,24),$"{f.flooded:N0} pools ≥ 1 cm",15,AirBlue,true,2);
            y+=23;
            Txt(R(x,y,342,22),$"{f.surface:N0} m³ on streets   ·   {m.links:N0} pipe links",13,White);
            y+=26;
            if(!s.drains.overlay&&distance<=360){
                var flood=storm.flood;
                Txt(R(x,y,342,20),$"Nearby  ·  {flood.cars} vehicles affected  ·  {flood.stopped} stopped",13,White);
                Txt(R(x,y+20,342,20),$"{flood.walkers} pedestrians affected  ·  {flood.waiting} waiting",13,AirBlue);
            }else{
            Fill(R(x+2,y+5,10,10),red,5);
            Txt(R(x+19,y,127,20),"Overflow",13,LiveMuted);
            for(int i=0;i<6;i++)Fill(R(x+148+6*i,y+5,6,10),Color.Lerp(Solid(0x21c6ff),Solid(0x2355ed),i*.2f));
            Txt(R(x+191,y,150,20),"Street · 1 to 15 cm",13,LiveMuted);
            Fill(R(x+1,y+28,13,4),Solid(0x35efda),1);
            Txt(R(x+19,y+20,127,20),"Flow",13,LiveMuted);
            Fill(R(x+148,y+28,15,4),Solid(0xffbe52),1);
            Txt(R(x+171,y+20,171,20),"Near capacity",13,LiveMuted);
            }
            y+=48;
            if(storm.hotspots.Count>0){
                if(Button(R(x,y,124,31),f.flooded>0?"Deepest pool":"Largest spill"))StormLook(s,storm.hotspots[0]);
                bool close=!s.drains.overlay&&distance<=70;
                if(Button(R(x+129,y,119,31),close?"Overhead":"3D street",close)){
                    int j=storm.selected;
                    if(j<0||m.nodes[j].lowRoad<0||!close&&f.depth[j]<.01f)j=storm.hotspots[0];
                    StormLook(s,j,!close);
                }
                if(Button(R(x+253,y,89,31),"Next")){
                    int k=storm.hotspots.IndexOf(storm.selected);
                    StormLook(s,storm.hotspots[(k+1)%storm.hotspots.Count],close);
                }
            }else Txt(R(x,y,342,31),"No modeled flooding this interval",14,White,true);
            y+=39;
            if(storm.selected>=0){
                int j=storm.selected;
                var p=storm.Position(j);
                var b=m.nodes[j];
                string name=RealRegion.Current.NearbyStreet(p);
                Txt(R(x,y,342,20),name==null?s.place.Coordinates(p):ParisShort("Near "+name,42),14,White,true);
                Txt(R(x,y+21,342,20),$"{(b.inlet?"Inlet":"Flow")}  {f.flux[j]*1000:N1} / {b.capacity*1000:N1} L/s",13,Mint);
                string depth=f.depth[j]>=.1499f?"15 cm · curb reached":$"{f.depth[j]*100:F1} cm";
                Txt(R(x,y+42,342,20),$"Spill  {f.spill[j]*1000:N1} L/s   ·   {depth}",13,AirBlue);
            }else Txt(R(x,y,342,23),"Click a drain or pool to inspect it.",14,White,true);
            y+=66;
            Txt(R(x,y,342,21),"Simulation only · partial map, assumed capacity",13,LiveMuted);
            Txt(R(x,y+20,342,21),m.links<20?"Mostly local runoff · few mapped pipes":
                s.place.id==12?"Flat terrain assumed · inferred pipe direction":"Estimated grades and pipe direction",13,LiveMuted);
        }
    }
}
