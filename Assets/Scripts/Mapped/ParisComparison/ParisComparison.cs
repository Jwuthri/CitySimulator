using System;
using System.Collections;
using System.IO;
using UnityEngine;
using System.Globalization;
namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParisComparison(string dir,Func<string,IEnumerator> shot){
            void Check(bool ok,string name){
                if(ok)return;
                Application.Quit(1);
                throw new InvalidOperationException("Paris comparison failed on "+name);
            }
            string refs=Path.Combine(Application.streamingAssetsPath,"ParisComparison")+"/";
            Check(File.Exists(refs+"camera.txt")&&File.Exists(refs+"lavirotte.png"),"comparison assets");
            bool live=Array.IndexOf(Environment.GetCommandLineArgs(),"-atlasQA")<0;
            InitReview(refs+"usage.csv");
            var cameras=File.ReadAllLines(refs+"camera.txt");
            float Number(string s)=>float.Parse(s,CultureInfo.InvariantCulture);
            var uv=cameras[1].Split(' ');
            yield return LaunchRegion(5);
            rate=0;cycle=false;clock=Number(cameras[0]);noticeEnd=0;
            Close();hideUI=true;
            var map=RealRegion.Current;
            MapFeature target=null;
            const int lot=131213;
            foreach(var f in map.regions[RealRegion.Chunk(lot)])
                if(f.type==1&&f.tile==lot&&f.seed==161167068)target=f;
            Check(target!=null,"mapped building");
            const int face=11;
            PhotoFacade.Facing(target,face,out var mid,out var n);
            var r=Vector3.Cross(n,Vector3.up);
            Debug.Log($"ParisQA {city}, mid {mid} normal {n} front {target.frontage} height {target.height} span {PhotoFacade.Width(target,face)}");
            void Pose(int index){
                var a=cameras[index].Split(' ');
                float V(int k)=>Number(a[k]);
                var aim=mid+Vector3.up*(V(4)-mid.y)+r*V(6)+n*V(7);
                var eye=mid+Vector3.up*(V(3)-mid.y)+r*V(2)+n*V(1);
                distance=goalDistance=(eye-aim).magnitude;
                focus=goal=aim;
                var q=Quaternion.LookRotation(aim-eye,Vector3.up);
                tilt=goalTilt=q.eulerAngles.x;angle=goalAngle=q.eulerAngles.y;
                cam.transform.SetPositionAndRotation(eye,q);
                cam.nearClipPlane=.15f;
                cam.fieldOfView=V(5);
            }
            Pose(2);
            for(int i=0;i<46;i++)yield return null;
            PhotoFacade LoadReference(){
                reviewCameras=cameras;
                reviewPhoto=new Texture2D(2,2,TextureFormat.RGB24,false);
                Check(reviewPhoto.LoadImage(File.ReadAllBytes(refs+"lavirotte.png")),"source");
                var corners=new Vector2[4];
                for(int i=0;i<4;i++)corners[i]=new Vector2(Number(uv[2*i])/reviewPhoto.width,1-Number(uv[2*i+1])/reviewPhoto.height);
                var straight=PhotoImport.Rectify(reviewPhoto,corners);
                Check(straight!=null,"reference corners");
                var fit=PhotoImport.Analyze(straight,target,face);Destroy(straight);
                return fit;
            }
            var photo=LoadReference();
            var strips=new Texture2D[cameras.Length];
            for(int mode=0;mode<ModelNames.Length;mode++){
                var name=ModelKeys[mode];
                if(mode==1&&!live){
                    hideUI=false;Pose(2);
                    view.lastSurfaceHit=new SurfaceHit{lot=lot,feature=target};
                    InspectLot(lot);
                    yield return Press(W-94,74);
                    Check(photoPart==target,"selected part");
                    SetPhotoSource(File.ReadAllBytes(refs+"lavirotte.png"));
                    Check(photoDraft!=null,"import");
                    photoDraft.face=face;
                    for(int i=0;i<4;i++)facadeCorners[i]=new Vector2(Number(uv[2*i])/photoSource.width,1-Number(uv[2*i+1])/photoSource.height);
                    Check(FitPhoto(photoSource),"rectification");
                    Debug.Log($"ParisQA local {photoDraft.rows} floors {photoDraft.columns} bays, inset {photoDraft.relief} roof {photoDraft.roof} address {SurveyAddress(tiles[lot])}");
                    Pose(2);
                    for(int j=0;j<15;j++)yield return null;
                    yield return shot("Editor");
                    yield return Press(W-140,650);
                    Check(target.photo!=null&&savedPhotos.ContainsKey(target),"applied");
                    Close();hideUI=true;noticeEnd=0;
                    Check(photo.jpeg==savedPhotos[target].jpeg,"identical live and applied photo");
                }else if(mode>0)view.ShowVariant(target,photo,mode);
                var stats=new Geo();MappedArt.Draw(stats,target,5);
                reviewCounts[mode]=stats.ReviewTriangles;
                Debug.Log($"ParisQA detail {name} {stats.ReviewTriangles} triangles and {stats.Count} vertices, top {stats.TopSince(0):F2} m");
                if(mode>=2)Check(reviewCosts[mode]>0&&reviewCounts[mode]>0,"model and cost "+name);
                if(live&&mode==0)continue;
                for(int i=2;i<(live?3:cameras.Length);i++){
                    string key=cameras[i].Split(' ')[0];
                    int width=key=="Front"||key=="Street"?950:1350, height=key=="Front"||key=="Street"?1400:1080;
                    Pose(i);
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
                    cam.targetTexture=rt;cam.aspect=(float)width/height;
                    for(int j=0;j<(i==2?20:8);j++)yield return null;
                    yield return new WaitForEndOfFrame();
                    var last=RenderTexture.active;RenderTexture.active=rt;
                    var image=new Texture2D(width,height,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,width,height),0,0,false);image.Apply();
                    RenderTexture.active=last;
                    if(!live)File.WriteAllBytes(dir+key+name+".png",image.EncodeToPNG());
                    if(!live&&mode>=2){
                        int group=mode<5?1:2;
                        int slot=Array.IndexOf(ReviewFamilies[group],mode);
                        if(!strips[i])strips[i]=new Texture2D(width*3,height,TextureFormat.RGB24,false);
                        strips[i].SetPixels32(slot*width,0,width,height,image.GetPixels32());
                        if(mode==4||mode==7){
                            strips[i].Apply();
                            File.WriteAllBytes(dir+key+ReviewTabs[group]+".png",strips[i].EncodeToPNG());
                            Destroy(strips[i]);strips[i]=null;
                        }
                    }
                    Debug.Log($"ParisQA {key} {name} {cam.transform.position} {cam.fieldOfView} {clock}");
                    if(i==2&&mode>=1){image.Apply(false,true);reviewFront[mode]=image;}
                    else Destroy(image);
                    cam.targetTexture=null;cam.ResetAspect();RenderTexture.ReleaseTemporary(rt);
                }
            }
            yield return ReviewLoop(target,photo,Pose,shot,!live||Array.IndexOf(Environment.GetCommandLineArgs(),"-parisReplay")>=0);
        }
    }
}
