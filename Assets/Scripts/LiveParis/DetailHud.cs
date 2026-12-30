using UnityEngine;
using static UnityEngine.Mathf;
using Entry=Haven.DistrictLife.Entry;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool detailCard,indoorPlan;
        int planFloor,detailIndex;
        Entry localSite;
        DistrictLife displayedDistrict;
        void MoreStreets(LiveParisSession s,DistrictLife d,Vector3 center){
            if(displayedDistrict!=d){displayedDistrict=d;localSite=null;indoorPlan=false;}
            if(Button(R(29,388,149,28),"‹   Street life")){detailCard=indoorPlan=false;return;}
            if(Button(R(183,388,157,28),indoorPlan?"Close floor plan":"Indoor routes   ›")){
                if(indoorPlan)indoorPlan=false;
                else{
                    int k=d.Count(54)>0?54:44;
                    var link=d.Visit(k,d.Count(k)/2+detailIndex++*137);
                    if(link!=null){
                        planFloor=link.a;indoorPlan=true;
                        LiveHome();s.tab=0;LiveLook(link.p,144,0,68);center=link.p;
                    }
                }
            }
            int id=s.place.id,kind=id+45;
            string source=id switch{5=>"light points",6=>"street trees",7=>"sidewalks",8=>"cultural sites",9=>"indoor links / edges",10=>"beach sites",_=>"DLD projects"};
            string land=d.Cover(center) switch {10=>"Trees",20=>"Shrubs",30=>"Grass",40=>"Crops",50=>"Built",60=>"Bare",80=>"Water",90=>"Wetland",95=>"Mangrove",_=>"Land"};
            Txt(R(30,418,310,21),$"{d.Count(kind):N0} {source}  ·  {d.Count(48)} runways",13,Mint,true);
            Txt(R(30,439,310,21),$"{d.Count(42):N0} access points  ·  {d.roofs.Count:N0} roofs",12,White);
            string thermal=d.thermal==null?"No thermal scene":$"Surface {d.Heat(center):+0.0;-0.0;0}°C vs median · {d.sceneDate/10000}";
            Txt(R(30,460,310,21),land+"  ·  "+thermal,12,LiveMuted);
            var sea=s.pulse.waves;
            Txt(R(30,481,310,21),sea==null?"Water · sheltered / wind estimate":$"Offshore · {sea.value:0.0} m / {sea.period:0.#} s  ·  {sea.current:0.00} m/s current",12,AirBlue);
            string title=$"{d.ShopCount:N0} matched destinations",detail="Business hours and footfall estimated";
            if(localSite!=null){
                var e=localSite;
                title=e.kind==45?e.a switch{
                    2=>"Accessible parking bay",4=>"Parallel parking",5=>"Angled parking",
                    6=>"Perpendicular parking",_=>"Parking bay"
                }:e.name.Length>0?e.name:source;
                detail=e.kind switch{
                    41 or 49=>(d.Serving(e)?"Open":"Closed")+(e.values?.Length==42?" · mapped hours":" · estimated hours"),
                    50=>$"{(e.a>10?e.a*.1f:6):0.#} m · "+(e.b>0?e.b+" K":"colour estimated"),
                    51=>e.b>0?$"Trunk diameter · {e.b} in":"Trunk size estimated",
                    52=>$"NYC sidewalk · {e.a} surveyed vertices",
                    53=>e.a==1?"Evening destination · estimated":"Daytime destination · estimated",
                    54=>"Tokyo · MLIT survey",
                    55=>"No recent beach report",
                    56=>$"Last published completion · {e.a}%",
                    _=>"Mapped parking · occupancy estimated"};
                if(e.kind==55&&s.pulse.Beach(e.name,s.data.ViewNow) is CityPulse.Row report)
                    detail=(report.value==1?"Green":report.value==2?"Yellow":report.value==3?"Red":"Unknown")+" flag · "+report.source+(report.day>0?" · jellyfish":"");
            }
            Txt(R(30,502,310,21),ParisShort(title,39),13,Gold,true);
            Txt(R(30,523,310,21),ParisShort(detail,46),12,LiveMuted);
            void Go(int column,int k,string name){
                if(!Button(R(29+105*column,548,101,28),name+"   ›"))return;
                int offset=detailIndex++*113;
                var site=k==41?d.Shop(offset):d.Visit(k,offset+d.Count(k)/2);
                if(site==null)return;
                localSite=site;indoorPlan=false;
                if(k==41)StreetLook(d,site);
                else{
                    LiveHome();s.tab=0;LiveLook(site.p,k==56?148:k==55?86:43,29,52);
                    if(k==54){planFloor=site.a;indoorPlan=true;}
                }
            }
            Go(0,41,"Shop");Go(1,45,"Parking");Go(2,kind,"Local");
            if(indoorPlan)LiveIndoorPlan(s,d,center);
        }
        void LiveIndoorPlan(LiveParisSession s,DistrictLife d,Vector3 center){
            var box=R(366,166,346,400);
            BlockInput(box);Fill(box,LiveSurface,10);
            Txt(R(382,175,164,26),"Indoor routes  ·  N ↑",14,White,true);
            if(Button(R(561,175,32,26),"−"))planFloor=Max(-12,planFloor-1);
            Txt(R(597,175,59,26),planFloor<0?"B"+(-planFloor):"L"+planFloor,13,Mint,true,1);
            if(Button(R(659,175,32,26),"+"))planFloor=Min(50,planFloor+1);
            Fill(R(380,211,318,286),Solid(0x101e29),5);
            Vector2 Project(Vector3 p)=>new Vector2(539+(p.x-center.x)*1.04f,354-(p.z-center.z)*1.04f);
            int shown=0;
            foreach(var link in d.DetailNear(center)){
                if(link.kind!=44&&link.kind!=54||link.a!=planFloor)continue;
                var a=Project(link.p);var b=Project(link.q);
                var area=R(384,215,310,278);
                if(!area.Contains(a)||!area.Contains(b))continue;
                var v=b-a;
                bool outline=link.kind==54&&link.b==1;
                var old=GUI.matrix;
                GUI.matrix=old*Matrix4x4.TRS(a,Quaternion.Euler(0,0,Atan2(v.y,v.x)*Rad2Deg),Vector3.one);
                Fill(R(0,-1,v.magnitude,outline?1:3),outline?LiveMuted:link.b>1?Gold:link.b==1?AirBlue:Mint);
                GUI.matrix=old;
                if(!outline&&v.magnitude>5){
                    float t=PingPong((float)(s.data.ViewNow%86400)*(link.b>1?.58f:1.22f)/v.magnitude+link.p.x,1);
                    var dot=a+v*t;
                    Fill(R(dot.x-2,dot.y-2,5,5),White,2);
                }
                if(++shown==350)break;
            }
            if(shown==0)Txt(R(392,335,290,38),"No links here on this floor",13,LiveMuted,true,1);
            Txt(R(383,501,310,23),"Stairs",12,AirBlue,true);
            Txt(R(448,501,240,23),"Escalators",12,Gold,true);
            Txt(R(552,501,135,23),"Walkways",12,Mint,true);
            Txt(R(383,525,318,23),"Estimated walkers · 300 m across",12,LiveMuted);
        }
    }
}
