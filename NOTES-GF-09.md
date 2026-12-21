# GF-09: the General commands out of Command.cs, the Modes group, the tool keys and the portal opacity claims

Branch `agents/GF-09`, cut from `ee54ca2c1`. Item GF-09 of `docs/god-files.md` section 5: the General family (42
entries) out of `Command.cs` into a new Modes group and the groups that own the rest of it, `SwitchToolOrdered` (the
Tools area of `EditorActions`) into the mode slice of slice D (`TombEditor.Core/Modes`), and a claim for the three
portal opacity toggles. A pure move of behaviour: no command id, title, type, key, menu entry, table order or body
changed, no core was added, and no agent command was added or changed (`docs/agents/tombeditor-commands.md` is
unchanged; `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` reports every reference current).

With this lane every one of the 346 commands of the legacy table is claimed by a group, and the legacy contributor
declares none.

## What was built

Commits, in order:

1. **Share the toggle of a setting among the legacy commands.** The 23 draw and picking toggles of the View family and
   `SamplePaletteFromTextures` each flipped a boolean setting and called `ConfigurationChange`, in the same two
   statements. They call `Commands/SettingToggle.Toggle` now (the private `Toggle` of `ViewLegacyCommands` moved
   there), so the General block can use it. Command.cs 655 -> 654 lines.
2. **Claim the legacy Undo and Redo with the undo contributor.** `TombEditorUndoContributor` implements
   `ICommandGroup`: it claims `Undo` and `Redo` (`LegacyCommandIds`) and declares them with the descriptor of the
   legacy contributor (`LegacyCommandDescriptors.Create`, run through `LegacyCommandDescriptors.Run`), beside
   `edit.undo`, `edit.redo` and `edit.undo-own`. It takes `LegacyCommandStates` and the optional window owner source,
   as a group does, and is registered with `AddCommandGroup` (in `AddTombEditorCommandHost` and in the agent
   reference container). Asking it again for its commands with the same host no longer adds its undo sources a second
   time (the group tests list the commands of every group; before, a second call would have opened every run twice).
3. **Move the General commands out of Command.cs into a Modes group.**
   - `TombEditor/Commands/Modes/GeneralLegacyCommands.cs` (new): `AddTo(LegacyCommandTable)` declares the 42 entries
     one line each, in the order of Command.cs, where `CancelAnyAction` was (first in the constructor). The bodies:
     the mode switches, the splits, undo, redo, the quit, the four in-place searches, the palette reset and the command
     palette are their one statement; `CancelAnyAction` and `ChangeStepHeight` (one method over the two step
     sequences, `StepUp` 32 -> 64 -> 128 -> 256 and `StepDown` back) are private methods of the block; the tool keys
     kept their one call of `SwitchToolOrdered` in this commit; `ToggleFlyMode` is
     `ViewLegacyCommands.ToggleFlyMode`; `SamplePaletteFromTextures` is `SettingToggle.Toggle`.
   - `TombEditor/Commands/Modes/ModesCommandContributor.cs` (new): the Modes group, contributor `modes`, no cores,
     registered in `AddTombEditorCommandGroups`. It claims `CommandType.General` minus the ids that the other owners
     claim by name, through their lists, so the claims cannot drift.
   - Claims of the rest of the family, by the group that owns what the command does (checked against the tree):

     | Entries | Group | Why |
     |---|---|---|
     | `CancelAnyAction`, `Switch2DMode`, `SwitchGeometryMode`, `SwitchFaceEditMode`, `SwitchLightingMode`, `SwitchObjectPlacementMode`, `SwitchTool1`-`14`, `HighlightSplit1`-`9`, `IncreaseStepHeight`, `DecreaseStepHeight` | Modes | the mode, the tool, the action and the split are `IModeService`; the step height is how the user works, beside the tool |
     | `ToggleFlyMode` | View (`ViewCommandContributor.GeneralCommandIds`) | the fly mode is state of `IViewportService` and a request of `ICameraRequests`, as the camera preview that View owns; it sits in the View menu and the camera part of the toolbar |
     | `QuitEditor`, `SamplePaletteFromTextures`, `ResetPalette`, `InPlaceSearchRooms`, `InPlaceSearchItems`, `InPlaceSearchTextures`, `InPlaceSearchImportedGeometry`, `ShowCommandPalette` | Shell (`ShellCommandContributor.GeneralCommandIds`) | requests to the main window and its panels: `IShellCommands.Quit`, `ActivateDefaultControl`, `ShowCommandPalette`, and the palette panel (a tool window) |
     | `Undo`, `Redo` | the undo contributor (`TombEditorUndoContributor.LegacyCommandIds`) | they play the history that `edit.undo` and `edit.redo` play |

   - Command.cs 654 -> 420 lines, 157 -> 115 `AddCommand` entries (`GodFileRatchetTests` lowered).
     `AmbientAccessRatchetTests` `TombEditor: EditorAccessor` 86 -> 87: the one mention that a new group makes in the
     constructor that passes the accessor to `CommandGroupContributor`. No `Editor.Instance` or service locator use
     was added.
   - Tests: `Composition/ModesGroupTests` (new; the claim of the group, WPF; the one-line entries of the block, Linux,
     with the command palette, which the block names by `CommandPaletteCommand.Name`, checked on its own);
     `ViewGroupTests` and `ShellGroupTests` check their new General ids (renamed, the baseline follows);
     `Undo/UndoBridgeHostTests.TheContributorClaimsTheLegacyUndoAndRedo_...` (new, WPF).
4. **Move the tool keys' order of tools into the mode slice.** `TombEditor.Core/Modes/ToolOrder.ToolAt(mode, current,
   position)`: the rule of `SwitchToolOrdered`, pure (no editor, no WPF): the place of the tool palette of a mode gives
   a new `EditorTool` that keeps the grid size and the texture fixer of the selected one, or `null` (the 2D map, past
   the seventh place of the face modes, past the seventeenth of the geometry mode). The bodies of `SwitchTool1` to
   `SwitchTool14` (`GeneralLegacyCommands.SwitchTool`) read the mode and the tool of their editor and set the tool,
   which is `IModeService.SelectTool` through the editor's forwarder, so the tool is still remembered for the mode and
   the sector highlight still ends. `EditorActions.SwitchToolOrdered` is deleted (it had no other caller).
   EditorActions.cs 4291 -> 4238 lines, 157 -> 156 methods. Linux tests: `Tests/TombEditor.Core.Tests/Modes/ToolOrderTests`
   (the fourteen geometry places in order, the six face tools and the fixer in each of the three face modes, nothing on
   the 2D map or past the places, a negative place refused, the selected tool left unchanged).
5. **Claim the portal opacity commands with the Sectors group.** `SectorsCommandContributor.PortalOpacityCommandIds`
   (`ToggleNoOpacity`, `ToggleOpacity`, `ToggleOpacity2`), included by Sectors beside `ToggleClassicPortalMirror` and
   excluded by Texturing through the same list. Their entries stay in the Textures family of Command.cs (CMD-TEX moves
   that family). `TexturingCommandTests` (renamed test) and `SectorGroupTests` follow;
   `LegacyCommandContributorTests.EveryLegacyCommandIsClaimedByAGroup_SoTheLegacyContributorDeclaresNone` (new, WPF)
   holds that no entry is left to the legacy contributor.
6. Docs: `docs/god-files.md` (status line, section 1 on the claims, the General, Textures and All rows of section 2, the
   Tools row of section 3, the General and Textures rows of section 4, the `SwitchToolOrdered` row of section 8),
   `docs/windows-checks.md` and this file.

The order of the registered commands was checked by a script against the base (the `cmdorder.py` of the GF-07-08
merge): the 346 commands after the stable sort by type are the same, in the same order; the 42 (name, title) pairs of
the General block equal those of the base Command.cs.

## Decisions to review

- **`SwitchToolOrdered` is a rule of the mode slice, not a member of `IModeService`.** The legacy body only has its
  editor, and the editor keeps its `IModeService` private; giving it out would add a member to `Editor`, and a group
  cannot take the container's `IModeService` yet (NOTES-P35-D.md: the test rigs pair an editor that has its own small
  container with a container of their own). So the rule is `ToolOrder` beside the service, and the body selects the
  tool through the editor's `Tool` forwarder, which is `IModeService.SelectTool`. A method `SelectToolAt` on the service
  would have had no caller but tests. When the groups take the container's `IModeService` (or the table is retired),
  the body becomes `modes.SelectTool(...)` over the same rule.
- **`ToggleFlyMode` with View, not Modes.** docs/god-files.md section 4 put the fly mode in the Modes group; the tree
  puts it with the camera (`IViewportService.FlyMode`, `ICameraRequests.ToggleFlyMode`, the View menu, the camera part
  of the toolbar), as `PreviewCamera`, which View owns. `IModeService` holds no fly mode. Section 4 now says View.
- **The palette panel commands and the in-place searches with Shell, not Modes.** They ask the main window and its
  panels (`IShellCommands`), as the tool window toggles that Shell owns; nothing of them is mode or tool state. The
  Navigation group finds things in the level for the user and owns no panel; the in-place searches only focus the
  search box of a panel.
- **The step height with Modes.** It is the increment of the geometry edits, kept in the settings
  (`GeneralSettings.StepHeight`); no group owns it. It is how the user works, as the tool and the split are, so it went
  with them, as docs/god-files.md section 4 planned. The Geometry group is the other candidate.
- **The undo contributor claims as a group.** It is not a `CommandGroupContributor` (its commands need the host), so it
  implements `ICommandGroup` itself with the shared descriptor and run of `LegacyCommandDescriptors`, a few lines, rather
  than a new group class only for two ids (which would also have raised the `EditorAccessor` ceiling a second time).
- **The block keeps the Modes bodies.** As `ViewLegacyCommands` does, the bodies of the group that owns most of the
  family are private methods of the block; the fly mode body lives with View.
- **One behaviour difference no golden sees:** `ToolOrder.ToolAt` refuses a negative place
  (`ArgumentOutOfRangeException`); the old method made a tool of it. No key passes one.

## Characterization

- Goldens not regenerated and not changed. `CommandCatalog.txt`: no moved body calls `GetCommand("Name")`, so its
  path-keyed last section does not change either.
- `CommandEffectsThroughTheHostTests` runs the cases of claimed ids, so it now runs the General cases (`CancelAnyAction`
  and its `.object` and `.sectors` cases, the mode switches, `SwitchTool1` to `14`, `HighlightSplit1` to `9`, the step
  height, the fly mode, the in-place searches, the palette, the quit, the command palette, `Undo`, `Undo.after-edit`,
  `Redo`, `Redo.after-undo`) and the three portal opacity cases through the host. Their descriptors and bodies are the
  ones the legacy contributor used. The undo cases are the ones to watch: a run of the legacy `Undo` or `Redo` through
  the host opens no run of the bridge (as before, `TombEditorUndoContributor.IsUndoOrRedo`), so their output should be
  the legacy output; if the normalizer of the host cases expects an undo notice for every case, these cases tell.

## Tests run on Linux

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors; no warning in a touched
  file (the CS8073 of `EditorActions.cs` line 1126 is at the base).
- `TombEditor.Core.Tests` (`dotnet test`): 326 passed, 49 skipped (Vulkan), 0 failed; `ToolOrderTests` and the
  ratchets included.
- `TombLib.Data.Tests` (`dotnet test`): 86 passed.
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests TombEditor.Tests`: no failure outside the baseline
  (`RepositoryHygieneTests` included). Passed on Linux: `ModesGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeIsOneLineOfTheGeneralBlock_AndCallsItsBody`,
  `ViewGroupTests.TheEntryOf...`, both one-line tests of `ShellGroupTests`, the four rows of `LegacyCommandFamilyTests`.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- `Tools/CloudSession/linux-test-baseline.txt`: the new and renamed WPF tests (`ModesGroupTests`' claim test, the
  renamed claim tests of `ViewGroupTests`, `ShellGroupTests` and `TexturingCommandTests`,
  `UndoBridgeHostTests.TheContributorClaimsTheLegacyUndoAndRedo_...`,
  `LegacyCommandContributorTests.EveryLegacyCommandIsClaimedByAGroup_...`), sorted after the three header lines; the old
  names are gone.

## What is not verified

- Everything that needs WPF or Windows: the characterization drivers, the claim tests, the seam tests, the undo host
  tests, the surfaces and the editor itself.

## Check on Windows

- Run with no golden change, and without `TE_UPDATE_GOLDENS`: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests` (the new host cases above, the undo ones in particular), `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests`, `KeyBindings/*` and
  `EditorForwardingTests`. A golden difference is a bug to report, not a golden to regenerate.
- Run `Composition/ModesGroupTests`, `ViewGroupTests`, `ShellGroupTests`, `SectorGroupTests`, `TexturingCommandTests`,
  `CommandGroupSeamTests`, `LegacyCommandContributorTests`, `TombEditorAgentRulesTests`, `Undo/UndoBridgeHostTests`,
  `Undo/AgentUndoTests`, `Surfaces/*` and `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the General commands are listed in the same order, with the same titles and keys.
- By hand, the keys (QWERTY defaults) and menus of the moved entries: Escape (`CancelAnyAction`: ends a placement; with
  none, drops the selected sectors and object and the split), F1, F2, F3, F4, F7 (the five modes; the mode toolbar
  follows), Ctrl+Z and Ctrl+Y (Edit > Undo and Redo, and their toolbar buttons), Alt+F4 (File > Quit editor), Shift+Z
  (View > Toggle fly mode and its toolbar button: the WASD message, Escape leaves), Shift+F1 to Shift+F4 (the search
  box of room options, item browser, imported geometry browser, texture panel), Ctrl+Shift+P (View > Command
  palette...), ] and [ (Transform > Increase and Decrease step height; the status bar follows), 1 to 9 held over a
  selection (the split highlight).
- By hand, the tool keys (no default keys: bind `SwitchTool1` to `SwitchTool14` in the keyboard layout dialog): in the
  geometry mode they select selection, brush, shovel, pencil, flatten, smooth, drag, ramp, quarter pipe, half pipe,
  bowl, pyramid, terrain, portal digger; in face edit the first six select selection, brush, pencil, fill, grid paint,
  group and the seventh turns the texture fixer on and off; on the 2D map nothing. Switch modes after: each mode gets
  back its last tool.
- By hand, the palette panel's Sample from textures and Reset buttons.
- By hand, the toolbar's three portal opacity buttons on a selected portal (one Ctrl+Z each; the button state follows)
  and the "No portal selected." message without one.

## Left out

- The bodies of the three portal opacity toggles stay in the Textures family of Command.cs, which CMD-TEX moves; they
  stay one call of `EditorActions.SetPortalOpacity` (GF-22 moves that method).
- The Modes, View and Shell groups have no cores: a family lane adds no agent command. `Modes.Category` has no text in
  the English file because no core uses it.
- The step height sequence and `CancelAnyAction` stay legacy bodies over the editor; they move to the mode service when
  a group can take the container's `IModeService` (the test rigs, NOTES-P35-D.md), with GF-10.

## DRY notes

- The four claim lists that name single commands across groups (`ViewCommandContributor.GeneralCommandIds`,
  `ShellCommandContributor.GeneralCommandIds`, `TombEditorUndoContributor.LegacyCommandIds`,
  `SectorsCommandContributor.PortalOpacityCommandIds`) are each written once and used by both the including and the
  excluding group, as `LevelBuildCommandContributor.LegacyCommandIds` is.
- `TombEditorUndoContributor` and `CommandGroupContributor` both declare legacy descriptors; they share
  `LegacyCommandDescriptors` (create, run, window owner source), so no logic is copied.

## Library candidates (IDEKit)

None. The legacy table, its groups and the mode slice are Tomb Editor's own.
