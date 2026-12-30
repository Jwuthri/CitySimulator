using System.Collections.Generic;
using Unity.Collections;

namespace Haven
{
    // Loading plans the saved day again, after the evening's moves. Its height
    // limits, street noise and company books are closed, so keep them.
    public sealed partial class CitySim
    {
        readonly List<(int lot,int limit)> savedLimits=new();
        readonly List<Operations> savedBooks=new();

        // Before the lots are reviewed again.
        void HoldDay(){
            savedLimits.Clear();savedBooks.Clear();
            for(int i=0;i<map.Length;i++){
                var t=map[i];
                // Saves leave out unchanged surveyed buildings.
                if(t.kind==Kind.Road||t.level==0||t.mapped)continue;
                var s=sites[i];
                if(s.Front>=0){s.Traffic=t.traffic;sites[i]=s;}
                if(t.potential>0&&Grid.Zoned(t.kind))savedLimits.Add((i,t.potential));
            }
            using var books=reports.GetValueArray(Allocator.Temp);
            foreach(var r in books)if(r.Today.Days!=0)savedBooks.Add(r);
        }
        void RestoreDay(){
            if(savedLimits.Count==0&&savedBooks.Count==0)return;
            foreach(var r in savedBooks)
                if(reports.TryGetValue(r.Lot,out var now)&&now.Kind==r.Kind)reports[r.Lot]=r;
            foreach(var (lot,limit) in savedLimits){
                var t=map[lot];
                if(t.level==0||t.level>limit)continue;
                t.potential=limit;map[lot]=t;
            }
            savedLimits.Clear();savedBooks.Clear();
            // Tonight's moves reach the streets tomorrow.
            counts[3]=1;
        }
    }
}
