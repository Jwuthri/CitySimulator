using System;
using System.Collections.Generic;

namespace Haven {
    [Serializable] public struct SchoolPupil {
        public int id,home,school;
    }
    [Serializable] public struct SchoolResult {
        public int here,elsewhere,waiting,aged,gone,moved,switched,newcomers,absent,displaced;
        public int admitted,otherOffer,stillWaiting,leftQueue,missingQueue;
        public int city,donor,minutes,bill;
        public long units;
        public long lessons,travel,cost30,cityLessons,donorLessons;
        public int Count=>here+elsewhere+waiting+aged+gone;
    }
    [Serializable] public struct SchoolTrial {
        public bool recorded,open;
        public int donor,initial,initialCity,initialDonor,price,day;
        public int sourceDesign,targetDesign,donorDesign,build;
        public SchoolPupil[] pupils;
        public SchoolResult live,opening,month,quarter,year;
    }

    public sealed partial class CitySim {
        int SchoolOutput(int id){
            var r=Report(id);
            return Math.Max(0,Math.Min(r.Today.Attendance,r.Instruction));
        }
        int CityOutput(){
            int total=0;
            for(int j=0;j<BuildingCount;j++){
                int id=BuildingId(j);
                if(Tiles[id].kind==Kind.School)total+=SchoolOutput(id);
            }
            return total;
        }

        // Capture once before the edit. The array is immutable even during autosave.
        SchoolTrial FollowSchool(int source,int donor,int price,Tile candidate){
            if(donor<0||Tiles[donor].kind!=Kind.School||donor==source)donor=-1;
            var group=new List<SchoolPupil>();
            foreach(ref readonly var c in ScheduledRoster){
                if(c.Age<6||c.Age>=18)continue;
                if(c.School<0?PrimarySchool(c.Home)!=source:c.School!=source&&c.School!=donor)continue;
                group.Add(new SchoolPupil{id=c.Id,home=c.Home,school=c.School});
            }
            return new SchoolTrial{recorded=true,pupils=group.ToArray(),initial=group.Count,donor=donor,
                sourceDesign=Tiles[source].design,targetDesign=candidate.design,build=candidate.build,
                donorDesign=donor<0?-1:Tiles[donor].design,day=State.Day,
                initialCity=CityOutput(),initialDonor=donor<0?0:SchoolOutput(donor),price=price};
        }

        internal void ReadSchool(){
            ref var t=ref State.schoolTrial;
            ref var s=ref t.study;
            if(!s.recorded)return;
            bool School(int id,int design)=>(uint)id<Tiles.Length&&Tiles[id].kind==Kind.School&&Tiles[id].design==design;
            int Bill(int id)=>Tiles[id].mapped?0:Catalog.Upkeep(Tiles[id]);
            if(!School(t.target,s.targetDesign)||Tiles[t.target].build>s.build||
                t.source!=t.target&&(!School(t.source,s.sourceDesign)||Tiles[t.source].build>0)||
                s.donor>=0&&(!School(s.donor,s.donorDesign)||Tiles[s.donor].build>0)){t=default;return;}
            s.build=Tiles[t.target].build;

            if(s.pupils==null||t.days>=360)return;
            int day=State.Day;
            var old=s.live;
            // Today's roster describes the next settlement. A refresh replaces it
            // without adding a day. Include site costs during construction too.
            int elapsed=s.day+1==day?1:0;
            // The treasury settles the new day's expense rate, unlike lesson credit.
            int bill=Bill(t.target)+(t.source==t.target?0:Bill(t.source))+(s.donor<0?0:Bill(s.donor));
            var r=new SchoolResult{
                lessons=old.lessons+old.units*elapsed,travel=old.travel+(long)old.minutes*elapsed,
                cityLessons=old.cityLessons+(long)old.city*elapsed,donorLessons=old.donorLessons+(long)old.donor*elapsed,
                cost30=old.cost30+(long)bill*elapsed,bill=bill,
                donor=s.donor<0?0:SchoolOutput(s.donor),city=CityOutput()
            };
            s.day=day;
            foreach(var p in s.pupils){
                bool queue=p.school<0;
                if(!ScheduledById(p.id,out var c,out _)){r.gone++;if(queue)r.missingQueue++;continue;}
                if(c.Home!=p.home)r.moved++;
                if(c.Age>=18){r.aged++;if(queue)r.leftQueue++;continue;}
                if(c.School<0){r.waiting++;if(queue)r.stillWaiting++;else if(p.school==s.donor)r.displaced++;continue;}
                if(c.School==t.target){r.here++;if(queue)r.admitted++;}
                else{r.elsewhere++;if(queue)r.otherOffer++;}
                if(!queue&&c.School!=p.school)r.switched++;
                if(c.ClinicLot>=0){r.absent++;continue;}
                r.units+=SchoolDay.Share(Report(c.School));r.minutes+=c.Outbound;
            }
            var report=Report(t.target);
            r.newcomers=report.Enrollment-r.here;
            s.live=r;
            if(Tiles[t.target].build>0)return;
            if(!s.open){s.open=true;t.opened=day;t.openingHelp=r.admitted;s.opening=r;}
            t.days=day-t.opened;
            t.help=r.admitted;t.other=r.otherOffer;t.waiting=r.stillWaiting;t.gone=r.leftQueue+r.missingQueue;
            t.additional=report.Enrollment-r.admitted;t.attendance=report.Today.Attendance;t.instruction=report.Instruction;
            if(elapsed==0)return;
            if(t.days==30)s.month=r;
            if(t.days==90)s.quarter=r;
            if(t.days==360){s.year=r;s.pupils=null;t.queue=null;}
        }
    }
}
