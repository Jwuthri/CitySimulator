# Port Azure · Player tools and walking tour

[Explore the captured scenes](../Tools/street-review.html#Explore) · [Back to the player guide](GUIDE.md)

## Get started

Press **Esc** with the map selected. The City tab offers **Walking tour** and **Local styles** in editable cities. The Settings tab opens **Shortcuts, lessons & audio**. You can also search for these actions with **⌘ K**. The city pauses while you browse these panels.

| What you want to do | How to do it |
| --- | --- |
| Learn a tool | Choose **Guided lessons** and **Try on map** or **Replay**. The first-use card closes after successful construction. Its × dismisses it. Reset lessons to bring them all back. |
| Build a curved street | Press **R** by default. Choose clear ground, click to pull the bend sideways, then click the far end after checking the quote. Right-click restarts the curve. |
| Draw a garden | Replay **Create a park**. Click corners or drag the boundary. Press **Enter** to open the park designer. Add paths, entrances and planting, then commission the park. |
| Remap a command | Select a row and press its new key. An occupied key swaps the two commands. **Esc** cancels. Shift actions follow the base command. Camera, editing and system keys stay reserved. |
| Adjust audio | Enable sound and click the level bars or ± buttons. Ambience, construction, interface and player levels are independent. |

Lessons include straight streets and zoning. Completed and dismissed tips, bindings and sound levels follow the player across sessions. The style choice belongs to the city save.

## Walk from a street

Center the map near a dry street, open the City tab and choose **Walking tour**. The game checks for a clear landing within 56 m. Center the view closer to a street if there is no safe curb.

- Use **WASD** to move and **Shift** to walk faster.
- Turn with **Q / E** or the arrow keys. Right-drag to look around.
- Stay on land or a bridge deck. The walking camera follows the terrain and checks building footprints, fences, public gates and flooding. Traffic starts paused. Use **Live 1×** or **Space** to [walk while the city runs](WATERFRONT.md).
- Press **Esc** or **Back to map** to restore the map camera and previous speed. A paused city stays paused.

## Preview architecture

Open **Local styles**. Select a row to preview a finish on the current block. Use the left and right arrow keys to compare finishes. **Apply style** or **Enter** accepts it. **Esc** cancels. **City originals** removes the style. Save the city to keep the choice.

Quayside brick, Riviera limestone and Daylight terraces are joined by [Pier district and Orchard houses](CITY-REVIEWS.md#try-an-installed-style). Eligible completed homes, shops and offices use a rendering override. Original model data, purchased finishes, custom wings, protected buildings and simulations stay intact. Other cities, including original Paris, mapped Paris and Live Paris, keep their own architecture and transit.

### Add a local style

On the Mac, choose **Go → Go to Folder** in Finder and open `~/Library/Application Support/Harbor Works/Tidehaven/`. Create a **Styles** folder beside the saves. Add one small UTF-8 JSON file per style. Reopen Local styles to refresh the list.

```json
{
  "version": 1,
  "id": "sandstone-court",
  "title": "Sandstone Court",
  "wall": 4,
  "trim": 3,
  "roof": 3,
  "ground": 2,
  "middle": 3,
  "top": 1
}
```

| Field | Values |
| --- | --- |
| id | Up to 32 lowercase ASCII letters, digits or hyphens. Use a unique, stable ID. |
| title | Up to 25 visible characters |
| wall | 1 cream, 2 terracotta, 3 stone, 4 sandstone, 5 taupe, 6 pale grey |
| trim | 1 green, 2 russet, 3 slate, 4 bronze, 5 blue-grey |
| roof | 0 default, 1 solar, 2 gravel, 3 planted, 4 hip |
| ground, middle, top | 0 default, 1 ribbon windows, 2 piers, 3 frames |

The loader reads up to 96 JSON files per folder, with a limit of 8 KiB per file. It skips invalid entries, links and repeated IDs. Built-in IDs take priority. Only the ID goes into the save. Loading without its matching file restores original finishes. The files select built-in art and cannot run scripts.

### Play local recordings

Create a **Music** folder beside the saves and add your own MP3, OGG Vorbis or WAV files. Reopen **Audio**. **Play** starts a track and repeats it until stopped. Use **Pause**, **Resume**, **Previous**, **Next** and **Stop**. Discovery reads up to 128 ordinary files of up to 100 MiB each in that folder. No music is bundled or fetched.

## Keep your city safe

The City tab shows the last completed save or autosave for the current session. Running time and city edits after that point count as unsaved. An autosave in progress cannot clear newer edits. Use **⌘ S** or **F5** for a manual save. Save branches keep independent manual saves and autosaves.

Starting another city, loading over a branch or quitting with unsaved changes requires an explicit choice. Cancel to stay in the current city. When reloading the same manual slot, create a new branch first if you want to keep both versions. A failed save leaves the current city open.

## Local review and checks

From the project folder, run `./Tools/mac.sh build` and `./Tools/mac.sh explore` for the Mac player checks and review captures. The checks use a temporary diagnostic branch, temporary style samples, a silent WAV file and isolated preferences. The normal player starts with `./Tools/mac.sh play`.

See [the static gallery export guide](REVIEW-PAGES.md) for the GitHub Pages version.
