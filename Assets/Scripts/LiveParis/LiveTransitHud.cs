using System;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;
using Run=Haven.ParisTransit.Ride;
using ServiceLine=Haven.ParisTransit.Line;

namespace Haven
{
    public sealed partial class Mayor
    {
        static string TransitDates(ParisTransit n)=>n.first.ToString("d MMM",CultureInfo.InvariantCulture)+" – "+
            n.last.ToString("d MMM yyyy",CultureInfo.InvariantCulture);
        static string TransitCredit(ParisTransit n)=>(n.lines[0].Mainline?"SNCF / Eurostar   ·   ":"Île-de-France Mobilités   ·   ")+
            (n.archive?"Archive":"Timetable")+"   ·   "+n.serviceDate.ToString("ddd d MMM yyyy",CultureInfo.InvariantCulture);
        static string TransitCountdown(float seconds){
            int t=CeilToInt(seconds);
            if(t>=3600)return $"{t/3600}h {t/60%60:00}m";
            return t<60?t+" s":$"{t/60}m {t%60:00}s";
        }
        static Color32 BadgeText(Color32 color)=>color.r*.299f+color.g*.587f+color.b*.114f>151?
            Solid(0x0b1d29):Solid(0xffffff);
        void TransitBadge(Rect box,ServiceLine line,bool active,int number=0){
            var color=ParisTransitView.Tint(line);
            float round=line.mode==ParisTransit.Metro?box.height/2:6;
            if(active)Fill(R(box.x-2,box.y-2,box.width+4,box.height+4),White,round+2);
            Fill(box,color,round);
            string label=number!=0?number.ToString():ParisShort(line.name,6);
            Txt(box,label,label.Length>4?11:13,BadgeText(color),true,1);
        }
        void TransitFocus(LiveParisSession s,Run v,bool map){
            s.transit.Select(v);s.transit.busInput=false;
            s.tab=4;s.tracking=false;s.road=null;s.flight=s.incident=null;s.pan=false;
            s.map=map||!LiveSurveyed(v.position);
            if(s.map){
                atlasCenter=new Vector2(v.position.x,v.position.z);
                atlasScale=v.Line.Regional?.083f:.145f;
                return;
            }
            var d=v.path.Tangent(v.metres,TransitSpan(v));
            float yaw=Atan2(d.x,d.z)*Rad2Deg;
            float range=v.Line.mode switch{
                ParisTransit.Bus=>72,ParisTransit.Tram=>v.Line.name=="T2"?146:105,
                ParisTransit.Transilien=>223,ParisTransit.Rer=>300,
                >=ParisTransit.Tgv=>ParisRollingStock.Formation(v.Line).cars*ParisRollingStock.Formation(v.Line).pitch*1.82f,_=>170
            };
            if(v.Line.mode>=ParisTransit.Tram){
                s.course=yaw;
                LiveLook(v.position,range,yaw+56,v.Line.mode==ParisTransit.Tram?53:46);
            }else LiveLook(v.position,range,yaw+44,range<160?41:51);
        }
        static float TransitSpan(Run v)=>v.Line.mode switch{
            ParisTransit.Tram=>20,ParisTransit.Transilien=>48,>=ParisTransit.Tgv=>85,_=>10
        };
        void FollowTransit(LiveParisSession s,Run v,float dt){
            var target=v.position;
            if(v.Line.mode>=ParisTransit.Tram){
                // Look along the consist rather than twitching at each track vertex.
                // Preserve the player's orbit angle as the track bends.
                var d=v.path.Tangent(v.metres,TransitSpan(v));
                float turn=DeltaAngle(s.course,Atan2(d.x,d.z)*Rad2Deg)*(1-Exp(-dt*3));
                angle+=turn;goalAngle+=turn;s.course+=turn;
                if(!hideUI){
                    // Centre the vehicle in the area left by the timetable and stop card.
                    float height=2*distance*Tan(cam.fieldOfView*Deg2Rad*.5f);
                    var offset=new Vector3(s.collapsed?0:LiveWidth/(2*H),0,-.06f);
                    target+=Quaternion.Euler(0,angle,0)*offset*height;
                }
            }
            goal=focus=target;
            PlaceCamera();
        }
        void FrameTransit(ParisTransitView board){
            // Many lines never enter central Paris. Frame all the branches
            // serving the chosen line instead of leaving the map at the Louvre.
            var used=new System.Collections.Generic.HashSet<ParisTransit.Path>();
            var bounds=new Bounds();
            foreach(var ride in board.network.active){
                var p=ride.path;
                if(!board.Accept(ride)||!used.Add(p))continue;
                if(used.Count==1)bounds=new Bounds(ride.position,Vector3.zero);
                if(p.line.Mainline){foreach(var pt in p.points)bounds.Encapsulate(pt);}
                else foreach(var m in p.at)bounds.Encapsulate(p.Point(m));
            }
            if(used.Count==0){
                if(board.LongDistance){atlasCenter=new Vector2(4088,4088);atlasScale=.005f;}
                return;
            }
            atlasCenter=new Vector2(bounds.center.x,bounds.center.z);
            atlasScale=Clamp(Min((W-GreaterParisWidth-95)/Max(1,bounds.size.x),
                (H-304)/Max(1,bounds.size.z)),.0026f,.15f);
        }
        void TransitBoard(LiveParisSession s,float x,float y){
            var view=s.transit;var data=view.network;
            void Choose(int mode,string line,int direction=0){
                s.page=0;view.Filter(mode,line,direction);
                if(mode>=ParisTransit.Tram){
                    if(!s.map)LiveMap(true);
                    else FrameTransit(view);
                }else if(s.map){
                    if(mode!=ParisTransit.Bus)FrameTransit(view);
                    else atlasScale=.126f;
                }
            }
            void Mode(int mode,float offset,float w){
                string label=!s.Paris&&mode==1?"Ferry":!s.Paris&&mode==4?"Rail":ParisTransit.Names[mode];
                if(mode<ParisTransit.Tgv)label+=" "+view.localNetwork.counts[mode].ToString("N0");
                if(Button(R(x+offset,y,w,33),label,view.mode==mode))
                    Choose(mode,"");
            }
            if(!s.Paris){
                int index=0;
                for(int m=0;m<5;m++){
                    if(!Array.Exists(view.localNetwork.lines,l=>l.mode==m))continue;
                    Mode(m,(index%3)*115,112);index++;
                    if(index==3&&Array.Exists(view.localNetwork.lines,l=>l.mode>m))y+=38;
                }
            }else{
            Mode(ParisTransit.Metro,0,114);Mode(ParisTransit.Rer,120,99);Mode(ParisTransit.Bus,225,117);
            y+=38;
            Mode(ParisTransit.Tram,0,147);Mode(ParisTransit.Transilien,153,189);
            if(view.mainline!=null){
                y+=38;
                Mode(ParisTransit.Tgv,0,66);Mode(ParisTransit.Ter,72,64);
                Mode(ParisTransit.Intercites,142,96);Mode(ParisTransit.Eurostar,244,98);
            }
            }
            y+=46;
            if(view.LongDistance){
                if(Button(R(x,y,64,30),"All",view.direction==0))Choose(view.mode,"");
                if(Button(R(x+72,y,118,30),"Arrivals",view.direction==1))Choose(view.mode,"",1);
                if(Button(R(x+198,y,144,30),"Departures",view.direction==2))Choose(view.mode,"",2);
                y+=39;
            }else if(view.mode!=ParisTransit.Bus){
                int k=0,across=view.mode==ParisTransit.Transilien?9:8;
                float spacing=290f/across;
                if(Button(R(x,y,45,28),"All",view.filter==""))Choose(view.mode,"");
                foreach(var line in view.rail){
                    if(line.mode!=view.mode||!s.Paris&&k>=across*3)continue;
                    var box=R(x+52+(k%across)*spacing,y+(k/across)*35,spacing-5,28);
                    bool chosen=view.filter==line.name;
                    TransitBadge(box,line,chosen||box.Contains(mouseUI));
                    if(Action(box))Choose(view.mode,chosen?"":line.name);
                    k++;
                }
                y+=5+35*Max(1,(k+across-1)/across);
            }else{
                var search=R(x,y,258,32);
                Fill(search,Solid(0x0c1c27),6);Outline(search,view.busInput?Mint:Line,6);
                Txt(R(x+11,y,240,32),view.filter==""&&!view.busInput?"Find bus line, e.g. 38 or N01":
                    "Line   "+view.filter+(view.busInput?"|":""),14,view.busInput?Mint:LiveMuted);
                if(Action(search)){view.busInput=true;s.page=0;}
                if(Button(R(x+266,y,76,32),"All",view.filter=="")){
                    view.busInput=false;view.Filter(2,"");s.page=0;
                }
                y+=43;
            }
            Txt(R(x,y,342,23),view.LongDistance?$"{view.matches.Count} on map   ·   Within 65 km of Paris":
                $"{view.matches.Count:N0} in service   ·   {view.matchedLines:N0} "+(view.matchedLines==1?"line":"lines"),15,White,true);
            Txt(R(x,y+22,342,21),data.archive?"Archived timetable   ·   Estimated positions":
                "Scheduled positions   ·   Nearest first",13,data.archive?Gold:LiveMuted);
            y+=51;
            int take=Max(1,FloorToInt((H-131-y)/58)),pages=Max(1,CeilToInt((float)view.matches.Count/take));
            s.page=Clamp(s.page,0,pages-1);
            if(view.matches.Count==0&&view.upcoming!=null){
                var next=view.upcoming;
                var entry=ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds((long)next.start+next.entry));
                Txt(R(x,y,342,28),"Next on map   ·   "+entry.ToString("ddd HH:mm",CultureInfo.InvariantCulture),14,Mint,true);
                TransitBadge(R(x+1,y+36,58,29),next.Line,false,next.number);
                Txt(R(x+69,y+29,270,22),ParisShort((next.path.inbound?"From ":"To ")+next.OtherEnd,32),14,White,true);
                Txt(R(x+69,y+52,272,23),next.path.Hall+"   ·   "+Run.Clock(next.ParisTime)[..5],13,LiveMuted);
            }else if(view.matches.Count==0){
                Txt(R(x,y,342,55),view.filter!=""?"No scheduled vehicles on this line now.\nChoose All to see other lines.":
                    "No vehicles scheduled at this time.",14,LiveMuted);
            }
            for(int i=s.page*take;i<Min(view.matches.Count,(s.page+1)*take);i++){
                var v=view.matches[i];
                var box=R(x-4,y,350,55);
                bool chosen=view.selected==v;
                if(chosen||box.Contains(mouseUI))Fill(box,chosen?Solid(0x244d54):Soft,6);
                if(v.Line.Mainline){
                    TransitBadge(R(x+1,y+12,58,29),v.Line,chosen,v.number);
                    Txt(R(x+69,y+3,220,24),ParisShort((v.path.inbound?"From ":"To ")+v.OtherEnd,25),14,White,true);
                    Txt(R(x+69,y+26,270,23),ParisShort(v.path.Hall+"   ·   "+v.Line.Label,36),13,LiveMuted);
                    Txt(R(x+283,y+4,56,22),Run.Clock(v.ParisTime)[..5],13,v.path.inbound?Mint:Gold,true,2);
                }else{
                    TransitBadge(R(x+3,y+12,40,29),v.Line,chosen);
                    Txt(R(x+53,y+3,220,24),ParisShort(v.Destination,25),14,White,true);
                    Txt(R(x+53,y+26,282,23),(v.stopped?"At   ":"Next   ")+ParisShort(v.Stop,32),13,LiveMuted);
                    Txt(R(x+272,y+4,67,22),TransitCountdown(v.remaining),12,v.stopped?Gold:Mint,true,2);
                }
                Fill(R(x,y+55,342,1),Line);
                if(Action(box)){TransitFocus(s,v,s.map);return;}
                y+=58;
            }
            y=H-120;
            if(Button(R(x,y,95,33),"Previous"))s.page=(s.page+pages-1)%pages;
            Txt(R(x+97,y,148,33),$"{s.page+1}  /  {pages}",14,Muted,true,1);
            if(Button(R(x+247,y,95,33),"Next"))s.page=(s.page+1)%pages;
        }
        void TransitDetail(LiveParisSession s){
            var view=s.transit;var v=view.selected;
            if(v==null){
                var hint=R(16,H-124,642,52);
                BlockInput(hint);Fill(hint,LiveSurface,9);
                string vehicle=!s.Paris&&view.mode==1?"ferry":view.mode switch{ParisTransit.Bus=>"bus",ParisTransit.Tram=>"tram",_=>"train"};
                Txt(R(33,H-116,612,35),"Select a "+vehicle+" to follow it   ·   "+
                    (!s.map&&(view.mode==0||s.Paris&&view.mode==1)?"Underground routes shown through the city":
                    "Estimated from scheduled stop times"),14,White,true);
                return;
            }
            float top=H-215;
            var card=R(16,top,698,143);BlockInput(card);Fill(card,LiveSurface,10);
            bool train=v.Line.Mainline;
            TransitBadge(R(33,top+16,train?63:46,30),v.Line,false,v.number);
            string title=(train?v.path.origin:v.Line.Label)+"  →  "+v.Destination;
            Txt(R(train?108:92,top+8,397,39),ParisShort(title,42),train?15:17,White,true);
            Txt(R(493,top+12,203,29),view.network.archive?"Archive estimate":view.network.Reduced(v.Line)?"Simulated reduction":v.delay!=0?$"Adjusted · {v.delay:+0;-0} s":"Schedule estimate",13,view.network.archive?Gold:Mint,true,2);
            int i=v.call;
            float left=37,right=492;
            float fraction=v.stopped?1:InverseLerp(v.path.at[i-1],v.path.at[i],v.metres);
            if(!v.stopped&&(!v.VisibleStop(i)||!v.VisibleStop(i-1)))
                fraction=1-v.remaining/(v.arrival[i]-v.departure[i-1]);
            Fill(R(left,top+63,right-left,4),Solid(0x41525e),2);
            Fill(R(left,top+63,(right-left)*fraction,4),Mint,2);
            Fill(R(left-4,top+61,8,8),White,5);Fill(R(right-4,top+61,8,8),White,5);
            float marker=Lerp(left,right,fraction);
            Fill(R(marker-7,top+58,14,14),Ink,7);Fill(R(marker-5,top+60,10,10),Mint,5);
            Txt(R(33,top+74,230,24),i>0?ParisShort(v.path.stops[i-1],27):"Origin",14,LiveMuted);
            Txt(R(263,top+74,234,24),ParisShort(v.Stop,27),14,White,true,2);
            Txt(R(33,top+102,484,26),(v.stopped?"Departs":"Arrives")+" at "+Run.Clock(v.NextTime)+
                "    ·    "+TransitCountdown(v.remaining)+"    ·    "+(train?v.Line.Label:"Stop "+(i+1)+" of "+v.path.stops.Length),13,LiveMuted);
            if(Button(R(533,top+52,161,33),view.follow?"Pause camera":"Follow vehicle",view.follow))view.follow=!view.follow;
            if(Button(R(533,top+93,161,33),"Stop following"))view.Clear();
        }

        void TransitPins(LiveParisSession s){
            var view=s.transit;var v=view.selected;
            float right=s.collapsed?W-18:W-LiveWidth-38;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var pt=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(p)??p);
                return pt.z<=0||pt.z>cam.farClipPlane?new Vector2(-200,-200):new Vector2(pt.x/scale,H-pt.y/scale);
            }
            bool Visible(Vector2 p)=>p.x>30&&p.x<right-18&&p.y>103&&p.y<H-89&&
                (p.x>730||p.y<H-(v==null?142:235));
            bool Clear(Rect box){
                foreach(var r in s.pins)if(r.Overlaps(box))return false;
                s.pins.Add(box);return true;
            }
            if(s.map&&view.routes&&Event.current.type==EventType.Repaint){
                foreach(var path in view.paths){
                    var color=ParisTransitView.Tint(path.line);
                    color.a=v==null?(byte)130:(byte)242;
                    var a=Project(path.Point(path.at[0]));
                    for(int j=1;j<path.points.Length;j++){
                        if(path.length[j]<path.at[0])continue;
                        bool end=path.length[j]>=path.at[^1];
                        var b=Project(end?path.Point(path.at[^1]):path.points[j]);
                        if(end||(b-a).sqrMagnitude>36){
                            AtlasStroke(a,b,v==null?2.6f:5,color);a=b;
                        }
                        if(end)break;
                    }
                }
            }
            // Operator reports stay visually separate from scheduled trains.
            if(v==null && view.markers && s.map && s.pulse.service!=null && view.mode!=ParisTransit.Bus){
                int used=0;
                foreach(var q in s.pulse.service.rows){
                    if(q.lat==0||q.at+180<s.data.ViewNow)continue;
                    var p=Project(q.point);
                    if(!Visible(p))continue;
                    var box=R(p.x-81,p.y-35,162,26);
                    if(box.x<18||box.xMax>=right||box.y<82||!Clear(box))continue;
                    Fill(box,LiveSurface,6);
                    string suffix=s.place.id is 9 or 10 or 11?"report":s.place.Local(DateTimeOffset.FromUnixTimeSeconds(q.at)).ToString("HH:mm");
                    Txt(box,ParisShort(q.text,13)+" · "+suffix,12,Mint,true,1);
                    Fill(R(p.x-1,p.y-10,2,10),Mint);
                    Outline(R(p.x-4,p.y-4,8,8),Mint,4);
                    if(box.Contains(mouseUI))tip=s.pulse.service.source+" · "+q.text;
                    if(Action(box)){LiveHome();s.tab=0;LiveLook(q.point,136,25,46);return;}
                    if(++used==8)break;
                }
            }
            // Reserve the followed vehicle's badge before laying out stops.
            if(v!=null&&view.markers){
                var point=Project(v.position);
                if(Visible(point)){
                    float lift=s.map?24:55;
                    float w=v.Line.Mainline?62:50;
                    var box=R(point.x-w/2,point.y-lift-31,w,29);
                    Fill(R(point.x-1,point.y-lift,2,lift),White);
                    Outline(R(point.x-7,point.y-7,14,14),White,7);
                    TransitBadge(box,v.Line,true,v.number);s.pins.Add(box);
                }
                for(int i=0;i<v.path.at.Length;i++){
                    if(!v.VisibleStop(i))continue;
                    var p=Project(v.path.Point(v.path.at[i]));
                    if(!Visible(p))continue;
                    bool next=i==v.call;
                    float r=next?7:4;
                    Fill(R(p.x-r-2,p.y-r-2,r*2+4,r*2+4),Ink,r+2);
                    Fill(R(p.x-r,p.y-r,r*2,r*2),next?Mint:White,r);
                }
                for(int rank=0;rank<v.path.at.Length;rank++){
                    int i=rank==0?v.call:rank<=v.call?rank-1:rank;
                    if(!v.VisibleStop(i))continue;
                    var p=Project(v.path.Point(v.path.at[i]));
                    if(!Visible(p))continue;
                    bool next=i==v.call;
                    string text=ParisShort(v.path.stops[i],24);
                    var box=R(p.x+10,p.y-12,Min(210,text.Length*7.55f+20),24);
                    bool show=box.xMax<right&&Clear(box);
                    if(next&&!show){
                        box.x=p.x-10-box.width;
                        show=box.x>=16&&Clear(box);
                    }
                    if(show){
                        Fill(box,LiveSurface,5);Txt(box,text,12,next?Mint:White,true,1);
                    }
                }
            }
            int badges=0;
            foreach(var ride in view.matches){
                if(ride==v||v!=null&&ride.path!=v.path)continue;
                var p=Project(ride.position);
                if(!Visible(p))continue;
                var paint=ParisTransitView.Tint(ride.Line);
                float w=ride.Line.Mainline?ride.number>9999?58:47:ride.Line.name.Length>2?43:29;
                var box=R(p.x-w/2,p.y-13,w,26);
                bool large=view.markers&&badges<72&&Clear(R(box.x-4,box.y-4,box.width+8,box.height+8));
                if(large){
                    badges++;
                    Fill(R(box.x-2,box.y-2,w+4,30),Solid(0x08131c),14);
                    TransitBadge(box,ride.Line,box.Contains(mouseUI),ride.number);
                }else{
                    // Never paint a second vehicle over a line number or a station name.
                    if(view.markers){
                        bool covered=false;
                        foreach(var block in s.pins)if(block.Contains(p)){covered=true;break;}
                        if(covered)continue;
                    }
                    if(s.map||distance>850){
                        Fill(R(p.x-4,p.y-4,8,8),Ink,4);
                        Fill(R(p.x-2.8f,p.y-2.8f,5.6f,5.6f),paint,3);
                    }
                    if(view.markers)continue;
                    box=R(p.x-6,p.y-6,12,12);
                }
                BlockInput(box);
                if(Action(box)){TransitFocus(s,ride,s.map);return;}
            }
        }
    }
}
