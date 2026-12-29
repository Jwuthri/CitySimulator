# Port Azure city decisions

[Browse 12 player captures](../Tools/street-review.html#Decisions) · [Return to the player guide](GUIDE.md)

Open Port Azure with the compact HUD. Each tool uses the current city. The screenshots show test scenarios, so your treasury, tax rates, lines and properties stay as you left them.

## Read a month and set the budget

Press **T** or select the treasury, then open **Trends & reserves**. Use the arrows beside each measure to compare any two of the 14 series. Try residents above balance. Hover over either chart to read the same month in both. The charts use separate scales.

- Choose a 12, 24 or 60 month window. **Earlier** and **Later** page through up to 240 saved months. The annual change appears when the matching month a year earlier is available. A city without history shows live figures until the first 30-day close.
- **Balance** shows the operating rate at month end including debt service. The ledger underneath shows cash actually settled during the month. If tax rates or staffing changed, these numbers can differ.
- Choose a transfer amount and use **Save** or **Use**. Saving leaves at least $1 in cash. The city draws on savings before taking an emergency loan. Transfers change spendable cash and reserves without changing operating income.
- Set the annual land tax between 0% and 2% in steps of 0.1 percentage point. It starts at zero. The assessment uses land value and area on completed local zoned sites, including surveyed parcels. Adding floors alone leaves that assessment unchanged.

## Save a neighborhood and compare blocks

1. Open **Zone**, pick a use and building type, then choose **Follow**. Set the width, depth, income band and floor settings. For the example in the gallery, use a 32 × 36 m apartment lot.
2. Open **Districts**, choose the architectural character and set the limits. The example uses Riviera, continuous façades and four to seven floors. Open **Named codes**, enter a name and choose **Save current**. To save the lot layout alone, open **Codes** directly from zoning.
3. To duplicate a code, enter a new name before selecting **Copy** beside the original. Each city retains up to 64 named codes. Choose **Use** and drag beside a built street. Repeat on a bend.
4. Read the fitted floor area, homes, jobs, usable parking and unused frontage next to the zoning tool. A driveway must reach a bay for it to count. Red sites identify conflicts. Reduce the parking minimum or increase the lot size to resolve a shortfall.

The card estimates opening capacity. Demand, utilities and review still determine when tenants arrive. Existing district rules take precedence on their sites. District painting starts with **Vacant land only**. Historic protection and manually designed buildings retain their safeguards. **Clear active code** releases the saved rules and keeps the editable zoning controls.

## Change street width

Open **Roads**, choose **Edit lanes** and pick a width. Draw a straight or curved road, or select **Upgrade** to price work on existing city streets. For a bend, click the existing curved section to quote it as a unit.

| Profile | Street space |
| --- | --- |
| 12 m Local | Two central 3 m strips, narrow walking or cycling strips and sidewalks |
| 16 m City | Four 3 m strips and 2 m sidewalks. Older roads use this profile by default |
| 20 m Transit | Four 3.5 m strips and 3 m sidewalks |

The selected width controls lane centers, curb positions, frontage, access and platform offsets. A wider road can take space from the front of a property. The preview marks conflicts and refuses the work without demolishing buildings or charging the treasury. Use **⌘Z** after a successful upgrade to restore the previous section.

## Control a junction

Inspect a level, straight city junction. Open **Turns** and **Individual lane connectors**. Choose the incoming arm and exit, then click a gold incoming handle and a mint outgoing handle. The connection matrix works from farther away. **Reset this turn** restores automatic lane choices.

Open **Timing & geometry** for two more controls.

- **Signals** lets you assign protected left turns. Each protected axis adds a five-second green plus four seconds for amber and clearance. Queue timing reallocates up to three seconds between the through movements at a cycle boundary.
- **Roundabout** previews diameters of 12.6, 15.2 and 18.8 m. Select an approach and exit to see an 11.16 × 2.60 m school bus sweep the first lane pair. The readout measures the gap to the raised island. Check the construction charge and blocked edges before choosing **Apply diameter**. **Restore original junction** brings back the preceding controls and valid lane connections.

## Edit service without deleting a bus line

Press **V**, choose a local line and open **Service → Edit stops & fare**. Click a numbered stop, then click a new street to insert after it. You can also drag from a stop to a street or onto another stop. **Earlier**, **Later** and **Remove** edit the draft. Express service allows fare changes. Switch back to local service to edit the complete route.

The preview traces the proposed loop, counts transfer riders and identifies trips that lose an endpoint. New stops cost $250 each. Fleet figures show requested vehicles before depot limits. The income estimate uses existing trips that retain their stops. **Apply line** recalculates service and passenger connections. **Discard** leaves the original line and treasury alone.

Set a line to free, the standard $1 fare or $2 to $4. A commuter pays one through fare. The highest fare on the trip wins, with ties going to the first operator. The citywide pass takes precedence. **Compare → Line accounts** shows regular riders, deployed fleet, fares, cost and net by line. **Observations** returns to the measured 30-day history.

## Compatibility and verification

The tools operate on editable city infrastructure. Surveyed routes remain read-only. Compact Paris keeps its regional architecture. Mapped Paris retains its surveyed streets, building footprints, Métro and regional rail.

The [Port Azure test](../Assets/Scripts/PhaseTwoFlight.cs) uses fresh cities and temporary save files. To repeat it, run `./Tools/mac.sh build` and then `./Tools/mac.sh decisions` at the project root. The [decision log](../Build/Fusion-Master/decisions.log) and captures are written beside the single Mac app. The [planning](../Build/Fusion-Master/planning.log), [public works](../Build/Fusion-Master/works.log), [traffic](../Build/Fusion-Master/junction.log), [city and Paris](../Build/Fusion-Master/metropolis.log) and [Métro](../Build/Fusion-Master/metro.log) checks cover the related tools.
