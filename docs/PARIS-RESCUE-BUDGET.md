# Live Paris rescue spending

These are simulated municipal prices in game dollars. [Rescue spending](../Assets/Scripts/LiveParis/ParisRescueBudget.cs) debits city cash immediately. The total appears under **Rescue → Impact**. The **Paris rescue and extra coverage** line in **Budget → Cash movements** records payments for the selected period. Monthly operating rates exclude these direct cash payments.

## Incidents

Call `ParisRescueCost(kind, missed, uninsured)` once at final resolution, including missed calls. Exclude synthetic warm-up and replay. Medical calls cost $2, crashes $5, floods $7 and fires $10. Other kinds use the $2 base. A miss adds $4. The city contributes $1 per full $10 of positive uninsured loss, up to $30. The largest combined debit is $44.

## Policy funding

Reinforcement costs $160 per citywide day and extra treatment spaces cost $100. Call `ParisRescueCoverage(minutes, reinforce, extraBeds)` with elapsed city game minutes under those switches. Split intervals at policy changes. Opening the layer, resuming and rebuilding dispatch history consume no billable time.

A single integer on CityState holds the unpaid fraction in 1/1,440 dollars across policy changes and midnight. Both charges stop when disabled. Each debit draws at most the positive cash balance. Unfunded whole dollars lapse without creating arrears or changing policy switches.

## Scale and checks

Using the shipped ParisFire.json and [dispatch rates](PARIS-DISPATCH.md), neutral demand with no rain or crowd surge gives roughly $566 per day in primary operations before additional rescues, misses and aid. That is about $17,000 per 30-day month. Both policies together add $7,800 per month. Compare the resulting roughly $24,800 against monthly income less expenses when evaluating the city's cash forecast.

Run `CheckParisBudget(check)` on a disposable Live Paris simulation. It checks incident charges, a 1,501-minute interval against minute steps, paused and disabled intervals, independent policy prices and limited cash. It restores cash and the fraction even if a check throws.
