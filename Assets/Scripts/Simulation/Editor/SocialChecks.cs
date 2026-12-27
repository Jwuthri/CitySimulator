using System;
using UnityEngine;

namespace Haven
{
    public static class SocialChecks
    {
        static void Check(bool condition,string message){
            if(!condition)throw new InvalidOperationException("Social check failed. "+message);
        }

        public static void Run(){
            const int n=16,first=7*n+5,work=first+1,second=first+2;
            var tiles=new Tile[n*n];
            for(int i=2;i<12;i++)tiles[n*8+i].kind=Kind.Road;
            tiles[first]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=1};
            tiles[second]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=2};
            tiles[work]=new Tile{kind=Kind.Shops,mapped=true,level=2};
            tiles[first+2*n].kind=Kind.Power;tiles[work+2*n].kind=Kind.Water;
            var people=new CitizenRecord[3];
            for(int i=0;i<3;i++)people[i]=new CitizenRecord{Id=i+2,Home=i==0?first:second,
                Work=i==2?-1:work,BirthDay=(i==2?-14:-31)*360,Health=92,Leisure=80};
            // A long-lived city can retain a few high IDs after shrinking.
            // Exercise both lookup paths and their invalidation on departure.
            const int child=10000004;
            people[2].Id=child;
            using var city=new CitySim(tiles,n,new CityState{Citizens=people});
            Check(city.TryCitizen(child,out var minor)&&minor.Home==second&&!city.TryCitizen(4,out _),"sparse ID");
            var original=city.Relation(2,3);
            Check(original.Days==1&&original.Other==3&&!original.Partner,"initial coworker contact");
            city.Refresh();
            Check(city.Relation(3,2).Score==original.Score,"refresh or reciprocity");
            Check(city.Conversation(2,3)&&!city.Conversation(3,2)&&!city.Conversation(3,3),"live credit guard");
            Check(city.Relation(3,2).Score>original.Score&&city.Relation(3,2).Days==1,"conversation bonus");
            var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var copy=new CitySim((Tile[])tiles.Clone(),n,save);
            Check(!copy.Conversation(2,3)&&copy.Relation(3,2).Score==city.Relation(3,2).Score,"reload conversation");
            Check(copy.TryCitizen(child,out minor)&&minor.Age==14,"sparse ID reload");
            for(int day=0;day<14;day++){
                city.Step();copy.Step();
                city.Conversation(2,child);
                Check(city.Relation(2,3).Score==copy.Relation(3,2).Score,"replay");
                Check(!city.Relation(child,2).Partner,"age limit");
            }
            Check(city.Relation(2,3).Partner&&city.Relation(3,2).Partner,"reciprocal partner");
            Check(city.TryCitizen(2,out var adult)&&adult.SocialMood>=4&&adult.MoodScore==adult.Happiness,"relationship mood");
            var ties=new SocialTie[4];
            Check(city.Relations(2,ties)==2&&ties[0].Partner&&ties[0].Other==3,"partner first");
            tiles[second]=default;
            city.Refresh();
            Check(city.Relations(2,ties)==0&&!city.TryCitizen(3,out _)&&!city.TryCitizen(child,out _),"departed contacts");
            Debug.Log("Social checks passed. Shared shifts, chat credit, reciprocal partners, age limits, mood, replay and moving away.");
        }
    }
}
