using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Geo;

namespace Haven
{
    // Draw the cut after the opaque city and before its retaining walls,
    // sloping rails, doors and coaches. All use ordinary camera depth.
    internal sealed class MetroSurface
    {
        internal readonly Material outside;
        readonly Material excavation=new Material(Resources.Load<Shader>("MetroCut"));
        readonly Mesh[] cuts,roofs,pools;
        internal readonly MetroDisplay display=new MetroDisplay();
        internal readonly Material glazing=new Material(Resources.Load<Shader>("MetroGlass")){enableInstancing=true};
        internal readonly Geo glass=new Geo(),spill=new Geo();
        internal readonly Geo opening=new Geo();
        internal readonly Mesh windows;
        readonly Mesh head,tail,beams;
        readonly Material lights=new Material(Resources.Load<Shader>("MetroLamps"));

        internal MetroSurface(Material city,int count,bool local){
            var g=new Geo();
            MetroArt.Saloon(g,default,local,true);
            windows=g.Bake();windows.name="Metro glazing";
            float z=local?5.396f:4.921f,h=local?1.31f:1.24f;
            Mesh Pair(Color32 color){
                g.Clear();
                for(int sign=-1;sign<=1;sign+=2){
                    g.Box(.91f*sign,h,z,.51f,.28f,.113f,C(0x14232c));
                    g.Box(.91f*sign,h,z+.068f,.406f,.166f,.051f,color);
                }
                return g.Bake();
            }
            head=Pair(C(0xfff3cf,255));tail=Pair(C(0xff3923,52));
            g.Clear();
            for(int sign=-1;sign<=1;sign+=2){
                var a=new Vector3(.91f*sign,h,z+.096f);
                var b=a+new Vector3(0,-h+.086f,10);
                var center=C(0xffecc1,56);var edge=C(0xfad7a2);
                for(int i=0;i<12;i++){
                    Vector3 Ray(int j,float radius)=>Vector3.right*(radius*Mathf.Cos(j*Mathf.PI/6))+
                        Vector3.up*(radius*Mathf.Sin(j*Mathf.PI/6));
                    var u=a+Ray(i,.51f);var v=a+Ray(i+1,.51f);
                    g.Tri(a,u,v,C(0xffeab4,128),edge,edge);
                }
                var end=b+Vector3.forward*6;
                g.Tri(a,b,b+Vector3.right*1.76f,center,center,edge);
                g.Tri(a,b-Vector3.right*1.76f,b,center,edge,center);
                g.Tri(b,b+Vector3.right*1.76f,end,center,edge,edge);
                g.Tri(b,end,b-Vector3.right*1.76f,center,edge,edge);
            }
            beams=g.Bake();beams.name="Metro headlight spill";
            outside=new Material(city){renderQueue=2470};
            outside.SetFloat("_MetroLighting",1);
            cuts=new Mesh[count];roofs=new Mesh[count];pools=new Mesh[count];
        }
        internal readonly InstanceStream signals=new(false);
        internal void Lamps(Camera cam,Material ink,Vector3 position,Vector3 forward,bool lead)
        {
            var pose=Matrix4x4.TRS(position,Quaternion.LookRotation(lead?forward:-forward),Vector3.one);
            signals.Add(cam,lead?head:tail,ink,pose);
            if(lead&&ink==outside&&(position-cam.transform.position).sqrMagnitude<230*230)
                Graphics.DrawMesh(beams,pose,lights,0,cam,0,null,ShadowCastingMode.Off,false);
        }

        // Soft-edged pools in the plane of the surface receiving light.
        // No per-lamp Unity lights or additional shadow maps.
        internal static void Pool(Geo g,Vector3 center,float x,float z,byte strength)
        {
            var warm=C(0xffce80,strength);var edge=C(0xffcf8d);
            Vector3 Rim(int i)=>center+new Vector3(x*Mathf.Cos(i*Mathf.PI/6),0,z*Mathf.Sin(i*Mathf.PI/6));
            for(int i=0;i<12;i++)g.Tri(center,Rim(i),Rim(i+1),warm,edge,edge);
        }
        internal void Bake(int line){
            if(spill.Count>0){
                if(!pools[line])pools[line]=new Mesh{name="Metro station lighting"};
                spill.Write(pools[line]);spill.Clear();
            }else if(pools[line])pools[line].Clear();
            if(glass.Count>0){
                if(!roofs[line])roofs[line]=new Mesh{name="Metro canopy"};
                glass.Write(roofs[line]);glass.Clear();
            }else if(roofs[line])roofs[line].Clear();
            if(opening.Count>0){
                if(!cuts[line])cuts[line]=new Mesh{name="Metro trench"};
                opening.Write(cuts[line]);
                opening.Clear();
            }else if(cuts[line])cuts[line].Clear();
        }
        internal void Draw(Camera camera,int line){
            if(pools[line]&&pools[line].vertexCount>0)
                Graphics.DrawMesh(pools[line],Matrix4x4.identity,lights,0,camera,0,null,ShadowCastingMode.Off,false);
            if(roofs[line]&&roofs[line].vertexCount>0)
                Graphics.DrawMesh(roofs[line],Matrix4x4.identity,glazing,0,camera,0,null,ShadowCastingMode.Off,false);
            var mesh=cuts[line];
            if(mesh&&mesh.vertexCount!=0)
                Graphics.DrawMesh(mesh,Matrix4x4.identity,excavation,0,camera,0,null,ShadowCastingMode.Off,false);
        }
        internal void Dispose(){
            display.Dispose();
            Object.Destroy(glazing);Object.Destroy(windows);
            Object.Destroy(lights);Object.Destroy(beams);Object.Destroy(head);Object.Destroy(tail);
            foreach(var roof in roofs)if(roof)Object.Destroy(roof);
            foreach(var pool in pools)if(pool)Object.Destroy(pool);
            foreach(var cut in cuts)if(cut)Object.Destroy(cut);
            Object.Destroy(outside);
            Object.Destroy(excavation);
        }
    }
}
