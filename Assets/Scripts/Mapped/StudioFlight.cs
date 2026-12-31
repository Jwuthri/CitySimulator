using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator StudioFlight(Func<string,IEnumerator> shot){
            void Check(bool ok,string step){
                if(ok)return;
                Application.Quit(1);
                throw new InvalidOperationException("Studio check failed on "+step);
            }
            IEnumerator Settle(){
                focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;
                PlaceCamera();view.Rebuild(true);
                for(int i=0;i<12;i++)yield return null;
            }
            rate=0;noticeEnd=0;compactHud=true;
            // The first GUI layout sets W and the scale used by Press.
            yield return new WaitForEndOfFrame();
            yield return null;
            int id=Index(72,53);  // The HUD labels the first address 1 / 1.
            Debug.Log("Studio address "+LotTitle(id)+" "+tiles[id].kind+" level "+tiles[id].level);
            var f=view.StudioPart(id);
            Check(f!=null&&f.generated,"generated building");
            int people=tiles[id].people,jobs=tiles[id].jobs;
            InspectLot(id);
            yield return Press(W-78,73);
            if(photoPart!=f)yield return shot("StudioTabFailure");
            Check(photoPart==f,"studio tab");
            FramePhoto();yield return Settle();yield return shot("Studio");
            SetPhotoSource(TestFacade());
            Check(photoDraft!=null&&f.photo!=null&&CapturePhotos()==null,"generated preview");
            yield return Settle();yield return shot("Wall");
            yield return Press(W-145,650);
            Check(savedPhotos.Count==1,"apply");
            yield return Press(W-78,73);
            yield return Press(W-129,120);
            Check(studioFace==1&&photoDraft==null,"switch wall");
            yield return Press(W-240,160);
            Check(studioTool==StudioTool.Text,"describe tab");
            // Focus by name selects all the text, so start with an empty box.
            studioBrief="";
            yield return Press(W-180,300);
            Check(writingBrief&&HudEvent(Event.KeyboardEvent("a")),"keys reach the brief");
            foreach(var key in new[]{"a","b","c","backspace"}){
                testDirectoryKey=Event.KeyboardEvent(key);
                for(int n=0;n<5&&testDirectoryKey!=null;n++)yield return null;
            }
            Check(studioBrief=="ab","typing and deleting, got \""+studioBrief+"\"");
            EndBrief();
            studioBrief="4 floors, 4 bays, Art Deco with balconies";
            yield return Press(W-180,460);
            Check(photoDraft?.plan?.Valid()==true&&photoDraft.rows==4&&photoDraft.columns==4&&photoDraft.rooms,"offline brief");
            Check(PhotoDesign.Body(PhotoMethod.Sol,null,10,12,true,studioBrief).Contains(studioBrief)&&
                !PhotoDesign.Body(PhotoMethod.Luna,null,10,12,true,studioBrief).Contains("input_image"),"text only request");
            yield return Settle();yield return shot("Describe");
            yield return Press(W-145,650);
            Check(f.photo.Find(0)?.jpeg!=null&&f.photo.Find(1)?.plan!=null,"independent walls");
            yield return Press(W-78,73);
            yield return Press(W-198,160);
            Check(studioTool==StudioTool.Shop,"shop tab");
            SetPhotoSource(TestFacade());
            yield return Press(W-145,650);
            Check(f.photo.Find(1,true)?.graphic==2&&CapturePhotos().Length==3,"shop");
            yield return Press(W-78,73);
            RemoveArtwork();
            Check(CapturePhotos().Length==2&&f.photo.Find(1)?.plan!=null,"remove artwork in isolation");
            UndoEdit();
            Check(CapturePhotos().Length==3,"undo artwork removal");
            Save(true);FinishSave();LoadCity(true);
            f=view.StudioPart(id);
            Check(f?.photo?.Find(0)?.jpeg!=null&&f.photo.Find(1)?.plan?.Valid()==true&&
                f.photo.Find(1,true)?.graphic==2&&f.photo.Find(0).slice!=f.photo.Find(1,true).slice,"reload");
            Check(tiles[id].people==people&&tiles[id].jobs==jobs,"simulation");
            InspectLot(id);yield return Press(W-78,73);yield return Press(W-136,160);
            Check(studioTool==StudioTool.Area,"area tab");
            areaRadius=8;AreaPreview();
            int count=areaTargets.Count;
            Check(count>0&&!areaTargets.Contains(f),"exclude hand edits");
            foreach(var style in StudioPlans.Styles)foreach(var target in areaTargets)
                Check(StudioPlans.Make(target,0,style,false).plan.Valid(),"valid "+style);
            yield return shot("Area");ApplyDistrict();
            Check(savedPhotos.Count==count+1,"style district");
            Close();goal=Pos(id%N,id/N);goalDistance=168;goalTilt=38;
            yield return Settle();yield return shot("Neighborhood");
            UndoEdit();Check(savedPhotos.Count==1&&CapturePhotos().Length==3,"district undo");
            var side=f.photo.Find(1);
            float width=PhotoFacade.Width(f,1);
            var window=StudioRooms.Window(side,width,f.height);
            Debug.Log($"Studio size {width} by {f.height} room {window}");
            PhotoFacade.Facing(f,1,out var mid,out var front);
            goal=mid+Vector3.Cross(front,Vector3.up)*(window.center.x-width*.5f);
            goal.y=window.center.y;goalAngle=Mathf.Atan2(-front.x,-front.z)*Mathf.Rad2Deg;goalTilt=7;goalDistance=8;
            yield return Settle();yield return shot("Room");
            Debug.Log($"Studio room {window} occupants {view.indoorCount} height {f.height} width {width}");
            Check(view.indoorCount>0,"indoor motion");
            Debug.Log($"Studio passed, {count} neighbors, independent walls, artwork, room, save and undo");
        }
    }
}
