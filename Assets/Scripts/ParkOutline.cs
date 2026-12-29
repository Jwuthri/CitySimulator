using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using P=Haven.GardenPlan;

namespace Haven
{
    internal sealed partial class GardenPlan
    {
        public bool traced;
        public int origin;
        internal Footprint Bounds=>new(origin%N,origin/N,width/4,depth/4);
        internal bool Includes(int id){
            if(!traced)return true;
            int x=(id%N-origin%N)*4,z=(id/N-origin/N)*4;
            if(x<0||z<0||x>=width||z>=depth)return false;
            for(int j=0;j<4;j++)for(int k=0;k<4;k++)
                if(Item(x+k+(z+j)*width)!=Outside)return true;
            return false;
        }
        internal int UsedLots{
            get{
                var box=Bounds;
                int count=0;
                for(int n=0;n<box.Area;n++)if(Includes(box.Cell(n)))count++;
                return count;
            }
        }
        internal string ShapeIssue(){
            if(!traced)return null;
            if(active<3)return "Enclose at least three cells";
            if(!Includes(address))return "Keep the park address inside the boundary";
            var queue=new int[cells.Length];var seen=new bool[cells.Length];int end=0;
            for(int i=0;i<cells.Length;i++){
                if(Item(i)==Gate&&Edge(i)<0)return "Move the entrance to the boundary";
                if(Item(i)!=Outside&&end==0){queue[end++]=i;seen[i]=true;}
            }
            for(int i=0;i<end;i++)for(int d=0;d<4;d++){
                int n=Next(queue[i],d);
                if(n<0||seen[n]||Item(n)==Outside)continue;
                seen[n]=true;queue[end++]=n;
            }
            return end==active?null:"Join the disconnected areas of the park";
        }
        // Walk the actual interior. A straight chord between two gates could
        // leave the property at a bend or in the elbow of an L-shaped site.
        internal void SeedTrail(Tile[] map,int preset){
            int start=-1;float best=float.MaxValue;
            for(int i=0;i<cells.Length;i++)if(Item(i)!=Outside){
                cells[i]=Lawn;reversed[i]=0;
                if(Edge(i)<0)continue;
                int id=Road(i);float rank=Local(i).sqrMagnitude;
                if(id<0||map[id].kind!=Kind.Road)rank+=100000;
                if(rank<best){start=i;best=rank;}
            }
            if(start<0){Analyse();return;}
            var queue=new Queue<int>();var prev=new int[cells.Length];
            System.Array.Fill(prev,-2);prev[start]=-1;queue.Enqueue(start);int end=start;
            while(queue.Count!=0){
                int k=queue.Dequeue();if(Edge(k)>=0)end=k;
                for(int d=0;d<4;d++){
                    int j=Next(k,d);
                    if(j<0||prev[j]!=-2||Item(j)==Outside)continue;
                    queue.Enqueue(j);prev[j]=k;
                }
            }
            int seat=-1;
            for(int k=end;k>=0;k=prev[k]){
                cells[k]=k==start||k==end?Gate:preset==1?Square:Broad;
            }
            if(preset!=2)for(int i=0;i<cells.Length;i++)if(Item(i)==Lawn){
                bool close=false;
                for(int d=0;d<4;d++)if(Paved(Item(Next(i,d))))close=true;
                if(close&&seat<0){seat=i;cells[i]=First;}
                else if(close&&preset==1)cells[i]=Square;
                else if(i%width%2==0&&i/width%2==0)cells[i]=Tree;
                else if(i%7==0)cells[i]=25;
            }
            Analyse();
        }
    }

    public sealed partial class Mayor
    {
        bool tracingPark,outlineDrag;
        readonly List<Vector2> outlinePoints=new();
        string outlineIssue;
        P outlineDraft;
        int outlineCount=-1;
        void TracePark(){
            PickTool((int)Kind.Park);designGarden=true;tracingPark=true;
            outlinePoints.Clear();outlineIssue=null;outlineDraft=null;outlineCount=-1;Cancel();
        }
        void OutlinePointer(Vector3 mouse,bool blocked){
            hover=anchor=-1;
            if(Input.GetKeyDown(KeyCode.Return)){CompleteOutline();return;}
            if(blocked){outlineDrag=false;return;}
            Vector3 ground=Ground(mouse);
            var p=new Vector2(ground.x,ground.z);
            if(Input.GetMouseButtonDown(0)){
                if(outlinePoints.Count>=3&&(p-outlinePoints[0]).sqrMagnitude<6){CompleteOutline();return;}
                outlineDrag=true;
            }
            if(!Input.GetMouseButton(0))outlineDrag=false;
            if(!outlineDrag||outlinePoints.Count>=512)return;
            if(outlinePoints.Count==0||(outlinePoints[^1]-p).sqrMagnitude>=2.25f){
                outlinePoints.Add(p);outlineIssue=null;
            }
        }
        static bool InsideOutline(List<Vector2> points,Vector2 p){
            bool inside=false;
            for(int i=0,j=points.Count-1;i<points.Count;j=i++){
                var a=points[i];var b=points[j];
                if((a.y>p.y)!=(b.y>p.y)&&p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
        string ParkClear(P plan,int edit){
            if(plan.ShapeIssue() is string message)return message;
            var box=plan.Bounds;
            for(int n=0;n<box.Area;n++){
                int id=box.Cell(n);
                if(!plan.Includes(id))continue;
                string error=CheckSite(new Footprint(id%N,id/N,1,1),edit);
                if(error!=null)return error;
                if(tiles[id].walkEdges!=0||view.fair.Has(id))return "Keep existing paths and venues clear";
            }
            return null;
        }
        P TraceShape(){
            if(outlinePoints.Count<3)return null;
            Vector2 a=outlinePoints[0],b=a;
            foreach(var p in outlinePoints){a=Vector2.Min(a,p);b=Vector2.Max(b,p);}
            var first=Vector2Int.FloorToInt((a+Vector2.one*8)/16);
            var last=Vector2Int.CeilToInt((b+Vector2.one*8)/16);
            var box=new Footprint(first.x,first.y,last.x-first.x,last.y-first.y);
            if(!box.Fits){outlineIssue="Stay within 6 × 6 lots on the map";return null;}
            var plan=new P{traced=true,origin=box.Cell(0),address=box.Address,width=4*box.Width,depth=4*box.Depth,
                cells=new byte[box.Area*16],border=1};
            float nearest=float.MaxValue;
            for(int i=0;i<plan.cells.Length;i++){
                var p=plan.Local(i);var world=box.Center+p;
                if(!InsideOutline(outlinePoints,new Vector2(world.x,world.z))){plan.cells[i]=P.Outside;continue;}
                if(p.sqrMagnitude<nearest){
                    nearest=p.sqrMagnitude;
                    plan.address=Index(box.X+i%plan.width/4,box.Z+i/plan.width/4);
                }
            }
            plan.Analyse();
            return plan;
        }
        void CompleteOutline(){
            if(outlinePoints.Count<3){outlineIssue="Draw at least three points";return;}
            var plan=TraceShape();
            if(plan==null)return;
            outlineIssue=ParkClear(plan,-1);
            if(outlineIssue!=null)return;
            plan.SeedTrail(tiles,0);
            StartGarden(plan.Bounds,-1,plan);
        }
        void OutlinePalette(){
            if(Event.current.type==EventType.Repaint){
                if(outlineCount!=outlinePoints.Count){
                    outlineCount=outlinePoints.Count;
                    outlineDraft=TraceShape();
                }
                if(outlineDraft!=null){
                    var box=outlineDraft.Bounds;
                    for(int n=0;n<box.Area;n++){
                        int id=box.Cell(n);
                        if(!outlineDraft.Includes(id))continue;
                        bool clear=CheckSite(new Footprint(id%N,id/N,1,1))==null&&tiles[id].walkEdges==0&&!view.fair.Has(id);
                        for(int j=0;j<16;j++){
                            int cell=4*(n%box.Width)+j%4+(4*(n/box.Width)+j/4)*outlineDraft.width;
                            if(outlineDraft.Item(cell)==P.Outside)continue;
                            var p=Project(box.Center+outlineDraft.Local(cell));
                            Fill(R(p.x-2.5f,p.y-2.5f,5,5),clear?Mint:Rose,3);
                        }
                    }
                }
                for(int i=0;i<outlinePoints.Count;i++){
                    Vector2 ToUI(Vector2 p)=>Project(new Vector3(p.x,.2f,p.y));
                    var a=ToUI(outlinePoints[i]);var b=ToUI(outlinePoints[(i+1)%outlinePoints.Count]);
                    if((b-a).sqrMagnitude>.05f)DesignLine(a,b,3,i+1==outlinePoints.Count?Gold:Mint);
                    Fill(R(a.x-3,a.y-3,6,6),White,3);
                }
            }
            LotCard(R(22,100,355,234));
            Txt(R(38,111,295,28),"Trace park boundary",18,White,true);
            if(Sym(R(328,110,32,32),24,"Back to parks")){PickTool(5);return;}
            Txt(R(38,149,319,23),"Drag an outline or click individual corners.",14,White);
            Txt(R(38,174,319,23),"Right-click removes a point. Enter closes it.",14,Muted);
            Txt(R(38,203,319,23),"4 m cells    /    Up to 6 × 6 lots",14,Muted);
            Txt(R(38,235,320,24),outlineIssue??(outlineDraft==null?outlinePoints.Count+" points    ·    Gold closes the shape":
                (outlineDraft.active*16).ToString("N0")+" m²    ·    "+outlineDraft.UsedLots+" lots    ·    Red marks conflicts"),14,outlineIssue!=null?Rose:Gold);
            if(Button(R(38,276,100,36),"Reset")){outlinePoints.Clear();outlineIssue=null;}
            if(PrimaryButton(R(146,276,213,36),"Design this park"))CompleteOutline();
        }
        void ChargeOutline(P plan,Tile t,int amount){
            var box=plan.Bounds;var edit=new Edit{price=amount};
            int id=plan.address;
            t=box.SizeTile(t,id);
            for(int n=0;n<box.Area;n++){
                int cell=box.Cell(n);bool own=plan.Includes(cell);
                if(!own&&(gardenEdit<0||Footprint.Owner(tiles,cell)!=gardenEdit))continue;
                var old=tiles[cell];edit.ids.Add(cell);edit.before.Add(old);
                var next=!own?default:cell==id?t:new Tile{kind=Kind.Park,lotParent=id+1};
                next.land=old.land;next.metroMask=old.metroMask;tiles[cell]=next;
            }
            wallet.Money-=amount;Record(edit);ApplyEdit(edit);PlayBuild();
        }
    }
}
