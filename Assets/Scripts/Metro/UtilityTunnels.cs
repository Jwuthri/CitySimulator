using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        // At most six editable lines. Rebuilt from validated tracks on load and edit.
        internal FixedList128Bytes<int3> UtilityTunnels;
        internal int LocalTunnels;
        // The network counters survive cached days. The last twelve slots
        // hold signed readings for the six editable lines, in station order.
        internal const int MeterStart=11,CounterCount=MeterStart+2*MetroNetwork.Editable;
        internal int2 TunnelFlow(int index){
            int slot=MeterStart+2*index;
            return new int2(counts[slot],counts[slot+1]);
        }
    }

    internal partial struct NetworkJob
    {
        internal FixedList128Bytes<int3> UtilityTunnels;

        // A signed transfer, limited by the donor's real surplus. Balance spare
        // capacity too, so an empty district can admit its first development.
        internal const int TunnelLimit=300;
        internal static int Transfer(int a,int b){
            int desired=(a-b)/2;
            return math.clamp(desired,-math.clamp(b,0,TunnelLimit),math.clamp(a,0,TunnelLimit));
        }

        // Process once, in line order, after metering and before assigning
        // rotating outages. Driving, walking and employment stay separate.
        void BalanceTunnels(){
            for(int i=CitySim.MeterStart;i<CitySim.CounterCount;i++)Counters[i]=0;
            for(int i=0;i<UtilityTunnels.Length;i++){
                var ends=UtilityTunnels[i];
                int a=Sites[ends.x].Group,b=Sites[ends.y].Group;
                if(a==0||b==0||a==b)continue;
                var left=Networks[a];var right=Networks[b];
                int power=Transfer(left.Generation-left.PowerLoad,right.Generation-right.PowerLoad);
                int water=Transfer(left.Supply-left.WaterLoad,right.Supply-right.WaterLoad);
                int slot=CitySim.MeterStart+2*ends.z;
                Counters[slot]=power;Counters[slot+1]=water;
                left.Generation-=power;right.Generation+=power;
                left.Supply-=water;right.Supply+=water;
                Networks[a]=left;Networks[b]=right;
            }
        }
    }

    public sealed partial class Mayor
    {
        bool serviceSheet;
        Edit MetroEdit(MetroLine line)=>new Edit{rail=railIndex,stops=(int[])line.stops.Clone(),
            elevated=line.elevated,trainService=line.service,mains=line.mains};

        void SetService(int mode,bool utilities){
            var line=metro.Lines[railIndex];
            if(!line.Active||line.operated||wallet.Insolvent||mode<0||mode>2||
                utilities&&!line.Tunnel&&!line.mains||line.service==mode&&line.mains==utilities)return;
            var before=MetroEdit(line);
            line.service=mode;line.mains=utilities;
            metro.Refresh();Record(before);ApplyEdit(before);
        }

        void TunnelSheet(float x,float y,MetroLine l){
            Txt(R(x,y,306,28),"Line profile   ·   "+l.Metres.ToString("N0")+" m",16,White,true);
            Fill(R(x,y+34,306,83),Recess,7);
            float ground=y+73;
            Fill(R(x+2,ground,302,42),Solid(0x21323c),4);
            Fill(R(x+30,ground,246,1),Muted);
            var track=l.track;
            Vector2 Point(float d)=>new Vector2(x+15+d/Max(.01f,track.Length)*276,ground-track.Profile.Height(d)*3.1f);
            var ink=MetroNetwork.Color(railIndex);
            if(Event.current.type==EventType.Repaint){
                var a=Point(0);
                for(int j=1;j<=80;j++){
                    var b=Point(track.Length*j/80);
                    DesignLine(a,b,3,ink);a=b;
                }
            }
            // Use the same phase and dwell curve as the visible local cars.
            if(Event.current.type==EventType.Repaint&&!l.operated){
                int fleet=l.Fleet;
                for(int k=0;k<fleet;k++){
                    var p=Point(track.Position(l.phase+k/(float)fleet,out int direction));
                    float top=p.y+(direction>0?-10:5);
                    Fill(R(p.x-6,top,12,5),ink,2);
                    Fill(R(p.x+(direction>0?2:-5),top+1,3,3),White,1);
                }
            }
            for(int j=0;j<l.stops.Length;j++){
                var p=Point(track.Station[j]);
                if(j==metroStation)Fill(R(p.x-7,p.y-7,14,14),ink,7);
                Fill(R(p.x-4,p.y-4,8,8),White,4);
                if(j==0||j==l.stops.Length-1)
                    Txt(R(p.x-14,ground-11,28,22),(j+1).ToString(),12,White,true,1);
                if(Action(R(p.x-7,p.y-7,14,14),"Visit station "+(j+1))){
                    metroStation=j;GoToLot(l.stops[j],119);
                }
            }
            Txt(R(x,y+122,306,22),"Rail level    +7 m above    /    8 m below",13,Muted);
            for(int j=0;j<3;j++){
                float top=y+151+j*35;
                string label=j==0?"Regular":j==1?"Economy":"Frequent";
                int fleet=l.Trains(j);
                if(LotTab(R(x,top,99,31),label,l.service==j)){SetService(j,l.mains);return;}
                Txt(R(x+106,top,200,31),$"{fleet} train{(fleet==1?"":"s")}   ·   {l.Interval(j)} min   ·   {Money(72*fleet)}/mo",13,Pearl,true,2);
            }
            int aGroup=tiles[l.stops[0]].group,bGroup=tiles[l.stops[^1]].group;
            Txt(R(x,y+262,306,24),"Power and water mains",16,White,true);
            var meter=sim.TunnelFlow(railIndex);
            string Reading(int amount)=>amount==0?"0":Abs(amount)+" to stop "+(amount>0?l.stops.Length:1);
            Txt(R(x,y+289,306,23),l.Linked?$"Power {Reading(meter.x)}   ·   Water {Reading(meter.y)}":
                "Share up to 300 of each between terminals.",13,l.Linked?White:Muted);
            string status=!l.Tunnel?"Requires an entirely underground line":
                aGroup==bGroup?l.Linked?"Shared grid   ·   Paying for idle mains":"Shared grid   ·   A lease adds no capacity":
                l.Linked?"Separate grids   ·   Limit 300 each":"Separate street grids";
            Txt(R(x,y+313,306,23),status,13,l.Tunnel&&aGroup!=bGroup?Mint:Gold,true);
            if(l.Tunnel||l.mains){
                if(Button(R(x,y+342,306,33),l.mains?l.Linked?"End contract   ·   "+Money(l.Contract)+"/mo":"Cancel suspended contract":
                    "Lease mains   ·   "+Money(l.Contract)+"/mo",l.Linked)){
                    SetService(l.service,!l.mains);return;
                }
            }
            Txt(R(x,y+384,306,25),"All line costs    "+Money(l.Cost)+" / month",15,Gold,true);
            if(Button(R(x,y+418,306,36),"Back to stations"))serviceSheet=false;
        }
    }
}
