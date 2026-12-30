"""Small prelit parked sedans for the Union Square local study.

Coordinates are east, north, up in metres. Angle is radians measured from +x
towards +y. The supplied collector implements tri and quad with RGB tuples.
"""
import math
import random

TAU = math.tau


def tint(color, factor):
    return tuple(max(0, min(255, round(v*factor))) for v in color)


def car(g, x, y, z, angle, seed):
    rng = random.Random(seed)
    ca, sa = math.cos(angle), math.sin(angle)
    length = rng.uniform(.97, 1.03)
    width = rng.uniform(.98, 1.02)
    colors = [(115,130,137),(194,190,177),(73,91,105),(156,155,146),
              (105,54,48),(83,99,88),(204,203,193),(59,69,76)]
    paint = colors[rng.randrange(len(colors))]
    glass = (49, 70, 80)
    reflection = (82, 105, 116)
    trim = (38, 45, 48)
    rubber = (39, 42, 42)
    alloy = (153, 159, 157)
    chrome = (182, 187, 181)
    red = (163, 48, 39)
    lamp = (208, 208, 183)

    def p(a, b, c):
        a, b = a*length, b*width
        return (x+ca*a-sa*b, y+sa*a+ca*b, z+c)

    def q(a,b,c,d,col):
        g.quad(p(*a),p(*b),p(*c),p(*d),col)

    def t(a,b,c,col):
        g.tri(p(*a),p(*b),p(*c),col)

    def sidequad(a,b,c,d,col):
        q(a,b,c,d,col)

    # Soft-edged appearance from two closely related, nested contact tones.
    # Both polygons are barely above the road and below the tyre contact.
    for rx,ry,zz,col in [(2.16,.88,.006,(78,81,78)),
                         (1.94,.74,.009,(65,68,65))]:
        for i in range(20):
            a,b = TAU*i/20, TAU*(i+1)/20
            t((0,0,zz),(rx*math.cos(a),ry*math.sin(a),zz),
              (rx*math.cos(b),ry*math.sin(b),zz),col)

    # Curved pressed-metal body. Cross sections follow the bonnet, shoulder,
    # sill and boot, with a separate, narrow highlight at the beltline.
    sections = [(-2.25,.71,.50,.76),(-2.12,.83,.41,.83),
                (-1.72,.89,.36,.91),(-1.10,.90,.34,.94),
                (-.35,.90,.34,.95),(.55,.90,.34,.95),
                (1.27,.88,.36,.91),(1.92,.82,.42,.84),
                (2.18,.75,.47,.76),(2.25,.64,.52,.72)]

    def cross_section(s):
        xx,w,lo,hi=s
        return [(xx,-w*.72,lo),(xx,-w,lo+.11),
                (xx,-w,hi-.11),(xx,-w*.89,hi-.025),
                (xx,-w*.56,hi+.018),(xx,w*.56,hi+.018),
                (xx,w*.89,hi-.025),(xx,w,hi-.11),
                (xx,w,lo+.11),(xx,w*.72,lo)]

    bands = [.67,.82,1.02,1.07,1.04,1.07,1.02,.82,.67,.60]
    for a,b in zip(sections,sections[1:]):
        aa,bb=cross_section(a),cross_section(b)
        for j in range(len(aa)):
            k=(j+1)%len(aa)
            q(aa[j],bb[j],bb[k],aa[k],tint(paint,bands[j]))
    for s in (sections[0],sections[-1]):
        ring=cross_section(s)
        center=(s[0],0,(s[2]+s[3])*.5)
        for j in range(len(ring)):
            t(center,ring[j],ring[(j+1)%len(ring)],tint(paint,.83))

    # Passenger cell with gently crowned roof and sloping front/rear glass.
    roof = [(-1.53,.79,.93),(-.96,.66,1.39),(-.64,.63,1.46),
            (.12,.63,1.47),(.49,.66,1.41),(1.14,.79,.94)]
    for (a,wa,za),(b,wb,zb) in zip(roof,roof[1:]):
        q((a,-wa,za),(b,-wb,zb),(b,wb,zb),(a,wa,za),tint(paint,1.06))
        for sign in (-1,1):
            q((a,sign*wa,.92),(b,sign*wb,.92),
              (b,sign*wb,zb),(a,sign*wa,za),tint(paint,.87))
    # Windshield and backlight set slightly above the painted surface.
    q((.53,-.60,1.405),(1.10,-.72,.984),(1.10,.72,.984),
      (.53,.60,1.405),glass)
    q((-.98,-.60,1.392),(-1.49,-.72,.968),(-1.49,.72,.968),
      (-.98,.60,1.392),glass)
    q((.57,-.56,1.403),(.71,-.58,1.302),(.71,.12,1.302),
      (.57,.12,1.403),reflection)
    for s in (-1,1):
        # Side windows and a narrow B pillar.
        q((-1.37,s*.794,.98),(-.91,s*.677,1.355),
          (-.27,s*.647,1.416),(-.27,s*.799,.98),glass)
        q((-.19,s*.799,.98),(-.19,s*.649,1.418),
          (.44,s*.679,1.368),(1.00,s*.797,.98),glass)
        q((-.86,s*.681,1.345),(-.73,s*.668,1.369),
          (-.75,s*.705,1.27),(-.99,s*.739,1.18),reflection)
        # Belt moulding, door gaps and handles.
        q((-1.57,s*.899,.895),(1.40,s*.886,.895),
          (1.40,s*.886,.912),(-1.57,s*.899,.912),chrome)
        for xx in (-.25,1.08,-1.32):
            q((xx,s*.904,.50),(xx+.014,s*.904,.50),
              (xx+.014,s*.904,.865),(xx,s*.904,.865),tint(paint,.52))
        for xx in (-.87,.46):
            q((xx,s*.913,.815),(xx+.21,s*.913,.815),
              (xx+.21,s*.913,.851),(xx,s*.913,.851),alloy)
        # Small mirrors on stalks.
        q((.82,s*.78,1.01),(.81,s*.99,1.03),
          (.92,s*.99,1.05),(.94,s*.78,1.03),trim)
        q((.75,s*.93,1.03),(.99,s*.94,1.05),
          (.97,s*1.07,1.11),(.77,s*1.06,1.12),paint)
        q((.77,s*1.06,1.12),(.97,s*1.07,1.11),
          (.98,s*1.07,1.03),(.76,s*1.06,1.04),reflection)

    # Wheel assemblies. Tyres meet the pavement at z=0.
    def wheel(cx, s):
        cz=.337
        inner,outer=s*.70,s*.935
        def wp(r,a,yy):
            return (cx+r*math.cos(a),yy,cz+r*math.sin(a))
        for i in range(16):
            a,b=TAU*i/16,TAU*(i+1)/16
            q(wp(.337,a,inner),wp(.337,b,inner),
              wp(.337,b,outer),wp(.337,a,outer),rubber)
            q(wp(.337,a,outer),wp(.337,b,outer),
              wp(.235,b,outer+s*.008),wp(.235,a,outer+s*.008),
              tint(rubber,1.13))
            t((cx,outer+s*.012,cz),wp(.223,a,outer+s*.012),
              wp(.223,b,outer+s*.012),trim)
            q(wp(.223,a,outer+s*.016),wp(.223,b,outer+s*.016),
              wp(.197,b,outer+s*.016),wp(.197,a,outer+s*.016),alloy)
            # A thin body-coloured wheel arch lip follows the tyre.
            if i<8:
                q(wp(.355,a,outer+s*.004),wp(.355,b,outer+s*.004),
                  wp(.379,b,outer+s*.003),wp(.379,a,outer+s*.003),
                  tint(paint,.93))
        for j in range(5):
            a=TAU*j/5
            q(wp(.046,a-.42,outer+s*.02),wp(.198,a-.12,outer+s*.02),
              wp(.198,a+.15,outer+s*.02),wp(.046,a+.42,outer+s*.02),alloy)
        for j in range(10):
            a,b=TAU*j/10,TAU*(j+1)/10
            t((cx,outer+s*.026,cz),wp(.051,a,outer+s*.026),
              wp(.051,b,outer+s*.026),chrome)

    for xx in (-1.40,1.38):
        wheel(xx,-1)
        wheel(xx,1)

    # Front and rear lamp clusters, grille and registration plates.
    q((2.253,-.34,.54),(2.253,.34,.54),(2.253,.37,.66),
      (2.253,-.37,.66),trim)
    for hh in (.567,.610):
        q((2.256,-.30,hh),(2.256,.30,hh),(2.256,.30,hh+.012),
          (2.256,-.30,hh+.012),alloy)
    for s in (-1,1):
        q((2.245,s*.39,.63),(2.18,s*.72,.62),(2.15,s*.72,.73),
          (2.245,s*.40,.74),lamp)
        q((-2.254,s*.34,.59),(-2.16,s*.74,.58),(-2.15,s*.75,.74),
          (-2.254,s*.34,.73),red)
        q((-2.25,s*.39,.63),(-2.17,s*.70,.62),(-2.17,s*.70,.65),
          (-2.25,s*.39,.66),lamp)
    for xx in (-2.258,2.258):
        q((xx,-.17,.49),(xx,.17,.49),(xx,.17,.565),(xx,-.17,.565),
          (183,181,159))
