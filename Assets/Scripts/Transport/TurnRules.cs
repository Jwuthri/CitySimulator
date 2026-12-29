using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // A zero mask preserves legacy roads. Directions are clockwise from north.
    // Each row is an approach and each bit a prohibited outgoing direction.
    internal static class TurnRules
    {
        internal static int Bit(int approach,int exit)=>1<<(approach*4+exit);
        internal static bool Allowed(Tile t,int heading,int exit)=>(t.noTurns&Bit(heading^2,exit))==0;
        internal static int Heading(int delta)=>delta==N?0:delta==1?1:delta==-N?2:3;
        internal static bool Exit(Tile[] map,int id,int dir)=>Curves.Connected(map,id,dir)&&
            Catalog.DirectionAllows(map[id],map[Junction.Neighbour(id,dir)],dir);

        // Only a path that fails its turn check needs a directed search.
        // A node is an incoming edge. Reaching an intersection from another
        // direction is legal and can offer a different set of onward choices.
        internal static bool Detour(Tile[] map,int a,int b,List<int> path,Dictionary<int,Tile> changes=null,
            int incoming=-1,int arrivals=15){
            Tile Read(int i)=>changes!=null&&changes.TryGetValue(i,out var road)?road:map[i];
            var parent=new Dictionary<int,int>();
            var visit=new Queue<int>();
            for(int d=0;d<4;d++){
                int next=Junction.Neighbour(a,d);
                if(incoming>=0&&((incoming^2)==d||!Allowed(Read(a),incoming,d)))continue;
                if(!Curves.Connected(map,a,d)||Read(next).kind!=Kind.Road||!Catalog.CanDrive(Read(a),Read(next),d))continue;
                int key=next*4+d;parent.Add(key,-1);visit.Enqueue(key);
            }
            while(visit.Count>0){
                int key=visit.Dequeue(),cell=key/4;
                if(cell==b){
                    if((arrivals&(1<<(key%4)))==0)continue;
                    if(path!=null){
                        path.Clear();
                        while(key!=-1){path.Add(key/4);key=parent[key];}
                        path.Add(a);path.Reverse();
                    }
                    return true;
                }
                var t=Read(cell);
                for(int d=0;d<4;d++){
                    if((key%4^2)==d||!Allowed(t,key%4,d)||!Curves.Connected(map,cell,d))continue;
                    int next=Junction.Neighbour(cell,d),to=next*4+d;
                    if(next==a||parent.ContainsKey(to)||Read(next).kind!=Kind.Road||!Catalog.CanDrive(t,Read(next),d))continue;
                    parent.Add(to,key);visit.Enqueue(to);
                }
            }
            return false;
        }
    }
    public sealed partial class Mayor
    {
        bool editTurns;
        static readonly string[] TurnNames={"Left","Straight","Right"};
        void ChangeTurns(ushort mask){
            var road=tiles[selected];
            if(road.kind!=Kind.Road||road.mapped||Bay.Protected(selected)){Notify("Protected road");return;}
            int old=road.noTurns;
            if(mask==old)return;
            road.noTurns=mask;
            var changes=new Dictionary<int,Tile>{{selected,road}};
            int longest=0;
            if(mask!=0){
                var plan=new List<int>();
                for(int q=0;q<4;q++){
                    if((Junction.Approaches(tiles,selected)&(1<<q))==0)continue;
                    int choices=0;
                    for(int d=0;d<4;d++){
                        if(q==d||!TurnRules.Exit(tiles,selected,d))continue;
                        if(TurnRules.Allowed(road,q^2,d)){choices++;continue;}
                        if((old&TurnRules.Bit(q,d))!=0)continue;
                        if(!TurnRules.Detour(tiles,Junction.Neighbour(selected,q),Junction.Neighbour(selected,d),plan,changes)){
                            Notify("No alternate route for that turn");return;
                        }
                        longest=Max(longest,plan.Count-1);
                    }
                    if(choices==0){Notify("Keep one exit per approach");return;}
                }
                if(!buses.PreservesLines(changes)){Notify("This would cut a bus route");return;}
            }
            var edit=new Edit{street=true};
            edit.ids.Add(selected);edit.before.Add(tiles[selected]);tiles[selected]=road;
            Record(edit);ApplyEdit(edit);
            Notify(longest>0?"Turn closed   ·   alternate route "+longest*16+" m":"Turns updated");
        }
        void TurnRow(float x,float y,int q,Tile road){
            for(int k=0;k<3;k++){
                int d=(q+k+1)&3;
                bool exists=TurnRules.Exit(tiles,selected,d);
                int flag=TurnRules.Bit(q,d);
                bool ok=exists&&(road.noTurns&flag)==0;
                var r=R(x+60+k*68,y,65,32);
                Fill(r,!exists?Recess:ok?Mint:Rose,6);
                Txt(r,exists?TurnNames[k]:"–",12,exists?Ink:Muted,true,1);
                if(!exists)continue;
                if(Action(r,(ok?"Block ":"Allow ")+TurnNames[k].ToLowerInvariant()+" turns")){
                    ChangeTurns((ushort)(road.noTurns^flag));return;
                }
            }
        }
    }
}
