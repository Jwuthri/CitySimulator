using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Haven
{
    // Percent factors for one on-map appraisal. Both are zero outside the survey.
    internal struct ParisAdjustment
    {
        internal byte sale,lease;
    }

    public sealed partial class CitySim
    {
        internal ParisPrices ParisPricing;
        ParisPrices boundPrices;
        NativeArray<ParisAdjustment> priceBenchmarks;

        // Jobs own a read-only view. Only switch the native allocation between
        // censuses and release it alongside propertyQuotes in DisposeFinances.
        NativeArray<ParisAdjustment> PriceBenchmarks(){
            if(priceBenchmarks.IsCreated&&boundPrices==ParisPricing)return priceBenchmarks;
            if(priceBenchmarks.IsCreated)priceBenchmarks.Dispose();
            boundPrices=ParisPricing;
            priceBenchmarks=boundPrices==null?new NativeArray<ParisAdjustment>(0,Allocator.Persistent):
                new NativeArray<ParisAdjustment>(boundPrices.benchmarks,Allocator.Persistent);
            return priceBenchmarks;
        }

        internal bool PricesBound=>ParisPricing!=null&&boundPrices==ParisPricing&&
            priceBenchmarks.IsCreated&&priceBenchmarks.Length==Grid.Count;
    }

    internal sealed class ParisPrices : ParisLocalLayer
    {
#pragma warning disable 0649
        [Serializable] sealed class Area
        {
            public string name;
            public int id,tile,sales,price;
            public float reference,ceiling;
        }
        [Serializable] sealed class Survey
        {
            public int year,sales,price;
            public float reference;
            public Area[] areas;
            public int[] runs;
        }
#pragma warning restore 0649
        Survey survey;
        readonly List<Area> mapped=new();
        internal ParisAdjustment[] benchmarks;

        static ParisAdjustment[] Decode(Survey data){
            if(data?.year!=2025||data.areas?.Length!=80||data.runs==null||data.runs.Length%2!=0||
                data.price<5000||data.price>20000||!(data.reference>10&&data.reference<50))
                throw new InvalidDataException("Invalid Paris price survey");
            var table=new ParisAdjustment[81];
            int id=0,total=0;
            foreach(var a in data.areas){
                if(a==null||a.id!=++id||string.IsNullOrEmpty(a.name)||a.tile< -1||a.tile>=Grid.Count||
                    !(a.reference>10&&a.reference<a.ceiling&&a.ceiling<65)||a.sales<0||
                    (a.sales<20?a.price!=0:a.price<1500||a.price>40000))
                    throw new InvalidDataException("Invalid Paris housing area");
                total=checked(total+a.sales);
                // Keep half the observed relative spread and bound its influence.
                table[id]=new ParisAdjustment{
                    sale=a.price==0?(byte)100:(byte)Mathf.Clamp(Mathf.RoundToInt(50+50f*a.price/data.price),85,115),
                    lease=(byte)Mathf.Clamp(Mathf.RoundToInt(50+50*a.reference/data.reference),90,110)
                };
            }
            if(data.sales<1200||total!=data.sales)throw new InvalidDataException("Invalid Paris sales total");
            var factors=new ParisAdjustment[Grid.Count];
            int start=0,inside=0;
            for(int i=0;i<data.runs.Length;i+=2){
                int n=data.runs[i],key=data.runs[i+1];
                if(n<1||n>Grid.Count-start||(uint)key>80)throw new InvalidDataException("Invalid Paris price grid");
                for(int j=0;j<n;j++)factors[start++]=table[key];
                if(key!=0)inside+=n;
            }
            if(start!=Grid.Count||inside<Grid.Count*.85f)
                throw new InvalidDataException("Incomplete Paris price grid");
            return factors;
        }

        internal override void Load(string folder){
            var data=JsonUtility.FromJson<Survey>(File.ReadAllText(Path.Combine(folder,"ParisPrices.json")));
            benchmarks=Decode(data);
            survey=data;
            points.Clear();mapped.Clear();
            foreach(var a in survey.areas){
                if(a.tile<0)continue;
                mapped.Add(a);
                points.Add(Grid.Pos(a.tile%Grid.N,a.tile/Grid.N));
            }
            if(points.Count<50||city.Tiles.Length!=Grid.Count)throw new InvalidDataException("Invalid Paris price coverage");
            source="Paris Data · DGFiP / Etalab";
            edition=survey.year.ToString();
            status="Historical";
            action="Rent relief";
            effect="8% off asking rents at the next appraisal";
            daily=60;
            city.ParisPricing=this;
        }

        internal override void Tick(int minute,double utc,float temperature,float rain,bool online){}

        public override void Dispose(){
            if(city?.ParisPricing==this)city.ParisPricing=null;
        }

        internal override void Describe(int index){
            var a=mapped[index];
            var factors=benchmarks[a.tile];
            title=a.name;
            summary=$"Paris · {survey.sales:N0} sales · €{survey.price:N0}/m²";
            line1=$"2-room ref. €{a.reference:F1} · max €{a.ceiling:F1}/m²/mo";
            line2=a.price==0?$"{a.sales} sales · city baseline used":$"{a.sales} sales · median €{a.price:N0}/m²";
            line3=$"Sim · price {factors.sale}% · yield {factors.lease}%"+(policy?" · −8% rent":"");
        }

        internal override void Check(Action<bool,string> check){
            check(city.ParisPricing==this&&city.PricesBound&&points.Count==74&&survey.sales==9633,
                "Paris 2025 housing coverage and job binding");
            bool rejected=false;
            try{
                Decode(new Survey{year=survey.year,sales=survey.sales,price=survey.price,reference=survey.reference,
                    areas=survey.areas,runs=new[]{Grid.Count+1,1}});
            }catch(InvalidDataException){rejected=true;}
            check(rejected,"Malformed housing geography rejected");
            int rich=survey.areas[3].tile,poor=survey.areas[49].tile,thin=survey.areas[0].tile;
            var high=benchmarks[rich];var low=benchmarks[poor];
            check(high.sale==115&&low.sale<100&&low.lease<100&&benchmarks[thin].sale==100,"DVF spread and sparse fallback");
            var job=new HousingJob{Demand=50,Vacancy=9};
            var tile=new Tile{kind=Kind.Homes,level=2,value=60,connected=true,power=true,water=true};
            PropertyQuote Quote(ParisAdjustment factor,bool relief=false){
                PropertyQuote q=default;
                job.ParisRentRelief=relief;
                job.Appraise(123,tile,0,ref q,12,0,false,0,factor);
                return q;
            }
            var normal=Quote(default);var cheap=Quote(low);var dear=Quote(high);var aid=Quote(high,true);
            check(cheap.Price<normal.Price&&dear.Price>normal.Price&&cheap.Rent<normal.Rent&&dear.Rent>normal.Rent,
                "Paris benchmarks affect simulated home prices and rent");
            check(aid.Price==dear.Price&&Math.Abs(aid.Rent-dear.Rent*.92f)<=5&&Quote(default,true).Rent==normal.Rent,
                "Paris rent relief affects only surveyed asking rents");
            var restored=dear;
            job.Restored=true;
            job.Appraise(123,tile,0,ref restored,12,0,false,0,low);
            check(restored.Rent==dear.Rent&&restored.Price==dear.Price,"Saved Paris valuation retained");
            var tenant=new Household{Deposit=1000,Savings=5000,Income=4000};
            job.Renew(ref tenant,dear.Rent,aid.Rent);
            check(tenant.AgreedRent==aid.Rent&&tenant.MonthsLeft==12,"Paris asking rent reaches renewal");
        }
    }
}
