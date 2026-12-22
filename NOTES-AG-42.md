# AG-42: WadTool animation import for agents

## What was built

Two new WadTool commands, both on the agent allow-list `WadToolAgentRules.CommandIds` and both
recommended (neither is in `WadToolAgentDefinition.OffByDefault`: the query only reads a file, the
import is one undo step of the user):

- `animationFile.list` (Query): lists the animations of an animation file without importing
  anything: format (`model`, `xml`, `trw`), whether the file carries the animation parameters,
  and for each animation its index and name in the file, its key frames and the number of bones it
  rotates. A `.fbx`/`.dae` model can hold several animations; `.anim` and `.trw` hold one.
- `animation.import` (Action): imports one animation of a file into a moveable of the destination
  wad, as a new animation at the end of its list or in place of one (`replace`, an index of
  `animations.list`, guarded by its `fingerprint`). The animation in the file is chosen by
  `fileAnimationIndex` or `fileAnimationName` (any case) instead of the picker of the editor; with
  neither, a file with one animation takes it and a file with several is refused with the list.
  The bone count is checked on every key frame: an animation that rotates another number of bones
  than the moveable has is refused (invalid arguments) with a message that names both counts and
  says to copy a moveable with the right skeleton first; nothing changes. One undo step named
  "Import animation". The answer is the animation after the import (the `AnimationSummary` of
  `animations.list`), the new fingerprint and count, whether it replaced one, the format, whether
  the parameters came from the file, the animation of the file that was taken, and warnings: a
  next animation, next frame or state change that names an animation or frame the moveable does
  not have (what the animation editor warns about after its import), and a TRW whose state changes
  could not be read.

Semantics follow the Import button of the animation editor:

- A model file (`.fbx`, `.dae`) carries only key frames. As a new animation it gets the name of the
  animation in the file, frame rate 1 and an end frame at its last key frame. In place of an
  animation it replaces only the key frames: name and parameters of the replaced animation stay,
  and the end frame becomes the last game frame of the new key frames at the frame rate that stays
  (the editor sets it to key frames - 1 whatever the frame rate; for frame rate 1 that is the same).
- `.anim` and `.trw` carry the whole animation and replace it whole; an animation without a name
  (the default "Animation", or a TRW, which has none) keeps the name of the replaced animation or,
  when new, takes the file name. The next animations of a TRW are relative to the index the
  animation gets, as in the editor.
- `name` overrides the name in every case; `preset` picks the animation preset of the 3D importer
  ("3dsmax COLLADA", "3dsmax Filmbox (FBX)"), default the one the user used last.

With AG-40 this covers bringing a Blender model in: `object.copy` a moveable with the right
skeleton, `mesh.import` the mesh of each bone, `animation.import` its animations. The agent
instructions (`WadToolAgentDefinition.Instructions`) say so.

### Where the code is

- `TombLib/TombLib/Wad/AnimationFiles/` (namespace `TombLib.Wad.AnimationFiles`, no UI, no editor
  state, layer `TombLib.Wad` of the layering test): `TrwAnimationReader` (the TRW parser, moved out
  of `WadActions.ImportAnimationFromTrw`, unchanged in what it reads; it reports dropped state
  changes instead of logging, and leaves the caller's stream open), `AnimationXmlReader` (the XML
  read of `WadActions.ImportAnimationFromXml`), `AnimationFile` (format by extension, reading any of
  the three kinds, `FromModel`, the conversion of an importer animation that
  `WadActions.ImportAnimationFromModel` did inline, and `Choose` by index or name), and
  `AnimationFileEntry`.
- `WadActions.ImportAnimationFromXml`, `ImportAnimationFromTrw` and `ImportAnimationFromModel` now
  call those cores; their dialogs, messages and results for the window are as before.
- `WadTool/Operations/WadAnimationFiles.cs` (path, format, ANSI path for the 3D importer, preset,
  failures turned into `InvalidOperationException`), `WadTool/Operations/WadAnimationImport.cs`
  (the moveable edit, the bone check and the reference warnings), `WadContentService.ReadAnimationFile`
  and `ImportAnimation`, `WadMeshFiles.GetAnimationSettings` (and `RequireAnsiPath` made reachable).
- `WadTool/Commands/WadAnimationImportArguments.cs` (arguments and answers, every field described),
  the two handlers in `WadContentCommandContributor`, the ids in `WadToolCommandIds`, the texts in
  `WadTool/Localization/WadToolCommands.json`.

## Tests

Run on Linux (pass): `Tests/TombLib.Tests/Wad/AnimationFiles/` (7 tests):

- `TrwAnimationReaderTests`: a TRW written in the test is read with its parameters, turned axes,
  absolute links and velocities; a state change block that ends early is dropped and the rest kept;
  another version or file type, and no key frames, are refused.
- `AnimationFileTests`: the XML exactly as the editor writes it (UTF-8 bytes with a UTF-16
  declaration) is read back; a file that is not of its kind and a format that is not imported are
  refused; an FBX with two meshes and one node animation, written in the test with Assimp, is read
  through the real importer with one bone per mesh (Assimp's native library runs on Linux); the
  choice by index and name, and the refusals that list the animations.

Also run on Linux: the whole of `TombLib.Tests` (no failure outside
`Tools/CloudSession/linux-test-baseline.txt`; the layering and repository hygiene tests pass) and
`WadTool.Tests` (only the baseline failures plus the new WPF test below, which needs Windows).

Updated, compiled, need Windows (they start WPF):

- `WadToolActionTests.AnAnimationImportReadsBackWhatItChanged_AndAnotherSkeletonOrAStaleListIsRefusedWithoutAStep`
  (new): lists an `.anim` exported by `WadActions.ExportAnimationToXml`, refuses it for the
  two-bone moveable without a step, adds it to Lara with the read-back, refuses a stale
  fingerprint, replaces animation 0.
- `WadToolUndoTests` (a case for `animation.import`, replacing an animation from an exported
  `.anim`), `WadToolUndoSafetyTests` (classified Recorded), `WadToolCommandTests` (command table,
  step text).
- `Tests/WadTool.Tests/Agent/Goldens/AgentCommands.txt`: the two new entries were generated on
  Linux with a scratch program that calls `CommandDescriptor.Create<TArgs, TResult>` for each
  (as AG-40 did); the same program reproduced the existing `animation.setProperties` line exactly.

## Not verified

- Nothing of WadTool ran: the WPF tests and the program cannot run on Linux. The full solution
  builds with 0 errors and no new warnings in the touched files (`WadActions.cs` has fewer).
- COLLADA: Assimp on Linux could not read back a `.dae` that it wrote itself ("Unable to resolve
  library reference ..._matrix-input"), so the Linux model test uses FBX. Import of real `.dae`
  files from 3ds Max or Blender is not checked.
- Real TRW files of WadMerger were not available; the TRW test is built from the parser's layout.

## What to check on Windows

- Run `Tests/WadTool.Tests` in full, especially `WadToolActionTests`, `WadToolUndoTests`,
  `WadToolUndoSafetyTests`, `WadToolCommandTests`, `WadToolAgentBridgeTests` (the golden) and the
  characterization `WadOperationCharacterizationTests.AnimationXml_ExportAndImport` (the XML import
  of the window now goes through `AnimationXmlReader`). If the AgentCommands golden differs,
  regenerate with `TE_UPDATE_GOLDENS=1` and review the diff.
- In the animation editor: Import of an `.anim`, a `.trw` and an `.fbx`/`.dae` (with the preset
  window and the picker for a file with several animations) still works as before.
- Through MCP: `animationFile.list` and `animation.import` on an FBX exported from Blender for a
  moveable with the same bone count (new and `replace`), on an `.anim` and a `.trw`; a bone count
  mismatch; undo of the "Agent: Import animation" step in the window.

## Library candidates (IDEKit)

None: the commands use the command framework as the other WadTool commands do.

## Left out

- The batch import of numbered `.anim` files of the animation editor (a folder of files into
  animation slots), and export of animations to files: not part of the item.
- Formats other than those the animation editor offers for animations (`.fbx`, `.dae`, `.anim`,
  `.trw`): glTF would be a natural addition for Blender, but the editor does not offer it and its
  animation import through Assimp is unverified.
- Importing a whole rigged moveable (skeleton and all) is new editor work, out of scope.
