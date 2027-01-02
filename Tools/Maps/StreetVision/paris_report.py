"""Offline release readout. All counts refer to the supplied citywide run."""
from collections import Counter
import argparse
import datetime
import json
from pathlib import Path
import sqlite3
import subprocess

from paris_qa import APP, B, F, check_package, digest


def read(path):
    return json.loads(path.read_text())


def usage():
    tokens=Counter()
    jobs=0
    events=[]
    for sub in ('luna','signs','lettering'):
        report=read((F if sub=='luna' else F/sub)/'usage.json')
        assert not report['incomplete_jobs'] and not report['unattempted']
        assert report['models']=={'gpt-6-luna': report['complete_jobs']}
        jobs+=report['complete_jobs']
        tokens.update(report['usage'])
        for result in (B/sub/'jobs').glob('*/*/complete.json'):
            request=read(result.with_name('inputs.json'))
            assert request['via']=='codex-chatgpt' and request['model']=='gpt-6-luna'
            t=request['start']
            events.extend([(t,1),(t+read(result)['seconds'],-1)])
    assert len(events)==2*jobs
    peak=active=0
    for time,step in sorted(events):
        active+=step
        peak=max(peak,active)
    return dict(jobs=jobs,peak=peak,tokens=dict(tokens),
                first=datetime.datetime.fromtimestamp(min(events)[0]).astimezone().isoformat(),
                last=datetime.datetime.fromtimestamp(max(events)[0]).astimezone().isoformat())


def report(folder):
    validation=read(folder/'validation.json')
    assert validation['ok'] and not validation['errors']
    c=read(folder/'coverage.json')['totals']
    assert c['edges']==c['compiled']+c.get('partial',0)+c['inferred']+c['retained']
    assert len(validation['arrondissements'])==20
    for name in ('stage','capture'):
        subprocess.run(['shasum','-a','256','-c',name+'.sha256'],cwd=folder,check=True,stdout=subprocess.DEVNULL)
    subprocess.run(['codesign','--verify','--strict',APP],check=True)
    check_package(folder,APP/'Contents/Resources/Data/StreamingAssets/Regions')
    check_package(folder,Path('Assets/StreamingAssets/Regions'))
    checks=[]
    names=set()
    frames=[]
    expanded=(B/'combined.json').exists()
    routes=[folder,folder/'shops']
    if expanded:routes.append(folder/'growth')
    for path in routes:
        pose=read(path/'poses.json')
        assert len(pose)==40 and len({r['arr'] for r in pose})==20
        names.update(r['site'] for r in pose)
        if path==folder:
            assert pose==read(F/'ground/poses.json')
        for tag in ('before','after'):
            verified=read(path/tag/'checks.json')
            assert len(verified)==40
            for cam,check in zip(pose,verified,strict=True):
                k=check['key']
                assert k==cam['key'] and check['ready']
                assert check['photo']==digest(path/f'photo-{k}.jpg')
                assert check['capture']==digest(path/tag/f'game-{k}.png')
                checks.append(check)
        frames.append(read(path/'frames.json'))
    assert len(names)==20*len(routes) and all(f['sha256']==frames[0]['sha256'] for f in frames)
    assert frames[0]['sha256']==digest(APP/'Contents/Resources/Data/Managed/Assembly-CSharp.dll')
    with sqlite3.connect((folder/'ParisBuildings.sqlite').as_uri()+'?mode=ro',uri=True) as db:
        assert db.execute('PRAGMA quick_check').fetchone()[0]=='ok'
        buildings,observed,updated,any_geometry=db.execute("""SELECT COUNT(*),SUM(photo),SUM(changed),SUM(measured) FROM
             (SELECT map,building,MAX(basis='photo') AS photo, MAX(basis!='retained') AS changed,
                     MAX(basis IN ('photo','partial')) AS measured
              FROM walls GROUP BY map,building)""").fetchone()
        assert buildings==c['buildings']
        def labelled(clause):
            return db.execute("SELECT COUNT(*) FROM (SELECT w.map,w.building FROM labels l JOIN walls w ON w.id=l.wall_id WHERE "+clause+" GROUP BY w.map,w.building)").fetchone()[0]
        named=labelled("l.kind='building'")
        addressed=labelled("l.kind='address' AND l.status='inside'")
    signs=read(folder/'sign-conflicts.json')['totals']
    if expanded:
        from paris_expansion_report import data
        expansion,work=data(folder)
    else:
        photos=read(B/'photo-report.json')
        hd=read(B/'letters-audit.json')
        work=usage()
    out=folder/'report.md'
    lines=[]
    def write(t=''):
        lines.append(t)
    write('# Paris street survey')
    write()
    write(('[New coverage](growth/compare.html) · [Coverage map](compare.html#coverage) · ' if expanded else '')+'[Original cameras](compare.html) · [Storefront cameras](shops/compare.html) · [Search the city](finder.html) · [Database](ParisBuildings.sqlite)')
    write()
    write('## Coverage')
    write()
    write(f"The inventory contains {buildings:,} game building records and {c['edges']:,} eligible street-facing walls across all 20 arrondissements. It covers fitted and mapped frontages at least four metres wide. Monuments, courtyards and narrow edges can fall outside this scope. {updated:,} building records have at least one updated wall, including {observed:,} with photo-based geometry.")
    write()
    write('| Wall treatment | Count | Share |')
    write('|---|---:|---:|')
    for title,key in [('Photo-based geometry','compiled'),('Lower floors photographed','partial'),('Inferred geometry','inferred'),('Existing rendering retained','retained')]:
        if key not in c:continue
        write(f"| {title} | {c[key]:,} | {c[key]/c['edges']:.1%} |")
    write()
    write(f"Photo-based walls use fitted observations. {c['floor_count_adapted']:,} had their storey count reconciled to the building envelope. Inferred walls use nearby architectural patterns, map data and local building attributes. The separate material and storefront pass surveyed {c['additional_survey']:,} walls and can overlap these treatments.")
    if expanded:
        write()
        prev=expansion['previous']['photo']
        write(f"The previous release used photo-based layouts on {prev:,} walls ({prev/c['edges']:.1%}). The current survey added {c['compiled']-prev:,}, preserving the earlier layouts. Another {c['partial']:,} walls use visible lower floors with a total of {c['observed_lower_rows']:,} measured upper rows. Their higher floors and roofs are inferred. {expansion['retail_pass'].get('inferred',0):,} walls with inferred geometry also received a separate photo review for materials or shops.")
        write()
        measured=c['compiled']+c['partial']
        write(f"Counting both categories, {measured:,} walls ({measured/c['edges']:.1%}) have at least some geometry measured from their own photographs. These walls belong to {any_geometry:,} distinct building records ({any_geometry/buildings:.1%}). A building can have other sides without photographic coverage. Signs or material observations alone do not qualify.")
        if (folder/'coverage-plan.md').is_file():
            write()
            write('[How to increase coverage](coverage-plan.md) · [Missing walls and candidate cameras](missing-walls.csv)')
        write()
        write('## Coverage by arrondissement')
        write()
        write('| District | Eligible walls | Previous layouts | Current layouts | Current share | Lower floors | Inferred | Existing |')
        write('|---:|---:|---:|---:|---:|---:|---:|---:|')
        earlier=read(B/'baseline/coverage.json')['arrondissements']
        for n,r in read(folder/'coverage.json')['arrondissements'].items():
            write(f"| {n} | {r['edges']:,} | {earlier[n]['compiled']:,} | {r['compiled']:,} | {r['compiled']/r['edges']:.1%} | {r.get('partial',0):,} | {r['inferred']:,} | {r['retained']:,} |")
    write()
    write(f"{addressed:,} building records have an address point inside the footprint. {named:,} have a mapped building name. Multiple names and addresses may refer to a single parcel. Coordinates mark the wall midpoint.")
    write()
    write('## Storefronts')
    write()
    write(f"{c['sign_text_photo']+c['sign_text_detail']+c['sign_text_mapped']:,} labelled openings across {c['fronts_with_labels']:,} walls. The wall survey supplied {c['sign_text_photo']:,} labels and close-ups supplied {c['sign_text_detail']:,}. Another {c['sign_text_mapped']:,} came from geolocated businesses. Generic and partial readings are included. A sign is not proof of current tenancy.")
    write()
    write(f"{signs['ambiguous_signs']:,} transcriptions have potential neighboring matches. {c.get('suppressed_map_echoes',0):,} extra mapped labels were withheld to reduce duplication. Neighbor flags are a heuristic. Occlusion and camera or map offsets can place a visible sign on the wrong entrance.")
    write()
    write('## Capture and performance')
    write()
    write(f"All {len(checks)//2} camera pairs passed the game replay checks across {len(names)} targets. The largest pose differences were {max(q['deg'] for q in checks):.4f}° and {max(q['metres'] for q in checks):.4f} m between requested and logged game transforms. GPS alignment, transcription and visual accuracy are separate questions.")
    write()
    write('The original route preserves the initial camera positions. The second route samples one additional shop per district from eligible photo-based walls that already had a legible sign. It cannot establish the percentage of shops found. Both use the original procedural baseline for timing.')
    if expanded:
        write()
        write('The new coverage route compares the previous survey with the current one using the same player and different survey packages. It samples newly photographed walls and favors clear camera angles. These examples illustrate changes, and do not estimate how often the survey is accurate.')
    write()
    write('Uncapped stationary street views on the same signed build, with simulation paused. 120 frames per oblique view, 20 views per route. Background load can vary. These figures do not predict interactive driving performance.')
    write()
    write(frames[0]['settings'])
    write()
    write('| Route | Original FPS | Updated FPS | Change | Original p95 ms | Updated p95 ms |')
    write('|---|---:|---:|---:|---:|---:|')
    for label,f in zip(['Original cameras','Storefront cameras','New coverage vs previous survey'],frames):
        t=f['total']
        write(f"| {label} | {t['before']['fps']:.1f} | {t['after']['fps']:.1f} | {t['fps_pct']:+.1f}% | {t['before']['p95_ms']:.2f} | {t['after']['p95_ms']:.2f} |")
    write()
    write('## Processing')
    write()
    if expanded:
        m=expansion['collection']
        write(f"The original camera search covered {m['initial_candidates']:,} walls. {m['initial_screened']:,} passed projection and image screening. The expanded search has tried {m['candidate_walls']:,} unique walls, with {m['screened_walls']:,} passing at least one image screen, including lower-floor views. The 16 pilot walls are separate.")
        write()
        write(f"The HD cache holds {m['hd_bytes']/1e9:.1f} GB. The queues yielded {m['hd_ready']:,} shop close-ups, including alternate views. The previous 12 GB limit applied to shop images. An independent Luna pass flagged {m.get('review_hidden',0):,} obstructed or blurred crops and {m.get('review_split',0):,} with competing wall planes. These are counts of views. A different angle could still qualify the same wall.")
        if 'shop_images' in expansion:
            hd=expansion['shop_images']
            unprocessed=sum(q['skipped_at_deadline'] for q in hd['passes'].values())
            failures=sum(q['failures'] for q in hd['passes'].values())
            write()
            write(f"The HD close-ups span {hd['distinct_walls']:,} distinct walls. Multiple storefronts or camera angles can belong to one wall. The acquisition cutoff left {unprocessed:,} eligible close-ups unattempted in these queues. The transfer log records {failures:,} failed download{'s' if failures!=1 else ''}. Standard-resolution observations remain eligible when high-resolution detail is unavailable.")
        write()
        write(f"Camera replay reproduced {m['replayed']:,} new standard-resolution crops byte for byte. This verifies the projection against the source image. GPS, building outlines, interpretation and fitted detail can still differ from the real street.")
        write()
        write('[Camera and coverage counts](expansion.json) · [Codex usage by queue](codex-usage.json) · [New coverage timings](growth/frames.json)')
        write()
        if work['incomplete'] or any(q['queue_left'] for q in work['pools'].values()):
            write(f"At cutoff the logs contained {work['incomplete']:,} incomplete jobs and {sum(q['queue_left'] for q in work['pools'].values()):,} unsubmitted inputs across the queues. Only completed model results were eligible.")
    else:
        write(f"Of {photos['planned']:,} candidates, {photos['counts']['ready']:,} passed projection and image screening. The geometry pass also included the 16 pilot walls. The HD pass produced {hd['ready']:,} close-ups. {hd['coverage']['unattempted']:,} eligible close-ups remained unattempted, with {hd['errors']} recorded errors.")
    write()
    write(f"GPT-6 Luna through ChatGPT-authenticated Codex ran {work['jobs']:,} completed jobs, with a peak of {work['peak']} concurrent jobs. The logs show {work['tokens']['input_tokens']:,} input tokens, including {work['tokens']['cached_input_tokens']:,} cached tokens, and {work['tokens']['output_tokens']:,} output tokens. No metered OpenAI API requests for the citywide pass. No hand-edited façade or shop values.")
    write()
    write('[Source credits](package/ParisStreetSources.tsv) · [Validation](validation.json) · [Ambiguity report](sign-conflicts.json) · [Main timings](frames.json) · [Storefront timings](shops/frames.json)')
    out.write_text('\n'.join(lines)+'\n')
    (folder/'codex-usage.json').write_text(json.dumps(work,indent=2))
    print(out,work)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder',type=Path)
    report(p.parse_args().folder.resolve())
