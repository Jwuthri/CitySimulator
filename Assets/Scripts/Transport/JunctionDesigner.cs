using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool editingLinks;
        int linkArm,linkExit;
        static readonly string[] armTitles={"North","East","South","West"};
        void ReconcileJunctions(Edit edit){
            int count=edit.ids.Count;
            HashSet<int> visited=null;
            for(int j=0;j<count;j++)for(int q=-1;q<4;q++){
                int id=q<0?edit.ids[j]:Junction.Neighbour(edit.ids[j],q);
                if((uint)id>=tiles.Length||!LaneConnections.JunctionPath(tiles[id])&&tiles[id].protectedLeft==0&&!tiles[id].adaptiveSignal)continue;
                visited??=new HashSet<int>(edit.ids);
                var old=tiles[id];
                LaneConnections.For(tiles).Reconcile(tiles,id,ref tiles[id]);
                for(int arm=0;arm<4;arm++){
                    int d=(arm+1)&3;
                    if((tiles[id].protectedLeft&(1<<arm))!=0&&(!TurnRules.Allowed(tiles[id],arm^2,d)||LaneConnections.Available(tiles,id,arm,d)==0))
                        tiles[id].protectedLeft&=(byte)~(1<<arm);
                }
                if((old.slip!=tiles[id].slip||old.connections!=tiles[id].connections||old.roundabout!=tiles[id].roundabout||old.protectedLeft!=tiles[id].protectedLeft||old.adaptiveSignal!=tiles[id].adaptiveSignal)&&visited.Add(id)){
                    edit.ids.Add(id);edit.before.Add(old);
                }
            }
        }
        void UpdateJunction(Tile road,int cost=0){
            var edit=new Edit{street=true,price=cost};wallet.Money-=cost;
            edit.ids.Add(selected);edit.before.Add(tiles[selected]);tiles[selected]=road;
            Record(edit);ApplyEdit(edit);
        }
        void ToggleCircle(){
            var t=tiles[selected];
            if(!LaneConnections.Supported(tiles,selected)||!t.roundabout&&(t.metroStop||t.busMask!=0||metro.Overhead(selected)||rail.Overhead(selected))){
                Notify("Use an at-grade junction clear of stops and viaducts");return;
            }
            if(t.roundabout){t.junction=t.priorControl;t.priorControl=0;t.roundabout=false;t.ringSize=0;}
            else {t.priorControl=t.junction;t.junction=0xaa;t.roundabout=true;}
            editTurns=editingLinks=false;UpdateJunction(t);
            Notify(t.roundabout?"Roundabout open   ·   Yield on entry":"Original junction restored");
        }
        void SetConnection(int q,int d,int links){
            var t=tiles[selected];
            int valid=LaneConnections.Available(tiles,selected,q,d);
            if(!LaneConnections.Supported(tiles,selected)||valid==0||(links&~valid)!=0||!TurnRules.Allowed(t,q^2,d)){
                Notify("Choose an open turn on an editable road");return;
            }
            if(LaneConnections.For(tiles).Read(t,q,d)==links)return;
            t.connections=LaneConnections.For(tiles).Set(selected,t,q,d,links);
            UpdateJunction(t);
        }
        void SelectArm(int q){
            handleLane=-1;
            linkArm=q;linkExit=(q+2)&3;
            for(int k=2;k<=4;k++){
                int d=(q+(k==4?1:k))&3;
                if(LaneConnections.Available(tiles,selected,q,d)!=0&&TurnRules.Allowed(tiles[selected],q^2,d)){linkExit=d;break;}
            }
        }
        void OpenLanePanel(int mask){
            if(!LaneConnections.Supported(tiles,selected)){Notify("Choose a level, uncurved junction");return;}
            for(int q=0;q<4;q++)if((mask&(1<<q))!=0){SelectArm(q);editingLinks=true;return;}
        }
        void LanePanel(float x,float y,int mask,Tile t){
            int q=linkArm,d=linkExit;
            int available=LaneConnections.Available(tiles,selected,q,d);
            int saved=LaneConnections.For(tiles).Read(t,q,d);
            bool open=available!=0&&TurnRules.Allowed(t,q^2,d);
            int a=open?LaneConnections.Ports(tiles[Junction.Neighbour(selected,q)],q^2):0;
            int b=open?LaneConnections.Ports(tiles[Junction.Neighbour(selected,d)],d):0;
            LotCard(R(x,y,351,520));x+=16;
            Txt(R(x,y+11,260,36),"Lane connectors",19,White,true);
            if(Sym(R(x+286,y+12,34,34),24,"Back to junction")){editingLinks=false;return;}
            Txt(R(x,y+54,316,23),"FROM",12,Muted,true);
            for(int i=0;i<4;i++){
                var rect=R(x+i*80,y+80,76,32);
                if((mask&(1<<i))==0)Txt(rect,"–",14,Muted,true,1);
                else if(LotTab(rect,armTitles[i],q==i)){SelectArm(i);return;}
            }
            Txt(R(x,y+123,316,23),"TOWARD",12,Muted,true);
            for(int i=0;i<3;i++){
                int exit=(q+i+1)&3;
                var rect=R(x+i*107,y+149,103,33);
                if(LaneConnections.Available(tiles,selected,q,exit)==0)Txt(rect,"–",14,Muted,true,1);
                else if(LotTab(rect,armTitles[exit],exit==d)){handleLane=-1;linkExit=exit;return;}
            }
            if(!open)Txt(R(x,y+201,318,60),"Turn unavailable. Check the turn rules and street directions.",14,Gold,true);
            else{
                Txt(R(x,y+197,190,24),armTitles[q]+" → "+armTitles[d],15,White,true);
                Txt(R(x+183,y+197,134,24),saved==0?"Automatic":"Custom",14,saved==0?Gold:Mint,true,2);
                var mouse=mouseUI;
                for(int j=0;j<b;j++)Txt(R(x+78+j*60,y+227,55,25),"Out "+(j+1),12,Muted,true,1);
                for(int i=0;i<a;i++){
                    Txt(R(x,y+256+i*37,67,32),"In "+(i+1),13,White,true);
                    for(int j=0;j<b;j++){
                        int bit=1<<(4*i+j);
                        var r=R(x+78+j*60,y+256+i*37,55,31);
                        bool on=(saved&bit)!=0;
                        bool automatic=false;
                        if(saved==0)for(int stream=0;stream<a*b;stream++)
                            if(stream%a==i&&stream%b==j){automatic=true;break;}
                        bool hot=r.Contains(mouse);
                        Fill(r,on?Selected:hot?Soft:Recess,6);
                        Txt(r,on?"✓":automatic?"Auto":"+",13,on?Mint:automatic?Gold:White,true,1);
                        if(Action(r,"Connect incoming "+(i+1)+" to outgoing "+(j+1))){
                            if(saved==bit)Notify("Keep one link or reset to automatic");
                            else SetConnection(q,d,saved^bit);
                            return;
                        }
                        if((on||hot||automatic)&&Event.current.type==EventType.Repaint)
                            DrawConnection(q,d,i,j,hot?White:on?Mint:Gold);
                    }
                }
                Txt(R(x,y+409,318,25),"1 is the rightmost lane in the direction of travel.",13,Muted);
                Txt(R(x,y+435,318,24),saved==0?"Select a pair to route all traffic through it.":"Select more pairs to split the traffic.",13,White);
            }
            if(open)LaneHandles(x,q,d,a,b,saved);
            if(Button(R(x,y+468,178,36),"Reset this turn"))SetConnection(q,d,0);
            if(PrimaryButton(R(x+187,y+468,131,36),"Done"))editingLinks=false;
        }
        void DrawConnection(int q,int d,int a,int b,Color color){
            if(cam.WorldToScreenPoint(Curves.Center(tiles,selected)).z<=0)return;
            Vector2 prev=default;
            for(int k=0;k<=32;k++){
                Curves.Connector(tiles,selected,q^2,d,k/32f,1.74f,a,b,out var p,out _);
                Vector2 pixel=Project(p+Vector3.up*.44f);
                if(k>0&&(pixel-prev).sqrMagnitude>.001f){
                    DesignLine(prev,pixel,6,Ink);DesignLine(prev,pixel,3,color);
                }
                if(distance>175&&(k==0||k==32)){
                    Fill(R(pixel.x-14,pixel.y-14,28,28),Ink,14);
                    Txt(R(pixel.x-14,pixel.y-14,28,28),((k==0?a:b)+1).ToString(),14,color,true,1);
                }
                prev=pixel;
            }
        }
    }

    public static partial class Streets
    {
        static void Circle(Geo g,Tile[] map,int id,int mask){
            float old=g.yaw;g.yaw=0;
            var road=map[id];
            Flat(g,-8,-8,8,8,.058f,Pavement);
            var asphalt=SurfaceColor(road.design);
            int size=road.ringSize;
            float kerb=Ring.Island(size),track=Ring.Track(size);
            if(size==2)g.Cylinder(Vector3.up*.051f,11.8f,.022f,Pavement,64);
            g.Cylinder(Vector3.up*(size==2?.075f:.056f),Ring.Radius(size),.019f,asphalt,64);
            for(int q=0;q<4;q++){
                if((mask&(1<<q))==0)continue;
                g.yaw=q*90;
                var arm=map[Junction.Neighbour(id,q)];
                float w=arm.lanes==0?Edge:LaneLayout.Boundary(arm,4);
                Flat(g,-w,4,w,8,Surface+.003f,asphalt);
                if(g.low)continue;
                {
                    int bars=RoundToInt(w*2/.84f);
                    for(int j=0;j<bars;j++){
                        float x=(j-(bars-1)*.5f)*.84f;
                        Flat(g,x-.21f,6.53f,x+.21f,7.34f,Paint,Line);
                    }
                    if(arm.design!=Catalog.OneWay)Flat(g,-.10f,6.15f,.10f,8,Paint,Median);
                }
                if(Catalog.CanDrive(arm,road,q^2)){
                    int incoming=LaneConnections.Ports(arm,q^2);
                    for(int n=0;n<incoming;n++){
                        float x=-LaneLayout.Lateral(arm,q^2,1.74f,false,n);
                        for(int j=-1;j<=1;j++)Flat(g,x-.31f+.89f*j,7.58f,x+.31f+.89f*j,7.76f,Paint,Line);
                    }
                }
                if(CycleTracks.Active(road))CycleTracks.Crossing(g,true);
            }
            g.yaw=0;
            g.Cylinder(Vector3.up*.08f,Ring.Apron(size),.036f,C(0xbab1a0),40);
            g.Cylinder(Vector3.up*.14f,kerb,.19f,Curb,40,kerb-.07f);
            g.Cylinder(Vector3.up*.33f,kerb-.23f,.035f,C(0x699651),36);
            g.Tree(Vector3.up*.36f,4.55f,id);
            if(!g.low)for(int k=0;k<32;k++){
                float angle=k*PI/16;
                var radial=new Vector3(Cos(angle),0,Sin(angle));
                var along=new Vector3(-radial.z,0,radial.x);
                var p=radial*(Ring.Apron(size)+.24f)+Vector3.up*Paint;
                g.Beam(p-along*.168f,p+along*.168f,.075f,Line);
                if(k%2==0)g.Cylinder(radial*(kerb-.55f)+Vector3.up*.36f,.34f,.28f,C(k%4==0?0x477739:0x89ab55),7,.23f);
                if(k%8!=4)continue;
                var tip=radial*(track+.07f)+Vector3.up*.112f;
                g.Beam(tip+along*.61f,tip-along*.68f,.116f,Line);
                g.Beam(tip+along*.61f,tip+radial*.37f,.116f,Line);
                g.Beam(tip+along*.61f,tip-radial*.37f,.116f,Line);
            }
            g.yaw=old;
        }
    }
}
