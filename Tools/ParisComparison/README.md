# Immeuble Lavirotte, 29 avenue Rapp, Paris

Double-click **Compare.command** or run `./Tools/ParisComparison/build.sh --play` from the project root. This opens the Paris comparison in the regular Tidehaven player with the simulation paused. Opening Tidehaven normally starts the regular game. Viewing the designs is local and costs no API credits.

The opening **Photo to 3D** tab compares Luna, Sol and Local photo. The archived AI designs here are custom code for this one address. Their prices and triangle counts apply to the Paris study only. For a different building, use the [in-game photo editor](../../docs/GUIDE.md#street-names-and-photo-buildings). It turns bounded layout data into geometry.

## Which version should I use?

Start with **Sol** for a featured street or **Opus** for a recognizable building under 15,000 triangles. For ordinary streets, the game's original and local photo options use only 400 and 476 triangles at close range on this lot. Use the local version if a front elevation is enough and you can live with the objects in the photo. It preserves the actual surface colors and places the photo over recessed openings. None of the six generated buildings uses the photograph as a texture.

The **Guide** tab in the game has a clickable row for each model. Choose **OpenAI**, **Claude** or **All six** to compare. Select any building to orbit it, or press **C** to move between comparison and inspection. In 3D, press **P** for the source photograph, **H** to hide controls and **Esc** to quit. Drag to orbit and scroll to zoom. Use the six camera presets for repeatable views. Arrow keys change tabs in the gallery and cycle models without moving the camera in 3D. Press **1** for the original, **2** for the local import or **3–8** for the designs below.

| Key | Design | Total USD | Successful run USD | Close-up triangles | When to use it | What to check |
| --- | --- | ---: | ---: | ---: | --- | --- |
| 3 | GPT-6.3 Astra | 1.5359 | 1.5359 | 51,802 | Landmarks seen up close | Fine ironwork and carved entrance. Highest total cost here. |
| 5 | GPT-6.2 Sol | 0.3235 | 0.3235 | 72,939 | Detailed street views | Recognizable arch, balconies and door. Simplify the heaviest mesh before repeating it. |
| 4 | GPT-6 Luna | 0.0104 | 0.0104 | 61,756 | Inexpensive design drafts | Preserves the main arch but regularizes the windows. Still expensive in triangles. |
| 8 | Claude Opus 5.5 | 0.7271 | 0.2194 | 13,208 | Mid-distance facades | Distinctive dormers. The entrance looks flat up close. |
| 7 | Claude Sonnet 5.5 | 0.3301 | 0.0762 | 7,038 | Distant city blocks | Simplified windows and gaps in the upper arcade. |
| 6 | Claude Haiku 5.5 | 0.0163 | 0.0036 | 1,868 | Rough massing only | Missing entrance, open roof and excessive height. Needs repairs before use. |

These judgments cover one building. Inspect the Street and Entry views before approving a landmark. Check Angle and Roof before reusing a design across a neighborhood. The triangle count covers the single building at the closest detail level. The player does not include neighboring lots in this count. To budget for a whole city, also profile frame times at typical camera distances.

## How the trial worked

All six models received the same 1200 × 1600 photograph and the mapped polygon. The game uses a 26 m height and approximately 14 m frontage. Each model wrote Unity C# for the whole exterior. The rear, courtyard and unseen roof surfaces are guesses. The local importer used a manually selected wall and four corners, and inferred six rows and four bays.

The OpenAI designs came from high-effort coding sessions with project tools. The Claude designs came from direct API calls with a compact geometry interface. Each initial Claude request hit the 24,576-token cap without producing usable code. Each retry asked for a compact implementation at low effort. The Haiku retry disabled thinking. Sonnet and Opus used adaptive thinking. Integration fixes qualified Luna's math function, corrected Haiku's color helper and isolated Opus's drawing state for background workers. The geometry was left as generated.

Costs multiply recorded input, cached input and output tokens by standard rates from [OpenAI](https://developers.openai.com/api/docs/pricing/), [Opus](https://platform.claude.com/docs/en/models/opus-5-5/overview), [Sonnet](https://platform.claude.com/docs/en/models/sonnet-5-5/overview) and [Haiku](https://platform.claude.com/docs/en/models/haiku-5-5/overview). Total includes capped attempts. Successful run shows the session or call that produced the design. The estimates exclude integration and testing. Actual billing depends on the plan. Different tools, prompts and reasoning budgets limit comparisons between providers.

## Capture and verify

Run `./Tools/ParisComparison/build.sh` to update the single main build using `./Tools/mac.sh build` and run `./Tools/mac.sh maps -parisComparison`. Use `--capture` to capture from an already updated player. Use `--prepare-only` to check the photo and camera data.

Look in **Build/Paris-Comparison** for **PhotoMethods.png**, **AllModels.png**, **Guide.png** and the two labeled views **OpenAI.png** and **Claude.png**. The triptychs named **Front**, **Street**, **Angle**, **Roof**, **Entry** and **Bays** followed by **OpenAI** show Astra, Sol, Luna from left to right. Those ending in **Claude** show Opus, Sonnet, Haiku. The log **atlas.log** records the mesh counts, camera positions, field of view and lighting time.

The scripts live in Assets/Scripts/Mapped/ParisComparison. The photograph, camera settings, token counts with rates per million, and credits ship in Assets/StreamingAssets/ParisComparison. The first line of camera.txt is the lighting hour. The second lists photo corners in pixels from the upper left in bottom-left, bottom-right, top-right, top-left order. Each subsequent line gives a view name, eye distance out from the wall, lateral offset, eye height, aim height, vertical field of view, lateral aim offset and outward aim offset. Distances are in metres and the angle is in degrees.

## Credits

[Marc Baronnet's photograph, 12 August 2007](https://commons.wikimedia.org/wiki/File:Immeuble_Lavirotte_2007.jpg) and adaptations of the photograph are shared under [CC BY-SA 2.5](https://creativecommons.org/licenses/by-sa/2.5/). The local importer scales, crops, rectifies and projects the image. Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). See Credits.txt and the game's map data notice.
