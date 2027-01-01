"""Compile local surface and glazing maps from rectified survey measurements, offline."""
import cv2
import numpy as np
from draw import C, digest
from relief import read

SIZE = 512


def packed(rgb):
    r, g, b = np.clip(rgb, 0, 255).astype(int)
    return int((r << 16) + (g << 8) + b)


def materials(site, width, out, slot, across):
    key = site["key"]
    path = C / (key + "-wall.jpg")
    rng = np.random.default_rng(int(digest(path)[:16], 16))
    src = cv2.imread(str(path))[::-1, :, ::-1].astype(np.float32)
    eave, base = float(site["eave"]), float(site["ground"])
    axis = np.arange(SIZE, dtype=np.float32) + .5
    x, y = np.meshgrid(axis * (width/SIZE), axis * (eave/SIZE))
    # Reproject only to measure the wall. No people, signs, or street pixels on the masonry.
    ref = cv2.remap(src, ((x/width+.015)/1.03)*(src.shape[1]-1),
                    ((y-.08)/24.92)*(src.shape[0]-1), cv2.INTER_LINEAR,
                    borderMode=cv2.BORDER_REPLICATE)
    light = cv2.cvtColor(ref, cv2.COLOR_RGB2GRAY)

    def noise(nx, ny):
        a = rng.standard_normal((ny, nx), dtype=np.float32)
        return cv2.resize(a, (SIZE, SIZE), interpolation=cv2.INTER_CUBIC)

    # Reject skyline, fittings, glazed areas and clipped highlights for local albedo.
    valid = (light > np.percentile(light[y > base], 48)) & (light < 248)
    valid &= (ref.max(2)-ref.min(2) < 49) & (ref[:, :, 2] < ref[:, :, 0]+6)
    valid &= (y > base) & (y < eave-.3)
    exposure = np.median(light[valid]) if valid.any() else 180
    local = np.where(valid, np.clip(light-exposure, -40, 30), 0).astype(np.float32)
    wash = cv2.GaussianBlur(local, (0, 0), 5)
    pores = local-cv2.GaussianBlur(local, (0, 0), 1.5)
    palette = np.array(site["tint"], dtype=float)
    palette += .23*np.clip(exposure-187, -60, 30)
    if site["wall"] == "pink render":
        palette += [7, -9, -11]
    elif site["wall"] == "white plaster":
        palette = palette*.58 + 247*.42
    rain = np.clip(noise(168, 5)+noise(380, 14)*.46, 0, 2.6)
    albedo = (wash*.84 + pores*.60 + noise(9, 13)*5 + noise(105, 109)*3.6
              + noise(512, 512)*5.8 - rain*5)
    # Irregular limestone blocks and softened bevels, in metres.
    unit = .19 if site["masonry"] == "brick" else rng.uniform(.37, .51)
    course = (y+.003*noise(30, 30))/unit
    band = np.floor(course).astype(int)
    span = rng.uniform(2.0, 3.3, band.max()+1)
    block = x/(unit*span[band])+rng.random(len(span))[band]
    edge = np.minimum((block % 1)*span[band], course % 1)*unit
    mask = (y < base) if site["joints"] == "base" else float(site["joints"] == "all")
    albedo += mask*(rng.normal(0, 6, (len(span), int(block.max()+1)))[band, block.astype(int)]
                    - 33*np.exp(-edge/.019)+11*np.exp(-abs(edge-.052)/.018))
    albedo -= np.exp(-y/.78)*(58+rain*14) + 42*np.exp(-(eave-y)/.38)
    # Reflected upper elevations taken from the same street, flipped, warped and
    # attenuated. The bottom of the panorama is excluded even on the shop glass.
    opposite = cv2.imread(str(C / (across + "-wall.jpg")))[::-1, :, ::-1].astype(np.float32)
    reflection = cv2.remap(opposite, ((.93-x/width*.89+.002*noise(22, 18))*(opposite.shape[1]-1)).astype('f'),
        ((.20+.69*y/eave+.003*noise(17, 13))*(opposite.shape[0]-1)).astype('f'), cv2.INTER_LINEAR)
    glass = reflection*.5 + [18, 31, 41] + noise(180, 146)[:, :, None]*4
    glass += (y/eave)[:, :, None]*37
    # Recess shadows follow the measured openings. Use the sill neighbourhood
    # for foliage and a light, low-contrast fabric band for drawn shades.
    for i, row in enumerate(site["rows"]):
        row.update(blinds=[], cloth=[], pots=[])
        pitch = row["top"] - row["bottom"]
        sill = row["bottom"] + pitch*{"short": .24, "tall": .105}.get(row["shape"], .16)
        top = row["top"] - (.59 if i == len(site["rows"])-1 else .44)
        below = row["bottom"] - y
        if i == 0 or row["crown"] != "plain":
            albedo -= (below >= 0)*np.exp(-abs(below)/.19)*(56+rain*8)
        for u, w in zip(row["x"], row["w"], strict=True):
            # Bound computation to the local stone and glass rectangle.
            a = max(0, int(SIZE*(u-(w/2+.75)/width)))
            b = min(SIZE, int(SIZE*(u+(w/2+.75)/width))+1)
            sl = np.s_[:, a:b]
            dx = x[sl]-u*width
            dy = y[sl]-sill
            side = abs(dx)-w/2
            dist = np.maximum(side, np.maximum(-dy, y[sl]-top))
            runoff = np.exp(-abs(side-.04)/.13)*np.exp(-abs(dy)/.64)*(dy < 0)
            albedo[sl] -= 44*np.exp(-abs(dist)/.105)+runoff*(25+13*rain[sl])
            albedo[sl] -= (side < .18)*(dy < 0)*np.exp(-abs(dy)/.21)*42
            patch = (side < -.08) & (dy > .07) & (y[sl] < top)
            pixels = ref[sl][patch]
            rgb = np.median(pixels, axis=0) if len(pixels) else palette*.5
            strength = np.clip(rgb.mean()/max(exposure, 1), .25, 1.2)
            region = (side < .09) & (dy > -.1) & (y[sl] < top+.10)
            cloth = np.clip(rgb*1.24+36, 76, 234)
            # Vary curtain width independently on each side. Retain the reflected street.
            drape = (side < 0) & (side > -w*(np.where(dx<0,*rng.uniform(.01,.25,2))+.04*np.cos(2*dy)))
            folds = 1+.12*np.cos(dx*53)
            pane = glass[sl]*(.47+.69*strength)+.15*(rgb-rgb.mean())
            pane += (drape*folds)[:, :, None]*(cloth*.38)
            pane -= (np.exp(-abs(side)/.082)*32+np.exp(-abs(y[sl]-top)/.20)*43)[:, :, None]
            glass[sl][region] = pane[region]
            coverage = np.clip((strength-.84)*1.75, 0, .87)
            row["blinds"].append(float(coverage))
            row["cloth"].append(packed(cloth))
            leaves = ref[sl][(side < 0) & (dy > -.18) & (dy < .51)]
            green = (leaves[:, 1] > leaves[:, 0]*1.07) & (leaves[:, 1] > leaves[:, 2]*1.17)
            row["pots"].append(bool(len(green) and green.mean() > .072))
    for op in site["openings"]:
        left, right = op["left"]*width, op["right"]*width
        strip = (x > left) & (x < right) & (y > .48) & (y < base-.15)
        border = (np.minimum(x-left, right-x) < .18) | (y > base-.53)
        sample = ref[strip & border]
        op["enamel"] = 0
        if len(sample):
            # For painted joinery keep the measured hue only where it agrees
            # with the model class, to avoid treating a dark reflection as white.
            paint = np.median(sample, axis=0)
            if op["trim"] in ("black","charcoal","gray","white","cream") and np.ptp(paint)<30:
                if (paint.mean()>125) == (op["trim"] in ("white","cream")):
                    op["enamel"] = packed(paint*1.16)
            elif op["trim"] in ("red","green","blue") and paint.argmax()==["red","green","blue"].index(op["trim"]):
                op["enamel"] = packed(paint*1.28)
        if op["kind"] == "display":
            # A low-frequency interior, window highlights and spill from spotlights.
            bounds = (x >= left) & (x <= right) & (y < base)
            interior = cv2.GaussianBlur(ref, (0, 0), 2.2)
            lamps = np.exp(-((y-base+.93)/.074)**2)*np.maximum(0, np.cos((x-left)*4.6))**4
            glass[bounds] = (glass*.52+interior*.49+lamps[:, :, None]*[160, 139, 94])[bounds]
    wall = palette + albedo[:, :, None]*[.94, 1, 1.06]
    site["surface"] = slot+1
    for j, image in enumerate([wall, glass]):
        file = out/f"surface-{slot*2+j}.png"
        if not cv2.imwrite(str(file), np.clip(image[::-1, :, ::-1], 0, 255).astype('uint8')):
            raise IOError(file)


def generate(data, folder):
    survey = {s["key"]: s for s in read("manifest.json")["sites"]}
    directions = {k: np.subtract(s["right"], s["left"]) for k, s in survey.items()}
    centres = {k: np.add(s["right"], s["left"])*.5 for k, s in survey.items()}
    for slot, site in enumerate(data["sites"]):
        key = site["key"]
        facing = [k for k in survey if directions[k] @ directions[key] < 0]
        across = min(facing, key=lambda k: np.linalg.norm(centres[k]-centres[key]))
        materials(site, survey[key]["width"], folder, slot, across)
    return data
