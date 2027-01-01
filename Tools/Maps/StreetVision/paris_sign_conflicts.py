"""Flag possible photo-sign / neighboring mapped-business conflicts.

This is a review aid, not a correction pass. Distances are in the game's local
metres. A matching OSM point can be misplaced or refer to a chain, so every
result is ambiguous. The input package and source journals are never modified.

Usage: python3 Tools/Maps/StreetVision/paris_sign_conflicts.py Build/StreetVisionParis/rehearsal --output Build/StreetVisionParis/rehearsal/sign-conflicts.json
"""
import argparse
from collections import Counter, defaultdict
import gzip
import json
import math
from pathlib import Path
import re
import sys
import unicodedata

ROOT = Path(__file__).resolve().parents[3]
INPUT = ROOT / "Build/inputs/StreetVisionParis"
SHOPS = ROOT / "Build/inputs/CityLife/shops5.gz"
R = 6378137 * math.cos(math.radians(48.859))
Z = math.asinh(math.tan(math.radians(48.859)))
# Generic trade labels do not identify a particular business. A short or
# generic first word also makes prefix matches especially unreliable.
GENERIC = set("""
alimentation alimentation generale alimentation asiatique alimentation bio
ambulance antiquites agence assurance atelier au aux bakery banque bar barber
barber shop beauty boucher boucherie boulanger boulangerie boulangerie patisserie
brasserie bureau cafe cafe restaurant cafe bar cafe tabac caves centre
charcuterie chaussure chemist chocolat cinema clinique coiffage coiffeur coiffure
commerce cosmetics cremerie cuisine dai deli dental depannage docteur droguerie
epicerie esthetique farmacia pharmacie fast food fleurs fleuriste food garage
glaces hotel indien indienne india italian italien japonaise japonais jeweller
jouets kebab kebap kiosque laverie librairie lingerie magasin market menu metro
mutuelle opticien optique pain parapharmacie patisserie pharmacie pressing
restaurant restaurants resto salon services shop shoes snacks snack soin
st salon sushi tabac taxi telecom theatre the traiteur travel veterinary
veterinaire vet wine
""".split())


def records(path):
    with path.open(encoding="utf-8") as f:
        for line in f:
            if line.strip():
                yield json.loads(line)


def words(text):
    text = unicodedata.normalize("NFKD", str(text).casefold().replace("œ", "oe").replace("æ", "ae"))
    text = "".join(c for c in text if not unicodedata.combining(c))
    return tuple(re.findall(r"[^\W_]+", text, flags=re.UNICODE))


def distinctive(tokens):
    return bool(tokens and sum(map(len, tokens)) >= 4 and
                any(len(t) >= 4 and t not in GENERIC and not t.isdigit() for t in tokens))


def xy(lon, lat):
    return (4088 + R * math.radians(lon-2.326),
            4088 + R * (math.asinh(math.tan(math.radians(lat)))-Z))


def dist_to_segment(p, a, b):
    dx, dz = b[0]-a[0], b[1]-a[1]
    den = dx*dx+dz*dz
    t = max(0., min(1., ((p[0]-a[0])*dx+(p[1]-a[1])*dz)/den)) if den else 0.
    return math.hypot(p[0]-a[0]-t*dx, p[1]-a[1]-t*dz)


def segment_gap(a, b, c, d):
    def cross(p, q, r):
        return (q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0])
    ab_c, ab_d = cross(a, b, c), cross(a, b, d)
    cd_a, cd_b = cross(c, d, a), cross(c, d, b)
    if ab_c*ab_d < 0 and cd_a*cd_b < 0:
        return 0.
    return min(dist_to_segment(a, c, d), dist_to_segment(b, c, d),
               dist_to_segment(c, a, b), dist_to_segment(d, a, b))


def point_on_wall(s, t):
    a, b = s["left"], s["right"]
    return (a[0]+t*(b[0]-a[0]), a[1]+t*(b[1]-a[1]))


def pins():
    with gzip.open(SHOPS, "rt", encoding="utf-8") as f:
        result = {}
        for e in json.load(f)["elements"]:
            p = e.get("center", e)
            if "lon" in p and "lat" in p and e.get("tags", {}).get("name"):
                ref = f"https://www.openstreetmap.org/{e['type']}/{e['id']}"
                result[ref] = xy(p["lon"], p["lat"])
        return result


def audit(folder, radius):
    signs = {}
    totals = Counter()
    for row in records(folder / "ParisStreetVision.jsonl"):
        ops = []
        for i, op in enumerate(row.get("openings", [])):
            if op.get("signSource") not in ("photo", "detail") or not op.get("inscription"):
                continue
            tokens = words(op["inscription"])
            totals["photo_or_detail_signs"] += 1
            if not distinctive(tokens):
                totals["generic_or_short_skipped"] += 1
                continue
            ops.append((i, op, tokens))
        if ops:
            signs[row["key"]] = (row, ops)

    locations = pins()
    target = {}
    named = defaultdict(list)
    for file in ("inventory_paris.jsonl", "inventory_world.jsonl"):
        for s in records(INPUT / file):
            key = s["key"]
            if key in signs:
                target[key] = s
            for place in s.get("places", []):
                ref = place.get("source")
                name = words(place.get("text", ""))
                if place.get("match") != "inside" or ref not in locations or not distinctive(name):
                    continue
                # Index exact names and up to three leading tokens. This finds
                # e.g. Fame / Fame La Maison de la Danse without fuzzy guessing.
                for count in range(1, min(3, len(name))+1):
                    prefix = name[:count]
                    if distinctive(prefix):
                        named[prefix].append((key, s["arr"], s.get("source_map"),
                            s.get("building"), s.get("piece"), place["text"], ref,
                            locations[ref], s["left"], s["right"]))
                if len(name)>3:
                    named[name].append((key, s["arr"], s.get("source_map"),
                        s.get("building"), s.get("piece"), place["text"], ref,
                        locations[ref], s["left"], s["right"]))
    # The original pilot inventory uses the same geometry convention.
    original = ROOT / "Build/StreetVision/sites.json"
    if original.exists():
        for s in json.loads(original.read_text(encoding="utf-8")):
            key = f"p5-{s['seed']}-{s['edge']}"
            if key in signs and key not in target:
                target[key] = dict(s, key=key, arr=6, source_map="5.city",
                                   building=f"original-{s['seed']}", piece=0)

    conflicts = []
    district = defaultdict(Counter)
    for key, (row, ops) in signs.items():
        s = target.get(key)
        if not s or not s.get("left") or not s.get("right"):
            totals["missing_target_geometry"] += len(ops)
            continue
        part = (s.get("source_map"), s.get("building"), s.get("piece"))
        own = {words(p.get("text", "")) for p in s.get("places", []) if p.get("match") == "inside"}
        arr = str(s["arr"])
        for i, op, tokens in ops:
            # A name already mapped to this wall is not a cross-wall conflict.
            if any(n == tokens or (len(n)>len(tokens) and n[:len(tokens)] == tokens) for n in own):
                totals["same_frontage_match"] += 1
                continue
            a, b = point_on_wall(s, op["left"]), point_on_wall(s, op["right"])
            candidates = {}
            for cand in named.get(tokens, []):
                other, other_arr, sm, building, piece, name, ref, p, l, r = cand
                if other == key:
                    continue
                gap = dist_to_segment(p, a, b)
                wallgap = dist_to_segment(p, l, r)
                frontage_gap = segment_gap(a, b, l, r)
                if gap > radius or wallgap > 14 or frontage_gap > radius:
                    continue
                same_part = part == (sm, building, piece)
                # One OSM point may be assigned to several sides of a shell.
                ident = ref, (sm, building, piece)
                value = dict(wall=other, name=name, source=ref,
                    distance_m=round(gap, 2), candidate_wall_distance_m=round(wallgap, 2),
                    frontage_gap_m=round(frontage_gap, 2),
                    same_part=same_part, match="exact" if words(name)==tokens else "name_prefix")
                if ident not in candidates or wallgap < candidates[ident][0]:
                    candidates[ident] = (wallgap, value)
            if not candidates:
                continue
            found = sorted((v for _, v in candidates.values()), key=lambda v: (v["distance_m"],
                v["candidate_wall_distance_m"], v["wall"]))
            conflicts.append(dict(key=key, opening=i, inscription=op["inscription"],
                sign_source=op["signSource"], arrondissement=s["arr"], address=row.get("address", ""),
                survey_job=row.get("surveyJob"), status="ambiguous", candidates=found[:5]))
            totals["ambiguous_signs"] += 1
            district[arr]["ambiguous_signs"] += 1
            totals["ambiguous_" + op["signSource"]] += 1
            if any(not v["same_part"] for v in found):
                totals["different_part_candidates"] += 1
            if any(v["match"] == "exact" for v in found):
                totals["exact_name_candidates"] += 1
    conflicts.sort(key=lambda x: (x["arrondissement"], x["key"], x["opening"]))
    return dict(method="Nearby mapped OSM names matching the full sign or its leading words. "
                       "Distances are from the mapped point to the rendered opening segment. "
                       "Every result is ambiguous, not a verified correction.",
                radius_m=radius, candidate_wall_limit_m=14, totals=dict(totals),
                arrondissements=dict(sorted(district.items(), key=lambda p: int(p[0]))),
                conflicts=conflicts)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--radius", type=float, default=10)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    if not 0 < args.radius <= 50:
        parser.error("--radius must be between 0 and 50 metres")
    report = audit(args.folder, args.radius)
    text = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.output:
        args.output.write_text(text, encoding="utf-8")
        print(json.dumps(report["totals"], ensure_ascii=False))
    else:
        sys.stdout.write(text)


if __name__ == "__main__":
    main()
