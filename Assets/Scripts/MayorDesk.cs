using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Process=System.Diagnostics.Process;

namespace Haven
{
    public sealed partial class Mayor
    {
        [Serializable] sealed class Mandate {
            public string token,provider,goal,access,memory;
            public int budget;
        }
        [Serializable] sealed class Outcome { public bool ok; public string summary,plan,lesson; }

        static string MayorArg(string name){
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,name);
            return i>=0&&i+1<args.Length?args[i+1]:null;
        }
        readonly string mayorRunner=MayorArg("-mayorRunner");
        readonly string mayorPython=MayorArg("-mayorPython");
        readonly string[] mayorAccess={"Observe","Manage","Build"};
        readonly int[] mayorBudgets={1000,5000,10000,20000,50000,100000};
        readonly List<string> mayorLog=new List<string>();
        Mandate mandate;
        Process mayorProcess;
        bool mayorOpen=true,mayorEditing,mayorClaude=true,mayorPaused,mayorReport;
        int mayorMode=1,mayorBudget=2,mayorSpent;
        string mayorGoal="Reduce traffic and keep the monthly budget positive.";
        string mayorMessage="Ready",mayorSummary="";
        CityStats mayorBefore,mayorAfter;
        GUIStyle mayorStyle,mayorResultStyle;
        bool MayorVisible=>liveControl&&mayorRunner!=null&&liveInbox!=null&&sim!=null&&!hideUI&&!diagnostic;
        string MayorFile(string suffix)=>Path.Combine(liveInbox,mandate.token+suffix);

        void StartMandate(){
            if(mandate!=null||!SearchAvailable||string.IsNullOrWhiteSpace(mayorGoal))return;
            ResetSearch();mayorEditing=false;
            mandate=new Mandate{token=Guid.NewGuid().ToString("N"),provider=mayorClaude?"Claude Code":"Codex",
                goal=mayorGoal.Trim(),access=mayorAccess[mayorMode],budget=mayorMode==2?mayorBudgets[mayorBudget]:0,
                memory=mayorMemory.Notes(FiguresNow())};
            mayorMemory.Begin(mandate.goal,wallet.Day);mayorNotes=mayorForget=false;
            mayorLog.Clear();mayorSpent=0;mayorReport=true;mayorSummary="";
            mayorBefore=mayorAfter=sim.Stats;mayorMessage="Connecting";
            try{
                File.WriteAllText(MayorFile(".job"),JsonUtility.ToJson(mandate));
                var start=new System.Diagnostics.ProcessStartInfo(mayorPython,"mayor_runner.py "+mandate.token){
                    UseShellExecute=false,WorkingDirectory=mayorRunner};
                start.EnvironmentVariables["TIDEHAVEN_INBOX"]=liveInbox;
                start.EnvironmentVariables["PATH"]=MayorArg("-mayorPath")??Environment.GetEnvironmentVariable("PATH");
                mayorProcess=Process.Start(start);
            }catch(Exception e){Debug.LogWarning(e.Message);EndMandate("Launch failed");mayorSummary="Open the game with Tools/PlayAgent.command.";}
        }
        void EndMandate(string message,Outcome outcome=null){
            if(mandate==null)return;
            mayorMemory.Finish(message,outcome?.plan,outcome?.lesson,wallet.Day);cityEdits++;
            try{
                foreach(string suffix in new[]{".job",".pause",".done"})File.Delete(MayorFile(suffix));
            }catch(IOException e){Debug.LogWarning(e.Message);}
            // Revoke the token immediately. The runner also kills the CLI group when the job disappears.
            mandate=null;mayorMessage=message;mayorPaused=false;
            mayorProcess?.Dispose();mayorProcess=null;
        }
        void UpdateMayorDesk(){
            if(!MayorVisible){mayorEditing=false;return;}
            if(mayorEditing&&Input.GetKeyDown(KeyCode.Escape)){mayorEditing=false;return;}
            if(!typing&&Input.GetKeyDown(KeyCode.F6)){mayorOpen=!mayorOpen;mayorEditing=false;}
            if(mayorOpen&&!typing&&mandate==null){
                if(Input.GetKeyDown(KeyCode.F10))mayorClaude=!mayorClaude;
                if(Input.GetKeyDown(KeyCode.F11))mayorMode=(mayorMode+1)%mayorAccess.Length;
                if(Input.GetKeyDown(KeyCode.F12))mayorEditing=true;
            }
            if(mayorOpen&&!typing&&Input.GetKeyDown(KeyCode.F7)){
                if(mandate==null)StartMandate();else ToggleMayorPause();
            }
            if(mandate==null)return;
            if(Input.GetKeyDown(KeyCode.F8)){TakeOver();return;}
            mayorAfter=sim.Stats;
            if(!mayorProcess.HasExited)return;
            try{
                var outcome=JsonUtility.FromJson<Outcome>(File.ReadAllText(MayorFile(".done")));
                mayorSummary=MayorMemory.Clean(outcome.summary,240);
                EndMandate(outcome.ok?"Complete":"Failed",outcome.ok?outcome:null);
            }catch(Exception e){Debug.LogWarning(e.Message);EndMandate("Runner exited");mayorSummary="Check the Python launcher and CLI login.";}
        }
        void TakeOver(){
            EndMandate("Your turn");SetSpeed(0);trackedCitizen=0;mayorOpen=false;
        }
        void ToggleMayorPause(){
            try{
                if(mayorPaused)File.Delete(MayorFile(".pause"));else File.WriteAllText(MayorFile(".pause"),"");
                mayorPaused=!mayorPaused;
            }catch(IOException){EndMandate("Stopped");}
        }
        void CheckMandate(LiveRequest r){
            if(string.IsNullOrEmpty(r.mandate))return;
            CheckLive(mandate!=null&&mandate.token==r.mandate,"Mayor session ended.");
            CheckLive(!mayorPaused,"Mayor paused.");
            switch(r.action){
                case "status":case "economy":case "events":case "person":case "building":case "area":
                case "rail":case "search":case "clear":case "current":case "focus":case "follow":return;
                case "policy":case "speed":case "tax":case "headway":
                    CheckLive(mandate.access!="Observe","Observe only.");WatchMayorChange(r);return;
                case "station":case "build":
                    CheckLive(mandate.access=="Build","Construction disabled.");WatchMayorChange(r);return;
                default:throw new ArgumentException("Action outside the mayor's permissions.");
            }
        }
        void CheckMayorPrice(LiveRequest r,int cost){
            if(!string.IsNullOrEmpty(r.mandate)&&!r.preview)
                CheckLive(cost>=0&&cost<=mandate.budget-mayorSpent,"Exceeds remaining construction budget.");
        }
        void RecordMayorAction(LiveRequest r,LiveReply reply){
            if(string.IsNullOrEmpty(r.mandate))return;
            string action;
            switch(r.action){
                case "station":case "build":
                    var receipt=JsonUtility.FromJson<Receipt>(reply.data);
                    if(!r.preview)mayorSpent+=receipt.cost;
                    action=(r.preview?"Quote · ":"Built · ")+receipt.action+" · $"+receipt.cost;break;
                case "focus":action="Camera · lot "+r.tile;break;
                case "follow":action="Tracking · #"+r.id;break;
                case "headway":action="Line "+r.line+(r.value==0?" paused":" · "+r.value+" min");break;
                case "speed":action="Clock · "+r.value+"×";break;
                case "policy":action=r.option.Replace('_',' ')+(r.value==1?" enabled":" disabled");break;
                case "tax":action="Tax rate · "+r.value+"%";break;
                case "search":action="Search · "+r.question;break;
                case "area":case "building":action="Inspected lot "+r.tile;break;
                case "person":action="Inspected resident #"+r.id;break;
                default:action="Checked "+r.action;break;
            }
            RememberMayorChange(r,reply,action);
            mayorAfter=sim.Stats;mayorMessage="Active";
            mayorLog.Insert(0,reply.at+"   "+action);
            if(mayorLog.Count>64)mayorLog.RemoveAt(64);
        }

        bool ShowingMayorDesk=>MayorVisible||auditPage=="MayorDesk";
        Rect MayorBounds=>mayorOpen?MayorBox:R(W-163,98,142,38);
        Rect MayorBox=>R(W-427,98,406,604);
        bool MayorDeskInput(Event e){
            if(!MayorVisible||label==null||scale<=0)return false;
            bool click=e.type==EventType.MouseDown&&e.button==0;
            if(click){
                mouseUI=e.mousePosition/scale;
                if(!MayorBounds.Contains(mouseUI)){
                    mayorEditing=false;return false;
                }
            }else if(!mayorEditing||e.type==EventType.Repaint)return false;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            DrawMayorDesk();
            GUI.matrix=Matrix4x4.identity;
            return true;
        }
        // Model text can run long. Shorten it to fit and keep the rest on hover.
        void MayorNote(Rect r,string text){
            if(mayorResultStyle==null)mayorResultStyle=new GUIStyle(mayorStyle){fontSize=13,padding=new RectOffset(7,7,4,4)};
            var note=new GUIContent(text);
            for(int n=text.Length;n>0&&mayorResultStyle.CalcHeight(note,r.width)>r.height;)note.text=text.Substring(0,--n)+"…";
            if(note.text!=text&&r.Contains(mouseUI))tip=text;
            GUI.Label(r,note,mayorResultStyle);
        }
        void DrawMayorDesk(){
            if(!mayorOpen){
                Rect tab=MayorBounds;
                if(Event.current.type==EventType.Repaint)Card(tab);
                if(PrimaryButton(tab,mandate==null?"AI Mayor":"Mayor · "+mayorMessage))mayorOpen=true;
                return;
            }
            var box=MayorBox;
            if(Event.current.type==EventType.Repaint)Card(box);
            float x=box.x+18,y=box.y+14;
            Rect B(float a,float b,float w,float h=30)=>R(x+a,y+b,w,h);
            bool running=mandate!=null;
            bool click=Event.current.type==EventType.MouseDown;
            if(click){mayorEditing=false;typing=false;}
            Txt(B(0,0,145),"AI Mayor",22,White,true);
            Color accent=mayorPaused?Gold:running||mayorMessage=="Complete"?Mint:Muted;
            Fill(B(152,4,7,22),accent,4);
            Txt(B(168,0,161),mayorPaused?"Paused":mayorMessage,14,accent,true);
            if(Button(B(338,0,32),"–")){mayorOpen=false;return;}
            if(!running){
                if(Button(B(0,43,181,34),"Claude Code",mayorClaude))mayorClaude=true;
                if(Button(B(189,43,181,34),"Codex",!mayorClaude))mayorClaude=false;
            }else Txt(B(0,43,370,34),mandate.provider+"   /   "+mandate.access,16,White,true);
            Txt(B(0,85,370,24),"OBJECTIVE",12,Muted,true);
            var field=B(0,111,370,71);
            Fill(field,Soft,6);
            if(mayorStyle==null)mayorStyle=new GUIStyle(GUI.skin.textArea){font=normal,fontSize=15,
                wordWrap=true,richText=false,padding=new RectOffset(8,8,6,6),clipping=TextClipping.Clip};
            if(!running){
                if(click&&field.Contains(mouseUI))mayorEditing=true;
                GUI.SetNextControlName("mayor-goal");
                mayorGoal=GUI.TextArea(field,mayorGoal,180,mayorStyle);
                if(mayorEditing)GUI.FocusControl("mayor-goal");
                else if(GUI.GetNameOfFocusedControl()=="mayor-goal")GUI.FocusControl(null);
            }else GUI.Label(field,mandate.goal,mayorStyle);
            if(!running){
                for(int i=0;i<3;i++)if(Button(B(i*126,194,118),mayorAccess[i],mayorMode==i))mayorMode=i;
                if(mayorMode==2){
                    Txt(B(0,233,192),"Construction limit",14,White);
                    if(Button(B(198,233,32),"−"))mayorBudget=Math.Max(0,mayorBudget-1);
                    Txt(B(230,233,108),Money(mayorBudgets[mayorBudget]),16,Gold,true,1);
                    if(Button(B(338,233,32),"+"))mayorBudget=Math.Min(mayorBudgets.Length-1,mayorBudget+1);
                }else Txt(B(0,233,370),mayorMode==0?"Inspect, search and move the camera":"Also set policies, taxes, rail frequency and speed",14,Muted);
            }else{
                Txt(B(0,194,370),mandate.budget>0?"Construction   "+Money(mayorSpent)+" / "+Money(mandate.budget):
                    "Construction disabled",15,White,true);
                Fill(B(0,229,370,5),Soft,2);
                if(mayorSpent>0)Fill(B(0,229,370f*mayorSpent/mandate.budget,5),Mint,2);
                Txt(B(0,237,370),mayorPaused?"Agent actions paused. The city clock is independent.":"Live actions appear below as the game applies them.",13,Muted);
            }
            Fill(B(0,275,370,1),Line);
            var after=mayorReport?mayorAfter:sim.Stats;
            var before=mayorReport?mayorBefore:after;
            void Metric(float a,string title,int old,int now,bool money=false){
                Txt(B(a,282,125,22),title,12,Muted,true);
                Txt(B(a,305,126,25),money?Signed(now):now.ToString("N0"),19,money&&now<0?Rose:White,true);
                Txt(B(a,330,124,20),mayorReport?"Start  "+old.ToString("N0"):"Current",12,Muted);
            }
            Metric(0,"TRAFFIC",before.Traffic,after.Traffic);
            Metric(119,"DRIVERS",before.Drivers,after.Drivers);
            Metric(240,"NET / MONTH",before.Net,after.Net,true);
            Fill(B(0,360,370,1),Line);
            // A stray click elsewhere withdraws the request to clear.
            if(click&&!B(236,365,134,26).Contains(mouseUI))mayorForget=false;
            if(mayorMemory.Empty)mayorNotes=false;
            if(HudTab(B(0,365,146,26),mayorReport?"Actions · "+Money(mayorSpent):"Before you start",!mayorNotes))mayorNotes=false;
            if(!mayorMemory.Empty){
                if(HudTab(B(150,365,82,26),"Memory",mayorNotes))mayorNotes=true;
                if(mayorNotes&&!running&&HudLink(B(236,365,134,26),mayorForget?"Clear for good?":"Clear memory",mayorForget?Rose:Muted)){
                    if(mayorForget)ForgetMayorMemory();else mayorForget=true;
                }
            }
            if(mayorNotes){
                var last=mayorMemory.LastMove;
                MayorNote(B(0,396,370,76),last==null?"No changes made yet.":
                    "Last move, day "+last.day+": "+MayorMemory.Moves(last,1)+".\n"+MayorMemory.Verdict(last,FiguresNow()));
                MayorNote(B(0,474,370,59),mayorMemory.plan==""?"No plan yet.":"Plan: "+mayorMemory.plan);
            }else if(!mayorReport){
                Txt(B(0,401,370),"Uses your signed-in CLI and its model allowance.",14,White);
                Txt(B(0,430,370),"Goal, mayor memory and city data go to the provider.",14,Muted);
                Txt(B(0,459,370),"Each run handles one goal. No time jumps or saves.",14,Muted);
                Txt(B(0,488,370),"Take over to stop the agent and pause the city.",14,Muted);
            }else{
                int rows=string.IsNullOrEmpty(mayorSummary)?5:3;
                for(int i=0;i<Math.Min(rows,mayorLog.Count);i++)
                    Txt(B(0,394+25*i,370,24),mayorLog[i],14,i==0?White:Muted,i==0);
                if(mayorLog.Count==0&&running)Txt(B(0,394,370),"Waiting for "+mandate.provider+"…",14,Muted);
                if(rows==3)MayorNote(B(0,470,370,61),mayorSummary);
            }
            if(!running){
                if(SearchAvailable&&!string.IsNullOrWhiteSpace(mayorGoal)){
                    if(PrimaryButton(B(0,536,370,40),mayorReport?"Start another run":"Start AI Mayor"))StartMandate();
                }else Txt(B(0,536,370,40),"Enter a goal and return to Inspect mode",14,Gold,true,1);
            }else{
                if(Button(B(0,536,110,40),mayorPaused?"Resume":"Pause",mayorPaused)){
                    ToggleMayorPause();
                }
                if(PrimaryButton(B(118,536,148,40),"Take over")){
                    TakeOver();
                }
                if(Button(B(274,536,96,40),"Stop"))EndMandate("Stopped");
            }
        }
    }
}
