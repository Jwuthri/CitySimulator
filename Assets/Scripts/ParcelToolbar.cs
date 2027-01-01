using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        enum ParcelTool { None,Split,Merge,Auto,Repeat,Undo }
        static readonly string[] parcelLabels={"","Split","Merge","Auto","Repeat","Undo"};
        static readonly string[] parcelHints={"","Click to cut, or drag from the curb for an angled split",
            "Pick a neighbour to merge into the selected lot","Subdivide this outline into street-facing lots",
            "Drag along the street to repeat this lot","Undo the last change"};
        ParcelTool parcelTool;
        ParcelChange parcelPreview;
        Curves.FrontRun parcelRun;
        CurveParcel toolSite;
        bool parcelPressed;
        Vector3 parcelPress;
        Vector2Int layoutKey;
        Vector3 cutStart,cutEnd;
        string layoutHint;
        const float ParcelBarWidth=288,ParcelBarHeight=54;
        bool LayoutTools=>reviewingRow&&ZoneCompact&&ShowGrips&&CanExtend&&
            parcelDrag==null&&zoneSlider==0&&reviewSites.Count>0;

        bool ZoneGesture(Event e)=>(parcelPressed||parcelDrag!=null||zoneSliding||reviewingRow&&paintingStage&&stagePressed)&&e.button==0&&
            (e.type==EventType.MouseDrag||e.type==EventType.MouseUp);

        void ClearParcelTool(){
            parcelTool=ParcelTool.None;toolSite=null;parcelPreview=null;parcelRun=null;
            parcelPressed=false;layoutHint=null;
        }
        Rect ParcelBar(){
            var site=reviewSites[rowIndex];
            float left=W,right=0,top=H,bottom=0;
            for(int i=0;i<site.ring.Length;i++){
                var pt=Project(site.Point(i));
                left=Min(left,pt.x);right=Max(right,pt.x);
                top=Min(top,pt.y);bottom=Max(bottom,pt.y);
            }
            float x=Clamp((left+right-ParcelBarWidth)*.5f,14,W-ParcelBarWidth-14);
            float y=top-ParcelBarHeight-31;
            float floor=(!site.free||heldBends.Count>0)&&x<416?(heldBends.Count>0?220:162):94;
            float limit=H-ParcelBarHeight-102;
            if(y<floor&&bottom+25<limit)y=bottom+25;
            y=Clamp(y,floor,limit);
            if(x+ParcelBarWidth>=DockBounds.x-8&&y+ParcelBarHeight>=DockBounds.y-8)
                x=Max(12,DockBounds.x-ParcelBarWidth-10);
            return R(Round(x),Round(y),ParcelBarWidth,ParcelBarHeight);
        }

        void LayoutIcon(ParcelTool tool,Vector2 c,Color ink){
            if(Event.current.type!=EventType.Repaint)return;
            void Stroke(float x,float y,float u,float v)=>DesignLine(c+new Vector2(x,y),c+new Vector2(u,v),1.8f,ink);
            void Box(float x,float y,float w,float h){
                var frame=R(c.x+x,c.y+y,w,h);
                Outline(frame,ink,2);
                Outline(R(frame.x+1,frame.y+1,w-2,h-2),ink,1);
            }
            switch(tool){
                case ParcelTool.Split:
                    Box(-11,-7,9,15);Box(2,-7,9,15);break;
                case ParcelTool.Merge:
                    Box(-11,-8,22,16);
                    for(int s=-1;s<=1;s+=2){
                        Stroke(s*7,0,s*2,0);Stroke(s*5,-3,s*2,0);Stroke(s*5,3,s*2,0);
                    }
                    break;
                case ParcelTool.Auto:
                    Box(-11,-7,22,15);Stroke(-4,-6,-4,7);Stroke(4,-6,4,7);break;
                case ParcelTool.Repeat:
                    Box(-11,-4,14,13);Stroke(-7,-8,7,-8);Stroke(7,-8,7,5);
                    Stroke(-3,-11,11,-11);Stroke(11,-11,11,1);break;
                case ParcelTool.Undo:Icon(54,c.x,c.y,21,ink);break;
            }
        }

        void ChooseParcelTool(ParcelTool tool){
            bool toggle=tool==parcelTool;
            ClearParcelTool();
            if(toggle)return;
            if(tool==ParcelTool.Undo){undoStreet?.Invoke();return;}
            if(!EditablePlan(rowIndex)){Notify("Select an unlocked lot");return;}
            var site=reviewSites[rowIndex];
            if(!site.free)parcelRun=Curves.FrontRun.FromSite(tiles,site);
            if(tool==ParcelTool.Auto){
                int width=StreetWidth(site);
                int minimum=reviewTiles[rowIndex].kind==Kind.Homes&&site.RectangleShape?8:12;
                int count=Min(width/minimum,Max(2,RoundToInt(width/16f)));
                string reason="Widen the lot to fit two fronts";
                for(;count>=2;count--){
                    var change=Partition(site,count,run:parcelRun);
                    if(change.issue==null){AcceptLayout(change);ClearParcelTool();return;}
                    reason=change.issue;
                }
                ClearParcelTool();Notify(reason);return;
            }
            parcelTool=tool;toolSite=site;layoutKey=new Vector2Int(int.MinValue,int.MinValue);
            layoutHint=tool==ParcelTool.Merge?"Pick a neighbour":tool==ParcelTool.Repeat?"Drag along the street":"Place the cut";
        }

        void LayoutPreview(Vector3 point){
            var p=toolSite;
            var axis=(p.Point(p.Last)-p.Point(0)).normalized;
            float width=StreetWidth(p);
            float Fraction(Vector3 at)=>p.free?Vector3.Dot(at-p.Point(0),axis)/Vector3.Distance(p.Point(0),p.Point(1)):parcelRun.Fraction(at);
            bool Changed(int a,int b=0){
                var key=new Vector2Int(a,b);
                if(key==layoutKey)return false;
                layoutKey=key;return true;
            }
            if(parcelTool==ParcelTool.Merge){
                int target=-1;
                for(int i=0;i<reviewSites.Count;i++)
                    if(i!=rowIndex&&InsideTitle(reviewSites[i],point)){target=i;break;}
                if(!Changed(target))return;
                parcelPreview=target<0?null:CombinePlan(target);
                layoutHint=target<0?"Pick a neighbour":$"Merge lots {rowIndex+1} + {target+1}";
            }else if(parcelTool==ParcelTool.Repeat){
                float u=Fraction(point);
                int steps=Clamp(u<0?FloorToInt(u):u>1?CeilToInt(u-1):0,-FollowLimit,FollowLimit);
                if(!Changed(steps))return;
                parcelPreview=null;layoutHint="Drag past either side";
                if(steps==0)return;
                int sign=steps<0?-1:1;
                // Clamp the preview to the longest valid run before an obstacle.
                var attempt=CopyAlongStreet(p,steps,parcelRun);
                if(attempt.issue!=null&&Abs(steps)>1){
                    int lo=0,hi=Abs(steps);
                    while(hi-lo>1){
                        int mid=(lo+hi)/2;
                        var shorter=CopyAlongStreet(p,sign*mid,parcelRun);
                        if(shorter.issue==null){lo=mid;attempt=shorter;}else hi=mid;
                    }
                }
                parcelPreview=attempt;
                int n=attempt.sites.Count;
                layoutHint=n==1?"+1 lot":$"+{n} lots";
            }else{
                var back=Quaternion.Euler(0,p.fit.yaw,0)*Vector3.forward;
                float depth=StreetDepth(p);
                float delta=Vector3.Dot(point-parcelPress,back);
                bool tilted=parcelPressed&&p.free&&Abs(delta)>Max(4,depth*.35f);
                int metres=RoundToInt(Fraction(tilted?parcelPress:point)*width);
                int drift=tilted?RoundToInt(Vector3.Dot(point-parcelPress,axis)*depth/delta):0;
                if(!Changed(metres,drift))return;
                parcelPreview=null;layoutHint="Place the cut";
                if(metres<=0||metres>=width)return;
                float f=metres/width;
                cutStart=Vector3.Lerp(p.Point(0),p.Point(p.Last),f);
                cutEnd=cutStart+back*depth+axis*drift;
                parcelPreview=Partition(p,2,f,drift/depth,parcelRun);
                if(parcelPreview.issue==null){
                    var half=parcelPreview.sites[0];
                    cutStart=half.Point(half.Last);cutEnd=half.Point(half.Last+1);
                }
                layoutHint=$"{metres} m   +   {width-metres:0} m";
            }
        }

        void DrawLayoutPreview(){
            if(Event.current.type!=EventType.Repaint||parcelPreview==null)return;
            var result=parcelPreview;
            var ink=result.issue==null?Mint:Rose;
            Vector2 At(Vector3 v)=>Project(v+Vector3.up*.54f);
            void Edge(Vector3 a,Vector3 b){
                var u=At(a);var v=At(b);
                DesignLine(u,v,4,Ink);DesignLine(u,v,2,ink);
            }
            if(parcelTool==ParcelTool.Split){
                Edge(cutStart,cutEnd);NodeHalo(cutStart,ink);NodeHalo(cutEnd,ink);
            }else foreach(var site in result.sites){
                for(int j=0;j<site.ring.Length;j++)
                    Edge(site.Point(j),site.Point((j+1)%site.ring.Length));
                var mid=At(site.frame);
                if(parcelTool==ParcelTool.Repeat){
                    Fill(R(mid.x-10,mid.y-10,20,20),JadeDark,10);
                    Icon(22,mid.x,mid.y,14,ink);
                }
            }
        }

        // Consume map gestures before the ordinary dot handles and the
        // click-to-append brush. Dock actions are still reachable in one click.
        bool ParcelToolbar(){
            if(!LayoutTools){ClearParcelTool();return false;}
            var e=Event.current;
            if(toolSite!=null&&toolSite!=reviewSites[rowIndex])ClearParcelTool();
            var bar=ParcelBar();
            bool inside=bar.Contains(mouseUI);
            bool active=parcelTool!=ParcelTool.None;
            if(active&&!inside&&GripArea(W,mouseUI)&&
                (e.type==EventType.Repaint||e.type==EventType.MouseDown||e.type==EventType.MouseDrag||e.type==EventType.MouseUp)){
                var at=Ground(new Vector3(mouseUI.x*scale,Screen.height-mouseUI.y*scale,0));
                if(e.type==EventType.MouseDown&&e.button==0){parcelPressed=true;parcelPress=at;}
                LayoutPreview(at);
            }
            DrawLayoutPreview();
            if(active&&layoutHint!=null){
                var hint=R(bar.center.x-103,bar.yMax+3,206,23);
                Fill(hint,JadeDark,9);
                string issue=parcelPreview?.issue;
                Txt(hint,issue??layoutHint,12,issue==null?Mint:Rose,true,1);
            }
            JadePanel(bar,15);
            for(int k=1;k<=5;k++){
                var tool=(ParcelTool)k;
                bool undo=tool==ParcelTool.Undo,selected=parcelTool==tool;
                bool enabled=undo?undoStreet!=null:EditablePlan(rowIndex)&&(tool!=ParcelTool.Merge||reviewSites.Count>1);
                var r=R(bar.x+5+(k-1)*56+(undo?4:0),bar.y+4,undo?50:55,46);
                if(undo)Fill(R(r.x-3,bar.y+10,1,34),Rim);
                bool hot=enabled&&r.Contains(mouseUI);
                if(selected||hot)Fill(r,selected?Mint:SeaGlass,10);
                var ink=selected?JadeDark:enabled?White:Solid(0x85a09b);
                LayoutIcon(tool,new Vector2(r.center.x,r.y+15),selected||!enabled?ink:undo?Brass:Mint);
                Txt(R(r.x,r.y+25,r.width,18),parcelLabels[k],11,ink,true,1);
                if(enabled&&!parcelPressed&&Action(r,parcelHints[k])){ChooseParcelTool(tool);return true;}
            }
            if(active){
                if(e.type==EventType.MouseDown&&!inside&&!GripArea(W,mouseUI)){ClearParcelTool();return true;}
                if(e.type==EventType.MouseUp&&e.button==0&&parcelPressed){
                    parcelPressed=false;
                    if(!inside&&GripArea(W,mouseUI)&&parcelPreview!=null&&parcelPreview.issue==null){
                        var chosen=parcelPreview;
                        ClearParcelTool();AcceptLayout(chosen);
                    }
                    e.Use();
                }else if(e.isMouse&&e.button==0)e.Use();
                return true;
            }
            if(inside&&e.type==EventType.MouseDown)e.Use();
            return inside&&e.type!=EventType.Repaint;
        }
    }
}
