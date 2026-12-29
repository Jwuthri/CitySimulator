using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        enum EarthTool { Raise,Lower,Level,Smooth,Restore,Pour,Spring,Drain,Dry }
        static readonly string[] earthNames={"Raise","Lower","Level","Smooth","Restore","Pour","Spring","Drain","Dry"};
        static readonly int[] radii={0,1,2,4,8,16,32};
        static readonly float[] increments={.25f,1,3,8};
        readonly Dictionary<int,float> earthStroke=new();
        EarthField earth;
        EarthTool earthTool;
        int radiusIndex=2,depthIndex=1,earthHot=-1;
        bool sculpt,dragEarth;
        Vector2Int lastEarth;
        float waterClock,levelTarget;
        bool EarthReserved(int id)=>view!=null&&view.fair.Has(id)||metro!=null&&metro.Overhead(id)||rail!=null&&rail.Overhead(id);
        void StartEarth(){
            PickTool((int)Kind.Park);designGarden=false;Cancel();
            sculpt=true;layer=Layer.Natural;RefreshMap();
        }
        void StopSculpting(){sculpt=dragEarth=false;earthStroke.Clear();earthHot=-1;}
        void TickWater(float dt){
            if(Pace<=0||earth.pools.Count==0||dragEarth)return;
            waterClock+=dt*Min(Pace,4);
            bool update=false;
            while(waterClock>=.16f){waterClock-=.16f;update|=earth.Step();}
            if(update){SyncFlood();view.DrawRunoff();}
        }
        int EarthUnder(Vector3 mouse){
            var ray=cam.ScreenPointToRay(mouse);
            if(ray.direction.y>=-.01f)return -1;
            float start=Max(0,(ray.origin.y-350)/-ray.direction.y);
            float end=(ray.origin.y-EarthField.MinHeight)/-ray.direction.y;
            // Intersect the visible slope, even when the flat picking plane is
            // several lots behind a ridge at a low camera angle.
            for(float t=start;t<=end+4;t+=4){
                var p=ray.GetPoint(t);
                float x=p.x/16,z=p.z/16;
                if(!Inside(RoundToInt(x),RoundToInt(z))||p.y>earth.Surface(x,z))continue;
                float low=Max(0,t-4),high=t;
                for(int n=0;n<6;n++){
                    float mid=(low+high)*.5f;var q=ray.GetPoint(mid);
                    if(q.y>earth.Surface(q.x/16,q.z/16))low=mid;else high=mid;
                }
                var hit=ray.GetPoint(high);
                int u=RoundToInt(hit.x/16),v=RoundToInt(hit.z/16);
                return Inside(u,v)?Index(u,v):-1;
            }
            return -1;
        }
        void EarthInput(Vector3 mouse,bool ui){
            hover=anchor=-1;
            earthHot=ui?-1:EarthUnder(mouse);
            if(Input.GetMouseButtonDown(1)){dragEarth=false;earthStroke.Clear();return;}
            if(earthHot>=0){
                var pos=new Vector2Int(earthHot%N,earthHot/N);
                if(Input.GetMouseButtonDown(0)){
                    dragEarth=true;earthStroke.Clear();lastEarth=pos;
                    levelTarget=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?0:earth.Bed(earthHot);
                }
                if(dragEarth&&Input.GetMouseButton(0)){
                    var delta=pos-lastEarth;
                    int steps=Max(Abs(delta.x),Abs(delta.y));
                    for(int k=0;k<=steps;k++)StampEarth(Vector2Int.RoundToInt(Vector2.Lerp(lastEarth,pos,k/(float)Max(1,steps))));
                }
                lastEarth=pos;
            }
            if(dragEarth&&!Input.GetMouseButton(0)){
                if(!ui)ApplyEarth();
                dragEarth=false;earthStroke.Clear();
            }
        }
        void StampEarth(Vector2Int c){
            int r=earthTool==EarthTool.Spring||earthTool==EarthTool.Drain?0:radii[radiusIndex];
            for(int dz=-r;dz<=r;dz++)for(int dx=-r;dx<=r;dx++){
                if(dx*dx+dz*dz>r*r||!Inside(c.x+dx,c.y+dz))continue;
                int id=Index(c.x+dx,c.y+dz);
                if(earthTool<EarthTool.Pour?!earth.Open(id):!earth.Wettable(id))continue;
                float w=1-SmoothStep(0,1,Sqrt(dx*dx+dz*dz)/(r+1));
                if(!earthStroke.TryGetValue(id,out float old)||w>old)earthStroke[id]=w;
            }
        }
        float Proposed(int id,float w){
            float baseHeight=earth.Original(id),current=earth.Bed(id);
            float amount=increments[depthIndex];
            switch(earthTool){
                case EarthTool.Raise:return Max(current,Min(320,current+w*amount));
                case EarthTool.Lower:return Max(EarthField.MinHeight,current-w*amount);
                case EarthTool.Level:return levelTarget;
                case EarthTool.Restore:return baseHeight;
                case EarthTool.Smooth:
                    float sum=0;int count=0;
                    for(int d=0;d<4;d++){
                        int next=EarthField.Next(id,d);
                        if(next<0||tiles[next].land==Land.Sea)continue;
                        count++;sum+=earth.Bed(next);
                    }
                    return count==0?current:Lerp(current,sum/count,.65f*w);
                default:return current;
            }
        }
        void ApplyEarth(){
            var prior=new List<Grade>();var next=new List<Grade>();
            var edit=new Edit{oldWater=earth.CapturePools(),oldMeter=earth.Meter};
            int changes=0;
            foreach(var entry in earthStroke){
                int id=entry.Key;
                if(earthTool<EarthTool.Pour?!earth.Open(id):!earth.Wettable(id))continue;
                if(earthTool<EarthTool.Pour){
                    float target=Proposed(id,entry.Value);
                    if(Abs(target-earth.Bed(id))<.001f)continue;
                    var grade=earth.GradeAt(id);
                    prior.Add(grade);edit.ids.Add(id);
                    grade.shift=target-earth.Original(id);next.Add(grade);
                }else{
                    var cell=earth.PoolAt(id);var before=cell;
                    if(earthTool==EarthTool.Pour&&cell.flow>=0)cell.depth=Min(32,cell.depth+increments[depthIndex]*entry.Value);
                    if(earthTool==EarthTool.Spring){cell.flow=1;cell.remaining=timedStorm?60:0;}
                    if(earthTool==EarthTool.Drain){cell.flow=-1;cell.depth=0;}
                    if(earthTool==EarthTool.Dry){cell.flow=0;cell.depth=0;}
                    if(cell.flow<=0)cell.remaining=0;
                    if(cell.flow==before.flow&&cell.depth==before.depth&&cell.remaining==before.remaining)continue;
                    if(cell.depth>before.depth)earth.added+=cell.depth-before.depth;
                    else earth.released+=before.depth-cell.depth;
                    if(cell.flow==0&&cell.depth==0)earth.pools.Remove(id);else earth.pools[id]=cell;
                }
                changes++;
            }
            if(changes==0){Notify("No changes   ·   Use clear ground");return;}
            edit.oldGrades=prior.ToArray();
            foreach(var cell in next)earth.Set(cell);
            Record(edit);RefreshEarth(edit);
        }
        void RefreshEarth(Edit edit){
            if(edit.ids.Count>0){
                view.Regrade(edit.ids);sim.Refresh();view.Changed();RefreshMap();
            }
            earth.Measure();SyncFlood();view.DrawRunoff();
        }
        void UndoEarth(Edit edit){
            foreach(var g in edit.oldGrades)earth.Set(g);
            earth.LoadWater(edit.oldWater);earth.RestoreMeter(edit.oldMeter);SyncFlood(true);RefreshEarth(edit);
            Notify("Land and water restored");
        }
        void EarthPalette(){
            if(Event.current.type==EventType.Repaint){
                if(earthHot>=0){
                    int cx=earthHot%N,cz=earthHot/N;
                    float ringRadius=earthTool==EarthTool.Spring||earthTool==EarthTool.Drain?.5f:radii[radiusIndex]+.5f;
                    Vector2 prev=default;
                    for(int k=0;k<=64;k++){
                        float x=cx+ringRadius*Cos(k*PI/32),z=cz+ringRadius*Sin(k*PI/32);
                        Vector2 point=Project(new Vector3(x*16,earth.Surface(x,z)+.3f,z*16));
                        if(k>0&&(prev-point).sqrMagnitude>.001f)DesignLine(prev,point,2.3f,(earthTool<EarthTool.Pour?earth.Open(earthHot):earth.Wettable(earthHot))?Mint:Rose);
                        prev=point;
                    }
                }
                int skip=Max(1,earthStroke.Count/1800),index=0;
                foreach(var pair in earthStroke){
                    if(index++%skip!=0)continue;
                    int id=pair.Key;
                    var pixel=Project(new Vector3(id%N*16,Proposed(id,pair.Value)+.1f,id/N*16));
                    Fill(R(pixel.x-3,pixel.y-3,6,6),earthTool<EarthTool.Pour?Gold:Mint,3);
                }
                foreach(var pool in earth.pools.Values)if(pool.flow!=0){
                    int id=pool.id;
                    var p=new Vector3(id%N*16,earth.Bed(id)+pool.depth+.55f,id/N*16);
                    if(cam.WorldToScreenPoint(p).z<=0)continue;
                    var pixel=Project(p);
                    var mark=R(pixel.x-31,pixel.y-12,62,24);
                    Fill(mark,Ink,6);Txt(mark,pool.remaining>0?"Rain "+pool.remaining:pool.flow>0?"Spring":"Drain",12,pool.flow>0?Mint:Gold,true,1);
                }
            }
            WaterGauge();
            LotCard(R(22,100,393,439));
            Txt(R(40,111,320,32),"Terrain & water",19,White,true);
            if(Sym(R(367,110,34,34),24,"Back to parks")){PickTool((int)Kind.Park);return;}
            for(int i=0;i<9;i++){
                var r=i<5?R(40+i*72,159,69,35):R(40+(i-5)*90,201,86,35);
                if(LotTab(r,earthNames[i],(int)earthTool==i))earthTool=(EarthTool)i;
            }
            bool single=earthTool==EarthTool.Spring||earthTool==EarthTool.Drain;
            int radius=single?0:radii[radiusIndex];
            Txt(R(40,248,354,24),"Brush diameter    ·    "+(radius*2+1)*16+" m",14,White,true);
            for(int i=0;i<radii.Length;i++){
                var r=R(40+51*i,277,47,31);
                if(LotTab(r,(radii[i]*2+1).ToString(),radius==radii[i])&&!single)radiusIndex=i;
            }
            bool step=earthTool<=EarthTool.Lower||earthTool==EarthTool.Pour;
            if(step){
                for(int i=0;i<increments.Length;i++)if(LotTab(R(40+i*90,320,86,32),increments[i]+" m",depthIndex==i))depthIndex=i;
            }else Txt(R(40,317,355,39),earthTool switch{
                EarthTool.Level=>"Starts at the first height. Shift uses city grade.",
                EarthTool.Smooth=>"Blend the heights of neighbouring lots.",
                EarthTool.Restore=>"Return to the original terrain.",
                EarthTool.Spring=>timedStorm?"Storm lasts 60 steps. Maximum depth 3 m.":"Adds water continuously up to 3 m deep.",
                EarthTool.Drain=>"Removes water as it reaches this lot.",
                _=>"Remove water, springs and drains."},14,White);
            Fill(R(40,366,355,1),Line);
            Txt(R(40,377,352,25),earthHot<0?earthTool>=EarthTool.Pour?"Select a road or open land":"Move over open ground":!(earthTool<EarthTool.Pour?earth.Open(earthHot):earth.Wettable(earthHot))?"Occupied or protected land":
                "Height  "+earth.Bed(earthHot).ToString("0.00")+" m      Depth  "+earth.Water(earthHot).ToString("0.00")+" m",14,Gold,true);
            Txt(R(40,407,354,25),earth.volume.ToString("N0")+" m³ of water    ·    "+(Pace==0?"Paused":"Flowing"),15,Mint,true);
            Txt(R(40,438,354,23),"Water can cross curbs. Grade on vacant land.",13,Muted);
            if(Button(R(40,477,168,39),"Undo"))UndoEdit();
            if(PrimaryButton(R(218,477,177,39),"Done"))PickTool(0);
        }
    }
}
