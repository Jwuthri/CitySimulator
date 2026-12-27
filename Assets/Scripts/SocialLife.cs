using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool BetweenStops(in Citizen c)=>c.Trip(localTime,out _,out _,out _)||c.OutingTrip(localTime,out _,out _,out _);
        bool LeisureVisit(in Citizen c){
            var o=c.CurrentOuting(localTime);
            return o.Valid&&!o.Shopping;
        }
        int lifeProfile;
        readonly SocialTie[] lifeTies=new SocialTie[4];
        int outingCursor;

        // The shortcut looks up an existing, reachable plan before making a
        // time jump. Failed path searches never consume part of the day.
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
            if(!traffic.AtTime(c,next,FastRouteRevision,out var actor)||!actor.Outing){
                Notify("No clear walking route to this stop");return false;
            }
            StopTour();roomRequested=false;fastDays=false;localTime=next;
            Meet(actor);FollowStreet();SetSpeed(1);
            focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
            return true;
        }

        void DayPlan(float x,float y,Citizen c,Outing o,bool shop)
        {
            float minute=localTime*60f;
            bool finished=o.Valid&&minute>=o.Return;
            bool there=o.Valid&&minute>=o.Start&&minute<o.End;
            bool active=o.Valid&&!finished&&minute>=o.Depart;
            Fill(R(x,y,307,65),active?Solid(0x204848):Soft,10);
            string label=shop?"Shopping":"Leisure";
            Txt(R(x+12,y+7,176,23),label+(active?there?"   ·   Visiting":"   ·   Walking":finished?"   ·   Done":""),14,active?Mint:White,true);
            if(!o.Valid){
                Txt(R(x+12,y+32,273,21),"No "+(shop?"shopping trip":"park visit")+" scheduled today",13,Muted);
                return;
            }
            string address=tiles[o.Lot].kind==Kind.Homes?"Mixed use":shop?"Shop":"Park";
            Txt(R(x+12,y+33,196,22),ClockText(o.Depart)+" – "+ClockText(o.Return)+"   ·   "+address,12,Muted);
            if(Action(R(x,y,184,65),"Locate "+address+"   ·   "+o.Walk+" min walk each way")){
                GoToLot(o.Lot,94);return;
            }
            if(finished){
                if(Button(R(x+195,y+13,100,39),"Locate"))GoToLot(o.Lot,94);
            }else if(Button(R(x+195,y+13,100,39),there?"Walk back":active?"Join walk":"Follow",!active||!there)){
                JoinOuting(c,o);
            }
            if(R(x+195,y+13,100,39).Contains(mouseUI)&&!finished)
                tip=active&&!there?"Join this walk":"Advance to "+ClockText(there?o.End:o.Depart)+" and follow on foot";
        }

        void LifeSheet(float x,float y,Citizen c)
        {
            Card(R(x,y,351,610));
            Icon(19,x+32,y+31,24,Mint);
            Txt(R(x+54,y+13,232,36),"Friends & plans",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=74;
            Portrait(x,y,49,StreetActor.Look(c));
            Txt(R(x+61,y,245,26),c.Name,17,White,true);
            Txt(R(x+61,y+25,244,22),ClockText((int)(localTime*60))+"   ·   "+ActivityAt(c),13,Mint);
            y+=61;
            DayPlan(x,y,c,c.Shopping,true);
            DayPlan(x,y+72,c,c.LeisureTrip,false);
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
                if(!sim.TryCitizen(tie.Other,out var friend))continue;
                float top=y+i*56;
                var rect=R(x,top,307,51);
                Fill(rect,rect.Contains(mouseUI)?Solid(0x355467):Soft,8);
                Portrait(x+7,top+6,39,StreetActor.Look(friend));
                var color=tie.Partner?Gold:Mint;
                Txt(R(x+55,top+4,185,22),friend.Name,14,White,true);
                Txt(R(x+55,top+25,188,20),tie.Label+"   ·   "+tie.Where,12,color);
                Txt(R(x+236,top+5,57,22),tie.Score+" / 100",11,White,true,2);
                Fill(R(x+240,top+31,53,4),Line,2);
                Fill(R(x+240,top+31,Max(1,.53f*tie.Score),4),color,2);
                if(Action(rect,"Meet "+friend.Name+"   ·   "+tie.Days+" days in touch")){
                    if(sim.TryHousehold(friend,out var family))ShowPerson(friend.Home,ResolveSlot(friend,family));
                    else Notify("No longer living here");
                    return;
                }
            }
            y+=233;
            if(Button(R(x,y,148,39),"Back to profile"))lifeProfile=0;
            if(Button(R(x+158,y,149,39),"Next outing",true))FindDayOut();
        }
    }
}
