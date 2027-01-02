"""Static overview of all paired captures, with links back to full controls."""
from html import escape

def overview(root,walls,poses,stats):
    scores={r['key']:r for r in stats['edges']['2']['views']}
    photos={p['key']:p['photo'] for p in poses}
    views={'front':'Façades','street':'Street','held':'Other camera','night':'Night'}
    for selected in views:
        def filename(v):
            return 'all.html' if v=='front' else 'all-'+v+'.html'
        html=['''<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Rue des Beaux-Arts · 16 façades</title>
<style>
body{margin:0 auto;padding:0 2.6vw 4vw;max-width:2300px;min-width:720px;background:#f5f3eb;color:#17332e;font:15px/1.5 system-ui}
header,nav,h2,.cols{display:flex;align-items:center;gap:10px}header,h2{justify-content:space-between}
small,aside{font:14px system-ui;color:#556b64}
h1,h2{font:normal 36px Georgia,serif;margin:25px 0 15px}
h2{font-size:25px}a{color:inherit;text-decoration:none}a:hover{text-decoration:underline}
nav a{border:1px solid #bccdc6;border-radius:7px;padding:7px 13px;background:white}
.cols{position:sticky;top:0;padding:12px 0 0;background:#f5f3eb;z-index:2}
.cols b,nav a.on{color:white;background:#26403b}
.cols b{flex:1;padding:9px 14px;border-radius:8px 8px 0 0}
.cols b:last-child,nav a.on{background:#006555}
section{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;border-bottom:1px solid #c5d0cc;padding-bottom:22px}
img{display:block;width:100%;height:auto;border-radius:4px}
</style><header><h1>Rue des Beaux-Arts</h1><nav>''']
        for key,title in views.items():
            html.append(f'<a class="{"on" if selected==key else ""}" href="{filename(key)}">{title}</a>')
        html.append('</nav></header><aside>Paris 06 &nbsp; / &nbsp; Panoramax · immergis · 05 May 2025 · Etalab 2.0 &nbsp; / &nbsp; Map © OpenStreetMap contributors via OpenFreeMap</aside>')
        html.append('<p>Open any row to zoom all three panels together. Scores compare upper-wall edges in the other camera within two pixels. Higher is better. The night view uses a daylight reference.</p>')
        html.append('<div class="cols"><b>Real photograph</b><b>Improved hybrid</b><b>New geometry</b></div>')
        for w in walls:
            k=w['key'];key=k+'-'+selected
            link='compare.html?view='+key
            e=scores[k+'-held']
            title=escape(w['wall']['address'].replace(' 75006 Paris',''))
            n=sum(w['changes'].values())
            label=f'{n} changes' if n else 'Existing façade retained'
            html.append(f'<h2><a href="{link}">{title} ↗</a><small>{label} &nbsp; · &nbsp; Edge F1 &nbsp; {e["refined"]:.3f} → {e["fitted"]:.3f}</small></h2><section>')
            for src,alt in [(photos[key],'Photograph'),('refined/game-'+key+'.png','Improved hybrid'),('fitted/game-'+key+'.png','New geometry')]:
                assert (root/src).is_file()
                html.append(f'<a href="{link}"><img width="1440" height="960" loading="lazy" alt="{alt} · {title}" src="{escape(src)}"></a>')
            html.append('</section>')
        (root/filename(selected)).write_text('\n'.join(html)+'</html>')
