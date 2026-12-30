using System.Collections.Generic;

namespace Haven
{
    // Loading plans the saved day again, after the evening's moves. Its height
    // limits and street noise are closed, so keep them. OperationsJob keeps
    // the company books.
    public sealed partial class CitySim
    {
        readonly List<(int lot,int limit)> savedLimits=new();

        // Before the lots are reviewed again.
        void HoldDay(){
            savedLimits.Clear();
            for(int i=0;i<map.Length;i++){
                var t=map[i];
                // Saves leave out unchanged surveyed buildings.
                if(t.kind==Kind.Road||t.level==0||t.mapped)continue;
                var s=sites[i];
                if(s.Front>=0){s.Traffic=t.traffic;sites[i]=s;}
                if(t.potential>0&&Grid.Zoned(t.kind))savedLimits.Add((i,t.potential));
            }
        }
        void RestoreDay(){
            if(savedLimits.Count==0)return;
            foreach(var (lot,limit) in savedLimits){
                var t=map[lot];
                if(t.level==0||t.level>limit)continue;
                t.potential=limit;map[lot]=t;
            }
            savedLimits.Clear();
            // Older saves do not say whether tonight's moves reach the streets tomorrow.
            if(savedForecast==null)counts[3]=1;
        }
    }
}
