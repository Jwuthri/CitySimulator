using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
namespace Haven
{
    public sealed partial class Transit
    {
        // Only submitted actors receive props. Hand positions come from the
        // same pose cache as shopping bags. No additional simulated journeys.
        readonly Geo sidewalk=new();
        Mesh sidewalkMesh;
        int propBudget;
        static readonly Color32[] canopy={C(0xd85739),C(0xdbae45),C(0x2e495d),C(0x227370),C(0x78364d)};
        static bool HashDog(int id)=>Hash((uint)id)%5==0;
        float Sip(int id){
            float phase=Repeat((float)(CitySecond%3600)+id%23,9);
            return SmoothStep(0,1,Min(phase,2.7f-phase)*1.4f);
        }
        void StreetProps(in StreetActor a,Matrix4x4 frame,int step,float sq){
            if(propBudget<=0||sq>72*72||a.Position.y<-.3f||Cutaway>=0||a.Stroller||a.Bicycle||a.AtEntrance)return;
            var g=sidewalk;
            var key=Hash((uint)a.Id);
            if(a.Special==3){
                if(sq>45*45)return;
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(a.Plow)SnowPrints.Blade(g);
                var orange=C(0xf99028,Sin((float)(CitySecond%60)*8)>0?(byte)205:(byte)72);
                g.Cylinder(new Vector3(0,2.5f,.18f),.087f,.15f,orange,8);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Validate||a.Activity==StreetActivity.Coffee){
                if(sq>38*38)return;
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(a.Activity==StreetActivity.Validate){
                    var card=Vector3.Lerp(streetLibrary.Grip(a.Style,step,a.Id),new Vector3(.229f,1.13f,.37f),a.PickupProgress);
                    g.Box(card,new Vector3(.091f,.054f,.01f),C(0x3fa293));
                    g.Box(card+Vector3.forward*.006f,new Vector3(.089f,.012f,.004f),C(0xf3e8cb,56));
                }else{
                    float sip=Sip(a.Id);
                    var cup=Drink(sip);
                    g.Cylinder(cup,.038f,.126f,C(0xefdec8),10,.046f);
                    g.Cylinder(cup+Vector3.up*.032f,.044f,.054f,C(0x9f6442),10);
                    g.Cylinder(cup+Vector3.up*.124f,.049f,.016f,C(0x343b41),10);
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Photograph){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                g.Box(0,1.455f,.33f,.172f,.091f,.017f,C(0x202427));
                g.Box(0,1.455f,.318f,.155f,.074f,.006f,C(0x9bcbd2,92));
                g.Box(.061f,1.47f,.344f,.028f,.028f,.009f,C(0x38393f));
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Play){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(a.Partner<=0||a.PickupProgress<1)return;
                var ball=CatchBall(PairClock(a.Id,a.Partner,CitySecond),a.PickupProgress);
                g.Blob(ball,Vector3.one*.114f,C(0xffa335),17u);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Cashier){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                var paper=C(0xc99d66);
                var parcel=ParcelGrip(a.PickupProgress);
                g.origin+=a.Forward*(parcel.z-.395f)+Vector3.up*(parcel.y-1.248f);
                g.Box(0,1.036f,.395f,.3f,.25f,.17f,paper);
                g.Box(0,1.06f,.395f,.305f,.055f,.176f,canopy[key%canopy.Length]);
                for(int j=-1;j<=1;j+=2)g.Box(.076f*j,1.203f,.395f,.014f,.09f,.016f,paper);
                g.Box(0,1.248f,.395f,.166f,.014f,.016f,paper);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Menu){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                var menuHand=ShopPose.MenuHand(a.PickupProgress);
                g.Box(menuHand,new Vector3(.082f,.156f,.016f),C(0x26343c));
                g.Box(menuHand-Vector3.forward*.01f,new Vector3(.071f,.137f,.006f),C(0xa6d7ea,88));
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Watch){
                if(sq>42*42)return;
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                var wrist=WatchGrip(a.Id,CitySecond)+new Vector3(.027f,-.036f,-.041f);
                g.Box(wrist,new Vector3(.063f,.025f,.054f),C(0x2f251e));
                g.Cylinder(wrist+Vector3.up*.012f,.022f,.008f,C(0xbfc9cd),10);
                g.Cylinder(wrist+Vector3.up*.021f,.018f,.003f,C(0x163549),10);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Phone||a.Activity==StreetActivity.Reading){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(a.Activity==StreetActivity.Phone){
                    var phone=PhoneGrip(a.Id,CitySecond);
                    g.Box(phone,new Vector3(.086f,.158f,.016f),C(0x192129));
                    g.Box(phone+new Vector3(0,.003f,-.01f),new Vector3(.073f,.135f,.005f),C(0xbce6f3,128));
                    for(int row=0;row<3;row++){
                        float y=Repeat(.042f*(row+1)+(float)(CitySecond%60)*.018f,.117f)-.055f;
                        g.Box(phone+new Vector3((row%2==0?-1:1)*.008f,y,-.014f),new Vector3(.046f,.018f,.003f),C(row%2==0?0x187968:0x37689c));
                    }
                }else{
                    g.Box(0,1.19f,.394f,.53f,.315f,.018f,C(0xf2ebdc));
                    g.Box(0,1.29f,.405f,.48f,.04f,.006f,C(0x334552));
                    for(int j=0;j<5;j++)for(int k=-1;k<=1;k+=2)
                        g.Box(.125f*k,1.22f-j*.034f,.405f,.21f,.012f,.006f,C(0x77818b));
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Checkout&&sq<36*36){
                // Side basket beside the customer, clear of the clerk's hands.
                Vector3 side=new Vector3(a.Forward.z,0,-a.Forward.x);
                g.origin=a.Position+side*.71f;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                var steel=C(0x89979b);
                g.Box(0,.476f,0,.436f,.034f,.66f,steel);
                for(int s=-1;s<=1;s+=2){
                    g.Beam(new Vector3(.202f*s,.13f,.24f),new Vector3(.202f*s,.938f,-.45f),.028f,steel);
                    for(int z=-1;z<=1;z+=2){
                        g.Box(.204f*s,.092f,.239f*z,.051f,.136f,.135f,C(0x25303c));
                        g.Box(.204f*s,.298f,.239f*z,.027f,.318f,.029f,steel);
                    }
                    for(int k=0;k<4;k++){
                        g.Box(.21f*s,.526f+.091f*k,0,.017f,.019f,.653f,steel);
                        g.Box(0,.526f+.091f*k,.32f*s,.424f,.019f,.018f,steel);
                    }
                    g.Box(.096f*s,.639f,.025f*s,.172f,.309f,.384f,C(s>0?0xba894d:0x8ca05e));
                }
                g.Box(0,.939f,-.451f,.469f,.042f,.044f,C(0xba382f));
                propBudget--;return;
            }
            if(a.Collecting&&a.PickupProgress>0&&!a.Returning&&a.Speed<.2f&&sq<48*48){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                // Rear loader and a wheeled collection bin while stopped.
                var dark=C(0x263744);
                float phase=Min(a.PickupProgress,1-a.PickupProgress)*2;
                float lift=BinRise(a.PickupProgress);
                float angle=2.17f*SmoothStep(0,1,InverseLerp(.683f,.965f,phase));
                var axis=new Vector3(0,Cos(angle),Sin(angle));
                var pivot=BinBase(a.PickupProgress)+Vector3.up*(.818f+lift*1.05f);
                var center=pivot-axis*.34f;
                g.Beam(center-axis*.38f,center+axis*.38f,.483f,C(0x315c55));
                g.Beam(pivot+axis*.039f,pivot+axis*.114f,.52f,dark);
                for(int s=-1;s<=1;s+=2){
                    var offset=Vector3.right*(s*.218f);
                    g.Box(center+offset-axis*.366f,new Vector3(.09f,.193f,.18f),dark);
                    if(phase>.575f)g.Beam(new Vector3(.328f,.78f,-2.64f)+offset,pivot+offset,.063f,C(0xf0b248));
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Eating||a.Activity==StreetActivity.Takeaway||
               a.Activity==StreetActivity.TakingOrder||a.Activity==StreetActivity.Clearing){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(a.Activity==StreetActivity.Eating){
                    if(sq<42*42){
                        g.Cylinder(new Vector3(.115f,.824f,.62f),.048f,.128f,C(0xf7f0dc),8);
                        g.Cylinder(new Vector3(.115f,.89f,.62f),.041f,.004f,C(0x563327),8);
                        g.Box(.02f,.774f,.61f,.014f,.012f,.196f,C(0xb0bcc2));
                    }
                    g.Cylinder(new Vector3(-.14f,.771f,.61f),.135f,.018f,C(0xf4ead4),10);
                    g.Cylinder(new Vector3(-.14f,.791f,.61f),.098f,.034f,C(key%2==0?0xd49b49:0x659845),8);
                }else if(a.Activity==StreetActivity.Takeaway){
                    g.Box(.22f,.94f,.25f,.21f,.29f,.16f,C(0xc59a62));
                }else{
                    g.Box(.17f,1.11f,.28f,.17f,.028f,.24f,C(0x263340));
                    g.Box(.17f,1.131f,.28f,.141f,.006f,.19f,C(0xc1edf1,120));
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Serving&&a.TableService){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                ServerTray(a);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Sweeping||a.Activity==StreetActivity.Sanitation){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;

                if(a.Activity==StreetActivity.Sweeping){
                    var broom=Brush((float)(CitySecond%3600));
                    g.Beam(new Vector3(.264f,1.42f,.094f),broom,.032f,C(0xb28859));
                    g.Box(broom,new Vector3(.47f,.116f,.126f),C(0x463934));
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Visiting){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                g.Box(0,1.15f,-.207f,.376f,.488f,.215f,canopy[key%canopy.Length]);
                g.Box(0,1.063f,-.329f,.319f,.187f,.064f,C(0x313b44));
                propBudget--;return;
            }
            if(!a.Person||a.Id<=0||a.GardenSeat||a.GardenStop)return;
            bool child=a.Style==6;
            bool umbrella=Umbrella(a);
            bool dog=a.Activity==StreetActivity.WalkingDog;
            bool backpack=child&&!a.Outing&&a.Phase!=RidePhase.Riding;
            bool cane=a.Style==7&&key%4==0&&step>=0;
            bool luggage=!child&&a.Phase!=RidePhase.None&&key%5==0;
            bool caseBag=!child&&!a.Outing&&key%13==1;
            if(sq<47*47&&(backpack||Snow>.18f)){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                if(backpack){
                    g.Box(0,.882f,-.159f,.277f,.34f,.16f,canopy[key%canopy.Length]);
                    g.Box(0,.825f,-.251f,.235f,.126f,.044f,C(0x2f3c4d));
                    g.Box(0,.844f,-.277f,.181f,.022f,.009f,C(0xece595,28));
                }
                if(Snow>.18f){
                    float neck=child?1.045f:1.43f;
                    g.Cylinder(Vector3.up*neck,child?.128f:.17f,.078f,canopy[(key+1)%canopy.Length],9);
                    g.Box(.07f,neck-.093f,.134f,.088f,.233f,.041f,canopy[(key+1)%canopy.Length]);
                }
                if(--propBudget<=0)return;
            }
            if(!umbrella&&!dog&&!caseBag&&!cane&&!luggage)return;
            g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
            var grip=frame.MultiplyPoint3x4(streetLibrary.Grip(a.Style,step,a.Id));
            var hand=Quaternion.Euler(0,-g.yaw,0)*(grip-a.Position);
            var cloth=canopy[key%canopy.Length];
            var black=C(0x273036);
            if(umbrella){
                float y=child?1.54f:2.06f;
                float open=CanopyOpen(Rain,a.Id);
                var top=new Vector3(.08f,y,.06f);
                var gripPoint=new Vector3(.193f,(child?1.35f:1.8f)*.723f,.278f);
                g.Beam(gripPoint,top,.023f,black);
                float radius=(child?.428f:.566f)*Lerp(.16f,1,open);
                float rise=Lerp(.52f,.18f,open);
                cover?.Umbrella(g.WorldPoint(top-Vector3.up*(rise*.43f)),radius);
                g.Cylinder(top-Vector3.up*rise,radius,rise*.81f,cloth,10,radius*.51f);
                g.Cylinder(top-Vector3.up*(rise*.19f),radius*.51f,rise*.19f,cloth,10,.013f);
                g.Cylinder(top,.018f,.066f,black,5);
                if(sq<22*22&&streetQuality>.65f)for(int j=0;j<10;j++){
                    float angle=j*PI*.2f;
                    g.Beam(top-Vector3.up*.067f,top+new Vector3(radius*Cos(angle),-rise,radius*Sin(angle)),.01f,black);
                }
            }else if(luggage){
                var basePoint=new Vector3(hand.x,.28f,-.46f);
                g.Beam(hand,basePoint+Vector3.up*.18f,.024f,black);
                g.Box(basePoint,new Vector3(.29f,.429f,.215f),cloth);
                for(int j=-1;j<=1;j+=2)
                    g.Cylinder(new Vector3(hand.x+j*.102f,.009f,-.45f),.043f,.067f,black,6);
            }else if(cane){
                var tip=new Vector3(hand.x*1.16f,.018f,.165f+.147f*Sin(step*PI/24));
                g.Beam(hand,tip,.024f,C(0x865b36));
                g.Cylinder(tip,.028f,.052f,black,6);
                g.Box(hand,new Vector3(.035f,.047f,.131f),black);
            }else if(dog){
                var neck=new Vector3(.53f,.414f,.745f);
                var fur=key%2==0?C(0xac7447):C(0x5d483e);
                g.Beam(hand,neck,.015f,black);
                g.Box(.53f,.33f,.59f,.21f,.216f,.414f,fur);
                g.Box(.53f,.498f,.81f,.214f,.186f,.199f,fur);
                g.Box(.53f,.47f,.928f,.123f,.075f,.085f,black);
                g.Beam(neck,neck+Vector3.up*.126f,.132f,fur);
                g.Beam(new Vector3(.53f,.34f,.392f),new Vector3(.53f+.08f*Sin(hour*410),.481f,.228f),.052f,fur);
                for(int s=-1;s<=1;s+=2){
                    g.Box(.53f+s*.108f,.48f,.789f,.046f,.15f,.099f,black);
                    for(int j=-1;j<=1;j+=2){
                        var hip=new Vector3(.53f+s*.069f,.28f,.59f+j*.136f);
                        float swing=step<0?0:Sin(step*PI/12)*s*j;
                        g.Beam(hip,hip+new Vector3(0,-.254f+.044f*Max(0,swing),.099f*swing),.062f,fur);
                    }
                }
            }else{
                g.Box(hand-Vector3.up*.23f,new Vector3(.128f,.302f,.418f),black);
                g.Box(hand-Vector3.up*.048f,new Vector3(.047f,.103f,.117f),C(0x74583e));
                g.Box(hand-Vector3.up*.176f,new Vector3(.135f,.022f,.426f),cloth);
            }
            propBudget--;
        }
        void WorkCrew(int lot,Citizen c,int slot,Vector3 site){
            if(propBudget<=0)return;
            int street=Access!=null?Access(lot):sim.Frontage(lot);
            if(street<0)return;
            var dir=site-Curves.Center(sim.Tiles,street);dir.y=0;
            if(dir.sqrMagnitude<1||(eye-site).sqrMagnitude>95*95||
               !PlacePerson(PersonAt(c,slot,lot,StreetActivity.Construction,site,dir.normalized)))return;
            var g=sidewalk;g.origin=site;g.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
            float turn=(float)(CitySecond%3600)+lot%51;
            var vest=C(0xf19d33);var navy=C(0x26394a);

            if(c.Employer==Kind.Offices){
                // Architects carry a drawing board on a short inspection.
                g.Box(new Vector3(0,1.03f,.29f),new Vector3(.49f,.035f,.33f),navy);
                g.Box(new Vector3(0,1.055f,.29f),new Vector3(.45f,.015f,.29f),C(0xe3edf5));
                propBudget--;return;
            }
            var tool=new Vector3(.05f,.89f+.12f*Sin(turn*2.6f),.24f);
            g.Box(tool,new Vector3(.41f,.078f,.08f),navy);
            g.Box(tool-Vector3.up*.23f,new Vector3(.19f,.41f,.158f),vest);
            g.Beam(tool-Vector3.up*.36f,new Vector3(tool.x,.02f,tool.z),.059f,navy);
            propBudget--;
        }
        void ShowProps(Camera camera){
            if(sidewalk.Count==0)return;
            if(!sidewalkMesh){sidewalkMesh=new Mesh{name="Pedestrian accessories"};sidewalkMesh.MarkDynamic();}
            sidewalk.Write(sidewalkMesh);
            Graphics.RenderMesh(new RenderParams(material){camera=camera},sidewalkMesh,0,Matrix4x4.identity);
        }
    }
}
