using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable] internal sealed class ParkDay
    {
        public int day,seated,repeats;
        public int[] guests;
    }
    [Serializable] internal sealed class ParkUse
    {
        public int id,opened;
        public ParkDay[] week=new ParkDay[7];
        internal void Record(int day,List<int> guests,int seated){
            var seen=new HashSet<int>();
            foreach(var d in week)if(d!=null&&day-d.day<7&&d.day<day)seen.UnionWith(d.guests);
            week[day%7]=new ParkDay{day=day,seated=seated,guests=guests.ToArray(),repeats=guests.FindAll(seen.Contains).Count};
        }
        internal void Count(int day,out int visits,out int repeats,out int seated){
            visits=repeats=seated=0;
            foreach(var d in week)if(d!=null&&day-d.day<7){
                visits+=d.guests.Length;repeats+=d.repeats;seated+=d.seated;
            }
        }
    }
    public sealed partial class Transit
    {
        internal void LogVisitors(ParkUse log,int day){
            var guests=new List<int>();
            int seated=0;
            foreach(var v in parkVisits)if(v.actor.VisitLot==log.id){
                guests.Add(v.actor.Id);if(v.seat)seated++;
            }
            log.Record(day,guests,seated);
        }
    }
    public sealed partial class CitySim
    {
        internal void RateGarden(int id,int benefit,bool shut){
            Tiles[id].gardenShut=shut;Tiles[id].gardenScore=(byte)benefit;
            map[id]=Tiles[id];
        }
    }
    public sealed partial class Mayor
    {
        int gardenMode;
        Rect GardenControls=>R(W-325,66,305,213);
        void FlagGarden(int cell){
            if(garden.Item(cell)==GardenPlan.Outside)return;
            if(gardenMode==2&&garden.Item(cell)!=GardenPlan.Gate){gardenNote="Select an entrance to change access";return;}
            GardenStep();garden.flags[cell]^=(byte)gardenMode;gardenNote=null;garden.Analyse();RepaintGarden();
        }
        void RerollGarden(){
            GardenStep();garden.seed++;gardenNote=null;
            for(int i=0;i<garden.cells.Length;i++){
                int k=garden.Item(i);
                if(garden.Locked(i)||GardenPlan.Paved(k)||k==GardenPlan.Pond||k==GardenPlan.Outside||k>=GardenPlan.Berm)continue;
                uint n=Geo.Hash(unchecked((uint)(garden.address+i*39317+garden.seed*853037)));
                int edge=-1;
                for(int d=0;d<4;d++)if(GardenPlan.Paved(garden.Item(garden.Next(i,d)))){edge=d;break;}
                int pick=n%10<3?GardenPlan.Tree:n%10<5&&edge>=0?GardenPlan.First+(int)(n%3):n%10<7?25+(int)(n%8):0;
                garden.cells[i]=(byte)(pick+(GardenPlan.Seating(pick)&&edge%2==1?128:0));
                garden.reversed[i]=(byte)(GardenPlan.Seating(pick)&&edge>=2?1:0);
            }
            garden.Analyse();RepaintGarden();
        }
        void GardenAccessPanel(){
            int locks=0,closed=0;
            for(int i=0;i<garden.cells.Length;i++){
                if(garden.Locked(i))locks++;if(garden.Closed(i))closed++;
                if(!garden.Locked(i)&&garden.Item(i)!=GardenPlan.Gate)continue;
                var p=Project(garden.Center+garden.Local(i)+Vector3.up*.75f);
                Fill(R(p.x-6,p.y-6,12,12),garden.Locked(i)?Gold:garden.Closed(i)?Rose:Mint,6);
            }
            var box=GardenControls;float x=box.x+16,y=box.y+13;Card(box);
            Txt(R(x,y,273,24),"Access & layout",17,White,true);
            for(int j=0;j<3;j++)if(LotTab(R(x+j*92,y+33,87,32),j==0?"Paint":j==1?"Lock":"Gate",gardenMode==j)){
                gardenMode=j;gardenNote=null;
            }
            Txt(R(x,y+71,273,22),gardenMode==1?"Click to pin or release an item":gardenMode==2?"Click a gate to open or close it":locks+" pinned   ·   "+closed+" of "+garden.gates+" gates closed",14,Pearl);
            if(Button(R(x,y+103,273,34),garden.privateGate?"Private garden   ·   Make public":"Public garden   ·   Make private")){
                GardenStep();garden.privateGate=!garden.privateGate;garden.Analyse();RepaintGarden();
            }
            if(Button(R(x,y+149,273,34),"Reroll unlocked items    ·    "+garden.seed))RerollGarden();
        }
        void GateMarkers(){
            var plans=Gardens.For(tiles).Capture(tiles);if(plans==null)return;
            foreach(var p in plans)for(int i=0;i<p.cells.Length;i++)if(p.Item(i)==GardenPlan.Gate){
                var w=p.Center+p.Local(i);if(cam.WorldToScreenPoint(w).z<0)continue;
                var q=Project(w);Fill(R(q.x-7,q.y-7,14,14),Ink,7);Fill(R(q.x-5,q.y-5,10,10),p.Closed(i)?Rose:Mint,5);
            }
        }
        readonly Dictionary<int,ParkUse> parkHistory=new();
        void LoadParks(ParkUse[] saved){
            parkHistory.Clear();
            if(saved!=null)foreach(var p in saved)
                if(p?.week?.Length==7&&(uint)p.id<Count&&tiles[p.id].garden!=0)parkHistory[p.id]=p;
            PrepareParks();
        }
        ParkUse[] SaveParks(){
            var list=new List<ParkUse>();
            foreach(var p in parkHistory.Values)if(tiles[p.id].garden!=0)
                list.Add(new ParkUse{id=p.id,opened=p.opened,week=(ParkDay[])p.week.Clone()});
            return list.ToArray();
        }
        int Accessible(GardenPlan p){
            int total=0;
            for(int i=0;i<p.cells.Length;i++)if(p.Item(i)==GardenPlan.Gate&&!p.Closed(i)){
                int road=p.Road(i);
                if(road>=0&&tiles[road].kind==Kind.Road&&!tiles[road].submergedRoad){total++;continue;}
                var q=Promenade.Snap(p.Center+p.Local(i));
                foreach(var path in Ways.lines)if(path.open&&Array.IndexOf(path.points,q)>=0&&
                    (tiles[Promenade.Owner(path.points[0])].kind==Kind.Road||tiles[Promenade.Owner(path.points[^1])].kind==Kind.Road)){
                    total++;break;
                }
            }
            return total;
        }
        int Households(GardenPlan p){
            int group=tiles[p.address].group,homes=0;
            if(group==0||tiles[p.address].gardenShut)return 0;
            var design=tiles[p.address];design.gardenScore=(byte)p.score;
            for(int n=0;n<sim.BuildingCount;n++){
                int id=sim.BuildingId(n);ref var t=ref tiles[id];
                if(t.kind==Kind.Homes&&t.people>0&&t.group==group&&Journey.ServiceDistance(id,p.address,design,N,false)!=int.MaxValue)homes++;
            }
            return homes;
        }
        static readonly string[] Seasons={"Winter","Spring","Summer","Autumn"};
        int Season=>(wallet.Day/90)%4;
        void PrepareParks(bool newDay=false){
            if(Ways.lines.Length!=0){Ways.Refresh(tiles);if(!newDay)view.Paths(Ways);}
            if(parkHistory.Count>0&&!newDay){
                var removed=new List<int>();
                foreach(int id in parkHistory.Keys)if(tiles[id].garden==0)removed.Add(id);
                foreach(int id in removed)parkHistory.Remove(id);
            }
            var plans=Gardens.For(tiles).Capture(tiles);if(plans==null)return;
            foreach(var p in plans){
                int id=p.address;
                if(tiles[id].build>0)continue;
                if(!parkHistory.TryGetValue(id,out var log))parkHistory[id]=log=new ParkUse{id=id,opened=wallet.Day};
                if(newDay&&wallet.Day>log.opened)traffic.LogVisitors(log,wallet.Day);
                bool blocked=Accessible(p)==0;
                log.Count(wallet.Day,out int visits,out int repeat,out int seats);
                int age=Clamp(wallet.Day-log.opened,0,7);
                float audience=blocked?0:Clamp01(Households(p)/12f);
                float demand=Clamp01(visits/(float)Max(1,age*3));
                float use=visits==0?0:(repeat+seats)*.5f/visits;
                float season=Season==0?.85f:Season==2?1.08f:1;
                float measured=p.score*(.45f+season*(.24f*audience+.25f*demand+.18f*use));
                sim.RateGarden(id,RoundToInt(Clamp(Lerp(p.score,measured,age/7f),0,100)),blocked);
            }
        }
        void GardenReport(float x,float y,GardenPlan p){
            int gates=Accessible(p),noise=0;
            int id=p.address;
            for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++){
                int u=id%N+dx,v=id/N+dz;if(!Inside(u,v))continue;
                var t=tiles[Index(u,v)];
                noise+=t.kind==Kind.Road?3:t.kind==Kind.Industry?8:0;
            }
            var box=R(22,110,328,238);y=box.y;LotCard(box);
            float left=box.x+15;
            Txt(R(left,y+14,295,24),"Park use    /    Last 7 days",17,White,true);
            if(!parkHistory.TryGetValue(id,out var log))return;
            log.Count(wallet.Day,out int visits,out int repeat,out int seated);
            Txt(R(left,y+49,301,24),visits+" visits    ·    "+repeat+" returns    ·    "+seated+" seated",14,Pearl);
            Txt(R(left,y+80,300,24),Households(p)+" occupied homes in reach",15,Mint,true);
            Txt(R(left,y+110,302,24),Seasons[Season]+"    ·    Shade "+Min(100,100*p.trees/Max(1,p.active))+"%    ·    Noise "+Min(100,noise)+"/100",14,Muted);
            string access=p.privateGate?"Private garden":gates==0?"Blocked   ·   No open route to a street":gates+" of "+p.gates+" entrances linked to streets";
            Txt(R(left,y+143,301,24),access,14,gates==0?Rose:Pearl,true);
            Txt(R(left,y+178,300,35),wallet.Day-log.opened<7?"Benefit settles over the first week.":"Use and access adjust the service radius.",13,Muted);
        }
    }
}
