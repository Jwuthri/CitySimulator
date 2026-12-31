using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

[ScriptedImporter(29,"citymesh")]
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
            if(model>=85&&model<=88){
                var layout=model switch{
                    85=>new Vector4(-.575f,.689f,.234f,.234f),
                    86=>new Vector4(-.677f,.7f,.315f,.31f),
                    87=>new Vector4(-1.26f,1.22f,.454f,.455f),
                    _=>new Vector4(-.808f,.827f,.275f,.255f)
                };
                var tags=new System.Collections.Generic.List<Vector4>();
                foreach(var point in mesh.vertices){
                    bool front=point.z>0;
                    float hub=front?layout.y:layout.x,r=front?layout.w:layout.z;
                    float x=Abs(point.x);
                    bool rim=(model==87?x>.69f:x<.083f)&&
                        new Vector2(point.y-r,point.z-hub).sqrMagnitude<r*r*1.005f;
                    // The two circular brushes turn about separate vertical shafts.
                    if(model==87&&point.z>1.49f&&point.y<.37f){
                        tags.Add(new Vector4(-1,Sign(point.x)*.731f,2,0));
                        continue;
                    }
                    tags.Add(rim?new Vector4(r,hub,-1,0):new Vector4(0,0,-1,
                        point.y>.44f&&point.y<1.22f&&Abs(point.z)>mesh.bounds.extents.z*.91f?Sign(point.z):0));
                }
                mesh.SetUVs(1,tags);
            }
            var bounds=mesh.bounds;
            if(model is >=8 and <16 or >=37 and <=84){
                if(rig==null){
                    // The additional scans have neutral stances. Keep the pocket,
                    // handbag and crossed-foot fits specific to their original scans.
                    int fit=model<37?model:model switch{
                        51 or 75 or 77 or 78 or 79 or 83 or 84=>12,
                        44 or 52 or 60 or 68 or 76=>15,
                        _=>8
                    };
                    rig=new ResidentRig(fit,p,bounds.max.y,model);
                    context.AddObjectToAsset("Skeleton",rig.Bake());
                }
                rig.Bind(mesh);
                bounds.Expand(new Vector3(.14f,.1f,.85f));
                mesh.bounds=bounds;
                if(lod==0)ResidentPortrait.Build(mesh,model,rig.faceFit);
                if(lod==0)ResidentWardrobe.Bind(mesh,model<16?model-8:(model-37)%8,model>=37,rig.faceFit,model>=77);
                if(lod==0)ResidentPortrait.Expressions(mesh,model,rig.faceFit);
            }
            context.AddObjectToAsset(name,mesh);
            if(lod==0)context.SetMainObject(mesh);
        }
    }
}

class StreetTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture(){
        if(assetPath=="Assets/Resources/PortraitDetail.png"){
            var atlas=(TextureImporter)assetImporter;
            atlas.npotScale=TextureImporterNPOTScale.None;
            atlas.sRGBTexture=true;atlas.mipmapEnabled=true;
            atlas.textureCompression=TextureImporterCompression.Uncompressed;
            atlas.wrapMode=TextureWrapMode.Clamp;
            return;
        }
        if(!assetPath.StartsWith("Assets/Resources/StreetModels/"))return;
        var t=(TextureImporter)assetImporter;
        bool head=assetPath.EndsWith("Head.png");
        t.sRGBTexture=head||assetPath.EndsWith("Color.jpg");
        t.mipmapEnabled=true;t.maxTextureSize=2048;t.anisoLevel=4;
        t.wrapMode=TextureWrapMode.Clamp;
        t.textureCompression=head?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
    }
}
