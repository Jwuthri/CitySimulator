"""Pool equal frame counts, keeping the fast-day stress case separate."""
import json
import math
from pathlib import Path
import sys

out = Path(sys.argv[1])
data = {}
frames = 720
for name in ('Street', 'Garden', 'Block', 'District', 'City', 'FastDays'):
    data[name] = []
    for version in ('Before', 'After'):
        key = name + version
        sample = []
        for run in (1, 2):
            path = out / 'Measurements' / f'{run}-{key}.txt'
            times = list(map(float, path.read_text().split()))
            if len(times) != frames // 2 or not all(math.isfinite(x) and x > 0 for x in times):
                raise ValueError(path)
            sample.extend(times)
        total = sum(sample)
        p95 = sorted(sample)[math.ceil(.95 * frames) - 1]
        data[name].append([frames * 1000 / total, p95, total])
    print(name, ' → '.join(f'{fps:.1f} FPS ({tail:.2f} ms p95)' for fps, tail, _ in data[name]))
before, after = (5000 * frames / sum(v[i][2] for k, v in data.items() if k != 'FastDays')
                 for i in (0, 1))
print(f'Normal speed {before:.1f} → {after:.1f} FPS ({100*(after/before-1):+.2f}%)')
html = Path(__file__).with_name('plant-compare.html').read_text()
if len(sys.argv) > 2 and sys.argv[2] == 'Eastbank':
    html = (html.replace('Port Azure', 'Eastbank').replace('PORT AZURE', 'EASTBANK · 100,000 RESIDENTS')
            .replace('Both runs', 'All four runs').replace('btn.textContent=name', 'btn.textContent=label')
            .replace('const change=', 'const label=name==="Garden"?"Riverside":name; const change=')
            .replace("'<tr><th>'+name+", "'<tr><th>'+label+"))
(out / 'Compare.html').write_text(html.replace('RESULTS', json.dumps(data)).replace('FRAMES', str(frames)))
