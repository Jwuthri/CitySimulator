using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Architecture
    {
        public static int Storeys(Tile t){
            if(t.wings.Custom)return t.wings.Tallest;
            if(Catalog.Response(t.kind))return t.kind==Kind.Police?1+t.design+t.quality:1;
            if(Catalog.NewBuilding(t)){
                bool tall=t.design==Catalog.LastDesign(t.kind);
                if(t.kind==Kind.Clinic)return (tall?9:3)+t.quality;
                if(t.kind==Kind.School)return (tall?6:1)+t.quality;
                if(t.kind==Kind.Industry)return tall?2:1;
                return tall?7+Max(1,t.level):Min(3,Max(1,t.level)+1);
            }
            if(t.kind==Kind.Clinic)return (t.design==1?2:t.design==3?7:4)+t.quality;
            if(t.kind==Kind.School)return (t.design==3?4:2)+t.quality;
            return t.kind==Kind.Industry?1:Max(1,t.level)+(t.design>=2 || t.kind==Kind.Offices?2:0)+(t.design==3?2:0);
        }
    }
    internal readonly partial struct Lot
    {
        // One physical model is shared between the map draft, saved district
        // geometry, hit tests, selection outlines and inspector thumbnails.
        public void Designed(Tile t,float width,float depth,CurveParcel parcel=null){
            var plan=t.wings;
            bool medical=t.kind==Kind.Clinic, school=t.kind==Kind.School;
            bool industrial=t.kind==Kind.Industry||t.kind==Kind.Power||t.kind==Kind.Water||Catalog.Response(t.kind), shop=t.kind==Kind.Shops || Catalog.Mixed(t);
            float pitch=WingPlan.Pitch(t.kind);
            Color32 trim=medical?Teal:school?C(0xda834d):industrial?C(0xd48d48):shop?Blue:accent;
            Color32 stone=medical?White:school?C(0xffdb98):industrial?Steel:shop?Ivory:plaster;
            if(industrial&&t.parcel.Active&&Catalog.ServiceSite(t.kind))
                trim=t.kind==Kind.Fire?Red:t.kind==Kind.Police?Blue:t.kind==Kind.Water?Teal:t.kind==Kind.Waste?C(0x427853):Gold;
            if(parcel?.painted==true){
                var paths=new SitePatches(plan.site,width,depth);
                while(paths.Next(SiteUse.Paving,out var pad))Top(pad.center.x,.04f,pad.center.y,pad.width,pad.height,Paving);
            }else B(0,-.22f,0,width-.04f,.51f,depth-.04f,Paving);
            if(Architecture.CanFinish(t)){
                if(Architecture.Civic(t))CivicColours(t,out stone,out trim);
                else trim=Frame(t);
            }
            t.style.Colours(ref stone,ref trim);
            bool crafted=false;
            int roof=0;
            for(int i=1;i<plan.Count;i++)
                if(plan[i].floors>plan[roof].floors)roof=i;
            for(int i=0;i<plan.Count;i++){
                var wing=plan[i];
                var r=wing.Rect(width,depth);
                bool entrance=r==plan.Entrance(width,depth);
                float gap=entrance&&Architecture.CanFinish(t)?Min(4.3f,r.width*.7f):0;
                if(entrance&&plan.Count==1&&Dwelling(t,r,wing.floors,pitch,r.yMin+depth*.5f,
                    Min(width*.5f-Abs(r.center.x)-r.width*.5f,depth*.5f-r.yMax))){
                    crafted=true;continue;
                }
                Wing(t,r.center.x,r.center.y,r.width-.08f,r.height-.08f,wing.floors,pitch,
                    i%2==0?stone:Shade(stone,.935f),trim,true,0,r.width-.08f,gap,i==roof);
                if(t.build>0)for(float x=r.xMin+.3f;x<r.xMax;x+=3)
                    B(x,wing.floors*pitch*.5f,r.yMin-.26f,.1f,pitch*wing.floors,.1f,Steel);
            }
            var entry=plan.Entrance(width,depth);
            float cx=entry.center.x,z=entry.yMin,door=Min(4.3f,entry.width*.7f);
            float length=depth*.5f+z;
            Path(cx,z-length*.5f,crafted?1.85f:door+.36f,length);
            if(!crafted&&Architecture.CanFinish(t)&&Grid.Zoned(t.kind))FrontDoor(t,entry,pitch,trim);
            else if(Architecture.CanFinish(t)&&Architecture.Civic(t))CivicDoor(t,cx,z,door,pitch,trim);
            else if(!crafted){
                B(cx,1.4f,z-.15f,door,2.8f,.39f,Ink);
                B(cx,1.32f,z-.37f,door*.82f,2.62f,.12f,Glass);
                B(cx,1.32f,z-.46f,.14f,2.62f,.1f,White);
                B(cx,2.88f,z-.45f,door+.38f,.28f,.99f,medical?Red:trim);
                if(industrial&&t.parcel.Active&&Catalog.ServiceSite(t.kind)&&door>=2){
                    B(cx,2.88f,z-.94f,door+.24f,.54f,.1f,trim);
                    if(Fine)StoreSign(cx,2.88f,z-1,t.kind==Kind.Fire?"FIRE":t.kind==Kind.Police?"POLICE":
                        t.kind==Kind.Water?"WATER":t.kind==Kind.Waste?"WASTE":"POWER",.07f);
                }
            }
            if(plan.site.Active){
                PaintedYard(t,width,depth,pitch,stone,trim,parcel);
                PropertyGrounds(t,width,depth,parcel,stone,trim,crafted);
                return;
            }
            // Leave the entrance walk and occupied areas clear of landscaping.
            for(float px=3-width*.5f;px<=width*.5f-3;px+=6)
            for(float pz=3-depth*.5f;pz<=depth*.5f-3;pz+=6){
                if(pz<=z+2 && Abs(px-cx)<door*.5f+2)continue;
                bool clear=true;
                for(int i=0;i<plan.Count;i++){
                    var r=plan[i].Rect(width,depth);
                    if(px>r.xMin-2.4f && px<r.xMax+2.4f && pz>r.yMin-2.4f && pz<r.yMax+2.4f){clear=false;break;}
                }
                if(!clear)continue;
                int tag=77+RoundToInt(px*73+pz*13);
                Top(px,.06f,pz,5.5f,5.5f,Lawn);
                if(Pick(tag,4)!=0)Tree(px,pz,3.7f+Pick(tag+7,3),tag);
                else if(Fine)Bench(V(px,.09f,pz),90);
            }
        }
    }
}
