using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Transit
    {
        List<int> emergencyVisits=>firstVisit.emergencies;
        internal readonly List<StreetActor> medicalStops=new();
        // The cot plus its bearers occupy just over 3.5 m behind the bumper.
        // Hold the gap for the entire stop, including the time spent on scene.
        internal const float LoadingClearance=4.15f;

        bool InLoadingArea(in StreetActor car){
            if(medicalStops.Count==0||car.Ambulance||car.FireRun||car.Bay>0)return false;
            foreach(var unit in medicalStops){
                var delta=car.Position-unit.Position;
                if(delta.sqrMagnitude>144||Abs(delta.y)>1.48f)continue;
                var side=Vector3.Cross(Vector3.up,unit.Forward);
                float along=Vector3.Dot(delta,unit.Forward);
                float parallel=Abs(Vector3.Dot(car.Forward,unit.Forward));
                float cross=Abs(Vector3.Dot(car.Forward,side));
                float length=car.Heavy||car.Model>=6?2.72f:2.29f;
                if(along< -2.69f-LoadingClearance-length*parallel-cross ||
                   along> -2.69f+length*parallel+cross)continue;
                if(Abs(Vector3.Dot(delta,side))<1.08f+parallel+length*cross)return true;
            }
            return false;
        }

        // The same patient ID identifies the driver on both road legs. Keep
        // that key at the loading point, even when the street pool is full.
        // Use the same clock for the body cutout, doors, crew and loading rail.
        internal static float DoorTime(Visit v,float minute)=>minute>=v.AtBay?(minute-v.AtBay)*60:
            Min(minute-v.AtScene,v.LeaveScene-minute)*60;
        internal static float RearDoors(float seconds)=>SmoothStep(0,1,(seconds-4.4f)/1.74f)*
            (1-SmoothStep(0,1,(seconds-14.8f)/1.42f));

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
                Ambulance=true,RearOpen=RearDoors(DoorTime(c.Visit,minute))>0,Model=6,Network=-1,Style=StreetActor.Look(c),Tile=street,VisitLot=lot,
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
