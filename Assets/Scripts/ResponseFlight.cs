using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        // Controlled ignition and order shock, only in the disposable QA city.
        IEnumerator ResponseFlight(Func<string,IEnumerator> photo){
            rate=0;cycle=false;clock=12;localTime=9.9f;
            AdvanceCityDay();
            int origin=-1,other=-1,best=-1;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);
                bool House(int lot)=>lot>=0&&lot<Count&&tiles[lot].kind==Kind.Homes&&tiles[lot].people>0&&
                    tiles[lot].Area==1&&!tiles[lot].parcel.Active&&CitySim.Exposed(lot,tiles[lot])&&sim.Frontage(lot)>=0;
                if(!House(id))continue;
                int b=House(id+1)&&id%N<N-1?id+1:House(id+N)?id+N:-1;
                if(b<0||tiles[b].group!=tiles[id].group)continue;
                int idle=0;
                for(int k=0;sim.TryResident(id,k,out var c);k++)if(c.Destination(10.05f)==id)idle++;
                if(idle>best){origin=id;other=b;best=idle;}
            }
            if(origin<0){Debug.LogError("Response QA missing adjacent homes");yield break;}
            var fire=wallet.civic;
            tiles[fire.fireLot].condition.fireCall=0;
            fire.fireLot=origin;fire.fireStreet=sim.Frontage(origin);fire.engine=-1;fire.hydrant=true;
            tiles[origin].condition.fireCall=wallet.Day;tiles[other].age=240;wallet.civic=fire;
            sim.Refresh();
            GoToLot(origin,53);focus=goal;distance=goalDistance=53;angle=goalAngle=view.LotFacing(origin,tiles[origin])+29;
            tilt=goalTilt=31;PlaceCamera();
            localTime=10.06f;yield return photo("Evacuation");
            int walkers=0;
            for(int k=0;k<traffic.Street.Count;k++)if(traffic.Street.Items[k].Activity==StreetActivity.Evacuating)walkers++;
            Debug.Log($"Response first site {origin}, {walkers} people outside, {wallet.displacedPeople} displaced");
            if(wallet.civic.fronts?.Length!=1||wallet.displacedPeople<1||walkers==0)Debug.LogError("Response evacuation missing");
            localTime=10.23f;yield return null;
            if(wallet.civic.fronts?.Length!=1)Debug.LogError("Response early spread");
            localTime=10.31f;distance=goalDistance=78;PlaceCamera();yield return photo("Spread");
            if(wallet.civic.fronts?.Length<2)Debug.LogError("Response missing spread");
            Debug.Log($"Response {wallet.civic.fronts?.Length} fronts, {wallet.displacedPeople} displaced, {wallet.sheltered} sheltered");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fireArtQA")>=0){
                noticeEnd=0;
                var originPoint=Pos(origin%N,origin/N);
                var scene=originPoint+Vector3.up*(view.heights[origin]+1.55f);
                focus=goal=scene;tilt=goalTilt=14;distance=goalDistance=24;PlaceCamera();
                yield return photo("FireClose");
                fireTime+=.42f;yield return photo("FireNext");
                clock=23;tilt=goalTilt=24;distance=goalDistance=39;PlaceCamera();
                yield return photo("Night");
                angle=goalAngle=angle+116;tilt=goalTilt=51;clock=13;PlaceCamera();
                yield return photo("Reverse");
                localTime=11.47f;yield return photo("Cooling");
                Debug.Log("Fire art QA finished");yield break;
            }
            Gazette(4);yield return photo("Dispatch");
            reliefPage=true;yield return photo("Families");Close();
            localTime=12;yield return null;
            if(wallet.civic.Burning(wallet.Day,720)||!OrderWork(origin,Intervention.Repair))Debug.LogError("Response containment or repair failed");
            int days=tiles[origin].condition.daysLeft;
            for(int i=0;i<days;i++){AdvanceCityDay();if(i%4==0)yield return null;}
            if(Array.Exists(wallet.evacuees,s=>s.home==origin)||tiles[origin].condition.damage>0)Debug.LogError("Response return failed");
            Debug.Log("Response repaired after "+days+" days");
            while(wallet.Day<30)AdvanceCityDay();
            wallet.economy.phase=2;wallet.economy.orders=72;
            AdvanceCityDay();noticeEnd=0;
            int workers=0;
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++)if(c.Career.LayoffDay==wallet.Day&&c.Salary==0)workers++;
            Debug.Log($"Response {workers} workers lost wages, {wallet.layoffs} laid off, {wallet.frozenJobs} posts frozen");
            if(workers==0||workers!=wallet.layoffs)Debug.LogError("Response payroll mismatch");
            Gazette(2);yield return photo("Layoffs");
            Debug.Log("Response QA finished");
        }
    }
}
