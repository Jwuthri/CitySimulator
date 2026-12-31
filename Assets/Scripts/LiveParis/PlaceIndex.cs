using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Haven
{
    internal sealed class PlaceIndex
    {
        internal sealed class Place
        {
            internal readonly LiveLocation city;
            internal readonly string name,key;
            internal readonly int kind;
            internal readonly Vector3 point;
            internal Place(LiveLocation city,string name,int kind,Vector3 point){
                this.city=city;this.name=name;this.kind=kind;this.point=point;
                key=Normalize(name);
            }
            internal string Category=>kind switch{
                0=>"Station",1=>"Stop",2=>"Shop",3=>"Food & drink",4=>"Workplace",5=>"Culture",
                6=>"Health",7=>"Park or square",8=>"Street",9=>"Neighborhood",10=>"Landmark",
                11=>"City center",13=>"Building",_=>"Coordinates"};
        }

        readonly List<Place> entries=new();
        static readonly string[] codes={"","sf","nyc","","","bcn","","ams"};
        internal PlaceIndex(string folder){
            foreach(var city in LiveLocation.Cities){
                if(city.Paris)continue;
                foreach(var p in ParisWalks.Places(folder,city.id))
                    entries.Add(new Place(city,p.name,p.kind,p.point));
            }
            foreach(string file in new[]{"MapLabels.tsv","BuildingNames.tsv"})
            foreach(string line in File.ReadLines(Path.Combine(folder,file))){
                var f=line.Split('\t');
                entries.Add(new Place(LiveLocation.Cities[int.Parse(f[0])-5],f[4],int.Parse(f[1]),
                    new Vector3(int.Parse(f[2]),0,int.Parse(f[3]))));
            }
        }

        static string Normalize(string text){
            var b=new StringBuilder(text.Length);
            bool space=false;
            foreach(char c in text.Normalize(NormalizationForm.FormD)){
                if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark||c is '\'' or '’' or '.')continue;
                if(!char.IsLetterOrDigit(c)){space=b.Length>0;continue;}
                if(space)b.Append(' ');
                space=false;b.Append(char.ToLowerInvariant(c));
            }
            return b.ToString();
        }

        static bool Qualifier(string text,string city,out string rest){
            rest="";
            if(city.Length==0)return false;
            if(text==city)return true;
            if(text.StartsWith(city+" ",StringComparison.Ordinal)){rest=text[(city.Length+1)..];return true;}
            if(text.EndsWith(" "+city,StringComparison.Ordinal)){rest=text[..^(city.Length+1)];return true;}
            return false;
        }

        // Keep a small sorted list. Most keystrokes reject almost every entry
        // on the first word, without allocating a list of all partial matches.
        internal List<Place> Find(string text,int current,bool localOnly=false){
            var hits=new List<Place>();
            var ranks=new List<int>();
            void Offer(Place p,int rank){
                const int limit=6;
                if(hits.Count==limit&&rank>=ranks[^1])return;
                int at=0;
                for(int i=0;i<hits.Count;i++){
                    var old=hits[i];
                    if(p.city==old.city&&p.key==old.key&&(p.point-old.point).sqrMagnitude<150*150){
                        if(rank>=ranks[i])return;
                        hits.RemoveAt(i);ranks.RemoveAt(i);break;
                    }
                    if(rank>=ranks[i])at++;
                }
                hits.Insert(at,p);ranks.Insert(at,rank);
                if(hits.Count>limit){hits.RemoveAt(limit);ranks.RemoveAt(limit);}
            }
            var pair=text.Split(',');
            if(pair.Length==2&&double.TryParse(pair[0],NumberStyles.Float,CultureInfo.InvariantCulture,out double lat)&&
               double.TryParse(pair[1],NumberStyles.Float,CultureInfo.InvariantCulture,out double lon)){
                if(Math.Abs(lat)<85&&Math.Abs(lon)<=180)foreach(var city in LiveLocation.Cities){
                    if(localOnly&&city.id!=current)continue;
                    var point=city.World(lat,lon);
                    if(!ParisWorld.Outside(point))hits.Add(new Place(city,city.Coordinates(point),12,point));
                }
                return hits;
            }
            string full=Normalize(text);
            if(localOnly){
                // Keep "Ferry Building" intact, but accept the AI filter "building Ferry Building".
                if(full.StartsWith("building ",StringComparison.Ordinal))full=full[9..];
                if(full is "building" or "buildings" or "lot" || full.StartsWith("lot ",StringComparison.Ordinal)
                    || int.TryParse(full,out _))return hits;
            }
            string query=full;
            if(full.Length<2)return hits;
            LiveLocation filter=null;
            foreach(var city in LiveLocation.Cities){
                if(localOnly&&city.id!=current)continue;
                string name=Normalize(city.name);
                if(Qualifier(full,name,out var rest)||Qualifier(full,codes[city.id-5],out rest)||
                    city.id==7&&Qualifier(full,"ny",out rest)){
                    filter=city;query=rest;
                    if(rest.Length==0)hits.Add(new Place(city,city.name,11,ParisGeo.Centre));
                    break;
                }
                if(name.StartsWith(full,StringComparison.Ordinal))Offer(new Place(city,city.name,11,ParisGeo.Centre),100);
            }
            if(query.Length==0)return hits;
            var words=query.Split(' ');
            foreach(var place in entries){
                if(localOnly&&place.city.id!=current)continue;
                if(filter!=null&&place.city!=filter)continue;
                string key=place.key;
                int pos=key.IndexOf(words[0],StringComparison.Ordinal);
                if(pos<0)continue;
                int j=1;
                while(j<words.Length&&key.Contains(words[j],StringComparison.Ordinal))j++;
                if(j!=words.Length)continue;
                // A city can be part of a landmark's name, e.g. Tokyo Tower.
                int match=key==full?0:key==query?1:key.StartsWith(full,StringComparison.Ordinal)?2:
                    key.StartsWith(query,StringComparison.Ordinal)?3:key.Contains(query,StringComparison.Ordinal)?4:5;
                int category=place.kind switch{10 or 5 or 7 or 13=>0,9=>1,8=>2,0=>3,1=>6,_=>4};
                Offer(place,match*1000+(place.city.id==current?0:200)+category*20+Math.Min(80,key.Length));
            }
            return hits;
        }
    }
}
