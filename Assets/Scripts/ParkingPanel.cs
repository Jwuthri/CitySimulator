using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void ShowParking(int id){
            InspectLot(id);if(traffic.Parking.Lot(id)==null)return;
            panel=Panel.Parking;Preview();
            var lot=traffic.Parking.Lot(selected);
            if(lot==null)return;
            goalTilt=55;goalAngle=angle+DeltaAngle(angle,lot.yaw-16);
            goal=lot.center+Quaternion.Euler(0,lot.yaw,0)*new Vector3(.1f*lot.width,0,-.13f*lot.depth);
            goalDistance=Max(48,Max(lot.width,lot.depth)*1.96f);
        }

        ParkingVisit ParkedVisit(StreetActor a){
            if(a.Bay==0)return null;
            var v=traffic.Parking.Stay(a.Id,a.VisitLot==a.Home);
            return v!=null && !v.Missed && v.destination.id==a.VisitLot && v.lot.id==a.ParkingLot && v.bay.number==a.Bay && v.Here(localTime*60)?v:null;
        }

        void FindParkingArrival()
        {
            traffic.EnsureDay(FastRouteRevision);
            float now=localTime*60;
            ParkingVisit choice=null;
            int best=-1;
            foreach(var lot in traffic.Parking.lots.Values)
            foreach(var stay in lot.stays){
                if(stay.Missed||stay.Enter<now||stay.Inside>=1440)continue;
                int address=stay.destination.id;
                if(!ValidBuilding(address))continue;
                int score=(stay.Away?4:0)+(stay.HomeStay?0:1);
                if(score+8<best||score+8==best&&stay.Enter>=choice.Enter)continue;
                if(tiles[address].wings.Count>1&&sim.TryResident(stay.home,stay.member,out var c)&&c.Id==stay.id){
                    if(PlanAt(c,address,stay.HomeStay).WingIndex>0)score+=8;
                }
                if(score>best||score==best&&stay.Enter<choice.Enter){best=score;choice=stay;}
            }
            if(choice==null){Notify("No more arrivals today. Try Crossbay in the morning.");return;}
            WatchParking(choice,true,choice.Away);
        }

        bool WatchParking(ParkingVisit stay,bool arriving,bool search=false){
            if(stay==null)return false;
            float minute=localTime*60;
            if(minute>=(search?stay.Approach:arriving?stay.arrival:stay.departure)){
                // A jump across midnight runs the normal simulation first.
                // The next day may bring a new job or a different household.
                int address=search?stay.destination.id:stay.lot.id;
                bool street=stay.lot.curb;
                AdvanceCityDay();localTime=0;minute=0;
                traffic.EnsureDay(FastRouteRevision);
                var lot=traffic.Parking.Lot(address);
                var sameDriver=traffic.Parking.Stay(stay.id,stay.HomeStay);
                if(!arriving && sameDriver!=null && !sameDriver.Missed && sameDriver.lot.id==address && sameDriver.Here(0))
                    stay=sameDriver;
                else stay=search?lot?.NextSearch(0,street):lot?.Next(0,arriving);
            }
            if(stay==null || !sim.TravelerAt(stay.home,stay.member,out var c) || c.Id!=stay.id){
                Notify("The parking schedule changed overnight");return false;
            }
            fastDays=false;
            localTime=Max(minute,(arriving?stay.Enter:stay.Leave)+.002f)/60;
            return StartFollowing(c,arriving==stay.HomeStay);
        }

        static string ParkingActivity(ParkingPhase phase)=>phase switch{
            ParkingPhase.Searching=>"Looking for parking",
            ParkingPhase.Entering=>"Parking the car",
            ParkingPhase.ToDoor=>"Walking to the door",
            ParkingPhase.ToCar=>"Walking to the car",
            ParkingPhase.Leaving=>"Leaving the lot",
            _=>"Driving"
        };

        void ParkingCamera(){
            var lot=traffic.Parking.Lot(subject.ParkingLot);
            if(lot==null)return;
            if(subject.Parking==ParkingPhase.Searching){
                goalTilt=53;goalDistance=35;
                goalAngle=angle+DeltaAngle(angle,Atan2(subject.Forward.x,subject.Forward.z)*Rad2Deg-32);
                return;
            }
            if(lot.decks>1 && subject.Position.y>.15f || lot.decks>1 && !subject.Person){
                goalTilt=subject.Person?52:58;
                goalDistance=subject.Person?12:22;
                goalAngle=angle+DeltaAngle(angle,lot.yaw+(subject.Person?22:-24));
                return;
            }
            if(lot.curb&&!subject.Person){
                // A curb bay is always to the right of the travel lane.
                // Look from the open lane to avoid awnings over the sidewalk.
                goalAngle=angle+DeltaAngle(angle,lot.yaw+29);
                goalTilt=31;goalDistance=11.5f;
                return;
            }
            if(subject.Person && subject.VisitLot!=subject.ParkingLot){
                var address=traffic.Parking.Lot(subject.VisitLot);
                goalAngle=angle+DeltaAngle(angle,(address?.yaw??0)-22);
                goalTilt=43;goalDistance=17;return;
            }
            goalAngle=angle+DeltaAngle(angle,lot.yaw-17);
            goalTilt=subject.Person?33:46;
            goalDistance=subject.Person?10f:21;
        }

        // Index the miniature by physical bay number, independent of the
        // camera orientation and of the culling used by the city renderer.
        ParkingVisit[] parkedByBay=new ParkingVisit[32];
        void ParkingDiagram(ParkingLot lot,Rect r,float now){
            if(parkedByBay.Length<lot.bays.Count)parkedByBay=new ParkingVisit[NextPowerOfTwo(lot.bays.Count)];
            System.Array.Clear(parkedByBay,0,lot.bays.Count);
            foreach(var v in lot.stays)if(v.Here(now))parkedByBay[v.bay.number-1]=v;
            foreach(var v in lot.eventCars)if(v.Here(now))parkedByBay[v.bay.number-1]=v;
            Fill(r,Solid(0x0e2131),12);
            float unit=Min((r.width-20)/lot.width,(r.height-16)/lot.depth);
            Vector2 origin=r.center;
            Rect Shape(Vector2 p,float w,float h)=>R(origin.x+(p.x-w/2)*unit,origin.y-(p.y+h/2)*unit,w*unit,h*unit);
            Fill(Shape(Vector2.zero,lot.width,lot.depth),Solid(lot.Public?0x3c5364:0xc8c5b2));
            float dx=(lot.width-2)/16,dz=(lot.depth-2)/16;
            if(!lot.Public)for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                var use=lot.plan.site[x,z];
                var color=lot.plan.Owner(x,z)>=0||use==SiteUse.Building?Solid(0x547388):
                    use==SiteUse.Grass?Solid(0x6a9461):use==SiteUse.Parking?Solid(0x263d4e):Solid(0xc8c5b2);
                Fill(Shape(new Vector2((x-7.5f)*dx,(z-7.5f)*dz),dx+.04f,dz+.04f),color);
            }
            if(lot.decks>1){
                for(int col=0;col<lot.width/16;col++){
                    float a=Deck.Aisle(col,lot.width);
                    var ramp=Shape(new Vector2(a-5,0),3.7f,lot.depth-5);
                    Fill(ramp,Solid(0x667e8c),4);
                    Txt(ramp,"↕",Min(17,ramp.width),White,true,1);
                    Fill(Shape(new Vector2(a+5,lot.depth/2-1.55f),5.2f,2.65f),Solid(0xe9eeef),2);
                }
            }
            foreach(var b in lot.bays){
                if(lot.Public && b.floor!=parkDeck)continue;
                bool along=b.nose.x!=0;
                var rect=Shape(b.local,along?4.18f:2.08f,along?2.08f:4.18f);
                var v=parkedByBay[b.number-1];
                Fill(rect,!b.Accessible?Rose:v!=null?Gold:Mint,1.5f);
                if(!rect.Contains(mouseUI))continue;
                if(v!=null&&v.home<0){tip="Bay "+b.number+"   ·   Event visitor";continue;}
                string status=!b.Accessible?"No clear route":v==null?"Free":NamesForParking(v);
                if(Action(rect,"Bay "+b.number+"   ·   "+status) && v!=null){Meet(v.Parked);return;}
            }
            string NamesForParking(ParkingVisit stay)=>sim.TravelerAt(stay.home,stay.member,out var c)?c.Name+"   ·   View car":"Occupied";
        }

        void ParkingSheet(float x,float y){
            var lot=traffic.Parking.Lot(selected);
            if(lot==null){InspectLot(selected);return;}
            float now=localTime*60;
            int used=lot.Taken(now),total=lot.bays.Count,free=lot.open?lot.usable-used:0;
            var street=lot.NextSearch(now,true);var shared=lot.NextSearch(now,false);
            bool showSearch=street!=null||shared!=null;
            Card(R(x,y,351,showSearch?631:587));
            Fill(R(x+21,y+17,29,29),Mint,7);Txt(R(x+21,y+16,29,29),"P",18,Ink,true,1);
            Txt(R(x+62,y+12,164,38),"Parking",20,White,true);
            Txt(R(x+215,y+13,70,36),ClockText((int)now),15,Mint,true,2);
            if(Sym(R(x+299,y+13,38,38),24,"Back to building")){InspectLot(selected);return;}
            x+=22;
            Fill(R(x,y+61,306,1),Line);
            Txt(R(x,y+70,203,36),used+" / "+total+" occupied",20,White,true);
            Txt(R(x+202,y+70,104,36),free+" free",16,Mint,true,2);
            Fill(R(x,y+111,306,7),Soft,4);
            if(total>0){
                if(lot.usable>0)Fill(R(x,y+111,306f*lot.usable/total,7),Mint,4);
                if(used>0)Fill(R(x,y+111,306f*used/total,7),Gold,4);
            }
            ParkingDiagram(lot,R(x,y+133,306,198),now);
            void Key(float left,Color color,string label){
                Fill(R(x+left,y+346,10,10),color,3);Txt(R(x+left+16,y+338,97,25),label,12,Muted,true);
            }
            Key(3,Gold,"Occupied");Key(114,Mint,"Free");Key(196,Rose,(total-lot.usable)+" blocked");
            var arrival=lot.Next(now,true);var departure=lot.Next(now,false);
            string TimeOf(ParkingVisit visit,bool incoming){
                if(visit==null)return "—";
                float at=incoming?visit.arrival:visit.departure;
                return (at<now?"Tomorrow   ":"")+"Bay "+visit.bay.number+"   ·   "+ClockText((int)at);
            }
            Txt(R(x,y+370,112,23),"Next arrival",14,Muted);
            Txt(R(x+105,y+370,201,23),TimeOf(arrival,true),14,White,true,2);
            Txt(R(x,y+395,112,23),"Next departure",14,Muted);
            Txt(R(x+105,y+395,201,23),TimeOf(departure,false),14,White,true,2);
            string info=!lot.open?"Waiting for road access or construction.":total==0?"Paint a larger area to fit a car.":
                lot.usable==0?"Clear a route to the street and the door.":lot.stays.Count==0?"No drivers scheduled at this address.":
                "Select a gold bay to inspect the car.";
            if(lot.overflow==0 && lot.stays.Count>0){
                int visitors=0;
                foreach(var visit in lot.stays)if(visit.Away && visit.Here(now))visitors++;
                if(visitors>0)info=visitors+" parked here for nearby buildings.";
            }
            if(lot.overflow>0){
                int streetCount=0,otherCount=0;
                foreach(var visit in lot.searches){
                    if(visit.Missed)continue;
                    if(visit.lot.curb)streetCount++;else otherCount++;
                }
                int missed=lot.overflow-streetCount-otherCount;
                info="Today   ·   "+streetCount+" street   ·   "+otherCount+" other lots   ·   "+missed+" missed";
            }
            Txt(R(x,y+425,306,23),info,13,lot.overflow>0||lot.usable==0?Gold:Muted);
            if(arrival!=null){
                if(PrimaryButton(R(x,y+458,148,38),"Watch arrival")){WatchParking(arrival,true);return;}
                if(Button(R(x+158,y+458,148,38),"Watch departure")){WatchParking(departure,false);return;}
                if(R(x,y+458,306,38).Contains(mouseUI))tip="Advance city time and follow this resident";
            }else Txt(R(x,y+458,306,38),"No on-site visits scheduled",14,Muted,true,1);
            if(showSearch){
                float w=street!=null&&shared!=null?148:306;
                if(street!=null && Button(R(x,y+504,w,36),"Watch street")){WatchParking(street,true,true);return;}
                if(shared!=null && Button(R(x+306-w,y+504,w,36),"Watch other lot")){WatchParking(shared,true,true);return;}
                if(R(x,y+504,306,36).Contains(mouseUI))tip="Advance time and follow the search for parking";
                y+=44;
            }
            Fill(R(x,y+510,306,1),Line);
            if(Button(R(x,y+527,148,38),"Building")){InspectLot(selected);return;}
            if(Button(R(x+158,y+527,148,38),"Edit parking")){
                InspectLot(selected);OpenDesigner(true);if(Designing)siteTool=SiteUse.Parking;
            }
        }
    }
}
