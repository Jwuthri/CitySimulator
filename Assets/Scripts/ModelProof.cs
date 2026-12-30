using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A test-only contact sheet. One real non-placeholder slot per contract,
        // with a unique flat ID and no scene camera, materials, shadows or thumbnails.
        int ModelProof(string dir,bool render){
            if(!CityKits.Active){Debug.LogError("Azure13 model bank unavailable");return 0;}
            var contracts=CityKits.Installed.OrderBy(k=>k.name,StringComparer.Ordinal).ToArray();
            int side=Mathf.CeilToInt(Mathf.Sqrt(contracts.Length)),size=side*112;
            var geometry=new List<Mesh>();
            var previous=RenderTexture.active;
            RenderTexture target=null;
            Material mat=null;
            Texture2D capture=null;
            using var command=new CommandBuffer{name="Model ID proof"};
            try{
                if(render){
                    mat=new Material(Resources.Load<Shader>("SurveyID"));
                    target=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                    command.SetRenderTarget(target);
                    command.ClearRenderTarget(false,true,Color.black);
                }
                string[] slots=new string[contracts.Length];
                var placements=new FrontageAudit();
                int[] vertices=new int[contracts.Length],pixels=new int[contracts.Length+1];
                for(int i=0;i<contracts.Length;i++){
                    var kit=contracts[i];
                    var pair=kit.parts.Where(p=>!p.Key.EndsWith("~")&&p.Value.triangles.Length>=6)
                        .OrderByDescending(p=>p.Value.triangles.Length).ThenBy(p=>p.Key,StringComparer.Ordinal).FirstOrDefault();
                    if(pair.Value==null)continue;
                    slots[i]=pair.Key;
                    var g=new Geo{survey=placements};
                    if(kit.name.StartsWith("prop/")||kit.name.StartsWith("fence/")){
                        slots[i]="0";g.Prop(kit.name,Vector3.zero,0,2,2,2);
                    }else g.KitPart(pair.Value,Vector3.zero,Vector3.one);
                    vertices[i]=g.Count;
                    if(!render||g.Count==0)continue;
                    var mesh=g.Bake();geometry.Add(mesh);
                    var b=mesh.bounds;
                    var center=new Vector3((i%side+.5f)*2/side-1,1-(i/side+.5f)*2/side,0);
                    float scale=1.85f/(side*Mathf.Max(.001f,b.size.magnitude));
                    var m=Matrix4x4.TRS(center,Quaternion.Euler(25,34,0),Vector3.one*scale)*Matrix4x4.Translate(-b.center);
                    var props=new MaterialPropertyBlock();
                    props.SetVector("_Marker",new Vector4((i+1)/255f,((i*71)%196+60)/255f,((i*31)%146+110)/255f,1));
                    command.DrawMesh(mesh,m,mat,0,0,props);
                }
                if(render){
                    Graphics.ExecuteCommandBuffer(command);
                    RenderTexture.active=target;
                    capture=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
                    capture.ReadPixels(new Rect(0,0,size,size),0,0);capture.Apply();
                    foreach(var c in capture.GetPixels32())if(c.r>0&&c.r<pixels.Length)pixels[c.r]++;
                    File.WriteAllBytes(Path.Combine(dir,"ObjectIDs.png"),capture.EncodeToPNG());
                }
                using var file=new StreamWriter(Path.Combine(dir,"Contracts.csv"));
                file.WriteLine("id,family,slot,vertices,isolated_pixels,scope,isolated_prop_placements,near_lot_prop_placements");
                int proven=0;
                for(int i=0;i<contracts.Length;i++){
                    string scope=slots[i]==null?"no usable triangles":vertices[i]==0?"empty geometry":!render?"geometry only":
                        pixels[i+1]==0?"no pixels":"isolated draw";
                    if(vertices[i]>0&&(!render||pixels[i+1]>0))proven++;
                    string key=contracts[i].name;
                    bool prop=key.StartsWith("fence/")||key.StartsWith("prop/");
                    string staged=prop?placements.placedProps.GetValueOrDefault(key).ToString():"";
                    string candidate=prop&&proofProps!=null?proofProps.GetValueOrDefault(key).ToString():"";
                    file.WriteLine($"{i+1},{contracts[i].name},{slots[i]},{vertices[i]},{(render?pixels[i+1].ToString():"")},{scope},{staged},{candidate}");
                }
                Debug.Log($"Azure13 model proof {proven}/{contracts.Length} · object IDs {render}");
                return proven;
            }finally{
                RenderTexture.active=previous;
                if(target)RenderTexture.ReleaseTemporary(target);
                if(capture)Destroy(capture);
                if(mat)Destroy(mat);
                foreach(var mesh in geometry)Destroy(mesh);
            }
        }
    }
}
