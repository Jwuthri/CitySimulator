using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The survey supplies frequencies only. Work sites, queues and crews
    // exist on the playable city clock, independent of real service requests.
    internal sealed class ParisUpkeep : ParisLocalLayer
    {
        [Serializable] sealed class Survey
        {
#pragma warning disable 0649
            public int version,days,records,included;
            public string source,edition;
            public Cell[] cells;
        }
        [Serializable] sealed class Cell
        {
            public int index,cleaning,bulky,repairs;
#pragma warning restore 0649
            internal int Total=>cleaning+bulky+repairs;
            internal int road;
        }
        const int Slots=96,BaseCrews=9,Extra=4;
        static readonly string[] taskNames={"Cleaning","Collection","Repairs"};
        static readonly int[] duration={2,3,6};
        Survey survey;
        Work[] work;
        int slot=int.MinValue,pending,busy,done;

        struct Work
        {
            internal int clean,collect,fix,task,left,wait;
            internal int Queue=>clean+collect+fix;
            internal int Pressure=>Min(40,clean*2+collect*6+fix*10+(left>0?4:0));
            internal void Start(){
                if(fix>0){task=2;fix--;}
                else if(collect>0){task=1;collect--;}
                else{task=0;clean--;}
                left=duration[task];wait=0;
            }
        }

        static bool Street(Tile t)=>t.kind==Kind.Road&&t.mapped&&!t.publicPath&&!t.submergedRoad;
        // Nearest street to this bin's centre, never the complainant's address.
        int Anchor(int index){
            int x0=index%16*32,z0=index/16*32,best=-1,score=int.MaxValue;
            for(int z=0;z<32;z++)
            for(int x=0;x<32;x++){
                int id=Grid.Index(x0+x,z0+z);
                if(!Street(city.Tiles[id]))continue;
                int dx=x*2-31,dz=z*2-31,d=dx*dx+dz*dz;
                if(d<score){best=id;score=d;}
            }
            return best;
        }

        internal override void Load(string folder){
            var doc=JsonUtility.FromJson<Survey>(File.ReadAllText(Path.Combine(folder,"ParisUpkeep.json")));
            if(doc?.version!=1||doc.days<90||doc.days>92||doc.cells==null||
                doc.cells.Length<1||doc.cells.Length>256||doc.records<doc.included)
                throw new InvalidDataException("Invalid Paris upkeep survey");
            int last=-1,keep=0,total=0;
            foreach(var c in doc.cells){
                if(c==null||c.index<=last||c.index>=256||c.cleaning<0||c.bulky<0||c.repairs<0||c.Total<20)
                    throw new InvalidDataException("Invalid Paris upkeep cell");
                last=c.index;total=checked(total+c.Total);
                c.road=Anchor(c.index);
                if(c.road>=0)doc.cells[keep++]=c;
            }
            if(total!=doc.included||keep==0)throw new InvalidDataException("Incomplete Paris upkeep coverage");
            Array.Resize(ref doc.cells,keep);
            survey=doc;work=new Work[keep];
            points.Clear();pressure.Clear();
            foreach(var c in doc.cells)points.Add(Grid.Pos(c.road%Grid.N,c.road/Grid.N));
            slot=int.MinValue;
            source="Ville de Paris · Dans Ma Rue";
            edition=doc.edition;
            status="Historical · 3-month delay";
            action="+4 street crews";
            effect="Clear queues faster and ease road pressure";
            daily=80;
        }

        static float Draw(uint seed)=>(Geo.Hash(seed)>>8)*(1f/16777216f);
        void Advance(int step){
            if(step%Slots==0)done=0;
            int hour=((step%Slots+Slots)%Slots)/4;
            float weight=hour>=7&&hour<19?1.5f:.5f;
            float unit=weight/(survey.days*Slots);
            busy=0;
            for(int i=0;i<work.Length;i++){
                var c=survey.cells[i];
                ref var w=ref work[i];
                if(w.left>0&&--w.left==0)done++;
                if(w.left>0)busy++;
                uint key=unchecked((uint)(step*1024+c.index*4));
                // Bundle reports into rounds. Temper extreme reporting volumes
                // with a square-root blend around the coverage-wide mean.
                if(w.clean<8&&Draw(key)<unit*Volume(c.cleaning,315)/10)w.clean++;
                if(w.collect<8&&Draw(key+1)<unit*Volume(c.bulky,376)/10)w.collect++;
                if(w.fix<8&&Draw(key+2)<unit*Volume(c.repairs,71)/4)w.fix++;
                if(w.Queue>0)w.wait++;
            }
            // Each crew serves one work site. Existing jobs finish if the
            // player withdraws the extra shift. Older queues gain priority.
            int limit=BaseCrews+(policy?Extra:0);
            while(busy<limit){
                int best=-1,score=0;
                for(int i=0;i<work.Length;i++){
                    ref var w=ref work[i];
                    if(w.left>0||w.Queue==0)continue;
                    int rank=w.wait+2*w.fix+w.collect;
                    if(rank>score){best=i;score=rank;}
                }
                if(best<0)break;
                work[best].Start();busy++;
            }
        }
        static float Volume(int reports,int mean)=>.5f*(reports+Sqrt(reports*mean));

        void Publish(){
            pressure.Clear();pending=0;
            for(int i=0;i<work.Length;i++){
                ref var w=ref work[i];
                pending+=w.Queue;
                if(w.Pressure==0)continue;
                int id=survey.cells[i].road;
                if(Street(city.Tiles[id]))pressure[id]=w.Pressure;
            }
        }

        internal override void Tick(int minute,double utc,float temperature,float rain,bool online){
            int target=FloorToInt(minute/15f);
            if(target==slot)return;
            if(slot==int.MinValue||target<slot||target-slot>Slots){
                Array.Clear(work,0,work.Length);
                done=0;slot=target-Slots;
            }
            while(slot<target)Advance(++slot);
            Publish();
        }

        internal override void Describe(int index){
            var c=survey.cells[index];
            var w=work[index];
            int crews=BaseCrews+(policy?Extra:0);
            title=$"Street sector {c.index+1}   ·   512 m";
            summary=$"{pending} waiting · {busy} crews busy · {done} done";
            line1=$"{c.Total:N0} reports   ·   {c.repairs:N0} street repairs";
            line2=$"Queue   ·   Clean {w.clean}   Items {w.collect}   Fix {w.fix}";
            line3=w.left>0?$"{taskNames[w.task]} · Road +{w.Pressure} · {crews} crews":
                $"Road +{w.Pressure}   ·   {crews} crews citywide";
        }

        internal override void Check(Action<bool,string> check){
            check(points.Count==survey.cells.Length&&points.Count>150&&
                Array.TrueForAll(survey.cells,c=>Street(city.Tiles[c.road])),"upkeep mapped roads");
            var a=new ParisUpkeep{city=city,survey=survey,work=new Work[work.Length]};
            var b=new ParisUpkeep{city=city,survey=survey,work=new Work[work.Length],policy=true};
            a.Tick(0,0,0,0,false);b.Tick(0,0,0,0,false);
            int basic=0,extra=0;
            for(int t=15;t<1440;t+=15){
                a.Tick(t,0,0,0,false);b.Tick(t,0,0,0,false);
                basic+=a.pending;extra+=b.pending;
            }
            check(extra<basic&&a.busy<=BaseCrews&&b.busy<=BaseCrews+Extra,"extra street crews reduce queued time");
            check(a.done>0&&a.pressure.Count>0&&a.pressure.Count<=points.Count,"street work and road pressure");
            int pendingBefore=a.pending,doneBefore=a.done;
            a.Tick(1439,1,0,0,true);
            check(a.pending==pendingBefore&&a.done==doneBefore,"paused upkeep");
            a.Tick(0,0,0,0,false);a.Tick(1425,0,0,0,false);
            check(a.pending==pendingBefore&&a.done==doneBefore,"upkeep replay and skipped ticks agree");
        }
    }
}
