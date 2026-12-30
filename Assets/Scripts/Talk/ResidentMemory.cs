using System;

namespace Haven
{
    // One line of a talk. "via" is the provider that the text went to, plus
    // one, or zero when it never left this Mac.
    [Serializable] public struct TalkLine { public bool mayor; public int day,via; public string text; }
    [Serializable] public struct TalkPromise { public const int Most=140; public int day,via,worry,level; public string text; }

    // What one resident remembers of the mayor: the last lines, what they
    // complained about and how bad it was, and the promises they heard.
    [Serializable] public struct ResidentMemory
    {
        public const int People=40,Lines=8,Promises=3,Length=600;
        public int id,day,worry,level,told;
        public TalkLine[] lines;
        public TalkPromise[] promises;
    }
    public sealed partial class CityState
    {
        // Latest talk first. Replaced on every change, never edited.
        public ResidentMemory[] Talks;
    }
    public sealed partial class CitySim
    {
        // Anyone in the city, or in the Paris suburbs around it.
        internal bool Anyone(int id,out Citizen person){
            if(Region!=null&&!CoreIndex(id,out _)){
                int n=Region.PersonById(id);
                if(n>=0){person=Region.Occupant(n);return true;}
            }
            return TryCitizen(id,out person);
        }
        internal string NameOf(int id)=>Anyone(id,out var c)?c.Name:
            id<ParisRegion.SuburbId?Names.FullName(id):Region?.FormerName(id)??"Former resident";

        internal ResidentMemory Remembered(int id){
            foreach(var m in State.Talks??Array.Empty<ResidentMemory>())if(m.id==id&&m.day<=State.Day)return m;
            return new ResidentMemory{id=id};
        }
        internal void Remember(ResidentMemory m){
            if(m.lines?.Length>ResidentMemory.Lines)m.lines=m.lines[^ResidentMemory.Lines..];
            if(m.promises?.Length>ResidentMemory.Promises)m.promises=m.promises[^ResidentMemory.Promises..];
            var old=Array.FindAll(State.Talks??Array.Empty<ResidentMemory>(),x=>x.id!=m.id);
            var next=new ResidentMemory[Math.Min(ResidentMemory.People,old.Length+1)];
            next[0]=m;Array.Copy(old,0,next,1,next.Length-1);
            State.Talks=next;
        }
    }
}
