# AG-21 Texturing assistant - notes

## What was built

A tile analysis of texture pages and a consistency check of the texturing of rooms, as pure logic in TombLib
(`TombLib/TombLib/LevelData/Analysis/Texturing/`, namespace `TombLib.LevelData.Analysis.Texturing`, ImageC only, no
renderer), and two Queries of Tomb Editor over them (`TombEditor/Commands/TexturingAssistant/`, contributor
`TexturingAssistantCommandContributor`, services `ITexturingAssistantServices`/`TexturingAssistantServices`, English
texts in the `TexturingAssistant` block of `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`). The group
claims no legacy command. Nothing here changes the level: the check reports and suggests, and an agent applies a fix with
AG-14's `textures.apply-faces`.

| Id | Kind | What it does |
| --- | --- | --- |
| `textures.tiles` | Query | Tile analysis of a level texture. Without `tileSize` it finds the size in the picture (64, 128 or odd sizes such as 48) and says how (`detected`, `wholeImage`, `assumed`, or `given`) with the contrast of the grid. Per tile: blank, `repeatsAcross`/`repeatsDown` (copies as they are join seamlessly), `selfJoins` (orientations in which a copy joins on the right or below; the always-seamless mirror images are left out), and `joins` with other tiles on the right or below in an orientation (quarter turns + mirror, the same semantics as `textures.apply`), best first, with the color jump and the typical step. Paged (`offset`/`limit`, at most 64 tiles) or a list of tiles; at most 32 joins per tile. Answers the `textures.list` fingerprint. |
| `textures.check` | Query | Consistency check of rooms (all, a list, or an area of one room). Kinds: `stretched` (anisotropic texel density, ratio >= `stretchRatio`, default 1.5), `scale` (texels per sector differ from the median of the checked faces with the same texture by >= `scaleRatio`, default 2, needs 4 faces), `turned` (an edge breaks and turning or mirroring one face's texture makes it join, at least halves the jump, and makes more edges of that face join than before), `misaligned` (an edge breaks between faces with the same texture and showing the neighbor's texture continued across the edge, wrapped into its tile, makes it join and makes more edges of that face join than before; of the two directions the one that joins more wins). Each finding has the face, its neighbors, the jump now and with the fix, and the fix: the relative change (mirror, then quarter turns, as Mirror texture and Rotate texture), the corner UVs, and, for a quad that would show a whole rectangle, a texture for `textures.apply-faces` with `uvMode: raw`. Paged (at most 100 findings), with counts per kind and, in `edges`, the seams it leaves alone (`inherentSeams`: same rectangle repeated and the tile does not repeat; `otherSeams`: unrelated pictures, usually by design, or the edge between two runs of faces shown out of step); `edges` is null when `kinds` asks for neither `turned` nor `misaligned`, which skips the edge pass. One check takes at most 16000 textured faces (`MaxFaces`); a larger set is refused with the first rooms that fit. Answers a fingerprint of the face textures of the checked rooms (`FaceTextureSnapshot` of AG-14 per room). |

Both are on the agent allow-list (`TombEditorAgentRules.cs`) as recommended: they are queries. `textures.tiles`
checks `maxJoins`, `limit` and the tile indexes against the grid before it analyzes the texture.

### Pure logic (TombLib)

- `TileSizeDetector` (+ `TileSizeEstimate`, `TileSizeSource`): mean color step across the candidate grid lines (only
  lines with a whole tile on both sides) against the steps across the middle lines of its tiles and everywhere else; a
  multiple of the real size has real lines in its middles, a fraction has half of its lines inside tiles. Highest score
  wins, the smaller size on a tie; a grid needs a score of 2. One pass over the pixels.
- `TextureTileAnalysis` (+ `TileProfile`, `TileJoin`, `TileNeighbor`, `TileOrientation`, `EdgeJoin`): reads the four
  edges of every tile once; self joins eagerly; joins with the other tiles on demand per tile and kept. A pair whose
  mean edge colors are already too far apart is skipped without a pixel comparison (exact bound for opaque edges).
- `EdgeJoin`: an edge pair is seamless when the mean color jump is at most 1.5 x the typical step next to it + 6 color
  levels. Pixels with alpha below 128 are left out; fewer than half compared means "not comparable".
- `TileAnalysisCache`: per `Texture` object (weak table), re-analyzed when the texture gets a new picture (a reload),
  at most four tile sizes per texture. The Tomb Editor service keeps one for the session.
- `TexturedFaces`: reads the drawn faces of a room from `Room.RoomGeometry` (positions in world units) and the stored
  face textures (UVs in slot order); skips untextured, invisible and unloaded textures. A quad is stored as the triangles
  (p1, p2, p0) and (p3, p0, p2); a ceiling has each triangle reversed (`ReverseCeilingWinding` swaps its first and third
  vertex), so ceiling quads read their corners at [5, 0, 2, 1] of the range and ceiling triangles at [2, 1, 0].
- `SharedEdgeFinder`: edges on one line keyed exactly (reduced integer direction and the cross product of a point with
  it), overlapping stretches found by a sweep, so walls of different heights still meet along what they share; across
  rooms in world coordinates; never a room with its flip room. Pairs: floor-floor, ceiling-ceiling, walls of one side
  (side by side or stacked), and walls at a corner; floor-to-wall folds are not compared.
- `FaceEdgeSampler`, `FaceMap`, `FaceUvs`: reads both faces along the shared edge from the same points in space (edge
  texel half a texel inside, inner texel 1.5 inside; the map of a triangle is affine, so the coordinates are interpolated
  along the edge). The reading of each edge is kept, so a turn or shift of one face re-reads only that face, and a turn
  candidate stops reading as soon as its jump is sure to miss the halving it needs (`EdgeStrip.JoinSum`). the affine map of a triangle, turns/mirrors with the editor's own
  `TextureArea.Rotate`/`Mirror`, and `TextureAreas.FromRectangle` to express a fix as a rectangle + orientation.
- `TextureConsistencyCheck` (+ options, report, edge counts, finding, fix, placement records). The edge pass runs only
  when `turned` or `misaligned` is asked for.

No number here comes from engine source. The thresholds (1.5 x typical + 6 for a seam, stretch 1.5, scale 2, a
turn must halve the jump) are heuristics of the analysis; 1024 units per sector is `Level.SectorSizeUnit`.

### Changes to existing code

- `TombEditorServiceCollectionExtensions.cs`: registration of the service and the group (3 lines).
- `TombEditorAgentRules.cs`: the two ids, and one sentence in the remarks.
- `TombEditor.json`: the `TexturingAssistant` block.
- `Tests/Shared/TexturePictures.cs` (new, linked into TombLib.Tests and TombEditor.Tests): generated test pictures.

## Tests

Run on Linux (passed):
- TombLib.Tests `LevelData.Analysis.Texturing`: 17 tests. `TileSizeDetectorTests` (64, 128, 48 and 32 found, not
  multiples or fractions; no grid gives whole image or assumed), `TextureTileAnalysisTests` (a repeating tile repeats
  both ways; a ramp repeats only down and joins a copy turned half around, the trivial mirror is not listed; a tile
  joins the tile that continues it, also when that one is stored turned, with the turn back; blank tiles left out; the
  cache keeps an analysis until the picture changes), `TextureConsistencyCheckTests` (a turned floor with the turn back
  as the fix and its placement; a shifted floor with the tile that continues its neighbors; a shift across a wall
  portal between two rooms; inherent and unrelated seams counted, not found; stretched and scaled faces, with no edge
  pass; a run of floors out of step with the run before it gives no finding; ceiling quads and diagonally split ceiling
  triangles have the corners of the floors below them, even ceilings join and a turned ceiling is found; the walls of a
  corridor join side by side and at its corners, and a turned wall is found). The four new tests fail on the code
  before the review fixes.
- Full TombLib.Tests: every failure is in `Tools/CloudSession/linux-test-baseline.txt` (no new failure); the layering
  tests (`AnalysisAndPathfindingCode_StaysPure`) and the comment hygiene test pass.
- A timing probe (not committed), Debug build: a 2048 x 2048 page of 64-pixel tiles: size detection 0.4 s, analysis
  0.1 s, joins of 16 tiles 18 ms; a page of 1024 identical tiles (no pruning possible) 0.6 s for 16 tiles.
- A timing probe of the check (not committed): a 34 x 34 room whose 1024 floors and 1024 ceilings each show a random
  tile of a 256 x 256 page in a random orientation (2048 faces, 3968 edges, nearly all broken: the worst case). Before
  the fixes 5.5 s in Debug; after them 2.5 s in Debug and about 0.17 s in Release (the editor ships Release), so about
  0.1 ms per face at worst; the cap of 16000 faces keeps a run at about a second or less. With only `stretched` and
  `scale` the same run takes a few milliseconds. A real level has far fewer broken edges.

Need Windows (compiled, not run; they fail on Linux for missing WPF assemblies like their siblings):
- `Tests/TombEditor.Tests/Composition/TexturingAssistantQueryTests.cs`: table and English texts, the tile size found
  in a loaded page with the `textures.list` fingerprint, a floor turned against its neighbors found through the host
  with the tile as the fix and no undo step, the refusals.
- `TombEditorAgentRulesTests`: the two ids are in `s_queries` and in `Runs()`.
- `Goldens/AgentCommands.txt`: the two blocks were generated on Linux from the built assembly with
  `CommandDescriptor.Create` (the same call the contributor makes); the `textures.preview` block generated the same way
  came out byte for byte the same as the golden. After the review fixes the `textures.check` block was generated again
  the same way (the `textures.tiles` block generated alongside matched the golden byte for byte). If the golden test
  differs on Windows, regenerate with `TE_UPDATE_GOLDENS=1`.

## Not verified / check on Windows

- `ACheckFindsAFloorTurnedAgainstItsNeighbors_...` relies on `textures.apply-faces` with `uvMode: raw` storing the
  rectangle corners as `TextureAreas.FromRectangle` gives them on a flat floor; check it passes.
- Run `textures.check` on a real textured level (for example a TR4 sample level) and look at the findings in the 3D
  view: that turned and misaligned findings are real breaks, that the suggested `apply` makes the face look right, and
  how many findings a typical level gives (the thresholds may need tuning on real textures, which are noisier than the
  test pictures).
- Ceilings: the first version read ceiling corners in the floor's vertex order although the room geometry reverses the
  triangles of ceilings, so every ceiling paired its texture coordinates with the wrong corners (found in review). This
  is fixed and covered by tests (quads, diagonal-split triangles, and a corridor with walls). The orientation of a
  suggested `apply` on a ceiling (where the Fill tool mirrors) was not looked at in the editor.
- `textures.tiles` on real TR texture pages (256 x 256 with 64-pixel tiles, TEN atlases) for the detected size.

## Left out

- Pages that mix tile sizes: the analysis uses one grid per call. A larger picture laid over several cells shows as
  cells that join each other on the page (`joins`), not as one tile.
- Fixes that need two faces changed at once (for example a tile that repeats only down, used across a row: both faces
  would need turning) are not suggested; such edges count as other seams.
- Faces whose UVs are not one rectangle (triangles fitted by the UV fixer) get the corner UVs and the relative change,
  but no `apply` texture, since no command applies raw corner UVs.
- Animated texture sets and the frames of a face's animation are not taken into account (the first frame is read).
- Edges to rooms that are not checked are left out; checking every room covers them (a level over the face cap is
  checked in groups of rooms, so edges between two groups are left out).
- A run of faces that shows a texture out of step with the run next to it is no finding: shifting one face only moves
  the seam to its other edge. The edge counts as an other seam; naming the run to shift is left out.
- The review suggested skipping turn candidates whose edge mean colors are too far apart, as the tile analysis does.
  That bound is exact only for strips read from the same pixels, and the strip of a turned face is not known before it
  is read (a shared stretch can be part of an edge, and the step into the face changes with the turn). The check uses
  the exact form instead: the reading of a turn stops once the running sum of the jump guarantees it misses the halving.

## Library candidates (IDEKit)

None. The commands use the existing query descriptors of the command library.
