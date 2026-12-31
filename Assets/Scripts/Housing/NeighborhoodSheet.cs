using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // The list is on the housing menu. One neighborhood opens from it, from a
        // building there, from its protest pin and from the notice.
        const int PlacesPage=14,PlacePage=15,StageLayer=9;
        static readonly Color32 StageGrey=Solid(0x8fa5b5,193);
        static readonly (string name,Color32 tint)[] stageLegend={("Declining",OwnRose),("Stable",StageGrey),("Up and coming",OwnMint),("Gentrifying",OwnGold),("Affluent",OwnBlue)};
        static Color32 StageColor(NeighborhoodStage s,byte alpha=255){
            var c=s==NeighborhoodStage.New?StageGrey:stageLegend[(int)s-1].tint;c.a=alpha;return c;
        }
        void OpenPlace(int zone)=>Drill(PlacePage,0,zone);

        // ---- The list --------------------------------------------------
        readonly List<(NeighborhoodPoint point,NeighborhoodLife life,Protest march,string name)> places=new();
        (int version,int day) placesKey=(-1,-1);
        void ReadPlaces(){
            if(placesKey==(sim.Homes.Edition,wallet.Day))return;
            placesKey=(sim.Homes.Edition,wallet.Day);places.Clear();
            foreach(var p in sim.NeighborhoodsNow){
                if(p.households==0)continue;
                sim.ProtestIn(p.zone,out var march);
                places.Add((p,sim.LifeOf(p.zone),march,sim.NeighborhoodName(p.zone)));
            }
            places.Sort((a,b)=>a.march.size!=b.march.size?b.march.size.CompareTo(a.march.size):
                a.life.anger!=b.life.anger?b.life.anger.CompareTo(a.life.anger):b.point.people.CompareTo(a.point.people));
        }
        void PlacesSheet(float x,float y){
            ReadPlaces();
            if(places.Count==0){Txt(R(x,y,306,60),"The first figures arrive at the end of the month.",14,Muted);return;}
            int marching=0;foreach(var p in places)if(p.march.Active)marching++;
            Txt(R(x,y,306,22),$"{places.Count:N0} neighborhoods   ·   {marching:N0} with a protest",13,marching>0?Rose:Muted,true);
            const int rows=8;
            for(int i=0;i<rows&&marketRow*rows+i<places.Count;i++){
                var p=places[marketRow*rows+i];
                var r=R(x,y+28+i*51,306,49);ListRow(r);
                Txt(R(x+6,r.y+3,176,22),ParisShort(p.name,22),14,White,true);
                Txt(R(x+182,r.y+3,118,22),CitySim.StageName(p.life.stage),13,StageColor(p.life.stage),true,2);
                Txt(R(x+6,r.y+25,294,20),p.march.Active?$"{p.march.size:N0} march: {CitySim.DemandText(p.march.demand)}":
                    $"{p.point.people:N0} people   ·   {Money(p.point.rent)} rent   ·   {Money(p.point.income)} pay",12,p.march.Active?Rose:Muted);
                if(Action(r)){OpenPlace(p.point.zone);return;}
            }
            Pager(x,y+446,places.Count,rows);
        }

        // ---- One neighborhood ------------------------------------------
        (int zone,int version,int day) placeKey=(-1,-1,-1);
        List<NeighborhoodPoint> placeHistory=new();
        CitySim.AnswerCase placeCase;
        Displacement placeGone;
        void ReadPlace(int zone){
            var key=(zone,sim.Homes.Edition,wallet.Day);
            if(placeKey==key)return;
            placeKey=key;
            placeHistory=sim.NeighborhoodHistory(zone);placeGone=sim.DisplacedFrom(zone,360);
            // Two years of months are enough to see a trend.
            if(placeHistory.Count>25)placeHistory.RemoveRange(0,placeHistory.Count-25);
            placeCase=sim.ProtestIn(zone,out var p)&&p.answer==ProtestAnswer.None?sim.AnswersFor(zone):default;
        }
        void PlaceSheet(float x,float y){
            int zone=marketOwner;
            ReadPlace(zone);
            var life=sim.LifeOf(zone);
            if(placeHistory.Count==0){Txt(R(x,y,306,60),"No homes here yet.",14,Muted);return;}
            var now=placeHistory[placeHistory.Count-1];
            Txt(R(x,y,186,26),ParisShort(sim.NeighborhoodName(zone),21),17,White,true);
            Txt(R(x+176,y,130,26),CitySim.StageName(life.stage),14,StageColor(life.stage),true,2);
            if(R(x+176,y,130,26).Contains(mouseUI))tip=life.since>0?"Since day "+(life.since+1):"Judged once people have settled here for six months";
            // The people on one line, their work and rents on the next.
            var who=CitySim.IdentityText(life.identity);int cut=who.IndexOf(", ");
            Txt(R(x,y+24,306,36),cut<0?who:who[..(cut+1)]+"\n"+who[(cut+2)..],13,Pearl);
            y+=62;
            if(life.was>0&&wallet.Day-life.changed<720){
                Txt(R(x,y,306,19),"Changed on day "+(life.changed+1),12,Gold,true);
                if(R(x,y,306,19).Contains(mouseUI))tip="Before: "+CitySim.IdentityText(life.was);
            }else Txt(R(x,y,306,19),$"{now.people:N0} people   ·   {now.homes:N0} homes   ·   {100*now.owners/Max(1,now.households)}% own",12,Muted);
            y+=22;
            MarketPair(x,y,"Average rent","Average income",Money(now.rent),Money(now.income));
            y+=67;
            PlaceTrend(x,y);y+=95;
            string rise=life.rise==0?"Level":Abs(life.rise)+(life.rise>0?" points faster":" points slower");
            MarketStat(x,y,"Rents against pay, a year",rise,life.rise>4?Rose:life.rise<0?Mint:White);
            MarketStat(x,y+24,"Priced out in a year",$"{placeGone.Total:N0} households",placeGone.Total>0?Rose:White);
            Txt(R(x,y+47,306,20),$"{placeGone.moved:N0} moved elsewhere   ·   {placeGone.evicted:N0} lost the home   ·   {placeGone.left:N0} left the city",12,Muted);
            y+=69;
            if(sim.ProtestIn(zone,out var march))MarchCard(x,y,zone,march);
            else{
                string rule=life.freeze>wallet.Day?$"Rents are frozen until day {life.freeze+1}. No new homes start.":
                    life.support>wallet.Day?$"The city helps with rent until day {life.support+1}.":
                    life.anger>=25?"Tenants are angry about rents.":"No protest here.";
                Txt(R(x,y,306,22),rule,13,life.freeze>wallet.Day||life.support>wallet.Day?Gold:life.anger>=25?Rose:Muted,true);
            }
        }
        // Rent and income on one scale, both 100 at the left edge.
        void PlaceTrend(float x,float y){
            var h=placeHistory;
            Txt(R(x,y,150,19),"Rent",12,Gold,true);Txt(R(x+38,y,150,19),"Income",12,Mint,true);
            if(HudLink(R(x+196,y-3,110,23),"See history  ›",Mint)){OpenHistory(marketOwner);return;}
            var box=R(x,y+21,306,70);Fill(box,Soft,7);
            float Part(int i,bool rent)=>rent?h[i].rent*100f/Max(1,h[0].rent):h[i].income*100f/Max(1,h[0].income);
            float low=98,high=102;
            for(int i=0;i<h.Count;i++)for(int k=0;k<2;k++){low=Min(low,Part(i,k==0));high=Max(high,Part(i,k==0));}
            float step=h.Count>1?282f/(h.Count-1):0;
            for(int k=0;k<2;k++){
                Vector2 prev=default;
                for(int i=0;i<h.Count;i++){
                    var p=new Vector2(x+12+i*step,box.yMax-8-54*InverseLerp(low,high,Part(i,k==0)));
                    if(i>0&&Event.current.type==EventType.Repaint)Segment(prev,p,2,k==0?Gold:Mint);
                    prev=p;
                }
            }
            for(int i=0;i<h.Count;i++)if(R(x+12+i*step-Max(3,step/2),box.y,Max(6,step),box.height).Contains(mouseUI))
                tip=$"Day {h[i].day+1}   ·   Rent {Money(h[i].rent)}   ·   Income {Money(h[i].income)}";
        }
        void MarchCard(float x,float y,int zone,in Protest march){
            Fill(R(x,y,306,march.answer==ProtestAnswer.None?180:78),Soft,10);
            Icon(19,x+20,y+22,20,Rose);
            Txt(R(x+38,y+5,190,21),$"{march.size:N0} people march",15,White,true);
            Txt(R(x+38,y+25,262,20),$"“{CitySim.DemandText(march.demand)}”   ·   since day {march.start+1}",12,Pearl);
            if(march.address!=0&&Button(R(x+232,y+4,68,26),"Locate"))LocateHome(march.address);
            y+=50;
            if(march.answer!=ProtestAnswer.None){
                Txt(R(x+12,y,288,20),CitySim.AnswerText(march.answer)+(march.homes>0?$": {march.homes:N0}":"")+(march.answer==ProtestAnswer.Refuse?". The crowd stays for six months.":". People are going home."),13,Gold,true);
                return;
            }
            var pending=sim.Pending(zone);
            var c=placeCase;
            void Offer(int i,ProtestAnswer answer,string title,string cost,string hint){
                var r=R(x+8+i%2*147,y+i/2*52,143,48);
                bool chosen=pending==answer,closed=answer==ProtestAnswer.Homes&&(c.homes==0||wallet.Money<c.price);
                Fill(r,chosen?Selected:Raised(r,closed),7);
                Txt(R(r.x+9,r.y+4,128,21),title,13,closed?Muted:chosen?Mint:White,true);
                Txt(R(r.x+9,r.y+24,128,19),cost,11,Muted);
                if(!Action(r,hint)||closed)return;
                string problem=sim.Answer(zone,chosen?ProtestAnswer.None:answer);
                if(problem!=null)Notify(problem);
            }
            Offer(0,ProtestAnswer.Freeze,"Freeze rents","Landlords pay, 1 year","No rent here rises for a year, and nobody starts new homes");
            Offer(1,ProtestAnswer.Homes,"Buy homes",c.homes==0?"None for sale":$"{c.homes:N0} homes, {Millions(c.price)}","The tenants closest to losing their home stay for good, at a social rent");
            Offer(2,ProtestAnswer.Support,"Help with rent",$"{Money(c.help)} / mo, 1 year",$"{c.helped:N0} of {c.tenants:N0} tenants get help and nobody is evicted. Landlords can ask for the full rent");
            Offer(3,ProtestAnswer.Refuse,"Refuse","Costs approval","The crowd grows by half and stays for six months. Then nobody marches for a year");
            Txt(R(x+12,y+106,288,20),pending!=ProtestAnswer.None?"Takes effect tomorrow. Click again to undo.":"Without an answer it follows the rents.",12,pending!=ProtestAnswer.None?Gold:Muted);
        }
        Color Raised(Rect r,bool closed)=>!closed&&r.Contains(mouseUI)?Line:DeepHarbor;

        // ---- On the street ---------------------------------------------
        void ProtestNotice(){
            foreach(var p in wallet.Protests??Array.Empty<Protest>())if(p.Active&&p.start==wallet.Day){
                Notify($"{p.size:N0} march in {sim.NeighborhoodName(p.zone)}   ·   Housing / Neighborhoods");return;
            }
        }
        void ProtestPins(){
            var all=wallet.Protests;
            if(all==null||all.Length==0||Event.current.type!=EventType.Repaint&&Event.current.type!=EventType.MouseDown||
                panel!=Panel.None||tool!=0||dockMenu>=0||typing||query!=null||tourPlan!=null)return;
            foreach(var p in all){
                if(!p.Active||p.address==0)continue;
                var v=cam.WorldToScreenPoint(sim.Homes.Door(p.address)+Vector3.up*(p.address<0?view.heights[(int)(-1-p.address)]+4:12));
                float x=v.x/scale,y=H-v.y/scale-22;
                if(v.z<=0||x<24||x>W-90||y<112||y>H-145)continue;
                var r=R(x-16,y-16,84,32);
                BlockInput(r);
                if(Action(r,$"{sim.NeighborhoodName(p.zone)}: “{CitySim.DemandText(p.demand)}”")){OpenPlace(p.zone);return;}
                Icon(37,x,y+17,15,Ink);Fill(r,Ink,16);
                Outline(r,r.Contains(mouseUI)?White:Rose,16);
                Icon(19,x+2,y,20,Rose);
                Txt(R(x+16,y-15,48,30),p.size>9999?p.size/1000+"k":p.size.ToString("N0"),13,White,true,1);
            }
        }

        // ---- Screens for review ----------------------------------------
        // Run it with ./Tools/mac.sh neighborhoods.
        IEnumerator NeighborhoodFlight(Func<string,IEnumerator> photo){
            void Expect(bool ok,string what){if(!ok)Debug.LogError("Neighborhoods failed "+what);}
            HousingBook.Proof=true;cycle=false;clock=localTime=11.2f;
            IEnumerator Live(int days){
                for(int d=0;d<days;d++){
                    try{sim.Step();}catch(Exception e){Debug.LogException(e);Application.Quit(1);yield break;}
                    if(d%5==4)yield return null;
                }
                view.Changed();RefreshMap();
            }
            yield return Live(Max(1,211-wallet.Day%30));
            Close();SetSpeed(0);noticeEnd=0;
            Open(Panel.Housing);ShowMarket(0);
            yield return Press(W-373+22+152,131);yield return photo("NeighborhoodMenu");
            yield return Press(W-373+22+150,174+MenuRow(PlacesPage)*PageRow+23);
            Expect(MarketPage==PlacesPage,"open the list from the menu");
            yield return null;yield return photo("NeighborhoodList");
            yield return Press(W-351+100,174+28+24);
            Expect(MarketPage==PlacePage,"open the first neighborhood");
            int zone=marketOwner;
            yield return photo("NeighborhoodCard");
            // Protests need a year of dear rents. Stage one for the pictures.
            long place=0;
            foreach(long key in sim.Homes.Addresses(0))if(sim.Homes.MarketZone(key)==zone&&sim.Homes.QuoteAt(key).Households>0){place=key;break;}
            void Stage(){
                wallet.Protests=new[]{new Protest{zone=zone,start=wallet.Day,size=1240,peak=1240,address=place}};placeKey=(-1,-1,-1);placesKey=(-1,-1);
            }
            Stage();
            yield return photo("NeighborhoodProtest");
            float top=174+62+22+67+95+69+50;
            yield return Press(W-351+8+70,top+24);
            Expect(sim.Pending(zone)==ProtestAnswer.Freeze,"choose a rent freeze");
            yield return photo("NeighborhoodAnswer");
            yield return Live(1);
            Expect(sim.LifeOf(zone).freeze>wallet.Day,"the freeze starts");
            noticeEnd=0;yield return photo("NeighborhoodFrozen");
            Stage();Close();LocateHome(place);
            for(int n=0;n<60;n++)yield return null;
            noticeEnd=0;yield return photo("NeighborhoodPin");
            if(place<0){
                ShowProperty((int)(-1-place));yield return photo("NeighborhoodProperty");
                yield return Press(W-351+240,174+39);
                Expect(MarketPage==PlacePage&&marketOwner==zone,"open the neighborhood from a building");
            }
            ShowMarket(MapsPage);housingLayer=StageLayer;
            goal=focus=new Vector3(goal.x,0,goal.z);goalDistance=distance=620;goalTilt=tilt=58;PlaceCamera();RefreshMap();
            yield return photo("NeighborhoodMap");
            EndHousingLayer();Close();
            Debug.Log("Neighborhoods finished");
        }
    }
}
