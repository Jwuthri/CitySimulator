using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool CanRestyle(MapFeature f)=>!tiles[f.tile].district.historic&&(!savedPhotos.TryGetValue(f,out var prior)||
            (prior.districtStyle&&(prior.others==null||prior.others.Length==0)));
        PhotoFacade AreaModel(MapFeature f){
            int face=f==photoPart?studioFace:PhotoFacade.Front(f,cam.transform.position);
            PhotoFacade model;
            if(areaStyle==3&&streetSource!=null){
                model=streetSource.Single();model.face=face;model.tile=f.tile;model.seed=f.seed;
                model.generated=f.generated;model.wrap=false;model.rooms=false;model.shop=0;
                if(model.roof==2&&!PhotoFacade.CanPitch(f))model.roof=1;
                if(f!=photoPart&&model.ornate&&f.tile%3==0)model.shutters=0x3f5e62;
            }else model=StudioPlans.Make(f,face,StudioPlans.Styles[areaStyle],false);
            model.completed=wallet.Day+1;
            model.districtStyle=true;
            return model;
        }
        void AreaPreview(){
            areaTargets.Clear();
            int cx=selected%N,cz=selected/N;
            bool Within(int lot){
                int x=lot%N-cx,z=lot/N-cz;
                return x*x+z*z<=areaRadius*areaRadius;
            }
            void Include(MapFeature f){
                if(f==null||f.type!=1||f.height-f.minHeight<3||!CanRestyle(f)||!Within(f.tile))return;
                if(f!=photoPart&&!Zoned(tiles[f.tile].kind))return;
                if(Bay.Protected(f.tile)||f.generated==tiles[f.tile].mapped)return;
                if(PhotoFacade.Width(f,PhotoFacade.Front(f,cam.transform.position))>.1f)areaTargets.Add(f);
            }
            int x0=Max(0,cx-areaRadius),x1=Min(N-1,cx+areaRadius);
            int z0=Max(0,cz-areaRadius),z1=Min(N-1,cz+areaRadius);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                int id=Index(x,z);
                if(!Within(id)||tiles[id].mapped||!Zoned(tiles[id].kind)&&id!=selected)continue;
                Include(view.StudioPart(id));
            }
            if(RealRegion.Active){
                for(int z=z0/RealRegion.Span;z<=z1/RealRegion.Span;z++)for(int x=x0/RealRegion.Span;x<=x1/RealRegion.Span;x++){
                    var region=RealRegion.Current.regions[x+z*RealRegion.Across];
                    if(region!=null)foreach(var f in region)Include(f);
                }
            }
            photoCompare=false;
            if(areaTargets.Contains(photoPart)){
                photoDraft=AreaModel(photoPart);PreviewPhoto();
            }
        }
        void ApplyDistrict(){
            var before=new Dictionary<MapFeature,PhotoFacade>();
            foreach(var f in areaTargets){
                if(!view.StillPresent(f)||!CanRestyle(f)||before.ContainsKey(f))continue;
                var model=AreaModel(f);
                if(!view.DisplayPhoto(f,model))continue;
                savedPhotos.TryGetValue(f,out var old);
                before[f]=old;savedPhotos[f]=model;SetTrade(f,model);
            }
            if(before.Count>0)Record(new Edit{oldDistrict=before});
            ResetProfile();Notify(before.Count+" buildings restyled");
        }
        void RestoreDistrict(Dictionary<MapFeature,PhotoFacade> before){
            ResetProfile();
            foreach(var pair in before){
                if(!view.StillPresent(pair.Key)||!view.DisplayPhoto(pair.Key,pair.Value))continue;
                SetTrade(pair.Key,pair.Value);
                if(pair.Value==null)savedPhotos.Remove(pair.Key);else savedPhotos[pair.Key]=pair.Value;
            }
            Notify("Neighborhood restored");
        }
        static readonly string[] areaNotes={"Pale stone, iron balconies and slate","Stepped crowns and bronze detailing","Timber screens and charcoal walls"};
        void AreaStudio(float x,float y){
            Txt(R(x,y+89,306,28),"Neighborhood style",17,White,true);
            for(int i=0;i<3;i++){
                var r=R(x,y+126+i*66,306,60);
                bool active=areaStyle==i;
                Fill(r,active?Solid(0x25534e):Recess,8);
                if(active)Outline(r,Mint,8);
                Txt(R(x+14,r.y+5,278,24),StudioPlans.Styles[i],15,White,true);
                Txt(R(x+14,r.y+28,278,24),areaNotes[i],13,Pearl);
                if(Action(r)){areaStyle=i;AreaPreview();}
            }
            if(streetSource!=null&&Button(R(x,y+320,306,30),"Reference façade   ·   "+streetSource.plan.material,areaStyle==3)){
                areaStyle=3;AreaPreview();
            }
            Txt(R(x,y+352,94,33),"Radius",14,White,true);
            for(int i=0;i<3;i++){
                int radius=2<<i;
                if(LotTab(R(x+86+i*74,y+352,71,32),radius*Size+" m",areaRadius==radius)){
                    areaRadius=radius;AreaPreview();
                }
            }
            Txt(R(x,y+390,306,28),areaTargets.Count+" eligible buildings",16,Mint,true);
            Txt(R(x,y+419,306,25),photoDraft==null?"Selected building excluded.":"Preview shown on the selected building.",13,Pearl);
            Txt(R(x,y+437,306,25),"Keeps custom edits and protected sites.",13,Pearl);
            Txt(R(x,y+465,306,25),"Undo the whole change with ⌘Z.",13,Muted);
            if(Button(R(x,y+533,101,35),"Cancel"))ResetProfile();
            else if(areaTargets.Count>0&&PrimaryButton(R(x+109,y+533,197,35),"Apply to "+areaTargets.Count+" buildings"))ApplyDistrict();
        }
    }
}
