from pathlib import Path
import argparse
import re
parser=argparse.ArgumentParser()
parser.add_argument('--editor-logs',type=Path,help='Directory containing test, scale and build output from this run')
args=parser.parse_args()
def find(p,text):
    m=re.search(p,text)
    if not m: raise ValueError(p)
    return m.groups()
out=Path('Build/Fusion-Master')
wing,lot,play,atlas,dense=[(out/(p+'.log')).read_text() for p in ('wings','lot','player','atlas','dense')]
if args.editor_logs:
    checks,scale,build=[(args.editor_logs/(p+'.log')).read_text() for p in ('test','scale','build')]
else:
    checks,scale,build=[Path('Build/'+p+'.log').read_text() for p in ('checks','scale','unity')]
for text,term in [(wing,'QA wing flight finished'),(lot,'QA lot flight finished'),(play,'QA finished'),(atlas,'Atlas finished'),(dense,'Dense flight finished')]:
    assert term in text and not re.search('Exception:|ERROR:|failed|unsupported|violations [1-9]|[1-9][0-9]* unassigned',text)
assert 'Haven scale checks passed' in scale and 'Six-wing checks passed' in checks and 'Crossbay checks passed' in checks and 'Build Finished, Result: Success' in build
routes=re.findall(r'QA walks (.+?) attempted (\d+), walk .+?segments (\d+) including (\d+) at interchanges, violations (\d+)',play+'\n'+atlas)
parts=sum(int(seg) for _,_,seg,_,_ in routes)
assert len(routes)>=3
pace=(out/'street.log').read_text()
assert 'Pace finished' in pace and 'failed' not in pace and 'QA crowd finished' in wing and 'QA checked angled rail pier' in play
samples=re.findall(r'Pace (.*?) (walk|drive) m/s n=(\d+) median=([0-9.]+) p90=([0-9.]+) max=([0-9.]+)',pace)
assert len(samples)>=4
flow=(out/'flow.log').read_text()
calls,reds,queues,errors=find(r'Flow calls (\d+) red holds (\d+) queue holds (\d+) errors (\d+)',flow)
assert int(errors)==0 and 'Flow finished' in flow
junction=(out/'junction.log').read_text()
plants=(out/'plants.log').read_text()
for text,term in [(junction,'Traffic finished'),(plants,'PlantQA finished After'),(lot,'QA garage ramps finished')]:
    assert term in text and not re.search('Exception:|ERROR:|failed|unsupported',text)
spacing,clearance=find(r'minimum queue spacing ([0-9.]+)m, pedestrian clearance ([0-9.]+)m',junction)
mapped,=find(r'Traffic Paris (\d+) mapped approaches',junction)
chats,=find(r'QA indoor conversations (\d+) pairs',wing)
visits,bays,upper=find(r'QA public parking (\d+) visits, (\d+) bays, upper level (\d+)',lot)
greens=re.findall(r'PlantQA (\w+) After fps=([0-9.]+) simSeconds=([0-9.]+) days=(\d+)',plants)
assert len(greens)==6
blocked=sum(int(n) for n in re.findall(r'QA walks .*? blocked (\d+) including',play+'\n'+atlas))
for log in (wing,lot,play,atlas,dense,pace,junction,plants,flow):
    if re.search('Native Crash Reporting|double fault|Assertion at mono|SIGSEGV|Exception:|failed|ERROR:',log):
        raise RuntimeError("Player log contains an error. Review the console output before packaging.")
crowd,moving=find(r'indoor crowd playback ([0-9.]+) FPS over 180 frames, (\d+) changed position',wing)
assert 'QA life finished' in wing and 'Social checks passed' in checks and 'Outing checks passed' in checks
day,friends,couples,shopping,leisure,both=find(r'QA life day (\d+), (\d+) friendships, (\d+) couples, (\d+) shopping, (\d+) leisure, (\d+) both',wing)
visits_by_city=re.findall(r'QA outings (.+?) shopping (\d+), leisure (\d+), segments (\d+), blocked (\d+), violations (\d+)',play+'\n'+atlas)
assert len(visits_by_city)>=3 and all(row[-1]=='0' for row in visits_by_city)
people,placed,visible=find(r'floor \d+, (\d+) present, (\d+) placed, (\d+) visible',wing)
w,=find(r'wing crossing ([0-9.]+) FPS',wing)
stair,=find(r'indoor stair route ([0-9.]+) FPS',play)
street,=find(r'Eastbank street view ([0-9.]+) FPS',play)
over,p99=find(r'QA flyover \(8x sim\) fps ([0-9.]+), p99 frame ms ([0-9.]+)',play)
maps=re.findall(r'Atlas flight (.*?) (\d+x) ([0-9.]+) fps p95 ([0-9.]+) ms, max ([0-9.]+) ms',atlas)
stress=re.findall(r'Dense flight (High|Fast) (\d+x) 1600x960, ([0-9,]+) people, (\d+) days, ([0-9.]+) FPS, p95 ([0-9.]+) ms, p99 ([0-9.]+) ms, worst ([0-9.]+) ms',dense)
ticks=re.findall(r'Haven scale (\d+) to (\d+) residents, .*?Step median ([0-9.]+) ms, p95 ([0-9.]+) ms. Road refresh median ([0-9.]+) ms. State copy median ([0-9.]+) ms.',scale)
assert len(stress)==3 and len(ticks)==3 and len(maps)==8
def completed(name,marker):
    log=(out/(name+'.log')).read_text()
    if marker not in log or re.search(r'Native Crash Reporting|Exception:|ERROR:|failed|unsupported|[1-9][0-9]* unassigned',log):
        raise ValueError("Incomplete or failing test in "+name+".log")
    return log
events=completed('events','Venue calendar finished')
calendar=completed('calendar','Calendar finished')
midnight=completed('stress','Stress finished')
crowd_log=completed('crowd','Street load finished')
camera=completed('camera','Camera finished')
million=completed('1000k','Scale finished')
days,legs=find(r'Calendar matched (\d+) days and (\d+) passenger legs',calendar)
nights,venue_legs,paid=find(r'Venue calendar matched (\d+) nights, (\d+) passenger legs, (\d+) admissions',events)
transitions,=find(r'Stress midnight (\d+) days',midnight)
frame95,peak=find(r'Stress worst frame per transition median [\d.]+ p95 ([\d.]+) max ([\d.]+) ms',midnight)
camera_rows=re.findall(r'Camera (.*?) pass (\d+) 1600x960 ([\d.]+) FPS, p95 ([\d.]+) ms, p99 ([\d.]+) ms, max ([\d.]+) ms',camera)
street_fps,visible_peak=find(r'Street load 1600x960, ([\d.]+) FPS, .*?peak visible (\d+)',crowd_log)
large_fps,large95,large99,large_peak=find(r'Scale camera 1000000 Fast 1600x960 ([\d.]+) FPS, p95 ([\d.]+) ms, p99 ([\d.]+) ms, max ([\d.]+) ms',million)
interval,slow,total=find(r'Scale overnight 1000000 .*?max interval ([\d.]+) ms, (\d+)/(\d+) over 100 ms',million)
assert len(camera_rows)>=4
def table(data):return '\n'.join('| '+' | '.join(row)+' |' for row in data)
test,=find(r'QA (wing flight finished, .*)',wing)
device,=find(r'Initializing Metal device caps: ([^\n]+)',wing)
info=f'''# Tidehaven Mac release checks

This release ran on {device} with Metal at 1600 × 960 in a window. Unity 6000.3.24f1 used the frame settings in each test. Other work on the machine can affect these measurements. These short samples describe these specific views. Results vary with hardware, view, time speed and population.

## Following a person

| Camera | Mean FPS | Sample |
| --- | ---: | ---: |
| Crossbay with {visible} visible occupants | {crowd} | 180 frames |
| Crossbay wing crossing | {w} | 180 frames |
| Port Azure stairs | {stair} | 150 frames |
| Eastbank street follow | {street} | 135 frames |
| Port Azure flyover at 8× | {float(over):.1f} | 450 frames |

The Port Azure flyover recorded {float(p99):.1f} ms at the 99th percentile. The indoor camera tests sampled an entire animated route including transitions. The indoor crowd test found {people} people on the selected floor, placed {placed} on clear paths and drew {visible} at once. During the sample, {moving} people changed position. Nearby occupants share street character meshes. The renderer pools their models, omits people outside the view and reuses unchanged frames.

## People, parking and junctions

The opening sample showed {chats} conversations. The player test clicked a speaker and switched to the listener, checked mutual IDs, gesture state while paused, room boundaries, sightlines and separation. It also switched to following a resident and verified that visitors disappear in the connecting passage.

The three-level garage had {bays} spaces and {visits} recorded visits, with {upper} upper-floor bookings. A test followed one driver through both ramp heights and the stair flights in both directions.

The bus test checked {int(calls):,} stop calls, with {int(reds):,} signal holds and {int(queues):,} queue holds.

A controlled stop and restart measured {spacing} m minimum car spacing and {clearance} m pedestrian clearance. The live run also checked red lights, queuing, pause and {int(mapped):,} mapped approaches in Paris.

## Port Azure vegetation

These camera samples ran with textured planting at 1600 × 960, VSync off and the frame cap disabled. Each view measured 360 frames. The last view accelerates days. The faster benchmark settings differ from normal play.

| Camera | Mean FPS | City seconds elapsed | Days crossed |
| --- | ---: | ---: | ---: |
{table(greens)}

## Friends and outings

In Port Azure on day {day}, the simulation recorded {friends} friendships and {couples} partnerships. There were {shopping} shopping plans and {leisure} leisure plans, with {both} residents scheduled for both. The player opened a partner profile, saved and restored the relationship, then followed another resident out and back for each activity.

| City | Shopping legs | Leisure legs | Segments | Blocked legs | Violations |
| --- | ---: | ---: | ---: | ---: | ---: |
{table(visits_by_city)}

## Street pace

| City | Mode | Samples | Median (m/s) | p90 (m/s) | Peak (m/s) |
| --- | --- | ---: | ---: | ---: | ---: |
{table(samples)}

These measurements use repeated observations of on-screen travellers at a fixed 30 Hz simulation step. The test records displacement over six frames. Walking speeds include turns. Driving speeds include cruising, slowing down and parking where present. Pause, close-up playback, wait skipping and zooming out are checked separately.

## Eastbank with 100,000 starting residents

| Graphics | Speed | Residents | Days advanced | Mean FPS | Frame p95 (ms) | Frame p99 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
{table(stress)}

Each run sampled 360 frames after warm-up. Fast graphics here also used accelerated days. Day changes update households, schedules and transport bookings, and can produce visible stalls. Leave fast days off for smoother tracking.

## Traffic and midnight

The calendar replay matched {days} days and {int(legs):,} passenger legs. The venue test matched {nights} nights, {int(venue_legs):,} passenger legs and {int(paid):,} admissions. Across {transitions} midnight transitions the slowest frame per transition reached {frame95} ms at p95 and {peak} ms at worst.

The street crowd test reached {visible_peak} visible travellers and averaged {street_fps} FPS.

| Camera | Pass | Mean FPS | Frame p95 (ms) | Frame p99 (ms) | Longest (ms) |
| --- | ---: | ---: | ---: | ---: | ---: |
{table(camera_rows)}
| Eastbank at one million, Fast | 1 | {large_fps} | {large95} | {large99} | {large_peak} |

At one million starting residents the three-midnight test recorded {slow} of {total} intervals over 100 ms. Its longest interval was {interval} ms.

## Real-map flights

| City | Speed | Mean FPS | Frame p95 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: |
{table(maps)}

## Daily simulation in the Unity editor

The 512 × 512 simulation used synchronous Burst compilation, safety checks, ten days of warm-up and twenty measured days. Times below are in milliseconds. Road refresh and state copy are separate operations.

| Initial residents | Final | Median daily step | Daily p95 | Median road refresh | Median state copy |
| ---: | ---: | ---: | ---: | ---: | ---: |
{table(ticks)}

## Route checks

The editor exercised 1,152 six-wing trips on two lot sizes in four rotations, 1,024 paired home and workplace assignments and 162 additional Crossbay routes. Indoor clearance tests covered 76 floor samples, including doorway sweeps, walking paths, furniture and other occupants. The player followed a resident around three wings to the original room, then tested an overflow parking trip to a secondary wing and back to the car. The lot test checked both shared and curb spaces. Street tests covered rail supports, shelter glass, benches, boarding paths and the removal of transit structures.

| City | Routes sampled | Segments | At interchanges | Violations |
| --- | ---: | ---: | ---: | ---: |
{table(routes)}

The walking tests sampled {parts:,} path segments against the simulated obstacles. The tests reported {blocked} blocked routes. They cover selected routes and cannot guarantee collision-free movement on every custom site or mapped street.

## Reproduce

Run `./Tools/check-fusion.sh` from the Unity project directory. Player checks run in their own save directory. The release folder contains the logs and screenshots.
'''
(out/'release-results.md').write_text(info)
print(test,', measured',w,'FPS across wings.',parts,'segments.',len(maps),'maps.',stress)
