using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Haven
{
    // Citywide demand, not a count of ambulance calls. Weekly data is a share
    // of diagnosed emergency visits. The game adds only excess over season.
    internal sealed class ParisHealth
    {
        [Serializable] sealed class Profile
        {
#pragma warning disable 0649
            public int version,days,weeks;
            public string department;
            public float dailyVisits;
            public float[] calendar,fluMedian;
#pragma warning restore 0649
            internal bool Valid=>version==1&&days==2556&&weeks==156&&department=="75"&&
                dailyVisits>=500&&dailyVisits<=5000&&calendar?.Length==84&&fluMedian?.Length==12&&
                Array.TrueForAll(calendar,v=>v>=.5f&&v<=2)&&Array.TrueForAll(fluMedian,v=>v>=0&&v<=100000);
        }

        const int Day=86400;
        readonly Profile profile;
        internal bool HasProfile=>profile!=null;
        internal float DailyVisits {get;}=2089.806f;
        internal float HeatDemand {get;private set;}
        internal float Demand {get;private set;}=1;
        internal bool Fresh {get;private set;}
        internal long Observed {get;private set;}
        internal long Received {get;private set;}
        internal string Status {get;private set;}="Historical";
        internal string Detail {get;private set;}="DREES · Paris ED visits";
        int priorPercent=-1;
        long priorWeek;
        string priorStatus;

        internal ParisHealth(string seed){
            try{
                var candidate=JsonUtility.FromJson<Profile>(File.ReadAllText(Path.Combine(seed,"ParisHealth.json")));
                if(candidate==null||!candidate.Valid)throw new InvalidDataException("Invalid Paris health profile");
                profile=candidate;DailyVisits=profile.dailyVisits;
            }catch(Exception e){
                Debug.LogWarning("Paris health · Using 2023 mean · "+e.GetType().Name);
            }
        }

        // Monday 00:00 local time dates the week being described. Never use
        // a publication time, the download time or the game clock as its age.
        internal static bool Eligible(CityPulse.Sheet sheet,double now,out DateTime monday){
            monday=default;
            if(sheet?.rows?.Length!=1||sheet.rows[0]==null||sheet.rows[0].at!=sheet.observed||
               !(sheet.rows[0].value>=0&&sheet.rows[0].value<=100000)||
               sheet.observed<=0||sheet.observed>=4102444800||sheet.received<=0||
               sheet.received>now+60||now-sheet.received>8*Day||now-sheet.observed>21*Day)return false;
            monday=ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(sheet.observed)).DateTime;
            if(monday.DayOfWeek!=DayOfWeek.Monday||monday.TimeOfDay!=TimeSpan.Zero)return false;
            var end=monday.AddDays(7);
            var utc=new DateTimeOffset(end,TimeSpan.Zero);
            long completed=(utc-ParisGeo.Local(utc).Offset).ToUnixTimeSeconds();
            return sheet.received>=completed&&now>=completed;
        }

        internal void Update(CityPulse pulse,double now,DateTime date,float temperature,float rain,float pm25,bool live,float relief=0){
            var sheet=pulse?.Source("flu");
            Observed=sheet?.observed??0;Received=sheet?.received??0;
            var valid=Eligible(sheet,now,out var monday);
            Fresh=live&&profile!=null&&valid;
            int slot=(date.Month-1)*7+((int)date.DayOfWeek+6)%7;
            float seasonal=profile?.calendar[slot]??1f;
            float extra=0,heat=0;
            if(live){
                // Bounded game modifiers, not medical estimates. Zero-valued
                // comparisons also exclude malformed or missing observations.
                if(temperature>28&&temperature<=60)heat=Math.Min(.18f,(temperature-28)*.012f)*(1-Math.Clamp(relief,0,1));
                if(rain>0&&rain<=1)extra+=rain*.04f;
                if(pm25>20&&pm25<=3000)extra+=Math.Min(.10f,(pm25-20)*.0015f);
                if(Fresh){
                    float excess=sheet.rows[0].value-profile.fluMedian[monday.Month-1];
                    extra+=Math.Min(.12f,Math.Max(0,excess)*.00002f);
                }
            }
            Demand=seasonal*(1+Math.Min(.35f,extra+heat));
            HeatDemand=seasonal*(Math.Min(.35f,extra+heat)-Math.Min(.35f,extra));
            Status=profile==null?"Mean fallback":!live?"Historical":Fresh?"Weekly":sheet==null?"No bulletin":"Expired";
            int percent=(int)Math.Round(100*Demand);
            if(priorPercent==percent&&priorWeek==Observed&&priorStatus==Status)return;
            priorPercent=percent;priorWeek=Observed;priorStatus=Status;
            string source=Fresh?"Odissé · week of "+monday.ToString("d MMM",CultureInfo.InvariantCulture):
                profile==null?"DREES · 2023 average":"DREES · 2017–23";
            Detail=source+"   ·   Demand "+percent+"%";
        }
    }
}
