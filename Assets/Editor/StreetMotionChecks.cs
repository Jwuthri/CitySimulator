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
            var rig=Resources.LoadAll<Texture2D>(path)[0];
            Require(rig.width==64&&rig.height==72,path+" joint palette");
            foreach(var mesh in meshes)CheckContact(mesh,rig);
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
        Debug.Log("Motion checks passed for eight rigs and eight vehicles");
    }
}
