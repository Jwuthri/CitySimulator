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
        static string TransitCredit(ParisTransit n)=>"Île-de-France Mobilités   ·   "+
            (n.archive?"Archive":"Timetable")+"   ·   "+n.serviceDate.ToString("ddd d MMM yyyy",CultureInfo.InvariantCulture);
        static string TransitCountdown(float seconds){
            int t=CeilToInt(seconds);
            return t<60?t+" s":$"{t/60}m {t%60:00}s";
        }
        static Color32 BadgeText(Color32 color)=>color.r*.299f+color.g*.587f+color.b*.114f>151?
            Solid(0x0b1d29):Solid(0xffffff);
        void TransitBadge(Rect box,ServiceLine line,bool active){
            var color=ParisTransitView.Tint(line);
            float round=line.mode==0?box.height/2:6;
            if(active)Fill(R(box.x-2,box.y-2,box.width+4,box.height+4),White,round+2);
            Fill(box,color,round);
            Txt(box,ParisShort(line.name,6),line.name.Length>4?10:13,BadgeText(color),true,1);
        }
        void TransitFocus(LiveParisSession s,Run v,bool map){
            s.transit.Select(v);s.transit.busInput=false;
            s.tab=4;s.tracking=false;s.road=null;s.flight=s.incident=null;s.pan=false;
            s.map=map||!outskirts.Surveyed(v.position);
            if(s.map){
                atlasCenter=new Vector2(v.position.x,v.position.z);
                atlasScale=v.Line.mode==1?.083f:.145f;
                return;
            }
            var d=v.path.Tangent(v.metres,10);
            float yaw=Atan2(d.x,d.z)*Rad2Deg;
            bool bus=v.Line.mode==2;
            LiveLook(v.position,bus?72:v.Line.mode==1?300:170,yaw+37,bus?49:55);
        }
        void TransitBoard(LiveParisSession s,float x,float y){
            var view=s.transit;var data=view.network;
            void Mode(int mode,string text,float offset,float w){
                if(Button(R(x+offset,y,w,33),text+" "+data.counts[mode].ToString("N0"),view.mode==mode)){
                    s.page=0;view.Filter(mode,"");view.busInput=false;
                    if(s.map)atlasScale=mode==1?.021f:mode==0?.066f:.126f;
                }
            }
            Mode(0,"Métro",0,114);Mode(1,"RER",120,99);Mode(2,"Bus",225,117);
            y+=45;
            if(view.mode<2){
                int k=1;
                if(Button(R(x,y,45,28),"All",view.filter=="")){
                    view.Filter(view.mode,"");s.page=0;
                }
                foreach(var line in view.rail){
                    if(line.mode!=view.mode)continue;
                    float dx=k<9?52+(k-1)*36:52+(k-9)*36;
                    var box=R(x+dx,y+(k<9?0:35),29,28);
                    bool chosen=view.filter==line.name;
                    TransitBadge(box,line,chosen||box.Contains(mouseUI));
                    if(Action(box)){view.Filter(view.mode,chosen?"":line.name);s.page=0;}
                    k++;
                }
                y+=view.mode==0?75:40;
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
            Txt(R(x,y,342,23),$"{view.matches.Count:N0} in service   ·   {view.matchedLines:N0} "+(view.matchedLines==1?"line":"lines"),15,White,true);
            Txt(R(x,y+22,342,21),data.archive?"Archived timetable   ·   Estimated positions":
                "Scheduled positions   ·   Nearest first",13,data.archive?Gold:LiveMuted);
            y+=51;
            int take=Max(1,FloorToInt((H-131-y)/58)),pages=Max(1,CeilToInt((float)view.matches.Count/take));
            s.page=Clamp(s.page,0,pages-1);
            if(view.matches.Count==0){
                Txt(R(x,y,342,55),view.filter!=""?"No scheduled vehicles on this line now.\nChoose All to see other lines.":
                    "No vehicles scheduled at this time.",14,LiveMuted);
            }
            for(int i=s.page*take;i<Min(view.matches.Count,(s.page+1)*take);i++){
                var v=view.matches[i];
                var box=R(x-4,y,350,55);
                bool chosen=view.selected==v;
                if(chosen||box.Contains(mouseUI))Fill(box,chosen?Solid(0x244d54):Soft,6);
                TransitBadge(R(x+3,y+12,40,29),v.Line,chosen);
                Txt(R(x+53,y+3,220,24),ParisShort(v.Destination,25),14,White,true);
                Txt(R(x+53,y+26,282,23),(v.stopped?"At   ":"Next   ")+ParisShort(v.Stop,32),13,LiveMuted);
                Txt(R(x+272,y+4,67,22),TransitCountdown(v.remaining),12,v.stopped?Gold:Mint,true,2);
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
                Txt(R(33,H-116,612,35),view.mode==2?"Select a bus to follow it   ·   Estimated from scheduled stop times":
                    "Select a train to follow it   ·   Underground routes shown through the city",14,White,true);
                return;
            }
            float top=H-215;
            var card=R(16,top,698,143);BlockInput(card);Fill(card,LiveSurface,10);
            TransitBadge(R(33,top+16,46,30),v.Line,false);
            Txt(R(92,top+8,412,39),ParisShort(v.Line.Label+"  →  "+v.Destination,41),17,White,true);
            Txt(R(493,top+12,203,29),view.network.archive?"Archive estimate":"Schedule estimate",13,view.network.archive?Gold:Mint,true,2);
            int i=v.call;
            float left=37,right=492;
            float fraction=v.stopped?1:InverseLerp(v.path.at[i-1],v.path.at[i],v.metres);
            Fill(R(left,top+63,right-left,4),Solid(0x41525e),2);
            Fill(R(left,top+63,(right-left)*fraction,4),Mint,2);
            Fill(R(left-4,top+61,8,8),White,5);Fill(R(right-4,top+61,8,8),White,5);
            float marker=Lerp(left,right,fraction);
            Fill(R(marker-7,top+58,14,14),Ink,7);Fill(R(marker-5,top+60,10,10),Mint,5);
            Txt(R(33,top+74,230,24),i>0?ParisShort(v.path.stops[i-1],27):"Origin",14,LiveMuted);
            Txt(R(263,top+74,234,24),ParisShort(v.Stop,27),14,White,true,2);
            Txt(R(33,top+102,484,26),(v.stopped?"Departs":"Arrives")+" at "+Run.Clock(v.NextTime)+
                "    ·    "+TransitCountdown(v.remaining)+"    ·    Stop "+(i+1)+" of "+v.path.stops.Length,13,LiveMuted);
            if(Button(R(533,top+52,161,33),view.follow?"Pause camera":"Follow vehicle",view.follow))view.follow=!view.follow;
            if(Button(R(533,top+93,161,33),"Stop following"))view.Clear();
        }

        void TransitPins(LiveParisSession s){
            var view=s.transit;var v=view.selected;
            float right=s.collapsed?W-18:W-LiveWidth-38;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var pt=cam.WorldToScreenPoint(p);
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
            // Reserve the followed vehicle's badge before laying out stops.
            if(v!=null&&view.markers){
                var point=Project(v.position);
                if(Visible(point)){
                    float lift=s.map?24:55;
                    var box=R(point.x-25,point.y-lift-31,50,29);
                    Fill(R(point.x-1,point.y-lift,2,lift),White);
                    Outline(R(point.x-7,point.y-7,14,14),White,7);
                    TransitBadge(box,v.Line,true);s.pins.Add(box);
                }
                for(int rank=0;rank<v.path.at.Length;rank++){
                    int i=rank==0?v.call:rank<=v.call?rank-1:rank;
                    var p=Project(v.path.Point(v.path.at[i]));
                    if(!Visible(p))continue;
                    bool next=i==v.call;
                    float r=next?7:4;
                    Fill(R(p.x-r-2,p.y-r-2,r*2+4,r*2+4),Ink,r+2);
                    Fill(R(p.x-r,p.y-r,r*2,r*2),next?Mint:White,r);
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
                float w=ride.Line.name.Length>2?43:29;
                var box=R(p.x-w/2,p.y-13,w,26);
                bool large=view.markers&&badges<72&&Clear(R(box.x-4,box.y-4,box.width+8,box.height+8));
                if(large){
                    badges++;
                    Fill(R(box.x-2,box.y-2,w+4,30),Solid(0x08131c),14);
                    TransitBadge(box,ride.Line,box.Contains(mouseUI));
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
