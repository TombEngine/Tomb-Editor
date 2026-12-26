# Non-rectangular sector selection (cell mask + split halves) - design

Scope: `SectorSelection` (TombEditor.Core/EditorState.cs:61-143) is a value struct: Start, End, Arrow; `Area`
(get **and set**, 93-104) is the inclusive rectangle. Paths are relative to the repository root; line numbers are from when this was written.
Status: the data model of section 2 without halves is built (`SectorRegion` in TombLib/TombLib.Data/LevelData/SectorRegion.cs,
`SectorSelection.Region` and `Bounds`, `Area` removed), the sites of section 1 read the region with rectangle-identical behaviour,
and the sector commands of the agents take `cells` (3.4). The masks of section 7 item 2 are built: the gestures of 3.3 (pure
rules in TombEditor.Core/Selection: `SectorRegionDrag`, `SectorSelectionGestures`), the 2D grid fill and outline, the 3D mask
(a storage buffer at binding 3 of the shared Vulkan layout, one bit per sector of the bounds, read by RoomGeometry.hlsl when
`SelectionMasked` is set), the smooth edit of a shape (the ring of `SectorRegionRing`), the shape tools through
`SectorRegionCorners`, and the status bar heights and count. A selection that splits into more than 256 rectangles is refused
by the keys with a toast. The arrows on split sectors of section 5 are built with the placed, unstretched pictures of 5.3b: `SectorArrowEdit`
(TombEditor.Core/SectorEditing, next to the other pure sector rules, because `ArrowType` lives in TombLib.Rendering) holds the
per-sector edit and `MovedCorners`, `SplitArrowPictures` picks each half's picture and its square, and RoomGeometry.hlsl fits it
into that square (`LevelRenderer.SplitArrowFit` switches back to the whole-half mapping of 5.3a for comparison in tests only). Halves of section 7 item 3
are built: `SectorPart` and `SectorCell` with the halves of `SectorRegion` (sparse, widened by every rectangle-shaped read),
`SectorHalf.FromFace` and the per-tool rules (TombEditor.Core/SectorEditing), the click rule `SectorClick` and the setting
`Rendering3D_SelectSplitSectorHalves`, the `WidenHalfSelection` command, Q/A/W/S of a half through `diagonalStep`, half
texturing (fill and group), the 2D grid triangles, and the 3D mask at one byte per sector (the half is decided per face in
the vertex shader, not per fragment). Independent heights of halves are built too ([diagonal-halves.md](diagonal-halves.md)).
Goal: Ctrl-style add/remove (checkerboards), later circles/brushes, optional half-of-split-sector cells,
area tools that shape over the bounds and apply only to selected cells. Rectangle stays the cheap common case.

## 1. Where the selection is used today (non-test), and what a mask means for each group

**A. Per-sector edits** (each sector handled on its own; a mask = "iterate the cells")
- Keyboard/menu geometry: GeometryInteractiveCommands.cs (Raise, passes Area+Arrow; `GetRoomAndOptionalArea`),
  SectorSelectionArguments.cs (`Read` -> `SectorRect.From(Area)`) -> SectorServices.cs -> the edits of
  TombEditor.Core/SectorEditing (SectorRegionRaise, SectorShapeEdits, SectorFlagEdits, SurfaceHeightEdits, WallGrid),
  which were these methods of the retired `EditorActions.cs` when this was written:
  EditSectorGeometry 124 (non-smooth loop 264-386), FlipFloor/CeilingSplit 691/704, SetDiagonal* 2788/2864/2940,
  RotateSectors 3018, SetWall/Floor/Ceiling 3042-3076, ToggleSectorFlag 3093, ToggleForceFloorSolid 3149,
  SharpRandom 3416, AverageSectors 3431, GridWalls 3452/3531, FlattenRoomArea 3858 (height = room min/max, not
  area), RealignToStepHeight 6323, ConvertAreaToQuads 6341.
- Cut = flatten + set surfaces: Command.cs:706-711. Alt/Shift-click flip/rotate: Panel3DMouseUp.cs:24-40.
- Textures: TexturizeAll 2352 (both triangles 2370-2385) from Command.cs:1260-1278 and Panel3DMouseDown.cs:194-205.
- Brush-like tools constrained to the selection: ToolHandler.cs:358-366 (`Process` = Area.Contains).
- Ghost blocks: Command.cs:1887 -> ObjectServices.cs:296-315 (one ghost block per sector).
- With a mask: correct as soon as the loop walks cells instead of the rectangle. Undo pushes
  (`GetAdjoiningRoomsFromArea(area)` in `SectorRegionRaise.RoomsTouched`) may keep using Bounds (a superset is harmless).

**B. Area shape tools** (one shape over the area): ShapeGroup 611 (ramp, quarter/half pipe, bowl, pyramid),
ApplyHeightmap 665 (terrain), SmoothRandom 3393 (one noise field over the bounds' vertices), smooth drag
(the smooth branch of `SectorRegionRaise.Apply`, TombEditor.Core/SectorEditing/SectorRegionRaise.cs: edge/corner
arrow trims a row, then edits the ring around the rectangle),
SmoothArea 515, TexturizeGroup 2280 (UVs stretched over the area; also TexturingServices.cs:166).
Dispatch: Panel3DMouseMove.cs:132-188. Key fact: ShapeGroup/ApplyHeightmap already compute per vertex over the
rectangle and filter writes through `Room.ModifyHeightThroughPortal(x, z, ..., RectangleInt2 area)`
(TombLib/TombLib.Data/LevelData/Room.cs:621-660), which only changes the corners of sectors with `area.Contains`.
- With a mask: compute over `Bounds`, replace that `area` filter by `region.Contains` -> one dome with holes
  (unselected sectors untouched; selected sectors next to a hole get a step). Smooth drag: the "ring" becomes
  the unselected 8-neighbours of selected cells; arrow trimming applies only to whole rectangles.

**C. Operations that truly need a rectangle**
- Copy sectors: Command.cs:725 -> TryCopySectors 5341, SectorsClipboardData.cs:23-37 (Width/Height of Area).
  Paste (5366-5390) anchors at Area.X0/Y0 and already clips by `Area.Contains` (5385-5387).
- Room: CropRoom Command.cs:978 / SelectedGeometryWpfContextMenu.cs:60 -> 2713; crop cleanup translates the
  selection via the Area setter (2773-2777); Split RoomInteractiveCommands.cs:117-134 -> SplitRoom 4216; create adjoining
  room RoomInteractiveCommands.cs:140-163, RoomServices.cs:304-306, CreateAdjoiningRoomOrRefuse 3666-3760
  (`ClampToRoom` EditorState.cs:119, `Inflate`); Portal digger Panel3DMouseDown.cs:123-150.
- Sector objects (rectangular in the data): AddPortal GeometryInteractiveCommands.cs -> CreatePortal 3263;
  AddTrigger Command.cs:193-206, 745-748 -> 717-760; SplitSectorObjectOnSelection 5941-5950.
- Box volume over the area 867-885; Select All Command.cs:865; MoveLara uses `Start` Command.cs:1161.
- With a mask: see section 3 (refuse vs bounds, per operation).

**D. Readers that only test membership** (mask-ready once they call `Contains`): SelectObjectsInArea 2530-2561,
ObjectBrush/Actions.cs:40,147 (constraint rect), TriggerList/TriggerListViewModel.cs:119-122, context menu
choice Panel3DMouseUp.cs:119-121, StatusBarViewModel.cs:107-125 (min/max height + "Size = w x h"),
InteractiveCommandStates.cs:190-197 (`Valid`), setters NavigationServices.cs:58, FindTexturesWindowViewModel.cs:144,
MaterialObjectWpfContextMenu.cs:181, `SelectFloorBelowObject`. Status bar should show bounds plus "N sectors".

**E. Rendering**
- 3D: Panel3DLevel.cs:35-37 passes `Area`, highlight `Area`, `Arrow` -> RenderScene.cs:37-39 -> LevelRenderer.cs:
  101-102, 245-281 -> cbuffer `int4 SelectionArea/HighlightArea` tested per vertex in
  TombLib/TombLib.Rendering.Graphics/Shaders/RoomGeometry.hlsl:34-35, 101-122 (sector x/z decoded from Layer bits).
  Split highlight lines: EditorGeometryRenderer.cs:369-380. CPU path: TombLib.Rendering/SectorTextures.cs:67-69,222-239.
- 2D sector grid: Panel2DGrid.Rendering.cs:81-84 draws one rectangle.
- With a mask: needs a per-room mask (see 3.5); arrows are per sector already (shader picks the tile per face).

**F. Picking and input**: Panel3DMouseDown.cs:60-80 (start), Panel3DMouseMove.cs:204-225 (drag sets End),
Panel3DMouseUp.cs:22-74 (flip/rotate/arrow cycling), 84 (object rubber band); Panel2DGrid.Input.cs:410-421, 465-486.
Modifier inventory in 4.1.

**G. Agent commands**: every sector command takes `SectorRect Area` (Commands/SectorRect.cs; SectorCommandArguments.cs
120-234; Flatten/Reset accept null = room minus border; GetSectorsArguments 240). SectorServices.Resolve 412-417
turns it into RectangleInt2. The legacy wrappers build these records from the editor selection, so **keyboard Q/A
also goes through `SectorRect`** - the mask must travel in the arguments (3.4), not only in the classes that edit.

## 2. Data model

### 2.1 Types
New immutable value in TombLib (TombLib/LevelData/SectorRegion.cs) so Room and the services can use it:

```
SectorRegion            // immutable, equality by content, cached hash
  RectangleInt2 Bounds
  bool IsWholeRectangle // no mask and no halves: the old case
  bool HasHalves
  int  Count
  bool Contains(int x, int z)              // any part of the sector selected
  SectorPart PartAt(int x, int z)          // None / Whole / Half
  IEnumerable<VectorInt2> SectorsWidened() // halves count as their whole sector (name says so)
  IEnumerable<SectorCell> Cells            // (Pos, Part) for half-aware tools
  bool TryGetRectangle(out RectangleInt2)  // only when IsWholeRectangle
  With(cell) / Without(cell) / Union(rect) / Except(rect) / Translate(v) / Intersect(rect)
  static implicit operator SectorRegion(RectangleInt2)   // rect -> region is safe; no reverse conversion
```
Storage: `Bounds` + `ulong[]? _bits` (null = every cell of Bounds) + `Dictionary<int, byte>? _halves` (null = none).
`SectorSelection` keeps Start, End (drag anchor; MoveLara uses Start), Arrow, and gains `SectorRegion Region`
(default = Start..End). `Area` is removed; `Bounds => Region.Bounds` (get only). `None` stays.

### 2.2 The unit of selection: cell = (sector, part)
Decision (owner, 2026-12-20): a part is the whole sector or one diagonal half, and nothing finer is planned. Finer
shapes come from sculpting and brushes (`docs/geometry-plan.md`), not from smaller sector parts, so
`SectorPart` stays a closed set of Whole and Half and nothing is designed for quarters or other subdivisions.
`SectorPart` = Whole, or Half(corner, surface): `corner` is the triangle's off-diagonal corner (SectorEdge XnZp/XpZp/
XpZn/XnZn), `surface` is floor or ceiling (they split independently). Geometric naming is used on purpose: face names
do not map to fixed triangles (RoomGeometry.cs:578-640: `face1` is the flat triangle for XpZn/XnZn but the sloped one
for XnZp/XpZp), and a 180 deg transform (`Room.RaiseSectorStepWise`, Room.cs:1982, which `SectorRegionRaise.Apply` reaches
through `SectorArrowEdit.Apply`) keeps the same corner valid.
- **Valid only where that surface has `DiagonalSplit != None`** (incl. diagonal walls). Non-planar quads that render as two
  triangles stay Whole for now: raising one triangle would move shared corners; when the independent-half-heights
  design lands, widen this one validity rule, the model does not change.
- Normalization: both halves of the same surface -> Whole; adding Whole over a half -> Whole; removing one half from a
  Whole -> the other half (when valid). A cell holds one part (a new half on the other surface replaces it).
- Stale halves (the split was removed later) read as Whole at use time (`Resolve(room)`); the selection is not
  mutated on geometry events (no event storms). Rendering uses the same rule.
- Encoding: one byte per half cell (3 bits corner+surface) in the sparse table; Whole cells cost one bit.

### 2.3 Which input produces which part
- 2D sector grid: always Whole. Any drag (Start != End) in 3D: always Whole.
- 3D single click on a sector of the selected room: picking already returns the triangle - `PickingResultSector.Face`
  (Panel3DPicking.cs:17-38, 182-185) from `RoomGeometry.RayIntersectsGeometry` (RoomGeometry.cs:1353-1385), keyed by
  `Floor`/`Floor_Triangle2`/`Ceiling`/`Ceiling_Triangle2`/`Wall_Diagonal_*`. Flat unsplit quads emit one `Floor` face for both
  triangles (RoomGeometry.cs:507-514), so they can only give Whole. On a diagonal wall the open half has the floor
  triangle; the solid half emits no horizontal triangle (`!isWall`, 588/607/626), so its `Wall_Diagonal_*` face selects it.
  New helper `SectorHalf.FromFace(sector, face)` -> part.
- Owner decision: **default = half** on a valid split; setting for the old behaviour (4.3). Getting the whole sector
  needs no new gesture: a drag selects whole sectors, the 2D grid always does, and a key-bindable command widens the
  current halves (4.2).

### 2.4 How each tool treats a half (explicit in the API)
No overload enumerates "sectors" without choosing: tools call `Cells` (half-aware) or `SectorsWidened()` (explicit
widening) or `TryGetRectangle` (rectangle-only). Per group:
- Raise Q/A, W/S, drag tool (EntireFace arrow): **half-aware**. A half maps onto the existing `diagonalStep` flag of
  `Room.RaiseSectorStepWise` (Room.cs:1962-1991), the same flag the opposite-diagonal keys set today
  (GeometryInteractiveCommands.Raise `oppositeDiagonal`). Q/A raises the picked half; the diagonal-step key raises the other
  half. Whole cells behave exactly as today, so Q/A stays predictable.
- Edge/corner arrows: a selected half keeps its half; the arrow names the corners of that half (its two cardinal edges, its diagonal edge and its three corners; diagonal-halves.md section 8).
- Floor/ceiling texturing (TexturizeAll, fill, pencil): **half-aware** - only that triangle's face (today both, 2370-2385).
- Flags, kind (wall/floor), diagonal, flip split, rotate, grid walls, force solid, ghost blocks, triggers/portals:
  per-sector data -> **widened** (later: "make wall" on a half could create the diagonal wall; not phase 1).
- Shape tools: widened; note `ModifyHeightThroughPortal` already skips diagonal-split sectors (Room.cs:628-660), so halves
  never take part - consistent.
- Rectangle-only operations: widen, then require a rectangle (section 3).

### 2.5 ArrowType, undo, events, serialization, memory
- Arrow stays on SectorSelection. Per-sector meaning (edge/corner of each sector) works for any cell set; shape tools use
  it as a direction over `Bounds` (ShapeGroup 615-621) - unchanged.
- Undo: RoomStructureUndoInstance.cs:56/231 copies the struct; the region is immutable, so the copy is a reference - safe.
  Selection changes are not undo steps today; unchanged.
- Event: `Editor.SelectedSectors` (Editor.cs:385-399) raises `SelectedSectorsChangedEvent` only when `!=`; equality must
  include region content (cached hash makes it cheap). Listeners (Panel3D.cs:305, Panel2DGrid.cs:117, StatusBar 76,
  TriggerList 94, InteractiveCommandStates 57) need no change beyond reading the region.
- Serialization: the selection is not persisted (no config/project use found). Clipboard sector data is (phase 3).
- Memory: plain rectangle = two null references (+16 bytes in the struct). Mask = 1 bit per bounds cell: 32x32 = 128 B;
  256x256 (cap used by RoomServices.cs:295-297 for new rooms) = 8 KB. Halves only when used. One small allocation per
  click/drag step - negligible.

## 3. Safe migration

### 3.1 Make silent bounding-box edits impossible
Delete `Area` (and its setter); add get-only `Bounds`. All ~60 `.Area` sites fail to compile and are revisited
using the table in section 1. Change the per-sector parameters of the services from `RectangleInt2` to
`SectorRegion`: existing rectangle callers still compile (implicit conversion), but a caller holding a selection must
pass `Region`, because there is no conversion back. Rectangle-only methods keep `RectangleInt2`, so the caller must
write `TryGetRectangle` (refuse) or `.Bounds` (explicit, greppable). Unit tests assert that every per-sector action
leaves an unselected cell inside the bounds unchanged (4 below).

### 3.2 Phase-1 call sites
- Group A: loops over `region.Cells` / `SectorsWidened()`; `Process` (ToolHandler.cs:360) uses `Contains`.
- Group B: `ModifyHeightThroughPortal(..., Func<int,int,bool> selected)` overload (keep rect overload); ShapeGroup,
  ApplyHeightmap, SmoothRandom compute over `Bounds`, write through the predicate; SmoothArea/AverageSectors per cell;
  TexturizeGroup computes UVs over `Bounds`, applies to cells.
- Group C, per operation:
  - Copy: refuse a non-rectangle ("Copy needs a rectangular selection") in phase 1; phase 3 stores the mask in
    SectorsClipboardData. Paste: anchor at `Bounds.Start`, clip by `Contains` (already the pattern).
  - Crop room, box volume: act on `Bounds` (nothing inside is edited; result is a box by nature).
  - Split room, create adjoining room / portal digger, add portal, add trigger, split sector object: **refuse**
    ("...needs a rectangular selection"). Later: one trigger per rectangle by decomposing the mask.
  - Select All: rectangle. MoveLara: `Start` if selected, else first cell.
- Group D: `Contains`; status bar adds the count. Group G: see 3.4.

### 3.3 Input (gestures in 4.1)
- 2D sector grid: Ctrl+click toggles a cell, Ctrl+drag adds a rectangle, Ctrl+Shift+drag removes a rectangle
  (Ctrl/Shift left clicks are unused there).
- 3D: **Ctrl+Shift** = multi-select: click toggles (on a split sector, toggles the picked half per the setting), drag adds a
  rectangle if the first cell was unselected, removes it if it was selected (one modifier pair, no third key). Requires
  two small fixes so Ctrl+Shift is truly free: mouse-up flip/rotate must test exact modifiers
  (`ModifierKeys == Keys.Alt/Shift`, Panel3DMouseUp.cs:27,36) and Face Edit rotate/mirror too (Panel3DMouseDown.cs:167,172);
  the selection start (63) must also accept Control|Shift. Exception kept: Face Edit Group/GridPaint already reads
  Ctrl+Shift inside the selection (190-191, 214-215) - in that tool Ctrl+Shift only adds outside the selection.
- Plain click/drag keeps replacing the selection; plain/Ctrl click inside keeps cycling edge/corner arrows.

### 3.4 Agents
Add optional `IReadOnlyList<SectorRect>? Cells` ("union of rectangles; Area is their bounds") to the sector argument
records; the wrappers fill it from the region (checkerboards compress to 1x1 rectangles; <= 256 like GetSectors).
Services build a `SectorRegion`; rectangle-only services refuse when Cells is not one rectangle. Halves for agents later.

### 3.5 Rendering a mask
- 2D grid: fill selected cells, outline the region boundary, draw half cells as triangles.
- 3D: bind a per-room R8 mask (texture or buffer, room-sized) and a `SelectionMasked` flag in the cbuffer; the vertex shader
  already has the sector x/z (RoomGeometry.hlsl:101) -> look up instead of the int4 test. Rectangle path unchanged when the
  flag is 0. Halves need to know which triangle a fragment is in: section 5 shows the fragment shader can work that out
  from the signed editor UVs, and which faces are split comes from the extended arrow index (section 5.3), so no extra
  vertex bit is needed. Shaders ship as .spv, so the rebuild step is part of the work.
  Same for EmitSectorSplits (EditorGeometryRenderer.cs:369) and SectorTextures.cs:222/238 (`Contains`).

## 4. Owner questions: gestures and setting

### 4.1 Mouse use today
3D panel, Geometry/Face Edit:
- Plain click outside selection: new selection (Panel3DMouseDown.cs:63-79); plain drag extends (Panel3DMouseMove.cs:206-224).
- Plain click inside: cycle edge arrows; Ctrl+click inside: cycle corner arrows (Panel3DMouseUp.cs:45-73).
- Ctrl+click/drag outside with Selection tool: object rubber band (Panel3DMouseDown.cs:68-73, Panel3DMouseUp.cs:84);
  with other tools Ctrl+click = normal selection (63, 75-78).
- Alt+click inside selection (or any sector when nothing selected): flip split (Panel3DMouseUp.cs:24-34).
  Shift+click likewise: rotate sectors (36-40).
- While dragging: Ctrl = Floor2/Ceiling2 subdivision (Panel3DMouseMove.cs:138,147), Alt = smooth/raw (163,175,186),
  Shift = precise (174,185). Portal digger: Shift precision, Ctrl keep room, Alt (Panel3DMouseDown.cs:132-145).
  Pencil: Ctrl inverts (110); Alt/Shift suspend brush tools (103; Panel3DMouseMove.cs:227-229).
- Face Edit/Lighting: Shift = rotate texture, Ctrl = mirror, Alt = pick texture (Panel3DMouseDown.cs:167-181);
  Group/GridPaint: Ctrl = subdivide walls, Shift = no unify (190-191, 214-215).
- Objects: Alt = pick item without selecting (259), Ctrl = multi-select (274).
- Double-click: object -> edit (Panel3DMouseDoubleClick.cs:20); sector of another room -> switch room, Shift+double-click
  adds/removes the room (26-50); **sector of the selected room: unused**. Right double-click: reset camera.
- Right drag: rotate / Shift pan / Ctrl zoom (Panel3DMouseMove.cs:25-35).
2D sector grid: click/drag select (Panel2DGrid.Input.cs:465-486, 410-421); Alt+click or right-click: cycle objects (467);
left double-click with no modifier = same as right click (35-40); Space+drag pan (28); right double-click reset view (56);
arrow keys (+Ctrl/Shift) navigate (234-264). The room map (Panel2DMap) selects rooms, not sectors.

### 4.2 Override gesture: recommendation
- Double-click: **rejected** (owner). People click the same sector quickly to cycle the edge/corner arrows
  (Panel3DMouseUp.cs:45-73); two fast clicks would read as a double-click.
- "Click the same half again to widen": **rejected** for the same reason - a click inside the selection cycles arrows.
- A free modifier: **none left** - Alt = flip split (Geometry) / pick texture (Face Edit); Shift = rotate sectors / rotate
  texture; Ctrl = corner arrows / rubber band / mirror; Ctrl+Shift is taken by multi-select (3.3).
- How click vs drag works today: there is no pixel threshold for sector selection. Mouse-down outside the selection sets a
  1x1 selection and `_doSectorSelection` (Panel3DMouseDown.cs:63-79); each mouse-move picks again and sets `End` only when
  the hovered sector changes (Panel3DMouseMove.cs:204-224); mouse-up cycles arrows only when `_doSectorSelection` is false,
  i.e. the click landed inside an existing selection (Panel3DMouseUp.cs:45). So a press-move-release inside one sector is
  the same as a click. Pixel thresholds exist elsewhere: 8 px for "click in the void deselects" (Panel3DMouse.cs:108-110),
  4 px for right-click menus (Panel3DMouseUp.cs:90-92).
- **Recommended, no new gesture:**
  - Click (press and release without moving more than 8 px, the existing threshold) on a split sector: the half under the
    cursor (setting on) or the whole sector (setting off).
  - Drag: whole sectors, always. A drag is "the hovered sector changed, or the mouse moved more than 8 px since the press".
    So a one-sector whole selection is still possible: press, move a little inside the sector (or out and back), release.
  - 2D sector grid: always whole sectors.
  - Key-bindable command "Widen half selection to whole sectors", no default key (and its reverse is not needed: a click gives
    the half).
- Arrow cycling stays as today: further clicks on the selected half cycle its arrows. A click on the other half of a
  half-selected sector is outside the selection and selects that half. On a whole-selected split sector a click on either
  half cycles arrows, so rapid clicking never changes what is selected.
- Implementation: remember the press position at the start of a sector selection (`_startMousePosition` is already set only for
  the void and right-click cases, Panel3DMouseDown.cs:296-304) and a `_sectorSelectionDragged` flag set in mouse-move; mouse-up
  turns the 1x1 Whole into the picked half when the flag is false and the setting is on.

### 4.3 Setting
`Rendering3D_SelectSplitSectorHalves` (bool, default **true**) in TombEditor/Configuration.cs next to
`Rendering3D_AutoswitchCurrentRoom` (107); shown in Options -> "3D window" tab, same group as the other selection options
(OptionsWindowViewModel.cs:443-452); label key `Opt_Rendering3D_SelectSplitSectorHalves` in
TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json: "Clicking a split sector selects the half under the cursor".

## 5. Selection arrows on split sectors

### 5.1 Problem
On a diagonal step or a diagonal wall each horizontal triangle shows its part of the full-square arrow picture, so the
arrowhead often lies in the other half or in the void, and the user cannot see what Q/A will move. Wanted now: the arrow is
whole, undistorted, inside the half it acts on, pointing the right way. A quad that is triangulated only because it is not
planar (no `DiagonalSplit`, e.g. a detailed hill) keeps today's one-picture-per-sector drawing. Not now (later nice-to-have):
extra geometry to draw a centred overlay quad per triangle.

### 5.2 How arrows are drawn today (Vulkan renderer)
- Arrows are PNG pictures (TombLib/TombLib.Rendering/Rendering/SectorTextures/arrow_*.png, embedded by
  TombLib.Rendering.csproj:10) packed in the atlas (TextureAtlas.cs:728 `GetSectorOverlayUv`). Not procedural.
- `SectorTextureDefault.GetSelectionTexture(arrow, direction, faceType, split)` (SectorTextures.cs:244-) picks the picture.
  For horizontal faces (`Direction.None`) it ignores the face type and the split: one picture per ArrowType.
- `LevelRenderer.UpdateArrowTable` (LevelRenderer.cs:505-528) fills a 28-entry table of tiles (atlas start/end, layer,
  overlay flag; `ArrowTile` 80, `[InlineArray(28)] ArrowTable` 74-78) whenever the selection's ArrowType changes (281).
  `ArrowIndex` (496-503): 0 for every horizontal face, 1-27 for wall directions and diagonal walls.
- Mesh build (LevelRenderer.cs:739-743) stores the index in bits 2-7 of the vertex colour alpha (bit 0 overlay, bit 1 dimmed).
  Note: it passes `Floor.DiagonalSplit` for every face, ceiling faces included (also SectorTextures.cs:228) - check whether
  ceiling diagonal walls should use `Ceiling.DiagonalSplit`.
- Vertex shader (RoomGeometry.hlsl:106-117): for a selected sector it reads `Arrows[flags >> 2]` and sets
  `Uv = lerp(start, end, abs(GridUv))`, so each triangle shows the matching part of the square picture.
- `GridUv` are the editor UVs of RoomGeometry: the vertex's corner of the unit sector square, with signs set by `AddTriangle`
  (RoomGeometry.cs:837-851): Y negative for every triangle, X negative when the diagonal is the "X equals Y" one. The pixel
  shader already uses the signs for the diagonal grid line (RoomGeometry.hlsl:226-228: diagonal at u+v = 1 or u = v).

### 5.3 Proposed change: fit an undistorted arrow into the half's corner square
The largest axis-aligned square inside a right isosceles half with legs 1 has side 0.5 and sits in the right-angle corner,
which is the half's off-diagonal corner. Draw the unchanged square picture scaled into that square; nothing else in the half.
1. **Which faces**: extend `ArrowIndex` with a group for horizontal faces of a surface whose `DiagonalSplit != None`:
   index = 28 + surface (2) x split (4) x half (flat / sloped) x step-or-wall (2) = 32 entries, 60 in all. Fits the 6-bit field
   (max 63). The mesh already knows the face (`Floor` / `Floor_Triangle2` ...) and the split; the mesh is rebuilt on any
   geometry change, and the arrow choice stays in the uniform table, so changing the arrow does not rebuild meshes. Grow
   `Arrows[28]` to 60 in the shader and `InlineArray(28)` to 60 (+512 bytes of cbuffer). Non-planar quads keep index 0.
2. **Which half a fragment is in**: no new vertex data. In the pixel shader, `p = abs(GridUv)`; if `GridUv.x < 0` the diagonal
   is u+v = 1 and the corner is (0,0) when u+v < 1, else (1,1); otherwise the diagonal is u = v and the corner is (1,0) when
   u > v, else (0,1). All fragments of a triangle give the same corner.
3. **Remap per fragment**: the vertex shader passes the tile (start, end, layer) as a `nointerpolation` output and sets a
   "fit" flag for index >= 28. Pixel shader: origin = corner square's low corner (0 or 0.5 per axis); `q = (p - origin) / 0.5`;
   inside = all(q in [0,1]); sample `lerp(start, end, q)` with `SampleLevel(..., 0)` (or SampleGrad) and multiply by
   `inside`. Keep it branchless: the comment at RoomGeometry.hlsl:189-190 warns that a divergent branch breaks the grid
   pass' derivatives. Outside the square the sample is zero, so the half shows the plain selection colour.
4. **Which picture per tile** (`UpdateArrowTable`, CPU, per ArrowType): one rule shared with the edit code so the drawing can
   never disagree with what moves. Extract the corner/split switch of `SectorRegionRaise.Apply` into a
   pure TombLib function `MovedCorners(arrow, split, isWall)` (ignoring the height-dependent early-outs). A half "reads" its
   off-corner only when it is the flat half (RoomGeometry.cs:578-640: the flat triangle takes the height of one corner) and all
   three corners when it is the sloped half. A = reads intersected with moved:
   - A empty: `cross` (the existing "no effect" picture used for walls, SectorTextures.cs:274).
   - A = every corner the half reads: no picture (plain fill, like EntireFace: the whole half moves).
   - one corner: the existing corner arrow toward it (`arrow_nw` ... in sector orientation).
   - two corners on one sector side: the existing edge arrow toward that side.
   The square sits at the off-corner, so a corner arrow aimed at it points into the corner it moves.
5. **Outcome for diagonal steps (floor; ceiling the same with W/S and the ceiling split)**, from `SectorRegionRaise.Apply`:
   - Edge arrows: the edit skips diagonal steps (343-345) -> `cross` on both halves (today an arrow suggests a change).
   - Corner arrow at the corner the split names (CornerNW with XnZp, CornerNE with XpZp, CornerSE with XpZn, CornerSW with
     XnZn): moves that corner, the sloped half's off-corner -> corner arrow in the sloped half, `cross` in the flat half.
   - Corner arrow at the opposite corner: no change with Q/A (`cross`); the drag tool may rotate the split first
     (autoSwitch, 361) - shown as `cross` too; note it.
   - Corner arrows at the two diagonal ends: `cross` on both halves.
   - EntireFace: unchanged (plain fill).
   Diagonal walls (sector type Wall, only the open flat half is drawn) follow from the same rule: corner arrows always move
   the named corner (355 is skipped for walls); edges move both corners unless a corner matches the split (343-350). The open
   half shows an arrow only when it moves the corner the flat half reads. The full table (9 arrows x 4 splits x step/wall x
   floor/ceiling) is produced by the function and pinned by a test (5.4), not hand-written.
6. **Ceiling**: the floor and ceiling horizontal tile is the same picture today, so ceiling grid UVs already read correctly from
   below; the fitted picture uses the same UV frame. Confirm on the render test.

### 5.3a Alternative: map the whole picture onto the half (owner idea, decide by rendering)

- Instead of a half-size square in the corner, map the full arrow picture onto the triangle itself, at full width,
  so its edges follow the triangle's edges. A picture squeezed this way bends inwards: the L-shaped arrow that points
  at two corners folds into a straight line that points at the right corners, and every arrowhead ends on a real
  corner of the geometry instead of short of it.
- Cost is similar (a different per-fragment mapping in the pixel shader, same arrow index group, no new images).
- Decide between 5.3 and this one by rendering both: the Lavapipe offscreen test can write a contact sheet of every
  arrow type on each split direction, floor and ceiling, for both mappings, so the choice is made by eye, not guessed.

### 5.3b Unstretched pictures placed where they act (built, the default)

- 5.3 put every picture in the square at the half's right angle, so an arrow toward one of the diagonal corners pointed
  past that corner. The pictures stay unstretched and unrotated (rotating them to the true direction was turned down);
  instead each is placed where it marks what moves (`SplitArrowPictures.GetSquare`, TombEditor.Core/Rendering):
  - all pictures are 0.4 of the sector wide (`SplitArrowPictures.SquareSize`, the largest size at which every place still fits inside its half), so a cross and an arrow next to each other have the same weight;
  - the half's own corner: in that corner, starting where the geometry view draws the corner's marker
    (`HalfMarkers.Inset`, an eighth of the sector in), so the arrow points at the marker without covering it;
  - one diagonal corner: along the side from the half's own corner toward it, as near to it as the drawing fits in the
    half. The 45 degree corner leaves room only a little past the middle of the side; the pictures leave 36/256 of
    their side free along each side (`PictureMargin`, checked by a test), and that margin may cross the diagonal;
  - the two corners of a side: in the middle of that side;
  - the two diagonal corners (a diagonal arrow): its far corner at the middle of the diagonal, so the arrow points at
    the middle of the edge it tilts. An edge arrow names two adjacent corners, so it moves at most one diagonal corner
    of a half;
  - the cross: in the middle of the half (its centroid).
- The square is worked out on the CPU per tile (arrow, split, half) and packed into the tile's flags (sides and size
  in 255ths of the sector); the pixel shader only maps the fragment into it, the same for floors, ceilings, steps and
  the open halves of diagonal walls. No mesh data changed.
- This is the editor's fit: the owner asked for the pictures unstretched and moved to the corner they affect. The
  whole-half fit of 5.3a stays behind the test-only switch, so the contact sheet of the render test
  (`SplitArrowRenderingTests` with `TOMBEDITOR_RENDER_DIR`) can compare the two; once the owner confirms the placed fit
  there, 5.3a and the switch are removed.

### 5.4 Checks and effort
- Pure test (TombLib.Tests): for every arrow x split x step/wall x surface, apply `SectorRegionRaise.Apply` to a copy of a sector
  and diff the corner heights; assert it equals `MovedCorners`.
- Render test: TombEditor.Core.Tests already has Vulkan offscreen tests (Tests/TombEditor.Core.Tests/Rendering/
  LevelRendererTests.cs, `OffscreenSurface`, category "Vulkan"; skipped without a device, runnable on Lavapipe). Render a room
  with the four diagonal steps and four diagonal walls, top-down, for each ArrowType; assert that arrow pixels (overlay colour
  different from the plain selection fill) lie only inside the expected half's corner square, and none in the other half.
  A non-planar quad must render exactly as before (pixel compare against today's output).
- Effort: 2-3 days (rule extraction + table test 1 d, shader/index/table + .spv rebuild 0.5-1 d, render test 0.5-1 d).
  Independent of the selection mask work; can ship first.

## 6. Tests that run on Linux
Last runs here: TombLib.Tests (net10.0) 457 pass / 99 fail pre-existing; TombEditor.Core.Tests (net10.0) runs
(12 pass, 43 skipped); TombEditor.Tests is WPF-bound (1207 of 1407 fail on Linux), so keep new tests out of it.
- TombLib.Tests / SectorRegion: rectangle round-trip (`IsWholeRectangle`, `TryGetRectangle`), toggle/union/except,
  checkerboard Count/Contains/Cells order, bounds shrink after removal, Translate/Intersect (crop), equality+hash,
  half normalization (two halves -> Whole, remove half of Whole -> other half), stale half -> Whole via `Resolve`.
- TombLib.Tests / geometry: ModifyHeightThroughPortal predicate overload; a pure ShapeGroup core (extract the height
  formula 623-656 into TombLib) on a real Room: checkerboard dome leaves unselected corners unchanged and selected ones equal
  to the rectangle dome; per-sector action leaves an unselected cell inside the bounds unchanged.
- TombLib.Tests / picking: build rooms with each DiagonalSplit and a diagonal wall, cast rays with
  RoomGeometry.RayIntersectsGeometry, assert `SectorHalf.FromFace` gives the expected corner; flat quad -> Whole.
- TombEditor.Core.Tests: SectorSelection equality includes the region, `None`, `Bounds`, `ClampToRoom` on masks.

## 7. Phases and effort (one developer)
1. Foundation, no behaviour change (1-1.5 d): SectorRegion + tests, Region on SectorSelection, remove `Area`, re-point every
   site (section 1) with rectangle-identical behaviour, region-typed services, `Cells` on agent arguments.
2. Masks (3-4 d): 2D grid gestures and rendering, 3D Ctrl+Shift gestures + exact-modifier fixes, per-sector and shape tools on
   cells/predicate, refusals, status bar, 3D shader mask (needs Windows/Vulkan check of the .spv build and visuals).
3. Halves (2-3 d): SectorPart, `FromFace`, setting + click/drag rule + widen command, Q/A via `diagonalStep`, half
   texturing, half rendering (half found per fragment, section 5).
   Arrows on split sectors (section 5, 2-3 d) can go before any of this.
4. Later: circle/lasso producers (only build a SectorRegion), clipboard masks, trigger decomposition, brushes.
Total about 8-12 days with the arrows; phase 1 alone is safe to merge.
