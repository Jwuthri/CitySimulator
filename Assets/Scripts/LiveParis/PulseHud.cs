using System;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int workIndex;
        void DistrictCard(LiveParisSession s,DistrictLife d,Vector3 center){
            if(Button(R(29,388,311,28),"‹   Conditions and services"))s.pulse.district=false;
            string source=s.place.id switch {
                5=>$"{d.samples.Count} cycle counters · typical hour",
                6=>$"{d.samples.Count:N0} paid meters · sample week",
                7=>$"{d.samples.Count:N0} yellow taxi zone pairs",
                8=>$"{d.samples.Count} TfL stations · typical 15 min",
                9=>$"{s.pulse.atlas.models.Count:N0} PLATEAU buildings matched",
                10=>d.congestion.Count>0?$"{d.congestion.Count} road reports · Barcelona":"Traffic estimate · no recent reports",
                _=>$"Salik · typical toll AED {d.rate} · modelled flow"};
            Txt(R(30,420,310,22),source,13,Mint,true);
            Txt(R(30,443,310,21),$"{d.open:N0} of {d.Businesses:N0} places scheduled open",13,White,true);
            Txt(R(30,465,310,21),$"{d.limitCount:N0} road spans with speed limits",12,LiveMuted);
            Txt(R(30,486,310,21),$"{d.parks:N0} parking sites and entrances",12,LiveMuted);
            string terrain=ParisWorld.Outside(center)?"Outside central survey":
                $"Relief {d.Height(center):0} m  ·  Work {d.Work(center):P0}  ·  NDVI {d.Green(center,(s.DisplayTime.DayOfYear-1)/365f):0.00}";
            Txt(R(30,508,310,21),terrain,12,AirBlue,true);
            if(R(30,508,310,21).Contains(mouseUI))tip="Height above local datum · Relative non-residential surface · Seasonal vegetation index";
            if(d.construction.Count>0&&Button(R(30,538,310,34),$"Visit construction   ·   {d.construction.Count:N0} sites   ›")){
                var target=d.construction[workIndex++%d.construction.Count];
                LiveHome();s.tab=0;LiveLook(target,115,36,49);
            }
        }
        void PulseCard(LiveParisSession s){
            var p=s.pulse;
            var center=s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus;
            var box=R(16,379,337,210);
            BlockInput(box);Fill(box,LiveSurface,10);
            if(p.district&&p.atlas?.life!=null){DistrictCard(s,p.atlas.life,center);return;}
            string air=p.air==null?"PM2.5  —":$"PM2.5  {p.air.value:0.#} µg/m³";
            Txt(R(30,385,310,24),air+"   ·   "+(p.air==null?"No model":"CAMS / Open-Meteo"),13,White,true);
            string level=p.water==null?"Water level unavailable":$"{p.Datum}   {p.water.value:+0.00;-0.00;0.00} m";
            Txt(R(30,407,312,22),level,13,AirBlue,true);
            if(p.atlas!=null&&!ParisWorld.Outside(center)){
                Txt(R(30,430,314,22),$"~{p.atlas.People(center):N0}/km²  ·  Light {p.atlas.Light(center):P0}  ·  Streets  ›",12,AirBlue,true);
                if(Action(R(30,430,314,22),$"View district data · Weather speed {p.roadFactor:P0}"))p.district=true;
            }
            var doc=p.service;
            var alerts=doc?.alerts;
            int count=alerts?.Length??0;
            int n=doc?.rows.Length??0;
            string label=doc==null?s.history.Replay?"No recorded transit updates":p.Loading?"Checking service updates…":"Transit · timetable only":
                doc.source+(doc.partial?" · partial":"")+$"   ·   {count} notices   ·   {ParisFeed.Age(s.data.ViewNow-doc.received)}";
            Txt(R(30,452,312,23),label,13,Mint,true);
            if(count>0){
                p.bulletin%=count;
                var a=R(30,476,310,21);
                string msg=alerts[p.bulletin];
                Txt(a,ParisShort(msg,40),12,Gold,true);
                if(a.Contains(mouseUI))tip=msg;
                if(Action(a,"Next service notice"))p.bulletin=(p.bulletin+1)%count;
            }else Txt(R(30,476,310,21),doc==null?"No service reports available":"No notices in this sample",12,LiveMuted);
            string TimeOf(long at)=>s.place.Local(DateTimeOffset.FromUnixTimeSeconds(at)).ToString("ddd HH:mm",CultureInfo.InvariantCulture);
            if(n>0){
                p.train%=n;
                var q=doc.rows[p.train];
                if(Button(R(30,499,269,32),ParisShort(q.text,22)+"  "+TimeOf(q.at)[4..])&&q.lat!=0){
                    LiveHome();s.tab=0;LiveLook(q.point,130,25,46);
                }
                if(Button(R(303,499,36,32),"›"))p.train=(p.train+1)%n;
                if(R(30,499,269,32).Contains(mouseUI))tip=q.text+" · "+(s.place.id is 9 or 10 or 11?"Operator report":"Expected at station");
            }else Txt(R(30,500,308,29),"No local arrivals reported",13,LiveMuted);
            if(p.shows.Count==0)Txt(R(30,541,309,30),p.Loading?"Checking local events…":"No upcoming local events",13,LiveMuted);
            else{
                p.show%=p.shows.Count;
                var q=p.shows[p.show];
                string hour=q.at<=s.data.ViewNow?s.data.ViewNow<=q.until?"Now":"Leaving":TimeOf(q.at);
                if(Button(R(30,539,269,36),ParisShort(q.text,19)+"  ·  "+hour)){
                    LiveHome();s.tab=0;s.walks.enabled=true;LiveLook(q.point,108,29,47);
                }
                if(Button(R(303,539,36,36),"›"))p.show=(p.show+1)%p.shows.Count;
                if(R(30,539,269,36).Contains(mouseUI))tip=q.source+" · "+q.text+" · "+TimeOf(q.at)+" – "+TimeOf(q.until);
            }
        }
    }
}
