using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class HarborView
    {
        internal readonly List<int> spans=new();
    }
    public sealed partial class Mayor
    {
        RaisedSpan spanDraft;
        void ResetSpan(){
            int root=tiles[selected].spanRoot-1;
            var mask=Streets.Links(tiles,selected%N,selected/N);
            spanDraft=(uint)root<Count?tiles[root].raised:new RaisedSpan{axis=(byte)(mask==5?1:0),radius=6,height=13,start=2,end=2};
        }
        bool Portal(int id,int outDir){
            if((uint)id>=Count)return false;
            var t=tiles[id];
            return t.kind==Kind.Road&&t.design==0&&t.lanes==0&&t.corridor==0&&t.land==Land.Plain&&!t.mapped&&
                !t.submergedRoad&&!Curves.Curved(t)&&t.noTurns==0&&!t.roundabout&&t.slip==0&&t.build==0&&
                Streets.Links(tiles,id%N,id/N)==(1<<outDir);
        }
        string SpanIssue(int root,RaisedSpan p,out int conflict){
            conflict=0;
            if(!p.Fits(root))return "Keep both approaches inside the map";
            if(p.Grade>10.001f)return "Approach exceeds 10%   ·   Extend the run";
            if(p.Clearance<5.1f)return p.tunnel?"Deepen the tunnel for 5.1 m clearance":"Raise the deck for 5.1 m vehicle clearance";
            int lower=Streets.Links(tiles,root%N,root/N);
            if(lower!=(p.axis==0?10:5)||Curves.Curved(tiles[root])||tiles[root].RoadWidth>16)
                return "Pick a straight surface street to cross";
            for(int i=-p.radius;i<=p.radius;i++){
                int at=root+i*p.Step;conflict=i;
                var t=tiles[at];
                if(t.mapped||Bay.Protected(at)||t.district.historic||t.retainShell||
                    RealRegion.Active&&RealRegion.Current.owners[at]>=0)return "Protected site   ·   "+Location(at);
                if(t.spanRoot>0||t.loadingMate>0)return "Clear another reservation first";
                if(t.publicPath||t.walkEdges!=0||t.furniture!=0||ParcelBook.For(tiles).Occupied(at))return "Keep paths, titles and furniture clear";
                if(t.metroMask!=0||t.metroStop||rail.BlocksCurb(at)||metro.Overhead(at)||rail.Overhead(at))return "Rail clearance conflict";
                if(t.busMask!=0)return "Move the stop outside the approaches";
                if(t.land!=Land.Plain||t.submergedRoad||earth.pools.ContainsKey(at)||earth.grades.ContainsKey(at)||
                   Abs(earth.Bed(at))>.05f)return "Requires dry level ground";
                if(i==0)continue;
                if(Abs(i)==p.radius){
                    if(!Portal(at,p.axis+(i<0?2:0)))return "End a straight two-way street at "+Location(at);
                }else if(t.kind!=Kind.Empty||Curves.Reserved(tiles,at))return "Approach occupied   ·   "+Location(at);
            }
            int a=root-p.radius*p.Step,b=root+p.radius*p.Step;
            if(sim.VehicleGroup(a)==0||sim.VehicleGroup(a)!=sim.VehicleGroup(b)||sim.StreetGrid(a)!=sim.StreetGrid(b))
                return "Connect the two ends with a surface detour";
            return null;
        }
        // Build the four approaches as normal roads in one undoable edit.
        // Leave a straight portal on each side of the grade separation.
        int rampSpacing=3,rampSide;
        string RampPlan(int root,RaisedSpan p,List<int> plan){
            plan.Clear();
            if(!p.Fits(root)||!tiles[root].raised.Active)return "Build the crossing first";
            int sideStep=p.axis==0?1:N,run=p.radius+1;
            for(int side=-1;side<=1;side+=2){
                if(rampSide!=0&&rampSide!=side)continue;
                int width=side*rampSpacing;
                for(int end=-1;end<=1;end+=2){
                    for(int j=0;j<=run+rampSpacing;j++){
                        int along=Min(run,j),across=j<=run?width:width-side*(j-run);
                        int id=root+end*along*p.Step+across*sideStep;
                        if((uint)id>=Count||Journey.Blocks(root,id,N)!=along+Abs(across))return "Approach outside city";
                        ref var t=ref tiles[id];
                        bool join=j==0||j==run+rampSpacing;
                        if(t.mapped||t.spanRoot!=0||t.land!=Land.Plain||t.submergedRoad||Bay.Protected(id)||
                            t.district.historic||t.retainShell||t.publicPath||t.walkEdges!=0||t.furniture!=0||
                            t.loadingMate!=0||t.metroMask!=0||t.metroStop||t.busMask!=0||rail.BlocksCurb(id)||
                            metro.Overhead(id)||rail.Overhead(id)||earth.pools.ContainsKey(id)||earth.grades.ContainsKey(id)||
                            Abs(earth.Bed(id))>.05f||Curves.Reserved(tiles,id)||ParcelBook.For(tiles).Occupied(id)||
                            RealRegion.Active&&RealRegion.Current.owners[id]>=0)return "Protected approach at "+Location(id);
                        if(join){
                            if(t.kind!=Kind.Road||t.design!=0||t.noTurns!=0||t.build>0||t.roundabout||t.slip!=0||Curves.Curved(t))
                                return "Need a two-way street at "+Location(id);
                        }else{
                            if(t.kind!=Kind.Empty||t.lotParent!=0)return "Clear approach at "+Location(id);
                            plan.Add(id);
                        }
                    }
                }
            }
            return null;
        }
        readonly List<int> rampLots=new();
        bool BuildRamps(int root,RaisedSpan p){
            string issue=RampPlan(root,p,rampLots);
            int cost=rampLots.Count*CitySim.Price(Kind.Road);
            if(issue!=null||wallet.Money<cost){Notify(issue??"Insufficient funds");return false;}
            var edit=new Edit{price=cost,street=true};
            foreach(int id in rampLots){
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                tiles[id].kind=Kind.Road;tiles[id].level=1;
            }
            wallet.Money-=cost;Record(edit);ApplyEdit(edit);streetTask=-1;
            Notify("Interchange open   ·   Surface approaches can be edited separately");
            return true;
        }
        void CommitSpan(int root,RaisedSpan p,bool remove){
            if(remove)p=tiles[root].raised;
            if(!p.Fits(root))return;
            if(!remove){
                string issue=SpanIssue(root,p,out _);
                if(issue!=null||wallet.Money<p.Cost){Notify(issue??"Insufficient funds");return;}
            }
            var edit=new Edit{price=remove?0:p.Cost,street=true};
            for(int j=-p.radius;j<=p.radius;j++){
                int at=root+j*p.Step;
                if(remove&&tiles[at].spanRoot!=root+1)continue;
                edit.ids.Add(at);edit.before.Add(tiles[at]);
                tiles[at].spanRoot=remove?0:root+1;
            }
            tiles[root].raised=remove?default:p;
            wallet.Money-=edit.price;Record(edit);ApplyEdit(edit);streetTask=-1;
            Notify(remove?"Deck removed   ·   Surface street retained":"Raised shortcut open   ·   No junction below");
        }
        // Surface paths keep their original route IDs. A connector is a single
        // directed edge between portals, never an address on the lower street.
        bool SpanLeg(List<Vector3> path,int a,int b,int groundSteps){
            foreach(int root in view.spans){
                var p=tiles[root].raised;
                if(!p.Fits(root)||2*p.radius>=groundSteps)continue;
                int west=root-p.Step*p.radius,east=root+p.Step*p.radius;
                if(!Portal(west,p.axis+2)||!Portal(east,p.axis)||sim.VehicleGroup(west)==0||
                    sim.VehicleGroup(west)!=sim.VehicleGroup(east))continue;
                for(int sign=-1;sign<=1;sign+=2){
                    int enter=sign==1?west:east,exit=sign==1?east:west;
                    if(Journey.Blocks(a,enter,N)+Journey.Blocks(exit,b,N)+2*p.radius>=groundSteps)continue;
                    var first=DailyRoads(a,enter);
                    if(first==null||first.Count==0)continue;
                    var before=first.ToArray();
                    var last=DailyRoads(exit,b);
                    if(last==null||last.Count==0||before.Length+last.Count+2*p.radius-2>=groundSteps)continue;
                    if(a!=enter)RoadLeg(path,a,enter,true,false,before);
                    for(int i=-p.radius*2;i<=p.radius*2;i++)AddRoutePoint(path,p.Position(root,i*.5f*sign,sign));
                    if(b!=exit)RoadLeg(path,exit,b,true,false,last.ToArray());
                    return true;
                }
            }
            return false;
        }
        partial void CivilSheet(float x,float y){
            if(streetTask==2){TerraceSheet(x,y);return;}
            int root=tiles[selected].spanRoot-1;
            bool installed=(uint)root<Count&&tiles[root].raised.Active;
            if(!installed)root=selected;
            var p=installed?tiles[root].raised:spanDraft;
            int conflict=0;
            string issue=installed?null:SpanIssue(root,p,out conflict);
            Txt(R(x,y,250,31),p.tunnel?"Road tunnel":"Raised shortcut",18,White,true);
            if(!installed&&Button(R(x+260,y,170,31),p.tunnel?"Use raised deck":"Use tunnel")){
                spanDraft.tunnel=!p.tunnel;return;
            }
            Txt(R(x,y+33,435,27),issue??(p.tunnel?"Covered portals   ·   Surface road stays open":"Cars and trucks above   ·   No turn or utility join below"),14,issue!=null?Gold:Mint);
            Vector2 Profile(float u)=>new Vector2(x+216+197*u/Max(1,(int)p.radius),y+(p.tunnel?68:143)-p.Elevation(u)*7.7f);
            Fill(R(x+3,y+(p.tunnel?66:141),426,2),Muted);
            Fill(R(x+202,y+(p.tunnel?69:124),28,16),Soft,3);
            for(int j=-p.radius;j<p.radius;j++)DesignLine(Profile(j),Profile(j+1),4,Mint);
            if(issue!=null&&p.radius>0){
                var at=Profile(conflict);Fill(R(at.x-5,at.y-5,10,10),Gold,5);
            }
            Txt(R(x,y+151,431,24),$"{p.radius*32} m    ·    {p.Grade:0.0}% max    ·    {p.Clearance:0.0} m clear    ·    {p.Upkeep}/mo",14,Pearl,true,1);
            if(!installed){
                int Stepper(int j,string label,int value,int low,int high){
                    float a=x+219*(j%2),b=y+181+(j/2)*34;
                    Txt(R(a,b,143,30),label,13,Pearl);
                    if(Button(R(a+142,b,31,30),"−"))value--;
                    if(Button(R(a+175,b,31,30),"+"))value++;
                    return Clamp(value,low,high);
                }
                spanDraft.radius=(byte)Stepper(0,"Half run   "+p.radius+" lots",p.radius,5,9);
                spanDraft.height=(byte)Stepper(1,(p.tunnel?"Depth":"Deck")+$"   {p.height*.5f:0.0} m",p.height,10,20);
                spanDraft.start=(byte)Stepper(2,$"Start   {p.start*.5f:0.0} m",p.start,0,4);
                spanDraft.end=(byte)Stepper(3,$"End   {p.end*.5f:0.0} m",p.end,0,4);
            }else{
                Txt(R(x,y+181,210,30),"Interchange   /   "+rampSpacing+" lots",14,Pearl);
                if(Button(R(x+202,y+181,34,29),"−"))rampSpacing=Max(2,rampSpacing-1);
                if(Button(R(x+241,y+181,34,29),"+"))rampSpacing=Min(5,rampSpacing+1);
                for(int side=-1;side<=1;side++){
                    string label=side==0?"Both sides":p.axis==0?(side<0?"West":"East"):(side<0?"South":"North");
                    if(LotTab(R(x+146*(side+1),y+216,141,30),label,rampSide==side))rampSide=side;
                }
                string blocked=RampPlan(root,p,rampLots);
                if(blocked!=null)Txt(R(x,y+284,435,29),blocked,14,Gold);
                else if(Button(R(x,y+282,435,33),$"Connect {rampLots.Count} road lots   ·   ${rampLots.Count*CitySim.Price(Kind.Road)}"))BuildRamps(root,p);
            }
            Txt(R(x,y+254,438,26),p.tunnel?$"Bore ${p.DeckCost}   ·   Lining ${p.PierCost}   ·   Portals ${p.Walls}":$"Deck ${p.DeckCost}   ·   Piers ${p.PierCost}   ·   Retaining ${p.Walls}",14,Pearl);
            int found=0;
            if(!installed)for(int delta=1;delta<6&&found<2;delta++)for(int side=-1;side<=1&&found<2;side+=2){
                int other=selected+side*delta*(p.axis==0?1:N);
                if((uint)other>=Count||tiles[other].kind!=Kind.Road||Journey.Blocks(selected,other,N)!=delta||SpanIssue(other,p,out _)!=null)continue;
                if(LotTab(R(x+218*found,y+283,212,31),"Try "+Location(other),false)){OpenStreetTask(other,1);spanDraft=p;return;}
                found++;
            }
            if(!installed&&found==0)Txt(R(x,y+283,431,26),"No matching span nearby. End roads at both abutments.",13,Muted);
            if(installed||issue==null){
                if(PrimaryButton(R(x,y+329,435,35),installed?(p.tunnel?"Remove tunnel":"Remove upper deck"):"Build shortcut   $"+p.Cost))CommitSpan(root,p,installed);
            }else if(Button(R(x,y+329,435,35),"Locate conflict")){
                int at=root+conflict*p.Step;if((uint)at<Count)GoToLot(at,156);
            }
        }
        partial void TerraceSheet(float x,float y);
    }
}
