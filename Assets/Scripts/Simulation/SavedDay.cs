using System.Collections.Generic;

namespace Haven
{
    // Loading plans the saved day again, after the evening's moves. Its height
    // limits, street noise, land value and mood are closed, so keep them.
    // OperationsJob keeps the company books.
    public sealed partial class CitySim
    {
        readonly List<(int lot,int limit,int value,int mood)> savedLots=new();

        // Before the lots are reviewed again.
        void HoldDay(){
            savedLots.Clear();
            for(int i=0;i<map.Length;i++){
                var t=map[i];
                // Saves leave out unchanged surveyed buildings.
                if(t.kind==Kind.Empty||t.lotParent!=0||t.mapped)continue;
                bool built=t.kind!=Kind.Road&&t.level>0;
                if((t.value|t.mood)!=0)savedLots.Add((i,built&&Grid.Zoned(t.kind)?t.potential:0,t.value,t.mood));
                if(!built)continue;
                var s=sites[i];
                if(s.Front>=0){s.Traffic=t.traffic;sites[i]=s;}
            }
        }
        void RestoreDay(){
            if(savedLots.Count==0)return;
            foreach(var (lot,limit,value,mood) in savedLots){
                var t=map[lot];
                t.value=value;t.mood=mood;
                if(t.level>0&&t.level<=limit)t.potential=limit;
                map[lot]=t;
            }
            savedLots.Clear();
            // Tonight's moves reach the streets tomorrow.
            counts[3]=1;
        }
    }
}
