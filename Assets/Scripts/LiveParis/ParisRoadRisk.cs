using System;
using System.IO;
using UnityEngine;

namespace Haven
{
    internal sealed class ParisRoadRisk : ParisLocalLayer
    {
#pragma warning disable 0649
        [Serializable] sealed class Area
        {
            public int index,wet,recent;
            public int[] periods;
            internal int Total => periods[0]+periods[1]+periods[2]+periods[3];
        }
        [Serializable] sealed class Atlas
        {
            public int mapped24,mapped25;
            public int[] hours;
            public Area[] areas;
        }
#pragma warning restore 0649
        Atlas atlas;
        readonly int[] totals=new int[4];
        int wet;
        const float Baseline=2568f/365;

        internal override void Load(string folder){
            source="ONISR · BAAC";
            edition="2024–25";
            status="Historical";
            action="Calm traffic";
            daily=60;
            effect="12% fewer simulated injury crashes";
            points.Clear();
            atlas=null;
            try{
                var data=JsonUtility.FromJson<Atlas>(File.ReadAllText(Path.Combine(folder,"ParisRoadRisk.json")));
                if(!Valid(data))throw new InvalidDataException("Unexpected BAAC aggregates");
                atlas=data;
                foreach(var a in data.areas)
                    points.Add(new Vector3(504+1024*(a.index%8),0,504+1024*(a.index/8)));
            }catch(Exception e){
                Debug.LogWarning("Paris road risk using map average: "+e.Message);
                status="Map average only";
                edition="2025";
                points.Add(ParisGeo.Centre);
            }
        }

        bool Valid(Atlas data){
            if(data==null||data.mapped24!=2883||data.mapped25!=2568||
               data.hours?.Length!=24||data.areas?.Length!=63)return false;
            Array.Clear(totals,0,4);
            wet=0;
            int hours=0,recent=0,total=0,last=-1;
            foreach(int n in data.hours){
                if(n<0||n>2568)return false;
                hours+=n;
            }
            foreach(var a in data.areas){
                if(a==null||a.index<=last||a.index>=64||a.periods?.Length!=4)return false;
                last=a.index;
                for(int i=0;i<4;i++){
                    int n=a.periods[i];
                    if(n<0||n>5451)return false;
                    totals[i]+=n;
                }
                if(a.Total<1||a.recent<0||a.recent>a.Total||a.wet<0||a.wet>a.Total)return false;
                total+=a.Total;
                recent+=a.recent;
                wet+=a.wet;
            }
            return hours==2568&&recent==2568&&total==5451&&wet==799&&Array.TrueForAll(totals,n=>n>0);
        }

        // BAAC lacks hours of rain exposure. Rain changes geography only.
        internal float DailyCrashes(float rain)=>Baseline*(policy?.88f:1f);
        static int Hour(int h)=>(h%24+24)%24;
        internal float HourFactor(int hour)=>atlas==null?1f:24f*atlas.hours[Hour(hour)]/atlas.mapped25;
        static float Unit(uint seed)=>(Geo.Hash(seed)>>8)*(1f/16777216f);

        internal Vector3 CrashPoint(uint seed,int hour,float rain){
            if(atlas==null)return new Vector3(16+8144*Unit(seed),0,16+8144*Unit(seed^0x723a913bu));
            int period=Hour(hour)/6;
            float draw=Unit(seed),r=float.IsNaN(rain)?0:Mathf.Clamp01(rain);
            int i=0;
            for(;i<atlas.areas.Length-1;i++){
                var a=atlas.areas[i];
                float annual=(float)a.Total/(atlas.mapped24+atlas.mapped25);
                float weather=Mathf.Lerp(annual,(float)a.wet/wet,.5f*r);
                draw-=.75f*a.periods[period]/totals[period]+.25f*weather;
                if(draw<0)break;
            }
            // Independently jitter within the cell. Dispatch snaps to a mapped road.
            return points[i]+new Vector3(992*Unit(seed^0x856b294du)-496,0,992*Unit(seed^0x379cbf51u)-496);
        }

        internal override void Tick(int minute,double utc,float temperature,float rain,bool online){}

        internal override void Describe(int index){
            summary=$"Map · {DailyCrashes(0):F2} injury crashes/day (sim)";
            if(atlas==null){
                title="Paris · road safety";
                line1="2,568 injury crashes in 2025";
                line2="Local counts unavailable";
                line3="Uniform time and location estimates";
                return;
            }
            var a=atlas.areas[index];
            int peak=0;
            for(int i=1;i<4;i++)if(a.periods[i]>a.periods[peak])peak=i;
            title=$"Paris · road sector {(char)('A'+a.index%8)}{8-a.index/8}";
            line1=$"2025 · {a.recent} injury crashes";
            line2=$"2024–25 · {a.wet} of {a.Total} in rain";
            line3=$"2024–25 peak · {peak*6:00}–{peak*6+6:00}h · {a.periods[peak]} crashes";
        }

        internal override void Check(Action<bool,string> check){
            check(atlas!=null&&points.Count==63,"BAAC 2024–25 loaded");
            if(atlas==null)return;
            float sum=0;
            for(int h=0;h<24;h++)sum+=HourFactor(h);
            check(Math.Abs(sum-24)<.001f&&HourFactor(9)>HourFactor(4),"BAAC hourly rates");
            bool saved=policy;
            policy=false;
            float before=DailyCrashes(0);
            policy=true;
            float after=DailyCrashes(1);
            policy=saved;
            check(Math.Abs(before*365-2568)<.01f&&Math.Abs(after-before*.88f)<.001f,"BAAC traffic calming");
            bool inside=true,weather=false,time=false;
            for(uint i=0;i<512;i++){
                var p=CrashPoint(i,9,0);
                inside&=p.x>0&&p.z>0&&p.x<8176&&p.z<8176&&p==CrashPoint(i,9,0);
                weather|=p!=CrashPoint(i,9,1);
                time|=p!=CrashPoint(i,22,0);
            }
            check(inside&&weather&&time,"BAAC deterministic in-map time and rain sampling");
        }
    }
}
