using System;
using UnityEngine;

namespace Haven
{
    public static class OutingChecks
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Outing check failed. "+message);
        }

        static void Visit(Citizen person,Outing trip)
        {
            Check(trip.Walk>0&&trip.Lot!=person.Home&&trip.Depart>=480&&trip.Return<=1270,"Invalid outing");
            for(int minute=trip.Depart;minute<trip.Return;minute++){
                float hour=(minute+.25f)/60;
                Check(!person.Trip(hour,out _,out _,out _)&&!person.Working(minute),"Work or commute overlap");
                bool walking=person.OutingTrip(hour,out int from,out int to,out float progress);
                Check(person.CurrentOuting(hour).Lot==trip.Lot,"Missing outing");
                if(minute>=trip.Start&&minute<trip.End){
                    Check(!walking&&person.Destination(hour)==trip.Lot,"Wrong visit address");
                    Check(person.Activity(hour)==(trip.Shopping?"Shopping":"Relaxing at park"),"Activity");
                }else{
                    bool back=minute>=trip.End;
                    Check(walking&&progress>=0&&progress<=1&&from==(back?trip.Lot:person.Home)&&
                        to==(back?person.Home:trip.Lot)&&person.Destination(hour)==to,"Walking direction");
                }
            }
            Check(!person.CurrentOuting((trip.Return+.25f)/60).Valid,"Failed to return home");
        }

        public static void Run()
        {
            const int n=16,home=7*n+5,work=home+1,shop=home+2,park=home+3;
            var tiles=new Tile[n*n];
            for(int x=2;x<13;x++)tiles[n*8+x].kind=Kind.Road;
            var people=new CitizenRecord[24];
            for(int i=0;i<people.Length;i++)
                people[i]=new CitizenRecord{Home=home,Work=work,Id=i+1,BirthDay=-30*360,Health=90,Leisure=70};
            // Staff the mixed-use shop through the evening commute.
            people[0].Work=shop;
            people[0].Career=new Career{Field=Kind.Shops,Schedule=3};
            tiles[home]=new Tile{kind=Kind.Homes,level=4,mapped=true,people=people.Length};
            tiles[work]=new Tile{kind=Kind.Industry,level=5,mapped=true};
            tiles[shop]=new Tile{kind=Kind.Homes,level=4,design=4,mapped=true};
            tiles[park]=new Tile{kind=Kind.Park,mapped=true};
            tiles[home+2*n].kind=Kind.Power;
            tiles[work+2*n].kind=Kind.Water;
            using var sim=new CitySim(tiles,n,new CityState{Citizens=people});
            int shops=0,parks=0,both=0;
            for(int day=0;day<3;day++){
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                    var s=c.Shopping;var p=c.LeisureTrip;
                    if(s.Valid){Check(s.Lot==shop&&s.Shopping,"Mixed retail");Visit(c,s);shops++;}
                    if(p.Valid){Check(p.Lot==park&&!p.Shopping,"Park");Visit(c,p);parks++;}
                    if(s.Valid&&p.Valid){
                        Check(s.Return<=p.Depart||p.Return<=s.Depart,"Overlapping visits");
                        both++;
                    }
                }
                sim.Step();
            }
            Check(shops>0&&parks>0&&both>0,$"Expected shopping and leisure, got {shops} shopping, {parks} leisure, {both} both");
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
            using var replay=new CitySim((Tile[])sim.Tiles.Clone(),n,saved);
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                Check(replay.TryCitizen(c.Id,out var other)&&other.Shopping.Equals(c.Shopping)&&
                    other.LeisureTrip.Equals(c.LeisureTrip)&&c.Leisure==other.Leisure,"Save replay");
            }
            sim.Tiles[shop]=sim.Tiles[park]=default;
            sim.Refresh();
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++)
                Check(!c.Shopping.Valid&&!c.LeisureTrip.Valid,"Schedule survived demolition");
            Debug.Log($"Outing checks passed. {shops} shopping, {parks} recreation, {both} with both, reload and demolition.");
        }
    }
}
