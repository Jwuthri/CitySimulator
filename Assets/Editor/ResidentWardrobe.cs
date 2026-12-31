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
                float x=face.x+s*.037f*scale;
                Oval(new Vector3(x,eyes,front),.036f*scale,.022f*scale,.003f,33,16,4);
                Oval(new Vector3(x,eyes,front+.003f),.032f*scale,.0185f*scale,.002f,34,16,4);
                Oval(new Vector3(face.x+s*.073f*scale,eyes+.006f,front-.052f),.003f,.003f,.055f,33,8,4);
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
                        float ridge=.004f*Sin(5*b+sa*2)+.003f*Sin(3*a+sb);
                        float drop=.032f*Max(0,ca)+.012f*sa;
                        float extent=.028f*cb+ridge-.013f*sb;
                        var pt=new Vector3(sa*(.115f+extent),h*.832f+.055f*sb-drop,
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
