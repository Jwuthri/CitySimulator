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
| `Developers.cs` | Strategies, land purchases, proposals and held sites |
| `CityMarket.cs` | The market for a street grid city |
| `MarketSheet.cs` | Search, records, charts, banks, owners, policy, maps |
| `HousingChecks.cs` | Editor checks |
| `HousingFlight.cs` | Player check with screenshots |
| `DeveloperChecks.cs`, `DeveloperFlight.cs` | The same for the developers |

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

## How developers buy land and propose projects

- **Strategy**: each company builds one kind of building and prefers one kind of
  neighborhood. Quayside builds luxury condos in expensive areas. Arcade Urban
  builds shops with homes above in busy areas. Foundry & Co. builds offices in
  business areas. Orchard Homes builds affordable apartments in low-income areas.
  Skyline Partners builds high-rises next to other tall buildings. Keystone Living
  builds row houses in built-up areas. A company also gets the homes that the
  player zones for its kind of building more often than the others.
- **Search**: once a week each free company looks at a sample of buildings and of
  open land next to a road. It keeps the site with the best profit and fit. Open
  land usually pays best, so about one week in three a company tries old buildings
  first. It buys one with tenants only if the city has at least four empty homes
  for each household. A company holds one site at a time.
- **Price**: every owner in a building has a price. A family that owns its flat
  asks 25% above the market. The owners of a building decide together, and one
  building in six is not for sale at any price. The company
  works out what the site is worth after the works, the fees and its profit, and
  offers part of the difference. When two companies want a site, the higher offer
  wins. The sellers are paid that day. Owners who sell stay as tenants.
- **Never for sale**: protected, historic and mapped buildings, landmarks, sites
  with a district plan, public homes, and any layout that the player edited.
- **Proposal**: a week later the company files a proposal in Housing > Permits.
  At most three wait at once, and each expires after 45 days. An expired or
  refused proposal changes nothing on the map.
- **Terms**: the player can ask for public homes, a payment and fewer floors. The
  company accepts its own offer, or any terms that leave the profit it needs.
- **Approval**: each household gets three months of rent and looks for a home
  every week. Work starts on the morning after the last one leaves. If a
  household is still there after 180 days, the project ends and it stays.
- **After a refusal**: the company comes back later with a lower building. After
  three failed proposals it sells the site to another company, or gives it up. A
  building becomes an ordinary rental again. Bankrupt companies lose their sites
  to the richest other company.
- **Offices**: a finished office building is sold to an investment fund for a
  year of rent at the yield the fund requires, or let by the company.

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
- Shops, offices and industry that the player zones start without a permit.
- Refusals slow down builders on the street grid. In the Paris suburbs, builders
  apply for every lot the player zones, whatever the building pace.
- The permit for a plot that the player zoned cannot limit the height. Use the lot
  rules for that. Proposals from developers can be made lower.
- Developers do not buy land in cities imported from real maps.
- Only resident investors buy off plan.
- A bidder walks to a second viewing when the flat is within walking distance in
  a street grid city or central Paris. Other viewings are only counted.
- Overlays color the grid. The Paris suburbs appear in Trends, Districts.
- Soiling and scaffolds do not appear on surveyed buildings, or in the suburbs.
- Loading a save times all commutes against current traffic, so transport costs
  can change by a few dollars. Money, titles, deeds and contracts are identical.
