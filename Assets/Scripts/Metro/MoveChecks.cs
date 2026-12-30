#if UNITY_EDITOR
using System;
using Unity.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class CitySim
    {
        public static void CheckMoves()=>HousingBook.CheckMoves();
    }
    internal sealed partial class HousingBook
    {
        // The same town for half a year, first by the plain rule and then with
        // every shortcut of the weekly market. Not one account may differ.
        internal static void CheckMoves(){
            var seen=new System.Collections.Generic.List<string>();
            int moves=0,couples=0,sales=0;
            try{
                foreach(bool plain in new[]{true,false}){
                    HousingMarket.Plain=plain;
                    var map=Town(60,out var people);
                    using var city=new CitySim(map,Size,new CityState{Day=3,Citizens=people});
                    for(int day=0,at=0;day<182;day++){
                        city.Step();
                        if(day%7!=4)continue;
                        string now=city.Homes.Digest();
                        if(plain)seen.Add(now);
                        else Check(seen[at++]==now,$"weekly moves differ from the plain rule on day {city.State.Day}\n{seen[at-1]}\n{now}");
                    }
                    moves=city.State.ParisMoveCount;couples=city.State.ParisCouples;sales=city.State.ParisPurchases;
                }
            }finally{HousingMarket.Plain=false;}
            Check(moves>0&&couples>0&&sales>0,$"the town moves {moves}, reunites {couples} and buys {sales}");
            Debug.Log($"Weekly move checks passed. {moves} moves, {couples} couples and {sales} purchases match the plain rule.");
        }
    }
    public sealed partial class CitySim
    {
        internal ulong PeopleDigest(){
            ulong hash=14695981039346656037;
            var list=residents.GetSubArray(0,living).ToArray();
            // Only a clinic assigns or reads these. Others may keep old ones.
            for(int i=0;i<list.Length;i++)if(list[i].Employer!=Kind.Clinic)list[i].Shift=list[i].ClinicalRoom=0;
            using var clean=new NativeArray<Citizen>(list,Allocator.Temp);
            foreach(int word in clean.Reinterpret<int>(Unity.Collections.LowLevel.Unsafe.UnsafeUtility.SizeOf<Citizen>()))
                hash=(hash^(uint)word)*1099511628211;
            return hash;
        }
    }
    internal partial class HousingMarket
    {
        [Serializable] struct Deals { public ParisListing[] listings; public ParisTrade[] trades; }
        // Every home, account, title, deed, bank and open deal. Two versions of
        // the weekly market made the same decisions if this text is the same.
        internal string Digest(){
            ulong homes=14695981039346656037,accounts=homes;
            void Add(ref ulong hash,long value){hash=(hash^(ulong)value)*1099511628211;}
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){Add(ref homes,c.Id);Add(ref homes,c.Home);Add(ref homes,c.Work);}
            for(int i=0;i<Households;i++){
                var h=At(i);
                foreach(int value in new[]{h.Id,h.Home,h.FirstSlot,h.Members,h.Lead,h.Second,h.Savings,h.Debt,h.Arrears,h.Price,h.Rent,
                    h.AgreedRent,h.Mortgage,h.Tenure,h.Missed,h.MonthsLeft,h.Unit,h.ExtraUnits,h.Loan,h.Deposit,h.Escrow,h.Renewed,h.Credit})
                    Add(ref accounts,value);
            }
            // Everything about each resident's day, their friends and the city's totals.
            ulong ties=14695981039346656037;
            foreach(var b in Bonds.AsArray()){
                Add(ref ties,b.A);Add(ref ties,b.B);Add(ref ties,b.LastDay);Add(ref ties,b.Days);Add(ref ties,b.Score);Add(ref ties,(int)b.Place);
                Add(ref ties,(b.Partner?1:0)|(b.Spoken?2:0)|(b.Married?4:0));
            }
            var state=new CityState();
            Book.Capture(state);
            string deals=JsonUtility.ToJson(new Deals{listings=sim.State.ParisListings,trades=sim.State.ParisTrades});
            string Hash(string text)=>Hash128.Compute(text).ToString();
            return $"people={sim.PeopleDigest():x} ties={ties:x} market={Hash(JsonUtility.ToJson(sim.Market)+JsonUtility.ToJson(sim.Stats))} homes={homes:x} accounts={accounts:x} titles={Hash(state.HousingTitles)} orgs={Hash(JsonUtility.ToJson(state))} deals={Hash(deals)}";
        }
    }
}
#endif
