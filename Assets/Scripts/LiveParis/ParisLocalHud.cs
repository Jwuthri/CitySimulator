using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] districtTabs={"Safety","Rent","Streets","Heat","EVs"};
        ParisLocalCity localView;
        int districtTab,districtSite;
        Rect districtTestPin;
        bool LocalVisible=>localView!=null&&localView==sim?.localParis&&DistrictToolsVisible;
        void DistrictButton(ParisMobility p,float x,float y){
            Card(R(x,y,105,32),10);
            if(!HudTab(R(x,y,105,32),"Districts",LocalVisible,"Paris data and citywide policies"))return;
            bool close=LocalVisible;
            CloseEmergency();
            if(close)return;
            p.open=p.crimeOpen=false;
            localView=sim.localParis;
            RescueOverview();
            DistrictSelect(0);
        }
        void DistrictSelect(int tab){
            districtTab=tab;districtSite=0;
            var layer=localView.layers[tab];
            if(layer==null)return;
            float best=float.MaxValue;
            for(int i=0;i<layer.points.Count;i++){
                float d=(layer.points[i]-focus).sqrMagnitude;
                if(d<best){best=d;districtSite=i;}
            }
        }
        void DistrictMap(ParisLocalLayer l,float inspector,Color tint){
            var map=R(16,110,inspector-44,H-262);
            int count=0;
            if(liveParisQA)districtTestPin=default;
            // Draw the selection first, then thin out nearby markers on screen.
            for(int n=0;n<l.points.Count&&count<105;n++){
                int i=(districtSite+n)%l.points.Count;
                var point=l.points[i];
                point.y+=CityGrade.Rise(point)+3;
                var p=cam.WorldToScreenPoint(point);
                if(p.z<cam.nearClipPlane)continue;
                float x=p.x/scale,y=H-p.y/scale;
                float size=n==0?32:22;
                Rect r=R(x-size/2,y-size/2,size,size);
                if(!map.Contains(r.min)||!map.Contains(r.max))continue;
                bool skip=false;
                for(int j=0;j<hitCount;j++)if(r.Overlaps(hits[j])){skip=true;break;}
                if(skip)continue;
                count++;BlockInput(r);
                if(liveParisQA&&n>0&&districtTestPin.width==0)districtTestPin=r;
                bool bright=n==0||r.Contains(mouseUI);
                float d=bright?20:10;
                Fill(R(x-d/2-2,y-d/2-2,d+4,d+4),Ink,d);
                Fill(R(x-d/2,y-d/2,d,d),bright?White:tint,d);
                if(bright)Fill(R(x-6,y-6,12,12),tint,6);
                if(n==0)Outline(r,tint,16);
                if(Action(r,"Inspect "+districtTabs[districtTab])){districtSite=i;break;}
            }
        }
        void DistrictCard(float x,float y){
            Color tint=districtTab switch{0=>Rose,1=>Gold,2=>Mint,3=>AirBlue,_=>Gold};
            var l=localView.layers[districtTab];
            if(l!=null)DistrictMap(l,x,tint);
            Card(R(x,y,355,428),12);
            x+=14;
            Txt(R(x,y+8,217,30),"Paris districts",19,White,true);
            if(HudLink(R(x+227,y+7,100,32),"Overview",Mint))RescueOverview();
            for(int i=0;i<districtTabs.Length;i++)
                if(HudTab(R(x+i*66,y+45,63,31),districtTabs[i],i==districtTab,null,13))DistrictSelect(i);
            l=localView.layers[districtTab];
            if(l==null){Txt(R(x,y+96,327,28),"District data unavailable",15,Muted);return;}
            l.Describe(districtSite);
            RescueText(R(x,y+84,327,22),l.source+"   ·   "+l.edition,Muted);
            RescueText(R(x,y+105,327,22),l.status,tint,true);
            RescueText(R(x,y+131,327,24),l.summary,White,true,14);
            Fill(R(x,y+163,327,1),Line);
            RescueText(R(x,y+173,327,25),l.title,White,true,l.title?.Length>37?13:15);
            RescueText(R(x,y+201,327,22),l.line1,Pearl);
            RescueText(R(x,y+223,327,22),l.line2,Pearl);
            RescueText(R(x,y+245,327,22),l.line3,Pearl);
            int sites=l.points.Count;
            if(Button(R(x,y+274,51,30),"Prev"))districtSite=(districtSite+sites-1)%sites;
            Txt(R(x+51,y+274,104,30),$"{districtSite+1} / {sites}",13,Muted,false,1);
            if(Button(R(x+155,y+274,51,30),"Next"))districtSite=(districtSite+1)%sites;
            if(HudLink(R(x+217,y+274,110,30),"Locate",tint))LiveLook(l.points[districtSite],980,0,68);
            Fill(R(x,y+313,327,1),Line);
            Txt(R(x,y+319,204,23),"CITYWIDE POLICY",11,Muted,true);
            Txt(R(x+204,y+319,123,23),Money(l.daily)+" / day",13,Gold,true,2);
            if(HudTab(R(x,y+344,327,33),l.action+(l.policy?"   ·   On":"   ·   Off"),l.policy,l.effect)){
                localView.Toggle(districtTab);cityEdits++;
            }
            RescueText(R(x,y+379,327,22),l.effect,Pearl);
            Txt(R(x,y+400,327,21),$"All policies   ·   {Money(localView.Daily)}/day   ·   {Dollars(wallet.districtSpending)} paid",12,Muted,false,1);
        }
    }
}
