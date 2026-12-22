# TombLib.Icons asset pipeline

`IconPipeline` inventories the SVG catalog, maps legacy PNGs, checks the checked-in raster buckets, renders PNGs, and creates review sheets. It uses the same SharpVectors package and WPF renderer as `TombLib.Icons`.

Run from the repository root:

```powershell
$legacyRoot = Join-Path $env:TEMP ("TombLibLegacyExport-" + [Guid]::NewGuid().ToString('N'))
& TombLib/TombLib.Icons/Tools/IconPipeline/Export-LegacyIcons.ps1 -OutputDirectory $legacyRoot
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- inventory --legacy-root $legacyRoot --output TombLib/TombLib.Icons/Tools/IconPipeline/legacy-icon-map.csv
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- validate-png
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- rasterize --bucket all
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- contact-sheet --legacy-root $legacyRoot --output (Join-Path $env:TEMP 'icons.png')
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- rasterize-legacy --legacy-root $legacyRoot --destination (Get-Location).Path --plan-output (Join-Path $env:TEMP 'legacy-plan.csv')
```

`--root` selects a different `TombLib.Icons` directory. `--output` for rasterization selects the PNG root. Use `--bucket 1`, `2`, `3`, `4`, or `all`; generated files go under `@1x` through `@4x` and remain arranged by category. Rasterization writes transparent square canvases of 16, 32, 48, or 64 pixels and fits each SVG's view box into the canvas, centered. The SVG is rendered with text converted to geometry and the source canvas bounds retained, so intentional padding is not stretched away.

## Legacy map

Inventory scans every PNG below `--legacy-root`. It recognizes `icons_<category>` folders and category prefixes such as `actions_` or `general_` in shared resource folders. It removes common `-16`, `-24`, `-32`, and `-48` size suffixes. Known old `General/search-and-replace` names map to `General/Find-and-replace`; otherwise, a unique SVG basename can resolve an icon from a differently named resource folder. A matched row has the relative legacy PNG path, the `Category/Name` SVG ID, and `matched` status. Legacy files without an SVG are `legacy-only`; SVGs without an old PNG are `svg-only`. With no legacy root, every SVG row is marked `svg-only-legacy-not-provided`. Multiple legacy files may map to the same SVG ID.

The mapping is a review aid. Ambiguous old resource names and semantic aliases need human review; the tool does not claim that a filename match proves the silhouette, color, or meaning is equivalent. Keep legacy inputs in their original files and use the contact sheets to review them beside the SVG. A source file in a folder named `icons_<category>` takes that folder's category; otherwise a recognized category prefix is used, with unprefixed files assigned to `Misc`.

## Validation and contact sheets

`validate-png` checks that every SVG has exactly one same-path PNG per scale bucket, verifies PNG readability and dimensions, and reports missing, unexpected, or incorrectly sized files. It exits with code 1 when validation finds an error.

`rasterize-legacy` creates a path-by-path plan from matched rows in the CSV, using each source PNG's original dimensions. The default is a dry run. Review its counts and plan file, then pass `--apply true` to replace existing mapped PNGs. The destination and export roots must be explicitly supplied; paths are checked to remain inside both roots, every destination must already exist, and no unmatched or unlisted PNG is written. It renders square legacy icons at their original 16, 24, or 48 pixel size and preserves a non-square image's aspect ratio on its original canvas. It excludes images larger than 48 pixels square except the seven reviewed 75x21 transform charts; current 100x100 shadow and 89x89 service object textures therefore remain untouched.

`contact-sheet` writes one page per category and splits larger categories into numbered pages. Each page has four paired legacy/current cards per row, a dark background behind icons, a 48 pixel preview, and dimensions no larger than 1520 by 1820 pixels. Legacy-only records appear as cards with an empty SVG side. Use this output for visual review; the map CSV remains the path-level source mapping.

## Catalog rules

Every SVG has exactly one PNG with the same relative path in each of the four raster buckets (`@1x` to `@4x`); `validate-png` checks this. Most SVGs use a 16 by 16 view box. The exceptions are `Actions/Transport` (24 by 24, except `Mute` and `OnLand`, which are the shared speaker and runner with an addition) and the `Misc/ide-*` icons (24 by 24), the `Actions/Transform` charts (75 by 21), and the two grip glyphs `Misc/DarkUI/grip` (5 by 25) and `Misc/DarkUI/grip_fill` (4 by 4). `validate-svg-bounds` reports a drawing that leaves its view box.

Icon ids follow the names of the legacy bitmaps and are not renamed. There is one drawing per icon, and colors come from code: a black copy for a bright background (the former `_neg` files of the sector icons) or a dark copy for a light palette is not drawn. `_1` is part of the legacy name of a drawing (`Sectortype/Floor_1`, `Sectortype/Wall_1`, `Texture/DoubleSided_1`, `Toolbox/Bulldozer_1`) and does not by itself mean that another drawing of the icon exists.

`Export-LegacyIcons.ps1` exports a curated icon source set from pinned `origin/develop` commit `8c32757740d1477fcaaa85934e327dee35dd33a2`. It archives the TombEditor category folders, TombIDE and TombLib resource folders, DarkUI example resources, and all `WadTool/Resources` PNGs, including `icons_transport` and `icons_transform`. It retains legacy files whose basename matches a current SVG or whose folder is an `icons_*` category folder, and records the source commit in the export directory. The commit must already exist in the local Git object database; the script does not fetch it.

The exported source includes duplicate resources that ship in more than one application. The map normalizes old transport and transform folder names to the current `Actions/Transport` and `Actions/Transform` IDs. Regenerate the map after changing artwork or updating the curated legacy source set.

## Drawing icons

All icons are one set. A new or changed icon follows these rules; `IconStyleTests` in `TombLib.Tests` checks the ones that can be measured.

- **Subject.** An icon shows what its command does. The legacy bitmap is a reference for the idea (the subject, the silhouette, the direction, outlined or solid), so that users find a tool again. It is not traced, and matching its pixels is not a goal. Keep the proportions of the real thing: a small part, such as the grip of a spade, does not compete with the part that identifies the tool.
- **Line.** The view box is 16 by 16 and the line is 1 unit wide with round caps and joins. Only a hard mechanical edge (the cogwheel) has sharp corners. The 24 by 24 icons (`Actions/Transport`) stand in one row with 16 by 16 icons that are shown at 24 pixels too, so their line is 1.5 units wide: the width of the view box divided by 16.
- **Margin.** The drawing keeps about 1 unit to every edge. So that shapes look equally large, a square goes from about 2 to 14, and a circle and a dashed sector frame go from 1 to 15.
- **Pixels.** Horizontal and vertical lines lie on half units (`2.5`, `7.5`), so that they fill whole pixels at 100%. An icon with a line through its middle is therefore centered on 7.5 or 8.5. A 45 degree line goes through points whose x and y both lie on half units.
- **Color.** White (`#FFFFFF`) unless the color carries a meaning (`General/NodeAction`, `General/severity-error`). No black or dark parts: `IconSources` recolors gray and light colors for a light palette.
- **Tone.** Outlines are opaque and connected. A solid shape is opaque too and is used where it helps. The one second tone is `fill-opacity="0.55"`, for a real area or for depth (the liquid in `Toolbox/Fill`), never for a line, a part of an outline or a loose bar.
- **Detail.** Judge the drawing at 16 pixels. Gaps are at least 1 unit; leave out what runs together. Icons of one toolbar have a similar visual weight.
- **Letters and digits** are lines, not outlines of a font.
- **SVG.** Only `path`, `rect`, `circle`, `ellipse`, `line`, `polyline`, `polygon` and `g` with a `transform`, with presentation attributes. No styles, text, masks, clip paths or filters, so that every renderer draws the same.

Exceptions, each with its reason:

- `Misc/TE_icon` and `Misc/WT` are the marks of the programs, taken from `Icons/SVG`, with their gradients.
- `Misc/ide-*` are solid 24 by 24 glyphs of the side bar.
- `Actions/Transform/*` are charts of 75 by 21 units that are shown smaller than they are drawn, so their line is thicker.
- The eyes of `Sectortype/Monkey` are dots, drawn as short lines of 1.5 units.
- `Misc/TransparentBackground`, `Misc/DarkUI/grip` and `Misc/DarkUI/grip_fill` are patterns that fill their view box.

After a change, write the raster buckets of the icon with `rasterize`, which uses the renderer of the applications, and look at the icon at 16 pixels on a dark and on a light palette. `TombLib.Icons` and the pipeline clip the drawing to the view box declared by the SVG.

One drawing has one id, whatever number of commands and applications use it: WadTool shows `Toolbox/PortalDigger`, the axe, for "Split animation", and its player shows `Objects/speaker` and `General/animcommand` at 24 pixels. A bitmap that two applications draw differently but that shows the same thing has one SVG: the other bitmaps are mapped to it in `legacy-icon-overrides.csv` (the TombLib.Forms clipboard and the WadTool paste, cut, play, split and search bitmaps), so a duplicate drawing under a second id is not added. `legacy-icon-overrides.csv` holds these hand-reviewed mappings, the legacy files whose name has no SVG (`opened_folder-16`, `replace-16`, `volume_up-16`, `Camera-161`, `general_clipboard-161`, `general_Save As-16`), the grip glyph bitmaps of the WinForms DarkUI controls (`Misc/DarkUI/grip`, `grip_fill`) and the bitmap embedded in `FormMeshEditor.resx`, which is mapped to `General/Invisible`; `inventory` applies it. XAML must use the id of the drawing the WinForms tool shows. WPF shows the four message box icons through `CMessageBox.*IconOverride` in `WPFInitializer`.

## Themed icons

An element with a `data-token` attribute (`General/severity-error`, `-warning`, `-info`, `-question`) takes its `fill` and `stroke` from the DarkUI palette token that the attribute names (`Color_Text_Error`) when `IconSources` loads it, so the icon is never inverted on a light palette; `IconSources` loads it again after a theme change (`IconSources.Version`). The file draws the element in `rgb()` (which the hex inversion does not touch) with the color of the Dark palette, which is what the PNG buckets and tools that read the file alone show.

Compare a drawing with its original with the headless helpers (`npm install` once in the `node` folder; they use resvg, so no desktop session is needed):

```powershell
$legacyRoot = Join-Path $env:TEMP ("TombLibLegacyExport-" + [Guid]::NewGuid().ToString('N'))
& TombLib/TombLib.Icons/Tools/IconPipeline/Export-LegacyIcons.ps1 -OutputDirectory $legacyRoot
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- inventory --legacy-root $legacyRoot --output TombLib/TombLib.Icons/Tools/IconPipeline/legacy-icon-map.csv
dotnet run --project TombLib/TombLib.Icons/Tools/IconPipeline/IconPipeline.csproj -- legacy-sources --legacy-root $legacyRoot --output (Join-Path $env:TEMP 'sources.csv')
node TombLib/TombLib.Icons/Tools/IconPipeline/node/compare.js --legacy-root $legacyRoot --sources (Join-Path $env:TEMP 'sources.csv') --ids "General/trash,Actions/cut" --out (Join-Path $env:TEMP 'compare.png')
node TombLib/TombLib.Icons/Tools/IconPipeline/node/buckets.js General/trash Actions/cut
```

`compare.js` draws, for up to eight ids, the original (8x), the SVG at the original size (8x), their overlay (red = original only, cyan = SVG only, white = both) and the SVG at a large size, and prints a mean error per icon. The overlay shows how far a drawing moved away from the original; a difference is not a fault. `buckets.js` writes the `Png/@1x` to `@4x` rasters of the SVGs whose id starts with one of its arguments, or of every SVG without arguments (an id also matches the icons whose id starts with it). It draws round shapes at 16 pixels a little lighter than WPF does, so the buckets that `IconLoadingTests` compares with the vectors are written with `rasterize`. `compare-sheet`, `rasterize`, `contact-sheet` and `verify-legacy` do the same with the WPF renderer and need an interactive desktop session (off-screen WPF renders blank otherwise). Icons that exist only in SVG (no legacy bitmap) carry the `svg-only` status in `legacy-icon-map.csv`.
