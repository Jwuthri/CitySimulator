"""Build 8 m ground samples in the same east/north frame as the city extracts."""
from regions import regions, cache, out
from concurrent.futures import ThreadPoolExecutor
import argparse
import subprocess
import math
import numpy as np
import rasterio
import requests
from PIL import Image
from scipy import ndimage as nd
from rasterio.warp import reproject, Resampling

folder=cache/'grades'
folder.mkdir(parents=True,exist_ok=True)
N=1024
def fetch(name,url):
    f=folder/name
    if not f.exists():
        r=requests.get(url,timeout=90)
        r.raise_for_status()
        if r.content[:1] in (b'<',b'{'):raise ValueError(r.content[:700])
        part=f.with_suffix(f.suffix+".part")
        part.write_bytes(r.content)
        part.replace(f)
    return f

def grid(i):
    _,lat,lon,*_=regions[i]
    d=(np.arange(N)+.5-N/2)*8/111319.49
    return lon+d/math.cos(math.radians(lat)),lat+d

def read(i):
    lon,lat=grid(i)
    if i in (6,7,10):
        dx,dy=(lon[1]-lon[0])/2,(lat[1]-lat[0])/2
        w,e,s,n=lon[0]-dx,lon[-1]+dx,lat[0]-dy,lat[-1]+dy
        if i==10:
            url=f'https://servicios.idee.es/wcs-inspire/mdt?service=WCS&request=GetCoverage&version=2.0.1&coverageId=Elevacion4258_5&subset=Long({w},{e})&subset=Lat({s},{n})&format=image/tiff'
        else:
            url=f'https://elevation.nationalmap.gov/arcgis/rest/services/3DEPElevation/ImageServer/exportImage?bbox={w},{s},{e},{n}&bboxSR=4326&imageSR=4326&size={N},{N}&adjustAspectRatio=false&format=tiff&pixelType=F32&f=image'
        with rasterio.open(fetch(f'{i}.tif',url)) as r:
            print(i,r.shape,r.bounds,flush=True)
            return r.read(1,out_shape=(N,N),masked=True,out_dtype='float32',resampling=rasterio.enums.Resampling.average).filled(np.nan)[::-1]
    japan=i==9
    z=15 if japan else 14
    x=(lon/360+.5)*2**z
    y=(.5-np.arcsinh(np.tan(np.radians(lat)))/(2*math.pi))*2**z
    x0,x1=int(x.min()),int(x.max())
    y0,y1=int(y.min()),int(y.max())
    a=np.full(((y1-y0+1)*256,(x1-x0+1)*256),np.nan)
    def load(tile):
        xx,yy=tile
        root='https://cyberjapandata.gsi.go.jp/xyz/dem5a_png' if japan else 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium'
        png=fetch(f'{i}-{xx}-{yy}.png',f'{root}/{z}/{xx}/{yy}.png')
        rgb=np.asarray(Image.open(png).convert('RGB'),dtype=float)
        h=rgb@np.array([65536,256,1])
        if japan:
            h[h==8388608]=np.nan
            h[h>8388608]-=16777216
            h/=100
        else:h=h/256-32768
        u,v=(xx-x0)*256,(yy-y0)*256
        a[v:v+256,u:u+256]=h
    list(ThreadPoolExecutor(4).map(load,[(u,v) for u in range(x0,x1+1) for v in range(y0,y1+1)]))
    return nd.map_coordinates(a,np.meshgrid((y-y0)*256-.5,(x-x0)*256-.5,indexing='ij'),order=1,mode='nearest')

def paris(a):
    name='RGEALTI_2-0_1M_TIF_LAMB93-IGN69_D075_2020-07-30'
    files=lambda:sorted(folder.glob(name+'/**/*_MNT_*.tif'))
    if not files():
        archive=fetch('paris.7z',f'https://data.geopf.fr/telechargement/download/RGEALTI/{name}/{name}.7z')
        subprocess.run(['tar','xf',archive,'-C',folder],check=True)
    lon,lat=grid(5)
    dst=rasterio.transform.from_origin(lon[0]-(lon[1]-lon[0])/2,lat[-1]+(lat[1]-lat[0])/2,lon[1]-lon[0],lat[1]-lat[0])
    m=np.full_like(a,np.nan)
    for tile in files():
        with rasterio.open(tile) as r:
            reproject(rasterio.band(r,1),m,dst_transform=dst,dst_crs='EPSG:4326',src_nodata=-99999,
                      init_dest_nodata=False,resampling=Resampling.average)
    m=m[::-1]
    valid=(m>10)&(m<180)
    print('IGN coverage',valid.mean(),flush=True)
    if valid.mean()<.7:raise ValueError('Incomplete Paris survey')
    return np.where(valid,m,a)

def prepare(i,a):
    if i==5:a=paris(a)
    if a.shape!=(N,N) or np.isfinite(a).mean()<.85:
        raise ValueError(f'Incomplete elevation coverage for region {i}')
    if not np.isfinite(a).all():
        a=a[tuple(nd.distance_transform_edt(~np.isfinite(a),return_distances=False,return_indices=True))]
    # Terrarium data can include canopy, buildings and bathymetry.
    if i in (8,11):a=nd.percentile_filter(a,30,size=7)
    water=np.fromfile(out/f'{i}.city',dtype='u1',count=512**2,offset=36+2048**2).reshape(512,512)
    wet=np.repeat(np.repeat(water>0,2,0),2,1)
    # Use only major connected waterways for the common sea/river plane.
    # An isolated hilltop ornamental pond must never create a sinkhole.
    labels,_=nd.label(wet,np.ones((3,3)))
    border=np.unique(np.concatenate((labels[0],labels[-1],labels[:,0],labels[:,-1])))
    shore=wet&np.isin(labels,border)&(np.bincount(labels.ravel())[labels]>700)
    datum=np.median(a[shore]) if i==5 else 0
    # Each disconnected waterbody gets one level. Follow the surveyed
    # water or low bank, keeping a smooth transition to adjoining streets.
    levels=np.zeros(labels.max()+1)
    closed=np.unique(labels[wet&~shore])
    if len(closed):
        levels[closed]=nd.median(a,labels,closed)-datum
    levels=np.maximum(0,levels)
    d,nearest=nd.distance_transform_edt(~wet,return_indices=True)
    d*=8
    waterline=levels[labels[tuple(nearest)]]
    h=np.maximum(a-datum,0)
    blend=np.clip(1-d/72,0,1)
    h+=blend**2*(waterline-h)
    h=nd.gaussian_filter(h,2.4)
    # Bound sharp local changes from quay walls and DEM voids while preserving long grades.
    for _ in range(24):
        h=np.minimum(h,nd.minimum_filter(h,size=3)+3.1)
    h=nd.gaussian_filter(h,1.6)
    h+=(waterline-h)*np.clip(1-d/32,0,1)**2
    # Avoid introducing cliffs where the source tile and water mask disagree.
    for _ in range(4):
        h=nd.gaussian_filter(h,.72)
        h[wet]=waterline[wet]
    for _ in range(16):
        h=np.minimum(h,nd.minimum_filter(h,size=3)+3)
    for _ in range(3):
        h=nd.gaussian_filter(h,.85)
        h[shore]=0
        h=np.minimum(h,nd.minimum_filter(h,size=3)+3)
    for _ in range(150):
        if max(np.abs(np.diff(h,axis=j)).max() for j in (0,1))<=3.01:break
        h=np.minimum(h,nd.minimum_filter(h,size=3)+3)
    if max(np.abs(np.diff(h,axis=j)).max() for j in (0,1))>3.11:raise ValueError('Elevation discontinuity')
    if not np.isfinite(h).all() or not 6<h.max()<640:raise ValueError(i)
    print(i,'datum, max, 99th percentile slope',datum,h.max(),np.percentile(np.hypot(*np.gradient(h))/8,99),flush=True)
    return (h*100).round().astype('<u2').tobytes()


def export(i,check):
    payload=prepare(i,read(i))
    path=out/f'Grades{i}.bin'
    if check:
        if path.read_bytes()!=payload:
            raise ValueError(f'Packaged grid differs for region {i}')
        return
    temp=path.with_suffix('.part')
    temp.write_bytes(payload)
    temp.replace(path)


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cities',nargs='+',type=int,choices=range(5,12))
    parser.add_argument('--check',action='store_true',help='Compare with existing files without overwriting them')
    args=parser.parse_args()
    with ThreadPoolExecutor(3) as pool:
        list(pool.map(lambda i:export(i,args.check),dict.fromkeys(args.cities)))
