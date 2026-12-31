using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Run with -executeMethod StreetMotionChecks.Verify. Exercises imported
// player data, including the reduced meshes used at district distances.
public static class StreetMotionChecks
{
    static void Require(bool valid,string message){
        if(!valid)throw new InvalidOperationException(message);
    }
    // Replay the shader's two-joint blend, including the quantization
    // of the imported palette. At least one sole must support every frame.
    static void CheckContact(Mesh mesh,Texture2D rig){
        var points=mesh.vertices;
        var tags=new List<Vector4>();
        mesh.GetUVs(1,tags);
        // Simplification removes sole vertices from the distant mesh,
        // used from 32 m away. Allow 2 cm there and 4 mm up close.
        float tolerance=mesh.name.EndsWith("Far")?.02f:.004f;
        var rows=new Vector4[21];
        for(int f=0;f<48;f++){
            for(int j=0;j<rows.Length;j++)rows[j]=rig.GetPixel(3*j+1,f);
            float bottom=float.PositiveInfinity;
            for(int i=0;i<points.Length;i++){
                var tag=tags[i];
                if(tag.x!=11 && tag.x!=19)continue;
                var y=Vector4.Lerp(rows[(int)tag.x],rows[(int)tag.y],tag.z);
                var v=points[i];
                bottom=Min(bottom,y.x*v.x+y.y*v.y+y.z*v.z+y.w);
            }
            Require(Abs(bottom)<tolerance,$"{mesh.name} frame {f} sole height {bottom}");
        }
    }
    // Reconstruct the two animated hand meshes and measure the closest
    // skin point to each rubber grip for every phase of the crank.
    static void CheckHandlebars(Mesh mesh,Texture2D rig){
        var tags=new List<Vector4>();mesh.GetUVs(1,tags);var points=mesh.vertices;
        var bones=new Matrix4x4[21];float worst=0;
        for(int f=48;f<72;f++){
            for(int j=0;j<21;j++){
                bones[j]=Matrix4x4.identity;
                for(int r=0;r<3;r++)bones[j].SetRow(r,rig.GetPixel(j*3+r,f));
            }
            for(int side=-1;side<=1;side+=2){
                float nearest=1;
                var a=new Vector3(.168f*side,1.086f,.393f);var b=new Vector3(.318f*side,1.087f,.347f);
                for(int i=0;i<points.Length;i++){
                    var tag=tags[i];int hand=side<0?8:16;
                    if(tag.x!=hand&&tag.y!=hand)continue;
                    var p=Vector3.Lerp(bones[(int)tag.x].MultiplyPoint3x4(points[i]),bones[(int)tag.y].MultiplyPoint3x4(points[i]),tag.z);
                    float u=Vector3.Dot(p-a,b-a)/(b-a).sqrMagnitude;
                    nearest=Min(nearest,Vector3.Distance(p,Vector3.Lerp(a,b,u)));
                }
                worst=Max(worst,nearest);
            }
        }
        Debug.Log($"Rider {mesh.name} maximum hand to grip axis distance {worst*1000:F1} mm");
        Require(worst<.045f,mesh.name+" rider lost grip");
    }
    static void CheckHead(int index,string path,Mesh[] pair){
        var fit=Haven.ResidentEyes.Fit(index);
        var skin=Resources.Load<Texture2D>(path+"Head");
        Require(skin&&skin.width==256&&skin.height==256,path+" head material");
        Require(fit.x>fit.y&&fit.x-fit.y>=48&&fit.x-fit.y<95,path+" eye spacing");
        var near=pair[0].vertexCount>pair[1].vertexCount?pair[0]:pair[1];
        var far=near==pair[0]?pair[1]:pair[0];
        var deltas=new List<Vector4>();
        near.GetUVs(2,deltas);
        Require(deltas.Count==near.vertexCount,path+" missing facial shapes");
        bool lids=false;
        foreach(var delta in deltas){
            Require(delta.sqrMagnitude<.00005f,path+" excessive facial displacement");
            lids|=delta.x<-.0001f;
        }
        Require(lids||fit.w==0,path+" empty blink target");
        Require(!far.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2),path+" far rig carries face data");
    }
    static void CheckCane(Mesh part,Texture2D clip){
        var v=part.vertices;
        var weights=new List<Vector4>();part.GetUVs(1,weights);
        var shaft=new List<Vector3>();
        for(int k=0;k<v.Length;k++){
            if(v[k].x<=.244f||v[k].y>=.65f)continue;
            Require(weights[k].x==16&&weights[k].z==0,part.name+" cane split at "+v[k]);
            shaft.Add(v[k]);
        }
        Require(shaft.Count>20,part.name+" cane shaft");
        int planted=0;
        for(int f=0;f<48;f++){
            Vector4 row=clip.GetPixel(16*3+1,f);
            float y=float.PositiveInfinity;
            foreach(var p in shaft)y=Min(y,p.x*row.x+p.y*row.y+p.z*row.z+row.w);
            Require(y>-.004f&&y<.066f,part.name+" cane clearance "+y+" frame "+f);
            if(y<.012f)planted++;
        }
        Require(planted>=20&&planted<=34,part.name+" cane stance "+planted);
    }
    public static void Verify(){
        for(int i=0;i<16;i++){
            string path="StreetModels/"+i.ToString("D2");
            var meshes=Resources.LoadAll<Mesh>(path);
            Require(meshes.Length==2,path+" LOD count");
            foreach(var mesh in meshes){
                var tags=new List<Vector4>();
                mesh.GetUVs(1,tags);
                Require(tags.Count==mesh.vertexCount,path+" missing motion attributes");
                if(i<8){
                    if(i==2||i==3||i==6||i==7){
                        float minimum=i==2?1.86f:i==3?1.79f:i==6?2.9f:2.42f;
                        Require(mesh.bounds.max.y>=minimum&&mesh.bounds.max.y<3,path+" roof fittings "+mesh.name);
                    }
                    if(mesh.vertexCount>Mathf.Min(meshes[0].vertexCount,meshes[1].vertexCount)){
                        int wheels=0,glass=0,seats=0,front=0,rear=0;
                        var points=mesh.vertices;
                        for(int k=0;k<tags.Count;k++){
                            var v=tags[k];
                            if(v.x>0)wheels|=1<<((points[k].x>0?1:0)+(v.y>0?2:0));
                            if(v.x<0)seats++;
                            if(v.z>0)glass++;
                            if(v.w>0)front++;
                            if(v.w<0)rear++;
                        }
                        Debug.Log($"{path} wheels {wheels}, glass {glass}, cabin {seats}, headlights {front}, taillights {rear}");
                        Require(wheels==15&&glass>0&&seats>0&&front>0&&rear>0,path+" vehicle parts");
                    }
                }else foreach(var tag in tags)
                    Require(tag.x>=0&&tag.x<21&&tag.y>=0&&tag.y<21&&tag.z>=0&&tag.z<=1,path+" skin weights");
            }
            if(i<8){
                float radius=Haven.CarMotion.Radius(i);
                var turn=Haven.CarMotion.State(i,PI*radius,true);
                Require(Abs(turn.x+1)<.0001f && Abs(turn.y)<.0001f && turn.z==1,path+" wheel travel");
                continue;
            }
            CheckHead(i,path,meshes);
            var rig=Resources.LoadAll<Texture2D>(path)[0];
            Require(rig.width==64&&rig.height==72,path+" joint palette");
            foreach(var mesh in meshes)CheckContact(mesh,rig);
            if(i==8||i==10)CheckHandlebars(meshes[0].vertexCount>meshes[1].vertexCount?meshes[0]:meshes[1],rig);
            float min=100,max=-100;
            for(int f=0;f<rig.height;f++)for(int j=0;j<21;j++){
                var m=Matrix4x4.identity;
                for(int r=0;r<3;r++)m.SetRow(r,rig.GetPixel(j*3+r,f));
                Require(Abs(m.determinant-1)<.006f,path+" joint transform "+j);
                if(j==11&&f<48){
                    float z=m.MultiplyPoint3x4(Vector3.up*.1f).z;
                    min=Min(min,z);max=Max(max,z);
                }
            }
            Require(max-min>.35f,path+" ankle travel");
        }
        for(int i=37;i<=88;i++){
            string path="StreetModels/"+i;
            var pair=Resources.LoadAll<Mesh>(path);
            Require(pair.Length==2&&pair[0].vertexCount!=pair[1].vertexCount,path+" two distinct LODs");
            Require(Resources.Load<Texture2D>(path+"Color")&&Resources.Load<Texture2D>(path+"Surface"),path+" maps");
            foreach(var part in pair){
                var labels=new List<Vector4>();
                part.GetUVs(1,labels);
                Require(labels.Count==part.vertexCount,path+" missing animation stream");
                if(i==74){
                    var points=part.vertices;
                    int umbrella=0;
                    for(int k=0;k<points.Length;k++){
                        if(points[k].y>.47f||points[k].x>-.207f)continue;
                        umbrella++;
                        Require(labels[k].x==8&&labels[k].z==0,path+" detached umbrella "+points[k]);
                    }
                    Require(umbrella>4,path+" umbrella missing");
                }
                if(i==70||i==72){
                    int panels=0;
                    for(int k=0;k<labels.Count;k++){
                        var w=labels[k];
                        if(w.x==9&&w.y==17&&w.z>.12f&&w.z<.88f)panels++;
                    }
                    Require(panels>5,path+" missing shared coat panel");
                }
                if(i>=85){
                    if(i==87)Require(labels.Exists(v=>v.x==-1&&v.y>0&&v.z==2)&&
                        labels.Exists(v=>v.x==-1&&v.y<0&&v.z==2),path+" twin brush shafts");
                    Require(labels.Exists(v=>v.x>0&&v.y>0)&&labels.Exists(v=>v.x>0&&v.y<0),path+" wheel hubs");
                }else{
                    Require(labels.TrueForAll(v=>v.x>=0&&v.x<21&&v.y>=0&&v.y<21&&v.z>=0&&v.z<=1),path+" joints");
                    Require(labels.Exists(v=>v.x==11)&&labels.Exists(v=>v.x==19),path+" leg binding");
                }
            }
            if(i>=85)continue;
            CheckHead(i,path,pair);
            var poses=Resources.LoadAll<Texture2D>(path);
            Require(poses.Length==1&&poses[0].width==64&&poses[0].height==72,path+" pose table");
            if(i==52)foreach(var part in pair)CheckCane(part,poses[0]);
            for(int frame=0;frame<72;frame++)for(int bone=0;bone<21;bone++){
                var matrix=Matrix4x4.identity;
                for(int r=0;r<3;r++)matrix.SetRow(r,poses[0].GetPixel(bone*3+r,frame));
                Require(Abs(matrix.determinant-1)<.006f,path+" rigid skinning");
            }
        }
        Haven.CleaningChecks.Run();
        Debug.Log("Motion checks passed for 56 rigs and 12 street vehicles");
    }
}
