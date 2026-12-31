"""Stockton Street west-facing elevations, in local survey pixel coordinates."""
from post.survey import Front


def detail(w,g,l,t,r,b,front,back,color):
    """A small solid measured in the elevation's pixel coordinates."""
    a,c=sorted((w.x(l),w.x(r)))
    z0,z1=w.z(b),w.z(t)
    if c>a and z1>z0 and back>front:
        g.box(w.plane+(front+back)/2,(a+c)/2,(z0+z1)/2,
              back-front,c-a,z1-z0,color)


def elevation(g,pixels,extent,name,rows,stone,trim,ground):
    lo,hi,plane,z0,z1=extent
    w=Front(g,pixels,'E',lo,hi,plane,z0,z1)
    p=w.part
    width,height=w.w,w.h
    last=0
    for top,bottom,windows in rows:
        if top>last:p(0,last,width,top,back=.18)
        edge=0
        for left,right in windows:
            if left>edge:p(edge,top,left,bottom,back=.18)
            # The photograph contains the glazing and stone surround. Recess
            # only the pane, leaving the photographed jambs on the wall.
            p(left,top,right,bottom,.16,back=0)
            detail(w,g,left-2,bottom-1,right+2,bottom+2,-.095,.18,trim)
            edge=right
        if edge<width:p(edge,top,width,bottom,back=.18)
        last=bottom
    if ground and last<ground[0]:
        p(0,last,width,ground[0],back=.18)
        last=ground[0]
    if ground:
        start,openings=ground
        edge=0
        for l,r in openings:
            if l>edge:p(edge,start,l,height,back=.20)
            p(l,start,r,height,.24,back=0)
            detail(w,g,l-1,start,l+1,height,-.035,.26,stone)
            edge=r
        if edge<width:p(edge,start,width,height,back=.20)
    elif last<height:p(0,last,width,height,back=.18)
    # Stone coping bridges to the retained roof.
    detail(w,g,0,0,width,3,-.16,.76,trim)
    return w.finish(name)


def build(g,data):
    plane=81.85
    rows260=[(82,176,[(65,175),(245,355),(411,521)]),
             (221,315,[(65,175),(245,355),(411,521)]),
             (359,453,[(65,175),(245,355),(411,521)]),
             (499,575,[(65,175),(245,355),(411,521)]),
             (623,679,[(62,181),(241,360),(413,529)])]
    yield elevation(g,data['260'],(24.40,43.05,plane,.05,28.0),
                    'Stockton • 260',rows260,0x777e81,0x889094,
                    (714,[(28,196),(242,351),(396,541)]))
    cols=[(78,163),(222,303),(361,445),(504,587),(645,730)]
    levels=[(48,117),(151,221),(257,329),(361,433),(465,514),
            (586,642),(690,736),(790,855)]
    yield elevation(g,data['240'],(4.55,24.25,plane,.05,40.0),
                    'Stockton • 240',[(a,b,cols) for a,b in levels],
                    0x9b9285,0xb1a595,
                    (906,[(53,156),(216,306),(348,447),(480,587),(627,753)]))
    brickcols=[(66,132),(209,285),(350,426)]
    yield elevation(g,data['brick'],(-19.25,-5.75,plane,.05,18.65),
                    'Stockton • 218',[(a,b,brickcols) for a,b in
                    [(78,169),(195,296),(329,436)]],
                    0x865c4c,0xb7a48e,
                    (493,[(15,81),(104,221),(247,373),(399,468)]))
    yield elevation(g,data['bape'],(-24.05,-19.25,plane,.05,13.4),
                    'Stockton • 216',[(42,170,[(22,94),(124,198)]),
                                      (201,350,[(24,94),(124,198)])],
                    0x555654,0x686967,(414,[(17,106),(111,211)]))
    cols=[(18,90),(125,231),(273,375),(414,515),(547,619)]
    yield elevation(g,data['podium'],(-42.85,-24.05,plane,.05,25.0),
                    'Stockton • 200',[(a,b,cols) for a,b in
                    [(24,99),(151,223),(278,345),(398,480),(544,635)]],
                    0xbcbab0,0xd2cfc3,
                    (682,[(19,116),(135,237),(275,372),(415,509),(548,616)]))
    # Neiman Marcus has a glazed corner, three tall shop windows and small
    # square lights in a continuous granite diamond wall.
    w=Front(g,data['neiman'],'E',-90.,-63.25,plane,.62,28.2)
    p=w.part
    p(0,0,1120,181,back=.20)
    p(0,181,378,800,.12,back=0)
    edge=378
    for l,r in [(490,595),(620,730),(750,860)]:
        p(edge,181,l,800,back=.20)
        p(l,470,r,800,.23,back=0)
        p(l,181,r,470,back=.20)
        for y in (503,538,574,610,645,680):
            detail(w,g,l,y,r,y+2,-.07,.24,0x8d8980)
        edge=r
    p(edge,181,1120,800,back=.20)
    for x in (810,870,930,990,1050):
        detail(w,g,x,303,x+35,306,-.07,.12,0x877e73)
    for x in range(0,379,63):
        detail(w,g,x,181,x+2,800,-.025,.16,0x667673)
    for y in (270,360,450,540,630,719,797):
        detail(w,g,0,y,378,y+2,-.035,.16,0x697875)
    yield w.finish('Stockton • Neiman Marcus')
