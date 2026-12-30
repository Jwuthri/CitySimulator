"""Original procedural repair for the Dewey Monument shaft and crown.

Call make_crown() in Blender. All coordinates are in the imported mesh's
metre-based coordinate system. The resulting mesh has an identity transform,
one material, triangular faces and a packed, flat-swatch texture.
"""
import math
import bpy
from mathutils import Vector

PI = math.pi
UP = Vector((0, 0, 1))


class CrownMesh:
    def __init__(self):
        self.vertices = []
        self.faces = []
        self.colors = []

    def tri(self, a, b, c, color):
        a, b, c = Vector(a), Vector(b), Vector(c)
        normal = (b-a).cross(c-a)
        if normal.length_squared < 1e-15:
            return
        normal.normalize()
        # Fixed, soft northwest illumination baked into a compact palette.
        light = Vector((-.47, .55, .69)).normalized()
        shade = .71 + .29 * max(0, normal.dot(light))
        shade *= .94 + .06 * max(0, normal.z)
        rgb = tuple(min(255, max(0, round(ch * shade))) for ch in color)
        idx = len(self.vertices)
        self.vertices.extend((tuple(a), tuple(b), tuple(c)))
        self.faces.append((idx, idx+1, idx+2))
        self.colors.append(rgb)

    def quad(self, a, b, c, d, color):
        self.tri(a, b, c, color)
        self.tri(a, c, d, color)

    def box(self, center, size, color):
        p = Vector(center)
        x, y, z = (Vector((size[0]/2, 0, 0)),
                   Vector((0, size[1]/2, 0)), Vector((0, 0, size[2]/2)))
        a, b, c, d = p-x-y-z, p+x-y-z, p+x+y-z, p-x+y-z
        e, f, g, h = a+2*z, b+2*z, c+2*z, d+2*z
        for face in ((a,d,c,b), (e,f,g,h), (a,b,f,e), (b,c,g,f),
                     (c,d,h,g), (d,a,e,h)):
            self.quad(*face, color)

    def tube(self, a, b, ra, rb, color, n=8):
        a, b = Vector(a), Vector(b)
        axis = (b-a).normalized()
        helper = UP if abs(axis.z) < .92 else Vector((1, 0, 0))
        u = axis.cross(helper).normalized()
        v = axis.cross(u)
        for i in range(n):
            t, s = 2*PI*i/n, 2*PI*(i+1)/n
            d, e = u*math.cos(t)+v*math.sin(t), u*math.cos(s)+v*math.sin(s)
            self.quad(a+d*ra, a+e*ra, b+e*rb, b+d*rb, color)
            self.tri(b, b+d*rb, b+e*rb, color)
            self.tri(a, a+e*ra, a+d*ra, color)

    def oval(self, center, size, color, n=12, rows=7):
        p = Vector(center)
        def point(t, s):
            return p + Vector((size[0]*math.cos(t)*math.cos(s),
                               size[1]*math.cos(t)*math.sin(s), size[2]*math.sin(t)))
        for j in range(rows):
            t, u = -PI/2+PI*j/rows, -PI/2+PI*(j+1)/rows
            for i in range(n):
                s, q = 2*PI*i/n, 2*PI*(i+1)/n
                self.quad(point(t,s), point(t,q), point(u,q), point(u,s), color)

    def lathe(self, center, profile, color, n=48):
        p = Vector(center)
        def point(r, z, t):
            return p + Vector((r*math.cos(t), r*math.sin(t), z))
        for (z0,r0), (z1,r1) in zip(profile, profile[1:]):
            for i in range(n):
                a, b = 2*PI*i/n, 2*PI*(i+1)/n
                self.quad(point(r0,z0,a), point(r0,z0,b),
                          point(r1,z1,b), point(r1,z1,a), color)


def make_crown():
    """Create and link a single mesh object. Returns the Blender object."""
    m = CrownMesh()
    stone = (233, 230, 225)
    pale = (249, 246, 239)
    shade = (178, 177, 172)
    bronze = (101, 133, 123)
    bronze_hi = (144, 164, 145)
    bronze_dark = (69, 94, 90)
    gold = (189, 163, 94)
    center = Vector((-2.08, 1.24, 0))

    def at(x, y, z):
        return center + Vector((x, y, z))

    # Follow the scanned axis down to the pedestal. The slight tilt comes
    # from leveling a local frame on sloping ground in San Francisco.
    foot = Vector((-1.62, .83, 0))
    m.lathe(foot, [(8.44, .86), (8.8,.92), (8.96,.89), (9.13,.77)], pale, 48)
    m.lathe(foot, [(8.80,.945),(8.85,.945)], shade, 48)
    for j in range(4):
        z0, z1 = 9.02+j*5.15, 9.02+(j+1)*5.15
        for i in range(120):
            def ring(k, z):
                a = 2*PI*k/120
                r = .625-(z-23.94)*.009 - .035*(.5+.5*math.cos(20*a))
                return at(r*math.cos(a), r*math.sin(a), z) + (foot-center)*max(0,(24-z)/15)
            m.quad(ring(i,z0), ring(i+1,z0), ring(i+1,z1), ring(i,z1), stone)
    m.lathe(center, [(29.60,.55),(29.65,.67),(29.77,.68),(29.82,.59),
                     (29.91,.60),(30.13,.82),(30.42,1.04),
                     (30.51,1.06),(30.57,.98)], stone)
    m.lathe(center, [(29.70,.684),(29.75,.684)], pale)
    # Stylized acanthus leaves and four corner volutes.
    for i in range(16):
        a = 2*PI*i/16
        radial = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-math.sin(a), math.cos(a), 0))
        root = center + radial*.60 + UP*29.85
        middle = center + radial*.87 + UP*30.17
        tip = center + radial*1.02 + UP*30.39
        ridge = middle + radial*.075
        m.tri(root, middle-side*.15, ridge, pale)
        m.tri(root, ridge, middle+side*.15, stone)
        m.tri(middle-side*.15, tip, ridge, pale)
        m.tri(ridge, tip, middle+side*.15, stone)
    for i in range(4):
        a = PI/4 + i*PI/2
        radial = Vector((math.cos(a), math.sin(a), 0))
        prev = None
        for j in range(17):
            t = j/16
            ang = 2*PI*1.13*t
            rad = .21*(1-.77*t)
            p = center + radial*(1.01+rad*math.cos(ang)) + UP*(30.35+rad*math.sin(ang))
            if prev is not None:
                m.tube(prev, p, .051, .051, pale, 6)
            prev = p
    for z, width, depth, h, col in [(30.53,2.15,2.15,.20,shade),
                                      (30.73,2.35,2.35,.20,pale),
                                      (30.93,1.72,1.72,.22,stone)]:
        m.box(at(0,0,z+h/2), (width,depth,h), col)
    m.lathe(center, [(31.15,.69),(31.27,.72),(31.38,.59)], bronze_dark, 24)

    # Winged Victory, facing south. The drapery follows an asymmetric body.
    def fig(x, y, z):
        return at(x, y, z+31.38)
    levels = [(0.05,.54,.39,0),(.32,.55,.38,0),(.95,.46,.32,.035),
              (1.65,.33,.24,.075),(2.05,.40,.26,.03),(2.43,.47,.26,0)]
    for (z0,x0,y0,dx0),(z1,x1,y1,dx1) in zip(levels,levels[1:]):
        def cloth(k,z,rx,ry,dx):
            a = 2*PI*k/36
            fold = 1+.082*math.cos(12*a + z*.65)
            return fig(dx+rx*fold*math.cos(a), ry*fold*math.sin(a), z)
        for i in range(36):
            m.quad(cloth(i,z0,x0,y0,dx0),cloth(i+1,z0,x0,y0,dx0),
                   cloth(i+1,z1,x1,y1,dx1),cloth(i,z1,x1,y1,dx1),bronze)
    m.oval(fig(-.22,-.10,.09), (.17,.29,.13), bronze_dark)
    m.oval(fig(.22,-.05,.09), (.16,.28,.13), bronze_dark)
    m.tube(fig(0,0,2.34),fig(0,0,2.69),.17,.14,bronze)
    m.oval(fig(0,-.035,2.88),(.235,.23,.31),bronze_hi,16,9)
    m.oval(fig(0,.10,2.97),(.25,.19,.25),bronze_dark)
    m.oval(fig(0,.23,2.92),(.15,.16,.16),bronze)
    m.oval(fig(0,-.255,2.88),(.065,.095,.085),bronze_hi,8,5)
    m.lathe(at(0,-.035,34.37), [(0,.20),(.07,.22),(.10,.19)],gold,24)
    for shoulder, elbow, hand in [
        ((-.40,0,2.35),(-.74,-.08,2.03),(-.98,-.22,2.43)),
        ((.40,0,2.35),(.75,-.05,2.69),(.99,-.12,3.10))]:
        a,b,c = fig(*shoulder),fig(*elbow),fig(*hand)
        m.tube(a,b,.16,.12,bronze,10)
        m.tube(b,c,.12,.083,bronze_hi,10)
        m.oval(c,(.105,.10,.14),bronze_hi)
    # Laurel ring and the slender ceremonial staff.
    for i in range(16):
        a,b = 2*PI*i/16,2*PI*(i+1)/16
        def wreath(t):
            return fig(-1.04+.26*math.cos(t),-.22,2.73+.26*math.sin(t))
        m.tube(wreath(a),wreath(b),.045,.045,gold,6)
    m.tube(fig(1.0,-.12,1.55),fig(1.0,-.12,3.24),.038,.038,gold,8)
    for k in (-1,0,1):
        m.tube(fig(1,-.12,3.15),fig(1+k*.14,-.12,3.43-abs(k)*.08),
               .047,.012,gold,6)

    # Feathered wings. Each feather has a raised midrib and two folded faces.
    for sign in (-1,1):
        root = fig(sign*.22,.17,2.19)
        elbow = fig(sign*.69,.34,2.95)
        tip = fig(sign*1.60,.46,3.40)
        m.tube(root,elbow,.15,.13,bronze)
        m.tube(elbow,tip,.13,.055,bronze_hi)
        m.tri(root,elbow,tip,bronze)
        for i in range(11):
            t = i/10
            a = root.lerp(elbow,t)
            end = fig(sign*(.47+1.16*t),.46+.10*t,1.67+1.73*t)
            middle = a.lerp(end,.55)+Vector((sign*.08,-.065,0))
            tangent = (end-a).normalized()
            side = Vector((tangent.z,0,-tangent.x))*.085
            ridge = middle+Vector((0,-.04,0))
            m.tri(a,middle-side,ridge,bronze_hi)
            m.tri(middle-side,end,ridge,bronze)
            m.tri(a,ridge,middle+side,bronze)
            m.tri(ridge,end,middle+side,bronze_dark)
            m.tri(ridge,middle-side,a,bronze_hi)
            m.tri(ridge,end,middle-side,bronze)
            m.tri(middle+side,ridge,a,bronze)
            m.tri(middle+side,end,ridge,bronze_dark)

    mesh = bpy.data.meshes.new("Dewey crown • triangles")
    mesh.from_pydata(m.vertices, [], m.faces)
    mesh.update()
    # Pack distinct shaded swatches into 128 x 128 pixels. UVs sample the
    # center of each 4x4 swatch, avoiding interpolation between colors.
    palette = list(dict.fromkeys(m.colors))
    if len(palette) > 1024:
        raise ValueError("Crown palette exceeds texture capacity")
    slots = {c:i for i,c in enumerate(palette)}
    pixels = [0.0,0.0,0.0,1.0] * (128*128)
    for color, index in slots.items():
        x,y = (index%32)*4,(index//32)*4
        for yy in range(y,y+4):
            for xx in range(x,x+4):
                offset = (yy*128+xx)*4
                pixels[offset:offset+4] = [color[0]/255,color[1]/255,color[2]/255,1.0]
    image = bpy.data.images.new("Dewey crown swatches", width=128, height=128, alpha=False)
    image.pixels.foreach_set(pixels)
    image.update()
    image.pack()
    uv = mesh.uv_layers.new(name="Swatches")
    coords = []
    for color in m.colors:
        index = slots[color]
        u,v = ((index%32)*4+2)/128, ((index//32)*4+2)/128
        coords.extend((u,v,u,v,u,v))
    uv.data.foreach_set("uv", coords)
    material = bpy.data.materials.new("Dewey crown • granite and bronze")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    shader = nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = .78
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = image
    texture.interpolation = 'Closest'
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    mesh.materials.append(material)
    obj = bpy.data.objects.new("Dewey Monument • repaired crown", mesh)
    bpy.context.collection.objects.link(obj)
    return obj
