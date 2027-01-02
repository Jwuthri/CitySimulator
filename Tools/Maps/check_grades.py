"""Check the shipped grids, optionally checking player runs and producing a local comparison gallery."""
import argparse
import gzip
import json
from pathlib import Path
import re
import struct

import numpy as np
from regions import regions, out

views = {'street':'Uphill', 'downhill':'Downhill', 'hill':'Block', 'skyline':'District'}
modes = {'flat':'Flat reference', 'regular':'Regular game', 'live':'Live'}
# Two independent landmarks per city to detect transposed and north-south flipped output.
profiles = {
    5: ((48.8865,2.343), (48.85835,2.29449), 70),
    6: ((37.793,-122.416), (37.795,-122.394), 75),
    7: ((40.775,-73.974), (40.766,-73.954), 8),
    8: ((51.52,-.12), (51.504,-.119), 5),
    9: ((35.68,139.736), (35.68,139.78), 5),
    10: ((41.4145,2.1526), (41.385,2.185), 125),
    11: ((25.185,55.294), (25.209,55.247), 0),
}

def stair_count(city):
    with gzip.open(out/f'Access{city}.bin') as f:
        assert f.read(4)==b'ACT1'
        total=0
        for _ in range(int.from_bytes(f.read(4),'little')):
            kind,_,_,_,_,_,flags,size=struct.unpack('<BffffiiH',f.read(27))
            total+=int(kind==43 and flags&1)
            f.read(size)
            f.read(2*int.from_bytes(f.read(2),'little'))
        return total

def grid(city):
    h=np.fromfile(out/f'Grades{city}.bin','<u2').reshape(1024,1024)*.01
    assert 6<h.max()<640 and h.min()==0
    assert max(np.abs(np.diff(h,axis=a)).max() for a in (0,1))<3.12
    name,lat,lon,*_=regions[city]
    def at(y,x):
        return h[round(511.5+(y-lat)*111319.49/8),round(511.5+(x-lon)*111319.49*np.cos(np.radians(lat))/8)]
    a,b,minimum=profiles[city]
    diff=at(*a)-at(*b)
    print(f'{name:16} peak {h.max():6.2f} m   profile {diff:6.2f} m   OSM stair segments {stair_count(city)}')
    assert diff>=minimum,name

def audit(root):
    records={}
    for city in profiles:
        records[city]=row={'name':regions[city][0]}
        for mode in modes:
            folder=root/mode/str(city)
            log=(folder/'flight.log').read_text()
            assert 'Hill QA complete' in log and not re.search(r'Exception:|Shader error|Hill QA ground projection failed',log),folder
            m=re.search(r'Hill QA id=(\d+) live=(\w+) focus=(.*?) datum=([.\d]+).*groundError=([.\d]+) samples=(\d*)',log)
            assert m and int(m[1])==city and (m[2]=='True')==(mode=='live'),folder
            assert float(m[5])<.3 and (m[6]=='2097152' if mode!='flat' else float(m[4])==0),folder
            assert row.setdefault('focus',m[3])==m[3],folder
            if mode!='flat':
                assert row.setdefault('datum',m[4])==m[4],folder
                row['error']=max(row.get('error',0),float(m[5]))
                row['slope']=re.search(r'Hill street grade=([.\d-]+)%',log)[1]
            for view in views:
                shot=folder/f'live-{view}.png'
                assert shot.stat().st_size>30000,shot
        print(row)
    (root/'report.json').write_text(json.dumps(records,indent=2))
    template="""<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1">
<title>Seven city terrain review</title>
<style>body{background:#151b22;color:#eee;font:16px system-ui;margin:3vw}button{font:inherit;background:#293343;color:inherit;border:0;padding:10px 16px;margin-right:4px;cursor:pointer}button.active{background:#176d62}nav{position:sticky;top:0;background:#151b22;padding:12px 0;z-index:1}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:12px}img{width:100%;margin-top:8px}h2{margin-bottom:.3em}p{color:#b4c5d8;margin-top:0}</style>
<h1>Seven city terrain review</h1>
<p>Same street and heading across modes. The walking camera follows the local grade. Traffic, lighting and streaming detail can differ. Select a view, then click a capture for full resolution.</p>
<nav></nav><div id=shots></div>
<script>
const records=RECORDS,views=VIEWS,modes=MODES;
function render(view){
 document.querySelector('nav').innerHTML=Object.entries(views).map(([id,title])=>'<button data-id="'+id+'" class="'+(id===view?'active':'')+'">'+title+'</button>').join('');
 const container=document.querySelector('#shots');
 container.innerHTML='';
 for(const [id,r] of Object.entries(records)){
  let section=document.createElement('section');
  section.innerHTML='<h2>'+r.name+'</h2><p>Local elevation '+r.datum+' m · Grade over 16 m '+r.slope+'% · Center pick error up to '+r.error+' m</p><main></main>';
  for(const [mode,title] of Object.entries(modes)){
   let path=mode+'/'+id+'/live-'+view+'.png';
   section.querySelector('main').insertAdjacentHTML('beforeend','<div>'+title+'<a href="'+path+'"><img loading="lazy" width="1440" style="aspect-ratio:1.6" alt="'+title+' '+r.name+'" src="'+path+'"></a></div>');
  }
  container.append(section);
 }
}
document.querySelector('nav').onclick=e=>{if(e.target.dataset.id)render(e.target.dataset.id)};
render('downhill');
</script>"""
    (root/'index.html').write_text(template.replace('RECORDS',json.dumps(records)).replace('VIEWS',json.dumps(views)).replace('MODES',json.dumps(modes)))

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--captures',type=Path)
    args=parser.parse_args()
    for city in profiles:
        grid(city)
    if args.captures:
        audit(args.captures)
