using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    internal sealed class UtilityTrace
    {
        internal int group,demand,available,local,imports,exports,municipal,contributors,largest,source=-1,
            line=-1,projected,priorImport,terminal=-1,committed,peakFlow;
        internal bool water;
        internal string status,limit;
        internal readonly List<int> streets=new();
        internal readonly List<(int first,int last,int line,int flow)> links=new();
        internal int Spare=>available-demand;
        internal string Contributor=>line>=0?"Mains "+(line+1):source>=0?"Plant "+source:largest>0?"Municipal feed":"None";
    }

    public sealed partial class CitySim
    {
        internal int StreetGrid(int road)=>sites[road].Group;
        // Reverse only the signed meter readings to recover native generation.
        // For the contingency, replay all leases once in their original order.
        internal UtilityTrace TraceUtility(int id,bool water){
            ref var selected=ref Tiles[id];
            int g=sites[id].Group;
            var r=new UtilityTrace{group=g,water=water};
            if(g==0){r.status=selected.build>0?"Under construction":"No street connection";r.limit="Reconnect the street frontage";return r;}
            int Power(Network n)=>water?n.Supply:n.Generation;
            int Used(Network n)=>water?n.WaterLoad:n.PowerLoad;
            r.available=Power(networks[g]);r.demand=Used(networks[g]);
            var spare=new Dictionary<int,int>();
            void Start(int group){
                if(!spare.ContainsKey(group))spare.Add(group,Power(networks[group])-Used(networks[group]));
            }
            Start(g);
            for(int i=0;i<UtilityTunnels.Length;i++){
                var edge=UtilityTunnels[i];
                int a=sites[edge.x].Group,b=sites[edge.y].Group;
                if(a==0||b==0||a==b)continue;
                var flow=TunnelFlow(edge.z);
                int transfer=water?flow.y:flow.x;
                Start(a);Start(b);
                spare[a]+=transfer;spare[b]-=transfer;
                if(a!=g&&b!=g)continue;
                int receipt=b==g?transfer:-transfer;
                r.links.Add((edge.x,edge.y,edge.z,receipt));
                r.imports+=Max(0,receipt);r.exports+=Max(0,-receipt);
                if(Abs(receipt)>r.peakFlow){r.peakFlow=Abs(receipt);r.terminal=edge.z;}
                if(receipt>r.largest){r.largest=receipt;r.line=edge.z;}
            }
            r.local=r.available-r.imports+r.exports;
            int inherited=r.local;
            for(int k=0;k<BuildingCount;k++){
                int lot=BuildingId(k);
                ref var t=ref Tiles[lot];
                if(sites[lot].Group!=g)continue;
                if(t.build>0){r.committed+=water?Catalog.WaterLoad(t):Catalog.PowerLoad(t);continue;}
                if(t.kind!=(water?Kind.Water:Kind.Power))continue;
                int supply=Catalog.Supply(t);
                inherited-=supply;
                if(supply>0)r.contributors++;
                if(supply>r.largest){r.largest=supply;r.source=lot;r.line=-1;}
            }
            r.municipal=Max(0,inherited);
            if(inherited>r.largest){r.largest=inherited;r.source=r.line=-1;}
            if(r.line<0)spare[g]-=r.largest;
            for(int i=0;i<UtilityTunnels.Length;i++){
                var edge=UtilityTunnels[i];if(edge.z==r.line)continue;
                int a=sites[edge.x].Group,b=sites[edge.y].Group;
                if(a==0||b==0||a==b)continue;
                int moved=NetworkJob.Transfer(spare[a],spare[b]);
                spare[a]-=moved;spare[b]+=moved;
            }
            r.projected=spare[g]+r.demand;
            for(int i=0;i<counts[1];i++)if(sites[roads[i]].Group==g)r.streets.Add(roads[i]);
            int flag=water?ServiceSample.WaterIn:ServiceSample.PowerIn;
            var history=State.continuity;
            if(history!=null)for(int i=history.Length-1;i>=0;i--){
                var day=history[i];if(day==null||day.day<State.Day-1)break;
                int last=day.At(id);
                if(last>=0&&(last&flag)!=0)r.priorImport=day.day;
            }
            bool on=water?selected.water:selected.power;
            r.status=selected.build>0?"Under construction":!selected.connected?"No street connection":
                !on&&r.imports==0&&r.priorImport>0?"Import lost since day "+r.priorImport:
                r.available==0?"No supply":r.Spare<0?(on?"Served in current rotation":"Out in current rotation"):
                on?"Connected · supplied":"Check local connection";
            r.limit=r.peakFlow>=NetworkJob.TunnelLimit?"Mains "+(r.terminal+1)+" at transfer limit":
                r.Spare<0?r.links.Count>0?"Shared supply or donor surplus":"Local production":
                r.committed>r.Spare?"Construction exceeds spare supply":"Spare capacity";
            return r;
        }
    }
}
