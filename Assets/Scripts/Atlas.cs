using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] CityNames={"Port Azure","Paris","San Francisco","New York","London","New Haven","Delta Reach",DenseName};
        static readonly string[] Sights={"Harbor fairground","Eiffel Tower","Golden Gate Bridge","Statue of Liberty","Elizabeth Tower","Open coastline","River deltas","100,000 residents"};
        static readonly string[] Regions={"Paris","San Francisco","New York","London","Tokyo","Barcelona","Dubai","Amsterdam"};
        static readonly string[] Places={"Champ de Mars","Financial District","Midtown","Westminster","Marunouchi","Eixample","Downtown","Dam Square"};
        static readonly int[] Footprints={84381,53705,62811,81375,129819,116171,28288,90425};
        readonly Texture2D[] atlas=new Texture2D[16];
        bool IsLandmark(int i)=>Bay.World!=0&&Bay.Protected(i);
        string LandmarkName=>RealRegion.Active?(Bay.World==5?"Eiffel Tower":Bay.World==10?"Sagrada Família":Bay.World==12?"Dam Square":Bay.World==11?"Burj Khalifa":"Elizabeth Tower"):Sights[Bay.World];
        Texture2D Thumbnail(int id){
            if(atlas[id])return atlas[id];
            if(id>=8){
                var preview=new Texture2D(2,2,TextureFormat.RGB24,false){filterMode=FilterMode.Bilinear};
                preview.LoadImage(System.IO.File.ReadAllBytes(RealRegion.PathFor(id-3,".png")),true);
                return atlas[id]=preview;
            }
            bool delta=Bay.Delta;
            int world=Bay.World;
            try{
                Bay.World=id>=1&&id<=4?id:0;
                Bay.Delta=id==6||id==7;
                var map=id==7?DenseScenario.Create(out _,out _):Bay.Generate(id<5);
                int at=id==7?DenseScenario.Center:Bay.World>0?WorldCities.Center(id):id==0?Index(59,58):Index(128,128);
                int width=id==7?160:id<5?102:256,height=width/2;
                var tex=new Texture2D(width,height,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                var colors=new Color32[width*height];
                for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                    var t=map[Index(Clamp(at%N+x-width/2,0,N-1),Clamp(at/N+y-height/2,0,N-1))];
                    colors[x+y*width]=t.kind==Kind.Road?Solid(0xfff5da):t.kind!=Kind.Empty?Palette((int)t.kind):
                        t.land==Land.Sea?Solid(0x225171):t.land==Land.Ridge?Solid(0x406756):Solid(0x629979);
                }
                tex.SetPixels32(colors);tex.Apply(false,true);
                return atlas[id]=tex;
            }finally{Bay.World=world;Bay.Delta=delta;}
        }

        const int UnionCity=16;
        const string UnionCityName="San Francisco - Google Earth";
        int citySelection=8;
        int eastbankPopulation=100000;
        static readonly int[] EastbankSizes={100000,250000,500000,1000000};
        bool mappedPicker=true;
        void CityPicker(){
            float x=(W-784)*.5f,y=(H-583)*.5f;
            Card(R(x,y,784,583),23);
            Icon(11,x+44,y+41,32,Mint);
            Txt(R(x+73,y+18,165,46),"Choose a city",21,White,true);
            if(Button(R(x+244,y+21,116,40),"Generate")){Open(Panel.Generate);return;}
            if(Button(R(x+369,y+21,161,40),"Real maps",mappedPicker)&&!mappedPicker){mappedPicker=true;citySelection=8;}
            if(Button(R(x+538,y+21,164,40),"Original cities",!mappedPicker)&&mappedPicker){mappedPicker=false;citySelection=0;}
            if(Sym(R(x+721,y+23,38,38),24,"Cancel")){Close();return;}
            x+=27;y+=82;
            Txt(R(x,y,713,22),mappedPicker?"CITY CENTERS    /    8.2 × 8.2 km     ·     Offline street and building data":"TIDEHAVEN    /    Starter cities, landmarks and empty landscapes",13,Mint,true);
            if(mappedPicker&&Button(R(x+558,y-3,170,28),"Find a place   ⌘G"))OpenFinder();
            void Entry(int id,int slot,float top){
                bool chosen=id==citySelection;
                Rect r=R(x+slot*185,top,175,156);
                Fill(r,chosen?Mint:r.Contains(mouseUI)?Muted:Line,13);
                Fill(R(r.x+2,r.y+2,171,152),chosen?Solid(0x235054):Soft,11);
                if(Event.current.type==EventType.Repaint)GUI.DrawTexture(R(r.x+7,r.y+7,161,84),Thumbnail(id),ScaleMode.ScaleAndCrop,true,0,Color.white,0,8);
                Txt(R(r.x+13,r.y+95,154,27),id>=8?Regions[id-8]:CityNames[id],16,White,true);
                Txt(R(r.x+13,r.y+120,154,23),id>=8?Places[id-8]:id==7?eastbankPopulation.ToString("N0")+" residents":Sights[id],13,chosen?Mint:Muted);
                if(Action(r))citySelection=id;
            }
            if(mappedPicker){
                Entry(12,0,y+32);Entry(13,1,y+32);Entry(14,2,y+32);Entry(10,3,y+32);
                Entry(8,0,y+223);Entry(11,1,y+223);Entry(9,2,y+223);
                if(Button(R(x,y+191,533,29),UnionCityName+"     ·     Union Square reconstruction     ·     Separate save",citySelection==UnionCity))citySelection=UnionCity;
                if(Button(R(x+539,y+191,191,29),"Amsterdam   ·   Dam",citySelection==15))citySelection=15;
                bool union=citySelection==UnionCity;
                int region=union?1:citySelection-8;
                var liveCard=R(x+555,y+223,175,156);
                Fill(liveCard,Solid(0x14393f),13);
                Outline(liveCard,Mint,12);
                Fill(R(x+570,y+241,9,9),Mint,5);
                var liveName=union?"Live Union Square":"Live "+Regions[region];
                Txt(R(x+587,y+229,141,32),liveName,liveName.Length>13?14:18,White,true);
                Txt(R(x+570,y+265,152,22),region==0?"Métro · Air · Traffic":"Weather · Flights",14,Mint);
                Txt(R(x+570,y+287,152,22),region==0?"Water · Power":region==7?"Recorded history":"Transit · Bikes · 7 d",14,Mint);
                Txt(R(x+567,y+324,151,40),region==0?"Play Live Paris  ›":"Explore online  ›",14,White,true,1);
                if(Action(liveCard,"Explore "+liveName)){
                    StartCoroutine(LaunchLiveParis(region+5,unionSquare:union));return;
                }
                Txt(R(x,y+389,580,20),Footprints[region].ToString("N0")+" buildings    ·    OpenFreeMap    © OpenMapTiles    © OpenStreetMap contributors",12,Muted);
                if(Button(R(x+600,y+384,130,26),"Map sources"))Open(Panel.Sources);
            }else{
                for(int i=0;i<4;i++)Entry(i+1,i,y+32);
                Entry(0,0,y+223);Entry(5,1,y+223);Entry(6,2,y+223);Entry(7,3,y+223);
                if(citySelection==7){
                    Txt(R(x,y+383,136,23),"Starting population",14,Muted);
                    for(int i=0;i<EastbankSizes.Length;i++){
                        int n=EastbankSizes[i];
                        if(Button(R(x+143+i*69,y+379,64,28),n==100000?"100k":n==250000?"250k":n==500000?"500k":"1M",eastbankPopulation==n))
                            eastbankPopulation=n;
                    }
                }else Txt(R(x,y+383,416,23),"Try two transfers on one ticket in Crossbay.",14,Muted);
                if(Button(R(x+425,y+379,305,28),"Crossbay    ·    Bus → Train → Metro",citySelection==15))citySelection=15;
            }
            y+=413;
            Fill(R(x,y,729,1),Line);
            Txt(R(x,y+24,401,38),citySelection==UnionCity?(System.IO.File.Exists(StudyPath())?"Separate save   ·   Shift + B for local mesh review":"Starting creates a new save branch."):mappedPicker?"Live mode pauses your city. Starting a city replaces it.":"Starting a city replaces your unsaved progress.",14,Muted);
            if(Button(R(x+399,y+21,92,42),"Cancel"))Close();
            string label=citySelection==UnionCity?"Union Square":!mappedPicker&&citySelection==15?"Crossbay":mappedPicker?Regions[citySelection-8]:CityNames[citySelection];
            if(PrimaryButton(R(x+504,y+21,225,42),"Start "+label)){
                int id=citySelection;
                LeaveCity("Start",()=>{
                    if(id==UnionCity)StartCoroutine(LaunchRegion(6,true));
                    else if(mappedPicker&&id>=8&&id<=15)StartCoroutine(LaunchRegion(id-3));
                    else StartCoroutine(StageCity(label,id<=4,()=>id==15?Crossbay():id==7?Eastbank(eastbankPopulation):null,id==6,id>0&&id<5?id:0));
                });
            }
        }
        int preparing;
        System.Collections.IEnumerator LaunchRegion(int world,bool unionSquare=false){
            if(preparing!=0)yield break;
            preparing=world;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var load=RealRegion.ReadAsync(world,unionSquare);
            while(!load.IsCompleted)yield return null;
            try{
                long decoded=watch.ElapsedMilliseconds;
                if(load.IsCanceled||load.IsFaulted){Notify("Could not read this region");Close();yield break;}
                yield return StageCity(load.Result.unionSquare?UnionCityName:Regions[world-5],true,null,false,world,load.Result);
                Debug.Log($"Atlas load {world}, decode {decoded} ms, total {watch.ElapsedMilliseconds} ms");
            }finally{preparing=0;}
        }
        void Sources(){
            float x=(W-584)*.5f,y=(H-436)*.5f;
            Card(R(x,y,584,436),23);
            Icon(34,x+44,y+41,30,Mint);
            Txt(R(x+74,y+15,410,50),"Map sources",23,White,true);
            if(Sym(R(x+522,y+22,37,37),24,"Close")){Close();return;}
            x+=28;y+=80;
            void Text(string label,Color32 c){Txt(R(x,y,532,24),label,14,c);y+=24;}
            Text("© OpenStreetMap contributors    ·    Open Database License 1.0",Mint);
            Text("Vector data from OpenFreeMap    ·    © OpenMapTiles",White);
            y+=10;
            Text("Each region covers 67.1 km² around a city center. Streets, water",Muted);
            Text("and building outlines come from the map. Shapes are simplified.",Muted);
            Text("Heights may be estimated. Facades, residents, employment,",Muted);
            Text("services and passenger lines are simulated. Roads follow a",Muted);
            Text("16 m grid for routing. A lot can represent several buildings.",Muted);
            y+=14;
            if(Button(R(x,y,255,38),"OpenStreetMap credits"))Application.OpenURL("https://www.openstreetmap.org/copyright");
            if(Button(R(x+267,y,261,38),"Open Database License"))Application.OpenURL("https://opendatacommons.org/licenses/odbl/1-0/");
            y+=47;
            if(Button(R(x,y,255,38),"OpenFreeMap"))Application.OpenURL("https://openfreemap.org/");
            if(Button(R(x+267,y,261,38),"OpenMapTiles"))Application.OpenURL("https://openmaptiles.org/");
            if(PrimaryButton(R(x,y+49,528,41),"Choose a city"))Open(Panel.New);
        }
    }
}
