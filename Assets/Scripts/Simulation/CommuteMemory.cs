using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace Haven
{
    internal enum TripTrouble : byte { None, LeftBehind, Packed, LongWait, SlowRoad, BetterTrip, Closed }

    // What a resident remembers of the main trip, in 16 bytes. Penalties are
    // perceived quarter-minutes, so one byte holds up to an hour.
    [StructLayout(LayoutKind.Explicit,Size=16)]
    internal struct CommuteMemory
    {
        // The compact save stores these two words. Zero is a resident with
        // no routine yet, which is also what an older save restores.
        [FieldOffset(0)] internal long Low;
        [FieldOffset(8)] internal long High;

        internal const byte Walk=1, Car=2, Bike=3, Taxi=4, Transit=5;
        [FieldOffset(0)] internal byte Habit;   // One of the above, or Transit + first service.
        [FieldOffset(1)] internal byte Place;   // Hash of the two addresses. A move starts afresh.
        // ponytail: two remembered services. A third displaces the mildest one.
        [FieldOffset(2)] internal byte OptionA;
        [FieldOffset(3)] internal byte GrudgeA;
        [FieldOffset(4)] internal byte OptionB;
        [FieldOffset(5)] internal byte GrudgeB;
        [FieldOffset(6)] internal byte Today;   // This day's trouble, folded in when the day completes.
        [FieldOffset(7)] internal TripTrouble Cause;
        [FieldOffset(8)] internal TripTrouble Last;
        [FieldOffset(9)] internal byte Streak;
        [FieldOffset(10)] internal TripTrouble Reason;
        [FieldOffset(11)] internal byte Count;
        [FieldOffset(12)] internal byte Notice; // Days left to show the reason.

        // Service index plus one. A refresh replaces today's failed leg,
        // but cannot change the detour being used for today's route search.
        [FieldOffset(13)] internal byte FailedLeg;
        [FieldOffset(14)] internal byte Detour;
        [FieldOffset(15)] internal byte DetourDays;

        internal bool Affected=>OptionA!=0||OptionB!=0||Detour!=0;
        internal int Penalty(int option)=>option==OptionA?GrudgeA:option==OptionB?GrudgeB:0;

        // Exactly once per completed day. The latest trip has 35% weight on
        // the current routine. Services left behind are forgiven at about 4%
        // a day, so their riders can return.
        internal void EndDay()
        {
            if(FailedLeg!=0){Detour=FailedLeg;DetourDays=4;}
            else if(DetourDays>0&&--DetourDays==0)Detour=0;
            FailedLeg=0;
            int bad=Today;
            var cause=Cause;
            Today=0;Cause=TripTrouble.None;
            if(Notice>0)Notice--;
            bool known=Habit!=0&&(Habit==OptionA||Habit==OptionB);
            Fold(ref OptionA,ref GrudgeA,bad);
            Fold(ref OptionB,ref GrudgeB,bad);
            if(bad>0&&Habit!=0){
                int first=bad*35/100;
                if(!known&&first>0){
                    if(GrudgeA<=GrudgeB){OptionA=Habit;GrudgeA=(byte)first;}
                    else {OptionB=Habit;GrudgeB=(byte)first;}
                }
                Streak=cause==Last?(byte)math.min(99,Streak+1):(byte)1;
                Last=cause;
            }else if(Penalty(Habit)==0){Streak=0;Last=TripTrouble.None;}
        }

        void Fold(ref byte option,ref byte grudge,int bad)
        {
            if(option==0)return;
            int next=option==Habit?(grudge*65+bad*35)/100:grudge-math.max(1,grudge/25);
            grudge=(byte)math.clamp(next,0,255);
            if(grudge==0)option=0;
        }

        internal void Switch(byte option,bool closed)
        {
            Reason=closed?TripTrouble.Closed:Streak>0?Last:TripTrouble.BetterTrip;
            Count=Streak;Notice=30;
            // Giving up on a service takes some weeks to forgive. Without
            // this the same riders try a full line again every fortnight.
            if(!closed){
                if(Habit==OptionA)GrudgeA=(byte)math.min(255,GrudgeA+20);
                else if(Habit==OptionB)GrudgeB=(byte)math.min(255,GrudgeB+20);
            }
            Habit=option;Streak=0;Last=TripTrouble.None;
        }

        internal void Record(int quarters,TripTrouble cause)
        {
            Today=(byte)math.clamp(quarters,0,255);
            Cause=Today==0?TripTrouble.None:cause;
        }

        internal string Explain(string option)
        {
            if(Notice==0)return null;
            string[] words={"","","two","three","four","five","six","seven","eight","nine","ten"};
            string many=Count<words.Length?words[Count]:"many";
            bool once=Count<=1;
            string Trips(string one,string more)=>once?" after a "+one:" after "+many+" "+more;
            return "Switched to "+option+(
                Reason==TripTrouble.LeftBehind?Trips("full departure","full departures"):
                Reason==TripTrouble.Packed?Trips("packed ride","packed rides"):
                Reason==TripTrouble.LongWait?Trips("long wait","long waits"):
                Reason==TripTrouble.SlowRoad?Trips("slow trip","slow trips"):
                Reason==TripTrouble.Closed?" when the old trip was cut":" for an easier trip");
        }
    }

    // One way to make the main trip. Cost is perceived tenths of a minute:
    // elapsed time plus walking, waiting, changes, fares and personal taste.
    internal struct TripOption
    {
        internal int Cost,Minutes,Board,Alight,Line;
        internal TravelMode Mode;
        internal byte Code,From,To;
        internal bool Atlas,Changes;
    }

    // Keep only the best option and the present routine while comparing.
    internal struct TripChoice
    {
        internal const int Margin=30, Never=int.MaxValue;
        internal TripOption Best,Usual;
        internal CommuteMemory Memory;

        internal static TripChoice Start(CommuteMemory memory)
        {
            var t=new TripChoice{Memory=memory};
            t.Best.Cost=t.Usual.Cost=Never;
            return t;
        }

        internal void Offer(TripOption o)
        {
            o.Cost+=Memory.Penalty(o.Code)*10/4;
            if(o.Cost<Best.Cost)Best=o;
            if(o.Code==Memory.Habit&&o.Cost<Usual.Cost)Usual=o;
        }

        // A routine lasts until another trip is better by a clear margin on
        // one of this resident's review days. Edits never change it, so
        // a refresh or reload cannot count as another day.
        internal TripOption Decide(bool advance,bool review)
        {
            if(Memory.Habit==0){
                if(advance)Memory.Habit=Best.Code;
                return Best;
            }
            bool closed=Usual.Cost==Never;
            if(!closed&&(!advance||!review||Best.Code==Memory.Habit||Best.Cost+Margin>=Usual.Cost))return Usual;
            if(advance)Memory.Switch(Best.Code,closed);
            return Best;
        }
    }
}
