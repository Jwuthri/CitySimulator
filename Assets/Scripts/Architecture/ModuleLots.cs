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
            // A swatch is a material edit. Only authored window geometry and
            // integral cottage roofs require the procedural building instead.
            if(!CityKits.Active||t.build!=0||t.mapped||(t.style.bands&63)!=0||Catalog.Mixed(t)||
                (t.kind==Kind.Homes&&floors<=2&&t.style.roof!=RoofStyle.Auto)||
                Architecture.RegionalHome(t,Bay.World))return null;
            if(t.kind==Kind.Police)return "Police SetA";
            if(t.kind==Kind.Waste)return t.design==1?"Depot SetA":"Recycling SetA";
            if(t.kind==Kind.School){
                if(t.design==5)return School[4];
                int upper=t.design==3||t.design==2||t.design==0&&Pick(1192,2)==1?2:0;
                return School[upper+Pick(1193,2)];
            }
            if(t.kind==Kind.Clinic)return "Hospital SetA";
            if(t.kind==Kind.Power)return t.design==5?"Gas SetA":null;
            if(t.kind==Kind.Water)return t.design==0||t.design==1||t.design==3?"Pump SetA":null;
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
            bool replaceRoof=!house&&t.style.roof!=RoofStyle.Auto;
            var plasterTint=t.style.wall==0?Geo.C(0xffffff):Skin(t);
            var trimTint=t.style.trim==0?Geo.C(0xffffff):Frame(t);
            bool service=Catalog.Response(t.kind)||Architecture.Civic(t)||t.kind==Kind.Water||t.kind==Kind.Power;
            float unit=house?4.85f:t.kind==Kind.School?3.5f:name.Contains("HighRise")?12:
                name.StartsWith("AR ")||name.StartsWith("BR ")?5:6;
            int nx=house?3:Clamp(RoundToInt(w/6),2,12),nz=Clamp(RoundToInt(d/6),2,12);
            int rows=house?1:Max(1,RoundToInt(floors*pitch/unit));
            int gate=Clamp(FloorToInt((.5f+entry/w)*nx),0,nx-1);
            var savedOrigin=g.origin;
            var savedScale=g.scale;
            g.origin=g.WorldPoint(V(x,.046f,z));
            float sy=house?(floors==1?1:1.28f):floors*pitch/(unit*rows);
            g.scale=Vector3.Scale(savedScale,V(w/(6*nx),sy,d/(6*nz)));
            // Full blocks may have open undersides and unenclosed shafts.
            g.Box(0,.005f,0,nx*6,.13f,nz*6,Concrete);
            int roof=service?3:6+Pick(1188,2);
            int ground=service?0:Pick(1189,2);
            int upper=service?1:2+Pick(1190,2);
            for(int i=0;i<nx;i++)for(int k=0;k<nz;k++){
                bool left=i==0,right=i==nx-1,front=k==0,back=k==nz-1;
                bool corner=(left||right)&&(front||back);
                int shape=corner?1:left||right||front||back?3:4;
                int angle=corner?(left?(front?-90:0):(front?180:90)):left?0:right?180:front?-90:90;
                bool entrance=front&&door&&i==gate;
                for(int j=0;j<rows+(house||replaceRoof?0:1);j++){
                    if(!house&&shape==4&&j<rows)continue;
                    int set;
                    if(house)set=entrance?(corner?(left?4:5):4+Pick(1194,2)):Pick(1200+i*17+k,4);
                    else if(j==rows)set=roof;
                    else if(j==0)set=service&&entrance?2:ground;
                    else if(!service&&j==rows-1&&rows>=3)set=4+Pick(1195,2);
                    else set=upper;
                    var part=kit.Get(Slots[set*5+shape],g.low);
                    if(part==null)continue;
                    g.buildingKit??=name;
                    g.KitPart(part,V((i-(nx-1)*.5f)*6,j*unit,(k-(nz-1)*.5f)*6),Vector3.one,angle,
                        paint:j==rows?trimTint:plasterTint,cellLimit:house?.82f:.48f);
                }
            }
            g.origin=savedOrigin;g.scale=savedScale;
            if(replaceRoof)StyledRoof(t,x,z,w,d,.046f+floors*pitch,Skin(t),Frame(t));
            if(t.style.trim!=0){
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

        internal bool UtilityModules(Tile t){
            if(KitName(t,1)==null)return false;
            Yard(Concrete);
            if(!Modules(t,0,.87f,12.6f,10.7f,1,6,true))return false;
            Path(0,-6.24f,3.2f,3.5f);
            if(Fine)for(int s=-1;s<=1;s+=2){
                g.Prop("fence/CleanGrillWall",V(s*4.72f,.06f,-7.48f),90,.21f,1.48f,5.74f);
                GardenLamp(s*2.11f,-6.8f);
            }
            return true;
        }
    }
}
