using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<KeyValuePair<int,int>> commutePlaces=new();
        readonly List<(string place,string people)> commuteRows=new();
        string commuteTitle,commuteRest,commuteWays;
        int commuteLot=-1,commuteRevision=-1;

        // Such as "1.4 km northeast". Close places share one name.
        string CommutePlace(int zone,int place){
            if(place<0)return "Outside the city";
            if(place==zone)return "This neighborhood";
            int a=sim.ZoneAt(zone).Anchor,b=sim.ZoneAt(place).Anchor;
            var way=new Vector2(b%N-a%N,b/N-a/N);
            int turn=RoundToInt(Atan2(way.x,way.y)*4/PI)&7;
            string side=turn switch{0=>"north",1=>"northeast",2=>"east",3=>"southeast",4=>"south",5=>"southwest",6=>"west",_=>"northwest"};
            return (way.magnitude*Size/1000).ToString("0.0")+" km "+side;
        }

        // Part of the employment and travel time layers. Follows the last lot
        // under the pointer. Returns false until one with homes or jobs is found.
        bool CommuteList(float x,float top){
            // While tomorrow is being worked out the last list stays up.
            if(sim.CommutesReady){
                int lot=hover>=0&&sim.ZoneFor(hover)>=0?hover:commuteLot;
                if(lot!=commuteLot||commuteRevision!=sim.Revision)ListCommutes(lot);
            }
            if(commuteLot<0)return false;
            Txt(R(x+17,top+188,315,26),commuteTitle,15,White,true);
            for(int i=0;i<commuteRows.Count;i++){
                Txt(R(x+17,top+218+24*i,160,24),commuteRows[i].place,14,White);
                Txt(R(x+165,top+218+24*i,167,24),commuteRows[i].people,14,Mint,true,2);
            }
            Txt(R(x+17,top+318,315,24),commuteRest,13,Muted);
            Txt(R(x+17,top+344,315,24),commuteWays,13,Pearl);
            return true;
        }

        void ListCommutes(int lot){
            commuteRevision=sim.Revision;commuteRows.Clear();
            int zone=lot<0?-1:sim.ZoneFor(lot);
            commuteLot=zone<0?-1:lot;
            if(zone<0)return;
            bool homes=tiles[lot].kind==Kind.Homes;
            int all=sim.Commuters(lot,!homes,commutePlaces,out var ways),rest=all;
            commuteTitle=homes?"Where people around here work":"Where workers around here live";
            for(int i=0;i<Min(4,commutePlaces.Count);i++){
                var place=commutePlaces[i];
                int minutes=place.Key<0?0:homes?sim.ZoneMinutes(zone,place.Key):sim.ZoneMinutes(place.Key,zone);
                commuteRows.Add((CommutePlace(zone,place.Key),place.Value.ToString("N0")+(minutes>0?"   ·   "+minutes+" min":"")));
                rest-=place.Value;
            }
            commuteRest=all==0?homes?"Nobody here has a job yet":"Nobody works here yet":
                rest>0?"Elsewhere   ·   "+rest.ToString("N0"):all.ToString("N0")+" workers in all";
            int moving=Max(1,ways.x+ways.y+ways.z);
            commuteWays=ways.Equals(default)?"":$"Car {100*ways.x/moving}%   ·   Transit {100*ways.y/moving}%   ·   Walk or cycle {100*ways.z/moving}%";
        }
    }
}
