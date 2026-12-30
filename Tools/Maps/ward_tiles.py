"""Download only Tokyo tiles overlapping Live's core map."""
from pathlib import Path
from urllib.parse import urljoin
from concurrent.futures import ThreadPoolExecutor
import json,requests,math,time
from regions import regions,cache

def get(url):
    for j in range(3):
        try:
            r=requests.get(url,timeout=(8,35))
            r.raise_for_status()
            return r.content
        except requests.RequestException:
            if j==2:raise
            time.sleep(2**j)
def catalog():
    return json.loads(get('https://api.plateauview.mlit.go.jp/datacatalog/plateau-datasets'))['datasets']
def tilesets(data):
    return {x['id'][:5]:x['url'] for x in data if x['id'][:5] in ['13102','13103','13104','13105','13106','13107','13108','13113'] and x['id'].endswith('_bldg_lod2_no_texture')}
def download(folder,urls):
    _,lat,lon,*_=regions[9]
    a,b=math.radians(lat),math.radians(lon)
    dz=4150/6378137;dx=dz/math.cos(a)
    def leaves(node):
        w,s,e,n,*_=node['boundingVolume'].get('region',[-4,-4,4,4])
        if w>b+dx or s>a+dz or e<b-dx or n<a-dz:return
        if not node.get('children') and 'content' in node:yield node
        for child in node.get('children',[]):yield from leaves(child)
    tasks=[]
    for name,url in sorted(urls.items()):
        root=json.loads(get(url))['root']
        path=folder/name
        path.mkdir(parents=True,exist_ok=True)
        (path/'root.json').write_text(json.dumps(root))
        subset=list(leaves(root))
        print(name,len(subset),flush=True)
        for j,t in enumerate(subset):
            uri=t['content']['uri']
            tasks.append((urljoin(url,uri),path/(str(j)+Path(uri).suffix)))
    def fetch(pair):
        source,p=pair
        if not p.exists():
            raw=get(source)
            if raw[:4] not in (b'b3dm',b'glTF'):raise ValueError('Unknown PLATEAU format')
            p.write_bytes(raw)
    with ThreadPoolExecutor(5) as pool:list(pool.map(fetch,tasks))
if __name__=='__main__':
    download(cache/'PublicLife'/'wards',tilesets(catalog()))

def build(folder,current):
    import tempfile,city_relief
    urls=tilesets(catalog())
    if len(urls)!=8:raise ValueError("Incomplete Tokyo catalog")
    version=folder/'wards.json'
    if not version.exists():version=current.parent/'wards.json'
    if current.exists() and version.exists() and json.loads(version.read_text())==urls:
        return current.read_bytes(),urls
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        download(Path(tmp),urls)
        return city_relief.tokyo(Path(tmp)),urls
