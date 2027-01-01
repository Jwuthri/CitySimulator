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
            void Place(StreetModels.Model model,Vector4 state,Vector3 pos,float yaw,float scale=1,bool knit=false){
                var fixture=new GameObject(model.near.name){layer=29};
                display.Add(fixture);fixture.transform.SetParent(set.transform,false);
                fixture.transform.localPosition=pos+Vector3.forward*20;
                fixture.transform.localRotation=Quaternion.Euler(0,yaw,0);
                fixture.transform.localScale=Vector3.one*scale;
                var renderer=fixture.AddComponent<MeshRenderer>();
                fixture.AddComponent<MeshFilter>().sharedMesh=model.near;
                renderer.sharedMaterial=model.material;
                props.SetFloat("_Studio",knit?2:1);props.SetVector("_Stride",state);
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
                foreach(string property in new[]{"_Garment","_Tailoring","_ClothFit","_ArmFit","_FaceFit","_Eyes","_SkinFit","_GaitAge","_Cane"}){
                    for(int i=8;i<StreetModels.CastEnd;i++){
                        if(i>=16&&i<StreetModels.CastStart)continue;
                        var m=library[i];
                        bool scalar=property=="_GaitAge"||property=="_Cane";
                        if(!m.material.HasProperty(property)||!m.bodyMaterial.HasProperty(property)||
                           (scalar?m.material.GetFloat(property)!=m.bodyMaterial.GetFloat(property):
                            m.material.GetVector(property)!=m.bodyMaterial.GetVector(property)))
                            throw new InvalidOperationException("LOD mismatch "+i+" "+property);
                    }
                }
                Debug.Log("Detail matched materials across 56 resident rigs");
                // Last batch contains the nearest person. Ranking must be
                // global and must reset when the camera moves away.
                var sampleCounts=new int[TransitModels.Count];
                var sampleMatrices=new Matrix4x4[TransitModels.Count][];
                for(int i=0;i<8;i++){
                    int slot=TransitModels.Riders+i;
                    sampleCounts[slot]=4;
                    var row=sampleMatrices[slot]=new Matrix4x4[4];
                    for(int j=0;j<4;j++)row[j]=Matrix4x4.Translate(Vector3.forward*(32-i*4-j)*.42f);
                }
                float originalBudget=library.streetBudget;
                foreach(float level in new[]{1f,.48f}){
                    library.streetBudget=level;
                    library.RankPortraits(Vector3.zero,sampleMatrices,sampleCounts,null);
                    int limit=level==1?20:12;
                    for(int j=0;j<32;j++)if(library.Featured(j/4,j%4)!=(j>=32-limit))
                        throw new InvalidOperationException("Portrait rank "+j);
                    Debug.Log("Portrait budget "+library.PortraitCount+" of 32, nearest first");
                }
                library.streetBudget=originalBudget;
                library.RankPortraits(Vector3.back*30,sampleMatrices,sampleCounts,null);
                if(library.PortraitCount!=0||library.Featured(7,3))throw new InvalidOperationException("Stale portraits");
                if(Transit.PassOffset(Vector3.forward,Vector3.forward,Vector3.back,1.3f,1.2f)<=0||
                   Transit.PassOffset(Vector3.forward*.4f,Vector3.forward,Vector3.forward,1.5f,.65f)>=0||
                   Transit.PassOffset(Vector3.forward+Vector3.up*3,Vector3.forward,Vector3.back,1,1)!=0||
                   Transit.PassOffset(Vector3.forward,Vector3.forward,Vector3.forward,1,1)!=0||
                   Transit.EasePass(.41f,-.41f,.016f)<.38f||Transit.EasePass(.01f,0,.02f)!=0||
                   Transit.EasePass(0,.6f,.05f)<=0||Transit.EasePass(.1f,.4f,0)!=.1f||
                   Transit.PickupRank(2.25f,4)!=2||Transit.PickupRank(1.98f,4)!=1||
                   Transit.PickupRank(.75f,4)!=0)
                    throw new InvalidOperationException("Passing or pickup queue spacing");
                Debug.Log("Passing and pickup queue checks passed");
                for(int phase=0;phase<3;phase++){
                    float u=phase*.5f;
                    for(int pair=0;pair<2;pair++)for(int k=0;k<2;k++){
                        int side=k*2-1;
                        var a=new StreetActor{Id=17+k,Partner=18-k,PickupProgress=u,
                            Activity=pair==0?StreetActivity.Handshake:StreetActivity.Embrace};
                        Vector4 gesture=Transit.Interaction(a,1.2,default);
                        Place(library[k==0?49:37],StreetModels.Dress(gesture,a.Id),
                            new Vector3((pair-.5f)*1.74f+side*(.57f-.161f*u),-.91f,0),-side*90);
                    }
                    Capture("Greetings"+phase,1.071f);
                }
                // Check successive mouth poses on a fixed cast, independent
                // of variable simulation and render clock rates.
                for(int phase=0;phase<2;phase++){
                    Shader.SetGlobalFloat("_StreetSeconds",phase==0?1.73f:1.0f);
                    for(int k=0;k<4;k++){
                        int id=k==0?8:k==1?38:k==2?58:77;
                        var actor=library[id];
                        var fit=actor.material.GetVector("_FaceFit");
                        Place(actor,StreetModels.Dress(new Vector4(.03f,phase==0?0:-.68f,.04f,-3),23),
                            new Vector3((k-1.5f)*.308f,-fit.y-ResidentEyes.Fit(id).z*.001f+.024f,0),170+7*k);
                    }
                    Capture("Dialogue"+phase,.336f);
                }
                int[] bags={8,58,57,55};
                for(int k=0;k<bags.Length;k++){
                    var actor=library[bags[k]];
                    var labels=new List<Vector4>();actor.near.GetUVs(1,labels);
                    if(!labels.Exists(v=>v.w==94&&v.x==2))throw new InvalidOperationException("Bag binding "+bags[k]);
                    Place(actor,new Vector4(.175f,0,1,(113+k*2)/16384f),
                        new Vector3((k-1.5f)*.691f,-1.15f,0),k==3?145:k*22);
                }
                Capture("Commuters",.776f);
                int[] fitting={57,37,69,73};
                for(int k=0;k<fitting.Length;k++){
                    var actor=library[fitting[k]];
                    var tags=new List<Vector4>();actor.near.GetUVs(1,tags);
                    if((k>=2)!=tags.Exists(v=>v.w==74))throw new InvalidOperationException("Jacket fastening "+fitting[k]);
                    Place(actor,StreetModels.Resident(k*11+3,23),
                        new Vector3((k-1.5f)*.632f,-1.09f,0),172+6*k);
                }
                Capture("Fittings",.728f);
                int[] winter={8,37,50,63};
                for(int k=0;k<4;k++){
                    var actor=library[winter[k]];
                    float h=actor.far.bounds.max.y-.05f;
                    Place(actor,StreetModels.Dress(new Vector4(.085f,-.47f,.08f,-3),34+k),
                        new Vector3((k-1.5f)*.51f,-.846f*h,0),137+21*k,1,true);
                }
                Capture("Knitwear",.553f);
                for(int sample=0;sample<2;sample++){
                    Shader.SetGlobalFloat("_StreetSeconds",sample==0?1.32f:1.0f);
                    int[] cast=sample==0?new[]{49,58,37,67}:new[]{8,38,69,77};
                    for(int k=0;k<cast.Length;k++){
                        var actor=library[cast[k]];
                        if(!actor.material.HasProperty("_Portrait")||!actor.material.GetTexture("_Portrait")||
                           !actor.near.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2))
                            throw new InvalidOperationException("Missing portrait "+cast[k]);
                        float h=actor.far.bounds.max.y-.05f;
                        Place(actor,StreetModels.Dress(new Vector4(.085f,-.48f,.08f,-3),17+k+sample*6),
                            new Vector3((k-1.5f)*.48f,-.895f*h,0),167+9*k);
                    }
                    Capture("Faces"+sample,.491f);
                }
                // The front view cannot catch projection across cheeks, hair
                // edges or the profile of a helmet. Include a side view too.
                foreach(float yaw in new[]{180f,125f}){
                    for(int k=0;k<4;k++){
                        int id=k==0?8:k==1?38:k==2?69:77;
                        var actor=library[id];
                        var fit=actor.material.GetVector("_FaceFit");
                        var detail=actor.material.GetTexture("_Complexion");
                        if(!detail||detail.width!=1536||detail.height!=1024||
                            actor.material.GetVector("_SkinFit").x!=Complexion.Mouth(id))
                            throw new InvalidOperationException("Facial detail atlas "+id);
                        Place(actor,StreetModels.Dress(new Vector4(0,0,0,-3),23),
                            new Vector3((k-1.5f)*.277f,-fit.y-ResidentEyes.Fit(id).z*.001f+.023f,0),yaw);
                    }
                    Capture(yaw==180?"Skin":"Profile",.298f);
                }
                // Same scan, expression, pose and cast. Only the simulated
                // resident age changes between these four portraits.
                for(int k=0;k<4;k++){
                    const int id=8;
                    var actor=library[id];
                    var fit=actor.material.GetVector("_FaceFit");
                    var pose=StreetModels.Dress(new Vector4(0,0,0,-3),23);
                    int age=21+18*k;
                    pose.w+=StreetModels.Maturity(age);
                    Place(actor,pose,new Vector3((k-1.5f)*.258f,-fit.y-ResidentEyes.Fit(id).z*.001f+.024f,0),171);
                }
                Capture("AgeProgression",.284f);
                // Inspect all head materials at portrait distance. A detached
                // missing eye is easy to miss in full-length cast captures.
                for(int group=0;group<14;group++){
                    for(int k=0;k<4;k++){
                        int index=group*4+k;
                        int id=index<8?8+index:37+index-8;
                        var actor=library[id];
                        var fit=actor.material.GetVector("_FaceFit");
                        var eyes=ResidentEyes.Fit(id);
                        if(!actor.material.GetTexture("_Portrait")||fit.y<=0||eyes.x<=eyes.y)
                            throw new InvalidOperationException("Portrait fit "+id);
                        Place(actor,StreetModels.Dress(new Vector4(0,0,0,-3),23),
                            new Vector3((k-1.5f)*.39f,-fit.y-eyes.z*.001f+.035f,0),180);
                    }
                    Shader.SetGlobalFloat("_StreetSeconds",1.0f);
                    Capture("Portrait"+group,.409f);
                }
                for(int k=0;k<4;k++){
                    var actor=library[52];
                    Place(actor,StreetModels.Dress(new Vector4((k*12+.5f)/72,0,1,0),22),
                        new Vector3((k-1.5f)*.84f,-.87f,0),138);
                }
                Capture("Cane",1.04f);
                for(int k=0;k<4;k++){
                    int model=k==0?39:k==1?70:k==2?72:74;
                    var actor=library[model];
                    if(actor.material.GetVector("_Tailoring").x!=1||
                       actor.bodyMaterial.GetVector("_Garment")!=actor.material.GetVector("_Garment"))
                        throw new InvalidOperationException("Garment mismatch "+model);
                    Place(actor,StreetModels.Resident(7+k*9,model),new Vector3((k-1.5f)*.799f,-.89f,0),142+16*k);
                }
                Capture("Outerwear",1.016f);
                for(int k=0;k<3;k++){
                    float t=.5f*k;
                    Place(library[37],StreetModels.Dress(new Vector4(.15f,.052f,t,-10),31),
                        new Vector3(-1.19f,-.83f,0),115);
                    Place(library[49],StreetModels.Dress(new Vector4(.09f,.113f,t*.7f-.35f,-9),4),
                        new Vector3(-.42f,-.83f,0),146);
                    Place(library[69],StreetModels.Dress(new Vector4(.14f,t,.15f*t,-11),17),
                        new Vector3(.386f,-.83f,0),144);
                    Place(library[8],StreetModels.Resident(7+k*11,20),new Vector3(1.161f,-.83f,0),192);
                    Capture("StreetPoses"+k,1.017f);
                }
                foreach(bool shoes in new[]{false,true}){
                    for(int k=0;k<3;k++){
                        var actor=library[k==0?14:k==1?52:69];
                        float y=shoes?.14f:actor.material.GetFloat("_Height")*.49f;
                        Place(actor,StreetModels.Dress(new Vector4(.132f,0,1,0),21+k),
                            new Vector3((k-1)*.57f,-y,0),135+15*k);
                    }
                    Capture(shoes?"Shoes":"Cuffs",.47f);
                }
                for(int j=0;j<3;j++){
                    float frame=(j*13+.5f)/72;
                    Place(library[49],StreetModels.Dress(new Vector4(frame,1,1,6),22),new Vector3(1.292f,-.87f,0),180);
                    Place(library[58],StreetModels.Dress(new Vector4(frame,-1,1,6),3),new Vector3(.448f,-.87f,0),180);
                    Place(library[37],StreetModels.Dress(new Vector4(frame,0,1,9),51),new Vector3(-.434f,-.87f,0),135);
                    Place(library[67],StreetModels.Dress(new Vector4(frame,.22f,1,8),17),new Vector3(-1.21f,-.87f,0),154);
                    Capture("Pavement"+j,1.06f);
                }
                for(int k=0;k<3;k++){
                    // Sample both ends and the midpoint of a real interaction.
                    float phase=.975f+k*.009f;
                    for(int side=0;side<2;side++){
                        int dir=side==0?1:-1;
                        var cashier=new StreetActor{Id=11+side,Partner=12-side,PickupProgress=phase,
                            Activity=side==0?StreetActivity.Cashier:StreetActivity.Checkout};
                        var parent=new StreetActor{Id=51+side,Partner=52-side,GardenStop=true,PickupProgress=k==1?2:k==0?1:4,
                            Activity=side==0?StreetActivity.Escort:StreetActivity.School};
                        var pose=Transit.Interaction(cashier,0,default);
                        Place(library[side==0?81:37],StreetModels.Dress(pose,side==0?0:12),new Vector3(-.94f-dir*.49f,-.87f,0),dir*90);
                        pose=Transit.Interaction(parent,0,new Vector4(0,0,0,-3));
                        Place(library[side==0?39:59],StreetModels.Dress(pose,51+side),new Vector3(.94f-dir*.45f,-.87f,0),dir*90);
                    }
                    Capture("Exchange"+k,1.06f);
                }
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
                for(int group=1;group<=6;group++){
                    for(int j=0;j<8;j++){
                        int model=37+(group-1)*8+j;
                        var m=library[model];
                        if(!m.skeleton||m.near.vertexCount<=m.far.vertexCount)
                            throw new InvalidOperationException("Missing resident rig "+model);
                        Place(m,StreetModels.Resident(-1,model),new Vector3((j-3.5f)*.84f,-.91f,0),178);
                    }
                    Capture("Cast"+group,1.84f);
                }
                for(int row=0;row<2;row++){
                    for(int j=0;j<8;j++){
                        int index=row==0?37+j:53+j;
                        Place(library[index],StreetModels.Resident(j*6,index),new Vector3((j-3.5f)*.84f,-.91f,0),138);
                    }
                    Capture("Walk"+row,1.84f);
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
                for(int j=0;j<4;j++){
                    var model=j==2?library.Fleet(3):library[j==3?2:4];
                    Vector4 pose=j==0?new Vector4(Mathf.Cos(1.1f),Mathf.Sin(1.1f),0,7):CarDoors.Motion(1,true);
                    Place(model,pose,new Vector3((j%2-.5f)*5.35f,.61f-2.8f*(j/2),0),j==0?-22:117);
                    var go=display[display.Count-1];
                    go.transform.localRotation=Quaternion.Euler(-15,0,0)*go.transform.localRotation;
                }
                Capture("Pickup",3.2f);
                for(int j=0;j<4;j++){
                    var here=new Vector3((j%2-.5f)*5.14f,.36f-(j/2)*3.21f,0);
                    var facing=99f;
                    Place(library[85+j],new Vector4(1,0,0,-1),here,facing);
                    if(j==2)continue;
                    var seat=StreetModels.RiderFit(Matrix4x4.TRS(here,Quaternion.Euler(0,facing,0),Vector3.one),j);
                    var rider=StreetModels.Resident(48,131+j);
                    if(j<2)rider.w+=5;
                    Place(library.Citizen(j,131+j),rider,seat.GetColumn(3),facing);
                }
                Capture("TwoWheels",3.27f);
                Debug.Log("Detail finished");
            }catch(Exception problem){
                Debug.LogException(problem);Application.Quit(1);
            }finally{
                lens.targetTexture=null;RenderTexture.active=old;
                Destroy(set);Destroy(shot);target.Release();Destroy(target);
            }
        }
    }
}
