using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    public sealed partial class CityState
    {
        // Compact saves omit unchanged surveyed lots. Keep only outstanding
        // repairs here. Published arrays can be shared with a pending save.
        [Serializable]
        public struct ParisRepair
        {
            public int lot,day,damage,unsafeSpace,level,design;
            public Kind use;
            internal int Remaining(int today)=>Viability.RepairDays(damage)-(today-day);
            internal bool Matches(in Tile t)=>t.mapped&&t.lotParent==0&&t.build==0&&
                t.level==level&&t.design==design&&use==(Catalog.Office(t)?Kind.Offices:t.kind);
            internal void Apply(ref Viability v,int days){
                v.work=(byte)(days>0?1:0);
                v.daysLeft=Max(0,days);
                v.damage=days>0?damage:0;
                v.unsafeSpace=days>0?unsafeSpace:0;
            }
        }
        public ParisRepair[] parisRepairs;
    }

    public sealed partial class CitySim
    {
        internal int ParisDamagedCount=>State.parisRepairs?.Length??0;

        // Only surveyed buildings have no ordinary owner repair timer.
        // Leave player-built lots, civic buildings and landmark sites alone.
        int ParisExposure(int road,uint seed){
            if((uint)road>=Tiles.Length||Tiles[road].kind!=Kind.Road||!Tiles[road].mapped)return -1;
            int x=road%size,z=road/size,lot=-1,best=26;
            uint tie=0;
            for(int j=Max(0,z-5);j<=Min(size-1,z+5);j++)
            for(int i=Max(0,x-5);i<=Min(size-1,x+5);i++){
                int d=(i-x)*(i-x)+(j-z)*(j-z);
                if(d>25||d>best)continue;
                int id=j*size+i;
                ref var t=ref Tiles[id];
                if(!t.mapped||!Grid.Zoned(t.kind)||t.level<1||t.lotParent!=0||t.build!=0||
                   t.protectedSite||t.district.historic||t.retainShell)continue;
                uint rank=Geo.Hash(seed^(uint)id);
                if(d==best&&rank>=tie)continue;
                best=d;tie=rank;lot=id;
            }
            return lot;
        }

        static bool ParisCanRepair(in Viability v)=>v.damage==0&&v.unsafeSpace==0&&
            v.daysLeft==0&&v.work==0&&v.guestBeds==0&&v.notice==0&&!v.repaired;

        void ParisCondition(int id,in Viability condition){
            Tiles[id].condition=condition;
            var native=map[id];
            if(native.condition.damage!=condition.damage)stableParcels=false;
            native.condition=condition;
            map[id]=native;
        }

        internal int ParisDamage(int road,string kind,int delay,bool missed,uint seed,out int lot){
            lot=-1;
            if(dayQueued||kind is not ("Fire" or "Flood"))return 0;
            int id=ParisExposure(road,seed);
            // A second call at a site under repair cannot open another claim
            // or silently move its damage to a more distant neighbour.
            if(id<0||!ParisCanRepair(Tiles[id].condition))return 0;
            ref var t=ref Tiles[id];
            int minutes=Clamp(delay,0,60);
            int severity=kind=="Fire"?FireSeverity(missed?-1:0,minutes,t.water,false):
                missed?45:8+Min(32,minutes);
            int full=Catalog.PhysicalCapacity(t);
            int spare=t.kind==Kind.Homes?Max(0,full-t.people):full;
            var ticket=new CityState.ParisRepair{
                lot=id,day=State.Day,use=Catalog.Office(t)?Kind.Offices:t.kind,level=t.level,design=t.design,
                damage=severity,unsafeSpace=Min(spare,Min(full/2,Max(1,full*severity/100)))
            };
            var repairs=State.parisRepairs;
            Array.Resize(ref repairs,ParisDamagedCount+1);
            repairs[^1]=ticket;State.parisRepairs=repairs;
            var v=t.condition;
            ticket.Apply(ref v,ticket.Remaining(State.Day));
            ParisCondition(id,v);
            lot=id;
            // Same money units as the municipal Repair quote before discounts.
            return Max(150,Catalog.Price(t)/3)+severity*(3+Min(20,t.Area));
        }

        internal static void RestoreParisDamage(Tile[] tiles,CityState state){
            if(state?.parisRepairs is not {Length:>0} repairs)return;
            var valid=new List<CityState.ParisRepair>();
            var seen=new HashSet<int>();
            foreach(var r in repairs){
                if((uint)r.lot>=tiles.Length||!Grid.Zoned(r.use)||r.level<1||r.damage is <1 or >80||
                   r.day<0||r.day>state.Day||!r.Matches(tiles[r.lot]))continue;
                ref var t=ref tiles[r.lot];
                if(r.unsafeSpace<0||r.unsafeSpace>Catalog.PhysicalCapacity(t)/2||!seen.Add(r.lot))continue;
                ref var v=ref t.condition;
                bool existing=v.damage==r.damage&&v.work==1;
                int days=r.Remaining(state.Day);
                if(!existing&&(days<=0||!ParisCanRepair(v)))continue;
                r.Apply(ref v,days);
                if(days>0)valid.Add(r);
            }
            state.parisRepairs=valid.ToArray();
        }

        internal void ParisRepairDay()=>ParisRepairThrough(State.Day);
        void ParisRepairThrough(int day){
            if(State.parisRepairs is not {Length:>0} repairs)return;
            List<CityState.ParisRepair> kept=null;
            for(int i=0;i<repairs.Length;i++){
                var r=repairs[i];
                ref var t=ref Tiles[r.lot];
                var v=t.condition;
                if(r.Matches(t)&&v.work==1&&v.damage==r.damage){
                    int days=r.Remaining(day);
                    r.Apply(ref v,days);
                    ParisCondition(r.lot,v);
                    if(days>0){kept?.Add(r);continue;}
                }
                if(kept!=null)continue;
                kept=new List<CityState.ParisRepair>(repairs.Length-1);
                for(int j=0;j<i;j++)kept.Add(repairs[j]);
            }
            if(kept!=null)State.parisRepairs=kept.ToArray();
        }

        internal void CheckParisDamage(Action<bool,string> check){
            const uint seed=701;
            int id=-1,road=0;
            for(;road<Tiles.Length;road++){
                id=ParisExposure(road,seed);
                if(id>=0&&ParisCanRepair(Tiles[id].condition))break;
            }
            check(road<Tiles.Length,"mapped Paris lot near a street");
            if(road==Tiles.Length)return;
            var original=Tiles[id];var native=map[id];var records=State.parisRepairs;
            bool stable=stableParcels;
            try{
                State.parisRepairs=null;
                int day=State.Day;
                int loss=ParisDamage(road,"Fire",2,false,seed,out int lot);
                check(lot==id&&loss>0&&ParisDamagedCount==1&&map[id].condition.damage>0&&
                    Tiles[id].condition.damage==map[id].condition.damage,"Paris fire reaches the parcel and simulation");
                if(loss==0)return;
                check(ParisDamage(road,"Fire",60,true,seed,out _)==0,"no duplicate property claim");
                int duration=Tiles[id].condition.daysLeft;
                var record=State.parisRepairs[0];record.lot=0;
                var restored=new[]{original};
                var save=new CityState{Day=day+1,parisRepairs=new[]{record}};
                var read=UnityEngine.JsonUtility.FromJson<CityState>(UnityEngine.JsonUtility.ToJson(save));
                RestoreParisDamage(restored,read);
                check(restored[0].condition.daysLeft==duration-1,"restore surveyed parcel from saved repair");
                ParisRepairThrough(day+duration-1);
                check(Tiles[id].condition.daysLeft==1&&ParisDamagedCount==1,"repair duration follows game days");
                ParisRepairThrough(day+duration);
                check(Tiles[id].condition.Equals(original.condition)&&map[id].condition.damage==0&&
                    ParisDamagedCount==0&&Tiles[id].people==original.people,"repair restores the same property");
                check(ParisDamage(road,"Fire",60,true,seed,out _)>loss,"slower fire response increases loss");
                ParisRepairThrough(day+90);
                check(ParisDamage(road,"Flood",8,false,seed,out _)>0&&Tiles[id].condition.damage==16,"flood damage");
            }finally{
                Tiles[id]=original;map[id]=native;State.parisRepairs=records;stableParcels=stable;
            }
        }
    }
}
