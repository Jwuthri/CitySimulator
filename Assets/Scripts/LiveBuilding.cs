using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class HarborView
    {
        // Only remove the original from its combined district once. Pointer
        // movements update this one mesh, never the simulated tiles or saves.
        int temporaryLot=-1;
        Footprint temporarySite;
        Tile temporaryModel;
        int temporaryYaw;
        Mesh temporaryMesh;
        GameObject temporaryObject;
        readonly Geo studyGeo=new Geo();
        internal bool ShowingDraft=>temporaryLot>=0;
        internal bool ShowingDesign(WingPlan plan)=>ShowingDraft && temporaryModel.wings.Same(plan);
        void DirtySite(Footprint site){
            for(int n=0;n<site.Area;n++)InvalidateBlock(BlockId(site.Cell(n)));
            pending=true;
        }
        internal void ClearDraft(){
            if(temporaryLot<0)return;
            DirtySite(temporarySite);
            if(region!=null && region.hiddenLot>=0){
                region.Invalidate(region.hiddenLot);region.hiddenLot=-1;
            }
            temporaryLot=-1;
            if(temporaryObject)temporaryObject.SetActive(false);
            lastMirror=-1;
        }
        internal void ShowDraft(int id,Tile t,bool groundOnly=false){
            var site=Footprint.At(id,t);
            int yaw=LotFacing(id,t);
            t.build=0;t.level=Mathf.Max(1,t.level);
            if(id!=temporaryLot || site.X!=temporarySite.X || site.Z!=temporarySite.Z ||
                site.Width!=temporarySite.Width || site.Depth!=temporarySite.Depth){
                ClearDraft();
                temporaryLot=id;temporarySite=site;
                DirtySite(site);
                if(region!=null && map[id].mapped){
                    region.hiddenLot=id;region.Invalidate(id);
                }
            }else if(!groundOnly && temporaryObject && temporaryObject.activeSelf &&
                t.wings.Same(temporaryModel.wings) && yaw==temporaryYaw && t.layout==temporaryModel.layout &&
                t.level==temporaryModel.level && t.quality==temporaryModel.quality)return;
            // Keep the pinned parcel clear of wild planting while painting.
            if(groundOnly){
                if(temporaryObject)temporaryObject.SetActive(false);
                return;
            }
            temporaryModel=t;temporaryYaw=yaw;
            if(!temporaryMesh){
                temporaryMesh=new Mesh{name="Live building design"};
                temporaryMesh.MarkDynamic();statics.Add(temporaryMesh);
                temporaryObject=Materialize(temporaryMesh,material,"Live design");
            }
            studyGeo.Clear();studyGeo.low=false;studyGeo.origin=site.Center;studyGeo.yaw=yaw;
            Architecture.Draw(studyGeo,t,StyleSeed(id%N,id/N));
            studyGeo.Write(temporaryMesh);
            temporaryObject.SetActive(true);
            lastMirror=-1;
        }
    }
}
