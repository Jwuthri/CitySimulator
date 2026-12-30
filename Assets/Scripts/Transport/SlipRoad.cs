using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // The branch is a straight one-way arm of an existing T. The main road
    // keeps both through lanes. Only the near lane may enter or leave.
    internal static class SlipRoad
    {
        internal const int Cost=460;
        internal static int Branch(int code)=>(code-1)&3;
        internal static int Through(int code)=>(Branch(code)+3)&3;
        internal static ushort Bans(int code){
            int d=Through(code),q=Branch(code);
            int open=TurnRules.Bit(d^2,d)|TurnRules.Bit(d,d^2)|
                (code>4?TurnRules.Bit(d^2,q):TurnRules.Bit(q,d));
            return (ushort)(65535^open);
        }
        internal static ushort Signs(int code)=>(ushort)(code>4?255:Junction.Set(255,Branch(code),RoadSign.Yield));
        internal static byte Shape(Tile[] map,int id){
            ref var hub=ref map[id];
            if(hub.kind!=Kind.Road||hub.roundabout||hub.connections!=0||hub.mapped||hub.land!=Land.Plain||
               hub.busMask!=0||hub.metroStop||hub.Median!=0||hub.furniture!=0||hub.lanes!=0||
               hub.design==Catalog.OneWay||hub.design==Catalog.Pedestrian||Curves.Curved(hub)||Bay.Protected(id))return 0;
            int mask=Streets.Links(map,id%N,id/N);
            if(!Streets.Intersection(mask)||mask==15)return 0;
            int code=0;
            for(int q=0;q<4;q++){
                if((mask&(1<<q))==0)continue;
                int other=Junction.Neighbour(id,q);
                ref var t=ref map[other];
                if(t.mapped||t.land!=Land.Plain||t.Median!=0||Curves.Curved(t)||t.design==Catalog.Pedestrian||
                    t.slip!=0||t.roundabout||t.lanes!=0||t.RoadWidth!=16)return 0;
                if((mask&(1<<(q^2)))!=0){
                    if(t.design==Catalog.OneWay)return 0;
                    continue;
                }
                if(t.design!=Catalog.OneWay)return 0;
                bool entry=Catalog.DirectionAllows(t,hub,q^2),exit=Catalog.DirectionAllows(hub,t,q);
                if(entry==exit)return 0;
                code=1+q+(exit?4:0);
            }
            return (byte)code;
        }
        internal static void Restore(ref Tile t){
            t.junction=t.priorControl;t.priorControl=0;t.slip=0;t.noTurns=0;
        }
    }

    public sealed partial class Mayor
    {
        int previewSlip=-1;
        string SlipQuote(int id,out Tile plan){
            plan=tiles[id];
            if(plan.slip!=0){SlipRoad.Restore(ref plan);return null;}
            byte code=SlipRoad.Shape(tiles,id);
            if(code==0)return "Use a flat T with a one-way branch and two-way main road";
            if(plan.noTurns!=0||plan.protectedLeft!=0||plan.adaptiveSignal||plan.walkEdges!=0||
               plan.RoadWidth!=16||EarthReserved(id)||plan.submergedRoad)return "Clear controls, crossings and overhead works first";
            for(int q=0;q<4;q++){
                int i=EarthField.Next(id,q);
                if(i<0||tiles[i].kind!=Kind.Empty&&tiles[i].kind!=Kind.Road||tiles[i].walkEdges!=0||tiles[i].publicPath)
                    return "Keep the frontage free of doors and paths";
            }
            plan.priorControl=plan.junction;plan.slip=code;
            plan.junction=SlipRoad.Signs(code);plan.noTurns=SlipRoad.Bans(code);
            if(!buses.PreservesLines(new Dictionary<int,Tile>{{id,plan}}))return "This would break an existing bus route";
            return null;
        }
        void ApplySlip(){
            bool restore=tiles[selected].slip!=0;
            string issue=SlipQuote(selected,out var plan);
            if(issue!=null){Notify(issue);return;}
            if(!restore&&wallet.Money<SlipRoad.Cost){Notify("Insufficient funds");return;}
            previewSlip=-1;editTurns=editingLinks=signalEditor=false;
            UpdateJunction(plan,restore?0:SlipRoad.Cost);
        }
        void SlipSheet(float x,float y){
            LotCard(R(x,y,351,517));x+=16;
            string issue=SlipQuote(selected,out var t);
            int code=tiles[selected].slip;
            bool installed=code!=0;
            if(!installed)code=t.slip;
            bool exit=code>4;
            Txt(R(x,y+10,250,36),code==0?"Merge or exit":exit?"One-way exit":"Yield merge",19,White,true);
            if(Sym(R(x+282,y+12,35,34),24,"Close")){previewSlip=-1;Close();return;}
            void Row(int i,string title,string data,Color color){
                float top=y+65+40*i;
                if(i%2==0)Fill(R(x,top,319,39),Soft,6);
                Txt(R(x+9,top,116,39),title,13,Muted);
                Txt(R(x+126,top,181,39),data,14,color,true,2);
            }
            if(code!=0){
                int q=SlipRoad.Branch(code),d=SlipRoad.Through(code);
                DrawConnection(d^2,d,0,0,Mint);DrawConnection(d,d^2,0,0,Mint);
                DrawConnection(exit?d^2:q,exit?q:d,0,0,Gold);
                Row(0,"Branch",armTitles[q]+(exit?" outbound":" inbound"),Gold);
                Row(1,"Right lane",armTitles[exit?d^2:q]+" → "+armTitles[exit?q:d],Mint);
                Row(2,"Control",exit?"Mainline priority":"Yield at entry",White);
                Row(3,"Speed limit",Catalog.RoadSpeed(t.design)+" km/h",White);
                Row(4,"Taper / land","8 m  /  16 × 16 m",White);
                Row(5,"Safety","Striped refuge",White);
                Row(6,"Access lost","16 m  ·  no crossing",Gold);
                int arm=Junction.Neighbour(selected,exit?d^2:q);
                Row(7,"Est. AM / PM",$"{sim.QueueSeconds(arm,480):0} s   /   {sim.QueueSeconds(arm,1020):0} s",White);
                Txt(R(x,y+399,319,48),issue??"Route bikes around this right-hand turn.",13,issue==null?Muted:Rose,true,1);
            }else{
                Txt(R(x,y+90,319,38),"Build a flat T with standard 16 m streets.",14,White,true,1);
                Txt(R(x,y+131,319,38),"Draw a one-way arm toward it to merge,",14,Pearl,false,1);
                Txt(R(x,y+165,319,38),"or away from it to make an exit.",14,Pearl,false,1);
                Txt(R(x,y+219,319,38),"Keep the junction clear of stops and bridges.",13,Muted,false,1);
            }
            if(Button(R(x,y+455,99,40),installed?"Details":"Back")){
                previewSlip=-1;if(installed)junctionFacts=true;return;
            }
            if(issue==null&&PrimaryButton(R(x+106,y+455,213,40),installed?"Restore junction":"Build   ·   $"+SlipRoad.Cost))ApplySlip();
        }
    }

    public static partial class Streets
    {
        static void Taper(Geo g,Tile tile){
            float yaw=g.yaw;
            int q=SlipRoad.Branch(tile.slip);
            bool exit=tile.slip>4;
            g.yaw=q*90;
            g.Box(0,-.015f,0,16,.14f,16,Pavement);
            var road=SurfaceColor(tile.design);
            Flat(g,-8,-Edge,8,Edge,Surface,road);
            Flat(g,-Edge,Edge,Edge,8,Surface,road);
            // A chamfered corner for the right-turn envelope. The opposing
            // side stays outside the curve and carries the painted refuge.
            float s=exit?1:-1;
            Vector3 At(float x,float z)=>new(s*x,Surface,z);
            var a=At(Edge,Edge);var b=At(Edge,8);var c=At(8,Edge);
            if(exit)g.Tri(a,b,c,road);else g.Tri(a,c,b,road);
            Flat(g,-8,-.055f,8,.055f,Paint,Median);
            for(int i=0;i<7;i++){
                float z=3.8f+i*.62f,w=(7-i)*.23f;
                float x=-s*(Edge-w*.5f);
                Flat(g,x-w*.5f,z,x+w*.5f,z+.24f,Paint,Line);
            }
            g.Box(0,.19f,-3.86f,16,.27f,.34f,Curb);
            g.Box(0,.68f,-3.86f,16,.19f,.15f,Metal);
            for(int i=-7;i<=7;i+=2)g.Box(i,.41f,-3.86f,.12f,.6f,.12f,Metal);
            g.Box(-s*3.86f,.18f,5.86f,.34f,.25f,4.28f,Curb);
            if(!exit)for(int i=0;i<4;i++)Flat(g,-3.48f+i*.84f,7.37f,-2.9f+i*.84f,7.62f,Paint,Line);
            for(int i=0;i<2;i++){
                g.yaw=(q+1+i*2)*90;
                Flat(g,1.64f,2.2f,1.9f,5.9f,Paint,Line);
                g.Tri(new Vector3(1.04f,Paint,5.88f),new Vector3(1.77f,Paint,7.2f),new Vector3(2.5f,Paint,5.88f),Line);
            }
            g.yaw=yaw;
        }
    }
}
