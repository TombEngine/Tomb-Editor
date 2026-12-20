# AG-40: WadTool coverage for agents

## What was built

Eighteen new commands, all of kind Query or Action (no dialog, no message box, no toast),
all on the agent allow-list `WadToolAgentRules.CommandIds`. They live in a new contributor,
`WadTool/Commands/WadContentCommandContributor.cs` (contributor id `wadtool.content`), over two
new services in `WadTool/Operations`: `WadFileService` (files) and `WadContentService` (edits).
Every edit runs through `WadHistory.RunRecorded`, so each run is one undo step named after the
command, and every Action answers a read-back of what it changed.

Queries:

- `object.get`: one object in full: bones with their meshes, skin, animation count (moveables);
  mesh, boxes, light, shatter (statics); sprite sizes (sprite sequences); the Lua property values
  and the Lua properties the catalog of the game version offers for the slot.
- `textures.list`: the textures of the meshes of an object, in a stable order, with sizes, the
  number of polygons that use each, the external file and a fingerprint of the list.
- `animations.list`: the animations of a moveable with frame rate, key frames, frames, end frame,
  state (id and name), next animation and frame, velocities, blend frames, the counts of state
  changes and commands, and a fingerprint of the list.

Files:

- `wad.new`: a new empty destination wad for a game version.
- `wad.open`: opens a wad file (full path) as the destination or the source.
- `wad.save`: saves the destination wad as .wad2, to its own file or to a path (`overwrite` for an
  existing other file). A wad without a file is read back from the new file, like the window does.
- New and Open refuse to replace a destination with unsaved work unless `discardUnsavedChanges`
  is given; the description tells the agent to ask the user first.

Objects:

- `object.create`: an empty moveable (one root bone with the placeholder mesh), static or sprite
  sequence in a free slot.
- `object.copy`: copies objects from the source wad (or within the destination) to the slots the
  copy chooses or the slots given, with `replace` for occupied slots, the TombEngine slot remap,
  conversion of moveables to TombEngine, the reference Lara (`useReferenceLara`) and the optional
  texture consolidation of the options. This plus `object.assignId` covers "export, copy and rename
  objects between wads": export to another wad is open it as destination, the old one as source,
  then `object.copy`.
- `object.setLuaProperties`: sets or removes Lua property values, checked against the property
  catalog and the value type; `clearOthers` removes the rest.
- `static.import`: a static from a mesh file (OBJ, FBX, DAE, ... with the import presets) into a
  free or given slot.
- `static.setProperties`: visibility and collision boxes (given or fitted to the mesh), ambient
  light, shatter and the shatter sound.

Meshes and textures:

- `mesh.import`: replaces the mesh of a static, or of one bone of a moveable, from a mesh file;
  the boxes of a static are fitted unless `fitBoxes` is false.
- `mesh.export`: writes the mesh of a static or bone to a file (format by extension, presets).
- `texture.replace`: replaces one texture of an object (by its index in `textures.list`, guarded
  by the fingerprint) with an image file; magenta becomes transparent like in the window; the
  image must cover the area that the UVs use, at most 2048 by 2048 pixels.
- `texture.export`: writes one texture of an object to an image file.

Animations:

- `animation.add`: adds an animation at the end: a rest pose of one frame, or a copy of an
  animation of any moveable of either wad (bone counts must match).
- `animation.delete`: deletes an animation, fixes the next animations and state change targets
  past it, and answers the animations that pointed at the deleted one.
- `animation.setProperties`: name, frame rate (rescales the end frame like the editor unless the
  end frame is given), end frame, state id, next animation and frame, the four velocities, blend
  frames.
- The edits by index check the fingerprint of `animations.list` when given, so a stale list is a
  failed run instead of an edit of the wrong animation.

Also: descriptions on every argument and answer field of the old WadTool commands (so their
schemas gain `description` fields), the helpers `Guarded`/`ParseArea` moved from
`WadToolCommandContributor` to `WadAnswers`, titles and descriptions and undo step names in
`WadTool/Localization/WadToolCommands.json`, the services and contributor registered in
`WadToolServiceCollectionExtensions`.

Tests (compiled, not run): the command table of `WadToolCommandTests`, the classification table of
`WadToolUndoSafetyTests`, undo/redo cases for every new edit in `WadToolUndoTests` (with temp
mesh and image files), and a new `WadToolActionTests` case for read-backs and refusals (stale
fingerprint, occupied slot, open over unsaved changes, save as non-wad2, save and reopen).
`Tests/WadTool.Tests/Agent/Goldens/AgentCommands.txt` was regenerated on Linux with a scratch
program that calls the same `CommandDescriptor.Create<TArgs, TResult>` for each command; for the
nine old commands it matched the old golden exactly once the new descriptions are stripped.

## Not verified

Nothing ran: the WPF tests cannot run on Linux. The full solution builds with 0 errors and no
warnings in the touched files.

## What to check on Windows

- Run `Tests/WadTool.Tests` in full, especially `WadToolUndoTests`, `WadToolActionTests`,
  `WadToolCommandTests`, `WadToolUndoSafetyTests` and `WadToolAgentBridgeTests`. If the
  AgentCommands golden differs, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff.
- `EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost...`: the mesh.import/static.import
  cases export static 5 to an OBJ first and import it back; texture.replace writes a 256x256 PNG.
  Check those files work with Assimp on Windows.
- Through MCP: open a real wad, copy Lara from a TR4 wad into a TombEngine wad (with and without
  `useReferenceLara`), import and export an OBJ, replace a texture, add/delete/edit animations,
  undo each in the window and see the undo menu names ("Agent: ..." steps).
- `animation.delete` on a moveable open in the animation editor: the editor keeps its own copy;
  check that it reloads or that the window refuses as it does for other wad changes.

## Merging with AG-01

AG-01 replaces `WadToolAgentController` with `WadToolAgentDefinition`. After the merge:

- Put `wad.save`, `mesh.export`, `texture.export`, `wad.new` and `wad.open` in
  `WadToolAgentDefinition.OffByDefault`. The first three write the user's files; the last two drop
  the destination and end its undo history, so they cannot be undone. The agents.md rule
  "Destructive or file-writing commands start off" covers all five.
- Update `WadToolAgentDefinition.Instructions` (not the deleted controller) so it covers the new
  commands: the files, object.get/create/copy, the Lua and static properties, meshes and textures,
  and the animation commands with the fingerprint of animations.list.

## Review fixes

- `object.create` gave a new static the process-wide `WadMesh.Empty` instance, so an in-place
  mesh edit (a lighting conversion, the mesh editor) changed it for every static. A new static
  now gets its own copy; the action test checks that two created statics do not share a mesh.
- The action test opened a file that did not exist yet and read wad.save as a `FileWriteResult`.
  It now saves first (reading `WadFileResult`), makes an edit, expects the open to be refused, and
  opens with `discardUnsavedChanges`.
- The velocities were described as vertical. They are the forward speed (the compiler writes them
  as `Speed` next to `LateralSpeed`): now "forward (along the facing direction)" and "lateral
  (sideways)". The golden was updated by hand for these strings.
- `object.copy` answers `warnings`: Lara of an older game copied as she is into a TombEngine wad
  (the window warns in the same case). The golden line of object.copy was updated by hand.
- `CopyStatic` no longer deep-clones the mesh only to drop it.
- The description of mesh.export says that the texture images next to the file replace files of
  the same name; the comment on `s_withheld` in the bridge tests matches the list now.

## Left out
- Key frame editing, state change and animation command editing, animation import/export (XML,
  TRW, FBX), and sprite editing: the editor has them only in dialogs with their own state.
- Adding/removing bones and editing the skeleton, the skin mesh, mesh renames, normals and vertex
  editing of the mesh editor.
- Sounds and animated texture sets.
- TombLib bug, not fixed (out of the lane): `WadStateChange.Clone` shares its `WadAnimDispatch`
  instances, so a cloned animation and the original share dispatches. The new code deep-clones
  dispatches itself (`WadAnimationEdits.Clone`).
