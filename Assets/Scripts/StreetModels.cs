using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Each model has a single material and two shared meshes. Animation lives
    // in the draw properties, so the 16 poses don't duplicate character data.
    internal sealed class StreetModels : IDisposable
    {
        internal const int Count=37;
        internal sealed class Model
        {
            internal readonly Material material;
            internal readonly Mesh near,far;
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
                material.SetFloat("_Height",near.bounds.max.y);
                if(index>=16){
                    material.SetTexture("_Masonry",Resources.Load<Texture2D>("Eastbank/red_brick_03"));
                    material.SetTexture("_Render",Resources.Load<Texture2D>("Eastbank/concrete_wall_004"));
                }
                if(index>=8 && index<16)material.SetVector("_Arms",arms[index-8]);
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

        // Pocketed arms stay at the hip. The last figure carries a cane.
        static readonly Vector4[] arms={
            new(1,1,0,0),new(1,0,0,0),new(1,1,0,0),new(0,1,0,0),new(1,1,0,0),new(.55f,0,0,0),new(0,0,0,0),new(1,1,0,0)
        };
        readonly Model[] models=new Model[Count];
        internal Model this[int index]=>models[index]??=new Model(index);
        readonly MaterialPropertyBlock step=new MaterialPropertyBlock();
        readonly Matrix4x4[] closeBatch=new Matrix4x4[1023],farBatch=new Matrix4x4[1023];

        internal static Vector4 Stride(int style,int frame){
            if(frame==StreetPeople.Standing)return Vector4.zero;
            float angle=frame*(Mathf.PI*2/StreetPeople.WalkFrames);
            return new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),1,.31f*StreetPeople.StrideScale(style));
        }

        // Normalized hand locations on the eight clothed figures.
        static readonly Vector3[] hands={
            new(.14f,.477f,.005f),new(.139f,.476f,0),new(.135f,.47f,0),new(-.135f,.47f,.01f),
            new(.175f,.49f,0),new(-.06f,.55f,.115f),new(.119f,.557f,.046f),new(-.133f,.471f,0)
        };
        internal Vector3 Grip(int style,int frame){
            var hand=hands[style];float height=this[8+style].near.bounds.max.y;
            var stride=Stride(style,frame);
            float swing=Mathf.Sign(hand.x)*stride.x;
            float arm=hand.x>0?arms[style].x:arms[style].y;
            float weight=arm*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.81f,hand.y)));
            return hand*height+new Vector3(.011f*height*stride.y,
                height*(.014f*weight*swing*swing+.012f*stride.y*stride.y),-.57f*weight*swing*stride.w);
        }

        internal void Actors(RenderParams draw,int slot,Matrix4x4[] transforms,int count){
            int pose=slot-TransitModels.PersonDetail;
            bool walking=pose>=0 && slot<TransitModels.Standing;
            int index=pose<0?slot-TransitModels.CarDetail:
                8+(walking?pose/StreetPeople.WalkFrames:slot-TransitModels.Standing);
            var model=this[index];
            if(walking)step.SetVector("_Stride",Stride(index-8,pose%StreetPeople.WalkFrames));
            var eye=draw.camera.transform.position;
            float range=pose<0?70:40;
            int close=0,far=0;
            for(int j=0;j<count;j++){
                var m=transforms[j];
                if((new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude<range*range)closeBatch[close++]=m;
                else farBatch[far++]=m;
            }
            model.Draw(draw,closeBatch,close,true,walking?step:null);
            model.Draw(draw,farBatch,far,false,walking?step:null);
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
        }
    }
}
