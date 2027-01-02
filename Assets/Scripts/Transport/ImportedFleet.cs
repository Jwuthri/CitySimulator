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
        // Leave two in eight cars in factory paint. Identity survives parking,
        // zoom and reload. The high bits share an instance channel with brake.
        internal static int Paint(int id,int fleet){
            if(!Bay.AzureStreets||(uint)fleet>=7)return 0;
            int shade=(int)(Geo.Hash((uint)id+65981u)%8);
            return shade==7?0:shade;
        }
        internal static float Length(int id)=>lengths[id];
        internal static readonly Vector4[] Axles=new Vector4[Count];
        internal static readonly float[] tireRadius=new float[Count],contactGap=new float[Count];
        internal static Vector4 WheelState(int id,float meters,bool braking,float steering){
            float angle=meters/Mathf.Max(.15f,tireRadius[id]);
            return new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),braking?1:0,steering-1);
        }
        // Selection follows the car owner across a commute, including parking.
        // Never substitute an ordinary car for a cab or service vehicle.
        internal static int Select(in StreetActor a){
            if(a.Activity is StreetActivity.Removal or StreetActivity.Refit or StreetActivity.MovingVan or StreetActivity.FoodTruck)return -1;
            if(a.Special!=0||!CityKits.Active||!a.Vehicle||a.Bicycle||a.Taxi)return -1;
            if(a.Collecting)return 10;
            if(a.Response==ResponseKind.Fire)return -1;
            if(a.Response==ResponseKind.Police)return 9;
            // The medical crew animates the doors of the municipal ambulance.
            if(a.Ambulance)return -1;
            uint k=Geo.Hash((uint)a.CarOwner+27619u);
            if(a.Freight)return (k&1)==0?7:-1;
            // Alternate meshes must stay in the chosen class. In particular
            // the exotic coupe should never replace a wagon or family SUV.
            return a.Model switch {
                0 when (k&1)!=0 => (k&2)==0?0:6,
                1 when k%8==0 => 1,
                2 when (k&1)!=0 => 3,
                3 when (k&1)!=0 => k%16==1?2:5,
                5 when (k&1)!=0 => 4,
                _ => -1
            };
        }

        // The bus and refuse truck have tyres welded into the body export.
        // Collect the connected tyre shells, including faces split at UV seams,
        // only once while loading the asset. A bumper spanning the centreline
        // or a raised spare wheel must stay rigid.
        static Dictionary<int,Bounds> BuiltIn(CityKits.Part body,out Bounds front,out Bounds rear){
            var vertices=body.vertices;var groups=new int[vertices.Length];
            var unique=new Dictionary<Vector3,int>();
            int Root(int i){
                while(groups[i]!=i){groups[i]=groups[groups[i]];i=groups[i];}
                return i;
            }
            for(int i=0;i<vertices.Length;i++){
                var v=vertices[i].point;
                if(!unique.TryGetValue(v,out int start))unique[v]=start=i;
                groups[i]=start;
            }
            var indices=body.triangles;
            for(int j=0;j<indices.Length;j+=3){
                int root=Root(indices[j]);
                groups[Root(indices[j+1])]=root;groups[Root(indices[j+2])]=root;
            }
            var bounds=new Dictionary<int,Bounds>();
            for(int i=0;i<groups.Length;i++){
                int k=Root(i);
                if(!bounds.TryGetValue(k,out var box))box=new Bounds(vertices[i].point,Vector3.zero);
                box.Encapsulate(vertices[i].point);bounds[k]=box;
            }
            front=rear=default;var shells=new Dictionary<int,Bounds>();
            for(int i=0;i<groups.Length;i++){
                var b=bounds[Root(i)];
                if(b.min.y>.08f||b.max.y>1.05f||b.size.y<.77f||b.size.z<.75f||b.size.z>1.10f||Mathf.Abs(b.center.x)<.67f)continue;
                shells.Add(i,b);
                if(b.center.z>0)front=b;else rear=b;
            }
            return shells;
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
            var shell=kit.Get("body",low);
            var f=front?.bounds??default;var r=rear?.bounds??default;
            Dictionary<int,Bounds> hubs=null;
            if(front==null||rear==null){
                hubs=BuiltIn(shell,out var f1,out var r1);
                if(f1.size.y>0){f=f1;front=null;}
                if(r1.size.y>0){r=r1;rear=null;}
            }
            float contact=Mathf.Min(f.min.y,r.min.y);
            Vector3 pivot=new Vector3(bounds.center.x,contact,bounds.center.z);
            if(!low){
                Axles[id]=new Vector4((r.center.z-pivot.z)*scale,(f.center.z-pivot.z)*scale,wide*bounds.extents.x*.82f,0);
                tireRadius[id]=f.extents.y*scale;
                contactGap[id]=Mathf.Min(f.size.y,r.size.y)<=0?-1:Mathf.Abs(f.min.y-r.min.y)*scale;
            }
            var geo=new Geo();
            var tags=new List<Vector4>();
            void Append(CityKits.Part part,bool wheel){
                if(part==null)return;
                geo.KitPart(part,-Vector3.Scale(pivot,new Vector3(wide,scale,scale)),new Vector3(wide,scale,scale));
                var hub=(part.bounds.center-pivot)*scale;
                for(int i=0;i<part.vertices.Length;i++){
                    var p=part.vertices[i];
                    if(!wheel&&hubs!=null&&hubs.TryGetValue(i,out var axle)){
                        var c=axle.center-pivot;
                        tags.Add(new Vector4(c.y*scale,c.z*scale,-Mathf.Abs(c.x*wide),0));
                        continue;
                    }
                    float lamp=(p.point.z-pivot.z)*scale;
                    tags.Add(wheel?new Vector4(hub.y,hub.z,-(part.bounds.extents.x*wide-.11f),0):
                        new Vector4(0,0,-1,lamp>lengths[id]*.32f?1:lamp< -lengths[id]*.32f?-1:0));
                }
            }
            Append(shell,false);
            Append(front,true);Append(rear,true);
            var mesh=geo.Bake();
            mesh.SetUVs(1,tags);
            mesh.name=Names[id]+(low?" distant":" street");
            if(id<=7&&!low)CarDoors.Bake(mesh,id,true);
            else mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
