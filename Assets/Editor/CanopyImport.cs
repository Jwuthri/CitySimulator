using UnityEditor;
class CanopyImport:AssetPostprocessor
{
    void OnPreprocessTexture(){
        if(assetPath!="Assets/Resources/ParkBranch.png" && assetPath!="Assets/Resources/ParkBark.png")return;
        var t=(TextureImporter)assetImporter;
        t.mipmapEnabled=true;
        t.maxTextureSize=1024;
        t.anisoLevel=4;
        if(assetPath.EndsWith("ParkBranch.png")){
            t.alphaIsTransparency=true;t.mipMapsPreserveCoverage=true;
            t.alphaTestReferenceValue=.38f;
            t.wrapMode=UnityEngine.TextureWrapMode.Clamp;
        }
    }
}
