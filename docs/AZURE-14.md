# Azure 14 · Building on a bend

## Draw and review a row

Choose **Homes → Multi** and drag between two curb dots on a curved road. Use medium density to see fitted apartment fronts. When the drag has exact endpoints the survey follows ascending street stations so reversing the drag gives the same proposed divisions. The free, taken and blocked marks sample the curb. The quote checks the full footprint, including protected ground and neighbouring titles.

Select a title in the review to see the entrance threshold, pedestrian route, a usable parking turn when available, side boundaries and the connection to the street network. The utility line turns red when the street lacks a connection or spare power or water for that opening. The permit forecast still accounts for the other applications in the row.

The gold shape shows the measured remainder. Use the remainder button to cycle between multiple gaps. The four actions depend on the available space.

| Action | Effect |
| --- | --- |
| Taper | Fits the remaining arc with a single surveyed plot. It can reduce the depth in one-metre increments to keep a clear entrance. Unlock fixed widths first. |
| Return | Pick an adjoining street to continue around the corner. An occupied property stays in place. |
| Passage | Reserves a 1.5 m public walk on the existing 4 m path grid. A proposal can contain one passage. Both the path and its setback must fit. |
| Plant bank | Adds shrubs on clear planting cells inside the wedge at $6 each. The plan excludes sites that another title or its parking could occupy. |

A narrow or obstructed gap can stay open. Review the price, use **Undo** to reverse a proposal change, then buy the row. To build in stages, draw to the intended boundary, buy the first titles and start the next run from the purchased edge.

## Edited ground

The street and doors stay at the road datum. An edited cell originally on plain ground can be levelled by up to 2 m when its neighbours are dry, stable and clear of infrastructure. The earthwork uses 16 m cells. Each affected cell is charged once, including where two titles cross the same cell. Each cut or fill costs $120 plus $2 per cubic metre for cutting or $3 for filling. The review shows the combined volume and fee before purchase. Runoff sources, protected land and unsuitable grades block the work. The rear retaining strip is omitted on parking sites. Undo restores the saved grades.

## Architecture

Close and distant views share the same family and entrance. Curved apartment bays use the street station and income group for family selection, then use the address for window rhythm, rails and accents. Compatible roofs receive a recessed stair hall when the clearance disc fits. The hall changes the silhouette without adding rentable space. The studio uses the surveyed outline and shows the selected model or the reason for a local design.

A house module can contain both a roof and walls. At load time the model bank checks triangles under each marker. Wall supports are sampled across their usable span. Flat deck equipment requires support at all four corners. The attachment pass checks exposed sides, entrances, low sills, custom glazing, parking and the space left for the selected detail. The close mesh carries fine rails and planting. The distant fitted bays keep slabs and handrails.

Mapped buildings, regional architecture, historic lots and retained shells keep their own paths. The shared tools do not replace Paris architecture or transit data. Fire stations, treatment plants and non-gas generators retain purpose-built designs.

## Reproduce the checks

Use the shared app. Start at the repository root.

```sh
mkdir -p Build/Azure14
./Tools/mac.sh build
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -azure14QA -logFile "$PWD/Build/Azure14/bend.log"
```

The player test runs on temporary cities and writes captures and CSVs to the width folder. In `Houses.csv` and `OriginalHouses.csv`, detail 0 is near and 1 is far. The former contains current Port Azure house kits. The latter replays the 16 addresses that offered façade markers in the [earlier survey](../Build/Azure9/visual/SurveyModels.csv). It uses the original seeds and module layouts with standard bay dimensions. It does not replace today’s local houses or change a save. Positions and widths are local unscaled module metres. A missing roof intersection is recorded as NaN. A door gap of 99 marks a side without a ground entry. The survey reports generated geometry before occlusion. The disabled-library case checks the local fallback with the model selector switched off. The optional isolated model test is documented in [Azure 13](AZURE-13.md).

Additional player switches include `-surveyQA` for the street, `-worksDeskQA` for the straight terrace and runoff, `-renewalQA -cityRollout -generatedQA` for city starts and `-metroQA -azure13Metro` for Paris stations.
