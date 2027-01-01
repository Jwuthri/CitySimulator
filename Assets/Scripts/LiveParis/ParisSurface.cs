using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisMobility
    {
        internal ParisDemand Data=>city.Region?.demand;
        internal sealed class LineDay {
            internal int[] board=new int[24],runs=new int[24],refused=new int[24],transfers=new int[24];
            // IDFM counts validations by boarding line, including interchanges.
            // Known passengers fill the anonymous estimate first. A transfer
            // surge above that estimate must still appear in the street counts.
            internal int[] actual;
            internal int Boardings(int h)=>actual!=null?actual[h]:Max(board[h],transfers[h]);
        }
        internal LineDay[] surface;
        internal int busTransfers,tramTransfers,timedWalks,busHour,tramHour,surfaceMisses;
        readonly Dictionary<(int,int,int),int> taken=new();
        readonly Dictionary<int,float> foot=new();
        int surfaceHour=-1;
        internal bool longWeekend;
        internal static bool Parc(Window w)=>w.row.kind=="football"&&w.row.point.x<0;
        // Surface totals are validations across a whole line. Convert to
        // average on-board occupancy using assumed ride length in stops.
        static float Share(ParisDemand.Surface l)=>Min(1,(l.tram?7f:6f)/(l.stops-1));
        internal void PlanSurface(){
            var data=Data;
            if(data==null)return;
            city.Region.entries.Select(date);
            int type=city.Region.entries.Category;
            var calendar=city.Region.entries;
            longWeekend=(type==2||type==3)&&(calendar.Holiday(date.AddDays(-1))||
                calendar.Holiday(date.AddDays(-2))||calendar.Holiday(date.AddDays(2)));
            surfaceHour=roadHour=-1;
            Catchments();busSnapshot=-1;busQueues.Clear();
            surface=new LineDay[data.lines.Length];
            foreach(var w in today)if(Parc(w)){
                // Split projected departures by the observed station lifts.
                w.nine=data.gates[0].extra+data.gates[1].extra;
                w.ten=data.gates[2].extra;
            }
            for(int i=0;i<surface.Length;i++){
                var l=data.lines[i];var d=surface[i]=new LineDay();
                var requested=new float[24];
                float scale=longWeekend&&season.scale.TryGetValue(l.group,out float factor)?factor:1;
                if((type==2||type==3)&&fleet.lookup.TryGetValue(l.group,out var group))scale*=group.saturday;
                bool replacement=historical&&today.Exists(w=>w.section>0&&w.row.line=="M3")&&
                    (l.name=="76"||l.name=="102"||l.name=="351");
                bool detour=false;
                foreach(var work in construction){
                    for(int j=0;j<l.xy.Length&&!detour;j+=2)
                        for(int a=0;a<work.xy.Length;a+=2)
                            if(Abs(l.xy[j]-work.xy[a])+Abs(l.xy[j+1]-work.xy[a+1])<85){detour=true;break;}
                    if(detour)break;
                }
                for(int h=0;h<24;h++){
                    int k=24*type+h;
                    d.runs[h]=l.runs[k];requested[h]=l.@base[k]*(longWeekend?l.bridge:1)*scale*(1+.08f*stress[h]);
                    if(replacement&&d.runs[h]>0)requested[h]*=1.08f;
                    foreach(var w in today)if(w.Loss&&w.During(h*60+30)&&
                        (string.IsNullOrEmpty(w.row.line)||w.row.line==l.name))
                        d.runs[h]=FloorToInt(d.runs[h]*(w.row.kind=="strike"?.35f:.68f));
                }
                ScheduleBuses(l,d);
                if(l.extra>0)foreach(var w in today)if(Parc(w)){
                    // Preserve the daily lift. The shape within the day is estimated.
                    float total=0;
                    for(int h=0;h<24;h++)if(d.runs[h]>0)total+=w.Wave(h*60+30);
                    if(total>0)for(int h=0;h<24;h++)if(d.runs[h]>0)
                        requested[h]+=l.extra*w.Wave(h*60+30)/total;
                }
                float sum=0;int prior=0;
                for(int h=0;h<24;h++){
                    sum+=requested[h];
                    int wanted=RoundToInt(sum)-prior;
                    prior+=wanted;
                    int capacity=FloorToInt(d.runs[h]*l.Seats/Share(l)*(detour&&!l.tram?.94f:1));
                    d.board[h]=Min(wanted,capacity);
                    d.refused[h]=wanted-d.board[h];
                }
            }
        }
        internal void ResetConnections(){
            busSnapshot=-1;
            foreach(var p in fleet.patterns)foreach(var t in p.trips){
                System.Array.Clear(t.enter,0,p.Count);System.Array.Clear(t.leave,0,p.Count);System.Array.Clear(t.reserved,0,p.Count);
            }
            taken.Clear();busTransfers=tramTransfers=timedWalks=0;
            if(surface!=null)foreach(var d in surface)System.Array.Clear(d.transfers,0,24);
            surfaceHour=-1;
        }
        // Match a real rail platform to an onward surface stop, then reserve
        // spare seats on the next estimated departure in that direction.
        internal int Connect(int from,int to,float minute,int wanted){
            var data=Data;
            if(wanted==0||surface==null||!data.options.TryGetValue((from,to),out var links))return 0;
            int left=wanted;
            foreach(int k in links){
                int i=data.links[k+2];var l=data.lines[i];var d=surface[i];
                float ready=minute+data.links[k+4]/60f;
                if(fleet.routes.ContainsKey(l.group)){
                    left-=ReserveBus(i,from,to,minute,ready,left);
                    if(left==0)break;
                    continue;
                }
                int h=FloorToInt(ready/60);
                if(h>=24)continue;
                int runs=d.runs[h]/2;
                if(runs<=0)continue;
                int slot=CeilToInt((ready-60*h)*runs/60-.5f);
                if(slot>=runs)continue;
                float dep=60*h+(slot+.5f)*60/runs;
                float end=dep+(data.links[k+3]-data.links[k+4])/60f;
                if(dep-minute>15||end>=1440)continue;
                var key=(i,h,slot);
                taken.TryGetValue(key,out int used);
                int anonymous=Max(0,d.board[h]-d.transfers[h]);
                int seats=l.Seats-CeilToInt(anonymous*Share(l)/d.runs[h])-used;
                if(seats<=0)continue;
                int n=Min(left,seats);
                taken[key]=used+n;d.transfers[h]+=n;left-=n;
                if(l.tram)tramTransfers+=n;else busTransfers+=n;
                timedWalks+=n;
                if(left==0)break;
            }
            return wanted-left;
        }

        // Keep the local crowd map cheap to sample while drawing streets.
        static int Block(int x,int z)=>(x>>7)*1024+(z>>7);
        internal void SurfaceHour(int h){
            if(surface==null||surfaceHour==h)return;
            surfaceHour=h;foot.Clear();busHour=tramHour=surfaceMisses=0;version++;
            for(int i=0;i<surface.Length;i++){
                var line=Data.lines[i];var d=surface[i];
                int n=d.Boardings(h);
                if(line.tram)tramHour+=n;else busHour+=n;
                surfaceMisses+=d.refused[h];
                float rate=(n+d.refused[h]*2f)/line.xy.Length*2;
                if(rate<=0)continue;
                for(int j=0;j<line.xy.Length;j+=2){
                    int x=line.xy[j],z=line.xy[j+1];
                    if(x<0||z<0||x>8176||z>8176)continue;
                    int key=Block(x,z);
                    foot.TryGetValue(key,out float old);
                    foot[key]=old+rate;
                }
            }
        }
        float SurfaceFoot(Vector3 p)=>foot.TryGetValue(Block((int)p.x,(int)p.z),out float rate)?Min(.085f,rate*.00028f):0;
        internal bool NearSurface(Vector3 p){
            for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
                if(foot.ContainsKey(Block((int)p.x+128*x,(int)p.z+128*z)))return true;
            return false;
        }
    }
}
