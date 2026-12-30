using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Haven
{
    internal sealed partial class ParisSeine
    {
        const string Station="F700000103";
        const string GaugeUrl="https://hubeau.eaufrance.fr/api/v2/hydrometrie/observations_tr?code_entite="+Station+
            "&size=36&grandeur_hydro=H,Q&sort=desc&fields=code_station,grandeur_hydro,resultat_obs,date_obs";
        internal readonly ParisFeed gauge=new("Hub’Eau");
        internal DateTimeOffset observedAt;
        internal double stage,discharge;

        internal static (DateTimeOffset at,double height,double flow) ReadGauge(string raw){
            using var json=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
            var series=XElement.Load(json).Element("data");
            // Require the same station and observation time for both measures.
            foreach(var h in series.Elements("item")){
                if((string)h.Element("code_station")!=Station||(string)h.Element("grandeur_hydro")!="H")continue;
                var iso=(string)h.Element("date_obs");
                if(!DateTimeOffset.TryParse(iso,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var at)||
                    !double.TryParse((string)h.Element("resultat_obs"),NumberStyles.Float,CultureInfo.InvariantCulture,out var mm))continue;
                foreach(var q in series.Elements("item")){
                    if((string)q.Element("code_station")!=Station||(string)q.Element("grandeur_hydro")!="Q"||
                        (string)q.Element("date_obs")!=iso)continue;
                    if(double.TryParse((string)q.Element("resultat_obs"),NumberStyles.Float,CultureInfo.InvariantCulture,out var litres)
                        &&mm>-10000&&mm<20000&&litres>=0&&litres<20000000)return (at,mm/1000,litres/1000);
                }
            }
            throw new InvalidDataException("Missing paired Seine observations");
        }
        internal void GaugeTick(double now,bool online){
            gauge.Poll(now);
            if(online&&gauge.Due(now))gauge.Begin(GaugeUrl,now,600,raw=>{
                var pair=ReadGauge(raw);
                return ()=>{
                    if(pair.at>observedAt&&pair.at.ToUnixTimeSeconds()<=now+60)
                        (observedAt,stage,discharge)=pair;
                };
            });
        }
        internal string GaugeText(double now){
            if(observedAt==default)return "Hub’Eau   ·   Austerlitz   ·   "+gauge.Status(now);
            if(now-observedAt.ToUnixTimeSeconds()>7200)return "Hub’Eau   ·   No recent Austerlitz reading";
            return $"Austerlitz   {ParisGeo.Local(observedAt):HH:mm}   ·   {stage:F2} m   ·   {discharge:F0} m³/s";
        }
    }
}
