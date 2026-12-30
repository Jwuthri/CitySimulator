using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Transit
    {
        readonly List<int> emergencyVisits=new();
        internal readonly List<StreetActor> medicalStops=new();

        // The same patient ID identifies the driver on both road legs. Keep
        // that key at the loading point, even when the street pool is full.
        internal bool MedicalStop(Citizen c,float minute,out StreetActor actor){
            actor=default;
            if(!c.Visit.Parked(minute))return false;
            bool hospital=minute>=c.Visit.AtBay;
            int lot=hospital?c.ClinicLot:c.Home;
            int street=sim.Frontage(lot);
            if(!hospital&&street>=0)street=sim.LoadingPoint(street,out _);
            if(street<0)return false;
            var center=Curves.Center(sim.Tiles,street);
            var toward=Footprint.At(lot,sim.Tiles[lot]).Center-center;
            toward.y=0;toward.Normalize();
            if(toward.sqrMagnitude<.1f)return false;
            var forward=Vector3.Cross(toward,Vector3.up);
            center.y=Streets.Surface;
            sim.ScheduledById(c.Id,out _,out int slot);
            actor=new StreetActor{Id=c.Id,Key=c.Id,Home=c.Home,Slot=slot,Kind=StreetKind.Driver,
                Ambulance=true,Model=6,Network=-1,Style=StreetActor.Look(c),Tile=street,VisitLot=lot,
                Response=ResponseKind.Medical,ResponseBase=c.ClinicLot+1,Forward=forward,
                Position=center+toward*2.05f+forward*4.34f};
            return true;
        }

        void PrepareMedicalStops(){
            medicalStops.Clear();
            if(RealRegion.Active)return;
            foreach(int index in emergencyVisits){
                if(!sim.TryScheduled(index,out var c,out _)||!c.Visit.Parked(hour*60))continue;
                if(!MedicalStop(c,hour*60,out var parked)||(parked.Position-eye).sqrMagnitude>410*410)continue;
                for(int k=0;k<medicalStops.Count;k++)
                    if((medicalStops[k].Position-parked.Position).sqrMagnitude<35)parked.Position+=parked.Forward*6.5f;
                medicalStops.Add(parked);
            }
        }
    }
}
