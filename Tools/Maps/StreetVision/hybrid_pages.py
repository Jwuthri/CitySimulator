"""Bake BC1 mip chains for a near-wall pool, distant atlas and sign sheets."""
import numpy as np, cv2, io
from PIL import Image
from hybrid_replay import T,J,H,read,save
from hybrid_align import N,u,v,blur,gray
from hybrid_materials import materials
from hybrid_signs import signs

def write(index,im):
    size=N
    data=bytearray()
    mip=np.uint8(np.clip(im,0,255))[::-1,:,::-1].copy()
    while size:
        f=io.BytesIO()
        Image.fromarray(mip).save(f,'DDS',pixel_format='DXT1')
        block=f.getvalue()[128:]
        assert len(block)==max(1,size//4)**2*8
        data.extend(block)
        size//=2
        if size:mip=cv2.resize(mip,(size,size),interpolation=cv2.INTER_AREA)
    (T/f'{index}.bc1').write_bytes(data)

def derive(s):
    photo=cv2.imread(str(T/(s['key']+'-photo.png'))).astype('f')
    missing=cv2.imread(str(T/(s['key']+'-mask.png')),0)>0
    w=s['wall']
    y=v*w['eave']
    # Foreground-free plaster and panes are taken from upper portions of
    # this wall. Do not send an unsupported foreground back into the glass.
    clean=photo.copy()
    replacement=blur(cv2.remap(photo,(u*N).astype('f'),((.24+.35*v)*N).astype('f'),cv2.INTER_LINEAR),8)
    clean[missing]=replacement[missing]
    _,stone,glass=materials(s,clean,(u,v))
    # Preserve local stone colour and small contrast changes without a
    # second set of baked openings. The base trial is intentionally muted.
    lum=gray(clean)
    bare=(lum>134)&(lum<247)&(clean.max(2)-clean.min(2)<55)&~missing
    bare&=cv2.morphologyEx(lum,cv2.MORPH_GRADIENT,np.ones((9,9),'uint8'))<36
    weight=bare.astype('f')
    avg=blur(weight,15)
    for c in range(3):
        channel=clean[:,:,c]
        local=blur(channel*weight,15)/np.maximum(.001,avg)
        chroma=local-blur(local,34)
        stone[:,:,c]+=np.clip(chroma,-19,17)*np.clip(avg*3,0,1)
    # Use the calibrated opposite elevation for the street reflection.
    # Leave a little colour from the display where it is actually supported.
    below=y<w['ground']
    clean_display=below&~missing&(y>1.05)&(lum<140)
    weight=blur(clean_display.astype('f'),9)[:,:,None]
    colour=blur(clean,6)
    glass=glass*(1-.28*weight)+.28*colour*weight
    glass[below]=glass[below]*1.18-4
    # Subtle darkening of the shop window at the base, and recessed
    # panel edge reflections. No camera-height foreground silhouettes.
    for op in w['openings']:
        if op['kind']!='display':continue
        a,b=op['left'],op['right']
        cell=w['width']*(b-a)
        pane=((u-a)/(b-a)*max(1,round(cell/1.65)))%1
        amount=np.clip((y-.25)*.4,0,1)
        factor=.75+.35*amount+.22*np.exp(-((pane-.16)/.075)**2)
        region=(u>a)&(u<b)&below
        glass[region]*=factor[region,None]
    return stone,glass

def vector(p):
    return dict(x=p[0],y=p[1])

def main():
    low=np.zeros((2,N,N,3),'uint8')
    boards=np.full((2,N,N,3),65,'uint8')
    tiles=[]
    details=[]
    for i,s in enumerate(read(H/'sites.json')):
        k=s['key']
        for j,layer in enumerate(derive(s)):
            write(4+2*i+j,layer)
            tile=cv2.resize(layer,(248,248),interpolation=cv2.INTER_AREA)
            y,x=768-256*(i//4),256*(i%4)
            low[j,y:y+256,x:x+256]=np.pad(np.uint8(np.clip(tile,0,255)),((4,4),(4,4),(0,0)),mode='edge')
        t=dict(key=s['wall']['key'],a=vector(s['left']),b=vector(s['right']),signs=[],paints=[])
        for m,(board,info) in enumerate(signs(s)):
            if board is None:
                t['signs'].append(-1)
                t['paints'].append(0)
                continue
            slot=i*4+m
            assert m<4
            y=960-64*((slot//2)%16)
            x=512*(slot%2)
            boards[slot//32,y:y+64,x:x+512]=np.pad(board,((5,5),(10,10),(0,0)),mode='edge')
            t['signs'].append(slot)
            t['paints'].append(info['paint'])
            details.append(dict(key=k,opening=m,slot=slot,**info))
        tiles.append(t)
        print(k,t['signs'],flush=True)
    for j,layer in enumerate([*low,*boards]):write(j,layer)
    save(T/'tiles.json',tiles)
    save(J/'boards.json',details)

if __name__=='__main__':main()
