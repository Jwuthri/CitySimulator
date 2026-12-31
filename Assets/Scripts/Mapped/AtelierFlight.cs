using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Isolated in-memory checks. No saves, uploads, or credentials.
        IEnumerator AtelierFlight(Func<string,IEnumerator> shot){
            void Check(bool ok,string name){
                if(ok){Debug.Log("Atelier passed "+name);return;}
                Application.Quit(1);
                throw new InvalidOperationException("Atelier failed "+name);
            }
            yield return new WaitForEndOfFrame();yield return null;
            yield return OpenRowanStudio();
            var f=photoPart;int id=Index(72,53);
            var original=SelectedPhoto;
            Check(f!=null&&f.tile==id&&original?.Hybrid==true&&original.plan.Valid(),"photo plan");
            Check(original.sample.width>0&&original.ornate,"stone extraction and ornament");
            var g=new Geo();g.StudioShell(f,false);
            Debug.Log("Atelier vertices "+g.Count);
            Check(g.Count>1000&&g.Count<250000,"mesh budget");
            var old=original.plan;
            int i=Array.FindIndex(old.parts,p=>p.kind=="window");
            pickedPart=i;partRepeat=0;craftMode=true;
            yield return shot("Parts");
            AdjustPart(original,10,0,0,0);
            Check(original.plan.parts[i].left==old.parts[i].left+10&&original.retexture,"move one window");
            StepWall();
            SetPhotoSource(TestFacade());
            Check(stagedWalls.Count==1&&photoDraft.face==2&&f.photo.Find(1).Hybrid,"stage second photo");
            Check(CapturePhotos()==null,"preview excluded from saves");
            CommitPhoto(f,photoDraft);
            var layers=CapturePhotos();
            Check(layers.Length==2&&f.photo.Find(1).slice!=f.photo.Find(2).slice,"multi-wall commit");
            var restored=JsonUtility.FromJson<PhotoFacade>(JsonUtility.ToJson(f.photo.Find(1).Single()));
            Check(restored.Valid(f)&&restored.ornate&&restored.retexture,"serialized finish");
            UndoEdit();Check(savedPhotos.Count==0,"whole building undo");
            InspectLot(id);profile=ProfilePage.Studio;
            yield return new WaitForEndOfFrame();
            areaRadius=4;UseReference(original);
            Check(areaTargets.Count>1&&photoDraft?.Hybrid==true,"reference neighborhood preview");
            ApplyDistrict();Check(savedPhotos.Count>1,"reference neighborhood commit");
            UndoEdit();Check(savedPhotos.Count==0,"reference neighborhood undo");
            ToggleHeritage(id);Check(!CanRestyle(f)&&tiles[id].district.historic,"historic lock");
            UndoEdit();Check(!tiles[id].district.historic,"historic undo");
            int cash=wallet.Money;
            InspectLot(id);profile=ProfilePage.Studio;
            yield return new WaitForEndOfFrame();
            CommitPhoto(f,StudioPlans.Make(f,1,"Paris",false),grant:150);
            Check(cash-wallet.Money==150&&studioBids.Exists(b=>b.lot==id&&b.approved),"public contribution");
            UndoEdit();Check(wallet.Money==cash&&savedPhotos.Count==0,"contribution undo");
            var trade=new Tile{kind=Kind.Shops,power=true,water=true,connected=true};
            var network=new Haven.Network();
            int baseShare=network.SalesWeight(trade,26,0);
            trade.studioTrade=2;
            Check(network.SalesWeight(trade,26,0)>baseShare,"café appeal");
            trade.power=false;
            Check(network.SalesWeight(trade,26,0)==baseShare,"no bonus without utilities");
            var restaurant=StudioPlans.Make(f,1,"Haussmann shop",true);
            restaurant.shop=3;restaurant.wear=3;
            restaurant.wrap=false;
            InspectLot(id);profile=ProfilePage.Studio;
            yield return new WaitForEndOfFrame();
            Check(view.DisplayPhoto(f,restaurant),"restaurant preview");
            var dining=new Geo();dining.StudioShell(f,false);
            Check(dining.Count>0,"restaurant geometry");
            Check(PhotoDesign.Body(PhotoMethod.Sol,original.jpeg,13,8,true,null,old,"Blue shutters").Contains("Blue shutters"),"AI revision request");
            ResetProfile();
            InspectLot(id);OpenPlan();StartEyeTour();
            Check(eyeTour&&tourPlan!=null,"interior entrance");
            tourRunning=false;SampleTour(.86f);
            for(int n=0;n<12;n++)yield return null;
            yield return shot("Interior");
            Check(floorActive&&floorStudio.eyeLevel,"eye level camera");
            EndPreview();Close();StartWalk();
            Check(onFoot,"pavement camera");EndWalk();
            Debug.Log("Atelier complete");
        }
    }
}
