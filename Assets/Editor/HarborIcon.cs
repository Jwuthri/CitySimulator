using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using System.IO;
using static UnityEngine.Mathf;

public static class HarborIcon
{
    static Color C(int hex)=>Haven.Geo.C(hex,255);
    static Color Paint(float x,float y)
    {
        float dx=Max(0,Abs(x-50)-24),dy=Max(0,Abs(y-50)-24);
        float edge=Sqrt(dx*dx+dy*dy);
        if(edge>=18)return Color.clear;
        Color col=Color.Lerp(C(0x143658),C(0x092039),y*.01f);
        float a=x-66,b=y-68;
        if(a*a+b*b<116)col=Color.Lerp(C(0xff9764),C(0xffdf87),(y-57)/20);
        void Tower(float cx,float height,float size,int front,int side){
            float u=(x-cx)/size;
            if(u< -1||u>.54f||y>height+Min(.39f*u,-.69f*u)*size)return;
            float v=y-Min(.39f*u,-.69f*u)*size;
            col=Color.Lerp(C(0x126284),C(u<0?front:side),Clamp01((y-23)/40));
            if(v<height-3&&v>31&&(v%4.3f<.62f||Abs(u)%.30f<.048f))
                col=Color.Lerp(col,C(0x0c456b),u<0?.39f:.52f);
        }
        Tower(70,55,13,0xbef5ed,0x43a9c1);
        Tower(48,80,15,0x66edd4,0x34b8ce);
        Tower(30,54,11,0xfff6da,0xf0a877);
        Tower(58,49,11,0xffffff,0x7cd6de);
        float wave=Sin(x*.129f+1.65f)*3;
        if(y<34+wave)col=C(0x102947);
        if(y<30+wave&&y>24+wave&&x>16&&x<84)col=C(0x70efcf);
        if(y<20+wave*.62f&&y>17+wave*.62f&&x>29&&x<71)col=C(0x3d9dbf);
        if(edge>17.45f)col=Color.Lerp(col,Color.white,.17f);
        return col;
    }

    public static void Install()
    {
        const string path="Assets/Tidehaven.png";
        if(!File.Exists(path)){
            const int size=1024;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=Paint(x*100f/size,y*100f/size);
            tex.SetPixels32(pixels);tex.Apply();
            File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency=true;importer.SaveAndReimport();
        }
        var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown,new[]{icon},IconKind.Any);
    }
}
