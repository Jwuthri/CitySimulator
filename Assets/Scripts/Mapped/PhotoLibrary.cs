using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using static Haven.Grid;

namespace Haven
{
    sealed partial class RegionView
    {
        internal void BindPhotos(Texture2DArray textures){
            finish.SetTexture("_Facades",textures);
            if(streetFinish)streetFinish.SetTexture("_Facades",textures);
        }
    }

    public sealed partial class HarborView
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
                material.SetTexture("_Facades",next);
                if(urbanSurfaces)urbanSurfaces.SetTexture("_Facades",next);
                region?.BindPhotos(next);
            }
            var staging=new Texture2D(PhotoFacade.Size,PhotoFacade.Size,TextureFormat.RGBA32,true);
            try{
                staging.SetPixels32(pixels);staging.Apply(true,true);
                Graphics.CopyTexture(staging,0,facades,slot);
            }finally{Object.Destroy(staging);}
        }

        readonly HashSet<MapFeature> furnished=new();
        internal bool DisplayPhoto(MapFeature f,PhotoFacade model){
            var old=f.photo;
            if(old==model)return true;
            // Validate and decode every changed image before releasing any
            // old slot. Failed previews leave the current building intact.
            var staged=new Dictionary<int,Color32[]>();
            var used=new HashSet<int>();
            bool rooms=false;
            if(model!=null){
                var root=model.Single();
                if(model.others!=null)root.others=Array.ConvertAll(model.others,item=>item.Single());
                model=root;
                foreach(var layer in model.Layers()){
                    if(!layer.Valid(f))return false;
                    rooms|=layer.rooms;
                    if(string.IsNullOrEmpty(layer.jpeg))continue;
                    var previous=old?.Find(layer.face,layer.graphic!=0);
                    if(!string.IsNullOrEmpty(previous?.jpeg)){
                        layer.slice=previous.slice;
                        used.Add(layer.slice);
                    }
                }
                foreach(var layer in model.Layers()){
                    if(string.IsNullOrEmpty(layer.jpeg))continue;
                    var previous=old?.Find(layer.face,layer.graphic!=0);
                    if(previous?.jpeg==layer.jpeg)continue;
                    if(string.IsNullOrEmpty(previous?.jpeg)){
                        int free=0;
                        while(free<slots.Length&&((slots[free]!=null&&slots[free]!=f)||used.Contains(free)))free++;
                        if(free==slots.Length)return false;
                        layer.slice=(byte)free;
                        used.Add(free);
                    }
                    var image=new Texture2D(2,2,TextureFormat.RGB24,false);
                    try{
                        if(!image.LoadImage(Convert.FromBase64String(layer.jpeg))||
                           image.width!=PhotoFacade.Size||image.height!=PhotoFacade.Size)return false;
                        staged.Add(layer.slice,image.GetPixels32());
                    }catch(FormatException){return false;}
                    finally{Object.Destroy(image);}
                }
            }
            foreach(var pair in staged)UploadPhoto(pair.Key,pair.Value);
            if(old!=null)foreach(var layer in old.Layers())if(!string.IsNullOrEmpty(layer.jpeg))slots[layer.slice]=null;
            foreach(int i in used)slots[i]=f;
            if(rooms)furnished.Add(f);else furnished.Remove(f);
            f.photo=model;
            if(f.generated){InvalidateBlock(BlockId(f.tile));ladderLot=-1;}
            else region.Invalidate(f.tile);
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
            foreach(var pair in savedPhotos){
                var f=pair.Key;
                if(!view.StillPresent(f))continue;
                foreach(var item in pair.Value.Layers())photos.Add(item.Single());
            }
            return photos.ToArray();
        }
        void LoadPhotos(PhotoFacade[] photos){
            savedPhotos.Clear();streetSource=null;areaStyle=0;
            if(photos==null)return;
            // Last applied layer is first in the save.
            for(int i=photos.Length-1;i>=0;i--){
                var model=photos[i];
                if(model==null||(uint)model.tile>=Count||Bay.Protected(model.tile))continue;
                if(model.method==PhotoMethod.Local&&!string.IsNullOrEmpty(model.jpeg))model.plan=null;
                var f=view.StudioPart(model.tile,model.seed);
                if(f==null||!model.Valid(f))continue;
                savedPhotos.TryGetValue(f,out var prior);
                var merged=PhotoFacade.Merge(prior,model);
                if(view.DisplayPhoto(f,merged))savedPhotos[f]=merged;
                else Debug.LogWarning("Could not restore facade at "+model.tile);
            }
        }
        PhotoFacade Composite(PhotoFacade edit){
            savedPhotos.TryGetValue(photoPart,out var prior);
            return PhotoFacade.Merge(WithStaged(prior),edit);
        }
        void RemoveArtwork(){
            var prior=savedPhotos[photoPart];
            var remaining=new List<PhotoFacade>();
            foreach(var item in prior.Layers())
                if(item.face!=studioFace||item.graphic==0)remaining.Add(item.Single());
            PhotoFacade next=null;
            if(remaining.Count>0){
                next=remaining[0];remaining.RemoveAt(0);next.others=remaining.ToArray();
            }
            CommitPhoto(photoPart,next,replace:true);
        }
        void CommitPhoto(MapFeature f,PhotoFacade model,bool undo=false,bool replace=false,int grant=0){
            if(!undo&&tiles[f.tile].district.historic){Notify("Listed building · review protection in City");return;}
            if(!undo&&!replace&&model!=null)model=Composite(model);
            if(!undo&&model!=null)foreach(var layer in model.Layers())if(layer.completed==0)layer.completed=wallet.Day+1;
            if(!view.DisplayPhoto(f,model)){Notify("Could not apply this photo");return;}
            savedPhotos.TryGetValue(f,out var previous);
            if(!undo){
                if(grant>0){wallet.ApplyCash(-grant);wallet.editSpend+=grant;ReviewBid(f.tile,true);}
                Record(new Edit{photoPart=f,oldPhoto=previous,price=grant});
            }
            if(model==null)savedPhotos.Remove(f);else savedPhotos[f]=model;
            SetTrade(f,model);
            ResetProfile();
            Notify(undo?"Building appearance restored":model==null?"Original building restored":"Architecture applied");
        }
    }
}
