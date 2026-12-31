using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int staffIndex,staffAddress=-1,clinicRosterRevision=-1;
        readonly List<int> nightWorkers=new();
        void OpenNightDesk(int lot){
            careView=3;staffAddress=-1;staffIndex=0;
        }
        void NightStaffPage(float x,float y,int id,Catchment row){
            if(staffAddress!=id||clinicRosterRevision!=sim.Revision){
                nightWorkers.Clear();staffAddress=id;clinicRosterRevision=sim.Revision;
                for(int k=0;sim.TryScheduled(k,out var worker,out _);k++)
                    if(worker.Work==id&&worker.Employer==Kind.Clinic&&worker.Shift!=1&&!worker.Absent)nightWorkers.Add(k);
                nightWorkers.Sort((a,b)=>{
                    sim.TryScheduled(a,out var ca,out _);sim.TryScheduled(b,out var cb,out _);
                    return ca.LegCount!=cb.LegCount?cb.LegCount.CompareTo(ca.LegCount):ca.Id.CompareTo(cb.Id);
                });
            }
            Txt(R(x,y+5,506,33),"Clinic staff",21,White,true);
            for(int j=0;j<3;j++){
                float left=x+j*280;
                var o=wallet.clinicOrder;
                bool locum=o.Active(wallet.Day)&&o.source==id+1&&!o.Referral&&o.shift==j;
                Fill(R(left,y+50,271,56),Recess,8);
                Txt(R(left+13,y+54,122,46),new[]{"00 – 08","08 – 16","16 – 24"}[j],16,Pearl,true);
                Txt(R(left+129,y+54,129,46),row.staff[j]+(locum?" + locum":" on shift"),15,Mint,true,2);
            }
            if(Button(R(x,y+382,165,38),"‹   Overview")){careView=0;return;}
            int count=nightWorkers.Count;
            if(count==0){Txt(R(x,y+142,830,34),"No night or evening staff on this roster.",16,Muted);return;}
            if(Button(R(x+629,y+6,40,32),"‹"))staffIndex=(staffIndex+count-1)%count;
            if(Button(R(x+795,y+6,40,32),"›"))staffIndex=(staffIndex+1)%count;
            staffIndex=Clamp(staffIndex,0,count-1);
            Txt(R(x+671,y+6,122,33),$"{staffIndex+1} / {count}",15,White,true,1);
            if(!sim.TryScheduled(nightWorkers[staffIndex],out var c,out int slot))return;
            Txt(R(x,y+119,837,30),$"{c.Name}     ·     {ClockText(c.StartMinute)} – {ClockText(c.EndMinute)}     ·     Home {Location(c.Home)}",17,White,true);
            for(int j=0;j<2;j++){
                bool back=j==1;float left=x+422*j;
                Fill(R(left,y+163,411,184),Recess,9);
                Txt(R(left+13,y+174,372,30),back?"Going home":"To clinic",16,Mint,true);
                if(!c.UsesTransit){
                    Txt(R(left+13,y+218,377,35),c.Travel+"    ·    "+(back?c.ReturnTime:c.Outbound)+" min",16,White);
                    continue;
                }
                for(int k=0;k<c.LegCount;k++){
                    bool ok=passengers.Find(c,back,out var t,k);
                    int net=c.ServiceAt(back?c.LegCount-1-k:k);
                    string name=LineCode(net);
                    int day=t.serviceDay+(back&&(c.StartMinute==0||c.EndMinute==1440)?1:0);
                    string message=ok?$"D{day}   {ClockText((int)t.aboard)} → {ClockText((int)t.clear)}    Seat {t.seat+1}":
                        t.failure==1?"Route changed or cancelled":t.failure==2?"No departure in time":t.failure==3?"All seats taken":"Missed connection";
                    var r=R(left+12,y+208+k*41,386,38);
                    Txt(R(r.x,r.y,103,38),name,14,Pearl,true);
                    Txt(R(r.x+105,r.y,279,38),message,14,ok?White:Gold,true,2);
                    if(ok&&r.Contains(mouseUI))tip=$"Run {t.run}   ·   Revision {t.revision:X8}   ·   {Max(0,t.enter-t.queue):0.0} min waiting";
                    if(net<BusNetwork.LineCount&&Action(r)){OpenLineLab(net,Max(0,t.from));return;}
                }
            }
            int walk=Journey.OnFoot(Journey.Blocks(c.Home,id,Grid.N),RealRegion.Active);
            string fare=c.UsesTransit?$"   ·   Fare allocation {Money(wallet.TransitPass?0:TicketPrice.For(c.PayingService(wallet.BusTariffs),wallet.BusTariffs))}":"";
            Txt(R(x+183,y+382,428,38),$"Walk estimate {walk} min"+fare,14,Pearl);
            if(PrimaryButton(R(x+636,y+382,200,38),"Follow worker"))ShowPerson(c.Home,slot);
        }
    }
}
