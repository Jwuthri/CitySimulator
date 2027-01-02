using System;
using System.Collections.Generic;
using System.IO;

namespace Haven {
    // Payroll is counted at work. Resident outcomes are counted at home.
    // Neither series can be reconstructed from a historical building mesh.
    internal struct WorkClose {
        internal bool known,linked;
        internal int local,outbound,publicJobs,external,seeking,incoming;
        internal int arrivals,departures,low,middle,high,lowMiddle,lowHigh,middleHigh,down;
        internal int gained,lost,added,cut;
        internal int Employed=>local+outbound+external;
        internal int Eligible=>low+middle+high;
        internal void Wages(EarningsHistory h){
            if(h.months<3)return;
            int start=EarningsHistory.Band(h.first);
            if(start==0)low++;else if(start==1)middle++;else high++;
            int move=h.Crossing;
            if(move<0)down++;
            if(move<=0)return;
            if(start==1)middleHigh++;
            else if(EarningsHistory.Band(h.second)==2&&EarningsHistory.Band(h.last)==2)lowHigh++;
            else lowMiddle++;
        }
        internal void Count(int staff,int posts){
            gained+=Math.Max(0,staff);lost+=Math.Max(0,-staff);
            added+=Math.Max(0,posts);cut+=Math.Max(0,-posts);
        }
        internal void Write(BinaryWriter w){
            w.Write(known);w.Write(linked);
            w.Write(local);w.Write(outbound);w.Write(publicJobs);w.Write(external);w.Write(seeking);w.Write(incoming);
            w.Write(arrivals);w.Write(departures);w.Write(low);w.Write(middle);w.Write(high);
            w.Write(lowMiddle);w.Write(lowHigh);w.Write(middleHigh);w.Write(down);
            w.Write(gained);w.Write(lost);w.Write(added);w.Write(cut);
        }
        internal static WorkClose Read(BinaryReader r)=>new(){
            known=r.ReadBoolean(),linked=r.ReadBoolean(),
            local=r.ReadInt32(),outbound=r.ReadInt32(),publicJobs=r.ReadInt32(),external=r.ReadInt32(),seeking=r.ReadInt32(),incoming=r.ReadInt32(),
            arrivals=r.ReadInt32(),departures=r.ReadInt32(),low=r.ReadInt32(),middle=r.ReadInt32(),high=r.ReadInt32(),
            lowMiddle=r.ReadInt32(),lowHigh=r.ReadInt32(),middleHigh=r.ReadInt32(),down=r.ReadInt32(),
            gained=r.ReadInt32(),lost=r.ReadInt32(),added=r.ReadInt32(),cut=r.ReadInt32()
        };
    }

    internal struct EmployerClose {
        internal int lot,home,since,opened,staff,posts;
        internal Kind sector;
        internal byte market;
        internal bool closed;
        internal bool Exists=>sector!=Kind.Empty;
        internal static EmployerClose At(int id,in Tile tile,in Operations firm)=>new(){
            lot=id,home=firm.Home,since=firm.Since,opened=firm.Opened,closed=firm.Bankrupt,
            sector=tile.kind==Kind.Industry?Kind.Industry:Catalog.Office(tile)?Kind.Offices:Kind.Shops,
            market=(byte)ZoneDemand.Market(tile),staff=firm.Bankrupt?0:firm.Crew.Hired,posts=firm.Bankrupt?0:firm.Crew.Positions
        };
        internal bool Same(in EmployerClose b)=>Exists&&b.Exists&&lot==b.lot&&home==b.home&&since==b.since&&opened==b.opened&&sector==b.sector;
        internal void Write(BinaryWriter w){
            w.Write(lot);w.Write(home);w.Write(since);w.Write(opened);w.Write(staff);w.Write(posts);
            w.Write((byte)sector);w.Write(market);w.Write(closed);
        }
        internal static EmployerClose Read(BinaryReader r)=>new(){
            lot=r.ReadInt32(),home=r.ReadInt32(),since=r.ReadInt32(),opened=r.ReadInt32(),staff=r.ReadInt32(),posts=r.ReadInt32(),
            sector=(Kind)r.ReadByte(),market=r.ReadByte(),closed=r.ReadBoolean()
        };
    }

    internal struct PayrollChange {
        internal int day,zone;
        internal EmployerClose before,after;
        internal bool cleared;
        internal FirmEvent note;
        internal int Lot=>after.Exists?after.lot:before.lot;
        internal bool Replaced=>before.Exists&&after.Exists&&!before.Same(after);
        internal int Staff=>after.staff-before.staff;
        internal int Posts=>after.posts-before.posts;
        internal string Reason=>!before.Exists?"Opened":!after.Exists?(cleared?"Cleared":"No longer trading"):
            Replaced?"Replaced":before.closed!=after.closed?(after.closed?"Closed":"Reopened"):
            Posts>0?(note==FirmEvent.Reopened?"Posts reopened":"Expanded"):Posts<0?"Posts cut":Staff>0?"Hired":Staff<0?"Staff down":"Market changed";
        internal void Count(ref WorkClose totals){
            if(Replaced){
                totals.Count(-before.staff,-before.posts);
                totals.Count(after.staff,after.posts);
            }else totals.Count(Staff,Posts);
        }
    }

    // Immutable after publication so copies for background saves share safely.
    internal sealed class WorkRecord {
        internal int day,first;
        internal Dictionary<int,EmployerClose> firms=new();
        internal Dictionary<int,(int zone,byte months)> households=new();
        internal List<PayrollChange> changes=new();
        internal void Write(BinaryWriter w){
            w.Write(day);w.Write(first);w.Write(firms.Count);
            foreach(var f in firms.Values)f.Write(w);
            w.Write(households.Count);
            foreach(var h in households){w.Write(h.Key);w.Write(h.Value.zone);w.Write(h.Value.months);}
            w.Write(changes.Count);
            foreach(var e in changes){
                w.Write(e.day);w.Write(e.zone);w.Write(e.cleared);w.Write((byte)e.note);e.before.Write(w);e.after.Write(w);
            }
        }
        internal static WorkRecord Read(BinaryReader r){
            int Count(){
                int n=r.ReadInt32();
                if(n<0||n>10000000)throw new InvalidDataException("Invalid employment record count");
                return n;
            }
            var log=new WorkRecord{day=r.ReadInt32(),first=r.ReadInt32()};
            for(int i=Count();i>0;i--){var firm=EmployerClose.Read(r);log.firms.Add(firm.lot,firm);}
            for(int i=Count();i>0;i--)log.households.Add(r.ReadInt32(),(r.ReadInt32(),r.ReadByte()));
            for(int i=Count();i>0;i--)log.changes.Add(new PayrollChange{
                day=r.ReadInt32(),zone=r.ReadInt32(),cleared=r.ReadBoolean(),note=(FirmEvent)r.ReadByte(),before=EmployerClose.Read(r),after=EmployerClose.Read(r)});
            return log;
        }
    }

    public sealed partial class CityState {
        [NonSerialized] internal WorkRecord WorkHistory;
    }

    public sealed partial class CitySim {
        void CloseWork(int day,NeighborhoodPoint[] points,WorkRecord next){
            var old=State.WorkHistory;
            bool linked=old!=null&&old.day==day-30;
            next.day=day;next.first=linked?Math.Max(day-24*30,old.first):day;
            foreach(ref var p in points.AsSpan()){p.work.known=true;p.work.linked=linked;}
            foreach(ref readonly var c in ScheduledRoster){
                int home=NeighborhoodOf(c.Home);
                ref var h=ref points[home].work;
                if(c.SeekingWork)h.seeking++;
                if(!c.HasJob)continue;
                if(c.RegionalJob!=0||(uint)c.Work>=Tiles.Length){h.external++;continue;}
                int job=NeighborhoodOf(c.Work);
                if(job==home)h.local++;
                else {h.outbound++;points[job].work.incoming++;}
                if(Catalog.Civic(Tiles[c.Work]))h.publicJobs++;
            }
            if(linked){
                foreach(var e in old.changes)if(e.day>next.first)next.changes.Add(e);
                foreach(var h in old.households)
                    if(!next.households.TryGetValue(h.Key,out var here)||here.zone!=h.Value.zone)
                        points[h.Value.zone].work.departures++;
                void Change(EmployerClose a,EmployerClose b){
                    if(a.Same(b)&&a.closed==b.closed&&a.posts==b.posts&&a.staff==b.staff&&a.market==b.market)return;
                    int lot=b.Exists?b.lot:a.lot;
                    var e=new PayrollChange{day=day,zone=NeighborhoodOf(lot),before=a,after=b,
                        cleared=!b.Exists&&Tiles[lot].kind==Kind.Empty};
                    if(b.Exists){
                        var firm=Report(lot);
                        for(int i=0;i<8;i++){
                            var entry=firm.Recall(i);
                            if(entry.day<=old.day)break;
                            if(entry.what==FirmEvent.Reopened||entry.what==FirmEvent.Trimmed||
                                entry.what==FirmEvent.Failed||entry.what==FirmEvent.GaveUp){e.note=entry.what;break;}
                        }
                    }
                    e.Count(ref points[e.zone].work);
                    next.changes.Add(e);
                }
                foreach(var a in old.firms.Values){
                    next.firms.TryGetValue(a.lot,out var b);
                    Change(a,b);
                }
                foreach(var b in next.firms.Values)if(!old.firms.ContainsKey(b.lot))Change(default,b);
            }
            State.WorkHistory=next;
        }
    }
}
