using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A known pattern gives deterministic checks for UV orientation,
        // repeated-bay detection and persistence without opening a file dialog.
        static byte[] TestFacade(){
            const int n=240;
            var image=new Texture2D(n,n,TextureFormat.RGB24,false);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                int u=x%60,v=y%80;
                bool glass=u>=13&&u<47&&v>=16&&v<66;
                int rgb=v<=4||v>=76||u<=2||u>=57?0xf7e6c2:0xb55c35;
                if(glass)rgb=u==30||u==31||v==52?0xfff1d1:x<60?0x0e4762:0x182536;
                if(y<68&&x>=73&&x<107)rgb=0x283f33;
                image.SetPixel(x,y,Geo.C(rgb,255));
            }
            image.Apply();
            var bytes=image.EncodeToPNG();Destroy(image);return bytes;
        }

        IEnumerator PhotoFlight(Func<string,IEnumerator> shot){
            void Check(bool ok,string name){
                if(ok)return;
                Application.Quit(1);
                throw new InvalidOperationException("Photo check failed on "+name);
            }
            yield return LaunchRegion(6);
            rate=0;noticeEnd=0;
            distance=goalDistance=375;tilt=goalTilt=68;
            PlaceCamera();
            yield return shot("StreetNames");
            Check(signCount>0&&signCount<=10,"visible street names");
            ToggleStreetNames();yield return new WaitForEndOfFrame();
            Check(signCount==0,"street toggle");ToggleStreetNames();
            var map=RealRegion.Current;
            MapFeature target=null;
            float best=float.MaxValue;
            foreach(var district in map.regions)if(district!=null)foreach(var f in district){
                if(f.type!=1||f.frontage<0||f.parts!=null||!f.apartments||Bay.Protected(f.tile))continue;
                var width=PhotoFacade.Width(f,f.frontage);
                float rank=Mathf.Abs(width-13)+Mathf.Abs(f.height-10)+(f.pickBounds.center-focus).magnitude*.005f;
                if(rank<best){best=rank;target=f;}
            }
            Check(target!=null,"street-facing survey");
            int lot=target.tile,people=tiles[lot].people,jobs=tiles[lot].jobs;
            view.lastSurfaceHit=new SurfaceHit{lot=lot,feature=target};
            InspectLot(lot);
            yield return Press(W-94,74);
            Check(photoPart==target,"open photo tab");
            Check(photoMethod==PhotoMethod.Local&&photoRequest==null,"offline default");
            yield return shot("PhotoChoices");
            yield return Press(W-215,250);
            Check(photoMethod==PhotoMethod.Luna,"Luna option");
            yield return Press(W-215,320);
            Check(photoMethod==PhotoMethod.Sol,"Sol option");
            yield return Press(W-215,390);
            Check(photoMethod==PhotoMethod.Local&&photoRequest==null,"local option");
            SetPhotoSource(TestFacade());
            Check(photoDraft!=null&&photoDraft.rows==3&&photoDraft.columns==4,"measured facade");
            Check(photoDraft.openings[2]>0&&photoDraft.openings[6]==0,"window sill and doorway");
            focus=goal;distance=goalDistance;tilt=goalTilt;angle=goalAngle;PlaceCamera();
            for(int j=0;j<18;j++)yield return null;
            yield return shot("PhotoPreview");
            PickStreet(cam.WorldToScreenPoint(goal));
            Check(pressedSurface.feature==target&&view.lastSurfaceHit.feature==target,"pick photo facade");
            Check(SnapshotNow().photos==null,"exclude preview from autosave");
            yield return Press(W-109,421);
            Check(target.photo==null,"compare original");
            yield return Press(W-109,421);
            Check(target.photo!=null,"resume preview");
            yield return Press(W-300,650);
            Check(target.photo==null&&savedPhotos.Count==0,"discard preview");
            yield return Press(W-94,74);
            SetPhotoSource(TestFacade());
            yield return Press(W-140,650);
            Check(target.photo!=null&&savedPhotos.Count==1,"apply");
            UndoEdit();
            Check(target.photo==null&&savedPhotos.Count==0,"undo");
            yield return Press(W-94,74);
            SetPhotoSource(TestFacade());
            // Exercise the response path with a fixed plan. Diagnostic modes
            // never use a player's API key or make a billable photo request.
            yield return Press(W-198,200);
            Check(photoMethod==PhotoMethod.Sol&&photoRequest==null&&SelectedPhoto==null,"no automatic upload");
            yield return shot("PhotoSolSetup");
            yield return Press(W-200,541);
            Check(photoKeyDraft!=null&&typing&&photoRequest==null,"photo key setup");
            yield return Press(96,303);
            Check(photoKeyDraft==null&&!typing&&photoRequest==null,"cancel setup");
            var body=PhotoDesign.Body(PhotoMethod.Sol,"QA",14,12,true);
            Check(body.Contains("gpt-6.2-sol")&&body.Contains("data:image/jpeg;base64,QA")&&
                body.Contains("\"store\":false")&&!body.Contains("Authorization"),"Sol request");
            Check(PhotoDesign.Body(PhotoMethod.Luna,"QA",14,12,false).Contains("gpt-6-luna"),"Luna request");
            string plan=@"{""wall"":""d1af8b"",""trim"":""fff2d8"",""metal"":""283542"",""glass"":""385369"",""roofColor"":""536579"",""roof"":""cornice"",""parts"":[
                {""kind"":""arched_door"",""left"":405,""bottom"":0,""right"":595,""top"":290,""count"":1},
                {""kind"":""window"",""left"":32,""bottom"":72,""right"":330,""top"":260,""count"":2},
                {""kind"":""window"",""left"":670,""bottom"":72,""right"":968,""top"":260,""count"":2},
                {""kind"":""arched_window"",""left"":35,""bottom"":370,""right"":965,""top"":612,""count"":4},
                {""kind"":""curved_balcony"",""left"":155,""bottom"":360,""right"":845,""top"":452,""count"":1},
                {""kind"":""band"",""left"":0,""bottom"":645,""right"":1000,""top"":662,""count"":1},
                {""kind"":""oval"",""left"":40,""bottom"":720,""right"":960,""top"":910,""count"":4}]}";
            string reply="{\"status\":\"completed\",\"output\":[{\"type\":\"reasoning\"},{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\""+
                plan.Replace("\n","").Replace("\r","").Replace("\"","\\\"")+"\"}]}]}";
            var invalid=PhotoDesign.Decode(reply);
            invalid.parts[0].count=int.MaxValue;
            Check(!invalid.Valid(),"bound repeats");
            invalid.parts[0].count=1;invalid.parts[0].top=1001;
            Check(!invalid.Valid(),"bound shape");
            photoRequest=Task.FromResult(PhotoDesign.Decode(reply));
            yield return null;yield return null;
            Check(SelectedPhoto?.method==PhotoMethod.Sol&&target.photo?.method==PhotoMethod.Sol,"plan preview");
            var geo=new Geo();MappedArt.Draw(geo,target,6);
            Check(geo.ReviewTriangles>200&&SnapshotNow().photos==null,"plan mesh and draft isolation");
            yield return shot("PhotoPlanFixture");
            yield return Press(W-300,200);
            Check(SelectedPhoto==null&&target.photo.method==PhotoMethod.Local,"local fallback");
            photoRequest=Task.FromException<FacadePlan>(new System.IO.InvalidDataException("Invalid design"));
            yield return null;yield return null;
            Check(photoStatus!=null&&SelectedPhoto==null&&target.photo.method==PhotoMethod.Local,"failed generation");
            yield return Press(W-198,200);
            Check(SelectedPhoto?.method==PhotoMethod.Sol&&photoRequest==null,"cached preview");
            yield return Press(W-140,650);
            Check(target.photo?.method==PhotoMethod.Sol&&savedPhotos.Count==1,"apply design");
            Save(true);FinishSave();LoadCity(true);
            Check(savedPhotos.Count==1,"saved design");
            foreach(var pair in savedPhotos){
                target=pair.Key;
                Check(target.photo?.method==PhotoMethod.Sol&&target.photo.plan.Valid(),"restored plan");
                view.lastSurfaceHit=new SurfaceHit{lot=lot,feature=target};
            }
            InspectLot(lot);yield return Press(W-94,74);
            Check(photoMethod==PhotoMethod.Sol&&photoRequest==null,"reopen offline");
            yield return Press(W-95,200);
            Check(photoMethod==PhotoMethod.Local&&SelectedPhoto.method==PhotoMethod.Local,"switch to local");
            SetPhotoSource(TestFacade());
            Check(photoResults[(int)PhotoMethod.Sol]==null,"invalidate on new crop");
            yield return Press(W-140,650);
            Check(target.photo.method==PhotoMethod.Local,"replace plan with local");
            Debug.Log("Atlas local, Luna and Sol photo choices passed with offline fixture");
            var jpeg=target.photo.jpeg;
            Save(true);FinishSave();LoadCity(true);
            Check(RealRegion.Current!=map&&savedPhotos.Count==1,"saved model");
            foreach(var pair in savedPhotos){
                Check(pair.Key.seed==target.seed&&pair.Key.tile==lot&&pair.Key.photo.jpeg==jpeg,"restored part");
                view.lastSurfaceHit=new SurfaceHit{lot=lot,feature=pair.Key};
            }
            Check(tiles[lot].people==people&&tiles[lot].jobs==jobs,"simulation preserved");
            rate=0;noticeEnd=0;yield return shot("PhotoSaved");
            InspectLot(lot);yield return Press(W-94,74);
            yield return Press(W-110,585);
            Check(savedPhotos.Count==0&&view.SurveyBuilding(lot).photo==null,"restore default");
            UndoEdit();
            Check(savedPhotos.Count==1&&view.SurveyBuilding(lot).photo!=null,"undo restore");
            Debug.Log("Atlas street names and photo building checks passed");
        }
    }
}
