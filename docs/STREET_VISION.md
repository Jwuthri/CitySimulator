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
