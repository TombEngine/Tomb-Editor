# AG-GAPS-SUITE: agent command gaps of SoundTool, WadTool and TombIDE

Branch `agents/AG-GAPS-SUITE`, built and tested on Linux only.

## What was built

### SoundTool (commit "Give agents the catalog files, the reference project and MAIN.SFX of SoundTool")

- `catalog.new` (Ask), `catalog.open` (Ask), `catalog.save` (Ask), `catalog.saveAs` (Ask): full paths, no
  dialog. New and open refuse while the catalog has unsaved changes unless `discardUnsavedChanges` is given; save
  without a path writes the current file and refuses when there is none; save as refuses to replace another file
  unless `overwrite` is given. The Interactive menu commands stay as they were.
- `reference.open` (Ask): loads a reference `.prj2` by path and answers the sample folders it gives.
- `sfx.build` (Ask): writes MAIN.SFX of TR2 or TR3 from the included sounds and a sample folder, answers the
  number of sounds and samples and the samples that were missing (written as silent samples, as the window does).
- `sfx.extract` (Ask): unpacks a MAIN.SFX into a folder as wav files, refusing to replace files unless `overwrite`.
- The build and the unpack moved out of the view model into `SoundTool/Sfx/MainSfxFile.cs`, which the window and
  the commands share. `AgentFilePaths.RequireExistingFolder` was added to `TombLib.Workbench`.
- `catalog.save` asks in Auto, as `docs/agents.md` ("Turning it on", Auto: saving the user's work still asks) and
  WadTool's `wad.save` do. The first pass left it on Auto; the review found that it contradicted the design doc and
  WadTool, and no item text that asks for the exception was found, so it follows the rule now.
- `sfx.build` answers `missingSampleCount` and the first 50 missing samples, and `reference.open` answers
  `sampleFolderCount` and the first 50 sample folders, so a wrong sample folder or a large reference project cannot
  flood the answer ("Bounded answers").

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
- A studio that cannot say what the scripts hold no longer fails a command whose change was made, and no longer
  stops a rename that the dialog would make: `LevelScriptStatusReader.ReadOrNothingAsync` (TombIDE.Presentation,
  LevelManager) is the read of the Rename Level dialog flow, moved out of `LevelRenameFlow` so both use it. The level
  commands read the scripts through it before a rename and after every change (create, import, rename, addScript);
  `levels.getScript` and the check before `levels.addScript` still fail when the studio fails, since a guess there
  would add a second entry.

### TombIDE launcher (commit "Give agents the launcher name, icon and splash picture of a TombIDE project")

- `game.renameLauncher` (Ask): through `ILauncherRenamer`, the service of the Rename Launcher dialog; the name is
  checked as the dialog checks it (empty, taken, the engine's program, not a Windows file name are refused with the
  reason), the name that the launcher has answers `renamed: false`, and a running launcher is refused. Afterwards the
  session looks for the launcher again (the lists of projects) and the Game page is read again.
- `game.changeIcon` (Ask): an .ico file or `reset`, through `ILauncherIconService`. An icon that lacks a size is
  refused with the sizes, unless `addMissingSizes` asks for the fix that the page offers; a reset of the default icon
  changes nothing. Signed, unreadable and legacy launchers are refused. Answers the icon after the command.
- `game.changeSplash` (Ask): a picture or `remove`, through `IImageSlotStore` and `SplashPicture.Slot`, the slot of
  the Splash screen section. A picture that the launcher does not take is refused with its problems and fixes, unless
  `fix` names one that is offered (Resize, Fit, Fill), as the user picks one on the page. The bars and colors of
  `splash.xml` are not part of the command. Answers the picture after the command.
- All three refuse while a page of the project or the Game page is busy, and refresh the Game page. The page's Undo
  in the status bar is not offered for an agent's change; the files are written at once, as the other project
  commands write theirs.
- `BrandingCommands` (TombIDE/Agent) is a fifth contributor of the projects bridge (DI, `ProjectAgentReference`,
  `ProjectAgentBridgeTests`); the ids are on `ProjectAgentDefinition.CommandIds` and `OffByDefault`.
- `TestImages.Icon` (Tests/TombIDE.Core.Tests/Support) makes the .ico file that the launcher icon tests, the Game page
  view test and the new tests use; three tests had their own copy (own commit).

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
- Review fixes: `BrandingCommandsTests` (3) and `LevelCommandsTests` (3) pass on Linux with two scratch changes that
  were not committed: the native SkiaSharp library of Linux copied beside the test assembly, and
  `VersionResource.WriteStampedFile` writing the fixture executables without a version resource (it calls
  kernel32). `ProjectAgentBridgeTests` passes on Linux as it is. The launcher icon tests and the level rename tests of
  TombIDE.Core.Tests ran the same way: only baseline failures (Linux file names and file locks).
- `MainSfxFileTests` (3) and `WadStateChangeEditsTests` (2) run on Linux and pass.
- The WadTool golden `Tests/WadTool.Tests/Agent/Goldens/AgentCommands.txt` was written on Linux through such a
  scratch host (LF endings) and only gained the new commands.

## Check on Windows

- New tests that need WPF or the Windows fixtures:
  - SoundTool.Tests `SoundToolFileCommandTests` (3 tests).
  - WadTool.Tests `WadToolAnimationDetailTests` (2 tests) and `WadToolSpriteCommandTests` (1 test).
  - TombIDE.Tests `LevelCommandsTests` (3 tests) and `BrandingCommandsTests` (3 tests).
- Changed tables and goldens: `SoundToolCommandTests`, `SoundToolAgentBridgeTests`, `WadToolCommandTests`
  (command table and step texts), `WadToolAgentBridgeTests` (AgentCommands golden, written on Linux; if it differs,
  run with `TE_UPDATE_GOLDENS=1` and report the difference), `ProjectAgentBridgeTests`, `PlayTestWalkthroughTests`.
- By hand, WadTool: the state changes editor still clamps as before (clamp option on and off), saves rows of one
  state into one state change, and the animation command editor offers the same types and conditions for a TR4 and
  a TombEngine wad. Add and replace a sprite in the sprite editor: same alignment and transparency as before.
- By hand, SoundTool: Open, Save, Save As, Load reference, Build MAIN.SFX and Unpack from the menus behave as
  before (dialogs, messages, the unsaved-changes question).
- By hand, TombIDE: rename, move and delete a level through an agent while the Level Manager is open; the list
  follows, the deleted folder is in the recycle bin. Rename the launcher, change its icon and set and remove the
  splash picture through an agent while the Game page is open: the page and the lists of projects follow. The Rename
  Level dialog still offers the script entries (its status read moved into `LevelScriptStatusReader`).
- Changed tests whose icon file is now `TestImages.Icon`: `LauncherIconServiceTests`, `LauncherIconSectionTests`
  (TombIDE.Core.Tests) and `GamePageViewTests` (TombIDE.Tests).

## Left out

- The icon commands have no "add missing sizes to the icon the launcher has" of their own (the page's
  AddMissingSizes of the current icon): an agent gives the file again with `addMissingSizes`.
- The splash settings (`splash.xml`: bars, colors, accent) and the in-game pictures of the engine slots have no
  agent command; `game.changeSplash` sets the picture only.
- Sprite alignment arguments (horizontal, vertical, scale) for `sprite.add` and `sprite.replace`: the commands use
  the editor's default alignment; Recalculate alignment of the editor has no agent command.
- SoundTool adding sounds and samples from files stays Interactive.

## Library candidates (IDEKit)

None.
