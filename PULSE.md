# Tidehaven Fusion 0.18.5 performance checks

## Try it

Save your city. Choose **Cities → Original cities → Eastbank** for a city with 100,000 residents. Press **Esc** to select Fast detail, enable Fast days and choose **8×**. Close the inspection panel and pan over the centre while the date changes. For street-level motion, switch Fast days off and use **1×**.

## What changed

- Independent jobs look up platforms and candidate departures in parallel for large passenger volumes. Seat claims stay in resident order. Two bytes per ticket record the range of time buckets in the boarding index.
- Burst computes the number of riders waiting, entering, riding and leaving. The vehicle renderers receive counts and seat masks. End-of-stop comparisons retain the precision of the managed simulation.
- The city computes travel totals alongside finances and relationships. Workers calculate mood and stress by home. An ordered list lets recruitment skip residents with existing jobs.
- Rendering reuses transformed corners for walls and beams and precomputes common tree directions. It can pause the facade material pass every 4,096 vertices while moving. The selection outline has a separate buffer so clicking a building leaves partially built blocks intact.

## Measurements

This comparison uses Eastbank on an Apple M5 Pro. Both players ran with Metal in Unity batch mode at 640 × 480 because the Mac display was locked. Background workload varied. These are simulation and offscreen test results. A windowed FPS comparison is still outstanding.

All timings are milliseconds. The baseline uses commit `b316f9f` with the same stress test added. That commit includes the shoreline fix, so both versions use the same starting parcels. The baseline ran first and last to reduce the effect of changing machine load.

| Run | Day median | Day p95 | Midnight median | Midnight p95 | Worst midnight | 1,920 dispatches |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Baseline A | 31.71 | 35.33 | 30.30 | 34.50 | 36.50 | 253.87 |
| 0.18.5 A | 27.49 | 30.41 | 28.70 | 41.76 | 52.50 | 163.53 |
| 0.18.5 B | 27.75 | 30.36 | 26.00 | 29.01 | 31.71 | 164.79 |
| Baseline B | 31.77 | 35.50 | 30.59 | 34.31 | 36.30 | 250.27 |

The day test measures 40 fixed days after four warmups. The midnight test moves the camera and crosses 64 more midnights after four warmups. The table shows the frame containing the new day's results. The log also records the preceding frame. The p95 column shows the time within which 95% of samples finished. Dispatch time is the total over 1,920 clock samples, excluding validation.

Both runs reduced the median time to simulate one day by about 13%. Live passenger updates took about 35% less time. The median midnight frame improved in both runs, but the worst one reached 52.50 ms. The slowest frames still need work.

## Camera replay

The table shows offscreen frame times in milliseconds. Each pass follows the same 300 positions. This test exercises district loading and changes in detail without measuring display refresh.

| Run | Route | p95 | p99 | Maximum | Over 33 ms |
| --- | --- | ---: | ---: | ---: | ---: |
| Baseline | Eastbank 1 | 6.8 | 10.9 | 15.8 | 0/300 |
| Baseline | Eastbank 2 | 6.0 | 13.1 | 13.5 | 0/300 |
| Baseline | Tokyo 1 | 7.2 | 9.1 | 20.7 | 0/300 |
| Baseline | Tokyo 2 | 6.9 | 9.4 | 20.4 | 0/300 |
| 0.18.5 | Eastbank 1 | 4.7 | 5.5 | 14.6 | 0/300 |
| 0.18.5 | Eastbank 2 | 4.4 | 5.3 | 12.1 | 0/300 |
| 0.18.5 | Tokyo 1 | 8.1 | 11.2 | 21.7 | 0/300 |
| 0.18.5 | Tokyo 2 | 5.7 | 7.1 | 19.1 | 0/300 |

## Correctness and reproduction

All six city checkpoints and the combined digest of 68 days and live passenger counts matched the baseline. The separate calendar test compared 44 consecutive dates and 4,184,124 ticket legs using serial and parallel lookup. The last day had 91,432 reserved seats with no duplicates or unassigned riders.

After `./Tools/mac.sh test` and `./Tools/mac.sh build`, run `./Tools/mac.sh days`, `./Tools/mac.sh calendar` and `./Tools/mac.sh stress`. Use `./Tools/mac.sh camera` and `./Tools/mac.sh dense` with an active display for the normal windowed routes. The raw logs from the packaged player are in the release folder under Tests.
