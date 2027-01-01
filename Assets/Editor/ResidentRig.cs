using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Bind in model space (Y up, +Z forward). The texture stores world pose *
// inverse bind, three affine rows per joint. Both mesh LODs share one clip.
internal sealed class ResidentRig
{
    const int Frames=48, Bones=21;
    // Pelvis, spine, chest, neck, head, then per side:
    // clavicle, upper arm, forearm, hand, thigh, calf, foot, toe.
    readonly Vector3[] joint=new Vector3[Bones];
    readonly Matrix4x4[] skin=new Matrix4x4[Bones];
    // Sole samples in ankle space. Only needed while baking the clip.
    readonly List<Vector3>[] soles={new(),new()};
    readonly int style;
    readonly float h;
    static readonly float[] step={1,.94f,.91f,1.04f,1.022f,.945f,.782f,.837f};
    static readonly float[] ankleWidth={.067f,.07f,.08f,.055f,.10f,.033f,.082f,.067f};
    static readonly float[] armWidth={.14f,.14f,.13f,.133f,.174f,.117f,.132f,.15f};
    static readonly float[] hipDepth={-.018f,-.022f,-.018f,-.024f,-.022f,-.017f,-.008f,-.023f};
    static readonly Vector3[] grips={
        new(.14f,.477f,.005f),new(.139f,.476f,0),new(.135f,.47f,0),new(-.135f,.47f,.01f),
        new(.175f,.49f,0),new(-.06f,.55f,.115f),new(.119f,.557f,.046f),new(-.133f,.471f,0)
    };
    readonly int scan;
    bool Pocket(int side)=>scan switch{
        // Joined or folded arms follow the rib cage. Driving these vertices
        // as free wrists can pull a scan apart across a jacket or a handbag.
        38 or 43 or 44 or 45 or 46 or 48 or 53 or 60 or 62 or 65 or 76 or 80=>true,
        40 or 41 or 81=>side>0,
        39 or 59=>side<0,
        52=>side<0,
        _=>style==6 || side<0&&(style==1 || style==5) || side>0&&style==3};
    int Side(Vector3 p){
        // The walking woman's leading foot crosses the model centreline.
        if(style==5 && p.y<.47f)
            return p.x< Lerp(.009f+p.z,.0f,InverseLerp(.285f,.44f,p.y))?-1:1;
        return p.x < (style==1?.023f:style==2?.018f:0)?-1:1;
    }
    // Measure in the neutral scan before adding headwear or animating.
    // Column 63 stores hand XYZ. Its unused alpha stores the face fit.
    internal readonly Vector4 faceFit;
    public ResidentRig(int index,Vector3[] points,float height,int source){
        scan=source;
        Vector3 tip=new Vector3(0,0,-1);
        foreach(var pt in points)
            if(pt.y>.86f*height&&pt.y<.936f*height&&Abs(pt.x)<.052f&&pt.z>tip.z)tip=pt;
        faceFit=new Vector4(tip.x,tip.y,tip.z,Clamp(height/1.76f,.88f,1.07f));
        style=index-8;h=height;
        var hip=new Vector3(0,.516f,hipDepth[style]);
        joint[0]=hip; joint[1]=hip+Vector3.up*.095f;
        joint[2]=new Vector3(0,.724f,hip.z);joint[3]=new Vector3(0,.836f,0);joint[4]=new Vector3(0,.881f,0);
        for(int side=-1;side<=1;side+=2){
            int b=side<0?5:13;
            float x=side*armWidth[style];
            joint[b]=new Vector3(.042f*side,.81f,0);
            joint[b+1]=new Vector3(x*.79f,.806f,-.006f);
            joint[b+2]=new Vector3(x,.626f,-.011f);
            joint[b+3]=new Vector3(x,.506f,.025f);
            joint[b+4]=hip+Vector3.right*(side*.055f);
            // Fit each leg to its source stance, including bent knees.
            Vector3 Slice(float y,float width){
                Vector3 sum=default;int n=0;
                foreach(var v in points){
                    var p=v/h;
                    if(Abs(p.y-y)<.015f && Side(p)==side && Abs(p.x)<.146f){sum+=p;n++;}
                }
                var a=n>0?sum/n:new Vector3(width*side,y,hip.z);
                a.y=y;return a;
            }
            joint[b+5]=Slice(.274f,.065f);
            joint[b+6]=Slice(.063f,ankleWidth[style]);
            joint[b+7]=joint[b+6]+new Vector3(0,-.038f,.078f);
        }
        for(int i=0;i<Bones;i++)joint[i]*=h;
        foreach(var p in points){
            if(p.y>.045f*h || scan==52&&p.x>.137f*h || Umbrella(p/h))continue;
            bool left=Side(p/h)<0;
            soles[left?0:1].Add(p-joint[left?11:19]);
        }
    }
    // Two adjacent joints per vertex. Smooth envelopes at cloth seams.
    float SleeveEdge(Vector3 p){
        float edge=style==4?.135f:style==5?.094f:style==7?.122f:
            style==1?.105f:style==2?.111f:style==3?.108f:.113f;
        // Sleeves turn inwards from the elbows to the shoulders.
        edge=Lerp(edge,style==4?.09f:.084f,InverseLerp(.525f,.716f,p.y));
        if(scan>=37){
            // Separate the hanging sleeve from the hip, apron or coat. Keep
            // the scanner and the bag on the original side of asymmetric poses.
            float wrist=scan switch{
                37=>.117f, 39=>.115f, 42=>.098f, 49 or 67=>.119f, 58=>.123f, 59=>.115f,
                51 or 83=>.135f, 79=>.13f, 81=>.14f, 82=>.106f,
                55=>.137f, 69 or 72 or 73=>.134f,70 or 71=>.1215f,74=>.131f,75=>.141f,
                _=>style==4?.129f:.11f};
            float pit=scan switch{39=>.088f,59=>.083f,81=>.103f,58=>.084f,_=>.093f};
            edge=Lerp(wrist,pit,InverseLerp(.525f,scan==81||scan==67?.635f:scan==49?.714f:scan==58?.65f:.666f,p.y));
        }
        if(scan==57){
            // Measured gap between the loose black T-shirt and each arm.
            // The neutral torso on this scan extends beyond the generic
            // cut at the waist and was being extended with an arm lining.
            edge=Lerp(.131f,.102f,InverseLerp(.535f,.663f,p.y));
        }
        if(scan==39){
            // The visible hand lies against the front of the cardigan.
            float wrist=.116f-.026f*SmoothStep(0,1,InverseLerp(.014f,.062f,p.z));
            edge=Lerp(wrist,edge,InverseLerp(.46f,.623f,p.y));
        }
        return edge;
    }
    float WristFloor=>scan switch{
        39=>.403f, 59 or 67 or 51=>.362f,69=>.364f,75=>.336f, _=>scan>=37?.39f:.398f};
    // Scan 74 has a closed umbrella in the negative-X hand. It occupies
    // its own thin column outside both footwear and the coat's side seam.
    bool Umbrella(Vector3 p)=>scan==74 && p.y<.485f&&
        (p.y<.331f?p.x<-.119f:p.x<-.126f&&p.z>.021f);
    int Region(Vector3 p){
        int side=Side(p);
        if(scan==52 && p.x>.137f && p.y<.422f)return 2;
        if(Umbrella(p))return -2;
        if(style==5 && p.x>.078f && p.y>.255f && p.y<.449f)return 2;
        if(p.y>WristFloor && p.y<.85f && Abs(p.x)>SleeveEdge(p) && !Pocket(side))return 2*side;
        return side;
    }

    // Smooth the arm assignment along the surface, not across the air gap
    // between sleeve and coat. UV islands at the same position share a vote.
    float[] SleeveField(List<Vector3> points,int[] triangles){
        var ids=new Dictionary<Vector3,int>();
        var id=new int[points.Count];
        var confidence=new float[id.Length];
        var next=new float[id.Length];
        var count=new int[id.Length];
        var pinned=new bool[id.Length];
        for(int i=0;i<id.Length;i++){
            var v=points[i];
            if(!ids.TryGetValue(v,out int a))ids.Add(v,a=i);
            id[i]=a;
            if(i!=a)continue;
            var p=v/h;
            float offset=Abs(p.x)-SleeveEdge(p);
            if(scan==57&&p.y>.4f&&p.y<.66f)offset*=2;
            float floor=WristFloor;
            bool fixedPoint=p.y<floor-.012f||p.y>.735f||Pocket(Side(p))||
                scan==52&&p.y<.495f||scan==74&&p.y<.48f;
            confidence[i]=fixedPoint?(Abs(Region(p))==2?1:-1):Clamp(Min(offset,p.y-floor+.004f)/.024f,-1,1);
            pinned[i]=fixedPoint||Abs(confidence[i])>=.995f;
        }
        for(int pass=0;pass<6;pass++){
            System.Array.Clear(next,0,next.Length);
            for(int j=0;j<triangles.Length;j+=3){
                int a=id[triangles[j]],b=id[triangles[j+1]],c=id[triangles[j+2]];
                next[a]+=confidence[b]+confidence[c];next[b]+=confidence[a]+confidence[c];next[c]+=confidence[b]+confidence[a];
                if(pass==0){count[a]+=2;count[b]+=2;count[c]+=2;}
            }
            for(int i=0;i<count.Length;i++)if(count[i]>0&&!pinned[i])
                confidence[i]=Lerp(confidence[i],next[i]/count[i],.72f);
        }
        for(int i=0;i<id.Length;i++)confidence[i]=confidence[id[i]];
        return confidence;
    }
    Vector4 Weights(Vector3 p,int region){
        p/=h;
        int side=region<0?-1:1,b=side<0?5:13;
        float y=p.y,x=Abs(p.x);
        Vector4 Blend(int lo,int hi,float mid,float width){
            float w=SmoothStep(0,1,InverseLerp(mid-width,mid+width,y));
            if(w==1)return new Vector4(hi,hi,0,0);
            return new Vector4(lo,w==0?lo:hi,w,0);
        }
        if(scan==52 && region==2 && y<.57f)return Blend(16,15,.53f,.032f);
        // Use the triangle's side of the split here. Testing the position
        // again would attach both copies of the raincoat seam to the hand.
        if(scan==74 && region==-2&&y<.53f)return Blend(8,7,.522f,.024f);
        if(style==5 && region==2 && y<.45f)return new Vector4(16,16,0,0);
        if(scan>=37&&y>.58f&&y<.84f&&!Pocket(side)){
            // Do not assign the same triangle to the moving elbow and the
            // stationary torso. Rejoin the two shells at the shoulder.
            // Stop the cut where the sleeve and torso become one surface.
            // Above the armpit both sides must get identical weights, even
            // on duplicate vertices across texture islands.
            float join=scan switch{49=>.685f,58=>.665f,67=>.672f,37=>.675f,_=>.716f};
            float w=SmoothStep(0,1,InverseLerp(.64f,join,y));
            float shoulder=SmoothStep(0,1,InverseLerp(.074f,.121f,x));
            if(y>=join){
                float clavicle=SmoothStep(0,1,InverseLerp(.77f,.84f,y));
                return new Vector4(2,b+1,shoulder*(1-clavicle),0);
            }
            if(Abs(region)!=2)return new Vector4(2,b+1,shoulder*w,0);
            if(y>.64f)return new Vector4(2,b+1,Lerp(1,shoulder,w),0);
            return Blend(b+2,b+1,.6125f,.0275f);
        }
        if(y>.62f && y<.836f && !Pocket(side)){
            // A continuous shoulder envelope over the unsplit upper sleeve.
            float armpit=Lerp(style==4?.127f:.098f,.074f,InverseLerp(.626f,.754f,y));
            float sleeve=SmoothStep(0,1,InverseLerp(armpit-.014f,armpit+.024f,x));
            if(y>.74f && sleeve>.95f)return Blend(b+1,b,.772f,.046f);
            return new Vector4(2,b+1,sleeve,0);
        }
        if(Abs(region)==2){
            if(y<.56f)return Blend(b+3,b+2,.503f,.038f);
            if(y<.716f)return Blend(b+2,b+1,.63f,.059f);
            if(y<.81f)return Blend(b+1,b,.759f,.05f);
            return Blend(b,2,.83f,.021f);
        }
        // Joined garment panels span two thighs. A hard left/right cut
        // here opens a skirt down the centre and lifts half of a coat.
        // Taper back to a single leg on the inside of each lower hem.
        float hem=scan switch{
            39=>.236f,55=>.12f,60=>.201f,70=>.243f,71=>.303f,72=>.234f,
            74=>.338f,75=>.278f,76=>.086f,_=>1f};
        if(y>=hem&&y<.49f){
            float span=SmoothStep(0,1,InverseLerp(hem,hem+.032f,y));
            if(x<.025f||x>.108f||Abs(p.z)>.064f)span=1;
            if(y>.401f){
                float pull=SmoothStep(0,1,InverseLerp(.401f,.49f,y));
                return new Vector4(p.x<0?9:17,0,Max(pull,1-SmoothStep(0,1,x/.10f)),0);
            }
            float across=SmoothStep(0,1,InverseLerp(-.154f,.154f,p.x));
            return new Vector4(9,17,Lerp(p.x<0?0:1,across,span),0);
        }
        // Keep the shoe rigid across the instep. Blend through the ball
        // of the foot across the entire shoe, including its upper.
        if(y<.17f){
            float forward=(p.z*h-joint[b+6].z)/h;
            if(y<.058f && forward>.059f){
                float toe=SmoothStep(0,1,InverseLerp(.059f,.096f,forward));
                return new Vector4(b+6,b+7,toe,0);
            }
            return Blend(b+6,b+5,.079f,.023f);
        }
        if(y<.376f){
            // Ease the calf into the thigh underneath a knee-length coat.
            // Otherwise the very first row of hem vertices jumps at the knee.
            if(hem>.22f&&hem<.30f)return Blend(b+5,b+4,hem-.031f,.031f);
            return Blend(b+5,b+4,.274f,.057f);
        }
        if(y<.55f){
            var w=Blend(b+4,0,.477f,.071f);
            // Prevent a welded trouser crotch from stretching between thighs.
            if(w.x!=0 && y>.385f && style!=5){
                w.y=0;w.z=Max(w.z,1-SmoothStep(0,1,Abs(p.x)/.036f));
            }
            return w;
        }
        if(y<.66f)return Blend(0,1,.603f,.053f);
        if(y<.78f)return Blend(1,2,.714f,.055f);
        if(y<.853f)return Blend(2,3,.825f,.027f);
        return Blend(3,4,.876f,.023f);
    }
    public void Bind(Mesh mesh){
        // Some sleeves touch trousers in the scan. Split the welded
        // seam so a fingertip cannot pull a strip of cloth off the hip.
        var v=new List<Vector3>(mesh.vertices);
        var n=new List<Vector3>(mesh.normals);
        var uv=new List<Vector2>(mesh.uv);
        var tan=new List<Vector4>(mesh.tangents);
        var tri=mesh.triangles;
        var weights=new List<Vector4>(v.Count);
        var split=new Dictionary<(int,int),int>();
        var sleeves=scan>=37?SleeveField(v,tri):null;
        foreach(var p in v)weights.Add(Weights(p,Region(p/h)));
        for(int j=0;j<tri.Length;j+=3){
            var center=(v[tri[j]]+v[tri[j+1]]+v[tri[j+2]])/(3*h);
            float seam=scan>=37?.76f:.62f;
            if(center.y>seam || scan<37&&(style==4||style==7))continue;
            int region=Region(center);
            if(sleeves!=null&&center.y>.347f&&center.y<.736f&&!Pocket(Side(center))&&
               !(scan==52&&center.y<.495f)&&!(scan==74&&center.y<.48f)){
                float vote=sleeves[tri[j]]+sleeves[tri[j+1]]+sleeves[tri[j+2]];
                region=Side(center)*(vote>0?2:1);
            }
            for(int k=0;k<3;k++){
                int old=tri[j+k];
                var p=v[old];
                if(p.y>seam*h || Region(p/h)==region)continue;
                if(!split.TryGetValue((old,region),out int index)){
                    index=v.Count;split[(old,region)]=index;
                    v.Add(p);n.Add(n[old]);uv.Add(uv[old]);tan.Add(tan[old]);
                    weights.Add(Weights(p,region));
                }
                tri[j+k]=index;
            }
        }
        // Pair edges after skinning assignments. UV islands often have
        // duplicate vertices. A shared position alone cannot distinguish
        // the two sides of a split when the arm swings away from the body.
        var ids=new Dictionary<(Vector3,Vector4),int>();
        var vertex=new int[v.Count];
        for(int k=0;k<v.Count;k++){
            var key=(v[k],weights[k]);
            if(!ids.TryGetValue(key,out int id))ids[key]=id=k;
            vertex[k]=id;
        }
        var open=new Dictionary<(int,int),(int,int)>();
        for(int j=0;j<tri.Length;j+=3)for(int k=0;k<3;k++){
            int a=tri[j+k],b=tri[j+(k+1)%3];
            if(!open.Remove((vertex[b],vertex[a])))open[(vertex[a],vertex[b])]=(a,b);
        }
        var faces=new List<int>(tri);
        if(scan>=37){
            // A seam can form one closed loop through the shoulder, down
            // the chest and back up the sleeve. Close the two surfaces
            // independently so a rotating forearm never pulls the torso.
            float Arm(Vector4 w){
                float Part(float bone)=>bone>=6&&bone<=8||bone>=14&&bone<=16?1:0;
                return Lerp(Part(w.x),Part(w.y),w.z);
            }
            // Round the cut before sealing each side. Match duplicate
            // vertices along the same seam, keeping the forearm independent.
            var sum=new Vector3[v.Count];var degree=new int[v.Count];
            for(int pass=0;pass<3;pass++){
                System.Array.Clear(sum,0,sum.Length);
                foreach(var (a,b) in open.Values){
                    sum[vertex[a]]+=v[b];sum[vertex[b]]+=v[a];
                    if(pass==0){degree[vertex[a]]++;degree[vertex[b]]++;}
                }
                for(int k=0;k<v.Count;k++){
                    int q=vertex[k];
                    if(degree[q]!=2||Abs(v[k].x)<.058f*h||v[k].y<.402f*h||v[k].y>.714f*h)continue;
                    if(scan==52&&v[k].y<h*.52f)continue;
                    v[k]+=Vector3.ClampMagnitude((sum[q]*.5f-v[k])*.54f,.005f);
                }
            }
            foreach(var (a,b) in open.Values){
                var mid=(v[a]+v[b])/(2*h);
                if(mid.y<.355f||mid.y>.78f||Abs(mid.x)<.056f)continue;
                float side=Sign(mid.x);
                // Roll the hidden fabric inward. Both triangles meeting at
                // a corner must use exactly the same pivot and skin weights.
                int Lining(int i){
                    int idx=v.Count;
                    float arm=Arm(weights[i]);
                    // A generic interior pivot can protrude through thin short sleeves.
                    // Taper the lining from the elbow towards the shoulder.
                    float width=scan==39||scan==59?.117f:scan==52?.16f:armWidth[style];
                    if(scan is 49 or 57 or 58 or 67)
                        width=Lerp(.134f,.107f,InverseLerp(.56f,.708f,v[i].y/h));
                    float x=Lerp(.084f,width,arm);
                    var interior=new Vector3(side*x*h,v[i].y,0);
                    v.Add(interior);
                    var inward=Vector3.right*(side*(1-2*arm));
                    uv.Add(uv[i]);tan.Add(tan[i]);n.Add((n[i]*.27f+inward).normalized);weights.Add(weights[i]);
                    return idx;
                }
                int innerA=Lining(a),innerB=Lining(b);
                faces.Add(b);faces.Add(a);faces.Add(innerA);
                faces.Add(b);faces.Add(innerA);faces.Add(innerB);
                faces.Add(a);faces.Add(b);faces.Add(innerA);
                faces.Add(innerA);faces.Add(b);faces.Add(innerB);
            }
        }
        var next=new Dictionary<int,List<int>>();
        foreach(var pair in open){
            int start=pair.Key.Item1;
            if(!next.ContainsKey(start))next[start]=new List<int>();
            next[start].Add(pair.Key.Item2);
        }
        var loop=new List<(int,int)>();
        foreach(var start in next.Keys){
            while(next[start].Count>0){
                loop.Clear();
                int at=start;
                var center=Vector3.zero;
                do{
                    if(!next.TryGetValue(at,out var edges)||edges.Count==0)break;
                    int end=edges[edges.Count-1];edges.RemoveAt(edges.Count-1);
                    loop.Add(open[(at,end)]);
                    center+=v[at];at=end;
                }while(at!=start);
                if(loop.Count<3||at!=start)continue;
                center/=loop.Count;
                if(center.y>h*.69f||scan>=37&&center.y>h*.34f)continue;
                // Keep a common pivot and common weights around each loop.
                // Each triangle samples the adjacent fabric on its own UV island.
                var w=weights[loop[0].Item1];
                float best=float.PositiveInfinity;
                foreach(var edge in loop){
                    float dist=(v[edge.Item1]-center).sqrMagnitude;
                    if(dist<best){best=dist;w=weights[edge.Item1];}
                }
                foreach(var (a,b) in loop){
                    int k=v.Count;
                    v.Add(center);uv.Add((uv[a]+uv[b])*.5f);tan.Add(tan[a]);
                    n.Add((n[a]+n[b]).normalized);weights.Add(w);
                    faces.Add(b);faces.Add(a);faces.Add(k);
                    faces.Add(a);faces.Add(b);faces.Add(k);
                }
            }
        }
        mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetTangents(tan);
        mesh.SetUVs(0,uv);mesh.SetUVs(1,weights);mesh.SetTriangles(faces,0);
    }
    void Rotate(int i,int parent,Quaternion q){
        var pivot=joint[i];
        skin[i]=skin[parent]*Matrix4x4.TRS(pivot-q*pivot,q,Vector3.one);
    }
    void Aim(int bone,Vector3 origin,Vector3 end){
        var q=Quaternion.FromToRotation(joint[bone+1]-joint[bone],end-origin);
        skin[bone]=Matrix4x4.TRS(origin-q*joint[bone],q,Vector3.one);
    }
    void Pose(float phase){
        float a=phase*2*PI,c=Cos(a),s=Sin(a),pace=step[style];
        var hip=joint[0];
        var roll=Quaternion.Euler(style==7?6:2,-6*c,-3*s);
        Vector3 shift=new Vector3(.015f*s,-.027f+.009f*Cos(2*a+PI),0)*h;
        skin[0]=Matrix4x4.TRS(hip+shift-roll*hip,roll,Vector3.one);
        Rotate(1,0,Quaternion.Euler(1,5*c,2*s));
        Rotate(2,1,Quaternion.Euler(-1,7*c,3*s));
        Rotate(3,2,Quaternion.Euler(-1,-4*c,-s));
        Rotate(4,3,Quaternion.Euler(-1+1.35f*Sin(2*a),-2*c,-s));
        for(int side=-1;side<=1;side+=2){
            int b=side<0?5:13;
            float drive=side*Cos(a-.23f);
            float swing=Pocket(side)?0:scan==74&&side<0?.24f:scan==39?.43f:style==5?.37f:style==7?.72f:1;
            Rotate(b,2,Quaternion.Euler(0,2*c*swing,0));
            Rotate(b+1,b,Quaternion.Euler(19*drive*swing,0,side*2*swing));
            Rotate(b+2,b+1,Quaternion.Euler((-10+6*drive)*swing,0,0));
            Rotate(b+3,b+2,Quaternion.Euler(-3*drive*swing,0,0));
            if(scan==52 && side>0){
                // Plant the stick with the opposite foot, then recover it.
                // Use a rigid transform about its tip and solve the arm
                // backwards from the resulting wrist position.
                float time=Repeat(phase+.5f,1),sweep=Clamp01((time-.48f)/.52f);
                float travel=(.24f-time+SmoothStep(0,1,sweep))*1.25f*pace;
                Vector3 tip=h*new Vector3(.16f,0,.042f);
                Vector3 target=tip+new Vector3(.006f*s,.005f+.043f*Sin(PI*sweep),travel);
                var rock=Quaternion.AngleAxis(Atan2(-travel*.69f,h*.47f)*Rad2Deg,Vector3.right);
                skin[16]=Matrix4x4.TRS(target-rock*tip,rock,Vector3.one);
                Bend(14,skin[13].MultiplyPoint3x4(joint[14]),skin[16].MultiplyPoint3x4(joint[16]),
                     new Vector3(.26f,0,-1));
            }
            float t=Repeat(phase+(side<0?.5f:0),1);
            float u=Clamp01((t-.54f)/.46f);
            // Stance travels backwards at precisely the route speed. On
            // recovery the ankle follows a cubic arc with matching velocity.
            float z=(.27f-t+u*u*(3-2*u))*1.25f*pace;
            float lift=Sin(PI*u);
            // Roll through the ball before takeoff, then level out
            // during recovery and lead the next step with the heel.
            float push=SmoothStep(0,1,InverseLerp(.39f,.64f,t));
            float pitch=31*push*(1-SmoothStep(0,1,InverseLerp(.64f,.91f,t)))
                -8*(1-SmoothStep(0,1,Min(t,1-t)/.105f));
            float flex=-12*push*(1-SmoothStep(0,1,InverseLerp(.57f,.74f,t)));
            var root=skin[0].MultiplyPoint3x4(joint[b+4]);
            var foot=Quaternion.Euler(pitch,0,0);
            var toeRotation=Quaternion.Euler(flex,0,0);
            var pivot=joint[b+7]-joint[b+6];
            float clearance=0;
            foreach(var sole in soles[side<0?0:1]){
                float w=SmoothStep(0,1,InverseLerp(.059f,.096f,sole.z/h));
                var local=Vector3.Lerp(sole,pivot+toeRotation*(sole-pivot),w);
                clearance=Max(clearance,-(foot*local).y);
            }
            var ankle=new Vector3(side*.044f*h,clearance+.023f*h*lift*lift,z+hip.z);
            float thigh=(joint[b+5]-joint[b+4]).magnitude,shin=(joint[b+6]-joint[b+5]).magnitude;
            var axis=(ankle-root).normalized;
            float d=Min((ankle-root).magnitude,thigh+shin-.0001f);
            // Keep the support foot planted even at full extension.
            // Aim the shin at the actual planted ankle below.
            float along=(thigh*thigh-shin*shin+d*d)/(2*d);
            var knee=root+axis*along+Vector3.ProjectOnPlane(Vector3.forward,axis).normalized*Sqrt(Max(0,thigh*thigh-along*along));
            Aim(b+4,root,knee);Aim(b+5,knee,ankle);
            skin[b+6]=Matrix4x4.TRS(ankle-foot*joint[b+6],foot,Vector3.one);
            Rotate(b+7,b+6,toeRotation);
        }
    }
    // The pedal targets and contact points use the same metre coordinates
    // as the frame mesh. Solve both limbs around a preferred bend direction.
    void Bend(int first,Vector3 root,Vector3 end,Vector3 pole){
        float a=Vector3.Distance(joint[first],joint[first+1]);
        float b=Vector3.Distance(joint[first+1],joint[first+2]);
        var axis=(end-root).normalized;
        float distance=Clamp(Vector3.Distance(end,root),Abs(a-b)+.001f,a+b-.001f);
        float along=(a*a-b*b+distance*distance)/(2*distance);
        var mid=root+axis*along+Vector3.ProjectOnPlane(pole,axis).normalized*Sqrt(Max(0,a*a-along*along));
        Aim(first,root,mid);
        Aim(first+1,mid,end);
    }
    void Ride(float phase){
        float a=phase*PI*2;
        var hip=new Vector3(.012f*Sin(a),.968f,-.20f);
        var lean=Quaternion.Euler(27,0,1.4f*Sin(a));
        skin[0]=Matrix4x4.TRS(hip-lean*joint[0],lean,Vector3.one);
        Rotate(1,0,Quaternion.Euler(4,0,0));
        Rotate(2,1,Quaternion.Euler(3,0,0));
        Rotate(3,2,Quaternion.Euler(-13,0,0));
        Rotate(4,3,Quaternion.Euler(-16,0,0));
        for(int side=-1;side<=1;side+=2){
            int b=side<0?5:13;
            Rotate(b,2,Quaternion.identity);
            var wrist=new Vector3(.267f*side,1.113f,.323f);
            Bend(b+1,skin[b].MultiplyPoint3x4(joint[b+1]),wrist,new Vector3(side*.38f,-.51f,-1));
            var hand=Quaternion.Euler(-34,0,0);
            skin[b+3]=Matrix4x4.TRS(wrist-hand*joint[b+3],hand,Vector3.one);
            float angle=a+(side<0?PI:0);
            var ankle=new Vector3(.122f*side,.425f+.155f*Sin(angle),-.119f+.155f*Cos(angle));
            Bend(b+4,skin[0].MultiplyPoint3x4(joint[b+4]),ankle,new Vector3(side*.08f,0,1));
            var foot=Quaternion.Euler(4+6*Cos(angle),0,0);
            skin[b+6]=Matrix4x4.TRS(ankle-foot*joint[b+6],foot,Vector3.one);
            Rotate(b+7,b+6,Quaternion.identity);
        }
    }
    public Texture2D Bake(){
        const int total=Frames+24;
        var tex=new Texture2D(64,total,TextureFormat.RGBAHalf,false,true){
            name="Skeleton",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color[64*total];
        for(int f=0;f<total;f++){
            if(f<Frames)Pose(f/(float)Frames);
            else Ride((f-Frames)/24f);
            for(int i=0;i<Bones;i++)for(int r=0;r<3;r++)pixels[f*64+i*3+r]=skin[i].GetRow(r);
            var hand=grips[style]*h;
            var weights=Weights(hand,Region(hand/h));
            var grip=Vector3.Lerp(skin[(int)weights.x].MultiplyPoint3x4(hand),skin[(int)weights.y].MultiplyPoint3x4(hand),weights.z);
            pixels[f*64+63]=new Color(grip.x,grip.y,grip.z,f<4?faceFit[f]:1);
        }
        tex.SetPixels(pixels);tex.Apply(false,false);return tex;
    }
}
