using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool ParisNetworkLayer=>ParisPlaying&&liveParis.utilities!=null&&!liveParis.utilities.coverage&&
            Utility(layer)&&!WatchOpen&&tool==0&&housingLayer==0;
        bool ParisNetworks=>ParisPlaying&&liveParis.utilities!=null&&!InsideView&&!RegionActive&&
            (panel==Panel.Metro&&utilitySection||ParisNetworkLayer&&(panel==Panel.Layers||panel==Panel.None));
        float ParisFactor(bool water){
            var s=liveParis;
            if(water)return s.utilities.Factor(true,localTime);
            float grid=s.power.Recent(s.data.now)?s.power.demand/s.utilities.regionalMW:s.utilities.Factor(false,localTime);
            return grid+(sim.localParis?.Charging?.PowerKW??0)/s.utilities.kilowatts;
        }
        void DrawParisNetworks(){
            liveParis.utilities.Draw(cam,distance,panel==Panel.Metro?3:layer==Layer.Water?1:2,
                motion,ParisFactor(true),ParisFactor(false));
        }
        string ParisFlowValue(bool water,float average){
            if(average<=0)return "No flow modelled";
            float value=average*ParisFactor(water);
            if(water)return value<1?$"{value:0.###} L/s":$"{value:N1} L/s";
            return value>=1000?$"{value*.001f:N2} MW":$"{value:N1} kW";
        }
        void ParisNearestLine(){
            LiveLook(liveParis.utilities.Nearby(focus,layer==Layer.Water),182,angle,69);
        }
        bool ParisPipeAtMouse(out ParisUtilities.Segment line){
            line=default;
            var mouse=testingUtilityFrames?new Vector3(Screen.width*.5f,Screen.height*.5f):Input.mousePosition;
            var p=Ground(mouse);
            p.y=.8f;
            return !OverHud(mouse)&&liveParis.utilities.Inspect(p,Max(1.3f,distance*.008f),out line);
        }
        void ParisNetworkLegend(float bottom){
            bool water=layer==Layer.Water;
            float x=(W-488)*.5f,y=bottom-93;
            Card(R(x,y,488,82),14);
            Icon(LayerIcons[(int)layer],x+25,y+22,18,water?AirBlue:Gold);
            var label=water?"Water":"Power";
            string value="Hover over a line";
            if(ParisPipeAtMouse(out var line)){
                label=line.Label;
                value=ParisFlowValue(line.Water,line.load);
            }else if(liveParis.utilities.Count==0)value="Beyond network coverage";
            Txt(R(x+44,y+5,243,31),label,14,White,true);
            Txt(R(x+286,y+5,154,31),value,13,water?AirBlue:Gold,true,2);
            if(Sym(R(x+448,y+6,30,29),24,"Clear layer   /   Esc")){
                watchMap=false;layer=Layer.Natural;RefreshMap();return;
            }
            Fill(R(x+16,y+38,456,1),Line);
            Fill(R(x+18,y+57,30,4),water?Mint:Gold,2);
            Txt(R(x+56,y+45,150,27),water?"Known corridor":"Enedis cable",13,Pearl);
            for(int i=0;i<3;i++)Fill(R(x+198+11*i,y+57,8,4),water?AirBlue:Gold,1);
            Txt(R(x+237,y+45,94,27),"Inferred",13,Pearl);
            Txt(R(x+319,y+45,150,27),"›   Simulated flow",13,White,true,2);
        }
        void ParisNetworkCard(LiveParisSession s,float left,float y){
            var model=s.utilities;
            bool water=layer==Layer.Water;
            float scaleNow=ParisFactor(water);
            var accent=water?AirBlue:Gold;
            Card(R(left,y,355,204),13);
            float x=left+14;
            Txt(R(x,y+8,190,23),water?"Paris   /   Drinking water":"Paris   /   Electricity",15,White,true);
            Txt(R(x+195,y+8,132,23),"Simulated flow",13,Muted,true,2);
            Txt(R(x,y+32,184,32),ParisFlowValue(water,water?model.litres:model.kilowatts),21,accent,true);
            string basis=!water&&s.power.Recent(s.data.now)?"RTE region":"Game "+ClockText((int)(localTime*60));
            Txt(R(x+164,y+34,163,29),$"{basis}   ×{scaleNow:0.00}",13,Pearl,true,2);
            Txt(R(x,y+65,327,21),water?$"Eau de Paris   ·   {model.litres*366*86400/1e9f:0.0}M m³ used in 2024":
                $"Enedis   ·   {model.kilowatts*8760/1e9f:0.00} TWh used in 2025",13,Pearl);
            Txt(R(x,y+86,327,21),water?"Local demand estimated by neighbourhood.":"Address and neighbourhood demand.",13,Muted);
            Fill(R(x,y+113,327,1),Line);
            ref int selected=ref (water?ref model.waterSite:ref model.powerSite);
            int nearest=-1;
            float best=float.MaxValue;
            for(int i=0;i<model.sites.Length;i++){
                ref var site=ref model.sites[i];
                if(site.Water!=water)continue;
                if(site.kind==2&&distance>410)break;
                float gap=(site.p-focus).sqrMagnitude;
                if(site.kind!=2&&gap<best){best=gap;nearest=i;}
                if(gap>distance*distance*3)continue;
                var v=cam.WorldToScreenPoint(site.p);
                if(v.z<=0)continue;
                float u=v.x/scale,h=H-v.y/scale;
                if(u<390||u>left-16||h<106||h>H-225)continue;
                float r=site.kind==2?5:9;
                var rect=R(u-r,h-r,2*r,2*r);
                Fill(rect,Ink,r);
                Fill(R(u-r+2,h-r+2,2*r-4,2*r-4),accent,r-2);
                if(site.kind!=2)Fill(R(u-3,h-3,6,6),Ink,3);
                BlockInput(rect);
                if(Action(rect,site.Label+"   ·   "+ParisFlowValue(water,site.load)))selected=i;
            }
            if(selected<0)selected=nearest;
            if(selected>=0){
                var current=model.sites[selected];
                Txt(R(x,y+119,210,30),ParisShort(current.Label,27),14,White,true);
                Txt(R(x+201,y+119,126,30),ParisFlowValue(water,current.load),13,accent,true,2);
                if(Button(R(x,y+158,94,34),"Locate"))LiveLook(current.p,470,angle,67);
                if(Button(R(x+99,y+158,110,34),"Next source")){
                    do selected=(selected+1)%model.sites.Length;
                    while(model.sites[selected].kind!=(water?0:1));
                    LiveLook(model.sites[selected].p,470,angle,67);
                }
            }
            if(Button(R(x+214,y+158,113,34),"Coverage")){model.coverage=true;RefreshMap();}
        }
        void ParisSectionReadout(float y){
            Card(R(22,y,310,108),12);
            Txt(R(38,y+8,279,24),"Paris   /   Simulated flows",15,White,true);
            Txt(R(38,y+36,279,24),"Power   ·   Enedis and inferred links",14,Gold,true);
            Txt(R(38,y+60,279,24),"Water   ·   Dashed pipes are inferred",14,AirBlue,true);
            if(ParisPipeAtMouse(out var line)){
                Card(R(22,y+115,310,74),12);
                Txt(R(38,y+121,279,24),line.Label,14,White,true);
                Txt(R(38,y+147,279,26),ParisFlowValue(line.Water,line.load),15,line.Water?AirBlue:Gold,true);
            }
        }
    }
}
