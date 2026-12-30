using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace Haven
{
    // An optional observation of the final day's schedule, outside the replay plan.
    internal static class ResearchSearch
    {
        [Serializable] class Options {
            public string question="",backend="",model="",baseUrl="",build="";
            public int minute=0,limit=0;
        }
        [Serializable] internal class Hit {
            public string type,name,job,activity;
            public int id,age,lot;
            public bool traveling;
        }
        [Serializable] class Matches {
            public string query;
            public int total;
            public List<Hit> results=new List<Hit>();
            public void Add(int limit,Hit hit){
                total++;
                if(results.Count<limit)results.Add(hit);
            }
        }

        internal static void Export(CitySim sim,string file){
            var opt=JsonUtility.FromJson<Options>(File.ReadAllText(file));
            if(opt.build!=Application.buildGUID)throw new ArgumentException("Use the snapshot's original worker build");
            if(opt.minute<0||opt.minute>=1440||opt.limit<1||opt.limit>10000||string.IsNullOrWhiteSpace(opt.question))
                throw new ArgumentException("Invalid search options");
            var matches=new Matches{query=opt.question};
            if(opt.backend!="local"){
                if(!Enum.TryParse(opt.backend,out SearchBackend provider)||!Enum.IsDefined(typeof(SearchBackend),provider))
                    throw new ArgumentException("Unknown search provider");
                string model=string.IsNullOrEmpty(opt.model)?SearchProvider.Defaults[(int)provider]:opt.model;
                string key=Environment.GetEnvironmentVariable("CITYSIM_SESSION_KEY")??"";
                using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(60));
                matches.query=SearchProvider.Translate(provider,model,key,opt.baseUrl,opt.question,cancel.Token).GetAwaiter().GetResult();
            }
            var query=new CityQuery(matches.query);
            var tiles=sim.Tiles;
            float hour=(opt.minute+.01f)/60;
            if(query.SearchPeople){
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                    if(!query.Person(c))continue;
                    bool traveling=c.OutingTrip(hour,out _,out _,out _)||c.Trip(hour,out _,out _,out _);
                    int lot=c.Destination(hour);
                    if(!query.Present(c,hour,tiles,lot,traveling))continue;
                    if(matches.total>=opt.limit){matches.total++;continue;}
                    matches.Add(opt.limit,new Hit{type="resident",id=c.Id,name=c.Name,age=c.Age,job=c.Occupation,
                        lot=lot,traveling=traveling,activity=CityPlaces.Dining(c,hour,tiles)?"Eating at McDonald’s":c.Activity(hour)});
                }
            }
            if(query.SearchLots){
                for(int lot=0;lot<tiles.Length;lot++){
                    var t=tiles[lot];
                    if(t.kind<Kind.Homes||t.lotParent!=0||Grid.Zoned(t.kind)&&t.level==0)continue;
                    string title=Mayor.SearchTitle(lot,t);
                    if(query.Lot(lot,title,BuildingNames.Category(t)))
                        matches.Add(opt.limit,new Hit{type="building",name=title,lot=lot});
                }
            }
            File.WriteAllText(file+".out",JsonUtility.ToJson(matches));
        }
    }
}
