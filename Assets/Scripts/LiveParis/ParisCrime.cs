using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven
{
    // Source counts stay immutable. Only the optional game-clock feed assigns times.
    internal sealed class ParisCrime
    {
        [Serializable] internal sealed class Series
        {
            public string name,unit;
            public bool simulate;
        }
        [Serializable] internal sealed class District
        {
            public string name;
            public int code,x,z;
            public int[] current,previous,triangles;
            public float[] xy;
            internal Vector3 Center=>new(x,0,z);
            internal Vector3 Point(int i)=>new(xy[i*2],0,xy[i*2+1]);
            internal bool Contains(Vector3 point){
                bool inside=false;
                var a=Point(xy.Length/2-1);
                for(int i=0;i<xy.Length/2;i++){
                    var b=Point(i);
                    if((a.z>point.z)!=(b.z>point.z)&&point.x<(b.x-a.x)*(point.z-a.z)/(b.z-a.z)+a.x)
                        inside=!inside;
                    a=b;
                }
                return inside;
            }
            internal string Title=>(code-75100)+"  ·  "+name;
        }
        [Serializable] internal sealed class Sheet
        {
            public int year;
            public Series[] series;
            public District[] districts;
        }
        internal readonly Sheet data;
        internal readonly int[] totals,peak;
        internal ParisCrime(){
            var file=Path.Combine(Application.streamingAssetsPath,"Regions","ParisCrime.json");
            data=JsonUtility.FromJson<Sheet>(File.ReadAllText(file));
            int n=data.series.Length;
            if(data.districts.Length!=20||n!=8)throw new InvalidDataException("Incomplete Paris crime map");
            totals=new int[n];peak=new int[n];
            for(int i=0;i<20;i++){
                var d=data.districts[i];
                if(d.code!=75101+i||d.current.Length!=n||d.previous.Length!=n||d.xy.Length<6||
                   d.xy.Length%2!=0||d.triangles.Length%3!=0||Array.Exists(d.triangles,t=>t<0||t>=d.xy.Length/2))
                    throw new InvalidDataException("Invalid district "+d.code);
                for(int k=0;k<n;k++){
                    totals[k]+=d.current[k];
                    peak[k]=Math.Max(peak[k],d.current[k]);
                }
            }
        }

        internal readonly List<(int minute,int district,int kind)> alerts=new();
        int cachedDay=int.MinValue;
        // A 365-day cycle has exactly the published number of offences for
        // each district and series. The day and minute are entirely fictional.
        internal void Schedule(int day){
            if(day==cachedDay)return;
            alerts.Clear();cachedDay=day;
            for(int i=0;i<data.districts.Length;i++){
                for(int k=0;k<data.series.Length;k++){
                    if(!data.series[k].simulate)continue;
                    int annual=data.districts[i].current[k];
                    uint seed=Geo.Hash((uint)(data.districts[i].code*31+k));
                    long offset=seed%365;
                    for(int delta=day>0?-1:0;delta<=0;delta++){
                        long start=((long)day+delta)*annual+offset;
                        for(long j=start/365;j<(start+annual)/365;j++){
                            int minute=(int)(Geo.Hash(seed^(uint)j)%1440);
                            alerts.Add((minute+delta*1440,i,k));
                        }
                    }
                }
            }
            alerts.Sort();
        }

        internal static readonly int[] palette={0x286898,0x229da3,0x84ceae,0xf3c366,0xed7350};
        internal int Band(int count,int kind)=>Math.Min(palette.Length-1,count*palette.Length/Math.Max(1,peak[kind]));
        internal void Paint(Mesh mesh,int kind,int selected){
            var g=new Geo();
            foreach(var d in data.districts){
                var color=kind<0?Geo.C(0x35888e,74):Geo.C(palette[Band(d.current[kind],kind)],157);
                var t=d.triangles;
                for(int j=0;j<t.Length;j+=3)g.Tri(d.Point(t[j]),d.Point(t[j+1]),d.Point(t[j+2]),color);
            }
            // Draw the selected boundary last so adjacent polygons share a clean edge.
            for(int i=0;i<=data.districts.Length;i++){
                if(i==selected)continue;
                bool active=i==data.districts.Length;
                var d=data.districts[active?selected:i];
                var a=d.Point(d.xy.Length/2-1);
                for(int j=0;j<d.xy.Length/2;j++){
                    var b=d.Point(j);
                    var n=Vector3.Cross(Vector3.up,b-a).normalized*(active?16:6);
                    g.Quad(a-n,a+n,b+n,b-n,active?Geo.C(0xfff8de,255):Geo.C(0x152736,180));
                    a=b;
                }
            }
            g.Write(mesh);
        }
    }

    internal sealed partial class ParisMobility
    {
        internal bool crimeOpen;
        ParisCrime crime;
        bool crimeLoaded;
        internal ParisCrime Crime{
            get{
                if(!crimeLoaded){
                    crimeLoaded=true;
                    try{crime=new ParisCrime();}
                    catch(Exception ex){Debug.LogWarning("Paris crime map · "+ex.Message);}
                }
                return crime;
            }
        }

        // Use only simulated calls in the last completed hour. The beat is a
        // district patrol, so no coordinates are assigned to individual reports.
        int patrolDay=-1,patrolHour,patrolRevision,patrolRoad;
        internal int PatrolDistrict {get;private set;}=-1;
        readonly int[] volume=new int[20],latestAlert=new int[20];
        internal int Patrol(int hour){
            int day=city.State.Day;
            if(patrolDay==day&&patrolHour==hour&&patrolRevision==city.Revision)return patrolRoad;
            patrolDay=day;patrolHour=hour;patrolRevision=city.Revision;
            patrolRoad=PatrolDistrict=-1;
            if(Crime==null)return -1;
            crime.Schedule(day);
            Array.Clear(volume,0,volume.Length);
            foreach(var a in crime.alerts){
                if(a.minute>=hour*60)break;
                if(a.minute<(hour-1)*60)continue;
                volume[a.district]++;latestAlert[a.district]=a.minute;
            }
            while(true){
                int best=-1;
                for(int i=0;i<volume.Length;i++)
                    if(volume[i]>0&&(best<0||volume[i]>volume[best]||
                        volume[i]==volume[best]&&latestAlert[i]>latestAlert[best]))best=i;
                if(best<0)return -1;
                var district=crime.data.districts[best];
                patrolRoad=city.BeatRoad(district);
                if(patrolRoad>=0){PatrolDistrict=best;return patrolRoad;}
                volume[best]=0;
            }
        }
    }
}
