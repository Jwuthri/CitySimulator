using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool BetweenStops(in Citizen c)=>c.Trip(localTime,out _,out _,out _)||c.OutingTrip(localTime,out _,out _,out _);
        bool LeisureVisit(in Citizen c){
            var o=c.CurrentOuting(localTime);
            return o.Valid&&!o.Shopping&&!c.OnDutyTrip(o);
        }
        int lifeProfile,familyProfile;
        readonly SocialTie[] lifeTies=new SocialTie[4];
        int outingCursor;

        // The shortcut looks up an existing, reachable plan before making a
        // time jump. Failed path searches never consume part of the day.
        void InspectDuty(int index){
            if(!sim.TryScheduled(index,out var resident,out int slot)||!resident.Duty.Valid)return;
            ShowPerson(resident.Home,slot);
            lifeProfile=resident.Id;familyProfile=0;
        }
        void FindDayOut()
        {
            int n=sim.Stats.Population;
            if(n<=0){Notify("No residents yet");return;}
            int fallback=-1,attempts=0;
            float now=localTime*60;
            for(int i=0;i<n;i++){
                int k=(outingCursor+i)%n;
                if(!sim.TryScheduled(k,out var c,out int slot))continue;
                bool shop=c.Shopping.Valid&&c.Shopping.Return>now;
                bool park=c.LeisureTrip.Valid&&c.LeisureTrip.Return>now;
                if(!shop&&!park)continue;
                if(fallback<0)fallback=k;
                if(!shop||!park||c.Shopping.Depart<now||c.LeisureTrip.Depart<now)continue;
                if(++attempts>24)break;
                if(!CanWalkOut(c,c.Shopping,false)||!CanWalkOut(c,c.LeisureTrip,false))continue;
                fallback=k;break;
            }
            if(fallback<0||!sim.TryScheduled(fallback,out var guest,out int member)){
                Notify("No more outings today. Try again tomorrow.");return;
            }
            outingCursor=fallback+1;
            ShowPerson(guest.Home,member);lifeProfile=guest.Id;
        }

        bool CanWalkOut(Citizen c,Outing o,bool back){
            float sample=(back?o.End:o.Depart)+o.Walk*.5f;
            return traffic.AtTime(c,sample/60f,FastRouteRevision,out var a)&&a.Outing;
        }

        bool JoinOuting(Citizen c,Outing o)
        {
            if(!o.Valid||localTime*60>=o.Return)return false;
            bool back=localTime*60>=o.Start;
            float next=Max(localTime,((back?o.End:o.Depart)+.015f)/60f);
            if(!traffic.AtTime(c,next,FastRouteRevision,out var actor)||(!actor.Outing&&!c.OnDutyTrip(o))){
                Notify("No clear route to this stop");return false;
            }
            StopTour();roomRequested=false;fastDays=false;localTime=next;
            Meet(actor);FollowStreet();SetSpeed(1);
            focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
            return true;
        }

        void DayPlan(float x,float y,Citizen c,Outing o,bool shop)
        {
            float minute=localTime*60f;
            bool compact=c.Duty.Valid,duty=c.OnDutyTrip(o);
            float height=compact?46:65,top=compact?1:7,baseY=compact?22:33,button=compact?4:13;
            bool finished=o.Valid&&minute>=o.Return;
            bool there=o.Valid&&minute>=o.Start&&minute<o.End;
            bool active=o.Valid&&!finished&&minute>=o.Depart;
            Fill(R(x,y,307,height),active?Solid(0x204848):Soft,10);
            bool bike=duty&&c.BikeEscort;
            string label=duty?(c.SiteDuty?"Site shift":c.CarEscort?(o.Start==c.Pickup.Start?"Pickup":"Drop-off"):bike?"School ride":"School walk"):shop?"Shopping":c.Viewing?"Home viewing":"Leisure";
            Txt(R(x+12,y+top,182,23),label+(active?there?"   ·   Visiting":c.SchoolDrive(o)?"   ·   Driving":bike?"   ·   Cycling":"   ·   Walking":finished?"   ·   Done":""),14,active?Mint:White,true);
            if(!o.Valid){
                Txt(R(x+12,y+baseY,273,21),"No "+(shop?"shopping trip":"park visit")+" scheduled today",13,Muted);
                return;
            }
            string address=duty?(c.SiteDuty?"Worksite":"School"):!shop&&c.Viewing?"Home for sale":tiles[o.Lot].kind==Kind.Homes?"Mixed use":shop?"Shop":"Park";
            Txt(R(x+12,y+baseY,196,22),ClockText(o.Depart)+" – "+ClockText(o.Return)+"   ·   "+address,12,Muted);
            if(Action(R(x,y,184,height),"Locate "+address+"   ·   "+o.Walk+" min each way")){
                GoToLot(o.Lot,94);return;
            }
            if(finished){
                if(Button(R(x+195,y+button,100,39),"Locate"))GoToLot(o.Lot,94);
            }else if(Button(R(x+195,y+button,100,39),there?(bike||c.SchoolDrive(o)?"Ride back":"Walk back"):active?(bike||c.SchoolDrive(o)?"Join ride":"Join walk"):"Follow",!active||!there)){
                JoinOuting(c,o);
            }
            if(R(x+195,y+button,100,39).Contains(mouseUI)&&!finished)
                tip=active&&!there?"Join this trip":"Advance to "+ClockText(there?o.End:o.Depart)+(c.SchoolDrive(o)?" and follow by car":bike?" and follow by bicycle":" and follow on foot");
        }

        bool SocialPerson(int id,out Citizen person){
            if(sim.Region!=null&&!sim.CoreIndex(id,out _)){
                int n=sim.Region.PersonById(id);
                if(n>=0){person=sim.Region.Occupant(n);return true;}
            }
            return sim.TryCitizen(id,out person);
        }
        string FamilyName(int id)=>SocialPerson(id,out var c)?c.Name:
            id<ParisRegion.SuburbId?Haven.Names.FullName(id):sim.Region?.FormerName(id)??"Former resident";
        void OpenConnection(int id,bool family){
            if(sim.Region!=null&&!sim.CoreIndex(id,out _)){
                int n=sim.Region.PersonById(id);
                if(n>=0){
                    StartParisRide(-1,sim.Region.people[n].trip,n);
                    residentTab=family?3:1;
                    return;
                }
            }else if(sim.TryCitizen(id,out var c)&&sim.TryHousehold(c,out var h)){
                bool crossing=RidingParis;
                if(crossing)LeaveParisRide();
                ShowPerson(c.Home,ResolveSlot(c,h));
                lifeProfile=family||crossing?id:0;
                familyProfile=family?id:0;
                if(crossing){focus=goal;distance=goalDistance;tilt=goalTilt;PlaceCamera();}
                return;
            }
            Notify("This resident has moved away");
        }
        void FamilySheet(float x,float y,Citizen c)
        {
            if(moveProfile==c.Id){ParisMoveOptions(x,y,c.Id);return;}
            var family=sim.Family(c.Id);
            int birthday=360-(wallet.Day-c.BirthDay)%360;
            Fill(R(x,y,307,72),Soft,9);
            Txt(R(x+12,y+9,284,24),"Age "+c.Age+"   ·   Birthday in "+birthday+(birthday==1?" day":" days"),14,White,true);
            string next=c.Age<6?"School at 6":c.Age<18?"Working age at 18":c.Age<65?"Retirement at 65":
                "Retired   ·   "+Money(880+c.IncomeTier*535)+" pension / month";
            if(sim.Region!=null&&c.Age>=65)next=Money(880+c.IncomeTier*535)+" pension / month";
            Txt(R(x+12,y+36,280,23),next,13,Mint,true);

            if(c.Age>=18&&Button(R(x+194,y+34,105,30),"Move home"))ParisMoveMenu(c.Id);
            int row=0,openId=0;
            void Relative(string title,int id){
                if(id==0)return;
                float top=y+83+row*39;
                row++;
                var box=R(x,top,307,35);
                bool here=SocialPerson(id,out var other);
                ListRow(box,false,here);
                Txt(R(x+10,top+6,68,23),title,12,Muted);
                Txt(R(x+82,top+6,175,23),FamilyName(id),13,here?White:Muted,true);
                Txt(R(x+254,top+6,42,23),here?other.Age+" ›":"Away",12,here?Mint:Muted,true,2);
                if(here&&Action(box,"Open "+other.Name+"’s profile"))openId=id;
            }
            Relative("Spouse",family.Spouse);
            Relative("Parent",family.Parent);Relative("Parent",family.OtherParent);
            Relative("Child",family.FirstChild);Relative("Child",family.SecondChild);
            if(openId!=0){OpenConnection(openId,true);return;}
            if(row==0){
                Fill(R(x,y+84,307,79),Soft,9);
                Txt(R(x+12,y+92,285,61),"No family ties recorded yet.\nNew marriages and children appear here.",13,Muted);
            }
            if(family.Spouse!=0)
                Txt(R(x,y+279,307,22),"Married on day "+(family.WeddingDay+1)+(sim.Homes.ShareHome(c.Id,family.Spouse)?"   ·   Living together":""),13,Gold,true);
            if(family.Inherited>0){
                var rect=R(x,y+300,307,23);
                Txt(rect,"Inherited   "+Money(family.Inherited),13,Mint,true);
                if(rect.Contains(mouseUI))tip="Latest estate from "+FamilyName(family.Benefactor);
            }
            var history=wallet.Milestones;
            if(Button(R(x,y+324,307,27),wallet.civic.tracked==c.Id?"Open family chronicle":wallet.civic.album==null?"Follow dynasty":"Replace tracked dynasty")){sim.TrackLine(c);cityEdits++;Gazette(3);return;}
            void Recent(float left,int id,string label){
                var box=R(left,y+354,149,45);
                bool here=SocialPerson(id,out var person)&&id!=c.Id;
                ListRow(box,false,here);
                Txt(R(left+9,y+365,132,22),label+(here?"  ›":""),13,here?Mint:Muted,true);
                if(here&&Action(box,"Latest   ·   "+person.Name))OpenConnection(id,true);
            }
            Recent(x,history.LatestWedding,history.Weddings.ToString("N0")+(history.Weddings==1?" wedding":" weddings"));
            Recent(x+158,history.LatestBirth,history.Births.ToString("N0")+(history.Births==1?" birth":" births"));
            if(Button(R(x,y+414,148,39),"Back to profile")){familyProfile=0;lifeProfile=0;}
            if(PrimaryButton(R(x+158,y+414,149,39),"Friends & plans"))familyProfile=0;
        }

        void LifeSheet(float x,float y,Citizen c)
        {
            Card(R(x,y,351,610));
            Icon(19,x+32,y+31,24,Mint);
            bool showFamily=familyProfile==c.Id;
            Txt(R(x+53,y+13,155,36),showFamily?"Family":"Friends & plans",17,White,true);
            if(Button(R(x+207,y+13,86,36),showFamily?"Friends":"Family")){
                familyProfile=showFamily?0:c.Id;
                return;
            }
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=74;
            Portrait(x,y,49,StreetActor.Look(c),c.Id);
            Txt(R(x+61,y,245,26),c.Name,17,White,true);
            Txt(R(x+61,y+25,244,22),ClockText((int)(localTime*60))+"   ·   "+ActivityAt(c),13,Mint);
            y+=61;
            if(showFamily){FamilySheet(x,y,c);return;}
            DayPlan(x,y,c,c.Shopping,true);
            DayPlan(x,y+(c.Duty.Valid?50:72),c,c.LeisureTrip,false);
            if(c.Duty.Valid)DayPlan(x,y+100,c,c.Pickup.Valid&&localTime*60>=c.Duty.Return?c.Pickup:c.Duty,false);
            y+=151;
            int count=sim.Relations(c.Id,lifeTies);
            Txt(R(x,y,160,22),"Relationships   "+count,15,White,true);
            Txt(R(x+155,y,150,22),"Mood  "+Signed(c.SocialMood),13,Mint,true,2);
            y+=30;
            if(count==0){
                Fill(R(x,y,307,89),Soft,9);
                Txt(R(x+14,y+10,277,66),"No regular contacts yet.\nShared routines and conversations\nhelp people get to know each other.",14,Muted);
            }
            for(int i=0;i<count;i++){
                var tie=lifeTies[i];
                if(!SocialPerson(tie.Other,out var friend))continue;
                float top=y+i*56;
                var rect=R(x,top,307,51);
                ListRow(rect);
                Portrait(x+7,top+6,39,StreetActor.Look(friend),friend.Id);
                var color=tie.Partner?Gold:Mint;
                Txt(R(x+55,top+4,185,22),friend.Name,14,White,true);
                Txt(R(x+55,top+25,188,20),tie.Label+"   ·   "+tie.Where,12,color);
                Txt(R(x+236,top+5,57,22),tie.Score+" / 100",11,White,true,2);
                Fill(R(x+240,top+31,53,4),Line,2);
                Fill(R(x+240,top+31,Max(1,.53f*tie.Score),4),color,2);
                if(Action(rect,"Meet "+friend.Name+"   ·   "+tie.Days+" days in touch")){
                    OpenConnection(tie.Other,false);
                    return;
                }
            }
            y+=233;
            if(Button(R(x,y,148,39),"Back to profile"))lifeProfile=0;
            if(PrimaryButton(R(x+158,y,149,39),"Next outing"))FindDayOut();
        }
    }
}
