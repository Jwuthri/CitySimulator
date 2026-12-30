using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Fit the original wheel surfaces and greenhouse in metres (+Z forward).
// Duplicate only vertices shared with stationary bodywork. Keep the windows
// at the end of the index buffer so they blend over seats in the same draw.
internal static class CarParts
{
    static readonly Vector2[] axles={
        new(-1.30f,1.13f),new(-1.39f,1.20f),new(-1.26f,1.36f),new(-1.38f,1.32f),
        new(-1.23f,1.27f),new(-1.30f,1.43f),new(-1.25f,1.75f),new(-1.66f,1.80f)
    };
    // Window sill, roof rail, front and rear lamp heights
    static readonly Vector4[] sections={
        new(.985f,1.36f,.737f,.924f),new(.885f,1.18f,.635f,.873f),
        new(1.01f,1.36f,.736f,.89f),new(1.21f,1.58f,.87f,1.05f),
        new(.98f,1.34f,.708f,.86f),new(1.03f,1.35f,.705f,.866f),
        new(1.38f,1.803f,.68f,.59f),new(1.22f,1.782f,.86f,.94f)
    };
    // Side opening, lower rear and front followed by upper rear and front
    static readonly Vector4[] openings={
        new(-1.16f,.735f,-1.1f,.11f),new(-.85f,.55f,-.45f,.016f),
        new(-1.57f,.79f,-1.33f,.10f),new(-1.41f,.76f,-1.03f,.05f),
        new(-1.15f,.74f,-.818f,.143f),new(-1.19f,.79f,-.74f,.16f),
        new(1.14f,2.09f,1.14f,2.02f),new(.86f,1.735f,.774f,1.21f)
    };
    public static void Bake(Mesh mesh,int id,bool close){
        var p=new List<Vector3>(mesh.vertices);
        var n=new List<Vector3>(mesh.normals);
        var uv=new List<Vector2>(mesh.uv);
        var tags=new List<Vector4>(p.Count);
        var sec=sections[id];var opening=openings[id];
        float halfWidth=mesh.bounds.extents.x,length=mesh.bounds.extents.z;
        float cylinder=Haven.CarMotion.Radius(id);
        foreach(var v in p){
            float x=Abs(v.x)/halfWidth,y=v.y,z=v.z;
            float u=InverseLerp(sec.x,sec.y,y);
            float rear=Lerp(opening.x,opening.z,u),front=Lerp(opening.y,opening.w,u);
            bool end=x<.72f && (z>front || (id<6 && z<rear));
            float edge=Min(y-sec.x,sec.y-y);
            if(end)edge=Min(edge,(.696f-x)*halfWidth);
            if(!end){
                edge=Min(edge,Min(z-rear,front-z));
                if(id!=1)edge=Min(edge,Abs(z-(id==6?1.645f:id==7?1.54f:-.346f))-.048f);
            }
            if(id>=6 && z<opening.x)edge=-1;
            if(id==6 && z<1.12f)edge=-1;
            float light=0;
            if(x>.485f && x<.939f && z>length-.39f && Abs(y-sec.z)<.079f)light=1;
            if(x>.476f && z<.33f-length && Abs(y-sec.w)<(id==7?.21f:.106f))light=-1;
            tags.Add(new Vector4(0,0,close?Clamp(edge,-.065f,.065f):-1,light));
        }
        var opaque=new List<int>();var glass=new List<int>();
        var wheels=new Dictionary<int,int>();
        var tri=mesh.triangles;
        for(int j=0;j<tri.Length;j+=3){
            int a=tri[j],b=tri[j+1],c=tri[j+2];
            var center=(p[a]+p[b]+p[c])/3;
            float z=center.z<0?axles[id].x:axles[id].y;
            float dy=center.y-cylinder,dz=center.z-z;
            if(close && Abs(center.x)>halfWidth*.61f && dy*dy+dz*dz<cylinder*cylinder*1.009f){
                for(int k=0;k<3;k++){
                    int old=tri[j+k];
                    if(!wheels.TryGetValue(old,out int next)){
                        next=p.Count;wheels[old]=next;
                        p.Add(p[old]);n.Add(n[old]);uv.Add(uv[old]);
                        tags.Add(new Vector4(cylinder,z,-1,0));
                    }
                    opaque.Add(next);
                }
            }else{
                var list=tags[a].z>0||tags[b].z>0||tags[c].z>0?glass:opaque;
                list.Add(a);list.Add(b);list.Add(c);
            }
        }
        {
            void Panel(Vector3 center,Vector3 size,float tone){
                for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2){
                    Vector3 normal=Vector3.zero,a=Vector3.zero,b=Vector3.zero;
                    normal[axis]=sign;a[(axis+1)%3]=sign;b[(axis+2)%3]=1;
                    int start=p.Count;
                    for(int k=0;k<4;k++){
                        float x=k==0||k==3?-1:1,y=k<2?-1:1;
                        p.Add(center+Vector3.Scale(normal+a*x+b*y,size)*.5f);
                        n.Add(normal);uv.Add(new Vector2(x,y));
                        tags.Add(new Vector4(-tone,0,-1,0));
                    }
                    opaque.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                }
            }
            // Static fittings share the vehicle draw, including the reduced
            // mesh. Negative tones stay rigid under wheel and brake animation.
            void Part(float x,float y,float z,float w,float h,float d,float tone)=>
                Panel(new Vector3(x,y,z),new Vector3(w,h,d),tone);
            if(id==2||id==3||id==7){
                float roof=id==2?1.48f:id==3?1.7f:2.22f;
                float x=id==7?.68f:.48f,z=id==7?-.57f:-.54f,run=id==7?3.21f:1.49f;
                for(int s=-1;s<=1;s+=2){
                    Part(s*x,roof+.016f,z,.065f,.097f,run,.24f);
                    Part(0,roof+.092f,z+s*run*.37f,2*x+.12f,.058f,.084f,.58f);
                    if(close)for(int j=-1;j<=1;j+=2)
                        Part(s*x,roof-.05f,z+j*run*.37f,.085f,.14f,.14f,.13f);
                }
                if(id==2){
                    // Touring case with a projecting waist seam.
                    Part(0,roof+.17f,z,.76f,.113f,1.81f,.14f);
                    Part(0,roof+.249f,z,.83f,.065f,1.88f,.27f);
                    Part(0,roof+.336f,z-.04f,.74f,.116f,1.66f,.19f);
                    Part(0,roof+.406f,z-.08f,.58f,.065f,1.36f,.2f);
                }else if(id==7){
                    for(int s=-1;s<=1;s+=2)Part(-.27f+s*.238f,roof+.18f,z,.055f,.122f,3.38f,.74f);
                    for(int j=-5;j<=5;j++)Part(-.27f,roof+.18f,z+j*.31f,.49f,.048f,.046f,.63f);
                    if(close)for(int j=-1;j<=1;j+=2)Part(-.27f,roof+.243f,z+j*1.14f,.58f,.022f,.07f,.084f);
                }
            }else if(id==6){
                Part(0,2.41f,1.102f,1.43f,.44f,.51f,.91f);
                Part(0,2.42f,1.372f,1.15f,.29f,.043f,.14f);
                if(close)for(int j=-2;j<=2;j++)Part(0,2.42f+j*.054f,1.406f,1.11f,.016f,.032f,.68f);
                for(int s=-1;s<=1;s+=2){
                    Part(s*.51f,2.76f,-.71f,.73f,.24f,1.45f,.84f);
                    Part(s*.51f,2.89f,-.71f,.56f,.035f,1.21f,.16f);
                    if(close)for(int j=-4;j<=4;j++)Part(s*.51f,2.921f,-.71f+j*.13f,.58f,.034f,.03f,.5f);
                }
            }else if(id==1){
                for(int s=-1;s<=1;s+=2)Part(s*.46f,1.048f,-1.82f,.065f,.19f,.133f,.13f);
                Part(0,1.15f,-1.82f,1.53f,.043f,.176f,.126f);
            }else if(id==5){
                Part(0,1.449f,-.21f,.96f,.026f,.71f,.097f);
            }else if(id==0){
                Part(0,1.432f,-1.18f,.056f,.105f,.136f,.106f);
                Part(0,1.565f,-1.21f,.022f,.195f,.022f,.122f);
            }
            if(close){
                // Rounded upholstery, tapered shoulders and joined headrests.
                // Three rings per cushion keep the same vertex budget as a box.
                void Cushion(Vector3 origin,float width,float depth,float height,float tone){
                    int first=p.Count;
                    for(int ring=0;ring<3;ring++){
                        float y=ring==0?0:ring==1?.79f:1;
                        float scale=ring==0?1:ring==1?.9f:.63f;
                        for(int j=0;j<8;j++){
                            float a=(j+.5f)*PI/4;
                            var normal=new Vector3(Sin(a),ring==2?1:0,Cos(a));
                            p.Add(origin+new Vector3(width*scale*normal.x,height*y,depth*scale*normal.z-height*y*.15f));
                            n.Add(normal.normalized);uv.Add(new Vector2(j/8f,y));
                            tags.Add(new Vector4(-tone,0,-1,0));
                            if(ring==0)continue;
                            int a0=first+(ring-1)*8+j,b0=first+(ring-1)*8+(j+1)%8;
                            opaque.AddRange(new[]{a0,b0,a0+8,b0,b0+8,a0+8});
                        }
                    }
                    for(int j=1;j<7;j++)opaque.AddRange(new[]{first+16,first+16+j,first+17+j});
                }
                float seat=id==6?1.34f:id==7?1.08f:-.14f;
                float height=sec.y-sec.x;
                Panel(new Vector3(0,sec.x-.112f,seat),new Vector3(halfWidth*1.57f,.11f,id>=6?.97f:2.36f),.105f);
                Panel(new Vector3(0,sec.x-.051f,opening.y-.11f),new Vector3(halfWidth*1.54f,.15f,.28f),.164f);
                for(int row=0;row<(id==1||id>=6?1:2);row++)for(int side=-1;side<=1;side+=2){
                    float x=side*halfWidth*.428f,z=seat-row*.73f;
                    Cushion(new Vector3(x,sec.x-.12f,z),.243f,.102f,.12f+height*.48f,.167f);
                    Cushion(new Vector3(x,sec.x+height*.43f,z-.038f),.124f,.078f,height*.34f,.139f);
                }
            }
        }
        opaque.AddRange(glass);
        if(p.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetUVs(1,tags);
        mesh.SetTriangles(opaque,0);
        if(close&&id<=6)Haven.CarDoors.Bake(mesh,id,false);
        else mesh.RecalculateTangents();
        // Keep near glass ordering intact. The opaque reduced mesh can
        // use full post-transform cache optimization.
        if(close)mesh.OptimizeReorderVertexBuffer();
        else mesh.Optimize();
    }
}
