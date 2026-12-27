using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class CitySim
    {
        internal void Roster(int lot,bool jobs,List<Citizen> output)
        {
            output.Clear();
            if((uint)lot>=map.Length)return;
            if(jobs){
                for(int i=0;i<living;i++)if(residents[i].Work==lot)output.Add(residents[i]);
            }else for(int j=0;TryResident(lot,j,out var c);j++)output.Add(c);
        }
    }
    public sealed partial class Mayor
    {
        int rosterLot=-1,rosterPage,rosterRevision=-1,rosterAverage;
        bool rosterJobs,rosterWasJobs;
        readonly List<Citizen> occupants=new List<Citizen>(128);
        void ReadRoster(){
            if(rosterRevision==sim.Revision&&rosterLot==selected&&rosterWasJobs==rosterJobs)return;
            sim.Roster(selected,rosterJobs,occupants);
            rosterRevision=sim.Revision;rosterLot=selected;rosterWasJobs=rosterJobs;
            int sum=0;
            foreach(var c in occupants)sum+=c.Happiness;
            rosterAverage=RoundToInt(sum/(float)Max(1,occupants.Count));
        }

        void ListOccupants(bool jobs){
            rosterJobs=jobs;rosterPage=0;panel=Panel.Occupants;ReadRoster();
        }
        void OccupantPanel(float x,float y){
            ReadRoster();
            Card(R(x,y,351,580));
            Icon(19,x+32,y+31,23,Mint);
            Txt(R(x+53,y+13,231,36),rosterJobs?"People at work":"Residents",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            x+=22;y+=66;
            if(Catalog.Mixed(tiles[selected])){
                if(Button(R(x,y,148,32),"Residents",!rosterJobs))ListOccupants(false);
                if(Button(R(x+158,y,148,32),"Shop staff",rosterJobs))ListOccupants(true);
            }else Txt(R(x,y,303,32),ProjectName(tiles[selected])+"    ·    "+Location(selected),14,Muted,true);
            y+=39;
            int n=occupants.Count;
            int present=0;
            foreach(var current in occupants){
                bool here=rosterJobs?current.Work==selected&&localTime*60>=current.StartMinute&&localTime*60<current.EndMinute:
                    current.Destination(localTime)==selected&&(!current.Trip(localTime,out _,out _,out _)||current.Work==selected);
                if(here)present++;
            }
            Txt(R(x,y,137,30),present+" / "+n+" here now",14,White,true);
            if(n>0)Txt(R(x+105,y,201,30),"Avg. happiness   "+rosterAverage+"%",14,MoodColor(rosterAverage),true,2);
            y+=38;
            const int pageSize=6;
            int pages=Max(1,(n+pageSize-1)/pageSize);
            rosterPage=Clamp(rosterPage,0,pages-1);
            if(n==0)Txt(R(x,y,306,54),"No occupants here yet.",14,Muted,false,1);
            for(int k=0;k<pageSize;k++){
                int index=rosterPage*pageSize+k;
                if(index>=n)break;
                var c=occupants[index];
                Rect r=R(x,y+58*k,306,53);
                Fill(r,r.Contains(mouseUI)?Solid(0x305265):Soft,9);
                Portrait(x+6,r.y+5,43,StreetActor.Look(c));
                Txt(R(x+59,r.y+4,181,23),c.Name,15,White,true);
                Txt(R(x+59,r.y+26,183,23),c.Age+"   ·   "+ActivityAt(c),12,Muted);
                Txt(R(x+238,r.y,57,53),c.Happiness+"%",15,MoodColor(c.Happiness),true,2);
                if(Action(r,"Open profile   /   "+c.Need)){ShowPerson(selected,index,rosterJobs);return;}
            }
            y+=355;
            if(Button(R(x,y,142,39),"Back to building")){panel=Panel.Inspect;return;}
            if(pages>1){
                if(Button(R(x+152,y,42,39),"‹"))rosterPage=(rosterPage+pages-1)%pages;
                Txt(R(x+194,y,70,39),(rosterPage+1)+" / "+pages,13,Muted,true,1);
                if(Button(R(x+264,y,42,39),"›"))rosterPage=(rosterPage+1)%pages;
            }
        }
    }
}
