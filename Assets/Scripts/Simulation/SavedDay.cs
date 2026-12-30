using Unity.Collections;

namespace Haven
{
    // A loaded city must live the next day exactly as the running one would.
    public sealed partial class CitySim
    {
        bool opening;
        // The saved day ran on that morning's traffic.
        void KeepTraffic(){
            for(int i=0;i<Tiles.Length;i++){
                var s=sites[i];
                if(s.Front<0||Tiles[i].kind==Kind.Road||Tiles[i].level==0)continue;
                s.Traffic=Tiles[i].traffic;sites[i]=s;
            }
        }
        // Loading reviews every lot with tonight's figures. The morning after must
        // find the height limits that the last review of the saved day set.
        void KeepDay(System.Action refresh){
            var kept=new System.Collections.Generic.List<(int lot,int limit)>();
            for(int i=0;i<Tiles.Length;i++){
                ref var t=ref Tiles[i];
                if(t.potential>0&&t.level>0&&!t.mapped&&Grid.Zoned(t.kind))kept.Add((i,t.potential));
            }
            // The books of the saved day are closed. Counting it again after the
            // evening's moves would change last night's sales and shifts.
            var books=reports.GetValueArray(Allocator.Temp);
            opening=State.Day>0;
            try{refresh();}finally{opening=false;}
            // Tonight's moves reach the streets tomorrow.
            counts[3]=1;
            foreach(var r in books)
                if(r.Today.Days!=0&&reports.TryGetValue(r.Lot,out var now)&&now.Kind==r.Kind)reports[r.Lot]=r;
            foreach(var (lot,limit) in kept){
                var t=map[lot];
                if(t.level==0||t.level>limit)continue;
                t.potential=limit;map[lot]=t;Tiles[lot].potential=limit;
            }
        }
    }
}
