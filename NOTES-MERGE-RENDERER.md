# Merge of the renderer branch (`wpf_new_renderer`) into the agent and architecture work

Our side is `integration/stage` (34581434d); the other side is the tip of `wpf_new_renderer` (3ac22de3b), 149 commits
since the last common renderer state (c1af9689d). Both sides are complete in the result. Every file of
`git diff --name-only c1af9689d wpf_new_renderer` (208 files) was compared line by line with the merged tree; a line of
that diff that is not in its old file is either in the file named under "Changes that live in another file" or in the
table "Where the two sides disagreed".

Built and tested on Linux. WPF, Direct3D 11 and WGL cannot run there: see "Check on Windows".

**The two DirectX 11 room shaders are stale.** `RoomGeometry.vs.dxbc` and `RoomGeometry.ps.dxbc` are the files of the
renderer branch, compiled from its version of the shader. Only FXC on Windows can compile them. Until
`dotnet build -t:CompileDesktopShaders` has run in `TombLib/TombLib.Rendering.Graphics` and its files are committed, the
DirectX 11 backend draws the faces of split sectors with a wrong blend mode in the textured views (our vertices name the
half of a split sector in bits that the old pixel shader reads as the blend mode), and draws a selection that is not a
rectangle, and the selection and arrows of split sectors, wrong. Vulkan (the default) and OpenGL have the merged shader.

## Where the two sides disagreed

| Behaviour | Renderer branch | Agent and architecture branch | Kept, and why |
|---|---|---|---|
| Back of a double-sided face in the geometry view | Drawn, so a repaint rebuilds the geometry mesh of a room with such faces (efdfa307e) | Not drawn: double-sided is a texture attribute, and the geometry view shows no textures (ec81856c8, issue #1272) | Ours, a deliberate fix. With it the geometry mesh never depends on a repaint, so `InvalidateRoomTextures` keeps it in every case: the saving of efdfa307e now covers all rooms |
| A repaint while "Draw seam cracks" is on | A repaint refreshes only the textured meshes (efdfa307e) | The seam tint of the geometry view reads the textures of the faces, so a repaint rebuilds that view (8b5edc667) | Both: the cheap path of efdfa307e, and the full rebuild only while the seam cracks are shown |
| Message over a missing texture | Wrapped, trimmed text (ccd07cd9b), then an `EmptyState` over the main texture map, with the full text as tooltip (601b1996f) | One `EmptyState` inside every texture map, localized texts, hand cursor (ae56438d8) | One mechanism, ours, because it covers all texture maps. From 601b1996f: the trimming in the `EmptyState` template and the tooltip, now on every texture map and on the item and geometry previews. The second overlay, `BuildMissingTextureMessage` and the two view model properties are gone |
| Undo of an imported geometry's options | Restores visibility, lighting and material options with a capture in `Undo.cs` (27911c80a) | `ObjectStateCaptures.ImportedGeometry` captures the same values and the rotation for other edits; the property step restored only model, scale and color | The behaviour of 27911c80a, through the capture we already had, so there is one capture |
| Undo of a flyby camera's properties | Without depth of field | With depth of field (4acd65d15) | Ours, in the array form of the renderer branch |
| Descriptors of a Vulkan draw | Sets are cached per frame by uniform buffer, texture and sampler, from growing pools (82670a6b4, 8ae25b614) | Each `SetBindings` wrote a new set with a fourth binding, the storage buffer of the selection mask (fb2b00630) | The cache and the pools. The storage buffer is part of the cache key, of the pool sizes and of the written set |
| Selected sectors in the overlays | One rectangle, `SelectionArea` (3cacaa8e2, a4511a1cd) | Any shape and diagonal halves, `Selection`, with markers for the halves (fb2b00630, 44b8809b9) | The new overlay code of the renderer branch (one traversal, filled ribbons, faces across wall portals), which now skips the sectors that are not selected and then draws the markers |
| Refreshing previews on a new selection | Each preview resets its camera only for its own kind of item (7e3b2f32d, 123b45fdb) | Both browsers show their preview through the shared `ResourcePreviewView` (82750d571) | Both |
| Resuming the 3D view after a failed edit or undo | `try`/`finally` around the rebuild (b3b4ce3a4) | Suspend and resume are calls of the shell service that also raise the old events (e6f38c406) | Both: the `finally` calls the shell service |
| Where the backend choice is stored | A property of `Configuration` (9611aa565) | `Configuration` of Tomb Editor is gone; settings are descriptors (79af07129) | The setting `viewport.backend`, see below. WadTool still has its `Configuration`, and the property is there |
| A sector face without its diagonal | Throws, as before | Counted as "not X equals Y" | Theirs: an incomplete face is a programming error |

## Per area

### Shaders and backends

- `RoomGeometry.hlsl` has both changes: `LightingAndOutline` and the `FirstInstance` buffer of Direct3D from the
  renderer branch, and `Arrows[60]`, `SelectionMasked`, `SelectionMask`, `FaceShowsPart` and `FitArrow` from ours.
- **Constant buffer**: `LevelRenderer.ViewParams` did not need a change. The merged block has the offsets of the C#
  struct under the Direct3D and the std140 rules, 1200 bytes in all. A Mesa OpenGL 4.5 driver that compiled and linked
  the merged GLSL reported 1200 bytes for the block and binding 3 for the mask.
- **Selection mask on DirectX 11**: `Dx11CommandList` binds storage buffers after the eight texture slots, from t8, while
  the shader read t1. The register in the shader is now t8. `BufferEx` view, bind flags and stages were already right.
- **Selection mask on OpenGL**: `GLCommandList.SetBindings` ignored storage buffers. It now binds them from binding 3 on,
  the number that the generated GLSL keeps from Vulkan. The vertex stage reads the buffer; OpenGL 4.5 allows a driver to
  offer no storage buffers there, but the desktop drivers all offer them.
- **Selection mask on Vulkan**: see the table.
- Transparent room faces are now drawn after the objects (45fa40a5c). The object pass binds only pipelines and vertex
  buffers, so the mask stays bound for them.
- Shader model 5: the merged code uses no syntax beyond it (no wave operations, no 16-bit types, no templates but
  `StructuredBuffer<uint>`). It also compiles without the `SPIRV` define, which is the path FXC takes.
- Binaries rebuilt, only for `RoomGeometry`, the one shader whose merged source differs from the renderer branch:
  - `RoomGeometry.vs.spv`: `glslangValidator -D -V -S vert -e vs_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets
    --invert-y`; `RoomGeometry.ps.spv`: `-S frag -e ps_main ... --hlsl-offsets --hlsl-dx-position-w`. Both pass
    `spirv-val --target-env vulkan1.1`. dxc is not available here.
  - `RoomGeometry.vs.glsl` (from a vertex build without `--invert-y`) and `RoomGeometry.ps.glsl`: `spirv-cross --no-es
    --version 430 --combined-samplers-inherit-bindings`, the flags of `CompileDesktopShaders`.

### Settings

- `ViewportSettings.Backend` (`viewport.backend`, "Vulkan", "OpenGL" or "DX11", default "Vulkan") is the first setting of
  the rendering group. The import of the old configuration maps `Rendering3D_Backend`, and the fixtures and the shape
  of the old configuration have it. The options window shows the choice where the renderer branch put it, with the
  installed backends only, and `MainWindow` passes it to `ViewportDevice.Configure`.
- WadTool keeps `Rendering3D_Backend` in its `Configuration`, its settings record, mapper and store, unchanged.

### 3D view and picking of Tomb Editor

- The picking, culling and caching of the renderer branch is as it was, on our settings snapshot (`View`) and viewport
  service (`_viewport`). The memo and ghost block caches listen to `Editor.ObjectChangedEvent`, because the interface
  `IEditorObjectChangedEvent` no longer exists. Every place of ours that adds or removes objects raises that event.
- The high-resolution wheel steps of the object brush write the brush settings through `SetBrush`.
- A secondary button during a left drag also leaves our sector drag and click state alone.

### WadTool

- The panels keep the picking against the displayed frame and take the services of our side (undo stack, configuration
  and game version) instead of the tool object. A painted face calls `InvalidateFaceAttributes`, which keeps the picking
  index, in `MeshEditorFaceAttributes.Edit`.
- The main window sets the title with the backend after its first state, and applies the field of view of the options.

### Tests

- Their tests run against our services: `SurfaceRig`, `ToolScope`, `TestSettings` and the settings descriptors replace
  `Configuration` and the tool object. The overlay test of the main texture map looks for the empty state
  inside the map. One test changed what it expects: `LevelRendererTests` no longer checks that a back face takes a new
  selection color in the geometry view (efdfa307e), since that view does not draw back faces here (#1272).
- Our pixel tests of the selection mask, the arrows, the detached halves and the look of an agent use
  `RenderingTestDevice` and the category `LevelRendering`, so they also run on DirectX 11 and OpenGL on Windows. They
  are the tests that show whether the mask is bound right there.
- `TombLibProjectGraph` has the three backend projects. The ceiling of `EditorActions.cs` rose from 4227 to 4232 lines,
  the `try`/`finally` of b3b4ce3a4. The Linux baseline has 27 more tests, all of which need WPF or user32.

## Changes that live in another file

| Change of the renderer branch | Now in |
|---|---|
| `TombLib/TombLib/` `LevelData/ImportedGeometry.cs`, `ImportedGeometryPicker.cs`, `RoomGeometry.cs`, `GeometryIO/Importers/Metasequoia.cs`, `Types/Ray.cs`, `Utils/ImageC.cs`, `Utils/MathC.cs`, `Wad/WadMeshPicker.cs`, `WadMoveable.cs`, `WadPolygon.cs` | the same paths under `TombLib/TombLib.Data/` |
| `TombLib/TombLib/Utils/MeshPickIndex.cs` | `TombLib/TombLib.Data/Types/MeshPickIndex.cs`, namespace `TombLib`: the data library uses it, and a file in `Utils/` may use no other TombLib type |
| `TombEditor/Configuration.cs`, `Rendering3D_Backend` | `TombEditor.Core/Settings/ViewportSettings.cs`, `LegacyConfigurationMap.cs` |
| `TombEditor/Undo.cs`, capture of the imported geometry options | `TombEditor/Undo/ObjectStateCaptures.cs`, `ImportedGeometry` (already there) |
| `ItemBrowserView.xaml`, `ImportedGeometryBrowserView.xaml`, tooltip and click area of the empty preview | `TombEditor/Features/DockableViews/ResourcePreview/ResourcePreviewView.xaml` |
| `TexturePanelView.xaml`, `TexturePanelViewModel.cs`, `MainTextureMapView.cs`, `WpfTextureMapView.cs`, message and tooltip of a missing texture | `TombLib/TombLib.WPF/Controls/TextureMapBase.cs`, `UpdateEmptyState`; the text is from `ResourceLoadHint` |
| `MeshEditorWindowViewModel.cs`, `InvalidateFaceAttributes` | `WadTool/Features/Dialogs/MeshEditor/MeshEditorFaceAttributes.cs`, `Edit` |
| `ImportedGeometry.DirectXModel` in new code | `ImportedGeometry.LoadedModel`, the name on our side |

## Check on Windows

1. **Rebuild the room shaders first**: `dotnet build -t:CompileDesktopShaders` in `TombLib/TombLib.Rendering.Graphics`
   (needs `dxc` and `spirv-cross` from the Vulkan SDK, and `fxc` from the Windows SDK, on the path). It writes the stale
   `RoomGeometry.vs.dxbc` and `RoomGeometry.ps.dxbc`, and the `.spv` and `.glsl` files that Linux made with glslang. Only
   `RoomGeometry.*` should change; commit them.
2. Then the pixel tests on each backend, with `TOMBEDITOR_RHI` set to `DX11` and to `OpenGL`:
   `dotnet test Tests/TombEditor.Core.Tests -p:WindowsRendererTests=true --filter TestCategory=LevelRendering` and
   `dotnet test Tests/TombLib.Rendering.Graphics.Tests -p:WindowsRendererTests=true --filter TestCategory=PreviewRendering`.
   `SelectionMaskTests`, `SelectionHalvesRenderingTests` and `SplitArrowRenderingTests` check the storage buffer.
3. The 27 new lines of `Tools/CloudSession/linux-test-baseline.txt`, with `TOMBEDITOR_VK_VALIDATION=1`: `LevelViewportTests`,
   `WpfTextureMapViewTests`, `ContentBrowserViewTests`, `ItemBrowserViewTests` (TombEditor.Tests),
   `WadToolWindowBindingTests` (WadTool.Tests) and `NativeRenderingPanelTests` (TombLib.Tests). Also
   `ImportedGeometryBrowserViewTests`, `LevelSettingsUndoTests`, and the panel tests in `Tests/WadTool.Tests/Controls`.
4. By hand, Tomb Editor, once per graphics API (Options, 3D window; restart): the title names the API; a rectangle, a shape
   (Ctrl+Shift+drag) and a diagonal half show the selection and its arrows; split highlights and the half markers.
5. By hand, Tomb Editor: paint a face with "Draw seam cracks" on and see the tint follow; a double-sided face shows its back
   in the texture view and not in the geometry view; the object brush wheel (Alt, Shift, Ctrl+Shift).
6. By hand, Tomb Editor: a texture, a wad and an imported geometry whose file is gone show one message, trimmed in a
   narrow panel, with the whole path in the tooltip; a click offers a replacement.
7. By hand, Tomb Editor: change the visibility, the lighting model and the alpha test of an imported geometry, undo and
   redo; the same for the depth of field of a flyby camera.
8. By hand, WadTool, once per graphics API: the title names the API; picking and the gizmos in the mesh, skeleton, static
   and animation editors; undo of a drag of the bounding sphere; the field of view in the options.
9. An old `TombEditorConfiguration.xml` with `Rendering3D_Backend` set to `OpenGL` imports as OpenGL.
