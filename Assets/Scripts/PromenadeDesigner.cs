using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool pathMode,moveOpening;
        string PathHint=>moveOpening?"Click the segment to open":pathPick>=0?"Update the design or select New":"Click to add points   ·   Right-click to undo";
        int pathPick=-1;
        Vector2Int? pointedPath;
        readonly List<Vector2Int> waypoints=new();
        Promenade pathDraft=new Promenade{rail=1,fixture=1};
        PublicPaths Ways=>PublicPaths.For(tiles);
        void StartPath(){
            PickTool(5);designGarden=false;pathMode=true;pathPick=-1;moveOpening=false;
            layer=Layer.Natural;RefreshMap();
        }
        void SetPaths(Promenade[] paths){
            var book=Ways;
            view.InvalidatePaths(book);
            book.lines=paths;book.Refresh(tiles);
            pathPick=-1;waypoints.Clear();
            view.InvalidatePaths(book);PrepareParks();if(paths.Length==0)view.Paths(book);sim.Refresh();traffic.Refresh();
            InvalidateDailyRoutes();view.Changed();RefreshMap();
        }
        static void JoinPath(Tile[] map,List<Vector2Int> cells,Vector2Int q){
            if(cells.Count==0){cells.Add(q);return;}
            var from=cells[^1];
            if(q==from)return;
            // Snap through the actual plaza paving, including turns around ponds.
            var p=Promenade.At(map,from,out int a);
            if(p!=null&&p==Promenade.At(map,q,out int b)&&GardenPlan.Paved(p.Item(a))&&GardenPlan.Paved(p.Item(b))){
                var queue=new Queue<int>();queue.Enqueue(a);
                var back=new int[p.cells.Length];System.Array.Fill(back,-1);back[a]=a;
                while(queue.Count>0&&back[b]<0){
                    int at=queue.Dequeue();
                    for(int d=0;d<4;d++){
                        int j=p.Next(at,d);
                        if(j<0||back[j]>=0||!GardenPlan.Paved(p.Item(j)))continue;
                        back[j]=at;queue.Enqueue(j);
                    }
                }
                if(back[b]>=0){
                    int first=cells.Count;
                    for(int j=b;j!=a;j=back[j])cells.Add(Promenade.Snap(p.Center+p.Local(j)));
                    cells.Reverse(first,cells.Count-first);return;
                }
            }
            bool xFirst=Abs(from.x-q.x)>Abs(from.y-q.y);
            while(from!=q&&cells.Count<=256){
                if(from.x!=q.x&&(xFirst||from.y==q.y))from.x+=from.x<q.x?1:-1;
                else from.y+=from.y<q.y?1:-1;
                cells.Add(from);
            }
        }
        void PathInput(Vector3 mouse,bool blocked){
            hover=anchor=-1;pointedPath=null;
            if(blocked)return;
            var q=Promenade.Snap(Ground(mouse));int id=Promenade.Owner(q);
            if(id<0)return;
            var park=Promenade.At(tiles,q,out _);
            if(park!=null){
                int best=4;var cursor=q;
                for(int i=0;i<park.cells.Length;i++)if(park.Item(i)==GardenPlan.Gate){
                    var at=Promenade.Snap(park.Center+park.Local(i));int dist=(at-cursor).sqrMagnitude;
                    if(dist<=best){best=dist;q=at;}
                }
            }else if(tiles[id].kind==Kind.Road){
                var center=Pos(id%N,id/N);
                var v=Promenade.World(q)-center;
                int mask=Streets.Links(tiles,id%N,id/N);
                if(mask==10||mask!=5&&Abs(v.z)>Abs(v.x))q.y=id/N*4+(v.z<0?0:3);
                else q.x=id%N*4+(v.x<0?0:3);
            }
            pointedPath=q;
            if(!Input.GetMouseButtonDown(0))return;
            if(moveOpening){
                int best=10;
                for(int i=1;i<waypoints.Count;i++){
                    int d=(waypoints[i]-q).sqrMagnitude;
                    if(d<best){pathDraft.opening=i;best=d;}
                }
                moveOpening=false;return;
            }
            if(pathPick>=0){Notify("Select New to draw another path");return;}
            var trial=new List<Vector2Int>(waypoints);JoinPath(tiles,trial,q);
            if(trial.Count>256){Notify("Maximum length 1,020 m");return;}
            waypoints.Clear();waypoints.AddRange(trial);
        }
        void PopPoint(){
            if(pathPick<0&&waypoints.Count>0)waypoints.RemoveAt(waypoints.Count-1);
            if(pathDraft.opening>=waypoints.Count)pathDraft.opening=-1;
        }
        void PickPath(int n){
            waypoints.Clear();moveOpening=false;pathPick=n;
            if(n<0){pathDraft=new Promenade{rail=1,fixture=1};return;}
            pathDraft=Ways.lines[n].Copy();waypoints.AddRange(pathDraft.points);
            int id=Promenade.Owner(waypoints[waypoints.Count/2]);GoToLot(id,Max(65,waypoints.Count*3.5f));
        }
        void PublishPath(bool remove){
            var existing=Ways.lines;
            var list=new List<Promenade>(existing);
            int cost=0;
            if(remove){if(pathPick<0)return;list.RemoveAt(pathPick);}
            else{
                var p=pathDraft.Copy();p.points=waypoints.ToArray();
                string issue=p.Survey(tiles);
                if(issue!=null){Notify(issue);return;}
                cost=Max(0,p.Price-(pathPick<0?0:existing[pathPick].Price));
                if(cost>wallet.Money){Notify("Insufficient funds");return;}
                if(pathPick>=0)list[pathPick]=p;
                else if(list.Count<256)list.Add(p);else{Notify("Path capacity reached");return;}
            }
            Record(new Edit{pathsBefore=existing,price=cost});wallet.Money-=cost;
            SetPaths(list.ToArray());PickPath(-1);Notify(remove?"Path removed":"Walking routes updated");
        }
        void PathPalette(){
            var p=pathDraft;
            p.points=waypoints.ToArray();
            string error=p.Survey(tiles);
            if(Event.current.type==EventType.Repaint){
                var guide=new List<Vector2Int>(waypoints);
                if(pointedPath.HasValue&&pathPick<0)JoinPath(tiles,guide,pointedPath.Value);
                Vector2 prev=default;
                for(int i=0;i<guide.Count;i++){
                    var pos=Project(Promenade.World(guide[i])+Vector3.up*.23f);
                    var ink=i>=waypoints.Count?Gold:error!=null&&waypoints.Count>1?Rose:Mint;
                    if(i>0){DesignLine(prev,pos,8,Ink);DesignLine(prev,pos,4,i==p.opening?Gold:ink);}
                    if(i==0||i==guide.Count-1||i==waypoints.Count-1)Fill(R(pos.x-6,pos.y-6,12,12),ink,6);
                    prev=pos;
                }
                GateMarkers();
            }
            float x=40,y=100;
            LotCard(R(22,y,380,527));
            Txt(R(x,y+12,310,36),"Promenades & fences",19,White,true);
            if(Sym(R(x+310,y+11,35,35),24,"Back to parks")){PickTool(5);return;}
            int count=Ways.lines.Length;
            if(Button(R(x,y+57,60,32),"New")){PickPath(-1);return;}
            if(Button(R(x+70,y+57,38,32),"‹")&&count>0){PickPath(pathPick<=0?count-1:pathPick-1);return;}
            Txt(R(x+109,y+57,190,32),pathPick<0?count+" saved":"Path "+(pathPick+1)+" of "+count,14,White,true,1);
            if(Button(R(x+304,y+57,39,32),"›")&&count>0){PickPath((pathPick+1)%count);return;}
            Txt(R(x,y+103,342,21),"SURFACE   /   WIDTH",12,Muted,true);
            for(int i=0;i<4;i++)if(LotTab(R(x+86*i,y+131,82,32),i==0?"Fence":i==1?"1.5 m":i==2?"2.4 m":"3.4 m",p.width==i)){
                p.width=i;if(i==0){p.rail=Max(1,p.rail);p.fixture=0;}
            }
            for(int i=0;i<3;i++){
                if((i!=0||p.width>0)&&LotTab(R(x+i*115,y+175,111,32),i==0?"Open edge":i==1?"Timber":"Iron",p.rail==i))p.rail=i;
                if(p.width>0&&LotTab(R(x+i*115,y+217,111,32),i==0?"No objects":i==1?"Benches":"Lights",p.fixture==i))p.fixture=i;
            }
            if(p.rail>0&&Button(R(x,y+264,174,32),moveOpening?"Click a segment":"Snap opening",moveOpening))moveOpening=!moveOpening;
            if(p.fixture>0&&Button(R(x+181,y+264,161,32),"Every "+p.spacing*4+" m  ›"))p.spacing=p.spacing==8?2:p.spacing+1;
            if(LotTab(R(x,y+310,165,33),p.shut?"Closed":"Open",!p.shut))p.shut=!p.shut;
            if(pathPick<0){if(Button(R(x+176,y+310,166,33),"Undo point"))PopPoint();}
            else if(HudLink(R(x+176,y+310,166,33),"Remove",Rose)){PublishPath(true);return;}
            Txt(R(x,y+361,344,24),"Click a curb, open land or a plaza gate.",14,Pearl);
            Txt(R(x,y+386,344,24),"Choose two gates to follow the paving.",14,Muted);
            Txt(R(x,y+423,344,24),error??(p.length+" m    ·    "+(p.width==0?"Fence":p.open?"Walkable":"Access closed")),14,error!=null?Gold:Mint,true);
            int charge=Max(0,p.Price-(pathPick<0?0:Ways.lines[pathPick].Price));
            if(PrimaryButton(R(x,y+465,344,40),(pathPick<0?"Build":"Update")+"    ·    "+Money(charge)))PublishPath(false);
        }
    }

    public sealed partial class HarborView
    {
        Mesh promenadeMesh;
        internal void InvalidatePaths(PublicPaths book){
            foreach(int id in book.occupied)InvalidateBlock(BlockId(id));
        }
        internal void Paths(PublicPaths book){
            if(book.lines.Length==0&&promenadeMesh==null)return;
            if(promenadeMesh==null){
                promenadeMesh=new Mesh{name="Promenades"};statics.Add(promenadeMesh);
                Materialize(promenadeMesh,material,"Public paths");
            }
            var g=new Geo();g.Clear();
            foreach(var line in book.lines){
                if(line.trace==null)continue;
                for(int i=1;i<line.trace.Length;i++){
                    var a=line.trace[i-1];var b=line.trace[i];var u=(b-a).normalized;
                    var right=Vector3.Cross(Vector3.up,u);
                    float turn=Atan2(u.x,u.z)*Rad2Deg;
                    bool landA=map[Promenade.Owner(line.points[i-1])].kind==Kind.Empty;
                    bool landB=map[Promenade.Owner(line.points[i])].kind==Kind.Empty;
                    if(!landA&&!landB)continue;
                    if(!landA)a+=2*u;if(!landB)b-=2*u;
                    var c=(a+b)/2;float w=line.Breadth;
                    var metal=Geo.C(line.rail==2?0x33424b:0x845733);
                    if(line.width>0){
                        g.Box(c,new Vector3(w,.055f,(a-b).magnitude),Geo.C(0xd5c8af),turn);
                        if(landB)g.Box(b,new Vector3(w,.052f,w),Geo.C(0xd5c8af),turn);
                    }
                    if(line.rail!=0&&(i!=line.opening||line.shut)){
                        var offset=right*(line.width==0?0:w*.5f+.08f);
                        g.Beam(a+offset,b+offset,.12f,metal);
                        for(int k=0;k<2;k++)g.Beam(a+offset+Vector3.up*(.46f+k*.5f),b+offset+Vector3.up*(.46f+k*.5f),.085f,metal);
                        for(int k=0;k<=2;k++)g.Box(Vector3.Lerp(a,b,k/2f)+offset+Vector3.up*.5f,new Vector3(.105f,1,.105f),metal);
                    }
                    if(i==1&&line.shut&&line.width>0)g.Beam(a-right*w*.5f+Vector3.up*.9f,a+right*w*.5f+Vector3.up*.9f,.15f,metal);
                    if(line.fixture!=0&&i%line.spacing==0&&landA&&landB){
                        var prop=c-right*(w/2+.48f);
                        if(line.fixture==1)g.Prop(GardenPlan.Keys[0],prop,turn,.76f,.96f,1.85f);
                        else g.Prop(GardenPlan.Keys[7],prop,turn,.56f,3.75f,.56f);
                    }
                }
            }
            g.Write(promenadeMesh);
        }
    }
}
