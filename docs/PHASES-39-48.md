# Tidehaven · A first term on the bay

## Playing a term

Choose **Build a City** to grow Willow Bay or **Become Mayor** to start with a working harbor, services and traffic. In Port Azure the market comes first. In Willow Bay the first project is housing. **Sandbox** opens every street design and skips the council. The six district designs are free in Sandbox. Detailed tools still quote their usual prices and the city replenishes its construction funds each morning.

Select a project to see a suggested location. Click near a different street to change it. The preview shows individual uses, orientation, cost and construction time. Rotate with **R** and confirm with **Enter**, or cancel with **Esc**. Roads open first. Buildings take two or four simulated days. The city clock runs faster from above, then slows as you zoom down to street level. **Space** toggles pause. **Watch opening** moves the camera to the work site and speeds up the clock until the block opens.

**Straight** switches to a corner and **Flip** mirrors the lots. Compare street styles before paying. Cottages use quiet streets, High street brings shops below housing, and Boulevard adds larger buildings and roads. The latter two unlock on projects two and three. The price, construction time, speed limit, job capacity and upkeep update as you change the plan.

Use **Find home** on the neighbor card before choosing a site. Bringing a park, clinic or school within reach of the same home can earn $600 and two points of support for each new service. The Gazette records the family's news and project openings. **Shift + G** opens it when no preview is active.

A completed block earns a grant. Decide how to use the city's resources. The clinic has a deadline and emergency crews cost money if you miss it. Your project stays open after a missed deadline. At the end of the term, 50% support wins re-election. Keep playing with the city you built, open the [seven-chapter charter](CITY-CHARTER.md) or start a new city in a separate save slot.

| Difficulty | Willow Bay budget | Fast construction per block | Grant per project | Clinic deadline |
| --- | ---: | ---: | ---: | ---: |
| Relaxed | $80,000 | $2,000 | $6,000 | 20 days |
| Standard | $42,000 | $6,000 | $3,500 | 10 days |
| Tight budget | $24,500 | $7,000 | $1,800 | 6 days |

Port Azure starts with an extra $25,000 and charges an additional $5,000 per block to connect to the existing grid. The preview includes these charges. Ordinary building tools retain their normal prices. Buying supplies extends the deadline by six days. The campaign ballot covers the six district projects. The regular citywide election calendar continues separately.

**All tools** opens the full editing interface, including the detailed road, parcel, landscape, demolition and transit tools. **District view** brings the campaign controls back. Existing cities loaded from the classic menu keep their original controls. The command-line flag `-classicCity` bypasses the starting screen.

## Design and verification

| Phase | What to check in play |
| --- | --- |
| 39 · Opening | Can a new player find the first action, see who needs it and open a block without a guide? |
| 40 · Controls | Move, orbit, inspect a resident, edit a road, pause and switch views without losing the current objective. |
| 41 · Building | Compare a suggested street with a manually chosen one. Rotate onto occupied land, recover, build and undo. Verify the wallet and all eight cells. |
| 42 · Progression | Open a row, market, greenway, clinic, campus and civic square. Check the grant and unlock after construction. |
| 43 · Districts | Return to a named block, check its occupants and inspect its buildings. Alter the street and check how the block status changes. |
| 44 · Politics | Compare the budget and support effects of passes, industrial filters and outreach. Check the vote after the last opening. |
| 45 · Crisis | Compare opening the clinic on time with hiring emergency crews. Check that the relief charge happens once. |
| 46 · Residents | Visit the featured neighbor, compare their actual services with their requests, save and reload. |
| 47 · Feedback | Check preview markers, placement sound, opening sound, mute, and legibility on different screens. |
| 48 · Balance | Compare starting budgets, grant sizes, deadlines, election results and free building. Ask a new player when they first wanted to keep building and when they felt stuck. |

Run the in-player checks from the project root after a build.

```sh
mkdir -p Build/Quay
./Tools/mac.sh play --no-build --foreground -quayQA -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Quay/play-1600.log"
```

With the command above, screenshots and temporary round-trip saves go next to the player log in `Build/Quay`. The flight advances days through the city simulator between UI actions. It checks the rules and screen flow. A real-time first session with a new player is still needed to judge pacing and enjoyment.

## Mac player results

The signed player passed 71 campaign checks at 1600 × 960 and the same 71 checks at 1280 × 720. Both runs produced identical check logs. The test verified the player assembly before and after both runs. The tested Assembly-CSharp.dll SHA-256 was `ad2850a76ded74eceb8e542006ccd70592e35f2bca09e774b0bf693e268bd9eb`.

| Route | Result |
| --- | --- |
| Standard Willow Bay | Six projects in 18 days. Population rose from 224 to 336 and employment from 134 to 199. The city finished with $36,651 and 74% support. |
| Relaxed Willow Bay | The city finished with $113,651 and 81% support. |
| Tight Willow Bay | The city funded services, kept the shorter deadline and took the school grant. Cash reached a low of $4,813 and ended at $9,254 with 62% support. |
| Tight Port Azure | Regular fares, no filters or outreach, missed clinic deadline, one relief payment, all six projects finished by day 25. The district vote ended at 37%. |
| Sandbox | A boulevard with civic services opened for construction with zero charge. Road and demolition buttons entered the corresponding tools. |

The run also checked undo and refund, the camera target for construction, street rotation and mirroring, the chart of available designs, a mid-build save round trip, an invalid district address and the unsaved-city warning. The test advances most days directly and sets the camera to its destination before capturing. It does not measure frame pacing or establish whether a first-time player enjoys the session. The existing charter was opened but its seven chapters were outside this test.
