using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        sealed class StreetReturn
        {
            internal int lot,pin,tab,speed,resume,index,destination;
            internal Kind use,pinUse;
            internal Layer overlay;
            internal ProfilePage page;
            internal ProblemPin issues;
            internal bool cards,pinned,fast,reports;
            internal Edit cleared,pinCleared;
            internal (Vector3,Vector3,float,float,float,float,float,float) camera;
        }
        readonly Stack<StreetReturn> trail=new();
        int expandedLot=-1,sourceRevision=-1,sourceId=-1,sourceBit=-1,sourceResult;
        bool StreetInspector=>CityBarVisible&&panel==Panel.Inspect&&detail<0&&CardLot(selected)&&!Designing;
        bool RoadPreview=>panel==Panel.None&&(tool==1||tool==CurveTool);
        bool CanRetrace=>trail.Count>0&&(RoadPreview&&trail.Peek().destination<0||
            StreetInspector&&trail.Peek().destination==selected);

        void PushStreet(int destination){
            if(!CanRetrace||trail.Count>=8)trail.Clear();
            RememberCardCamera();
            trail.Push(new StreetReturn{lot=selected,use=tiles[selected].kind,pin=compareLot,
                pinUse=CardLot(compareLot)?tiles[compareLot].kind:Kind.Empty,tab=addressTab,
                speed=rate,resume=resume,fast=fastDays,overlay=layer,page=profile,issues=openIssues,index=issueIndex,
                reports=showReports,cards=cardsOpen,pinned=showPinned,camera=cardCamera,destination=destination});
            expandedLot=-1;
        }
        void StreetTool(int kind){
            bool road=kind==1||kind==CurveTool;
            if(road&&StreetInspector)PushStreet(-1);
            else if(!road||!RoadPreview)trail.Clear();
            expandedLot=-1;
        }
        void CheckTrail(Edit change,bool undo){
            foreach(var step in trail){
                if(undo){
                    if(step.cleared==change)step.cleared=null;
                    if(step.pinCleared==change)step.pinCleared=null;
                }else{
                    if(!CardLot(step.lot)||tiles[step.lot].kind!=step.use)step.cleared??=change;
                    if(!CardLot(step.pin)||tiles[step.pin].kind!=step.pinUse)step.pinCleared??=change;
                }
            }
        }
        bool RetraceStreet(){
            if(expandedLot>=0&&StreetInspector&&expandedLot==selected){expandedLot=-1;return true;}
            if(!CanRetrace)return false;
            var step=trail.Pop();
            tool=0;editLanes=copyLanes=streetPalette=false;Close();
            layer=step.overlay;rate=step.speed;resume=step.resume;fastDays=step.fast;
            compareLot=step.pinCleared==null&&CardLot(step.pin)&&tiles[step.pin].kind==step.pinUse?step.pin:-1;
            if(step.cleared!=null||!CardLot(step.lot)||tiles[step.lot].kind!=step.use){
                Notify("Site replaced   ·   "+Location(step.lot));trail.Clear();
            }else{
                InspectLot(step.lot);
                showReports=step.reports;if(step.cards&&!showReports)serviceTab=-1;
                addressTab=step.tab;profile=step.page;cardsOpen=step.cards;showPinned=step.pinned&&compareLot>=0;
                openIssues=step.issues;issueIndex=step.index;
                if(openIssues!=null)problemsDirty=true;
            }
            cardCamera=step.camera;ResumeCardCamera();RefreshMap();
            return true;
        }
        void VisitSource(int id){
            if(!CardLot(id)||id==selected)return;
            PushStreet(id);StreetCard(id);GoToLot(id,Max(84,view.heights[id]*3));
        }
        int LocalSource(int lot,int bit){
            if(bit<3)return -1;
            if(sourceRevision==sim.Revision&&lot==sourceId&&sourceBit==bit)return sourceResult;
            sourceRevision=sim.Revision;sourceId=lot;sourceBit=bit;
            Kind kind=bit switch{3=>Kind.School,4=>Kind.Clinic,5=>Kind.Waste,6=>Kind.Police,_=>Kind.Fire};
            return sourceResult=bit<5?sim.Provider(lot,kind):ClosestStation(lot,kind);
        }
        void StreetContext(){
            if(RoadPreview){RoadContext();return;}
            if(!StreetInspector){expandedLot=-1;return;}
            if(expandedLot!=selected)expandedLot=-1;
            int id=selected;
            var t=tiles[id];int mask=MissingServices(t);
            int bit=-1;
            for(int i=7;i>=0;i--)if((mask&(1<<i))!=0){bit=i;break;}
            if(openIssues!=null&&issueIndex>=0&&issueIndex<openIssues.members.Count){
                int issue=(int)openIssues.members[issueIndex].issue;
                int key=issue>=9?issue-4:issue==0?0:issue<=5?issue-1:-1;
                if(key>=0&&(mask&(1<<key))!=0)bit=key;
            }
            int provider=LocalSource(id,bit);
            bool visit=CardLot(provider)&&provider!=id;
            var why=CardReason(id,t,sim.Report(id));
            string headline=bit<0?why.title:bit==0?"No street access":bit==1?"No power":bit==2?"No water":
                bit<5?gapNames[bit]+" access unavailable":
                gapNames[bit]+" shortfall   ·   "+Shortfall(t,bit==7?Kind.Fire:bit==6?Kind.Police:Kind.Waste);
            var map=bit<0?why.map:gapLayers[bit];
            var l=wallet.letter;
            bool letter=l.author>0&&l.home==id;
            AlertCase alert=null;
            foreach(var c in journal)if(Array.IndexOf(c.lots,id)>=0&&(alert==null||c.day>alert.day))alert=c;
            string news=null;int published=-1;
            if(wallet.civic.paper!=null)foreach(var story in wallet.civic.paper)
                if(story.location==id+1&&story.day>published){news=story.title;published=story.day;}
            int other=Max(0,GapCount(mask)-1)+(letter?1:0)+(news!=null?1:0)+(alert!=null?1:0);
            bool more=expandedLot==id;
            float x=W/2-310,y=BarTop-71;
            Card(R(x,y,620,61));
            Fill(R(x+9,y+11,4,39),mask!=0?Gold:Mint,2);
            Txt(R(x+23,y+6,282,24),Location(id)+"   /   Today · Day "+wallet.Day,13,Pearl,true);
            Txt(R(x+23,y+28,282,26),headline,15,White,true);
            if(Button(R(x+307,y+12,62,37),more?"Less":other>0?"+"+other:"Why"))expandedLot=more?-1:id;
            if(PrimaryButton(R(x+375,y+12,96,37),visit?bit>=5?"Station":"Provider":"Map")){
                expandedLot=-1;
                if(visit)VisitSource(provider);else CardLayer(map);
                return;
            }
            if(Button(R(x+477,y+12,65,37),"Roads")){PickTool(1);return;}
            if(Button(R(x+548,y+12,63,37),CanRetrace?"Back":"Close")){
                expandedLot=-1;if(!RetraceStreet())Close();return;
            }
            if(!more)return;
            int rows=1+other;
            float top=y-10-rows*36-16-(layer==Layer.Natural?0:98);
            Card(R(x,top,620,rows*36+16));top+=8;
            void Line(string title,string value,Color color){
                Txt(R(x+18,top,147,34),title,13,color,true);
                Txt(R(x+168,top,431,34),value,14,White);top+=36;
            }
            if(mask==0)Line("Today",why.hint,Mint);
            for(int i=7;i>=0;i--)if((mask&(1<<i))!=0){
                Txt(R(x+18,top,459,34),gapNames[i]+"   ·   "+(i<5?"No access":"Demand exceeds coverage"),14,Gold,true);
                if(Button(R(x+485,top+2,120,31),"Show map")){expandedLot=-1;CardLayer(gapLayers[i]);return;}
                top+=36;
            }
            if(alert!=null)Line("Alert · Day "+alert.day,IssueTitles[(int)alert.issue]+(alert.removed>0?"   /   Sites changed":alert.closed?"   /   Closed":"   /   Open"),Gold);
            if(letter)Line("Letter · Day "+l.opened,l.issue+"   /   "+l.clearDays+" of 7 clear days",Mint);
            if(news!=null)Line("Gazette · Day "+published,news,Pearl);
        }
        void RoadContext(){
            float x=W/2-305,y=BarTop-71;
            Card(R(x,y,610,61));
            var planned=Choice();
            var lanes=LanesOf(planned);
            for(int i=0;i<4;i++){
                int kind=planned.corridor==6?1:LaneLayout.At(lanes,i);
                var band=R(x+10+45*i,y+10,44,41);
                Fill(band,Solid(LaneTones[kind]),4);
                Txt(band,kind==2?"↓":kind==3?"↑":LaneLabels[kind],kind==2||kind==3?19:11,White,true,1);
            }
            var q=streetQuote;
            string cost=hover<0?"Draw a street":problem!=null?"Preview unavailable":q.count==0?"Draw a street":$"{q.metres} m    ·    ${price:N0}    /    ${q.upkeep:N0} monthly";
            Txt(R(x+205,y+6,281,24),cost,14,problem==null?Mint:Gold,true);
            Txt(R(x+205,y+30,282,23),hover<0||problem!=null?CanRetrace?"Return to "+Location(trail.Peek().lot):"Projected cost and access":$"Access +{q.gained} / −{q.lost}   ·   {q.drives} drives   ·   {q.stops} stops",13,Pearl);
            if(PrimaryButton(R(x+489,y+12,111,37),CanRetrace?"‹  Address":"Done")){
                if(!RetraceStreet())PickTool(0);
            }
        }
    }
}
