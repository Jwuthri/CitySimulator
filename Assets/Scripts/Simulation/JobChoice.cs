using Unity.Mathematics;

namespace Haven
{
    // What a job is worth to one person, in quarter blocks of commute. Lower
    // is better. Tastes come from the resident's ID, so nobody changes their
    // mind between two days and a reload needs no extra saved state.
    internal static class JobChoice
    {
        // Eight blocks closer, or 11 to 32 percent more pay, by taste.
        internal const int ClearlyBetter=32;
        // One look every half year is also the cooldown between two moves.
        internal const int LookEvery=180;
        const int SteadyMonth=0x1fffffff;

        // Vacancies carry their trade and raise, so a sample costs no tile or
        // report lookup. Lots fit 20 bits, raises come in steps of 5%.
        internal static int Pack(int lot,Kind kind,int raise)=>lot|(raise-CitySim.LowestPay)/5<<20|(int)kind<<24;
        internal static int Lot(int offer)=>offer&0xfffff;
        internal static int Raise(int offer)=>(offer>>20&15)*5+CitySim.LowestPay;
        internal static Kind Trade(int offer)=>(Kind)(offer>>24);

        // Percent on top of base pay, by the same rules as Citizen.Salary.
        // A new trade restarts training, so an experienced worker loses pay.
        internal static int Pay(in Citizen c,Kind trade,int raise){
            int grade=trade==c.Career.Field?c.Grade:0;
            return raise+grade*3+(trade==Kind.Industry?5:trade==Kind.Clinic?(grade>0?25:5):0);
        }
        static uint Taste(in Citizen c)=>math.hash(new uint2((uint)c.Id,8237u));
        static int PerPercent(in Citizen c)=>1+(int)(Taste(c)%3);

        internal static int Cost(in Citizen c,int lot,Kind trade,int raise,int blocks){
            uint taste=Taste(c);
            // Factories start early and clinics rotate through the night.
            int shift=trade==Kind.Clinic?(int)(taste>>8)%13:trade==Kind.Industry?(int)(taste>>16)%9:0;
            return blocks*4+shift+(int)(math.hash(new uint2((uint)c.Id,(uint)lot))&7)-Pay(c,trade,raise)*PerPercent(c);
        }

        internal static bool Looks(in Citizen c,int day)=>c.Age>=18&&c.Age<65&&!c.Career.PlayerContract&&
            c.Career.Days==SteadyMonth&&c.ClinicAddress==0&&
            (math.hash(new uint2((uint)c.Id,5471u))%LookEvery+(uint)day)%LookEvery==0;
        // Positive for pay and negative for the commute. A layoff also stores
        // its address here, but always with a day, and hiring clears both.
        internal static int Reason(in Citizen c,int old,int payGain,int blocksSaved)=>
            payGain*PerPercent(c)>=blocksSaved*4?old+1:-old-1;
    }

    public partial struct Citizen
    {
        public string LastMove=>Work<0||Career.LayoffDay>0||Career.FormerJob==0?"":
            Career.FormerJob>0?"Left for better pay":"Left for a shorter commute";
    }
}
