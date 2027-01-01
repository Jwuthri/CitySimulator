using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Import-time subdivision, seam-aware fairing and expression targets. All
// variants of a face use the same silhouette and share a single skin draw.
static class ResidentPortrait
{
    internal static void Build(Mesh mesh,int model,Vector4 reference){
        Vector3 origin=reference;
        var fit=Haven.ResidentEyes.Fit(model);
        float eye=origin.y+fit.z*.001f;
        var p=new List<Vector3>(mesh.vertices);
        var n=new List<Vector3>(mesh.normals);
        var uv=new List<Vector2>(mesh.uv);
        var joints=new List<Vector4>();mesh.GetUVs(1,joints);
        var src=mesh.triangles;
        var faces=new List<int>(src.Length+8000);
        var edges=new Dictionary<(int,int),int>();
        bool Head(Vector3 v)=>Abs(v.y-eye)<.100f&&Abs(v.x-origin.x)<.117f&&
            (v.z>origin.z-.131f||model==77&&v.y<eye+.008f&&v.z>origin.z-.216f);
        // Keep a single subdivision decision at UV seams. Midpoints on
        // articulated limbs interpolate the original rig's two influences.
        float Detail(Vector3 v){
            if(model==52&&v.x>.236f&&v.y<.74f)return 0;
            float shoe=.38f*Clamp01((v.y-.012f)/.024f)*Clamp01((.15f-v.y)/.06f);
            float outside=Clamp01((Abs(v.x)-.145f)/.052f);
            float cuff=.48f*Clamp01((.158f-Abs(v.y-origin.y*.535f))/.07f);
            float shoulder=.21f*Clamp01((.095f-Abs(v.y-origin.y*.87f))/.068f);
            return Max(shoe,outside*Max(cuff,shoulder));
        }
        // Subdivide the visible hairline too, without smoothing a helmet or hat.
        int style=Haven.Complexion.Hair(model);
        float Scalp(Vector3 v){
            if(style==0)return 0;
            var q=v-origin;
            float d=v.y-eye;
            return .49f*SmoothStep(0,1,InverseLerp(.049f,.09f,d))*
                Clamp01((.168f-Abs(q.x))/.035f)*Clamp01((q.z+.27f)/.037f);
        }
        var refined=new bool[p.Count];
        for(int i=0;i<p.Count;i++)refined[i]=Head(p[i])||Detail(p[i])>.045f||Scalp(p[i])>0;
        int Mid(int a,int b){
            if(!refined[a]||!refined[b])return -1;
            if(a>b)(a,b)=(b,a);
            if(edges.TryGetValue((a,b),out int id))return id;
            id=p.Count;edges.Add((a,b),id);
            p.Add((p[a]+p[b])*.5f);
            n.Add((n[a]+n[b]).normalized);
            uv.Add((uv[a]+uv[b])*.5f);
            var wa=joints[a];var wb=joints[b];
            if(wa.x==wb.x&&wa.y==wb.y)joints.Add((wa+wb)*.5f);
            else if(wa.z==0&&wb.z==0)joints.Add(new Vector4(wa.x,wb.x,.5f,0));
            else if(wa.z==0&&wa.x==wb.y)joints.Add(new Vector4(wb.x,wb.y,.5f+.5f*wb.z,0));
            else if(wb.z==0&&wb.x==wa.y)joints.Add(new Vector4(wa.x,wa.y,.5f+.5f*wa.z,0));
            else if(wa.x==wb.x){
                var dominant=wa.z>wb.z?wa:wb;
                dominant.z=(wa.z+wb.z)*.5f;
                joints.Add(dominant);
            }
            else joints.Add(wa);
            return id;
        }
        void Tri(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
        for(int j=0;j<src.Length;j+=3){
            int a=src[j],b=src[j+1],c=src[j+2];
            int d=Mid(a,b),e=Mid(b,c),f=Mid(c,a);
            if(d>=0&&e>=0&&f>=0){Tri(a,d,f);Tri(d,b,e);Tri(f,e,c);Tri(d,e,f);}
            else if(d>=0){Tri(a,d,c);Tri(d,b,c);}
            else if(e>=0){Tri(b,e,a);Tri(e,c,a);}
            else if(f>=0){Tri(c,f,b);Tri(f,a,b);}
            else Tri(a,b,c);
        }
        // Weld positions only, keeping UV islands and their individual tangents.
        var weld=new Dictionary<Vector3,int>();
        var group=new int[p.Count];
        var amount=new float[p.Count];
        var sum=new Vector3[p.Count];var degree=new int[p.Count];
        for(int i=0;i<p.Count;i++){
            if(!weld.TryGetValue(p[i],out var g))weld[p[i]]=g=i;
            group[i]=g;
            if(!Head(p[i])){amount[i]=Max(Detail(p[i]),Scalp(p[i]));continue;}
            var v=p[i];
            float weight=Clamp01((.10f-Abs(v.y-eye))/.025f)*Clamp01((v.z-origin.z+.131f)/.044f);
            if(model==77){
                // The helmet brim and the ear shell occupy different depth
                // ranges. Taper into the collar and leave the brim intact.
                float blend=SmoothStep(0,1,InverseLerp(eye-.101f,eye-.071f,v.y))*
                    SmoothStep(0,1,InverseLerp(eye+.008f,eye-.011f,v.y));
                // Roll the hard edge over the jaw instead of creating a
                // flat cut. The ear shell has a small rise behind the temple.
                float cap=.063f+.017f*SmoothStep(0,1,InverseLerp(eye-.087f,eye-.026f,v.y));
                float side=v.x-origin.x;
                float ear=(v.z-origin.z+.124f)/.022f,tip=(v.y-eye+.024f)/.029f;
                float edge=cap-.003f*Exp(-ear*ear-tip*tip);
                float curved=Min(Abs(side),edge-.012f)+.012f*(1-Exp(-Max(0,Abs(side)-edge+.012f)/.012f));
                v.x=Lerp(v.x,origin.x+Sign(side)*curved,blend);
                p[i]=v;
                weight=Max(weight,blend);
            }
            amount[i]=Max(weight,Scalp(v));
        }
        for(int pass=0;pass<6;pass++){
            // Restore a shallow eyelid rim, cheekbones and lip volume after
            // fairing. Use the fitted pupils and lip line rather than head
            // bounds (which include hats). Recompute normals in the last pass.
            if(pass==5){
                float Bell(float x,float y)=>Exp(-x*x-y*y);
                float lip=Haven.Complexion.Mouth(model);
                for(int i=0;i<p.Count;i++){
                    if(!Head(p[i]))continue;
                    var q=(p[i]-origin)*1000;
                    float x=Abs(q.x-(fit.x+fit.y)*.5f),y=q.y-fit.z;
                    float front=SmoothStep(0,1,InverseLerp(-72,-32,q.z))*Clamp01((73-x)/15);
                    if(front<=0)continue;
                    float u=(x-(fit.x-fit.y)*.5f)/Max(fit.w,1);
                    float depth=1.85f*Bell((x-39)/20,(y+23)/15);
                    if(fit.w>0){
                        depth+=1.2f*Bell(u,(y-11)/6)-1.1f*Bell(u*.83f,y/6);
                        depth+=1.32f*Bell(u,(y-4+3*u*u)/3);
                    }
                    depth+=1.25f*Bell(x/18,(y+lip+4)/4)+.8f*Bell((x-5)/12,(y+lip-4)/3);
                    p[i]+=Vector3.forward*(.001f*front*depth*amount[i]);
                }
            }
            System.Array.Clear(sum,0,sum.Length);
            if(pass==0)System.Array.Clear(degree,0,degree.Length);
            for(int j=0;j<faces.Count;j+=3){
                int a=faces[j],b=faces[j+1],c=faces[j+2];
                if(amount[a]+amount[b]+amount[c]==0)continue;
                if(pass==5){
                    Vector3 norm=Vector3.Cross(p[b]-p[a],p[c]-p[a]);
                    sum[group[a]]+=norm;sum[group[b]]+=norm;sum[group[c]]+=norm;
                }else{
                    sum[group[a]]+=p[b]+p[c];sum[group[b]]+=p[c]+p[a];sum[group[c]]+=p[a]+p[b];
                    if(pass==0){degree[group[a]]+=2;degree[group[b]]+=2;degree[group[c]]+=2;}
                }
            }
            for(int i=0;i<p.Count;i++){
                int g=group[i];
                if(amount[i]<=0||degree[g]==0)continue;
                if(pass==5){
                    var smooth=sum[g].normalized;
                    if(Vector3.Dot(smooth,n[i])<0)smooth=-smooth;
                    if(smooth.sqrMagnitude>.5f)n[i]=Vector3.Lerp(n[i],smooth,amount[i]*.96f).normalized;
                    continue;
                }
                // Flatten tiny spikes around sockets without dragging the
                // features sideways or collapsing the bridge of the nose.
                var delta=sum[g]/degree[g]-p[i];
                delta.x*=.38f;delta.y*=.38f;
                p[i]+=delta*amount[i]*(model==77?.79f:.59f);
            }
        }
        // Add tapered locks at the outer silhouette. Follow the surface
        // tangent and copy the root's UV and joint. Opaque ribbons are
        // batched into the close head, with no sorted alpha or extra pass.
        if(style!=0){
            int count=p.Count,locks=0;
            var random=new System.Random(107*model);
            float U()=>(float)random.NextDouble();
            var cells=new HashSet<Vector3Int>();
            // Pick across the entire surface, independent of triangle strips.
            int[] order=new int[count];
            for(int k=0;k<count;k++){
                int j=random.Next(k+1);order[k]=order[j];order[j]=k;
            }
            for(int k=0;k<count&&locks<(style==2?162:114);k++){
                int i=order[k];
                var v=p[i]-origin;
                float y=p[i].y-eye;
                if(Abs(v.x)>.16f||v.z<-.247f||y>.169f)continue;
                bool crown=y>.084f&&n[i].y>.21f;
                bool side=style==2&&y>-.139f&&y<.082f&&Abs(v.x)>.082f&&
                    n[i].x*Sign(v.x)>.48f&&v.z<-.041f&&joints[i].x<=4;
                if(!crown&&!side)continue;
                if(!cells.Add(Vector3Int.FloorToInt(v*85)))continue;
                Vector3 along=side?new Vector3(.12f*Sin(v.y*65),-1,.17f):
                    new Vector3(style==2?Sign(v.x):-.65f,-.32f,-.49f);
                var axis=Vector3.ProjectOnPlane(along,n[i]).normalized;
                if(axis.sqrMagnitude<.9f)continue;
                var transverse=Vector3.Cross(axis,n[i]);
                float length=(side?.041f:.019f)*(.72f+U()*.61f);
                float spread=.00047f+U()*.00095f,rise=.0011f+.0019f*U();
                float bend=length*(U()-.5f)*.42f;
                int start=p.Count;
                void Tip(float t,float w,float h){
                    p.Add(p[i]+length*t*axis+transverse*(spread*w+bend*t*t)+n[i]*h);
                    n.Add((n[i]+transverse*(w*.32f)+axis*(t*.25f)).normalized);uv.Add(uv[i]);joints.Add(joints[i]);
                }
                Tip(0,-1,-.001f);Tip(0,1,-.001f);
                Tip(.45f,-.62f,rise);Tip(.45f,.62f,rise);
                Tip(1,U()*2-1,rise*.51f);
                Tri(start,start+1,start+2);Tri(start+1,start+3,start+2);
                Tri(start+2,start+3,start+4);locks++;
            }
        }
        if(p.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetUVs(1,joints);
        mesh.SetTriangles(faces,0,false);mesh.RecalculateTangents();
    }

    // Store local deltas for the eyelids, lip corners, speech and brow in
    // the spare UV stream. No per-character CPU mesh copies or animators.
    internal static void Expressions(Mesh mesh,int model,Vector4 reference){
        Vector3 origin=reference;
        var fit=Haven.ResidentEyes.Fit(model);
        var p=mesh.vertices;
        var joints=new List<Vector4>();mesh.GetUVs(1,joints);
        var targets=new List<Vector4>(p.Length);
        for(int i=0;i<p.Length;i++){
            var q=(p[i]-origin)*1000;
            float y=q.y-fit.z;
            if(joints[i].w!=0||y< -118||y>55||Abs(q.x)>92||q.z< -115){targets.Add(default);continue;}
            float x=Min(Abs(q.x-fit.x),Abs(q.x-fit.y));
            float center=Abs(q.x-(fit.x+fit.y)*.5f);
            float lip=y+Haven.Complexion.Mouth(model);
            float G(float u)=>Exp(-u*u);
            float front=SmoothStep(0,1,InverseLerp(-104,-43,q.z));
            targets.Add(new Vector4(fit.w>0?-3*G(x/14)*G((y-4)/8):0,
                3.1f*G((center-24)/12)*G(lip/14),
                -4*G(center/23)*G((lip+8)/12),
                1.5f*G(x/18)*G((y-16)/10))*(front*.001f));
        }
        mesh.SetUVs(2,targets);
    }
}
