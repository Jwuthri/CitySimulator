using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // The opening uses the survey's own triangles. All public positions are in
    // world space; the gate frame is used only for the ramp and haul corridor.
    internal sealed class ParcelExcavation
    {
        const float RampHalf=1.92f, RampRun=4.3f, Lip=.08f;
        const float Floor=SiteShift.PitFloor;
        internal readonly Vector3[] Ring;
        internal readonly Vector3Int[] Triangles;
        internal readonly Vector3 Gate,Inward,Center;
        internal readonly float Yaw,Width,Depth;
        readonly Vector3 right,fitCenter;
        readonly Quaternion fitRotation;
        readonly Vector2[] outline;
        static Vector2 XZ(Vector3 p)=>new(p.x,p.z);
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        internal static ParcelExcavation Create(CurveParcel parcel)=>new(parcel);

        ParcelExcavation(CurveParcel p){
            fitCenter=p.fit.Center;
            fitRotation=Quaternion.Euler(0,p.fit.yaw,0);
            Ring=new Vector3[p.ring.Length];
            for(int i=0;i<Ring.Length;i++)Ring[i]=p.Point(i);
            var tris=new List<Vector3Int>();
            void Triangle(int a,int b,int c){
                if(Vector3.Cross(Ring[b]-Ring[a],Ring[c]-Ring[a]).y<0)(b,c)=(c,b);
                if(Vector3.Cross(Ring[b]-Ring[a],Ring[c]-Ring[a]).sqrMagnitude>.000001f)
                    tris.Add(new Vector3Int(a,b,c));
            }
            if(p.free){
                foreach(var t in p.triangles)Triangle(t.x,t.y,t.z);
            }else{
                for(int i=0;i<p.Last;i++){
                    int n=Ring.Length;
                    Triangle(i,i+1,n-i-1);
                    Triangle(i+1,n-i-2,n-i-1);
                }
            }
            Triangles=tris.ToArray();

            // Project the fitted centre line onto the street frontage. This
            // keeps the approach aligned with the space available behind it.
            Vector3 forward=fitRotation*Vector3.forward, side=fitRotation*Vector3.right;
            Vector3 gate=Ring[0];
            float best=float.MaxValue;
            int front=p.free?1:p.Last;
            for(int i=0;i<front;i++){
                Vector3 a=Ring[i],b=Ring[i+1];
                float ax=Vector3.Dot(a-fitCenter,side),bx=Vector3.Dot(b-fitCenter,side);
                float t=Abs(bx-ax)<.0001f?.5f:Clamp01(-ax/(bx-ax));
                Vector3 q=Vector3.Lerp(a,b,t);
                float score=Abs(Vector3.Dot(q-fitCenter,side))*100+
                    Vector3.SqrMagnitude(q-p.Portal)*.001f;
                if(score<best){best=score;gate=q;}
            }
            Gate=gate;Inward=forward;right=side;Yaw=Atan2(forward.x,forward.z)*Rad2Deg;
            outline=new Vector2[Ring.Length];
            for(int i=0;i<Ring.Length;i++)outline[i]=Local(Ring[i]);

            // Intersect the center line with the survey, then find a symmetric
            // strip inside it. A margin keeps the vehicle clear of the shoring.
            float exit=float.MaxValue;
            for(int i=0;i<outline.Length;i++){
                var a=outline[i];var b=outline[(i+1)%outline.Length];
                if((a.x<=0&&b.x>0)||(b.x<=0&&a.x>0)){
                    float z=Lerp(a.y,b.y,-a.x/(b.x-a.x));
                    if(z>.35f)exit=Min(exit,z);
                }
            }
            if(exit==float.MaxValue)exit=p.fit.Depth;
            Depth=Max(1,Min(exit-.65f,p.fit.Depth+1));
            float half=p.fit.Width*.5f;
            for(int j=0;j<=24;j++){
                float z=Lerp(Min(1.2f,Depth*.25f),Max(1.2f,Depth-.25f),j/24f);
                float left=float.MinValue,rightEdge=float.MaxValue;
                for(int i=0;i<outline.Length;i++){
                    var a=outline[i];var b=outline[(i+1)%outline.Length];
                    if((a.y<=z&&b.y>z)||(b.y<=z&&a.y>z)){
                        float x=Lerp(a.x,b.x,(z-a.y)/(b.y-a.y));
                        if(x<=0)left=Max(left,x);else rightEdge=Min(rightEdge,x);
                    }
                }
                half=Min(half,Min(-left,rightEdge));
            }
            Width=Max(1,2*Max(0,half-.55f));
            Center=Gate+Inward*(Depth*.5f);
        }

        Vector2 Local(Vector3 p)=>new(Vector3.Dot(p-Gate,right),Vector3.Dot(p-Gate,Inward));
        Vector3 World(Vector2 p,float y)=>Gate+right*p.x+Inward*p.y+Vector3.up*y;
        Vector2 FitPoint(Vector2 p)=>Local(fitCenter+fitRotation*new Vector3(p.x,0,p.y));

        // Clip convex polygons against a half plane. The input survey is
        // triangulated, so concave boundaries and courts remain unfilled.
        static List<Vector2> Clip(List<Vector2> poly,Vector2 normal,float limit){
            var result=new List<Vector2>(poly.Count+1);
            if(poly.Count==0)return result;
            var a=poly[poly.Count-1];float da=Vector2.Dot(a,normal)-limit;
            foreach(var b in poly){
                float db=Vector2.Dot(b,normal)-limit;
                if((da<0&&db>0)||(da>0&&db<0))
                    result.Add(Vector2.LerpUnclamped(a,b,da/(da-db)));
                if(db<=0)result.Add(b);
                a=b;da=db;
            }
            return result;
        }
        static float Area(List<Vector2> poly){
            float a=0;
            for(int i=0;i<poly.Count;i++)a+=Cross(poly[i],poly[(i+1)%poly.Count]);
            return Abs(a)*.5f;
        }
        static void Split(List<List<Vector2>> parts,Vector2 n,float limit){
            for(int i=parts.Count-1;i>=0;i--){
                var p=parts[i];var a=Clip(p,n,limit);var b=Clip(p,-n,-limit);
                if(Area(a)>.00001f&&Area(b)>.00001f){parts[i]=a;parts.Add(b);}
            }
        }
        static Vector2 Mid(List<Vector2> p){
            Vector2 m=Vector2.zero;foreach(var q in p)m+=q;
            return m/p.Count;
        }
        static bool RampAt(Vector2 p)=>Abs(p.x)<=RampHalf+.0001f&&p.y<RampRun;
        static float Surface(Vector2 p,bool ramp)=>ramp?SiteShift.Ramp(p.y):Floor;

        // A trench is a strip around one structural wall. Subtracting strips
        // from each surface polygon produces real beds and banks, including
        // at corners where the strips overlap.
        readonly struct Strip {
            internal readonly Vector2 a,axis,side;
            internal readonly float len;
            const float Radius=.34f;
            internal Strip(Vector2 a,Vector2 b){
                this.a=a;len=Vector2.Distance(a,b);
                axis=len>.001f?(b-a)/len:Vector2.right;
                side=new Vector2(-axis.y,axis.x);
            }
            internal void Plane(int i,out Vector2 n,out float d){
                switch(i){
                    case 0:n=axis;d=Vector2.Dot(a,axis)+len+Radius;break;
                    case 1:n=-axis;d=Vector2.Dot(a,-axis)+Radius;break;
                    case 2:n=side;d=Vector2.Dot(a,side)+Radius;break;
                    default:n=-side;d=Vector2.Dot(a,-side)+Radius;break;
                }
            }
            internal bool Boundary(Vector2 p,Vector2 q){
                for(int i=0;i<4;i++){
                    Plane(i,out var n,out float d);
                    if(Abs(Vector2.Dot(p,n)-d)<.002f&&Abs(Vector2.Dot(q,n)-d)<.002f)return true;
                }
                return false;
            }
            internal bool Near(Vector2 p){
                for(int i=0;i<4;i++){
                    Plane(i,out var n,out float d);
                    if(Vector2.Dot(p,n)>d+.15f)return false;
                }
                return true;
            }
        }

        static readonly Color32 Soil=C(0x795039),Clay=C(0xad7850),Loam=C(0x654630),
            Gravel=C(0x8b8170),Timber=C(0x97663b),Rail=C(0x687d7b);
        void Face(Geo g,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,
            Color32 ca,Color32 cb,Color32 cc,Color32 cd){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0)g.Quad(d,c,b,a,cd,cc,cb,ca);
            else g.Quad(a,b,c,d,ca,cb,cc,cd);
        }
        void SurfaceFace(Geo g,List<Vector2> p,bool ramp,float bed,Color32 color){
            if(p.Count<3)return;
            Vector3 a=World(p[0],ramp?Surface(p[0],true):bed);
            for(int i=1;i+1<p.Count;i++){
                Vector3 b=World(p[i],ramp?Surface(p[i],true):bed);
                Vector3 c=World(p[i+1],ramp?Surface(p[i+1],true):bed);
                if(Vector3.Cross(b-a,c-a).y<0)g.Tri(a,c,b,color);
                else g.Tri(a,b,c,color);
            }
        }
        void CutSurface(Geo g,List<Vector2> p,List<Strip> strips,int progress){
            var outside=new List<List<Vector2>>{p};
            float bed=Floor-Lerp(.16f,.33f,InverseLerp(0,15,progress));
            foreach(var strip in strips){
                for(int j=outside.Count-1;j>=0;j--){
                    var poly=outside[j];var inside=poly;
                    for(int k=0;k<4&&inside.Count>=3;k++){
                        strip.Plane(k,out var n,out float d);inside=Clip(inside,n,d);
                    }
                    if(Area(inside)<.00001f)continue;
                    outside.RemoveAt(j);
                    var rest=poly;
                    for(int k=0;k<4&&rest.Count>=3;k++){
                        strip.Plane(k,out var n,out float d);
                        var part=Clip(rest,-n,-d);
                        if(Area(part)>.00001f)outside.Add(part);
                        rest=Clip(rest,n,d);
                    }
                    SurfaceFace(g,inside,false,bed,C(0x493326));
                    Vector2 mid=Mid(inside);
                    for(int k=0;k<inside.Count;k++){
                        var a=inside[k];var b=inside[(k+1)%inside.Count];
                        if((a-b).sqrMagnitude<.0001f||!strip.Boundary(a,b))continue;
                        Vector3 normal=right*(mid.x-(a.x+b.x)*.5f)+Inward*(mid.y-(a.y+b.y)*.5f);
                        Face(g,World(a,bed),World(b,bed),World(b,Floor),World(a,Floor),
                            normal,Loam,Loam,Clay,Clay);
                    }
                }
            }
            foreach(var poly in outside)SurfaceFace(g,poly,false,Floor,Loam);
        }

        internal void Draw(Geo g,BlockEnvelope block,Rect main,int progress){
            var oldOrigin=g.origin;var oldYaw=g.yaw;var oldScale=g.scale;
            g.origin=Vector3.zero;g.yaw=0;g.scale=Vector3.one;
            try{
                var strips=new List<Strip>();
                void Add(Vector2 a,Vector2 b){
                    a=FitPoint(a);b=FitPoint(b);
                    if((a-b).sqrMagnitude>1)strips.Add(new Strip(a,b));
                }
                if(block!=null){
                    foreach(var e in block.walls)Add(e.a,e.b);
                }else if(main.width>1&&main.height>1){
                    var a=new Vector2(main.xMin,main.yMin);
                    var b=new Vector2(main.xMax,main.yMin);
                    var c=new Vector2(main.xMax,main.yMax);
                    var d=new Vector2(main.xMin,main.yMax);
                    Add(a,b);Add(b,c);Add(c,d);Add(d,a);
                }
                foreach(var tri in Triangles){
                    var parts=new List<List<Vector2>>{
                        new(){outline[tri.x],outline[tri.y],outline[tri.z]}
                    };
                    Split(parts,Vector2.right,RampHalf);
                    Split(parts,Vector2.right,-RampHalf);
                    Split(parts,Vector2.up,0);
                    Split(parts,Vector2.up,RampRun);
                    Split(parts,Vector2.right,1.64f);
                    Split(parts,Vector2.right,-1.64f);
                    Split(parts,Vector2.up,Depth*.74f);
                    foreach(var part in parts){
                        var mid=Mid(part);
                        if(RampAt(mid)){
                            SurfaceFace(g,part,true,Floor,Clay);
                            for(int k=0;k<part.Count;k++){
                                var a=part[k];var b=part[(k+1)%part.Count];
                                if(Abs(Abs(a.x)-RampHalf)<.001f&&Abs(a.x-b.x)<.001f){
                                    Vector3 norm=right*(a.x>0?1:-1);
                                    Face(g,World(a,Floor),World(b,Floor),
                                        World(b,Surface(b,true)),World(a,Surface(a,true)),norm,
                                        Loam,Loam,Clay,Clay);
                                }
                            }
                        }else if(Abs(mid.x)<1.64f&&mid.y<Depth*.74f)
                            SurfaceFace(g,part,false,Floor,Soil);
                        else CutSurface(g,part,strips,progress);
                    }
                    if(!g.low){
                        // Loose aggregate collects on the exposed soil, not
                        // on the haul ramp or across open footing trenches.
                        var a=outline[tri.x];var b=outline[tri.y];var c=outline[tri.z];
                        int count=Min(80,CeilToInt(Abs(Cross(b-a,c-a))*.075f));
                        uint state=unchecked((uint)(tri.x*73856093 ^ tri.y*19349663 ^ tri.z*83492791))+1u;
                        float RandomUnit(){
                            state=unchecked(state*1664525u+1013904223u);
                            return (state>>8)*(1f/16777216f);
                        }
                        for(int j=0;j<count;j++){
                            float u=Sqrt(RandomUnit()),v=RandomUnit();
                            var p=a*(1-u)+b*(u*(1-v))+c*(u*v);
                            if(RampAt(p)||Abs(p.x)<1.8f&&p.y<Depth*.74f)continue;
                            bool trench=false;
                            foreach(var strip in strips)if(strip.Near(p)){trench=true;break;}
                            if(trench)continue;
                            float size=.022f+RandomUnit()*.038f;
                            g.Blob(World(p,Floor+.006f),new Vector3(size*1.6f,size*.65f,size),
                                j%3==0?Gravel:j%3==1?Clay:Soil,state);
                        }
                    }
                }
                Walls(g);
            }finally{g.origin=oldOrigin;g.yaw=oldYaw;g.scale=oldScale;}
        }

        void Walls(Geo g){
            float signed=0;
            for(int i=0;i<outline.Length;i++)signed+=Cross(outline[i],outline[(i+1)%outline.Length]);
            float sign=signed>0?1:-1;
            for(int i=0;i<outline.Length;i++){
                var a=outline[i];var b=outline[(i+1)%outline.Length];
                var delta=b-a;float len=delta.magnitude;if(len<.01f)continue;
                var inward=new Vector2(-delta.y,delta.x).normalized*sign;
                Vector3 normal=right*inward.x+Inward*inward.y;
                // Split the edge wherever the ramp or gate crosses it.
                var stops=new List<float>{0,1};
                void Stop(float u,float v,float line){
                    if(Abs(v-u)<.00001f)return;
                    float t=(line-u)/(v-u);
                    if(t>.0001f&&t<.9999f)stops.Add(t);
                }
                Stop(a.x,b.x,-RampHalf);Stop(a.x,b.x,RampHalf);
                Stop(a.x,b.x,-2.15f);Stop(a.x,b.x,2.15f);
                Stop(a.y,b.y,0);Stop(a.y,b.y,RampRun);Stop(a.y,b.y,2.4f);
                stops.Sort();
                for(int j=0;j+1<stops.Count;j++){
                    var u=Vector2.Lerp(a,b,stops[j]);var v=Vector2.Lerp(a,b,stops[j+1]);
                    if((u-v).sqrMagnitude<.00001f)continue;
                    var mid=(u+v)*.5f;
                    bool ramp=RampAt(mid);
                    float uy=Surface(u,ramp),vy=Surface(v,ramp);
                    float top= Lip;
                    for(int band=0;band<3;band++){
                        float f0=band==0?0:band==1?.18f:.68f;
                        float f1=band==0?.18f:band==1?.68f:1;
                        var c0=band==0?Loam:band==1?Clay:Soil;
                        var c1=band==0?Clay:band==1?Soil:Loam;
                        Face(g,World(u,Lerp(top,uy,f0)),World(v,Lerp(top,vy,f0)),
                            World(v,Lerp(top,vy,f1)),World(u,Lerp(top,uy,f1)),normal,c0,c0,c1,c1);
                    }
                    bool gate=Abs(mid.x)<2.15f&&mid.y<2.4f;
                    if(gate)continue;
                    var wu=World(u+inward*.13f,0);
                    var wv=World(v+inward*.13f,0);
                    float angle=Atan2(wv.x-wu.x,wv.z-wu.z)*Rad2Deg;
                    var center=(wu+wv)*.5f;
                    float length=Vector3.Distance(wu,wv);
                    // Segmented site hoarding follows the actual boundary.
                    g.Box(center+Vector3.up*.72f,new Vector3(.105f,1.32f,length),Rail,angle);
                    if(!g.low){
                        int count=CeilToInt(length/2.25f);
                        for(int k=0;k<=count;k++){
                            var post=Vector3.Lerp(wu,wv,k/(float)count);
                            g.Box(post+Vector3.up*.73f,new Vector3(.13f,1.46f,.13f),Timber,angle);
                        }
                    }
                }
                // Timber shoring sits inside the cut, leaving the ramp clear.
                if(g.low)continue;
                int bays=Max(1,CeilToInt(len/2.3f));
                for(int j=0;j<bays;j++){
                    var u=Vector2.Lerp(a,b,(j+.15f)/bays)+inward*.12f;
                    var v=Vector2.Lerp(a,b,(j+.85f)/bays)+inward*.12f;
                    var m=(u+v)*.5f;
                    if(RampAt(m)||Abs(m.x)<2.3f&&m.y<2.4f)continue;
                    var w=World(u,0);var e=World(v,0);
                    g.Box(w+Vector3.up*(-.43f),new Vector3(.14f,1.03f,.14f),Timber);
                    g.Beam(w+Vector3.up*(-.59f),e+Vector3.up*(-.59f),.14f,Timber);
                }
            }
        }
    }
}
