using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Isolated diagnostic camera. Use the shipping renderer, textures,
        // pivots and joint palette, including both model families.
        void ResidentDetailFlight(){
            var folder=Path.GetDirectoryName(Application.consoleLogPath);
            var set=new GameObject("Resident detail test");
            var lens=set.AddComponent<Camera>();
            lens.enabled=false;lens.cullingMask=1<<29;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.57f,.63f,.67f);
            lens.orthographic=true;lens.nearClipPlane=.12f;lens.farClipPlane=60;
            lens.transform.position=new Vector3(0,410,0);
            var target=new RenderTexture(1664,896,24){antiAliasing=4};
            var shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            lens.targetTexture=target;
            var old=RenderTexture.active;
            var props=new MaterialPropertyBlock();
            var display=new List<GameObject>();
            void Place(StreetModels.Model model,Vector4 state,Vector3 pos,float yaw,float scale=1){
                var fixture=new GameObject(model.near.name){layer=29};
                display.Add(fixture);fixture.transform.SetParent(set.transform,false);
                fixture.transform.localPosition=pos+Vector3.forward*20;
                fixture.transform.localRotation=Quaternion.Euler(0,yaw,0);
                fixture.transform.localScale=Vector3.one*scale;
                var renderer=fixture.AddComponent<MeshRenderer>();
                fixture.AddComponent<MeshFilter>().sharedMesh=model.near;
                renderer.sharedMaterial=model.material;
                props.SetFloat("_Studio",1);props.SetVector("_Stride",state);
                renderer.SetPropertyBlock(props);
            }
            void Capture(string name,float size){
                lens.orthographicSize=size;
                lens.Render();RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                shot.Apply();
                var data=shot.GetRawTextureData<byte>();int pixels=0,bad=0;
                for(int i=0;i<data.Length;i+=3){
                    if(data[i]>230&&data[i+1]<24&&data[i+2]>235)bad++;
                    if(data[i]<80&&data[i+1]<80&&data[i+2]<80)pixels++;
                }
                File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());
                if(bad>160||pixels<3500)throw new InvalidOperationException("Detail capture failed "+name+" "+pixels+" / "+bad);
                foreach(var go in display)go.SetActive(false);
                display.Clear();
                Debug.Log("Detail passed "+name+" magenta "+bad);
            }
            try{
                var library=view.streetLibrary;
                for(int k=0;k<3;k++){
                    for(int j=0;j<8;j++){
                        int id=k*8+j+1;
                        var m=library[8+j];
                        var motion=StreetModels.Resident(-1,id);
                        if(m.near.vertexCount<=m.far.vertexCount||Mathf.RoundToInt(motion.w)!=0)
                            throw new InvalidOperationException("Resident LOD "+j);
                        Place(m,motion,new Vector3((j-3.5f)*.78f,-.91f,0),175+k*15);
                    }
                    Capture("Wardrobe"+k,1.73f);
                }
                for(int range=0;range<2;range++){
                    if(range==1&&!CityKits.Active)continue;
                    for(int k=0;k<3;k++){
                        for(int j=0;j<(range==0?7:8);j++){
                            var model=range==0?library[j]:library.Fleet(j);
                            bool cargo=j==(range==0?6:7);
                            var state=k==0?Vector4.zero:cargo?new Vector4(k==1?.47f:1,0,0,4):CarDoors.Motion(k==1?1:-1);
                            var location=new Vector3((j%3-1)*5.1f,2.55f-3.36f*(j/3),0);
                            Place(model,state,location,cargo?15:k==2?235:125);
                            var go=display[display.Count-1];
                            go.transform.localRotation=Quaternion.Euler(-18,0,0)*go.transform.localRotation;
                        }
                        Capture("Doors"+range+"-"+k,4.99f);
                    }
                }
                Debug.Log("Detail finished");
            }finally{
                lens.targetTexture=null;RenderTexture.active=old;
                Destroy(set);Destroy(shot);target.Release();Destroy(target);
            }
        }
    }
}
