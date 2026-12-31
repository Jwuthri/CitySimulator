using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    [Serializable]
    internal sealed class PhotoFacade
    {
        internal const int Size=512,MaxRows=48,MaxColumns=32,Capacity=256;
        public int tile,seed,face,rows,columns,wall,roof;
        public bool relief,rooms,wrap,generated,districtStyle;
        public int graphic;
        public bool ornate,mansard,plainFinish,retexture;
        public int shutters,wear,completed,shop;
        public Rect sample;
        internal bool Hybrid=>plan!=null&&!plainFinish&&!string.IsNullOrEmpty(jpeg);
        internal float Eave(float h)=>roof==2?h-Min(3.4f,h*(mansard?.225f:.2f)):h;
        public string brief;
        // The published model is immutable. Saves flatten the layers so that
        // Unity never needs to serialize a recursive object graph.
        [NonSerialized] internal PhotoFacade[] others;
        internal PhotoFacade Single(){
            var item=Copy();item.others=null;return item;
        }
        internal System.Collections.Generic.IEnumerable<PhotoFacade> Layers(){
            yield return this;
            if(others!=null)foreach(var item in others)yield return item;
        }
        internal PhotoFacade Find(int side,bool sign=false){
            if(face==side&&(graphic!=0)==sign)return this;
            if(others!=null)foreach(var item in others)
                if(item.face==side&&(item.graphic!=0)==sign)return item;
            return null;
        }
        internal PhotoFacade Wrapped(){
            if(graphic==0&&wrap)return this;
            if(others!=null)foreach(var item in others)if(item.graphic==0&&item.wrap)return item;
            return null;
        }
        internal PhotoFacade BaseWall(){
            if(graphic==0)return this;
            if(others!=null)foreach(var item in others)if(item.graphic==0)return item;
            return null;
        }
        internal static PhotoFacade Merge(PhotoFacade prior,PhotoFacade edit){
            var next=edit.Single();
            if(prior==null)return next;
            var rest=new System.Collections.Generic.List<PhotoFacade>();
            foreach(var item in prior.Layers()){
                if(item.face==edit.face&&(item.graphic!=0)==(edit.graphic!=0))continue;
                rest.Add(item.Single());
            }
            next.others=rest.ToArray();
            return next;
        }
        public byte[] openings;
        public string jpeg;
        public PhotoMethod method;
        public FacadePlan plan;
        [NonSerialized] internal byte slice;
        internal PhotoFacade Copy()=>(PhotoFacade)MemberwiseClone();

        internal static int Faces(MapFeature f)=>f.rings.Length>1?f.rings[1]:f.points.Length;
        internal static float Width(MapFeature f,int i)=>(f.points[(i+1)%Faces(f)]-f.points[i]).magnitude;
        internal static int Front(MapFeature f,Vector3 eye){
            if(f.frontage>=0)return f.frontage;
            int best=0;
            float score=-1;
            int n=Faces(f);
            float winding=Sign(Area(f,0,n));
            for(int i=0;i<n;i++){
                var a=f.points[i];var b=f.points[(i+1)%n];
                var mid=(a+b)*.5f+Vector3.up*((f.height+f.minHeight)*.5f);
                var normal=MappedStreets.Right((b-a).normalized)*winding;
                float width=(a-b).magnitude;
                float rank=width*(.25f+Max(0,Vector3.Dot(normal,(eye-mid).normalized)));
                if(rank<=score)continue;
                best=i;score=rank;
            }
            return best;
        }
        internal static float Area(MapFeature f,int start,int end){
            float area=0;
            for(int j=start;j<end;j++){
                var a=f.points[j]-f.points[start];
                var b=f.points[j+1==end?start:j+1]-f.points[start];
                area+=a.x*b.z-a.z*b.x;
            }
            return area;
        }
        internal static void Facing(MapFeature f,int face,out Vector3 mid,out Vector3 normal){
            int n=Faces(f);
            var a=f.points[face];var b=f.points[(face+1)%n];
            mid=(a+b)*.5f+Vector3.up*((f.height+f.minHeight)*.5f);
            normal=MappedStreets.Right((b-a).normalized)*Sign(Area(f,0,n));
        }
        internal static bool CanPitch(MapFeature f){
            if(f.rings.Length>1||f.height-f.minHeight<4)return false;
            int n=Faces(f);
            float direction=Sign(Area(f,0,n));
            for(int i=0;i<n;i++){
                var a=f.points[i];var b=f.points[(i+1)%n];var c=f.points[(i+2)%n];
                if(((b.x-a.x)*(c.z-b.z)-(b.z-a.z)*(c.x-b.x))*direction<-.001f)return false;
            }
            return true;
        }
        internal bool Valid(MapFeature f)=>tile==f.tile&&seed==f.seed&&f.type==1&&
            (uint)face<Faces(f)&&Width(f,face)>.1f&&rows>=1&&rows<=MaxRows&&columns>=1&&columns<=MaxColumns&&
            generated==f.generated&&(uint)graphic<=4&&(uint)roof<=2&&(roof!=2||CanPitch(f))&&
            (string.IsNullOrEmpty(jpeg)?graphic==0&&plan?.Valid()==true:jpeg.Length<1024*1024)&&
            (method==PhotoMethod.Local?plan==null||plan.Valid():((method==PhotoMethod.Luna||method==PhotoMethod.Sol)&&plan?.Valid()==true));
    }

    public static partial class MappedArt
    {
        // A standalone shop sign leaves the existing building and all its
        // detailing intact, even before a player has designed any wall.
        internal static void ShopOnly(Geo g,MapFeature f,PhotoFacade layers){
            int n=PhotoFacade.Faces(f);
            bool flip=PhotoFacade.Area(f,0,n)<0;
            foreach(var layer in layers.Layers()){
                int j=layer.face,next=(j+1)%n;
                var a=f.points[flip?next:j];var b=f.points[flip?j:next];
                ShopGraphic(g,layer,At(a,f.minHeight),b-a,f.height-f.minHeight);
            }
        }

        // Keep the survey's exact cap, courtyards, bottom and total height.
        // The same faces are generated for rendering, ray tests and selection.
        internal static void PhotoBuilding(Geo g,MapFeature f,PhotoFacade layers,int lod){
            var photo=layers.BaseWall()??layers;
            int n=PhotoFacade.Faces(f);
            Vector3 center=default;
            for(int i=0;i<n;i++)center+=f.points[i];
            center/=n;
            float bottom=Max(0,f.minHeight);
            float top=f.height;
            float eave=bottom+photo.Eave(top-bottom);
            var design=photo.plan;
            var wall=Surface(design!=null?FacadePlan.Color(design.wall):photo.wall,London);
            var cap=Surface(design!=null?FacadePlan.Color(design.roofColor):photo.roof==2?0x465866:0x908982,photo.roof==2?Zinc:Gravel);
            for(int k=0;k<f.rings.Length;k++){
                int start=f.rings[k],end=k+1<f.rings.Length?f.rings[k+1]:f.points.Length;
                bool flip=(PhotoFacade.Area(f,start,end)<0)!=(k>0);
                for(int j=start;j<end;j++){
                    int next=j+1==end?start:j+1;
                    var a=f.points[flip?next:j];var b=f.points[flip?j:next];
                    float width=(b-a).magnitude;
                    if(width<.01f)continue;
                    var u=At(a,eave);var v=At(b,eave);
                    var side=layers.Find(j);
                    if(side==null&&k==0&&width>1.4f){
                        if(layers.Wrapped() is PhotoFacade wrapped)side=wrapped;
                        else if(f.generated)side=StudioPlans.Neutral(f,j,photo);
                    }
                    var origin=At(a,bottom);
                    if(side?.plan!=null)DesignedWall(g,side,origin,b-a,eave-bottom,lod,lod==Close&&side.face==j?StudioRooms.Window(side,width,eave-bottom):default);
                    else if(side!=null)PhotoWall(g,side,origin,b-a,eave-bottom,lod);
                    else Patch(g,origin,u,v,At(b,bottom),wall);
                    var sign=layers.Find(j,true);
                    if(sign!=null)ShopGraphic(g,sign,origin,b-a,eave-bottom);
                    if(photo.roof==2&&photo.mansard){
                        Mansard(g,u,v,At(center,eave),top-eave,lod,j);
                    }else if(photo.roof==2){
                        var upper=At(center+(a-center)*.36f,top);
                        var other=At(center+(b-center)*.36f,top);
                        g.Quad(u,upper,other,v,cap);
                        g.Tri(At(center,top),other,upper,cap);
                    }
                    if(lod!=Far&&photo.roof==1){
                        var lip=Right((b-a)/width)*.25f;
                        g.Quad(u+lip,u,v,v+lip,Trim);
                        g.Quad(u+lip-Vector3.up*.21f,u+lip,v+lip,v+lip-Vector3.up*.21f,Stone);
                    }
                }
            }
            if(photo.roof!=2)g.SurveyCap(f,top,cap,false);
            if(bottom>.3f)g.SurveyCap(f,bottom,Metal,true);
        }

        static void PhotoWall(Geo g,PhotoFacade photo,Vector3 origin,Vector3 edge,float height,int lod){
            var outwards=Right(edge.normalized);
            var up=Vector3.up*height;
            Vector3 P(float u,float v)=>origin+edge*u+up*v;
            Color32 UV(float u,float v,byte code)=>new Color32((byte)RoundToInt(u*255),(byte)RoundToInt(v*255),photo.slice,code);
            void Patch(float x,float y,float right,float top,float depth=0){
                var shift=outwards*depth;
                byte code=depth<0?(byte)3:(byte)2;
                g.Quad(P(x,y)+shift,P(x,top)+shift,P(right,top)+shift,P(right,y)+shift,
                    UV(x,y,code),UV(x,top,code),UV(right,top,code),UV(right,y,code));
            }
            float bay=edge.magnitude/photo.columns,story=height/photo.rows;
            if(!photo.relief||lod==Far||bay<.65f||story<1){Patch(0,0,1,1);return;}
            var room=lod==Close?StudioRooms.Window(photo,edge.magnitude,height):default;
            float recess=Min(.22f,bay*.1f);
            var inset=-outwards*recess;
            var lining=Color32.Lerp(C(photo.wall),Dark,.35f);
            for(int row=0;row<photo.rows;row++){
                float y=row/(float)photo.rows,top=(row+1f)/photo.rows;
                for(int col=0;col<photo.columns;col++){
                    float x=col/(float)photo.columns,x1=(col+1f)/photo.columns;
                    float l=.22f,r=.78f,s=.20f,t=.83f;
                    if(photo.openings?.Length==photo.columns*photo.rows*4){
                        int i=4*(row*photo.columns+col);
                        l=photo.openings[i]/255f;r=photo.openings[i+1]/255f;
                        s=photo.openings[i+2]/255f;t=photo.openings[i+3]/255f;
                        if(r<=l||t<=s){Patch(x,y,x1,top);continue;}
                    }
                    float sill=Lerp(y,top,s),head=Lerp(y,top,t),left=Lerp(x,x1,l),right=Lerp(x,x1,r);
                    if(sill>y)Patch(x,y,x1,sill);
                    Patch(x,head,x1,top);
                    Patch(x,sill,left,head);
                    Patch(right,sill,x1,head);
                    if(StudioRooms.Match(room,left*edge.magnitude,sill*height))Furnish(g,origin,edge.normalized,room);
                    else Patch(left,sill,right,head,-recess);
                    var a=P(left,sill);var b=P(left,head);var c=P(right,head);var d=P(right,sill);
                    g.Quad(a,b,b+inset,a+inset,lining);
                    g.Quad(b,c,c+inset,b+inset,lining);
                    g.Quad(c,d,d+inset,c+inset,lining);
                    g.Quad(d,a,a+inset,d+inset,Stone);
                    if(lod==Close&&sill>0){
                        var lip=outwards*.13f;
                        g.Quad(a+lip,a,d,d+lip,Trim);
                        g.Quad(a+lip-Vector3.up*.085f,a+lip,d+lip,d+lip-Vector3.up*.085f,lining);
                    }
                }
            }
        }
    }
}
