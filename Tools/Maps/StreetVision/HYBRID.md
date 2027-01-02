# Rue des Beaux-Arts material pilot

This offline QA comparison uses the 16 original StreetVision sites and their calibrated, locally cached Panoramax images. It requires the corresponding citywide Paris package to already be installed. The normal game does not load the experiment. Run from the project root with the Mac player and editor idle.

```sh
export PYTHONPATH=Build/inputs/StreetVision/lib:Tools/Maps/StreetVision
python_bin=Build/inputs/LiveAtlas/venv/bin/python
scripts=Tools/Maps/StreetVision
"$python_bin" "$scripts/hybrid_sources.py"
"$python_bin" "$scripts/hybrid_materials.py"
"$python_bin" "$scripts/hybrid_bench.py" build
"$python_bin" "$scripts/hybrid_bench.py" current projection hybrid hybrid-2 projection-2 current-2
"$python_bin" "$scripts/hybrid_report.py" -2
```

Each invocation replaces the corresponding local pilot outputs. Open `Build/StreetVision/Hybrid/compare.html` in place. The reference photos live in the parent folder. The 512² textures in `Build/inputs/StreetVision/Hybrid` are separate inputs for a flagged QA process. No inference or remote calls are required.

The runner uses the official app and checks its assembly and Paris package. Each camera gets at least 96 ready frames. Each daytime street camera contributes 120 measured frame intervals in each pass. The first pass also saves images outside the timed sections. The second pass reverses mode order, omits image capture and samples process RSS at roughly 10 Hz. The player is uncapped with simulation paused. Texture setup is synchronous before timing. Memory for the added texture array includes mipmaps and is distinct from Unity allocator statistics. Process RSS includes other resources and can vary across launches.

A separate camera is withheld from the material fit for each target wall. The geometry and adjacent buildings may use that camera. A saved pose matching a replay is not a guarantee of absolute georegistration. The flat control intentionally reveals occlusion and parallax errors. Street-level blur and foreground rejection are approximate. Use the original photo attribution and review privacy, occlusion and licensing before distribution. This pilot has no citywide streaming system.

## Refined hybrid pilot

Keep the original outputs in place. The second pilot verifies the frozen 32 texture hashes, all references and the exact original route, then writes to the separate `Hybrid/Refined` results folder. It requires Pillow with DDS encoding, OpenCV, SciPy, numpy and psutil in the existing environment.

```sh
"$python_bin" "$scripts/hybrid_align.py"
"$python_bin" "$scripts/hybrid_pages.py"
"$python_bin" "$scripts/hybrid_replay.py" build refined original original-2 refined-2
"$python_bin" "$scripts/hybrid_compare.py"
```

The primary photographs and evaluation cameras stay fixed. The optimizer fits a translation and rotation for each candidate secondary camera from robust point correspondences and checks image agreement on the wall. These are relative estimates. Residual map and lens errors are still possible. Rejecting a wall pair preserves the primary. Nearby images withheld from the original per-wall fit remain withheld.

Mismatched, bright or saturated street patches and likely sky or foliage lose their contribution. For pixels without support the material builder substitutes a smoothed upper wall sample and reflected glazing. This is an estimate, not recovery of the hidden scene. Photographic fascia candidates are selected by connected components and geometry. No OCR, address-based exceptions or per-site edits are used. Uncertain signs retain the existing game treatment. A photograph on an adjacent bay, a partial word or a different business date can still be misleading.

In the flagged player, two 1024² BC1 pages hold the distant stone and glass atlases. Each of the 16 walls receives 248² useful texels plus padding. Two pages hold the sign sheets. Four pairs of 1024² pages hold nearby masonry and glazing, selected at each camera transition by point-to-segment distance within 28 m. The vertex shader maps each wall to a fallback or resident pair. The pool stays fixed. The measured allocation is for the final texture array, separate from transient staging textures, the disk cache, and whole-process RSS. Loading is synchronous between test poses. Transition timings include CPU read and submission, not GPU completion. The timed samples measure steady views after settling and do not establish hitch-free driving performance. Paging runs only in QA.

Open `Build/StreetVision/Hybrid/Refined/compare.html` in place. The three views share pan, zoom and coordinates. Shopfronts cycles through visible openings using the saved camera projection. Night uses the same daytime reference as the street shot.

## Geometry comparison

Keep the frozen reference images and improved hybrid cache in place. Run the fitted geometry and baseline in the same player under the exclusive Mac slot.

```sh
"$python_bin" "$scripts/hybrid_geometry.py"
"$python_bin" "$scripts/hybrid_replay.py" --geometry build refined fitted fitted-2 refined-2
"$python_bin" "$scripts/hybrid_compare.py" --geometry
"$python_bin" "$scripts/hybrid_validation.py"
```

Open `Build/StreetVision/Hybrid/Geometry/compare.html`. The rendering flag is only active inside the QA player. Neither the installed citywide package nor saved games receive these records. Each run checks the identical 36 texture files, atlas metadata, camera route, assembly and all 16 built mesh IDs. The first pass saves frames outside timing. The second pass reverses the mode order and samples process RSS. Triangle counts are sums of the largest observed frontage mesh per target wall in each pass. They exclude the base shells and the surrounding street.

The fitter uses the original calibrated panorama and the improved hybrid's registered wall image, never the per-wall held camera. The vertical image starts at the ground and is sampled at 42 pixels per mapped metre. Long horizontal lines give the residual slope. The skyline, gradients and existing floor count constrain a search over candidate floor divisions. Vertical-edge and glass contrast repeated across rows give bay axes. Paired edges locate jambs, sills, heads and storefronts. A row consensus limits drift from shadows. The renderer builds real inset panes, shutters, rails, balcony slabs, trim and roof-edge elements. Mesh parameters are stored in `fits.json`. The earlier pixel estimates in `measurements.json` use the bottom-left origin of the rectified image before the final row constraints.

Mapped footprint and eave height are fixed. Source proportions are scaled to this envelope. The back of the roof, depth of openings, brackets, occluded details and missing surfaces are estimates. The image test uses a 720 × 480 grayscale view and a ray-plane mask restricting the comparison to the upper part of the held-out wall. It reports the harmonic mean of bidirectional contour matches at two and four pixels. It is sensitive to lighting, camera calibration and occlusion. It cannot establish 3D accuracy.

## Multi-view feature validation

Run offline against the frozen photographs, camera calibration and refined tiles. This uses only the original local panoramas.

```sh
"$python_bin" "$scripts/hybrid_stereo.py"
"$python_bin" "$scripts/hybrid_features.py"
"$python_bin" "$scripts/test_hybrid_stereo.py"
"$python_bin" "$scripts/hybrid_replay.py" --stereo build refined fitted fitted-2 refined-2
"$python_bin" "$scripts/hybrid_compare.py" --stereo
```

Open `Build/StreetVision/Hybrid/Stereo/compare.html` in place. The saved other camera is excluded per target wall. Adjacent walls and pre-existing survey priors can share imagery. The two front and street views share a primary panorama. Night reuses the daylight street reference.

1. Rectify the primary and the original alternate list at 54 pixels per metre. Fit camera corrections from mutual SIFT matches with consensus and bounded pose refinement. Discard poorly aligned views. Track corners forward and backward and triangulate the closest points on the two rays. Exclude nearly parallel rays and separations above 45 mm. See `pairs.json` for coverage, rejected poses and counts. The point count includes repeated measurements.
2. Propose changes to survey openings using contrasts, jamb edges, curved lintels, sill heights, shutter slats, projecting rails and ledges. Require local agreement with an alternate view. Missing openings must have a corresponding column, clear piers and contrast in both images. The architectural labels come from geometric rules and can be wrong. The renderer retains existing rows, roofs, shop shapes, materials and any unconfirmed details.
3. For 3D proposals, check jamb coordinates from a point cluster against another panorama. Estimate signed surface offsets from nearby masonry using matched corner depths and a plane sweep. Require agreement from two pairs sharing the primary view and distinct secondary cameras. Clamp accepted depths to the renderer's return and trim clearance. Newly classified balconies use template depths unless independently measured. See `selection.json` for decisions and `fits.json` for the finished profiles.
4. Replay the same 64 shots for both modes and reverse their order on the timing-only pass. The comparison reports the prior upper-wall contour metric at both tolerances and a descriptive paired bootstrap interval over 16 walls. These views share a street, can be correlated and do not supply true metric depths. Avoid extrapolating the scores to citywide accuracy.
