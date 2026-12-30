using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal static class Ring
    {
        internal static float Radius(int size)=>size==2?9.4f:size==1?7.6f:6.3f;
        // The flush cobbled apron accommodates rear-wheel off-tracking.
        internal static float Apron(int size)=>size==2?3.65f:size==1?3.03f:2.62f;
        internal static float Island(int size)=>size==2?1.94f:size==1?1.68f:1.24f;
        internal static float Track(int size)=>size==2?6.22f:size==1?5.16f:4.35f;
        internal static int Cost(int size)=>size==2?1800:size==1?750:0;
        internal static bool Corner(Tile[] map,int id){
            int x=id%N,z=id/N;
            for(int j=Max(0,z-1);j<=Min(z+1,N-1);j++)
            for(int i=Max(0,x-1);i<=Min(x+1,N-1);i++)
                if(map[Index(i,j)].ringSize==2)return true;
            return false;
        }
    }

    public sealed partial class Mayor
    {
        bool signalEditor,ringPreview;
        int handleLane=-1,ringDraft;
        void LaneHandles(float limit,int q,int d,int incoming,int outgoing,int saved){
            if(distance>175||cam.WorldToScreenPoint(Curves.Center(tiles,selected)).z<=0)return;
            for(int end=0;end<2;end++)
            for(int n=0;n<(end==0?incoming:outgoing);n++){
                Curves.Connector(tiles,selected,q^2,d,end,1.74f,end==0?n:0,end==1?n:0,out var p,out _);
                var c=Project(p+Vector3.up*.44f);
                if(c.x>limit-39||c.y<62||c.y>BarTop-22)continue;
                var r=R(c.x-15,c.y-15,30,30);BlockInput(r);
                bool first=end==0;
                var ink=first?Gold:Mint;
                bool hot=r.Contains(mouseUI)||first&&handleLane==n;
                Fill(r,hot?ink:Ink,15);Outline(r,ink,15);
                Txt(r,(n+1).ToString(),15,hot?Ink:ink,true,1);
                if(Action(r,first?"Choose incoming lane":"Connect to this exit")){
                    if(first)handleLane=n;
                    else if(handleLane<0||handleLane>=incoming)Notify("Select a gold incoming lane first");
                    else{
                        int bit=1<<(handleLane*4+n);
                        SetConnection(q,d,saved^bit);handleLane=-1;
                    }
                }
            }
            if(handleLane>=0&&handleLane<incoming&&Event.current.type==EventType.Repaint){
                Curves.Connector(tiles,selected,q^2,d,0,1.74f,handleLane,0,out var p,out _);
                DesignLine(Project(p+Vector3.up*.44f),mouseUI,2,Gold);
            }
        }
        void OpenGeometry(int mask){
            if(!LaneConnections.Supported(tiles,selected)){Notify("Use a level, straight city junction");return;}
            signalEditor=true;ringPreview=tiles[selected].roundabout;ringDraft=tiles[selected].ringSize;
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0){SelectArm(i);break;}
            GoToLot(selected,58);goalTilt=65;
        }
        void ToggleArrow(int arm){
            var t=tiles[selected];int exit=(arm+1)&3;
            if(t.roundabout||!LaneConnections.Supported(tiles,selected))return;
            if(LaneConnections.Available(tiles,selected,arm,exit)==0||!TurnRules.Allowed(t,arm^2,exit)){
                Notify("Open the left turn in Turns first");return;
            }
            if(t.junction==0)t.adaptiveSignal=true;
            t.protectedLeft^=(byte)(1<<arm);t.junction|=Junction.Lights;UpdateJunction(t);
        }
        void ToggleAdaptive(){
            var t=tiles[selected];
            if(t.roundabout||!LaneConnections.Supported(tiles,selected))return;
            t.adaptiveSignal=!(buses.Signals.Timing(selected)?.adaptive??false);t.junction|=Junction.Lights;UpdateJunction(t);
        }
        string RingPlan(int id,int size,out int price,out int conflicts){
            var road=tiles[id];conflicts=0;
            price=Max(0,Ring.Cost(size)-(road.roundabout?Ring.Cost(road.ringSize):0));
            if((uint)size>2||!LaneConnections.Supported(tiles,id)||road.metroStop||road.busMask!=0||metro.Overhead(id)||rail.Overhead(id))
                return "Keep stops and elevated tracks clear";
            if(size==2){
                for(int j=-1;j<=1;j++)
                for(int i=-1;i<=1;i++){
                    if(i==0&&j==0)continue;
                    int x=id%N+i,z=id/N+j;
                    if(!Inside(x,z)){conflicts++;continue;}
                    int cell=Index(x,z);var n=tiles[cell];
                    if(n.mapped||n.kind!=Kind.Empty&&n.kind!=Kind.Road||n.land!=Land.Plain||n.district.historic||
                       n.furniture!=0||n.metroStop||n.busMask!=0||n.roundabout||Bay.Protected(cell)||
                       metro.Overhead(cell)||rail.Overhead(cell)||ParcelBook.For(tiles).Occupied(cell))conflicts++;
                }
            }
            return conflicts>0?conflicts+" blocked edges   ·   Keep existing sites":price>wallet.Money?"Insufficient funds":null;
        }
        void CommitRing(){
            string issue=RingPlan(selected,ringDraft,out int cost,out _);
            if(issue!=null){Notify(issue);return;}
            var t=tiles[selected];
            if(t.roundabout&&t.ringSize==ringDraft)return;
            if(LaneConnections.Available(tiles,selected,linkArm,linkExit)==0||!TurnRules.Allowed(t,linkArm^2,linkExit)||
                CoachEnvelope(selected,linkArm,linkExit,ringDraft,false)<0){
                Notify("Choose a turn with enough island clearance");return;
            }
            if(!t.roundabout){t.priorControl=t.junction;t.junction=0xaa;t.roundabout=true;}
            t.ringSize=(byte)ringDraft;
            UpdateJunction(t,cost);Notify("Roundabout updated");
        }
        // Sweep the same rigid 11.16 m coach used by the traffic controller.
        float CoachEnvelope(int node,int from,int exit,int size,bool draw){
            var origin=Curves.Center(tiles,node);
            float clearance=float.MaxValue;
            Vector2 lastA=default,lastB=default;
            int links=LaneConnections.For(tiles).Read(tiles[node],from,exit);
            int stream=0;if(links!=0)while((links&(1<<stream))==0)stream++;
            for(int i=0;i<=48;i++){
                Curves.Connector(tiles,node,from^2,exit,i/48f,1.74f,stream/4,stream%4,out var p,out var f,size);
                var right=Vector3.Cross(Vector3.up,f);
                var delta=origin-p;
                float dx=Max(0,Abs(Vector3.Dot(right,delta))-1.3f);
                float dz=Max(0,Abs(Vector3.Dot(f,delta))-5.58f);
                clearance=Min(clearance,Sqrt(dx*dx+dz*dz)-Ring.Island(size));
                if(!draw)continue;
                var a=Project(p+Vector3.up*.34f+right*1.3f);
                var b=Project(p+Vector3.up*.34f-right*1.3f);
                if(i>0){DesignLine(lastA,a,3,Mint);DesignLine(lastB,b,3,Mint);}
                if(i%12==0){
                    Vector2 prev=default;
                    for(int k=0;k<5;k++){
                        var corner=p+Vector3.up*.32f+right*((k%4==0||k==3)?-1.3f:1.3f)+f*(k%4<2?5.58f:-5.58f);
                        var point=Project(corner);
                        if(k>0)DesignLine(prev,point,1.6f,Gold);
                        prev=point;
                    }
                }
                lastA=a;lastB=b;
            }
            return clearance;
        }
        void GeometrySheet(float x,float y,Tile t,int mask){
            LotCard(R(x,y,351,522));x+=16;
            Txt(R(x,y+10,270,36),"Timing & geometry",19,White,true);
            if(Sym(R(x+284,y+11,34,34),24,"Back to junction")){signalEditor=false;return;}
            if(LotTab(R(x,y+59,155,34),"Signals",!ringPreview))ringPreview=false;
            if(LotTab(R(x+163,y+59,155,34),"Roundabout",ringPreview))ringPreview=true;
            if(!ringPreview){
                if(t.roundabout){
                    Txt(R(x,y+123,316,32),"This ring uses yield signs.",15,Pearl);
                    if(Button(R(x,y+181,318,37),"Restore previous junction"))ToggleCircle();
                    return;
                }
                var plan=buses.Signals.Timing(selected);
                bool enabled=t.junction==0||(t.junction&Junction.Lights)!=0;
                if(!enabled){
                    if(Button(R(x,y+130,318,39),"Switch from signs to signals"))SetJunction(t.junction|Junction.Lights);
                    return;
                }
                if(Button(R(x,y+117,318,38),plan?.adaptive==true?"Queue timing on":"Use queue timing",plan?.adaptive==true)){ToggleAdaptive();return;}
                int split=plan?.split??0;
                Txt(R(x,y+169,318,27),$"Through green     N/S {12+split} s     E/W {12-split} s",15,White,true);
                Txt(R(x,y+198,318,23),$"Peak queue     N/S {plan?.ns??0}     E/W {plan?.ew??0}",13,Muted);
                Txt(R(x,y+223,318,23),"Reallocates up to 3 s at each cycle boundary.",13,Muted);
                Txt(R(x,y+264,318,26),"PROTECTED LEFT   /   5 S GREEN",12,Gold,true);
                for(int q=0;q<4;q++){
                    int exit=(q+1)&3;
                    if(LaneConnections.Available(tiles,selected,q,exit)==0||!TurnRules.Allowed(t,q^2,exit))continue;
                    bool on=(t.protectedLeft&(1<<q))!=0;
                    var r=R(x,y+294+q*39,318,34);
                    if(LotTab(r,armTitles[q]+" → "+armTitles[exit]+"     ·     "+(on?"Protected":"Shared"),on)){ToggleArrow(q);return;}
                }
                Txt(R(x,y+466,318,27),$"Cycle   {plan?.period??32} s   ·   Includes clearance time",13,Pearl);
                return;
            }
            for(int i=0;i<3;i++)if(LotTab(R(x+i*107,y+109,103,33),(2*Ring.Radius(i)).ToString("0.0")+" m",ringDraft==i))ringDraft=i;
            string error=RingPlan(selected,ringDraft,out int cost,out int blocked);
            var center=Curves.Center(tiles,selected);
            bool draw=Event.current.type==EventType.Repaint&&cam.WorldToScreenPoint(center).z>0;
            void Edge(float radius,Color ink){
                var p=Project(center+Vector3.right*radius+Vector3.up*.3f);
                for(int i=1;i<=64;i++){
                    float u=i*PI/32;
                    var next=Project(center+new Vector3(Cos(u)*radius,.3f,Sin(u)*radius));
                    DesignLine(p,next,2,ink);p=next;
                }
            }
            if(draw){Edge(Ring.Radius(ringDraft),blocked>0?Rose:Gold);Edge(Ring.Island(ringDraft),White);}
            Txt(R(x,y+159,317,23),"SCHOOL BUS   /   INCOMING ARM",12,Muted,true);
            for(int q=0;q<4;q++)if((mask&(1<<q))!=0&&LotTab(R(x+q*80,y+185,76,33),armTitles[q],linkArm==q))SelectArm(q);
            for(int k=0;k<3;k++){
                int d=(linkArm+1+k)&3;
                if(LaneConnections.Available(tiles,selected,linkArm,d)==0||!TurnRules.Allowed(t,linkArm^2,d))continue;
                if(LotTab(R(x+k*107,y+230,103,33),"To "+armTitles[d],linkExit==d))linkExit=d;
            }
            bool allowed=LaneConnections.Available(tiles,selected,linkArm,linkExit)!=0&&TurnRules.Allowed(t,linkArm^2,linkExit);
            float gap=allowed?CoachEnvelope(selected,linkArm,linkExit,ringDraft,draw):0;
            Txt(R(x,y+281,318,28),!allowed?"No permitted turn":"Island clearance   "+gap.ToString("0.00")+" m",17,gap<0?Rose:Mint,true);
            Txt(R(x,y+319,318,23),"11.16 × 2.60 m coach   ·   First lane pair",13,Pearl);
            Txt(R(x,y+350,318,25),"Demolitions   0      Cost   "+Money(cost),15,White,true);
            Txt(R(x,y+384,318,25),error??(gap<0?"Coach clips island on this turn":"Existing properties retained"),13,error!=null||gap<0?Rose:Muted);
            if(error==null&&allowed&&gap>=0&&Button(R(x,y+426,318,36),"Apply diameter",true))CommitRing();
            if(t.roundabout&&LotTab(R(x,y+473,318,32),"Restore original junction")){ToggleCircle();signalEditor=false;}
        }
    }
}
