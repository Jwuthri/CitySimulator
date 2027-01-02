using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Each model has two shared meshes. Only the close resident material
    // consumes the optional facial weights. Animation lives
    // in a shared palette. Per-instance data selects one pose or wheel rotation.
    internal sealed class StreetModels : IDisposable
    {
        // Keep building slots and GPU culling buffers independent of the cast.
        internal const int Count=37, CastStart=37, CastEnd=85;
        static bool Person(int index)=>index is >=8 and <16 or >=CastStart and <CastEnd;
        internal sealed class Model
        {
            internal readonly Material material,bodyMaterial;
            internal Material ForDetail(bool close)=>close||bodyMaterial==null?material:bodyMaterial;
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
                var layout=ImportedFleet.Axles[index];
                if(layout.y>layout.x+.1f)material.SetVector("_Axles",layout);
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
                    var axles=CarMotion.Axles[index];
                    material.SetVector("_Axles",new Vector4(axles.x,axles.y,CarMotion.TrackHalf[index],1));
                    material.SetFloat("_HalfTrack",CarMotion.TrackHalf[index]);
                    if(index<=6)Vehicle(index,false);
                    material.renderQueue=2470;
                    material.SetInt("_Src",(int)BlendMode.SrcAlpha);
                    material.SetInt("_Dst",(int)BlendMode.OneMinusSrcAlpha);
                }else if(Person(index)){
                    int style=index<16?index-8:index<77?(index-CastStart)%8:0;
                    material.SetFloat("_GaitAge",style==6?-1:style==7?1:0);
                    material.SetFloat("_Cane",index==52?1:0);
                    // Bind-space palm centre and elbow width, normalized by height.
                    material.SetVector("_ArmFit",index switch{
                        39=>new Vector4(.11f,.458f,.049f,.114f),
                        49 or 67=>new Vector4(.156f,.46f,.006f,.131f),
                        59=>new Vector4(.142f,.459f,.021f,.124f),
                        81=>new Vector4(.158f,.451f,-.014f,.143f),
                        51 or 83=>new Vector4(.177f,.46f,.015f,.15f),
                        _=>new Vector4(.14f,.47f,.01f,.14f)
                    });
                    material.EnableKeyword(near.HasVertexAttribute(VertexAttribute.TexCoord2)?"HAVEN_FACE":"HAVEN_RIG");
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
                        // Coat hems, rolled cuffs and shorts use the actual
                        // silhouette of each scan. Never dye the bare leg.
                        39=>new Vector4(.262f,.501f,.092f,8),
                        41 or 49 or 57 or 58=>new Vector4(.455f,.696f,.085f,8),
                        42=>new Vector4(.467f,.79f,.081f,8),
                        47=>new Vector4(.395f,.495f,.088f,8),
                        51 or 67=>new Vector4(.47f,.698f,.287f,8),
                        54 or 56=>new Vector4(.511f,.589f,.088f,8),
                        55=>new Vector4(.268f,.49f,.138f,8),
                        60=>new Vector4(.459f,.481f,.273f,8),
                        69=>new Vector4(.42f,.475f,.128f,8),
                        70 or 71=>new Vector4(.285f,.462f,.146f,8),
                        72=>new Vector4(.261f,.486f,.105f,8),
                        73=>new Vector4(.407f,.488f,.094f,8),
                        74=>new Vector4(.334f,.496f,.19f,8),
                        75=>new Vector4(.27f,.429f,.162f,8),
                        76=>new Vector4(.422f,.475f,.086f,8),
                        >=77=>new Vector4(.45f,.51f,.08f,9),
                        _=>new Vector4(.466f,.484f,.078f,8)
                    });
                    // x is outerwear length, y is front fastening type,
                    // z is knit density, w preserves the source glove finish.
                    // Only apply woven checks and seams to compatible scans.
                    material.SetFloat("_Stubble",index is 8 or 11 or 12 or 37 or 40 or 41 or 45 or 48 or 49 or 53 or 56 or 57 or 61 or 64 or 73 or 77 or 79 or 83?1:0);
                    material.SetVector("_ClothFit",new Vector4(
                        index is 11 or 38 or 40 or 45 or 48 or 56 or 72?1:0,
                        index is 45 or 53?1:0,
                        index is 12 or 13 or 41 or 42 or 49 or 51 or 54 or 56 or 57 or 58 or 67?1:0,
                        index is 39 or 47 or 55 or 69 or 70 or 71 or 72 or 73 or 74 or 75?1:0));
                    material.SetVector("_Tailoring",new Vector4(
                        index is 39 or 47 or 55 or >=69 and <=75?1:0,
                        index is 37 or 50 or 53 or 65 or 69 or 73?1:
                        index is 8 or 41 or 45 or 56 or 67?2:0,
                        index is 10 or 13 or 14 or 15 or 44 or 63 or 64 or 66 or 76?1:0,
                        index is 69 or 72 or 74?1:0));
                    skeleton=Resources.LoadAll<Texture2D>(path)[0];
                    if(!skeleton)throw new InvalidOperationException("Missing skeleton "+path);
                    material.SetTexture("_Bones",skeleton);
                    material.SetTexture("_Portrait",Resources.Load<Texture2D>(path+"Head"));
                    material.SetVector("_Eyes",ResidentEyes.Fit(index));
                    Complexion.Bind(material,index);
                    material.SetVector("_FaceFit",new Vector4(skeleton.GetPixel(63,0).a,skeleton.GetPixel(63,1).a,
                        skeleton.GetPixel(63,2).a,skeleton.GetPixel(63,3).a));
                    bodyMaterial=new Material(material){name=path+" Body"};
                    bodyMaterial.DisableKeyword("HAVEN_FACE");
                    bodyMaterial.EnableKeyword("HAVEN_RIG");
                }
            }
            internal void Draw(RenderParams draw,Matrix4x4[] transforms,int count,bool close,MaterialPropertyBlock props=null){
                if(count==0)return;
                var mesh=close?near:far;
                draw.material=ForDetail(close);
                draw.matProps=props;
                if(SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(draw,mesh,0,transforms,count);
                else for(int i=0;i<count;i++)
                    Graphics.DrawMesh(mesh,transforms[i],draw.material,0,draw.camera,0,props);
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
            float range=reflecting?18:Mathf.Lerp(45,70,streetBudget);
            for(int j=0;j<count;j++){
                var m=cars[j];
                if(motion[j].w>=2||(new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude<range*range){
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
        // Property blocks remember the array length from the first upload.
        // Give each size its own block, so a two-person group does not upload
        // a full 1,023-pose buffer on every draw and reflection.
        static readonly int actorMotion=Shader.PropertyToID("_ActorMotion");
        readonly MaterialPropertyBlock motionBlock=new MaterialPropertyBlock();
        readonly MaterialPropertyBlock[] motionPools={new(),new(),new(),new(),new(),new(),new(),new(),new()};
        readonly Vector4[][] upload={new Vector4[8],new Vector4[32],new Vector4[128],null,
            new Vector4[1],new Vector4[4],new Vector4[16],new Vector4[64],new Vector4[256]};
        internal float streetBudget=1;
        internal bool reflecting;
        internal long SubmittedVectors,SubmittedActors,AnimatedDraws;
        // Both CPU batches and GPU culling compare squared camera distances.
        internal static float DistanceFactor=>Bay.World>0 ? .40f : 1f;
        // 12 bits, exactly representable even on seated and turning poses.
        // The integer part of w remains the animation state.
        internal static Vector4 Dress(Vector4 motion,int id){
            uint bits=Geo.Hash(unchecked((uint)id+5923u))&4095u;
            motion.w+=(bits+1)*(1f/16384);
            return motion;
        }
        // Preserve the integral mode and all twelve cast bits. Seven steps
        // fit below the rounding midpoint even after the +32 portrait tag.
        internal static float Maturity(int years)=>Mathf.Clamp((years-21)/9,0,6)*(1f/262144);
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
        // The close walkers, drivers and cyclists remain in CPU batches even
        // with indirect traffic enabled. Select across styles before issuing
        // draws, so a later group can displace an earlier, more distant actor.
        readonly float[] focusDistance=new float[20];
        readonly int[] focusKey=new int[20];
        // A batch has at most 1023 instances. Clear only the previous winners.
        readonly uint[] focusBits=new uint[8*32];
        Vector4[][] focusStreams;
        internal int PortraitCount{get;private set;}
        internal int PortraitLimit{get;private set;}
        internal void RankPortraits(Vector3 eye,Matrix4x4[][] transforms,int[] counts,Vector4[][] streams){
            for(int i=0;i<PortraitCount;i++)focusBits[focusKey[i]>>5]=0;
            focusStreams=streams;
            PortraitCount=0;
            PortraitLimit=Mathf.Clamp(Mathf.RoundToInt(4+16*streetBudget),12,20);
            float last=16*16;
            for(int style=0;style<8;style++){
                int slot=TransitModels.Riders+style;
                for(int j=0;j<counts[slot];j++){
                    ref var m=ref transforms[slot][j];
                    float x=m.m03-eye.x,y=m.m13+1.24f-eye.y,z=m.m23-eye.z;
                    float sq=x*x+y*y+z*z;
                    if(sq>=last)continue;
                    int at=Mathf.Min(PortraitCount,PortraitLimit-1);
                    while(at>0&&sq<focusDistance[at-1]){
                        focusDistance[at]=focusDistance[at-1];focusKey[at]=focusKey[at-1];at--;
                    }
                    focusDistance[at]=sq;focusKey[at]=(style<<10)|j;
                    if(PortraitCount<PortraitLimit)PortraitCount++;
                    if(PortraitCount==PortraitLimit)last=focusDistance[PortraitCount-1];
                }
            }
            for(int i=0;i<PortraitCount;i++){
                int key=focusKey[i];
                focusBits[key>>5]|=1u<<(key&31);
            }
        }
        internal bool Featured(int style,int j){
            return (focusBits[style*32+(j>>5)]&(1u<<(j&31)))!=0;
        }
        readonly bool[] portrait=new bool[1023];
        void Residents(RenderParams draw,int style,Matrix4x4[] transforms,int count,Vector4[] motion){
            Array.Fill(first,-1);
            var eye=draw.camera.transform.position;
            bool focus=!reflecting&&focusStreams!=null&&ReferenceEquals(motion,focusStreams[style]);
            float factor=DistanceFactor;
            // Preserve identities and animation at every detail switch.
            // Reflected faces only occupy a few pixels in the 640 px mirror.
            // Skin detail fades out at 22 metres. The city's distance
            // factor used to keep subdivided heads alive to 51 metres.
            float reach=reflecting?7:Mathf.Lerp(16,26,streetBudget)*Mathf.Min(1,SceneDetail.Crowds);
            float closeSq=reach*reach;
            for(int j=count-1;j>=0;j--){
                float w=motion[j].w;
                int code=Mathf.RoundToInt((w-Mathf.Round(w))*16384)-1;
                var m=transforms[j];
                float raw=(new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude;
                float d=raw*factor;
                int group=code<0||d>=94*94?0:code<4096?code%6:6+code-4096;
                portrait[j]=raw<closeSq||focus&&Featured(style,j);
                next[j]=first[group];first[group]=j;
            }
            for(int group=0;group<first.Length;group++){
                if(first[group]<0)continue;
                int near=0,far=0;
                for(int j=first[group];j>=0;j=next[j]){
                    var m=transforms[j];
                    if(portrait[j]){
                        closeState[near]=motion[j];
                        // The integer tag leaves all 12 outfit bits intact.
                        if(focus&&Featured(style,j))closeState[near].w+=32;
                        closeBatch[near++]=m;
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
            float range=reflecting?14:pose<0?48:32;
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
                int size=count<=8?0:count<=32?1:count<=128?2:3;
                // Property blocks keep the length of the first vector array
                // assigned. Separate pools avoid a 1023-vector upload for 129
                // actors and retain every pose, including the final one.
                if(!CityRendering.Reference)
                    size=count==1?4:count<=4?5:count<=8?0:count<=16?6:count<=32?1:count<=64?7:count<=128?2:count<=256?8:3;
                var block=motionPools[size];
                var stream=state;
                if(size!=3){stream=upload[size];Array.Copy(state,stream,count);}
                block.SetVectorArray(actorMotion,stream);
                SubmittedVectors+=stream.Length;SubmittedActors+=count;AnimatedDraws++;
                model.Draw(draw,batch,count,close,block);
            }else for(int i=0;i<count;i++){
                motionBlock.SetVector("_ActorMotion",state[i]);
                Graphics.DrawMesh(close?model.near:model.far,batch[i],model.ForDetail(close),0,draw.camera,0,motionBlock);
            }
        }

        internal void Follow(Material source,bool on){
            foreach(var model in models){
                if(model==null)continue;
                Set(model.material);
                if(model.bodyMaterial)Set(model.bodyMaterial);
            }
            void Set(Material target){
                if(on){
                    target.EnableKeyword("HAVEN_FOLLOW");
                    target.SetVector("_FollowRay",source.GetVector("_FollowRay"));
                    target.SetVector("_FollowPoint",source.GetVector("_FollowPoint"));
                }else if(target.IsKeywordEnabled("HAVEN_FOLLOW"))target.DisableKeyword("HAVEN_FOLLOW");
            }
        }
        public void Dispose(){
            foreach(var model in models)if(model!=null){
                UnityEngine.Object.Destroy(model.material);
                if(model.bodyMaterial)UnityEngine.Object.Destroy(model.bodyMaterial);
            }
            foreach(var model in extra)if(model!=null){
                UnityEngine.Object.Destroy(model.near);
                UnityEngine.Object.Destroy(model.far);
                UnityEngine.Object.Destroy(model.material);
            }
        }
    }
}
