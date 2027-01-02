# Live Paris property insurance

Call `sim.ParisInsure(lot, loss)` once per new Fire or Flood property loss on the main thread after pending simulation work finishes. Pass the affected grid tile and whole game dollars. The caller tracks cumulative damage and payouts, and can use `loss - payout` for relief. Replaying a loss bills it twice.

Footprint cells resolve to the building anchor. Only mapped, completed housing with a positive unit count qualifies. Invalid locations, roads, businesses, construction sites and homes without a housing quote receive zero with no postings. Nonpositive losses do nothing. The grid address is `-1L - lot`, including when ParisRegion also manages suburban households.

Mutual Home Insurance pays 90% rounded down directly to the building's usual first-flat contractor. As with existing monthly claims, the insurer can run a deficit. Each positive payout adds one housing claim. Owners pay the balance by unit, with leftover dollars assigned in slot order. Joined units share their first title. Owner-occupiers pay for their own homes and landlords pay for rentals and vacancies. Organisations pay immediately. Resident bills use HousingBook's existing pending credits, which survive saves and settle against savings or arrears at posting. The contractor receives the full repair cost. This transfer creates no city expense, new premium, renovation bonus or second work order.

Run `sim.CheckParisInsurance(check)` on a disposable playable Paris simulation after normal play. It settles a $12,003 repair on an occupied mapped home, verifies the $10,802 payout, owner contribution, builder receipts, claim count, unchanged treasury and conserved housing wealth including pending bills. The test leaves the transaction in that simulation.
