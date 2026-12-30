using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    [Serializable] public struct ParisSite
    {
        public int x,z,hub,day;
        // The day the work ends, and the day a refused plot may be used again.
        // Both are zero for homes that opened at once in an older save.
        public int ready,empty;
        public Tile building;
        public Vector2Int Cell=>new Vector2Int(x,z);
        public int Residents=>building.kind==Kind.Homes?Catalog.Capacity(building):0;
        internal bool Rising(int today)=>empty>0||ready>0&&ready>=today;
        public int Jobs=>Catalog.JobCapacity(building);
    }

    public sealed partial class CityState
    {
        public ParisSite[] ParisSites;
        public int[] ClearedParisBuildings;
    }

    internal sealed partial class ParisWorld
    {
        readonly Dictionary<Vector2Int,ParisSite> sites=new();
        readonly Dictionary<Vector2Int,Mesh> siteMeshes=new();
        HashSet<int> removed=new();
        readonly List<Vector2Int> preview=new();
        readonly HashSet<int> demolish=new();
        Mesh marker,blocked;
        internal int Cost;
        internal int SiteCount=>sites.Count;
        internal string Reason;
        internal Vector2Int Cursor;
        internal bool Previewing;
        Tile proposal;
        int revision;
        bool clearing;
        readonly Stack<(ParisSite[] buildings,int[] cleared,int cost)> history=new();
        internal int Closest(Vector3 p){
            float best=float.MaxValue;
            int id=-1;
            for(int i=0;i<region.hubs.Length;i++){
                var q=region.hubs[i].point;
                float d=(q.x-p.x)*(q.x-p.x)+(q.y-p.z)*(q.y-p.z);
                if(d<best){best=d;id=i;}
            }
            return id;
        }
        // The simulation answers permits and finishes homes by itself.
        ParisSite[] shown;
        int shownDay;
        bool rising;
        void SyncSites(){
            var now=sim.State.ParisSites;int today=sim.State.Day;
            if(shown==now&&(!rising||shownDay==today))return;
            shown=now;shownDay=today;rising=false;
            sites.Clear();
            foreach(var s in now??Array.Empty<ParisSite>()){sites[s.Cell]=s;rising|=s.Rising(today);}
            RebuildSites();
        }
        void RestoreSites(){
            shown=null;rising=true;shownDay=-1;SyncSites();
            removed=new HashSet<int>(sim.State.ClearedParisBuildings??Array.Empty<int>());
            var g=new Geo();
            g.Box(0,.26f,0,15.6f,.15f,15.6f,C(0x75dabe));marker=g.Bake();
            g.Clear();g.Box(0,.26f,0,15.6f,.15f,15.6f,C(0xdf6c59));blocked=g.Bake();
        }
        bool Overlaps(MapFeature f,Vector3 p){
            var b=f.pickBounds;b.Expand(new Vector3(15.8f,0,15.8f));
            if(!b.Contains(p))return false;
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
                if(Contains(f,p+new Vector3(7.8f*x,0,7.8f*z)))return true;
            foreach(var v in f.points)if(Abs(v.x-p.x)<8&&Abs(v.z-p.z)<8)return true;
            return false;
        }
        string Check(Vector2Int cell){
            var p=Point(cell);
            if(!Outside(p))return "Finish this stroke on one side of the city boundary";
            if(!Ready(p))return "Loading streets…";
            if(sites.ContainsKey(cell))return clearing?null:"Clear the existing lot first";
            if(!clearing&&ProtectedTrack(p))return "Leave the railway clear";
            bool found=false;
            foreach(var c in resident){
                foreach(var f in c.features){
                    if(f.type==3||f.type==5||removed.Contains(f.seed)||!Overlaps(f,p))continue;
                    if(f.type==1){
                        if(!clearing)return "Clear the surveyed building first";
                        demolish.Add(f.seed);found=true;
                    }
                    if(!clearing&&f.type==6)return "Waterfront · choose dry land";
                    if(!clearing&&(f.type==4||f.type==2&&proposal.kind!=Kind.Road))return "Keep the existing street or track clear";
                }
            }
            return clearing&&!found?"Choose a building to clear":null;
        }
        internal void Plan(Vector2Int start,Vector2Int end,Tile choice,bool erase){
            SyncSites();
            preview.Clear();demolish.Clear();Reason=null;Cost=0;Cursor=end;
            proposal=choice;clearing=erase;Previewing=true;revision=sim.Revision;
            var span=end-start;
            if(Max(Abs(span.x),Abs(span.y))>24){Reason="Limit the stroke to 25 lots";return;}
            if(choice.kind==Kind.Road){
                int x=start.x,z=start.y;
                preview.Add(start);
                while(x!=end.x){x+=Math.Sign(span.x);preview.Add(new Vector2Int(x,z));}
                while(z!=end.y){z+=Math.Sign(span.y);preview.Add(new Vector2Int(x,z));}
            }else if(Grid.Zoned(choice.kind)&&!erase){
                for(int x=Min(start.x,end.x);x<=Max(start.x,end.x);x++)
                for(int z=Min(start.y,end.y);z<=Max(start.y,end.y);z++)preview.Add(new Vector2Int(x,z));
            }else preview.Add(end);
            if(preview.Count>64){Reason="Limit the selection to 64 lots";return;}
            foreach(var cell in preview){
                Reason=Check(cell);
                if(Reason!=null)return;
            }
            Cost=erase?Max(1,demolish.Count)*25:Catalog.Price(choice)*preview.Count;
            if(Cost>sim.State.Money)Reason="Insufficient funds";
        }
        internal bool Apply(){
            if(!Previewing||Reason!=null||revision!=sim.Revision||Cost>sim.State.Money)return false;
            SyncSites();
            history.Push((sim.State.ParisSites,sim.State.ClearedParisBuildings,Cost));
            sim.State.Money-=Cost;
            if(demolish.Count>0){
                removed=new HashSet<int>(removed);
                removed.UnionWith(demolish);
                var cleared=new int[removed.Count];removed.CopyTo(cleared);
                sim.State.ClearedParisBuildings=cleared;
                foreach(var c in resident)if(c.features.Exists(f=>demolish.Contains(f.seed))){c.version++;c.lod=0;}
            }
            foreach(var pos in preview){
                if(clearing)sites.Remove(pos);
                else{
                    var t=proposal;
                    t.level=Max(1,t.level);
                    // Builders file their plans tomorrow. Other lots open at once.
                    int ready=t.kind==Kind.Homes?sim.State.Day+1+Catalog.Duration(t):0;
                    sites[pos]=new ParisSite{x=pos.x,z=pos.y,day=sim.State.Day,ready=ready,hub=region.FrontHub(Point(pos),Closest(Point(pos))),building=t};
                }
            }
            var saved=new ParisSite[sites.Count];sites.Values.CopyTo(saved,0);sim.State.ParisSites=saved;
            Previewing=false;RebuildSites();sim.Refresh();
            return true;
        }
        internal bool Undo(){
            if(history.Count==0)return false;
            var before=history.Pop();
            sim.State.ApplyCash(before.cost);
            // Undo the edit itself. Lots that stay keep their permits and progress.
            SyncSites();
            var kept=(ParisSite[])before.buildings?.Clone();
            for(int i=0;i<(kept?.Length??0);i++)if(sites.TryGetValue(kept[i].Cell,out var now))kept[i]=now;
            sim.State.ParisSites=kept;sim.State.ClearedParisBuildings=before.cleared;
            foreach(var c in resident){c.version++;c.lod=0;}
            DisposeSites();RestoreSites();sim.Refresh();
            return true;
        }
        Mesh MakeSite(ParisSite site){
            var g=new Geo();var t=site.building;
            if(t.kind==Kind.Road){
                g.Box(0,.045f,0,16,.15f,16,C(0x979998));
                var p=site.Cell;bool any=false;
                foreach(var d in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down}){
                    if(!sites.TryGetValue(p+d,out var other)||other.building.kind!=Kind.Road)continue;
                    any=true;
                    g.Box(d.x*4,.15f,d.y*4,d.x==0?10:8,.08f,d.y==0?10:8,C(0x484f57));
                    g.Box(d.x*6,.197f,d.y*6,d.x==0?.12f:2,.02f,d.y==0?.12f:2,C(0xf9edbd));
                }
                g.Box(0,.15f,0,any?10:16,.07f,any?10:16,C(0x484f57));
            }else{
                g.Box(0,.004f,0,15.96f,.23f,15.96f,C(0xbab5a8));
                g.origin=Vector3.up*.13f;
                if(site.empty>0){g.Box(0,.1f,0,15,.05f,15,C(0x8b9a68));return g.Bake();}
                t.build=Max(0,site.ready-sim.State.Day);
                Architecture.Draw(g,t,(int)(Hash((uint)(site.x*7919+site.z))%200000)+1);
            }
            return g.Bake();
        }
        void DrawSites(Camera cam,Material mat,Vector3 center){
            SyncSites();
            foreach(var kv in sites){
                var p=Point(kv.Key);
                if((p-center).sqrMagnitude>3200*3200)continue;
                if(!siteMeshes.TryGetValue(kv.Key,out var mesh))siteMeshes[kv.Key]=mesh=MakeSite(kv.Value);
                Graphics.DrawMesh(mesh,p,Quaternion.identity,mat,0,cam);
            }
            if(Previewing)foreach(var cell in preview)Graphics.DrawMesh(Reason==null?marker:blocked,Point(cell),Quaternion.identity,mat,0,cam);
        }
        void RebuildSites(){
            foreach(var m in siteMeshes.Values)Object.Destroy(m);
            siteMeshes.Clear();
        }
        void DisposeSites(){RebuildSites();Object.Destroy(marker);Object.Destroy(blocked);}
    }
}
