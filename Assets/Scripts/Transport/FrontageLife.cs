using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Bind visitors to the existing day roster. Nothing here creates
        // citizens, new trips, deliveries, stock or additional fares.
        readonly List<Delivery> unloading=new();
        readonly List<Vector3> courierPoints=new();
        readonly Geo detail=new();
        // Local spill from the nearest powered shop doors, including their
        // orientation. Restrict light to the public side of the facade.
        readonly Vector4[] shopLights=new Vector4[6],shopNormals=new Vector4[6];
        static readonly int glowCount=Shader.PropertyToID("_ShopCount"),
            glowPositions=Shader.PropertyToID("_ShopLights"),glowNormals=Shader.PropertyToID("_ShopNormals");
        int activeShops;
        void ShopLight(Vector3 door,Vector3 outside,float intensity,bool cafe){
            float distance=(eye-door).sqrMagnitude;
            if(distance>45*45||intensity<=.01f)return;
            int limit=frameCost>.022f?3:shopLights.Length;
            int i=Min(activeShops,limit);
            while(i>0&&distance<shopNormals[i-1].w){
                if(i<limit){shopLights[i]=shopLights[i-1];shopNormals[i]=shopNormals[i-1];}
                --i;
            }
            if(i>=limit)return;
            shopLights[i]=new Vector4(door.x,door.y+1.68f,door.z,intensity*(1-InverseLerp(27*27,45*45,distance)));
            shopNormals[i]=new Vector4(outside.x,outside.z,cafe?1:0,distance);
            activeShops=Min(activeShops+1,limit);
        }
        Mesh shopMotion;
        internal float Rain,Snow,Film;
        // Only the door lighting and blinds follow the daylight preview.
        // All trips, visitors and door movement stay on simulation time.
        internal float FrontLightHour=10.5f;
        internal static float Shutter(Tile t,in Operations shift,float lightHour){
            if(!t.power||shift.Bankrupt||shift.lastShift<=shift.firstShift)return 1;
            float from=shift.firstShift*.25f,to=shift.lastShift*.25f;
            return Max(1-InverseLerp(from-.25f,from,lightHour),InverseLerp(to-.25f,to,lightHour));
        }
        readonly List<(int road,float end)> repairs=new();
        internal void MarkResurfaced(int road,float time){
            if(repairs.Count>=512){
                var old=repairs[0];
                if(workWindows.TryGetValue(old.road,out var until)&&until==old.end)workWindows.Remove(old.road);
                repairs.RemoveAt(0);
            }
            float end=sim.State.Day*24+time+.75f;
            workWindows[road]=end;repairs.Add((road,end));
            Conditions.Works(workWindows,sim.Tiles,sim.State.Day*24+time);
        }
        void ParkingGates(float minute){
            int budget=frameCost>.026f?3:9;
            foreach(var lot in Parking.facilities){
                if(!lot.Public||lot.id==Draft||lot.usable<=0||lot.bays.Count==0||
                   (eye-lot.center).sqrMagnitude>110*110||!GeometryUtility.TestPlanesAABB(planes,new Bounds(lot.center,new Vector3(lot.width+lot.depth,12,lot.depth+lot.width))))continue;
                var path=lot.bays[0].drive;
                if(path==null)continue;
                // Occupied stalls and reserved approaches both count towards the
                // live capacity sign. Open just before a vehicle reaches the throat.
                int used=lot.Visitors(minute);
                float opening=0;
                foreach(var stay in lot.stays){
                    if(stay.Here(minute))used++;
                    else if(minute>=stay.Approach&&minute<stay.arrival||minute>=stay.departure&&minute<stay.Clear)used++;
                    float seconds=Min(Abs(minute-stay.Approach),Abs(minute-stay.Clear))*60;
                    opening=Max(opening,1-SmoothStep(0,1,InverseLerp(3,5,seconds)));
                    if(minute>=stay.Approach&&minute<stay.arrival||minute>=stay.departure&&minute<stay.Clear)opening=1;
                }
                var frame=C(0x293942);
                var lamp=used>=lot.usable?C(0xe94631,112):C(0x36ec9b,112);
                detail.origin=lot.center;detail.yaw=lot.yaw;
                float sx=1.7f-lot.width*.5f,sz=.78f-lot.depth*.5f;
                detail.Box(sx,2.08f,sz,1.75f,.32f,.1f,frame);
                for(int j=0;j<5;j++)detail.Box(sx+(j-2)*.32f,2.08f,sz-.06f,.26f,.175f,.03f,
                    used>=lot.usable||j*lot.usable<5*(lot.usable-used)?lamp:C(0x415361));
                detail.origin=path.Point(6.48f);
                detail.Box(-1.86f,.56f,0,.33f,1.12f,.36f,frame);
                detail.Box(-1.86f,1.14f,0,.27f,.13f,.3f,opening>.8f?C(0x32ebaa,110):C(0xfa5829,112));
                // Retract horizontally to keep the arm below a low garage ceiling.
                float length=3.46f*(1-opening);
                if(length>.05f){
                    detail.Box(-1.74f+length*.5f,.91f,0,length,.114f,.11f,C(0xfff6dc));
                    for(float x=.19f;x<length-.09f;x+=.51f)
                        detail.Box(-1.74f+x,.91f,0,.17f,.118f,.115f,C(0xd4402e));
                }
                if(--budget==0)break;
            }
        }

        void RepairMarkers(Vector3 target){
            float now=sim.State.Day*24+hour;
            int drawn=0;
            for(int j=repairs.Count-1;j>=0;j--){
                var (road,end)=repairs[j];
                if(now>=end||now<end-.75f||sim.Tiles[road].kind!=Kind.Road||sim.Tiles[road].age>1){
                    if(workWindows.TryGetValue(road,out var stamp)&&stamp==end)workWindows.Remove(road);
                    repairs.RemoveAt(j);continue;
                }
                if(!workWindows.TryGetValue(road,out var current)||current!=end)continue;
                var center=Pos(road%N,road/N);
                if(drawn>=12||(target-center).sqrMagnitude>95*95)continue;
                int dir=Streets.CurbDirection(sim.Tiles,road);
                if(dir<0||!GeometryUtility.TestPlanesAABB(planes,new Bounds(center,Vector3.one*18)))continue;
                detail.origin=center;detail.yaw=90*dir;
                for(int i=-1;i<=1;i++){
                    var p=new Vector3(5.94f,.12f,i*3.8f);
                    detail.Box(p,new Vector3(.31f,.055f,.31f),C(0x343437));
                    detail.Cylinder(p,.143f,.47f,C(0xfe6425),7,.028f);
                    detail.Cylinder(p+Vector3.up*.23f,.094f,.067f,C(0xfff2df),7,.078f);
                }
                // A guarded patch curing over the same 45-minute repair window.
                if((target-center).sqrMagnitude<64*64){
                    var steel=C(0x39424a);
                    float cure=Clamp01(1-(end-now)/.75f);
                    detail.Box(6.19f,.129f,0,.63f,.025f,6.85f,cure<.6f?C(0x302f31):C(0x414348));
                    for(int side=-1;side<=1;side+=2){
                        float z=side*3.09f;
                        for(int foot=-1;foot<=1;foot+=2){
                            float x=6.17f+foot*.28f;
                            detail.Box(x,.18f,z,.16f,.09f,.49f,steel);
                            detail.Box(x,.58f,z,.06f,.82f,.064f,steel);
                        }
                        detail.Box(6.17f,.83f,z,.88f,.23f,.065f,C(0xfff0df));
                        for(int k=-1;k<=1;k++)
                            detail.Beam(new Vector3(6.10f+k*.28f,.76f,z),new Vector3(6.24f+k*.28f,.90f,z),.09f,C(0xdc421b));
                        bool flash=Sin((float)(CitySecond%60)*5.76f+side*1.57f)>0;
                        detail.Cylinder(new Vector3(6.17f,.955f,z),.081f,.13f,flash?C(0xffb233,128):C(0xa64a18),8);
                    }
                }
                var rot=Quaternion.Euler(0,dir*90,0);
                DrawTrafficMarshal(center+rot*new Vector3(4.82f,.13f,-4.19f),rot*Vector3.back,StopBoard(road,hour*3600),road,false);
                drawn++;
            }
        }
        void ScheduleFronts(){
            IndexVisits();unloading.Clear();
            for(int i=0;i<sim.DeliveryCount;i++){
                var d=sim.DeliveryAt(i);
                if(d.Cases>0)unloading.Add(d);
            }
            unloading.Sort((a,b)=>a.Unload!=b.Unload?a.Unload.CompareTo(b.Unload):a.Shop.CompareTo(b.Shop));
        }
        // Eight-metre bins cover the two-metre door sensor with at most four
        // lookups. Wrapped cells are safe because the final test is in world space.
        readonly int[] doorBins=new int[32*32];
        int[] nextWalker=new int[DrawCapacity];
        static int DoorBin(int x,int z)=>(x&31)+((z&31)<<5);
        void IndexWalkers(){
            System.Array.Clear(doorBins,0,doorBins.Length);
            if(nextWalker.Length<Street.Count)System.Array.Resize(ref nextWalker,Street.Items.Length);
            for(int i=0;i<Street.Count;i++){
                ref var a=ref Street.Items[i];
                if(!a.Person)continue;
                int bin=DoorBin(FloorToInt(a.Position.x/8),FloorToInt(a.Position.z/8));
                nextWalker[i]=doorBins[bin];doorBins[bin]=i+1;
            }
        }
        float DoorOpening(Vector3 door){
            float nearest=3.6f;
            int right=FloorToInt((door.x+2)/8),far=FloorToInt((door.z+2)/8);
            for(int z=FloorToInt((door.z-2)/8);z<=far;z++)
            for(int x=FloorToInt((door.x-2)/8);x<=right;x++)
            for(int k=doorBins[DoorBin(x,z)];k>0;k=nextWalker[k-1])
                nearest=Min(nearest,(Street.Items[k-1].Position-door).sqrMagnitude);
            return 1-InverseLerp(.7f,3.6f,nearest);
        }
        // Machinery is assembled into the same dynamic mesh as shutters and freight.
        // The fitted building plate keeps moving parts inside angled properties.
        // Street strips have a perimeter but no free-lot triangle cache.
        static bool WithinSite(CurveParcel plot,Vector3 point){
            if(plot.ring==null||plot.ring.Length<3)return false;
            bool inside=false;
            var a=plot.Point(plot.ring.Length-1);
            for(int i=0;i<plot.ring.Length;i++){
                var b=plot.Point(i);
                if((a.z>point.z)!=(b.z>point.z)&&
                   point.x<a.x+(b.x-a.x)*(point.z-a.z)/(b.z-a.z))inside=!inside;
                a=b;
            }
            return inside;
        }
        bool SitePlant(int lot,in Tile t){
            int stage=Catalog.Stage(t);
            if(stage>=3||t.kind<Kind.Homes||t.kind==Kind.Park)return false;
            bool parcel=t.parcel.Active;
            var center=parcel?t.parcel.Center:Footprint.At(lot,t).Center;
            if((center-eye).sqrMagnitude>145*145||
               !GeometryUtility.TestPlanesAABB(planes,new Bounds(center+Vector3.up*6,Vector3.one*23)))return false;
            int yaw=HarborView.SiteFacing(sim.Tiles,lot,t);
            float width=t.SiteWidth(yaw),depth=t.SiteDepth(yaw);
            if(width<5.8f||depth<6)return false;
            var q=Quaternion.Euler(0,yaw,0);
            float seconds=(float)(CitySecond%86400);
            float phase=(hour>=7&&hour<18&&Rain<.8f?seconds:0)*.61f+lot%31;
            var g=detail;
            // The district owns the tracked plant and the climbing crane.
            // Keep the banksman at the entrance and the mixer off the slab.
            if(!parcel&&Zoned(t.kind)&&!Architecture.CustomModel(t)&&t.walkEdges==0&&
                hour>=7&&hour<18&&Rain<.8f&&(center-eye).sqrMagnitude<85*85){
                g.origin=center+q*new Vector3(-2.49f,.085f,-depth*.5f+(stage==0?-.42f:.89f));
                g.yaw=yaw+18;
                SignalCrew(g,phase,stage);
            }
            if(stage==1&&(width<12||depth<13||t.walkEdges!=0)&&width>9&&depth>9&&(center-eye).sqrMagnitude<54*54){
                var pos=center+q*new Vector3(-width*.28f,.13f,-depth*.5f+.98f);
                if(!parcel||ParcelBook.For(sim.Tiles).sites.TryGetValue(lot,out var work)&&
                    WithinSite(work,pos-q*Vector3.forward*.72f)&&WithinSite(work,pos+q*Vector3.right*.58f)){
                    g.origin=pos;g.yaw=yaw+27;Mixer(g,phase);
                }
            }
            if(stage!=2||!parcel&&!Architecture.CustomModel(t)&&Architecture.ModelLevel(t)<=2)return true;
            var yellow=C(0xe7a12c);var steel=C(0x465260);var rubber=C(0x222932);
            {
                // Material hoist along the street-facing edge.
                float top=Min(11.8f,Max(1,Architecture.Storeys(t))*3.15f);
                g.origin=center+q*new Vector3(width*.29f,.13f,-depth*.5f+.83f);g.yaw=yaw;
                if(parcel&&ParcelBook.For(sim.Tiles).sites.TryGetValue(lot,out var plot)&&
                   plot.Envelope(t) is BlockEnvelope block){
                    top=.96f+WingPlan.Pitch(t.kind)*Min(Max(1,t.wings.Tallest),3);
                    // The slab can extend past the fitted rectangle on a bend.
                    // Mount to a real wall and test the outer corners of the cage.
                    float best=0;
                    foreach(var wall in block.walls){
                        var span=wall.b-wall.a;
                        float length=span.magnitude;
                        float score=length+(wall.front?100:0);
                        if(length<2.1f||score<=best)continue;
                        var tangent=span/length;
                        var normal=new Vector2(tangent.y,-tangent.x);
                        var point=(wall.a+wall.b)*.5f+normal*.82f;
                        if(block.Inside(point))continue;
                        var at=center+q*new Vector3(point.x,.13f,point.y);
                        var edge=q*new Vector3(tangent.x,0,tangent.y)*.88f;
                        var end=at+q*new Vector3(normal.x,0,normal.y)*.58f;
                        if(!WithinSite(plot,end+edge)||!WithinSite(plot,end-edge)||!WithinSite(plot,end))continue;
                        best=score;g.origin=at;g.yaw=yaw+Atan2(-tangent.y,tangent.x)*Rad2Deg;
                    }
                    if(best==0)return false;
                }
                for(int s=-1;s<=1;s+=2)g.Box(.72f*s,top/2,0,.095f,top,.12f,steel);
                g.Box(0,top,0,1.69f,.21f,.36f,yellow);
                float y=.2f+(top-1.37f)*SmoothStep(0,1,.5f+.58f*Sin(phase*.43f));
                g.Box(0,y,0,1.44f,.14f,1.12f,yellow);
                g.Box(0,y+.38f,0,1.11f,.64f,.86f,C(0xb17d52));
                for(int s=-1;s<=1;s+=2){
                    g.Box(.4f*s,y+.38f,0,.055f,.68f,.89f,rubber);
                    g.Box(.61f*s,(top+y)*.5f,0,.033f,top-y,.033f,steel);
                }
            }
            return true;
        }
        void ShopDisplay(int lot,bool office,int brand){
            var g=detail;
            string trade=BuildingNames.TradeWord(StyleSeed(lot%N,lot/N));
            int type=office?1:trade switch{
                "FLORA"=>4,"BOOKS"=>5,"MARKET" or "DELI" or "BAKERY"=>3,
                "SALON"=>2,_=>0
            };
            if(!office&&brand!=0&&Adaptable(sim.Tiles[lot]))type=FirmNames.Sign(brand) switch{
                "Flowers"=>4,"Books" or "Records"=>5,"Market" or "Deli" or "Bakery" or "Grocer" or "Cheese"=>3,
                "Salon" or "Barber"=>2,_=>0
            };
            var enamel=C(type switch{0=>0x914329,1=>0x203954,2=>0x196955,3=>0x995639,4=>0x445943,_=>0x41415a});
            var ivory=C(0xffedc3,72);
            // Projecting double-sided sign, readable along the pavement.
            g.Box(-1.45f,2.92f,-.46f,.065f,.066f,.89f,C(0x29282a));
            g.Box(-1.45f,2.55f,-.56f,.112f,.65f,.64f,enamel);
            if(type==2){
                for(int i=-2;i<=2;i++)
                    g.Box(-1.45f,2.55f+i*.085f,-.56f,.13f,.063f,.174f,i%2==0?ivory:C(0xc84a42));
            }else if(type==0){
                g.Box(-1.45f,2.51f,-.56f,.13f,.19f,.29f,ivory);
                g.Box(-1.45f,2.38f,-.56f,.13f,.035f,.41f,ivory);
                for(int j=-1;j<=1;j++)g.Box(-1.45f,2.7f,-.56f+j*.083f,.13f,.1f,.027f,ivory);
            }else for(int j=-1;j<=1;j++)g.Box(-1.45f,2.54f,-.56f+j*.13f,.13f,.39f-Abs(j)*.1f,.069f,ivory);
            // The existing market rotates sites weekly. Bring the stalls
            // to wider parcel shops on the last two days of each week.
            if(!office&&type==3&&sim.State.Day%7>=5&&hour>=8&&hour<18&&Rain<.45f&&
               Lot.StreetRenovation(sim.Tiles[lot])&&sim.Tiles[lot].people>0&&
               sim.Tiles[lot].parcel.Width>8){
                cover?.Roof(g.WorldPoint(new Vector3(-2,2.38f,-.57f)),Quaternion.Euler(0,g.yaw,0)*Vector3.right,.77f,.49f);
                for(int s=-1;s<=1;s+=2)g.Box(-2+s*.66f,1.21f,-.68f,.052f,2.37f,.052f,enamel);
                for(int j=-3;j<=3;j++)
                    g.Box(-2+j*.22f,2.38f,-.57f,.221f,.122f,.98f,(j&1)==0?ivory:enamel);
                g.Box(-2,.53f,-.54f,1.46f,.86f,.59f,C(0x885738));
                for(int j=-1;j<=1;j++){
                    g.Box(-2+j*.47f,1,-.54f,.45f,.125f,.55f,C(0xc1945c));
                    for(int k=-1;k<=1;k++)
                        g.Cylinder(new Vector3(-2+j*.47f+k*.124f,1.05f,-.56f),.068f,.14f,
                            C(j==0?0xda5839:j==1?0x7d9a49:0xffb440),6,.047f);
                }
                return;
            }
            if(type<3)return;
            Vector3 held=default;
            bool reading=type!=4&&ReadLabel(lot,out held);
            // Recessed display shelves on the wall outside the sliding door sweep.
            for(int row=0;row<2;row++){
                float y=.71f+.37f*row;
                g.Box(-1.98f,y,-.16f,.94f,.051f,.29f,enamel);
                for(int j=-2;j<=2;j++){
                    float x=-1.98f+j*.167f;
                    float h=.14f+.033f*((lot+j+row)%4);
                    if(type==4){
                        g.Cylinder(new Vector3(x,y+.03f,-.17f),.062f,.12f,C(0xb47555),6,.08f);
                        g.Cylinder(new Vector3(x,y+.15f,-.17f),.088f,h*.7f,C(0x53783e),6,.023f);
                    }else{
                        var at=reading&&j==0&&row==1?held:new Vector3(x,y+.03f+h*.5f,-.165f);
                        g.Box(at,new Vector3(.14f,h,.166f),
                            (j+row)%2==0?C(type==3?0xda9a4c:0x586f87):C(type==3?0x98552a:0xb57056));
                        if(j==0&&row==1)g.Box(at-Vector3.forward*.085f,new Vector3(.116f,.054f,.006f),C(0xf4dfbb));
                    }
                }
            }
        }
        // The central seat shares the two fixed seats' support beam. Its
        // 1.65 m suspension follows the simulation clock, including pause.
        bool SwingTime(int lot,Tile t,BlockEnvelope shape,float minute){
            if(!shape.court||shape.gardenRadius<=4.4f||t.kind!=Kind.Homes||Rain>.26f||
               t.people<2||hour<7||hour>=20||ExtraPeople+2>extraLimit)return false;
            var q=Quaternion.Euler(0,t.parcel.yaw,0);
            var pivot=t.parcel.Center+q*new Vector3(shape.garden.x,2.34f,shape.garden.y-2.88f);
            if((eye-pivot).sqrMagnitude>77*77||!GeometryUtility.TestPlanesAABB(planes,new Bounds(pivot,Vector3.one*5)))return false;
            int start=FloorToInt(minute/24)*7;
            for(int k=0;k<Min(12,t.people);k++){
                int slot=(start+k)%t.people;
                if(!sim.TryResident(lot,slot,out var kid)||kid.Age<4||kid.Age>12||!Available(ref kid,lot))continue;
                var kin=sim.Family(kid.Id);
                for(int pass=0;pass<2;pass++){
                    int id=pass==0?kin.Parent:kin.OtherParent;
                    if(id<=0||!sim.ScheduledById(id,out var adult,out int member)||adult.Home!=lot||
                       adult.Age<18||!Available(ref adult,lot))continue;
                    float phase=(float)(CitySecond%3600)*Sqrt(9.81f/1.65f)+kid.Id%17;
                    float theta=.39f*Sin(phase);
                    var basePoint=pivot+q*new Vector3(0,-1.65f*Cos(theta),1.65f*Sin(theta));
                    var rider=PersonAt(kid,slot,lot,StreetActivity.Swing,basePoint-Vector3.up*.42f,q*Vector3.forward);
                    rider.Partner=adult.Id;rider.GardenSeat=true;
                    var watch=pivot+q*new Vector3(1.24f,-2.24f,1.72f);
                    var guardian=PersonAt(adult,member,lot,StreetActivity.WatchingSwing,watch,
                        q*new Vector3(-.57f,0,-.82f));
                    if(!PlacePerson(rider))return false;
                    guardian.Partner=kid.Id;PlacePerson(guardian);
                    detail.origin=Vector3.zero;detail.yaw=0;
                    var across=q*Vector3.right*.27f;
                    for(int side=-1;side<=1;side+=2)
                        detail.Beam(pivot+across*side,basePoint+across*side,.026f,C(0x425058));
                    detail.Box(basePoint,new Vector3(.58f,.079f,.32f),C(0xca5733),t.parcel.yaw);
                    return true;
                }
            }
            return false;
        }

        // Set out the rug only while a park visitor is scheduled here. The
        // outer lawn of corner 3 stays outside both the ring and the cross paths.
        void ParkPicnic(int lot,Tile t,float minute){
            if(!firstVisit.TryGetValue(lot,out int cursor))return;
            int visitor=-1;
            for(int i=0;cursor!=0&&i<60;i++){
                var v=visits[cursor-1];cursor=v.previous;
                if(v.activity!=StreetActivity.Park||minute<v.start||minute>=v.end)continue;
                visitor=v.person;break;
            }
            if(visitor<0)return;
            int seed=StyleSeed(lot%N,lot/N);
            float yaw=HarborView.SiteFacing(sim.Tiles,lot,t)-90*((Lot.Hash(seed,631)+3)&3);
            detail.origin=Footprint.At(lot,t).Center+Quaternion.Euler(0,yaw,0)*new Vector3(4.23f,.095f,-6.88f);
            detail.yaw=yaw+((seed&7)-3)*2;
            var checkedCloth=C((visitor&1)==0?0x995149:0x416c79);
            var linen=C(0xe1d3b1);
            detail.Box(0,0,0,1.93f,.021f,1.26f,checkedCloth);
            for(int j=-1;j<=1;j+=2){
                detail.Box(.82f*j,.015f,0,.07f,.012f,1.26f,linen);
                detail.Box(0,.023f,.5f*j,1.92f,.009f,.035f,linen);
            }
            // Wicker hamper, straps, flask and an open paperback.
            var cane=C(0xb47a42);var hide=C(0x634231);
            detail.Box(.62f,.159f,-.21f,.43f,.28f,.31f,cane);
            detail.Box(.62f,.319f,-.21f,.46f,.044f,.34f,linen);
            for(int j=-1;j<=1;j+=2){
                detail.Box(.62f+j*.134f,.184f,-.21f,.042f,.339f,.35f,hide);
                detail.Box(.62f+j*.09f,.399f,-.21f,.028f,.12f,.031f,hide);
                detail.Box(-.53f+j*.092f,.042f,.19f,.176f,.052f,.262f,linen,-6*j);
            }
            detail.Box(.62f,.46f,-.21f,.21f,.032f,.032f,hide);
            detail.Cylinder(new Vector3(.24f,.012f,-.32f),.061f,.324f,C(0x355854),7);
            detail.Cylinder(new Vector3(.24f,.336f,-.32f),.054f,.057f,linen,7);
            detail.Cylinder(new Vector3(.43f,.013f,.21f),.134f,.038f,linen,8);
            for(int j=0;j<3;j++)
                detail.Cylinder(new Vector3(.35f+.071f*j,.05f,.18f+.062f*(j&1)),.046f,.072f,
                    C(j==1?0xa5422e:0xe79227),6,.039f);
            detail.origin=Vector3.zero;detail.yaw=0;
        }

        void Streetside(Camera camera,Vector3 target){
            detail.Clear();
            Labels=Meals=WindowVisits=DoorVisitors=Inspecting=0;
            shelterCount=marketTrucks=0;
            if(material==null)return;
            var plots=ParcelBook.For(sim.Tiles);
            float minute=hour*60;
            int added=0,machines=frameCost>.026f?2:6,displays=frameCost>.026f?6:18;
            bool Near(int lot)=>lot!=Draft&&plots.sites.ContainsKey(lot)&&
                (sim.Tiles[lot].parcel.Center-target).sqrMagnitude<145*145&&
                (sim.Tiles[lot].parcel.Center-eye).sqrMagnitude<205*205;
            int range=9,x0=RoundToInt(target.x/Size),z0=RoundToInt(target.z/Size);
            int left=Max(0,x0-range),right=Min(N-1,x0+range),near=Max(0,z0-range),far=Min(N-1,z0+range);
            CivicActivity(left,right,near,far,(int)minute);
            const int limit=48;
            for(int z=near;z<=far&&added<limit;z++)
            for(int x=left;x<=right&&added<limit;x++){
                int lot=Index(x,z);
                ref var t=ref sim.Tiles[lot];
                if(t.build>0){
                    if(machines>0&&lot!=Draft&&t.lotParent==0&&!t.mapped&&SitePlant(lot,t))machines--;
                    continue;
                }
                if(!t.parcel.Active&&lot!=Draft&&t.lotParent==0&&t.level>0&&
                   (t.kind==Kind.Shops||Catalog.Mixed(t)||t.condition.daysLeft>0)&&(Pos(x,z)-eye).sqrMagnitude<60*60){
                    bool retail=t.kind==Kind.Shops||Catalog.Mixed(t);
                    var report=retail?sim.Report(lot):default;
                    if(t.condition.daysLeft>0||report.Home!=0||ShopChange(report,sim.State.Day)!=0){
                        int road=Access!=null?Access(lot):sim.Frontage(lot);
                        if(road>=0){
                            detail.origin=sim.Geometry.Doorstep(lot,road);
                            var v=detail.origin-Curves.Center(sim.Tiles,road);
                            detail.yaw=Atan2(v.x,v.z)*Rad2Deg;
                            ChangingFront(lot,t,report,retail,minute);
                        }
                    }
                }
                if(t.kind==Kind.Park&&t.design==1&&t.walkEdges==0&&!t.mapped&&!t.parcel.Active&&
                   !t.gardenShut&&t.lotParent==0&&lot!=Draft&&Rain<.18f&&Snow<.1f&&hour>=9&&hour<19&&
                   (Pos(x,z)-eye).sqrMagnitude<58*58&&!Architecture.CustomModel(t))
                    ParkPicnic(lot,t,minute);
                if(t.kind==Kind.Shops&&t.level>0&&t.lotParent==0&&lot!=Draft&&marketTrucks<2&&
                   (Pos(x,z)-eye).sqrMagnitude<53*53&&StreetLunch(lot,t,minute))continue;
                if(t.kind==Kind.Shops&&t.design==4&&t.lotParent==0&&lot!=Draft&&displays>0&&
                   (Pos(x,z)-eye).sqrMagnitude<56*56&&GeometryUtility.TestPlanesAABB(planes,new Bounds(Pos(x,z),Vector3.one*27))){
                    int street=Access!=null?Access(lot):sim.Frontage(lot);
                    if(street>=0){
                        var entry=sim.Geometry.Doorstep(lot,street);
                        var facing=Curves.Center(sim.Tiles,street)-entry;facing.y=0;
                        if(facing.sqrMagnitude>2){
                            facing.Normalize();
                            MarketStand(lot,entry,new Vector3(-facing.z,0,facing.x),facing,1-Shutter(t,sim.Report(lot),hour));
                            displays--;
                        }
                    }
                }
                if(!Near(lot)||t.people==0)continue;
                if(hour<6||hour>=22)continue;
                var shape=plots.sites[lot].Envelope(t);
                if(shape==null)continue;
                if(SwingTime(lot,t,shape,minute)){added+=2;continue;}
                int companion=0;
                for(int seat=0;seat<2;seat++){
                    if(occupancy>=DrawCapacity-1||Street.Count>=DrawCapacity-1)break;
                    int slot=seat;
                    if(t.level<1||t.people<=seat)continue;
                    slot=(seat+FloorToInt(minute/42)*2)%t.people;
                    if(companion>0){
                        if(!sim.ScheduledById(companion,out var other,out slot)||other.Home!=lot)continue;
                    }
                    if(!sim.TryResident(lot,slot,out var c)||!Available(ref c,lot)||c.CurrentOuting(hour).Valid)continue;
                    var q=Quaternion.Euler(0,t.parcel.yaw,0);
                    var origin=t.parcel.Center;
                    Vector3 World(Vector2 p,float y)=>origin+q*new Vector3(p.x,y,p.y);
                    float shift=Repeat(minute+lot*7,42);
                    var a=new StreetActor{Kind=StreetKind.Walker,Id=c.Id,Key=c.Id,Home=c.Home,Slot=slot,
                        Tile=lot,VisitLot=lot,Style=StreetActor.Look(c),Network=-1,Line=-1,GardenStop=true};
                    float gait=0;
                    a.Activity=StreetActivity.Garden;
                    // Only people currently at home can appear here. Reuse the
                    // rendered stepping stones, clear of furniture and the drive.
                    var parcel=plots.sites[lot];
                    if(Rain<.18f&&Snow<.1f&&seat==0&&shift>=18&&shift<35&&hour>=8&&hour<20&&
                       Lot.TerraceSpace(shape,t,parcel,out float rearStart)){
                        int hand=Lot.Hash(StyleSeed(x,z),38549)%2==0?-1:1;
                        float phase=Clamp01((shift-18)/17);
                        float step=1+seat+((c.Id&1)==0?1:0);
                        float u=Lot.GardenWalk(hand,parcel.FrontMetres*.5f-.25f,step);
                        a.Position=World(new Vector2(u,rearStart+.36f+step*.68f),.09f);
                        a.Forward=q*new Vector3(hand,0,Cos(phase*PI)*.38f).normalized;
                    }else if(Rain<.35f&&shape.gardenRadius>2.7f&&(shift>=23||!shape.hasBalcony)){
                        float turn=minute*4+lot+seat*.49f;
                        float radius=shape.court&&shape.gardenRadius>4.4f&&t.kind==Kind.Homes?1.42f:Min(shape.gardenRadius*.77f,4.9f);
                        if(shape.beds!=0)radius=Min(radius,Min(shape.gardenRadius,6)*.54f-.83f);
                        a.Position=World(shape.garden+new Vector2(Cos(turn),Sin(turn))*radius,.09f);
                        a.Forward=q*new Vector3(-Sin(turn),0,Cos(turn));
                        a.GardenStop=false;gait=Repeat(turn*radius,150)*5;
                    }else if(seat==0&&Rain<.7f&&shape.hasBalcony&&shift<23){
                        a.Activity=StreetActivity.Balcony;a.Position=World(shape.balcony,shape.balconyHeight);
                        a.Forward=q*new Vector3(shape.balconyNormal.x,0,shape.balconyNormal.y);
                    }else continue;
                    if(companion>0)a.Partner=Street.Items[Street.Count-1].Id;
                    if(!PlacePerson(a,gait))continue;
                    if(companion>0)Street.Items[Street.Count-2].Partner=c.Id;
                    added++;
                    if(seat==0&&a.Activity==StreetActivity.Garden&&!a.GardenStop){
                        var family=sim.Family(c.Id);
                        companion=c.Age<18?family.Parent:family.FirstChild!=0?family.FirstChild:family.Spouse;
                    }
                }
            }
            bool indexed=false;
            // Slide the two leaves apart when an approaching pedestrian
            // reaches the measured doorstep. Close shop shutters at night.
            for(int z=near;z<=far;z++)
            for(int x=left;x<=right;x++){
                int lot=Index(x,z);
                if(!Near(lot))continue;
                ref var t=ref sim.Tiles[lot];
                if(t.build!=0||t.level==0)continue;
                var shape=plots.sites[lot].Envelope(t);
                if(shape==null)continue;
                var rot=Quaternion.Euler(0,t.parcel.yaw,0);
                if(shape.hasCafe&&LiveTerrace(t)||shape.hasBalcony&&Adaptable(t))
                    Furnish(lot,t,shape,rot);
                var door=t.parcel.Center+rot*new Vector3(shape.doorX,0,shape.doorZ);
                if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(door+Vector3.up*1.5f,Vector3.one*4)))continue;
                if(!indexed){IndexWalkers();indexed=true;}
                float open=DoorOpening(door);
                detail.origin=door;detail.yaw=t.parcel.yaw+shape.doorAngle;
                bool shop=t.kind==Kind.Shops||Catalog.Mixed(t);
                var report=shop?sim.Report(lot):default;
                ChangingFront(lot,t,report,shop,minute);
                float blind=shop?Shutter(t,report,FrontLightHour):0;
                if(shop&&Lot.StreetRenovation(t)&&!Catalog.Office(t))RainAwning(lot,shape,blind);
                if(shop&&blind<.1f&&Lot.StreetRenovation(t))
                    open=Max(open,DoorVisit(lot,door,detail.yaw,minute));
                bool lit=shop&&blind<.99f;
                if(lit&&lampsOn)ShopLight(door,Quaternion.Euler(0,detail.yaw,0)*Vector3.back,
                    (1-blind)*(.62f+.38f*open),shape.hasCafe);
                if(!shop&&lampsOn&&t.power&&t.people>0&&Adaptable(t)&&
                   (eye-door).sqrMagnitude<32*32&&sim.TryResident(lot,0,out var resident)&&
                   resident.Destination(hour)==lot)
                    ShopLight(door,Quaternion.Euler(0,detail.yaw,0)*Vector3.back,.21f+.32f*open,true);
                bool fitted=Lot.StreetRenovation(t)&&(eye-door).sqrMagnitude<46*46;
                for(int sign=-1;sign<=1;sign+=2){
                    float leaf=sign*(.4f+.59f*open);
                    if(fitted){
                        float slide=sign*(.412f+.767f*open);
                        var casing=C(shop?0x233439:lot%2==0?0x405349:0x62493c);
                        detail.Box(slide,1.115f,-.175f,.817f,1.994f,.062f,casing);
                        detail.Box(slide,1.405f,-.216f,.674f,1.2f,.031f,C(lit?0x946f49:0x364958,(byte)(lit?104:0)));
                        detail.Box(slide,.461f,-.216f,.674f,.477f,.033f,C(shop?0x344653:0x493a30));
                        if(!shop)detail.Box(slide,1.407f,-.244f,.031f,1.205f,.032f,casing);
                        detail.Box(slide-sign*.316f,1.08f,-.27f,.036f,.458f,.055f,C(shop?0xb4c0c0:0xd8b879));
                        continue;
                    }
                    detail.Box(leaf,1.19f,-.123f,.792f,2.32f,.047f,C(0x294252));
                    detail.Box(leaf,1.36f,-.16f,.69f,1.74f,.04f,C(lit?0x946f49:0x354857,(byte)(lit?104:0)));
                    detail.Box(leaf-sign*.28f,1.08f,-.202f,.045f,.49f,.057f,C(0xd8b879));
                }
                if(shop&&blind<.1f&&(eye-door).sqrMagnitude<52*52){
                    if(displays>0&&t.parcel.Width>6&&Abs(shape.doorX)<t.parcel.Width*.5f-2.4f){
                        ShopDisplay(lot,Catalog.Office(t),report.Brand);
                        displays--;
                    }
                    // A lit menu or shop-hours plaque stays fixed beside the sliding leaves.
                    int trim=shape.hasCafe?0xa15432:lot%3==0?0x47715e:lot%3==1?0x354f6a:0x805145;
                    detail.Box(1.62f,1.46f,-.107f,.423f,.634f,.065f,C(trim));
                    detail.Box(1.62f,1.46f,-.145f,.367f,.574f,.021f,C(0x1d2c31));
                    detail.Box(1.62f,1.68f,-.164f,.278f,.041f,.018f,C(0xecc996,64));
                    for(int i=0;i<4;i++){
                        float w=.17f+.031f*((lot+i*3)%4);
                        detail.Box(1.49f+w*.5f,1.56f-i*.085f,-.164f,w,.018f,.018f,C(0xebdfca));
                    }
                }
                if(blind>.01f&&open<.1f&&!Catalog.Mixed(t)){
                    detail.Box(0,2.47f-blind*1.21f,-.24f,1.83f,blind*2.42f,.061f,C(0x434c56));
                    for(float y=0;y<blind*2.39f;y+=.26f)detail.Box(0,2.44f-y,-.284f,1.82f,.034f,.04f,C(0x899095));
                }
            }
            PoliceAtCrash();
            RepairMarkers(target);
            ParkingGates(minute);
            for(int i=0;i<curbCount;i++)Unload(curbStops[i]);
            if(detail.Count==0)return;
            if(!shopMotion){shopMotion=new Mesh{name="Street doors and freight"};shopMotion.MarkDynamic();}
            detail.Write(shopMotion);
            Graphics.RenderMesh(new RenderParams(material){camera=camera},shopMotion,0,Matrix4x4.identity);
        }

        void PrepareStops(Vector3 target,int routes,int selected){
            curbCount=MovingVans=LaneStops=RepairVisits=ShopChanges=0;
            if(Cutaway>=0||Parking==null){removalCount=0;return;}
            float minute=hour*60;
            FurnitureStops(minute,target,routes,selected);
            if(eye.y>=180)return;
            int lo=0,hi=unloading.Count;
            while(lo<hi){
                int m=(lo+hi)/2;
                if(unloading[m].Unload<=minute-4)lo=m+1;else hi=m;
            }
            for(int i=lo;i<unloading.Count&&unloading[i].Unload<=minute;i++){
                var d=unloading[i];
                float dt=minute-d.Unload;
                if(dt<0||dt>=4||curbCount>=curbStops.Length||d.Shop==Draft||d.Shop<0||
                   (Pos(d.Shop%N,d.Shop/N)-eye).sqrMagnitude>150*150)continue;
                ref var t=ref sim.Tiles[d.Shop];
                int access=d.Bay>0?d.Bay-1:Access!=null?Access(d.Shop):sim.Frontage(d.Shop);
                if(access<0||t.build!=0)continue;
                var door=sim.Geometry.Doorstep(d.Shop,t.serviceCurb!=0?sim.Frontage(d.Shop):access);
                if(sim.Tiles[access].design==Catalog.Pedestrian){
                    access=sim.LoadingPoint(access,out _);
                    if(access<0)continue;
                }
                if(d.Bay==0&&CurbWindow.Blocks(sim.Tiles,access,d.Unload,d.Unload+4))continue;
                var road=Curves.Center(sim.Tiles,access);
                var inward=door-road;inward.y=0;
                Vector3 van,heading;
                bool bay;
                if(d.Bay>0){
                    // The ledger owns both stalls for this interval. Running the
                    // ordinary parking search here can reject the truck's own bay.
                    if(!CurbWindow.Blocks(sim.Tiles,access,d.Unload,d.Arrival))continue;
                    var rotation=Quaternion.Euler(0,90*sim.Tiles[access].loadingSide,0);
                    van=road+rotation*new Vector3(4.8f,Streets.Surface,0);
                    heading=rotation*Vector3.forward;bay=true;
                    inward=rotation*Vector3.right;
                }else{
                    if(inward.sqrMagnitude<16)continue;
                    bay=Parking.LoadingSpace(access,d.Unload,door,out van,out heading);
                }
                var q=Quaternion.LookRotation(inward);
                if(!bay){
                    if(!Parking.CanStopAlongside(access))continue;
                    heading=q*Vector3.left;
                    van=road+q*new Vector3(1.5f,.1f,2.2f);
                }
                float stopped=d.Bay>0?DockVan(d,dt,ref van,ref heading):dt;
                var truck=new StreetActor{Id=d.TruckId,Key=d.TruckId,Kind=StreetKind.Driver,Model=6,
                    Position=van,Forward=heading,Tile=d.Shop,Home=-1,Slot=-1,Network=-1,
                    DoorFraction=SmoothStep(0,1,Min(stopped,4-dt)/.092f),
                    FreightFrom=d.Factory,FreightTo=d.Shop,FreightArrival=d.Arrival,FreightCases=d.Cases};
                var rear=bay?van-heading*3.05f+q*Vector3.forward*1.13f:van+q*Vector3.forward*1.21f;
                RegisterStop(truck,door,rear,stopped,bay,0);
            }
            RepairRounds(target,minute);
        }
    }
}
