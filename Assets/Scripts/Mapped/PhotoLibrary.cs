using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using static Haven.Grid;

namespace Haven
{
    sealed partial class RegionView
    {
        // One lazy texture array keeps edited buildings in their district's
        // existing draw call. RGB vertex data encodes UV and a stable slot.
        Texture2DArray facades;
        readonly MapFeature[] slots=new MapFeature[PhotoFacade.Capacity];

        void UploadPhoto(int slot,Color32[] pixels){
            if(!facades||slot>=facades.depth){
                int size=facades?facades.depth*2:4;
                var next=new Texture2DArray(PhotoFacade.Size,PhotoFacade.Size,size,TextureFormat.RGBA32,true){
                    name="Building photos",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                next.Apply(false,true);
                if(facades){
                    for(int i=0;i<facades.depth;i++)Graphics.CopyTexture(facades,i,next,i);
                    Object.Destroy(facades);
                }
                facades=next;
                finish.SetTexture("_Facades",next);
                if(streetFinish)streetFinish.SetTexture("_Facades",next);
            }
            var staging=new Texture2D(PhotoFacade.Size,PhotoFacade.Size,TextureFormat.RGBA32,true);
            try{
                staging.SetPixels32(pixels);staging.Apply(true,true);
                Graphics.CopyTexture(staging,0,facades,slot);
            }finally{Object.Destroy(staging);}
        }

        internal bool SetPhoto(MapFeature f,PhotoFacade model){
            var old=f.photo;
            if(old==model)return true;
            if(model==null)slots[old.slice]=null;
            else{
                if(!model.Valid(f))return false;
                int slot=old!=null?old.slice:Array.IndexOf(slots,null);
                if(slot<0)return false;
                if(old?.jpeg!=model.jpeg){
                    var image=new Texture2D(2,2,TextureFormat.RGB24,false);
                    try{
                        if(!image.LoadImage(Convert.FromBase64String(model.jpeg))||
                           image.width!=PhotoFacade.Size||image.height!=PhotoFacade.Size)return false;
                        UploadPhoto(slot,image.GetPixels32());
                    }catch(FormatException){return false;}
                    finally{Object.Destroy(image);}
                }
                slots[slot]=f;
                model=model.Copy();model.slice=(byte)slot;
            }
            Invalidate(f.tile);
            f.photo=model;
            return true;
        }
    }

    public sealed partial class HarborView
    {
        internal bool DisplayPhoto(MapFeature f,PhotoFacade model){
            if(!region.SetPhoto(f,model))return false;
            lastSelection=default;
            return true;
        }
    }

    public sealed partial class Mayor
    {
        // Only applied models reach saves. The live preview can change, be
        // discarded or be auto-saved over without changing this collection.
        readonly Dictionary<MapFeature,PhotoFacade> savedPhotos=new();
        PhotoFacade[] CapturePhotos(){
            if(savedPhotos.Count==0)return null;
            var photos=new List<PhotoFacade>();
            foreach(var pair in savedPhotos)if(tiles[pair.Key.tile].mapped)photos.Add(pair.Value);
            return photos.ToArray();
        }
        void LoadPhotos(PhotoFacade[] photos){
            savedPhotos.Clear();
            if(!RealRegion.Active||photos==null)return;
            foreach(var model in photos){
                if(model==null||(uint)model.tile>=Count||!tiles[model.tile].mapped||Bay.Protected(model.tile))continue;
                var district=RealRegion.Current.regions[RealRegion.Chunk(model.tile)];
                if(district==null)continue;
                foreach(var f in district){
                    if(f.type!=1||f.tile!=model.tile||f.seed!=model.seed)continue;
                    if(view.DisplayPhoto(f,model))savedPhotos[f]=model;
                    else Debug.LogWarning("Could not restore building photo at "+model.tile);
                    break;
                }
            }
        }
        void CommitPhoto(MapFeature f,PhotoFacade model,bool undo=false){
            if(!view.DisplayPhoto(f,model)){Notify("Could not apply this photo");return;}
            savedPhotos.TryGetValue(f,out var previous);
            if(!undo)Record(new Edit{photoPart=f,oldPhoto=previous});
            if(model==null)savedPhotos.Remove(f);else savedPhotos[f]=model;
            ResetProfile();
            Notify(undo?"Building appearance restored":model==null?"Original building restored":"Photo building applied");
        }
    }
}
