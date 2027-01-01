using System.Collections.Generic;
using UnityEngine;

namespace Haven {
    public sealed partial class Mayor {
        enum FinishPart { Trim, Walls, Roof, Ground, Middle, Top }
        FinishPart finishPart;
        Dictionary<int,BuildingStyle> finishBrush;
        readonly Dictionary<int,Kind> finishSites=new();
        bool finishDrag,eraseFinish;
        int finishRevision,lastFinish;
        string finishNote;

        static BuildingStyle BrushStyle(BuildingStyle prior,BuildingStyle sample,FinishPart part){
            switch(part){
                case FinishPart.Trim:prior.trim=sample.trim;break;
                case FinishPart.Walls:prior.wall=sample.wall;break;
                case FinishPart.Roof:prior.roof=sample.roof;break;
                case FinishPart.Ground:prior.ground=sample.ground;break;
                case FinishPart.Middle:prior.middle=sample.middle;break;
                case FinishPart.Top:prior.top=sample.top;break;
            }
            return prior;
        }
        void BeginFinishBrush(){
            finishSites.Clear();finishNote=null;
            finishPart=FinishPart.Trim;compareStyle=false;
            RepaintFinishes();
        }
        string FinishConflict(int id,Kind kind){
            var t=tiles[id];
            if(t.kind!=kind||!CanStyle(t)||!CanEdit(id)||!Grid.Zoned(t.kind)||t.lotParent!=0)return "Incompatible building";
            if(t.district.historic||t.protectedSite||IsLandmark(id))return "Protected building";
            int floors=Architecture.CustomModel(t)?Architecture.Storeys(t):FloorPlan.CompactPlate(t,Grid.StyleSeed(id%Grid.N,id/Grid.N)).floors;
            if(finishPart==FinishPart.Middle&&floors<3||finishPart==FinishPart.Top&&floors<2)return "Missing floor band";
            if(finishPart==FinishPart.Roof&&draftStyle.roof==RoofStyle.Hip&&
               ParcelBook.For(tiles).sites.TryGetValue(id,out var p)&&p.Envelope(t)?.court==true)return "Courtyard needs a flat roof";
            return null;
        }
        void RepaintFinishes(){
            var plan=new Dictionary<int,BuildingStyle>();
            foreach(var item in finishSites){
                int id=item.Key;
                string blocked=FinishConflict(id,item.Value);
                if(blocked!=null){finishNote=blocked+" · skipped";continue;}
                var prior=tiles[id].style;
                var next=BrushStyle(prior,draftStyle,finishPart);
                if(next.Key!=prior.Key)plan.Add(id,next);
            }
            finishBrush=plan;finishRevision=sim.Revision;
            RefreshFinish();
        }
        void FinishPointer(Vector3 mouse,bool ui){
            hover=anchor=-1;
            if(!Input.GetMouseButton(0)){finishDrag=false;return;}
            bool start=Input.GetMouseButtonDown(0);
            if(start){finishDrag=!ui;lastFinish=-1;}
            if(!finishDrag||ui||moving||orbit)return;
            var actor=default(StreetActor);
            var saved=view.lastSurfaceHit;
            int id=Footprint.Owner(tiles,view.PickSurface(cam.ScreenPointToRay(mouse),Under(mouse,false),ref actor,float.PositiveInfinity));
            view.lastSurfaceHit=saved;
            if(id<0||lastFinish==id)return;
            lastFinish=id;
            if(start)eraseFinish=finishSites.ContainsKey(id);
            if(eraseFinish){if(!finishSites.Remove(id))return;}
            else{
                finishNote=FinishConflict(id,tiles[id].kind);
                if(finishNote!=null||finishSites.ContainsKey(id))return;
                finishSites.Add(id,tiles[id].kind);
            }
            finishNote=null;compareStyle=false;RepaintFinishes();
        }
        void BrushSheet(float x,float y){
            if(finishRevision!=sim.Revision)RepaintFinishes();
            Txt(R(x,y,307,23),"Drag across buildings · tap again to remove",13,Pearl);
            for(int i=0;i<6;i++){
                var part=(FinishPart)i;
                if(LotTab(R(x+i%3*103,y+29+i/3*36,100,32),part.ToString(),part==finishPart)){
                    finishPart=part;compareStyle=false;finishNote=null;RepaintFinishes();
                }
            }
            string sample=finishPart switch{
                FinishPart.Walls=>WallNames[draftStyle.wall],FinishPart.Trim=>FrameNames[draftStyle.trim],
                FinishPart.Roof=>RoofNames[(int)draftStyle.roof],
                _=>FloorNames[(int)(finishPart==FinishPart.Top?draftStyle.top:finishPart==FinishPart.Middle?draftStyle.middle:draftStyle.ground)]
            };
            Txt(R(x,y+108,306,26),sample+"    ·    "+finishBrush.Count+" changes",15,Mint,true);
            Txt(R(x,y+139,306,26),finishNote??"Only the chosen finish will change",13,Gold);
            if(Button(R(x,y+185,84,36),"Back")){finishBrush=null;finishDrag=false;RefreshFinish();return;}
            if(Button(R(x+89,y+185,77,36),"Clear")){finishSites.Clear();RepaintFinishes();return;}
            if(compareStyle||finishBrush.Count==0)return;
            if(!PrimaryButton(R(x+171,y+185,135,36),"Apply to "+finishBrush.Count))return;
            var edit=PaintFinishes(finishBrush);
            Record(edit);view.ClearDraft();view.Changed();ResetProfile();Preview();
            Notify(edit.painted.Count+" finishes updated");
        }
        Edit PaintFinishes(Dictionary<int,BuildingStyle> group){
            var edit=new Edit{painted=new()};
            foreach(var item in group){
                var t=tiles[item.Key];
                edit.painted.Add((item.Key,t.style,t.keepFront));
                sim.Restyle(item.Key,item.Value);
            }
            return edit;
        }
        void RestoreFinishes(Edit edit){
            foreach(var prior in edit.painted)sim.Restyle(prior.id,prior.style,prior.front);
        }
    }
}
