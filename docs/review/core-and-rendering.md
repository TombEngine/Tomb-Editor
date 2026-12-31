# core-and-rendering

Area: `TombEditor.Core/**`, `TombLib/TombLib.Rendering/**`, `TombLib/TombLib.Rendering.Graphics/**`. Read at 393577b4e. Nothing was built, run or changed; "proven" means traced through the code, not reproduced.
`TEC/` = TombEditor.Core/, `TE/` = TombEditor/, `RG/` = TombLib/TombLib.Rendering.Graphics/, `RP/` = TombLib/TombLib.Rendering/Rendering/Preview/.

## Verdict

The area can ship; no blocker found. Debt is light in the state, settings and sector code of TombEditor.Core and medium in the renderers.
The services (session, selection, modes, picks, settings, statistics, lighting) are small, documented and consistent. The parallel lighting is safe as far as reading shows.
Two findings are serious: a lost graphics device ends all drawing until a restart, and the autosave clean-up can delete the backups of another level (default settings).
Next to them, any drawing failure silently turns on a low quality mode that the program has no switch for.
The renderer debt is size and noise, not wrong design: five files of 870 to 1626 lines, an abstraction with about ten members that nobody uses, 57 manual optimization attributes and many comments about a renderer that is gone.
Worth fixing before testers get it: 1, 2, 3 (all small, or a small first step).

## Findings

### 1. The autosave clean-up deletes the backups of another level
- Kind: error. Severity: serious (backups are lost; the level files are never touched).
- `TEC/AutoSave/AutoSaveBackups.cs:63-78` (`DeleteOldest`), called at :58; defaults in `TEC/Settings/GeneralSettings.cs:74-92` (date first, separator " ", clean-up on, 10 kept).
- The backups of a level are found by a wildcard only. With the defaults the pattern of `Palace.prj2` is `* Palace.backup.prj2`, which also matches `2026-12-22 10-00 Lost Palace.backup.prj2`. Two levels in one folder, `Palace` and `Lost Palace`: every autosave of `Palace` counts both and deletes the oldest of the mix, so after ten autosaves of `Palace` all backups of `Lost Palace` are gone. With the date last, `Cave` takes those of `Cave 2` in the same way. The remark of `Write` says that only backups of the level count; the test uses `MyLevel` and `OtherLevel`, where neither name ends with the separator and the other.
- Also: "Autosaves kept" may be 0, and then the backup just written is deleted while the user is told that it was saved.
- Suggestion: after the wildcard, keep only names whose rest parses with `DateTime.TryParseExact(rest, options.DateFormat, ...)`. Add the two cases to `AutoSaveBackupsTests`. Lowest count 1.
- Risk: low (after a change of the date format old backups are no longer cleaned up). Effort: S. Proven. When: before the merge.

### 2. A lost graphics device ends all drawing until the program is restarted
- Kind: error. Severity: serious.
- `RG/Backends/Dx11/Dx11Device.cs:560-565`, `RG/Backends/Vulkan/VkDevice.cs:1119-1131` (every result other than success throws), `TombLib/TombLib.WPF/Controls/Rendering/RenderingPanel.Errors.cs:25-45`, `TombLib/TombLib.WPF/Controls/Rendering/ViewportDevice.cs:21,126-145`, `TE/MainWindow.xaml.cs:175-182`.
- Input: a driver update or a driver reset (GPU timeout) while an editor is open. `Present`, or the fence wait, throws; the panel stops for good; the one device of the thread is replaced only at shutdown and the panels are initialized once. The 3D view, the previews and the item browsers all stay dead. Editing and saving still work, so no level is lost.
- The text (`TombLib.json`, `Rendering.FatalError`) asks the user to report an error to the developers and does not say that a restart helps.
- `VkDevice.Dispose` (:733-786) makes it worse: `WaitIdle` calls `FlushUploads`, which can throw on a lost device before `_disposed` is set, so nothing is released at exit.
- Suggestion, step one: say "save your work and restart the program" in the text, and make `Dispose` survive a lost device. Step two: a device-lost exception in the abstraction, `ViewportDevice` drops the device and raises an event, and the panels initialize again.
- Risk: step one none, step two medium. Effort: S, then M. Proven by reading. When: step one before the merge, step two after.

### 3. Any drawing failure turns on safe mode for good, and no option turns it off
- Kind: error. Severity: minor (looks serious to the user: textures of large levels stay blurry).
- `TE/Controls/Panel3D/Panel3D.cs:221`; `TEC/Settings/ViewportSettings.cs:78`; read at `TE/Controls/Panel3D/Panel3DInit.cs:18`, `TE/Commands/Navigation/LookServices.cs:76`; effect at `TEC/Rendering/LevelRenderer.cs:520-522` and `TEC/Rendering/TextureAtlas.cs:203-216`.
- Every failure (finding 2 included) stores `SafeMode = true`. From then on the level atlas has 8 layers of 2048 instead of 16 of 4096, 8 times fewer texels, and a level that does not fit gets its texture regions halved. The Options window has no entry and nothing tells the user; only a hand edit of the settings file undoes it.
- Suggestion: store it only when the failure is a lack of memory, and add the switch to the Options window.
- Risk: low. Effort: S. Proven. When: before the merge.

### 4. Smoothing next to a portal ignores the height of the other room
- Kind: error. Severity: minor (undo takes it back).
- `TEC/SectorEditing/SurfaceHeightEdits.cs:92-139` (`SmoothCorner`); callers :61 (Smooth area), `TE/EditorActions.cs:237` (smooth tool, `Panel3DMouseDown.cs:130`, `Panel3DMouseMove.cs:290`).
- Heights are relative to the room, but the sum adds those of the neighbor room behind a wall portal as they are, and writes the average into both rooms. Input: room A at Y 0 with its floor at 1024, room B at Y 1024 with its floor at 0 (level with each other), smooth the sector at the portal: both corners become about 512, so in the world one drops by 512 and the other rises by 512, and the seam opens. `SectorRegionRaise.cs` (corner comparison, `+ originSector.Room.Position.Y`) shows the right way.
- The code was moved unchanged from `EditorActions`, so it is not a regression.
- Suggestion: average in world heights and take the room position off again when writing. Add a test with two rooms at different heights.
- Risk: low. Effort: S. Proven. When: after.

### 5. "Grid walls in squares" writes nonsense heights when no selected wall touches a floor
- Kind: error. Severity: minor (undo takes it back).
- `TEC/SectorEditing/WallGrid.cs:66-113`; caller `TE/Commands/SectorServices.cs:245`.
- `minFloor` and `maxCeiling` start at `int.MaxValue` and `int.MinValue`. For a selection that holds only walls inside a block of walls, `TryGetCornerSteps` fails for each, the values stay, and the second loop divides every wall by them; the product with the step height overflows. The heights are not visible until a neighbor becomes a floor, and they are saved with the level. `Grid` (the other command) skips such walls.
- As in the code it was moved from. Suggestion: return when nothing was found. Risk: none. Effort: S. Proven. When: after (or now, it is one line).

### 6. A change of the game version leaves the 3D view stale
- Kind: error. Severity: minor (view only).
- `TE/Controls/Panel3D/Panel3D.cs:340-345` (the event is missing in this list, only :371 redraws).
- Caches that depend on the version: slope and slide overlays in the room meshes (`TombLib.Rendering/Rendering/SectorTextures.cs`), `TEC/Rendering/WadSceneGeometry.cs:88-105` (skin and TombEngine poses), `TEC/Rendering/TextureAtlas.cs:151` (horizon) and :177 (sprites only up to TR2).
- Input: a TR3 level with placed sprites, change the version to TR2 in the level settings without touching the wads: the sprites stay invisible, Lara keeps the old skin, until a wad or texture is reloaded.
- Suggestion: add `Editor.GameVersionChangedEvent` to the list. Risk: none. Effort: S. Proven by reading. When: after (one line, could go in now).

### 7. The low memory fallback works on Vulkan only
- Kind: error. Severity: minor.
- `TEC/Rendering/LevelRenderer.cs:497` catches `InsufficientMemoryException`; only `RG/Backends/Vulkan/VkDevice.cs:1115-1121` throws it. DirectX 11 maps E_OUTOFMEMORY to the base class `OutOfMemoryException`, which is not caught, so the view dies (and finding 3 follows). OpenGL never asks for an error after `TextureStorage` (`RG/Backends/OpenGL/GLDevice.cs:445-456`), so textures are black.
- Suggestion: catch `OutOfMemoryException` (covers both); check `glGetError` once after a storage call and throw the same type. Risk: low. Effort: S. Proven for the exception types; the driver behavior is not reproduced. When: after.

### 8. DirectX 11 accepts graphics cards that its shaders cannot run on
- Kind: error. Severity: minor (old hardware).
- `RG/Backends/Dx11/Dx11Device.cs:80-85` asks for feature levels 11.0, 10.1 and 10.0; the shaders are `vs_5_0`/`ps_5_0` (`TombLib.Rendering.Graphics.csproj`) and the limits at :143-144 are those of 11.0. On a 10.x card the constructor succeeds, the first shader fails, and `ViewportDevice` does not try the next backend, because it does so only when the constructor throws.
- Suggestion: ask for 11.0 only. Risk: none. Effort: S. Proven by reading. When: after.

### 9. Vulkan: one memory allocation per mesh may pass the driver limit
- Kind: error. Severity: minor. **Suspected.**
- `RG/Backends/Vulkan/VkDevice.cs:22-27` expects "a few hundred buffers". The level renderer holds one buffer per room and draw kind (three kinds, not dropped when the mode changes), a level has up to 1024 rooms (`Level.cs:20`), and object, preview and thumbnail meshes come on top. Many drivers allow 4096 allocations.
- Missing: the count on a real level of several hundred rooms after all three modes were shown, on such a driver.
- Suggestion: drop the meshes of the other draw kinds on a mode change, or take blocks from a shared allocation. At least correct the comment. Risk: low / medium. Effort: S / M. When: after.

### 10. The graphics abstraction is larger than what the renderers use
- Kind: over-engineered. Severity: none.
- No caller outside the abstraction and its backends (whole repository searched): `PushConstants` (`RG/Rhi/ICommandList.cs:44-49`; OpenGL throws, `GLCommandList.cs:275`; DirectX keeps `PushCb` for it, `Dx11Device.cs:39-40,119-126,171`; Vulkan a range in its layout, `VkDevice.cs:616`), `SetIndexBuffer`, `DrawIndexed`, `SetScissor`, `SetViewport`, `PushDebugGroup`/`PopDebugGroup` (works on OpenGL only), `TextureCube`, `ColorWriteMask`, `BorderColor`, `DepthBias`, `LoadOp.Load`.
- Some are also different per backend: `ColorWriteMask` and `BorderColor` work on DirectX only; `MipLevels == 0` makes mip levels on DirectX only (`GLDevice.cs:433`, `VkDevice.cs:903` use one).
- Suggestion: delete them from the interface and the three backends. The interface and the three backends themselves are justified: `ViewportDevice` falls back between them and the tests run on them. Comes on top of the capability flags in scout-tomblib 8.
- Risk: low (compiler finds the rest). Effort: M. Proven. When: after.

### 11. Resource bindings promise several slots, Vulkan binds one
- Kind: over-engineered / inconsistent. Severity: none today, a trap for the next change.
- `RG/Rhi/Descriptors.cs:351-359` promises several constant buffers, textures and samplers; `RG/Backends/Vulkan/VkCommandList.cs:183-188` and `VkDevice.cs:559-611` use slot 0. A second texture would work on DirectX and OpenGL and be ignored on Vulkan without a word.
- Every renderer uses exactly one, and keeps arrays of one element for it: `_scratchCbuf`, `_scratchTex`, `_scratchVbs` in LevelRenderer.cs:70, ObjectRenderer.cs:47, EditorGeometryRenderer.cs:48, ServiceObjectRenderer.cs:46, SpriteRenderer.cs:43, TextRenderer.cs:31, WadObjectPreviewRenderer.cs:362, GizmoRenderer.cs:34, ColoredPrimitiveBatch.cs:23.
- Suggestion: one handle each (uniform, texture, sampler, storage) in the binding descriptor; the arrays for those go. Same for the attachment arrays of the pass descriptor.
- Risk: low to medium. Effort: M. Proven. When: after, with 10.

### 12. `RenderScene` is a struct with about 50 fields and a constructor of about 48 parameters
- Kind: readability. Severity: none.
- `TEC/Rendering/RenderScene.cs` (242 lines); built at `TE/Controls/Panel3D/Panel3DLevel.cs:30`, `TEC/Rendering/LevelLookRenderer.cs:113` and about 40 times in the tests.
- Every new option is written four times (field, parameter, assignment, caller), and a swapped pair of bools compiles.
- Suggestion: `sealed record` with `required`/`init` properties; about 130 lines go, and the tests can use `with` on one base scene. One allocation per frame does not matter.
- Risk: low. Effort: M (the tests). When: after.

### 13. The renderers unpack the scene into long parameter lists
- Kind: readability. Severity: none.
- `TEC/Rendering/ServiceObjectRenderer.cs` (`Render`, about 24 parameters; `CollectMarkers` :491, about 20), `TEC/Rendering/EditorGeometryRenderer.cs:195` (takes the scene and also `scene.Level` and the projection).
- Nearly all come from the same `RenderScene`. Suggestion: pass the scene. Risk: none. Effort: S after 12. When: after.

### 14. `WadObjectPreviewRenderer.cs` has 1626 lines and several jobs
- Kind: structure. Severity: none.
- `RP/WadObjectPreviewRenderer.cs`: the public pose builder `WadMoveablePose` (:27-227), which the level renderer uses too, the texture atlas of the preview, the mesh cache, three bounds routines, and the drawing.
- Suggestion: `WadMoveablePose` to its own file first; then the preview atlas and the bounds. Risk: none / low. Effort: S / M. When: after.

### 15. `EditorGeometryRenderer.cs` has 1241 lines and draws six unrelated things
- Kind: structure. Severity: none.
- `TEC/Rendering/EditorGeometryRenderer.cs`: volumes, half markers, split ribbons, ghost blocks, flyby path and camera pyramid, all counting into fixed spans by `ref int`, with a retry loop when they are too small.
- Suggestion: one growable vertex list, and one file for each group that writes into it. Goes well with the shared growable buffer of scout-tombeditor 10. Risk: low. Effort: M. When: after.

### 16. Manual optimization that costs readability and may cost speed
- Kind: remains. Severity: none.
- 57 `[MethodImpl(... AggressiveOptimization)]` in TextureAtlas, ObjectRenderer, LevelRenderer, EditorGeometryRenderer, ServiceObjectRenderer, SpriteRenderer, WadObjectPreviewRenderer, GizmoRenderer and TextRenderer. `AggressiveOptimization` switches tiered compilation off for the method, so it gets no profile-guided optimization in .NET 10.
- `TEC/Rendering/TextureAtlas.cs:669-685` is a hand-written memory copy with AVX2 and SSE2; `Span.CopyTo` and `Buffer.MemoryCopy` do that.
- `Unsafe.Add` and `MemoryMarshal.GetReference` skip bounds checks in the small vertex writers.
- Suggestion: remove the attributes and the copy method; keep unchecked access only where a measurement asks for it. Compare one rebuild of a large level before and after. Risk: low. Effort: S. Proven that it is there; the speed is not measured. When: after.

### 17. Comments that explain the renderer by one that is gone
- Kind: remains. Severity: none.
- 65 lines with "legacy", "V2" or "classic", for example `LevelRenderer.cs:135-138,257-262`, `TextureAtlas.cs:61-63,77-79,745-757`, `ObjectRenderer.cs:165-172`, `WadObjectPreviewRenderer.cs:18-26`, `RG/Backends/OpenGL/GLDevice.cs:642-652`, `RenderScene.cs`, `ServiceObjectRenderer.cs`, `GizmoRenderer.cs`, `TextRenderer.cs`.
- Suggestion: keep the reason (why the value or the order), drop the history. "V2 renderer" tells a new developer nothing. Risk: none. Effort: S. When: after.

### 18. Wrong statements in comments and in one error text
- Kind: readability. Severity: minor for support.
- `RG/Backends/Vulkan/VkDevice.Swapchain.cs:236` sends the user to `%TEMP%\TombEditorVk.log`, which nothing writes (`DebugLog`, :515, goes to the debugger in debug builds). `VkDevice.cs:216-219` names the same file.
- `RG/Rhi/IRhiDevice.cs:59-62` says that resources may be created from any thread; the backends use plain dictionaries and `_nextHandle++`. Nobody does it today.
- Suggestion: drop the file name (the program's own log has the message), and write "one thread only". Risk: none. Effort: S. Proven. When: after.

### 19. The shader set-up for colored vertices is written out five times
- Kind: inconsistent. Severity: none.
- Same vertex (position and color), layout, view constants and pipeline description: `ColoredPrimitiveBatch.cs:27-35`, `GizmoRenderer.cs:46-54`, `EditorGeometryRenderer.cs:52-60` (two pipelines), `ServiceObjectRenderer.cs:69`. The block "pack the constants, take a span, update the buffer" is in every renderer.
- Scout-tomblib 17 names the first two only. Suggestion: one internal vertex type with its layout and pipeline factory in TombLib.Rendering, and an extension `UpdateBuffer<T>(handle, in T value)`. Risk: low. Effort: M. When: after.

### 20. `GizmoRenderer` cannot grow, though it looks as if it could
- Kind: readability. Severity: none.
- `RP/GizmoRenderer.cs:124-128`: `Push` stops counting at the capacity, so `n > _vbCapacity` is never true and a larger gizmo would be cut without a word. Today's maximum (about 7800 vertices) is under the 8192 there are. The other renderers count on.
- Suggestion: goes away with 19. Risk: none. Effort: S. When: after.

### 21. `TextRenderer` keeps a world projection that no program uses
- Kind: over-engineered. Severity: none.
- `RG/Text/TextRenderer.cs:183`: both callers project with `PrepareVisible` first and then pass `Matrix4x4.Identity` (`LevelRenderer.cs:255,479`, `RP/WadViewportRenderer.cs:114-115`).
- Suggestion: drop the parameter and the projection branch in `Render`. Risk: low (check the text tests). Effort: S. When: after.

### 22. `EditorTool` compares without its grid size
- Kind: inconsistent. Severity: none today.
- `TEC/EditorState.cs:33-60`: a mutable class with hand-written `==`, `Equals` and `GetHashCode` that leave out `GridSize`. `TEC/Modes/ModeService.cs:86` compares the three members by hand for that reason. The next `==` will miss a change of the grid size.
- Suggestion: `sealed record EditorTool` with `init` properties; `ModeService` can then use `==`, and `ToolOrder.ToolAt` `with`. `TextureSelection` (:201-232) likewise as `record struct`. `EditorAction.cs` in the same folder is the other file still in the old shape (`IEditorAction` as a marker, one implementation of `IEditorActionPlace`).
- Risk: low (users that set properties need `with`). Effort: S. Proven. When: after.

### 23. `EditorToolType` works by the order of its values
- Kind: readability. Severity: none.
- `TEC/EditorState.cs:14-19` ("Do not modify enum order after drag tool!"), `TEC/Modes/ToolOrder.cs:30-31`, `>= EditorToolType.Drag` in the selection gestures, `type <= HalfPipe` in `EditorActions.ShapeGroup`.
- Suggestion: extension methods next to the enum (`IsShape()`, `DragsGroup()`), and a plain array of tools per mode in `ToolOrder`, which also replaces its switch. Risk: low. Effort: S. When: after.

### 24. `SectorTextures.cs`: hundreds of lines of nested switches and a default nobody uses
- Kind: readability. Severity: none.
- `TombLib/TombLib.Rendering/Rendering/SectorTextures.cs:253` on (`GetSelectionTexture`): arrow by direction by split. A table of (arrow, direction) to picture says the same and can be checked at a glance. No unit test calls the method (only rendering tests go through it), so write one that compares every input with the old result first.
- `SectorTextureDefault.Default` (:66) has no user; `SectorTextureGetDelegate` (:51) has one implementation and one consumer (`LevelRenderer.cs:46`): pass the object. The options are public mutable fields.
- Risk: low. Effort: M for the table, S for the rest. When: after.

### 25. `SectorRegionRaise.Apply` is one method of about 215 lines with a `goto`
- Kind: readability. Severity: none.
- `TEC/SectorEditing/SectorRegionRaise.cs:73-287`: planning, the kind of smoothing, the smoothing of rectangles and of shapes, and the raise. The `goto EditSector` runs the edit a second time for the sector behind the portal. Twelve parameters, five of them bool.
- Suggestion: `SmoothAround(...)` and `EditSector(...)` as own methods, and an options record for the flags. Do not touch the order of the edits. Risk: low (`SectorRegionRaiseTests` covers the edit). Effort: M. When: after.

### 26. The loop over a region has five spellings
- Kind: inconsistent. Severity: none.
- `x`/`z` over the bounds with `region.Contains` (`SectorFlagEdits.cs`, five times, `WallGrid.cs`, three times, `SurfaceHeightEdits.cs`, `SectorRegionRaise.cs`), `AreaUtils.PerformActionOnArea` (`RealignToStepHeight`), `region.SectorsWidened()` (`Average`, `Flatten`, `SectorShapeEdits`), `region.Resolve(room).Cells` (the half rules).
- The way to keep: `foreach (VectorInt2 position in region.SectorsWidened())`. Keep the explicit X-then-Z loops only where the order matters, which `WallGrid.Grid` says in a comment; `SectorsWidened` goes Z first, the hand-written loops X first, so check that nothing depends on it.
- Risk: low. Effort: S. When: after.

### 27. Smaller remains in the OpenGL and Vulkan backends
- Kind: remains. Severity: none.
- Written and never read: `GLResources.cs:27` (`IsDepth`), :41 (`Topology`), :53 (`SamplerLocations`), `VkDevice.Swapchain.cs:247,267` (`ImageLayouts`). `GLDevice.cs:122` unmaps a buffer that is never mapped. `CullModeMaterial` (`GLResources.cs:69`) repeats `Rhi.CullMode`.
- `GLDevice.cs:621-623` walks the list of extensions for every sampler; ask once in the constructor.
- `WaitIdle` in the interface has one outside user, `LevelRenderer.cs:996`; Vulkan defers its deletes itself, so it can become internal.
- Risk: none. Effort: S. When: after.

### 28. DirectX takes the first graphics card, Vulkan the fast one
- Kind: inconsistent. Severity: minor (laptops with two cards).
- `RG/Backends/Dx11/Dx11Device.cs:71` (`EnumAdapters(0)`); Vulkan prefers the discrete card. The same program can draw on different cards depending on the API, and the slow one on DirectX.
- Suggestion: `IDXGIFactory6.EnumAdapterByGpuPreference` with a fall back to adapter 0, or say in a comment that the card of the display is wanted. Risk: low. Effort: S. Proven that they differ; the effect was not measured. When: after.

### 29. Two nullability and naming leftovers in `LevelRenderer`
- Kind: readability. Severity: none.
- `TEC/Rendering/LevelRenderer.cs`: `_objects`, `_sprites` and others are nullable though the constructor always sets them, so `?.` hides nothing but noise; `RenderFrame` (:249) is about 235 lines, with one block for each pass that could be a method; static loggers are `_logger` in `TextureAtlas` and `s_logger` elsewhere (keep `s_logger`).
- Risk: none. Effort: S. When: after.

### 30. `CameraRequests` and `ShellCommands` only forward (keep them)
- Kind: result, no change asked. `TEC/Viewport/CameraRequests.cs`, `TEC/Shell/ShellCommands.cs`, `TEC/RequestTarget.cs`. They look like empty layers, but they let the core call a view that attaches later and let tests run without one. `IGraphicsDeviceSource` also has a test double.

## Checked and good

- Parallel lighting (`TEC/Lighting/LevelLightingService.cs`): a room reads only its own sectors, lights and geometry plus the level settings and writes only its own geometry; colors are stored on the calling thread; `LitRoomState` compares all inputs; one message at the end.
- Resizing, minimized windows, the multisample fallback and deferred deletes on Vulkan; rebuilding of the atlas; invalidation of room visibility, ghost blocks and seams. Mapped vertex writes on Vulkan: each caller writes a range once per frame.
- `LevelStatisticsService`: snapshot, one count at a time, merged requests, dropped after the session ends.
- Settings host, import of the old configuration, sessions, selection and its repair, mode and pick services, flyby edit session, `LookCamera`: small, clear, documented and tested. No WPF in TombEditor.Core.
- No scout entry in this area was found to be wrong.

## Not looked at

- The HLSL shaders and the generated GLSL and SPIR-V; the second half of `SectorTextures.cs` and `SectorColoringInfo.cs` (sampled only); `DeviceFontMetrics`, `GlyphFontSet`.
- `ConnectedHalvesPlan`, the undo parts outside `UndoBlocks`, and the message records.
- The declarations in `TEC/Settings` one by one (default values against the old ones), and docs/work-plan.md beyond searches.
- Anything that needs a run: speed, memory, real driver loss, OpenGL and Vulkan on real cards, pixel differences between the backends.
