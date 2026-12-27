using System;
using Unity.Entities;

namespace Haven
{
    public enum TravelMode : byte { Home, Walk, Car, Bus, Metro, Train }

    /// <summary>A resident's current schedule, as used by the household, labor and transit systems.</summary>
    [Serializable]
    public struct Citizen
    {
        public int Id, Home, Work, School, Park, BirthDay;
        public int Age, Health, Leisure, Happiness;
        // Keep the neighborhood input before the ledger computes the building
        // average. These derived values are regenerated when a city is loaded.
        public byte LocalMood;
        public sbyte Outlook;
        public int BaseMood => (LocalMood*6+Health*2+Leisure*2)/10;
        public int TravelPenalty => Commute>20?(Commute-20)/3:0;
        public int OpportunityPenalty => Age>=18&&Age<65&&Work<0?16:Age>=6&&Age<18&&School<0?11:0;
        public int MoodScore => Unity.Mathematics.math.clamp(BaseMood-OpportunityPenalty-TravelPenalty+Outlook,0,100);
        internal int Booking, OutMinutes, HomeMinutes;
        public int Outbound => OutMinutes>0 ? OutMinutes : Commute;
        public int ReturnTime => HomeMinutes>0 ? HomeMinutes : Commute;
        public int Commute, StartMinute, EndMinute, Board, Alight, Line;
        public TravelMode Travel;
        public bool AtlasRail; // Distinguishes the regional network's subway from the local metro.
        internal byte RailFrom, RailTo;
        internal byte HealthGoal, LeisureGoal;
        public Kind Employer;
        public int IncomeTier;
        public string Income => IncomeTier == 1 ? "Low" : IncomeTier == 3 ? "High" : "Middle";
        public string Name => Names.FullName(Id);
        public string Stage => Age < 18 ? "Child" : Age < 65 ? "Adult" : "Senior";
        public string Mode => Travel == TravelMode.Car ? "Car" : Travel == TravelMode.Bus ? "Bus" :
            Travel == TravelMode.Metro ? "Metro" : Travel == TravelMode.Train ? "Train" :
            Travel == TravelMode.Walk ? "Walk" : "Home";
        public string Occupation
        {
            get
            {
                if (Age < 6) return "Preschooler";
                if (Age < 18) return School >= 0 ? "Student" : "Needs a school";
                if (Age >= 65) return "Retired";
                if (Work < 0) return "Seeking work";
                int type = (int)((uint)Id * 397u % 6);
                if (Employer == Kind.Industry)
                    return type == 0 ? "Machinist" : type == 1 ? "Engineer" : type == 2 ? "Technician" :
                        type == 3 ? "Welder" : type == 4 ? "Quality inspector" : "Dispatcher";
                return type == 0 ? "Baker" : type == 1 ? "Shopkeeper" : type == 2 ? "Accountant" :
                    type == 3 ? "Barista" : type == 4 ? "Designer" : "Office manager";
            }
        }

        public string Need => Health < 55 ? "Healthcare" : Age >= 6 && Age < 18 && School < 0 ? "School" :
            Age >= 18 && Age < 65 && Work < 0 ? "A job" : Commute >= 45 ? "Shorter commute" :
            Leisure < 55 ? "Recreation" : Happiness < 55 ? "Better housing" : "Content";

        int Daytime => Work >= 0 ? Work : School >= 0 ? School : Park;
        static int Minute(float hour) => (int)(hour * 60f + 1440f) % 1440;

        public bool Trip(float hour, out int from, out int to, out float progress)
        {
            from = to = Home;
            progress = 0;
            if (Commute == 0 || Daytime < 0) return false;
            float minute = (hour * 60f + 1440f) % 1440f;
            if (minute >= StartMinute - Outbound && minute < StartMinute)
            {
                to = Daytime;
                progress = (minute - StartMinute + Outbound) / Outbound;
                return true;
            }
            if (minute < EndMinute || minute >= EndMinute + ReturnTime) return false;
            from = Daytime;
            progress = (minute - EndMinute) / ReturnTime;
            return true;
        }

        public int Destination(float hour)
        {
            int minute = Minute(hour);
            return Daytime >= 0 && minute >= StartMinute - Outbound && minute < EndMinute ? Daytime : Home;
        }

        public string Activity(float hour)
        {
            int minute = Minute(hour);
            if (Work == Home && minute >= StartMinute - Outbound && minute < EndMinute + ReturnTime)
                return minute < StartMinute ? "Walking downstairs" : minute < EndMinute ? "Working downstairs" : "Walking upstairs";
            if (Trip(hour, out _, out int to, out _))
                return to == Home ? "Heading home" : Work >= 0 ? "Going to work" : School >= 0 ? "Going to school" : "Going to the park";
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
    }

    // Compact persistent state. Daily routes and workplace descriptions are derived.
    [Serializable]
    public struct CitizenRecord
    {
        public int Id, Home, BirthDay, Work, Health, Leisure;
        internal CitizenRecord(Citizen person)
        {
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
