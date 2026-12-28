using UnityEngine;
using System.Collections.Generic;

namespace Haven
{
    internal static class ImportedFleet
    {
        internal const int Count=13;
        internal static readonly string[] Names={"Deceiver","DiSavoia_Coupe","Martian","Optimium","Southpole","Techno","Uranus",
            "Gorilla","Ambulance","Police","GarbageTruck","Schoolbus","Akio"};
        static readonly float[] lengths={3.91f,4.4f,4.47f,4.41f,4.39f,4.42f,3.87f,5.4f,5.36f,4.5f,5.4f,8.4f,8.4f};
        internal static float Length(int id)=>lengths[id];
        // Selection follows the car owner across a commute, including parking.
        // Never substitute an ordinary car for a cab or service vehicle.
        internal static int Select(in StreetActor a){
            if(!CityKits.Active||!a.Vehicle||a.Bicycle||a.Taxi)return -1;
            if(a.Response==ResponseKind.Fire)return -1;
            if(a.Response==ResponseKind.Police)return 9;
            if(a.Ambulance)return 8;
            uint k=Geo.Hash((uint)a.Id+27619u);
            if(a.Freight)return (k&1)==0?7:-1;
            if(a.Through&&a.Model==6&&k%4==0)return 10;
            if((k&1)==0||a.Model==1||a.Model==4||a.Model==5||a.Model>=6)return -1;
            return a.Model==0?((k&2)==0?0:6):1+(int)((k>>3)%5);
        }

        // The source puts each wheel pair at its own axle. The compiler
        // restores those pivots and this pass binds them to CarMotion.
        internal static Mesh Build(CityKits.Kit kit,int id,bool low){
            var body=kit.Get("body");
            var bounds=body.bounds;
            var front=kit.Get("front");
            var rear=kit.Get("rear");
            if(front!=null)bounds.Encapsulate(front.bounds);
            if(rear!=null)bounds.Encapsulate(rear.bounds);
            float scale=lengths[id]/bounds.size.z;
            float wide=Mathf.Min(scale,(id<7?1.94f:2.41f)/bounds.size.x);
            Vector3 pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            var geo=new Geo();
            var tags=new List<Vector4>();
            void Append(CityKits.Part part,bool wheel){
                if(part==null)return;
                geo.KitPart(part,-Vector3.Scale(pivot,new Vector3(wide,scale,scale)),new Vector3(wide,scale,scale));
                var hub=(part.bounds.center-pivot)*scale;
                foreach(var p in part.vertices){
                    float lamp=(p.point.z-pivot.z)*scale;
                    tags.Add(wheel?new Vector4(hub.y,hub.z,-1,0):
                        new Vector4(0,0,-1,lamp>lengths[id]*.32f?1:lamp< -lengths[id]*.32f?-1:0));
                }
            }
            Append(kit.Get("body",low),false);
            Append(front,true);Append(rear,true);
            var mesh=geo.Bake();
            mesh.SetUVs(1,tags);
            mesh.name=Names[id]+(low?" distant":" street");
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
