using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Distances use world metres. Blend the time scale, never positions
        // or independent agent clocks. This keeps transfers and parking in sync.
        const float StreetDistance=140f,CityDistance=310f;
        float streetSeconds;
        bool NearStreet=>!fastDays && StreetZoom;
        bool StreetZoom=>!StreetTime && !roomActive && tourPlan==null && vessel<0 && distance<CityDistance;

        static float TargetSpeed(StreetActor a)
        {
            if(a.Person)return a.Style==7?1.08f:a.Style==6?1.18f:1.37f;
            if(a.Parking==ParkingPhase.Searching)return 4.1f;
            if(a.Parking!=ParkingPhase.None)return 1.7f;
            return a.Ambulance?11f:7.6f;
        }

        float BlockSeconds()
        {
            // Real-map and local commutes cover different distances per
            // timetable minute. Use a bounded average for ordinary flow.
            // Leave room for someone hurrying to a booked departure.
            float baseline=RealRegion.Active?2.3f:1.56f;
            float limit=baseline*1.1f;
            var visible=traffic.Street;
            float total=0,weight=0;
            for(int i=0;i<visible.Count;i++){
                ref var a=ref visible.Items[i];
                if(a.Speed<.004f || (a.Kind!=StreetKind.Driver && a.Kind!=StreetKind.Walker && a.Kind!=StreetKind.Bus))continue;
                float target=a.Kind==StreetKind.Bus?10f:TargetSpeed(a);
                float w=a.Person?1:.45f;
                total+=w*Clamp(target/a.Speed,baseline*.75f,baseline*1.1f);
                if(a.Person && a.Phase!=RidePhase.Boarding && a.Phase!=RidePhase.Alighting)
                    limit=Min(limit,Max(baseline*.8f,2.16f/a.Speed));
                weight+=w;
            }
            return Min(limit,(total+baseline*3)/(weight+3));
        }

        double PlaybackSeconds(float dt)
        {
            double normal=1440.0/dayMinutes;
            if(!StreetTime && !NearStreet){
                streetSeconds=0;
                return fastDays?86400:normal;
            }
            float target=StreetTime?FollowSeconds():BlockSeconds();
            // Brake promptly when a faster traveller enters the scene. Ease
            // back up more gradually so passing vehicles don't pulse the clock.
            if(streetSeconds<=0)streetSeconds=target;
            else streetSeconds=Lerp(streetSeconds,target,1-Exp(-dt*(streetSeconds>target?10:1.5f)));
            if(StreetTime)return streetSeconds;
            float zoom=SmoothStep(0,1,InverseLerp(StreetDistance,CityDistance,distance));
            return streetSeconds*System.Math.Pow(normal/streetSeconds,zoom);
        }
    }
}
