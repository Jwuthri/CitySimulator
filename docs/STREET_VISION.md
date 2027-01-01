# Street-level façade trial

The Paris region uses a baked procedural override on 16 mapped frontages along a 149 m section of Rue des Beaux-Arts. Open `Build/StreetVision/compare.html` after verification. Each frontage has a street view and a wide-angle view looking up, both derived from one source panorama. The player loads neither photos nor model weights.

## Reproduce the draw

Run `./Tools/Maps/StreetVision/run.sh` to replay the fixed draw through capture and verification. It starts local Splash only for missing predictions and stops only its own server. The viewer links each rectified model input and the GeoJSON (wall endpoints, camera location and parcel metadata). For individual stages, use the commands below.

Use the repository root. This pilot needs the Live Atlas Python environment (NumPy, SciPy, Pillow, Shapely, requests and opencv-python-headless), the Paris region and building index in StreamingAssets, and the CityLife OpenStreetMap caches roads5.gz and shops5.gz. Raw panoramas, wall strips and the national address file live under Build/inputs/StreetVision. Set up the local server in another terminal for uncached inference.

```sh
splash serve --model 'unsloth/Qwen4-35B-A3B-GGUF:UD-Q4_K_M' --offline \
  --host 127.0.0.1 --port 18637 --no-webui --max-memory 22G \
  --max-context 8K --gpu-share 75 --max-cache-disk 0
```

```sh
set -e
P="$PWD/Build/inputs/LiveAtlas/venv/bin/python"
S="$PWD/Tools/Maps/StreetVision"
D="$PWD/Build/StreetVision"
export PYTHONPATH="$PWD/Build/inputs/StreetVision/lib:$S"
for stage in draw prepare project infer emit
do
  "$P" "$S/$stage.py"
done
./Tools/mac.sh build
./Tools/mac.sh play --no-build --foreground -atlasQA -streetVisionQA \
  -screen-fullscreen 0 -screen-width 1440 -screen-height 960 -logFile "$D/player.log"
"$P" "$S/verify.py"
```

The seed 278290035499465 shuffles the longest eligible straight section per street in the local road snapshot. The first candidate with sufficient mapped frontage and continuous open panoramic coverage wins. Rue Olier had only two eligible fronts. Rue des Beaux-Arts passed. The draw excludes short or curved streets, map edges and the previous Place Vendôme study. Coverage is restricted to eligible street-facing walls. This sample says little about other street types.

The scripts target one trial at a time. Preserve the previous results and use fresh output and input folders for a different draw. Emitting replaces StreetVisionData.cs. The gallery's district label and photo credit refer to this trial. Check the source licence, attribution and district before publishing a different draw. Network snapshots can change. Keep the original hashes and responses for comparison.

## What the measurements mean

1. A mapped footprint supplies the wall endpoints. The closest camera along the street supplies a 360° image. Straight lines refine camera orientation against the road and vertical axes. Position comes from the panorama GPS with a 2.5 m camera height assumption. A 25 m vertical wall projection provides the model input.
2. Splash sends one local structured vision request per wall. The original response is saved alongside parsed fields in predictions. Replays reuse matches by image digest and model. Counts and materials are predictions. Contrast within each bay adjusts spacing. Storey heights, trim and individual details are procedural. Side and rear elevations are shells. The street pass also suppresses some synthetic boulevard furniture in a narrow corridor.
3. Address points come from the Base Adresse Nationale. Only points inside a footprint produce an in-game address fallback. Overture building names and OSM businesses are separate fields. A business sign is placed by a rule and may occupy the wrong bay. Building names, occupants and entrances cannot be established by a parcel match alone.
4. The player checks the 16 building meshes at three detail levels and records its camera for each frame. Verification compares emitted data, original replies, image hashes, player poses, dimensions and coverage. Pose agreement confirms the player reproduced the requested virtual camera. It does not establish GPS accuracy or façade fidelity.

See Assets/StreamingAssets/Regions/NOTICE.txt for source credits. The inputs are from Immergis pour la Ville de Paris via Panoramax (5 May 2025), Base Adresse Nationale and © OpenStreetMap contributors.

## Comparing the three models

Open `Build/StreetVision/Models/compare.html`. The 16 addresses and two angles come from the original draw. The first column shows a perspective projection of the real panorama. Each other column is an independent launch of the same signed player. The labels on the shops come from the same local map snapshot across all three variants.

- The control reuses the saved Qwen4 35B responses. The local Muse Glimmer 1.5 30B run used the same Splash endpoint, temperature zero and structured schema. Splash maps the requested reasoning level to low for Muse. Two first attempts reached 750 tokens. Only truncated outputs were retried locally with 4096 tokens. The original cutoff responses are retained.
- GPT-6 Luna used OpenAI Responses with low reasoning, 4096 output tokens available and storage disabled. All 16 requests used the same wall image bytes, width, prompt and schema as the local models. There were no API retries. Different tokenizers, vision encoders, decoding settings and machine load limit timing comparisons.
- Model predictions feed the original spacing and height functions. The optional `-streetVisionTrial` argument works only inside the survey capture. It loads the predicted fields from trial.json before loading the region. Ordinary gameplay keeps the original baked data.
- `Models/review.json` contains independent visual estimates from the real photos for 12 readable frontages. The four less clear boundaries are excluded from these counts. The render and prediction code never reads these estimates. The summary records exact hits in the order of floors, bays, shutter presence, both counts, and all three. These checks do not measure materials, exact door placement or architectural accuracy.

Run `Tools/Maps/StreetVision/capture-models.sh` to replay all three saved sets. This command uses no inference services. Use `--no-build` for an existing signed player with the trial loader. The verifier checks the raw model responses, photo and crop hashes, every field read back from the player, per-frame pose and original field of view. To regenerate the gallery from captures, use `trials.py gallery` in the environment above.

For the original Muse run use `trials.py muse` with the locally installed `meta-models/Muse-Glimmer-1.5-30B-GGUF:INT4-Q4_K` on Splash port 18637 and a 26G memory limit. It skips completed records. `luna.py` is a separate, explicitly paid step. It reserves each input before sending, keeps the public crop and width as the only site-specific inputs, and will skip previously sent requests. The approved requests for this trial have already been sent.

## Façade depth and floor-specific trials

The comparison in `Build/StreetVision/Relief/compare.html` uses the 16 Rue des Beaux-Arts wall strips and the same 32 camera views. Both controls are captured again in the same player as the new meshes. The gallery also links to the original game images from the previous experiment. It includes two distinct tests.

- **Same predictions** replays both saved sets of building-level measurements. The old geometry uses one model-wide window pattern per façade. The new path searches the image for local window width, position and cornice gradients. It groups storefronts across upper bays, uses painted surfaces and stone piers to separate openings, and estimates the stone tint. The model's floor count stays fixed. The changes include the automatic local fitting stage.
- **New floor survey** is available for models with a complete second survey. It keeps the original building material and roof prior, while predicting a separate set of window axes, shutters, crown type, rail type and balcony endpoints for each floor. Ground openings receive independent extents and types. No reference counts, address-specific geometry, edited model replies or photo textures are used.

`StreetVisionRelief.cs` builds masonry and inset joinery at the highest two detail levels. The nearest mesh adds side returns, individual shutters, displays, projecting ironwork, shop signs and ornament. The distant mesh retains the building shell. The QA loader is opt-in and the normal map still uses its original baked survey.

To replay offline, run `Tools/Maps/StreetVision/capture-relief.sh` from the project root. Use `--no-build` only with a signed player that already includes BuildRelief. The script reads the saved model files, reserves the shared player, and checks the assembly, loaded data, controls, photos and poses. It never sends requests. The gallery can be rebuilt independently with `relief.py gallery` in the Python environment described above.

The local second survey is `elevations.py muse` using the same offline Splash model, port and environment as the previous Muse run. The optional Luna survey is a separate paid command and writes its own request markers under Relief. No paid inference is part of the build, viewer or game.

## Matched floor surveys and material study

Open `Build/StreetVision/FloorSurvey/compare.html`. Compare models shows the original panorama perspective, local Muse Glimmer 1.5 and GPT-6 Luna. Select a single model to compare the two finishes against the same street photo. Change address or view and zoom into the same area in all three panels. GPS, camera height, field of view and orientation use the original automatic fit. Small errors in building boundaries or the panorama pose can still move the entire façade.

The 16 floor surveys use the same rectified input hashes, widths and structured fields. Each model retains its own earlier roof and material description. No hand edits or address-specific rules enter either reconstruction. The pre-existing visual review covers 12 readable façades. The report compares upper-floor count, the unique most frequent number of windows per floor and shutters on any upper floor. Ties in the window count are treated as misses. This check says little about door placement, colours, ornament or geometry hidden by vehicles.

`finish.py` measures stone colour and local contrast, suppresses clipped highlights and synthesizes masonry, mortar, weathering and sill shading in metric wall coordinates. The glass map uses a static reflection from the nearest opposing survey plus curtain and shop colours. Window brightness drives blind coverage. A green patch near a sill can trigger an illustrative planter. Shutter hinge angles, wiring and plaque placement are procedural. Occlusions, reflections and misregistered windows can fool these heuristics. The maps only cover masonry and glass, with the joinery and ironwork built separately. They are diffuse colour maps with the game's glass shading and dynamic lighting. There is no measured roughness or view-correct reflection.

### Replaying the comparison offline

Run from the repository root with the original caches and both completed survey sets. Preserve an existing result by moving its `FloorSurvey` test directory aside before a full new capture. The benchmark refuses to replace existing player logs.

```sh
P="$PWD/Build/inputs/LiveAtlas/venv/bin/python"
S="$PWD/Tools/Maps/StreetVision"
export PYTHONPATH="$PWD/Build/inputs/StreetVision/lib:$S"
"$P" "$S/floor_bench.py"
"$P" "$S/floor_report.py"
```

The runner reserves the shared Mac player, reuses a current signed build or invokes `./Tools/mac.sh build`, and launches every variant with `./Tools/mac.sh play`. Each launch reads a separate local trial. The normal map retains its baked survey. The material test uses two 512 × 512 mipmapped RGBA layers per frontage in the existing texture array. The 16 pairs occupy roughly 43 MiB before temporary upload buffers. For a larger deployment, page nearby textures by district, use shared finishes at medium distance, and keep far shells. No model runs while the game draws a frame.

### Interpreting the frame times

- Compare `muse-before` with `muse` and `luna-before` with `luna` for the geometry change. Each pair uses the same saved building-wide answers. The renderer changes several things at once, so the difference includes shading, overdraw and mesh layout.
- Compare `*-rows` with `*-finish` for materials and extra fittings with floor predictions held fixed. The texture maps replace many separate joint and curtain quads.
- Each variant runs twice in separate processes with reversed ordering. The player pauses the simulation, disables pacing and VSync, then samples 120 end-of-frame intervals per street camera after warming up for 240 frames on the first view and 60 on subsequent views. Screenshots are captured after timing. The two launches give 3,840 frames per variant. FPS is 1,000 divided by mean frame time in milliseconds. The 95th percentile and external workload samples are included in `results.json`.
- Mesh counts sum all 16 buildings at a single level of detail. A given frame sees only part of the street. These timings cover settled camera views in central Paris. They exclude startup, simulation under load, streaming between districts and a whole city with detailed façades.
