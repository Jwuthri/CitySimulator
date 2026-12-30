using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven {
    [Serializable] public sealed class ResponseRecord {
        public int resident,clinic,home,call,dispatch,arrival,unit,stop,door;
        public float metres;
        public Vector3[] approach,walk;
    }
    public sealed partial class CityState {
        public ResponseRecord[] responses;
    }
    public sealed partial class CitySim {
        internal void Dispatched(List<Citizen> pending){
            pending.Clear();
            for(int i=0;i<living;i++){
                var v=residents[i].Visit;
                if(v.Emergency&&v.Unit>0&&v.Dispatch<Visit.Pending)pending.Add(residents[i]);
            }
            pending.Sort((a,b)=>b.Visit.Dispatch.CompareTo(a.Visit.Dispatch));
        }
    }
    public sealed partial class Mayor {
        readonly List<Citizen> pendingCalls=new();
        CitySim dispatchCity;
        int dispatchRevision=-1,historyIndex;
        const int ResponseLimit=32;
        readonly Citizen[] dispatchedCalls=new Citizen[ResponseLimit];
        void RecordResponses(){
            if(RealRegion.Active)return;
            if(dispatchCity!=sim||dispatchRevision!=sim.Revision){
                sim.Dispatched(pendingCalls);
                dispatchCity=sim;dispatchRevision=sim.Revision;
            }
            // After a clock jump hundreds of calls can be due at once. Keep
            // the same dispatch order and duplicate window, but only route
            // the calls which can survive in the 32-entry journal.
            int added=0,day=wallet.Day*1440;
            var previous=wallet.responses??Array.Empty<ResponseRecord>();
            while(pendingCalls.Count>0){
                var c=pendingCalls[^1];var v=c.Visit;
                if(v.Dispatch>localTime*60)break;
                pendingCalls.RemoveAt(pendingCalls.Count-1);
                bool seen=false;
                for(int j=0;j<Math.Min(added,ResponseLimit);j++){
                    ref var e=ref dispatchedCalls[(added-1-j)%ResponseLimit];
                    if(e.Id==c.Id&&e.Visit.Call==v.Call){seen=true;break;}
                }
                for(int j=0;j<Math.Min(previous.Length,ResponseLimit-added);j++)
                    if(previous[j].resident==c.Id&&previous[j].call==day+v.Call){seen=true;break;}
                if(seen||sim.LoadingPoint(sim.Frontage(c.Home),out _)<0)continue;
                dispatchedCalls[added++%ResponseLimit]=c;
            }
            if(added==0)return;
            int fresh=Math.Min(added,ResponseLimit);
            var next=new ResponseRecord[Math.Min(ResponseLimit,previous.Length+fresh)];
            Array.Copy(previous,0,next,fresh,next.Length-fresh);
            for(int j=fresh-1;j>=0;j--){
                var c=dispatchedCalls[(added-1-j)%ResponseLimit];var v=c.Visit;
                int front=sim.Frontage(c.Home),stop=sim.LoadingPoint(front,out _);
                var record=next[j]=new ResponseRecord{resident=c.Id,clinic=c.ClinicLot,home=c.Home,call=day+v.Call,
                    dispatch=day+v.Dispatch,arrival=day+v.Arrival,unit=v.Unit,stop=stop,
                    door=tiles[c.Home].blockForm==4?(SecondDoor(c)?2:1):0};
                var path=new List<Vector3>();
                if(RoadLeg(path,sim.Frontage(c.ClinicLot),stop,true))record.approach=path.ToArray();
                path.Clear();
                if(AppendWalk(path,-1,c.Home,stop,front,Curves.Center(tiles,stop),default)){
                    UseHouseholdDoor(c,path,true);
                    for(int i=1;i<path.Count;i++)record.metres+=Vector3.Distance(path[i-1],path[i]);
                    record.walk=path.ToArray();
                }
            }
            wallet.responses=next;
        }
        void ResponseHistory(int resident){
            if(wallet.responses==null)return;
            var records=Array.FindAll(wallet.responses,r=>r.clinic==selected&&(resident==0||resident==r.resident));
            if(records.Length==0)return;
            historyIndex=Mathf.Clamp(historyIndex,0,records.Length-1);
            var e=records[historyIndex];
            void Draw(Vector3[] points,Color32 colour){
                if(points==null)return;
                for(int i=1;i<points.Length;i++)DesignLine(Project(points[i-1]),Project(points[i]),3,colour);
            }
            Draw(e.approach,Gold);Draw(e.walk,Mint);
            string entry=e.door==0?"Entrance":e.door==1?"Door A":"Door B";
            string distance=e.walk==null?"Walk unavailable":$"{e.metres:0} m walk";
            Card(R(22,103,328,132));
            Txt(R(35,110,296,25),$"Dispatch log   ·   Unit {e.unit}   ·   Day {e.dispatch/1440}",16,White,true);
            Txt(R(35,140,296,24),$"Stop {Location(e.stop)}   ·   {distance}   ·   {entry}",14,Mint);
            Txt(R(35,164,296,24),$"Left {CareTime(e.dispatch%1440)}   ·   Clinic ETA {CareTime(e.arrival%1440)}",13,Pearl);
            if(Button(R(35,192,42,31),"‹"))historyIndex=Mathf.Max(0,historyIndex-1);
            Txt(R(78,192,215,31),$"Saved route {historyIndex+1} / {records.Length}",13,White,true,1);
            if(Button(R(294,192,42,31),"›"))historyIndex=Mathf.Min(records.Length-1,historyIndex+1);
        }
    }
}
