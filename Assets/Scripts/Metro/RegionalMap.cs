using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        readonly Texture2D[] terrain=new Texture2D[3];
        internal Texture2D Terrain(int level){
            if(!terrain[level]){
                var t=new Texture2D(2,2,TextureFormat.RGB24,true){wrapMode=TextureWrapMode.Clamp};
                t.LoadImage(File.ReadAllBytes(System.IO.Path.Combine(RealRegion.SurveyFolder,"Paris"+(7+level*2)+".png")),true);
                terrain[level]=t;
            }
            return terrain[level];
        }
        internal void Dispose(){
            DisposeResidents();
            scene?.Dispose();
            foreach(var tex in terrain)if(tex)Object.Destroy(tex);
        }
    }

    public sealed partial class Mayor
    {
        bool regionShown,regionTrack,showDistrict;
        bool RegionActive=>regionShown&&!frozen&&panel==Panel.Metro&&sim?.Region!=null;
        Vector2 atlasCenter;
        float atlasScale;
        int hubId,express=-1,manifestPage,departPage;
        readonly List<Rect> atlasLabels=new List<Rect>();
        readonly List<ParisRegion.Leg> upcoming=new List<ParisRegion.Leg>();
        static readonly int[] modeStarts={0,17,22,31,32};
        const float GreaterParisWidth=402;
        Vector2 AtlasOrigin=>new Vector2((W-GreaterParisWidth)/2,H/2);
        Vector2 AtlasPoint(Vector2 p)=>AtlasOrigin+Vector2.Scale(p-atlasCenter,new Vector2(atlasScale,-atlasScale));
        Color RouteInk(int l)=>l==31?Solid(0x74dfff):Solid(metro.paris.routes[l].colour);
        string RegionCode(int l)=>l==31?"TER":metro.paris.routes[l].Code;

        int NearestStop(int line,Vector2 point){
            float best=float.MaxValue;int id=-1;
            foreach(int i in sim.Region.lines[line].stops){
                float d=(sim.Region.hubs[i].point-point).sqrMagnitude;
                if(d<best){best=d;id=i;}
            }
            return id;
        }
        void ShowDeparture(ParisRail.Departure d){
            var g=sim.Region;
            foreach(int i in g.lines[31].trains){
                var c=g.trains[i].calls;
                if(g.hubs[c[0].hub].name==d.origin&&c[0].dep/60%1440==d.minute&&g.hubs[c[c.Length-1].hub].name==d.destination){
                    ShowRegion(31,c[0].hub);InspectTrain(i);return;
                }
            }
            ShowRegion(31,NearestStop(31,new Vector2(d.x,d.z)));
        }
        void ShowRegion(int line,int focusHub=-1){
            regionShown=true;
            ParisChoose(line);
            hubId=focusHub;
            if(hubId<0){
                int most=-1;
                foreach(int id in sim.Region.lines[line].stops){
                    var h=sim.Region.hubs[id];
                    if((!h.city||line==31)&&h.boardings>most){most=h.boardings;hubId=id;}
                }
            }
            if(hubId<0)hubId=sim.Region.lines[line].stops[0];
            SelectDistrict(hubId,false);
            FitRegion();
            if(focusHub>=0)SelectDistrict(focusHub,true);
        }
        void SelectDistrict(int id,bool zoom){
            showDistrict=false;regionTrack=false;express=-1;departPage=0;hubId=id;
            if(zoom){
                atlasCenter=sim.Region.hubs[id].point;
                atlasScale=Max(atlasScale,.068f);
            }
        }
        void InspectTrain(int id){
            showDistrict=false;express=id;manifestPage=0;regionTrack=false;
            var t=sim.Region.trains[id];
            int at=t.At(ParisRegion.Seconds(localTime));
            if(at>=0){
                int k=0;
                foreach(int b in t.manifest){
                    foreach(var leg in sim.Region.bookings[sim.Region.people[b].trip].legs)
                        if(leg.train==id&&leg.from<=at&&at<leg.to){manifestPage=k;return;}
                    k++;
                }
            }
        }
        void FitRegion(){
            regionTrack=false;
            var lo=Vector2.positiveInfinity;var hi=Vector2.negativeInfinity;
            foreach(int id in sim.Region.lines[parisPage].stops){
                var p=sim.Region.hubs[id].point;
                lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);
            }
            atlasCenter=(lo+hi)*.5f;
            atlasScale=Min((W-GreaterParisWidth-230)/Max(hi.x-lo.x,1000),(H-235)/Max(hi.y-lo.y,1000));
        }
        void RegionControl(Vector3 mouse,Vector3 delta,float dt){
            if(scale<=0||showDistrict)return;
            var pos=new Vector2(mouse.x/scale,H-mouse.y/scale);
            float scroll=Input.mouseScrollDelta.y;
            if(pos.x<W-GreaterParisWidth&&scroll!=0){
                float old=atlasScale;
                atlasScale=Clamp(old*Pow(1.2f,scroll),.00075f,.48f);
                var offset=pos-AtlasOrigin;
                atlasCenter+=new Vector2(offset.x,-offset.y)*(1/old-1/atlasScale);
                regionTrack=false;
            }
            int Axis(KeyCode a,KeyCode b)=>(Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);
            var move=new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S))*dt*500;
            if(Input.GetMouseButton(1)||Input.GetMouseButton(2))move-=(Vector2)delta/scale;
            if(move.sqrMagnitude>0){regionTrack=false;atlasCenter+=move/atlasScale;}
            atlasCenter.x=Clamp(atlasCenter.x,-418000,426000);
            atlasCenter.y=Clamp(atlasCenter.y,-418000,426000);
        }
        void AtlasStroke(Vector2 p,Vector2 q,float width,Color color){
            if(Event.current.type!=EventType.Repaint)return;
            if(Max(p.x,q.x)<0||Min(p.x,q.x)>W-GreaterParisWidth||Max(p.y,q.y)<0||Min(p.y,q.y)>H)return;
            var v=q-p;
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(p,Quaternion.Euler(0,0,Atan2(v.y,v.x)*Rad2Deg),Vector3.one);
            Fill(R(-width/2,-width/2,v.magnitude+width,width),color,width/2);
            GUI.matrix=matrix;
        }
        void RegionTerrain(){
            Fill(R(0,0,W,H),Solid(0x132731));
            if(Event.current.type!=EventType.Repaint)return;
            var center=AtlasPoint(new Vector2(4088,4088));
            for(int i=0;i<3;i++){
                float span=(i==0?930000:i==1?205000:54000)*atlasScale;
                if(i>0&&span<600)break;
                var r=R(center.x-span/2,center.y-span/2,span,span);
                if(r.Overlaps(R(0,0,W-GreaterParisWidth,H)))GUI.DrawTexture(r,liveParis!=null?liveParis.sky.Terrain(i):sim.Region.Terrain(i));
            }
            float core=8176*atlasScale;
            var bounds=R(center.x-core/2,center.y-core/2,core,core);
            Fill(bounds,Solid(0x8bdcc1,21));Outline(bounds,Solid(0x8bdcc1,144),2);
        }
        void AtlasLabel(int id,bool highlight){
            var h=sim.Region.hubs[id];
            var p=AtlasPoint(h.point);
            if(p.x<0||p.x>W-GreaterParisWidth||p.y<84||p.y>H-60)return;
            string name=ParisShort(h.name,highlight?36:23);
            label.font=bold;label.fontSize=highlight?15:13;
            float w=label.CalcSize(new GUIContent(name)).x+20;
            var r=R(Clamp(p.x-w/2,10,W-GreaterParisWidth-w-10),p.y>132?p.y-43:p.y+15,w,26);
            // Keep selectable station labels clear of the zoom controls.
            if(r.Overlaps(R(W-GreaterParisWidth-70,90,70,190))){
                if(!highlight)return;
                r.x=W-GreaterParisWidth-76-w;
            }
            if(!highlight){
                foreach(var a in atlasLabels)if(a.Overlaps(r))return;
            }
            atlasLabels.Add(R(r.x-10,r.y-16,r.width+20,62));
            Fill(r,highlight?Mint:Solid(0x0b171f,224),6);
            Txt(r,name,highlight?15:13,highlight?Ink:White,true,1);
            if(Action(r))SelectDistrict(id,highlight);
        }
        void AtlasNetwork(int now,out int movingCount,out int load){
            var g=sim.Region;var line=g.lines[parisPage];var color=RouteInk(parisPage);
            Vector2 Pin(int id)=>AtlasPoint(g.hubs[id].point);
            movingCount=load=0;
            if(showDistrict){
                foreach(int id in line.trains){
                    var t=g.trains[id];
                    int j=t.At(now);
                    if(j<0)continue;
                    movingCount++;load+=t.calls[j].load;
                }
                return;
            }
            if(express>=0&&regionTrack){
                var t=g.trains[express];int j=t.At(now);
                if(j>=0)atlasCenter=g.Position(t,j,now);
            }
            RegionTerrain();
            var area=R(0,78,W-GreaterParisWidth,H-130);
            bool clickable=area.Contains(mouseUI)&&mouseUI.x<W-GreaterParisWidth-65;
            if(showConnections)for(int i=0;i<g.lines.Length;i++){
                if(i==parisPage)continue;
                var tint=RouteInk(i);tint.a=.48f;
                foreach(int edge in g.lines[i].edges)
                    AtlasStroke(Pin(edge/g.hubs.Length),Pin(edge%g.hubs.Length),1.8f,tint);
            }
            for(int pass=0;pass<2;pass++)
                foreach(int edge in line.edges)
                    AtlasStroke(Pin(edge/g.hubs.Length),Pin(edge%g.hubs.Length),pass==0?6:3,pass==0?Solid(0x0a1723):color);
            if(express>=0){
                var c=g.trains[express].calls;
                for(int i=1;i<c.Length;i++)AtlasStroke(Pin(c[i-1].hub),Pin(c[i].hub),4,White);
            }
            int nearest=-1;float distance=13*13;
            foreach(int id in line.stops){
                Vector2 p=Pin(id);
                if(!area.Contains(p))continue;
                float d=(mouseUI-p).sqrMagnitude;
                if(d<distance){distance=d;nearest=id;}
                float r=id==hubId?10:atlasScale<.01f?4:6;
                Fill(R(p.x-r-2,p.y-r-2,r*2+4,r*2+4),Ink,r+2);
                Fill(R(p.x-r,p.y-r,r*2,r*2),id==hubId?Mint:White,r);
                if(id!=hubId)Fill(R(p.x-2,p.y-2,4,4),Ink,2);
            }
            int trainHover=-1;float trainDistance=100;
            foreach(int id in line.trains){
                var t=g.trains[id];
                int j=t.At(now);
                if(j<0)continue;
                movingCount++;load+=t.calls[j].load;
                Vector2 p=AtlasPoint(g.Position(t,j,now));
                if(!area.Contains(p))continue;
                float d=(p-mouseUI).sqrMagnitude;
                if(d<trainDistance){trainHover=id;trainDistance=d;}
                bool track=id==express;
                float r=track?10:5;
                Fill(R(p.x-r-2,p.y-r-2,2*r+4,2*r+4),Ink,4);
                Fill(R(p.x-r,p.y-r,2*r,2*r),track?Mint:Gold,3);
                if(track)Icon(38,p.x,p.y,15,Ink);
            }
            if(clickable){
                if(nearest>=0&&(trainHover<0||distance<=trainDistance)){
                    if(Action(area))SelectDistrict(nearest,nearest==hubId);
                }else if(trainHover>=0&&Action(area))InspectTrain(trainHover);
            }
            atlasLabels.Clear();
            AtlasLabel(hubId,true);
            if(clickable&&nearest>=0&&nearest!=hubId)AtlasLabel(nearest,false);
            foreach(int id in line.stops)if(id!=hubId&&id!=nearest)AtlasLabel(id,false);
        }
    }
}
