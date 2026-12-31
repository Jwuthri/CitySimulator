"""Register Earth survey imagery to straight elevations and to shop display glass.

The four-corner ties below are measured in the orthographic survey at 10 px/m.
Their order is lower left, lower right, upper left, upper right in local street
order. Ground fixtures retain independent geometry and separate materials.
"""
import numpy as np
from union_detail import world,Geometry,shade

# street, street limits, distance to wall, base, roof, four image ties,
# normalized window centers and widths, window sill/head heights in metres
def grid(n,start,end,width):
    return [(u,width) for u in np.linspace(start,end,n)]

def rows(n,start,end,height):
    return [(z-height/2,z+height/2) for z in np.linspace(start,end,n)]

ORIGINS=dict(N=(-65,46),S=(-62,50),E=(-44,50),W=(-43,55))
PANELS=[
 ('N',-61.8,-13.6,62.20,6.10,30.4,
  (19,403,508,392,17,158,501,148),
  [(i,.066) for i in (.034,.146,.272,.379,.486,.593,.701,.807,.912)],
  rows(4,8.95,24.93,3.2)),
 ('N',-13.55,8.90,62.27,8.25,44.2,
  (514,377,740,372,508,25,730,18),
  grid(7,.076,.925,.108),rows(8,10.03,36.45,2.56)+[(39.2,41.13)]),
 ('N',9.02,20.38,62.22,4.7,18.65,
  (739,409,854,405,736,286,851,281),grid(3,.21,.80,.164),[(6.3,9.8),(11,14.5)]),
 ('N',20.45,26.94,62.22,4.7,18.8,
  (856,409,919,406,853,278,917,274),[],[]),
 ('W',-41.4,-26.4,83.25,6.2,53,
  (13,468,159,468,31,8,177,10),grid(3,.211,.765,.104),rows(7,15.5,39.15,2.02)+[(9.72,12.1),(43.6,47.2)]),
 ('W',-26.4,-15.7,99.35,6.2,52.8,
  (162,445,263,445,186,11,279,11),[],[]),
 ('W',-15.7,.1,83.1,6.2,53,
  (265,462,425,467,292,11,439,14),grid(3,.278,.782,.10),rows(7,15.57,39.56,2.08)+[(9.5,11.7),(43.65,47.4)]),
 ('W',.1,10.2,99.8,6.2,52.8,
  (429,446,520,450,450,15,538,17),[],[]),
 ('W',10.2,42.8,82.9,6.2,53,
  (526,471,843,476,543,19,854,21),
  grid(3,.12,.364,.047)+grid(4,.586,.893,.047),rows(7,13.32,37.5,2.1)+[(7.8,10.35),(41.9,45.7)]),
 ('S',20,63,62.2,6.25,47.2,
  (827,434,1240,430,819,26,1231,19),grid(8,.166,.846,.05),
  [(7.80,12.01),(13.59,17.7)]+rows(6,20.57,40.85,2.18)),
 ('S',-39,-15,62.85,6.25,34.7,
  (221,443,494,439,212,153,491,146),grid(5,.324,.905,.118),rows(5,10.28,26.92,2.8)),
 ('S',-15,0,65.55,6.25,34.7,
  (494,437,625,435,490,145,621,143),grid(5,.102,.898,.18),rows(5,10.28,26.92,3.18)),
 ('S',0,20,62.75,6.25,34.7,
  (628,438,825,434,625,145,816,140),grid(3,.127,.568,.184),rows(5,10.28,26.92,2.75)),
 ('S',-61,-39,62.2,6.25,26,
  (5,444,218,447,6,243,213,241),grid(6,.092,.895,.094),rows(4,10.81,20.59,2.23)),
 ('E',-42.85,-24.05,81.85,4.7,25,
  (16,449,191,454,26,256,201,261),grid(5,.09,.902,.146),rows(5,7.47,22.57,2.55)),
 ('E',-42.10,-24.2,109.65,25,56,
  (24,244,199,248,37,-60,210,-56),grid(4,.19,.865,.13),rows(8,26.8,53.55,1.95)),
 ('E',-19.25,-5.75,81.85,4.4,18.65,
  (246,448,381,453,250,312,386,316),grid(3,.19,.775,.14),rows(3,8.58,16.07,2.48)),
 ('E',4.55,24.25,81.85,5.1,40,
  (489,440,673,445,502,83,688,86),grid(5,.132,.815,.123),rows(10,7.62,38.15,2.1)),
 ('E',24.4,43.05,81.85,4.6,28,
  (677,437,853,442,685,227,865,225),
  [(i,.092) for i in (.087,.252,.407,.616,.768,.902)],rows(4,11.3,21.6,2.1)),
]

def xyz(side,u,d,z):
    if side=='W':return -d,u,z
    if side=='E':return d,u,z
    return u,d if side=='N' else -d,z

def along(side,points):
    x,y,z=points.transpose(2,0,1)
    if side=='W':return y,-x,z
    if side=='E':return y,x,z
    return x,y if side=='N' else -y,z

def sample(image,ppm,u,z):
    y=np.clip(np.rint(z*ppm).astype(int),0,image.shape[0]-1)
    x=np.clip(np.rint(u*ppm+image.shape[1]/2).astype(int),0,image.shape[1]-1)
    return image[y,x].astype('f')

def textured(name,points,indices,coords,pixels):
    import bpy
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(world(np.asarray(points)).tolist(),[],np.asarray(indices).tolist())
    mesh.update()
    layer=mesh.uv_layers.new(name='Survey coordinates')
    layer.data.foreach_set('uv',np.asarray(coords,dtype='f').ravel())
    h,w=pixels.shape[:2]
    assert 1<w<=2048 and 1<h<=2048
    photo=bpy.data.images.new(name+' survey',width=w,height=h,alpha=False)
    rgba=np.ones((h,w,4),'f')
    rgba[:,:,:3]=pixels/255.
    photo.pixels.foreach_set(rgba.ravel())
    photo.update()
    photo.pack()
    mat=bpy.data.materials.new(name+' stone and glazing')
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    tex=nodes.new('ShaderNodeTexImage')
    tex.image=photo
    tex.extension='EXTEND'
    mat.node_tree.links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
    mesh.materials.append(mat)
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    return obj

def elevation(panel,image,ppm,trim):
    side,lo,hi,d,base,top,tie,cols,levels=panel
    span=hi-lo
    height=top-base
    # Rectify both the vertical lean of the scan and the slope of its rows.
    w,h=round(span*ppm),round(height*ppm)
    v,u=np.mgrid[:h,:w].astype('f')
    u=(u+.5)/w
    v=(v+.5)/h
    a,b,c,e=np.asarray(tie).reshape(4,2)
    ox,oz=ORIGINS[side]
    def interpolate(k):
        return ((1-u)*a[k]+u*b[k])*(1-v)+((1-u)*c[k]+u*e[k])*v
    pixels=sample(image,ppm,ox+interpolate(0)/10,oz-interpolate(1)/10)
    if side=='W' and lo in (-41.4,-15.7):
        # These two wings fall into a coarse tile below the fifth floor.
        # Register the same repeated rustication from the clear north wing.
        target=159 if lo==-15.7 else 152
        xx=526+u*target+v*17
        yy=470+u*3-v*452
        detail=sample(image,ppm,ox+xx/10,oz-yy/10)
        fade=np.clip((.47-v)*15,0,1)[...,None]
        pixels=pixels*(1-fade)+detail*fade
        levels=[(7.8,10.2)]+rows(4,13.26,25.04,2.1)+[r for r in levels if r[0]>25]
        cols=grid(3,.22,.73,.099)
    # The source includes baked building shadows. Restore some headroom
    # where the game casts shadows onto these same shaded elevations.
    if side in 'SE':
        # Counter the blue cast of shaded elevations before applying the
        # renderer's own ambient and directional lighting.
        pixels=pixels*[1.30,1.18,1.08]+[9,7,4]
    elif side=='W':pixels=pixels*1.04+3
    # Keep the broad value variation but give every projection a band of
    # fine stone grain, independent of the original coarse JPEG blocks.
    rng=np.random.default_rng(round((lo+120)*100))
    noise=rng.normal(0,3.75,pixels.shape[:2])
    pixels=(pixels+noise[...,None]).clip(0,255).astype('u1')
    def detail(x,z,offset,w,h,depth,color):
        dim=(depth,w,h) if side in 'EW' else (w,depth,h)
        trim.box(*xyz(side,x,d-.28-offset,z),*dim,color)
    stone={'N':0xcdbfae,'W':0xa49688,'S':0x98989b,'E':0x8b8a86}[side]
    if side=='S' and -39<=lo<20:stone=0x647382
    if side=='E' and lo==-19.25:stone=0x806659
    # Projecting sill courses, parapet, and roof coping. Avoid smearing
    # the last row of the image over the horizontal roof.
    detail((lo+hi)/2,top-.008,-1.9,span,.15,4.18,shade(stone,.94))
    detail((lo+hi)/2,top-.22,.08,span,.16,.35,stone)
    detail((lo+hi)/2,base+.04,.11,span,.18,.44,stone)
    detail((lo+hi)/2,base+.17,.09,span,.07,.28,shade(stone,1.17))
    if side=='W' and cols:
        for level in (11.15,40.52,47.25):
            for j,(dy,width) in enumerate(((0,.25),(.25,.46),(.44,.67))):
                detail((lo+hi)/2,level+dy,width*.32,span,.21,width,shade(stone,.78+.16*j))
    if side=='S' and -39<=lo<20:
        for level in (7.25,11.97,16.27,20.65,24.72,29.8):
            detail((lo+hi)/2,level,.12,span,.155,.27,0x59636b)
            detail((lo+hi)/2,level+.12,.13,span,.045,.31,0x929ba0)
    points=[];idx=[];uv=[]
    def patch(*verts):
        i=len(points)
        points.extend(xyz(side,x,d-.28+dep,z) for x,z,dep in verts)
        idx.extend(((i,i+1,i+2),(i,i+2,i+3)))
        for j in (0,1,2,0,2,3):
            x,z,_=verts[j]
            uv.append(((x-lo)/span,(z-base)/height))
    def wall(x0,x1,z0,z1):
        if x1>x0 and z1>z0:
            patch((x0,z0,0),(x1,z0,0),(x1,z1,0),(x0,z1,0))
    last=base
    for row,(z0,z1) in enumerate(sorted(levels)):
        wall(lo,hi,last,z0)
        edge=lo
        openings=cols
        if side=='E' and lo==4.55 and row==0:
            openings=grid(4,.117,.645,.14)
        elif side=='W' and row==0 and cols:
            openings=[(pos+.005,width*1.18) for pos,width in cols]
        for col,(pos,width) in enumerate(openings):
            x0,x1=lo+span*(pos-width/2),lo+span*(pos+width/2)
            wall(edge,x0,z0,z1)
            depth=.155 if side!='W' else .205
            if side=='N' and lo < -50 and row in (1,2) and col not in (0,1,5):
                depth=.055
            # Crisp reveals and sill edges in front of low-resolution texels.
            # Restrict the frame color to the range in the source window.
            sash=0x393c40 if side in 'NW' else 0x36404b
            mid=(x0+x1)/2
            sill=shade(stone,1.11)
            ww=x1-x0
            detail(mid,z0-.025,.008,ww+.16,.105,.254,sill)
            detail(mid,z0+.048,.02,ww+.21,.038,.29,shade(sill,1.10))
            for edgeX in (x0,x1):
                detail(edgeX,(z0+z1)/2,-.037,.073,z1-z0,.12,stone)
                detail(edgeX+(.067 if edgeX==x0 else -.067),(z0+z1)/2,-.11,.039,z1-z0,.098,sash)
            detail(mid,z1-.055,-.082,ww,.09,.117,sash)
            if side=='W' or (side=='E' and hi>0):
                detail(mid,z0+(z1-z0)*.58,-.09,ww,.047,.069,sash)
            if side=='S' and -39<=lo<20:
                detail(mid,(z0+z1)/2,-.088,.056,z1-z0,.13,sash)
            # Four narrow returns follow the photograph into each opening.
            frame=[(x0,z0,0),(x1,z0,0),(x1,z1,0),(x0,z1,0)]
            inset=[(x0+.055,z0+.065,depth),(x1-.055,z0+.065,depth),
                   (x1-.055,z1-.065,depth),(x0+.055,z1-.065,depth)]
            for i in range(4):patch(frame[i-1],frame[i],inset[i],inset[i-1])
            patch(*inset)
            edge=x1
        wall(edge,hi,z0,z1)
        last=z1
    wall(lo,hi,last,top)
    # End returns and roof cap tie into the preserved rear mass.
    for x in (lo,hi):
        patch((x,base,0),(x,top,0),(x,top,1.2),(x,base,1.2))
    patch((lo,base,0),(hi,base,0),(hi,base,.85),(lo,base,.85))
    patch((lo,top,0),(hi,top,0),(hi,top,3.95),(lo,top,3.95))
    return textured(f'{side} elevation {lo:g}',points,idx,uv,pixels)

def shop_material(side,lo,hi,base,image,opposite,ppm,glass):
    # The sill area often contains parked cars or fragments of the pavement.
    # Limit its contribution to the tint beneath the window displays.
    w,h=round((hi-lo)*ppm),round((base+1.5)*ppm)
    z,u=np.mgrid[:h,:w].astype('f')
    z,u=z/ppm,lo+u/ppm
    photo=sample(image,ppm,u,z)
    if side=='N' and lo==-13.55:
        photo=sample(image,ppm,u+.55,z*.97)
    if side=='N' and lo==27.08:
        photo=sample(image,ppm,u+.5,z*.94)
    if side in 'SE':
        photo=photo*1.24+8
    if glass:
        # Mix the low angle survey with a dim reflection of the actual
        # opposite street. Leave shop furnishings and transoms in front.
        reflection=sample(opposite,ppm,u*.77+3.3,z*2.1+3)
        weight=.24+.42*np.clip((z-1.1)/1.8,0,1)
        weight=weight[...,None]
        ambient=np.array([37,40,42])+np.clip(z[...,None]/base,0,1)*[5,8,11]
        color=ambient*(1-weight)+weight*np.minimum(photo,170)
        color=color*.76+reflection*.17+[4,6,8]
        # A display interior visible through the reflection at pedestrian height.
        # Warm light falls off towards the ends of each showcase.
        count=max(2,round((hi-lo)/dict(N=4.8,S=4.8,E=4.2,W=3.55)[side]))
        if side=='N' and lo==-13.55:count=7
        t=(u-lo)*count/(hi-lo)
        beam=np.sin(np.pi*t)**4
        pool=np.exp(-((z-1.64)/.95)**2)*beam
        light=pool[...,None]*[30,20,9]
        if side!='N' or lo!=27.08:
            color+=light
            color+=np.exp(-((z-1.12)/.055)**2)[...,None]*[11,8,5]
        if side=='N' and lo==27.08:color=.28*color+.72*photo
        # Tone down clipped highlights on glass while retaining source hue.
        color=np.clip(color,17,172)
    else:
        color=photo*.57+np.array([138,128,113])*.43
    return color.astype('u1')

def materials(g,name,source,ppm,fronts=None):
    """Keep LUNA's entrance assemblies and replace generic upper grids.
    Select only front elevations. The returns of deep courts are separate.
    """
    sides={'Post Street':'N','Stockton Street':'E','Powell and Geary':'WS'}[name]
    trim=Geometry()
    fronts=fronts or {}
    for street,(module,path) in fronts.items():
        with np.load(path,allow_pickle=False) as survey:
            print("Applying Street View",street,survey.files,flush=True)
            yield from module.build(trim,survey)
            if street=='powell':
                from post.returns import courts
                yield from courts(trim,survey)
    if 'stockton' in fronts:
        # This tower stands behind the shop podium, above the Street View sightline.
        tower=next(p for p in PANELS if p[0]=='E' and p[4]>16)
        yield elevation(tower,source['E'],ppm,trim)
        yield from trim.bake(name+' • architectural trim')
        return
    tri=np.array(g.points)[np.array(g.faces)]
    colors=np.array(g.colors)
    remove=np.zeros(len(tri),bool)
    for side in sides:
        if side=='W' and 'powell' in fronts or side=='S' and 'geary' in fronts:continue
        u,d,z=along(side,tri)
        x,depth,low,high=u.mean(1),d.mean(1),z.min(1),z.max(1)
        alongwall=np.ptp(u,axis=1)
        straight=np.ptp(d,axis=1)<.03
        opposite=source[dict(N='S',S='N',E='W',W='E')[side]]
        panels=[p for p in PANELS if p[0]==side]
        if side=='N':panels.append(('N',27.08,60.85,61.33,13.3,0))
        for panel in panels:
            _,lo,hi,plane,base,top=panel[:6]
            if side=='N' and ('post' if top else 'apple') in fronts:continue
            inside=(x>=lo-.001)&(x<=hi+.001)&(abs(depth-plane)<3.9)
            if top:
                # Backing slabs spanning a whole storey, and the hotel
                # courtyard returns, live behind the new profiled facade.
                mask=(x>=lo-.23)&(x<=hi+.23)&(abs(depth-plane)<2.46)
                remove|=mask&(low>=base-.14)&(high<=top+.45)&(high>base+.05)
                yield elevation(panel,source[side],ppm,trim)
            if base>16:continue
            broad=inside&~remove&straight&(alongwall>.44)&(high-low>.54)&(high<=base+.13)
            # Exclude bright structural stone, text and the colored canvas.
            glass=broad&(colors.max(1)<146)&(np.ptp(colors,axis=1)<42)&(high-low>1.25)
            if side=='N' and lo==27.08:glass&=(depth>62)
            if not glass.any():continue
            pixels=shop_material(side,lo,hi,base,source[side],opposite,ppm,True)
            faces=tri[glass].reshape(-1,3)
            coords=np.stack(((u[glass]-lo)/(hi-lo),z[glass]/(base+1.5)),axis=-1)
            yield textured(f'{side} displays {lo:g}',faces,np.arange(len(faces)).reshape(-1,3),
                           coords.clip(0,1),pixels)
            remove|=glass
    if 'W' in sides and 'powell' not in fronts:
        # The same hotel masonry turns into the two light courts.
        for y,sign in ((-26.4,1),(-15.7,-1),(.1,1),(10.2,-1)):
            y0=y+sign*.34
            v,u=np.mgrid[:940,:330].astype('f')
            v/=940;u/=330
            photo=sample(source['W'],ppm,-43+(526+u*157+v*17)/10,
                         55-(470+u*3-v*452)/10)
            vertices=[(x,y0,h) for x,h in [(-99.8,6.22),(-83,6.22),(-83,53),(-99.8,53)]]
            uv=[(0,0),(1,0),(1,1),(0,0),(1,1),(0,1)]
            yield textured(f'Powell court {y:g}',vertices,[(0,1,2),(0,2,3)],uv,
                           (photo*.85).astype('u1'))
            for h in np.arange(.65,6.05,.61):
                trim.box(-91.4,y0-sign*.026,h,16.8,.06,.024,0x897e6b)
            for j in range(4):
                x=-97.5+4.0*j
                trim.box(x,y0,3.04,2.84,.08,4.58,0x585348)
                trim.box(x,y0+sign*.06,3.03,2.55,.08,4.30,0x344147)
                trim.box(x,y0+sign*.12,3.99,2.66,.08,.071,0x706755)
                trim.box(x,y0+sign*.12,2.41,.052,.08,3.12,0x80715c)
                trim.box(x,y0+sign*.12,.89,2.91,.24,.17,0xb0a492)
            for h in (6.26,11.44,40.73,47.52,52.91):
                trim.box(-91.4,y0+sign*.06,h,16.8,.24,.19,0x968b80)
    yield from trim.bake(name+' • architectural trim')
    # Avoid dragging unused vertices of the discarded grids into Blender.
    used,indices=np.unique(np.asarray(g.faces)[~remove].ravel(),return_inverse=True)
    g.points=np.asarray(g.points)[used].tolist()
    g.faces=indices.reshape(-1,3).tolist()
    g.colors=list(map(tuple,colors[~remove].tolist()))

def road_materials(g):
    """Continuous aggregate and wheel wear, keeping the modelled paint and curbs."""
    tri=np.array(g.points)[np.array(g.faces)]
    colors=np.array(g.colors)
    select=(colors==[100,96,92]).all(1)
    rng=np.random.default_rng(2923)
    for side in 'NWES':
        u,d,z=along(side,tri)
        mask=select&(np.ptp(u,axis=1)>60)&(np.ptp(d,axis=1)>6)&(d.mean(1)>40)
        if not mask.any():continue
        vertices=tri[mask].reshape(-1,3)
        coords=np.stack((u[mask],d[mask]),axis=-1).reshape(-1,2)
        coords=(coords-coords.min(0))/np.ptp(coords,axis=0)
        road=rng.normal(93,6.5,(256,2048))
        for n,amount in ((2,2.6),(4,2),(8,1.4),(32,1.5)):
            noise=rng.normal(0,amount,(256//n,2048//n))
            road+=noise.repeat(n,0).repeat(n,1)
        for y in (49,83,161,196):
            road-=np.exp(-((np.arange(256)[:,None]-y)/12)**2)*8
        color=np.clip(road[:,:,None]+np.array([4,2,0]),0,255).astype('u1')
        yield textured('Asphalt '+side,vertices,np.arange(len(vertices)).reshape(-1,3),coords,color)
        select[mask]=False
        g.colors=[c if not m else None for c,m in zip(g.colors,mask)]
    # Post's outer walk is running bond brick. Keep the original curb and
    # tactile joints, using a continuous fall along the street grade.
    x,y,z=tri.transpose(2,0,1)
    paving=(y.min(1)>57.65)&(y.max(1)<62.81)&(np.ptp(x,axis=1)>1.5)&(np.ptp(y,axis=1)>1.)
    paving&=(abs(z-.51+.0042*x)<.001).all(1)
    if paving.any():
        pts,faces,uv=[],[],[]
        for i in range(14):
            l=-63+9*i
            start=len(pts)
            for u,v in ((l,57.97),(l+9,57.97),(l+9,62.8),(l,62.8)):
                pts.append((u,v,.51-.0042*u))
            faces.extend(((start,start+1,start+2),(start,start+2,start+3)))
            uv.extend(((0,0),(1,0),(1,1),(0,0),(1,1),(0,1)))
        row,col=np.mgrid[:528,:990]
        col=col+11*((row//11)%2)
        value=rng.normal(0,6,(48,46))[row//11,col//22]+rng.normal(0,5,row.shape)
        brick=np.array([156,117,99])+value[:,:,None]
        brick[(row%11==0)|(col%22==0)]=[169,151,134]
        brick[:10]=[164,153,139]
        yield textured('Post Street • brick walk',pts,faces,uv,brick.clip(0,255).astype('u1'))
        g.colors=[None if flag else c for c,flag in zip(g.colors,paving)]
    g.faces=[f for f,c in zip(g.faces,g.colors) if c is not None]
    g.colors=[c for c in g.colors if c is not None]
