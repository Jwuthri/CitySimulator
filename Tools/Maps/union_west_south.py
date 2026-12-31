"""Powell and Geary frontages for the Union Square mesh repair.

Coordinates are metres in the street-aligned frame. The original roof and
setback massing stay in the scan. The returned boxes remove the old façade
surfaces behind the stone and glazing assemblies.
"""
import math


def build(g, fronts=()):
    cuts = []
    stone = 0xc4b299
    pale = 0xd8c7aa
    edge = 0xe1cfb0
    mortar = 0x82745f
    shade = 0x625b50
    bronze = 0x75644e
    metal = 0x514d43
    glass = [0x344b56, 0x3d535c, 0x405863, 0x314752, 0x465b62]
    red = 0x78343a
    fabricshade = 0x56272d
    dark = 0x27383d

    # u runs along each street, d points out toward the square.
    def facade(side, plane, lo, hi, top):
        def p(u, z, d=0):
            return (plane+d, u, z) if side == 'W' else (u, plane+d, z)

        def box(u, z, d, w, h, dep, col):
            if min(w, h, dep) <= 0:
                return
            x, y, z = p(u, z, d)
            g.box(x, y, z, dep if side == 'W' else w,
                  w if side == 'W' else dep, h, col)

        def face(u, z, d, w, h, col):
            if w > 0 and h > 0:
                g.quad(p(u,z,d), p(u+w,z,d), p(u+w,z+h,d),
                       p(u,z+h,d), col)

        def text(label, u, z, d, w, h, col):
            x, y, z = p(u,z,d)
            g.text(label,x,y,z,w,h,col,side=side)

        if side == 'W':
            cuts.append((plane-3.65, plane+.70, lo, hi, -1.7, top+.18))
        else:
            cuts.append((lo, hi, plane-3.65, plane+.70, -1.7, top+.18))
        if ('powell' if side=='W' else 'geary') in fronts:
            return p,box,face,text
        # Closed backing joins both jambs and the original building mass.
        box((lo+hi)/2, (top-1.8)/2, -2.10, hi-lo, top+1.8, 3.10, stone)
        return p, box, face, text

    def awning(p, box, u, z, width, col=red):
        # Plain oxblood canvas, a shallow valance and discreet iron stays.
        a,b=u-width/2,u+width/2
        g.quad(p(a,z+.58,.04),p(b,z+.58,.04),
               p(b,z,1.18),p(a,z,1.18),col)
        g.quad(p(a,z,1.18),p(b,z,1.18),p(b,z-.19,1.18),
               p(a,z-.19,1.18),fabricshade)
        for t in (a,b):
            g.tri(p(t,z-.33,.06),p(t,z,1.18),p(t,z+.58,.04),fabricshade)
            g.tube(p(t,z-.38,.06),p(t,z-.03,1.15),.023,.023,metal,6)

    def display(p, box, face, u, bottom, width, height, seed):
        # Bronze-framed plate glass with a dim, warm interior behind it.
        # Broad tonal fields suggest the shop interior without painted decals.
        face(u-width/2,bottom,-.48,width,height,0x303735)
        if seed%3!=1:
            face(u-width*.39,bottom+.14,-.46,width*.31,height*.82,
                 (0x45433b,0x49473e)[seed%2])
            face(u+width*.05,bottom+.14,-.46,width*.31,height*.82,0x3b3e39)
        else:
            face(u-width*.42,bottom+height*.55,-.46,width*.84,height*.38,0x40443e)
        face(u-width*.42,bottom+height*.94,-.43,width*.84,.045,0x877a60)
        # Low display shelving with quiet, varied stacks of folded fabric.
        for q in range(2):
            t=u+width*(q-.5)*.44
            shelf=bottom+.32+(.17 if (seed+q)%2 else .0)
            box(t,shelf,-.33,width*.36,.09,.23,0x60584c)
            for k in range(1+(seed+q)%3):
                face(t-width*.12,shelf+.06+k*.10,-.24,width*.24,.077,
                     (0x655f51,0x736b5d,0x57564d)[(seed+k+q)%3])
        # A subtle reflected strip is confined to the upper glass.
        face(u-width/2,bottom+height*.86,-.20,width,height*.065,0x424b48)
        for t in (u-width/2,u+width/2):
            box(t,bottom+height/2,-.05,.075,height+.12,.29,bronze)
        for z in (bottom,bottom+height):
            box(u,z,-.05,width+.08,.085,.29,bronze)
        box(u,bottom+height*.72,-.055,width,.055,.26,bronze)

    def portal(side, plane, u, width, label):
        def p(t,z,d):
            return (plane+d,t,z) if side=='W' else (t,plane+d,z)
        def box(t,z,d,w,h,depth,col):
            x,y,z=p(t,z,d)
            g.box(x,y,z,depth if side=='W' else w,
                  w if side=='W' else depth,h,col)
        def face(t,z,d,w,h,col):
            g.quad(p(t,z,d),p(t+w,z,d),p(t+w,z+h,d),p(t,z+h,d),col)
        limestone=0xb8ad9b if side=='W' else 0x676961
        frame=0x554b3d if side=='W' else 0x393c38
        # A deep, dark entrance with glazed sidelights and restrained metalwork.
        box(u,2.95,.12,width,5.7,.32,limestone)
        face(u-width/2+.38,.54,.29,width-.76,4.77,0x303a39)
        face(u-width/2+.45,4.52,.30,width-.90,.69,0x424b47)
        for t in (u-width/2+.35,u+width/2-.35):
            box(t,2.9,.35,.16,4.9,.25,frame)
        for z in (.58,4.45,5.26):
            box(u,z,.36,width-.52,.14,.27,frame)
        door=min(3.35,width-1.1)
        if side=='W' and width>5:
            # Curved glazing and bronze ribs of a revolving door.
            r=.87
            for i in range(12):
                a,b=math.pi*i/12,math.pi*(i+1)/12
                def arc(t,z):
                    return p(u+r*math.cos(t),z,.42+r*math.sin(t))
                g.quad(arc(a,.67),arc(b,.67),arc(b,4.20),arc(a,4.20),
                       (0x35413e,0x3b4540,0x39423c)[i//4])
                g.quad(arc(a,4.20),arc(b,4.20),arc(b,4.36),arc(a,4.36),frame)
                if i in (0,4,8,11):
                    g.tube(arc(a,.67),arc(a,4.20),.035,.035,frame,6)
            for a,b in ((u-width/2+.50,u-1.0),(u+1.0,u+width/2-.50)):
                if b>a:
                    face(a,.69,.31,b-a,3.65,0x39413b)
                    box((a+b)/2,2.4,.36,.055,3.55,.18,frame)
        else:
            face(u-door/2,.66,.32,door,3.65,0x343e3b)
            for t in (u-width/2+.5,u-door/2,u,u+door/2,u+width/2-.5):
                box(t,2.48,.38,.085,3.72,.20,frame)
            for t in (u-.18,u+.18):
                g.tube(p(t,1.63,.55),p(t,2.38,.55),.025,.025,0x9d8d70,8)
        if side=='W':
            # Four stone columns carry the hotel entrance's red canvas canopy.
            for t in (u-width*.43,u-width*.29,u+width*.29,u+width*.43):
                box(t,.69,1.03,.55,.34,.55,limestone)
                g.tube(p(t,.86,1.03),p(t,4.78,1.03),.19,.16,limestone,14)
                box(t,4.86,1.03,.48,.24,.48,limestone)
            box(u,5.05,.57,width,.31,1.45,limestone)
            reach=2.45
            g.quad(p(u-width/2,5.93,.06),p(u+width/2,5.93,.06),
                   p(u+width/2,5.43,reach),p(u-width/2,5.43,reach),0x74323a)
            g.quad(p(u-width/2,5.43,reach),p(u+width/2,5.43,reach),
                   p(u+width/2,5.03,reach),p(u-width/2,5.03,reach),0x642c32)
            for t in (u-width/2,u+width/2):
                g.tri(p(t,5.93,.06),p(t,5.43,reach),p(t,5.03,reach),0x642c32)
            x,y,z=p(u,5.22,reach+.015)
            g.text('THE WESTIN ST FRANCIS',x,y,z,width*.87,.27,0xe5d6b9,side=side)
        else:
            # Dark curved projecting canopy, with a rounded leading edge.
            span=width+.45
            def roof(t,front,drop=0):
                f=math.cos((t-u)*math.pi/span)
                d=3.10+1.25*f if front else .06
                z=5.82+.28*f-.10*d-drop
                return p(t,z,d)
            for i in range(16):
                a=u-span/2+span*i/16
                b=u-span/2+span*(i+1)/16
                g.quad(roof(a,False),roof(b,False),roof(b,True),roof(a,True),0x292d2d)
                g.quad(roof(a,True),roof(b,True),roof(b,True,.32),roof(a,True,.32),0x242727)
            for t in (u-span*.41,u+span*.41):
                g.tube(p(t,7.20,.05),roof(t,True),.032,.032,0x50514b,8)
            x,y,z=p(u,4.91,.37)
            g.text(label,x,y,z,min(3.55,width*.57),.43,0xd7d1c5,side=side)

    def hotel(lo, hi, plane, top, entrance=False, recessed=False):
        p, box, face, text = facade('W',plane,lo,hi,top)
        if 'powell' in fronts:return
        length=hi-lo
        base=6.2
        # Rusticated base with a deep glazed arcade.
        box((lo+hi)/2,.12,-.12,length,.48,.76,mortar)
        n=max(2,round(length/3.55))
        step=length/n
        for k in range(n):
            u=lo+(k+.5)*step
            w=step*.70
            display(p,box,face,u,.66,w,4.10,k)
            box(lo+k*step,3.1,-.16,step-w-.06,6.1,.68,pale)
            # Segmental stone heads above the glazed arcade.
            spring=4.02
            for j in range(12):
                a,b=math.pi*j/12,math.pi*(j+1)/12
                def arc(t, extra=0):
                    return p(u+(w/2+extra)*math.cos(t),
                             spring+(.72+extra)*math.sin(t),.10)
                aa,bb=arc(a),arc(b)
                g.quad(aa,bb,arc(b,.16),arc(a,.16),pale)
                g.quad(aa,bb,p(u+(w/2)*math.cos(b),4.96,.10),
                       p(u+(w/2)*math.cos(a),4.96,.10),stone)
            # Horizontal joints in the stone piers.
            for z in (1.3,2.4,3.5,4.6,5.7):
                face(lo+k*step-(step-w)*.39,z,.19,(step-w)*.78,.045,mortar)
            if not recessed and k%3==0 and k+1<n:
                center=u+step*.5
                if not entrance or abs(center-(lo+hi)/2)>step*1.6:
                    awning(p,box,center,4.95,step*1.86,red)
        box(hi,3.1,-.16,.24,6.2,.68,pale)
        box((lo+hi)/2,5.84,-.02,length,.42,.78,pale)
        box((lo+hi)/2,6.18,.04,length,.22,.92,edge)
        if entrance:
            u=(lo+hi)/2
            portal('W',plane,u,min(7.6,length-.8),'WESTIN ST FRANCIS')
        rows=max(1,round((top-base-2.0)/4.15))
        pitch=(top-base-2.0)/rows
        bays=max(2,round(length/3.35))
        cell=length/bays
        # Masonry piers and spandrels stand forward of the glass.
        for row in range(rows):
            z=base+row*pitch
            bottom=z+pitch*.21
            hh=pitch*.60
            box((lo+hi)/2,z+(bottom-z)/2,-.22,length,bottom-z,.52,stone)
            box((lo+hi)/2,(bottom+hh+z+pitch)/2,-.22,length,
                z+pitch-bottom-hh,.52,stone)
            face(lo,z+.06,.047,length,.038,mortar)
            face(lo,z+pitch-.12,.047,length,.035,mortar)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.55
                box(lo+k*cell,(bottom+bottom+hh)/2,-.22,
                    cell-ww,hh,.52,stone)
                if row>1:
                    # Fine coursing on the projecting limestone piers.
                    for course in range(1,4):
                        face(lo+k*cell-(cell-ww)*.45,
                             bottom+hh*course/4,.047,(cell-ww)*.90,.032,mortar)
                face(u-ww/2,bottom,-.455,ww,hh,glass[(row*7+k*3)%len(glass)])
                face(u-ww/2,bottom+hh*.73,-.445,ww,hh*.18,0x4b6068)
                # Deep reveals, framed sash and projecting stone sill.
                for t in (u-ww/2,u+ww/2):
                    box(t,bottom+hh/2,-.25,.10,hh,.42,bronze)
                box(u,bottom+hh*.52,-.30,ww,.085,.23,bronze)
                box(u,bottom+hh/2,-.30,.065,hh,.23,bronze)
                box(u,bottom-.08,.06,ww+.29,.20,.75,pale)
                if row in (0,rows-1):
                    box(u,bottom+hh+.11,.015,ww+.35,.20,.66,pale)
            box(hi,z+pitch*.5,-.22,cell*.16,pitch,.52,stone)
            if row in (1,rows-2):
                box((lo+hi)/2,z+pitch-.06,.01,length,.19,.65,pale)
        box((lo+hi)/2,top-1.02,-.18,length,1.95,.60,pale)
        box((lo+hi)/2,top-.52,.05,length,.18,.84,mortar)
        box((lo+hi)/2,top-.23,.13,length,.43,1.05,edge)
        for k in range(max(1,round(length/.85))):
            u=lo+(k+.5)*length/max(1,round(length/.85))
            box(u,top-.78,.12,.27,.32,.66,pale)

    hotel(-41.4,-26.4,-83.25,53.0)
    hotel(-26.4,-15.7,-99.35,52.8,recessed=True)
    hotel(-15.7,.1,-83.10,53.0,entrance=True)
    hotel(.1,10.2,-99.80,52.8,recessed=True)
    hotel(10.2,42.8,-82.90,53.0)

    def return_wall(y, sign):
        # The short elevations inside the hotel's light courts.
        x0,x1=-99.35,-83.25
        a,b=sorted((y-sign*1.55,y+sign*.65))
        cuts.append((x0,x1,a,b,-1.7,53.15))
        if 'powell' in fronts:return
        def p(x,z,d): return (x,y+sign*d,z)
        def box(x,z,d,w,h,depth,col):
            g.box(x,y+sign*d,z,w,depth,h,col)
        def face(x,z,d,w,h,col):
            g.quad(p(x,z,d),p(x+w,z,d),p(x+w,z+h,d),p(x,z+h,d),col)
        box((x0+x1)/2,25.6,-.93,x1-x0,54.8,1.23,stone)
        box((x0+x1)/2,6.2,-.16,x1-x0,.42,.65,pale)
        box((x0+x1)/2,52.75,-.09,x1-x0,.48,.88,edge)
        for row in range(11):
            z=6.6+row*4.12
            for k in range(5):
                u=x0+(k+.5)*(x1-x0)/5
                face(u-.82,z+.55,-.29,1.64,2.45,glass[(row+k)%5])
                face(u-.82,z+2.35,-.27,1.64,.4,0x4a5a60)
                for t in (u-.85,u+.85):
                    box(t,z+1.77,-.14,.12,2.58,.35,pale)
                box(u,z+1.74,-.19,1.68,.085,.25,bronze)
                box(u,z+.46,-.04,1.96,.18,.59,pale)
            box((x0+x1)/2,z+.06,-.16,x1-x0,.13,.51,pale)

    for y,sign in ((-26.4,1),(-15.7,-1),(.1,1),(10.2,-1)):
        return_wall(y,sign)

    # Remove scan fragments projecting into the light courts and over the
    # sidewalk. The replacement paving follows the uphill Powell Street grade.
    for lo,hi,plane in ((-41.4,-26.4,-83.25),(-26.4,-15.7,-99.35),
                        (-15.7,.1,-83.10),(.1,10.2,-99.80),
                        (10.2,42.8,-82.90)):
        court=plane < -95
        cuts.append((plane-.08,-80.0,lo,hi,-1.7,18.0 if court else 9.0))
        def paving(x,y):
            return (x,y,.018*y-.04)
        for j in range(max(1,round((hi-lo)/1.7))):
            n=max(1,round((hi-lo)/1.7))
            a,b=lo+(hi-lo)*j/n,lo+(hi-lo)*(j+1)/n
            g.quad(paving(plane-.06,a),paving(-80,a),paving(-80,b),
                   paving(plane-.06,b),0xb4ac9a if j%3 else 0xbab09c)
            ca,cb=paving(-80.18,a),paving(-80.18,b)
            da,db=paving(-80,a),paving(-80,b)
            g.quad((ca[0],ca[1],ca[2]+.08),(da[0],da[1],da[2]+.08),
                   (db[0],db[1],db[2]+.08),(cb[0],cb[1],cb[2]+.08),0xcac0ae)
            g.quad(da,db,(db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0x918a7c)
        if court and "powell" not in fronts:
            # Unbranded recessed service/shop entrance in the light court.
            u=(lo+hi)/2
            g.box(plane+.12,u,2.70,.35,2.55,4.75,0x655a48)
            for v in (u-.59,u+.59):
                g.quad((plane+.30,v-.52,.57),(plane+.30,v+.52,.57),
                       (plane+.30,v+.52,4.83),(plane+.30,v-.52,4.83),0x35403a)
            g.box(plane+.32,u,2.70,.16,.075,4.75,0x655a48)
            for v in (u-.18,u+.18):
                g.tube((plane+.46,v,1.72),(plane+.46,v,2.34),
                       .025,.025,0x94816a,8)

    def star(p, u, z, d, radius, col):
        points=[]
        for i in range(10):
            a=math.pi*i/5
            r=radius if i%2==0 else radius*.43
            points.append(p(u+r*math.sin(a),z+r*math.cos(a),d))
        for a,b in zip(points,points[1:]+points[:1]):
            g.tri(p(u,z,d),a,b,col)

    def shop_base(p, box, face, text, lo, hi, label=None, modern=False):
        n=max(2,round((hi-lo)/4.8))
        cell=(hi-lo)/n
        box((lo+hi)/2,.13,-.12,hi-lo,.52,.78,0x68665c if modern else shade)
        for k in range(n):
            u=lo+(k+.5)*cell
            if modern:
                # Dark anodized glazing frames and softly lit shop interiors.
                ww=cell-.20
                face(u-ww/2,.56,-.47,ww,5.20,0x303835)
                face(u-ww*.40,.76,-.45,ww*.25,4.34,0x393d36)
                face(u-ww*.04,4.92,-.43,ww*.40,.05,0x746b55)
                face(u-ww/2,5.30,-.18,ww,.42,0x454b46)
                box(lo+k*cell,3.1,-.15,.20,6.2,.73,0x53564f)
                box(u,5.22,-.08,ww,.10,.36,0x50544c)
            else:
                ww=cell-.63
                display(p,box,face,u,.66,ww,4.55,k+2)
                box(lo+k*cell,3.1,-.15,.55,6.2,.73,0xbdb3a3)
                face(u-ww/2,5.3,-.10,ww,.54,0x4e5654)
        box(hi,3.1,-.15,.20 if modern else .28,6.2,.73,
            0x53564f if modern else 0xbdb3a3)
        box((lo+hi)/2,6.05,-.03,hi-lo,.52,.83,0x64665c if modern else 0xbdb3a3)
        if label:
            u=(lo+hi)/2
            box(u,5.69,.20,min(10,hi-lo-.8),.60,.34,dark)
            text(label,u,5.69,.39,min(9.1,hi-lo-1.2),.42,0xe8d9bd)

    def macys_stone(lo, hi, plane, top):
        p, box, face, text=facade('S',plane,lo,hi,top)
        if 'geary' in fronts:return
        # This wing is a pale, regular masonry grid with deeply set sash.
        box((lo+hi)/2,(top-1.8)/2,-2.1,hi-lo,top+1.8,3.1,0xb7b5ad)
        shop_base(p,box,face,text,lo,hi,modern=True)
        rows=8
        pitch=(top-10.0)/rows
        bays=max(3,round((hi-lo)/3.95))
        cell=(hi-lo)/bays
        for r in range(rows):
            z=6.4+r*pitch
            bottom=z+pitch*.17
            hh=pitch*.59
            box((lo+hi)/2,(z+bottom)/2,-.22,hi-lo,bottom-z,.52,0xc1bdb4)
            box((lo+hi)/2,(bottom+hh+z+pitch)/2,-.22,hi-lo,
                z+pitch-bottom-hh,.52,0xc1bdb4)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.50
                box(lo+k*cell,bottom+hh/2,-.22,cell-ww,hh,.52,0xc1bdb4)
                face(u-ww/2,bottom,-.46,ww,hh,glass[(r+k*2)%5])
                face(u-ww/2,bottom+hh*.72,-.45,ww,hh*.18,0x4b606a)
                for t in (u-ww/2,u+ww/2):
                    box(t,bottom+hh/2,-.23,.11,hh,.43,0x89877d)
                box(u,bottom+hh*.51,-.29,ww,.075,.28,0x787970)
                box(u,bottom-.10,.015,ww+.28,.18,.64,0xd0c9bb)
                # Thin masonry bed joints continue between the openings.
                face(lo,z+.02,.045,hi-lo,.028,0x99978e)
            box(hi,z+pitch/2,-.22,.22,pitch,.52,0xc1bdb4)
        box((lo+hi)/2,top-1.6,-.18,hi-lo,3.05,.60,0xc7c3b9)
        box((lo+hi)/2,top-.19,.08,hi-lo,.36,.88,0xd3cfc4)
        u=(lo+hi)/2
        # Enamel sign and red star on the upper parapet.
        text("MACY'S",u+.6,top-1.75,.17,min(9.8,hi-lo-3),1.65,0x353b3e)
        star(p,u-min(5.9,(hi-lo)*.38),top-1.75,.19,.70,0xa62d3a)
        # A vertical blade sign on the outside corner.
        if hi-lo>18:
            u=hi-.70
            box(u,17.4,.24,1.24,13.3,.55,0x303333)
            for j,ch in enumerate("MACY'S"):
                text(ch,u,22.7-j*2.12,.54,.79,1.28,0xe4d9cb)

    def macys_glass(lo,hi,plane,top,sign=False):
        p,box,face,text=facade('S',plane,lo,hi,top)
        if 'geary' in fronts:return
        box((lo+hi)/2,(top-1.8)/2,-2.1,hi-lo,top+1.8,3.1,0x666c70)
        shop_base(p,box,face,text,lo,hi,modern=True)
        # Curtain wall with metal spandrels and a fine grid of glazing bars.
        rows=6
        pitch=(top-9.7)/rows
        bays=max(3,round((hi-lo)/2.0))
        cell=(hi-lo)/bays
        for row in range(rows):
            z=6.4+row*pitch
            box((lo+hi)/2,z+.21,-.10,hi-lo,.42,.65,0x81868a)
            box((lo+hi)/2,z+.47,.02,hi-lo,.075,.70,0x9a9b99)
            for k in range(bays):
                u=lo+(k+.5)*cell
                c=[0x344853,0x3b515d,0x425964,0x394e59,0x475c65][(k//3+row*2)%5]
                h=pitch-.57
                face(u-cell*.5,z+.51,-.42,cell,h,c)
                face(u-cell*.5+.04,z+.51+h*.71,-.40,cell-.08,h*.13,0x4c616b)
                box(lo+k*cell,z+.51+h/2,-.19,.075,h,.47,0x68767a)
                if k%3==0:
                    box(u-cell/2,z+.51+h/2,-.06,.15,h,.62,0x788287)
            box(hi,z+pitch/2,-.15,.14,pitch,.55,0x7d8586)
        box((lo+hi)/2,top-1.55,-.15,hi-lo,3.05,.69,0x53616b)
        box((lo+hi)/2,top-.17,.01,hi-lo,.34,.92,0x888c8b)
        if sign:
            u=(lo+hi)/2
            text("MACY'S",u+.5,top-1.6,.21,min(9.0,hi-lo-2.5),1.47,0xe3d8c5)
            star(p,u-min(5.1,(hi-lo)*.37),top-1.6,.23,.61,0xb43740)

    def historic_shop(lo,hi,plane,top):
        p,box,face,text=facade('S',plane,lo,hi,top)
        if 'geary' in fronts:return
        shop_base(p,box,face,text,lo,hi)
        rows=max(2,round((top-8.1)/3.9))
        pitch=(top-8.1)/rows
        bays=max(2,round((hi-lo)/3.25))
        cell=(hi-lo)/bays
        for row in range(rows):
            z=6.35+row*pitch
            box((lo+hi)/2,z+.08,-.15,hi-lo,.17,.62,pale)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.58
                h=pitch*.70
                face(u-ww/2,z+.37,-.43,ww,h,glass[(k+row*3)%5])
                face(u-ww/2,z+.37+h*.75,-.41,ww,h*.13,0x4c6167)
                for t in (u-ww/2,u+ww/2):
                    box(t,z+.37+h/2,-.15,.18,h+.18,.62,pale)
                box(u,z+.37+h*.50,-.30,ww,.075,.31,bronze)
                box(u,z+.28,.03,ww+.30,.20,.78,edge)
                if row==rows-1:
                    box(u,z+.40+h,.02,ww+.36,.18,.69,pale)
            box(hi,z+pitch/2,-.22,.28,pitch,.52,stone)
        box((lo+hi)/2,top-1.0,-.16,hi-lo,1.95,.70,pale)
        box((lo+hi)/2,top-.19,.09,hi-lo,.36,.94,edge)
        n=max(2,round((hi-lo)/.95))
        for k in range(n):
            box(lo+(k+.5)*(hi-lo)/n,top-.56,.11,.24,.28,.63,pale)

    # Geary Street. The flagship has two different street elevations.
    macys_stone(20.0,63.0,-62.20,47.2)
    macys_glass(-39.0,-15.0,-62.85,34.7)
    macys_glass(-15.0,0.0,-65.55,34.7,True)
    macys_glass(0.0,20.0,-62.75,34.7)
    historic_shop(-61.0,-39.0,-62.20,26.0)
    historic_shop(-111.3,-81.9,-62.25,32.1)
    # Glazed returns close the deep central bay of the flagship.
    for x,sign in ((-15,1),(0,-1)):
        a,b=sorted((x-sign*1.0,x+sign*.64))
        cuts.append((a,b,-65.55,-62.72,-1.7,34.85))
        def rp(y,z,d): return (x+sign*d,y,z)
        g.box(x-sign*.48,(-65.55-62.72)/2,16.5,.95,2.83,36.4,0x667176)
        for row in range(6):
            z=6.4+row*(34.7-9.7)/6
            for k in range(2):
                y=-65.55+k*2.83/2
                g.quad(rp(y+.06,z+.48,.01),rp(y+1.35,z+.48,.01),
                       rp(y+1.35,z+3.98,.01),rp(y+.06,z+3.98,.01),
                       glass[(row+k)%5])
            g.box(x+sign*.02,(-65.55-62.72)/2,z+.22,.23,2.83,.40,0x81868a)
        for y in (-65.55,-64.135,-62.72):
            g.box(x+sign*.02,y,20.4,.20,.10,27.9,0x788287)
    # Clear scan cars, poles and the fused canopy along the Geary sidewalk.
    # Each cut meets the backed façade above and is closed by graded paving.
    for lo,hi,plane in ((-111.3,-81.9,-62.25),(-61,-39,-62.20),
                         (-39,-15,-62.85),(-15,0,-65.55),
                         (0,20,-62.75),(20,63,-62.20)):
        cuts.append((lo,hi,plane-.08,-58.5,-1.7,9.0))
        n=max(1,round((hi-lo)/1.8))
        def pavement(x,y):
            return (x,y,.47+.0038*x-.018*(y+62))
        for j in range(n):
            a,b=lo+(hi-lo)*j/n,lo+(hi-lo)*(j+1)/n
            g.quad(pavement(a,plane-.06),pavement(b,plane-.06),
                   pavement(b,-58.5),pavement(a,-58.5),
                   0xb4ad9e if j%3 else 0xbab2a2)
            ca,cb=pavement(a,-58.67),pavement(b,-58.67)
            da,db=pavement(a,-58.5),pavement(b,-58.5)
            g.quad((ca[0],ca[1],ca[2]+.08),(cb[0],cb[1],cb[2]+.08),
                   (db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0xcac0ae)
            g.quad(da,db,(db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0x918a7c)
    # The captured marquee protrudes above the center bay and its jambs.
    cuts.append((-15.02,.02,-65.75,-59.8,7.3,34.8))
    for x in (-15,0):
        g.box(x,-64.35,17.35,.24,3.2,34.7,0x65727a)
        for floor in range(7):
            g.box(x,-64.27,6.47+floor*4.14,.31,3.25,.18,0x8a9290)
    if 'geary' not in fronts:portal('S',-65.55,-7.5,9.1,"MACY'S")
    return cuts
