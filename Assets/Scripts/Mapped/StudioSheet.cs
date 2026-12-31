using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        enum StudioTool { Photo, Text, Shop, Area }
        static readonly string[] studioNames={"Photo","Describe","Shop","Area","City"};
        static readonly string[] shopTypes={"Logo","Sign","Shopfront","Ad"};
        static readonly string[] faceNames={"Front","Right","Rear","Left"};
        StudioTool studioTool;
        int studioFace,graphicKind=2,areaStyle,areaRadius=4;
        string studioBrief="Haussmann with arched windows and balconies";
        bool writingBrief;
        GUIStyle briefStyle;
        readonly List<MapFeature> areaTargets=new();

        // Optional playable start in Port Azure. Keep the normal save and
        // import controls enabled and let the inspector initialize the draft.
        System.Collections.IEnumerator OpenRowanStudio(){
            SetSpeed(0);
            int lot=Index(72,53);
            PickTool(0);
            InspectLot(lot);
            cardsOpen=false;
            profile=ProfilePage.Studio;
            yield return new WaitForEndOfFrame();
            if(photoPart==null||photoPart.tile!=lot){
                Debug.LogWarning("Rowan Works studio unavailable at "+Location(lot));
                yield break;
            }
            FramePhoto();
            focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;
            PlaceCamera();
            yield return new WaitForEndOfFrame();
            if(photoPart!=null&&selected==lot&&profile==ProfilePage.Studio)
                Debug.Log($"Architecture studio open on {LotTitle(lot)} at {Location(lot)}, wall {studioFace}, paused {rate==0}");
            if(photoPart!=null&&Array.IndexOf(Environment.GetCommandLineArgs(),"-studioReference")>=0)
                yield return ReferencePreview();
        }

        void EndBrief(){
            if(!writingBrief)return;
            typing=writingBrief=false;
            GUIUtility.keyboardControl=0;
        }
        void StudioSwitch(StudioTool tool){
            bidPreview=-1;craftMode=cityMode=false;pickedPart=-1;EndBrief();ClosePhotoKey();ClearDesigns();
            studioTool=tool;photoMethod=PhotoMethod.Local;
            if(photoSource)Destroy(photoSource);
            photoSource=null;choosingPhoto=null;draggingCorner=-1;
            photoCompare=false;photoDraft=null;
            savedPhotos.TryGetValue(photoPart,out var prior);
            prior=WithStaged(prior);
            if(photoPart.photo!=null||prior!=null)view.DisplayPhoto(photoPart,prior);
            var layer=prior?.Find(studioFace,tool==StudioTool.Shop);
            if(tool==StudioTool.Area){AreaPreview();return;}
            if(tool==StudioTool.Text){
                if(layer!=null&&string.IsNullOrEmpty(layer.jpeg)){
                    studioBrief=layer.brief??"";
                    photoDraft=layer.Single();photoDraft.districtStyle=false;
                    if(layer.method!=PhotoMethod.Local){
                        photoMethod=layer.method;photoResults[(int)photoMethod]=layer.Single();
                        photoDraft=StudioPlans.Make(photoPart,studioFace,studioBrief,layer.rooms);
                    }
                }
                return;
            }
            if(string.IsNullOrEmpty(layer?.jpeg))return;
            photoDraft=layer.Single();
            if(tool==StudioTool.Shop)graphicKind=layer.graphic;
            if(layer.method!=PhotoMethod.Local){
                photoMethod=layer.method;
                photoResults[(int)photoMethod]=layer.Single();
                photoDraft.method=PhotoMethod.Local;photoDraft.plan=null;
            }
            SetPhotoSource(Convert.FromBase64String(layer.jpeg),true);
        }
        bool StudioBar(float x,float y){
            int n=PhotoFacade.Faces(photoPart);
            var title=photoPart.generated?faceNames[studioFace]:"Wall "+(studioFace+1)+"/"+n;
            if(LotTab(R(x+166,y+8,101,29),title+"  ›",false,"Keep this elevation in the draft and move to the next wall.")){
                StepWall();return true;
            }
            Fill(R(x,y+43,306,32),Recess,7);
            for(int i=0;i<5;i++)if(LotTab(R(x+1+i*61,y+45,60,28),studioNames[i],cityMode?i==4:(int)studioTool==i)){
                EndBidPreview();
                if(i==4){EndBrief();cityMode=!cityMode;return true;}
                cityMode=false;
                if((int)studioTool!=i)StudioSwitch((StudioTool)i);
                return true;
            }
            return false;
        }
        void ShopTypes(float x,float y){
            for(int i=0;i<4;i++){
                float left=i==3?252:i*77;
                if(!LotTab(R(x+left,y+84,i==3?54:i==2?96:75,28),shopTypes[i],graphicKind==i+1))continue;
                graphicKind=i+1;
                if(photoDraft!=null){photoDraft.graphic=graphicKind;photoCompare=false;PreviewPhoto();}
            }
        }
        string RoomNote(PhotoFacade draft){
            if(!draft.rooms)return "Switch walls to build a multi-photo draft.";
            float h=photoPart.height-photoPart.minHeight;
            h=draft.Eave(h);
            return StudioRooms.Window(draft,PhotoFacade.Width(photoPart,draft.face),h).width>0?
                "Zoom in to see the furnished room.":"No suitable window. Try fewer floors or bays.";
        }
        void RoomSwitch(float x,float y,PhotoFacade draft){
            if(Button(R(x,y,148,32),draft.rooms?"Room on":"Add room",draft.rooms)){
                draft.rooms=!draft.rooms;
                if(draft.rooms)draft.relief=true;
                photoCompare=false;PreviewPhoto();
            }
        }
        void BuildBrief(){
            EndBrief();ClearDesigns();
            photoDraft=StudioPlans.Make(photoPart,studioFace,studioBrief,true);
            photoCompare=false;PreviewPhoto();FramePhoto();
            if(photoMethod!=PhotoMethod.Local)RequestDesign();
        }
        void TextStudio(float x,float y,bool saved){
            PhotoTabs(x,y);
            Txt(R(x,y+128,306,26),"Describe the building",16,White,true);
            var field=R(x,y+163,306,84);
            var e=Event.current;
            if(e.type==EventType.MouseDown){
                if(field.Contains(mouseUI))writingBrief=typing=focusSearch=true;
                else EndBrief();
            }
            if(briefStyle==null){
                briefStyle=new GUIStyle(GUI.skin.textArea){font=normal,fontSize=14,wordWrap=true,
                    padding=new RectOffset(9,9,7,7)};
                briefStyle.normal.textColor=briefStyle.focused.textColor=briefStyle.hover.textColor=White;
                briefStyle.normal.background=briefStyle.focused.background=briefStyle.hover.background=null;
            }
            Fill(field,Recess,7);if(writingBrief)Outline(field,Mint,7);
            GUI.SetNextControlName("studio-brief");
            string input=GUI.TextArea(field,studioBrief,240,briefStyle);
            if(writingBrief&&focusSearch){GUI.FocusControl("studio-brief");focusSearch=false;}
            if(input!=studioBrief){
                studioBrief=input;ClearDesigns();photoDraft=null;PreviewPhoto();
            }
            Txt(R(x,y+254,306,23),"Try 4 floors, 5 bays, red brick, curved balconies.",12,Muted);
            bool local=photoMethod==PhotoMethod.Local;
            bool key=!diagnostic&&!string.IsNullOrWhiteSpace(PhotoKey());
            bool pending=photoRequest!=null;
            Txt(R(x,y+289,306,23),local?"Offline uses styles and keywords.":"Generate sends text and size to OpenAI.",13,local?Mint:Gold);
            Txt(R(x,y+312,306,23),local?"Keeps lot height and existing wall edits.":"Uses API credits. Local preview while waiting.",13,Pearl);
            if(pending){
                if(Button(R(x,y+344,306,37),"Cancel generation"))StopDesign();
            }else if(!local&&!key){
                if(PrimaryButton(R(x,y+344,306,37),"Set up OpenAI"))EditPhotoKey();
            }else if(!string.IsNullOrWhiteSpace(studioBrief)&&PrimaryButton(R(x,y+344,306,37),local?"Preview building":"Generate with "+PhotoLabel(photoMethod)))BuildBrief();
            var model=SelectedPhoto;
            Txt(R(x,y+389,306,26),photoStatus??(model==null?"":RoomNote(model)),13,photoStatus==null?Pearl:Gold);
            if(model!=null){
                RoomSwitch(x,y+420,model);
                if(Button(R(x+154,y+420,152,32),model.wrap?"All free walls":"This wall",model.wrap)){
                    model.wrap=!model.wrap;photoCompare=false;PreviewPhoto();
                }
                if(Button(R(x,y+464,148,34),photoCompare?"Show preview":"Compare current")){photoCompare=!photoCompare;PreviewPhoto();}
            }
            if(model?.plan!=null&&Button(R(x,y+499,306,29),"Edit details  ›")){craftMode=true;pickedPart=-1;EndBrief();}
            if(saved&&Button(R(x+154,y+464,152,34),"Restore original")){CommitPhoto(photoPart,null);return;}
            if(Button(R(x,y+533,101,35),"Cancel"))ResetProfile();
            else if(model!=null&&PrimaryButton(R(x+109,y+533,197,35),"Apply building"))CommitPhoto(photoPart,model);
        }
    }
}
