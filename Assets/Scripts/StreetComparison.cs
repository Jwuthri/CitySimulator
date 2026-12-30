using System;
using System.IO;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Append-only monthly snapshots. Replacing the array keeps the autosave worker's copy immutable.
    [Serializable]
    internal struct StreetClose
    {
        public long baseline,paid;
        public int day,id,days,mask,people,capacity,jobs,posts,value;
        internal const int Bytes=52;
        internal bool Valid=>baseline!=0&&paid>=0&&day>0&&day%30==0&&(uint)id<Count&&(uint)days<=30&&
            mask>=-1&&mask<=255&&people>=0&&capacity>=0&&jobs>=0&&posts>=0;
        internal void Write(BinaryWriter w){
            w.Write(baseline);w.Write(paid);w.Write(day);w.Write(id);w.Write(days);w.Write(mask);
            w.Write(people);w.Write(capacity);w.Write(jobs);w.Write(posts);w.Write(value);
        }
        internal static StreetClose Read(BinaryReader r){
            var s=new StreetClose{baseline=r.ReadInt64(),paid=r.ReadInt64(),day=r.ReadInt32(),id=r.ReadInt32(),
                days=r.ReadInt32(),mask=r.ReadInt32(),people=r.ReadInt32(),capacity=r.ReadInt32(),
                jobs=r.ReadInt32(),posts=r.ReadInt32(),value=r.ReadInt32()};
            if(!s.Valid)throw new InvalidDataException("Invalid street summary");
            return s;
        }
    }

    public sealed partial class Mayor
    {
        static readonly string[] gapNames={"Street","Power","Water","School","Clinic","Waste","Police","Fire"};
        static readonly Layer[] gapLayers={Layer.Traffic,Layer.Power,Layer.Water,Layer.Education,Layer.Health,Layer.Waste,Layer.Police,Layer.Fire};
        static int MissingServices(Tile t)=>CitySim.FailedChecks(t);
        static int GapCount(int mask)=>Unity.Mathematics.math.countbits((uint)mask);
        static string GapList(int mask){
            if(mask==0)return "All checks passed";
            string s="";
            for(int i=0;i<8;i++)if((mask&(1<<i))!=0)s+=(s==""?"":" · ")+gapNames[i];
            return s;
        }
        int compareSite=-1;
        void StartReading(StreetReading r){
            r.baseline=BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0);
            r.startTracking=wallet.Day;r.serviceMask=MissingServices(tiles[r.id]);r.closes=null;r.paid=0;
        }
        void RecordStreetClose(){
            int day=wallet.Day;
            foreach(var r in streetReadings){
                if(!SameSite(r))r.removed=true;
                if(day==0||day%30!=0||r.closes?.Length>0&&r.closes[^1].day>=day)continue;
                var t=tiles[r.id];int prior=Min(23,r.closes?.Length??0);
                var entries=new StreetClose[prior+1];
                if(prior>0)Array.Copy(r.closes,r.closes.Length-prior,entries,0,prior);
                entries[prior]=new StreetClose{baseline=r.baseline,day=day,id=r.id,days=Clamp(day-r.startTracking,0,30),
                    mask=r.removed?-1:MissingServices(t),paid=r.paid,people=t.kind==Kind.Homes?Max(0,t.people):0,
                    capacity=t.kind==Kind.Homes?Max(0,Catalog.Capacity(t)):0,jobs=Max(0,Catalog.FilledJobs(t)),
                    posts=Max(0,Catalog.JobCapacity(t)),value=t.value};
                r.closes=entries;
            }
        }
        static StreetClose[] StreetSnapshot(IEnumerable<StreetReading> list){
            if(list==null)return null;
            List<StreetClose> result=null;
            foreach(var r in list)if(r.closes?.Length>0)(result??=new()).AddRange(r.closes);
            return result?.ToArray();
        }
        static string SiteProblem(ReviewHistory history,string origin,StreetReading r,int day,out StreetClose found){
            found=default;
            if(history==null)return "No preview history";
            string problem=history.Problem(origin,day,out _);
            if(problem!=null&&problem!="No residents")return problem;
            if(history.street==null)return "No tracked history at this close";
            bool other=false,tracked=false;
            foreach(var row in history.street){
                if(row.id!=r.id)continue;
                if(row.baseline!=r.baseline){other=true;continue;}
                tracked=true;
                if(row.day!=day)continue;
                found=row;
                return row.mask<0?"Site replaced · excluded":row.days<30?$"Partial sample · {row.days}/30 days":null;
            }
            return tracked?"No matching close":other?"Different baseline":"Address not tracked";
        }
        void ShowStreetComparison(int index){
            compareSite=Clamp(index,0,streetReadings.Count-1);comparePage=0;
            if(compareSite<0)return;
            var r=streetReadings[compareSite];
            if(r.closes==null)return;
            for(int i=r.closes.Length-1;i>=0;i--){
                int d=r.closes[i].day;
                if(r.closes[i].days!=30)continue;
                foreach(var s in comparison)if(s.index>=0&&branches[s.index]!=branch&&SiteProblem(s.history,wallet.ReviewOrigin,r,d,out _)==null){
                    compareDay=d;compareBack=(wallet.Day-d)/30;return;
                }
            }
        }
        void StreetComparison(){
            var r=streetReadings[compareSite];
            float x=(W-950)/2,y=(H-600)/2;
            Card(R(x,y,950,600));x+=23;
            if(Button(R(x,y+17,38,35),"‹"))ShowStreetComparison((compareSite+streetReadings.Count-1)%streetReadings.Count);
            if(Button(R(x+335,y+17,38,35),"›"))ShowStreetComparison((compareSite+1)%streetReadings.Count);
            r=streetReadings[compareSite];
            Txt(R(x+44,y+16,285,36),Names[(int)r.use]+"   /   "+Location(r.id),19,White,true,1);
            if(compareDay>30&&Button(R(x+465,y+17,38,35),"‹")){compareBack++;RankBranches();}
            if(compareBack>0&&Button(R(x+693,y+17,38,35),"›")){compareBack--;RankBranches();}
            Txt(R(x+506,y+16,182,36),compareDay==0?"No close yet":CloseLabel(new CityMonth{day=compareDay})+"  ·  Closed",15,Mint,true,1);
            if(Button(R(x+758,y+17,147,35),"City totals")){compareSite=-1;RankBranches();return;}
            int checks=r.use==Kind.Homes?8:6;
            Txt(R(x,y+64,895,27),$"Baseline   Day {r.day}     /     {r.residents} residents     /     {r.jobs} jobs     /     {r.gaps} missing services     /     "+(SameSite(r)?"Today   "+StreetGaps(tiles[r.id])+" missing":"Site replaced today"),14,Pearl,true);
            Txt(R(x,y+104,162,26),"Branch",14,Muted,true);
            Txt(R(x+165,y+104,135,26),"Residents",14,Muted,true,1);
            Txt(R(x+305,y+104,115,26),"Filled jobs",14,Muted,true,1);
            Txt(R(x+425,y+104,132,26),"Works paid",14,Muted,true,1);
            Txt(R(x+570,y+104,320,26),"Missing services",14,Mint,true);
            for(int i=0;i<5;i++){
                int at=comparePage*5+i;if(at>=comparison.Count)break;
                var s=comparison[at];float top=y+138+i*64;
                Fill(R(x,top,904,60),s.index<0?Selected:Recess,8);
                Txt(R(x+10,top,151,59),s.title,14,White,true);
                string issue=SiteProblem(s.history,wallet.ReviewOrigin,r,compareDay,out var m);
                if(issue!=null){Txt(R(x+190,top,670,59),issue,14,Gold,true);continue;}
                void Reading(float left,float width,int n,int cap,int start){
                    Txt(R(x+left,top+4,width,25),cap>0?$"{n} / {cap}":"—",14,White,true,1);
                    if(cap>0)Txt(R(x+left,top+30,width,23),WatchSigned(n-start),13,Pearl,true,1);
                }
                Reading(165,135,m.people,m.capacity,r.residents);Reading(305,115,m.jobs,m.posts,r.jobs);
                Txt(R(x+425,top,132,59),"$"+m.paid.ToString("N0"),14,White,true,1);
                int n=GapCount(m.mask),delta=n-r.gaps;
                Txt(R(x+570,top+3,325,25),$"{n} / {checks}     {WatchSigned(delta)} since tracking",14,delta>0?Gold:delta<0?Mint:White,true);
                Txt(R(x+570,top+29,325,25),GapList(m.mask),12,Pearl);
            }
            Txt(R(x,y+464,900,24),"Changes use the shared baseline. Works include paid single-site edits since tracking, excluding roads.",14,Pearl);
            Txt(R(x,y+491,900,24),r.startTracking!=r.day?"Legacy baseline · new records from day "+r.startTracking:
                "Missing at baseline   /   "+GapList(r.serviceMask)+"     ·     "+checks+" service checks per address",13,Muted);
            if(comparePage>0&&Button(R(x,y+538,110,37),"Previous"))comparePage--;
            if((comparePage+1)*5<comparison.Count&&Button(R(x+790,y+538,114,37),"Next"))comparePage++;
            Txt(R(x+120,y+535,656,39),$"Address {compareSite+1} / {streetReadings.Count}    ·    Page {comparePage+1} / {(comparison.Count+4)/5}    ·    Up to 24 closes per address",14,Mint,true,1);
        }
    }
}