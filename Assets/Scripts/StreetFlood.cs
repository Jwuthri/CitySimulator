using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    [Serializable] internal struct FlowMeter
    {
        public bool recorded;
        public double first,inflow,outflow;
    }
    internal sealed partial class EarthField
    {
        internal readonly Dictionary<int,Vector4> vectors=new();
        readonly List<int> ordered=new(),reopen=new();
        internal readonly HashSet<int> closures=new();
        internal double initial;
        internal FlowMeter Meter=>new FlowMeter{recorded=true,first=initial,inflow=added,outflow=released};
        internal void RestoreMeter(FlowMeter m){
            if(m.recorded){initial=m.first;added=m.inflow;released=m.outflow;}
            UpdateRoads();
        }
        internal bool RoadBed(int id){
            ref var t=ref tiles[id];
            return !Bay.Protected(id)&&t.kind==Kind.Road&&t.land==Land.Plain&&!t.mapped&&!t.metroStop&&t.Median==0;
        }
        internal bool Wettable(int id)=>Open(id)||((uint)id<Count&&RoadBed(id));
        internal bool UpdateRoads(){
            bool change=false;reopen.Clear();
            foreach(int id in closures)if(!RoadBed(id)||Water(id)<=.09f||!PoolAt(id).closed)reopen.Add(id);
            foreach(int id in reopen){
                tiles[id].submergedRoad=false;closures.Remove(id);
                if(pools.TryGetValue(id,out var p)){p.closed=false;pools[id]=p;}
                change=true;
            }
            ordered.Clear();
            foreach(var p in pools.Values)
                if(RoadBed(p.id)&&(p.depth>=.28f||p.closed&&p.depth>.09f))ordered.Add(p.id);
            foreach(int id in ordered){
                var p=pools[id];p.closed=true;pools[id]=p;
                if(closures.Add(id)||!tiles[id].submergedRoad)change=true;
                tiles[id].submergedRoad=true;
            }
            return change;
        }
    }
    public sealed partial class Mayor
    {
        bool waterOverlay=true,timedStorm;
        void SyncFlood(bool force=false){
            if(!earth.UpdateRoads()&&!force)return;
            PrepareParks();
            buses.Refresh();routeId=-1;InvalidateDailyRoutes();sim.Refresh();traffic.Refresh();RefreshMap();
            if(!force)Notify(earth.closures.Count>0?"Flooded streets   ·   Routes recalculated":"Flooded roads reopened");
        }
        void WaterGauge(){
            if(waterOverlay&&Event.current.type==EventType.Repaint){
                foreach(var p in earth.pools.Values){
                    if(p.depth<.008f)continue;
                    var at=Pos(p.id%N,p.id/N)+Vector3.up*(earth.Bed(p.id)+p.depth+.2f);
                    if(cam.WorldToScreenPoint(at).z<=0)continue;
                    var c=Project(at);
                    if(c.x<0||c.x>W||c.y<55||c.y>BarTop)continue;
                    float r=Clamp((Project(at+Vector3.right*6)-c).magnitude,3,38);
                    var tint=p.closed?Rose:p.depth>=.28f?Gold:Mint;
                    // Opposite outflows must both be visible at a spring.
                    if(earth.vectors.TryGetValue(p.id,out var v)&&r>12)for(int k=0;k<4;k++){
                        if(v[k]<.0001f)continue;
                        var dir=GardenPlan.Dir((2-k)&3);
                        var axis=(Project(at+dir)-c).normalized;
                        var tip=c+axis*r*1.23f;var side=new Vector2(axis.y,-axis.x)*5;
                        DesignLine(tip-axis*Min(22,r*.65f),tip,2.5f,tint);
                        DesignLine(tip,tip-axis*8+side,2.5f,tint);DesignLine(tip,tip-axis*8-side,2.5f,tint);
                    }
                    if(!p.closed&&r<22||p.flow!=0&&!p.closed)continue;
                    var rect=R(c.x-29,c.y+r*.55f,58,21);
                    Fill(rect,Ink,6);Txt(rect,p.closed?"Closed":RoundToInt(p.depth*100)+" cm",12,tint,true,1);
                }
            }
            float x=W-354,y=100;
            LotCard(R(x,y,332,288));x+=16;
            Txt(R(x,y+9,200,33),"Surface water",18,White,true);
            if(LotTab(R(x+194,y+10,105,31),"Flow arrows",waterOverlay))waterOverlay=!waterOverlay;
            void Row(int top,string label,double value){
                Txt(R(x,y+top,136,23),label,14,Pearl);
                Txt(R(x+132,y+top,166,23),value.ToString("N1")+" m³",14,White,true,2);
            }
            Row(52,"Inflow",earth.added*256);Row(77,"Released",earth.released*256);Row(102,"Stored",earth.volume);
            Txt(R(x,y+132,300,23),earth.closures.Count+(earth.closures.Count==1?" road tile":" road tiles")+" closed   ·   28 cm threshold",14,earth.closures.Count>0?Rose:Mint,true);
            Txt(R(x,y+157,300,23),"Access returns at 9 cm. Arrows show outflow.",13,Muted);
            Txt(R(x,y+193,304,22),"SPRING DURATION",12,Muted,true);
            if(LotTab(R(x,y+224,146,37),"Continuous",!timedStorm)){timedStorm=false;earthTool=EarthTool.Spring;}
            if(LotTab(R(x+152,y+224,146,37),"60-step storm",timedStorm)){timedStorm=true;earthTool=EarthTool.Spring;}
        }
    }
}
