using Unity.Mathematics;

namespace Haven
{
    // Names and trades of businesses. A firm that was here first is named by
    // its address, as its sign always was. Every later one is named by the
    // address and day it started, so nothing needs saving.
    internal static class FirmNames
    {
        // Above every seed that an address can give.
        internal const int Fresh=1<<20;
        // Above every seed of a small firm. Large shops have trades of their own,
        // and start on a negative day so their brand says so.
        const int Store=0x50000000;
        internal const int StorePosts=30;
        internal static int Brand(int home,int since)=>since==0?Grid.StyleSeed(home%Grid.N,home/Grid.N):
            since<0?Store+(int)(math.hash(new int3(home,since,6151))&0x0fffffff):
            Fresh+(int)(math.hash(new int3(home,since,6151))&0x3fffffff);
        // Surveyed cities know who really trades in their large shops.
        internal static bool Large(Tile t,int posts)=>posts>=StorePosts&&!t.mapped&&Premises(t)==0;

        // Short enough for a 2 m fascia with the longest trade below.
        static readonly string[] shops=("Luna Olive Otter Pearl Nova Rosa Finch Tilda Maple Coral Ember Fern Hazel Iris Juno Lark Mila Nori Opal Piper Quinn Robin Sage Wren "+
            "Alma Basil Birdie Bruno Cleo Dora Edda Felix Greta Hugo Ines Jonas Kiki Leo Margo Nell Otis Petra Remy Saffron Theo Una Vera Willa Yara Zola").Split(' ');
        static readonly string[] signs={"Café","Market","Books","Bakery","Deli","Flowers","Coffee","Bento","Pizza","Pasta","Tea","Salon",
            "Pharmacy","Grocer","Butcher","Hardware","Bikes","Toys","Shoes","Optician","Records","Wines","Fabrics","Barber","Pets","Cheese","Seafood","Kitchen"};
        static readonly string[] retail={"Café","Food market","Bookshop","Bakery","Deli","Florist","Coffee bar","Bento bar","Pizzeria","Pasta bar","Tea room","Hair salon",
            "Pharmacy","Grocery","Butcher","Hardware store","Bike shop","Toy shop","Shoe shop","Optician","Record shop","Wine shop","Fabric shop","Barber","Pet shop","Cheese shop","Fishmonger","Restaurant"};
        static readonly (string sign,string trade)[] stores={("Foods","Supermarket"),("Stores","Department store"),("Home","Homeware store"),("Interiors","Furniture store"),
            ("Fashion","Clothing store"),("Electric","Electronics store"),("Sports","Sports store"),("Hardware","Hardware store"),("Garden","Garden center"),("Hall","Food hall")};
        internal static readonly string[] Houses={"Alder","Ashby","Aspen","Beacon","Birch","Bramble","Briar","Cedar","Clover","Copper","Dover","Elm",
            "Fairview","Garnet","Glen","Harbor","Hawthorn","Heron","Juniper","Kestrel","Larch","Laurel","Linden","Marlow",
            "Meridian","Mill","Myrtle","Northgate","Orchard","Quarry","Ridge","Rowan","Sterling","Tamarind","Thistle","Willow"};
        static readonly (string sign,string trade)[] offices={("Law","Law firm"),("Accounting","Accountants"),("Architects","Architects"),("Insurance","Insurance broker"),
            ("Software","Software company"),("Consulting","Consultants"),("Media","Advertising agency"),("Staffing","Recruiters"),("Engineering","Engineers"),
            ("Finance","Investment firm"),("Travel","Travel agency"),("Design","Design studio")};
        // By building: workshop, warehouse, factory, printworks and tech plant.
        static readonly (string sign,string trade)[][] works={
            new[]{("Joinery","Joinery"),("Metalwork","Metalworkers"),("Upholstery","Upholsterers"),("Glassworks","Glassworks"),("Boatyard","Boatbuilders")},
            new[]{("Storage","Storage"),("Logistics","Logistics"),("Wholesale","Wholesaler"),("Cold Store","Cold store")},
            new[]{("Machine Works","Machine works"),("Foods","Food factory"),("Textiles","Textile mill"),("Packaging","Packaging plant"),("Furniture","Furniture factory")},
            new[]{("Print","Printers"),("Press","Book printers"),("Labels","Label printers")},
            new[]{("Electronics","Electronics maker"),("Robotics","Robot maker"),("Instruments","Instrument maker"),("Batteries","Battery maker")}};

        // Whether two names start with the same word. Burst can't read the lists,
        // so their lengths are written out here. FirmChecks compares them.
        internal const int ShopWords=50,HouseWords=36;
        internal static bool Alike(int a,int b)=>Word(a)==Word(b)||Pick(a,1871,HouseWords)==Pick(b,1871,HouseWords)||Pick(a,2213,HouseWords)==Pick(b,2213,HouseWords);
        static int Word(int brand)=>Pick(brand,1867,brand<Fresh?24:ShopWords);
        internal static bool Counted=>shops.Length==ShopWords&&Houses.Length==HouseWords;

        static int Pick(int brand,int salt,int count)=>Lot.Hash(brand,salt)%count;
        static int Stall(int brand)=>Pick(brand,853,brand<Fresh?12:brand<Store?signs.Length:stores.Length);
        static (string sign,string trade) Plant(Tile t,int brand){
            var kinds=works[t.design is >0 and <=5?t.design-1:Pick(brand,2203,3)];
            return kinds[Pick(brand,2207,kinds.Length)];
        }
        internal static string Shop(int brand)=>shops[Word(brand)]+" "+Sign(brand);
        internal static string Sign(int brand)=>brand<Store?signs[Stall(brand)]:stores[Stall(brand)].sign;
        internal static string Works(Tile t,int brand)=>Houses[Pick(brand,1871,Houses.Length)]+" "+Plant(t,brand).sign;

        // A chain only opens branches in the kind of building it knows.
        internal static int Premises(Tile t)=>Catalog.Office(t)?1:t.kind==Kind.Industry?2:t.kind==Kind.Shops&&t.design==3?3:0;

        internal static string Name(int lot,Tile t,int brand){
            t.brand=brand;t.build=0;
            if(brand==0)brand=Grid.StyleSeed(lot%Grid.N,lot/Grid.N);
            // Surveyed cities know who really trades here.
            if(brand<Fresh&&t.mapped&&RealRegion.Active&&RealRegion.Current?.named.TryGetValue(lot,out var place)==true&&
                (place.shops?[0]??place.name) is string real)return real;
            if(CityPlaces.DiningLot(lot,t))return CityPlaces.Restaurant;
            if(Premises(t)==1){
                int first=Pick(brand,2213,Houses.Length),second=(first+1+Pick(brand,2221,Houses.Length-1))%Houses.Length;
                return Houses[first]+(Pick(brand,2237,3)==0?" ":" & "+Houses[second]+" ")+offices[Pick(brand,2239,offices.Length)].sign;
            }
            return Catalog.Mixed(t)?Shop(brand):BuildingNames.Title(t,brand);
        }
        internal static string Trade(int lot,Tile t,int brand){
            t.brand=brand;
            if(brand==0)brand=Grid.StyleSeed(lot%Grid.N,lot/Grid.N);
            if(CityPlaces.DiningLot(lot,t))return "Restaurant";
            return Premises(t) switch{1=>offices[Pick(brand,2239,offices.Length)].trade,2=>Plant(t,brand).trade,3=>"Hotel",_=>brand<Store?retail[Stall(brand)]:stores[Stall(brand)].trade};
        }
        internal static string Owner(int brand)=>Names.FullName(1+Lot.Hash(brand,2251)%200000);
    }
}
