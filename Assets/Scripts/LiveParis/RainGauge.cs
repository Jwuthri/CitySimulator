using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace Haven
{
    // A completed station accumulation, in mm. End is UTC, independent
    // of both the accelerated city clock and the Live Cities history cursor.
    internal sealed class RainGauge : IDisposable
    {
        internal readonly struct Reading {
            internal readonly long end;
            internal readonly float mm;
            internal Reading(long end,float mm){this.end=end;this.mm=mm;}
        }
        internal readonly ParisFeed feed=new("Rain gauge");
        readonly int city;
        internal readonly string station;
        internal readonly int minutes;
        internal Reading latest;
        long consumed;
        double remaining;
        internal bool automatic;
        internal bool Fresh{get;private set;}
        internal float Rate=>Fresh?latest.mm*60/minutes:0;
        internal bool Supplying=>Fresh&&(latest.end>consumed||remaining>0);
        internal string Status=>!Fresh?station+" · "+(latest.end>0?"stale reading":feed.issue??(feed.Busy?"connecting":"waiting for rain data")):
            $"{station}  ·  {latest.mm:0.###} mm / {minutes} min  ·  {DateTimeOffset.FromUnixTimeSeconds(latest.end):HH:mm} UTC";
        internal static RainGauge For(int id)=>id switch{
            5=>new(id,"Orly · DWD",60),6=>new(id,"SFO · IEM",60),7=>new(id,"Central Park · IEM",60),
            8=>new(id,"Heathrow · DWD",60),9=>new(id,"Tokyo · JMA",10),
            10=>new(id,"Fabra · Meteocat",30),12=>new(id,"Schiphol · DWD",60),_=>null
        };
        RainGauge(int id,string name,int period){city=id;station=name;minutes=period;}
        string Code=>city switch{5=>"07149",8=>"03772",12=>"06240",6=>"SFO",7=>"NYC",_=>null};
        string Url(long now){
            if(city==9){
                // AMeDAS point files start every three hours, in Japan time.
                var local=DateTimeOffset.FromUnixTimeSeconds(now-900).ToOffset(TimeSpan.FromHours(9));
                string block=local.AddHours(-local.Hour%3).ToString("yyyyMMdd_HH",CultureInfo.InvariantCulture);
                return $"https://www.jma.go.jp/bosai/amedas/data/point/44132/{block}.json";
            }
            if(city==10)return "https://analisi.transparenciacatalunya.cat/resource/nzvn-apee.json?codi_estacio=D5&codi_variable=35&$order=data_lectura%20DESC&$limit=6";
            if(city is 6 or 7)return $"https://mesonet.agron.iastate.edu/cgi-bin/request/asos.py?station={Code}&network={(city==6?"CA":"NY")}_ASOS&data=p01i&hours=6&tz=Etc/UTC&format=onlycomma&report_type=3&trace=T&missing=M";
            return $"https://opendata.dwd.de/weather/weather_reports/poi/{Code}-BEOB.csv";
        }
        [Serializable] sealed class Xema {public Row[] rows;}
        [Serializable] sealed class Row {public string codi_estacio,codi_variable,data_lectura,valor_lectura,codi_base,codi_estat;}
        internal Reading Parse(string raw,long now){
            Reading result=default;
            void Add(string stamp,string format,string value,int offset=0,float factor=1){
                if(!DateTimeOffset.TryParseExact(stamp,format,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var t)||
                   !float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out float depth))return;
                long end=t.ToUnixTimeSeconds()+offset;
                depth*=factor;
                if(end<=now&&end>result.end&&depth>=0&&depth<=250)result=new Reading(end,depth);
            }
            if(city==9){
                using var reader=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
                foreach(var row in XElement.Load(reader).Elements()){
                    // Numeric object keys are represented as the "item"
                    // attribute. The second array element is the quality flag.
                    var stamp=(string)row.Attribute("item")??row.Name.LocalName;
                    var values=row.Element("precipitation10m")?.Elements("item").ToArray();
                    if(values?.Length==2&&values[1].Value=="0")
                        Add(stamp,"yyyyMMddHHmmss",values[0].Value,-9*3600);
                }
            }else if(city==10){
                var table=JsonUtility.FromJson<Xema>("{\"rows\":"+raw+"}");
                foreach(var row in table.rows)
                    if(row.codi_estacio=="D5"&&row.codi_variable=="35"&&row.codi_base=="SH"&&
                       (string.IsNullOrEmpty(row.codi_estat)||row.codi_estat=="V"))
                        Add(row.data_lectura,"yyyy-MM-dd'T'HH:mm:ss.FFF",row.valor_lectura,1800);
            }else if(city is 6 or 7){
                using var reader=new StringReader(raw);
                if(reader.ReadLine()!="station,valid,p01i")throw new InvalidDataException("Expected ASOS p01i");
                while(reader.ReadLine() is string line){
                    var cells=line.Split(',');
                    if(cells.Length==3&&cells[0]==Code)
                        Add(cells[1],"yyyy-MM-dd HH:mm",cells[2]=="T"?"0":cells[2],0,25.4f);
                }
            }else{
                using var reader=new StringReader(raw);
                int k=Array.IndexOf(reader.ReadLine()?.Split(';')??Array.Empty<string>(),"precipitation_amount_last_hour");
                var units=reader.ReadLine()?.Split(';');
                if(k<2||units==null||units.Length<=k||units[0]!=Code||units[k]!="mm")
                    throw new InvalidDataException("Expected DWD hourly precipitation in mm");
                reader.ReadLine();
                while(reader.ReadLine() is string line){
                    var cells=line.Split(';');
                    if(cells.Length>k)Add(cells[0]+" "+cells[1],"dd.MM.yy HH:mm",cells[k].Replace(',','.'));
                }
            }
            if(result.end==0)throw new InvalidDataException("No completed station observation");
            return result;
        }
        internal void Tick(long now,bool online){
            feed.Poll(now);
            long age=now-latest.end;
            Fresh=latest.end>0&&age>=0&&age<=(city==5?4*3600:minutes==60?7200:minutes==30?5400:1800);
            if(online&&feed.Due(now)){
                feed.Begin(Url(now),now,city==9?300:600,raw=>{
                    var value=Parse(raw,now);
                    return ()=>{if(value.end>latest.end)latest=value;};
                });
            }
        }
        // Spend each observation once, even at fast speed, after a reload,
        // or when the provider returns the same record on several polls.
        internal double Take(double elapsed,bool snow){
            if(!Fresh||latest.end<consumed)return 0;
            if(latest.end>consumed){
                consumed=latest.end;
                remaining=snow?0:minutes*60;
            }
            double used=Math.Min(elapsed,remaining);
            remaining-=used;
            return snow?0:used;
        }
        internal void Save(RainState state){
            state.observed=latest.end;state.amount=latest.mm;
            state.consumed=consumed;state.remaining=remaining;
        }
        internal void Restore(RainState state,long now){
            if(state.observed<=0||state.observed>now||!(state.amount>=0&&state.amount<=250)||
               state.consumed<0||state.consumed>state.observed||!(state.remaining>=0&&state.remaining<=minutes*60))return;
            latest=new Reading(state.observed,state.amount);consumed=state.consumed;remaining=state.remaining;
            Tick(now,false);
        }
        public void Dispose()=>feed.Dispose();
    }
}
