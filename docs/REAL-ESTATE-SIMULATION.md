# Real-estate simulation

Living roadmap for housing, ownership, credit and development. A line is only
marked **done** once it exists in the simulation and a check has passed.

## Status

| # | Work | State |
|---|---|---|
| 1 | Persistent dwelling numbers, titles, deed history | done |
| 2 | Independent transactions inside one building | done |
| 3 | Landlords, leases, rent, arrears, eviction | done |
| 4 | Banks, credit, mortgages, foreclosure | done |
| 5 | One market engine for every city | done |
| 6 | Condition, renovation, household motives | done, see gaps |
| 7 | Developers and public policy | done, see gaps |
| 8 | Market interface and overlays | done, see gaps |
| 9 | Reconciliation, performance, long runs | done, see gaps |

## Architecture decisions

- **Address**: the existing `long` key. Negative is a grid lot (`-1-lot`),
  positive is a surveyed or player-built suburban site. Saves keep it.
- **Flat**: `address * 4096 + number`. Every household record stores its flat
  number. Zero means "old save" and is assigned on the first census.
- **Titles are sparse.** An owner-occupier's title is the household record. A
  flat without a record belongs to a landlord derived from its key. A record is
  written on the first transfer. A million dwellings need no million records.
- **Owners**: positive ids are people. Negative ids are organizations, starting
  with the eight original property companies (-1 to -8), so old deals survive.
- **`HousingBook`** (one per city, also spanning Paris and its suburbs) holds
  titles, deeds, organizations, banks, works, projects and policy.
- **`HousingMarket`** is the listing, bidding and moving engine. The grid is the
  base class. `ParisRegion` derives from it and adds suburbs and rail trips.
- **Burst jobs keep the budgets.** They emit lists of new, closed and distressed
  accounts. A managed pass settles only those, plus one monthly pass over leases.
- **Money** moves through one function with a payer and a payee. With
  `HousingBook.Proof` on, every simulated day recounts all money, loans and
  titles, and throws if one dollar or one deed is missing.

## Where things live

| File in `Assets/Scripts/Housing` | Contents |
|---|---|
| `Dwellings.cs` | Flat keys, condition, energy, loan terms |
| `HousingBook.cs` | Titles, deeds, transfers, audit, save format |
| `HousingBank.cs` | Banks, credit rules, rates, treasury |
| `HousingMonth.cs` | Rent, repairs, estates, developers, investors, charts |
| `CityMarket.cs` | The market for a street grid city |
| `MarketSheet.cs` | Search, records, charts, banks, owners, policy, maps |
| `HousingChecks.cs` | Editor checks |
| `HousingFlight.cs` | Player check with screenshots |

`Assets/Scripts/Metro/ParisListings.cs`, `ParisNegotiations.cs` and
`ParisHousingSearch.cs` hold the shared listing, bidding and search code. Their
names predate the other cities.

## How building and repair work

- **Permits**: a developer files plans, then waits 2 to 8 days. The player can
  approve, refuse or set terms in Housing > Permits. The answer takes effect the
  next day. A quick approval starts the work at once.
- **No answer**: the plans pass when the wait ends. The player can choose to hold
  plans with 10 homes or more, or all plans. A builder withdraws a held plan
  after 60 days.
- **Refusal**: the plot becomes open land, and nobody can apply for 90 days.
  Refused plans pay no fee. Refusals also lower the building pace for some months.
- **Terms**: homes for the housing office, and a payment of up to 20% of the
  building cost. Each builder needs a certain profit, and takes less in a rising
  market. If the terms leave too little, the builder withdraws and the plot
  stays empty for 30 days.
- **Purchase**: the developer buys the plot, pays the fee and draws the loan on
  approval.
- **Paris suburbs**: new homes follow the same rules. They need a permit, then
  7 to 16 days of work, and residents move in the day after. Lots built in older
  saves stay open.
- **Measured effect**: two generated cities, each with 150 newly zoned plots, ran
  for a year. Compared with approving every plan, refusing every plan made
  existing homes 2 to 3% dearer to buy and 5 to 6% dearer to rent. The building
  pace fell to about 40%, and the cities ended with 19 to 33% fewer people. In a
  town with a quarter of its homes empty, refusals did not raise prices.
- **Off-plan sales**: from the halfway point, resident investors can reserve up
  to half the flats for a 10% deposit. They complete, lapse or get a refund.
- **Heavy repairs**: when an occupied flat is badly worn, whoever pays for the
  work also rents an empty company flat nearby for the family. That flat leaves
  the market until the family goes back.
- **What the street shows**: worn homes look soiled. A building with a third of
  its flats under repair gets a scaffold.

## Results, 29 December 2026

Run `./Tools/mac.sh test`, `./Tools/mac.sh housing` and
`./Tools/mac.sh metropolis -parisWorldQA -parisMovesQA`. All three compare every
dollar, loan and title each simulated day.

| Check | Result |
|---|---|
| Two years in a small town | 722 days, 12 reloads during open deals, identical replay |
| Market in that town | 568 moves, 492 sales, 108 failed closings, 55 backup buyers |
| Repairs | 211 renovations, 62 families in a temporary home |
| Higher rates, 4.8% to 8% | prices down 7%, rents up 5%, lending down 6% |
| Extra homes | prices down 18%, rents down 31% |
| Credit | the same buyer can borrow 467,000 at 4.8% and 384,100 at 7.5% |
| Paris, 1.19 million residents | 2,309 listings, 1,172 closings in 8 days, 205 fell through |

A simulated day, with the daily audit on:

| City | Households | Ordinary day | Market day |
|---|---|---|---|
| Port Azure | 1,289 | 2 ms | 3 ms |
| Tokyo | 40,447 | 182 to 209 ms | 251 to 278 ms |
| New York | 28,027 | 147 to 167 ms | 193 to 219 ms |
| Paris with suburbs | 1.19 million people | not measured | 4.0 to 4.2 s, was 4.9 s |

## Known gaps

- A family in a temporary flat still starts its daily trips from its own door.
  The flat, the rent and the dates are real, but the walk is not.
- Permits cover homes only. Shops, offices and industry start without one.
- Refusals slow down builders on the street grid. In the Paris suburbs, builders
  apply for every lot the player zones, whatever the building pace.
- A permit cannot limit the height of a building. Use the lot rules for that.
- Only resident investors buy off plan.
- A bidder walks to a second viewing when the flat is within walking distance in
  a street grid city or central Paris. Other viewings are only counted.
- Overlays color the grid. The Paris suburbs appear in Trends, Districts.
- Soiling and scaffolds do not appear on surveyed buildings, or in the suburbs.
- Loading a save times all commutes against current traffic, so transport costs
  can change by a few dollars. Money, titles, deeds and contracts are identical.
