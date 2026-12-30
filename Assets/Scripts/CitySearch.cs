using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;


namespace Haven
{
    // A concession in an existing retail lot. Its address survives saves and
    // schedule regeneration. Only the stay, never a walk or shift, is a meal.
    static class CityPlaces
    {
        internal const string Restaurant="McDonald's";
        internal static bool DiningLot(int lot,Tile t)=>t.kind==Kind.Shops && t.design<=1 &&
            t.level>0 && t.build==0 && t.lotParent==0 && unchecked((uint)lot*2654435761u)<0x30000000 &&
            // The next tenant brings its own trade.
            (t.brand==0 || t.brand==Grid.StyleSeed(lot%Grid.N,lot/Grid.N));
        internal static bool Dining(Citizen c,float hour,Tile[] tiles){
            var visit=c.CurrentOuting(hour);
            int minute=((int)(hour*60)+1440)%1440;
            return visit.Shopping && minute>=visit.Start && minute<visit.End && DiningLot(visit.Lot,tiles[visit.Lot]);
        }
    }

    // Interpret a conjunction of person terms, an optional activity and a
    // current place. Keep unknown words as constraints so typos don't broaden it.
    internal sealed class CityQuery
    {
        readonly List<string> terms=new List<string>(),place=new List<string>();
        readonly bool people,buildings;
        readonly int id=-1;
        readonly string activity;
        readonly string phrase;
        readonly Dictionary<string,string> normalized=new Dictionary<string,string>();
        readonly Dictionary<string,bool> jobMatches=new Dictionary<string,bool>();
        internal bool ExactName(Citizen c)=>terms.Count>=2&&Clean(c.Name).Trim()==phrase;
        internal bool Live=>activity!=null||place.Count!=0;
        internal bool SearchPeople=>!buildings&&(people||terms.Count!=0||id>0||Live);
        internal bool SearchLots=>!people&&!Live&&(terms.Count!=0||buildings);

        static string Clean(string input){
            var b=new StringBuilder();
            foreach(char c in input.ToLowerInvariant().Normalize(NormalizationForm.FormD)){
                if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark||c=='\''||c=='’')continue;
                b.Append(char.IsLetterOrDigit(c)?c:' ');
            }
            return b.ToString();
        }

        static readonly Regex AgeFilter=new Regex(@"(?i)(?:^|\s)age:([0-9]{1,3})-([0-9]{1,3})(?=\s|$)");
        readonly int minimum,maximum=int.MaxValue;
        internal static bool ValidAge(string input){
            var age=AgeFilter.Match(input);
            if(!age.Success)return !input.Contains(":");
            int max=int.Parse(age.Groups[2].Value);
            return int.Parse(age.Groups[1].Value)<=max&&max<=125&&!input.Remove(age.Index,age.Length).Contains(":");
        }

        internal CityQuery(string input){
            var age=AgeFilter.Match(input);
            if(age.Success&&ValidAge(input)){
                minimum=int.Parse(age.Groups[1].Value);maximum=int.Parse(age.Groups[2].Value);
                people=true;input=input.Remove(age.Index,age.Length);
            }
            var target=terms;
            foreach(string word in Clean(input).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){
                switch(word){
                    case "find":case "show":case "me":case "all":case "the":case "who":case "are":
                    case "currently":case "now":case "right":case "please":case "les":case "tous":
                    case "trouve":case "qui":case "maintenant":case "id":continue;
                    case "people":case "person":case "resident":case "residents":people=true;continue;
                    case "building":case "buildings":case "lot":buildings=true;continue;
                    case "at":case "in":case "chez":case "au":target=place;continue;
                    case "eating":case "dining":case "mangent":case "mange":activity="eating";continue;
                    case "working":case "travaillent":activity="working";continue;
                    case "sleeping":case "shopping":case "walking":activity=word;continue;
                    case "macdo":case "mcdo":case "macdonald":case "macdonalds":case "mcdonald":
                    case "mcdonalds":case "restaurant":case "restaurants":target.Add("mcdonalds");continue;
                    case "ingenieurs":case "ingenieur":case "engineers":target.Add("engineer");continue;
                }
                if(int.TryParse(word,out int number)){id=number;continue;}
                target.Add(word);
            }
            phrase=string.Join(" ",terms);
        }

        static bool Has(string text,string word)=>text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0;
        internal bool Person(Citizen c){
            if(c.Age<minimum||c.Age>maximum||id>=0&&id!=c.Id)return false;
            if(terms.Count==0)return true;
            string job=c.Occupation;
            if(!jobMatches.TryGetValue(job,out bool match)){
                match=true;
                foreach(var word in terms){
                    if(Has(job,word)||word.Length>2&&word.EndsWith("s",StringComparison.Ordinal)&&Has(job,word.Substring(0,word.Length-1)))continue;
                    match=false;break;
                }
                jobMatches[job]=match;
            }
            if(match)return true;
            foreach(var word in terms)
                if(!Names.Matches(c.Id,word)&&!Has(job,word))return false;
            return true;
        }

        internal bool Lot(int lot,string title,string kind,bool location=false){
            if(!location&&id>=0&&id!=lot)return false;
            if(!normalized.TryGetValue(title,out string label))normalized[title]=label=Clean(title);
            foreach(var word in location?place:terms){
                if(!Has(kind,word)&&!Has(label,word))return false;
            }
            return true;
        }

        internal bool Present(Citizen c,float hour,Tile[] tiles,int lot,bool traveling){
            if(place.Count>0){
                if(traveling)return false;
                if(place.Count==1&&place[0]=="home"){if(lot!=c.Home)return false;}
                else if(place.Count==1&&place[0]=="work"){if(lot!=c.Work||!c.Working((int)(hour*60)))return false;}
                else if(!Lot(lot,Mayor.SearchTitle(lot,tiles[lot]),BuildingNames.Category(tiles[lot]),true))return false;
            }
            switch(activity){
                case "eating":return CityPlaces.Dining(c,hour,tiles)||!traveling&&lot==c.Home&&c.Activity(hour).StartsWith("Having ",StringComparison.Ordinal);
                case "working":return !traveling&&lot==c.Work&&c.Working((int)(hour*60));
                case "sleeping":return c.Activity(hour)=="Sleeping";
                case "shopping":return c.Activity(hour)=="Shopping"&&!CityPlaces.Dining(c,hour,tiles);
                case "walking":return c.OutingTrip(hour,out _,out _,out _)||traveling&&c.ForTrip(hour).Travel==TravelMode.Walk;
                default:return true;
            }
        }
    }
}
