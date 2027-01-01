using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    internal sealed class CollectionStudy {
        readonly CitySim sim;
        readonly int size;
        readonly bool outreach;
        internal readonly HashSet<int> groups=new(),affected=new();
        readonly HashSet<int> linked=new();
        internal readonly Dictionary<int,(int units,int street)> requests=new();
        readonly Dictionary<int,int> delivered=new();
        internal (int id,Tile yard,int street) candidate;
        internal int transferFrom=-1,secondTransfer=-1;
        internal readonly HashSet<int> reachable=new();
        internal int Served {get;private set;}
        internal CollectionStudy(CitySim city,int side,bool extended){
            sim=city;size=side;outreach=extended;
        }
        internal void Join(int street){
            int group=sim.VehicleGroup(street);
            if(group!=0)linked.Add(group);
        }
        int District(int road){
            if(road<0)return 0;
            int group=sim.VehicleGroup(road);
            return linked.Contains(group)?-1:group;
        }
        internal int Supply(int id)=>delivered.GetValueOrDefault(id);
        internal void Collect(bool first=false,bool full=false,bool protect=false){
            delivered.Clear();affected.Clear();reachable.Clear();Served=0;
            void Round(int id,Tile yard,int front){
                int district=District(front);
                if(district==0)return;
                if(id==transferFrom&&yard.jobs>0)yard.jobs--;
                if(id==secondTransfer&&yard.jobs>0)yard.jobs--;
                if(full)yard.jobs=Catalog.JobCapacity(yard);
                int left=Catalog.ReadyCapacity(yard);
                for(int pass=0;pass<(protect?2:1);pass++){
                    var ring=new ServiceRing(size,id,yard,outreach);
                    while(ring.Next(out int target)){
                        bool planned=requests.TryGetValue(target,out var q);
                        if(protect&&planned!=(pass==1))continue;
                        if(!planned){
                            ref var t=ref sim.Tiles[target];
                            if(!groups.Contains(t.group)||!Zoned(t.kind))continue;
                            affected.Add(target);
                            q=(Catalog.ServiceDemand(t,Kind.Waste),sim.Frontage(target));
                        }
                        if(q.units==0||District(q.street)!=district)continue;
                        if(planned)reachable.Add(target);
                        if(left==0)continue;
                        int prior=Supply(target),take=System.Math.Min(left,q.units-prior);
                        if(take<=0)continue;
                        delivered[target]=prior+take;left-=take;
                        if(planned)Served+=take;
                    }
                }
            }
            bool pending=candidate.yard.kind==Kind.Waste;
            for(int j=0;j<sim.BuildingCount||pending;){
                int id=j<sim.BuildingCount?sim.BuildingId(j):int.MaxValue;
                if(pending&&candidate.id<=id){
                    if(candidate.id==id)j++;
                    pending=false;
                    var t=candidate.yard;
                    if(first&&t.jobs<Catalog.JobCapacity(t))t.jobs++;
                    Round(candidate.id,t,candidate.street);
                }else{
                    j++;
                    ref var t=ref sim.Tiles[id];
                    if(t.kind==Kind.Waste&&groups.Contains(t.group))Round(id,t,sim.Frontage(id));
                }
            }
        }
    }
    public sealed partial class Mayor {
        void DrawCollection(float right,WorkOrder draftOrder=null){
            var o=draftOrder??orderQuote;
            if(Event.current.type!=EventType.Repaint||o.error!=null||o.wasteNeed==0)return;
            foreach(var item in o.marks){
                int id=item.Key;
                var point=Project(Pos(id%N,id/N));
                if(point.x<26||point.x>right-26||point.y<98||point.y>H-124)continue;
                var r=R(point.x-21,point.y+13,42,21);
                Fill(r,Ink,6);
                Txt(r,o.unreachable.Contains(id)?"Road":item.Value==0?"✓":item.Value.ToString("+#;-#"),12,item.Value<0?Rose:Mint,true,1);
            }
            if(paintingStage||returnBlockSite!=null)return;
            float y=H-(CityBarVisible?134:198);
            bool compare=o.reserved!=o.pickups;
            if(compare)y-=23;
            var card=R(16,y,340,compare?83:60);Fill(card,Ink,10);
            string hire=o.crewCount>0?$"+{o.crewCount} staff · {Signed(o.crewCost)}/mo":"Current crews";
            Txt(R(26,y+3,321,25),$"Waste   {o.pickups}/{o.wasteNeed}   ·   "+hire,13,White,true);
            Txt(R(26,y+28,321,23),"✓ served   − short   + gained   Road = out of reach",13,Pearl);
            if(compare)Txt(R(26,y+51,321,23),$"Serving existing doors first   {o.reserved}/{o.wasteNeed}",13,Gold);
        }
    }
}
