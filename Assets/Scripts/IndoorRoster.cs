using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        int neighborPick,neighborPage;
        bool neighborList;

        bool SwitchNeighbor(Citizen c,int member,bool follow)
        {
            if(ParisIndoor)return SwitchParisGuest(member,follow);
            if(!sim.TryResident(c.Home,member,out var live)||c.Id!=live.Id||
               BetweenStops(live)||live.Destination(localTime)!=tourPlan.Lot){
                Notify("This visitor has left");return false;
            }
            int lot=tourPlan.Lot;
            bool home=lot==live.Home&&!(live.Work==lot&&live.Working((int)(localTime*60)));
            StopTour();ShowPerson(live.Home,member);neighborList=false;
            if(follow&&BeginTour(live,lot,home,IndoorVisit.Browse)){
                // Take over in the person's assigned room. Replay still
                // traces their approach from the main street entrance.
                SampleTour(1);tourRunning=false;
            }
            return true;
        }

        int PickNeighbor(Vector2 point)
        {
            int result=-1;
            float best=21*21;
            for(int i=0;i<neighborCount;i++){
                if(!floorStudio.NeighborScreen(i,out var pos))continue;
                float dx=pos.x*W-point.x,dy=(1-pos.y)*H-point.y;
                float distance=dx*dx+dy*dy*.48f;
                if(distance>=best)continue;
                best=distance;result=i;
            }
            return result;
        }

        int NeighborIndex(int id)
        {
            if(id>0)for(int i=0;i<neighborCount;i++)if(neighbors[i].Person.Id==id)return i;
            return -1;
        }

        bool NeighborSheet()
        {
            if(wingPose.Concourse||neighborFloor<0||floorStudio==null)return false;
            const int perPage=5;
            // Show the complete roster even when individual rooms have
            // fewer safe standing places than their scheduled occupancy.
            int people=floorGuests.Count;
            int pages=Max(1,(people+perPage-1)/perPage);
            neighborPage=Clamp(neighborPage,0,pages-1);
            int start=neighborPage*perPage,rows=Min(perPage,people-start);
            int active=-1;
            if(neighborPick>0){
                for(int i=0;i<people;i++)if(floorGuests[i].Id==neighborPick){active=i;break;}
                if(active<0)neighborPick=0;
            }
            bool profile=active>=0;
            float x=22,wide=316;
            float height=profile?271:neighborList&&people>0?105+rows*55+(pages>1?42:0):87;
            float y=H-23-height;
            var card=R(x,y,wide,height);
            Card(card);
            bool inside=card.Contains(mouseUI);
            int near=!inside&&mouseUI.y>94&&mouseUI.y<H&&mouseUI.x<W-375?PickNeighbor(mouseUI):-1;
            neighborHighlight=neighborPick;
            if(near>=0){
                var person=neighbors[near].Person;
                neighborHighlight=person.Id;
                if(Action(R(mouseUI.x-2,mouseUI.y-2,4,4),GuestName(person)+(ParisIndoor?"":"   ·   "+person.Happiness+"% happy"))){
                    neighborPick=person.Id;return true;
                }
            }
            if(profile&&GuestAt(floorGuests[active].Index,out var resident,out int slot)){
                int room=floorGuests[active].Room;
                Portrait(x+16,y+16,48,StreetActor.Look(resident));
                Txt(R(x+77,y+13,191,27),GuestName(resident),16,White,true);
                Txt(R(x+77,y+40,205,23),resident.Age+"   ·   "+resident.Occupation,13,Muted);
                if(Sym(R(x+270,y+12,32,32),24,"Close visitor")){neighborPick=0;return true;}
                Fill(R(x+18,y+76,280,1),Line);
                int viewer=NeighborIndex(resident.Id);
                int other=viewer<0?-1:NeighborIndex(neighbors[viewer].Partner);
                string activity=other<0?ParisIndoor?(parisRoom==resident.Home?"Home":sim.Region.people[slot].Destination):ActivityAt(resident):neighbors[viewer].Speaking?"Speaking":"Listening";
                Txt(R(x+18,y+85,280,24),tourPlan.Label(neighborFloor,room)+"   ·   "+activity,14,Mint,true);
                Txt(R(x+18,y+113,184,22),ParisIndoor?"Health":"Happiness",14,Muted);
                Txt(R(x+188,y+113,110,22),(ParisIndoor?resident.Health:resident.Happiness)+"%",15,ParisIndoor?Mint:MoodColor(resident.Happiness),true,2);
                if(ParisIndoor){
                    Txt(R(x+18,y+140,280,22),ParisShort(sim.Region.hubs[sim.Region.places[resident.Home].hub].name,31),14,White,true);
                }else if(other>=0){
                    var tie=sim.Relation(resident.Id,neighbors[other].Person.Id);
                    Txt(R(x+18,y+140,110,22),"Relationship",14,Muted);
                    Txt(R(x+125,y+140,173,22),tie.Other>0?tie.Label+"  ·  "+tie.Score:"First meeting",14,tie.Partner?Gold:Mint,true,2);
                }else{
                    Txt(R(x+18,y+140,110,22),"Current need",14,Muted);
                    Txt(R(x+114,y+140,184,22),resident.Need,14,White,true,2);
                }
                if(other>=0){
                    var partner=neighbors[other].Person;
                    if(Button(R(x+17,y+171,282,34),"Chatting with "+GuestName(partner)+"   ›")){
                        neighborPick=neighborHighlight=partner.Id;
                        return true;
                    }
                }else{
                    Txt(R(x+18,y+177,280,23),viewer<0?"On the floor roster":"No conversation right now",13,Muted);
                }
                y+=43;
                if(Button(R(x+17,y+174,136,38),ParisIndoor?"Map":"Profile"))return SwitchNeighbor(resident,slot,false);
                if(Button(R(x+163,y+174,136,38),"Follow",true))return SwitchNeighbor(resident,slot,true);
                return false;
            }
            string heading=tourHasPerson?"Others here":"On this floor";
            Txt(R(x+18,y+13,181,28),heading+"   "+people,17,White,true);
            Txt(R(x+18,y+44,288,26),people==0?"No other occupants here right now":
                conversationCount>0?$"{neighborCount} in 3D   ·   {conversationCount} live chat"+(conversationCount==1?"":"s")+"   ·   Click to meet":
                $"{neighborCount} in 3D   ·   Click a person to inspect",13,Muted);
            if(people>0&&Button(R(x+206,y+13,94,31),neighborList?"Hide list":"People",neighborList)){
                neighborList=!neighborList;return true;
            }
            if(!neighborList||people==0)return false;
            y+=80;
            for(int i=0;i<rows;i++,y+=55){
                var e=floorGuests[start+i];
                if(!GuestAt(e.Index,out var guest,out _))continue;
                var row=R(x+13,y,290,50);
                bool over=row.Contains(mouseUI);
                if(over)neighborHighlight=guest.Id;
                Fill(row,over?Solid(0x355467):Soft,9);
                Portrait(x+20,y+5,40,StreetActor.Look(guest));
                Txt(R(x+71,y+4,168,22),GuestName(guest),14,White,true);
                int visitor=NeighborIndex(e.Id);
                bool chatting=visitor>=0&&neighbors[visitor].Partner>0;
                Txt(R(x+71,y+26,208,18),tourPlan.Label(neighborFloor,e.Room)+(chatting?"  ·  Chatting":""),12,chatting?Mint:Muted);
                Txt(R(x+237,y+12,54,26),(ParisIndoor?guest.Health:guest.Happiness)+"%",14,ParisIndoor?Mint:MoodColor(guest.Happiness),true,2);
                if(Action(row)){neighborPick=guest.Id;return true;}
            }
            if(pages>1){
                if(neighborPage>0&&Button(R(x+15,y+5,66,30),"Prev"))neighborPage--;
                if(neighborPage+1<pages&&Button(R(x+234,y+5,66,30),"Next"))neighborPage++;
                Txt(R(x+89,y+5,138,30),$"{neighborPage+1} / {pages}",14,White,true,1);
            }
            return false;
        }
    }
}
