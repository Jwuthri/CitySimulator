# Port Azure street inspection

[Open the 16 player captures](../Tools/street-review.html#Survey) · [Planning controls](PLANNING-HUD.md) · [Paris rail](PARIS-RAIL.md)

Use the **Compact HUD** and select **Inspect**. Click a finished shop on the waterfront, select **Activity**, then **Pin**. Click another shop. Gold identifies the pinned address and mint identifies the selection. Drag either heading to move a card.

![Two shops on the Port Azure waterfront with matching activity rows](images/street-SurveyCards.jpg)

## Compare the same measures

- **Today** shows occupancy or staffing, land value, height and building type. Click the first row for the residents or staff roster when one is available.
- **Activity** shows customers, absences and deliveries at shops. Appointments, enrollment and household measures appear where relevant.
- **Access** checks the street and utility connections. The nearest scheduled stop is measured in a straight line from the building. Select that row to open the line at the stop. A walk around a waterway can take considerably longer.
- Select the highlighted reason to open its map. **Employment** is a direct shortcut on either card. Close the map to recover both addresses and the shared tab. **Locate** deliberately moves the camera.
- **Details** opens the full inspector. **Summary → Float card** returns to the compact view. The classic HUD keeps the sidebar.

## Read the maps

The button above the legend switches between the extra drawing and **Lots only**.

| Map | How to read it |
| --- | --- |
| Employment | Homes measure the share of working-age adults employed. Other workplaces measure filled posts. A full column rises 36 m above its base. |
| Education | A school column shows staff divided by available posts. The colors at homes show access. |
| [Traffic](images/street-SurveyFlow.jpg) | Arrow direction comes from local drivers. White indicates at least 58% of cruising speed, amber indicates slower traffic and red indicates less than 8%. Zoom in and turn off Fast days for measured traffic. Disabling Motion fixes the arrows to the approaches. |
| [Noise](images/street-SurveyNoise.jpg) and pollution | The field blends samples within about 55 m. The legend reports the number of contributing addresses. Inspect a lot for its own reading. Noise is a relative index. |

Hover a column or arrow to see the underlying value. At city scale the map keeps the lot colors and hides individual columns.

## Follow an alert through a change

Click the story beside the city name, or choose **Track** on a warning pin. **Compare fixes** starts tracking a service problem too. The small close button on the story mutes the topic for seven city days. Tracking and mute dates survive a save.

1. On the fire map, compare station sites. The forecast assumes full staffing and utilities.
2. Choose a site. Construction alone leaves the warning open. The game checks the same addresses as coverage changes.
3. Open **G → Headlines → Alert history** to see up to eight cases. Select one to visit the remaining need. Hover a service case with a forecast to see the projected gap at the original address.

The [30-day fire station test](images/street-SurveyHistory.jpg) started with 299 unserved units at 12 addresses. Eleven cleared, and one property changed use or demand. The history kept the changed site separate when the final gap reached zero.

## Compare supply with demand

Click any demand dial, then **Supply**. Choose a row to inspect open supply, vacant places and capacity already being built. [The panel](images/street-SurveySupply.jpg) measures spaces for residents in housing and jobs in businesses. A negative value means a shortage against the model target. A positive value means surplus capacity. The upper bar is today, the lower one assumes all funded projects open fully occupied. Vacancies are measured separately.

The target uses the citywide employment and population assumptions from the demand model before taxes. Open supply requires street access, power and water. An unbuilt zoning designation adds no capacity. Tax rates and permit rules are unchanged. Select electricity, water or waste to open the corresponding map.

## Inspect a frontage after dark

![Shop signs, roof equipment and active doorways along the inside of a bend](images/street-CurveDusk.jpg)

In the [capture viewer](../Tools/street-review.html#Survey), select **Shop at dusk**, **Shop at night**, **Bend at dusk** or **Bend at night**. Drag the divider to compare with daylight. In the game use **More → Daylight** to preview lighting. The display clock controls lighting and shutters. Trips and passenger schedules continue to use simulation time.

Generic buildings use the supplied modular kits alongside Tidehaven models. Shops keep the same seeded name, fitted signs and window treatment across reloads. Street-facing doors follow the local wall angle. Occupied multi-lot homes, workplaces, schools and clinic shifts use different window schedules. Mapped and regional architecture keep their dedicated rendering. Paris Métro, RER, Transilien and TER keep their existing routes and vehicles.

## Reproduce the checks

Run `./Tools/mac.sh build` and `./Tools/mac.sh survey` in the project root. The survey uses a diagnostic Port Azure session and a temporary save. It writes [the log](../Build/Fusion-Master/survey.log), [the model report](../Build/Fusion-Master/SurveyModels.csv) and screenshots next to the single Mac app. Run `./Tools/mac.sh metropolis` for curved parcels, compact Paris and Greater Paris.

The model report repeats mesh assembly for the camera's candidate lots at both detail settings. It lists each address, distance, width, renderer, chosen slots and counts of offered and placed details. A slot ending in `~` uses distant geometry. An arrow records a substitution. Buildings obscured by foreground objects can still appear in this report.

In the tested district view, 177 candidate lots included 67 near-detail kit assemblies and 71 perimeter blocks. The near pass emitted 574 kit pieces and 97 socket details. The far pass retained 26 roof fittings. No requested module was missing. These are measurements of one scene.

| Dusk capture at 1600 × 960 | 95th percentile frame time | 95th percentile GPU time | Last frame draw calls | Unity allocated memory |
| --- | ---: | ---: | ---: | ---: |
| Retail frontage | 8.3 ms | 5.5 ms | 420 | 803 MiB |
| District | 8.3 ms | 5.9 ms | 422 | 794 MiB |

The [recorded timings](../Build/Fusion-Master/survey-timing.log) cover 90 frames per view after 20 warm-up frames with the simulation paused. For a separate [moving camera test](../Build/Fusion-Master/camera.log), run `./Tools/mac.sh camera`. The two 300-frame passes recorded 96.5 and 98.1 FPS in Eastbank and 57.8 and 62.6 FPS in mapped Tokyo at 1600 × 960. These measurements describe this Mac and the tested routes.

The [Paris run](../Build/Fusion-Master/metropolis.log) recorded 94 regional homes in compact Paris and 60,283 surveyed buildings in the mapped city. It checked 24 local Métro sections, 302 stop calls and 308 TER departures. The [station test](../Build/Fusion-Master/metro.log) also checked boarding and passengers inside the train.
