"""Pool equal frame counts, keeping the fast-day stress case separate."""
import json
import math
from pathlib import Path
import sys

out = Path(sys.argv[1])
data = {}
run_fps = {}
frames = 720
scenario = sys.argv[2] if len(sys.argv) > 2 else 'PortAzure'
views = ('Street', 'Garden', 'Block', 'District', 'City', 'FastDays')
if scenario in ('Surfaces', 'CitySurfaces'):
    views = ('Avenue', 'Facade') + views
if scenario == 'CitySurfaces':
    views = ('Lobby', 'East', 'West') + views
for name in views:
    data[name] = []
    for version in ('Before', 'After'):
        key = name + version
        sample = []
        run_fps[key] = []
        for run in (1, 2):
            path = out / 'Measurements' / f'{run}-{key}.txt'
            times = list(map(float, path.read_text().split()))
            if len(times) != frames // 2 or not all(math.isfinite(x) and x > 0 for x in times):
                raise ValueError(path)
            run_fps[key].append(len(times)*1000/sum(times))
            sample.extend(times)
        total = sum(sample)
        p95 = sorted(sample)[math.ceil(.95 * frames) - 1]
        data[name].append([frames * 1000 / total, p95, total])
    print(name, ' → '.join(f'{fps:.1f} FPS ({tail:.2f} ms p95)' for fps, tail, _ in data[name]))
before, after = ((len(views)-1) * 1000 * frames / sum(v[i][2] for k, v in data.items() if k != 'FastDays')
                 for i in (0, 1))
print(f'Normal speed {before:.1f} → {after:.1f} FPS ({100*(after/before-1):+.2f}%)')
html = Path(__file__).with_name('plant-compare.html').read_text()
if scenario in ('Eastbank', 'Surfaces', 'CitySurfaces'):
    html = (html.replace('Port Azure', 'Eastbank').replace('PORT AZURE', 'EASTBANK · 100,000 RESIDENTS')
            .replace('Both runs', 'All four runs').replace('btn.textContent=name', 'btn.textContent=label')
            .replace('const change=', 'const label=name==="Garden"?"Riverside":name; const change=')
            .replace("'<tr><th>'+name+", "'<tr><th>'+label+"))
if scenario in ('Surfaces', 'CitySurfaces'):
    assets = ('asphalt_02', 'asphalt_04', 'concrete_pavement_02', 'red_brick_03', 'concrete_wall_004')
    links = ', '.join(f'<a href="https://polyhaven.com/a/{a}">{a.replace("_"," ").title()}</a>' for a in assets)
    rollout = scenario == 'CitySurfaces'
    description = ('The pilot covers the riverside park neighborhood. The update extends the same materials, '
                   'windows and entrances across Eastbank. Lobby, East and West are outside the pilot.'
                   if rollout else 'Compare standard and textured materials across Eastbank.')
    html = (html.replace('Vegetation study', 'Surface study').replace('Citywide vegetation', 'Eastbank streets')
            .replace('planting', 'surfaces').replace('first five', 'first ten' if rollout else 'first seven')
            .replace('Trees, hedges, grass and bushes change across the city.', description)
            .replace('children[1].click()', 'children[0].click()'))
    if rollout:
        html = html.replace('Original', 'Pilot').replace('Textured', 'Citywide')
        summary = []
        for label, group in [('Outside the pilot', views[:3]), ('All six street views', views[:6])]:
            rates = [len(group)*1000*frames/sum(data[v][i][2] for v in group) for i in (0,1)]
            print(f'{label} {rates[0]:.1f} → {rates[1]:.1f} FPS')
            summary.append(f'{label} · {rates[0]:.1f} → {rates[1]:.1f} FPS')
        runs = ''.join('<tr><th>' + v + '</th>' +
                       ''.join(f'<td>{fps:.1f}</td>' for side in ('Before', 'After')
                               for fps in run_fps[v + side]) + '</tr>' for v in views)
        details = ('<p>' + '<br>'.join(summary) + '</p><details><summary>Individual runs in FPS</summary>'
                   '<table><thead><tr><th>View</th><th>Pilot 1</th><th>Pilot 2</th>'
                   '<th>Citywide 1</th><th>Citywide 2</th></tr></thead><tbody>' + runs + '</tbody></table>'
                   '<p>System load can vary between runs. Normal gameplay caps the frame rate at 90 FPS.</p></details>')
        html = html.replace('<p id=total>', details + '<p id=total>')
    html = (html[:html.index('<h2>Geometry')] +
            '<h2>Eastbank materials</h2><p>Detailed blocks share one material. Distant blocks use simpler '
            'shading. Both versions use the same vegetation and graphics settings.</p>'
            '<p>1K CC0 textures from Poly Haven · ' + links + '</p>' + html[html.index('</main>'):])
(out / 'Compare.html').write_text(html.replace('RESULTS', json.dumps(data)).replace('FRAMES', str(frames)))
