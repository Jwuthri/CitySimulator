using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        PhotoMethod photoMethod;
        readonly PhotoFacade[] photoResults=new PhotoFacade[3];
        CancellationTokenSource photoCancel;
        Task<FacadePlan> photoRequest;
        string photoStatus;
        string photoKeyDraft;
        GUIStyle photoKeyStyle;

        PhotoFacade SelectedPhoto=>photoMethod==PhotoMethod.Local?photoDraft:photoResults[(int)photoMethod];
        static string PhotoLabel(PhotoMethod method)=>method==PhotoMethod.Local?"Local photo":method==PhotoMethod.Luna?"Luna":"Sol";

        string PhotoKey(){
            int slot=(int)SearchBackend.OpenAI;
            var key=sessionKeys[slot];
            return string.IsNullOrWhiteSpace(key)?Environment.GetEnvironmentVariable(SearchProvider.Keys[slot]):key;
        }

        // Use the same session key as AI search. Editing it here leaves the
        // search provider and the player's query unchanged.
        void EditPhotoKey(){
            CloseAssistant();
            photoKeyDraft=sessionKeys[(int)SearchBackend.OpenAI]??"";
            typing=focusSearch=true;
        }

        void ClosePhotoKey(bool apply=false){
            if(photoKeyDraft==null)return;
            if(apply)sessionKeys[(int)SearchBackend.OpenAI]=photoKeyDraft.Trim();
            photoKeyDraft=null;typing=focusSearch=false;
        }

        void DrawPhotoKey(){
            var e=Event.current;
            var box=R(22,136,418,202);
            if(e.type==EventType.MouseDown&&!box.Contains(mouseUI)){ClosePhotoKey();return;}
            if(e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)){
                ClosePhotoKey(true);e.Use();return;
            }
            Card(box,13);
            Txt(R(40,148,360,28),"OpenAI for Photo to 3D",18,White,true);
            Txt(R(40,180,381,23),"Use an OpenAI API key for Luna and Sol.",14,Pearl);
            if(photoKeyStyle==null){
                photoKeyStyle=new GUIStyle{font=normal,fontSize=15,alignment=TextAnchor.MiddleLeft,
                    clipping=TextClipping.Clip,padding=new RectOffset(9,9,0,0)};
                photoKeyStyle.normal.textColor=photoKeyStyle.focused.textColor=White;
            }
            var input=R(40,211,382,34);
            Fill(input,Soft,6);
            GUI.SetNextControlName("photo-api-key");
            photoKeyDraft=GUI.PasswordField(input,photoKeyDraft,'•',512,photoKeyStyle);
            if(focusSearch){GUI.FocusControl("photo-api-key");focusSearch=false;}
            Txt(R(40,250,382,25),"Shared with AI search for this session only.",13,Muted);
            if(Button(R(40,286,143,36),"Cancel")){ClosePhotoKey();return;}
            bool empty=string.IsNullOrWhiteSpace(photoKeyDraft);
            if(empty&&string.IsNullOrEmpty(sessionKeys[(int)SearchBackend.OpenAI]))
                Txt(R(195,286,227,36),"Use session key",14,Muted,true,1);
            else if(PrimaryButton(R(195,286,227,36),empty?"Clear session key":"Use session key"))ClosePhotoKey(true);
        }

        void StopDesign(){
            photoCancel?.Cancel();
            photoCancel?.Dispose();
            photoCancel=null;photoRequest=null;photoStatus=null;
        }

        void ClearDesigns(){
            StopDesign();
            Array.Clear(photoResults,0,photoResults.Length);
        }

        void SelectMethod(PhotoMethod method){
            if(method==photoMethod)return;
            StopDesign();
            photoMethod=method;photoCompare=false;
            if(photoDraft!=null)PreviewPhoto();
        }

        void NextPhotoWall(){
            int n=PhotoFacade.Faces(photoPart);
            do{studioFace=(studioFace+1)%n;}while(PhotoFacade.Width(photoPart,studioFace)<=.1f);
            photoDraft.face=studioFace;photoMethod=PhotoMethod.Local;
            ClearDesigns();photoCompare=false;
            PreviewPhoto();FramePhoto();
        }

        void RequestDesign(string change=null){
            if(photoMethod==PhotoMethod.Local||photoRequest!=null||photoDraft==null||choosingPhoto!=null||diagnostic)return;
            string key=PhotoKey();
            if(string.IsNullOrWhiteSpace(key))return;
            var previous=change==null?null:SelectedPhoto;
            var body=PhotoDesign.Body(photoMethod,photoDraft.jpeg,PhotoFacade.Width(photoPart,photoDraft.face),
                photoPart.height-photoPart.minHeight,PhotoFacade.CanPitch(photoPart),photoDraft.brief,previous?.plan,change);
            photoCancel=new CancellationTokenSource();
            photoRequest=PhotoDesign.Generate(body,key,photoCancel.Token);
            photoStatus=null;
        }

        void PollDesign(){
            if(photoRequest==null||!photoRequest.IsCompleted)return;
            var result=photoRequest;
            StopDesign();
            try{
                var plan=result.GetAwaiter().GetResult();
                var previous=SelectedPhoto;
                var model=(previous??photoDraft).Copy();
                model.method=photoMethod;
                model.plan=plan;
                model.mansard=plan.roof=="mansard";
                model.roof=plan.roof=="flat"?0:(plan.roof=="hip"||model.mansard)&&PhotoFacade.CanPitch(photoPart)?2:1;
                model.ornate=plan.ornament||plan.shutterColor==null&&plan.material=="stone"&&
                    Array.Exists(plan.parts,p=>p.kind=="balcony"||p.kind=="curved_balcony");
                model.shutters=Max(0,FacadePlan.Color(plan.shutterColor));
                if(previous!=null){
                    model.retexture=true;
                    if(previous.plan.wall!=plan.wall||previous.plan.material!=plan.material)model.plainFinish=true;
                }
                if(model.Hybrid)model.sample=FindSwatch(model);
                pickedPart=-1;
                if(!view.DisplayPhoto(photoPart,Composite(model)))throw new InvalidDataException("Cannot preview this design.");
                photoResults[(int)photoMethod]=model;
                photoCompare=false;
            }catch(OperationCanceledException){photoStatus="Timed out. Try Local or retry.";}
            catch(InvalidDataException e){photoStatus=e.Message;}
            catch(Exception){photoStatus="No preview. Check OpenAI or try Local.";}
        }

        void PhotoOptions(float x,float y){
            Txt(R(x,y+83,306,25),"How should we build it?",16,White,true);
            void Option(int index,PhotoMethod method,string title,string note,string badge){
                bool active=photoMethod==method;
                var r=R(x,y+118+index*72,306,65);
                Fill(r,active?Solid(0x25534e):r.Contains(mouseUI)?Solid(0x244a4c):Recess,8);
                if(active)Outline(r,Mint,8);
                Txt(R(r.x+13,r.y+6,168,25),title,16,White,true);
                Txt(R(r.x+164,r.y+6,128,25),badge,12,active?Mint:Muted,true,2);
                Txt(R(r.x+13,r.y+31,283,26),note,13,Pearl);
                if(Action(r))SelectMethod(method);
            }
            Option(0,PhotoMethod.Luna,"Luna","Build a simple 3D facade at low cost.","OpenAI  ·  6");
            Option(1,PhotoMethod.Sol,"Sol","Model arches, balconies and fine details.","OpenAI  ·  6.2");
            Option(2,PhotoMethod.Local,"Local photo","Fit the photo directly onto the building.","Free  ·  Offline");
            Txt(R(x,y+342,306,23),"Choose a clear front view, then fit the crop.",13,Pearl);
            bool local=photoMethod==PhotoMethod.Local;
            Txt(R(x,y+366,306,23),local?"No AI account or upload needed.":"Only Generate sends the crop to OpenAI.",13,local?Mint:Gold);
            if(PrimaryButton(R(x,y+404,306,41),choosingPhoto!=null?"Choosing photo…":"Choose photo")&&choosingPhoto==null)
                choosingPhoto=Task.Run(PhotoImport.Choose);
            Txt(R(x,y+451,306,22),"JPG, PNG or HEIC",12,Muted,false,1);
            if(savedPhotos.ContainsKey(photoPart)&&Button(R(x,y+500,306,34),"Restore original building"))CommitPhoto(photoPart,null);
        }

        void PhotoTabs(float x,float y){
            Fill(R(x,y+81,306,33),Recess,7);
            void Tab(int index,PhotoMethod method){
                if(LotTab(R(x+3+index*101,y+84,98,27),studioTool==StudioTool.Text&&method==PhotoMethod.Local?"Offline":PhotoLabel(method),photoMethod==method))SelectMethod(method);
            }
            Tab(0,PhotoMethod.Luna);Tab(1,PhotoMethod.Sol);Tab(2,PhotoMethod.Local);
        }

        void DesignControls(float x,float y,bool saved){
            string label=PhotoLabel(photoMethod);
            bool pending=photoRequest!=null, ready=SelectedPhoto!=null;
            bool connected=!diagnostic&&!string.IsNullOrWhiteSpace(PhotoKey());
            string status=pending?"Generating with "+label+"…":ready?label+" preview ready":"Local preview";
            Txt(R(x,y+345,306,25),photoStatus??(photoCompare?"Current building":status),photoStatus==null?15:13,photoStatus==null?White:Gold,true);
            string hint=pending?"Cancel to keep editing the photo.":ready?"Switch previews without another request.":
                connected?"OpenAI receives the fitted image and size.":"Connect your OpenAI key or use Local.";
            Txt(R(x,y+370,306,22),hint,13,Pearl);
            Txt(R(x,y+392,306,22),pending?"OpenAI may charge for work in progress.":ready?"The plan and crop stay in your city save.":
                connected?"Generating a preview uses API credits.":"The photo stays here until you generate.",13,Muted);
            if(pending){
                if(Button(R(x,y+423,306,36),"Cancel request"))StopDesign();
            }else if(!connected&&!ready){
                if(PrimaryButton(R(x,y+423,306,36),"Set up OpenAI"))EditPhotoKey();
            }else if(ready){
                RoomSwitch(x,y+423,SelectedPhoto);
                if(PrimaryButton(R(x+156,y+423,150,32),"Edit details  ›")){craftMode=true;pickedPart=-1;}
            }else if(PrimaryButton(R(x,y+423,306,36),"Generate with "+label))RequestDesign();
            if(!pending&&Button(R(x,y+470,148,32),ready?"Keep + next wall":"Next wall  ›")){if(ready)StepWall();else NextPhotoWall();return;}
            if(SelectedPhoto!=null)Txt(R(x,y+505,306,24),stagedWalls.Count>0?$"{stagedWalls.Count} other wall(s) ready to apply":RoomNote(SelectedPhoto),13,Pearl);
            if(saved){
                if(Button(R(x+156,y+470,150,32),"Restore original")){CommitPhoto(photoPart,null);return;}
            }else if(connected&&!pending){
                if(Button(R(x+156,y+470,150,32),"OpenAI key"))EditPhotoKey();
            }else Txt(R(x+156,y+470,150,32),RoundToInt(photoPart.height)+" m   ·   "+(photoPart.generated?"Local":"Mapped"),13,Muted,true,1);
            if(Button(R(x,y+533,101,35),"Cancel"))ResetProfile();
            else if(SelectedPhoto!=null){
                if(PrimaryButton(R(x+109,y+533,197,35),"Apply building"))CommitPhoto(photoPart,SelectedPhoto);
            }else if(Button(R(x+109,y+533,197,35),"Edit local photo"))SelectMethod(PhotoMethod.Local);
        }
    }
}
