using System;

namespace Haven {
    // A value copy at settlement survives both a rolling service window and an asynchronous save.
    [Serializable] public struct OpeningRecord {
        public int days,outages,missed,growth,emergency,firstDay,door,cause,streak;
        public long recurring,oneOff,oldCleared,landRates;
        public bool known;
        internal void Observe(int day,bool outage,WasteDay w,int loan,ServiceSample sample){
            if(w?.day!=day||sample?.day!=day)return;
            days++;
            long outstanding=w.newWaste;
            foreach(var stop in w.loads)if(stop.arrears)oldCleared+=stop.units;else outstanding-=stop.units;
            if(outage)outages++;
            if(outstanding>0)missed++;
            if(w.backlog>w.opening||w.overflow>0)growth++;
            emergency+=loan;
            if(cause!=0)return;
            cause=outage?1:outstanding>0?2:growth>0?3:loan>0?4:0;
            if(cause==0)return;
            firstDay=day;door=-1;
            if(cause>3)return;
            for(int i=0;i+1<sample.sites.Length;i+=2){
                int flags=sample.sites[i+1]>>20;
                if((flags&(outage?7:32))!=0){door=sample.sites[i];break;}
            }
        }
    }
    public partial struct CityMonth { public OpeningRecord opening; }
    public sealed partial class CityState { public OpeningRecord openingMonth; }
    public sealed partial class CitySim {
        void NoteOpening(int day,CityStats rates){
            bool off=rates.Unserved>0||rates.PowerUsed>rates.PowerCapacity||rates.WaterUsed>rates.WaterCapacity;
            var sample=State.continuity is {Length:>0} samples?samples[^1]:null;
            int address=-1;
            if(sample?.sites!=null){
                for(int i=0;i<sample.sites.Length;i+=2){
                    int id=sample.sites[i];
                    ref var t=ref Tiles[id];
                    if(t.level>0&&(!t.power||!t.water)){off=true;address=id;break;}
                }
            }
            ref var record=ref State.openingMonth;
            record.landRates+=rates.LandTax;
            record.Observe(day,off,LastWaste,EmergencyLoan,sample);
            if(record.firstDay==day&&record.cause==1&&address>=0)record.door=address;
        }
        void CloseOpening(ref CityMonth month){
            var r=State.openingMonth;
            State.openingMonth=default;
            var prior=State.previousClose;
            r.known=r.days==30&&prior.known;
            if(r.known){
                var from=prior.sources;var to=month.settled.sources;
                r.recurring=month.Recurring(to.property-from.property);
                r.oneOff=to.permits-from.permits+to.transfers-from.transfers+month.settled.sales-prior.sales;
                if(r.cause==0&&r.recurring>0){
                    var history=State.MonthlyAccounts;
                    r.streak=1;
                    if(history?.Length>0&&history[^1].day==month.day-30)r.streak+=history[^1].opening.streak;
                }
            }
            month.opening=r;
        }
    }
}
