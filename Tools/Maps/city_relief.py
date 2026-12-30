"""Prepare fixed Copernicus topography, JRC work land and PLATEAU roof surveys."""
from regions import regions,out,cache
from pathlib import Path
import requests,certifi
from concurrent.futures import ThreadPoolExecutor
from scipy import ndimage as nd
import numpy as np
import math,struct,json

def raster(url,bounds,shape):
    import rasterio
    from rasterio.enums import Resampling
    from rasterio.windows import from_bounds
    with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN='EMPTY_DIR',CURL_CA_BUNDLE=certifi.where(),GDAL_HTTP_TIMEOUT='45',GDAL_HTTP_MAX_RETRY='2',GDAL_HTTP_MULTIRANGE='SERIAL'):
        with rasterio.open(url) as d:
            return d.read(1,window=from_bounds(*bounds,transform=d.transform),out_shape=shape,
                          resampling=Resampling.bilinear,out_dtype='float32',masked=True).filled(0)[::-1]

def relief(i,seed=out):
    _,lat,lon,*_=regions[i]
    radius=4096/111319.49
    dx=radius/math.cos(math.radians(lat))
    bounds=lon-dx,lat-radius,lon+dx,lat+radius
    jobs=raster('https://jrc-ghsl.s3.amazonaws.com/ghs-built-s-nres/r2023a/4326/3asec/2025/GHS_BUILT_S_NRES_E2025_GLOBE_R2023A_4326_3ss_V1_0.tif',bounds,(128,128))
    jobs=nd.gaussian_filter(np.maximum(jobs,0),1.25)
    jobs=np.clip(jobs/max(1,np.percentile(jobs,96)),0,1)
    a=math.floor(lat)
    dem=np.zeros((256,256),np.float32)
    xs=np.floor(lon+(np.arange(256)+.5-128)*dx/128).astype(int)
    for b in np.unique(xs):
        cols=np.where(xs==b)[0]
        tile=(lon-dx+cols[0]*dx/128,lat-radius,lon-dx+(cols[-1]+1)*dx/128,lat+radius)
        ident=f'Copernicus_DSM_COG_10_N{a:02}_00_{"E" if b>=0 else "W"}{abs(b):03}_00_DEM'
        dem[:,cols]=raster('https://copernicus-dem-30m.s3.amazonaws.com/'+ident+'/'+ident+'.tif',tile,(256,len(cols)))
    # Remove rooftop and canopy peaks with a local lower envelope.
    ground=nd.gaussian_filter(nd.percentile_filter(dem,12,size=7),2.6)
    wet=np.fromfile(seed/f'{i}.city',dtype='u1',count=512**2,offset=36+2048**2).reshape(256,2,256,2).max((1,3))
    datum=np.median(ground[wet>0]) if wet.any() else np.percentile(ground,2)
    land=nd.distance_transform_edt(wet==0)*32
    border=np.minimum(np.arange(256)+.5,255.5-np.arange(256))*32
    # The project's water is a single plane. Taper coastlines and the outer seam.
    dz=np.maximum(ground-datum,0)
    dz=np.minimum(dz,np.minimum(land*.11,np.minimum(border[:,None],border[None,:])*.11))
    dz=nd.gaussian_filter(dz,1.15)*np.minimum(land/80,1)
    dz=np.minimum(dz,np.minimum(border[:,None],border[None,:])*.11)
    if not (jobs.max()>.1 and np.isfinite(dz).all() and dz.max()>0):raise ValueError(i)
    print(i,'datum',round(datum,2),'max',round(dz.max(),2),'job mean',round(jobs.mean(),2),flush=True)
    return b'RLF1'+(jobs*255).astype('u1').tobytes()+(dz*100).round().astype('<u2').tobytes()

def plateau(folder,current=None):
    from urllib.parse import urljoin
    import tempfile
    def fetch(url):
        import time
        for retry in range(3):
            try:
                r=requests.get(url,timeout=(8,35))
                r.raise_for_status()
                return r
            except requests.RequestException:
                if retry==2:raise
                time.sleep(2**retry)
    data=fetch('https://api.plateauview.mlit.go.jp/datacatalog/plateau-datasets').json()
    url=next(r['url'] for r in data['datasets'] if r['id']=='13101_bldg_lod2_no_texture')
    if current is not None and current.is_file():
        version=folder/'plateau-url'
        previous=version.read_text() if version.exists() else 'https://assets.cms.plateau.reearth.io/assets/72/e900e5-938c-4376-a9de-a124b270880c/13101_chiyoda-ku_pref_2025_citygml_1_op_bldg_3dtiles_13101_chiyoda-ku_lod2_no_texture/tileset.json'
        if previous==url:return current.read_bytes(),url
    def leaves(node):
        if not node.get('children'):yield node['content']['uri']
        for sub in node.get('children',[]):yield from leaves(sub)
    urls=list(leaves(fetch(url).json()['root']))
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        def download(item):
            j,uri=item
            raw=fetch(urljoin(url,uri)).content
            if raw[:4]!=b'b3dm':raise ValueError('PLATEAU format')
            (Path(tmp)/f'data{j}.b3dm').write_bytes(raw)
        with ThreadPoolExecutor(4) as pool:list(pool.map(download,enumerate(urls)))
        return tokyo(Path(tmp)),url

def tokyo(directory):
    import DracoPy
    from pyproj import Transformer
    togeo=Transformer.from_crs(4978,4979,always_xy=True)
    _,lat,lon,*_=regions[9]
    records=[]
    for path in sorted([*directory.rglob('*.b3dm'),*directory.rglob('*.glb')]):
        raw=path.read_bytes()
        modern=raw[:4]==b'glTF'
        off=0 if modern else 28+sum(struct.unpack_from('<4I',raw,12))
        n=struct.unpack_from('<I',raw,off+12)[0]
        gltf=json.loads(raw[off+20:off+20+n])
        if modern:
            u,v,w=gltf['nodes'][0]['translation'];center=[u,-w,v]
        else:center=gltf['extensions']['CESIUM_RTC']['center']
        for part in gltf['meshes'][0]['primitives']:
            ext=part['extensions']['KHR_draco_mesh_compression']
            v=gltf['bufferViews'][ext['bufferView']]
            start=off+28+n+v.get('byteOffset',0)
            mesh=DracoPy.decode(raw[start:start+v['byteLength']])
            batch=next(a['data'].flatten() for a in mesh.attributes if a['unique_id']==ext['attributes']['_FEATURE_ID_0' if modern else '_BATCHID'])
            # glTF Y-up to ECEF Z-up.
            x,z,h=togeo.transform(*(mesh.points[:,[0,2,1]]*[1,-1,1]+center).T)
            x=4088+np.radians(x-lon)*6378137*math.cos(math.radians(lat))
            z=4088+(np.arcsinh(np.tan(np.radians(z)))-np.arcsinh(np.tan(np.radians(lat))))*6378137*math.cos(math.radians(lat))
            points=np.stack([x,h,z],axis=1)
            for j in np.unique(batch):
                faces=mesh.faces[batch[mesh.faces[:,0]]==j]
                if not len(faces):continue
                vertices,indices=np.unique(faces,return_inverse=True)
                xyz=points[vertices]
                lo,hi=xyz.min(0),xyz.max(0)
                if (lo[[0,2]]<0).any() or (hi[[0,2]]>8176).any() or hi[1]-lo[1]<4:continue
                xyz[:,1]-=lo[1]
                pos,ix=np.unique((xyz*100).round().astype('<i4'),axis=0,return_inverse=True)
                if len(pos)>65000:continue
                tri=ix.ravel()[indices.ravel()].astype('<u2')
                records.append(struct.pack('<ii',len(pos),len(tri))+pos.tobytes()+tri.tobytes())
    print('Tokyo PLATEAU',len(records),sum(map(len,records)))
    if len(records)<5000:raise ValueError('Incomplete Chiyoda survey')
    return b'CHI1'+struct.pack('<I',len(records))+b''.join(records)
if __name__=='__main__':
    import sys
    if 'tokyo' in sys.argv:
        folder=cache/'CityLife'
        folder.mkdir(exist_ok=True,parents=True)
        (out/'Chiyoda.bin').write_bytes(plateau(folder)[0])
    else:
        def save(i):(out/f'Relief{i}.bin').write_bytes(relief(i))
        with ThreadPoolExecutor(3) as pool:list(pool.map(save,regions))
