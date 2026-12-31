using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        readonly Dictionary<int,Grade> bendCuts=new();
        readonly List<Vector2Int> bankPoints=new();
        int bendCost,bendVolume,activeWedge;
        static int BendVolume(Grade g)=>CeilToInt(Abs(g.shift)*Size*Size);
        static int BendPrice(Grade g)=>120+BendVolume(g)*(g.shift<0?3:2);
        static bool BendGrade(Tile[] map,int id){
            var field=EarthField.For(map);
            if(!field.grades.TryGetValue(id,out var g)||g.original!=Land.Plain||Abs(g.shift)>2||
               !field.Open(id)||map[id].publicPath||map[id].district.historic||field.pools.ContainsKey(id))return false;
            for(int d=0;d<4;d++){
                int n=EarthField.Next(id,d);
                if(n<0||map[n].land==Land.Sea||map[n].slip!=0||field.Water(n)>.01f||
                    field.PoolAt(n).flow!=0||Abs(field.Bed(n))>2)return false;
            }
            return true;
        }
        bool BankOpen(Vector2Int q){
            int id=Promenade.Owner(q);
            return id>=0&&OpenGround(q)&&earth.Open(id)&&!tiles[id].publicPath&&!tiles[id].district.historic&&
                !earth.pools.ContainsKey(id)&&!reviewSites.Exists(p=>p!=null&&p.cells.Contains(id))&&
                (tiles[id].groundPlants&(3u<<(2*((q.x&3)+4*(q.y&3)))))==0;
        }
        void ApplyBendGround(Edit edit){
            if(bendCuts.Count>0){
                edit.oldGrades=new List<Grade>(bendCuts.Values).ToArray();
                foreach(var old in edit.oldGrades){
                    var grade=old;grade.shift=0;earth.Set(grade);
                }
                view.Regrade(bendCuts.Keys);
            }
            foreach(var q in bankPoints){
                int id=PlantId(q);
                if(!edit.ids.Contains(id)){edit.ids.Add(id);edit.before.Add(tiles[id]);}
                tiles[id].groundPlants|=(uint)PlantChoice.Shrub<<(2*((q.x&3)+4*(q.y&3)));
            }
        }
        internal static bool InWedge(Vector3[] ring,Vector3 p,float clearance){
            bool inside=false;
            for(int i=0,j=ring.Length-1;i<ring.Length;j=i++){
                var u=ring[i];var v=ring[j];u.y=v.y=p.y;
                var edge=v-u;float k=Clamp01(Vector3.Dot(p-u,edge)/Max(.00001f,edge.sqrMagnitude));
                if((p-u-edge*k).sqrMagnitude<clearance*clearance)return false;
                if((u.z>p.z)!=(v.z>p.z)&&p.x<(v.x-u.x)*(p.z-u.z)/(v.z-u.z)+u.x)inside=!inside;
            }
            return inside;
        }
        bool ReserveBend(int index,bool planting){
            var ring=heldBends[index].points;
            // Try the centre first. Where a shared 16 m cell is occupied,
            // search neighbouring strips inside the surveyed boundary.
            int count=ring.Length/2;
            if(!planting&&crossing!=null)return false;
            var path=new List<Vector2Int>();
            Promenade way=null;
            for(int j=0;j<count;j++){
                int indexOnArc=count/2+(j%2==0?j/2:-(j+1)/2);
                var front=ring[indexOnArc];var back=ring[ring.Length-1-indexOnArc];
                var strip=new List<Vector2Int>();
                for(int k=0;k<=32;k++){
                    var cell=Promenade.Snap(Vector3.Lerp(front,back,k/32f));
                    if(!InWedge(ring,Promenade.World(cell),planting?1.6f:2))continue;
                    if(planting){
                        if(BankOpen(cell)&&!strip.Contains(cell))strip.Add(cell);
                    }else JoinPath(tiles,strip,cell);
                }
                if(planting){
                    if(strip.Count>path.Count)path=strip;
                }else if(strip.Count>=2&&!strip.Exists(q=>!InWedge(ring,Promenade.World(q),2))){
                    var route=new Promenade{points=strip.ToArray(),easement=true,width=1};
                    if(route.Survey(tiles)==null&&!reviewSites.Exists(route.Overlaps)){
                        way=route;break;
                    }
                }
            }
            if(planting){
                if(path.Count==0)return false;
                RememberStreet();bankPoints.AddRange(path);
            }else{
                if(way==null)return false;
                RememberStreet();crossing=way;passageArea=RoundToInt(way.length*way.Breadth);
            }
            heldBends.RemoveAt(index);ReviewQuote();return true;
        }
        void DrawBendPoints(){
            if(Event.current.type!=EventType.Repaint)return;
            var book=ParcelBook.For(tiles);
            foreach(var f in frontage){
                var p=f.edge+f.outward*2;
                int x=RoundToInt(p.x/Size),z=RoundToInt(p.z/Size);
                if((uint)x>=N||(uint)z>=N)continue;
                int id=Index(x,z);var t=tiles[id];
                bool used=book.At(id,out var plots)&&plots.Exists(l=>InsideTitle(l,p))||
                    t.kind!=Kind.Empty&&!t.parcel.Active&&t.kind!=Kind.Road||addingLots&&reviewSites.Exists(l=>l!=null&&InsideTitle(l,p));
                bool blocked=t.mapped||Bay.Protected(id)||t.publicPath||t.metroStop||metro.Overhead(id)||rail.Overhead(id)||
                    t.land!=Land.Plain&&!BendGrade(tiles,id)||earth.pools.ContainsKey(id)||t.kind==Kind.Road&&!Curves.Curved(t);
                var at=Project(p+Vector3.up*.6f);
                Fill(R(at.x-6,at.y-6,12,12),Ink,6);
                Fill(R(at.x-4,at.y-4,8,8),used?Gold:blocked?Rose:Mint,used?0:4);
                if(blocked&&!used)DesignLine(at-Vector2.one*5,at+Vector2.one*5,2,White);
            }
            foreach(var gap in bendGaps)OutlineWedge(gap.points);
            Fill(R(18,85,260,30),Ink,8);
            Txt(R(29,85,70,30),"● Free",13,Mint,true);Txt(R(97,85,93,30),"■ Taken",13,Gold,true);
            Txt(R(188,85,86,30),"× Blocked",13,Rose,true);
        }
        void OutlineWedge(Vector3[] points){
            for(int i=0;i<points.Length;i++)DesignLine(Project(points[i]),Project(points[(i+1)%points.Length]),2,Gold);
        }
        void BendPanel(){
            var site=reviewSites[rowIndex];var plan=reviewTiles[rowIndex];
            bool gap=heldBends.Count>0;
            activeWedge=Clamp(activeWedge,0,Max(0,heldBends.Count-1));
            if(Event.current.type==EventType.Repaint){
                if(ZoneCompact)foreach(var b in heldBends)OutlineWedge(b.points);
                foreach(var q in bankPoints){
                    var point=Project(Promenade.World(q));Fill(R(point.x-5,point.y-5,10,10),Mint,5);
                }
                if(ZoneCompact&&crossing!=null)for(int i=1;i<crossing.trace.Length;i++)
                    DesignLine(Project(crossing.trace[i-1]),Project(crossing.trace[i]),4,Gold);
                plan.level=1;
                var access=SurveyAccessForRow(site.address,plan,site.street,site.fit.yaw,site);
                void Route(ParkingPath path,Color32 ink){
                    if(path==null)return;
                    for(int k=1;k<path.points.Count;k++)DesignLine(Project(path.points[k-1]),Project(path.points[k]),3,ink);
                }
                Route(access.fromStreet,Mint);
                foreach(var b in access.bays)if(b.Accessible){Route(b.drive,Gold);break;}
                var road=Curves.Center(tiles,site.street);
                int group=sim.SiteGroup(new Footprint(site.street%N,site.street/N,1,1));
                sim.SiteSupply(group,out int power,out int water);
                DesignLine(Project(site.Portal),Project(road),3,group!=0&&power>=Catalog.PowerLoad(plan)&&water>=Catalog.WaterLoad(plan)?SeaGlass:Rose);
                if(site.Envelope(plan) is BlockEnvelope shell){
                    var rotation=Quaternion.Euler(0,site.fit.yaw,0);
                    var threshold=site.fit.Center+rotation*new Vector3(shell.doorX,.17f,shell.doorZ);
                    var right=rotation*Quaternion.Euler(0,shell.doorAngle,0)*Vector3.right*.92f;
                    DesignLine(Project(threshold-right),Project(threshold+right),5,White);
                }
                var door=Project(access.entrance);Fill(R(door.x-5,door.y-5,10,10),Mint,4);
                for(int side=0;side<2;side++){
                    int k=side==0?0:site.Last;
                    DesignLine(Project(site.Point(k)),Project(site.Point(site.ring.Length-1-k)),2,Pearl);
                }
            }
            var panel=BendBounds;
            float x=panel.x,y=panel.y;BlockInput(panel);Fill(panel,Ink,10);
            string summary=bendCost>0?$"Level {bendVolume} m³ · {Money(bendCost)}":bankPoints.Count>0?$"Bank · {bankPoints.Count} shrubs":crossing!=null?"Public passage":"Street frontage";
            Txt(R(x+12,y+4,355,26),$"{summary}   ·   {reviewDoors}/{reviewSites.Count} doors",14,White,true);
            Txt(R(x+12,y+30,360,25),"Mint walk   ·   Gold turn   ·   Teal utility link",13,Pearl);
            if(!gap)return;
            var wedge=heldBends[activeWedge];
            if(Button(R(x+9,y+56,366,25),$"Remainder {activeWedge+1}/{heldBends.Count}   ·   {wedge.length} m   ·   {wedge.area:0} m²    ›"))
                activeWedge=(activeWedge+1)%heldBends.Count;
            if(Button(R(x+9,y+86,78,30),"Taper")){FitBend(activeWedge);return;}
            if(Button(R(x+91,y+86,81,30),"Return")){zoneAdvanced=true;pickingFront=true;frontOption=5;return;}
            if(Button(R(x+176,y+86,100,30),"Passage")&&!ReserveBend(activeWedge,false))Notify("No clear route through the remainder");
            if(Button(R(x+280,y+86,96,30),"Plant bank")&&!ReserveBend(activeWedge,true))Notify("No clear planting strip");
        }
    }
}
