using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static readonly string[] Houses={"LC House SetA","MC House SetA","UC House SetA","UC House SetB"};
        static readonly string[] MidRise={
            "LC MidRise SetA","LC MidRise SetB","LC MidRise SetC",
            "MC MidRise SetA","MC MidRise SetB","MC MidRise SetC",
            "UC MidRise SetA","UC MidRise SetB","UC MidRise SetC"};
        static readonly string[] HighRise={"MC HighRise SetA","MC HighRise SetB","UC HighRise SetA_Redo","UC HighRise SetB"};
        static readonly string[] Retail={"AR Any SetA","AR Any SetB","BR Any SetA","BR Any SetB"};
        static readonly string[] Offices={"AO Any SetA","AO Any SetB","BO Any SetA"};
        static readonly string[] Factory={"AI Any SetA","BI Any SetB","BI Any SetC"};
        static readonly string[] School={"Elementary SetA 1","PrivateElementary SetA","HighSchool SetA","PrivateHighSchool SetA","University SetA"};
        static readonly string[] Slots=MakeSlots();
        static string[] MakeSlots(){
            var slots=new string[40];
            for(int i=0;i<slots.Length;i++)slots[i]="s"+i/5+"_"+"ULHIO"[i%5];
            return slots;
        }

        // Choose once per address, independently of the camera, day and wing.
        internal string KitName(Tile t,int floors){
            // Finishes modify the selected shell, never the address lottery.
            if(!CityKits.Active||t.build!=0||t.mapped||Catalog.Mixed(t)||
                Architecture.RegionalHome(t,Bay.World))return null;
            if(t.kind==Kind.Police)return "Police SetA";
            if(Catalog.Depot(t))return "Depot SetA";
            if(t.kind==Kind.Waste)return t.design==1?null:t.design==4?"Landfill SetA":"Recycling SetA";
            if(t.kind==Kind.School){
                if(t.design==5)return School[4];
                int upper=t.design==3||t.design==2||t.design==0&&Pick(1192,2)==1?2:0;
                return School[upper+(Catalog.Independent(t)?1:0)];
            }
            if(t.kind==Kind.Clinic)return "Hospital SetA";
            if(t.kind==Kind.Power)return t.design==5?"Gas SetA":null;
            if(t.kind==Kind.Water)return t.design==0||t.design==1?"Pump SetA":null;
            if(Pick(1180,4)==0)return null;
            if(t.kind==Kind.Homes){
                int tier=income==0?Pick(1181,3):Clamp(income-1,0,2);
                if(floors<=2)return Houses[tier==2?2+Pick(1182,2):tier];
                if(floors>=9&&tier>0)return HighRise[(tier-1)*2+Pick(1183,2)];
                return MidRise[tier*3+Pick(1184,3)];
            }
            if(t.kind==Kind.Industry)return Factory[Pick(1185,3)];
            if(t.kind==Kind.Shops||t.kind==Kind.Offices)
                return Catalog.Office(t)||floors>=7?Offices[Pick(1186,3)]:Retail[Pick(1187,4)];
            return null;
        }

        // OBJ axes are Y-up. L opens to -X,+Z and I to -X. Rotate each
        // edge piece in its own frame before scaling the assembled footprint.
        internal bool Modules(Tile t,float x,float z,float w,float d,int floors,float pitch,bool door,float entry=0){
            string name=KitName(t,floors);
            if(name==null||Min(w,d)<4.3f)return false;
            var kit=CityKits.Find("building/"+name);
            if(kit==null)return false;
            bool house=t.kind==Kind.Homes&&floors<=2;
            bool replaceRoof=t.style.roof!=RoofStyle.Auto;
            bool windows=(t.style.bands&63)!=0;
            var plasterTint=t.style.wall==0?Geo.C(0xffffff):Skin(t);
            var trimTint=t.style.trim==0?Geo.C(0xffffff):Frame(t);
            if(t.distress>=15){
                float wear=Min(5,t.distress/15)*.078f;
                if(t.style.wall==0)plasterTint=Color32.Lerp(plasterTint,Geo.C(0x837867),wear);
                if(t.style.trim==0)trimTint=Color32.Lerp(trimTint,Geo.C(0x665040),wear);
            }
            bool service=Catalog.Depot(t)||Catalog.Response(t.kind)||Architecture.Civic(t)||t.kind==Kind.Water||t.kind==Kind.Power;
            float unit=house?4.85f:t.kind==Kind.School?3.5f:name.Contains("HighRise")?12:
                name.StartsWith("AR ")||name.StartsWith("BR ")?5:6;
            int nx=house?3:Clamp(RoundToInt(w/6),2,12),nz=Clamp(RoundToInt(d/6),2,12);
            if(!service&&(w<7.5f||d<7.5f)){
                if(w<d)nx=1;else nz=1;
            }
            // Repeat facade bays on wide, measured houses instead of stretching
            // the three-piece cottage across the whole frontage.
            if(house&&t.parcel.Active&&nx>1)nx=Clamp(RoundToInt(w/5.2f),3,12);
            int rows=house?1:Max(1,RoundToInt(floors*pitch/unit));
            int gate=Clamp(FloorToInt((.5f+entry/w)*nx),0,nx-1);
            var savedOrigin=g.origin;
            var savedScale=g.scale;
            g.origin=g.WorldPoint(V(x,.046f,z));
            float sy=house?(floors==1?1:1.28f):floors*pitch/(unit*rows);
            const float eaves=3.18f;
            if(house&&replaceRoof)sy=floors*pitch/eaves;
            g.scale=Vector3.Scale(savedScale,V(w/(6*nx),sy,d/(6*nz)));
            // Full blocks may have open undersides and unenclosed shafts.
            g.Box(0,.005f,0,nx*6,.13f,nz*6,Concrete);
            bool retail=name.StartsWith("AR ")||name.StartsWith("BR ");
            bool shopOrWorks=retail||t.kind==Kind.Industry;
            bool stepped=!house&&!service&&!replaceRoof&&!windows&&t.style.trim==0&&rows>=4&&Min(nx,nz)>=4;
            int roof=service?3:6+Pick(1188,2);
            int ground=service?0:Pick(1189,shopOrWorks?4:2);
            int upper=service?1:(shopOrWorks?4:2)+Pick(1190,2);
            int alternate=!service&&!shopOrWorks&&Pick(1219,2)==1?4+Pick(1220,2):upper;
            for(int j=0;j<=rows;j++){
                bool top=j==rows;
                bool landfill=t.kind==Kind.Waste&&t.design==4;
                if(landfill&&j>0)break;
                if(top&&(house||replaceRoof))break;
                // Round the setbacks to whole bays. The first two storeys
                // remain continuous with the entrance and shop frontage.
                int pad=stepped?Min((Min(nx,nz)-2)/2,j>=6&&rows>=8?2:j>=2?1:0):0;
                bool startStep=stepped&&!top&&(j==2||j==6&&pad==2);
                if(startStep){
                    float bw=6*(nx-2*pad+2),bd=6*(nz-2*pad+2);
                    g.Box(0,j*unit-.06f,0,bw,.17f,bd,Stone);
                    g.Box(0,j*unit+.05f,0,bw-.35f,.09f,bd-.35f,Lead);
                    for(int sign=-1;sign<=1;sign+=2){
                        g.Box(sign*(bw/2-.1f),j*unit+.34f,0,.16f,.7f,bd,Stone);
                        g.Box(0,j*unit+.34f,sign*(bd/2-.1f),bw,.7f,.16f,Stone);
                    }
                }
                for(int i=pad;i<nx-pad;i++)for(int k=pad;k<nz-pad;k++){
                    bool left=i==pad,right=i==nx-pad-1,front=k==pad,back=k==nz-pad-1;
                    int mask=(left?1:0)|(right?2:0)|(front?4:0)|(back?8:0);
                    int shape=BayShape(mask,out int angle);
                    bool entrance=j==0&&front&&door&&i==gate;
                    if(!house&&!landfill&&shape==4&&!top)continue;
                    int set;
                    if(house)set=entrance?(shape==1?(left?4:5):4+Pick(1194,2)):Pick(1200+i*17+k,4);
                    else if(top)set=roof;
                    else if(j==0)set=service&&entrance&&!landfill?2:ground;
                    else if(!service&&j==rows-1&&rows>=3)set=4+Pick(1195,2);
                    else set=j%2==0?alternate:upper;
                    string slot=Slots[set*5+shape];
                    string requested=slot;
                    // Keep the same crown outline while simplifying the wall panels.
                    var part=kit.Get(slot,g.low&&!top);
                    if(part==null||part.triangles.Length<6){
                        // An export can contain a one-triangle placeholder.
                        slot=Slots[(top?roof:service?Min(1,j):0)*5+shape];
                        part=kit.Get(slot);
                    }
                    g.survey?.Module(name,requested,slot,part,kit,g.low);
                    if(part==null)continue;
                    g.buildingKit??=name;
                    var center=V((i-(nx-1)*.5f)*6,j*unit,(k-(nz-1)*.5f)*6);
                    g.KitPart(part,center,Vector3.one,angle,
                        paint:top?trimTint:plasterTint,cellLimit:windows&&!top?.045f:house?.82f:.48f,
                        eaves:house&&replaceRoof?eaves:0);
                    if(!replaceRoof||!top)
                        if(kit.sockets.TryGetValue(slot,out var sockets))
                            Attach(sockets,center,angle,top,house,replaceRoof,!windows,entrance,t,2491+i*41+k*73+j*37,mask,entry*6*nx/w-center.x);
                }
            }
            g.origin=savedOrigin;g.scale=savedScale;
            if(replaceRoof){
                float deck=.046f+floors*pitch;
                B(x,deck-.035f,z,w+.12f,.15f,d+.12f,Frame(t));
                StyledRoof(t,x,z,w,d,deck,Skin(t),Frame(t));
            }
            if(windows)ModuleWindows(t,x,z,w,d,floors,house&&!replaceRoof?eaves*sy/floors:pitch,door,entry);
            if(t.style.trim!=0&&t.style.ground==Facade.Auto){
                // Keep entrances and glazing clear. Trim follows the actual
                // module seam, even when multiple storeys share a mesh.
                float lintel=house?2.68f*sy:Min(unit*sy-.22f,3.23f);
                var o=V(x,0,z);
                for(int f=0;f<4;f++){
                    float span=(f&1)==0?w:d,r=((f&1)==0?d:w)*.5f;
                    Trim(o,f,0,lintel,r+.08f,span,.14f,.23f,trimTint);
                }
            }
            return true;
        }

        // Imported meshes can span several storeys. Reface just the selected
        // floors, using the same entry axis as the unmodified module.
        void ModuleWindows(Tile t,float x,float z,float w,float d,int floors,float pitch,bool door,float entry){
            var o=V(x,0,z);var trim=Frame(t);var skin=Skin(t);var lot=this;
            for(int j=0;j<floors;j++){
                var finish=t.style.Floor(j,floors);
                if(finish==Facade.Auto)continue;
                float bottom=.046f+j*pitch;
                for(int f=0;f<4;f++){
                    float half=((f&1)==0?w:d)*.5f;
                    float radius=((f&1)==0?d:w)*.5f+.12f;
                    void Run(float lo,float hi){
                        if(hi-lo<.2f)return;
                        lot.Trim(o,f,(lo+hi)*.5f,bottom+pitch*.5f,radius-.07f,hi-lo,pitch,.14f,skin);
                    }
                    float gate=Min(1.53f,w*.19f);
                    bool main=f==0&&j==0&&door;
                    float l=main?Max(-half,entry-gate):half,r=Min(half,entry+gate);
                    Run(-half,l);
                    StyledFloor(finish,o,f,radius,-half,l,bottom,pitch,237+j*71+f*13,trim);
                    if(main){
                        Run(r,half);
                        StyledFloor(finish,o,f,radius,r,half,bottom,pitch,283,trim);
                    }
                }
            }
        }

        internal void ParkService(int id,float x,float z,float angle){
            var kit=CityKits.Find("vehicle/"+ImportedFleet.Names[id]);
            if(kit==null)return;
            var body=kit.Get("body",true);
            var front=kit.Get("front");var rear=kit.Get("rear");
            var bounds=body.bounds;
            if(front!=null)bounds.Encapsulate(front.bounds);
            if(rear!=null)bounds.Encapsulate(rear.bounds);
            float scale=Min(ImportedFleet.Length(id)/bounds.size.z,2.42f/bounds.size.x);
            var pivot=V(bounds.center.x,bounds.min.y,bounds.center.z);
            var offset=V(x,.121f,z)-Quaternion.Euler(0,angle,0)*(pivot*scale);
            g.KitPart(body,offset,Vector3.one*scale,angle);
            if(front!=null)g.KitPart(front,offset,Vector3.one*scale,angle);
            if(rear!=null)g.KitPart(rear,offset,Vector3.one*scale,angle);
        }

        // Keep the treatment basins and intake bridges distinct from a well.
        // Leave a rear strip for the operating aerators in the site's own frame.
        internal void TreatmentWorks(Tile t){
            Yard(Paving);
            var origin=g.origin;var scale=g.scale;
            g.origin=g.WorldPoint(V(0,.025f,-1.33f));
            g.scale=Vector3.Scale(scale,V(.82f,1,.82f));
            Waterworks(true);
            g.origin=origin;g.scale=scale;
            ProcessYard(t);
        }
        internal bool UtilityModules(Tile t){
            if(KitName(t,1)==null)return false;
            Yard(Concrete);
            if(!Modules(t,0,.87f,12.6f,10.7f,1,6,true))return false;
            ProcessYard(t);
            Path(0,-6.24f,3.2f,3.5f);
            if(Fine)for(int s=-1;s<=1;s+=2){
                g.Prop("fence/CleanGrillWall",V(s*4.72f,.06f,-7.48f),90,.21f,1.48f,5.74f);
                GardenLamp(s*2.11f,-6.8f);
            }
            return true;
        }
    }
}
