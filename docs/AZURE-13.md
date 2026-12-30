# Azure 13 · Explain this street

## Read an address

Use the compact city bar. Select a shop to see its staff and the stock on its shelves at the displayed time. The supply line covers the trading day. Select a home to see occupancy and missing services. The highlighted explanation links to the relevant map. **Reports** opens service tools, the road preview and provider links. **Details** retains the full inspector. Use **Pin** to compare a second address. At smaller resolutions or with large text, switch between Selected and Pinned.

Selecting a title for sale opens its permit summary. **Details** returns to the full construction page with the option to compare uses. **Revise** opens the existing planning controls.

## Locate a site

1. Open a demand dial. Pick **Find sites** on a household or business row. The main part of the row still selects zoning.
2. Compare up to eight vacant single plots within 22 street tiles of the camera target. The search excludes protected footprints, existing parcels, slips, paths, terrain and overhead conflicts. It includes second-row candidates so a missing residential frontage can be explained.
3. City and Local are separate demand percentages. Open jobs count unfilled posts on the same network. For businesses, residents on that network are the potential customer population. The final capacity column shows the size of the proposed opening. The tooltip reports how many places the opening market can support.
4. Each candidate is an independent alternative. The list favours permits ready for review, then local demand, opening headroom and proximity. It retains one blocked example where possible. Hover or select the row to mark the plot. Selecting also moves the camera. **Search here** moves the search centre.
5. **Quote** stages the selected title in the existing row editor. Check the updated price and permit before purchase. A blocked permit may remain for sale until the necessary conditions improve. Cancel to leave cash and the site unchanged.

For a tracked fire, police or waste warning, open the suggested station designs and choose **Find site** in the coverage preview. This search checks two-way vehicle access, spare power and water, the service radius and the order in which capacity is allocated. It recommends a location for the selected design. Confirm the forecast on the map before buying. The forecast assumes full staffing. A later shortage or an unreachable entrance can still leave an address unserved.

## Compare land values

Open **Map → City → Land value**. The raw score continues to drive development. **Relative** compares occupied titles citywide within each use. Decile 1 starts at the bottom. Equal scores share the rank calculated from the number strictly below them. The hover label shows the raw score, the number of comparison addresses and protection status where applicable.

**Record baseline** saves the current occupied addresses. **Change** measures the difference in points since that date. Replacing a baseline replaces the previous comparison. Missing samples appear in grey with diagonal marks. A new building at a cleared address cannot inherit the old score. Hold **Hold for noise** to compare estimated residential noise, then release it to restore the previous legend.

## Review a decision

Paid work on a zoned address and the purchase of a new row create follow-ups. To measure a nearby intervention at another site, use **Why → Track** there first. The journal also includes tracked addresses within four tiles of work and tracked sites on the network of a new water or power facility. When you place a station from a fire, police or waste alert, its original addresses are included even if the station is further away. The report shows the station’s staffing at day seven and month close. If it has vacancies, check the staff roster for local applicants or transfers. Transferring a worker leaves a vacancy at their old job.

Open **Gazette → Streets → Follow-ups**, a front page **Review** link, or **Follow-up** on an address. The journal keeps the latest 256 address records. Addresses on the same order share a payment and monthly estimate. Count the order once. Monthly cost is the full operating estimate, before variations in funding or staffing.

The journal records conditions at the decision, at opening for a vacant title, seven days after the order, and at the first subsequent month close. The month observation can come first. A pending building can open after both checks. A removed title closes its record. Undo removes that order and restores the previous title link. Opening the report never books cash or issues another observation.

For a controlled comparison, track the site **before** branching. Save a control and a working branch from the same baseline. Advance both through a complete 30-day month. **Compare streets** uses the existing saved close comparison. Different rules, starting cities, replaced titles and partial closes remain separate. A vacant lot can start street tracking once there is an inspectable building. Comparing city saves alone does not isolate a local effect.

## Model diagnostics · Azure 14 item 55

Use the single project app. After `./Tools/mac.sh build`, run the following from the project root.

```sh
mkdir -p Build/Azure13
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -azure13QA -objectIDs -logFile "$PWD/Build/Azure13/desktop.log"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -havenQA -azure13QA -objectIDs -logFile "$PWD/Build/Azure13/compact.log"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -renewalQA -cityRollout -generatedQA -logFile "$PWD/Build/Azure13/cities.log"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -metroQA -azure13Metro -logFile "$PWD/Build/Azure13/metro.log"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -surveyQA -logFile "$PWD/Build/Azure13/survey.log"
```

The first two runs write under `Build/Azure13/<width>/`. The other runs exercise shared city tools, Paris transit and a street with a fire coverage alert. The street test compares an untouched city with a new station, then replays the last 15 days with staff recruited using the roster controls. Existing regional architecture and the separate Live Paris viewer retain their own rendering and transit data.

| File | How to read it |
| --- | --- |
| Contracts.csv | One row per installed set. The test uses one representative non-placeholder slot per family and the normal prop placement path for fences and props. Isolated placements and near-lot counts have separate columns. A zero in the latter only describes this sample of lots. |
| ObjectIDs.png | Optional flat-colour sheet. The red byte identifies the row in Contracts.csv. Positive pixels prove that isolated geometry rasterised. This test does not measure occlusion, lighting or how often an asset appears around the city. |
| Frontages.csv | Camera candidates rebuilt at both levels of detail. Parent visibility refers to the district renderer. |
| Frontages.details.csv | Per-lot family choice, requested and resolved slots, attachment targets and reasons for rejection. A roof-classified surface describes the builder's current classification. |
| Fleet.csv | Actual fleet queue observations keyed by actor, state and model, including owner and paint. |
| CycleIdentity.csv | Two controlled bicycle examples. The diagnostic also checks a scheduled rider on reload when one is available. |

The inventory pass runs only during diagnostics. No normal gameplay frame performs an object-ID capture or rebuilds buildings for the audit.
