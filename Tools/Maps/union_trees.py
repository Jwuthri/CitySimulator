"""Procedural date palms and ornamental deciduous trees for the Union Square study.

Coordinates are east, north, up in metres. Geometry is appended to the supplied
collector, which implements tri(a,b,c,color) and quad(a,b,c,d,color).
Colors are prelit RGB bytes for a double-sided unlit material.
"""
import math
import random

TAU = math.tau


def add(a, b):
    return (a[0]+b[0], a[1]+b[1], a[2]+b[2])


def sub(a, b):
    return (a[0]-b[0], a[1]-b[1], a[2]-b[2])


def mul(a, k):
    return (a[0]*k, a[1]*k, a[2]*k)


def mix(a, b, t):
    return add(mul(a, 1-t), mul(b, t))


def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])


def dot(a, b):
    return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]


def norm(a):
    return mul(a, 1/max(math.sqrt(dot(a, a)), 1e-12))


UP = (0., 0., 1.)
SUN = norm((-.48, .48, .74))


def lit(color, normal, factor=1., foliage=False):
    # Thin leaves receive diffuse light from either side.
    n = norm(normal)
    d = dot(n, SUN)
    if foliage:
        d = abs(d)*.82 + max(0., n[2])*.18
    shade = (.65 + .35*max(0., d))*factor
    return tuple(min(255, max(0, round(c*shade))) for c in color)


def tri(g, a, b, c, color, factor=1., foliage=False):
    n = cross(sub(b, a), sub(c, a))
    if dot(n, n) < 1e-15:
        return
    g.tri(a, b, c, lit(color, n, factor, foliage))


def tube(g, a, b, r0, r1, color, sides=6):
    axis = norm(sub(b, a))
    u = norm(cross(axis, (1, 0, 0) if abs(axis[2]) > .9 else UP))
    v = cross(axis, u)
    prev = None
    for i in range(sides+1):
        t = TAU*i/sides
        n = add(mul(u, math.cos(t)), mul(v, math.sin(t)))
        lo, hi = add(a, mul(n, r0)), add(b, mul(n, r1))
        if prev is not None:
            pl, ph = prev
            col = lit(color, add(n, pn))
            g.quad(pl, lo, hi, ph, col)
        prev, pn = (lo, hi), n


def leaflet(g, root, tip, width_dir, width, arch, color, factor=1.):
    # A folded blade, with a raised midrib and a tapered tip.
    middle = add(mix(root, tip, .48), (0, 0, arch))
    left, right = sub(middle, mul(width_dir, width)), add(middle, mul(width_dir, width))
    ridge = add(middle, (0, 0, width*.39))
    tri(g, root, left, ridge, color, factor, True)
    tri(g, left, tip, ridge, color, factor, True)
    tri(g, root, ridge, right, color, factor*.94, True)
    tri(g, ridge, tip, right, color, factor*.94, True)


def palm(g, x, y, z, height, seed):
    """Canary Island date palm with a ringed trunk and pinnate crown."""
    rng = random.Random(seed)
    h = float(height)
    if h <= 0:
        return
    root = (x, y, z)
    lean_angle = rng.uniform(0, TAU)
    lean = (math.cos(lean_angle)*h*.025, math.sin(lean_angle)*h*.025, 0)
    trunk_h = h*.72
    radius = h*.049
    bark = (133, 105, 72)
    dry = (157, 127, 87)
    dark = (100, 79, 54)

    def trunk(t):
        return add(add(root, (0, 0, trunk_h*t)), mul(lean, t*t))

    def rad(t):
        return radius*(.78 + .33*(1-t)**3 + .20*t**9)

    # Alternating old leaf-base scars form a textured, gently swelling trunk.
    rings = 25
    for i in range(rings):
        t, u = i/rings, (i+1)/rings
        tube(g, trunk(t), trunk(u), rad(t), rad(u), bark, 10)
    for i in range(23):
        t = (i+.5)/23
        ctr = trunk(t)
        r = rad(t)*1.013
        for j in range(8):
            a = TAU*(j+(i%2)*.5)/8
            out = (math.cos(a), math.sin(a), 0)
            side = (-math.sin(a), math.cos(a), 0)
            p = add(ctr, mul(out, r))
            top = add(p, (0, 0, trunk_h/rings*.47))
            bot = sub(p, (0, 0, trunk_h/rings*.47))
            l, rr = sub(p, mul(side, r*.36)), add(p, mul(side, r*.36))
            ridge = add(p, mul(out, radius*.075))
            for a0, b0, c0, col in ((top,l,ridge,dry),(l,bot,ridge,bark),
                                    (bot,rr,ridge,dark),(rr,top,ridge,dry)):
                tri(g, a0, b0, c0, col)

    crown = trunk(1)
    greens = [(104,143,60), (123,158,70), (89,129,50), (138,161,77),
              (95,137,55), (114,149,65)]

    def pinna(root, tip, width_dir, width, lift, col, factor):
        # Two folded sections curve the long pinnae down and out from each
        # rachis. Their tilted midribs remain visible from street level.
        m = add(mix(root, tip, .43), (0,0,lift))
        n = add(mix(root, tip, .76), (0,0,lift*.70))
        l, r = sub(m,mul(width_dir,width)), add(m,mul(width_dir,width))
        l1, r1 = sub(n,mul(width_dir,width*.62)), add(n,mul(width_dir,width*.62))
        ridge = add(m,(0,0,width*.38))
        tri(g,root,l,ridge,col,factor,True)
        tri(g,root,ridge,r,col,factor*.94,True)
        tri(g,l,l1,ridge,col,factor,True)
        tri(g,l1,tip,ridge,col,factor,True)
        tri(g,ridge,tip,r1,col,factor*.94,True)
        tri(g,ridge,r1,r,col,factor*.94,True)

    # A dense, layered crown. The oldest outer fronds hang below the crown;
    # younger, shorter fronds sweep upward through the middle.
    for i in range(40):
        level = i/39
        ang = i*2.39996323 + rng.uniform(-.09,.09)
        d = (math.cos(ang), math.sin(ang), 0)
        side = (-d[1], d[0], 0)
        length = h*(.375-.195*level)*rng.uniform(.94,1.06)
        rise = h*(.12+.20*level)
        drop = h*(.265-.20*level)
        origin = add(crown, (0, 0, (level-.5)*h*.035))
        bend = rng.uniform(-.075,.075)*length
        color = greens[rng.randrange(len(greens))]

        def curve(t):
            return add(add(add(origin,mul(d,length*t)),mul(side,bend*t*t)),
                       (0,0,rise*math.sin(t*math.pi*.72)-drop*t*t))

        for k in range(6):
            t, u = k/6, (k+1)/6
            tube(g,curve(t),curve(u),h*(.0056*(1-t)+.0010),
                 h*(.0056*(1-u)+.0010),(145,156,77),4)
        for k in range(18):
            t = .10 + .86*k/17
            p = curve(t)
            reach = h*(.025+.062*math.sin(math.pi*t))*(1-.25*level)
            for sign in (-1, 1):
                length1 = reach*rng.uniform(.91,1.08)
                end = add(add(p,mul(side,sign*length1)),
                          add(mul(d,length1*.57),(0,0,-length1*(.17+.50*t))))
                # A roll about the pinna axis catches light in the upright
                # inner leaves and fills the silhouette in side views.
                roll = rng.uniform(.27,.70)*sign
                wd = norm(add(d,(0,0,roll)))
                pinna(p,end,wd,h*.0056*(1-.18*t),h*.0048,color,
                      rng.uniform(.92,1.06))
    # Short dry leaf bases under the crown.
    for i in range(12):
        a = TAU*i/12
        d = (math.cos(a), math.sin(a), 0)
        tube(g, add(crown, (0,0,-h*.045)), add(crown, mul(d, radius*1.8)),
             radius*.27, radius*.10, dry, 5)


def tree(g, x, y, z, height, seed):
    """Irregular, branching ornamental broadleaf with individual folded leaves."""
    rng = random.Random(seed)
    h = float(height)
    if h <= 0:
        return
    root = (x, y, z)
    bark = (116, 100, 79)
    twig = (125, 107, 72)
    palettes = [(89,127,54), (105,139,61), (120,151,72),
                (76,111,48), (135,158,75)]
    angle = rng.uniform(0, TAU)
    lean = (math.cos(angle)*h*.033, math.sin(angle)*h*.033, 0)
    trunk0 = add(root, (0,0,h*.17))
    trunk1 = add(add(root, lean), (0,0,h*.39))
    tube(g, root, trunk0, h*.042, h*.027, bark, 9)
    tube(g, trunk0, trunk1, h*.027, h*.017, bark, 8)
    # Buttress roots taper into the soil.
    for i in range(5):
        a = TAU*i/5 + angle
        foot = add(root, (h*.067*math.cos(a), h*.067*math.sin(a), .012))
        tube(g, foot, add(root,(0,0,h*.11)), h*.008, h*.018, bark, 5)

    tips = []
    # Primary limbs fork at different heights and angles. Their lower lateral
    # shoots make a full, irregular crown rather than an umbrella of bare poles.
    for i in range(5):
        a = angle+TAU*i/5+rng.uniform(-.20,.20)
        d = (math.cos(a),math.sin(a),0)
        start = mix(trunk0,trunk1,.50+i*.105)
        elbow = add(add(root,mul(lean,.8)),
                    add(mul(d,h*rng.uniform(.11,.17)),(0,0,h*rng.uniform(.49,.57))))
        tube(g,start,elbow,h*.019,h*.012,bark,7)
        for j in range(3):
            b = a+(j-1)*.66+rng.uniform(-.18,.18)
            d1 = (math.cos(b),math.sin(b),0)
            end = add(add(root,lean),
                      add(mul(d1,h*rng.uniform(.23,.34)),(0,0,h*rng.uniform(.65,.82))))
            mid = add(mix(elbow,end,.54),(0,0,h*.027))
            tube(g,elbow,mid,h*.011,h*.0075,bark,6)
            tube(g,mid,end,h*.0075,h*.0035,twig,5)
            tips.append(end)
        # Mid-crown branches fill the spaces between the outer forks.
        b = a+.27
        inner = add(add(root,lean),(h*.16*math.cos(b),h*.16*math.sin(b),
                                   h*rng.uniform(.72,.82)))
        tube(g,elbow,inner,h*.008,h*.003,twig,5)
        tips.append(inner)
    for i in range(5):
        a = angle+TAU*(i+.4)/5
        end = add(add(root,lean),
                  (h*.13*math.cos(a),h*.13*math.sin(a),h*rng.uniform(.83,.91)))
        tube(g,trunk1,end,h*.010,h*.003,twig,6)
        tips.append(end)

    # Individual sprays overlap in three dimensions. Broad, folded blades
    # form a leafy shell while the smaller sprays occupy the shaded interior.
    for ti, tip in enumerate(tips):
        for j in range(10):
            a = TAU*j/10+ti*2.39996+rng.uniform(-.20,.20)
            d = (math.cos(a),math.sin(a),0)
            side = (-d[1],d[0],0)
            reach = h*rng.uniform(.075,.135)
            rise = h*rng.uniform(-.055,.080)
            end = add(add(tip,mul(d,reach)),(0,0,rise))
            tube(g,tip,end,h*.0018,h*.0006,twig,4)
            col = palettes[rng.randrange(len(palettes))]
            for k in range(8):
                t = .14+.84*k/7
                p = mix(tip,end,t)
                sign = -1 if k%2 else 1
                size = h*rng.uniform(.039,.060)*(1-.16*t)
                leafdir = norm(add(mul(d,.48),add(mul(side,sign*.81),
                                  (0,0,rng.uniform(-.68,.72)))))
                endleaf = add(p,mul(leafdir,size))
                widthdir = norm(cross(leafdir,UP))
                widthdir = norm(add(widthdir,(0,0,rng.uniform(-.65,.65))))
                leaflet(g,p,endleaf,widthdir,size*rng.uniform(.31,.42),size*.10,
                        col,rng.uniform(.90,1.08))
