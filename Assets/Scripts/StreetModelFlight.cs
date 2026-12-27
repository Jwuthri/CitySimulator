using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Render the same view into a fixed-size target in windowed and
        // batch diagnostics. Sample the active renderer, including shadows.
        IEnumerator SkylineFlight(){
            string folder=Path.GetDirectoryName(Application.dataPath)+"/../";
            var film=new RenderTexture(1600,960,24){antiAliasing=4};
            var image=new Texture2D(film.width,film.height,TextureFormat.RGB24,false);
            var prior=cam.targetTexture;
            rate=0;hideUI=true;cycle=false;
            cam.targetTexture=film;
            try{
                foreach(string name in new[]{"Harbor","Sunset","Night"}){
                    clock=name=="Harbor"?10.5f:name=="Sunset"?17.5f:22;
                    distance=name=="Harbor"?395:310;
                    tilt=name=="Harbor"?37:15;
                    angle=-25;PlaceCamera();
                    view.Rebuild(true);
                    for(int k=0;k<10;k++)yield return null;
                    cam.Render();
                    var old=RenderTexture.active;
                    RenderTexture.active=film;
                    image.ReadPixels(new Rect(0,0,film.width,film.height),0,0);
                    image.Apply();RenderTexture.active=old;
                    var data=image.GetRawTextureData<byte>();
                    int missing=0;
                    for(int j=0;j<data.Length;j+=3)
                        if(data[j]>240 && data[j+1]<16 && data[j+2]>240)missing++;
                    if(missing>150)throw new System.InvalidOperationException("Unshaded pixels in "+name);
                    File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
                    Debug.Log($"Skyline {name} GPU active {view.StreetGpuActive}, placements {view.StreetGpuInputs}, magenta pixels {missing}");
                }
            }finally{
                cam.targetTexture=prior;film.Release();Destroy(film);Destroy(image);
            }
            Debug.Log("Skyline finished");Application.Quit();
        }

        // -havenQA -streetModels. Use a real GPU render target so this
        // also works in batch mode without a window's system framebuffer.
        IEnumerator StreetModelFlight(string dir){
            for(int i=0;i<StreetModels.Count;i++){
                var model=view.streetLibrary[i];
                if(model.near==model.far || model.near.vertexCount<=model.far.vertexCount ||
                    !model.material.GetTexture("_BaseMap") || !model.material.GetTexture("_SurfaceMap") ||
                    !model.material.shader.isSupported)
                    throw new System.Exception("Street asset failed "+i);
            }
            Debug.Log($"Verified {StreetModels.Count} street models");
            var film=new RenderTexture(1600,960,24){antiAliasing=4};
            var image=new Texture2D(film.width,film.height,TextureFormat.RGB24,false);
            var prior=cam.targetTexture;
            cam.targetTexture=film;
            rate=0;localTime=7.92f;
            IEnumerator Shot(string name){
                PlaceCamera();view.Rebuild(true);
                for(int i=0;i<5;i++)yield return null;
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=film;
                image.ReadPixels(new Rect(0,0,film.width,film.height),0,0);
                image.Apply();RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());
                Debug.Log($"Street model capture {name}, GPU {traffic.ActorGpuActive}, inputs {traffic.ActorGpuInputs}");
            }
            try{
                foreach(var kind in new[]{StreetKind.Walker,StreetKind.Driver}){
                    Close();angle=-24;tilt=38;distance=252;focus=Grid.Pos(55,55);PlaceCamera();
                    for(int j=0;j<5;j++)yield return null;
                    if(!StreetTour(kind))throw new System.Exception("Street tour failed "+kind);
                    angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;
                    yield return Shot(kind.ToString());
                    following=false;Close();
                }
                for(int lot=Grid.N;lot<tiles.Length;lot++){
                    var t=tiles[lot];
                    if(t.people<1 || !Architecture.HasDrivewayCar(t,Grid.StyleSeed(lot%Grid.N,lot/Grid.N)) ||
                        tiles[lot-Grid.N].kind!=Kind.Road)continue;
                    angle=-15;tilt=23;distance=29;
                    focus=Grid.Pos(lot%Grid.N,lot/Grid.N)+Vector3.up*3;
                    yield return Shot("Residence");
                    PickStreet(cam.WorldToScreenPoint(focus));
                    if(pressedLot!=lot)throw new System.Exception($"Residence pick failed {lot} vs {pressedLot}");
                    break;
                }
            }finally{
                cam.targetTexture=prior;film.Release();Destroy(film);Destroy(image);
            }
            Debug.Log("Street models finished");
            Application.Quit();
        }
    }
}
