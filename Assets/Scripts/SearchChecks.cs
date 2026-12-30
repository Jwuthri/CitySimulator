#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Haven
{
    public static class SearchChecks
    {
        public static void Run()
        {
            void Check(bool ok,string message){
                if(!ok)throw new InvalidOperationException("City search failed "+message);
            }
            var c=new Citizen{Id=1,Age=32,Home=1,Work=2,School=-1,Park=-1,Employer=Kind.Industry,
                StartMinute=540,EndMinute=1020,ShiftStart=540};
            Check(new CityQuery("aya weiss").ExactName(c)&&new CityQuery("WEISS aya").Person(c),"full name");
            Check(new CityQuery("Weiss").Person(c)&&new CityQuery("Aya").Person(c),"first and last names");
            Check(new CityQuery("#1").Person(c)&&!new CityQuery("id 11").Person(c),"exact ID");
            var index=new PlaceIndex(System.IO.Path.Combine(Application.streamingAssetsPath,"Regions"));
            foreach(var (text,name) in new[]{("union square","Union Square"),("sf union square","Union Square"),
                ("Ferry Building","Ferry Building"),("building salesforce tower","Salesforce Tower"),
                ("Transamerica Pyramid","Transamerica Pyramid"),("city hall","San Francisco City Hall")}){
                var rows=index.Find(text,6,localOnly:true);
                Check(rows.Count>0&&rows[0].name==name&&rows.TrueForAll(p=>p.city.id==6),text);
            }
            Check(index.Find("Union Square",7,localOnly:true)[0].city.id==7,"New York namesake");
            Check(index.Find("lot 123",6,localOnly:true).Count==0,"lot filter");
            Check(index.Find("sf union square",5)[0].kind==7,"cross-city finder");
            // Shops read as shops and apartment buildings as homes.
            for(int seed=0;seed<200;seed++){
                string shop=BuildingNames.Title(new Tile{kind=Kind.Shops,level=2},seed),flats=BuildingNames.Title(new Tile{kind=Kind.Homes,design=2,level=3},seed);
                Check(shop==BuildingNames.Shop(seed)&&flats.EndsWith(" Apartments")&&BuildingNames.Sign(shop)?.Length<=20,"building names "+shop+" / "+flats);
            }
            Check(BuildingNames.Sign("Café de Flore")=="CAFE DE FLORE"&&BuildingNames.Sign("すし")==null,"sign letters");
            Check(RealRegion.Title(new MapFeature{shops=new[]{"Le Bain"}},new Tile{kind=Kind.Homes})=="Le Bain & Apartments"&&
                RealRegion.Title(null,new Tile{kind=Kind.Homes})=="Apartments","surveyed names");
            Check(new CityQuery("engineers at work").Present(c,10,new Tile[3],2,false),"shift");
            var tiles=new Tile[32];
            int lot=3;
            var store=new Tile{kind=Kind.Shops,design=1,level=1};
            while(!CityPlaces.DiningLot(lot,store))lot++;
            tiles[lot]=store;
            foreach(string alias in new[]{"macdonald","McDo","McDonald’s","macdo"}){
                var q=new CityQuery(alias);
                Check(q.SearchLots&&q.Lot(lot,Mayor.SearchTitle(lot,store),"Shops")&&!q.Lot(1,"House","Homes"),alias);
            }
            var query=new CityQuery("find me all the ingénieurs eating at macdo now");
            c.shopVisit=new Outing(lot,1080,20,4,true);
            Check(query.Person(c)&&!query.SearchLots,"combined filters");
            Check(!query.Present(c,1079/60f,tiles,lot,true),"approach");
            Check(query.Present(c,18,tiles,lot,false),"arrival");
            Check(!query.Present(c,1100/60f,tiles,lot,true),"departure");
            Check(!query.Present(c,10,tiles,c.Work,false),"at work");
            tiles[lot].design=2;
            Check(!query.Present(c,18,tiles,lot,false),"changed business");
            c.Id=2;
            Check(!query.Person(c),"wrong occupation");
            c.Id=1;
            var expression=SearchProvider.Decode("{\"choices\":[{\"message\":{\"content\":\"SEARCH: resident engineer age:0-34\"}}]}");
            var filtered=new CityQuery(expression);
            Check(filtered.Person(c)&&!filtered.SearchLots,"translated age");
            c.Age=35;
            Check(!filtered.Person(c),"age ceiling");
            Check(SearchProvider.Decode("{\"content\":[{\"text\":\"SEARCH: building macdo\"}]}")=="building macdo","Claude reply");
            foreach(string invalid in new[]{"NONE","SEARCH: resident age:40-20","SEARCH: one\nSEARCH: two","SEARCH: $(run)"}){
                try{SearchProvider.Parse(invalid);Check(false,"invalid expression");}catch(System.IO.InvalidDataException){}
            }
            foreach(SearchBackend backend in Enum.GetValues(typeof(SearchBackend))){
                if(backend>=SearchBackend.Codex)continue;
                using var req=SearchProvider.RequestFor(backend,"test","example","https://example.org/v1","system",new ChatTurn{role="user",content="question"});
                Check(req.RequestUri.AbsolutePath.EndsWith(backend==SearchBackend.Claude?"/messages":"/chat/completions"),"endpoint");
                Check(backend==SearchBackend.Claude?req.Headers.Contains("x-api-key"):req.Headers.Authorization.Parameter=="example","auth");
            }
            Debug.Log("City search checks passed");
        }
    }
}
#endif
