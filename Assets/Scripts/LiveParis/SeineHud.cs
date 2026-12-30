using System;
using UnityEngine;
using static UnityEngine.Mathf;
using Sailing=Haven.ParisSeine.Sailing;

namespace Haven
{
    public sealed partial class Mayor
    {
        void BoatFocus(LiveParisSession s,Sailing boat,bool map){
            s.tab=5;s.tracking=s.pan=false;s.flight=s.incident=null;s.road=null;
            s.seine.selected=boat;s.seine.follow=true;
            s.map=map;
            if(map){LiveMap(true);return;}
            s.course=Atan2(boat.forward.x,boat.forward.z)*Rad2Deg;
            LiveLook(boat.position,boat.line==ParisSeine.Shuttle?64:99,s.course+56,34);
        }
        void FollowBoat(LiveParisSession s,float dt){
            var boat=s.seine.selected;
            if(s.pan&&(Input.mousePosition-s.mouseStart).sqrMagnitude>20||Input.GetMouseButton(2)||
                Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.D)){
                s.seine.follow=false;return;
            }
            if(s.map){atlasCenter=new Vector2(boat.position.x,boat.position.z);return;}
            float turn=DeltaAngle(s.course,Atan2(boat.forward.x,boat.forward.z)*Rad2Deg)*(1-Exp(-dt*2));
            angle+=turn;goalAngle+=turn;s.course+=turn;
            var target=boat.position+Vector3.up*1.6f;
            if(!hideUI){
                float height=2*distance*Tan(cam.fieldOfView*Deg2Rad*.5f);
                target+=Quaternion.Euler(0,angle,0)*new Vector3(s.collapsed?0:LiveWidth/(2*H),0,-.09f)*height;
            }
            goal=focus=target;PlaceCamera();
        }
        void BoatBadge(Rect box,int line){
            var color=ParisSeine.Tint(line);
            Fill(box,color,6);Txt(box,ParisSeine.Badges[line],13,BadgeText(color),true,1);
        }
        void SeineBoard(LiveParisSession s,float x,float y){
            var river=s.seine;
            void Choose(int line,float offset,float width,string name){
                if(Button(R(x+offset,y,width,32),name,river.filter==line)){
                    river.Filter(line);s.page=0;LiveMap(true);
                }
            }
            Choose(-1,0,44,"All");Choose(0,49,85,"Batobus");Choose(1,139,93,"Mouches");Choose(2,237,105,"Parisiens");
            y+=45;
            Txt(R(x,y,340,25),"Seine   /   "+river.matches.Count+" in service",16,White,true);
            Txt(R(x,y+23,342,22),river.CanUseBoard?"Batobus countdowns   ·   "+river.board.Status(s.data.now):
                river.Archived?"Seasonal estimates   ·   Outside timetable dates":"Estimated from operator timetables",13,river.CanUseBoard?Mint:LiveMuted);
            y+=54;
            if(!s.riverPreview&&!s.history.Replay){
                var gauge=R(x,y,342,31);
                Fill(gauge,Solid(0x203543),6);
                Txt(gauge,river.GaugeText(s.data.now),14,AirBlue,true,1);
                if(gauge.Contains(mouseUI))tip="Hub’Eau · Gauge height and river discharge · Paris local observation time";
                if(Action(gauge))Application.OpenURL("https://www.hydro.eaufrance.fr/stationhydro/F700000103/fiche");
                y+=38;
            }
            int take=Max(1,FloorToInt((H-168-y)/59));
            int pages=Max(1,CeilToInt((float)river.matches.Count/take));
            s.page=Clamp(s.page,0,pages-1);
            if(river.matches.Count==0){
                var n=river.upcoming;
                if(n==null)Txt(R(x,y,342,50),"Service has ended for today.\nBoats return in the morning.",14,LiveMuted);
                else{
                    Txt(R(x,y,342,26),"Next departure   ·   "+ParisSeine.Clock(n.departure),15,Mint,true);
                    BoatBadge(R(x,y+35,41,30),n.line);
                    Txt(R(x+51,y+30,289,21),ParisSeine.Names[n.line],14,White,true);
                    Txt(R(x+51,y+51,289,21),ParisSeine.Dock(n.line),13,LiveMuted);
                }
            }
            for(int i=s.page*take;i<Min((s.page+1)*take,river.matches.Count);i++){
                var v=river.matches[i];
                var row=R(x-4,y,350,56);
                if(v==river.selected||row.Contains(mouseUI))Fill(row,Solid(0x304452),7);
                BoatBadge(R(x+4,y+12,38,30),v.line);
                Txt(R(x+52,y+4,214,23),ParisSeine.Names[v.line],14,White,true);
                Txt(R(x+259,y+4,78,23),ParisSeine.Clock(v.departure),14,ParisSeine.Tint(v.line),true,2);
                string note=v.line==0?(v.stopped?"At  ":"Next  ")+v.Next:v.service+"   ·   "+v.duration/60+" min";
                Txt(R(x+52,y+26,284,23),note,13,LiveMuted);
                Fill(R(x,y+57,342,1),Line);
                if(Action(row)){BoatFocus(s,v,false);return;}
                y+=59;
            }
            if(pages>1){
                y=H-158;
                if(Button(R(x,y,95,30),"Previous"))s.page=(s.page+pages-1)%pages;
                Txt(R(x+97,y,148,30),$"{s.page+1}  /  {pages}",14,Muted,true,1);
                if(Button(R(x+247,y,95,30),"Next"))s.page=(s.page+1)%pages;
            }
            y=H-120;
            if(!s.history.Replay&&Button(R(x,y,172,33),s.riverPreview?"End preview":"Preview at 14:00",s.riverPreview)){
                s.riverPreview=!s.riverPreview;s.previewStart=s.data.now;
                s.page=0;river.Clear();LiveMap(true);
            }
            if(Button(R(x+178,y,164,33),"Operator schedule")){
                int line=river.selected?.line??river.filter;
                Application.OpenURL(line==1?ParisSeine.MouchesUrl:line==2?ParisSeine.ParisiensUrl:ParisSeine.BoardUrl+"/informations-pratiques");
            }
        }
        void SeineDetail(LiveParisSession s){
            var river=s.seine;var v=river.selected;
            if(v==null){
                var hint=R(16,H-124,639,52);
                BlockInput(hint);Fill(hint,LiveSurface,9);
                Txt(R(33,H-116,609,35),river.matches.Count==0?"No boats in service   ·   Preview the afternoon schedule to explore the river":
                    "Select a boat to follow in 3D   ·   Times shown are departures from the pier",14,White,true);
                return;
            }
            float top=H-215;
            var card=R(16,top,698,143);BlockInput(card);Fill(card,LiveSurface,10);
            BoatBadge(R(33,top+15,43,30),v.line);
            Txt(R(89,top+10,397,39),ParisSeine.Names[v.line]+"   /   "+v.service,17,White,true);
            Txt(R(493,top+12,203,29),v.forecast?"Countdown estimate":s.riverPreview?"Timetable preview":
                river.Archived?"Seasonal estimate":"Schedule estimate",13,v.forecast?Mint:LiveMuted,true,2);
            float left=37,right=492;
            var color=ParisSeine.Tint(v.line);
            var marks=v.course.calls;
            float fraction=InverseLerp(marks[v.next-1],marks[v.next],v.metres);
            Fill(R(left,top+63,right-left,4),Solid(0x41525e),2);
            Fill(R(left,top+63,(right-left)*fraction,4),color,2);
            Fill(R(left-4,top+61,8,8),White,5);Fill(R(right-4,top+61,8,8),White,5);
            float marker=Lerp(left,right,fraction);
            Fill(R(marker-7,top+58,14,14),Ink,7);Fill(R(marker-5,top+60,10,10),color,5);
            Txt(R(33,top+74,230,24),v.line==0?ParisSeine.Stops[v.next-1]:"Departed at "+ParisSeine.Clock(v.departure),14,LiveMuted);
            Txt(R(263,top+74,234,24),v.Next,14,White,true,2);
            Txt(R(33,top+102,484,26),(v.stopped?"Departs":v.line!=0||v.next==9?"Returns":"Arrives")+" at "+ParisSeine.Clock(v.Due)+
                "    ·    "+TransitCountdown(v.remaining)+"    ·    "+(v.stopped?"At pier":(v.speed*3.6f).ToString("F1")+" km/h"),13,LiveMuted);
            if(Button(R(533,top+52,161,33),river.follow?"Pause camera":"Follow boat",river.follow))river.follow=!river.follow;
            if(Button(R(533,top+93,161,33),"All sailings")){river.Clear();LiveMap(true);}
        }

        void SeinePins(LiveParisSession s){
            var river=s.seine;var selected=river.selected;
            float right=s.collapsed?W-18:W-LiveWidth-38;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var pt=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(p)??p);
                return pt.z<=0||pt.z>cam.farClipPlane?new Vector2(-200,-200):new Vector2(pt.x/scale,H-pt.y/scale);
            }
            bool Visible(Rect r)=>r.x>=16&&r.xMax<right&&r.y>=90&&r.yMax<H-73&&
                (r.x>722||r.yMax<H-(selected==null?133:223));
            bool Reserve(Rect r){
                if(!Visible(r))return false;
                foreach(var b in s.pins)if(b.Overlaps(r))return false;
                s.pins.Add(r);return true;
            }
            bool Show(int line)=>selected!=null?selected.line==line:river.filter<0||river.filter==line;
            if(s.map&&river.lines&&Event.current.type==EventType.Repaint){
                for(int i=0;i<3;i++){
                    if(!Show(i))continue;
                    var curve=river.routes[i].points;
                    var color=ParisSeine.Tint(i);color.a=210;
                    var a=Project(curve[0]);
                    for(int j=1;j<curve.Length;j++){
                        var b=Project(curve[j]);
                        if(j==curve.Length-1||(b-a).sqrMagnitude>24){
                            AtlasStroke(a,b,selected==null?2.25f:4,color);a=b;
                        }
                    }
                }
            }
            foreach(var v in river.matches){
                if(!Show(v.line)||!s.map&&v==selected&&distance<245)continue;
                var p=Project(v.position);
                if(!Visible(R(p.x-5,p.y-5,10,10)))continue;
                var c=ParisSeine.Tint(v.line);
                var box=R(p.x-6,p.y-6,12,12);
                Fill(box,Ink,6);Fill(R(p.x-4,p.y-4,8,8),c,4);
                if(river.markers){
                    for(int k=0;k<4;k++){
                        float lift=k<2?23:58;
                        var r=R(p.x-19,k%2==0?p.y-lift-28:p.y+lift,38,28);
                        if(!Reserve(r))continue;
                        Fill(R(p.x-1,k%2==0?p.y-lift:p.y,2,lift),c);
                        Fill(R(r.x-2,r.y-2,42,32),v==selected||r.Contains(mouseUI)?White:Ink,7);
                        BoatBadge(r,v.line);box=r;break;
                    }
                }
                BlockInput(box);
                if(Action(box)){BoatFocus(s,v,false);return;}
            }
            if(!river.markers||!river.lines)return;
            for(int i=0;i<3;i++){
                if(!Show(i))continue;
                var route=river.routes[i];
                for(int j=0;j<route.calls.Length-1;j++){
                    var p=Project(route.Point(route.calls[j]));
                    var name=i==0?ParisSeine.Stops[j]:ParisSeine.Dock(i);
                    if(!Visible(R(p.x-5,p.y-5,10,10)))continue;
                    Fill(R(p.x-3,p.y-3,6,6),White,3);
                    float width=Min(207,name.Length*7.6f+20);
                    float side=i==1||j>=6?-1:1;
                    for(int k=0;k<4;k++){
                        var r=R(p.x-width/2+(k%2==0?0:width*.29f),p.y-12+side*(31+(k/2)*37),width,24);
                        if(!Reserve(r))continue;
                        Fill(r,LiveSurface,6);Txt(r,name,12,ParisSeine.Tint(i),true,1);break;
                    }
                }
            }
        }
    }
}
