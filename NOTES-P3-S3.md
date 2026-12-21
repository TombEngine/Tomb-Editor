# P3-S3: selection mask, the masks (gestures, rendering, shape tools, refusals, status bar)

Item: docs/selection-mask.md section 7 item 2 (sections 3.3, 3.5, 4). Branch `agents/P3-S3`, cut from `e94866190`
(P3-S1 and P3-S2 merged). No command was added and no command id changed. The schema of `geometry.raise` is unchanged;
its core no longer refuses a smooth raise of cells (below). Halves are not part of this item.

## What was built

### Gestures (section 3.3, 4.2)

- Pure rules in `TombEditor.Core/Selection` (no WPF, tested on Linux):
  - `SectorRegionDrag` (record struct) and `SectorRegionDragMode` (`Add`, `Remove`, `ToggleThenAdd`): a drag that
    changes the selection piece by piece. Every step starts again from the selection the drag began with, so dragging
    back restores sectors. It keeps the arrow of the selection. Taking out the last sector gives `SectorSelection.None`.
    `BeginAddOrRemove` is the 3D rule (adds when it starts on an unselected sector, takes out when it starts on a
    selected one, so a click toggles).
  - `SectorSelectionGestures`: `ToolSelectsSectors(mode, tool)` (the tool/mode test that `Panel3DMouseDown` had inline,
    now shared) and `StartsMultiSelect(mode, tool, modifiers, insideSelection)`: exactly Ctrl+Shift with a tool that
    selects sectors, except two tools inside the selection, which keep Ctrl+Shift for themselves: the Group tool of
    Face Edit / Lighting (texturing, design 3.3 exception) and the Portal Digger of Geometry mode (Shift digs one
    precise step and Ctrl keeps the current room, design 4.1). Outside the selection Ctrl+Shift adds with both.
- 3D view (`Panel3D`, field `_sectorRegionDrag`; mouse down / move / up):
  - Ctrl+Shift click toggles the sector; Ctrl+Shift drag adds the rectangle when it started on an unselected sector and
    takes it out when it started on a selected one. Plain click/drag and Ctrl click are unchanged.
  - Exact-modifier fixes: mouse-up flip split is `ModifierKeys == Alt` and rotate sectors `== Shift` (was `HasFlag`);
    Face Edit rotate texture `== Shift` and mirror `== Control` (was `HasFlag`).
  - The Drag tool's Alt drag now smooths a shape too (it used to drag a shape without smoothing).
- 2D sector grid (`Panel2DGrid`): Ctrl+click toggles a sector, Ctrl+drag adds a rectangle, Ctrl+Shift click/drag takes
  out (design 3.3). Alt and right clicks still cycle the sector objects. Ctrl/Ctrl+Shift clicks on a selected trigger or
  portal area change the selection instead of opening the object (the modifier states the intent).

### Rendering (section 3.5)

- 3D: `RoomGeometry.hlsl` gains `uint SelectionMasked` at the end of the `ViewParams` cbuffer (offset 672, after
  `Arrows`; `LevelRenderer.ViewParams` matches, the struct keeps its explicit size of 768) and a
  `StructuredBuffer<uint> SelectionMask` at `VK_BINDING(3, 0)` / `register(t1)`: one bit per sector of the selection's
  bounds, row by row, 32 sectors to a word. `IsSectorSelected` replaces the bounds test of the vertex shader; with the
  flag at 0 it is the old rectangle test. The highlight stays a rectangle.
- The Vulkan RHI binds the first storage buffer of `Bindings.StorageBuffers` at binding 3: `VkDevice` adds the binding
  to the shared descriptor set layout (VS and FS) and a storage buffer pool size; `VkCommandList.EnsureDescriptorSet`
  writes it. Shaders that do not declare binding 3 are unaffected (the binding stays unwritten for them).
- `LevelRenderer` keeps one mask buffer (`BufferUsage.StructuredReadOnly`, created with its data, recreated only when a
  shape changes; a rectangle keeps the last buffer and sets the flag to 0) and binds it with the room pipeline in both
  the opaque and the hidden-room passes. Packing is `TombEditor.Core/Rendering/SelectionMask.Pack` (pure).
- `RenderScene.SelectionArea` (`RectangleInt2`) is now `Selection` (`SectorRegion`); `Panel3DLevel` passes the region.
  `LevelLookRenderer` passes its rectangle (implicit conversion). `EditorGeometryRenderer.EmitSectorSplits` draws the
  split ribbons only on selected sectors.
- 2D grid: a rectangle is drawn as before (outline only). A shape gets a light fill (selection colour at 30 % of its
  alpha) over its sectors and a 2 px outline inside its border, both as one frozen `StreamGeometry` each.
- Shaders: `RoomGeometry.vs.spv` and `RoomGeometry.ps.spv` were rebuilt with glslang (dxc is not available here):
  `glslangValidator -D -V -S vert -e vs_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets --invert-y` and
  `-S frag -e ps_main ... --hlsl-offsets --hlsl-dx-position-w`, both checked with `spirv-val --target-env vulkan1.1`.
  Before changing the shader I rebuilt the unchanged HLSL with these flags and ran all 85 tests of
  `TombEditor.Core.Tests` on Lavapipe with validation: all passed, so the glslang build matches the dxc layout
  (`--hlsl-offsets` gives the same cbuffer offsets as `-fvk-use-dx-layout`). **The owner must rebuild both with dxc on
  Windows (`dotnet build -t:CompileShaders` in TombLib/TombLib.Rendering.Graphics) and commit them.** No other shader
  was rebuilt.

### Shape tools and smooth edits (section 1 B, 3.2)

- `TombEditor.Core/SectorEditing/SectorRegionRing.CornersAround(region)` (pure): the corners of the sectors outside a
  region that a sector of the region touches (sides and corners), each once, ordered. For a rectangle it is exactly the
  old ring (sides plus the four diagonal corners).
- `EditorActions.EditSectorGeometry` smooths a shape: the corners of the ring move with the region (through portals,
  with the same floor/wall rule as before); edge/corner arrow trimming applies only to whole rectangles, so a shape
  moves whole. The `ArgumentException` for a smooth edit of a shape is gone. The rectangle path is unchanged (only
  re-indented into an `else`, and the local `smoothEdit` moved up so both paths share it).
- `SectorServices.Raise` (core of `geometry.raise`) no longer refuses `smooth` with cells; `ISectorServices` remarks
  say what a smooth raise of cells moves, and so do the descriptions of `smooth` and `arrow` that the model reads
  (with smooth and cells that do not fill the area, the arrow is not used). `AgentCommands.txt` and
  `docs/agents/tombeditor-commands.md` carry the new descriptions. The refusal row of `SectorGroupTests` is replaced by a test that the smooth
  raise of cells completes and moves the corners the gap shares with the cells.
- `ShapeGroup` and `ApplyHeightmap` (P3-S2 already laid them over the bounds) write through
  `TombEditor.Core/SectorEditing/SectorRegionCorners.ModifyHeight` (moved out of `EditorActions.ModifyCornerHeight`,
  unchanged), so the filter that keeps unselected sectors still is tested on Linux. `SmoothRandom` (one noise field
  over the bounds, written only to the region's sectors) is unchanged from P3-S2.

### Refusals, status bar

- Keys/menu (`SectorCommandWrappers`): a selection that splits into more than `SectorRect.MaxCells` (256) rectangles is
  refused with a toast ("The selection splits into N rectangles, and the sector commands take at most 256. ...")
  instead of reaching the core as invalid arguments. The other rectangle-only refusals were built in P3-S2 and are now
  reachable from the UI (copy, add trigger/portal, split room, create adjoining room / portal digger, split sector
  object).
- Status bar: the `y = [min, max]` heights of a shape count only its own sectors
  (`TombEditor.Core/Selection/SectorRegionHeights`, rectangles call the old `Room` methods); the size keeps
  "(N sectors)" for shapes (from P3-S2).

## Owner to confirm (section 4 recommendations taken)

- Ctrl+Shift at the press now always means multi-select for tools that select sectors, including the Drag and shape
  tools: pressing Ctrl+Shift before a shape-tool drag no longer starts a precise Floor2 drag; press the modifiers after
  the drag has started (the drag reads them at each move). Only the Face Edit Group tool (design 3.3) and the Portal
  Digger (design 4.1: a precise dig that keeps the room) keep Ctrl+Shift inside the selection.
- With tools that do not select sectors (Brush, Pencil, Fill in Face Edit), Ctrl+Shift click now paints like a plain
  click; before, the `HasFlag` test made it rotate the texture.
- Alt+Ctrl or Alt+Shift click no longer flips the split, and Shift+Ctrl click no longer rotates sectors (exact modifiers,
  design 3.3).
- The 2D grid fills shapes only; rectangles keep the outline-only look.
- More than 256 rectangles: a toast in the keys (the agent limit is unchanged).
- A smooth edit of a shape ignores the edge/corner arrow (moves the whole shape).

## Tests

Run on Linux (after the full solution build, Debug x64, 0 errors, no new warnings in touched files):

- `TombEditor.Core.Tests` with Lavapipe and validation (`VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json
  TOMBEDITOR_VK_VALIDATION=1`): 106 passed, 0 failed, including every existing Vulkan renderer test (the new storage
  buffer binding and the glslang shaders raise no validation error) and the new tests:
  - `Rendering/SelectionMaskTests`: packing (row order, several words, empty), and a Lavapipe render of a room from
    above with a shape (square with a hole, a missing corner, a sector touching at a corner, a sector on its own):
    away from grid lines every pixel of the selection colour lies on a selected sector and every selected sector shows
    it; then the bounds rectangle after the shape, the same shape again (identical pixels) and another shape in the same
    bounds. With `TOMBEDITOR_RENDER_DIR` set it writes `selection-mask.png` (a copy is in the scratchpad as
    `p3s3-mask.png` for the owner).
  - `Selection/SectorRegionDragTests`, `Selection/SectorSelectionGesturesTests`, `Selection/SectorRegionHeightsTests`,
    `SectorEditing/SectorRegionRingTests`, `SectorEditing/SectorRegionCornersTests` (a checkerboard dome over its
    bounds equals the rectangle dome on its sectors and leaves the others flat).
- `TombEditor.Tests` and `TombLib.Tests` (run without the Vulkan variables, as the baseline was made): no failure
  outside `Tools/CloudSession/linux-test-baseline.txt` except the new WPF-bound test below, which is added to the
  baseline. With the Vulkan variables set, `TombLib.Tests` also fails
  `RenderSurfaceTests.InterruptedDrawDoesNotBlockAnotherSurfaceOrReuseItsAcquireSemaphore`, which stops at
  `Thread.SetApartmentState` (COM is not supported on Linux) before any Vulkan call; it is Inconclusive without them.

- Review fixes (second commit): `SectorSelectionGesturesTests` (5/5, with the Portal Digger case) and
  `TombEditorAgentReferenceTests.TheCommittedReferenceIsCurrent` (the reference written from the catalog matches
  `docs/agents/tombeditor-commands.md`) pass on Linux. The `AgentCommands.txt` golden was edited by hand (the two
  description strings have no characters that JSON escapes); `TombEditorAgentRulesTests` and
  `TheReferenceDescribesTheCommandsAsTheProgramDoes`, which check it and the descriptions against the real host, need
  WPF and are in the baseline: run them on Windows.

Need Windows:

- `Tests/TombEditor.Tests/Composition/SectorGroupTests.ASmoothRaiseOfCellsAlsoMovesTheCornersThatTheSectorsBetweenThemShareWithTheCells`
  (new) and `ACoreThatIsGivenWrongArgumentsOrCannotRunEndsWithoutAnyBox` (one row removed).
- The whole of `TombEditor.Tests`, especially `Characterization/*` (rectangles must behave exactly as before),
  `SectorGroupTests`, `Surfaces/*`, `Controls/Panel3D/LevelViewportTests` (Vulkan), `LookCommandTests`.
- `TombLib.Tests` Vulkan surface tests and WadTool viewport tests (the shared descriptor layout gained binding 3).

## Check by hand on Windows

- Rebuild the two RoomGeometry .spv with dxc (`dotnet build -t:CompileShaders`), run the Vulkan tests again, and commit.
- 3D view, Geometry mode, Selection tool: Ctrl+Shift click toggles sectors; Ctrl+Shift drag from an unselected sector adds,
  from a selected one removes; plain click/drag replaces; clicks inside cycle arrows; Alt click flips, Shift click
  rotates, Ctrl+Alt / Ctrl+Shift do neither. The shape is drawn with holes, with the arrows, in all modes (Geometry,
  Face Edit tint/outline), and the split ribbons (highlighted split) only on selected sectors.
- Raise/lower (Q/A, W/S, with smooth), Drag tool with and without Alt, Ramp/Pyramid/Bowl/QuarterPipe/HalfPipe, Terrain,
  smooth/sharp random, flatten, set wall/floor, flags, fill texture, Group texturing (Ctrl+Shift inside the selection
  still subdivides without unifying; outside it adds sectors), grid paint, ghost blocks on a shape.
- Refusals with a shape: copy sectors, add trigger, add portal, split room, crop (acts on the bounds), create adjoining
  room, portal digger, split sector object; a selection of more than 256 rectangles with Q/A.
- 2D sector grid: Ctrl+click toggles, Ctrl+drag adds, Ctrl+Shift drag removes; fill and outline of a shape; drag-pan
  while dragging still follows.
- Status bar: Area/Size text and "(N sectors)", heights of a shape with a deep hole in its bounds.
- WadTool and SoundTool viewports still draw (shared Vulkan layout change).

## Not verified

- Nothing of the WPF side ran here (mouse handlers, 2D grid drawing, status bar, the toast, EditorActions paths).
- The dxc build of the changed shader (only glslang ran). If dxc rejects anything, the HLSL is the source of truth.
- The 3D render was checked in Geometry mode only; Face Edit uses the same `IsSectorSelected` in the vertex shader.

## Left out

- Halves (next item): no half cell, no `SectorPart`, nothing reserved in the shader for them.
- The CPU path `SectorTextureDefault.SelectionArea` in TombLib.Rendering is not set by any caller of the Vulkan renderer
  and was left as it is.
- The agent `cells` limit (256) is unchanged; `sectors.get` still takes no cells.

## Library candidates (IDEKit)

None: nothing here touches the command framework.
