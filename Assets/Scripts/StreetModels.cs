using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Each model has a single material and two shared meshes. Animation lives
    // in a shared palette. Per-instance data selects one pose or wheel rotation.
    internal sealed class StreetModels : IDisposable
    {
        internal const int Count=37;
        internal sealed class Model
        {
            internal readonly Material material;
            internal readonly Mesh near,far;
            internal readonly Texture2D skeleton;
            internal Model(int index,CityKits.Kit kit){
                near=ImportedFleet.Build(kit,index,false);
                far=ImportedFleet.Build(kit,index,true);
                material=new Material(Resources.Load<Shader>("StreetModel")){
                    enableInstancing=true,name=kit.name,renderQueue=2470};
                material.EnableKeyword("HAVEN_CAR");
                material.SetFloat("_Kind",0);
                material.SetFloat("_KitLayer",kit.slice);
                material.SetFloat("_Height",near.bounds.max.y);
            }
            internal Model(int index){
                string path="StreetModels/"+index.ToString("D2");
                foreach(var mesh in Resources.LoadAll<Mesh>(path)){
                    if(!near || mesh.vertexCount>near.vertexCount){far=near;near=mesh;}
                    else far=mesh;
                }
                if(!near)throw new InvalidOperationException("Missing model "+path);
                if(!far)far=near;
                material=new Material(Resources.Load<Shader>("StreetModel")){enableInstancing=true,name=path};
                material.SetTexture("_BaseMap",Resources.Load<Texture2D>(path+"Color"));
                material.SetTexture("_SurfaceMap",Resources.Load<Texture2D>(path+"Surface"));
                material.SetFloat("_Kind",index<8?0:index<16?1:2);
                // Roof accessories must not shift the painted delivery stripe.
                material.SetFloat("_Height",index==6?2.65f:near.bounds.max.y);
                if(index>=16){
                    material.SetTexture("_Masonry",Resources.Load<Texture2D>("Eastbank/red_brick_03"));
                    material.SetTexture("_Render",Resources.Load<Texture2D>("Eastbank/concrete_wall_004"));
                }
                if(index<8){
                    // Queue just after foliage. The importer keeps glass last.
                    material.EnableKeyword("HAVEN_CAR");
                    if(Architecture.StreetKit&&(index==6||index==7))
                        material.SetFloat("_Delivery",index==6?1:2);
                    material.SetFloat("_HalfTrack",near.bounds.extents.x*.82f);
                    material.renderQueue=2470;
                    material.SetInt("_Src",(int)BlendMode.SrcAlpha);
                    material.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
                }else if(index<16){
                    material.EnableKeyword("HAVEN_RIG");
                    skeleton=Resources.LoadAll<Texture2D>(path)[0];
                    if(!skeleton)throw new InvalidOperationException("Missing skeleton "+path);
                    material.SetTexture("_Bones",skeleton);
                }
            }
            internal void Draw(RenderParams draw,Matrix4x4[] transforms,int count,bool close,MaterialPropertyBlock props=null){
                if(count==0)return;
                var mesh=close?near:far;
                draw.material=material;
                draw.matProps=props;
                if(SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(draw,mesh,0,transforms,count);
                else for(int i=0;i<count;i++)
                    Graphics.DrawMesh(mesh,transforms[i],material,0,draw.camera,0,props);
            }
        }

        readonly Model[] models=new Model[Count];
        readonly Model[] extra=new Model[ImportedFleet.Count];
        internal Model Fleet(int id)=>extra[id]??=new Model(id,CityKits.Find("vehicle/"+ImportedFleet.Names[id]));
        internal void FleetBatch(RenderParams draw,int id,Matrix4x4[] cars,int count,Vector4[] motion){
            var model=Fleet(id);
            var eye=draw.camera.transform.position;
            int close=0,far=0;
            for(int j=0;j<count;j++){
                var m=cars[j];
                if((new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude<70*70){
                    closeState[close]=motion[j];closeBatch[close++]=m;
                }else{
                    farState[far]=motion[j];farBatch[far++]=m;
                }
            }
            DrawAnimated(draw,model,closeBatch,closeState,close,true);
            DrawAnimated(draw,model,farBatch,farState,far,false);
        }
        internal Model this[int index]=>models[index]??=new Model(index);
        readonly Matrix4x4[] closeBatch=new Matrix4x4[1023],farBatch=new Matrix4x4[1023];

        readonly Vector4[] closeState=new Vector4[1023],farState=new Vector4[1023];
        readonly MaterialPropertyBlock motionBlock=new MaterialPropertyBlock();
        // Both CPU batches and GPU culling compare squared camera distances.
        internal static float DistanceFactor=>Bay.World>0 ? .40f : 1f;
        internal static Vector4 Stride(int frame)=>frame<0?Vector4.zero:new Vector4((frame+.5f)/72,0,1,0);

        internal Vector3 Grip(int style,int frame){
            var rig=this[8+style].skeleton;
            var p=rig.GetPixel(63,frame<0?0:frame);
            return new Vector3(p.r,p.g,p.b);
        }

        internal void Actors(RenderParams draw,int slot,Matrix4x4[] transforms,int count,Vector4[] motion){
            int pose=slot-TransitModels.PersonDetail;
            bool walking=pose>=0 && slot<TransitModels.Standing;
            int index=pose<0?slot-TransitModels.CarDetail:
                8+(walking?pose/StreetPeople.WalkFrames:slot-TransitModels.Standing);
            var model=this[index];
            var eye=draw.camera.transform.position;
            float range=pose<0?48:32;
            int close=0,far=0;
            for(int j=0;j<count;j++){
                var m=transforms[j];
                if((new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude*DistanceFactor<range*range){
                    if(motion!=null)closeState[close]=motion[j];
                    closeBatch[close++]=m;
                }else{
                    if(motion!=null)farState[far]=motion[j];
                    farBatch[far++]=m;
                }
            }
            if(motion!=null){
                DrawAnimated(draw,model,closeBatch,closeState,close,true);
                DrawAnimated(draw,model,farBatch,farState,far,false);
                return;
            }
            model.Draw(draw,closeBatch,close,true);
            model.Draw(draw,farBatch,far,false);
        }

        void DrawAnimated(RenderParams draw,Model model,Matrix4x4[] batch,Vector4[] state,int count,bool close){
            if(count==0)return;
            if(SystemInfo.supportsInstancing){
                motionBlock.SetVectorArray("_ActorMotion",state);
                model.Draw(draw,batch,count,close,motionBlock);
            }else for(int i=0;i<count;i++){
                motionBlock.SetVector("_ActorMotion",state[i]);
                Graphics.DrawMesh(close?model.near:model.far,batch[i],model.material,0,draw.camera,0,motionBlock);
            }
        }

        internal void Follow(Material source,bool on){
            foreach(var model in models){
                if(model==null)continue;
                var target=model.material;
                if(on){
                    target.EnableKeyword("HAVEN_FOLLOW");
                    target.SetVector("_FollowRay",source.GetVector("_FollowRay"));
                    target.SetVector("_FollowPoint",source.GetVector("_FollowPoint"));
                }else if(target.IsKeywordEnabled("HAVEN_FOLLOW"))target.DisableKeyword("HAVEN_FOLLOW");
            }
        }
        public void Dispose(){
            foreach(var model in models)if(model!=null)UnityEngine.Object.Destroy(model.material);
            foreach(var model in extra)if(model!=null){
                UnityEngine.Object.Destroy(model.near);
                UnityEngine.Object.Destroy(model.far);
                UnityEngine.Object.Destroy(model.material);
            }
        }
    }
}
