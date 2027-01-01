using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CityState
    {
        public SurfaceSeason pavement;
    }

    // Absolute simulation time, including midnight. Stored by value in save
    // snapshots. The weather viewer keeps its own clock and never writes a city.
    [Serializable]
    public struct SurfaceSeason
    {
        public double last;
        public float snow, water;
        public bool ready;

        // Exact integration of a shallow water film with a constant input and
        // exponential drainage, split at the instant the snow runs out.
        static float Drain(float start,float hours,float feed,float k){
            if(hours<=0)return start;
            return Clamp01(start+(feed/k-start)*(float)(1-Math.Exp(-k*hours)));
        }
        internal void Advance(double seconds,float rain,float cold,float wet,float sun){
            double elapsed=seconds-last;
            last=seconds;
            if(!ready||elapsed<0||elapsed>86400){
                ready=true;snow=cold*wet;water=(1-cold)*wet;return;
            }
            if(elapsed==0)return;
            float hours=(float)(elapsed/3600);
            float liquid=(1-cold)*rain;
            float gain=.74f*rain*cold;
            float thaw=(1-cold)*(.19f+.27f*sun)+.55f*liquid;
            float loss=.012f+thaw;
            float melting=loss>gain?Min(hours,snow/(loss-gain)):hours;
            snow=Clamp01(snow+(gain-loss)*hours);
            float k=.56f+.86f*sun;
            float feed=liquid*3.2f;
            water=Drain(water,melting,feed+1.8f*thaw,k);
            water=Drain(water,hours-melting,feed+1.8f*thaw*Min(1,gain/loss),k);
        }
    }

    public sealed partial class Mayor
    {
        SurfaceSeason viewerSurface;
        int previewWeather=-1;
        float SeasonalSurface(float rain,float freeze,float cloud,ref float wet,float spring,float summer){
            bool live=liveParis!=null;
            bool preview=live||skyMode!=0||seasonPreview!=0;
            ref var surface=ref (preview?ref viewerSurface:ref wallet.pavement);
            int mode=live?-2:skyMode+seasonPreview*8;
            double now=live?liveParis.data.ViewNow:wallet.Day*86400d+cityHours*3600;
            // Manual presets give immediate feedback even with a paused clock.
            // Clearing keeps the previous storm's pack for the thaw.
            if(preview&&mode!=previewWeather){
                bool fromRain=!live&&skyMode==4&&previewWeather==mode-1;
                bool fromSnow=!live&&skyMode==6&&previewWeather==mode-1;
                if(!fromRain&&!fromSnow)surface=default;
            }
            previewWeather=mode;
            float sun=(1-cloud)*Clamp01(1-Abs(localTime-13)/7);
            surface.Advance(now,rain,freeze,wet,sun);
            // A sheen forms first. Deep reflections build with runoff and
            // recede after precipitation. Respect measured live pavement.
            float film=live?wet*(1-freeze):rain*(1-freeze)*.32f;
            wet=Max(film,surface.water);
            Shader.SetGlobalVector("_Season",new Vector4(spring,summer,freeze,surface.snow));
            if(traffic!=null){traffic.Pack=surface.snow;traffic.Film=wet;}
            return surface.snow;
        }
    }
}
