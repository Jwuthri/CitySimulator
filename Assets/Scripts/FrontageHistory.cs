using System;
using System.Collections.Generic;
using static Haven.Grid;

namespace Haven {
    public enum DoorState : byte { Listed, Works, Vacant, InUse, Removed, Replaced }

    [Serializable] public struct FrontageReading {
        public DoorState state;
        public Kind use;
        public int people,jobs,metres;
        public bool previouslyUsed;
        public int damage;

        internal static FrontageReading At(Tile[] map,in BlockSale row,int k){
            int id=row.lots[k];
            if((uint)id>=map.Length)return new FrontageReading{state=DoorState.Removed};
            var t=map[id];
            if(row.fees[k]==-1||t.kind!=row.Use(k)||t.lotParent!=0)
                return new FrontageReading{state=Zoned(t.kind)?DoorState.Replaced:DoorState.Removed};
            var v=new FrontageReading{use=t.kind,damage=t.condition.damage};
            if(t.build>0){v.state=DoorState.Works;return v;}
            if(t.level==0)return v;
            v.people=t.kind==Kind.Homes?t.people:0;
            v.jobs=Catalog.FilledJobs(t);
            v.state=v.people+v.jobs>0?DoorState.InUse:DoorState.Vacant;
            if(v.state==DoorState.InUse){
                if(!t.parcel.Active)v.metres=Size*t.Width;
                else if(ParcelBook.For(map).sites.TryGetValue(id,out var site))v.metres=site.FrontMetres;
            }
            return v;
        }
        internal bool Same(FrontageReading a)=>state==a.state&&use==a.use&&people==a.people&&jobs==a.jobs&&metres==a.metres;
    }
    [Serializable] public struct FrontageChange {
        public int day,title;
        public FrontageReading before,after;
        public int Delta=>after.metres-before.metres;
        public string Label=>after.state switch{
            DoorState.Removed=>"Removed",DoorState.Replaced=>"Replaced",DoorState.Works=>"Under construction",
            DoorState.Listed=>"Listed",_ when before.use!=after.use=>"Use changed",
            DoorState.Vacant=>"Vacant",_ when before.state==DoorState.Vacant&&before.previouslyUsed=>"Reoccupied",
            _ when before.state!=DoorState.InUse=>"Occupied",_=>"Occupants"
        };
    }
    [Serializable] public struct FrontageHistory {
        public int first,last;
        public FrontageReading[] snapshot;
        public FrontageChange[] events;
        public bool Known(int day)=>first>0&&day>=first&&day<=last;
        internal void Close(Tile[] map,in BlockSale row,int day){
            if(last==day)return;
            var now=new FrontageReading[row.lots.Length];
            bool known=snapshot?.Length==now.Length&&last==day-30;
            var list=new List<FrontageChange>();
            if(!known)first=day+30; // First observation on a legacy save.
            else{
                if(first==0)first=day;
                first=Math.Max(first,day-23*30);
                if(events!=null)foreach(var e in events)if(e.day>=first)list.Add(e);
            }
            for(int k=0;k<now.Length;k++){
                now[k]=FrontageReading.At(map,row,k);
                now[k].previouslyUsed=now[k].state==DoorState.InUse||known&&snapshot[k].previouslyUsed;
                if(known&&!now[k].Same(snapshot[k]))list.Add(new FrontageChange{
                    day=day,title=k,before=snapshot[k],after=now[k]});
            }
            snapshot=now;events=list.ToArray();last=day;
        }
    }
}
