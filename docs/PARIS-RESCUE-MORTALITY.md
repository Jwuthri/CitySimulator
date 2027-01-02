# Live Paris rescue outcomes at midnight

The [rescue dispatcher](PARIS-DISPATCH.md) can resolve a medical call or crash against a simulated resident. These probabilities are fictional game settings. They carry no clinical meaning and use no real patient records.

A completed transfer uses game minutes to first response plus any extra time spent beyond a 45-minute allowance from arrival at the scene to handover. A failed dispatch or transfer uses the full elapsed time. Both use at most 60 minutes for this calculation.

[ParisRescueMortality.cs](../Assets/Scripts/LiveParis/ParisRescueMortality.cs) compares one seeded draw per incident and resident against a threshold in 10,000. Keeping the draw fixed allows comparisons of the same case under different responses.

- Routine calls add one point for every minute after 20 and 30 more for a missed call. Prompt routine calls carry zero points.
- Cardiac cases, medical rescues and crashes start at 12 points. Add two for each pre-incident health point below 50, six for each minute after five and 550 for a missed call. An AED assist on a successful response within ten minutes divides the threshold by three, rounded down.
- An unmatched call cannot cause a resident death. A resident already awaiting fatal settlement cannot receive another outcome.

The rescue ledger records a fatal result when the call resolves. City population and household accounting settle at the next advancing census. The save stores only pending resident IDs in the existing metadata. Same-day refreshes keep them pending. IDs follow residents when rosters change. An ID already absent from the census cannot affect somebody who took that slot.

At midnight, [resident retention](../Assets/Scripts/Simulation/LaborMarket.cs) sends matching IDs to the existing [death and replacement path](../Assets/Scripts/Simulation/DailyLife.cs). This releases the job, increments the city's deaths in care and passes the household to [estate settlement](../Assets/Scripts/Simulation/Families.cs). A simultaneous clinic outcome is counted once. The population model fills vacated slots by birth or arrival, so deaths do not imply an equal fall in city headcount. The pending list clears after that census.

The player check compares prompt and missed responses for one seeded resident, checks duplicate protection and snapshot isolation, advances the day and checks the old ID and both city counters.
