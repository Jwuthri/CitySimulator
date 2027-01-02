"""Account for every wall still missing a photo-based layout. Offline only.

Run with the staged release folder and its combined input folder. A proposed
camera is a geometric lead, never a successful observation. No calls to models
or photo hosts, no edits to the release package or its survey evidence.
"""
import argparse
import csv
import json
from collections import Counter, defaultdict
from pathlib import Path


def read(path):
    return json.loads(path.read_text())


def rows(path):
    with path.open() as stream:
        for line in stream:
            yield json.loads(line)


def projected_options(base, missing, attempted):
    """Keep proposed exposures separate from previously tried camera pairs."""
    found = defaultdict(dict)
    plans = [
        *sorted((base / "extra_sphere").glob("schedule*.jsonl")),
        *sorted((base / "evening").glob("pin[0-9].jsonl")),
        base / "extra_tall/schedule.jsonl",
        *[base / "extra_sources" / (stem + ".jsonl") for stem in
          ("long_pinhole", "wider_sphere", "ground_pinhole", "etalab_planar",
           "osmfr_sphere", "osmfr_planar")],
    ]
    for path in plans:
        if not path.is_file():
            continue
        for group in rows(path):
            camera = group["source"]
            sid = camera["id"]
            for site in group["sites"]:
                key = site["key"]
                if key not in missing or sid in attempted.get(key, ()):
                    continue
                if camera["licence"] == "CC-BY-SA-4.0":
                    kind = "separate_catalogue"
                elif camera.get("projection") == "uncalibrated":
                    kind = "need_calibration"
                elif site.get("lower_only") or site.get("proposed_full") is False:
                    kind = "lower_only"
                elif camera.get("path") and (base / camera["path"]).is_file():
                    kind = "cached_candidate"
                else:
                    kind = "candidate"
                best = found[key].get(kind)
                score = float(site.get("score", 0))
                if best is None or (score, sid) < best:
                    found[key][kind] = (score, sid)
    return found


def write_plan(folder, result, coverage):
    gaps = result["stages"]
    options = result["proposed_leads"]
    original = result["initial_skip_without_attempt"]
    missing, eligible = result["missing"], result["eligible"]
    unaimed = gaps["no_survey_attempt"]
    no_lead = result["leads_by_stage"]["no_survey_attempt"]["none_in_checked_plans"]
    next_views = options["cached_candidate"] + options["candidate"]
    lines = [
        "# Closing the Paris photo coverage gap", "",
        "[Coverage map](compare.html#coverage) · [Missing walls with camera leads](missing-walls.csv) · [Audit counts](coverage-gaps.json)", "",
        f"Of {eligible:,} eligible street-facing walls, {result['complete']:,} have photo-based layouts. "
        f"The remaining {missing:,} include partial views. Even a perfect reconstruction of every attempted wall would cover "
        f"{eligible-unaimed:,} walls ({1-unaimed/eligible:.1%}). Getting further requires finding more viewpoints.", "",
        "## Where the remaining walls stopped", "",
        "| Last stage reached | Walls | What to try |", "|---|---:|---|",
        f"| No survey attempt | {unaimed:,} | Search a wider camera catalogue and schedule new street photography. |",
        f"| No usable projection | {gaps['screen_failed']:,} | Check camera pose, field of view and obstructions. |",
        f"| Image available without a usable layout | {gaps['screened_without_layout']:,} | Separate corners and adjacent façades. Check row visibility and building fit. |",
        f"| Lower floors measured | {gaps['lower_floors_only']:,} | Keep those rows and find another view of the upper floors. |", "",
        f"The initial search left {original['uncovered']:,} of the unattempted walls without a suitable camera match. "
        f"It classified {original['obstructed']:,} as obstructed and {original['partial']:,} as partly visible. "
        f"Size filters excluded {original['wide']:,} wide walls and {original['tall']:,} tall ones. "
        "The size exclusions can be revisited by projecting overlapping sections of a single measured wall.", "",
        "## Which photos to try first", "",
        f"1. Check {options['cached_candidate']:,} walls with a different proposed camera already on disk, then "
        f"{options['candidate']:,} with another proposed source. These {next_views:,} candidates still need projection, "
        "visibility and fit checks. Their number is not a forecast of successful layouts.",
        f"2. Test calibration on {options['need_calibration']:,} further leads. A separate CC-BY-SA-4.0 catalogue has "
        f"metadata leads for another {options['separate_catalogue']:,} walls. Confirm availability and reuse conditions before importing any images.",
        f"3. Plan new coverage for the {no_lead:,} walls with no attempt and no lead in the checked plans. "
        "Search other permitted collections first. Capture overlapping views from both directions and upward views where needed.",
        "4. Keep partial evidence separate. Project each view onto the same wall, mask occlusions, and combine only rows "
        "supported by a clear image. Leave unseen details marked as inferred. Keep authentic shop lettering tied to its own frontage and date.", "",
        "## Streets to investigate first", "",
        "Largest counts of unattempted walls without a lead among named streets. The counts refer to wall segments, not separate buildings.", "",
        "| District | Street | Walls |", "|---:|---|---:|",
    ]
    for r in result["streets_without_attempt_or_lead"][:12]:
        name = r["street"].replace("|", " ").replace("\n", " ")
        lines.append(f"| {r['arrondissement']} | {name} | {r['walls']:,} |")
    lines.extend(["", "## District totals", "",
                  "| District | Photo layouts | Lower floors | No attempt | Screen failed | No layout after screening | Eligible |",
                  "|---:|---:|---:|---:|---:|---:|---:|"])
    for n, c in sorted(result["by_district"].items()):
        district = coverage["arrondissements"][str(n)]
        if sum(c.values()) + district["compiled"] != district["edges"] or c["lower_floors_only"] != district.get("partial", 0):
            raise ValueError("District counts disagree " + str(n))
        lines.append(f"| {n} | {district['compiled']:,} | {c['lower_floors_only']:,} | {c['no_survey_attempt']:,} | "
                     f"{c['screen_failed']:,} | {c['screened_without_layout']:,} | {district['edges']:,} |")
    lines.extend(["", "## Reading the wall list", "",
                  "The CSV includes one record per missing layout, with wall midpoint coordinates and the best proposed camera ID in each category. "
                  "Filter by next_lead to avoid double counting. The rankings use geometric estimates. The list does not claim that every existing photo has been searched.", "",
                  "The source plans cover the expanded Panoramax searches, tall buildings, wider angles, and alternative camera catalogues. "
                  "No external requests or new model calls were used to create this audit."])
    (folder / "coverage-plan.md").write_text("\n".join(lines) + "\n")


def audit(folder, combined):
    sources = [Path(p) for p in read(combined / "combined.json")["sources"]]
    base = sources[0]
    totals = read(folder / "coverage.json")["totals"]
    layout = {r["key"]: r["basis"] for r in rows(folder / "constraints.jsonl")}
    retained = {r["key"]: r["reason"] for r in rows(folder / "retained.jsonl")}
    if set(retained).intersection(layout):
        raise ValueError("Retained wall also marked as updated")
    layout.update(dict.fromkeys(retained, "retained"))
    if len(layout) != totals["edges"] or Counter(layout.values()) != {
        "photo": totals["compiled"], "partial": totals["partial"],
        "inferred": totals["inferred"], "retained": totals["retained"],
    }:
        raise ValueError("Coverage mismatch")
    missing = {k for k, status in layout.items() if status != "photo"}
    skip = {r["key"]: r["reason"] for r in rows(base / "schedule.skipped.jsonl")}
    chosen = {r["key"] for r in rows(combined / "selection.jsonl") if r.get("geometry")}
    rejected = {r["key"]: r["reason"] for r in rows(folder / "direct/excluded.jsonl")}
    tried = defaultdict(set)
    screened, full_view, measured = set(), set(), set()
    flags = defaultdict(set)
    for source in sources:
        for r in rows(source / "photos.jsonl"):
            k = r["key"]
            tried[k].add(r["sid"])
            if r.get("primary_sid"):
                tried[k].add(r["primary_sid"])
            tried[k].update(s[0] for s in r.get("alternate_attempts", []))
            if r["status"] == "ok":
                screened.add(k)
                if r.get("extent") != "lower":
                    full_view.add(k)
            else:
                flags[k].add(r.get("reason", "failed"))
        for r in rows(source / "luna/predictions.jsonl"):
            if r.get("line") and r["line"] != "X":
                measured.add(r["key"])
        if (source / "review/predictions.jsonl").exists():
            for r in rows(source / "review/predictions.jsonl"):
                if not r.get("line"):
                    continue
                review = json.loads(r["line"])
                if review["plane"] != "single":
                    flags[r["key"]].add(review["plane"])
    leads = projected_options(base, missing, tried)
    outcomes = Counter()
    excluded = Counter()
    untapped = Counter()
    options = Counter()
    district = defaultdict(Counter)
    counts = defaultdict(Counter)
    streets = Counter()
    unscreened = Counter()
    priorities = ("cached_candidate", "candidate", "need_calibration", "separate_catalogue", "lower_only")
    seen = set()
    out = folder / "missing-walls.csv"
    with out.with_suffix(".tmp").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(("wall_id", "arrondissement", "street", "longitude", "latitude",
                         "width_m", "game_height_m", "rendering", "stage", "reason",
                         "initial_skip", "retention_rule", "evidence_flags", "attempted_cameras",
                         "next_lead", *[s + "_id" for s in priorities]))
        for inventory in ("inventory_paris.jsonl", "inventory_world.jsonl"):
            for site in rows(base / inventory):
                k = site["key"]
                if k not in missing:
                    continue
                if k in seen:
                    raise ValueError("Duplicate inventory key " + k)
                seen.add(k)
                reason = skip.get(k, "")
                if k not in tried:
                    stage = "no_survey_attempt"
                    reason = reason or "not_scheduled"
                    untapped[reason] += 1
                elif k not in screened:
                    stage = "screen_failed"
                    reason = next((z for z in ("partial", "unclear", "weak_detail", "projection")
                                   if z in flags[k]), "other")
                    unscreened[reason] += 1
                elif layout[k] == "partial":
                    stage = "lower_floors_only"
                    reason = "partial_layout"
                else:
                    stage = "screened_without_layout"
                    if k in retained:
                        reason = "renderer_" + retained[k]
                    elif k in chosen:
                        reason = "fit_" + rejected.get(k, "envelope")
                    elif k not in full_view:
                        reason = "lower_view_only"
                    elif k not in measured:
                        reason = "no_reliable_rows"
                    else:
                        reason = "review_or_fit"
                    excluded[reason] += 1
                possible = leads.get(k, {})
                choice = next((s for s in priorities if s in possible), "none_in_checked_plans")
                outcomes[stage] += 1
                district[site["arr"]][stage] += 1
                counts[stage][choice] += 1
                options[choice] += 1
                street = site["street"] or ""
                if street and k not in tried and choice == "none_in_checked_plans":
                    streets[site["arr"], street] += 1
                if street.lstrip().startswith(("=", "@", "+", "-")):
                    street = "'" + street
                writer.writerow((k, site["arr"], street, *[round(c, 7) for c in site["location"]],
                                 round(site["width"], 2), round(site["h"], 2), layout[k],
                                 stage, reason, skip.get(k, ""), retained.get(k, ""),
                                 "|".join(sorted(flags.get(k, ()))), len(tried.get(k, ())), choice,
                                 *[possible.get(s, (0, ""))[1] for s in priorities]))
    if seen != missing or sum(outcomes.values()) + totals["compiled"] != totals["edges"]:
        raise ValueError("One row per missing wall required")
    out.with_suffix(".tmp").replace(out)
    result = dict(eligible=totals["edges"], complete=totals["compiled"], missing=len(seen),
                  stages=outcomes, initial_skip_without_attempt=untapped,
                  screen_failure=unscreened, screened_without_layout=excluded,
                  proposed_leads=options, leads_by_stage=counts, by_district=district,
                  streets_without_attempt_or_lead=[
                      dict(arrondissement=n, street=name, walls=v)
                      for (n, name), v in streets.most_common(30)],
                  limitations=[
                      "Counts describe wall segments, including walls the renderer currently retains.",
                      "Initial skip codes describe the first camera search only.",
                      "A single wall can have several failed views. Screen failures use the first match among partial, unclear, weak detail and projection.",
                      "Camera proposals are geometry matches only. Availability, rights, calibration, visibility and review still require checking.",
                      "Each wall contributes to one lead category, in CSV column order. A cached image is not proof of a visible facade.",
                      "The separate catalogue contains CC-BY-SA-4.0 metadata only. Its photos were not imported.",
                  ])
    (folder / "coverage-gaps.json").write_text(json.dumps(result, ensure_ascii=False, indent=2))
    write_plan(folder, result, read(folder / "coverage.json"))
    print(json.dumps({k: v for k, v in result.items() if k not in
          ("by_district", "limitations", "streets_without_attempt_or_lead")}, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("combined", type=Path)
    args = parser.parse_args()
    audit(args.folder, args.combined)
