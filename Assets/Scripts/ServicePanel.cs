using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Kind[] ServiceKinds={Kind.Road,Kind.Power,Kind.Water,Kind.Park,Kind.School,Kind.Clinic};
        static readonly string[] LocalViews={"Road","Power","Water","Park","School","Clinic","Building details","Land value","Traffic","Pollution","Local mood"};
        static readonly Layer[] Coverage={Layer.Traffic,Layer.Power,Layer.Water,Layer.Parks,Layer.Education,Layer.Health,Layer.Zones,Layer.Value,Layer.Traffic,Layer.Pollution,Layer.Natural};
        static readonly string[] FixService={
            "Connect the lot to a nearby street.",
            "Extend the grid or add a power plant.",
            "Connect a water facility to this grid.",
            "Place a park closer to this lot.",
            "Connect a school near this address.",
            "Place a clinic on this street network."
        };
        int detail=-1,sourceLot=-1,serviceRevision=-1;
        Layer priorLayer;
        static bool Covered(Tile t,int n)=>n switch{
            0=>t.connected,1=>t.power,2=>t.water,3=>t.park,4=>t.education,5=>t.health,_=>false
        };
        void ExitDetail()
        {
            if(detail<0)return;
            detail=sourceLot=-1;layer=priorLayer;RefreshMap();
        }

        void LocalView(int index)
        {
            if(detail<0)priorLayer=layer;
            layer=Coverage[index];detail=index;
            serviceRevision=-1;
            ReadSource();
            RefreshMap();
            FrameService();
        }

        void ReadSource()
        {
            if(serviceRevision==sim.Revision)return;
            sourceLot=detail<6?sim.Provider(selected,ServiceKinds[detail]):-1;
            serviceRevision=sim.Revision;
        }

        void FrameService()
        {
            Vector3 here=Footprint.At(selected,tiles[selected]).Center;
            Vector3 there=sourceLot<0?here:Footprint.At(sourceLot,tiles[sourceLot]).Center;
            goal=(here+there)*.5f+Vector3.up*Min(50,Max(5,view.heights[selected]*.58f));
            goalDistance=Clamp(Max(detail==6?112:280,view.heights[selected]*2.6f)+(here-there).magnitude*1.65f,105,13800);
            goalTilt=detail==6?35:66;
        }

        void BackToLot()
        {
            ExitDetail();
            GoToLot(selected,Max(158,view.heights[selected]*3));
        }

        void ServicePins()
        {
            if(detail<0||panel!=Panel.Inspect||Event.current.type!=EventType.Repaint)return;
            void Mark(int id,string label,Color color)
            {
                var at=Footprint.At(id,tiles[id]).Center+Vector3.up*(view.heights[id]+.6f);
                var v=cam.WorldToScreenPoint(at);
                float x=v.x/scale,y=(Screen.height-v.y)/scale;
                if(v.z<=0||x<55||x>W-386||y<130||y>H-88)return;
                int sign=id==selected?1:-1;
                Fill(R(x-1,y+(sign<0?-22:0),2,22),color);
                Fill(R(x-5,y-5,10,10),color,5);
                float cy=y+sign*34;
                Fill(R(x-50,cy-14,100,28),Ink,9);
                Txt(R(x-50,cy-14,100,28),label,13,color,true,1);
            }
            if(sourceLot>=0&&sourceLot!=selected)Mark(sourceLot,LocalViews[detail],Gold);
            Mark(selected,"This lot",Mint);
        }

        void ServiceButtons(float x,float y,Tile t)
        {
            for(int n=0;n<6;n++){
                Rect r=R(x+n%3*104,y+n/3*34,98,28);
                bool ok=Covered(t,n),on=detail==n,over=r.Contains(mouseUI);
                Color tone=on?Ink:ok?Mint:Gold;
                Fill(r,on?Mint:over?Solid(0x365668):ok?Solid(0x214b49):Solid(0x423637),7);
                Txt(R(r.x,r.y,85,28),LocalViews[n],13,tone,true,1);
                Txt(R(r.x+77,r.y-1,16,28),on?"✓":"›",16,tone,true,1);
                if(Action(r,LocalViews[n]+(ok?"   /   Check coverage":"   /   Find out what is missing"))){LocalView(n);return;}
            }
        }

        void LocalSheet(float x,float y)
        {
            ReadSource();
            var t=tiles[selected];
            Card(R(x,y,351,551));
            Icon(detail<6?(int)ServiceKinds[detail]:21,x+32,y+32,24,Mint);
            Txt(R(x+54,y+14,232,36),LocalViews[detail],20,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Back to this lot")){BackToLot();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=74;
            void Pair(string left,string right,Color? tone=null){
                Txt(R(x,y,162,25),left,14,Muted);
                Txt(R(x+135,y,171,25),right,14,tone??White,true,2);y+=30;
            }
            Pair("Selected lot",Location(selected),Mint);
            float start=y;
            if(detail<6){
                bool served=Covered(t,detail);
                bool utility=detail==1||detail==2;
                var kind=ServiceKinds[detail];
                Pair("Coverage",served?"Connected":"No coverage",served?Mint:Gold);
                Pair(detail==0?"Street access":utility?"Nearest supplier":"Facility",sourceLot>=0?Location(sourceLot):served?(utility?"Regional grid":"Area coverage"):"None",Gold);
                if(utility){
                    sim.CapacityAt(selected,kind,out int used,out int supply);
                    Pair("Network load",used.ToString("N0")+" / "+supply.ToString("N0"),used>supply?Gold:Mint);
                    Pair("This lot",(detail==1?Catalog.PowerLoad(t):Catalog.WaterLoad(t)).ToString("N0")+" units");
                }else{
                    Pair("Distance",sourceLot>=0?RoundToInt((Footprint.At(selected,tiles[selected]).Center-Footprint.At(sourceLot,tiles[sourceLot]).Center).magnitude)+" m":"—");
                    if(detail==0)Pair("Street traffic",sourceLot>=0?tiles[sourceLot].traffic+"%":"—");
                    else {
                        Pair("Service radius",sourceLot>=0?Catalog.Reach(tiles[sourceLot],wallet.Outreach)*Size+" m":"—");
                    }
                }
                string info=!served?FixService[detail]:detail==0?"Green streets have lighter traffic.":utility?"Suppliers share the same network.":"Green lots have access to this service.";
                Txt(R(x,y+5,306,30),info,14,served?Muted:Gold);
            }else{
                Pair("Use",t.kind==Kind.Empty?"Unoccupied":Names[(int)t.kind]);
                if(detail==6){
                    if(t.mapped)Pair("Mapped height",RoundToInt(view.heights[selected])+" m");
                    else Pair("Design",Catalog.Choice(t.kind,t.design),Gold);
                    if(Zoned(t.kind)){
                        Pair("Level / potential",t.level+" / "+t.potential,Mint);
                        Pair("Capacity",Catalog.Capacity(t).ToString("N0"));
                        Pair(t.kind==Kind.Homes?"Income":"Market",Catalog.Tier(t.kind,t.income));
                    }else{
                        Pair("Monthly upkeep",Money(Catalog.Upkeep(t)));
                        Pair("Power load",Catalog.PowerLoad(t).ToString("N0"));
                        Pair("Water load",Catalog.WaterLoad(t).ToString("N0"));
                    }
                }else{
                    Pair("Land value",t.value+" / 100",detail==7?Mint:White);
                    Pair("Traffic",(t.kind==Kind.Road?sim.Congestion(selected,localTime*60):t.traffic)+"%",detail==8?Mint:White);
                    Pair("Pollution",t.pollution+"%",detail==9?Mint:White);
                    Pair("Local mood",t.mood+"%",MoodColor(t.mood));
                }
            }
            y=start+169;
            Fill(R(x,y,306,1),Line);y+=15;
            Txt(R(x,y,306,25),"Explore local services",14,White,true);y+=32;
            ServiceButtons(x,y,t);y+=79;
            bool inspect=sourceLot>=0&&sourceLot!=selected;
            if(Button(R(x,y,148,38),"Back to lot")){BackToLot();return;}
            if(Button(R(x+158,y,148,38),inspect?"Visit "+LocalViews[detail].ToLower():"Locate lot",true)){
                if(inspect){
                    int lot=sourceLot;InspectLot(lot);GoToLot(lot,Max(125,view.heights[lot]*3));
                }else GoToLot(selected,Max(119,view.heights[selected]*3));
                return;
            }
            y+=48;
            if(detail<6){
                int build=(int)ServiceKinds[detail];
                if(Button(R(x,y,306,36),detail==0?"Draw a road":"Build   ·   "+Names[build])){
                    GoToLot(selected,235);PickTool(build);
                }
            }else if(detail==6 && CanEdit(selected)){
                if(Button(R(x,y,306,36),t.mapped?"Redevelop lot":"Improve & expand",true))BeginRenovation();
            }else if(Button(R(x,y,306,36),"Open map layers")){Open(Panel.Layers);}
        }
    }
}
