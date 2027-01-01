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
        CurveParcel temporaryOutline;
        Tile temporaryModel;
        int temporaryYaw;
        Mesh temporaryMesh;
        GameObject temporaryObject;
        readonly Geo studyGeo=new Geo();
        System.Collections.Generic.Dictionary<int,BuildingStyle> streetPaint;
        internal void ShowFinishes(System.Collections.Generic.Dictionary<int,BuildingStyle> next){
            if(streetPaint==next)return;
            ClearDraft();
            streetPaint=next;
            foreach(int id in next.Keys)InvalidateBlock(BlockId(id));
            lastMirror=-1;
        }
        int paintedLot=-1;
        BuildingStyle previewStyle;
        internal bool ShowingDraft=>temporaryLot>=0 || paintedLot>=0 || streetPaint!=null;
        // Discrete style changes reuse the district pass, including its glazing,
        // textured lawns and rooftop planting. No edited data enters the map.
        internal void ShowStyle(int id,BuildingStyle style){
            if(id==paintedLot && previewStyle.Key==style.Key)return;
            ClearDraft();
            paintedLot=id;previewStyle=style;
            InvalidateBlock(BlockId(id));lastMirror=-1;
        }
        internal bool ShowingDesign(WingPlan plan)=>temporaryLot>=0 && temporaryModel.wings.Same(plan);
        void DirtySite(Footprint site){
            if(temporaryOutline!=null)foreach(int cell in temporaryOutline.cells)InvalidateBlock(BlockId(cell));
            for(int n=0;n<site.Area;n++)InvalidateBlock(BlockId(site.Cell(n)));
            pending=true;
        }
        GardenPlan draftGarden;
        internal void ClearDraft(){
            draftGarden=null;
            if(streetPaint!=null){
                foreach(int id in streetPaint.Keys)InvalidateBlock(BlockId(id));
                streetPaint=null;lastMirror=-1;
            }
            if(paintedLot>=0){
                InvalidateBlock(BlockId(paintedLot));
                paintedLot=-1;lastMirror=-1;
            }
            if(temporaryLot<0)return;
            DirtySite(temporarySite);
            if(region!=null && region.hiddenLot>=0){
                region.Invalidate(region.hiddenLot);region.hiddenLot=-1;
            }
            temporaryLot=-1;temporaryOutline=null;
            if(temporaryObject)temporaryObject.SetActive(false);
            lastMirror=-1;
        }
        internal void ShowDraft(int id,Tile t,bool groundOnly=false,CurveParcel outline=null){
            var site=Footprint.At(id,t);
            int yaw=LotFacing(id,t);
            t.build=0;t.level=Mathf.Max(1,t.level);
            if(id!=temporaryLot || site.X!=temporarySite.X || site.Z!=temporarySite.Z ||
                site.Width!=temporarySite.Width || site.Depth!=temporarySite.Depth){
                ClearDraft();
                temporaryLot=id;temporarySite=site;temporaryOutline=outline?.painted==true?outline:null;
                DirtySite(site);
                if(region!=null && map[id].mapped){
                    region.hiddenLot=id;region.Invalidate(id);
                }
            }else if(!groundOnly && temporaryObject && temporaryObject.activeSelf &&
                t.wings.Same(temporaryModel.wings) && yaw==temporaryYaw && t.layout==temporaryModel.layout &&
                t.style.Key==temporaryModel.style.Key && t.level==temporaryModel.level && t.quality==temporaryModel.quality)return;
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
            // The temporary building needs the same facade tags, glass and
            // texture bank as the district it will enter on Apply.
            var finish=BlockMaterial(BlockId(id),false);
            temporaryObject.GetComponent<MeshRenderer>().sharedMaterial=finish;
            studyGeo.Clear();studyGeo.urbanSurfaces=urbanSurfaces && finish==urbanSurfaces;studyGeo.low=false;studyGeo.origin=site.Center;studyGeo.yaw=yaw;
            if(outline?.painted==true){
                var lot=new Lot(studyGeo,StyleSeed(id%N,id/N),1,t.design,t.income);
                lot.ParcelGround(outline,t);
                lot.ParcelBuilding(t,t.parcel.Width,t.parcel.Depth,outline);
            }else Architecture.Draw(studyGeo,t,StyleSeed(id%N,id/N),map);
            studyGeo.Write(temporaryMesh);
            temporaryObject.SetActive(true);
            lastMirror=-1;
        }
    }
}
