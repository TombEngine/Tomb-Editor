# NOTES-WT-GOD-6

Slice WT-GOD-6 of docs/wadtool-architecture.md (section 4.5, marked done there): the mesh editor view model split
along its modes and areas, and the two partials of the animation editor that were responsibilities of their own taken
out. No agent command was added or changed; `docs/agents/wadtool-commands.md` is current (`Tools/AgentReference
--check` reports every file current). No file was moved, so there is no move commit. The tool object stays: the mesh
editor still takes it for the animated texture editor.

## What was built

Commits, in order:

1. **TombLib.Data: the mesh editing rules** (`TombLib/TombLib.Data/Wad/MeshEditing`, namespace
   `TombLib.Wad.MeshEditing`, layer "Wad"; no WPF, no `LevelData`).
   - `MeshVertexEdits`: `Remap` (swap two vertices, faces changed), `AutoFit` (the automatic fit of the remap tool,
     the algorithm unchanged), `SetAllAttributes`, `SetAllColors`, `SetWeight`, `SetAllWeights` and
     `ConvertShadesToEffects`.
   - `MeshVertexWeight` (record struct of the four bones and weights of a vertex, `From`/`ToVertexWeight`).
   - `MeshFaceEdits`: `FaceAttributes`, `FaceTextureEdit` (keep, assign, mirror, rotate), `Paint` of one face and
     `PaintAll`.
   - `MeshTextures`: `Collect` (the texture list: loaded textures, those of the mesh, those of the wad, each once),
     `UsesTheTexturesOfTheWad`, `FindFace` (the texture search, wrapping around), `CheckReplacement` (unused, used,
     too small) and `Replace` in a mesh or in the whole wad.
   - `ObjectMeshes.Put` (a mesh into its bone, skin or static).
   - Tests: `Tests/TombLib.Data.Tests/Wad/MeshEditing` (18 tests, all run on Linux).
2. **WadTool: the mesh editor in parts** (`WadTool/Features/Dialogs/MeshEditor`). The view model owns its parts and
   the window binds to them by path:
   - `MeshEditorTree` (no WPF): the mesh list of the tree mode, the search, the focus on an object, the mesh put back
     into its object, the rename and the texture search.
   - `MeshEditorTextureList`: the texture list and its commands (add, replace embedded or external, delete, export,
     rotate, mirror, materials).
   - `MeshEditorVertexTools`: remap and auto fit, normals and shades, vertex effects, vertex weights, the color
     picker.
   - `MeshEditorFaceAttributes`: the face attributes mode (paint, read with Alt, apply to all, blend modes of the
     game).
   - `MeshEditorSphere`: the sphere mode.
   - `MeshEditorChanges` (no WPF): what accepting the editor tells the wad (an undo step, an edit without a step, a
     replaced mesh), and the unsaved mark of the title.
   - `MeshEditorContext` (internal): the session, the wad, the undo stack, the notifications and the two viewports that
     the parts share.
   - `MeshEditorWindowViewModel` keeps the toolbar, the mode, the status, import, export, rename, find texture, the
     animated texture editor and the closing (623 lines, from 1,559; the ratchet ceiling is lowered to 623).
   - Tests (Linux): `Tests/WadTool.Tests/Features/Dialogs/MeshEditor/MeshEditorTreeTests.cs` and
     `MeshEditorChangesTests.cs`.
3. **An unused using** removed from `MeshVertexEdits`.
4. **WadTool: the animation editor** (`WadTool/Features/Dialogs/AnimationEditor`).
   - `AnimationSoundPreview` (owned by the view model): which sounds a frame plays under the condition, the material
     sound of the footsteps that changes every three seconds, and the cycle of the condition button.
   - `KeyFrameEdits` (static, no WPF): `Interpolate`, `Reverse`, `MirrorFlipsDepth`, `Mirror`, `DeleteEveryNth` and
     `ScaleCommandFrames`; the view model pushes the undo step, fixes the end frame and refreshes its view around them
     as before. `KeyFrame` lives in `TombLib` (the renderer project), so these stay in WadTool rather than in
     TombLib.Data.
   - The other partials (animation list, bounding box, editing, menu, parameters, playback, tools) share the state of
     the view model and stay partials. The parts total 2,490 lines, from 2,636; the ratchet ceiling is lowered.
   - Tests (Linux): `Tests/WadTool.Tests/Features/Dialogs/AnimationEditor/AnimationSoundPreviewTests.cs` and
     `KeyFrameEditsTests.cs`.
5. **Docs**: section 4.5 marks the slice done; `docs/windows-checks.md` has the checks below.

## Behaviour and what to know

- Bindings: every binding path of `MeshEditorWindow.xaml` that named a member of a part now names it through the part
  (`Tree.`, `TextureList.`, `VertexTools.`, `FaceAttributes.`, `Sphere.`); `MaximumBoneIndex` is a constant of
  `MeshEditorVertexTools`. A script resolved every binding of the window against the view model and its parts: 106
  bindings, none unresolved (the same script resolves the base XAML against the base view model with none unresolved,
  and reports 62 unresolved for the new XAML against the base view model). The code-behind follows the same paths.
- The undo steps, messages, prompts and their order are those of the base. Accepting still clears the editor history
  only for a real edit (`TheMeshEditorEndsTheHistoryOnlyForARealEdit...` is unchanged and in the baseline as a WPF
  test).
- Three commands of the view model that no binding, shortcut or code named are gone: `ToggleDoubleSideCommand`,
  `PreviewCommand` and `ToggleHideCommand` (the toolbar binds `DoubleSided`, `PreviewActive` and `Hidden` directly).
  The `Panel` property and `EnsureSelectionVisible` event of the view model moved to the context and to `Tree`.
- Small differences, each a crash before:
  - Focusing an object that is neither a moveable nor a static (the mesh editor opened for a sprite sequence) selects
    nothing; before, the cast in `SelectFocusObject` threw.
  - The texture list skips an animated texture frame without a texture; before, it threw on it.
  - Export mesh does nothing before the viewport is attached; before, it passed a null mesh to the prompt.
- `ObjectMeshes.Put` does not assign `WadMoveable.Meshes[index]`, which the base did: `Meshes` is a list computed from
  the bones, so the assignment changed nothing.
- The test files of the mesh editor changed only in the paths of the members they use
  (`MeshEditorWindowViewModelTests`: `editor.Tree.RootNodes`, `editor.VertexTools.Weight*`,
  `editor.TextureList.AddTextureFiles/Textures/SelectedTexture`; `MeshEditorSwatchTests`: the data context gives the
  brush model as `VertexTools`). Their assertions are unchanged.
- A sound that the preview cannot play is now logged by the logger of `AnimationSoundPreview` instead of the view
  model's; the popup text is the same.
- Found, not changed (behaviour kept): the material sound of the preview picks a list index from 0 to count - 2 and
  compares it with the current sound id, not the current index. With exactly two FOOTSTEPS_ sounds whose first has id
  0, the loop that picks the next sound never ends. Sound ids of the catalogs are not 0 for those sounds, so it has not
  shown up; a fix would compare indices.
- The ratchet of `WadToolClass` mentions stays at its ceiling: the animated texture command stayed on the window view
  model, which already held the tool object, instead of moving it into the texture list.

## Verified on Linux

- Full solution build: 0 errors; no warning in a touched file that the base did not have (the eight nullable warnings
  of the old mesh editor view model are gone).
- `Tools/CloudSession/run-tests-linux.sh --new WadTool.Tests WadTool.Core.Tests TombLib.Data.Tests TombLib.Tests`: no
  failure outside the baseline (this includes the WadTool ratchets, the characterization goldens of WadTool.Tests, the
  TombLib layering and project graph tests and `RepositoryHygieneTests`).
- The new tests (18 in TombLib.Data.Tests, 12 in WadTool.Tests) pass on Linux; none had to be added to the baseline.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every file current.
- Unused usings: a build with IDE0005 as a warning reports none in the new and changed files.
- The DarkUI HostCSharpColor allow-list entry for the white starting vertex color follows the brush to
  `MeshEditorVertexTools.cs` (review fix). `HostCSharpColorTests` needs PresentationCore and fails on Linux (baseline);
  a grep with its pattern over the changed host files finds that brush as the only color read.

## Not verified (needs Windows)

- The mesh editor and the animation editor were not opened: everything that needs WPF, the 3D panels or sound.
- `MeshEditorWindowViewModelTests` (Vulkan and WPF), `MeshEditorSwatchTests`, the mesh editor style tests and
  `WadToolUndoSafetyTests` fail on Linux for WPF alone (in the baseline).

## Check on Windows

- Run `WadTool.Tests` in full, especially `MeshEditorWindowViewModelTests` (with `TOMBEDITOR_VK_VALIDATION=1`),
  `MeshEditorSwatchTests`, `WadToolUndoSafetyTests` (the two mesh editor history tests), `WadToolWindowBindingTests`
  and the mesh editor style tests (`MeshEditorHeadersAreSectionHeaders` and the others); watch the debug output of the
  mesh editor for binding errors.
- Run `DarkUI.WPF.Tests` `HostCSharpColorTests`: the HostCSharpColor allow-list entry for the white starting vertex
  color now names `MeshEditorVertexTools.cs`, where that brush moved (it is in the Linux baseline).
- By hand, the mesh editor of the Tools menu (tree mode): search a mesh by name twice (the second search wraps), pick
  meshes, each mode: face attributes (paint texture, blend, sheen, double sided, Alt to read, apply to all), remap
  (number, find vertex, auto fit), colors and normals (pick color, paint, recalc normals, apply shades, convert from
  shades), effects and weights (paint, Alt to read, apply to all; the weights undo restores the preview), sphere (edit,
  reset); Show all textures, add, replace (embedded and external, also a too small picture), delete, export, rotate,
  mirror a texture; Find texture; Materials; Animated textures; import, export and rename a mesh; undo and redo; OK.
  The wad title shows the unsaved mark only after an edit.
- The mesh editor opened for an object from the main window (it selects that object's first mesh) and from the static
  and skeleton editors (single mesh: Cancel, the title mark after an edit, accept).
- The animation editor: Interpolate, Reverse (with a sound command in the range), Mirror on Lara, Delete every nth
  frame, Resample and Resample to framerate (sound commands follow), and the sound preview with a reference level under
  each condition of the button, including land with material on a TR3 or later wad.

## Left out

- The other partials of the animation editor: they share the view model's state (timeline, panel, selection) and are
  not separate responsibilities; the chained playback and the batch import and export read and write that state too.
- The tool object: WT-GOD-7.

## Library candidates (IDEKit)

None.
