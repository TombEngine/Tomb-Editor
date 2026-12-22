# AG-14 Texturing commands - notes

## What was built

New command group `texturing` (TombEditor/Commands/Texturing/, contributor `TexturingCommandContributor`,
services `ITexturingServices`/`TexturingServices`, English texts in the `Texturing` block of
TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json). It claims no legacy command.

| Id | Kind | What it does |
| --- | --- | --- |
| `textures.preview` | Query | One tile (`tile` + `tileSize`) or one pixel rectangle (`area`) of a level texture, cut from the texture page with ImageC and attached to the answer as a PNG (`image/png`; the MCP layer turns it into an image block). Longer edge 16..512 px, nearest-neighbour, transparency over a checkerboard. Answers the `textures.list` fingerprint. |
| `textures.sheet` | Query | Contact sheet of a texture page: tiles in their layout with their index written above each cell, one PNG per page. At most 64 tiles per page (8 x 16), cell 16..128 px, paging by `page`; a cell is widened (and the label drawn at scale 1) when its index does not fit, so long indexes never run together. The answer lists each tile (index, column, row, pixel rect, blank) and the `textures.list` fingerprint. |
| `textures.apply` | Action | Textures the faces of a room area by rule: surfaces (floor, ceiling, wall), slope (any, flat, sloped, steep), wall parts (floor step, middle, ceiling step) and wall sides (+Z, -Z, +X, -X, diagonal). Texture by tile or area, quarter turns 0..3, mirror, blend mode (checked against the engine), double sided, or invisible. Alignment `perFace` (whole texture on each face, as the Fill tool) or `stretch` (one texture over the area, as the Group tool: floors/ceilings spanned, walls through `TexturizeGroup`). `uvMode` `fit` uses the UV fixer, `raw` does not. |
| `textures.apply-faces` | Action | Same texture choice on a list of explicit faces (at most 256), each checked as drawn. |
| `textures.clear` | Action | Untextures the faces that a rule takes. |
| `textures.copy-room` | Action | Copies the face textures of a room (or an area of it) to another room at an offset; faces the target does not draw are counted as skipped. |
| `textures.load` | Action | Loads texture files (at most 16; full paths, or relative to the saved level). All or nothing; refuses a file that is already loaded. Reads files only. Stores each path relative to `$(LevelDirectory)`, as the Load texture dialog does. |
| `textures.remove` | Action | Removes a level texture (address = index + fingerprint of `textures.list`); untextures what used it; one undo step. |
| `animatedSets.add` | Action | Adds an animated texture set (frames by tile or area, repeat 1..255; type checked against the engine; fps, UV rotate, TEN direction/speed checked). |
| `animatedSets.edit` | Action | Changes name, type, speeds or frames of a set (index + fingerprint). |
| `animatedSets.remove` | Action | Removes a set (index + fingerprint). |

Every action is one undo step (face texture undo for the face commands, level settings undo for
load/remove/animated sets). Face results list the changed faces (at most 64) and a fingerprint of the
area's face textures; settings results and the two preview queries carry the `textures.list` fingerprint.
Every command that replaces the level settings (load, remove, the three animated set commands) first
refuses while a background resource reload is pending, as the level settings window does, so undo steps
stay in order.

The face rule arguments `surfaces`, `wallParts` and `wallSides` are lists of plain enums
(`TextureSurface`, `TextureWallPart`, `TextureWallSide`) so the schema lists their values; the service
turns them into the `[Flags]` enums of `FaceRule`.

`textures.apply`, `textures.apply-faces` and `textures.clear` push their undo step when the rule or list
matches a face, also when no face ends up changed (the same texture again): the face texturing of
EditorActions fits the UV corners while it applies, so whether a face changes is only known afterwards,
and the undo manager cannot drop a pushed step. The descriptions say so, and `facesChanged` is 0 then.
`textures.copy-room` knows its writes in advance and pushes no step when nothing changes.

All 11 ids are on the agent allow list (TombEditorAgentRules.cs): they are reviewable edits or
queries, none writes a file, and the destructive ones (`textures.remove`, `animatedSets.remove`) are
undoable like `objects.delete`.

Pure logic lives in TombLib (TombLib/TombLib/LevelData/Texturing/): `TextureTileGrid`,
`TexturePreviewImages` + `TextureSheet` + internal `TileLabelFont`, `TextureAreas`, `FaceRule` +
`FaceSelector`, `TextureSpan` (the Group tool floor math, now shared with `EditorActions.TexturizeGroup`),
`RoomTextureCopy`, `AnimatedTextureTypes` (now also used by the animated textures window view model).

Changes to existing code (only what was needed):
- EditorActions.cs: `PushTextureUndo` and `ApplyTextureToFace` became internal; `ApplyTextureToFace`,
  `TexturizeWallSection` and `TexturizeGroup` take optional `FaceTexturingOptions` (UV fixer, attribute
  warning) so the agent path does not read the tool settings or toast; the floor branch of
  `TexturizeGroup` calls `TextureSpan.ForSector` (same math, moved).
- CommandGroupContributor.cs: a `Query` overload whose handler gets the `CommandContext` (for attachments).
- TombEditorServiceCollectionExtensions.cs: registration of the services and the group.
- AnimatedTexturesWindowViewModel.cs: the per-engine type list comes from `AnimatedTextureTypes`.

## Tests

Run on Linux (passed):
- TombLib.Tests `LevelData.Texturing` (TexturePreviewImagesTests, TextureSpanTests, TextureAreasTests,
  FaceSelectorTests, RoomTextureCopyTests) with the TombLib architecture tests: 23 passed, among them the check that five-digit labels on
  16 px cells stay apart (it fails without the cell widening).
- Full TombLib.Tests: every failure is in Tools/CloudSession/linux-test-baseline.txt (no new failure).

Need Windows (compiled, not run):
- Tests/TombEditor.Tests/Composition/TexturingCommandTests.cs (table + English texts, preview/sheet
  attachments and their `textures.list` fingerprint, apply + one undo step, a loaded texture stored with a
  `$(LevelDirectory)`-relative path, blend-mode and stale-fingerprint refusals, one completing run per id).
- TombEditorAgentRulesTests: the new ids are in `Runs()` (through `TexturingCommandTests.AgentRuns()`)
  and the two queries in `s_queries`; the selection tests run every new action under each selection.
- Goldens/AgentCommands.txt: the 11 blocks were generated on Linux from the built assembly with
  `CommandDescriptor.Create` (the same call the contributor makes); after the review fixes the same
  method regenerated them, and the six blocks whose types did not change came out byte for byte the same.
  If the golden test differs on Windows, regenerate with `TE_UPDATE_GOLDENS=1`.

## Not verified / check on Windows

- The orientation of a texture on ceilings (perFace mirrors it first, as the Fill tool's Texture
  ceiling does) and the result of `alignment: stretch` on walls, in the 3D view.
- `uvMode: raw` versus `fit` on sloped and stepped faces.
- The Group tool and Fill tool in the UI still texture exactly as before (the TexturizeGroup floor
  math moved to TextureSpan; TextureSpanTests pins it, but a UI pass is worth it).
- The animated textures window still lists the right animation types per engine.
- An animated-set or texture-remove edit replaces the level settings (as the level settings window
  does); check how an open animated textures window reacts to that.
- How an MCP client shows the PNG attachments (the library converts `image/*` attachments to image blocks).
- `textures.load` with a real level saved on disk and relative paths (the stored path is now
  `$(LevelDirectory)`-relative; check `textures.list` shows it like a texture loaded through the dialog).

## Left out

- Triangle (non-quad) texture areas: the texture choice is always a rectangle (tile or area).
- Claiming the legacy texture menu commands; reload/unload of single textures; search of textures.
- Tile edge analysis and consistency checks (a separate item).

## Library candidates (IDEKit)

None. Image attachments are already supported by Nickelony.Toolkit.Commands (`CommandContext.Attach`)
and the MCP layer.
