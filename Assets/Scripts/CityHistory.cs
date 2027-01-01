using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Rewind. The renderer shows a separate map of another day while the city
    // itself stands still. No tile, account, edit or save is touched.
    public sealed partial class Mayor
    {
        sealed class Rewind
        {
            internal PastCity city;
            internal float day;
            internal bool playing,sliding,compare;
            internal int speed,backlog,zone=-1,figure;
            internal float nextMove;
            internal Layer layer;
            internal int housing;
            internal readonly List<int> changed=new();
            internal readonly List<(int day,int people)> curve=new();
            internal readonly List<CityStory> headlines=new();
            internal List<NeighborhoodPoint> story;
            internal List<CitySim.Milestone> milestones;
            internal string name;
        }
        Rewind rewind;
        bool returning;
        static readonly int[] RewindDays={30,180,360,720};
        static readonly string[] RewindSpeeds={"1 mo/s","6 mo/s","1 yr/s","2 yr/s"};
        static string DateText(int day)=>$"{1+day%30} {Months[day/30%12]} {2026+day/360}";

        void OpenHistory(){OpenHistory(-1);}
        void OpenHistory(int zone){
            if(rewind!=null)return;
            if(InsideView||onFoot||Designing||RegionActive||LiveViewer||preparing!=0||tourPlan!=null){Notify("Return to the city map to open its history");return;}
            FinishMidnight();
            if(sim.Past.Opening>=wallet.Day){Notify("City history starts today. Come back once some time has passed.");return;}
            CloseTalk();Close();
            var (showing,housing)=(layer,housingLayer);
            hideUI=false;PickTool(0);trackedCitizen=0;following=false;vessel=-1;layer=Layer.Natural;housingLayer=0;RefreshMap();
            returning=false;
            rewind=new Rewind{city=new PastCity(sim),day=wallet.Day,layer=showing,housing=housing};
            int span=rewind.city.Last-rewind.city.First;
            while(rewind.speed<RewindDays.Length-1&&span/RewindDays[rewind.speed]>40)rewind.speed++;
            foreach(var p in wallet.Neighborhoods??Array.Empty<NeighborhoodPoint>()){
                if(p.day<rewind.city.First)continue;
                var line=rewind.curve;
                if(line.Count==0||line[^1].day!=p.day)line.Add((p.day,0));
                line[^1]=(p.day,line[^1].people+p.people);
            }
            foreach(var s in wallet.civic.paper??Array.Empty<CityStory>())if(s.day>=rewind.city.First)rewind.headlines.Add(s);
            view.EnterPast(rewind.city.Tiles);
            if(zone>=0)ShowStory(zone);
        }
        // Safe to call at any time. The city is whole again when it returns.
        // Only the meshes of blocks that looked different are still on the way.
        void LeaveHistory(){
            if(rewind==null)return;
            var was=rewind;rewind=null;returning=true;
            was.city.Differences(was.changed);view.LeavePast(was.changed);
            anchor=hover=-1;dragged=false;
            layer=was.layer;housingLayer=was.housing;RefreshMap();
        }
        // True while the past owns the frame. The clock, traffic and weather wait.
        bool UpdateHistory(){
            if(rewind==null&&!returning)return false;
            float dt=Min(Time.unscaledDeltaTime,.1f);
            cam.cullingMask=worldMask;
            if(saveTask!=null&&saveTask.IsCompleted)FinishSave();
            PollLiveSearch();
            if(rewind!=null&&!diagnostic){
                HistoryKeys();
                if(rewind!=null){
                    var mouse=Input.mousePosition;bool ui=OverHud(mouse);
                    if(Input.GetMouseButtonDown(0)&&!ui){anchor=0;clickPosition=mouse;dragged=false;}
                    Control(dt,true);
                    if(Input.GetMouseButtonUp(0)&&anchor>=0){
                        if(!dragged&&!ui)PickStory(mouse);
                        anchor=-1;
                    }
                    var track=HistoryTrack;
                    var at=new Vector2(mouse.x,Screen.height-mouse.y)/Max(.1f,scale);
                    if(Input.GetMouseButtonDown(0)&&R(track.x-8,track.y-6,track.width+16,track.height+12).Contains(at))rewind.sliding=true;
                    if(!Input.GetMouseButton(0))rewind.sliding=false;
                    if(rewind.sliding){SlideTo(at.x);rewind.playing=false;}
                }
            }else if(!diagnostic)Control(dt,true);
            if(rewind!=null)MoveHistory(dt);
            int left=view.RebuildPast(returning&&rewind==null?14:rewind.playing||rewind.sliding?9:12);
            if(rewind!=null)rewind.backlog=left;else if(left==0)returning=false;
            // A clear early afternoon in summer, whatever the day.
            const float hour=13;
            view.Weather(0,.12f,0,0,0,0,hour);
            finish.SetFloat("_PlumeCount",0);
            view.Render(distance,0,0,dt,hour);
            UpdateSound();
            return true;
        }
        void MoveHistory(float dt){
            var r=rewind;
            // Hold the date until the streets in view have caught up with it.
            if(r.playing&&r.backlog<=6){
                r.day+=dt*RewindDays[r.speed];
                if(r.day>=r.city.Last){r.day=r.city.Last;r.playing=false;}
            }
            int day=Clamp((int)r.day,r.city.First,r.city.Last);
            if(day==r.city.Day||r.playing&&Time.unscaledTime<r.nextMove)return;
            r.nextMove=Time.unscaledTime+.12f;
            r.city.MoveTo(day,r.changed);view.ShowLots(r.changed);
        }
        void HistoryKeys(){
            if(Input.GetKeyDown(KeyCode.Escape)){if(rewind.zone>=0)CloseStory();else LeaveHistory();return;}
            if(Pressed(KeyCode.Space))PlayHistory();
        }
        void PlayHistory(){
            if(!rewind.playing&&rewind.day>=rewind.city.Last)rewind.day=rewind.city.First;
            rewind.playing=!rewind.playing;
        }
        void SlideTo(float x){
            var t=HistoryTrack;
            rewind.day=Lerp(rewind.city.First,rewind.city.Last,Clamp01((x-t.x)/t.width));
        }

        void PickStory(Vector3 mouse){
            var none=default(StreetActor);
            int lot=view.PickSurface(cam.ScreenPointToRay(mouse),Under(mouse,false),ref none,float.PositiveInfinity);
            if((uint)lot<Count)ShowStory(sim.NeighborhoodOf(lot));
        }
        void ShowStory(int zone){
            var r=rewind;
            var story=sim.NeighborhoodHistory(zone);
            if(story.Count==0){Notify("Nothing is recorded here yet");return;}
            r.zone=zone;r.story=story;r.name=sim.NeighborhoodName(zone);
            r.milestones=CitySim.Milestones(story,wallet.Neighborhoods[0].day);
            // Shade the neighborhood and mark its edge.
            for(int i=0;i<Count;i++){
                preview[i]=default;
                if(sim.NeighborhoodOf(i)!=zone)continue;
                int x=i%N,z=i/N;
                bool edge=x==0||z==0||x==N-1||z==N-1||sim.NeighborhoodOf(i-1)!=zone||sim.NeighborhoodOf(i+1)!=zone||
                    sim.NeighborhoodOf(i-N)!=zone||sim.NeighborhoodOf(i+N)!=zone;
                preview[i]=new Color32(139,220,193,(byte)(edge?120:26));
            }
            view.overlay.SetPixels32(preview);view.overlay.Apply(false);
            Shader.SetGlobalFloat("_DataLayer",0);Shader.SetGlobalFloat("_HousingView",0);
            Shader.SetGlobalFloat("_ShowGrid",0);Shader.SetGlobalFloat("_OverlayActive",1);
        }
        void CloseStory(){rewind.zone=-1;Shader.SetGlobalFloat("_OverlayActive",0);}

        Rect HistoryBox=>R(22,H-138,W-44,116);
        Rect HistoryTrack=>R(HistoryBox.x+20,HistoryBox.y+54,HistoryBox.width-40,34);
        Rect HistoryPlay=>R(HistoryBox.x+14,HistoryBox.y+8,42,38);
        Rect HistorySpeed(int i)=>R(HistoryBox.x+392+72*i,HistoryBox.y+10,69,34);
        Rect HistoryLeave=>R(HistoryBox.xMax-174,HistoryBox.y+9,158,36);
        void HistoryHud(){
            if(rewind==null){
                Card(R((W-240)/2,H-78,240,44));
                Txt(R((W-240)/2,H-78,240,44),"Returning to today…",15,White,true,1);
                return;
            }
            var r=rewind;var box=HistoryBox;var track=HistoryTrack;
            Card(box);
            if(Sym(HistoryPlay,r.playing?13:14,r.playing?"Pause   [Space]":"Play   [Space]",r.playing)){PlayHistory();return;}
            int first=r.city.First,last=r.city.Last,day=Clamp((int)r.day,first,last);
            Txt(R(box.x+66,box.y+6,168,42),DateText(day),20,White,true);
            int ago=last-day;
            Txt(R(box.x+236,box.y+6,146,42),ago==0?"Today":ago<30?ago+(ago==1?" day ago":" days ago"):ago<360?ago/30+(ago<60?" month ago":" months ago"):ago/360+(ago<720?" year ago":" years ago"),14,Mint);
            for(int i=0;i<RewindDays.Length;i++)if(HudTab(HistorySpeed(i),RewindSpeeds[i],r.speed==i,"Playback speed"))r.speed=i;
            Txt(R(HistorySpeed(3).xMax+20,box.y+6,Max(0,HistoryLeave.x-HistorySpeed(3).xMax-36),42),"The city is on hold. Click a neighborhood for its story.",13,Muted);
            if(PrimaryButton(HistoryLeave,"Return to today")){LeaveHistory();return;}

            // People over time, with a cursor on the date.
            Fill(track,Soft,6);
            float X(int d)=>track.x+track.width*(d-first)/Max(1f,last-first);
            int most=1;foreach(var p in r.curve)most=Max(most,p.people);
            if(Event.current.type==EventType.Repaint)for(int i=1;i<r.curve.Count;i++)
                Segment(new Vector2(X(r.curve[i-1].day),track.yMax-3-28f*r.curve[i-1].people/most),new Vector2(X(r.curve[i].day),track.yMax-3-28f*r.curve[i].people/most),2,Mint);
            int years=Max(1,CeilToInt((last-first)/360f/14));
            for(int y=(first+359)/360;y*360<=last;y++){
                if(y%years!=0)continue;
                float x=X(y*360);
                Fill(R(x,track.yMax,1,5),Muted);
                if(x>track.x+16&&x<track.xMax-16)Txt(R(x-24,track.yMax+4,48,20),(2026+y).ToString(),12,Muted,false,1);
            }
            foreach(var s in r.headlines){
                float x=X(s.day);
                Fill(R(x-1.5f,track.y-4,3,7),Gold,1);
                if(R(x-4,track.y-8,8,14).Contains(mouseUI))tip=DateText(s.day)+"   ·   "+s.title;
            }
            if(r.zone>=0)foreach(var m in r.milestones)if(m.day>=first){
                float x=X(m.day);
                Fill(R(x-4,track.y+13,8,8),White,4);
                if(R(x-6,track.y+10,12,14).Contains(mouseUI))tip=DateText(m.day)+"   ·   "+m.title+"   ·   "+m.detail;
            }
            float at=X(day);
            Fill(R(at-1.5f,track.y-5,3,track.height+10),White,1.5f);Fill(R(at-6,track.y-9,12,12),White,6);
            if(Action(track)){SlideTo(mouseUI.x);r.playing=false;}
            if(r.zone>=0)StoryCard(day);
            HistoryTip();
        }
        static readonly string[] StoryNames={"People","Rent","Income","Jobs"};
        static int StoryValue(in NeighborhoodPoint p,int figure)=>figure==0?p.people:figure==1?p.rent:figure==2?p.income:p.posts;
        static string StoryText(int value,int figure)=>figure==0||figure==3?value.ToString("N0"):Money(value);
        void CompareStreet(float x,float y){
            var r=rewind;
            var a=r.story[CitySim.ComparisonStart(r.story)];
            var b=r.story[^1];
            int span=b.day-a.day;
            Txt(R(x,y+45,348,24),span==0?"One recorded month so far":
                span==CitySim.MonthlyFor?"Ten years of change":$"{span/30} months of recorded change",14,Mint,true);
            void Jump(float left,int day){
                var box=R(left,y+76,112,30);
                if(day<r.city.First||day>r.city.Last)Txt(box,DateText(day),12,Muted,false,1);
                else if(HudTab(box,DateText(day),(int)r.day==day,"View this month on the map")){
                    r.playing=false;r.day=day;
                }
            }
            Jump(x+120,a.day);Jump(x+238,b.day);
            void Row(int i,string label,string start,string end){
                float top=y+112+29*i;
                if(i%2==0)Fill(R(x-4,top,358,28),Soft,5);
                Txt(R(x+3,top,116,28),label,13,Pearl);
                Txt(R(x+120,top,105,28),start,14,Muted,false,2);
                Txt(R(x+238,top,105,28),end,14,White,true,2);
            }
            Row(0,"People",a.people.ToString("N0"),b.people.ToString("N0"));
            Row(1,"Homes",a.homes.ToString("N0"),b.homes.ToString("N0"));
            Row(2,"Buildings",a.buildings.ToString("N0"),b.buildings.ToString("N0"));
            Row(3,"Jobs filled",$"{a.staff:N0} / {a.posts:N0}",$"{b.staff:N0} / {b.posts:N0}");
            Row(4,"Closed firms",$"{a.closed:N0} / {a.firms:N0}",$"{b.closed:N0} / {b.firms:N0}");
            Row(5,"Mean rent",a.homes>0?Money(a.rent):"—",b.homes>0?Money(b.rent):"—");
            Row(6,"Mean income",a.households>0?Money(a.income):"—",b.households>0?Money(b.income):"—");
        }
        void StoryCard(int day){
            var r=rewind;
            float x=W-408,y=100;
            Card(R(x,y,386,r.compare?330:246+48*Max(1,r.milestones.Count)+128));
            x+=18;
            Txt(R(x,y+12,208,30),r.name,17,White,true);
            if(HudTab(R(x+212,y+10,98,32),r.compare?"Timeline":"Compare",r.compare,"Compare up to ten years"))r.compare=!r.compare;
            if(Sym(R(x+316,y+10,34,34),24,"Close   [Esc]")){CloseStory();return;}
            if(r.compare){CompareStreet(x,y);return;}
            bool known=CitySim.At(r.story,day,out var then);
            var now=r.story[^1];
            Txt(R(x+112,y+46,110,22),Months[day/30%12]+" "+(2026+day/360),13,Mint,true,2);
            Txt(R(x+236,y+46,110,22),"Today",13,Muted,true,2);
            for(int i=0;i<4;i++){
                var row=R(x-6,y+70+34*i,362,33);
                SelectionMark(row,r.figure==i);
                Txt(R(x+4,row.y,108,33),StoryNames[i],14,r.figure==i?Mint:Pearl,true);
                bool empty=!known||(i==1||i==0?then.homes:i==2?then.households:then.firms)==0;
                Txt(R(x+112,row.y,110,33),empty?"—":StoryText(StoryValue(then,i),i),15,White,true,2);
                Txt(R(x+236,row.y,110,33),StoryText(StoryValue(now,i),i),15,Pearl,false,2);
                if(Action(row,"Show on the chart"))r.figure=i;
            }
            float top=y+218;
            var plot=R(x,top,350,96);Fill(plot,Soft,7);
            int first=r.city.First,last=r.city.Last,high=1;
            foreach(var p in r.story)high=Max(high,StoryValue(p,r.figure));
            Txt(R(x+7,top+3,120,17),StoryText(high,r.figure),11,Muted);
            float X(int d)=>x+8+334f*(Max(d,first)-first)/Max(1f,last-first);
            float Y(int v)=>top+90-68f*v/high;
            if(Event.current.type==EventType.Repaint)for(int i=1;i<r.story.Count;i++)
                if(r.story[i-1].day>=first)Segment(new Vector2(X(r.story[i-1].day),Y(StoryValue(r.story[i-1],r.figure))),new Vector2(X(r.story[i].day),Y(StoryValue(r.story[i],r.figure))),2,Mint);
            Fill(R(X(day)-1,top+4,2,88),White);
            top+=106;
            Txt(R(x,top,300,24),"Milestones",15,White,true);
            top+=28;
            if(r.milestones.Count==0)Txt(R(x,top,350,40),"No big changes on record yet.",14,Muted);
            foreach(var m in r.milestones){
                var row=R(x-6,top,362,44);
                if(row.Contains(mouseUI))Fill(row,Soft,7);
                Txt(R(x+2,top+2,196,21),m.title,14,White,true);
                Txt(R(x+2,top+22,300,19),m.detail,13,Pearl);
                Txt(R(x+206,top+2,142,21),DateText(Max(m.day,first)),13,Gold,false,2);
                if(Action(row,"Go to this date")){r.day=Max(m.day,first);r.playing=false;}
                top+=48;
            }
        }
        void HistoryTip(){
            if(tip!=null&&Event.current.type==EventType.Repaint){
                float w=Clamp(tip.Length*7.6f+32,88,620);
                var t=R(Clamp(mouseUI.x-w*.5f,12,W-w-12),mouseUI.y-54,w,36);
                Fill(t,Ink,10);Txt(R(t.x+12,t.y,w-24,36),tip,13,White,true,1);
            }
            if(Time.unscaledTime<noticeEnd){
                float w=Min(W-32,Max(180,notice.Length*8+36));
                var n=R((W-w)*.5f,48,w,40);
                Fill(n,Ink,20);Txt(n,notice,14,White,true,1);
            }
        }
    }
}
