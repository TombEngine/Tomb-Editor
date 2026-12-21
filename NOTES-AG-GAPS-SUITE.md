# AG-GAPS-SUITE: agent command gaps of SoundTool, WadTool and TombIDE

Branch `agents/AG-GAPS-SUITE`, built and tested on Linux only.

## What was built

### SoundTool (commit "Give agents the catalog files, the reference project and MAIN.SFX of SoundTool")

- `catalog.new` (Ask), `catalog.open` (Ask), `catalog.save` (Auto), `catalog.saveAs` (Ask): full paths, no
  dialog. New and open refuse while the catalog has unsaved changes unless `discardUnsavedChanges` is given; save
  without a path writes the current file and refuses when there is none; save as refuses to replace another file
  unless `overwrite` is given. The Interactive menu commands stay as they were.
- `reference.open` (Ask): loads a reference `.prj2` by path and answers the sample folders it gives.
- `sfx.build` (Ask): writes MAIN.SFX of TR2 or TR3 from the included sounds and a sample folder, answers the
  number of sounds and samples and the samples that were missing (written as silent samples, as the window does).
- `sfx.extract` (Ask): unpacks a MAIN.SFX into a folder as wav files, refusing to replace files unless `overwrite`.
- The build and the unpack moved out of the view model into `SoundTool/Sfx/MainSfxFile.cs`, which the window and
  the commands share. `AgentFilePaths.RequireExistingFolder` was added to `TombLib.Workbench`.
- `catalog.save` is recommended (Auto) as the item asked, while `docs/agents.md` says that saving asks in general;
  that is the choice of the item, not an oversight.

### WadTool, state changes and animation commands (commit "Give agents the state changes and commands of a WadTool animation")

- `animation.get` (Query): one animation with its parameters, its state changes (one row per dispatch, as the
  state changes editor shows them, with the TombEngine fields null for other games) and its commands.
- `animation.setStateChanges` (Action, Auto): replaces the state changes; one undo step "Set state changes".
- `animation.setCommands` (Action, Auto): replaces the animation commands; one undo step "Set animation commands".
- Shared with the editors: `WadStateChangeLimits` (the clamp limits of the state changes editor, used by its
  `ClampRowValue`), `WadStateChangeEdits.Group` (rows of one state become one state change in first-appearance
  order, used by its save), `WadAnimCommandRules` (the types and conditions per game version, used by
  `AnimCommandEditor.Initialize`).
- The commands refuse what the editors would clamp or not offer, rather than clamping. The next animation must
  always name an animation of the moveable (as `animation.setProperties` already requires), whatever the clamp
  option says. The limits keep the editor's old quirk: with a high frame of 0 the low frame is held to the frames of
  animation 0.
- For a wad that is not TombEngine, `nextHighFrame`, `blendFrames` and `blendCurve` are refused, and values of
  them that the wad kept are not compared (a read-back sent unchanged is no step).
- `setJumpDistance` keeps the labels of the editor (first value "horizontal", second "vertical"); the descriptions
  say they are the editor's labels and claim nothing more about the engine.

### TombIDE projects (commit "Give agents the rename, move and delete of a TombIDE level")

- `levels.rename` (Ask): through `ILevelRenamer`, with the options of the Rename Level dialog
  (`LevelRenamePlanner.ForText`): left out, they are what the dialog switches on; `renameFolder: true` for an
  external level and `renameScriptEntries: true` when the scripts lack an entry are refused. The script entries are
  renamed through the Scripting Studio as after the dialog; a studio failure is in the answer (`scriptProblem`).
- `levels.move` (Ask): through `ILevelList.MoveAsync`; an index outside of the list is refused (the list clamps
  one, an agent is told). Answers the list in its new order.
- `levels.delete` (Ask): through `ILevelList.RemoveAsync`, recycling the folder exactly when the Level Manager
  does (internal level whose folder exists); external levels and missing folders are only taken off the list.
- All three reload the Level Manager list and answer the project fingerprint. `LevelCommands` takes `ILevelList`
  and `ILevelRenamer` now (DI, `ProjectAgentReference` and the two tests that build it were updated).

### WadTool sprites (commit "Give agents the sprites of a WadTool sprite sequence")

- `sprites.list` (Query) with a fingerprint of the sprites; `sprite.add`, `sprite.replace`, `sprite.remove`
  (Action, Auto), each one undo step ("Add sprites", "Replace sprite", "Remove sprites"). The sprite editor itself
  still writes its sprites without an undo step, as before.
- `WadSpriteEdits.Load` is the sprite the editor makes of an image (center/bottom alignment at the default scale,
  black under transparent pixels); the editor's Add and Replace use it now.

## Tests and checks run on Linux

- Full solution build: 0 errors; no new warnings in the touched files.
- `Tools/AgentReference --check`: all four references current.
- `run-tests-linux.sh --new` on SoundTool.Tests, WadTool.Tests, TombIDE.Tests, TombLib.Workbench.Tests and the
  Repository and Architecture tests of TombLib.Tests: the only new failures are the new tests that need Windows
  (listed below).
- The bodies of those tests were run on Linux through scratch hosts (a non-WPF composition as the agent reference
  uses, and for TombIDE a fixture whose executables are not version-stamped); all passed. The scratch files are
  not committed.
- `MainSfxFileTests` (3) and `WadStateChangeEditsTests` (2) run on Linux and pass.
- The WadTool golden `Tests/WadTool.Tests/Agent/Goldens/AgentCommands.txt` was written on Linux through such a
  scratch host (LF endings) and only gained the new commands.

## Check on Windows

- New tests that need WPF or the Windows fixtures:
  - SoundTool.Tests `SoundToolFileCommandTests` (3 tests).
  - WadTool.Tests `WadToolAnimationDetailTests` (2 tests) and `WadToolSpriteCommandTests` (1 test).
  - TombIDE.Tests `LevelCommandsTests` (3 tests).
- Changed tables and goldens: `SoundToolCommandTests`, `SoundToolAgentBridgeTests`, `WadToolCommandTests`
  (command table and step texts), `WadToolAgentBridgeTests` (AgentCommands golden, written on Linux; if it differs,
  run with `TE_UPDATE_GOLDENS=1` and report the difference), `ProjectAgentBridgeTests`, `PlayTestWalkthroughTests`.
- By hand, WadTool: the state changes editor still clamps as before (clamp option on and off), saves rows of one
  state into one state change, and the animation command editor offers the same types and conditions for a TR4 and
  a TombEngine wad. Add and replace a sprite in the sprite editor: same alignment and transparency as before.
- By hand, SoundTool: Open, Save, Save As, Load reference, Build MAIN.SFX and Unpack from the menus behave as
  before (dialogs, messages, the unsaved-changes question).
- By hand, TombIDE: rename, move and delete a level through an agent while the Level Manager is open; the list
  follows, the deleted folder is in the recycle bin.

## Left out

- TombIDE branding (`game.changeIcon`, `game.changeSplash`, `game.renameLauncher`): not done, for lack of time
  in this pass; the Game page services (`ImageSlot` service and `LauncherNames`) are where they would start.
- Sprite alignment arguments (horizontal, vertical, scale) for `sprite.add` and `sprite.replace`: the commands use
  the editor's default alignment; Recalculate alignment of the editor has no agent command.
- SoundTool adding sounds and samples from files stays Interactive.

## Library candidates (IDEKit)

None.
