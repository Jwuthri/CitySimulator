using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Accessory geometry shares head joint 4 and the near model's draw call.
// Each fit is measured in the source mesh's neutral stance, in metres.
internal static class ResidentWardrobe
{
    static readonly float[] depth={0,-.040f,.020f,.016f,.01f,-.027f,.025f,-.004f};
    static readonly float[] eyeLevel={.923f,.922f,.922f,.925f,.924f,.922f,.907f,.918f};
    static readonly float[] lens={.125f,.078f,.134f,.132f,.116f,.099f,.122f,.112f};
    static readonly float[] radius={.098f,.116f,.115f,.102f,.1f,.128f,.087f,.106f};
    internal static void Bind(Mesh mesh,int style,bool scan,Vector4 face,int model){
        bool uniform=model>=77;
        var bounds=mesh.bounds;
        var p=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();
        var t=new List<Vector4>();var bones=new List<Vector4>();var indices=new List<int>();
        mesh.GetVertices(p);mesh.GetNormals(n);mesh.GetUVs(0,uv);
        mesh.GetTangents(t);mesh.GetUVs(1,bones);mesh.GetTriangles(indices,0);
        float h=0;
        foreach(var q in p)h=Max(h,q.y);
        float z=depth[style],rx=radius[style],rz=style==6?.113f:.135f;
        float y=h*(style==6?.942f:.949f);
        // Code tens select a piece. Units select its finish.
        void Vertex(Vector3 pt,Vector3 normal,int code){
            p.Add(pt);n.Add(normal);uv.Add(Vector2.zero);
            var tangent=Vector3.Cross(Abs(normal.y)>.95f?Vector3.forward:Vector3.up,normal).normalized;
            t.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));
            bones.Add(new Vector4(4,4,0,code));
        }
        void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        void Oval(Vector3 center,float x,float up,float f,int code,int slices=12,int bands=5){
            int first=p.Count;
            for(int j=0;j<=bands;j++){
                float theta=PI*(j/(float)bands-.5f);
                for(int i=0;i<slices;i++){
                    float a=i*2*PI/slices;
                    var v=new Vector3(Cos(theta)*Sin(a),Sin(theta),Cos(theta)*Cos(a));
                    Vertex(center+Vector3.Scale(v,new Vector3(x,up,f)),new Vector3(v.x/x,v.y/up,v.z/f).normalized,code);
                    if(j==0)continue;
                    int b=first+j*slices+i,c=first+j*slices+(i+1)%slices;
                    if(j>1)Tri(b-slices,c-slices,b);
                    if(j<bands)Tri(c-slices,c,b);
                }
            }
        }
        // Two cuts of canvas bag share the wearer's chest joint. Sample
        // the torso in the neutral scan, before adding helmets or collars.
        if(model is 8 or 10 or 37 or 40 or 41 or 45 or 49 or 53 or 55 or 57 or 58 or 61 or 63 or 64 or 66){
            float rear=0,front=0;
            foreach(var v in p){
                if(Abs(v.x)>.119f||v.y<h*.57f||v.y>h*.765f)continue;
                rear=Min(rear,v.z);front=Max(front,v.z);
            }
            int start=p.Count;
            bool satchel=model is 10 or 40 or 55 or 58 or 63 or 66;
            float center=satchel?.152f:0,level=h*(satchel?.569f:.667f);
            float width=satchel?.164f:.155f,tall=satchel?.119f:.208f;
            float backZ=rear-(satchel?.031f:.051f);
            // Rounded gussets, lid, front pocket, webbing and buckles.
            void Panel(float x,float y,float z,float rx,float ry,float rz,int code){
                int at=p.Count;
                const int segments=12;
                for(int j=0;j<4;j++){
                    float r=j==0||j==3?.89f:1;
                    float depth=j==0?-1:j==1?-.72f:j==2?.72f:1;
                    for(int i=0;i<segments;i++){
                        float a=(i+.5f)*2*PI/segments;
                        float u=Cos(a),v=Sin(a);
                        float S(float f)=>Sign(f)*Pow(Abs(f),.42f);
                        Vertex(new Vector3(x+rx*r*S(u),y+ry*r*S(v),z+rz*depth),
                            new Vector3(u*Abs(u),v*Abs(v),r<1?depth*2:0).normalized,code);
                        int k=at+j*segments+i,l=at+j*segments+(i+1)%segments;
                        if(j==0)continue;
                        Tri(k-segments,l-segments,k);Tri(k,l-segments,l);
                    }
                }
                for(int i=1;i<segments-1;i++){
                    Tri(at,at+i+1,at+i);
                    int t0=at+3*segments;Tri(t0,t0+i,t0+i+1);
                }
            }
            Panel(center,level,backZ,width,tall,.084f,91);
            Panel(center,level-tall*.29f,backZ-.082f,width*.83f,tall*.49f,.028f,92);
            Panel(center,level+tall*.42f,backZ-.082f,width*.985f,tall*.365f,.018f,91);
            for(int side=-1;side<=1;side+=2){
                Panel(center+side*.079f,level+.006f,backZ-.112f,.014f,.046f,.004f,93);
                Panel(center+side*.079f,level+.021f,backZ-.119f,.015f,.008f,.004f,94);
                if(satchel&&side>0)continue;
                int strap=p.Count;
                for(int j=0;j<=16;j++){
                    float a=j*PI/16,sa=Sin(a),ca=Cos(a);
                    float x=satchel?Lerp(-.096f,.16f,Pow(Abs(ca),1.65f)):side*(.114f+.017f*ca);
                    float strapY=Lerp(level-.024f,h*.858f,sa);
                    float strapZ=Lerp(rear-.046f,front+.017f,ca*.5f+.5f)-.012f*sa*sa;
                    // Wrap the webbing around the waist to meet the satchel.
                    if(satchel&&j<4){
                        x+=.075f*(1-j*.25f);
                        strapZ=Lerp(backZ,strapZ,j*.25f);
                    }
                    for(int k=-1;k<=1;k+=2)Vertex(new Vector3(x+k*.018f,strapY,strapZ),new Vector3(0,sa,ca),93);
                    int b=strap+j*2;
                    if(j>0){Tri(b-2,b-1,b);Tri(b,b-1,b+1);}
                }
            }
            for(int i=start;i<p.Count;i++)bones[i]=new Vector4(2,2,0,bones[i].w);
        }
        // The worker scan has a flattened fold beneath the hard hat. Fit a
        // rolled helix, inner bowl and lobe to the measured temple. Keep
        // both ears on the head bone and use the wearer's cheek colour.
        if(model==77){
            for(int side=-1;side<=1;side+=2){
                const int steps=18;
                int start=p.Count;
                float[] rings={0,.36f,.55f,.70f,.82f,.92f,1};
                float[] offsets={.077f,.079f,.082f,.080f,.084f,.082f,.073f};
                for(int row=0;row<rings.Length;row++)for(int j=0;j<steps;j++){
                    float a=j*2*PI/steps;
                    float u=Cos(a)*rings[row],v=Sin(a)*rings[row];
                    // Curl the rear rim out and roll the lobe back into
                    // the jaw. Taper the silhouette at both vertical ends.
                    float depth=.016f*u*(1+.27f*v)-.006f*v;
                    float lateral=offsets[row]-.006f*u-.010f*v*v+.004f*v;
                    Vector3 pt=(Vector3)face+new Vector3(
                        side*lateral,.007f+.028f*v,depth-.123f);
                    float edge=SmoothStep(0,1,InverseLerp(.72f,1,rings[row]));
                    var normal=new Vector3(side*(1-.85f*edge),
                        v*(.63f+edge)-.14f,.31f+u*(.45f+edge)).normalized;
                    Vertex(pt,normal,81);
                    uv[^1]=new Vector2(u,v);
                    if(row==0)continue;
                    int b=start+row*steps+j,c=start+row*steps+(j+1)%steps;
                    if(side<0)(b,c)=(c,b);
                    Tri(b-steps,c,b);
                    if(row>1)Tri(b-steps,c-steps,c);
                }
            }
        }
        // A fitted helmet follows the head joint on powered two-wheelers.
        float back=1,fore=-1;
        foreach(var pt in p){
            if(pt.y<.904f*h||Abs(pt.x)>.066f)continue;
            back=Min(back,pt.z);fore=Max(fore,pt.z);
        }
        float middle=back<fore?(back+fore)*.5f:z;
        float shell=Clamp((fore-back)*.5f+.018f,.13f,.171f);
        Oval(new Vector3(0,h*.947f,middle),.141f,.142f,shell,56,14,7);
        Oval(new Vector3(0,h*.924f,middle+.067f),.136f,.067f,shell*.73f,57,14,6);
        if(scan&&!uniform&&Abs(face.x)<.017f&&face.z>.066f){
            // A narrow acetate frame with temples reaching the ears. Fit
            // the bridge to each scan rather than its hair or hat bounds.
            float scale=face.w,eyes=face.y+.032f*scale;
            float front=face.z-.004f;
            for(int s=-1;s<=1;s+=2){
                float x=face.x+s*.034f*scale;
                Oval(new Vector3(x,eyes,front),.031f*scale,.019f*scale,.003f,33,22,5);
                Oval(new Vector3(x,eyes,front+.003f),.028f*scale,.0165f*scale,.002f,34,22,5);
                Oval(new Vector3(face.x+s*.064f*scale,eyes+.006f,front-.052f),.003f,.003f,.055f,33,8,4);
            }
            Oval(new Vector3(face.x,eyes+.004f,front),.018f,.003f,.004f,33,8,4);
            // Folded knit beanie. Outer band follows the measured scalp.
            float crown=h*.946f;
            float capWidth=.079f*scale;
            foreach(var v in p)if(v.y>crown&&v.y<=h&&v.z<fore&&Abs(v.x)<.113f)
                capWidth=Max(capWidth,Abs(v.x));
            Oval(new Vector3(0,crown+.023f,middle),capWidth+.012f,.105f,shell-.003f,21,16,6);
            Oval(new Vector3(0,crown,middle),capWidth+.016f,.028f,shell+.003f,22,16,5);
        }
        // Fit a metal pull to the actual front surface of closed jackets.
        // Intersect at the chest before posing. Use the local bone pair so
        // the fastener stays in contact through leaning and seated poses.
        if(model is 69 or 73){
            float chest=h*(model==69?.776f:.742f);
            float front=0;
            Vector4 bind=default;
            for(int k=0;k<indices.Count;k+=3){
                int a=indices[k],b=indices[k+1],c=indices[k+2];
                if(bones[a].w!=0)continue;
                Vector3 first=p[a],s=p[b]-first,r=p[c]-first;
                float det=s.x*r.y-r.x*s.y;
                if(Abs(det)<1e-9f)continue;
                float u=(-first.x*r.y-(chest-first.y)*r.x)/det;
                float v=(s.x*(chest-first.y)+s.y*first.x)/det;
                if(u<0||v<0||u+v>1)continue;
                float d=first.z+s.z*u+r.z*v;
                if(d<=front)continue;
                front=d;bind=bones[u>.5f?b:v>.5f?c:a];
            }
            if(front>.02f){
                int first=p.Count;
                Oval(new Vector3(0,chest,front+.003f),.008f,.009f,.005f,73,10,4);
                Oval(new Vector3(.002f,chest-.014f,front+.008f),.0052f,.015f,.0022f,74,10,4);
                for(int k=first;k<p.Count;k++)bones[k]=new Vector4(bind.x,bind.y,bind.z,bones[k].w);
            }
        }
        // A continuous folded cowl follows the chest and neck instead of
        // swinging with the head. Derive its centre from the actual neck.
        if(!uniform && model is not (11 or 12 or 13 or 14 or 39 or 41 or 42 or 49 or 51 or 52 or 54 or 55 or 56 or 57 or 58 or 60 or 67 or 69 or 70 or 71 or 72 or 74 or 76)){
            float front=-1,backNeck=1;
            foreach(var q in p){
                if(Abs(q.y-h*.82f)>h*.022f||Abs(q.x)>.064f)continue;
                front=Max(front,q.z);backNeck=Min(backNeck,q.z);
            }
            if(front>backNeck){
                float centre=(front+backNeck)*.5f;
                float depthFit=Clamp((front-backNeck)*.5f+.028f,.086f,.142f);
                const int steps=28,folds=12;
                int start=p.Count;
                for(int i=0;i<steps;i++){
                    float a=i*2*PI/steps,sa=Sin(a),ca=Cos(a);
                    for(int j=0;j<folds;j++){
                        float b=j*2*PI/folds,cb=Cos(b),sb=Sin(b);
                        float ridge=.006f*Sin(5*b+sa*2)+.004f*Sin(3*a+sb);
                        float gather=.012f*Cos(a*2+model)*Max(0,ca);
                        float drop=.032f*Max(0,ca)+.012f*sa;
                        float extent=.028f*cb+ridge-.013f*sb;
                        var pt=new Vector3(sa*(.115f+extent),h*.832f+.053f*sb-drop+gather,
                            centre+ca*(depthFit+extent+.029f*Max(0,ca)));
                        Vertex(pt,new Vector3(sa*cb,sb*.65f,ca*cb).normalized,61);
                        bones[^1]=new Vector4(2,3,InverseLerp(h*.77f,h*.87f,pt.y)*.7f,61);
                        int k=start+i*folds,l=start+(i+1)%steps*folds,next=(j+1)%folds;
                        Tri(k+j,l+j,k+next);Tri(k+next,l+j,l+next);
                    }
                }
            }
        }
        if(!scan){
        // Woven cap, curved visor and contrasting piping.
        Oval(new Vector3(0,y+.019f,z),rx+.007f,.086f,rz,11,16);
        Oval(new Vector3(0,y,z+.121f),.091f,.009f,.075f,12);
        Oval(new Vector3(0,y+.102f,z),.016f,.011f,.016f,12,8,3);
        // Knit hat with rolled cuff and bobble.
        Oval(new Vector3(0,y+.031f,z),rx+.01f,.109f,rz+.003f,21,14);
        Oval(new Vector3(0,y,z),rx+.018f,.038f,rz+.011f,22,14);
        Oval(new Vector3(0,y+.138f,z),.038f,.04f,.039f,22,10,4);
        // Spectacles follow each original face rather than the head bounds.
        float eyes=h*eyeLevel[style],front=lens[style];
        for(int s=-1;s<=1;s+=2){
            Oval(new Vector3(.042f*s,eyes,front),.039f,.026f,.005f,33,12,4);
            Oval(new Vector3(.042f*s,eyes,front+.003f),.034f,.021f,.005f,34,12,4);
            Oval(new Vector3(.079f*s,eyes+.007f,front-.058f),.004f,.005f,.063f,33,8,4);
        }
        Oval(new Vector3(0,eyes+.006f,front),.019f,.004f,.004f,33,8,4);
        // Tied hair and a band, attached at the occiput.
        Oval(new Vector3(0,y-.009f,z-.107f),.056f,.051f,.072f,45);
        Oval(new Vector3(0,y+.009f,z-.148f),.048f,.049f,.019f,42,10,4);
        Oval(new Vector3(0,y+.017f,z-.179f),.067f,.061f,.056f,45);
        }
        mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetUVs(1,bones);
        mesh.SetTangents(t);mesh.SetTriangles(indices,0,false);
        bounds.Encapsulate(new Vector3(0,y+.184f,z));mesh.bounds=bounds;
    }
}
