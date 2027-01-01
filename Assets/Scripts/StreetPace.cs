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

        // Use the same city clock at the same zoom in every scenario.
        // A passing commuter or an empty road must not change time for the whole city.
        const float StreetClock=1.25f;

        double PlaybackSeconds(float dt)
        {
            if(onFoot)return 1;
            bool districtTime=QuayActive&&!quayFull;
            double normal=districtTime?4800.0:1440.0/dayMinutes;
            if(!StreetTime && !NearStreet){
                streetSeconds=0;
                return fastDays?86400:normal;
            }
            float target=StreetTime?FollowSeconds():StreetClock;
            // Brake promptly when a faster traveller enters the scene. Ease
            // back up more gradually so passing vehicles don't pulse the clock.
            if(streetSeconds<=0)streetSeconds=target;
            else streetSeconds=Lerp(streetSeconds,target,1-Exp(-dt*(streetSeconds>target?10:1.5f)));
            if(StreetTime)return streetSeconds;
            float zoom=SmoothStep(0,1,InverseLerp(StreetDistance,districtTime?210:CityDistance,distance));
            return streetSeconds*System.Math.Pow(normal/streetSeconds,zoom);
        }
    }
}
