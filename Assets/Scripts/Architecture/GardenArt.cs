using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using P = Haven.GardenPlan;

namespace Haven
{
    internal readonly partial struct Lot
    {
        internal void GardenDesign(P plan,bool preview=false){
            float yaw=g.yaw;g.yaw=0;
            for(int i=0;i<plan.cells.Length;i++){
                var p=plan.Local(i);float x=p.x,z=p.z;
                int key=plan.Item(i);
                if(key==P.Outside){
                    if(preview&&!plan.traced)Top(x,.055f,z,3.97f,3.97f,C(0x647858));
                    continue;
                }
                if(key>=P.Berm){
                    float y=.085f;
                    Vector3 a=V(x-2,y+plan.Corner(i,-1,-1),z-2),b=V(x-2,y+plan.Corner(i,-1,1),z+2);
                    Vector3 c=V(x+2,y+plan.Corner(i,1,1),z+2),d=V(x+2,y+plan.Corner(i,1,-1),z-2);
                    var peak=V(x,y+plan.Height(i),z);
                    g.Tri(a,b,peak,C(0x739754));g.Tri(b,c,peak,C(0x83a65b));
                    g.Tri(c,d,peak,C(0x789950));g.Tri(d,a,peak,C(0x72914d));
                    if(key==P.Knoll)Tree(x,z,4.6f,413+i,peak.y);
                }else if(preview||g.plants!=null)Top(x,.072f,z,4.003f,4.003f,Lawn);
                if(key==P.First+3||key==P.First+4){
                    Top(x,.092f,z,3.94f,3.94f,C(0x378887));
                    GardenDisc(V(x,.098f,z),1.78f,C(key==P.First+3?0xd48856:0xe0b453),Fine?20:8);
                }
                if(key>=P.First&&key<=P.First+2||key>=18&&key<=24){
                    Top(x,.095f,z,4,4,C(0x9c9281));
                    if(Fine)for(int col=0;col<4;col++)
                        g.Prop(P.Routes[0],p+V(col-1.5f,-.035f,0),0,.994f,.035f,4);
                }
                if(P.Paved(key)){
                    float span=key==P.Walk?1.5f:key==P.Wood?1.4f:key==P.Square?4:3;
                    var paving=key==P.Wood?Deck:key==P.Square?C(0xd1c2a6):C(0xe0cdad);
                    Top(x,.103f,z,key==P.Square?4:span,key==P.Square?4:span,paving);
                    int material=key==P.Gate?P.Broad:key;
                    if(Fine&&material>=1&&material<=3)
                        g.Prop(P.Routes[material-1],p-Vector3.up*.037f,0,span,.046f,span);
                    for(int side=0;side<4;side++){
                        int j=plan.Next(i,side);
                        if(!P.Paved(plan.Item(j))&&!(key==P.Gate&&plan.Edge(i)==side))continue;
                        Vector3 a=p+P.Dir(side);
                        bool horizontal=(side&1)==1;
                        if(Fine&&material>=1&&material<=3){
                            // The path exports include below-grade foundations.
                            // Flatten the footing so it meets the paved junction.
                            g.Prop(P.Routes[material-1],a-Vector3.up*.036f,horizontal?90:0,span,.046f,2.02f);
                        }else Top(a.x,.108f,a.z,horizontal?2:span,horizontal?span:2,paving);
                    }
                    if(key==P.Gate){
                        var edge=P.Dir(plan.Edge(i));
                        var side=new Vector3(edge.z,0,-edge.x);
                        if(plan.Closed(i)){
                            var bar=p+edge*1.72f+Vector3.up*.55f;
                            g.Box(bar,V(3.42f,.96f,.14f),Pine,plan.Edge(i)*90);
                            g.Beam(bar+side*1.56f+Vector3.up*.5f,bar-side*1.56f+Vector3.up*.5f,.08f,C(0xdf8757));
                        }
                        for(int s=-1;s<=1;s+=2){
                            var pole=p+edge*1.72f+side*(s*1.72f);
                            g.Box(pole+Vector3.up*.53f,V(.27f,1.06f,.27f),Pine);
                            g.Box(pole+Vector3.up*1.11f,V(.33f,.15f,.33f),Light);
                        }
                    }
                }else if(P.IsTree(key)){
                    bool dense=(plan.cells[i]&128)!=0;
                    for(int n=0;n<(dense?3:1);n++){
                        uint seed=Geo.Hash((uint)(413+i*13+79*n+plan.address));
                        uint roll=key==P.Fir?3u:key==P.Column?83u:key==P.Copper?97u:44u;
                        seed=(((seed>>8)/100*100+roll)<<8)|(seed&255);
                        Vector3 root=p;
                        if(dense){root.x+=n==0?-.92f:n==1?.93f:0;root.z+=n==2?1.03f:-.74f;}
                        MappedArt.Plant(g,root,(dense?3.1f:4.6f)+Pick(193+i+n,4)*.48f,seed,PlantingSite.Garden);
                    }
                }
                else if(key==P.Pond){
                    Top(x,.135f,z,4,4,C(0x35959c));
                    for(int d=0;d<4;d++)if(plan.Item(plan.Next(i,d))!=P.Pond){
                        var bank=p+P.Dir(d)*1.90f;
                        g.Box(bank+Vector3.up*.046f,V(.2f,.18f,4),Stone,90-d*90);
                        var lip=p+P.Dir(d)*1.72f;
                        g.Box(lip+Vector3.up*.028f,V(.14f,.01f,3.7f),C(0x71babc),90-d*90);
                    }
                    if(Fine)for(int j=-1;j<=1;j++)B(x+j*.46f,.145f,z+.36f*j,.48f,.012f,.037f,C(0x8bc8ca));
                }else if(key>=P.First&&key<P.Fir)GardenObject(key,p,plan.Rotation(i));
                if(plan.border==0)continue;
                for(int side=0;side<4;side++){
                    if(plan.Item(plan.Next(i,side))!=P.Outside||key==P.Gate&&side==plan.Edge(i))continue;
                    var pos=p+P.Dir(side)*1.86f;
                    float h=plan.border==2?1.65f:plan.border==1?.95f:1.17f;
                    if(!Fine||!g.Prop(P.Edges[plan.border],pos,90-side*90,plan.border<=2?.32f:.15f,h,4))
                        g.Box(pos+Vector3.up*h*.5f,V(.24f,h,4),plan.border<=2?Hedge:Stone,90-side*90);
                }
            }
            g.yaw=yaw;
        }

        void GardenObject(int k,Vector3 pos,int turn){
            var name=P.Keys[k-P.First];
            var model=CityKits.Find(name)?.Get("0");
            if(model!=null&&(Fine||model.triangles.Length<2000||k>=44&&k<=50)){
                var size=model.bounds.size;
                float scale=Min(1,3.52f/Max(.1f,Max(size.x,size.z)));
                if(k==P.First)scale=.82f;
                g.Prop(name,pos,turn,size.x*scale,size.y*scale,size.z*scale);
            }else if(P.Seating(k))g.Box(pos+Vector3.up*.23f,V(.67f,.45f,2),Deck,turn);
            else if(k==16||k==17)g.Box(pos+Vector3.up*1.9f,V(.14f,3.8f,.14f),Pine);
            else if(k>=18&&k<25){
                Top(pos.x,.14f,pos.z,3,3,Stone);Top(pos.x,.16f,pos.z,2.62f,2.62f,Pool);
            }else g.Blob(pos+Vector3.up*.47f,V(1.38f,.75f,1.38f),Hedge,157u);
        }
    }
    public sealed partial class HarborView
    {
        Mesh gardenPlants,gardenCursor;
        MeshRenderer botanicalPreview,brushPreview;
        PlantBatch parkBatch;
        internal void MoveBrush(P plan,int hot,int brush){
            if(hot<0){
                if(brushPreview)brushPreview.enabled=false;
                return;
            }
            if(!gardenCursor){
                gardenCursor=new Mesh{name="Garden brush"};
                statics.Add(gardenCursor);
                brushPreview=Materialize(gardenCursor,material,"Garden brush").GetComponent<MeshRenderer>();
                brushPreview.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var cursor=plan.Center+plan.Local(hot);
            var geo=studyGeo;geo.Clear();geo.origin=cursor;geo.urbanSurfaces=false;
            var colour=brush==P.Gate&&plan.Edge(hot)<0?C(0xfa725f,120):C(0x46ffe1,120);
            for(int s=-1;s<=1;s+=2){
                geo.Box(new Vector3(s*1.91f,.14f,0),new Vector3(.13f,.14f,3.9f),colour);
                geo.Box(new Vector3(0,.14f,s*1.91f),new Vector3(3.9f,.14f,.13f),colour);
            }
            geo.Write(gardenCursor);brushPreview.enabled=true;
        }
        void BeginPreviewPlants(Geo geo,int lod){
            // Share the planted district's species, density and turf shading.
            if(foliage){
                if(!gardenPlants){
                    gardenPlants=new Mesh{name="Preview planting"};gardenPlants.MarkDynamic();statics.Add(gardenPlants);
                    botanicalPreview=Materialize(gardenPlants,foliage,"Preview planting").GetComponent<MeshRenderer>();
                    // Only existing vegetation is cleared for a survey.
                    var properties=new MaterialPropertyBlock();
                    properties.SetFloat("_SurveyActive",0);
                    botanicalPreview.SetPropertyBlock(properties);
                }
                parkBatch??=new PlantBatch();
                parkBatch.Reset();parkBatch.Lod=lod;geo.plants=parkBatch;
            }
        }
        void UploadPreviewPlants(){
            if(botanicalPreview){
                botanicalPreview.enabled=parkBatch.Triangles>0;
                if(botanicalPreview.enabled)parkBatch.Upload(gardenPlants);
            }
        }
        internal void GardenPreview(Footprint box,Tile t,P plan,int hot,int brush){
            ShowDraft(plan.address,box.SizeTile(t,plan.address),true);draftGarden=plan;
            EnsurePlan();
            var geo=studyGeo;geo.Clear();geo.low=false;geo.origin=box.Center;geo.yaw=0;
            geo.urbanSurfaces=false;geo.scale=Vector3.one;
            BeginPreviewPlants(geo,0);
            try{new Lot(geo,plan.address,1).GardenDesign(plan,true);}
            finally{geo.plants=null;}
            UploadPreviewPlants();
            geo.Write(planMesh);
            planRenderer.sharedMaterial=material;planRenderer.enabled=true;
            MoveBrush(plan,hot,brush);
        }
    }
}
