using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A quick coverage check may temporarily replace an inspector or housing
        // view. Remember its source only until a different action is chosen.
        (Panel from,int lot,Layer overlay,int housing,int service,Layer prior,ProfilePage tab,BuildingStyle draft,bool savedView) beforeMap;
        void RememberMapOrigin(){
            beforeMap=(panel,selected,layer,housingLayer,detail,priorLayer,profile,draftStyle,compareStyle);
        }
        void DismissLayers(bool escape=false){
            var saved=beforeMap;
            Close();
            if(!compactHud){
                if(escape){layer=Layer.Natural;RefreshMap();}
                return;
            }
            layer=saved.overlay;
            if(saved.from==Panel.Housing){
                panel=Panel.Housing;housingLayer=saved.housing;
            }else if(saved.from==Panel.Inspect&&(uint)saved.lot<Count&&
                Footprint.Owner(tiles,saved.lot)==saved.lot&&tiles[saved.lot].kind!=Kind.Empty){
                InspectLot(saved.lot);
                if(panel==Panel.Inspect){
                    profile=saved.tab;
                    if(profile==ProfilePage.Architecture){finishLot=selected;draftStyle=saved.draft;compareStyle=saved.savedView;RefreshFinish();}
                    if(saved.service>=0){
                        detail=saved.service;priorLayer=saved.prior;
                        serviceRevision=-1;ReadSource();
                    }
                }
            }
            RefreshMap();
        }

        static readonly Layer[] LayerOrder={
            Layer.Natural,Layer.Zones,Layer.Traffic,Layer.Value,
            Layer.Pollution,Layer.Parks,Layer.Power,Layer.Water,Layer.Health,Layer.Education
        };
        static readonly int[] LayerIcons={34,21,1,6,7,20,4,9,8,5};
        static readonly string[] LayerHelp={
            "Choose a layer to explore the city.",
            "See how each lot is used.",
            "Find roads where traffic is queuing.",
            "Find homes without power.",
            "Find homes without water.",
            "Compare land values across the city.",
            "Find homes exposed to high pollution.",
            "Find homes outside clinic coverage.",
            "Find homes outside school coverage.",
            "Find homes beyond the reach of a park."
        };
        static readonly int[] ValueScale={0x8062ca,0x568ce6,0x36c5d3,0x5ae5a2,0xffdb64};
        static readonly int[] PollutionScale={0x54d5be,0xa5db76,0xffd35c,0xff884f,0xed416e};
        static readonly int[] TrafficScale={0x39ddab,0xa4df70,0xffc54a,0xff7747,0xf23862};
        static readonly int[] ServiceScale={0xff785e,0x42dec1};
        static readonly int[] UseScale={0x94aebe,0x63dd98,0x57b5ff,0xffb452,0xb1da55,0xe381a0,0x6cdae3,0xb88bff};
        static readonly string[] Uses={"Road","Homes","Shops","Industry","Parks","Services","Parking","Offices"};
        static int UseIndex(Kind kind)=>kind==Kind.Offices?7:kind==Kind.Parking?6:Min(5,(int)kind-1);
        static int BandIndex(int score)=>Clamp(score/20,0,4);
        int[] LayerScale=>layer switch {
            Layer.Value=>ValueScale,Layer.Traffic=>TrafficScale,Layer.Pollution=>PollutionScale,
            Layer.Zones=>UseScale,_=>ServiceScale
        };
        bool Covered(Tile t)=>layer switch {
            Layer.Power=>t.power, Layer.Water=>t.water,Layer.Health=>t.health,
            Layer.Education=>t.education,Layer.Parks=>t.park,_=>false
        };
        // Addressed surfaces have a dedicated alpha range so the shader can
        // leave surrounding terrain neutral without another lookup texture.
        static Color32 MapColor(int rgb,Tile t)=>Solid(rgb,t.mapped||t.parcel.Active?(byte)236:(byte)218);
        Color32 ServiceColor(Tile t){
            if(t.kind==Kind.Road||t.kind==Kind.Empty)return default;
            int band=layer==Layer.Value?BandIndex(t.value):layer==Layer.Pollution?BandIndex(t.pollution):Covered(t)?1:0;
            return MapColor(LayerScale[band],t);
        }

        int layerTarget=-1;
        string layerSummary;
        void SummarizeLayer(){
            if(layer==Layer.Traffic && housingLayer==0)return;
            layerTarget=-1;layerSummary=null;
            if(housingLayer!=0||layer==Layer.Natural||layer==Layer.Zones)return;
            int homes=0,total=0,best=-1;
            for(int i=0;i<sim.OccupiedCount;i++){
                int id=sim.OccupiedId(i);
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Homes||t.lotParent!=0||t.people<=0)continue;
                homes++;
                int score=layer==Layer.Value?t.value:layer==Layer.Pollution?t.pollution:Covered(t)?1:0;
                total+=score;
                int need=layer==Layer.Value?100-score:layer==Layer.Pollution?score:1-score;
                if(need>best && (need>0 || layer==Layer.Value)){best=need;layerTarget=id;}
            }
            if(homes==0){layerSummary="No occupied homes";return;}
            layerSummary=layer==Layer.Value?$"Residential average   {total/(float)homes:0.#} / 100":
                layer==Layer.Pollution?$"Average at homes   {total/(float)homes:0.#}%":
                $"{total*100f/homes:0.#}% of occupied homes covered";
        }

        float savedLayerTilt=40;
        void LayerSheet(){
            const float x=22,y=100,w=350;
            Card(R(x,y,w,465));
            Icon(21,x+29,y+30,23,Mint);
            Txt(R(x+51,y+12,182,36),"Map layers",19,White,true);
            if(Sym(R(x+w-48,y+12,35,35),24,"Hide layers   /   Tab")){DismissLayers();return;}
            Fill(R(x+17,y+57,w-34,1),Line);
            float top=y+66;
            for(int row=0;row<5;row++){
                if(row==0||row==2||row==3){
                    Txt(R(x+19,top,306,21),row==0?"CITY":row==2?"ENVIRONMENT":"UTILITIES & SERVICES",11,Muted,true);
                    top+=24;
                }
                for(int col=0;col<2;col++){
                    var mode=LayerOrder[2*row+col];
                    var r=R(x+16+col*163,top,155,38);
                    bool on=layer==mode;
                    Fill(r,on?Mint:r.Contains(mouseUI)?Solid(0x39596a):Soft,9);
                    Icon(LayerIcons[(int)mode],r.x+21,r.center.y,19,on?Ink:White);
                    Txt(R(r.x+40,r.y,114,r.height),Layers[(int)mode],14,on?Ink:White,true);
                    if(Action(r,mode==Layer.Traffic?"Traffic   /   Shift T":null)&&!on){layer=mode;RefreshMap();}
                }
                top+=45;
            }
            Fill(R(x+17,y+369,w-34,1),Line);
            Txt(R(x+18,y+377,w-36,23),LayerHelp[(int)layer],13,White,true);
            bool above=goalTilt>=75;
            if(Button(R(x+16,y+410,155,38),above?"Angled view":"View from above",above)){
                if(!above)savedLayerTilt=goalTilt;
                goalTilt=above?savedLayerTilt:82;
            }
            if(layerTarget>=0){
                string label=layer==Layer.Value?"Lowest value":layer==Layer.Pollution?"Most polluted":layer==Layer.Traffic?(accidents>0?"Find accident":"Busiest road"):"Find a gap";
                if(Button(R(x+179,y+410,155,38),label+"  ›")){
                    goal=Pos(layerTarget%N,layerTarget/N);
                    if(RealRegion.Active && tiles[layerTarget].mapped){
                        var location=RealRegion.Current.centers[layerTarget];
                        goal=new Vector3(location.x,0,location.y);
                    }
                    goalDistance=Min(225,Max(130,goalDistance));goalTilt=Max(60,goalTilt);
                }
            }else if(Button(R(x+179,y+410,155,38),layer==Layer.Natural?"Done":"Clear layer")){
                if(layer==Layer.Natural)Close();else{layer=Layer.Natural;RefreshMap();}
            }
        }

        static readonly string[] ScoreLabels={"0–19","20–39","40–59","60–79","80–100"};
        static readonly string[] PercentLabels={"0–19%","20–39%","40–59%","60–79%","80–100%"};
        static readonly string[] CoverageLabels={"Not covered","Covered"};
        void LayerLegend(float bottom){
            var colors=LayerScale;
            var labels=layer==Layer.Zones?Uses:layer==Layer.Value?ScoreLabels:colors==ServiceScale?CoverageLabels:PercentLabels;
            float width=layer==Layer.Zones?576:488,x=(W-width)/2,y=bottom-93;
            Card(R(x,y,width,82),14);
            Icon(LayerIcons[(int)layer],x+25,y+22,18,Mint);
            Txt(R(x+42,y+6,135,30),Layers[(int)layer],15,White,true);
            string summary=layer==Layer.Traffic?$"{slowRoads*100f/Max(1,trafficRoads.Count):0.#}% congested  ·  {accidents} accidents":
                layerSummary??"Hover over a lot to see its use";
            Txt(R(x+164,y+7,width-213,28),summary,13,Muted,true,2);
            if(Sym(R(x+width-40,y+6,30,29),24,"Clear layer   /   Esc")){
                layer=Layer.Natural;RefreshMap();return;
            }
            float step=(width-30)/colors.Length;
            for(int i=0;i<colors.Length;i++){
                Fill(R(x+16+i*step,y+41,step-3,8),Solid(colors[i]),3);
                Txt(R(x+15+i*step,y+51,step,24),labels[i],12,White,true,1);
            }
        }

        Ray lastLayerRay;
        int lastLayerLot;
        float nextLayerPick;
        int LayerLot(Vector3 mouse){
            var ray=cam.ScreenPointToRay(mouse);
            if(!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonUp(0) &&
               Time.unscaledTime<nextLayerPick && (lastLayerRay.direction-ray.direction).sqrMagnitude<.0004f)
                return lastLayerLot;
            nextLayerPick=Time.unscaledTime+.08f;
            lastLayerRay=ray;
            var none=default(StreetActor);
            lastLayerLot=Footprint.Owner(tiles,view.PickSurface(ray,Under(mouse,false),ref none,float.PositiveInfinity,roads:true));
            return lastLayerLot;
        }

        void LayerReadout(){
            if(hover<0 || layer==Layer.Natural || Event.current.type!=EventType.Repaint || OverHud(Input.mousePosition))return;
            var t=tiles[hover];
            if(t.kind==Kind.Empty || layer==Layer.Traffic && t.kind!=Kind.Road ||
                layer!=Layer.Traffic && layer!=Layer.Zones && t.kind==Kind.Road)return;
            int left=layer==Layer.Traffic?sim.CrashMinutes(hover,localTime*60):0;
            string value=layer switch{
                Layer.Value=>t.value+" / 100",Layer.Pollution=>t.pollution+"%",
                Layer.Traffic=>left>0
                    ? $"Crash · {left} min" : sim.Congestion(hover,localTime*60)+"%",
                Layer.Zones=>t.kind==Kind.Parking?"Parking":Names[(int)t.kind],
                _=>Covered(t)?"Covered":"Not covered"
            };
            float x=Clamp(mouseUI.x+18,15,W-251),y=Clamp(mouseUI.y+18,93,H-55);
            Fill(R(x,y,236,38),Solid(0x0d2232,249),10);
            var swatch=surface[hover];swatch.a=255;
            Fill(R(x+13,y+13,12,12),swatch,4);
            Txt(R(x+34,y,104,38),Layers[(int)layer],13,Muted,true);
            Txt(R(x+125,y,98,38),value,14,White,true,2);
        }
    }
}
