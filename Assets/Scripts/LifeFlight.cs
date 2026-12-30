using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator CheckLife(System.Func<string,IEnumerator> photo)
        {
            void Test(bool ok,string reason){if(!ok)Debug.LogError("Life test failed - "+reason);}
            Begin(true);SetSpeed(0);localTime=7.6f;
            for(int i=0;i<12;i++)AdvanceCityDay();
            yield return null;yield return null;
            int friends=0,partners=0,shops=0,parks=0,both=0;
            int id=0,slot=-1,partner=0;
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                if(c.Shopping.Valid)shops++;
                if(c.LeisureTrip.Valid)parks++;
                if(c.Shopping.Valid&&c.LeisureTrip.Valid)both++;
                int n=sim.Relations(c.Id,lifeTies);
                for(int j=0;j<n;j++){
                    var tie=lifeTies[j];
                    if(tie.Partner){
                        partners++;
                        if(id==0||c.Shopping.Valid&&c.LeisureTrip.Valid){
                            id=c.Id;slot=member;partner=tie.Other;
                        }
                    }else if(tie.Score>=30)friends++;
                    var reverse=sim.Relation(tie.Other,c.Id);
                    Test(reverse.Other==c.Id&&tie.Score==reverse.Score&&tie.Partner==reverse.Partner,"asymmetric relationship");
                }
            }
            Debug.Log($"QA life day {wallet.Day}, {friends/2} friendships, {partners/2} couples, {shops} shopping, {parks} leisure, {both} both");
            Test(friends>0&&partners>0&&both>0,"city growth");
            if(sim.TryCitizen(id,out var chosen)){
                ShowPerson(chosen.Home,slot);
                yield return photo("LifeProfile");
                yield return Press(W-200,668);
                Test(lifeProfile==id,"friends control");
                yield return photo("Friends");
                yield return Press(W-204,440);
                Test(personId==partner&&lifeProfile==0,"open partner");
                int score=sim.Relation(id,partner).Score;
                Save();LoadCity(false);SetSpeed(0);noticeEnd=0;yield return null;
                Test(sim.Relation(id,partner).Partner&&sim.Relation(partner,id).Score==score,"save relationship");
            }
            Close();Open(Panel.People);yield return null;
            yield return Press(W-275,189);
            if(!sim.TryCitizen(lifeProfile,out var guest)||!guest.Shopping.Valid||!guest.LeisureTrip.Valid){
                Test(false,"find outing");yield break;
            }
            yield return photo("Outings");
            var first=guest.Shopping.Depart<guest.LeisureTrip.Depart?guest.Shopping:guest.LeisureTrip;
            var second=first.Shopping?guest.LeisureTrip:guest.Shopping;
            foreach(var o in new[]{first,second}){
                if(!sim.TryCitizen(guest.Id,out guest))yield break;
                StopTour();Close();
                if(!sim.TryHousehold(guest,out var household)){Test(false,"missing household");yield break;}
                ShowPerson(guest.Home,ResolveSlot(guest,household));lifeProfile=guest.Id;
                yield return null;
                yield return Press(W-110,o.Shopping?268:340);
                SetSpeed(0);
                Test(subjectVisible&&following&&subject.Id==guest.Id&&subject.Outing&&!subject.Returning,"outbound");
                localTime=(o.Depart+o.Walk*.53f)/60;
                yield return null;yield return null;
                FollowStreet();focus=goal;distance=goalDistance;angle=goalAngle+28;tilt=24;PlaceCamera();
                Test(subject.Outing&&subject.Shopping==o.Shopping&&subject.Id==guest.Id,"walking identity");
                yield return photo(o.Shopping?"ShopWalk":"ParkWalk");
                localTime=(o.Start+.15f)/60;
                yield return null;yield return null;
                // A visit on a terrace or in a park can remain in street view.
                // Check the actual activity and lot before returning to the daily plan.
                if(panel==Panel.Street){
                    Debug.Log($"QA active visit {subject.Id} at {subject.VisitLot} doing {subject.Activity}");
                    Test(following&&subjectVisible&&subject.Id==guest.Id&&subject.VisitLot==o.Lot&&
                        subject.Tile==o.Lot&&(subject.Activity!=StreetActivity.None||!o.Shopping&&subject.Outing&&tiles[o.Lot].garden!=0),
                        "followed visitor on site");
                    Open(Panel.Person);
                }
                Test(guest.Destination(localTime)==o.Lot&&!guest.OutingTrip(localTime,out _,out _,out _)&&
                    personId==guest.Id&&panel==Panel.Person,$"at venue {o.Lot} actual {guest.Destination(localTime)} {personId} {panel}");
                if(o.Shopping&&tourPlan!=null){
                    Test(tourPlan.Lot==o.Lot&&tourOwner==guest.Id,"retail entrance");
                    CompleteIndoor();yield return null;yield return null;
                    yield return photo("ShopVisit");
                    EndPreview();
                }
                lifeProfile=guest.Id;
                yield return null;
                yield return Press(W-110,o.Shopping?268:340);
                SetSpeed(0);localTime=(o.End+o.Walk*.5f)/60;
                yield return null;yield return null;
                Test(following&&subjectVisible&&subject.Outing&&subject.Returning&&subject.Id==guest.Id,"return");
                FollowStreet();focus=goal;distance=goalDistance;angle=goalAngle+45;tilt=20;PlaceCamera();
                yield return photo(o.Shopping?"ShoppingBag":"ParkReturn");
                localTime=(o.Return+.12f)/60;
                yield return null;yield return null;
                Test(personId==guest.Id&&guest.Destination(localTime)==guest.Home,"home");
            }
            StopTour();Close();
            Debug.Log($"QA life finished, visited both destinations and returned with {guest.Id}");
        }
    }
}
