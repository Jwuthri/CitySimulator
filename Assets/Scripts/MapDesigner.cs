using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        Landscape mapDraft=new Landscape{version=1,layout=1,water=44,forest=46,ridges=58};
        string seedText="72581",placeName="Juniper Bay";
        Texture2D terrainPreview;
        Landscape shown;
        int terrainDrag;
        GUIStyle terrainField;
        const int Samples=224;
        readonly Color32[] chartPixels=new Color32[Samples*Samples];

        void DrawTerrain(Rect r){
            if(Event.current.type!=EventType.Repaint)return;
            if(!terrainPreview)terrainPreview=new Texture2D(Samples,Samples,TextureFormat.RGB24,false){wrapMode=TextureWrapMode.Clamp};
            if(!shown.Equals(mapDraft)){
                shown=mapDraft;
                for(int i=0;i<chartPixels.Length;i++){
                    float x=(i%Samples+.5f)*N/Samples,z=(i/Samples+.5f)*N/Samples;
                    mapDraft.Sample(x,z,out float s,out float h);
                    float w=mapDraft.Woods(x,z);
                    chartPixels[i]=s<.6f?Color32.Lerp(Solid(0x55b3b9),Solid(0x143754),-s/34):
                        s<2?Solid(0xf2da9f):h>0?Color32.Lerp(Solid(0x8d8979),Solid(0xfff7df),h*1.7f):
                        w>0&&mapDraft.forest>0?Color32.Lerp(Solid(0x388366),Solid(0x184e49),w*2):Solid(0xa8c87f);
                }
                terrainPreview.SetPixels32(chartPixels);terrainPreview.Apply();
            }
            GUI.DrawTexture(r,terrainPreview,ScaleMode.StretchToFill,false,0,Color.white,0,8);
        }

        void MapDesigner(){
            float x=(W-932)/2,y=(H-680)/2;
            Card(R(x,y,932,680));
            Icon(11,x+43,y+39,29,Mint);
            Txt(R(x+70,y+16,360,46),"Create a landscape",23,White,true);
            Txt(R(x+474,y+20,370,38),"8.2 × 8.2 km    /    512 × 512 tiles",14,Muted,true,2);
            if(Sym(R(x+867,y+20,38,38),24,"Close")){Close();return;}
            x+=28;y+=78;
            for(int i=0;i<Landscape.Names.Length;i++)
                if(Button(R(x+i*88,y,83,36),Landscape.Names[i],mapDraft.layout==i))mapDraft.layout=i;
            y+=54;
            float left=x+494;
            terrainField??=new GUIStyle(GUI.skin.textField){
                font=normal,fontSize=17,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(12,10,0,0),
                normal={background=null,textColor=White},focused={background=null,textColor=White},
                hover={background=null,textColor=White}
            };
            string Field(string title,string value,float top,float width,int limit){
                Txt(R(left,top,width,23),title,14,Muted,true);
                Rect rect=R(left,top+29,width,42);
                Fill(rect,Recess,6);
                GUI.SetNextControlName(title);
                if(GUI.GetNameOfFocusedControl()==title)Outline(rect,Mint,6);
                return GUI.TextField(rect,value,limit,terrainField);
            }
            placeName=Field("City name",placeName,y,381,24);
            seedText=Field("Map seed",seedText,y+91,236,8);
            if(Button(R(left+246,y+120,135,42),"Shuffle seed")){
                GUI.FocusControl(null);
                seedText=new System.Random().Next(10000000,100000000).ToString();
            }
            bool valid=int.TryParse(seedText,System.Globalization.NumberStyles.None,null,out int seed);
            if(valid)mapDraft.seed=seed;
            int Adjust(int id,string title,float top,int value){
                if(Action(R(left,top+24,381,32)))terrainDrag=id;
                if(terrainDrag==id){
                    if(!Input.GetMouseButton(0)&&Event.current.type!=EventType.Used)terrainDrag=0;
                    else value=RoundToInt(100*Clamp01((mouseUI.x-left-7)/367));
                }
                Txt(R(left,top,280,25),title,15,White,true);
                Txt(R(left+290,top,91,25),value.ToString(),16,Mint,true,2);
                float bar=value*3.67f;
                Fill(R(left+7,top+38,367,5),Soft,3);
                if(bar>0)Fill(R(left+7,top+38,bar,5),Mint,3);
                Fill(R(left+bar,top+33,14,15),White,7);
                return value;
            }
            mapDraft.water=Adjust(1,"Water level",y+191,mapDraft.water);
            mapDraft.forest=Adjust(2,"Forest density",y+262,mapDraft.forest);
            mapDraft.ridges=Adjust(3,"Ridge height",y+333,mapDraft.ridges);
            DrawTerrain(R(x,y,460,460));
            void Key(float dx,int color,string text){
                Fill(R(left+dx,y+421,13,13),Solid(color),3);
                Txt(R(left+dx+21,y+413,79,30),text,13,Muted,true);
            }
            Key(0,0xa8c87f,"Plains");Key(96,0x388366,"Forest");Key(190,0xb2aa98,"Ridges");Key(292,0x55b3b9,"Water");
            y+=480;
            Fill(R(x,y,876,1),Line);
            string error=!valid?"Enter a seed of 1–8 digits.":string.IsNullOrWhiteSpace(placeName)?"Enter a city name.":null;
            Txt(R(x,y+17,510,42),error??"Starting a city replaces your unsaved progress.",14,error==null?Muted:Gold);
            if(Button(R(x+530,y+17,138,43),"Back")){Open(Panel.New);return;}
            if(error==null){
                if(PrimaryButton(R(x+680,y+17,196,43),"Start city")){
                    GUI.FocusControl(null);
                    LeaveCity("Start",()=>StartCoroutine(StageCity(placeName.Trim(),false,()=>{
                        var map=new GeneratedMap(mapDraft);
                        return new Snapshot{generated=map,landscape=mapDraft,tiles=map.tiles,city=placeName.Trim(),
                            focus=Pos(map.center%N,map.center/N),distance=1070,angle=-15,tilt=55,clock=10.5f,localTime=7.92f};
                    },done:()=>rate=0)));
                }
            }else Txt(R(x+680,y+17,196,43),"Start city",14,Muted,true,1);
        }
    }
}
