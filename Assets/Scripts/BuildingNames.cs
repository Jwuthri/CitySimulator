using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Titles for the inspector, search and street signs. Names in a player's
    // city follow the address, so they need no save data. Surveyed cities use
    // the names in the installed map files and never invent one.
    internal static class BuildingNames
    {
        // Short enough for a 2 m fascia.
        static readonly string[] ShopWords={"Luna","Olive","Otter","Pearl","Nova","Rosa","Finch","Tilda","Maple","Coral","Ember","Fern",
            "Hazel","Iris","Juno","Lark","Mila","Nori","Opal","Piper","Quinn","Robin","Sage","Wren"};
        static readonly string[] HouseWords={"Alder","Ashby","Aspen","Beacon","Birch","Bramble","Briar","Cedar","Clover","Copper","Dover","Elm",
            "Fairview","Garnet","Glen","Harbor","Hawthorn","Heron","Juniper","Kestrel","Larch","Laurel","Linden","Marlow",
            "Meridian","Mill","Myrtle","Northgate","Orchard","Quarry","Ridge","Rowan","Sterling","Tamarind","Thistle","Willow"};
        static readonly string[] Trades={"CAFE","MARKET","BOOKS","BAKERY","DELI","FLORA","BEAN","BENTO","PIZZA","PASTA","TEA","SALON"};
        static readonly string[] TradeTitles={"Café","Market","Books","Bakery","Deli","Flowers","Coffee","Bento","Pizza","Pasta","Tea","Salon"};

        static int Trade(int seed)=>Lot.Hash(seed,853)%Trades.Length;
        // The stock and hanging sign depend on this word.
        internal static string TradeWord(int seed)=>Trades[Trade(seed)];
        internal static bool Retail(Tile t)=>Catalog.Mixed(t)||t.kind==Kind.Shops&&!Catalog.Office(t)&&t.design!=3;
        internal static string Shop(int seed)=>ShopWords[Lot.Hash(seed,1867)%ShopWords.Length]+" "+TradeTitles[Trade(seed)];

        internal static string Title(Tile t,int seed){
            if(!Zoned(t.kind)||Catalog.ForSale(t))
                return t.kind==Kind.Parking||t.design>0?Catalog.Choice(t.kind,t.design):Mayor.KindName(t.kind);
            string word=HouseWords[Lot.Hash(seed,1871)%HouseWords.Length]+" ";
            int pick=Lot.Hash(seed,1873);
            if(Catalog.Mixed(t))return Shop(seed)+" & Apartments";
            if(t.kind==Kind.Homes)return word+t.design switch{
                1=>"House",2=>"Apartments",3=>"Condos",5=>"Row Houses",6=>"Tower",
                _=>t.level<=2?"House":t.level>=5?"Tower":(pick%3) switch{0=>"Apartments",1=>"Residences",_=>"Court"}
            };
            if(Catalog.Office(t))return word+(t.design==5||t.level>=5?"Office Tower":(pick%3) switch{0=>"Offices",1=>"Business Center",_=>"Exchange"});
            if(t.kind==Kind.Shops)return t.design==3?word+"Hotel":Shop(seed);
            return word+(t.design>0?Catalog.Choice(t.kind,t.design):"Works");
        }

        // Search still finds "Row houses" or "Homes" when the title is a name.
        internal static string Category(Tile t)=>Mayor.KindName(t.kind)+" "+t.kind+(t.design>0?" "+Catalog.Choice(t.kind,t.design):"");

        // Signs share a Latin alphabet. Return null if the name needs another
        // one, so the caller can use a plain word instead of a broken sign.
        internal static string Sign(string name,int limit=20){
            if(name==null)return null;
            var b=new StringBuilder(name.Length);
            int letters=0,missing=0;
            foreach(char raw in name.Replace("œ","oe").Replace("Œ","OE").Replace("æ","ae").Replace("ß","ss").Normalize(NormalizationForm.FormD)){
                if(CharUnicodeInfo.GetUnicodeCategory(raw)==UnicodeCategory.NonSpacingMark)continue;
                char c=char.ToUpperInvariant(raw);
                if(c=='’')c='\'';
                if(c>='A'&&c<='Z'||c>='0'&&c<='9'){letters++;b.Append(c);}
                else if(c is '&' or '\'' or '.' or '-')b.Append(c);
                else{
                    if(char.IsLetter(c))missing++;
                    if(b.Length>0&&b[^1]!=' ')b.Append(' ');
                }
            }
            if(letters<2||missing>0)return null;
            string text=b.ToString().Trim();
            if(text.Length<=limit)return text;
            int cut=text.LastIndexOf(' ',limit);
            return text[..(cut>3?cut:limit)].TrimEnd(' ','-','&','.','\'');
        }
    }

    public sealed partial class RealRegion
    {
        // One named footprint for each owner tile.
        internal readonly Dictionary<int,MapFeature> named=new();
        internal int shopfronts;

        internal string Title(int lot,Tile t)=>Title(named.TryGetValue(lot,out var f)?f:null,t);
        internal static string Title(MapFeature f,Tile t){
            if(f?.name!=null)return f.name;
            if(f?.shops!=null)return t.kind==Kind.Homes?f.shops[0]+" & Apartments":f.shops[0];
            return t.kind switch{
                Kind.Homes=>"Apartments",Kind.Shops when t.design<=1=>"Shops",Kind.Industry=>"Workshops",
                _=>t.design>0?Catalog.Choice(t.kind,t.design):Mayor.KindName(t.kind)
            };
        }

        struct Label {
            internal Vector3 point;
            internal string name;
            internal bool shop;
            internal int next;
            internal MapFeature home;
            internal float distance;
        }

        static float Distance(MapFeature f,Vector3 p){
            int n=PhotoFacade.Faces(f);
            bool inside=false;
            float best=float.MaxValue;
            for(int i=0,j=n-1;i<n;j=i++){
                var a=f.points[j];var b=f.points[i];
                if((a.z>p.z)!=(b.z>p.z)&&p.x<(b.x-a.x)*(p.z-a.z)/(b.z-a.z)+a.x)inside=!inside;
                float ex=b.x-a.x,ez=b.z-a.z,span=ex*ex+ez*ez;
                float k=span>0?Clamp01(((p.x-a.x)*ex+(p.z-a.z)*ez)/span):0;
                float dx=a.x+k*ex-p.x,dz=a.z+k*ez-p.z;
                best=Min(best,dx*dx+dz*dz);
            }
            return inside?0:Sqrt(best);
        }

        // Join the installed Overture building names and OpenStreetMap places
        // to the footprints that contain them. Kerbside pins may miss a wall by a few metres.
        void NameBuildings(List<MapFeature> buildings,string folder){
            var labels=new List<Label>();
            var heads=new int[Count];
            void Add(float x,float z,string name,bool shop){
                int tile=MappedStreets.TileAt(new Vector3(x,0,z));
                if(tile<0||string.IsNullOrWhiteSpace(name))return;
                // ponytail: IMGUI draws Arabic unjoined and in reverse. Skip
                // those names (7% in Dubai) until the UI can shape them.
                bool word=false;
                foreach(char c in name){if(c>='\u0590'&&c<='\u08ff')return;word|=char.IsLetter(c);}
                // A bare house number is not a name.
                if(!word)return;
                labels.Add(new Label{point=new Vector3(x,0,z),name=name.Trim(),shop=shop,next=heads[tile],distance=4});
                heads[tile]=labels.Count;
            }
            string city=world+"\t";
            foreach(string file in new[]{"BuildingNames.tsv","MapLabels.tsv"}){
                string path=Path.Combine(folder,file);
                if(!File.Exists(path))continue;
                foreach(string line in File.ReadLines(path)){
                    if(!line.StartsWith(city,StringComparison.Ordinal))continue;
                    var c=line.Split('\t');
                    if(c.Length<5||c[1] is not ("13" or "2" or "3" or "6"))continue;
                    Add(float.Parse(c[2],CultureInfo.InvariantCulture),float.Parse(c[3],CultureInfo.InvariantCulture),c[4],c[1]!="13");
                }
            }
            if(File.Exists(Path.Combine(folder,$"Places{world}.json")))
                foreach(var p in ParisWalks.Places(folder,world))if(p.kind is 2 or 3 or 6)Add(p.x,p.z,p.name,true);
            if(labels.Count==0)return;
            var rows=labels.ToArray();
            foreach(var f in buildings){
                // Skip roof parts, and footprints replaced by a landmark.
                if(f.minHeight>.29f||f.pickBounds.size.x<=0)continue;
                var lo=f.pickBounds.min;var hi=f.pickBounds.max;
                int x0=Max(0,RoundToInt((lo.x-1)/Size)),x1=Min(N-1,RoundToInt((hi.x+1)/Size));
                int z0=Max(0,RoundToInt((lo.z-1)/Size)),z1=Min(N-1,RoundToInt((hi.z+1)/Size));
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                for(int k=heads[Index(x,z)];k>0;k=rows[k-1].next){
                    ref var label=ref rows[k-1];
                    if(label.home!=null&&label.distance==0)continue;
                    float d=Distance(f,label.point);
                    if(d<label.distance){label.distance=d;label.home=f;}
                }
            }
            var shops=new Dictionary<MapFeature,List<Label>>();
            foreach(var label in rows){
                var f=label.home;
                if(f==null)continue;
                if(!label.shop){f.name??=label.name;continue;}
                if(!shops.TryGetValue(f,out var list))shops[f]=list=new List<Label>();
                if(!list.Exists(p=>p.name==label.name))list.Add(label);
            }
            foreach(var (f,list) in shops){
                if(f.frontage<0&&f.height>3.4f)f.frontage=Frontage(f,4.6f);
                f.storefront|=f.frontage>=0;
                if(f.frontage>=0){
                    shopfronts++;
                    PhotoFacade.Facing(f,f.frontage,out var mid,out var normal);
                    // Order the signs along the street as they stand in the city.
                    var along=new Vector3(-normal.z,0,normal.x);
                    mid.y=0;
                    list.Sort((a,b)=>(a.point-mid).sqrMagnitude.CompareTo((b.point-mid).sqrMagnitude));
                    if(list.Count>3)list.RemoveRange(3,list.Count-3);
                    list.Sort((a,b)=>Vector3.Dot(a.point,along).CompareTo(Vector3.Dot(b.point,along)));
                }else if(list.Count>3)list.RemoveRange(3,list.Count-3);
                f.shops=list.ConvertAll(p=>p.name).ToArray();
            }
            foreach(var f in buildings){
                if(f.name!=null&&f.parts!=null)foreach(var part in f.parts)part.name??=f.name;
            }
            foreach(var f in buildings){
                if(f.name==null&&f.shops==null)continue;
                if(!named.TryGetValue(f.tile,out var old)||old.name==null&&f.name!=null)named[f.tile]=f;
            }
        }
    }
}
