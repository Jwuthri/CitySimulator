# Tidehaven Fusion 0.20.5

Open **Build → Fusion-0.20.5 → Tidehaven.app**. For a quick tour, start a fresh **Port Azure** and turn **Fast days** off. Existing cities keep their road designs. Use a separate save slot before changing an older city.

## Try the new features

1. **Build a cycle route.** Open **Roads → Bike lanes**. Drag a straight road, select **Curve** for a bend or **Replace** to convert a road you built. The green lanes cost $48 per new land tile. Look near lot 51 / 58 in a new Port Azure to see the crossings. Click **People → Walk / cycle → Daily routine** to follow a rider.
2. **Watch a pickup.** Choose **People → Drive / taxi** and open a taxi rider’s **Daily routine**. Compare the fleet number and the pickup countdown with the occupied trip. Nearby free vehicles can take the next booking after drop-off. The inspector shows how many cabs are available, approaching and carrying riders.
3. **Follow a shipment.** Early in the day, inspect a shop or factory, then open **Operations → Supply → Follow truck**. The camera follows a truck on the road or jumps to its departure. Inspect the cargo and arrival time, then open **Receiving shop** and check its stock. If all loads have arrived, try another business or the next morning. Imported stock has no local truck.
4. **Move a family.** Open **Housing → Browse homes → Household budget → Terms → Move home**. Compare **Lowest rent** and **Closest first**, select an address and review the monthly rent and remaining savings. Select **Sign lease** to commit. Owners sell and settle the mortgage first. Displaced households pay no moving fee. The family keeps its members and jobs.
5. **Check the metro.** Compare a ramp from street level with the underground cutaway. Coaches should disappear behind the portal as they enter the tunnel. On Paris S1, try changing the level of a stop and undoing it. A station without enough clearance for a ramp should keep its existing level. Cars, buses and pedestrian paths bend around the median opening.

This build also integrates the separate office market, demand by zoning group and updated planning tools. See the [Phase 2 guide](FUSION-0204.md) for bus timetables, relationships, leases and business policies.

## Simulation limits

* Cyclists prefer protected streets and can share paths outside them. Bridges, metro openings and imported road geometry keep their existing cross sections. Cyclists use the existing walking clearance checks for the final approach to a building.
* Taxi assignments are scheduled for the day. Dispatch looks for idle vehicles near a pickup and uses reserve vehicles when required. It does not simulate a private taxi company’s finances.
* The city accounts for every scheduled local shipment. It creates a limited number of visible trucks near the camera, plus the selected shipment. Stock changes at the scheduled arrival, which includes estimated traffic delay. A visible truck can be delayed independently at a signal.
* Moves are player-directed. Offers require a whole powered, watered unit with room and an affordable lease. Working households must remain on a connected road network serving their jobs. A move can change commuting costs.

## Verification

The Mac player was built with Unity 6000.3.24f1 from `72fa409`. The editor tests cover lane clearance in both directions, a detour onto a protected road, an unchanged route for drivers, taxi reuse, freight stock, household moves and metro service. The packaged app was extracted and replayed in Port Azure and on the seven Atlas maps. The city-life replay checked that the same taxi was empty on approach and occupied after pickup, signed a lease, verified the resident’s new address and job, and followed a truck carrying 25 cases.

The windowed tests ran at 1600 × 960 on an Apple M5 Pro. These numbers use elapsed wall time from the frame CSVs, excluding initial loading. They describe a short scripted run on this machine. The Unity frame counter in the logs uses a different clock.

| Test | Frames | Average FPS | 95th percentile | Longest frame |
| --- | ---: | ---: | ---: | ---: |
| Eastbank pan and zoom | 600 | 117.7 | 10.3 ms | 46.7 ms |
| Tokyo pan and zoom | 600 | 75.4 | 18.9 ms | 26.6 ms |
| Eastbank GPU street traffic | 240 | 119.3 | 9.6 ms | 16.7 ms |

The GPU traffic test used the GPU path on all 240 frames. Separate batch runs exercised 64 midnight transitions and a city starting with one million residents. In the latter, 20 synchronous daily updates took a median 149 ms each. The asynchronous overnight test displayed 53 intermediate frames across three midnights. Batch results measure simulation workload and do not predict windowed frame rates.

To repeat the two feature replays from the project root, run these commands one at a time after building the player with `./Tools/mac.sh build`. Close a running game first.

```sh
./Tools/mac.sh life
./Tools/mac.sh metro
```
