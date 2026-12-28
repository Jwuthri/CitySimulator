# Citystate Metropolis: what it does and what we copy

Reference notes for bringing Tidehaven closer to Citystate Metropolis. They come from a full pass over [Biffa's 59-minute starter video](https://www.youtube.com/watch?v=p-9LcD9aquY) (early access 1.0 build, December 2026), checked against public pages and against our own code.

- 100 screenshots in [`images/`](images), sorted by topic. The end of each file name is the video time: `_05m54s` is 5:54.
- Each section says **how it works**, **what we have**, and **what to copy**.
- Numbers were read off the screen. Anything marked *derived* is my calculation, and anything marked *unverified* comes from a fan site.

> **Internal reference only.** The pictures belong to the game's developer and the video's author. Don't ship them. Copy the mechanics, not the art, icons, names, texts or the teal-and-gold interface.

**Contents:** [The short version](#the-short-version) · [Map](#1-map-generation) · [HUD](#2-hud) · [Roads](#3-roads) · [Zoning](#4-zoning-the-lot-tool) · [Growth](#5-growth) · [Buildings](#6-buildings-style-upgrade-rebuild) · [Services](#7-services-and-expansion) · [Problem icons](#8-problem-icons) · [Economy](#9-economy) · [Stats](#10-stats) · [Overlays](#11-overlays) · [Milestones](#12-milestones-and-headlines) · [Traffic](#13-junctions-and-lanes) · [Citizens](#14-citizens) · [Transit](#15-transit) · [Decor and time](#16-decoration-and-time-of-day) · [Look](#17-the-look) · [Gap table](#gap-table) · [Build order](#build-order) · [Avoid](#what-not-to-copy) · [Sources](#sources)

---

## The short version

Citystate Metropolis is a city builder by one developer, Andy Sztark. It is in early access on Windows since 10 December 2026. Its main idea: **the player draws the lot and sets the rules, and private developers build on it when there is demand.**

![Overview of the city at the end of the video](images/17-final-city/overview_58m42s.jpg)

What makes it feel better than Tidehaven today, most important first:

1. **One lot tool for everything.** Houses, shops, offices, factories, schools, landfills and bus depots use the same panel and the same sliders.
2. **You see the plan before you pay.** Building, parking, paving and trees appear on the ground as the cursor moves.
3. **Lots follow the road.** Any angle, any curve, corner lots and triangles.
4. **Rules, not buildings.** You set minimum and maximum floors, building share, parking share and allowed wealth. The building grows inside those limits.
5. **The wait is visible.** Fence, for-sale sign, slab, steel frame, finished building.
6. **Service capacity comes from lot size and staff**, with an Expand button.
7. **Every problem has an icon on the roof** that explains the cause and the fix.
8. **Money has tension.** You start on debt, roads cost upkeep, and taxes are set for nine groups.
9. **You can restyle any building**, floor band by floor band.

We already lead on people, interiors, transit, household finance and public parking (see the [gap table](#gap-table)). The gap is in **construction tools, city economy, feedback and looks**.

---

## 1. Map generation

[1:18 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=78s)

![Preview panel with relief presets, sliders and templates](images/01-map-generation/preview-panel-sliders-templates_01m30s.jpg)

**How it works**

| Control | Detail |
| --- | --- |
| Minimap | Live preview with a seed number |
| Relief | 4 presets, from flat to dramatic cliffs |
| Sliders | Forest cover, roughness up close, mountain height (0–100) |
| Templates | 10 land and water layouts: island, archipelago, coast, plain, river, lake and similar |
| Two steps | A cheap preview first, then the full map generates behind clouds |
| Hand edits | River source, water sink, raise, lower and smooth terrain, add or remove vegetation, brush size and strength, reset vegetation |
| Start | Accept the map, name the territory, build anywhere. There is no starting square |

| | |
| --- | --- |
| ![Archipelago](images/01-map-generation/generated-archipelago_01m48s.jpg) | ![Lake with cliffs](images/01-map-generation/generated-lake-with-cliffs_02m12s.jpg) |
| ![Vegetation brush](images/01-map-generation/terrain-and-vegetation-brush_02m24s.jpg) | ![The map edge shows rock layers](images/01-map-generation/map-slab-with-strata_03m12s.jpg) |

![Naming the territory](images/01-map-generation/declare-sovereignty_03m18s.jpg)

**What we have:** seven real cities and nine original starts on a flat 512 × 512 grid of 16 m tiles (`Contract.cs`). Ridges exist but can't be built on. There is no generator and no terrain editing.

**What to copy:** a seed, a template row and three sliders that produce an empty flat map with water, forest and ridges. Naming the city at the start is cheap and gives ownership. Buildable slopes are a much larger job, because roads, lots and walking paths all assume flat ground.

---

## 2. HUD

| | |
| --- | --- |
| ![Power, water and waste gauges](images/02-hud/resource-gauges_18m42s.jpg) | ![Demand by group](images/02-hud/demand-tooltip_19m00s.jpg) |
| **Gauges.** The tooltip gives percent in use and how many more residents that covers. | **Demand dials.** Hover for the group, its value and its trend, such as 128 (+7). |

![Rank against real countries](images/02-hud/gdp-ranking_48m30s.jpg)

**How it works**

- **Bottom left:** pause, three speeds, and three dials for homes, commerce and industry. A click opens a second row with power, water, waste and detailed demand.
- **Bottom centre:** population with monthly change, star rating, city name, treasury with monthly balance, and a news ticker.
- **Bottom right:** eight round tools for roads, zoning, services, utilities, one empty slot, monuments, plants and bulldozer.
- **Left edge:** 13 overlay buttons. **Each one carries a small coloured gauge**, so you see the city's score before opening the overlay.
- **Top left:** a ranking of your city against real countries by GDP per person or human development.
- `U` hides the interface.

![Overlay column with a gauge on every button](images/02-hud/overlay-column-and-dials_41m06s.jpg)

**What to copy**

1. "Enough for N more residents" on power and water. It turns a percentage into a decision.
2. A trend next to every number.
3. A mini gauge on each map-layer button (`MapLayers.cs` already has ten layers).
4. The country ranking. It is simple to build once we have a GDP figure, and it gives a long-term goal.

---

## 3. Roads

[3:13 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=193s)

| | |
| --- | --- |
| ![Two-way 18 m road](images/03-roads/road-panel-two-way_04m06s.jpg) | ![One-way 24 m road](images/03-roads/road-panel-24m-one-way_04m24s.jpg) |

**How it works.** The player combines three rows instead of scrolling through a list of roads:

| Row | Choices |
| --- | --- |
| Type | Two-way, one-way, central median, pedestrian |
| Width | 6, 12, 18 or 24 m |
| Edge | Plain sidewalk, grass strip, narrow sidewalk, none, trees, bus lane, bike lane (locked), parking |

A live cross-section shows the result with its cost, speed, upkeep and width:

| Road | Cost | Speed | Upkeep per km | Width |
| --- | --- | --- | --- | --- |
| Pedestrian | 20 | 20 km/h | 223 | 6 m |
| Two-way | 60 | 60 km/h | 560 | 18 m |
| One-way | 70 | 70 km/h | 680 | 24 m |

- Draw modes: straight and curve. Separate buttons reverse a one-way road and **replace a road in place**.
- Three snapping toggles, and a height control for bridges and tunnels.
- Drawing shows nodes, guide lines, length and price at the cursor. A red ghost means the area is occupied.
- Upkeep starts at once. The first roads cost 167 a month before anyone moves in, so **a longer road is a real decision**.

| | |
| --- | --- |
| ![First junction](images/03-roads/first-junction_05m06s.jpg) | ![Drawing with nodes and price](images/03-roads/drawing-with-guides_11m30s.jpg) |
| ![Curve with handles](images/03-roads/drawing-a-curve_55m06s.jpg) | ![Roundabout made by hand from curves](images/03-roads/handmade-roundabout_55m18s.jpg) |

**What we have:** one player road, about 7 m wide (`Transport/Streets.cs`), drawn straight or as a three-click curve (`Planning.cs`). Bridges are automatic. Imported real maps already carry one-way flags and widths (`Transport/MappedStreets.cs`), but the player can't build them.

**What to copy**

1. Four player roads first: pedestrian, two-lane, avenue with a median, and one-way. Each needs a speed, a capacity and upkeep.
2. Upgrade in place, keeping junctions and bus stops.
3. The edge row: trees and curb parking. Our curb parking simulation can use it directly.
4. The cross-section preview with four numbers.

---

## 4. Zoning: the lot tool

[5:13 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=313s). **This is the heart of the game and the main thing to copy.**

![The zoning panel](images/04-zoning/zoning-panel_05m36s.jpg)

### What every control does

| Control | What it does |
| --- | --- |
| Four colours | Homes (green), commerce (blue), offices (purple), industry (orange) |
| Three ways to place | A row of lots along the road, one lot, or a free shape drawn point by point (at least four points, click the first to close, right-click to undo a point) |
| Three density presets | Low, medium and high. A preset fills in all the sliders below |
| Floors | Minimum and maximum, such as 2–12. A toggle switches to one exact value |
| Building share | Percent of the lot the building covers, such as 38 |
| Parking share | How much parking to provide, such as 50 |
| Lot depth and width | In tiles, such as 8 × 6 |
| Palette | Five colour pairs, plus a list of other palettes |
| Toggles | Downtown-style front, underground parking, complex layouts |
| Wealth allowed | Separate switches for budget, mid-range and high-end |
| Cost meters | How expensive the building and the land are |
| Score bars | Layout, landscaping and parking quality, live |
| Tile brush | Building, trees, paving, clear. Edit the plan by hand, then confirm, undo or cancel |

![An office lot: the wealth switches change with the zone](images/04-zoning/office-panel-floor-range_25m06s.jpg)

### The preview is the key

White is building, grey is parking with its driveway, tan is paving, and green is planting. The plan changes as the cursor moves along the road, so you can look for a layout you like.

| | |
| --- | --- |
| ![One lot](images/04-zoning/single-lot-preview_05m54s.jpg) | ![Several lots at once](images/04-zoning/multiple-lots-preview_06m18s.jpg) |
| ![Corner lot drawn point by point](images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) | ![Row of houses](images/04-zoning/low-density-row_08m18s.jpg) |

### Lots follow the road

| | |
| --- | --- |
| ![Filling the back of a block](images/04-zoning/infill-back-to-back_14m18s.jpg) | ![Diagonal road and triangular block](images/04-zoning/lots-on-diagonal-road_22m48s.jpg) |
| ![Shops on a pedestrian street](images/04-zoning/lots-on-pedestrian-street_35m12s.jpg) | ![Narrow lots with back gardens](images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) |

### Rules seen in play

- Zoning is cheap. The city sells the land and a private developer pays for the building.
- Lot size sets how many homes or jobs fit. **Lots that are too large for current demand stay unsold.**
- Very narrow lots with no side gap make row houses. Same tool, different sliders.
- Too little parking comes back later as a complaint. To fix it, reopen the lot and redraw it.

![Reopening a factory lot to add parking](images/04-zoning/redraw-lot-to-add-parking_29m24s.jpg)

**What we have, and it is more than expected**

- `SiteGrid.cs` is already a 16 × 16 plan with grass, building, parking and paving. `SitePainter.cs` already has a brush, a rectangle and a fill tool. **That is their tile brush.** We only offer it after a building exists.
- `WingPlan.cs` handles up to six wings of 1–24 floors.
- Lots are rectangles of at most 6 × 6 tiles aligned to the grid (`Footprint.cs`).
- Density is automatic, levels 1–5, from shops nearby and land value (`Simulation/Development.cs`, `DensityLimit`). **The player can't cap it or raise it.**

**What to copy**

1. Show the generated site plan **during placement**, using the grid we already have.
2. Add minimum and maximum floors, building share, parking share and allowed wealth to each lot. Growth must respect them.
3. Three presets that fill those values, so a new player never has to touch a slider.
4. A row mode that fills a street with equal lots in one drag.
5. Later: lots that turn with the road, then free shapes. See [Build order](#build-order) for why this comes later.

---

## 5. Growth

[8:30 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=510s)

| | |
| --- | --- |
| ![Fenced lots with signs, one house up](images/05-growth/lots-for-sale_08m30s.jpg) | ![For-sale sign](images/05-growth/sign-and-first-houses_08m36s.jpg) |
| **1. For sale.** Coloured fence and a sign on every empty lot. | **2. Sold.** The sign goes and work starts. |
| ![Steel frame](images/05-growth/steel-frame-under-construction_20m00s.jpg) | ![School with a crane](images/05-growth/school-under-construction_45m24s.jpg) |
| **3. Slab, then frame.** Offices get a visible steel frame. | **4. Crane.** Public buildings go through the same steps. |

![Thin lots before construction](images/05-growth/row-house-lots_27m30s.jpg)
![Finished row houses next to lots still for sale](images/05-growth/row-houses-built-next-to-signs_27m36s.jpg)

**Why it works:** the street always shows whether demand is there. A row of unsold signs means "stop zoning" without opening a panel.

**What we have:** staged construction with site preparation, foundations, frame and finishing, and a Projects list that explains why a lot is waiting (`ProjectBoard.cs`, `Simulation/ProjectStatus.cs`).

**What to copy:** a fence in the zone colour and a sign on every undeveloped lot. The waiting reason already exists in code, so clicking the sign can show it.

---

## 6. Buildings: style, upgrade, rebuild

[17:04 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=1024s). Every building opens the same panel with four tabs.

### Tab 1: overview

| | |
| --- | --- |
| ![Overview of an apartment block](images/06-buildings/panel-1-overview_47m00s.jpg) | ![Why it can't become richer yet](images/06-buildings/panel-1-wealth-tooltip_17m30s.jpg) |

Two large dials answer two questions: **can it get richer, and can it get taller?** Each has a sentence below it with the reason, such as residents' income being too low or the lot having reached its maximum floors. Smaller rings show education, productivity, rent and land value.

**Upgrade rule:** wealth goes up when the occupants' income rises. Height goes up until the lot's maximum. The player raises the maximum to allow more.

### Tab 2: scores

| | |
| --- | --- |
| ![Health, city rating, pollution](images/06-buildings/panel-2-scores_18m06s.jpg) | ![Pollution, livability, order](images/06-buildings/panel-2-scores-more_18m12s.jpg) |

Every score is split into its inputs from 0 to 100. A picker switches between households in the building, with their commute and income.

| Group | Inputs |
| --- | --- |
| Healthcare | Capacity, funding, building livability, commute speed |
| City rating | Shops nearby, city score |
| Pollution | Air, quiet, parks and nature |
| Livability | Layout, landscaping, living space |
| Public order | Security, adverse events |
| Commute | Commute speed |

Layout and landscaping come from the lot plan. **A tree painted at zoning time still matters years later.** That is what connects the lot tool to the simulation.

### Tab 3: style editor

![Style editor](images/06-buildings/panel-3-style-editor_20m12s.jpg)

- Style menus for the whole building, roof, top floor, middle floors and ground floor
- Main and second colour, palette, facade material
- Minimum and maximum floors, allowed wealth, decorations on or off

| Before | After |
| --- | --- |
| ![Office before](images/06-buildings/style-editor-before_20m24s.jpg) | ![Office after, with vertical bands](images/06-buildings/style-editor-after_20m42s.jpg) |
| ![Flats before](images/06-buildings/flats-with-style-editor_47m06s.jpg) | ![Flats after a new roof and middle floors](images/06-buildings/flats-after-restyle_47m18s.jpg) |

### Tab 4: rebuild

Reopens the lot tool on the same land with the current values. This is how you change the shape, add parking or change the use.

### Detail level

| | | |
| --- | --- | --- |
| ![Factory](images/06-buildings/factory-detail_10m30s.jpg) | ![Diner with parking](images/06-buildings/diner-with-parking_13m30s.jpg) | ![Narrow apartments](images/06-buildings/narrow-apartments_35m48s.jpg) |

Roof equipment, shop signs, light poles, marked parking bays with cars, fences and worn walls. No two neighbours look the same.

**What we have:** *Improve & expand* (`Renovation.cs`) enlarges a lot, picks a layout, rotates it and raises quality. The wing designer goes further than Metropolis on massing. There is no style, colour or roof choice.

**What to copy**

1. The two dials with a sentence each. The upgrade conditions are already in `Development.cs`; we just don't show them.
2. A style row for roof, upper floors, ground floor and two colours. Start with the buildings our own generator makes (`Architecture/`), since the imported models can't be split into floor bands as easily.
3. Site-plan quality feeding mood and land value.

---

## 7. Services and expansion

[14:57](https://www.youtube.com/watch?v=p-9LcD9aquY&t=897s) for utilities, [43:10](https://www.youtube.com/watch?v=p-9LcD9aquY&t=2590s) for schools

| | |
| --- | --- |
| ![Services menu](images/07-services/services-menu_15m06s.jpg) | ![Utilities menu](images/07-services/utilities-menu_15m12s.jpg) |
| Elementary school, high school, university, police, hospital | Gas power, water pumping, landfill, recycling |

### Size sets capacity

Services use the same lot tool. Capacity and monthly funding update while you resize. Values seen:

| Building | Settings | Capacity | Funding per month |
| --- | --- | --- | --- |
| Water station, reduced | 4 × 3 tiles | 1,114 residents | 300 |
| Landfill, default | 12 × 10 tiles | 21,725 residents | 700 |
| Elementary school | 8 × 8 tiles, 2 floors | 1,040 pupils | 1,140 |
| Police station | 8 × 8 tiles, 6 floors | 4,500 residents | 1,320 |
| Hospital | 8 × 10 tiles, 14 floors | 155 patients | 21,956 |
| Bus depot | 10 × 10 tiles | 18 buses | 2,018 |

The defaults are much too big for a new city. **Shrinking them is the main early money skill.** The author cut water, power and landfill to a fraction of their default size.

| | |
| --- | --- |
| ![Small water station](images/07-services/water-station-lot_16m06s.jpg) | ![Default landfill](images/07-services/landfill-default-size_29m42s.jpg) |
| ![Landfill in a free shape](images/07-services/landfill-freeform_30m36s.jpg) | ![Generated school plan](images/07-services/school-lot-generated_44m54s.jpg) |
| ![The same plan with trees painted in](images/07-services/school-lot-trees-painted_45m00s.jpg) | ![The finished school](images/07-services/school-built_45m30s.jpg) |

Compare the last three: **the building matches the painted plan**, including the row of trees and the parking.

### Staff sets what it delivers

| | |
| --- | --- |
| ![Capacity, budget, staff and Expand](images/07-services/service-panel-capacity-expand_46m36s.jpg) | ![What happens above capacity](images/07-services/service-panel-tooltip_46m06s.jpg) |

Two readings of the same school a few seconds apart:

| Staff hired | Pupils it can take | Monthly cost |
| --- | --- | --- |
| 51 of 104 | 510 | 610 |
| 57 of 104 | 570 | 670 |

*Derived:* **capacity = 10 × staff hired, and cost = 100 + 10 × staff hired.** At full staff that gives 1,040 pupils and 1,140 a month, exactly what the lot tool showed before building. So an understaffed school costs less and serves less, and a jobs problem becomes a school problem.

- **Expand** buys more capacity in one click (2,600 here).
- A local budget slider and an on/off switch per building.
- Quality from one to three stars. Above capacity, quality drops for everyone.

![Quality is funding, livability, capacity, commute and social mix](images/07-services/service-panel-quality-scores_46m48s.jpg)

| | |
| --- | --- |
| ![Police station](images/07-services/police-station-panel_49m00s.jpg) | ![Hospital](images/07-services/hospital-panel_49m48s.jpg) |

Power and water travel through roads. There are no pipes or cables.

**What we have:** power, water, school, clinic and parks in three sizes each. Supply grows with lot area (`Catalog.cs`, `ServiceScale`), coverage is a radius, and utilities follow the road network. Staffing and efficiency are simulated in detail (`WorkforcePanel.cs`). **There is no police, fire or waste at all.**

**What to copy**

1. Show capacity and monthly cost live while dragging the lot.
2. Make staff the limit for schools and clinics, with the simple rule above. We already track the staff.
3. A served/capacity line, a budget slider and an **Expand** button in the service panel.
4. New services: waste first, then police, then fire. Metropolis itself has a police and fire budget line but no fire station yet.

---

## 8. Problem icons

| | |
| --- | --- |
| ![Unemployment along a street](images/08-problem-icons/unemployment-row_09m00s.jpg) | ![Garbage across the city](images/08-problem-icons/garbage-everywhere_29m30s.jpg) |
| ![Unemployment explained](images/08-problem-icons/unemployment-tooltip_09m12s.jpg) | ![Parking shortage explained](images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) |
| ![Missing workers explained](images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) | ![Over capacity explained](images/08-problem-icons/over-capacity-tooltip_50m42s.jpg) |

**How it works.** An icon floats over the roof. Hovering shows a title, what is wrong, why, and what to do. Red is serious and gold is a warning.

| Icon | Cause | Suggested fix |
| --- | --- | --- |
| Unemployment | Too few jobs, business taxes too high, or no way to reach them | Zone jobs, cut tax, add a road or transit |
| Missing workers | Vacant jobs | Build homes, improve access |
| Parking shortage | No bay on the lot or on the street | Redraw the lot with more parking |
| Garbage | Waste over capacity | Landfill or recycling |
| Over capacity | Serves more people than it can | Expand it or build another |
| No power or water | Demand above supply | Build or expand a utility |
| Dead end | The road stops | Connect it |

**What we have:** all the causes are in the simulation (`WaitingOn`, power, water, jobs, parking), but they only show in panels. The one floating marker we draw is for the project you selected (`ProjectBoard.cs`).

**What to copy:** the whole thing. **It is the best value on this list**: mostly drawing and text over data we already have. Group icons when zoomed out, because the garbage picture shows how noisy it gets.

---

## 9. Economy

[12:48 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=768s)

![Budget at the start](images/09-economy/budget-early_12m54s.jpg)

**How it works**

- You start with 10,000, and it is **a loan**.
- Nine tax rates, 18% by default, in steps of 0.5%: low, middle and high income homes, and basic and advanced retail, office and industry. Each shows its own revenue.
- Funding sliders for education, health, and police and fire. Power, water, waste, transport and parks are listed as costs.
- Borrow or repay 50,000 at a time. A slider sets what share of the debt is repaid each month.
- At zero cash the city takes another 10,000 loan by itself. Debt is shown as a share of GDP. If lenders stop, the game is over.
- A sovereign fund pays dividends on savings, and idle cash loses value to inflation.

**One city, 35 video minutes apart**

| | 12:54 | 47:54 |
| --- | --- | --- |
| Tax revenue | 548 | 6,744 |
| Expenses | 467 | 3,597 |
| Debt payment | 144 (1%) | 756 (4%) |
| Monthly balance | −63 | +2,334 |
| Debt | 9,606 (272% of GDP) | 16,801 (37% of GDP) |

![Budget later on](images/09-economy/budget-later_47m54s.jpg)

Debt almost doubled while its share of GDP fell from 272% to 37%. **That teaches that borrowing to grow is fine, and borrowing without growing isn't.**

*Unverified (fan site):* the debt ceiling is about 67% of GDP with a floor of 100,000, and interest is 0.5% a month.

**What we have:** $65,000 at the start, one tax rate from 0 to 20% (`Hud.cs`, Budget panel), three policies, and grants for goals. The city can't borrow. Our **household** finance (rent, mortgages, savings) is deeper than theirs.

**What to copy**

1. A city GDP figure from wages and business output, which we already simulate.
2. Loans with an automatic fallback, debt as a share of GDP, and a repayment slider.
3. Tax by group. Start with six: three household incomes, shops, offices and industry.
4. Funding sliders for schools and health.
5. A smaller starting budget. $65,000 with no debt removes the early tension.

---

## 10. Stats

![Six scores feeding productivity](images/10-stats/stats-screen_44m00s.jpg)

Six scores feed one number, **productivity**, which drives GDP per person:

| Score | Value seen |
| --- | --- |
| Education | 0 |
| Cost of living | 71 |
| Quality of life | 51 |
| Business conditions | 76 |
| Environment | 78 |
| Infrastructure | 97 |
| **Productivity** | **44** |

Clicking a score lists what is behind it, with a history graph of up to 20 years. The list also covers the **social ladder**: how easily people move from low to middle income and from middle to high.

![History and social ladder](images/10-stats/stats-history-and-social-ladder_44m12s.jpg)

**What to copy:** one page with six scores, arrows into one result, and a history line for each. The education score of 0 explains the weak economy at a glance.

---

## 11. Overlays

Two kinds, and the split is useful. **Coloured ground** is for things that spread. **Coloured blocks over buildings** are for things that belong to a household.

| | |
| --- | --- |
| ![Land value](images/11-overlays/land-value_40m48s.jpg) | ![Pollution](images/11-overlays/pollution_41m18s.jpg) |
| **Land value**, highest by the water | **Pollution**, red around industry |
| ![Security](images/11-overlays/security_48m24s.jpg) | ![Social mobility](images/11-overlays/social-mobility-bars_40m54s.jpg) |
| **Security** | **Social mobility** |
| ![Education](images/11-overlays/education-bars_41m06s.jpg) | ![Health](images/11-overlays/health-bars_48m36s.jpg) |
| **Education**, all red with no school | **Health**, all red with no hospital |

The 13 buttons: land value, road congestion, social mobility, commute and delivery speed, education, security, health, noise, pollution, wealth, jobs, productivity, and zones. The last four names are read from the icons.

**What we have:** ten layers (`MapLayers.cs`): natural, zones, traffic, value, pollution, parks, power, water, health and education.

**What to copy:** coloured blocks over buildings for health, education and commute, plus new layers for commute time, noise and jobs. Add a legend. The author couldn't tell whether a tall block was good or bad.

---

## 12. Milestones and headlines

| | |
| --- | --- |
| ![Goals for the second star](images/12-milestones/second-star-goals_42m36s.jpg) | ![One goal reached](images/12-milestones/goals-progress_48m06s.jpg) |
| ![Headlines explain causes](images/12-milestones/headlines-advice_43m00s.jpg) | ![Fireworks for a new star](images/12-milestones/fireworks_42m24s.jpg) |

**How it works.** Five stars. Each has a short list of goals with the current value and one line of advice. The second star needs:

| Goal | Value at 42:36 |
| --- | --- |
| 10,000 residents | 2,657 |
| Education of at least 60 | 0 |
| Health of at least 50 | 2 |
| Debt below 50% of GDP | 78.7% |

All goals of a star have to be met. The **headlines** tab is an adviser written as news: each headline opens into the problem, its causes and the ways to fix it.

**What we have:** eight goals with cash grants (`Goals.cs`), mostly population and coverage.

**What to copy**

1. Group goals into stars, and require balance across the economy, education and health.
2. Headlines generated from the same causes as the problem icons. Write the text once and use it twice.
3. A small celebration in the city itself.

---

## 13. Junctions and lanes

[36:04 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=2164s)

| | |
| --- | --- |
| ![Stop on every side](images/13-traffic/all-way-stop_36m24s.jpg) | ![Priority road and yield](images/13-traffic/priority-and-yield_38m30s.jpg) |
| ![Traffic lights](images/13-traffic/traffic-lights_38m42s.jpg) | ![Default lane connections](images/13-traffic/lane-connector-default_38m48s.jpg) |

- Every approach gets a sign: **stop, yield or priority**. One button in the middle switches the junction to lights.
- Good defaults: the wider road has priority, and equal roads stop on every side.
- The lane tool shows coloured dots and curves. Click to add or remove a connection.

![After editing the lanes](images/13-traffic/lane-connector-edited_39m06s.jpg)

**What we have:** traffic lights placed automatically on a fixed 32-second cycle (`Transport/JunctionNetwork.cs`), with queues and pedestrian priority. The player can't change anything.

**What to copy:** the sign choice per approach, with defaults based on road width once road types exist. Lane editing can wait. Leave the camera alone, because the author disliked how far it zoomed in.

---

## 14. Citizens

[39:38 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=2378s)

| | |
| --- | --- |
| ![Clicking a pedestrian](images/14-citizens/pedestrian-card_39m42s.jpg) | ![Card with education, productivity, housing and wealth](images/14-citizens/card-closeup_39m54s.jpg) |
| ![Jump to home or work](images/14-citizens/jump-to-home-or-work_40m06s.jpg) | ![Commute seen from above](images/14-citizens/commute-on-map_40m24s.jpg) |

A small card with four buttons: go to home, go to work, show the commute, lock the camera.

**What we have is deeper:** persistent residents with schedules, friends, rooms and full transit trips. **Copy only the four-button card**, as a faster first step before our full profile. An education level per person is worth adding, since theirs links schools to jobs and income.

---

## 15. Transit

[51:35 in the video](https://www.youtube.com/watch?v=p-9LcD9aquY&t=3095s)

| | |
| --- | --- |
| ![Bus depot lot](images/15-transit/bus-depot-lot_52m36s.jpg) | ![Placing stops](images/15-transit/placing-stops_54m00s.jpg) |
| ![The finished line](images/15-transit/line-on-map_54m12s.jpg) | ![The line in the city](images/15-transit/line-in-3d_55m42s.jpg) |

![Line table](images/15-transit/line-table_55m54s.jpg)

Build a depot (its lot size sets the number of buses), click stops on roads, click the first stop to close the loop. The table shows passengers, length, buses, monthly cost, traffic flow and cost per passenger. One line went from 5 buses at 1,296 a month to 6 buses at 1,482.

![Buses in town](images/15-transit/buses-in-town_56m18s.jpg)

**What we have is well ahead:** eight bus lines, six metro lines, and subway and regional rail with bookings, transfers and boarding. Metropolis only has buses. **Copy** the single table with **cost per passenger**, and consider a depot later.

---

## 16. Decoration and time of day

| | |
| --- | --- |
| ![Plant picker](images/16-decor-and-time/plant-brush-panel_35m24s.jpg) | ![Trees placed by hand](images/16-decor-and-time/plant-brush-result_35m30s.jpg) |
| ![Time slider](images/16-decor-and-time/time-of-day-slider_57m54s.jpg) | ![Evening light](images/16-decor-and-time/evening-light_58m00s.jpg) |

- A brush with a grid of trees and shrubs, plus ground paint.
- Time of day is a slider for looks only. There is no day and night cycle.
- Mods and Steam Workshop were available from the first day.

**What we have:** a real day and night tied to schedules, which is better. **Copy** the tree brush, and a slider that locks the light without stopping the clock.

---

## 17. The look

| | |
| --- | --- |
| ![Industry](images/17-final-city/industry_58m24s.jpg) | ![Downtown and row houses](images/17-final-city/downtown-and-rows_58m36s.jpg) |

What makes these pictures work, in order of effect:

1. **Sunlight.** One strong warm sun, long soft shadows and light haze in the distance.
2. **Dense trees** right up to the lots.
3. **Clutter:** roof units, signs, poles, parked cars, fences.
4. **Muted walls.** Beige, grey and brown, with a few strong accents.
5. **Worn materials** with real roughness, not flat colours.

**What we have:** Unity's built-in renderer with HDR off (`HarborView.cs`), and custom shaders that rely heavily on flat colours. Points 1 to 4 are possible in the current renderer. Point 5 needs textured materials and probably HDR, which is a separate project with a performance cost.

---

## Gap table

Checked in our code on 27 December 2026.

| System | Metropolis | Tidehaven | Gap |
| --- | --- | --- | --- |
| Lot shape | Any angle, any shape | Grid rectangles, up to 6 × 6 (`Footprint.cs`) | **Large** |
| Lot rules | Floors, shares, wealth | Type and income only | **Large** |
| Plan preview while placing | Yes | Only after building (`SitePainter.cs`) | **Medium**, the parts exist |
| Zones | 4, including offices | 3, with offices inside shops | Medium |
| Demand | 9 groups | 3 bars (`StreetNetworks.cs`) | Medium |
| Road types | Type × width × edge | 1 | **Large** |
| Junction control | Signs, lights, lanes | Automatic lights | Medium |
| Services | Adds police and waste | No police, fire or waste | **Large** |
| Expand a service | One button | Through *Improve & expand* | Small |
| City economy | 9 taxes, loans, GDP | 1 tax, no loans | **Large** |
| Problem icons | Yes, with fixes | No | **Large**, but quick to close |
| Milestones and advice | Stars, headlines | 8 goals | Medium |
| Style editor | Roof, floors, colours | None | **Large** |
| Map generator | Yes, with relief | 16 fixed flat maps | **Large** |
| Look | Realistic materials | Mostly flat colours | **Large** |
| Citizens and interiors | Card and commute | Full daily lives, rooms, friends | **We lead** |
| Transit | Buses | Bus, metro, subway, regional | **We lead** |
| Public parking | None | Lots and garages with fees | **We lead** |
| Household finance | Rent and income | Mortgages, savings, stress | **We lead** |
| Building shape by hand | Tile brush | Brush plus six wings | **We lead** |
| Real cities | None seen in the video | 7 | **We lead** |

---

## Build order

Sorted by how much the player notices against how much code it touches. Sizes are relative: S, M, L, XL.

### Phase 1: make the current game readable and tense

| # | Work | Size | Builds on | Done when |
| --- | --- | --- | --- | --- |
| 1 | **Problem icons** with cause and fix, grouped when zoomed out | S | `ProjectStatus.cs`, tile flags | A city without power explains itself with no panel open |
| 2 | **For-sale lots**: fence and sign, click for the waiting reason | S | `ProjectBoard.cs` | Unsold zones are visible from the air |
| 3 | **City loans, GDP and tax by group** | M | Budget panel, wages, `CitySim.cs` | A new city can go into debt, recover, or fail |
| 4 | **Service panel**: served/capacity, budget, staff limit, Expand | M | `Catalog.cs`, `WorkforcePanel.cs` | An understaffed school serves fewer pupils |

### Phase 2: the lot tool

| # | Work | Size | Builds on | Done when |
| --- | --- | --- | --- | --- |
| 5 | **One lot panel for zones and services**, with presets, floor range, building and parking share, allowed wealth | L | `LotTools.cs`, `SiteGrid.cs`, `Development.cs` | A lot capped at 3 floors never passes 3 |
| 6 | **Live plan preview** and brush during placement | M | `SitePainter.cs` | The finished building matches the plan |
| 7 | **Offices as a fourth zone**, and demand by group | M | `StreetNetworks.cs`, `Catalog.cs` | Office demand moves on its own |
| 8 | **Style editor**: roof, floors, two colours | L | `Architecture/` | Two identical lots can look different |

### Phase 3: streets and city systems

| # | Work | Size | Builds on | Done when |
| --- | --- | --- | --- | --- |
| 9 | **Four road types** with upgrade in place | L | `Streets.cs`, `MappedStreets.cs` | A street becomes an avenue without rebuilding |
| 10 | **Signs or lights** per junction | M | `JunctionNetwork.cs`, item 9 | Changing a sign changes the queues |
| 11 | **Waste, police, then fire** | L | Service panel, layers | Each has demand, capacity, an icon and a layer |
| 12 | **Stars, headlines and the stats page** | M | `Goals.cs`, items 1 and 3 | The second star needs a balanced city |

### Phase 4: the expensive ones

| # | Work | Size | Why it is last |
| --- | --- | --- | --- |
| 13 | **Lots that turn with the road**, then free shapes | XL | Residents, coverage, saves, parking and pathfinding all use the 16 m tile |
| 14 | **Map generator** (flat first) | L | Independent, so it can move up at any time |
| 15 | **Materials and lighting** | XL | Touches every shader and the performance budget |

**The one real decision is item 13.** It is what people notice first in Metropolis, and it is also the deepest change to our code. I put it last because phases 1 to 3 improve play on the current grid and nearly all of that work carries over. If the look of organic streets matters most to you, move it right after item 6, before the style editor and road types are built on square lots.

---

## What not to copy

Complaints from the author while playing:

- Scores with no explanation. Is a tall block good or bad?
- Small tooltips and icon-only buttons with no labels.
- Default service sizes that can ruin a new city.
- Parking complaints that can only be fixed by rebuilding. Our public parking already solves this.
- No tool to copy a building's settings to the next lot. Add one with item 5.
- The camera zooming in by itself in the junction tool.
- Awkward road snapping, and roundabouts drawn by hand.

Press reviews add: no rail or subway, which limits large cities, and no fire stations or day and night cycle.

---

## Sources

| Source | Type | Used for |
| --- | --- | --- |
| [Biffa Plays Indie Games, starter video](https://www.youtube.com/watch?v=p-9LcD9aquY) | Gameplay video | Everything with a timestamp, and all pictures |
| [Steam page](https://store.steampowered.com/app/2828020/Citystate_Metropolis/) | Official | Developer, release date, platform, planned features |
| [StadiONgaming review](https://www.stadiongaming.eu/en/news/citystate-metropolis-review-a-solo-dev-city-builder-with-real-bite) | Press, 7/10 | Traffic and lack of mass transit |
| [DLCompare on early access](https://www.dlcompare.com/gaming-news/citystate-metropolis-enters-early-access-what-s-in-and-what-s-missing-95040) | Press | What is missing |
| citystate-metropolis.website | Unofficial fan wiki | Debt ceiling and interest, unverified |

**Planned by the developer for 1.0** (Steam page): rail, subways, tunnels, informal housing, pedestrian paths, bike lanes, ports, airports and more modding.

**Limits of these notes:** one video, one city of about 6,000 residents, one early build. High density, large cities, universities, recycling, monuments and the late economy were barely shown or not at all. I have not played the game myself.
