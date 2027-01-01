# Group-based economy

How Tidehaven simulates work, commuting, housing and growth for millions of
residents. Decisions are made for groups and neighborhoods. Every resident still
has a record, a home, a job and a day you can inspect.

## Status

| Work | State |
|---|---|
| Workforce and hiring between neighborhoods | done |
| Commuting flows with crowding | done |
| Growth from local demand, rents and company books | done |
| Repairs, loans and new buildings by private owners | done |
| Pay, benefits, rents and moves | done, see limits |
| 250,000 and 1 million residents | done |
| 5 million residents | [365 days passed in isolation](PHASE-38.md) with save and reload checks |
| 10 million residents | not possible on today's map |
| Panels and old saves in the Mac app | done |
| Frame timing in the Mac app | paused 250,000 city and rendered offscreen 5 million year |

## The three levels

| Level | Size | Decides |
|---|---|---|
| Resident | one person | Inspection, daily trips, family, health |
| Household group | about 12 people at one address (`MarketGroups.cs`) | Shopping, spending power |
| Neighborhood zone | 16 by 16 lots on one street network (`Zones.cs`) | Hiring, commuting, demand, growth |

At 1 million residents there are 86,000 groups and 147 zones. Zones and groups are
rebuilt from the city, so saves do not store them and cannot disagree with them.

## The growth loop

1. **People → workers.** `LaborMarket.cs` counts every adult once as employed,
   looking for work or unable to start.
2. **Workers → jobs.** Open posts are matched between zones by pay, trade and
   travel time. Nobody takes a job at base pay more than two hours away. Laid-off
   people are choosy at first and settle for less each week.
3. **Jobs → trips.** `CommuteFlows.cs` adds up who travels where on foot, by bike,
   car or transit. Full services and slow streets make tomorrow's trips longer, so
   a new line widens the area people can work in.
4. **Wages → spending → business results.** Firms hire, cut posts, raise pay or
   fail on their own books (`FirmReview.cs`, `Operations.cs`). Staff can be
   promoted into better-paid posts (`Promotions.cs`).
5. **Results → demand.** `ZoneEconomy.cs` and `ZoneShares.cs` divide the city's
   demand between neighborhoods by the work, workers and customers in reach.
6. **Demand → building.** New buildings (`NewBuildings.cs`), added floors and
   repairs (`Upgrades.cs`) compete for the same crews and bank loans. Each must
   earn more than it costs. The best returns go first.
7. **Buildings → people.** New homes fill, rents move, and the loop starts again.

There are no growth timers. Zoning, height limits and historic protection still
apply, and the inspector gives the same answer as the builders.

## Housing rules added in this work

- **Search:** tenants who pay over 30% of income or missed a bill look for a
  cheaper home.
- **Rent pressure:** follows what viewers can pay, not how many came.
- **Contested homes** prioritize displaced households and then temporary residents.
  Offers respect the budget remaining after essentials, transport and aid.
- **Benefits** start with a lodging cap of 900 and an income cutoff of 5,000.
  Both rise with household size. A [supplement](PHASES-34-37.md) of up to 450
  helps cover the minimum rent under the same income taper.
- **Before a missed payment** the landlord can offer a cheaper twelve-month
  lease if the household can afford it and repay existing arrears.
- **Hardship leases** allow six or twelve months to repay a first missed bill
  when the budget covers both the revised rent and full repayment.
- **Newcomers:** in homes with mixed pay levels, they get a level that can carry
  the rent. A level set by the player stays.
- **After an eviction:** the landlord accepts what the family can pay, down to 40%
  of the asking rent, once old debts are repaid.

## Measured results

Stress city, Apple M5 Pro, 48 GB, no graphics. "Before" is commit `24d43f6`, the
first one with this benchmark. Both versions ran one after the other on
30 December 2026 with a one-minute load of 16 to 25.

| | 250k, 210 days: before | after | 1M, 32 days: before | after |
|---|---|---|---|---|
| Average day | 213 ms | 68 ms | 1,181 ms | 274 ms |
| Median day | 125 ms | 60 ms | 733 ms | 222 ms |
| Slow day (95th percentile) | 651 ms | 104 ms | 4,571 ms | 529 ms |
| Native memory | 0.8 GiB | 1.1 GiB | 2.0 GiB | 2.5 GiB |
| Garbage collections | 12 | 5 | 13 | 4 |
| Average commute at the end | 39 min | 28 min | 83 min | 25 min |
| Unemployed at the end | 202 | 729 | 4,034 | 25,001 |

Unemployment at 1 million is higher because people no longer accept trips of more
than two hours to work at base pay. Before, the average commute there was 83 minutes.

Longer runs of the new version:

| | 250k, day 720 | 1M, day 90 | 5M, day 30 |
|---|---|---|---|
| Population | 270,062 | 1,045,597 | 5,093,418 |
| Unemployed | 110 | 31,205 | 197,611 |
| Empty jobs | 0.7% | 1.3% | 8.0% |
| Average day | 68 ms | 256 ms | 1,559 ms |
| Slow day (95th percentile) | 102 ms | 495 ms | 4,187 ms |
| Native memory | 1.1 GiB | 2.5 GiB | 12.3 GiB |

**Frame rate.** In the Mac app at 1600x960 and High quality, with a still camera, a
paused city of 250,000 ran at 120 FPS, the app's cap. The slowest of 601 frames took
9.1 ms. The morning rush at normal speed also reached 120 FPS, but another program
was busy during that run, so it needs a repeat. Frame times when a day ends, on Fast
quality and at 1 million were not measured, because the Mac was never quiet enough.

**Old saves.** Copies of six existing saves opened in the app and ran 30
more days without errors.

## Neighborhoods that change

Every month each neighborhood gets a stage: declining, stable, up and coming,
gentrifying or affluent. The stage compares a year of rents with a year of pay,
and must hold for three months before it changes. Households that leave because
of the rent are counted by where they went: another neighborhood, no home, or
out of the city.

Families with money to spare move to better places. Landlords in dear
neighborhoods pick tenants who earn four times the rent. The rent
allowance also covers working tenants, so low incomes can stay: over two years
47% of them leave the improved side of the test town and 51% the other side.
In a neighborhood that is gentrifying, tenants in work get no allowance and
landlords offer no early rent cut, so more of them are priced out. Six versions
of the test town lost 14 to 21 households in a year.

When anger is high, residents march. The player can answer:

| Answer | What it does | Test town, one year |
|---|---|---|
| None | The crowd follows the rents | 14 households priced out, rent $892 |
| Freeze rents | No increase and no new homes there for a year | 14 priced out, rent $776 |
| Buy homes | Tenants at risk stay at a social rent | 12 priced out; 21 of the 23 families in those homes stay, 19 without, $4.4m |
| Help with rent | The city pays more of the rent, nobody is evicted | Nobody priced out, $0.4m |
| Refuse | Half more people march for six months, then nobody for a year | 14 priced out, lowest mood |

A freeze helps rents and mood, but not the tenants already in trouble when it
starts. The code is in `Gentrification.cs` and `NeighborhoodSheet.cs`.

## Checks

`./Tools/mac.sh test` runs them all. `./Tools/mac.sh bench 1000000 90` runs a
stress city.

| Topic | Check |
|---|---|
| Workers, posts and pay add up; matching; same result on any thread count | `LaborChecks` |
| Commuter flows add up; full services; separate street networks | `ZoneTripChecks`, `MarketGroupChecks` |
| Pay, layoffs, shopping and closures | `EconomyChecks` |
| Affordability, moves and careers over two years | `FortuneChecks`, `FinanceChecks` |
| Growth follows jobs, transit and credit | `ZoneGrowthChecks` |
| New buildings, loans, repairs and failed lots | `NewBuildingChecks` |
| An improved neighborhood gentrifies, people protest and each answer changes the year | `GentrificationChecks` |
| Two towns stay stable for five years | `StabilityChecks` |

Most of these also save, reload and replay, and must end with the same city. The
housing book throws an error if a dollar appears or disappears.

## Known limits

- **Memory grows with residents.** Each one still has a record, about 2.5 GiB per
  million. Only the decisions are grouped.
- **Homelessness.** About 3,400 households at 250,000 after two years. Between 5%
  and 17% of families who get a home again lose it within a year.
- **Burnt buildings with a failed business** stay burnt until a new tenant or the
  player acts. There was 1 at 250,000 after two years.
- **Loading a save** can show slightly different household and market totals on
  the day of loading in the starter city. They match again the next day.
- **Detached houses** never add floors, because a level gives them no more homes.
- **The stress city has no empty lots**, so new buildings are only tested in the
  smaller towns.

## Next steps

1. Measure whether the end of a day makes the picture stutter. On a quiet Mac, start
   the app with `-havenDense -haven250 -standing`, then with `-haven1000`. Results are
   the "Standing" lines in the player log. The day-end part of this test has not run
   yet, so check that it finishes.
2. Profile accounts and moving work when the weekly and monthly updates coincide.
3. Track households returning to temporary lodging and compare reachable vacancies
   with job seekers by district. See the [phase 38 year](PHASE-38.md).
4. For 10 million, first make the map larger or allow taller buildings. Today it
   holds about 5.2 million.
