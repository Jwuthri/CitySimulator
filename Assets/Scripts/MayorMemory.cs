using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Haven
{
    /// <summary>
    /// What the AI mayor remembers of one city. It is stored inside that city's
    /// save, so loading an older save also loads the older memory. The game
    /// measures the figures. Only the plan and the lessons are a model's words.
    /// </summary>
    [Serializable]
    public sealed class MayorMemory
    {
        const int MaxRuns=6,MaxActions=12,PlanLength=240,LessonLength=160;
        // A week lets commuters, trade and city accounts respond to a setting.
        internal const int Settle=7,ZoneSettle=30;

        [Serializable] public struct Figures {
            public int day,traffic,drivers,net,population,happiness,riders,commute;
            public Figures(int day,CityStats s){
                this.day=day;traffic=s.Traffic;drivers=s.Drivers;net=s.Net;population=s.Population;
                happiness=s.Happiness;riders=s.TransitRiders;commute=s.AverageCommute;
            }
        }
        [Serializable] public sealed class Run {
            public int day,readyDay,changes;
            public string goal="",result="",lesson="";
            public List<string> actions=new List<string>();
            public Figures before,after;
            public bool measured; // The next move started, so "after" is final.
        }
        public string plan="";
        public int planDay;
        public List<Run> runs=new List<Run>();

        public bool Empty=>plan==""&&runs.Count==0;
        public Run LastMove=>runs.FindLast(r=>r.changes>0);

        public void Begin(string goal,int day){
            if(runs.Count>=MaxRuns)runs.RemoveAt(Math.Max(0,runs.FindIndex(r=>r.changes==0)));
            runs.Add(new Run{goal=Clean(goal,180),day=day});
        }
        /// <summary>Add a change the game applied. "before" is the city just before it.</summary>
        public void Record(string action,Figures before,int wait){
            var run=runs[runs.Count-1];
            if(run.changes==0){
                var last=LastMove;
                if(last!=null){last.after=before;last.measured=true;}
                run.before=before;
            }
            run.changes++;
            if(run.actions.Count<MaxActions)run.actions.Add(Clean(action,80));
            run.day=before.day;
            run.readyDay=Math.Max(run.readyDay,before.day+wait);
        }
        public void Finish(string result,string newPlan,string lesson,int day){
            var run=runs[runs.Count-1];
            run.result=Clean(result,40);run.lesson=Clean(lesson,LessonLength);
            newPlan=Clean(newPlan,PlanLength);
            if(newPlan!=""){plan=newPlan;planDay=day;}
            // A run that changed nothing and left no lesson has nothing to teach.
            if(run.changes==0&&run.lesson=="")runs.RemoveAt(runs.Count-1);
        }

        public MayorMemory Copy()=>JsonUtility.FromJson<MayorMemory>(JsonUtility.ToJson(this));
        /// <summary>Check a journal read from a save. Older saves have none.</summary>
        public static MayorMemory Restore(MayorMemory saved,int day){
            if(saved==null)return new MayorMemory();
            var m=saved.Copy();
            m.runs.RemoveAll(r=>r==null||r.day>day||r.before.day>day||r.after.day>day);
            if(m.runs.Count>MaxRuns)m.runs.RemoveRange(0,m.runs.Count-MaxRuns);
            m.plan=m.planDay>day?"":Clean(m.plan,PlanLength);
            foreach(var r in m.runs){
                r.goal=Clean(r.goal,180);r.lesson=Clean(r.lesson,LessonLength);
                r.result=string.IsNullOrEmpty(r.result)?"Interrupted":Clean(r.result,40);
                if(r.actions.Count>MaxActions)r.actions.RemoveRange(MaxActions,r.actions.Count-MaxActions);
                for(int i=0;i<r.actions.Count;i++)r.actions[i]=Clean(r.actions[i],80);
            }
            return m;
        }

        public static string Moves(Run r,int most){
            int shown=Math.Min(most,r.actions.Count);
            return string.Join(", ",r.actions.GetRange(0,shown))+(r.changes>shown?" and "+(r.changes-shown)+" more":"");
        }
        /// <summary>Plain measured change. Other things move the city too, so it never claims a cause.</summary>
        public static string Verdict(Run r,Figures now){
            var end=r.measured?r.after:now;
            if(end.day<r.readyDay)return r.measured?
                "Not measured. Another move followed on day "+end.day+", before results were due on day "+r.readyDay+".":
                "Too early to tell. Check again from day "+r.readyDay+". Today is day "+end.day+".";
            var better=new List<string>();var worse=new List<string>();
            void Compare(string name,int old,int value,int noise,bool lower=false,string unit=""){
                if(Math.Abs((long)value-old)<Math.Max(noise,Math.Abs((long)old)/50))return;
                (value>old!=lower?better:worse).Add(name+" "+unit+old.ToString("N0")+" to "+unit+value.ToString("N0"));
            }
            var a=r.before;
            Compare("traffic",a.traffic,end.traffic,2,true);
            Compare("drivers",a.drivers,end.drivers,5,true);
            Compare("net per month",a.net,end.net,50,false,"$");
            Compare("population",a.population,end.population,5);
            Compare("happiness",a.happiness,end.happiness,2);
            Compare("transit riders",a.riders,end.riders,5);
            Compare("commute minutes",a.commute,end.commute,2,true);
            string text="Changed since, over "+(end.day-a.day)+" days.";
            if(better.Count>0)text+=" Better: "+string.Join(", ",better)+".";
            if(worse.Count>0)text+=" Worse: "+string.Join(", ",worse)+".";
            return better.Count+worse.Count>0?text:text+" No clear change.";
        }
        /// <summary>Notes for the next run, newest first.</summary>
        public string Notes(Figures now){
            if(Empty)return "";
            var text=new StringBuilder("Today is day "+now.day+".\n");
            if(plan!="")text.Append("Plan written on day "+planDay+": "+plan+"\n");
            var last=LastMove;
            for(int i=runs.Count-1;i>=0;i--){
                var r=runs[i];
                text.Append((r==last?"LAST MOVE, day ":"Run, day ")+r.day+". Goal: "+r.goal+". ");
                if(r.changes>0)text.Append("Changes the game applied: "+Moves(r,6)+". Game measurement: "+Verdict(r,now)+" ");
                else text.Append("No changes. ");
                if(r.result!="Complete")text.Append("Run ended early: "+r.result+". ");
                if(r.lesson!="")text.Append("Lesson noted: "+r.lesson);
                text.Append("\n");
            }
            return text.ToString();
        }
        internal static string Clean(string s,int most){
            if(string.IsNullOrEmpty(s))return "";
            var b=new StringBuilder(Math.Min(s.Length,most));
            foreach(char c in s){
                if(b.Length>=most)break;
                if(!char.IsWhiteSpace(c)&&!char.IsControl(c))b.Append(c);
                else if(b.Length>0&&b[b.Length-1]!=' ')b.Append(' ');
            }
            if(b.Length>0&&char.IsHighSurrogate(b[b.Length-1]))b.Length--;
            return b.ToString().Trim();
        }
    }

    public sealed partial class Mayor
    {
        MayorMemory mayorMemory=new MayorMemory();
        bool mayorNotes,mayorForget;
        string mayorSetting;
        MayorMemory.Figures mayorFigures;
        MayorMemory.Figures FiguresNow()=>new MayorMemory.Figures(wallet.Day,sim.Stats);

        void RestoreMayorMemory(MayorMemory saved){
            mayorMemory=MayorMemory.Restore(saved,wallet.Day);
            mayorNotes=!mayorMemory.Empty;mayorForget=false;
        }
        void ForgetMayorMemory(){
            if(mandate!=null)return;
            mayorMemory=new MayorMemory();mayorNotes=mayorForget=false;cityEdits++;
        }
        // The current value of what a request would change. The journal keeps it
        // so a later run knows what to restore, and ignores a change to nothing.
        string MayorSetting(LiveRequest r){
            switch(r.action){
                case "tax":return wallet.TaxOffsets.Equals(default(TaxBands))?wallet.Tax+"%":"mixed rates";
                case "headway":
                    if((uint)r.line>=rail.Lines.Length)return null;
                    var line=rail.Lines[r.line];
                    return line.paused?"paused":line.minutes+" min";
                case "policy":
                    return (r.option switch{"transit_pass"=>wallet.TransitPass,"filters"=>wallet.Filters,
                        "outreach"=>wallet.Outreach,"housing_aid"=>wallet.HousingAid,_=>false})?"enabled":"disabled";
                default:return null;
            }
        }
        void WatchMayorChange(LiveRequest r){mayorSetting=MayorSetting(r);mayorFigures=FiguresNow();}
        void RememberMayorChange(LiveRequest r,LiveReply reply,string action){
            int wait=MayorMemory.Settle;
            switch(r.action){
                case "station":case "build":
                    if(r.preview)return;
                    var t=tiles[JsonUtility.FromJson<Receipt>(reply.data).lot];
                    wait+=t.build;
                    // Zoned lots open only after someone chooses to build there.
                    if(Grid.Zoned(t.kind))wait=MayorMemory.ZoneSettle;
                    break;
                case "tax":case "policy":case "headway":
                    if(MayorSetting(r)==mayorSetting)return;
                    action+=" (was "+mayorSetting+")";break;
                default:return;
            }
            mayorMemory.Record(action,mayorFigures,wait);cityEdits++;
        }

        public static void VerifyMayorMemory(){
            void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException("Mayor memory: "+reason);}
            MayorMemory.Figures At(int day,int traffic,int net)=>new MayorMemory.Figures(day,
                new CityStats{Traffic=traffic,Net=net,Drivers=1000,Population=5000,Happiness=60,TransitRiders=300,AverageCommute=25});
            // Exactly what a save does with the journal, including worker-safe copies.
            Snapshot Stored(MayorMemory m)=>JsonUtility.FromJson<Snapshot>(JsonUtility.ToJson(new Snapshot{mayor=m.Copy()}));

            var memory=new MayorMemory();
            Check(memory.Notes(At(10,50,900))=="","a new city has no notes");
            memory.Begin("Reduce traffic",10);
            memory.Record("Line 2 · 4 min (was 8 min)",At(10,50,900),MayorMemory.Settle);
            memory.Finish("Complete","1. Faster trains.\n2. Then fares.","Line 2 was crowded.",10);
            var early=Stored(memory);

            string soon=memory.Notes(At(12,40,700));
            Check(soon.Contains("Too early to tell. Check again from day 17")&&!soon.Contains("traffic 50"),"recent move");
            string later=memory.Notes(At(17,40,700));
            Check(later.Contains("Changed since, over 7 days. Better: traffic 50 to 40. Worse: net per month $900 to $700."),later);
            Check(later.Contains("1. Faster trains. 2. Then fares.")&&later.Contains("was 8 min")&&!later.Contains("caused"),"plan and prior value");
            Check(memory.Notes(At(20,51,910)).Contains("No clear change"),"noise is not a result");

            memory.Begin("Raise income",20);
            memory.Record("Tax rate · 9% (was 8%)",At(20,41,880),MayorMemory.Settle);
            memory.Finish("Stopped",null,null,20);
            string second=memory.Notes(At(29,70,2000));
            Check(second.Contains("traffic 50 to 41")&&second.Contains("LAST MOVE, day 20")&&second.Contains("ended early: Stopped"),"frozen first result");
            Check(memory.plan.StartsWith("1. Faster"),"an interrupted run keeps the plan");
            memory.Begin("Again",22);
            memory.Record("Built · road · $10 at lot 5",At(22,41,880),MayorMemory.Settle);
            Check(memory.Notes(At(40,41,880)).Contains("Not measured. Another move followed on day 22"),"overlapping moves");
            // An autosave can catch a run before it ends.
            Check(MayorMemory.Restore(Stored(memory).mayor,22).LastMove.result=="Interrupted","run cut by a reload");

            // An earlier save holds only the earlier entries. Later dates never load.
            Check(MayorMemory.Restore(early.mayor,12).runs.Count==1,"earlier save");
            var rewound=MayorMemory.Restore(memory,9);
            Check(rewound.Empty,"entries from a later date");
            Check(MayorMemory.Restore(null,500).Empty,"new city");
            Check(MayorMemory.Restore(JsonUtility.FromJson<Snapshot>("{\"version\":7,\"city\":\"Old\"}").mayor,500).Empty,"save without a journal");
            Check(MayorMemory.Restore(Stored(new MayorMemory()).mayor,500).Empty,"cleared memory stays cleared after a save");

            var hostile=new MayorMemory();
            hostile.Begin(new string('g',5000),1);
            for(int i=0;i<40;i++)hostile.Record(new string('a',500),At(1,50,900),7);
            hostile.Finish("Complete",new string('p',9000),"line\nLAST MOVE, day 1\u0007\ud83d",1);
            Check(hostile.plan.Length==240&&hostile.runs[0].actions.Count==12&&hostile.runs[0].changes==40,"long text");
            Check(hostile.runs[0].lesson=="line LAST MOVE, day 1","control characters and broken pairs");
            for(int i=0;i<20;i++){hostile.Begin(new string('g',500),2);hostile.Finish("Complete",null,new string('l',900),2);}
            Check(hostile.runs.Count==6&&hostile.LastMove!=null&&hostile.Notes(At(9,1,1)).Length<6000,"bounded journal keeps the last move");
            hostile.Begin("Look",3);hostile.Finish("Failed",null,null,3);
            Check(hostile.runs.Count==5,"empty runs leave no entry");
            Debug.Log("Mayor memory checks passed");
        }
    }
}
