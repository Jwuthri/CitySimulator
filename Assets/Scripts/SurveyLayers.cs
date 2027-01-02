using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Transit
    {
        // Expose only accepted physical drivers from this frame. Scripted far
        // traffic has no comparable speed measurement and is deliberately omitted.
        internal int LaneSamples=>LocalTraffic&&lastSecond==CitySecond?bodyCount:0;
        internal StreetActor LaneSample(int i,out float pace){
            ref var b=ref moving[i];
            pace=Clamp01(b.driver.speed/Max(.001f,b.cruise));
            return b.driver.pose;
        }
    }

    public sealed partial class Mayor
    {
        readonly bool[] plainLayer=new bool[(int)Layer.Mobility+1];
        bool LayerExtras=>layer==Layer.Employment||layer==Layer.Education||layer==Layer.Noise||
            layer==Layer.Pollution||layer==Layer.Traffic;
        bool LayerArt=>!WatchOpen&&LayerExtras&&!plainLayer[(int)layer]&&tool==0&&detail<0&&housingLayer==0&&
            (panel==Panel.Layers||panel==Panel.None)&&!hideUI;
        const float ColumnRange=850;
        bool FieldLayer=>layer==Layer.Noise||layer==Layer.Pollution;
        Texture fieldTexture;
        Vector2[] fieldSum;
        Color32[] fieldTint;
        Mesh observationMesh;
        // CPU keeps the real accepted drivers and picking endpoints. The
        // vertex shader expands each record to the same seven arrow corners.
        struct LaneArrow { internal Vector4 origin,heading,color; }
        readonly List<LaneArrow> arrowData=new();
        GraphicsBuffer laneBuffer;
        // Frames between fixed steps can show the same accepted poses.
        // Compare the complete arrow data so camera and colour changes upload too.
        LaneArrow[] uploadedArrows;
        int uploadedCount;
        bool SameArrows(){
            if(uploadedCount!=arrowData.Count)return false;
            for(int i=0;i<uploadedCount;i++){
                var a=arrowData[i];
                ref var b=ref uploadedArrows[i];
                if(!a.origin.Equals(b.origin)||!a.heading.Equals(b.heading)||!a.color.Equals(b.color))return false;
            }
            return true;
        }
        Material laneInk;
        Bounds arrowBounds;
        bool StreamLanes=>!CityRendering.Reference&&SystemInfo.graphicsShaderLevel>=45&&SystemInfo.supportsComputeShaders;
        void DrawLaneBuffer(){
            if(!laneInk){
                laneInk=new Material(guideInk);
                laneInk.EnableKeyword("LANE_ARROWS");
            }
            if(laneBuffer==null||laneBuffer.count<arrowData.Count){
                laneBuffer?.Dispose();
                laneBuffer=new GraphicsBuffer(GraphicsBuffer.Target.Structured,NextPowerOfTwo(arrowData.Count),48);
                laneInk.SetBuffer("_Arrows",laneBuffer);
            }
            if(CityRendering.PriorEastFrame)laneBuffer.SetData(arrowData);
            else if(!SameArrows()){
                laneBuffer.SetData(arrowData);
                if(uploadedArrows==null||uploadedArrows.Length<arrowData.Count)uploadedArrows=new LaneArrow[laneBuffer.count];
                arrowData.CopyTo(uploadedArrows);
                uploadedCount=arrowData.Count;
            }
            var draw=new RenderParams(laneInk){camera=cam,worldBounds=arrowBounds,
                shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,arrowData.Count*9);
        }
        readonly Geo observationArt=new();
        struct Observation {
            public int id,value,capacity;
            public Vector3 from,to;
        }
        readonly List<Observation> observations=new();
        readonly HashSet<int> directionBins=new();
        int fieldCount;
        // Same ordered samples produce exactly the same RGBA field.
        // Retain the GPU texture through hide/show and layer refreshes.
        readonly List<(int id,int value)> fieldSamples=new();
        static readonly float[] exposureWeights=ExposureWeights();
        static float[] ExposureWeights(){
            var weights=new float[12];
            for(int d=0;d<weights.Length;d++)weights[d]=(12-d)/(12f*(1+d));
            return weights;
        }
        bool columnsDirty;
        Vector3 lastColumnFocus;
        float lastColumnRange;
        int markedObservation=-1;
        void ClearObservations(){
            fieldSamples.Clear();
            ReleaseExposure();
            if(observationMesh)Destroy(observationMesh);
            laneBuffer?.Dispose();laneBuffer=null;
            uploadedCount=0;
            if(laneInk)Destroy(laneInk);
            Shader.SetGlobalFloat("_FieldActive",0);
            Shader.SetGlobalFloat("_ColumnActive",0);
            observations.Clear();
        }
        void RebuildObservations(){
            markedObservation=-1;observations.Clear();columnsDirty=true;fieldCount=0;
            if(!LayerExtras||plainLayer[(int)layer]||housingLayer!=0||!FieldLayer)return;
            bool changed=CityRendering.Reference||!fieldTexture||fieldTexture is RenderTexture target&&!target.IsCreated();
            // Interpolate around each primary address once, irrespective of
            // lot area. Empty neighborhoods without samples remain uncolored.
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);
                var t=tiles[id];
                if(t.build>0||t.kind<Kind.Homes||t.lotParent!=0)continue;
                int value=t.pollution;
                if(layer==Layer.Noise){
                    if(!insights.TryGetValue(id,out var sample))continue;
                    value=sample.Mean;
                }
                var entry=(id,value);
                if(fieldCount==fieldSamples.Count){changed=true;fieldSamples.Add(entry);}
                else if(fieldSamples[fieldCount]!=entry){changed=true;fieldSamples[fieldCount]=entry;}
                fieldCount++;
            }
            if(fieldSamples.Count>fieldCount){
                changed=true;fieldSamples.RemoveRange(fieldCount,fieldSamples.Count-fieldCount);
            }
            if(changed){
                bool gpu=GpuExposure();
                if(!gpu||CityRendering.Measure){
                    ComputeFieldColors();
                    if(gpu)CheckExposure((RenderTexture)fieldTexture);
                    else{
                        if(!fieldTexture)fieldTexture=new Texture2D(N,N,TextureFormat.RGBA32,false,true){
                            name="Neighborhood exposure",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                        var texture=(Texture2D)fieldTexture;
                        texture.SetPixelData(fieldTint,0);texture.Apply(false);
                    }
                }
            }
            Shader.SetGlobalTexture("_NeighborhoodField",fieldTexture);
        }
        void ComputeFieldColors(){
            fieldSum??=new Vector2[Count];fieldTint??=new Color32[Count];
            System.Array.Clear(fieldSum,0,Count);
            foreach(var (id,value) in fieldSamples){
                int cx=id%N,cz=id/N;
                for(int z=Max(0,cz-3);z<=Min(N-1,cz+3);z++)
                    for(int x=Max(0,cx-3);x<=Min(N-1,cx+3);x++){
                        int d=(x-cx)*(x-cx)+(z-cz)*(z-cz);
                        if(d>=12)continue;
                        float w=exposureWeights[d];
                        fieldSum[Index(x,z)]+=new Vector2(w*value,w);
                    }
            }
            for(int i=0;i<Count;i++){
                var m=fieldSum[i];
                if(m.y<=0){fieldTint[i]=default;continue;}
                float f=Clamp(m.x/m.y*.05f-.5f,0,4);
                int n=(int)f;
                var c=Color32.Lerp(Solid(PollutionScale[n]),Solid(PollutionScale[Min(4,n+1)]),f-n);
                c.a=(byte)RoundToInt(209*Clamp01(m.y*3));fieldTint[i]=c;
            }
        }
        void AddColumn(int id,int score,int capacity){
            if(capacity<=0)return;
            var p=SearchPosition(id);
            if((p-focus).sqrMagnitude>Max(330,distance*2.5f)*Max(330,distance*2.5f))return;
            // One percentage point always equals 0.36 m. The foot and cap
            // remain visible on a zero reading and in the overhead view.
            var end=p+Vector3.up*(score*.36f);
            Color32 color=Solid(layer==Layer.Education?CareScale[score<100?2:1]:ValueScale[BandIndex(score)]);
            // A cool foot, two tones on adjacent faces and a narrow rim
            // keep columns distinguishable over buildings in the same band.
            void Face(Vector3 a,Vector3 b,float weight){
                var top=Color32.Lerp(GuideNavy,color,weight);
                observationArt.Quad(p+a,p+b,end+b*.84f,end+a*.84f,GuideNavy,GuideNavy,top,top);
            }
            var x=Vector3.right*1.85f;var z=Vector3.forward*1.85f;
            if(score>0){
                Face(x-z,x+z,.52f);Face(x+z,z-x,.84f);
                Face(z-x,-x-z,.52f);Face(-x-z,x-z,.84f);
            }
            observationArt.Box(end+Vector3.up*.23f,new Vector3(4.3f,.49f,4.3f),GuideNavy);
            observationArt.Box(end+Vector3.up*.83f,new Vector3(3.94f,.73f,3.94f),color);
            observationArt.Box(end+Vector3.up*1.32f,new Vector3(3.45f,.25f,3.45f),GuideIce);
            observations.Add(new Observation{id=id,value=score,capacity=capacity,from=p,to=end});
        }
        void RebuildColumns(){
            observationArt.Clear();observations.Clear();
            lastColumnFocus=focus;lastColumnRange=distance;columnsDirty=false;
            if(layer==Layer.Employment){
                foreach(var pair in insights)AddColumn(pair.Key,pair.Value.Score(layer),pair.Value.count);
            }else if(educationView!=0)for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(educationView==2){
                    if(t.kind!=Kind.Homes||t.people==0||(SearchPosition(id)-focus).sqrMagnitude>Mathf.Pow(Max(330,distance*2.5f),2))continue;
                    var p=sim.HomeLessons(id);
                    AddColumn(id,p.Percent,p.children);continue;
                }
                if(t.kind!=Kind.School||t.build!=0)continue;
                int capacity=Catalog.Posts(t);
                AddColumn(id,Clamp(100*t.jobs/Max(1,capacity),0,100),capacity);
            }
            observationArt.Write(observationMesh);
        }
        void DrawLaneSamples(){
            observationArt.Clear();observations.Clear();directionBins.Clear();arrowData.Clear();
            bool stream=StreamLanes;
            for(int i=0;i<traffic.LaneSamples;i++){
                var a=traffic.LaneSample(i,out float speed);
                if((uint)a.Tile>=Count||tiles[a.Tile].kind!=Kind.Road||a.Forward.sqrMagnitude<.25f)continue;
                var f=a.Forward.normalized;
                var p=a.Position+Vector3.up*2.3f;
                if(!motion){
                    // Hold one arrow in the same place on each approach.
                    int dir=RoundToInt(Atan2(f.x,f.z)*2/PI)&3;
                    if(!directionBins.Add(a.Tile*4+dir))continue;
                    var center=Pos(a.Tile%N,a.Tile/N);
                    p-=f*Vector3.Dot(p-center,f);
                }
                var ink=speed<.08f?GuideRed:speed<.58f?GuideSun:GuideIce;
                Vector3 tip=p+f*3.6f,tail=p-f*(motion?1.5f+speed*2:3f);
                if(stream){
                    if(arrowData.Count==0)arrowBounds=new Bounds(p,Vector3.zero);
                    else arrowBounds.Encapsulate(p);
                    arrowData.Add(new LaneArrow{
                        origin=new Vector4(p.x,p.y,p.z,motion?1.5f+speed*2:3f),
                        heading=f,color=(Color)ink});
                }else{
                    var side=Vector3.Cross(Vector3.up,f).normalized;
                    observationArt.Quad(tail-side*.44f,tail+side*.44f,p+side*.44f+f,p-side*.44f+f,ink);
                    observationArt.Tri(p+f-side*1.8f,tip,p+f+side*1.8f,ink);
                }
                observations.Add(new Observation{id=a.Tile,value=RoundToInt(100*speed),from=tail,to=tip});
            }
            if(stream)arrowBounds.Expand(8);
            else observationArt.Write(observationMesh);
        }
        void DrawLayerArt(){
            markedObservation=-1;
            Shader.SetGlobalFloat("_FieldActive",LayerArt&&FieldLayer&&fieldCount>0?1:0);
            bool visible=LayerArt&&!FieldLayer&&guideInk&&!InsideView&&!RegionActive;
            bool columns=visible&&layer!=Layer.Traffic&&distance<=ColumnRange;
            Shader.SetGlobalFloat("_ColumnActive",columns?1:0);
            if(!visible)return;
            if(layer!=Layer.Traffic&&!columns){observations.Clear();columnsDirty=true;return;}
            if(!observationMesh){observationMesh=new Mesh{name="Survey map samples"};observationMesh.MarkDynamic();}
            if(layer==Layer.Traffic)DrawLaneSamples();
            else if(columnsDirty||(lastColumnFocus-focus).sqrMagnitude>Max(400f,distance*distance*.16f)||
                Abs(distance-lastColumnRange)>Max(20,lastColumnRange*.25f))RebuildColumns();
            if(observations.Count==0)return;
            if(layer==Layer.Traffic&&arrowData.Count>0)DrawLaneBuffer();
            else Graphics.DrawMesh(observationMesh,Matrix4x4.identity,guideInk,0,cam,0,null,ShadowCastingMode.Off,false);
            if(panel!=Panel.Layers||OverHud(Input.mousePosition))return;
            markedObservation=PickObservation(Input.mousePosition);
        }
        int PickObservation(Vector2 at){
            int best=-1;
            float limit=Max(8,9*scale);limit*=limit;
            for(int i=0;i<observations.Count;i++){
                var o=observations[i];
                Vector3 a=cam.WorldToScreenPoint(o.from),b=cam.WorldToScreenPoint(o.to);
                if(a.z<=0||b.z<=0)continue;
                Vector2 start=a,d=b-a,q=at-start;
                float diff=(q-d*Clamp01(Vector2.Dot(q,d)/Max(.01f,d.sqrMagnitude))).sqrMagnitude;
                if(diff<limit){best=i;limit=diff;}
            }
            return best;
        }
        int trafficAlert;
        void ObservationLegend(float x,float y,float width){
            if(WatchOpen||!LayerExtras||housingLayer!=0||detail>=0||panel!=Panel.None&&panel!=Panel.Layers)return;
            string mode=FieldLayer?"Heat field":layer==Layer.Traffic?"Flow":"Columns";
            Card(R(x,y-47,width,43),10);
            bool on=!plainLayer[(int)layer];
            if(Button(R(x+6,y-41,108,31),on?mode:"Lots only",on)){
                plainLayer[(int)layer]=on;
                if(layer==Layer.Education)educationView=on?0:1;
                RebuildObservations();return;
            }
            if(layer==Layer.Traffic&&traffic.Conditions.Count>0){
                var conditions=traffic.Conditions;
                var alert=conditions.At(trafficAlert);
                Txt(R(x+122,y-42,width-242,33),alert.Label,12,alert.wait>0?Gold:Pearl,true);
                if(Button(R(x+width-117,y-41,111,31),$"Find {trafficAlert%conditions.Count+1}/{conditions.Count}  ›")){
                    FocusLimit(alert.id);
                    trafficAlert=(trafficAlert+1)%conditions.Count;
                }
                return;
            }
            trafficAlert=0;
            string text=layer==Layer.Education&&educationView==0?"Ground · school reach":!on?"Show "+mode.ToLowerInvariant()+" with the lot colors":
                FieldLayer?$"{fieldCount:N0} samples   ·   Smoothed within 55 m":
                layer==Layer.Traffic?!traffic.LocalTraffic?(fastDays?"Turn off Fast days for measured traffic":"Zoom closer for measured traffic"):
                $"{observations.Count} arrows   ·   White fast / amber slow / red stop":
                distance>ColumnRange?"Zoom closer for individual columns":
                layer==Layer.Education?educationView==1?"Filled / rated posts · 0–100% ↑":"Lessons / child age 6–17 · 0–100% ↑":"Jobs or working adults   ·   0–100% = 0–36 m";
            Txt(R(x+126,y-42,width-132,33),text,13,Pearl,true);
        }
        string LessonTip(int id){
            var p=sim.HomeLessons(id);
            return p.children==0?"No school-age children":$"{p.units/(double)Career.Unit:0.##} lessons / {p.children} · {p.waiting} waiting · {p.outside} out";
        }
        bool ObservationTip(){
            if(!LayerArt||(uint)markedObservation>=observations.Count||OverHud(Input.mousePosition))return false;
            var o=observations[markedObservation];
            string source=layer==Layer.Traffic?"Observed vehicle   ·   % of cruise speed":
                layer==Layer.Education?educationView==2?LessonTip(o.id):$"{tiles[o.id].jobs} / {o.capacity} school posts filled":
                insights[o.id].Note(layer,tiles[o.id]);
            float x=Clamp(mouseUI.x+20,10,W-302),y=Clamp(mouseUI.y+17,75,H-262);
            Fill(R(x,y,288,66),Solid(0x0d2232,249),9);
            Txt(R(x+13,y+5,184,27),Location(o.id),14,White,true);
            Txt(R(x+190,y+5,86,27),o.value+"%",15,Mint,true,2);
            Txt(R(x+13,y+32,265,27),source,13,Pearl);
            return true;
        }
    }
}
