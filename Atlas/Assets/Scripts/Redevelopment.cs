using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable]
    internal sealed class SiteRecord
    {
        public int slot;
        public int[] parts;
    }

    // A mapped building may own many polygons on different lots. Each original
    // polygon can belong to at most one cleared site, independent of its lot.
    internal sealed class RebuildSite
    {
        internal readonly MapFeature[] parts;
        internal readonly SiteFit fit;
        internal readonly int slot;
        internal RebuildSite(MapFeature[] parts,SiteFit fit,int slot){
            this.parts=parts;this.fit=fit;this.slot=slot;
        }
        internal Vector3 Origin=>fit.center+Vector3.up*.105f;
        internal float Scale=>Min(2.5f,fit.half/8.2f);
        // Cache planting positions once for this site. Test the distance to
        // every edge, including inner rings, so beds stay inside the old walls.
        List<Vector3> beds;
        bool FitsBed(Vector3 point){
            foreach(var f in parts){
                if(!f.pickBounds.Contains(point) || !SiteFit.Contains(f,point))continue;
                bool clear=true;
                var v=f.points;
                for(int ring=0;ring<Max(1,f.rings.Length) && clear;ring++){
                    int start=ring==0?0:f.rings[ring],end=ring+1<f.rings.Length?f.rings[ring+1]:v.Length;
                    var a=v[end-1];
                    for(int j=start;j<end;j++){
                        var ab=v[j]-a;
                        var d=point-a;
                        var delta=d-ab*Clamp01(Vector3.Dot(d,ab)/Max(ab.sqrMagnitude,.00001f));
                        if(delta.sqrMagnitude<3.3f*3.3f){clear=false;break;}
                        a=v[j];
                    }
                }
                if(clear)return true;
            }
            return false;
        }
        internal void Courtyard(Geo g){
            if(beds==null){
                beds=new List<Vector3>();
                var rot=Quaternion.Euler(0,fit.yaw,0);
                var bounds=parts[0].pickBounds;
                foreach(var f in parts)bounds.Encapsulate(f.pickBounds);
                float extent=Min(70,bounds.size.magnitude);
                float edge=Min(fit.half,20.5f)+5;
                for(int z=-7;z<=7 && beds.Count<28;z++)
                for(int x=-7;x<=7 && beds.Count<28;x++){
                    if(x==0 && z==0)continue;
                    float Offset(int n)=>n==0?0:Sign(n)*(edge+(Abs(n)-1)*9);
                    var offset=new Vector3(Offset(x),0,Offset(z));
                    if(offset.sqrMagnitude>extent*extent)continue;
                    if(FitsBed(fit.center+rot*offset))beds.Add(offset);
                }
            }
            g.origin=Origin;g.yaw=fit.yaw;
            for(int i=0;i<beds.Count;i++){
                var p=beds[i];
                var seed=Geo.Hash((uint)(slot*31+i));
                g.Box(p+Vector3.up*.15f,new Vector3(4.3f,.30f,4.3f),Geo.C(0xe2d6bd));
                g.Box(p+Vector3.up*.30f,new Vector3(4,.11f,4),Geo.C(0x8eae61));
                g.Tree(p+Vector3.up*.35f,5.6f+seed%12*.1f,(int)seed);
                if(g.low)continue;
                for(int n=-1;n<=1;n++){
                    var bush=p+new Vector3(n*1.18f,.58f,1.25f);
                    g.Blob(bush,new Vector3(.69f,.51f,.58f),Geo.C(0x608842),seed+(uint)n);
                }
                g.Box(p+new Vector3(0,.39f,-2),new Vector3(3.5f,.14f,.56f),Geo.C(0x9c673d));
            }
        }
        internal bool Contains(Vector3 point){
            foreach(var f in parts)
                if(f.pickBounds.Contains(point) && SiteFit.Contains(f,point))return true;
            return false;
        }
        internal void Pad(Geo g){
            foreach(var part in parts)Pave(g,part);
        }
        internal static void Pave(Geo g,MapFeature part){
            var indices=part.triangles;
            var points=part.points;
            var tile=Geo.C(0xb8aa91);
            var lift=Vector3.up*.101f;
            for(int i=0;i<indices.Length;i+=3){
                var a=points[indices[i]]+lift;
                var b=points[indices[i+1]]+lift;
                var c=points[indices[i+2]]+lift;
                if(Vector3.Cross(b-a,c-a).y>0)g.Tri(a,b,c,tile);
                else g.Tri(a,c,b,tile);
            }
        }
    }

    public sealed partial class RealRegion
    {
        internal readonly Dictionary<int,RebuildSite> sites=new Dictionary<int,RebuildSite>();
        readonly List<MapFeature> buildings=new List<MapFeature>();
        internal RebuildSite Site(int lot)=>sites.TryGetValue(lot,out var s)?s:null;
        internal RebuildSite AtGround(Vector3 point){
            point.y=0;
            foreach(var site in sites.Values)if(site.Contains(point))return site;
            return null;
        }
        readonly Dictionary<int,int> affectedOwners=new Dictionary<int,int>();
        internal bool Reserved(int lot,Tile[] map){
            int owner=owners[lot];
            return sites.ContainsKey(lot) || owner>=0 && (map[owner].mapped || affectedOwners.ContainsKey(owner));
        }
        internal float RemainingHeight(int lot){
            float h=0;
            foreach(var f in regions[Chunk(lot)])
                if(f.type==1 && f.tile==lot && f.site==null)h=Max(h,f.height);
            return h;
        }
        internal bool CanClear(MapFeature f,Tile[] map){
            if(f==null || f.site!=null || !map[f.tile].mapped || Protected(f.tile))return false;
            if(f.parts!=null)foreach(var p in f.parts)
                if(p.site==null && map[p.tile].mapped && Protected(p.tile))return false;
            return true;
        }
        internal RebuildSite PlanSite(MapFeature f,Tile[] map){
            if(!CanClear(f,map))return null;
            var parts=f.parts==null?new[]{f}:Array.FindAll(f.parts,p=>p.site==null && map[p.tile].mapped);
            var fit=SiteFit.Find(parts);
            if(fit.half<=0)return null;
            // Reuse an owner only if every remaining polygon on it belongs
            // to this building. Shared owners keep their residents and jobs.
            int slot=-1;
            float distance=float.PositiveInfinity;
            foreach(var part in parts){
                int id=part.tile;
                bool shared=false;
                foreach(var other in regions[Chunk(id)])
                    if(other.type==1 && other.tile==id && other.site==null &&
                       other!=f && (f.parts==null || other.parts!=f.parts)){shared=true;break;}
                float d=(Pos(id%N,id/N)-fit.center).sqrMagnitude;
                if(!shared && d<distance){slot=id;distance=d;}
            }
            // A smaller address can share every owner with other buildings.
            // Give its replacement a separate simulation slot near the address.
            // Drawing, picking and construction stay at the actual footprint.
            if(slot<0){
                int cx=RoundToInt(fit.center.x/Size),cz=RoundToInt(fit.center.z/Size);
                for(int r=0;r<N;r++){
                    if(r>1 && (r-.5f)*(r-.5f)*Size*Size>distance)break;
                    for(int z=Max(0,cz-r);z<=Min(N-1,cz+r);z++)
                    for(int x=Max(0,cx-r);x<=Min(N-1,cx+r);x++){
                        if(Max(Abs(cx-x),Abs(cz-z))!=r)continue;
                        int i=Index(x,z);
                        if(map[i].kind!=Kind.Empty || map[i].land!=Land.Plain || sites.ContainsKey(i) ||
                           Protected(i) || Curves.Reserved(map,i))continue;
                        float d=(Pos(x,z)-fit.center).sqrMagnitude;
                        if(d<distance){slot=i;distance=d;}
                    }
                }
            }
            return slot<0?null:new RebuildSite(parts,fit,slot);
        }
        internal void SetSite(RebuildSite site,bool removed){
            if(removed)sites.Add(site.slot,site);
            else sites.Remove(site.slot);
            foreach(var f in site.parts){
                f.site=removed?site:null;
                affectedOwners.TryGetValue(f.tile,out int count);
                if(removed)affectedOwners[f.tile]=count+1;
                else if(count>1)affectedOwners[f.tile]=count-1;
                else affectedOwners.Remove(f.tile);
            }
            foreach(var f in site.parts)heights[f.tile]=RemainingHeight(f.tile);
        }
        internal SiteRecord[] CaptureSites(){
            var records=new SiteRecord[sites.Count];
            int k=0;
            foreach(var s in sites.Values)
                records[k++]=new SiteRecord{slot=s.slot,parts=Array.ConvertAll(s.parts,p=>p.ordinal)};
            return records;
        }
        internal void RestoreSites(SiteRecord[] records,Tile[] map){
            if(records==null)return;
            foreach(var record in records){
                int id=record.slot;
                if((uint)id>=Count || map[id].mapped || sites.ContainsKey(id) || record.parts==null ||
                    record.parts.Length==0 || map[id].kind==Kind.Road)throw new InvalidDataException("Invalid site");
                var parts=Array.ConvertAll(record.parts,i=>(uint)i<buildings.Count?buildings[i]:null);
                foreach(var part in parts){
                    if(part==null || part.site!=null || Protected(part.tile) ||
                       (part!=parts[0] && (part.parts==null || part.parts!=parts[0].parts)))
                        throw new InvalidDataException("Invalid footprint");
                }
                var fit=SiteFit.Find(parts);
                if(fit.half<=0)throw new InvalidDataException("Invalid footprint geometry");
                SetSite(new RebuildSite(parts,fit,id),true);
                map[id].infill=map[id].kind!=Kind.Empty;
            }
            foreach(int owner in affectedOwners.Keys)
                if(map[owner].mapped)map[owner]=RemainingUse(owner,map[owner]);
        }
    }

    public sealed partial class HarborView
    {
        internal void InvalidateSite(RebuildSite site){
            foreach(var f in site.parts)region.Invalidate(f.tile);
            dirty[BlockId(site.slot)]=true;
            lastVersion=-1;
        }
        void DrawAddress(Geo g,int lot){
            int x=lot%N,z=lot/N;
            var t=map[lot];
            var site=t.infill?RealRegion.Current.Site(lot):null;
            g.origin=site?.Origin??Pos(x,z);
            g.yaw=site?.fit.yaw??Facing(x,z);
            int first=g.Count;
            Architecture.Draw(g,t,StyleSeed(x,z));
            if(site!=null)g.FitAddress(first,site);
        }
    }
}
