# AG-05: Look

Branch `agents/AG-05`, cut from `a0cdf22c`. Built and tested on Linux; the full solution builds with 0 errors.

## What was built

One new Query, `view.look`, in the Navigation group (category "View", beside `view.focus`). It draws a picture of
the level offscreen with a camera of its own and attaches it to the answer as a PNG, the way `textures.preview`
attaches its tiles (`CommandContext.Attach`, `image/png`; the MCP layer turns it into an image block).

| Id | Kind | What it does |
| --- | --- | --- |
| `view.look` | Query | Frames a room, an area of a room or an object as `view.focus` does (`room`, `area`, `object`), or turns around a point (`target` with `heading`, `pitch`, `distance`), or stands at a point and looks at another (`position` and `target`). Draws the level on its own offscreen surface of the new renderer and reads it back; the view, the camera and the selection of the user do not move and no undo step is made. Answers the start room, the drawn rooms (slots, at most 64 listed, with the count), where the camera stood and looked (world units), heading, pitch, distance and field of view (degrees), the size, the shading and a fingerprint of the pixels. |

Arguments and their units (all described for the model in `TombEditor/Commands/Navigation/LookArguments.cs`):

- Camera: exactly one of `room` (+ optional `area`), `object`, or `target` (+ optional `position`). `heading` in
  degrees, 0 looks toward +Z (north with the default directions of the editor), 90 toward +X; `pitch` in degrees from
  -90 to 90, positive looks down, 90 is a floor plan. Defaults are the angles of the reset of the editor's camera
  (heading 0, pitch 0.6 rad = about 34.4 degrees). `distance` in world units, 1 to 1000000; by default the distance of
  `view.focus` (`ViewFocus`: 0.8 sectors per sector of the diagonal of the span plus 2.1 sectors; 3 sectors for an
  object or a bare target). With `position` and `target`, heading, pitch and distance are refused (they follow from
  the points). `fieldOfView` 10 to 120 degrees, default 50 (the default of the options).
- Size: `width` and `height` from 64 to 1024 pixels, default 768 x 512.
- Draw options: `shading` (`textured` default = Face edit mode, `lit` = Lighting mode, `geometry` = Geometry mode
  with sector colors and grid), `rooms` (`room`, `portals` default, `all`), `moveables`, `statics`,
  `importedGeometry`, `markers` (lights, cameras, sinks, sound sources and the TR1/TR2 sprites) all on by default,
  `ghostBlocks` and `volumes` off, `horizon` on, `roomLabels` off, `markTarget` on (outlines the framed area, tints the
  framed object, as a selection is shown).
- Rendering options taken from the user's configuration: portal depth, grid line width, object texture quality,
  safe mode, sprites for service objects, antialiasing, and the color scheme (sector colors, background, flip room color).

The numbers above are editor numbers (the camera reset of `Panel3DCamera.ResetCamera`, `ViewFocus`, the options), not
engine numbers; no engine source was involved.

### Layering

- Renderer-independent, in `TombEditor.Core/Navigation/` (tested on Linux, no device):
  - `LookCamera`: the look's orbit camera (target, heading, pitch, distance, field of view) made from two points, from
    a `ViewFocus` or from its parts, with range checks; `ToCamera()` gives the editor's `ArcBallCamera`, so a look
    projects exactly as the 3D view does.
- Rendering, in `TombEditor.Core/Rendering/` (thin over the new renderer):
  - `LookOptions` (+ `LookShading`, `LookRoomScope`) and `LookRequest`: what a look draws.
  - `LevelLookRenderer`: chooses the rooms with `RoomVisibility` (as the 3D view does), builds a `RenderScene`, and
    draws it with a fresh `LevelRenderer` on a fresh `OffscreenSurface` of the given device, reads it back into an
    opaque `ImageC`, and disposes both. A look keeps no meshes or atlas between looks, so it never draws stale
    geometry and needs no editor events; the cost is building the atlas for each look.
- Start room of a camera given by points (`LookCamera.FindStartRoom`): the room whose open space holds the camera, else
  the target, found by the existing level analysis `LevelSpace.Probe` (`TombLib.LevelData.Analysis.Spatial`, the same answer as `space.at`:
  walls, diagonal halves and wall portals handled, flip rooms left out). Only a probe whose place is `Open` counts.
- Command layer, in `TombEditor/Commands/Navigation/`: `LookArguments.cs` (arguments, answer, `LookAnswer`),
  `ILookServices` / `LookServices` (argument checks, framing, start room, request, PNG and fingerprint),
  `IGraphicsDeviceSource` / `ViewportGraphicsDeviceSource` (the device of the calling UI thread, shared with the 3D
  view and the previews). The look runs on the UI thread that runs commands, on the same device and queue as the
  editor's viewports, and never touches the viewport's camera or surface.

### Changes to existing code (only what was needed)

- `TombLib/TombLib.WPF/Controls/Rendering/ViewportDevice.cs`: `internal` -> `public` (with XML docs), so Tomb Editor
  can draw on the shared device of the UI thread.
- `NavigationCommandIds` (+ `Look`), `NavigationCommandContributor` (one more constructor parameter and the Query),
  `TombEditorServiceCollectionExtensions` (two registrations).
- `TombEditorAgentRules`: `view.look` on the allow-list after `view.focus` (a Query, so recommended);
  `TombEditorAgentDefinition.Instructions` gains one sentence about it.
- `TombEditor.json` (EN): `Navigation.Look` and `Navigation.LookDescription`.
- `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`: the `view.look` block, generated on Linux from the
  built assembly with `CommandDescriptor.Create` (the same call the contributor makes); the generator reproduced
  the existing `view.focus` block byte for byte first.
- `TombEditorAgentRulesTests`: `view.look` is counted as a Query and with the history and view commands (it needs a
  graphics device, so the strict runs of the fixture leave it out; `LookCommandTests` cover it). The count in
  `Actions()` now uses the union of the two sets, since `view.look` is in both.

## Tests

Run on Linux (passed):

- `Tests/TombEditor.Core.Tests` in full on Lavapipe (`TOMBEDITOR_VK_VALIDATION=1`,
  `VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json`, `dotnet test` of the net10.0 dll): 65 passed, 0 errors of
  the validation layer. New:
  - `Navigation/LookCameraTests` (no device): two points round-trip through heading, pitch and distance and the
    renderer camera stands at the position; the meaning of heading and pitch; the target lands in the middle of the
    picture for any size; an orbit of `ViewFocus.OfRoom` with the default angles is the editor's camera reset;
    out-of-range cameras are refused.
  - `Rendering/LevelLookRendererTests` (Vulkan): two rooms with red and green floors seen from above: the picture has
    the asked size and is opaque, each floor shows where it projects, the gap shows the background, the room scope
    decides which rooms are drawn (checked by a mutation: drawing every room fails it), rooms not joined by portals
    are not reached, no start room draws every room, room labels draw over the room; two looks from different
    cameras on one device each draw what their camera sees and leave nothing behind.
- `Tests/TombLib.Tests` `LevelSpaceTests`, `RepositoryHygiene` and architecture tests: 20 passed. New in
  `LevelSpaceTests`: where two rooms joined by a wall portal overlap, a point is in the room whose open space holds it,
  not in the room of the earlier slot (the start room of a look given by points).

Need Windows (compiled, fail on Linux for want of WPF like the rest of `TombEditor.Tests`):

- `Tests/TombEditor.Tests/Composition/LookCommandTests.cs` (new): the Query and its English texts; eleven argument
  refusals that never ask for the device; no device -> Unavailable with the reason; on Vulkan
  (`TOMBEDITOR_VK_VALIDATION=1`, otherwise Inconclusive) a look attaches one PNG named in the answer, of the asked
  size, and leaves the selection, the camera (no camera event) and the undo history of the user alone.
- `TombEditorAgentRulesTests` (golden, kinds, permissions) and `NavigationCommandTests`.

## Check on Windows

1. Run `Tests/TombEditor.Tests` (`LookCommandTests`, `TombEditorAgentRulesTests`, `LocalizationKeyTests`). If the
   `AgentCommands` golden differs, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff (only the `view.look`
   block should change).
2. Run `Tests/TombEditor.Core.Tests` with `TOMBEDITOR_VK_VALIDATION=1` on a Windows machine with Vulkan.
3. In the app, connect an agent and run `view.look` on a real level: room, area and object framing, a floor plan
   (`pitch: 90`), `position`/`target`, each shading, `rooms: all`, `roomLabels`. Check that the 3D view does not move
   or flicker, the selection stays, and the picture matches what the 3D view shows from the same angle.
4. Time a look on a large level (each look builds its own texture atlas) and watch the GPU memory with safe mode off.
5. How the MCP client shows the PNG (same path as `textures.preview`).

## Not verified

- Nothing ran in the real app; the shared Win32 device path (`ViewportDevice.Get` on the UI thread) is only compiled.
- `lit` shading is drawn as the Lighting mode draws it, from the room lighting the level holds; it was not checked on
  a lit level here.
- The room label test needs a system font (DejaVu on Linux, Segoe UI on Windows).

## Left out

- Caching the renderer between looks (meshes and atlas). A cache would need the editor's change events, as the 3D view
  has; a fresh renderer per look is always right. Worth doing only if looks prove slow on large levels.
- Object labels, cardinal-direction labels, light meshes, bounding boxes, illegal slopes and slide directions are not
  offered as draw options; the 3D view has them, and each is one more flag on `LookOptions` and `RenderScene`.
- Flyby camera previews (looking through a flyby camera) are not offered; `position` and `target` cover a camera
  placed by hand.
- Several looks at once (later, several agents) need no extra work in the look itself: each look owns its camera,
  renderer and surface. They are serialized by the UI thread that runs commands.

## For the coordinator

- The Tomb Editor row of "Where it stands" in `docs/agents.md` could add "`view.look` (pictures of the level from a
  camera of the agent's own)"; left alone to avoid conflicts.

## Library candidates (IDEKit)

None. Image attachments are already supported by `Nickelony.Toolkit.Commands` (`CommandContext.Attach`) and its MCP
layer.

## Review fixes (round 1)

- Should, verified and fixed: `LookRooms.Holding` found the start room of a camera given by points with a box over
  every sector of a room, walls included, first slot wins; in the two overlapping columns of rooms joined by a wall
  portal it named the room of the earlier slot even where the point was in the open space of the other. `LookRooms`
  and its test are deleted; `LookServices` asks `LevelSpace.Probe` and takes the room only when the place is `Open`.
  The descriptions of `rooms` and of the answer's `room` now say "the room whose open space holds the camera (else the
  target)"; the `AgentCommands` golden is updated to match. The guard of the probe is the new `LevelSpaceTests` case
  above (runs on Linux). The choice of the start room (camera first, then target) was not tested: `LookCommandTests`
  runs no successful look with `position` and `target`. At the wave 3 merge it moved to `LookCamera.FindStartRoom`
  (`TombEditor.Core/Navigation`), which `LookServices` calls, and `LookCameraTests` (TombEditor.Core.Tests, runs on
  Linux) covers a camera in the room, a camera in a border wall that falls back to the target's room, and neither
  point in a room.
- Nit, fixed: a look now takes `Rendering3D_UseSpritesForServiceObjects` (`LookRequest.UseServiceSprites`, passed to
  `RenderScene`), as the 3D view does.
- Nit, fixed: `LevelLookRenderer.Render` uses `using var` declarations.
- Nit, left: a shared focus-target resolver for `view.focus` and `view.look`. `NavigationServices.Focus` interleaves
  resolving with selecting (it selects the room before it checks the area), so sharing the resolution would change
  when `view.focus` selects; that is out of this item.
- Tests run on Linux after the fixes: `TombEditor.Core.Tests` in full on Lavapipe (65 passed), `TombLib.Tests`
  filtered to `LevelSpaceTests`, `RepositoryHygiene` and architecture (20 passed). Full solution build: 0 errors.
