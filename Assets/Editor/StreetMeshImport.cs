using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

[ScriptedImporter(13,"citymesh")]
public sealed class StreetMeshImport : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext context){
        using var file=new BinaryReader(File.OpenRead(context.assetPath));
        ResidentRig rig=null;
        int model=int.Parse(Path.GetFileNameWithoutExtension(context.assetPath));
        for(int lod=0;lod<2;lod++){
            int count=file.ReadInt32(),indices=file.ReadInt32();
            var p=new Vector3[count];var n=new Vector3[count];var uv=new Vector2[count];
            var triangles=new int[indices];
            Vector3 Read()=>new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
            for(int i=0;i<count;i++){
                p[i]=Read();n[i]=Read();uv[i]=new Vector2(file.ReadSingle(),file.ReadSingle());
            }
            for(int i=0;i<indices;i++)triangles[i]=file.ReadUInt16();
            string name=Path.GetFileNameWithoutExtension(context.assetPath)+(lod==0?"Near":"Far");
            var mesh=new Mesh{name=name,vertices=p,normals=n,uv=uv,triangles=triangles};
            if(model<8)CarParts.Bake(mesh,model,lod==0);
            else{
                mesh.RecalculateTangents();
                mesh.Optimize();
            }
            var bounds=mesh.bounds;
            if(model is >=8 and <16){
                if(rig==null){
                    rig=new ResidentRig(model,p,bounds.max.y);
                    context.AddObjectToAsset("Skeleton",rig.Bake());
                }
                rig.Bind(mesh);
                bounds.Expand(new Vector3(.14f,.1f,.85f));
                mesh.bounds=bounds;
                if(lod==0)ResidentWardrobe.Bind(mesh,model-8);
            }
            context.AddObjectToAsset(name,mesh);
            if(lod==0)context.SetMainObject(mesh);
        }
    }
}

class StreetTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture(){
        if(!assetPath.StartsWith("Assets/Resources/StreetModels/"))return;
        var t=(TextureImporter)assetImporter;
        t.sRGBTexture=assetPath.EndsWith("Color.jpg");
        t.mipmapEnabled=true;t.maxTextureSize=2048;t.anisoLevel=4;
        t.wrapMode=TextureWrapMode.Clamp;
        t.textureCompression=TextureImporterCompression.CompressedHQ;
    }
}
