# GF-07 and GF-08: the View, Windows and Settings commands out of Command.cs

Branch `agents/GF-07-08`, cut from `b12bd16e5`. Items GF-07 (the View family, the View group) and GF-08 (the Windows
and Settings families, the Shell group) of `docs/god-files.md`, in one lane. A pure move of behaviour: no command id,
title, type, key, menu entry or body changed, no core was added, and no agent command was added or changed
(`docs/agents/tombeditor-commands.md` is unchanged; `Tools/AgentReference -- --check` passes).

## What was built

Commits, in order:

1. **Move the View, Windows and Settings commands out of Command.cs.**
   - `TombEditor/Commands/View/ViewLegacyCommands.cs` (new): `AddTo(LegacyCommandTable)` declares the 26 View entries
     in the order Command.cs declared them (checked by a script against the base: same names, titles and order, and
     the same viewport setting for each of the 23 toggles):
     - `ResetCamera` (`args.Editor.ResetCamera()`, the camera request of the editor, which raises its legacy event
       after the view) and `RelocateCamera` (sets the editor action) stay one statement each;
     - `PreviewCamera` (29 lines) is a private method of the block, verbatim over `args.Editor`;
     - the 23 toggles (`DrawPortals` ... `DrawCardinalDirections`, `HideTransparentFaces`, `BilinearFilter`,
       `DrawWhiteTextureLightingOnly`, `ShowRealTintForObjects`, `DisableGeometryPicking`,
       `DisableHiddenRoomPicking`) call one `Toggle(editor, setting)`: the two statements every body had (flip the
       `ViewportSettings` value through `ISettings`, then `ConfigurationChange()`).
   - `TombEditor/Commands/Shell/WindowLegacyCommands.cs` (new): the 17 written Windows entries (26 at run time):
     `ShowFlybyTimeline` and `ShowStatistics` call one `ChangeLayout(editor, change)` over the current layout (the same
     two statements as before); `PopOut2DMap` and `PopOut3DView` call `PopOutEditorDocument`, which moved from
     `CommandHandler` with its only callers; the 12 tool window toggles (`ToggleToolWindow`) and the layout loop
     (`SwitchLayout1` to `SwitchLayout10`) are the shell requests of the editor (`IShellCommands`),
     one call each.
   - `TombEditor/Commands/Shell/SettingsLegacyCommands.cs` (new): the 5 Settings entries:
     - `StartWadTool` and `StartSoundTool` call one `StartTool(editor, executable, name, levelPath)`: the two bodies
       differed only in the program, its name in the messages and the path they pass (Sound Tool gets it made
       absolute); the path is still made only when the level has a file, inside the `try`, and the log and the toast
       say the same words.
     - `EditKeyboardLayout` moved verbatim, with its three service locator reads (see "Left out").
     - `EditLevelSettings` and `EditOptions` open windows of feature slices (`Features/Dialogs/LevelSettings`,
       `Features/Dialogs/Options`). `Commands/` takes no new reference to `Features` (AGENTS.md, Feature Slices), and
       `IShellCommands` does not open them, so `AddTo(table, editLevelSettings, editOptions)` declares their entries
       and Command.cs passes the bodies in, as it does for the Rooms family's `EditAmbientLight` and
       `ApplyRoomProperties` (GF-02). The bodies are the two statements of before, written as one call each.
   - `Command.cs`: each family is one `AddTo` call where its first entry was; nothing else in the file was touched
     (Objects, Edit, Lighting and File entries stay where they were, so the merge with GF-04-06 is mechanical). The
     usings that only the moved bodies needed (`System.Diagnostics`, `TombLib.Workbench.Keys`,
     `TombLib.WPF.Services`, `TombLib.WPF.Services.Abstract`) are gone.
   - Groups, each with no cores (a family lane adds no agent command), registered in `AddTombEditorCommandGroups`:
     - `ViewCommandContributor` (`Commands/View`, contributor `view`): `CommandGroupClaim.OfTypes(CommandType.View)`.
     - `ShellCommandContributor` (`Commands/Shell`, contributor `shell`):
       `CommandGroupClaim.OfTypes(CommandType.Windows, CommandType.Settings)`.
     - Each claimed id keeps the descriptor the legacy contributor made (Interactive, the friendly name as the title,
       the type as the category, the same toggle and checked states from `LegacyCommandStates`), so the catalog holds
       each id once, as before.
   - Tests (`Tests/TombEditor.Tests/Composition`):
     - `LegacyClaimChecks` (new): the checks the claim tests share: a group declares exactly its ids, each once, as the
       legacy contributor would, and the legacy contributor leaves them out; the entries of a type are one line each in
       the block of the family and none in Command.cs; no entry has a statement body.
     - `ViewGroupTests` and `ShellGroupTests` (new): the claim test of each group (WPF), and the one-line tests of the
       three blocks (Linux), the layout loop included.
     - `CommandGroupSeamTests`: its stand-in groups claimed the Windows and View types because no group claimed them.
       They now take the place of the Shell group (`StandInGroup`, `RivalGroup`) and of the View and Shell groups
       (`AcrossTypesGroup`) in the container: `RemoveGroup<TGroup>` takes out the group and the two registrations that
       `AddCommandGroup` adds right after it (the test fails if that shape changes). What each test proves is
       unchanged.
   - Ratchets: `GodFileRatchetTests` Command.cs lines 1286 -> 1012, entries 290 -> 242.
     `AmbientAccessRatchetTests` `TombEditor: EditorAccessor` 83 -> 85, raised on purpose: each new group names the
     accessor once, in the constructor that passes it to `CommandGroupContributor` (every group does; the base runs the
     claimed legacy bodies on the editor of the moment). No `Editor.Instance` and no service locator use was added: the
     three locator reads of `EditKeyboardLayout` moved within the project, so the count is unchanged.
   - `Tools/CloudSession/linux-test-baseline.txt`: the two new claim tests, which run on the WPF UI thread.
2. **Docs**: `docs/god-files.md` (status line, the groups that claim legacy entries in section 1, the View, Windows,
   Settings and All rows of section 2, the View and Shell rows of section 4), `docs/windows-checks.md` and this file.

## Characterization: what changes and what does not

- `CommandCatalog.txt`: unchanged. It is sorted by name, and no moved body calls `GetCommand("Name")`, so its
  path-keyed last section does not change either.
- `Goldens/Commands`, `Goldens/Undo`, `DialogSkips.txt`: unchanged; the bodies run the same statements on the same
  editor (`args.Editor`, `args.Window`).
- `CommandEffectsThroughTheHostTests` and `UndoRoundTripThroughTheHostTests` run the cases of claimed ids, so they now
  run the View, Windows and Settings cases through the host (the camera reset and relocate, the draw toggles, the tool
  window toggles, the layout switches, the flyby timeline and statistics toggles). The descriptor and the body are the
  ones the legacy contributor used. The skipped cases (the pop-outs, the settings windows, the keyboard layout, the
  starts of the other programs) add no host case.
- One difference that no golden sees: the error log of a failed start of Wad Tool or Sound Tool now comes from the
  logger of `SettingsLegacyCommands` instead of `CommandHandler` (same words), and the pop-out warning from the logger
  of `WindowLegacyCommands`.

## Tests run on Linux

- Full solution build: 0 errors; no warning in a touched file.
- `TombEditor.Core.Tests` (`dotnet test`): 297 passed, 49 skipped (Vulkan), 0 failed, the ratchets included.
- `TombLib.Data.Tests` (`dotnet test`): 86 passed.
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests`: no failure outside the baseline.
- `Tools/CloudSession/run-tests-linux.sh --new TombEditor.Tests`: no failure outside the baseline (with the two new
  WPF claim tests added to it). Passed on Linux: `ViewGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeIsOneLineOfTheViewBlock_AndCallsItsBody`,
  `ShellGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeWindowsIsOneLineOfItsBlock_AndTheLayoutSwitchesAreOneLineInALoop`,
  `ShellGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeSettingsIsOneLineOfItsBlock_AndCallsItsBody` and
  `RoomGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeIsOneLineOfTheRoomsBlock_...`.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.

## What is not verified

- Everything that needs WPF or Windows: the characterization drivers, the claim tests, the seam tests (the stand-in
  groups in place of the real ones), the surfaces and the editor itself.

## Check on Windows

- Run with no golden change, and without `TE_UPDATE_GOLDENS`: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests` (new host cases: the View, Windows and Settings commands that are not skipped),
  `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and
  `KeyBindings/*`. A golden difference is a bug to report, not a golden to regenerate.
- Run `Composition/ViewGroupTests`, `Composition/ShellGroupTests`, `Composition/CommandGroupSeamTests`,
  `Composition/LegacyCommandContributorTests`, `Composition/TombEditorAgentRulesTests`, `Surfaces/*` (the menu and
  toolbar states of the toggles) and `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the View, Windows and Settings commands are listed in the same order, with the same titles
  and keys.
- By hand, the keys (QWERTY defaults): F6 reset camera, Alt+Z relocate camera, F8 preview the selected camera or flyby
  sequence (F8 again stops it; the message in fly mode and with nothing selected), Alt+T the texture panel.
- By hand, the View menu: Reset camera, Relocate camera, Draw untextured in Lighting Mode, Show real tint for objects
  (their check marks follow).
- By hand, the toolbar toggles: draw portals, all rooms, horizon, room names, cardinal directions, extra blending
  modes, in-editor transparency, bilinear filtering, illegal slopes, seam cracks, slide directions, disable geometry
  picking, disable hidden room picking, and each item of the Draw objects drop-down (moveables, statics, imported
  geometry, ghost blocks, volumes on a TombEngine level, bounding boxes, other objects, light radius): the 3D view
  redraws and the button stays in step with the setting.
- By hand, the Window menu: each tool window (sector options, room options, item browser, imported geometry browser,
  content browser, trigger list, lighting, palette, texture panel, object list, item properties, tool palette) and its
  check mark, Statistics display, Flyby timeline, Pop out 2D map, Pop out 3D view; the Layouts submenu.
- By hand, the Tools menu: Level settings, Editor options, Edit keyboard layout, Start Wad Tool and Start Sound Tool
  (with a saved level the tool opens it; with an unsaved level it starts empty).

## Left out

- **The keyboard layout dialog still reads its services from the service locator.** The legacy table runs the body
  of every caller (the menu, the keys, the host, `GetCommand`), and it is a static table with no container; the group
  is made by the container but runs the same body as the table (`CommandGroupContributor` declares a claimed id with
  that body), so it cannot give the body its services without a second body for the host, which the design forbids.
  It goes when the table is retired (GF-10) or when the dialog gets a prompt service that the body can take.
- `EditLevelSettings` and `EditOptions` bodies stay in Command.cs (passed in), for the feature-slice rule. They move
  when the shell opens the settings windows (an `IShellCommands` member, or a dialog service of the Shell group).
- The View and Shell groups have no cores: a family lane adds no agent command (section 4 of `docs/god-files.md`).
  Their `CategoryKey` has no text in the English file because no core uses it.

## DRY notes

- The command-to-setting pairs of the 23 viewport toggles appear twice: in the View block (what a command flips) and
  in `Features/Toolbar/ToolbarButtonRegistry` (`Specs` and `DrawObjectsItems`, what checks the menu item and the
  toolbar button). `Commands/` cannot read the registry of a feature slice, and a shared table would have to move out
  of the toolbar slice into the core; that reshape is not a pure move, so it is left. The characterization goldens and
  `Surfaces/*` (the menu state oracle) catch a pair that drifts.
- The claim checks of the earlier group tests (`RoomGroupTests`, `ObjectsCommandTests`, `LevelDataCommandTests`,
  `TexturingCommandTests`, `SectorGroupTests`) repeat the loop that `LegacyClaimChecks.AssertDeclaredByGroup` now
  holds. They were not switched over in this lane, because GF-04-06 edits the same test files in parallel; a later
  change can make them call the helper.
- Every group names `EditorAccessor`, `LegacyCommandStates`, the language service and the window owner source in its
  constructor only to pass them to `CommandGroupContributor`. A parameter object for the four would remove one
  `EditorAccessor` mention per group from the ratchet.

## Library candidates (IDEKit)

None. The legacy table and its groups are Tomb Editor's own.
