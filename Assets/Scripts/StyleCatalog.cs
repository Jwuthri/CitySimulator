using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    internal sealed partial class LocalStyle
    {
        public string buildings,frontage,props,roads,vehicles,bridges;
        public string[] cities;
        [NonSerialized] internal string issue;
        internal static string CurrentCity=>Bay.World!=0||RealRegion.Active?"protected":
            Bay.Generated!=null?"generated":Bay.Delta?"delta":"coastal";
        internal bool Fits(Tile t,Tile[] map=null)=>Eligible(t,map)&&(version==1||buildings=="street@1"||
            (buildings=="homes@1"?t.kind==Kind.Homes:t.kind==Kind.Shops||t.kind==Kind.Offices));
        internal string Support(){
            if(id==null)return null;
            if(CurrentCity=="protected")return "Regional or surveyed city · originals only";
            if(version==1)return null;
            if(cities==null||Array.IndexOf(cities,CurrentCity)<0)return "Unavailable for this city type";
            if(buildings!="street@1"&&buildings!="homes@1"&&buildings!="business@1")return "Missing building group";
            if(frontage!="masonry@1"&&frontage!="stone@1"&&frontage!="brick@1")return "Missing frontage material";
            if(props!="original@1"&&props!="promenade@1"&&props!="garden@1")return "Missing furniture collection";
            if(!string.IsNullOrEmpty(bridges)&&bridges!="original@1"&&bridges!="oxide@1"&&bridges!="navy@1")return "Missing bridge finish";
            if(roads!="original@1"&&roads!="slate@1"&&roads!="sand@1")return "Missing road finish";
            if(vehicles!="original@1"&&vehicles!="coast@1"&&vehicles!="warm@1")return "Missing vehicle palette";
            if(!Architecture.StreetKit)return "Building kit disabled";
            if(props!="original@1"&&(CityKits.Find(Seat)==null||CityKits.Find(Lamp)==null))return "Missing installed benches or lights";
            if(vehicles!="original@1"&&!CityKits.Active)return "Missing installed fleet";
            return null;
        }
        internal bool BridgeFinish=>version==2&&(bridges=="oxide@1"||bridges=="navy@1");
        internal bool Streets=>version==2&&(roads!="original@1"||props!="original@1"||BridgeFinish);
        internal string Seat=>props=="promenade@1"?"prop/ConcreteBench":"prop/Bench";
        internal string Lamp=>props=="garden@1"?"prop/EuroLight_Prop0":"prop/Light_Normal";
        internal byte Wall=>version==2&&frontage=="brick@1"?(byte)2:version==2&&frontage=="stone@1"?(byte)1:(byte)wall;
        internal int Paint(int owner,int model){
            int shade=ImportedFleet.Paint(owner,model);
            if(version!=2||shade==0||vehicles=="original@1")return shade;
            return vehicles=="coast@1"?newCoast[shade-1]:newWarm[shade-1];
        }
        static readonly int[] newCoast={1,2,4,2,6,4},newWarm={3,5,3,6,1,5};
        internal static bool Street(Tile t)=>t.kind==Kind.Road&&!t.mapped&&!t.retainShell&&t.design==0&&
            t.furniture==0&&t.finish==0&&t.land==Land.Plain&&!t.district.historic;
    }

    public sealed partial class Geo
    {
        internal LocalStyle streetDress;
        // Pick masks and lane meanings are recorded before tinting the road.
        internal void RoadFinish(int start,LocalStyle pack){
            if(pack==null||pack.roads=="original@1")return;
            var standard=Streets.SurfaceColor(0);
            var tone=C(pack.roads=="slate@1"?0x3d4e5b:0x84796c);
            for(int i=start;i<colors.Count;i++){
                var v=colors[i];
                if(v.r!=standard.r||v.g!=standard.g||v.b!=standard.b||normals[i].y<.99f)continue;
                tone.a=v.a;colors[i]=tone;
            }
        }
    }

    public sealed partial class HarborView
    {
        int exampleBlock=-1;
        internal LocalStyle PackAt(int id)=>exampleBlock<0||id>=0&&id<Count&&BlockId(id)==exampleBlock?localStyle:null;
        internal int Example(int id)=>BlockId(id);
        internal Tile Dressed(Tile t,int id){
            var pack=PackAt(id);
            if(pack!=null&&pack.Fits(t,map))t.style=pack.Finish;
            return t;
        }
    }

    public sealed partial class Transit
    {
        internal HarborView dressView;
    }
}
