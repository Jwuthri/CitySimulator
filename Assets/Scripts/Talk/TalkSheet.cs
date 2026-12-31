using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A talk with one resident, on top of their profile. The city keeps
    // running. The answer comes from the built-in voice, or from the provider
    // the player picked here, which gets the fact sheet and the player's text.
    public sealed partial class Mayor
    {
        int talkId,talkAsked,talkVia=-1; // The provider plus one. Zero is the built-in voice.
        ResidentFacts talk;
        readonly List<TalkLine> talkLines=new();
        readonly List<float> talkHeights=new();
        string talkText="",talkNote,talkGreeting,talkSent;
        Topic talkTopic;
        Worry talkWorry;
        Topic[] talkIdeas=Array.Empty<Topic>();
        bool talkFocus,talkWantFocus,talkSetup;
        float talkScroll,talkLength; // Distance from the latest line, and the height of the whole talk.
        Task<string> talkTask;
        CancellationTokenSource talkCancel;
        GUIStyle talkStyle;
        readonly GUIContent talkLabel=new();
        Rect talkBox;

        bool TalkOpen=>talkId!=0&&(panel==Panel.Person&&personId==talkId||
            residentTab>=0&&followPerson>=0&&sim.Region!=null&&followPerson<sim.Region.people.Length&&sim.Region.people[followPerson].identity==talkId);
        bool TalkTyping=>TalkOpen&&(talkFocus||talkSetup);
        string TalkProvider=>SearchProvider.Labels[talkVia-1];

        void OpenTalk(int id){
            CloseTalk();
            FinishMidnight();
            LoadProviders();
            if(talkVia<0)talkVia=diagnostic?0:Clamp(PlayerPrefs.GetInt("Talk.Provider"),0,SearchProvider.Labels.Length);
            talk=ResidentFacts.Read(sim,id,localTime,DoingNow(id));
            if(talk==null){Notify("This person has moved");return;}
            talkId=id;roomRequested=false;
            talkGreeting=ResidentVoice.Greeting(talk);
            foreach(var line in talk.memory.lines??Array.Empty<TalkLine>())
                talkLines.Add(new TalkLine{mayor=line.mayor,day=line.day,via=line.via,text=ResidentFacts.Clean(line.text,ResidentMemory.Length)});
            AddLine(false,talkGreeting,0);
            talkWorry=ResidentVoice.Problem(talk,Topic.Life);
            talkIdeas=ResidentVoice.Suggest(talk,0);
        }
        string DoingNow(int id){
            if(sim.TryCitizen(id,out var c))return ActivityAt(c);
            int n=sim.Region?.PersonById(id)??-1;
            if(n<0)return null;
            var r=sim.Region.people[n];
            float when=ParisRegion.Today(r,ParisTime);
            return r.work<0||when<r.leave||when>=r.finish?"At home":when<r.arrive?"On the way out":when<r.back?r.Employed?"At work":r.age<18?"In class":"Out for the day":"Heading home";
        }
        void CloseTalk(){
            StopTalk();
            talkId=talkAsked=0;talk=null;talkLines.Clear();talkHeights.Clear();talkText="";talkNote=null;
            talkFocus=talkWantFocus=talkSetup=false;talkScroll=0;
        }
        void StopTalk(){
            talkCancel?.Cancel();talkCancel?.Dispose();
            talkCancel=null;talkTask=null;
        }
        void AddLine(bool mayor,string text,int via){
            talkLines.Add(new TalkLine{mayor=mayor,day=wallet.Day,via=via,text=text});
            talkScroll=0;
        }

        // A suggested question brings its topic. Typed text has to be read.
        void Say(string typed,Topic? asked=null){
            string text=ResidentFacts.Clean(typed,ResidentVoice.MostTyped);
            if(text==""||talkTask!=null)return;
            FinishMidnight();
            // The city moved on since the last question.
            var now=ResidentFacts.Read(sim,talkId,localTime,DoingNow(talkId));
            if(now==null){Notify("This person has moved");CloseTalk();return;}
            // Keep what they remembered when the talk began.
            now.memory=talk.memory;talk=now;
            talkTopic=asked??ResidentVoice.About(text);
            talkAsked|=1<<(int)talkTopic;talkNote=null;talkText="";talkSent=text;
            if(talkVia==0||!ResidentVoice.Everyday(talk,text)){AddLine(true,text,0);Reply(ResidentVoice.Answer(talk,talkTopic,text),0);return;}
            var turns=Turns(talkLines,talkVia,text);
            AddLine(true,text,talkVia);
            int p=talkVia-1;
            talkCancel=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            talkTask=SearchProvider.Ask((SearchBackend)p,models[p],(sessionKeys[p]??"").Trim(),customBase,
                ResidentVoice.Prompt(talk,talkGreeting,talkVia),turns,talkCancel.Token);
        }
        // Earlier questions and answers that this provider has already seen.
        internal static ChatTurn[] Turns(List<TalkLine> lines,int via,string text){
            var turns=new List<ChatTurn>();
            for(int i=Max(0,lines.Count-8);i+1<lines.Count;i++)
                if(lines[i].mayor&&!lines[i+1].mayor&&lines[i].via==via&&lines[i+1].via==via){
                    turns.Add(new ChatTurn{role="user",content=ResidentFacts.Clean(lines[i].text,ResidentVoice.MostTyped)});
                    turns.Add(new ChatTurn{role="assistant",content=ResidentFacts.Clean(lines[i+1].text,ResidentMemory.Length)});
                }
            turns.Add(new ChatTurn{role="user",content=text});
            return turns.ToArray();
        }
        void Reply(string text,int via){
            AddLine(false,text,via);
            talkWorry=ResidentVoice.Problem(talk,talkTopic);
            talkIdeas=ResidentVoice.Suggest(talk,talkAsked);
            sim.Remember(Recorded(talk,sim.Remembered(talkId),talkLines,talkSent,talkWorry,talkTopic==Topic.Promise));
            cityEdits++;
        }
        internal static ResidentMemory Recorded(ResidentFacts f,ResidentMemory m,List<TalkLine> lines,string text,Worry named,bool promised){
            m.id=f.id;m.day=f.day;
            m.lines=lines.GetRange(Max(0,lines.Count-ResidentMemory.Lines),Min(lines.Count,ResidentMemory.Lines)).ToArray();
            if(named!=Worry.None){m.worry=(int)named;m.level=f.Level(named);m.told=f.day;}
            if(promised){
                var about=ResidentVoice.PromiseAbout(f,text);
                var list=new List<TalkPromise>(m.promises??Array.Empty<TalkPromise>());
                list.Add(new TalkPromise{day=f.day,via=lines[^2].via,worry=(int)about,level=f.Level(about),text=ResidentFacts.Clean(text,TalkPromise.Most)});
                m.promises=list.ToArray();
            }
            return m;
        }

        // Once a frame, whatever is on screen: a closed talk ends its request.
        void PollTalk(){
            if(talkId==0)return;
            if(!TalkOpen){CloseTalk();return;}
            if(!talkSetup&&talkBox.Contains(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/Max(.1f,scale)))
                talkScroll=Clamp(talkScroll+Input.mouseScrollDelta.y*22,0,Max(0,talkLength-talkBox.height));
            if(talkTask?.IsCompleted!=true)return;
            string text=null,problem=null;
            try{
                text=ResidentVoice.Accept(talk,talkTask.GetAwaiter().GetResult(),talkSent,talkGreeting);
                if(text==null)problem="The reply did not fit the facts";
            }catch(Exception e){
                problem=talkCancel?.IsCancellationRequested==true?"No reply in time":e is InvalidDataException?e.Message.TrimEnd('.'):"Cannot reach the provider";
            }
            int via=talkVia;StopTalk();
            Reply(text??ResidentVoice.Answer(talk,talkTopic,talkSent),text==null?0:via);
            if(problem!=null)talkNote=problem+". Built-in answer.";
        }
        void CancelReply(){
            StopTalk();
            talkLines.RemoveAt(talkLines.Count-1);talkHeights.Clear();
            talkText=talkSent;talkFocus=talkWantFocus=true;
        }

        // ---- What the player can do about it ----------------------------
        static string ToolName(Worry w)=>w switch{
            Worry.Homeless=>"Open housing policy",Worry.Arrears=>"Open housing policy",Worry.Rent=>"Open rent policy",Worry.Mortgage=>"Open housing policy",
            Worry.Work=>"Zone offices",Worry.Seat=>"Place a school",Worry.School=>"Place a school",Worry.Water=>"Place a water facility",
            Worry.Power=>"Place a power plant",Worry.Road=>"Build a road",Worry.Health=>"Place a clinic",Worry.Clinic=>"Place a clinic",
            Worry.Park=>"Place a park",Worry.Commute=>RealRegion.Active?"Open rail lines":"Open bus lines",
            Worry.Pollution=>"See the pollution map",Worry.Traffic=>"See the traffic map",_=>null};
        void UseTool(Worry w){
            long address=sim.Homes.Residence(talkId);
            CloseTalk();
            if(RidingParis)LeaveParisRide();
            int home=address<0?(int)(-1-address):-1;
            switch(w){
                case Worry.Homeless:case Worry.Arrears:case Worry.Rent:case Worry.Mortgage:ShowMarket(PolicyPage);return;
                case Worry.Commute:if(RealRegion.Active)OpenRail();else Open(Panel.Buses);return;
                case Worry.Pollution:case Worry.Traffic:
                    if(home>=0){InspectLot(home);LocalView(w==Worry.Pollution?9:8);return;}
                    PickTool(0);layer=w==Worry.Pollution?Layer.Pollution:Layer.Traffic;RefreshMap();return;
            }
            PickTool((int)(w switch{Worry.Work=>Kind.Offices,Worry.Seat=>Kind.School,Worry.School=>Kind.School,Worry.Water=>Kind.Water,
                Worry.Power=>Kind.Power,Worry.Road=>Kind.Road,Worry.Park=>Kind.Park,_=>Kind.Clinic}));
            GoToLot(home,250);
        }

        // ---- The panel --------------------------------------------------
        void TalkSheet(float x,float y){
            Card(R(x,y,351,610));
            Icon(19,x+32,y+31,24,Mint);
            Txt(R(x+53,y+13,128,36),talkSetup?"Who answers":"Talk",17,White,true);
            if(Button(R(x+178,y+13,115,36),talkSetup?"Done":talkVia==0?"Built-in  ›":TalkProvider+"  ›")){
                if(talkSetup)SaveTalkSetup();else if(talkTask==null){talkSetup=true;talkFocus=false;}
                return;
            }
            if(Sym(R(x+299,y+13,38,38),24,"Back to profile")){CloseTalk();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=71;
            if(talkSetup){TalkSetup(x,y);return;}
            Portrait(x,y,44,StreetActor.Look(talk.person),talk.person.Id);
            Txt(R(x+56,y,250,25),talk.name,16,White,true);
            Txt(R(x+56,y+23,250,21),talk.age+"   ·   "+talk.job,13,Mint);
            y+=54;
            string tool=talkTask==null?ToolName(talkWorry):null;
            talkBox=R(x,y,306,tool==null?303:263);
            DrawLines(talkBox);
            if(tool!=null&&PrimaryButton(R(x,y+270,306,32),tool)){UseTool(talkWorry);return;}
            y+=309;
            if(talkTask!=null){
                Txt(R(x,y,200,30),talk.name.Split(' ')[0]+" is thinking…",14,Muted);
                if(Button(R(x+206,y,100,30),"Cancel")){CancelReply();return;}
            }else for(int i=0;i<talkIdeas.Length;i++){
                var r=R(x,y+i*29,306,27);
                Fill(r,r.Contains(mouseUI)?Soft:Recess,6);
                Txt(R(x+11,r.y,284,27),ResidentVoice.Ask(talk,talkIdeas[i]),14,White);
                if(Action(r)){Say(ResidentVoice.Ask(talk,talkIdeas[i]),talkIdeas[i]);return;}
            }
            y+=92;
            TalkInput(x,y);
            // Where the words go, at all times.
            Txt(R(x,y+39,306,18),talkVia==0?"Built-in answers. Nothing leaves this Mac.":"Sends their game facts and your text to "+TalkProvider+".",12,Muted);
            if(talkNote!=null)Txt(R(x,y+57,306,18),talkNote,12,Gold);
        }
        void TalkInput(float x,float y){
            var field=R(x,y,232,36);var e=Event.current;
            Fill(field,Recess,7);
            if(talkFocus)Outline(field,Line,7);
            if(talkFocus&&e.type==EventType.KeyDown){
                if(e.keyCode==KeyCode.Escape){talkFocus=false;GUI.FocusControl(null);e.Use();}
                else if(e.keyCode is KeyCode.Return or KeyCode.KeypadEnter){e.Use();Say(talkText);return;}
            }
            if(e.type==EventType.MouseDown){
                talkFocus=talkWantFocus=field.Contains(mouseUI);
                if(!talkFocus)GUI.FocusControl(null);
            }
            talkStyle??=new GUIStyle{wordWrap=true,richText=false,clipping=TextClipping.Clip};
            assistantField??=FieldStyle();
            GUI.SetNextControlName("talk-input");
            talkText=GUI.TextField(field,talkText,ResidentVoice.MostTyped,assistantField);
            if(talkWantFocus){GUI.FocusControl("talk-input");talkWantFocus=false;}
            if(talkText==""&&!talkFocus)Txt(R(x+9,y,220,36),"Ask anything, or promise something",13,Muted);
            if(talkTask==null&&PrimaryButton(R(x+240,y,66,36),"Send"))Say(talkText);
        }
        void DrawLines(Rect box){
            if(Event.current.type!=EventType.Repaint)return;
            talkStyle??=new GUIStyle{wordWrap=true,richText=false,clipping=TextClipping.Clip};
            talkStyle.font=normal;
            int size=largerText?16:14;
            if(talkStyle.fontSize!=size){talkStyle.fontSize=size;talkHeights.Clear();}
            const float width=238,gap=8;
            for(int i=talkHeights.Count;i<talkLines.Count;i++){
                talkLabel.text=talkLines[i].text;
                // Scaled letters come out a little wider than measured, which can add a line.
                talkHeights.Add(Ceil(talkStyle.CalcHeight(talkLabel,width-10))+14);
            }
            talkLength=0;
            for(int i=0;i<talkLines.Count;i++)talkLength+=talkHeights[i]+gap+(NewDay(i)?22:0);
            GUI.BeginGroup(box);
            // A short talk starts at the top. A long one shows its last line.
            float top=talkLength<=box.height?0:box.height-talkLength+talkScroll;
            for(int i=0;i<talkLines.Count;i++){
                var line=talkLines[i];
                if(NewDay(i)){if(top>-20&&top<box.height)Txt(R(0,top,box.width,20),line.day==wallet.Day?"Today":"Day "+line.day,12,Muted,false,1);top+=22;}
                float h=talkHeights[i];
                if(top+h>0&&top<box.height){
                    float left=line.mayor?box.width-width-24:0;
                    Fill(R(left,top,width+24,h),line.mayor?Solid(0x204848):Soft,9);
                    talkStyle.normal.textColor=White;
                    talkLabel.text=line.text;
                    talkStyle.Draw(R(left+12,top+7,width,h-10),talkLabel,false,false,false,false);
                }
                top+=h+gap;
            }
            GUI.EndGroup();
            if(talkLength>box.height){
                float size2=box.height*box.height/talkLength,at=(talkLength-box.height-talkScroll)/talkLength*box.height;
                Fill(R(box.xMax+4,box.y+at,3,size2),Line,1.5f);
            }
        }
        bool NewDay(int i)=>i==0?talkLines.Count>1&&talkLines[0].day!=wallet.Day:talkLines[i].day!=talkLines[i-1].day;

        void TalkSetup(float x,float y){
            Txt(R(x,y,306,22),"The built-in voice works offline.",14,White);
            Txt(R(x,y+21,306,22),"A provider gives freer answers.",14,White);
            y+=54;
            for(int i=0;i<=SearchProvider.Labels.Length;i++)
                if(Button(R(x+i%3*103,y+i/3*37,100,33),i==0?"Built-in":SearchProvider.Labels[i-1],talkVia==i)){talkVia=i;talkNote=null;GUI.FocusControl(null);}
            y+=124;
            if(talkVia==0){
                Txt(R(x,y,306,24),"Built-in answers. Nothing leaves this Mac.",14,Mint);
                return;
            }
            ProviderFields(talkVia-1,x,y,306);
            y+=118;
            Fill(R(x,y,306,1),Line);y+=9;
            foreach(string line in new[]{"Each message sends "+TalkProvider+" three things:","this resident’s facts from the game,","the text you type, and this talk with "+TalkProvider+".",
                "Nothing else is sent. Fees may apply.","Your key is not saved. It goes only to the","provider. If a provider fails, the built-in","voice answers."}){
                Txt(R(x,y,306,21),line,13,Muted);y+=20;
            }
            if(talkNote!=null)Txt(R(x,y+6,306,22),talkNote,13,Gold);
        }
        void SaveTalkSetup(){
            if(talkVia>0){
                int p=talkVia-1;
                if((SearchBackend)p==SearchBackend.Compatible){
                    try{SearchProvider.Endpoint((SearchBackend)p,customBase);}
                    catch(InvalidDataException e){talkNote=e.Message;return;}
                    PlayerPrefs.SetString("Search.Base",customBase.Trim());
                }
                PlayerPrefs.SetString("Search.Model."+p,models[p]);
            }
            PlayerPrefs.SetInt("Talk.Provider",talkVia);PlayerPrefs.Save();
            talkSetup=false;talkNote=null;GUI.FocusControl(null);
        }
    }
}
