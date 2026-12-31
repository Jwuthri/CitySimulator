using System;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        MapFeature photoPart;
        PhotoFacade photoDraft;
        Texture2D photoSource;
        Task<byte[]> choosingPhoto;
        int draggingCorner=-1;
        Vector2 cornerBefore;
        bool photoCompare;
        readonly Vector2[] facadeCorners=new Vector2[4];

        void EndPhoto(bool restore=true){
            if(photoPart==null)return;
            bidPreview=-1;EndBrief();ClosePhotoKey();stagedWalls.Clear();craftMode=cityMode=false;pickedPart=-1;
            ClearDesigns();photoMethod=PhotoMethod.Local;
            if(restore){
                savedPhotos.TryGetValue(photoPart,out var prior);
                view.DisplayPhoto(photoPart,prior);
            }
            if(photoSource)Destroy(photoSource);
            photoSource=null;photoDraft=null;photoPart=null;choosingPhoto=null;
            draggingCorner=-1;photoCompare=false;areaTargets.Clear();
        }

        void FramePhoto(){
            var f=photoPart;
            PhotoFacade.Facing(f,studioFace,out var mid,out var normal);
            float h=f.height-f.minHeight;
            goal=mid;
            goalAngle=angle+DeltaAngle(angle,Atan2(-normal.x,-normal.z)*Rad2Deg+12);
            goalTilt=18;
            goalDistance=Clamp(Max(2.15f*h,1.7f*PhotoFacade.Width(f,studioFace)),11,1350);
        }

        void ResetCorners(){
            facadeCorners[0]=Vector2.zero;facadeCorners[1]=Vector2.right;
            facadeCorners[2]=Vector2.one;facadeCorners[3]=Vector2.up;
        }

        void PreviewPhoto(){
            savedPhotos.TryGetValue(photoPart,out var prior);
            if(!view.DisplayPhoto(photoPart,photoCompare||photoDraft==null?prior:Composite(SelectedPhoto??photoDraft)))
                Notify("Could not preview this photo");
        }

        bool FitPhoto(Texture2D source){
            var image=PhotoImport.Rectify(source,facadeCorners);
            if(!image){Notify("Keep all four corners in order");return false;}
            try{
                int face=studioFace;
                var next=PhotoImport.Analyze(image,photoPart,face);
                if(studioTool==StudioTool.Shop){next.graphic=graphicKind;next.relief=false;}
                else next.rooms=photoDraft?.rooms==true;
                if(!view.DisplayPhoto(photoPart,Composite(next))){
                    Notify("Photo limit reached   ·   Restore another building first");return false;
                }
                ClearDesigns();
                photoDraft=next;photoCompare=false;
                return true;
            }finally{Destroy(image);}
        }

        void SetPhotoSource(byte[] bytes,bool saved=false){
            var next=new Texture2D(2,2,TextureFormat.RGB24,false){wrapMode=TextureWrapMode.Clamp};
            if(!next.LoadImage(bytes)||next.width<16||next.height<16){
                Destroy(next);Notify("Choose a larger JPG, HEIC or PNG photo");return;
            }
            ResetCorners();
            if(!saved&&!FitPhoto(next)){Destroy(next);return;}
            if(photoSource)Destroy(photoSource);
            photoSource=next;
            FramePhoto();
        }

        void TurnPhoto(){
            int w=photoSource.width,h=photoSource.height;
            var src=photoSource.GetPixels32();
            var dst=new Color32[src.Length];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)dst[y+(w-1-x)*h]=src[x+y*w];
            var next=new Texture2D(h,w,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            next.SetPixels32(dst);next.Apply();
            Destroy(photoSource);photoSource=next;
            ResetCorners();FitPhoto(photoSource);
        }

        void DrawCrop(Rect box){
            Fill(box,Recess,8);
            float s=Min((box.width-20)/photoSource.width,(box.height-20)/photoSource.height);
            Vector2 size=new Vector2(photoSource.width,photoSource.height)*s;
            var image=new Rect(box.center-size*.5f,size);
            if(Event.current.type==EventType.Repaint){
                GUI.DrawTexture(image,photoSource);
                if(draggingCorner>=0){
                    if(Input.GetMouseButton(0)){
                        facadeCorners[draggingCorner]=new Vector2(Clamp01((mouseUI.x-image.x)/size.x),Clamp01((image.yMax-mouseUI.y)/size.y));
                    }else{
                        if(!FitPhoto(photoSource))facadeCorners[draggingCorner]=cornerBefore;
                        draggingCorner=-1;
                    }
                }
            }
            Vector2 At(Vector2 uv)=>new Vector2(image.x+uv.x*size.x,image.yMax-uv.y*size.y);
            for(int i=0;i<4;i++){
                var p=At(facadeCorners[i]);var d=At(facadeCorners[(i+1)%4])-p;
                var old=GUI.matrix;
                GUI.matrix=old*Matrix4x4.TRS(p,Quaternion.Euler(0,0,Atan2(d.y,d.x)*Rad2Deg),Vector3.one);
                Fill(R(0,-1,d.magnitude,2),Mint);GUI.matrix=old;
                var handle=R(p.x-11,p.y-11,22,22);
                Fill(R(p.x-7,p.y-7,14,14),Ink,7);
                Fill(R(p.x-5,p.y-5,10,10),draggingCorner==i||handle.Contains(mouseUI)?Gold:Mint,5);
                if(Action(handle,"Drag to a corner of the facade")){
                    draggingCorner=i;cornerBefore=facadeCorners[i];
                }
            }
        }

        void PhotoSheet(float x,float y,MapFeature part){
            bool saved=savedPhotos.TryGetValue(part,out var current);
            if(photoPart==null){
                photoPart=part;
                studioFace=saved?current.face:PhotoFacade.Front(part,cam.transform.position);
                StudioSwitch(!saved?StudioTool.Photo:current.graphic!=0?StudioTool.Shop:
                    string.IsNullOrEmpty(current.jpeg)?StudioTool.Text:StudioTool.Photo);
            }
            if(choosingPhoto!=null&&choosingPhoto.IsCompleted){
                var result=choosingPhoto;choosingPhoto=null;
                try{
                    var bytes=result.GetAwaiter().GetResult();
                    if(bytes!=null)SetPhotoSource(bytes);
                }catch(Exception){Notify("Could not open photo   ·   Try a JPG or PNG");}
            }
            PollDesign();
            LotCard(R(x,y,351,583));
            Txt(R(x+22,y+9,266,30),"Architecture studio",18,White,true);
            if(Sym(R(x+299,y+7,38,33),24,"Close")){Close();return;}
            x+=22;
            if(StudioBar(x,y))return;
            if(cityMode||tiles[part.tile].district.historic){CityStudio(x,y);return;}
            if(craftMode&&SelectedPhoto?.plan!=null){CraftPanel(x,y);return;}
            if(studioTool==StudioTool.Text){TextStudio(x,y,saved);return;}
            if(studioTool==StudioTool.Area){AreaStudio(x,y);return;}
            bool shop=studioTool==StudioTool.Shop;
            if(shop)ShopTypes(x,y);
            if(!photoSource&&shop){
                Txt(R(x,y+168,306,30),"Fit artwork to this wall",17,White,true);
                Txt(R(x,y+207,306,30),"Use a square logo or a wide shop image.",13,Pearl);
                Txt(R(x,y+232,306,30),"Artwork stays in your city save.",13,Muted);
                if(PrimaryButton(R(x,y+286,306,40),choosingPhoto==null?"Choose image":"Choosing…")&&choosingPhoto==null)
                    choosingPhoto=Task.Run(PhotoImport.Choose);
                return;
            }
            if(!photoSource){
                PhotoOptions(x,y);
                return;
            }
            if(!shop)PhotoTabs(x,y);
            DrawCrop(R(x,y+120,306,149));
            Txt(R(x,y+272,190,25),"Drag corners to fit the wall.",13,Pearl);
            if(LotTab(R(x+191,y+271,63,27),"Rotate",false,"Rotate photo clockwise"))TurnPhoto();
            if(LotTab(R(x+255,y+271,51,27),"Refit",false,"Use the whole photo")){ResetCorners();FitPhoto(photoSource);}
            var draft=photoDraft;
            bool changed=false;
            if(Button(R(x,y+305,148,32),choosingPhoto==null?"Change photo":"Choosing…")&&choosingPhoto==null){
                StopDesign();
                choosingPhoto=Task.Run(PhotoImport.Choose);
            }
            if(Button(R(x+156,y+305,150,32),photoCompare?"Show preview":"Compare current",photoCompare)){
                photoCompare=!photoCompare;PreviewPhoto();
            }
            if(shop){
                Txt(R(x,y+355,306,28),"Drag the crop handles to frame your artwork.",13,Pearl);
                Txt(R(x,y+390,306,28),"One storefront image per wall.",13,Muted);
                if(Button(R(x,y+430,148,34),"Face building"))FramePhoto();
                if(current?.Find(studioFace,true)!=null&&Button(R(x+156,y+430,150,34),"Remove artwork")){
                    RemoveArtwork();return;
                }
                if(Button(R(x,y+533,101,35),"Cancel"))ResetProfile();
                else if(PrimaryButton(R(x+109,y+533,197,35),"Apply artwork"))CommitPhoto(part,draft);
                return;
            }
            if(photoMethod!=PhotoMethod.Local){DesignControls(x,y,saved);return;}
            int Step(float dx,float dy,string title,int value,int max){
                Txt(R(x+dx,y+dy,72,32),title,13,White,true);
                float u=x+dx+65;
                if(Button(R(u,y+dy,26,32),"−"))value=Max(1,value-1);
                Txt(R(u+26,y+dy,30,32),value.ToString(),14,Mint,true,1);
                if(Button(R(u+56,y+dy,26,32),"+"))value=Min(max,value+1);
                return value;
            }
            int rows=Step(0,346,"Floors",draft.rows,PhotoFacade.MaxRows);
            int cols=Step(159,346,"Bays",draft.columns,PhotoFacade.MaxColumns);
            if(rows!=draft.rows||cols!=draft.columns){
                draft.rows=rows;draft.columns=cols;changed=true;
                var image=PhotoImport.Rectify(photoSource,facadeCorners);
                draft.openings=image?PhotoImport.Openings(image.GetPixels32(),rows,cols):null;
                if(image)Destroy(image);
            }
            if(Button(R(x,y+387,148,33),"Keep + next wall")){StepWall();return;}
            if(Button(R(x+156,y+387,150,33),draft.relief?"Inset windows":"Flat windows",draft.relief)){
                draft.relief=!draft.relief;if(!draft.relief)draft.rooms=false;changed=true;
            }
            Txt(R(x,y+429,50,33),"Roof",14,White,true);
            int roofs=PhotoFacade.CanPitch(part)?3:2;
            float span=255f/roofs;
            for(int i=0;i<roofs;i++){
                if(LotTab(R(x+51+i*span,y+429,span-2,33),i==0?"Flat":i==1?"Cornice":"Hip",draft.roof==i)){
                    draft.roof=i;changed=true;
                }
            }
            if(changed){photoCompare=false;PreviewPhoto();}
            RoomSwitch(x,y+470,draft);
            if(saved){
                if(Button(R(x+156,y+470,150,32),"Restore original")){CommitPhoto(part,null);return;}
            }else Txt(R(x+156,y+470,150,32),RoundToInt(part.height)+" m   ·   "+(part.generated?"Local":"Mapped"),13,Muted,true,1);
            Txt(R(x,y+506,306,22),RoomNote(draft),13,Pearl);
            if(Button(R(x,y+533,101,35),"Cancel"))ResetProfile();
            else if(PrimaryButton(R(x+109,y+533,197,35),"Apply building"))CommitPhoto(part,draft);
        }
    }
}
