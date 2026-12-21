# NOTES-WIN3-A

Fixes of docs/windows-report-2.md, "Failures to fix": items 1 (TombIDE did not start), 2, 3, 4, 5, 7, 9, 10 and 20.
Base: bfde6ad09 (integration/win2). Items 11, 18 and 19 belong to other lanes and are not touched here.

## 1. TombIDE did not start: "Duplicate command id in catalog: levels.rename"

- Cause: the shell has one command host. It holds the commands of the menus, toolbars and keys
  (`ShellCommandContributor`, ids of `ShellCommandIds` and `GameCommandIds`) and the commands of the projects agent
  (`AddTombIdeAgent`: the `agent.*` contributors, ids of `AgentCommandIds`). The command library refuses a catalog
  with two commands of one id. Five ids were in both: `levels.rename`, `levels.delete`, `game.renameLauncher`,
  `game.changeIcon` and `game.changeSplash`. Other matching names (`levels.import`, `levels.list`, `plugins.list`,
  `levels.publish`) are page ids or key scopes, not commands of the catalog, so they do not clash.
- Decision, per pair: the two commands of each pair do different things. The shell command acts on the selection and
  asks the user through the dialog (Rename Level, Delete with confirmation, Rename Launcher, Change Icon, Change
  Splash). The agent command takes its arguments, shows no dialog and answers a result. So they stay two commands
  with two ids. The agent ids are kept as they are, so docs/agents/tombide-projects-commands.md and every agent
  prompt stay right. The shell ids changed instead: `levels.renameSelected`, `levels.deleteSelected`,
  `game.chooseLauncherName`, `game.chooseIcon`, `game.chooseSplash`. Nothing that holds them has shipped (the WPF
  shell and its key settings are new), so no key migration is needed. `IsGameCommand` still goes by the `game.`
  prefix. The remarks of `ShellCommandIds`, `GameCommandIds` and `AgentCommandIds` say why the ids differ.
- Test: `Tests/TombIDE.Tests/Hosting/ShellCommandHostTests.cs`.
  - `TheCommandsOfAnAgent_TakeNoIdOfTheMenusAndKeysOfTheShell` builds the shell catalog (`ShellCommandContributor`)
    and every contributor that `AddTombIdeAgent` registers, in one `CommandHost`, as the program does. The services
    of the agent contributors are describe-only stand-ins (`DescribeOnlyService.For`, a small public addition in
    TombLib.Workbench next to the existing generic `Create`), so it runs on Linux. With the old ids it fails with
    "The commands of 'agent.levels' take ids that the catalog has already: levels.rename, levels.delete." (checked by
    running it with the fix set aside).
  - `EveryCommandThatTheProgramRegisters_FitsIntoTheOneCommandHostOfTheShell` composes the whole program
    (`AddTombIdeCore`, `AddTombIdeStudio`, `AddTombIdeShell`, `AddTombIdeAgent`) and resolves the host. It needs WPF,
    so it is Windows-only and is in Tools/CloudSession/linux-test-baseline.txt.
- Agent reference: `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` reports all four reference
  files current (no agent id changed).
- The other three tools: Tomb Editor (`TombEditorCompositionTests` and the host tests), WadTool
  (`WadToolStartupGraphTests`) and SoundTool (`SoundToolCommandTests`, `SoundToolStartupGraphTests`) already resolve
  their whole `CommandHost` with the shell and agent commands together, so a shared id fails there; no new test was
  needed for them.

## 2. Tomb Editor ignored WM_SYSCOMMAND SC_CLOSE after the command palette was opened

- Cause: not found. Without Windows I could only read the code. Nothing in the repository or in IDEKit hooks or
  handles `WM_SYSCOMMAND` or the window menu; the main window's only hook (`MainWindow.Shell.cs`) handled the
  clipboard and single-instance messages. The palette is a WPF `Popup` with `StaysOpen = false` (IDEKit QuickPick),
  not a modal window, so the main window is not disabled while it is open. The WPF `Window`, `HwndSource` and
  `WindowChrome` code and the AvalonDock hooks do not drop SC_CLOSE as far as I can tell.
- Fix: the hook of the main window now answers `WM_SYSCOMMAND` with `SC_CLOSE` itself: it marks it handled and calls
  `Close()`, the same path as the title bar Close button and a posted `WM_CLOSE`, which the report says work. So
  Alt+F4, Close window of the taskbar and UI Automation's WindowPattern.Close no longer depend on the default window
  procedure. A window that a modal dialog disabled (`IsWindowEnabled` false) is left to the default procedure, as
  before. The Closing handler (unsaved changes prompt, Cancel) runs as for any close.
- Test: none. The part that matters is the message path of a real window; there is no part without UI that would
  pin it.
- Check on Windows: the by-hand steps in docs/windows-checks.md. If someone traces the old behaviour with Spy++, the
  window procedure that swallowed SC_CLOSE would give the real cause.

## 3. The autosave name separator lost its space on import

- Cause: `LegacyConfigurationReader` loaded the old XML with `XDocument.Load(reader)`, which drops a text made only of
  white space, so `<AutoSave_NameSeparator> </AutoSave_NameSeparator>` read as "". The earlier versions read the file
  with `XmlUtils.ReadXmlFile` (`XmlReader.Create(stream, null)` and XmlSerializer), which keeps it (checked with a
  scratch program: that path gives " ", `XmlSerializer.Deserialize(Stream)` gives "").
- Fix: `XDocument.Load(reader, LoadOptions.PreserveWhitespace)`, and every string value is the element text as it is
  (no trimming helper). Ids (theme) are still checked with `IsNullOrWhiteSpace`.
- Tests (Linux, TombEditor.Core.Tests): the test fixture `SettingsFolder.Deserialize` now reads the old file the way
  the earlier versions did (`XmlUtils.ReadXmlFile`), so the shape it compares with keeps the space too.
  `AFileOfTheDefaults_ReadsAsTheDefaults_TheSeparatorOfOneSpaceIncluded` (a file of the defaults gives no changed
  value and the separator " ") and the malformed-file test (a value of white space is that text). All 45 settings
  tests pass on Linux.

## 4. editor.stepHeight was written to TombEditorSettings.json at every start

- Cause: `StatisticsBarViewModel` shows the setting by setting `StepHeightIndex` in its constructor
  (`SyncStepHeight`), and `OnStepHeightIndexChanged` wrote the height of every index change, so showing 256 wrote 256.
- Fix: `OnStepHeightIndexChanged` writes only a height that differs from the setting. A choice in the box is still
  written.
- Test: `Tests/TombEditor.Tests/Features/StatisticsBar/StatisticsBarViewModelTests.cs`,
  `ShowingTheStepHeightWritesNoSetting_AndAChoiceIsWritten` (index 3 shown, no user value; choosing index 1 writes 64
  as a user value). It loads WindowsBase, so it is Windows-only and is in the Linux baseline.

## 5. The Options dialog did not keep its place

- Cause: the other dialogs call `SettingsWindowPlacementStore.Remember` when they load; `OptionsWindow` did not.
- Fix: `OptionsWindow` calls it on Loaded with the key `Options`, with the settings of its view model
  (`OptionsWindowViewModel.Settings`, internal), so no `Editor.Instance` is added. No default entry is added to the
  defaults of `state.windowPlacements`: the store writes the entry when the dialog closes.
- Test: none. The dialog makes the same call as Transform, Find textures, Footstep sounds and Moveable, which have no
  test of their own either; a test would need the whole Options view model and a shown window. Check on Windows by
  hand.

## 7. SoundToolStartupGraphTests with the real dialogs could not resolve AppThemeService

- Cause: the program registers the theme service before the tool (`WPFInitializer.InitializeWPF`); the test host did
  not, and the real dialogs take it.
- Fix (minimal, as WIN2-A is not in the base): `SoundToolTestHost` registers `ThemingTestHost.Create()` (the shared
  test helper, a theme store in memory) as a singleton, and SoundTool.Tests links `Tests/Shared/ThemingTestHost.cs`.
  If WIN2-A also touches these two files, keep one registration and one link.
- Test: the startup graph tests need WPF (Windows-only, already in the baseline). SoundTool.Tests shows no new
  failure on Linux.

## 9. TRNG tomb4.exe flagged by Microsoft Defender

- MSTest has a clean way: `Assert.Inconclusive`. `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens`
  now reports its row inconclusive, with the reason and the system message, only when the install ends with
  `ProjectSetupException` (`FileBlocked`) whose exception chain holds an `IOException` with ERROR_VIRUS_INFECTED or
  ERROR_VIRUS_DELETED (0x800700E1, 0x800700E2). Every other failure, including other blocked files, still fails the
  row, and the checks after the install are unchanged.
- Check on Windows: with Defender on, the trng row is inconclusive with the reason; with an exclusion or Defender off,
  it passes. On Linux the test was already in the baseline (the installed version cannot be read there); the same
  three rows fail as before.

## 10. SoundToolUndoTests: catalog.new/open/save/saveAs, reference.open, sfx.build, sfx.extract

- Already fixed in the base by 7f4191ad7: `SoundToolUndoTests` lists them as not changing the catalog, with a reason
  each (they run the same view-model methods as the file.* commands). No change here.

## 20. TombLibWpfViewTests: a click on the empty-state hint must reach the map

- Cause: the test, not the product. `TextureMapBase` already makes the empty state not hit-testable over a map that
  draws its transparent background. The test's window was never shown, and `UIElement.InputHitTest` passes over
  elements that are not visible on screen (`IsVisible` false), so the hit test found nothing.
- Fix: the test shows its window without activating it (`ShowActivated = false`), flushes the dispatcher, then hit
  tests. What it checks is unchanged.
- Windows-only (WPF).

## Tests run on Linux

- TombIDE.Tests: `--new` lists only `EveryCommandThatTheProgramRegisters_FitsIntoTheOneCommandHostOfTheShell`
  (added to the baseline). `TheCommandsOfAnAgent_TakeNoIdOfTheMenusAndKeysOfTheShell` passes.
- TombIDE.Core.Tests, TombEditor.Core.Tests, SoundTool.Tests: `--new` lists nothing.
- TombEditor.Tests: `--new` lists only `ShowingTheStepHeightWritesNoSetting_AndAChoiceIsWritten` (added to the
  baseline).
- Full solution build (`Tomb Editor.slnx`, Debug x64): 0 errors, no warnings in the touched files.

## Check on Windows

- Run `ShellCommandHostTests`, `StatisticsBarViewModelTests`, `TombLibWpfViewTests`, `SoundToolStartupGraphTests`,
  `SoundToolUndoTests`, `LegacyConfigurationReaderTests` and `ProjectCreationTests` (Defender on and off).
- TombIDE starts; F2 and Delete on the Levels page, the Game page dialogs, and the agent commands by their old names.
- Alt+F4, taskbar Close and UI Automation Close after the command palette was open, and while it is open.
- The settings import with a space as separator, no `editor.stepHeight` in a fresh JSON, the Options dialog place.
- The steps are in docs/windows-checks.md, "Windows run 2 report fixes (WIN3-A)".

## Left out

- Item 2: the root cause; the fix makes the close independent of it, but the cause stays unknown without a trace on
  Windows.
- Items 11, 18 and 19 of the report: other lanes.

## Library candidates (IDEKit)

- None.
