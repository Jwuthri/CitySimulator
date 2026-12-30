using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Simulate the first road to reach a newly levelled cell in
        // StreetNetworks.RebuildRoads, in ascending street address order.
        internal int TerraceFront(int id){
            int found=-1;
            for(int d=0;d<4;d++){
                int adj=EarthField.Next(id,d);
                if(adj>=0&&Tiles[adj].kind==Kind.Road&&Tiles[adj].slip==0&&(found<0||adj<found))found=adj;
            }
            return found;
        }
    }

    public sealed partial class Mayor
    {
        // The slab meets the existing pavement datum. Remove only the centre
        // grade. EarthField.Vertex then pins every shared edge to that datum.
        struct TerraceSection
        {
            internal float height,bank;
            internal int cost,volume,edges;
        }
        string Terrace(Footprint box,Tile plan,out TerraceSection section,bool row=false){
            section=default;
            int id=box.Address;
            if(!box.Fits||box.Area!=1||!Zoned(plan.kind)||plan.parcel.Active||!earth.grades.TryGetValue(id,out var g))
                return "Use one edited 16 m plot";
            if(!earth.Open(id)||g.original!=Land.Plain||tiles[id].publicPath)return "Keep protected land and paths clear";
            if(earth.pools.ContainsKey(id))return "Drain the plot and remove water sources first";
            if(Abs(g.shift)>2)return "Level to within 2 m of the street";
            int x=id%N,z=id/N;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                if(Abs(EarthField.Natural(x+i*.5f,z+j*.5f))>.001f)return "Foundation needs a level natural base";
            int front=sim.TerraceFront(id);
            if(front<0||Abs(front%N-x)+Abs(front/N-z)!=1||tiles[front].slip!=0||tiles[front].submergedRoad||
               tiles[front].land!=Land.Plain||tiles[front].build>0||!row&&Curves.Curved(tiles[front])||
               sim.VehicleGroup(front)==0)return "Needs direct access to a dry through street";
            for(int d=0;d<4;d++){
                int adj=EarthField.Next(id,d);
                if(adj<0||tiles[adj].land==Land.Sea)return "Keep a dry bank beside the foundation";
                if(tiles[adj].slip!=0)return "Keep the slip road clear";
                if(earth.Water(adj)>.01f||earth.PoolAt(adj).flow>0)return "Drain the bank before redirecting runoff";
                float h=earth.Bed(adj);
                if(Abs(h)>2)return "Level the retaining edge to within 2 m";
                if(Abs(h)>.02f)section.edges++;
                if(adj!=front&&Abs(h)>Abs(section.bank))section.bank=h;
            }
            var supply=new UtilityRoom(sim,sim.SiteGroup(new Footprint(front%N,front/N,1,1)));
            plan.level=1;
            if(!supply.linked||supply.powerLeft<Catalog.PowerLoad(plan))return "Connect spare power at the entrance";
            if(supply.waterLeft<Catalog.WaterLoad(plan))return "Add water supply at the entrance";
            section.height=g.shift;
            section.volume=CeilToInt(Abs(g.shift)*Size*Size);
            section.cost=120+section.volume*(g.shift<0?3:2)+section.edges*80;
            return null;
        }

        void DrawTerrace(Rect hint,TerraceSection pad){
            float x=Clamp(hint.center.x-182,12,W-377),y=hint.y>260?hint.y-147:hint.yMax+4;
            if(UsesShelf)x=Max(12,Min(x,ShelfX-374));
            Fill(R(x,y,364,143),Ink,12);
            Txt(R(x+14,y+6,332,24),$"Terrace   /   {(pad.height>0?"Cut":"Fill")} {pad.volume} m³   ·   ${pad.cost:N0}",15,Gold,true);
            float datum=y+66,edge=datum-14*pad.bank;
            Fill(R(x+18,datum,68,4),Muted);
            Fill(R(x+86,datum,156,5),Mint);
            Fill(R(x+87,datum-pad.height*14,154,2),Gold);
            DesignLine(new Vector2(x+242,datum),new Vector2(x+339,edge),3,Pearl);
            Txt(R(x+16,y+91,336,21),$"Road 0 m          Door 0 m          Bank {pad.bank:0.0} m",13,White,true);
            Txt(R(x+16,y+114,338,22),$"Retaining edges  {pad.edges}   ·   Runoff flows around slab",13,Muted);
        }
    }
}
