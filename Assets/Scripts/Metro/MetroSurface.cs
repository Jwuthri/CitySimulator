using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Draw the cut after the opaque city and before its retaining walls,
    // sloping rails, doors and coaches. All use ordinary camera depth.
    internal sealed class MetroSurface
    {
        internal readonly Material outside;
        readonly Material excavation=new Material(Resources.Load<Shader>("MetroCut"));
        readonly Mesh[] cuts;
        internal readonly Geo opening=new Geo();
        internal MetroSurface(Material city,int count){
            outside=new Material(city){renderQueue=2470};
            outside.SetFloat("_MetroLighting",1);
            cuts=new Mesh[count];
        }
        internal void Bake(int line){
            if(opening.Count>0){
                if(!cuts[line])cuts[line]=new Mesh{name="Metro trench"};
                opening.Write(cuts[line]);
                opening.Clear();
            }else if(cuts[line])cuts[line].Clear();
        }
        internal void Draw(Camera camera,int line){
            var mesh=cuts[line];
            if(mesh&&mesh.vertexCount!=0)
                Graphics.DrawMesh(mesh,Matrix4x4.identity,excavation,0,camera,0,null,ShadowCastingMode.Off,false);
        }
        internal void Dispose(){
            foreach(var cut in cuts)if(cut)Object.Destroy(cut);
            Object.Destroy(outside);
            Object.Destroy(excavation);
        }
    }
}
