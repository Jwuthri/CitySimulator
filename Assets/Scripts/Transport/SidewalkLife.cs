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
        void StreetProps(in StreetActor a,Matrix4x4 frame,int step,float sq){
            if(propBudget<=0||sq>72*72||a.Position.y<-.3f||Cutaway>=0||a.Bicycle||a.AtEntrance)return;
            var g=sidewalk;
            var key=Hash((uint)a.Id);
            if(a.Collecting&&a.Speed<.2f&&sq<48*48){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                // Rear loader and a wheeled collection bin while stopped.
                var dark=C(0x263744);
                g.Box(.328f,.48f,-2.9f,.52f,.76f,.47f,C(0x315c55));
                g.Box(.328f,.9f,-2.9f,.57f,.09f,.52f,dark);
                for(int s=-1;s<=1;s+=2)g.Box(.328f+s*.218f,.105f,-3.06f,.09f,.21f,.18f,dark);
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Serving){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                g.Box(0,1.03f,.305f,.46f,.032f,.33f,C(0x50352a));
                for(int k=-1;k<=1;k+=2){
                    g.Cylinder(new Vector3(k*.11f,1.05f,.31f),.063f,.11f,C(0xfff1d4),8);
                    g.Cylinder(new Vector3(k*.11f,1.16f,.31f),.052f,.005f,C(0x553225),8);
                }
                propBudget--;return;
            }
            if(a.Activity==StreetActivity.Sweeping||a.Activity==StreetActivity.Sanitation){
                g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
                g.Box(0,1.19f,0,.431f,.483f,.29f,C(0xe5862e));
                g.Box(0,1.14f,0,.439f,.064f,.302f,C(0xeeeecc,33));
                if(a.Activity==StreetActivity.Sweeping){
                    float shift=Sin(hour*3600*3.4f)*.34f;
                    var broom=new Vector3(shift,.064f,.56f);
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
            bool umbrella=Rain>.17f&&(key%100)<Rain*86;
            bool dog=a.Activity==StreetActivity.WalkingDog;
            bool caseBag=!child&&!a.Outing&&key%13==1;
            if(!umbrella&&!dog&&!caseBag)return;
            g.origin=a.Position;g.yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
            var grip=frame.MultiplyPoint3x4(streetLibrary.Grip(a.Style,step));
            var hand=Quaternion.Euler(0,-g.yaw,0)*(grip-a.Position);
            var cloth=canopy[key%canopy.Length];
            var black=C(0x273036);
            if(umbrella){
                float y=child?1.54f:2.06f;
                var top=new Vector3(.08f,y,.06f);
                g.Beam(hand,top,.023f,black);
                g.Cylinder(top-Vector3.up*.18f,child?.428f:.566f,.161f,cloth,10,.24f);
                g.Cylinder(top-Vector3.up*.019f,.241f,.065f,cloth,10,.013f);
                g.Cylinder(top,.018f,.08f,black,5);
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
            float turn=hour*3600+lot%51;
            var vest=C(0xf19d33);var navy=C(0x26394a);
            g.Cylinder(Vector3.up*1.73f,.182f,.108f,vest,8,.13f);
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
