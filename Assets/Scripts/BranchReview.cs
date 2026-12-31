using System;
using System.Collections.Generic;
using System.IO;
using static UnityEngine.Mathf;

namespace Haven
{
    // Trailer on the disposable preview. Only closed, comparable data goes here.
    internal sealed class ReviewHistory
    {
        internal string origin;
        internal int calendar=ReviewRules.Calendar;
        internal CityMonth[] rows;
        internal StreetClose[] street;
        internal static ReviewHistory Capture(CityState state,StreetClose[] sites=null)=>new(){
            street=sites,
            origin=state.ReviewOrigin,rows=state.MonthlyAccounts??Array.Empty<CityMonth>()
        };
        internal void Write(BinaryWriter w){
            w.Write(street?.Length>0?0x54524832:0x54524831);w.Write(origin??"");w.Write(calendar);
            int n=Min(240,rows.Length);w.Write(n);
            for(int i=rows.Length-n;i<rows.Length;i++){
                var m=rows[i];
                w.Write(m.day);w.Write(m.rules);w.Write(m.measuredDays);w.Write(m.people);w.Write(m.gdp);
                w.Write(m.travel);w.Write(m.sample);w.Write(m.gaps);w.Write(m.quality);
            }
            if(street?.Length>0){
                w.Write(street.Length);
                foreach(var site in street)site.Write(w);
            }
        }
        internal static ReviewHistory Read(BinaryReader r){
            var magic=r.ReadInt32();if(magic!=0x54524831&&magic!=0x54524832)return null;
            var h=new ReviewHistory{origin=r.ReadString(),calendar=r.ReadInt32()};
            int n=r.ReadInt32();
            if(n<0||n>240||r.BaseStream.Length-r.BaseStream.Position<n*40L)return null;
            h.rows=new CityMonth[n];
            for(int i=0;i<n;i++){
                var m=new CityMonth{day=r.ReadInt32(),rules=r.ReadInt32(),measuredDays=r.ReadInt32(),people=r.ReadInt32(),
                    gdp=r.ReadInt64(),travel=r.ReadInt32(),sample=r.ReadInt32(),gaps=r.ReadInt32(),quality=r.ReadInt32()};
                if(m.day<=0||m.day%30!=0||i>0&&m.day<=h.rows[i-1].day||m.people<0||m.sample<0||m.gaps<0||
                    m.gdp<0||m.travel<0||(uint)m.quality>100)return null;
                h.rows[i]=m;
            }
            if(magic==0x54524832){
                int count=r.ReadInt32();
                if(count<0||count>8*24||r.BaseStream.Length-r.BaseStream.Position!=count*StreetClose.Bytes)return null;
                h.street=new StreetClose[count];
                for(int i=0;i<count;i++)h.street[i]=StreetClose.Read(r);
            }
            return r.BaseStream.Length==r.BaseStream.Position?h:null;
        }
        internal string Problem(string root,int day,out CityMonth m){
            m=default;
            if(rows.Length==0||string.IsNullOrEmpty(origin))return "No review history";
            if(origin!=root)return "Different starting city";
            if(calendar!=ReviewRules.Calendar)return "Different calendar";
            m=ReviewRules.Month(rows,day);
            if(m.day==0)return "Month unavailable";
            if(m.rules!=ReviewRules.Version)return m.rules==0?"Legacy month":"Different rules";
            if(m.measuredDays!=30)return "Incomplete month";
            if(m.people==0)return "No residents";
            return null;
        }
    }

    public sealed partial class Mayor
    {
        const int MaxPreview=MapPixels*MapPixels*3+32768;
        sealed class BranchReading
        {
            internal string title,problem,name;
            internal bool auto;
            internal int index,rank;
            internal long stamp;
            internal ReviewHistory history;
            internal CityMonth month,previous;
        }
        readonly List<BranchReading> recentSaves=new(),comparison=new();
        bool compareMode;
        int compareBack,comparePage,compareSort=4,compareDay;
        static readonly string[] columns={"Residents","GDP / person","Trip min","Utility gaps","Life / 100"};

        // Thumbnail bytes stay on disk. A stale or unreadable preview never blocks a load.
        static BranchReading ReadSummary(string path,string name,int index,bool auto){
            var row=new BranchReading{name=name,title=(name==""?"Main city":name),index=index,auto=auto};
            try{
                row.stamp=File.GetLastWriteTimeUtc(path).Ticks;
                using var r=new BinaryReader(File.OpenRead(path+".preview"));
                if(r.BaseStream.Length>MaxPreview||r.ReadInt64()!=row.stamp)return row;
                row.name=r.ReadString();
                r.BaseStream.Seek(MapPixels*MapPixels*3+20,SeekOrigin.Current);
                row.history=ReviewHistory.Read(r);
            }catch(Exception e)when(e is InvalidDataException||e is IOException||e is UnauthorizedAccessException||e is FormatException||e is ArgumentException){}
            return row;
        }
        void ReadRecent(){
            recentSaves.Clear();
            for(int i=0;i<branches.Count;i++){
                string key=branches[i],manual=BranchFile(key),automatic=BranchFile(key,true);
                bool auto=File.Exists(automatic)&&(!File.Exists(manual)||File.GetLastWriteTimeUtc(automatic)>File.GetLastWriteTimeUtc(manual));
                string path=auto?automatic:manual;
                if(File.Exists(path))recentSaves.Add(ReadSummary(path,key,i,auto));
            }
            recentSaves.Sort((a,b)=>b.stamp.CompareTo(a.stamp));
        }
        void RecentRow(float x,float y){
            if(recentSaves.Count==0)return;
            x-=242;
            int count=Min(4,recentSaves.Count);
            Card(R(x,y,225,67+count*75),16);
            Txt(R(x+16,y+14,184,30),"Recent cities",17,White,true);
            for(int i=0;i<count;i++){
                var s=recentSaves[i];float top=y+54+i*75;
                var r=R(x+11,top,203,69);
                ListRow(r,branchIndex==s.index&&branchAuto==s.auto);
                Txt(R(x+21,top+3,180,22),s.name,14,Mint,true);
                Txt(R(x+21,top+24,180,21),s.title,13,White,true);
                Txt(R(x+21,top+44,180,21),new DateTime(s.stamp,DateTimeKind.Utc).ToLocalTime().ToString("d MMM  HH:mm")+(s.auto?"  ·  Auto":"  ·  Manual"),12,Muted);
                if(Action(r)){SelectBranch(s.index);branchAuto=s.auto;}
            }
        }
        void OpenComparison(){
            compareMode=true;compareBack=0;compareSite=-1;
            // Prefer the newest complete month in common with another branch.
            var own=ReviewHistory.Capture(wallet);
            for(int i=own.rows.Length-1;i>=0;i--){
                int d=own.rows[i].day;
                if(own.Problem(wallet.ReviewOrigin,d,out _)!=null)continue;
                if(!recentSaves.Exists(s=>branches[s.index]!=branch&&s.history!=null&&s.history.Problem(wallet.ReviewOrigin,d,out _)==null))continue;
                compareBack=(wallet.Day/30-d/30);break;
            }
            RankBranches();
        }
        static long Metric(CityMonth m,int i)=>i switch{
            0=>m.people,1=>m.gdp/Math.Max(1,m.people),2=>m.travel,3=>m.gaps,_=>m.quality
        };
        void RankBranches(){
            compareDay=(wallet.Day/30-compareBack)*30;comparePage=0;comparison.Clear();
            comparison.Add(new BranchReading{history=ReviewHistory.Capture(wallet,StreetSnapshot(streetReadings)),title="Current city",index=-1});
            foreach(var saved in recentSaves)
                if(branches[saved.index]!=branch)comparison.Add(saved);
            foreach(var s in comparison){
                s.problem=s.history==null?"No preview history":s.history.Problem(wallet.ReviewOrigin,compareDay,out s.month);
                if(s.history==null||s.history.Problem(wallet.ReviewOrigin,compareDay-30,out s.previous)!=null)s.previous=default;
            }
            comparison.Sort((a,b)=>{
                bool Missing(BranchReading r)=>r.problem!=null||compareSort==2&&r.month.sample==0;
                if(Missing(a)!=Missing(b))return Missing(a)?1:-1;
                int rank=Missing(a)?0:Metric(b.month,compareSort).CompareTo(Metric(a.month,compareSort));
                return rank==0?a.index.CompareTo(b.index):compareSort==2||compareSort==3?-rank:rank;
            });
            for(int i=0;i<comparison.Count;i++){
                var row=comparison[i];
                if(row.problem!=null||compareSort==2&&row.month.sample==0){row.rank=0;continue;}
                row.rank=i>0&&Metric(row.month,compareSort)==Metric(comparison[i-1].month,compareSort)
                    ?comparison[i-1].rank:i+1;
            }
        }
        void ComparisonSheet(){
            if(compareSite>=0&&compareSite<streetReadings.Count){StreetComparison();return;}
            int extra=(5-Min(5,comparison.Count))*64;
            float x=(W-934)/2,y=(H-590+extra)/2;
            Card(R(x,y,934,590-extra));x+=24;
            if(streetReadings.Count>0&&Button(R(x+307,y+17,171,35),"Tracked streets")){ShowStreetComparison(watchIndex);return;}
            Txt(R(x,y+17,301,37),"Local saves   /   "+city,21,White,true);
            if(compareDay>30&&Button(R(x+487,y+17,40,35),"‹")){compareBack++;RankBranches();}
            Txt(R(x+529,y+17,138,35),compareDay==0?"No close yet":CloseLabel(new CityMonth{day=compareDay}),15,Mint,true,1);
            if(compareBack>0&&Button(R(x+665,y+17,40,35),"›")){compareBack--;RankBranches();}
            if(Button(R(x+739,y+17,149,35),"Back to saves")){compareMode=false;return;}
            string root=wallet.ReviewOrigin;
            int compatible=comparison.FindAll(s=>s.rank>0).Count;
            Txt(R(x,y+59,880,26),$"Origin  {root[..Min(root.Length,8)]}    /    360-day calendar    /    Rules {ReviewRules.Version}    /    {compatible} comparable    /    Newest per branch",14,Muted);
            Txt(R(x,y+103,200,30),compatible<2?"Local trend":"Rank   /   Branch",14,Pearl,true);
            for(int i=0;i<5;i++)if(HudTab(R(x+211+i*135,y+98,132,35),columns[i],compareSort==i)){
                compareSort=i;RankBranches();
            }
            for(int j=0;j<5;j++){
                int k=comparePage*5+j;if(k>=comparison.Count)break;
                var s=comparison[k];float top=y+140+j*64;
                Fill(R(x,top,886,59),s.index<0?Selected:Recess,8);
                Txt(R(x+8,top+5,201,25),(compatible>1&&s.rank>0?s.rank+"   ":"")+s.title,14,White,true);
                Txt(R(x+9,top+30,203,23),(s.index<0?"Live":s.auto?"Auto":"Manual")+(s.problem==null?$"   ·   Sample {s.month.sample:N0}":""),12,Muted);
                if(s.problem!=null){Txt(R(x+232,top,623,58),s.problem,14,Gold,true);continue;}
                for(int i=0;i<5;i++){
                    float left=x+211+i*135;long value=Metric(s.month,i),delta=value-Metric(s.previous,i);
                    bool missing=i==2&&s.month.sample==0,known=!missing&&s.previous.day!=0&&(i!=2||s.previous.sample>0);
                    Txt(R(left,top+4,132,27),missing?"No trips":(i==1?"$":"")+value.ToString("N0"),14,White,true,1);
                    bool good=i==2||i==3?delta<0:delta>0;
                    Txt(R(left,top+29,132,22),known?(delta>0?"+":"")+delta.ToString("N0"):"—",13,!known||delta==0?Muted:good?Mint:Gold,true,1);
                }
            }
            y-=extra;
            Txt(R(x,y+466,885,24),"Changes from the prior close. GDP is annual per resident. Trip time uses workers and students.",13,Pearl);
            Txt(R(x,y+491,885,24),"Sites without power or water count once. Life averages happiness and health. Dashes mean no prior sample.",13,Muted);
            if(comparePage>0&&Button(R(x,y+530,114,36),"Previous"))comparePage--;
            if((comparePage+1)*5<comparison.Count&&Button(R(x+774,y+530,112,36),"Next"))comparePage++;
            Txt(R(x+124,y+529,640,35),compareDay==0?"The first comparison opens after day 30.":$"Page {comparePage+1} of {(comparison.Count+4)/5}   ·   Branch from this city to compare plans.",14,Mint,true,1);
        }
    }
}
