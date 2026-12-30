using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Each model has a single material and two shared meshes. Animation lives
    // in a shared palette. Per-instance data selects one pose or wheel rotation.
    internal sealed class StreetModels : IDisposable
    {
        // Keep building slots and GPU culling buffers independent of the cast.
        internal const int Count=37, CastStart=37, CastEnd=85;
        static bool Person(int index)=>index is >=8 and <16 or >=CastStart and <CastEnd;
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
                if(index<=7)Vehicle(index,true);
                material.SetFloat("_BodyLayer",CityKits.Pigment(kit.slice));
                material.SetFloat("_Height",near.bounds.max.y);
            }
            void Vehicle(int index,bool kit){
                var bounds=near.bounds;
                material.SetVector("_DoorPivot",CarDoors.Pivot(bounds,index,kit));
                if(CarDoors.Rear(index,kit)||index==1)
                    material.SetVector("_Windscreen",CarDoors.Screen(bounds,index,kit));
                if(!kit&&index==4)material.SetVector("_Boot",new Vector4(.98f,bounds.min.z*.702f,0,0));
            }
            internal Model(Model chassis,bool fire){
                near=chassis.near;far=chassis.far;
                material=new Material(chassis.material){name=fire?"Rescue engine":"Medical response"};
                material.SetFloat("_Delivery",0);
                material.SetFloat("_Response",fire?1:2);
                material.SetTexture("_Livery",Resources.Load<Texture2D>(fire?"FireLivery":"MedicLivery"));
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
                material.SetFloat("_Kind",index<8||index>=CastEnd?0:Person(index)?1:2);
                // Roof accessories must not shift the painted delivery stripe.
                material.SetFloat("_Height",index==6?2.65f:Person(index)?far.bounds.max.y-.05f:near.bounds.max.y);
                if(index>=16&&index<CastStart){
                    material.SetTexture("_Masonry",Resources.Load<Texture2D>("Eastbank/red_brick_03"));
                    material.SetTexture("_Render",Resources.Load<Texture2D>("Eastbank/concrete_wall_004"));
                }
                if(index>=CastEnd){
                    material.EnableKeyword("HAVEN_CAR");
                    material.SetFloat("_HalfTrack",index==87?.835f:0);
                }else if(index<8){
                    // Queue just after foliage. The importer keeps glass last.
                    material.EnableKeyword("HAVEN_CAR");
                    if(Architecture.StreetKit&&(index==6||index==7))
                        material.SetFloat("_Delivery",index==6?1:2);
                    material.SetFloat("_HalfTrack",near.bounds.extents.x*.82f);
                    if(index<=6)Vehicle(index,false);
                    material.renderQueue=2470;
                    material.SetInt("_Src",(int)BlendMode.SrcAlpha);
                    material.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
                }else if(Person(index)){
                    // Bind-space palm centre and elbow width, normalized by height.
                    material.SetVector("_ArmFit",index switch{
                        39=>new Vector4(.11f,.458f,.049f,.114f),
                        49 or 67=>new Vector4(.156f,.46f,.006f,.131f),
                        59=>new Vector4(.142f,.459f,.021f,.124f),
                        81=>new Vector4(.158f,.451f,-.014f,.143f),
                        51 or 83=>new Vector4(.177f,.46f,.015f,.15f),
                        _=>new Vector4(.14f,.47f,.01f,.14f)
                    });
                    material.EnableKeyword("HAVEN_RIG");
                    // Hem, cuff, trouser cuff and outfit number in bind height.
                    material.SetVector("_Garment",index switch{
                        8=>new Vector4(.477f,.48f,.073f,0),
                        9=>new Vector4(.468f,.491f,.082f,1),
                        10=>new Vector4(.444f,.47f,.083f,2),
                        11=>new Vector4(.443f,.49f,.064f,3),
                        12=>new Vector4(.48f,.698f,.305f,4),
                        13=>new Vector4(.529f,.59f,.081f,5),
                        14=>new Vector4(.433f,.464f,.074f,6),
                        15=>new Vector4(.508f,.495f,.073f,7),
                        41 or 49 or 58 or 82 or 83=>new Vector4(.485f,.701f,.225f,8),
                        69 or 70 or 71 or 72 or 73 or 74 or 75=>new Vector4(.384f,.474f,.073f,8),
                        >=77=>new Vector4(.45f,.51f,.08f,9),
                        _=>new Vector4(.466f,.484f,.078f,8)
                    });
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

        readonly Model[] models=new Model[CastEnd+6];
        // Building a model on its first appearance held up that frame for
        // 4 to 9 ms. Build them all while the city loads.
        internal void Preload(){
            for(int i=0;i<CastEnd+4;i++)_=this[i];
            if(CityKits.Active)for(int i=0;i<ImportedFleet.Count;i++)Fleet(i);
        }
        internal void Emergency(RenderParams draw,bool fire,Matrix4x4[] cars,int count,Vector4[] state){
            var model=models[CastEnd+(fire?4:5)]??=new Model(this[fire?6:7],fire);
            BatchVehicles(draw,model,cars,count,state);
        }
        readonly Model[] extra=new Model[ImportedFleet.Count];
        internal Model Fleet(int id)=>extra[id]??=new Model(id,CityKits.Find("vehicle/"+ImportedFleet.Names[id]));
        internal void FleetBatch(RenderParams draw,int id,Matrix4x4[] cars,int count,Vector4[] motion){
            var model=id>=ImportedFleet.Count?this[CastEnd+id-ImportedFleet.Count]:Fleet(id);
            BatchVehicles(draw,model,cars,count,motion);
        }
        void BatchVehicles(RenderParams draw,Model model,Matrix4x4[] cars,int count,Vector4[] motion){
            var eye=draw.camera.transform.position;
            int close=0,far=0;
            for(int j=0;j<count;j++){
                var m=cars[j];
                if(motion[j].w>=2||(new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude<70*70){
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
        // 12 bits, exactly representable even on seated and turning poses.
        // The integer part of w remains the animation state.
        internal static Vector4 Dress(Vector4 motion,int id){
            uint bits=Geo.Hash(unchecked((uint)id+5923u))&4095u;
            motion.w+=(bits+1)*(1f/16384);
            return motion;
        }
        internal static Vector4 Resident(int frame,int id)=>Dress(Stride(frame),id);
        internal static Vector4 Stride(int frame)=>frame<0?Vector4.zero:new Vector4((frame+.5f)/72,0,1,0);

        // Zero is the original cast. Civilian identity is independent of
        // camera, route, pose and map. Eight work outfits occupy the next codes.
        internal static Matrix4x4 RiderFit(Matrix4x4 vehicle,int special){
            var offset=special switch{
                0=>new Vector3(0,-.106f,-.024f),
                1=>new Vector3(0,.019f,-.108f),
                _=>new Vector3(0,-.022f,-.623f)
            };
            return vehicle*Matrix4x4.Translate(offset);
        }
        internal static int Variant(int id)=>id==0?0:(int)((Geo.Hash(unchecked((uint)id+5923u))&4095u)%6);
        internal static int CastIndex(int style,int variant)=>variant==0?8+style:
            variant<=5?CastStart+(variant-1)*8+style:77+variant-6;
        internal Model Citizen(int style,int id)=>this[CastIndex(style,Variant(id))];
        internal static Vector4 OnShift(Vector4 pose,int id,int uniform){
            if(uniform<77||uniform>=CastEnd)return Dress(pose,id);
            pose.w+=(4097+uniform-77)*(1f/16384);
            return pose;
        }
        internal Vector3 Grip(int style,int frame,int id){
            var rig=Citizen(style,id).skeleton;
            var p=rig.GetPixel(63,frame<0?0:frame);
            return new Vector3(p.r,p.g,p.b);
        }

        // Split the regular eight batches only for close actors. A single
        // scratch list serves every style, no per-frame allocations or sort.
        readonly int[] first=new int[14], next=new int[1023];
        void Residents(RenderParams draw,int style,Matrix4x4[] transforms,int count,Vector4[] motion){
            Array.Fill(first,-1);
            var eye=draw.camera.transform.position;
            float factor=DistanceFactor;
            for(int j=count-1;j>=0;j--){
                float w=motion[j].w;
                int code=Mathf.RoundToInt((w-Mathf.Round(w))*16384)-1;
                var m=transforms[j];
                float d=(new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude*factor;
                int group=code<0||d>=94*94?0:code<4096?code%6:6+code-4096;
                next[j]=first[group];first[group]=j;
            }
            for(int group=0;group<first.Length;group++){
                if(first[group]<0)continue;
                int near=0,far=0;
                for(int j=first[group];j>=0;j=next[j]){
                    var m=transforms[j];
                    if((new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude*factor<32*32){
                        closeState[near]=motion[j];closeBatch[near++]=m;
                    }else{
                        farState[far]=motion[j];farBatch[far++]=m;
                    }
                }
                var model=this[CastIndex(style,group)];
                DrawAnimated(draw,model,closeBatch,closeState,near,true);
                DrawAnimated(draw,model,farBatch,farState,far,false);
            }
        }
        internal void Actors(RenderParams draw,int slot,Matrix4x4[] transforms,int count,Vector4[] motion){
            int pose=slot-TransitModels.PersonDetail;
            bool walking=pose>=0 && slot<TransitModels.Standing;
            int index=pose<0?slot-TransitModels.CarDetail:
                8+(walking?pose/StreetPeople.WalkFrames:slot-TransitModels.Standing);
            if(pose>=0&&motion!=null){
                Residents(draw,index-8,transforms,count,motion);
                return;
            }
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
