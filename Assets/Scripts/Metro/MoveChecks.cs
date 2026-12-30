#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Haven
{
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
            var state=new CityState();
            Book.Capture(state);
            string deals=JsonUtility.ToJson(new Deals{listings=sim.State.ParisListings,trades=sim.State.ParisTrades});
            string Hash(string text)=>Hash128.Compute(text).ToString();
            return $"homes={homes:x} accounts={accounts:x} titles={Hash(state.HousingTitles)} orgs={Hash(JsonUtility.ToJson(state))} deals={Hash(deals)}";
        }
    }
}
#endif
