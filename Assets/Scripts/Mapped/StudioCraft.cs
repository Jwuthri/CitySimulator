using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool cityMode,craftMode;
        int pickedPart=-1,partRepeat;
        string revisionText="Make the balconies more ornate and add blue shutters";
        readonly List<PhotoFacade> stagedWalls=new();

        PhotoFacade WithStaged(PhotoFacade baseModel){
            foreach(var layer in stagedWalls)baseModel=PhotoFacade.Merge(baseModel,layer);
            return baseModel;
        }
        void StepWall(){
            if(photoRequest!=null){Notify("Finish or cancel the request first");return;}
            if(studioTool!=StudioTool.Area&&SelectedPhoto is PhotoFacade s){
                stagedWalls.RemoveAll(m=>m.face==s.face&&(m.graphic==0)==(s.graphic==0));
                stagedWalls.Add(s.Single());
            }
            int n=PhotoFacade.Faces(photoPart);
            for(int i=0;i<n;i++){
                studioFace=(studioFace+1)%n;
                if(PhotoFacade.Width(photoPart,studioFace)>.1f)break;
            }
            StudioSwitch(studioTool);FramePhoto();
        }

        // Pick a representative material patch from the fitted image. Bias
        // toward the AI wall colour and exclude the predicted openings.
        Rect FindSwatch(PhotoFacade s){
            const int n=PhotoFacade.Size;
            var t=new Texture2D(2,2,TextureFormat.RGB24,false);
            try{
                if(!t.LoadImage(Convert.FromBase64String(s.jpeg))||t.width!=n||t.height!=n)return default;
                var pixels=t.GetPixels32();var target=Geo.C(FacadePlan.Color(s.plan.wall));
                float best=float.MaxValue;
                Rect chosen=default;
                for(int y=0;y<n-32;y+=8)for(int x=0;x<n-24;x+=8){
                    var area=new Rect(x/(float)n,y/(float)n,24f/n,32f/n);
                    bool skip=false;
                    foreach(var p in s.plan.parts){
                        if(p.kind=="pier"||p.kind=="band"||p.kind=="panel")continue;
                        if(area.Overlaps(Rect.MinMaxRect(p.left*.001f,p.bottom*.001f,p.right*.001f,p.top*.001f))){skip=true;break;}
                    }
                    if(skip)continue;
                    float score=0;
                    for(int i=0;i<32;i+=3)for(int j=0;j<24;j+=3){
                        var c=pixels[(y+i)*n+x+j];
                        float dr=c.r-target.r,dg=c.g-target.g,db=c.b-target.b;
                        score+=dr*dr+dg*dg+db*db;
                    }
                    if(score<best){chosen=area;best=score;}
                }
                return chosen;
            }finally{Destroy(t);}
        }

        void RefreshCraft(){
            photoCompare=false;PreviewPhoto();
        }
        static Rect BayRect(FacadePlan.Part p,int repeat){
            float cell=(p.right-p.left)/(float)p.count;
            float w=p.count==1?cell:cell*.7f;
            return new Rect(p.left+cell*repeat+(cell-w)*.5f,p.bottom,w,p.top-p.bottom);
        }
        void AdjustPart(PhotoFacade s,int dx,int dy,int dw,int dh){
            var plan=s.plan.Clone();
            var list=new List<FacadePlan.Part>(plan.parts);
            var row=list[pickedPart];
            int index=pickedPart;
            if(row.count>1){
                if(list.Count+row.count-1>80){Notify("Too many parts to split this row");return;}
                list.RemoveAt(index);
                for(int j=0;j<row.count;j++){
                    var r=BayRect(row,j);
                    list.Insert(index+j,new FacadePlan.Part{kind=row.kind,left=RoundToInt(r.x),right=RoundToInt(r.xMax),
                        top=row.top,bottom=row.bottom,count=1});
                }
                index+=partRepeat;
            }
            var p=list[index];
            int w=Clamp(p.right-p.left+dw,8,1000),h=Clamp(p.top-p.bottom+dh,8,1000);
            p.left=Clamp(p.left+dx-dw/2,0,1000-w);p.bottom=Clamp(p.bottom+dy-dh/2,0,1000-h);
            p.right=p.left+w;p.top=p.bottom+h;
            plan.parts=list.ToArray();
            if(!plan.Valid())return;
            pickedPart=index;partRepeat=0;s.plan=plan;s.retexture=true;
            if(s.sample.width<=0)s.plainFinish=true;
            RefreshCraft();
        }
        void CraftPanel(float x,float y){
            var s=SelectedPhoto;
            if(Button(R(x,y+82,78,30),"‹  Back")){craftMode=false;EndBrief();return;}
            Txt(R(x+90,y+83,216,26),"Select a part to adjust it",14,White,true);
            var elevation=R(x,y+119,306,127);
            Fill(elevation,Recess,6);
            bool hit=Event.current.type==EventType.MouseDown&&elevation.Contains(mouseUI);
            float smallest=float.MaxValue;
            for(int i=0;i<s.plan.parts.Length;i++){
                var p=s.plan.parts[i];
                bool rail=p.kind.Contains("balcony");
                for(int j=0;j<p.count;j++){
                    var b=BayRect(p,j);
                    var r=new Rect(elevation.x+b.x*.306f,elevation.yMax-b.yMax*.127f,b.width*.306f,Max(2,b.height*.127f));
                    bool chosen=pickedPart==i&&partRepeat==j;
                    Fill(r,chosen?Mint:rail?Solid(0xc8995f):p.kind.Contains("window")?Solid(0x638fa6):Solid(0x645d51),0);
                    if(r.width>5&&r.height>4)Outline(r,Recess,0);
                    if(hit&&r.Contains(mouseUI)&&r.width*r.height<smallest){
                        smallest=r.width*r.height;pickedPart=i;partRepeat=j;
                    }
                }
            }
            if(hit)Event.current.Use();
            if(pickedPart>=0&&pickedPart<s.plan.parts.Length){
                Txt(R(x,y+247,306,22),s.plan.parts[pickedPart].kind.Replace('_',' ')+"    ·    Move and resize",13,Mint,true);
                string[] labels={"‹","›","↑","↓","W−","W+","H−","H+"};
                for(int i=0;i<8;i++)if(Button(R(x+i*38,y+271,36,28),labels[i])){
                    AdjustPart(s,i==0?-10:i==1?10:0,i==2?10:i==3?-10:0,i==4?-16:i==5?16:0,i==6?-16:i==7?16:0);return;
                }
            }else Txt(R(x,y+254,306,34),"Blue windows    ·    Gold balconies",14,Pearl);
            bool Toggle(int i,string label,bool active)=>Button(R(x+i%3*103,y+306+i/3*33,100,30),label,active);
            if(Toggle(0,"Ornament",s.ornate)){s.ornate=!s.ornate;RefreshCraft();}
            if(Toggle(1,"Shutters",s.shutters>0)){s.shutters=s.shutters>0?0:0x365b79;RefreshCraft();}
            if(Toggle(2,"Mansard",s.mansard&&s.roof==2)){
                if(!PhotoFacade.CanPitch(photoPart))Notify("Needs a convex roof at least 4 m high");
                else{s.mansard=!(s.mansard&&s.roof==2);s.roof=s.mansard?2:1;RefreshCraft();}
            }
            if(Toggle(3,s.Hybrid?s.retexture?"Swatch":"Photo":"Paint",s.Hybrid)){
                if(!string.IsNullOrEmpty(s.jpeg)){
                    if(s.plainFinish){s.plainFinish=false;s.retexture=false;}
                    else if(!s.retexture&&s.sample.width>0)s.retexture=true;
                    else s.plainFinish=true;
                    RefreshCraft();
                }else Notify("Use a photo to extract a finish");
            }
            if(Toggle(4,"Age  "+s.wear+"/3",s.wear>0)){s.wear=(s.wear+1)%4;s.completed=wallet.Day+1;RefreshCraft();}
            if(Toggle(5,"Boulevard",streetSource!=null)){UseReference(s);return;}
            if(photoRequest==null){
                var field=R(x,y+378,306,65);
                var e=Event.current;
                if(e.type==EventType.MouseDown){
                    if(field.Contains(mouseUI))writingBrief=typing=focusSearch=true;
                    else EndBrief();
                }
                Fill(field,Recess,6);
                if(briefStyle==null)briefStyle=new GUIStyle(GUI.skin.textArea){font=normal,fontSize=14,wordWrap=true,padding=new RectOffset(8,8,6,6)};
                briefStyle.normal.textColor=briefStyle.focused.textColor=briefStyle.hover.textColor=White;
                briefStyle.normal.background=briefStyle.focused.background=briefStyle.hover.background=null;
                GUI.SetNextControlName("studio-revision");
                revisionText=GUI.TextArea(field,revisionText,240,briefStyle);
                if(writingBrief&&focusSearch){GUI.FocusControl("studio-revision");focusSearch=false;}
                bool key=!string.IsNullOrWhiteSpace(PhotoKey());
                Txt(R(x,y+445,306,23),photoStatus??"Sends plan, crop and edit · uses API credits",13,photoStatus==null?Muted:Gold);
                if(Button(R(x,y+472,306,34),key?"Revise with "+(photoMethod==PhotoMethod.Luna?"Luna":"Sol"):"Set up OpenAI")){
                    EndBrief();
                    if(!key){EditPhotoKey();return;}
                    if(string.IsNullOrWhiteSpace(revisionText))return;
                    if(photoMethod==PhotoMethod.Local){
                        photoMethod=PhotoMethod.Sol;
                        photoResults[(int)photoMethod]=s.Copy();
                    }
                    RequestDesign(revisionText);
                }
            }else if(Button(R(x,y+410,306,37),"Cancel revision"))StopDesign();
            if(Button(R(x,y+533,102,35),"Cancel"))ResetProfile();
            else if(photoRequest==null&&PrimaryButton(R(x+109,y+533,197,35),"Apply building"))CommitPhoto(photoPart,s);
        }
    }
}
