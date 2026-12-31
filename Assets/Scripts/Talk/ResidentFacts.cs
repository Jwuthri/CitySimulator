using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Haven
{
    // What can trouble a resident, worst first. Saves keep the number, so add
    // new ones at the end.
    internal enum Worry { None,Homeless,Arrears,Work,Seat,Water,Power,Road,Rent,Mortgage,Health,Commute,Pollution,Clinic,Park,School,Traffic }
    internal enum Since { Unknown,Solved,Better,Same,Worse }

    // Everything one resident can know, read from the simulation when a talk
    // starts and again at each question. The built-in answers and every AI
    // provider work from this sheet and from nothing else.
    internal sealed class ResidentFacts
    {
        internal int id,day,age,zone,pay,pension,score;
        NeighborhoodStory story;
        internal string name,temper,doing,clock,job,workplace,trade,home,landlord,commute,change,area,areaChange,party;
        internal Citizen person;
        internal Household house;
        internal bool housed,works,parent,suburb;
        internal Tile place;
        internal int marketRent,tax,ticket,rentCap,evictAfter,propertyTax,people,areaRent;
        internal readonly List<(string role,string name,int age)> family=new(),friends=new();
        internal readonly List<string> news=new(),missing=new();
        internal ResidentMemory memory;
        internal bool Minor=>age<18;
        internal bool Infant=>age<2;
        // Only a grown-up knows what the home costs.
        internal bool KnowsMoney=>!Minor&&housed;
        internal string We=>house.Members>1?"we":"I";
        internal string Our=>house.Members>1?"our":"my";

        static readonly string[] tempers={"cheerful","blunt","shy","dry and ironic","anxious","warm"};
        internal static string Money(long v)=>(v<0?"−$":"$")+Math.Abs(v).ToString("N0",CultureInfo.InvariantCulture);
        static string Word(int score)=>score<35?"very poor":score<55?"poor":score<70?"fair":score<85?"good":"very good";
        internal static string Of(int n,string one,string many=null)=>n.ToString("N0",CultureInfo.InvariantCulture)+" "+(n==1?one:many??one+"s");

        internal static ResidentFacts Read(CitySim sim,int id,float hour,string doing=null){
            if(!sim.Anyone(id,out var c))return null;
            var market=sim.Homes;var state=sim.State;var rules=sim.Book.Policy;
            var f=new ResidentFacts{id=id,person=c,day=state.Day,age=c.Age,name=c.Name,works=c.HasJob,memory=sim.Remembered(id)};
            f.temper=tempers[Unity.Mathematics.math.hash(new Unity.Mathematics.uint2((uint)id,7121u))%tempers.Length];
            f.clock=$"{(int)hour%24:00}:{(int)(hour*60)%60:00}";
            f.doing=doing??c.Activity(hour);
            f.housed=market.Person(id,out _,out f.house);
            ref var h=ref f.house;
            long address=market.Residence(id);
            var quote=market.QuoteAt(address);
            f.suburb=address>0;
            f.place=address<0?sim.Tiles[(int)(-1-address)]:default;
            if(f.suburb&&sim.Region is {} g){
                f.place=g.Building(c.Home);
                f.place.park=g.Connected(c.Home,Kind.Park)>=0;f.place.health=g.Connected(c.Home,Kind.Clinic)>=0;f.place.education=g.Connected(c.Home,Kind.School)>=0;
            }
            f.home=Title(sim,address);
            f.zone=market.MarketZone(address);f.area=sim.Region!=null?market.AddressLabel(address):sim.NeighborhoodName(f.zone);
            f.marketRent=quote.Rent*(1+h.ExtraUnits);
            f.job=c.Occupation;f.pay=c.Salary;
            long work=c.HasJob?market.Workplace(id):0;
            var firm=work<0?sim.Business((int)(-1-work)):default;
            f.workplace=firm.Name??Title(sim,work);f.trade=firm.Trade?.ToLowerInvariant();
            if(c.Age>=65)f.pension=880+c.IncomeTier*535;
            if(f.housed&&!h.Owner&&!h.Homeless&&h.Unit>0){
                int owner=sim.Book.Landlord(Flat.Key(address,h.Unit-1));
                f.landlord=owner<0?HousingBook.Name(owner):owner>0?sim.NameOf(owner):null;
            }
            f.commute=c.Commute==0||!c.HasJob&&c.School<0?null:c.UsesTransit?c.LegCount==0?"the "+c.Mode.ToLowerInvariant():Mayor.CommuteService(c)+(c.Travel==TravelMode.Bus||Mayor.CommuteService(c).StartsWith("Bus")?"":" "+c.Mode.ToLowerInvariant()):
                c.Travel==TravelMode.Walk?"on foot":c.Travel==TravelMode.Bicycle?(c.Mode=="Bicycle"?"by bicycle":"by e-scooter"):"by "+c.Mode.ToLowerInvariant();
            f.change=Mayor.CommuteNote(c);
            f.tax=state.Rates.For(f.place);f.rentCap=rules.rentCap;f.evictAfter=sim.Book.EvictAfter;f.propertyTax=rules.propertyTax;
            f.ticket=!c.UsesTransit?-1:state.TransitPass?0:TicketPrice.For(c.PayingService(state.BusTariffs),state.BusTariffs);
            f.party=CivicLife.Party(state.civic.party);
            f.ReadPeople(sim);f.ReadPlace(sim);
            f.score=c.Happiness;
            return f;
        }
        static string Title(CitySim sim,long address)=>address==0?null:address>0?sim.Homes.AddressLabel(address):
            // A building without a name on the Paris map only has its use.
            Mayor.SearchTitle((int)(-1-address),sim.Tiles[(int)(-1-address)]) switch{
                "Apartments"=>"an apartment building","Shops"=>"a shop","Workshops"=>"a workshop",var name=>name};

        void ReadPeople(CitySim sim){
            var kin=sim.Family(id);
            void Kin(string role,int other){
                if(other==0||!sim.Anyone(other,out var c))return;
                family.Add((role,c.Name,c.Age));
                parent|=role=="child"&&c.Age<18;
            }
            Kin("spouse",kin.Spouse);Kin("parent",kin.Parent);Kin("parent",kin.OtherParent);
            Kin("child",kin.FirstChild);Kin("child",kin.SecondChild);
            var ties=new SocialTie[4];
            int count=sim.Relations(id,ties);
            for(int i=0;i<count;i++)
                if(ties[i].Other!=kin.Spouse&&sim.Anyone(ties[i].Other,out var c)&&!family.Exists(p=>p.name==c.Name))
                    friends.Add((ties[i].Label.ToLowerInvariant(),c.Name,c.Age));
        }

        void ReadPlace(CitySim sim){
            var t=place;
            if(!t.water)missing.Add("running water");
            if(!t.power)missing.Add("electricity");
            if(!t.connected)missing.Add("a street connection");
            if(!t.health)missing.Add("a clinic");
            if(!t.park)missing.Add("a park");
            if(!t.education)missing.Add("a school");
            story=sim.StoryIn(zone);
            var past=sim.NeighborhoodHistory(zone);
            if(past.Count>0){
                var now=past[^1];people=now.people;areaRent=now.rent;
                var then=past.FindLast(p=>p.day<=now.day-360);
                if(then.day==0)then=past[0];
                var parts=new List<string>();
                void Change(string what,int a,int b){
                    int percent=a<=0?0:(int)Math.Round((b-a)*100.0/a);
                    if(Math.Abs(percent)>=5&&percent<=300)parts.Add(what+(percent>0?" up ":" down ")+Math.Abs(percent)+"%");
                }
                if(now.day>then.day&&!Minor){
                    Change("rents",then.rent,now.rent);Change("home prices",then.price,now.price);Change("residents",then.people,now.people);
                    if(now.closed>then.closed)parts.Add(Of(now.closed-then.closed,"more closed business","more closed businesses"));
                    if(parts.Count>0)areaChange="since day "+then.day+": "+string.Join(", ",parts);
                }
            }
            // The Gazette is for grown-ups. Stories about this neighborhood come first.
            if(Minor)return;
            int last=0;
            for(int pass=0;pass<2;pass++)foreach(var s in sim.State.civic.paper??Array.Empty<CityStory>()){
                if(news.Count==3)return;
                bool local=s.location>0&&s.location<=sim.Tiles.Length&&sim.NeighborhoodOf(s.location-1)==zone;
                if(s.day<=day-30||s.day>day||local!=(pass==0)||pass==1&&s.location>0)continue;
                // One story per address, and no hints for the player after the dot.
                if(s.location>0&&s.location==last)continue;
                last=s.location;
                news.Add("Day "+s.day+": "+Clean(s.title,90)+". "+Clean((s.body??"").Split('·')[0],160));
            }
        }

        // ---- Problems --------------------------------------------------
        // One number per problem, higher is worse, so that a later talk can
        // tell whether it got better.
        internal int Level(Worry w)=>w switch{
            Worry.Homeless=>housed&&house.Homeless?1:0,
            Worry.Arrears=>Minor||!housed?0:Math.Max(house.Arrears,house.Missed),
            Worry.Work=>person.SeekingWork?1:0,
            Worry.Seat=>age>=6&&age<18&&person.School<0?1:0,
            Worry.Water=>place.water?0:1,Worry.Power=>place.power?0:1,Worry.Road=>place.connected?0:1,
            Worry.Rent=>KnowsMoney&&!house.Owner&&!house.Homeless?house.Burden:0,
            Worry.Mortgage=>KnowsMoney&&house.Owner&&house.Mortgage>0?house.Burden:0,
            Worry.Health=>100-person.Health,
            Worry.Commute=>person.HasJob||person.School>=0?person.Commute:0,
            Worry.Pollution=>place.pollution,Worry.Traffic=>place.traffic,
            Worry.Clinic=>place.health?0:1,Worry.Park=>place.park?0:1,
            Worry.School=>(parent||Minor)&&!place.education?1:0,
            _=>0
        };
        // The same limits as the happiness panel and the housing market.
        internal bool Is(Worry w){
            int limit=w switch{Worry.Rent=>30,Worry.Mortgage=>30,Worry.Health=>45,Worry.Commute=>35,Worry.Pollution=>22,Worry.Traffic=>36,_=>0};
            return w!=Worry.None&&Level(w)>limit;
        }
        internal static readonly Worry[] Worries=(Worry[])Enum.GetValues(typeof(Worry));
        internal Worry Worst{get{foreach(var w in Worries)if(Is(w))return w;return Worry.None;}}
        internal string Measure(Worry w,int level)=>w switch{
            Worry.Rent=>level+"% of "+Our+" income",Worry.Mortgage=>level+"% of "+Our+" income",
            Worry.Arrears=>Money(level)+" behind",Worry.Commute=>level+" minutes",_=>null};
        internal static string Subject(Worry w)=>w switch{
            Worry.Homeless=>"having no home",Worry.Arrears=>"the unpaid bills",Worry.Work=>"finding work",Worry.Seat=>"having no school place",
            Worry.Water=>"the water supply",Worry.Power=>"the power supply",Worry.Road=>"the street connection",Worry.Rent=>"the rent",
            Worry.Mortgage=>"the mortgage",Worry.Health=>"my health",Worry.Commute=>"the long trip",Worry.Pollution=>"the dirty air",
            Worry.Clinic=>"having no clinic nearby",Worry.Park=>"having no park nearby",Worry.School=>"having no school nearby",
            Worry.Traffic=>"the traffic",_=>"life here"};
        internal Since Compare(Worry w,int before){
            if(w==Worry.None||before<=0)return Since.Unknown;
            int now=Level(w);
            return !Is(w)?Since.Solved:now*100L<=before*90L?Since.Better:now*100L>=before*110L?Since.Worse:Since.Same;
        }

        // ---- The sheet -------------------------------------------------
        // A promise is the player's own text. It goes only to the provider
        // that the player typed it to, or stays on this Mac. -1 lists them all.
        internal string Sheet(int via=-1){
            var s=new StringBuilder(1200);
            void Line(string key,string text){if(!string.IsNullOrEmpty(text))s.Append(key).Append(": ").Append(text).Append('\n');}
            var c=person;ref var h=ref house;
            Line("Name",name);
            Line("Age",age+(Minor?", a child":age>=65?", a pensioner":""));
            Line("Temperament",temper);
            Line("Right now",doing+", "+clock+" on day "+day);
            if(age<6)Line("Days","at home, too young for school");
            else if(Minor)Line("School",c.School>=0?"goes to school":"has no school place");
            else if(age>=65)Line("Work","retired, with a pension of "+Money(pension)+" a month");
            else if(works)Line("Work",job+(workplace==null?"":" at "+workplace+(trade==null?"":" ("+trade+")"))+", paid "+Money(pay)+" a month before tax");
            else Line("Work","no job, looking for one"+(c.Career.LayoffDay>0?", laid off on day "+c.Career.LayoffDay:""));
            if(housed&&h.Homeless)Line("Home","none, lost the last home and lives in temporary lodging");
            else if(!KnowsMoney)Line("Home",(housed?h.Owner?"the family owns ":"the family rents ":"lives in ")+home);
            else if(h.Owner)Line("Home","owns a home in "+home+", worth "+Money(h.Price)+(h.Mortgage>0?", mortgage "+Money(h.Mortgage)+" a month with "+Money(h.Debt)+" left to pay":", with no mortgage")+
                ", housing costs "+h.Burden+"% of household income after tax");
            else Line("Home","rents in "+home+" for "+Money(h.Rent)+" a month, "+h.Burden+"% of household income after tax"+(landlord==null?"":", landlord "+landlord)+
                (h.MonthsLeft>0?", "+Of(h.MonthsLeft,"month")+" left on the lease":"")+", a new lease here costs "+Money(marketRent));
            if(KnowsMoney){
                Line("Household",Of(h.Members,"person","people")+", "+h.Workers+" with a job, "+Money(h.NetIncome)+" a month after tax"+(h.Benefit>0?" including "+Money(h.Benefit)+" in benefits":""));
                Line("Savings",Money(h.Savings));
                Line("Left over each month",Money(h.Balance));
                if(h.Arrears>0||h.Missed>0)Line("Behind on bills",Money(h.Arrears)+(h.Missed>0?", missed "+Of(h.Missed,"month")+" in a row, and "+(h.Owner?"foreclosure":"eviction")+" comes after "+(h.Owner?6:evictAfter):""));
            }else if(housed)Line("Money at home",h.Insecure||h.Burden>30?"tight":"fine");
            Line(Minor?"Way to school":"Commute",commute==null?null:commute+", "+Of(c.Outbound,"minute")+" out and "+Of(c.ReturnTime,"minute")+" back"+(change==null?"":". "+change));
            Line("Health",Word(c.Health)+", "+c.Health+" of 100");
            Line("Happiness",Word(score)+", "+score+" of 100");
            string People(List<(string role,string name,int age)> list){
                var parts=new List<string>();
                foreach(var p in list)parts.Add(p.name+" ("+p.role+", "+p.age+")");
                return string.Join(", ",parts);
            }
            Line("Family",family.Count>0?People(family):"nobody on record");
            Line("Friends",friends.Count>0?People(friends):"no regular contacts");
            Line("Neighborhood",area+(people>0?", "+Of(people,"resident")+(Minor?"":", average rent "+Money(areaRent)):""));
            Line("Neighborhood change",areaChange);
            if(!Minor){
                Line("Neighborhood character",story.identity==null?null:story.identity+(story.stage==null?"":". "+story.stage));
                Line("Rent protest near home",story.demand==null?null:Of(story.protesters,"resident marches","residents march")+", they say: "+story.demand+(story.answer>ProtestAnswer.None?". "+CitySim.AnswerText(story.answer):""));
            }
            Line("Missing near home",missing.Count>0?string.Join(", ",missing):"nothing, there is a park, a clinic and a school");
            // The suburbs are not measured street by street.
            if(!suburb)Line("Air near home",place.pollution>22?"dirty":"fine");
            if(!suburb)Line("Traffic near home",place.traffic>36?"heavy":"fine");
            foreach(string item in news)Line("Gazette",item);
            if(!Minor){
                Line("City taxes",tax+"% income tax"+(KnowsMoney?", "+Money(h.Tax)+" a month for this household":"")+
                    (KnowsMoney&&h.Owner&&propertyTax>0?", property tax "+(propertyTax/10f).ToString("0.0",CultureInfo.InvariantCulture)+"% a year":""));
                if(KnowsMoney&&!h.Owner&&!h.Homeless)Line("Rent rules",rentCap>0?"a sitting tenant's rent can rise "+rentCap+"% at most":"no limit on rent increases");
            }
            if(ticket>=0)Line("Transit fare",ticket==0?"free":Money(ticket)+" a trip");
            Line("City hall",party+" is in power");
            var w=Worst;
            Line("Biggest worry",w==Worry.None?"none":Subject(w));
            Line("View of the mayor",View);
            foreach(string line in Recall(via))Line("Remembers",line);
            return s.ToString();
        }
        internal string View=>Is(Worry.Homeless)||Is(Worry.Arrears)||score<45?"disappointed":Worst==Worry.None&&score>=65?"satisfied":"mixed";
        internal IEnumerable<string> Recall(int via=-1){
            string After(Worry w,int before)=>Compare(w,before) switch{
                Since.Solved=>"solved now",Since.Better=>"better now"+Now(w),Since.Worse=>"worse now"+Now(w),Since.Same=>"no change yet",_=>"not known"};
            string Now(Worry w)=>Measure(w,Level(w)) is string m?", "+m:"";
            var told=(Worry)memory.worry;
            if(told!=Worry.None)yield return "told the mayor on day "+memory.told+" about "+Subject(told)+(Measure(told,memory.level) is string m?", then "+m:"")+". Since then: "+After(told,memory.level);
            foreach(var p in memory.promises??Array.Empty<TalkPromise>())
                yield return "the mayor made a promise on day "+p.day+" about "+Subject((Worry)p.worry)+(p.level>0&&Measure((Worry)p.worry,p.level) is string m?", then "+m:"")+(via<0||p.via==via?", in these words: “"+Clean(p.text,TalkPromise.Most)+"”":"")+". Since then: "+After((Worry)p.worry,p.level);
        }

        // Every number in a text must be on the sheet, or in the words it answers.
        static readonly Regex numbers=new Regex(@"\d[\d,]*(?:\.\d+)?");
        internal bool Grounded(string text,string question=""){
            var known=new HashSet<string>();
            string Plain(string n)=>n.TrimEnd(',').Replace(",","");
            foreach(Match m in numbers.Matches(Sheet()+"\n"+question))known.Add(Plain(m.Value));
            foreach(Match m in numbers.Matches(text))if(!known.Contains(Plain(m.Value)))return false;
            return true;
        }

        // Plain text from outside the game: no tags, no control or hidden
        // direction characters, one line, a fixed length.
        internal static string Clean(string s,int most){
            if(string.IsNullOrEmpty(s))return "";
            if(s.Length>8000)s=s[..8000];
            var b=new StringBuilder(s.Length);
            foreach(char ch in s){
                var kind=char.GetUnicodeCategory(ch);
                if(kind==UnicodeCategory.Format||ch=='*'||ch=='`')continue;
                b.Append(char.IsControl(ch)||char.IsWhiteSpace(ch)?' ':ch);
            }
            s=b.ToString();
            // A tag inside a tag leaves another one behind.
            for(int n=0;n<8;n++){
                string next=Regex.Replace(s,@"</?[a-zA-Z][^<>]*>","");
                if(next==s)break;
                s=next;
            }
            s=Regex.Replace(s.Replace('<','‹').Replace('>','›')," {2,}"," ").Trim();
            if(s.Length<=most)return s;
            // Stop at the last full sentence when there is one.
            int cut=s.LastIndexOfAny(new[]{'.','!','?'},most-1);
            if(cut>most/2)return s[..(cut+1)];
            if(char.IsHighSurrogate(s[most-2]))most--;
            return s[..(most-1)].TrimEnd()+"…";
        }
    }
}
