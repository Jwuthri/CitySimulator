using Unity.Mathematics;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public partial struct Citizen
    {
        // Derived from the final itinerary, never stored as a second trip.
        internal byte ShowBonus;
        internal static bool HasPerformer(in Tile t)=>t.kind==Kind.Park&&!t.mapped&&t.build==0&&
            t.lotParent==0&&t.Area==1&&!t.parcel.Active&&t.garden==0&&t.connected&&Catalog.Funding(t)>0;
        internal int ShowLot=>LeisureTrip.Valid?LeisureTrip.Lot:Daytime==Park?Park:-1;
        internal int ShowStart=>math.max(480,LeisureTrip.Valid?LeisureTrip.Start:StartMinute);
        internal int ShowEnd=>math.min(1140,LeisureTrip.Valid?LeisureTrip.End:EndMinute);
        internal int ListenEnd=>math.min(ShowEnd,ShowStart+8+Id%11);
        internal bool Listening(int minute)=>ShowBonus!=0&&minute>=ShowStart&&minute<ListenEnd;
        internal byte Interest(){
            if(Viewing||RecoveryDay||ClinicAddress>0||match.mode!=0||ShowEnd-ShowStart<5)return 0;
            return (byte)(Id%5==0?0:Leisure<55?4:2);
        }
    }
    public partial struct CityStats {public int Listeners;}
    public sealed partial class Mayor
    {
        int performanceCursor,performanceGuest;
        bool FindAudience(bool allowLater){
            int count=sim.Stats.Population,now=(int)(localTime*60),earliest=1440;
            Citizen pick=default;
            for(int i=0;i<count;i++){
                int k=(performanceCursor+i)%count;
                if(!sim.TryScheduled(k,out var c,out _)||c.ShowBonus==0||c.ParkPartner!=0)continue;
                if(c.Listening(now)){pick=c;performanceCursor=k+1;break;}
                if(!allowLater||c.ShowStart<=now||c.ShowStart>=earliest)continue;
                earliest=c.ShowStart;pick=c;
            }
            if(pick.Id==0){Notify("No more performances with listeners today");return false;}
            if(!pick.Listening(now))localTime=(pick.ShowStart+1)/60f;
            performanceGuest=pick.Id;
            int id=pick.ShowLot;
            Close();GoToLot(id,36);
            goalAngle=view.LotFacing(id,tiles[id])+33;goalTilt=22;goalDistance=12;fastDays=false;
            goal=Pos(id%N,id/N)+Quaternion.Euler(0,goalAngle-33,0)*new Vector3(2,1,-7);
            Notify(pick.Name+"   ·   Listening   +"+pick.ShowBonus+" happiness");
            return true;
        }
    }
}
