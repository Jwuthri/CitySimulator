"""Index public catalogues. Only metadata is bundled, observations stay at the publisher."""
import argparse, concurrent.futures, gzip, json, subprocess, time, re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / "Build/inputs/ParisLayers"
OUT = ROOT / "Assets/StreamingAssets/Regions/ParisLayers.json"
HOSTS = """opendata.paris.fr data.iledefrance-mobilites.fr data.ratp.fr data.sncf.com
opendata.iledefrance.fr opendata.hauts-de-seine.fr data.seinesaintdenis.fr data.issy.com
data.grandparissud.fr opendata.reseaux-energies.fr data.education.gouv.fr data.economie.gouv.fr""".split()

def fetch(host):
    rows = []
    while True:
        url = f"https://{host}/api/explore/v2.1/catalog/datasets?limit=100&offset={len(rows)}&order_by=dataset_id"
        raw = subprocess.check_output(["curl", "-fsSL", "--compressed", "--max-time", "75", "--retry", "3", url])
        data = json.loads(gzip.decompress(raw) if raw.startswith(b'\x1f\x8b') else raw)
        rows.extend(data["results"])
        if len(rows) >= data["total_count"]:
            break
        if not data["results"]:
            raise ValueError(host)
        time.sleep(.4)
    (CACHE / (host+".catalog")).write_text(json.dumps(rows,ensure_ascii=False))
    print(host,len(rows))

def download():
    CACHE.mkdir(parents=True,exist_ok=True)
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        list(pool.map(fetch,HOSTS))

PICKS = {
    "belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel": ("Bélib’ · EV charging", "adresse_station statut_pdc last_updated id_pdc"),
    "fontaines-a-boire": ("Drinking fountains", "voie dispo modele debut_ind fin_ind motif_ind"),
    "que-faire-a-paris-": ("Events in Paris", "title date_start date_end address_name address_street price_type"),
    "espaces_verts": ("Parks and gardens", "nom_ev type_ev adresse"),
    "marches-decouverts": ("Street markets", "marche localisation"),
    "sanisettesparis": ("Public toilets", "adresse horaire acces_pmr"),
    "chantiers-perturbants": ("Roadworks", "adresse date_debut date_fin"),
    "les-arbres": ("Street trees", "libellefrancais adresse hauteur_m circonferenceencm stade_de_developpement"),
    "comptage-velo-compteurs": ("Bike counters", "nom_compteur"),
    "jardins-partages": ("Community gardens", "nom adresse"),
    "ilots-de-fraicheur-espaces-verts-frais": ("Cool spaces", "nom adresse"),
    "dechets-menagers-points-dapport-volontaire-stations-trilib": ("Trilib’ recycling", "adresse"),
}

def intersects(box):
    if not box:
        return True
    points = box["geometry"]["coordinates"][0]
    x,y = zip(*(pt[:2] for pt in points))
    return min(x)<3.6 and max(x)>1.4 and min(y)<49.3 and max(y)>48.1

def compile_index():
    seen, layers = set(), []
    for host in HOSTS:
        for d in json.loads((CACHE / (host+".catalog")).read_text()):
            key = d['dataset_id']
            if not re.fullmatch('[a-zA-Z0-9_-]+', key) or (host,key) in seen:
                raise ValueError((host,key))
            seen.add((host,key))
            m = d["metas"]["default"]
            terms = m.get("license") or ""
            alias,first = PICKS.get(key,("","")) if host==HOSTS[0] else ("","")
            row = dict(host=host,id=key,title=m["title"],publisher=m.get("publisher") or host,
                       license=terms,date=(m.get("data_processed") or m.get("modified") or "")[:10],
                       theme=" ".join(m.get("theme") or []))
            layers.append(row)
            if not (d['data_visible'] and d['has_records'] and intersects(m.get("bbox")) and
                    re.search(r'ODbL|^(Licence ouverte|Open License|Domaine public)',terms,re.I) and 'CGU' not in terms):
                continue
            fields = {f["name"]:f for f in d['fields'] if re.fullmatch('[a-zA-Z_][a-zA-Z0-9_]*', f["name"])}
            point = next((k for k,f in fields.items() if f['type']=='geo_point_2d'),None)
            if not point:
                continue
            keys = [k for k,f in fields.items() if f['type'] in ('int','double','date','datetime','text','boolean') and
                    not re.search('url|photo|image|mail|telephone|contact|prenom|_tel|siret|siren|^tel$|^description$|html|password',k)]
            priority = first.split()+"nom name title titre libelle denomination adresse address voie commune nom_commune type date".split()
            def rank(k):
                if k in priority:
                    return priority.index(k)
                if re.search('^nom_|^libelle_|^adresse|^date_|^statut|^etat',k):
                    return 90
                return 110 if re.search('^id|^code|^gid|^objectid',k) else 100
            keys = sorted(keys,key=rank)[:9]
            if keys:
                row.update(alias=alias,point=point,keys=keys,labels=[fields[k].get('label') or k for k in keys])
    def order(row):
        return (list(PICKS).index(row['id']) if row.get("alias") else 100 if "point" in row else 200,
                HOSTS.index(row['host']),row['title'].lower())
    layers.sort(key=order)
    return layers

def query(row):
    select = row['point']+" as location"+''.join(f", {k} as f{i}" for i,k in enumerate(row['keys']))
    geo = row['point']+", geom'POINT(2.32600 48.85900)'"
    return dict(select=select,where=f"within_distance({geo}, 10000m)",order_by=f"distance({geo})",limit=1)

def probe(group):
    import urllib.parse
    host,rows,retry = group
    path = CACHE / (host+".checks")
    results = json.loads(path.read_text()) if retry else {}
    for row in rows:
        key = row['id']
        if retry and isinstance(results.get(key),int):
            continue
        url = f"https://{host}/api/explore/v2.1/catalog/datasets/{key}/records?"+urllib.parse.urlencode(query(row))
        raw = subprocess.run(["curl","--max-time","25","-sSL","--compressed","-w","%{http_code}",url],capture_output=True).stdout
        if raw[-3:]==b'429':
            print(host, "rate limited, retry later")
            break
        raw = raw[:-3]
        try:
            item = json.loads(gzip.decompress(raw) if raw.startswith(b'\x1f\x8b') else raw)
            if 'results' in item:
                result = item['total_count']
            else:
                result = str(item.get('error_code') or item.get('message') or 'error')[:80]
        except (ValueError, OSError):
            result = "unavailable"
        results[key]=result
        if result in ('TooManyRequests','QuotaExceeded') or 'quota' in str(result).lower():
            break
        time.sleep(.33)
    path.write_text(json.dumps(results))
    print(host,len(results),'tested',sum(isinstance(i,int) and i>0 for i in results.values()),'with points')


def samples_for(host, recovered=None):
    """Replay the supplemental full-page checks only on their original inputs."""
    raw = (CACHE / (host+".checks")).read_bytes()
    checks = json.loads(raw)
    record = Path(__file__).with_name("ParisLayerProbes.json")
    if record.exists():
        import hashlib
        followup = json.loads(record.read_bytes())
        if (followup["host"] == host and hashlib.sha256(raw).hexdigest() == followup["original_sha256"]
                and hashlib.sha256((CACHE / (host+".catalog")).read_bytes()).hexdigest() == followup["catalogue_sha256"]):
            checks.update(followup["counts"])
            if recovered is not None:
                recovered.update(dict.fromkeys(followup["counts"],followup["checked"]))
    return checks


def publish(layers):
    # Requiring complete samples keeps an interrupted scan from replacing a
    # working index and lets us distinguish empty answers from HTTP failures.
    for host in HOSTS:
        checks = CACHE / (host+".checks")
        if not checks.exists() or checks.stat().st_mtime < (CACHE/(host+".catalog")).stat().st_mtime:
            raise ValueError(f"Run --cached --probe before publishing {host}")
        recovered = {}
        samples = samples_for(host, recovered)
        entries = [row for row in layers if row['host']==host]
        mapped = nearby = 0
        for row in entries:
            if 'point' not in row:
                continue
            if row['id'] not in samples:
                raise ValueError(f"Incomplete probe of {host}. Retry later with --cached --retry-errors")
            count=samples[row['id']]
            if not isinstance(count,int):
                for name in ('keys','labels','point'):
                    del row[name]
                continue
            mapped+=1
            row["nearby"]=count>0
            if row['id'] in recovered:
                row["rechecked"]=recovered[row['id']]
            nearby+=int(count>0)
        print(f"| {host} | {len(entries)} | {mapped} | {nearby} |")
    layers.sort(key=lambda row: 'point' not in row)
    print("Total",len(layers),sum('point' in r for r in layers),sum(r.get('nearby',False) for r in layers))
    if not any(r.get('nearby') for r in layers):
        raise ValueError("No nearby results, keeping previous catalogue")
    temp=CACHE/'ParisLayers.part'
    temp.write_text(json.dumps(dict(layers=layers),ensure_ascii=False,separators=(',',':'))+"\n")
    temp.replace(OUT)


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cached",action="store_true",help="Reuse downloaded catalogues and checks")
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument("--probe",action="store_true",help="Run one spatial query per map candidate")
    mode.add_argument("--retry-errors",action="store_true",help="Retry only missing or failed samples")
    args=parser.parse_args()
    if not args.cached and not args.probe:
        parser.error("Choose --probe to refresh or --cached to use the saved index inputs")
    if not args.cached:
        download()
    layers=compile_index()
    maps=[r for r in layers if "point" in r]
    print(len(layers),"indexed",len(maps),"map candidates")
    if args.probe or args.retry_errors:
        with concurrent.futures.ThreadPoolExecutor(6) as pool:
            list(pool.map(probe, [(h,[r for r in maps if r["host"]==h],args.retry_errors) for h in HOSTS]))
    publish(layers)
