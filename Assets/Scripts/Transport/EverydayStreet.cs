using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Current visible canopies only. Pedestrians consult the previous
        // submission and still need a walkable, unobstructed sidestep.
        readonly Vector3[] shelters=new Vector3[20];
        int shelterCount;
        internal static float StationFile(int seat,float distance,bool exit){
            float spread=SmoothStep(0,1,InverseLerp(.45f,2.4f,distance))*
                         (1-SmoothStep(0,1,InverseLerp(6,14,distance)));
            return spread*((seat%3-1)*(exit?.32f:.16f)+.16f);
        }
        internal static float ShelterStep(Vector3 delta,Vector3 right,float rain){
            float lateral=Vector3.Dot(delta,right);
            if(Abs(lateral)>1.6f||delta.sqrMagnitude>5||Abs(delta.y)>.5f)return 0;
            return Clamp(lateral,-.49f,.49f)*InverseLerp(.18f,.62f,rain)*
                (1-SmoothStep(0,1,InverseLerp(.36f,5f,delta.sqrMagnitude)));
        }
        internal static float TerraceOpening(float shutter,float rain,float snow)=>
            (1-SmoothStep(0,1,shutter))*(1-InverseLerp(.54f,.86f,rain))*(1-InverseLerp(.04f,.24f,snow));

        // Called only for a verified generated envelope. Its computed wings
        // are also marked Custom, so the ordinary grid check excludes it.
        internal static bool LiveTerrace(in Tile t)=>t.parcel.Active&&!Viability.Protected(t)&&
            Lot.StreetRenovation(t)&&(t.kind==Kind.Shops||Catalog.Mixed(t));
        internal static bool Serving(in Tile t,in Operations firm,float time)=>
            t.condition.closed==0&&firm.Crew.Hired>firm.Crew.Absent&&Shutter(t,firm,time)<.15f;

        void Furnish(int lot,in Tile t,BlockEnvelope shell,Quaternion rot){
            var centre=t.parcel.Center;
            float range=38+37*streetQuality;
            if((centre-eye).sqrMagnitude>(range+20)*(range+20))return;
            if(shell.hasCafe){
                var table=centre+rot*new Vector3(shell.cafe.x,0,shell.cafe.y);
                if((table-eye).sqrMagnitude<range*range&&
                   GeometryUtility.TestPlanesAABB(planes,new Bounds(table+Vector3.up*1.38f,Vector3.one*3))){
                    var firm=sim.Report(lot);
                    float open=t.condition.closed!=0||firm.Crew.Hired<=firm.Crew.Absent?0:
                        TerraceOpening(Shutter(t,firm,hour),Rain,Snow);
                    float minute=hour*60;
                    float since=minute-firm.firstShift*15,until=firm.lastShift*15-minute;
                    if(open>0&&firm.Home!=0&&since>=0&&until>0&&Min(since,until)<12&&Rain<.34f&&Snow<.04f){
                        // The first and last table runs use the same shift
                        // roster and walking clearance as normal service.
                        open=Min(open,SmoothStep(0,1,Clamp01(since/9)));
                        var aisle=table+rot*Vector3.forward*.994f;
                        var entry=centre+rot*new Vector3(shell.doorX,0,shell.doorZ);
                        if(SpaceForPerson&&sim.Geometry.Dry(aisle)&&sim.Geometry.Check(entry,aisle)&&
                           OnDuty(lot,out var worker,out int slot)){
                            float phase=Repeat(Min(since,until)*60,72);
                            float walk=Max(.1f,Min(27,Vector3.Distance(entry,aisle)/1.04f));
                            float f=Clamp01(Min(phase,72-phase)/walk);
                            var pos=Vector3.Lerp(entry,aisle,f);
                            var dir=f>=1?table-aisle:phase<36?aisle-entry:entry-aisle;
                            dir.y=0;
                            if(dir.sqrMagnitude>.04f){
                                var action=since<until?StreetActivity.Serving:StreetActivity.Clearing;
                                var host=PersonAt(worker,slot,lot,action,pos,dir.normalized);
                                host.GardenStop=f>=1;host.Speed=f>=1?0:1.04f;
                                PlacePerson(host,Min(walk,Min(phase,72-phase))*6.65f);
                            }
                        }
                    }
                    FurnitureFeet(table,rot,.24f,.57f);
                    detail.origin=table;detail.yaw=t.parcel.yaw;
                    var fabric=C((Hash((uint)firm.Brand)%3) switch{0=>0xb74b3a,1=>0x316c65,_=>0x354e6b});
                    float h=Lerp(1.38f,2.19f,open),radius=Lerp(.18f,.96f,open);
                    if(open>.52f)cover?.Roof(table+Vector3.up*h,rot*Vector3.right,radius*.82f,radius*.82f);
                    detail.Cylinder(Vector3.up*h,radius,2.53f-h,fabric,10,.09f);
                    detail.Cylinder(Vector3.up*h,radius+.005f,.045f,C(0xf1dab1),10);
                    if(open>.62f&&(table-eye).sqrMagnitude<31*31){
                        var edge=Vector3.up*h+Vector3.right*radius;
                        var hem=fabric;hem.a=1;
                        for(int i=1;i<=10;i++){
                            var next=Vector3.up*h+new Vector3(Cos(i*PI*.2f),0,Sin(i*PI*.2f))*radius;
                            var below=Vector3.up*.118f;
                            detail.Quad(edge,next,next-below,edge-below,fabric,fabric,hem,hem);
                            edge=next;
                        }
                    }
                    if(open>.64f&&Serving(t,firm,hour)&&(table-eye).sqrMagnitude<42*42){
                        // The menu and upholstered seats go out with service.
                        // Keep the waiter aisle behind the table unobstructed.
                        float x=shell.cafe.x<shell.doorX?-1.06f:1.06f;
                        detail.Box(x,.55f,-.63f,.55f,.84f,.09f,C(0xac8051));
                        detail.Box(x,.56f,-.685f,.48f,.72f,.025f,C(0x243934));
                        for(int row=0;row<4;row++)
                            detail.Box(x,.81f-row*.134f,-.701f,row==0?.32f:.21f,.026f,.015f,C(0xffebc4));
                        for(int j=-1;j<=1;j+=2){
                            detail.Box(x+.22f*j,.15f,-.63f,.06f,.21f,.15f,C(0x74543e));
                            detail.Box(.89f*j,.534f,0,.43f,.044f,.46f,fabric);
                        }
                    }
                    if(open>.64f)for(int side=-1;side<=1;side+=2){
                        detail.Cylinder(new Vector3(side*.32f,.837f,0),.125f,.024f,C(0xf7eee0),9);
                        detail.Cylinder(new Vector3(side*.32f,.861f,0),.061f,.107f,C(0xfff8f2),8,.069f);
                    }
                    if(lampsOn&&open>.65f&&t.power){
                        detail.Cylinder(new Vector3(.142f,.84f,.167f),.052f,.116f,C(0xffc776,210),7);
                        detail.Cylinder(new Vector3(.142f,.952f,.167f),.068f,.033f,C(0x483b2d),7,.024f);
                    }
                    if(open>.6f&&shelterCount<shelters.Length)shelters[shelterCount++]=table+rot*Vector3.forward*.71f;
                }
            }
            if(!shell.hasBalcony||t.people<=0||!sim.TryResident(lot,0,out var owner)||owner.Id<=0)return;
            var n=shell.balconyNormal;var d=new Vector2(-n.y,n.x);
            var p=shell.balcony+n*.34f-d*.87f;
            var point=centre+rot*new Vector3(p.x,shell.balconyHeight,p.y);
            if((point-eye).sqrMagnitude>range*range||
               !GeometryUtility.TestPlanesAABB(planes,new Bounds(point+Vector3.up*.7f,Vector3.one*1.65f)))return;
            uint seed=Hash((uint)owner.Id);
            detail.origin=point;detail.yaw=t.parcel.yaw+Atan2(-n.x,-n.y)*Rad2Deg;
            var accent=C((seed%4) switch{0=>0xb45841,1=>0x416475,2=>0xe8cd98,_=>0x62795c});
            var steel=C(0x343c41);
            if(seed%3==0){
                for(int j=-1;j<=1;j+=2)detail.Box(j*.5f,1,0,.022f,.4f,.024f,steel);
                detail.Box(0,1.187f,0,1.04f,.016f,.018f,steel);
                if(Rain<.12f&&Snow<.04f&&hour>=7&&hour<20&&(sim.State.Day+seed)%3!=0){
                    for(int j=-1;j<=1;j++){
                        float drop=.38f+j*.075f;
                        detail.Box(j*.32f,1.184f-drop*.5f,-.018f,.288f,drop,.033f,j==0?accent:C(0xede6d5));
                    }
                }
            }else if(seed%3==1){
                // A folding bicycle parked parallel to the inside of the rail.
                for(int w=-1;w<=1;w+=2){
                    var hub=new Vector3(.32f*w,.195f,-.136f);
                    Vector3 last=hub+Vector3.up*.18f;
                    for(int j=1;j<=10;j++){
                        float a=j*PI*.2f;
                        var next=hub+new Vector3(.18f*Sin(a),.18f*Cos(a),0);
                        detail.Beam(last,next,.026f,steel);last=next;
                    }
                    detail.Beam(hub,new Vector3(0,.29f,-.136f),.034f,accent);
                    detail.Beam(hub,new Vector3(.22f*w,.62f,-.136f),.028f,steel);
                }
                detail.Box(0,.396f,-.136f,.58f,.039f,.037f,accent);
                detail.Box(-.22f,.62f,-.136f,.16f,.05f,.085f,steel);
                detail.Box(.22f,.62f,-.136f,.032f,.032f,.23f,steel);
            }else{
                detail.Box(0,.827f,0,.899f,.228f,.248f,accent);
                for(int j=-2;j<=2;j++){
                    float height=.12f+.04f*((seed>>(j+4))&3);
                    detail.Cylinder(new Vector3(.164f*j,.935f,0),.075f,height,C(j%2==0?0x445832:0x64784b),6,.115f);
                    if(Snow>.1f)detail.Box(.164f*j,.944f+height,0,.186f,.038f,.158f,C(0xe3e9ed));
                }
            }
        }

        // Crates follow the actual delivery record. Morning bookshop
        // bundles and bakery trays share the normal courier grip and cycle.
        bool TradeParcel(in StreetActor van){
            if((uint)van.Tile>=sim.Tiles.Length||sim.Tiles[van.Tile].kind!=Kind.Shops)return false;
            var trade=FirmNames.Sign(sim.Report(van.Tile).Brand);
            if(trade=="Books"&&hour<10){
                for(int j=0;j<5;j++)
                    detail.Box(0,.896f+.046f*j,0,.508f,.043f,.386f,C(j%2==0?0xe6e0d3:0xc2bcae));
                detail.Box(0,1,0,.037f,.248f,.392f,C(0x79553f));
                detail.Box(0,1,0,.523f,.246f,.027f,C(0x79553f));
                return true;
            }
            if(trade!="Bakery"&&trade!="Grocer"&&trade!="Market")return false;
            var board=C(0xb98d5b);
            detail.Box(0,.905f,0,.55f,.048f,.405f,board);
            for(int j=-1;j<=1;j+=2){
                detail.Box(0,1,.196f*j,.544f,.153f,.033f,board);
                detail.Box(.254f*j,1,0,.032f,.174f,.379f,board);
            }
            var goods=C(trade=="Bakery"?0xd79b4f:trade=="Market"?0xb44931:0x8fa44d);
            for(int k=-1;k<=1;k++)
                detail.Cylinder(new Vector3(k*.144f,.916f,0),.065f,.193f,goods,7,.054f);
            return true;
        }

        int marketTrucks;
        internal static int MarketWindow(int day,float minute){
            if(day%7<5)return -1;
            if(minute>=690&&minute<840)return 690;
            return minute>=1050&&minute<1200?1050:-1;
        }
        internal static bool MarketTrade(int lot,in Tile t,in Operations firm)=>
            t.design==4||CityPlaces.DiningLot(lot,t)||
            FirmNames.Sign(firm.Brand) is "Pizza" or "Café" or "Deli" or "Bento" or "Bakery" or
                "Coffee" or "Tea" or "Pasta" or "Kitchen" or "Hall";

        // A business can serve the next bay along its own pavement. Never
        // borrow the traffic lane, cross the road or override parked cars.
        internal bool MarketBay(int lot,int start,out int road,out Vector3 p,out Vector3 heading,out Vector3 foot){
            road=-1;p=heading=foot=default;
            int access=Access!=null?Access(lot):sim.Frontage(lot);
            if(access<0||Parking==null||sim.Tiles[access].mapped)return false;
            var door=sim.Geometry.Doorstep(lot,access);
            for(int dir=-1;dir<4;dir++){
                if(dir>=0&&!Curves.Connected(sim.Tiles,access,dir))continue;
                int at=dir<0?access:Junction.Neighbour(access,dir);
                if((uint)at>=sim.Tiles.Length||at==Draft||sim.Tiles[at].mapped||
                   CurbWindow.Blocks(sim.Tiles,at,start,start+150)||
                   !Parking.LoadingSpace(at,start,door,out var bay,out var forward,150))continue;
                if(dir>=0&&Abs(Vector3.Dot(forward,Curves.Center(sim.Tiles,at)-Curves.Center(sim.Tiles,access)))<12)continue;
                var apron=bay+MappedStreets.Right(forward)*2.04f-forward*.35f;
                if((door-apron).sqrMagnitude>26*26||!sim.Geometry.Dry(apron)||!sim.Geometry.Check(door,apron))continue;
                road=at;p=bay;heading=forward;foot=apron;return true;
            }
            return false;
        }
        bool StreetLunch(int lot,in Tile t,float minute){
            int start=MarketWindow(sim.State.Day,minute);
            if(start<0||Parking==null||curbCount>=curbStops.Length||Snow>.16f||Rain>.45f||
               t.mapped||t.protectedSite||!SpaceForPerson)return false;
            var firm=sim.Report(lot);
            if(Shutter(t,firm,hour)>.12f||firm.Home==0)return false;
            if(!MarketTrade(lot,t,firm)||!OnDuty(lot,out _,out _)||
               !MarketBay(lot,start,out int road,out var p,out var heading,out var foot))return false;
            int before=curbCount,key=-49000000-lot;
            var truck=new StreetActor{Id=key,Key=key,Kind=StreetKind.Driver,Model=6,Network=-1,
                Activity=StreetActivity.FoodTruck,VisitLot=lot,Tile=road,Position=p,Forward=heading,
                Home=-1,Slot=-1};
            RegisterStop(truck,foot,p,minute-start,true,3);
            if(before==curbCount)return false;
            marketTrucks++;return true;
        }
        void MarketHatch(in StreetActor van,Vector3 foot,float elapsed){
            float open=SmoothStep(0,1,Clamp01(Min(elapsed,150-elapsed)/3));
            detail.origin=van.Position;detail.yaw=Atan2(van.Forward.x,van.Forward.z)*Rad2Deg;
            var color=C((van.VisitLot%4) switch{0=>0x933526,1=>0x265854,2=>0x2b4e70,_=>0xc47923});
            var white=C(0xf8ebce);
            var metal=C(0x393b40);
            bool close=(eye-foot).sqrMagnitude<27*27;
            detail.Box(1.07f,1.43f,-.35f,.065f,.88f,1.98f,C(0x372729));
            detail.Box(1.1f,1.37f,-.35f,.04f,.56f,1.78f,C(0xac7041,96));
            detail.Box(1.143f+.13f*open,1.054f,-.35f,.10f+.32f*open,.082f,2.08f,white);
            // A rigid awning pivots from the top hinge. The two faces
            // share the same frame as the support arms, even during setup.
            float tilt=open*1.54f;
            var reach=new Vector3(Sin(tilt),-Cos(tilt),0)*.925f;
            var hinge=new Vector3(1.151f,2.024f,-1.43f);
            var step=Vector3.forward*.24f;
            for(int j=0;j<9;j++){
                var a=hinge+step*j;var b=a+step;
                var fabric=(j&1)==0?white:color;
                detail.Quad(a,b,b+reach,a+reach,fabric);
                detail.Quad(a,a+reach,b+reach,b,fabric);
            }
            detail.Beam(hinge+reach,hinge+reach+step*9,.047f,metal);
            if(close){
                for(int side=0;side<2;side++){
                    var post=hinge+step*(side*9);
                    detail.Beam(post,post-Vector3.up*.95f,.046f,metal);
                    detail.Beam(post-Vector3.up*.33f,post+reach*.83f,.028f,metal);
                }
                if(lampsOn)detail.Box(1.225f,1.953f,-.35f,.037f,.036f,1.88f,C(0xffdb96,210));
            }
            if(open<.64f)return;
            cover?.Roof(detail.WorldPoint(hinge+reach*.5f+step*4.5f),van.Forward,1.08f,reach.x*.5f);
            if(close){
                var tray=C(0x9c704b);
                detail.Box(1.316f,1.116f,-.74f,.235f,.048f,.617f,tray);
                for(int j=0;j<3;j++){
                    var at=new Vector3(1.317f,1.14f,-.94f+.20f*j);
                    detail.Cylinder(at,.074f,.071f,C(0xe4a457),8,.052f);
                    var cup=new Vector3(1.327f,1.095f,.02f+.167f*j);
                    detail.Cylinder(cup,.047f,.142f,white,8,.066f);
                    detail.Cylinder(cup+Vector3.up*.141f,.068f,.018f,color,8);
                }
            }
            int lot=van.VisitLot;
            if(!OnDuty(lot,out var worker,out int slot))return;
            var vendor=PersonAt(worker,slot,lot,StreetActivity.Serving,foot,-MappedStreets.Right(van.Forward));
            // Serve a real takeaway visit alongside the hatch. Keep reservations
            // for seated guests and never pull people off their commute.
            float minute=hour*60;
            if((eye-foot).sqrMagnitude<32*32&&firstVisit.TryGetValue(lot,out int cursor)){
                for(int n=0;cursor>0&&n<48;n++){
                    var v=visits[cursor-1];cursor=v.previous;
                    if(v.activity!=StreetActivity.Shopping||v.seat!=0||minute<v.start||minute>=v.end)continue;
                    float due=(v.collect>0?v.collect:v.end)-minute;
                    if(due<=0||due>2.5f||!sim.TryScheduled(v.person,out var client,out int seat)||
                       !Available(ref client,lot))continue;
                    var offset=van.Forward*((client.Id&1)==0?1.13f:-1.13f);
                    var counter=foot+offset;
                    if(!sim.Geometry.Dry(counter)||!sim.Geometry.Check(foot,counter)||
                       Blocked(counter,false,true,false))continue;
                    var guest=PersonAt(client,seat,lot,due<.4f?StreetActivity.Takeaway:StreetActivity.Ordering,
                        counter,-offset.normalized);
                    guest.Partner=worker.Id;
                    vendor.Forward=offset.normalized;
                    vendor.Partner=client.Id;
                    vendor.PickupProgress=InverseLerp(2.5f,0,due);
                    if(PlacePerson(vendor))PlacePerson(guest);
                    return;
                }
            }
            PlacePerson(vendor);
        }

        bool CarryFurnishing(int id,float elapsed,float length){
            int cycle=FloorToInt(elapsed*60/(2*(Max(1,length)/1.14f+2.4f)));
            var wood=C((Hash((uint)id)&1)==0?0x90563a:0xc79764);
            switch(cycle%3){
                case 1:
                    detail.Box(0,.984f,0,.51f,.073f,.43f,wood);
                    detail.Box(0,1.19f,.192f,.5f,.394f,.055f,wood);
                    detail.Box(0,1.036f,0,.48f,.05f,.35f,C(0x476663));
                    for(int j=0;j<4;j++)detail.Box((j%2-.5f)*.428f,.761f,(j/2-.5f)*.341f,.047f,.394f,.047f,wood);
                    return true;
                case 2:
                    detail.Box(0,1,0,.57f,.456f,.404f,wood);
                    for(int j=-1;j<=1;j++){
                        detail.Box(0,1+j*.143f,.21f,.528f,.132f,.018f,C(0xe7dcc1));
                        detail.Box(0,1+j*.143f,.226f,.091f,.025f,.034f,C(0x493d33));
                    }
                    return true;
                default:return false;
            }
        }
    }
}
