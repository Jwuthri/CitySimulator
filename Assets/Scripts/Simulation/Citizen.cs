using System;
using Unity.Entities;

namespace Haven
{
    public enum TravelMode : byte { Home, Walk, Car, Bus, Metro, Train, Bicycle, Taxi }

    /// <summary>A resident's current schedule, as used by the household, labor and transit systems.</summary>
    [Serializable]
    public partial struct Citizen
    {
        public int Id, Home, Work, School, Park, BirthDay;
        // A resident's social ID stays fixed when moving between rosters.
        // Retain the original name and pay seed separately from that ID.
        public int ParisName,ParisTier,ParisTrip;
        internal int RegionalJob; // One-based timetable booking outside the native tile grid.
        public int Age, Health, Leisure, Happiness;
        // Keep the neighborhood input before the ledger computes the building
        // average. These derived values are regenerated when a city is loaded.
        public byte LocalMood;
        internal bool CanCycleToWork; // Derived with the route and refreshed on a new itinerary.
        internal CommuteMemory Memory;
        public sbyte Outlook;
        public int BaseMood => (LocalMood*6+Health*2+Leisure*2)/10;
        public int TravelPenalty => Commute>20?(Commute-20)/3:0;
        internal bool HasJob => Work>=0 || RegionalJob!=0;
        internal bool SeekingWork => Age>=18 && Age<65 && !HasJob;
        public int OpportunityPenalty => SeekingWork?16:Age>=6&&Age<18&&School<0?11:0;
        public int MoodScore => Unity.Mathematics.math.clamp(BaseMood-OpportunityPenalty-TravelPenalty+Outlook+SocialMood+ShowBonus,0,100);
        internal int Booking, OutMinutes, HomeMinutes;
        public int Outbound => OutMinutes>0 ? OutMinutes : Commute;
        public int ReturnTime => HomeMinutes>0 ? HomeMinutes : Commute;
        public int Commute, StartMinute, EndMinute, Board, Alight, Line;
        public TravelMode Travel;
        public bool AtlasRail; // Distinguishes the regional network's subway from the local metro.
        // The first ride keeps the original API. A zero encoded connection
        // leaves default and restored records on a direct itinerary.
        internal byte RailFrom, RailTo, SecondFrom, SecondTo, Connection;
        internal byte ThirdFrom, ThirdTo, Onward;
        public int SecondBoard, SecondAlight, ThirdBoard, ThirdAlight;
        public bool Transfer => Connection != 0;
        public int SecondService => Connection - 1;
        public TravelMode SecondTravel => Transfer ? ServiceId.Mode(SecondService) : TravelMode.Home;
        public int SecondLine => Transfer ? ServiceId.Line(SecondService) : -1;
        public bool SecondAtlasRail => SecondService >= Passengers.S;
        public int ThirdService => Onward - 1;
        public bool UsesTransit => Travel >= TravelMode.Bus && Travel <= TravelMode.Train;
        public bool MotorTrip => Travel == TravelMode.Car || Travel == TravelMode.Taxi;
        public int LegCount => !UsesTransit ? 0 : Onward != 0 ? 3 : Transfer ? 2 : 1;

        // Always in outward order. Homebound tickets traverse this list backwards.
        public int ServiceAt(int leg) => (uint)leg >= (uint)LegCount ? -1 :
            leg == 0 ? Passengers.Service(this) : leg == 1 ? SecondService : ThirdService;
        public int BoardAt(int leg) => (uint)leg >= (uint)LegCount ? -1 :
            leg == 0 ? Board : leg == 1 ? SecondBoard : ThirdBoard;
        public int AlightAt(int leg) => (uint)leg >= (uint)LegCount ? -1 :
            leg == 0 ? Alight : leg == 1 ? SecondAlight : ThirdAlight;

        // One through fare. For equal tariffs keep the earliest operator.
        internal int FareService
        {
            get
            {
                int service = Passengers.Service(this);
                if (Transfer && SecondTravel > Travel) service = SecondService;
                if (Onward != 0 && ServiceId.Mode(ThirdService) > ServiceId.Mode(service)) service = ThirdService;
                return service;
            }
        }
        public TravelMode FareMode => Transfer ? ServiceId.Mode(FareService) : Travel;
        internal byte HealthGoal, LeisureGoal;
        public Kind Employer;
        public int IncomeTier;
        public int Salary {
            get {
                int wage=BasePay;
                uint seed=Unity.Mathematics.math.hash(new Unity.Mathematics.uint2((uint)(ParisName>0?ParisName:Id),76333u));
                int experience=Unity.Mathematics.math.clamp(Age-20,0,24);
                int premium=Employer==Kind.Industry?5:Employer==Kind.Clinic?(Qualified?25:5)+(Shift==0?10:0):0;
                return !HasJob?0:wage*(83+(int)(seed%25)+experience+premium+Grade*3)*(100+Career.PayChange+Career.CompanyRaise)/10000;
            }
        }
        public string Income => IncomeTier == 1 ? "Low" : IncomeTier == 3 ? "High" : "Middle";
        public string Name => Names.FullName(ParisName>0?ParisName:Id>=CitySim.GuestBase?Id%9000+1:Id);
        public string Stage => Age < 18 ? "Child" : Age < 65 ? "Adult" : "Senior";
        // Scooters share the cycle network, travel time and mode totals.
        internal bool Scooter=>Travel==TravelMode.Bicycle&&Age>=18&&Age<55&&Companion==0&&
            Unity.Mathematics.math.hash(new Unity.Mathematics.uint2((uint)Id,4903u))%7==0;
        public string Mode => Travel == TravelMode.Car ? "Car" : Travel == TravelMode.Bus ? "Bus" :
            Travel == TravelMode.Metro ? "Metro" : Travel == TravelMode.Train ? "Train" :
            Travel == TravelMode.Bicycle ? (Scooter?"E-scooter":"Bicycle") : Travel == TravelMode.Taxi ? "Taxi" : Travel == TravelMode.Walk ? "Walk" : "Home";
        public string Occupation
        {
            get
            {
                if (Age < 6) return "Preschooler";
                if (Age < 18) return School >= 0 ? "Student" : "Needs a school";
                if (Age >= 65) return "Retired";
                if (RegionalJob!=0) return "Regional commuter";
                if (Work < 0) return Career.LayoffDay>0?"Laid off · seeking work":"Seeking work";
                int type = JobVariant;
                if (Employer == Kind.Clinic) return Specialty==Department.General?"Clinician":Specialty.ToString();
                if (Employer == Kind.School) return "Teacher";
                if (Employer == Kind.Park) return "Groundskeeper";
                if (Employer == Kind.Power || Employer == Kind.Water) return "Plant operator";
                if (Employer == Kind.Offices)
                    return type == 0 ? "Analyst" : type == 1 ? "Architect" : type == 2 ? "Accountant" :
                        type == 3 ? "Developer" : type == 4 ? "Designer" : "Office manager";
                if (Employer == Kind.Industry)
                    return type == 0 ? "Machinist" : type == 1 ? "Engineer" : type == 2 ? "Technician" :
                        type == 3 ? "Welder" : type == 4 ? "Quality inspector" : "Dispatcher";
                return type == 0 ? "Baker" : type == 1 ? "Shopkeeper" : type == 2 ? "Accountant" :
                    type == 3 ? "Barista" : type == 4 ? "Designer" : "Office manager";
            }
        }

        public string Need => Health < 55 ? "Healthcare" : Age >= 6 && Age < 18 && School < 0 ? "School" :
            SeekingWork ? "A job" : Commute >= 45 ? "Shorter commute" :
            Leisure < 55 ? "Recreation" : Happiness < 55 ? "Better housing" : "Content";

        internal int ClinicAddress;
        public int ClinicLot => ClinicAddress - 1;
        public Visit Visit;
        public int Shift, ClinicalRoom;
        public Department Specialty => !Qualified || ClinicalRoom==0 ? Department.General :
            (Department)(1+(ClinicalRoom-1)%4);
        public int CareStart => Visit.Start;
        public bool Working(int minute) => Work>=0 && !Absent && minute>=ShiftStart && minute<ShiftStart+480;
        internal int Daytime => ClinicAddress>0 ? ClinicLot : RecoveryDay ? -1 : Work >= 0 ? Work : School >= 0 ? School : Park;
        static int Minute(float hour) => (int)(hour * 60f + 1440f) % 1440;

        // A midnight shift commutes at the other end of the same repeating day.
        public int RoadArrival => Employer==Kind.Clinic && StartMinute==0?1440:StartMinute;
        public int RoadDeparture => Employer==Kind.Clinic && EndMinute==1440?0:EndMinute;

        public bool RoadTrip(float hour,out int from,out int to,out float progress)
        {
            float minute=hour*60;
            if(Visit.Emergency&&Visit.Unit>0&&minute>=Visit.LeaveScene&&minute<Visit.Arrival){
                from=Home;to=ClinicLot;
                progress=Unity.Mathematics.math.saturate((minute-Visit.LeaveScene)/Unity.Mathematics.math.max(1,Visit.Travel-1));
                return true;
            }
            if(Visit.Emergency && minute>=Visit.Dispatch && minute<Visit.Arrival-Visit.Travel){
                from=ClinicLot;to=Home;
                progress=Unity.Mathematics.math.saturate((minute-Visit.Dispatch)/Visit.ResponseMinutes);
                return true;
            }
            return Trip(hour,out from,out to,out progress);
        }

        public bool Trip(float hour, out int from, out int to, out float progress)
        {
            return ForTrip(hour).MainTrip(hour,out from,out to,out progress);
        }

        bool MainTrip(float hour,out int from,out int to,out float progress)
        {
            from = to = Home;
            progress = 0;
            if (Commute == 0 || Daytime < 0) return false;
            float minute = (hour * 60f + 1440f) % 1440f;
            if (minute >= RoadArrival - Outbound && minute < RoadArrival)
            {
                to = Daytime;
                progress = (minute - RoadArrival + Outbound) / Outbound;
                return true;
            }
            if(Employer==Kind.Clinic&&UsesTransit&&minute<RoadDeparture&&RoadDeparture+ReturnTime>1440)minute+=1440;
            if (minute < RoadDeparture || minute >= RoadDeparture + ReturnTime) return false;
            from = Daytime;
            progress = (minute - RoadDeparture) / ReturnTime;
            return true;
        }

        public int Destination(float hour)
        {
            int minute = Minute(hour);
            if(rescueUntil>0&&(hour*3600<rescueUntil||Visit.Emergency&&minute<Visit.LeaveScene))return Home;
            if(match.Active(minute))return minute<match.leave?match.lot:Home;
            var outing=OutingAt(minute);
            if(outing.Valid)return minute<outing.End?outing.Lot:DepartureLot(outing);
            return Daytime >= 0 && minute >= StartMinute - Outbound && minute < EndMinute ? Daytime : Overnight;
        }

        public string Activity(float hour)
        {
            int minute = Minute(hour);
            if(rescueUntil>0&&hour*3600<rescueUntil)
                return rescueUntil-hour*3600>FireRescue.ReachGround?"Waiting for ladder rescue":"Ladder rescue";
            if(Visit.Emergency&&minute>=Visit.Call&&minute<Visit.Arrival){
                if(rescueUntil>0&&minute<Visit.AtScene)return "Waiting for paramedics";
                return Visit.Status(minute);
            }
            if(lodging>0&&RegionalJob==0&&Destination(hour)==Overnight&&!Trip(hour,out _,out _,out _)&&!OutingTrip(hour,out _,out _,out _))
                return minute<evacuatingUntil?"Evacuating after a fire":"In temporary housing";
            if(RegionalJob!=0)return (minute<StartMinute?minute+1440:minute)<EndMinute?"Regional commute and work":"At home";
            if (ClinicAddress>0 && minute>=Visit.Call && minute<EndMinute)
                return Visit.Status(minute);
            if(match.Active(minute)){
                if(minute>=match.arrive&&minute<match.leave)return "At the "+match.Venue;
                string action=match.mode==TravelMode.Car?"Driving":match.mode==TravelMode.Metro?"Taking metro":match.mode==TravelMode.Train?"Taking train":"Walking";
                return action+(minute<match.arrive?" to "+match.Venue:" home");
            }
            if (RecoveryDay && ClinicLot<0) return "Recovery day";
            if(Listening(minute))return minute==ListenEnd-1?"Applauding the performer":"Listening to a street performer";
            var outing=OutingAt(minute);
            if(outing.Valid){
                if(OnDutyTrip(outing)){
                    if(SiteDuty)return minute<outing.Start?"Walking to construction site":minute<outing.End?"Working on site":"Returning to employer";
                    if(CarEscort){
                        bool pickup=outing.Start==Pickup.Start;
                        return minute<outing.Start?(pickup?"Driving to school for pickup":"Driving child to school"):
                            minute<outing.End?(pickup?"School pickup":"School drop-off"):(pickup?"Driving child home":"Returning from school");
                    }
                    if(BikeEscort)return minute<outing.Start?"Cycling to school together":minute<outing.End?"School drop-off":"Cycling home from school";
                    return minute<outing.Start?"Walking child to school":minute<outing.End?"School drop-off":"Walking home from school";
                }
                if(ParkPartner!=0&&!outing.Shopping&&outing.Start==LeisureTrip.Start)
                    return minute<outing.Start?"Walking to the park with family":minute<outing.End?"At the park with family":"Walking home with family";
                if(minute<outing.Start)return outing.Shopping?"Walking to shops":Viewing?"Walking to a home viewing":"Walking to park";
                if(minute<outing.End)return outing.Shopping?"Shopping":Viewing?"Viewing a home":"Relaxing at park";
                return outing.Shopping?"Taking shopping home":"Walking home";
            }
            if (Work == Home && minute >= StartMinute - Outbound && minute < EndMinute + ReturnTime)
                return minute < StartMinute ? "Walking downstairs" : minute < EndMinute ? "Working downstairs" : "Walking upstairs";
            if (Trip(hour, out _, out int to, out _)){
                if(RidingToSchool)return to==Home?"Riding home with family":"Riding to school with family";
                return to == Home ? "Heading home" : Work >= 0 ? "Going to work" : School >= 0 ? "Going to school" : ClinicAddress > 0 ? "Going to the clinic" : "Going to the park";
            }
            if (Destination(hour) != Home)
                return Work >= 0 ? "At work" : School >= 0 ? "In class" : "At the park";
            if (minute < 330 + Id % 60 || minute >= 1300 + Id % 75) return "Sleeping";
            if (minute < 510) return "Having breakfast";
            if (minute < 1020 && Age >= 18 && Age < 65 && Work < 0) return "Job hunting";
            if (minute >= 1080 && minute < 1200) return "Having dinner";
            return Age < 18 && minute > 930 ? "Doing homework" : "At home";
        }
    }

    // The pooled ECS component holds the full resident. A slot may be reused by another
    // person during a move. The permanent Id follows the person and is never reused.
    internal struct Resident : IComponentData
    {
        public int Slot;
        public Citizen Person;
        internal TransferChoice Transfer;
    }

    // Compact persistent state. Daily routes and workplace descriptions are derived.
    [Serializable]
    public struct CitizenRecord
    {
        public int Id, Home, BirthDay, Work, Health, Leisure, ParisName,ParisTier,ParisTrip;
        public Career Career;
        public long Trips,Trouble; // CommuteMemory. Zero in saves from before it existed.
        internal CitizenRecord(in Citizen person)
        {
            Trips=person.Memory.Low;Trouble=person.Memory.High;
            Career = person.Career;ParisName=person.ParisName;ParisTier=person.ParisTier;ParisTrip=person.ParisTrip;
            Id = person.Id;
            Home = person.Home;
            BirthDay = person.BirthDay;
            Work = person.Work;
            Health = person.Health;
            Leisure = person.Leisure;
        }
    }

    static class Names
    {
        static readonly string[] First = ("Aya Elio Mila Alek Gemma Hadi Luna Dario Lina Jean Ari June Isabel Kai Cleo Theo Zoe Mina Finn Ren " +
            "Emil Ana Ali Aria Beau Joel Uma Nico Alba Ramon Liv Miles Tara Elise Nora Hugo Ida Pascal Finnley Faye " +
            "Drew Amara Jules Maren Theoan Seren Caleb Mara Asher Malik Ingrid Owen Harper Remi Mia Jade " +
            "Seiji Talia Dylan Anton Mae Nila Petra Rami Yael Micah Jay Lila Niko Oona Ace Iris Gita Carlo Noa Leah " +
            "Isla Joan Leon Nia Peter Mei Billie Eve Vera Kira Zane Ines Owenna Eden Sam Tala Paul Amina Rio Marco").Split(' ');
        static readonly string[] Last = ("Weiss Fischer Barros Sato Mercer Silva Lopes Clark Shore Tan Kapoor Clay Brook Lane Peña Caro Blanc " +
            "Porter Larsen Okafor Bond Patel Wu Hill King Park Salem Zhang Kumar Scott Garcia Vega Akande Fox Noor " +
            "Costa Reyes Cobb Ellis Shah Dias Mora Chung Ford Lopez Rao Baird Ray Wang Byrne Beck Martin Hall " +
            "Nguyen Laurent Oliver Chen Cruz Lee Reed Alvarez Farah Brown Singh Yoon North Rossi Hayes Cho Meyer " +
            "Jones Davis Santos Gray Thorne Pinto Abe Cole Lowe Cohen Bose Morel Ali Ramos Gupta Ito Bell Andersen " +
            "Castro Khan Suarez Foxley Aliyev Keller Sun Mendez Owen Wood Harris Diaz Laneau Barnes").Split(' ');

        internal static bool Matches(int id,string term)
        {
            long key=(id-1L)*65537L%(First.Length*Last.Length);
            string last=Last[key/First.Length];
            return First[key%First.Length].IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0 ||
                (last=="Peña"?"Pena":last).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;
        }

        public static string FullName(int id)
        {
            long combinations = First.Length * Last.Length;
            long key = (id - 1L) * 65537L % combinations;
            int cohort = (int)((id - 1L) / combinations);
            string middle = "";
            while (cohort > 0)
            {
                cohort--;
                middle = (char)('A' + cohort % 26) + ". " + middle;
                cohort /= 26;
            }
            return First[key % First.Length] + " " + middle + Last[key / First.Length];
        }
    }
}
