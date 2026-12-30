using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<ZonePreset> localCodes=new();
        DistrictPlan activeCode;
        bool showCodes,districtRetrofit;
        int codePage,unusedStreet;
        string activeName,codeTitle="";
        GUIStyle codeField;
        void RestoreCodes(ZonePreset[] list){
            localCodes.Clear();activeCode=default;activeName=null;showCodes=districtRetrofit=false;
            if(list==null)return;
            foreach(var code in list){
                if(code==null||!BranchTitle(code.title)||(uint)code.zone>=Names.Length||!Zoned((Kind)code.zone)||
                   !code.district.Valid||code.district.historic||localCodes.Count>=64)continue;
                localCodes.Add(code);
            }
        }
        void OpenCodes(){
            Cancel();codePage=0;showCodes=true;codeTitle=activeName??"";
        }
        void SaveCode(ZonePreset copy=null){
            var entry=copy==null?CurrentCode():JsonUtility.FromJson<ZonePreset>(JsonUtility.ToJson(copy));
            entry.title=codeTitle.Trim();
            if(!BranchTitle(entry.title)){Notify("Enter a name with letters, digits or spaces");return;}
            if(entry.district.historic){Notify("Remove historic protection before saving a development code");return;}
            if(localCodes.Exists(c=>string.Equals(c.title,entry.title,StringComparison.OrdinalIgnoreCase))){
                Notify("Choose a new name to keep both codes");return;
            }
            if(localCodes.Count>=64){Notify("This city already has 64 codes");return;}
            localCodes.Insert(0,entry);cityEdits++;codePage=0;codeTitle="";
            Notify(entry.title+" saved with this city");
        }
        void CodeShelf(float x,float y){
            Txt(R(x+48,y+10,350,32),"Neighborhood codes",17,TypeInk,true);
            if(PlannerIcon(R(x+423,y+9,34,34),24,"Back to zoning")){showCodes=false;GUI.FocusControl(null);return;}
            x+=16;y+=51;
            codeField??=new GUIStyle(GUI.skin.textField){font=normal,fontSize=15,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(10,7,0,0),
                normal={background=null,textColor=TypeInk},focused={background=null,textColor=TypeInk}};
            var field=R(x,y,265,37);
            Fill(field,ChoiceBg,7);codeTitle=GUI.TextField(field,codeTitle,24,codeField);
            if(codeTitle.Length==0)Txt(R(x+10,y,244,37),"Name for new code or copy",13,SecondaryInk);
            if(PlannerButton(R(x+273,y,167,37),"Save current",true))SaveCode();
            Txt(R(x,y+41,440,24),districtBrush?"Include current district rules and zoning settings.":"Use on new lots. Painted district rules take priority.",13,SecondaryInk);
            int first=codePage*4;
            if(localCodes.Count==0)Txt(R(x,y+98,435,32),"Save a layout here or include rules from Districts.",14,SecondaryInk,false,1);
            for(int i=first;i<Min(first+4,localCodes.Count);i++){
                var c=localCodes[i];float row=y+74+(i-first)*56;
                Fill(R(x,row,440,1),RuleInk);
                Txt(R(x,row+2,273,24),c.title,15,TypeInk,true);
                string height=c.district.Active?c.district.min+"–"+c.district.max:c.rules.Planned?c.rules.minFloors+"–"+c.rules.maxFloors:"Auto";
                Txt(R(x,row+25,275,23),Names[c.zone]+"   ·   "+height+" floors"+(c.district.Active?"   ·   "+c.district.bays+" bays":""),12,SecondaryInk);
                if(PlannerButton(R(x+283,row+11,70,31),"Copy",false,"Enter a new name above first")){SaveCode(c);return;}
                if(PlannerButton(R(x+362,row+11,78,31),"Use",true)){
                    PickTool(c.zone);UsePreset(c);GUI.FocusControl(null);return;
                }
            }
            if(PlannerButton(R(x,y+309,55,30),"‹",false))codePage=Max(0,codePage-1);
            Txt(R(x+57,y+309,84,30),(codePage+1)+" / "+Max(1,(localCodes.Count+3)/4),13,SecondaryInk,true,1);
            if(PlannerButton(R(x+142,y+309,55,30),"›",false)&&first+4<localCodes.Count)codePage++;
            if(PlannerButton(R(x+214,y+309,226,30),"Save quick layout",false,"Restore with Use saved")){StoreLayout();showCodes=false;}
        }
        bool ShowingFigures=>Zoned((Kind)tool)&&!showCodes&&!districtBrush&&panel!=Panel.Study&&
            (activeName!=null||quote.sites>1||quote.policyErrors>0);
        float FigureHeight=>activeName!=null?250:quote.policyErrors>0?182:151;
        Rect FigureBounds=>R(ShelfX-303,ShelfY+ShelfHeight-FigureHeight,290,FigureHeight);
        void BlockFigures(){
            var card=FigureBounds;
            LotCard(card);float x=card.x+15,y=card.y;
            Txt(R(x,y+10,260,26),activeName??"At opening",17,White,true);
            var q=quote;
            void Figure(int dy,string label,string value,Color ink){
                Txt(R(x,y+dy,140,23),label,13,Pearl);
                Txt(R(x+127,y+dy,133,23),value,14,ink,true,2);
            }
            Figure(45,"Floor area",q.floorArea.ToString("N0")+" m²",White);
            Figure(70,"Homes   /   jobs",q.houses.ToString("N0")+"   /   "+q.workers.ToString("N0"),White);
            Figure(95,"Usable parking",q.usable+" of "+q.parking,q.bayDeficit>0?Rose:Mint);
            Figure(120,"Unused frontage",unusedStreet+" m",unusedStreet>0?Gold:White);
            string status=q.policyErrors>0?q.policyErrors+" conflicts   ·   "+q.bayDeficit+" bays short":
                q.sites==0?"Move onto a street to measure.":q.sites+" sites at opening height";
            if(activeName==null&&q.policyErrors==0)return;
            Txt(R(x,y+153,260,24),status,13,q.policyErrors>0?Rose:Pearl,true);
            if(activeName==null)return;
            Txt(R(x,y+179,260,22),activeCode.Active?characters[activeCode.style]+"   ·   "+activeCode.min+"–"+activeCode.max+" floors":"Uses fitted lots and entrances",13,Muted);
            if(activeName!=null&&LotTab(R(x,y+207,258,30),"Clear active code",true)){
                activeName=null;activeCode=default;Preview();
            }
        }
    }
}
