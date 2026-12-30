using System;

namespace Haven
{
    public enum LetterTopic { Road,Power,Water,Park,Clinic,School }

    [Serializable]
    public struct FamilyBalance
    {
        public int day,person,household,savings,equity,arrears,received;
        public string name;
        public long assets;
    }

    [Serializable]
    public struct ResidentLetter
    {
        public int author,home,opened,clearDays;
        public string signature;
        public LetterTopic issue;

        internal static bool Missing(LetterTopic issue,in Tile t)=>issue switch{
            LetterTopic.Road=>!t.connected,
            LetterTopic.Power=>!t.power,
            LetterTopic.Water=>!t.water,
            LetterTopic.Clinic=>!t.health,
            LetterTopic.School=>!t.education,
            _=>!t.park
        };
        internal string Request=>issue switch{
            LetterTopic.Road=>"Our street is cut off. Please reconnect us.",
            LetterTopic.Power=>"Can we count on the lights staying on?",
            LetterTopic.Water=>"Our taps run dry. Can you check the supply?",
            LetterTopic.Clinic=>"We need a clinic serving this street.",
            LetterTopic.School=>"Could a school serve our end of town?",
            _=>"We need a park close to home."
        };
    }

    [Serializable]
    public struct CityCharter
    {
        public bool signed;
        public int start,chapter,stamp,winsAtStart,lettersAtStart,streak;
        public int finish,finalPopulation,finalApproval,finalBalance;
        // A zero baseline keeps the original thresholds for older campaigns.
        public int foundingPopulation,foundingJobs,earlyVote;
        internal int BlockTarget=>Math.Clamp(foundingPopulation/10,24,240);
        internal int JobTarget=>Math.Max(20,foundingJobs-foundingJobs/10);
        internal int StreetTarget=>Math.Max(50,foundingPopulation-foundingPopulation/10);
        internal int FinalTarget=>Math.Max(100,StreetTarget);
        internal static CityCharter Proposal(CityStats s)=>new CityCharter{
            foundingPopulation=s.Population,foundingJobs=s.Employed
        };
        public int[] completed;
        internal const int Last=7;
        internal bool Running=>signed&&chapter<Last;
        internal static readonly string[] Titles={
            "The first block","A working street","Letters to the mayor","The ballot box",
            "A second life","Below the streets","A lasting city"
        };
        internal string Goal(int stage)=>stage switch{
            0=>$"House {BlockTarget:N0} residents with power and water near shops.",
            1=>$"Fill {JobTarget:N0} jobs and house {StreetTarget:N0} residents.",
            2=>"Resolve a letter or give 75% of residents park access.",
            3=>"Win an election after signing the charter.",
            4=>"Repair a property or reach 30% home ownership.",
            5=>"Run a local line entirely underground.",
            _=>$"Hold {FinalTarget:N0} residents, majority approval and balanced accounts for 3 months."
        };
        internal bool Advance(int day,CityStats stats,int approval,int wins,int resolved,int nearRetail,
            bool repaired,MarketReport market,int tunnels,int balance){
            if(!Running||day%30!=0||day<=stamp)return false;
            stamp=day;
            if(chapter==6)streak=stats.Population>=FinalTarget&&approval>50&&balance>=0?streak+1:0;
            bool met=chapter switch{
                0=>nearRetail>=BlockTarget,
                1=>stats.Employed>=JobTarget&&stats.Population>=StreetTarget,
                2=>resolved>lettersAtStart||stats.Population>0&&stats.ParkCoverage>=75,
                3=>wins>winsAtStart,
                4=>repaired||market.Households>0&&100L*market.Owners>=30L*market.Households,
                5=>tunnels>0,
                _=>streak>=3
            };
            if(!met)return false;
            // CityState snapshots share immutable arrays with background saves.
            var dates=new int[Last];
            if(completed!=null)Array.Copy(completed,dates,Math.Min(Last,completed.Length));
            dates[chapter++]=day;completed=dates;
            if(chapter==Last){
                finish=day;finalPopulation=stats.Population;finalApproval=approval;finalBalance=balance;
            }
            return true;
        }
    }

    public sealed partial class CityState
    {
        public CityCharter charter;
        internal bool CanCallVote=>!Insolvent&&charter.Running&&charter.chapter==3&&charter.earlyVote==0&&
            civic.wins==charter.winsAtStart&&civic.due>Day+60&&civic.pledge!=0;
        internal bool CallVote(){
            if(!CanCallVote)return false;
            charter.earlyVote=civic.due=Day+60;
            CivicLife.Add(ref civic.paper,Day,"Council calls an early election",
                $"Vote on day {civic.due}. The existing pledge stands.");
            return true;
        }
        public ResidentLetter letter;
        public FamilyBalance[] lineage;
        public int lettersResolved;
        // Wholesale materials are cheaper in a slump. A renewed mandate
        // unlocks a second discount financed by the regional renewal fund.
        internal int RenewalDiscount=>!charter.Running?0:
            (economy.phase==2?15:0)+(civic.wins>charter.winsAtStart&&!civic.lost?20:0);
    }

    public sealed partial class CitySim
    {
        internal void SignCharter(){
            if(State.charter.signed||State.Insolvent)return;
            ref var c=ref State.charter;
            c=CityCharter.Proposal(operating);
            c.signed=true;c.start=c.stamp=State.Day;
            c.winsAtStart=State.civic.wins;c.lettersAtStart=State.lettersResolved;
            CivicLife.Add(ref State.civic.paper,State.Day,"Council signs the city charter",c.Goal(0));
        }

        // Keep one published case at a time. Resolve against the same person
        // at the same address for a full week, longer than a rotating outage.
        void Letters(){
            int day=State.Day;
            ref var file=ref State.letter;
            ref var paper=ref State.civic.paper;
            if(file.author>0){
                if(!TryCitizen(file.author,out var c)||c.Home!=file.home||Tiles[file.home].kind!=Kind.Homes){
                    CivicLife.Add(ref paper,day,"Letter closed after a change of address",file.signature+"   ·   No service credit",file.home);
                    file=default;
                }else{
                    file.clearDays=ResidentLetter.Missing(file.issue,Tiles[file.home])?0:file.clearDays+1;
                    if(file.clearDays>=7){
                        State.lettersResolved++;
                        CivicLife.Add(ref paper,day,file.signature+" reports a week of service",file.issue+"   ·   Letter from day "+file.opened+" resolved",file.home);
                        file=default;
                    }
                }
                return;
            }
            if(day%7!=3||living==0)return;
            // Rotate a bounded sample, including on large imported maps.
            int sample=Math.Min(living,64);
            for(int i=0;i<sample;i++){
                var c=residents[(int)(((long)day*7919+(long)i*living/sample)%living)];
                if(c.Age<18)continue;
                ref var t=ref Tiles[c.Home];
                LetterTopic issue;
                if(!t.connected)issue=LetterTopic.Road;
                else if(!t.power)issue=LetterTopic.Power;
                else if(!t.water)issue=LetterTopic.Water;
                else if(!t.park)issue=LetterTopic.Park;
                else if(!t.health)issue=LetterTopic.Clinic;
                else if(!t.education)issue=LetterTopic.School;
                else continue;
                file=new ResidentLetter{author=c.Id,home=c.Home,opened=day,signature=c.Name,issue=issue};
                CivicLife.Add(ref paper,day,"Letter from "+c.Name,file.Request,c.Home);
                return;
            }
        }

        internal (int people,int repaired) CharterBlocks()=>(operating.nearRetail,operating.repairedAddress-1);

        // This is a series of household snapshots. Succession changes the
        // unit of observation, so retain identities and never sum the balances.
        void ObserveFamily(){
            int id=State.civic.tracked;
            if(id<=0||!TryCitizen(id,out var c)||!TryHousehold(c,out var h))return;
            var old=State.lineage;
            int n=Math.Min(23,old?.Length??0);
            var next=new FamilyBalance[n+1];
            if(n>0)Array.Copy(old,0,next,1,n);
            next[0]=new FamilyBalance{day=State.Day,person=id,name=c.Name,household=h.Id,
                savings=h.Savings,equity=h.Equity,arrears=h.Arrears,received=Family(id).Inherited,
                assets=(long)h.Savings+h.Deposit+h.Escrow+h.Equity-h.Arrears};
            State.lineage=next;
        }

        void CharterDay(){
            Letters();
            if(State.Day%30==0)ObserveFamily();
            ref var path=ref State.charter;
            if(!path.Running||State.Insolvent||State.Day%30!=0)return;
            var blocks=path.chapter==0||path.chapter==4?CharterBlocks():(people:0,repaired:-1);
            var month=State.MonthlyAccounts[^1];
            if(path.Advance(State.Day,operating,State.civic.approval,State.civic.wins,State.lettersResolved,
                blocks.people,blocks.repaired>=0,Market,LocalTunnels,month.paid-month.service)){
                CivicLife.Add(ref State.civic.paper,State.Day,CityCharter.Titles[path.chapter-1]+" complete",
                    path.Running?path.Goal(path.chapter):"All seven chapters passed. The city continues in free play.");
            }
        }
    }
}
