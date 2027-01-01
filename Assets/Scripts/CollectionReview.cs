using System;
using System.Collections.Generic;
using UnityEngine;
namespace Haven {
    internal enum PickupLimit { NoYard,Access,Range,Closed,Storage,Crew,Capacity,Backlog,Covered }
    public sealed partial class CitySim {
        // Keep the most actionable reason among all depots serving this door.
        internal PickupLimit PickupAt(int id,out int source){
            var t=Tiles[id];source=-1;
            var best=PickupLimit.NoYard;
            for(int j=0;j<BuildingCount;j++){
                int at=BuildingId(j);var yard=Tiles[at];
                if(yard.kind!=Kind.Waste)continue;
                int dx=2*(id%size-at%size+yard.west)-yard.Width+1;
                int dz=2*(id/size-at/size+yard.south)-yard.Depth+1;
                var why=yard.group!=t.group||!ServiceRoute(at,id)?PickupLimit.Access:
                    !Catalog.InRange(dx,dz,Catalog.Reach(yard,State.Outreach))?PickupLimit.Range:
                    yard.build>0||!yard.power||!yard.water||!yard.connected||Catalog.Funding(yard)==0?PickupLimit.Closed:
                    Catalog.Landfill(yard)&&yard.refuse>=Catalog.Storage(yard)?PickupLimit.Storage:
                    yard.jobs==0?PickupLimit.Crew:PickupLimit.Capacity;
                if(why>best){best=why;source=at;}
            }
            if(t.coverage.x>=Catalog.ServiceDemand(t,Kind.Waste))
                return t.refuse>0?PickupLimit.Backlog:PickupLimit.Covered;
            return best;
        }
    }
    public sealed partial class Mayor {
        static string PickupLabel(PickupLimit reason)=>reason switch{
            PickupLimit.NoYard=>"No yard",PickupLimit.Access=>"↔ Truck access",PickupLimit.Range=>"◎ Outside reach",
            PickupLimit.Crew=>"+ No crew",PickupLimit.Closed=>"Yard offline",PickupLimit.Storage=>"Storage full",
            PickupLimit.Capacity=>"! Round full",PickupLimit.Backlog=>"… Old waste",_=>"Covered"
        };
        (string,string) PickupAdvice(int id,int amount){
            if(id<0||midnightPending)return ("Waste waiting at nearby addresses","Select a door to compare collection options.");
            var why=sim.PickupAt(id,out _);
            string action=why switch{
                PickupLimit.NoYard=>"Place a yard on this road network.",
                PickupLimit.Range=>"Try a closer yard, expansion or outreach.",
                PickupLimit.Access=>"Connect a two-way truck route.",
                PickupLimit.Closed=>"Check construction, funding and utilities.",
                PickupLimit.Storage=>"Divert loads to another yard.",
                PickupLimit.Crew=>"Hire or transfer a worker before expanding.",
                PickupLimit.Capacity=>"Compare another worker or a second site.",
                PickupLimit.Backlog=>"Today's load is covered. Allow spare rounds.",
                _=>"This address is covered."
            };
            return ($"{PickupLabel(why)}  ·  {Shortfall(tiles[id],Kind.Waste)} missed  ·  {tiles[id].refuse:N0} waiting",action);
        }
        void ExpandWastePin(ProblemPin pin){
            int n=Grid.N;
            var ids=new HashSet<int>();
            foreach(var e in pin.members)if(e.issue==BuildingIssue.Waste)ids.Add(e.lot);
            foreach(int lot in ids){
                int x0=lot%n/6*6,y0=lot/n/6*6;
                for(int y=y0;y<Math.Min(y0+6,n);y++)for(int x=x0;x<Math.Min(x0+6,n);x++){
                    int id=y*n+x;var t=tiles[id];
                    if(!Grid.Zoned(t.kind)||t.level==0||t.build!=0||t.lotParent!=0||ids.Contains(id))continue;
                    int gap=Math.Max(t.refuse,Shortfall(t,Kind.Waste));
                    if(gap>0)pin.members.Add((id,BuildingIssue.Waste,gap));
                }
            }
        }
    }
}
