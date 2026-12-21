# NOTES: WIN-SUITE, the tool failures of the first Windows run

Items 7 to 12 of the Windows report (`docs/windows-report.md` on `claude/windows-checks`) and the display scale of the WPF
test hosts. No agent command was added or changed, so the agent references were not regenerated.

## What was built

### The WPF test hosts render at 96 dpi whatever the display scale

- `Tests/Shared/UnscaledWpfTestProcess.cs`: a module initializer that makes the test process DPI-unaware
  (`SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_UNAWARE)`) when the test assembly loads, before any test starts
  WPF. The test host (`testhost.exe` of Microsoft.TestPlatform.TestHost 17.5.0, and 18.8.1) declares no DPI awareness in
  its manifest (checked), so the process chooses at run time: WPF makes it aware when it starts unless the process has
  chosen already, and the choice is made once per process. Windows then gives the process 96 dpi and scales its windows
  as bitmaps, so the layout rounding, the sizes and the pixels are those of 100 percent.
- `Tests/Directory.Build.props` compiles the file into every test project with `UseWPF` true (DarkUI.WPF, SoundTool,
  TombEditor, TombIDE, TombIDE.ScriptingStudio, TombLib.Scripting.Wpf, TombLib.Theming.Wpf, TombLib.Workbench, WadTool):
  one place, so no host of its own (StaUiThread, DarkUiTestHost, the three WpfTestHost classes, DispatcherTest, WpfTest)
  has to remember it. An item condition sees the `UseWPF` of the project, because MSBuild evaluates the items after all
  properties.
- `TemplatePixelTests.TheHost_RendersAt96Dpi` stays the detector; its message now names the fix.
- `WindowPlacementKit` already sets a per-monitor-aware context on its own thread for the desktop pixels, so the
  two-monitor placement tests keep working in an unaware process.
- Not done: skipping the pixel tests when the scale cannot be forced. It is not needed if the call works (see "Check on
  Windows"); if it does not, the detector fails with a clear message and the skip is the next step.

### Item 7 and item 10 (first test): commands that are not host commands

`MainWindowStyleTests.EveryMenuItemAndButtonWithACommandRunsItThroughTheCommandHost` (SoundTool) and
`WadToolWindowBindingTests.EveryMenuItemAndButtonThatHasACommandIsACommandOfTheHost_...` (WadTool) now name the two
exceptions explicitly: Copy agent setup of `AgentSwitchViewModel` (Tools menu) and Stop of `AgentStatusViewModel` (the
status indicator), compared by reference with the window's `AgentSwitch.CopySetupCommand` and
`AgentStatus.StopCommand`. Both tests also check that the Tools menu has the Copy agent setup item.

Why not host commands: the agent switch model is the one shared menu piece of Tomb Editor, WadTool and SoundTool (its
check item is no command either), and the status indicator is a shared control with its own view model, used by
TombIDE's studio too. Moving Copy agent setup into each tool's host would split the agent menu over two mechanisms and
register the same command three times (Tomb Editor has yet another command system); a Stop bound to each tool's host
would couple the shared control to every host. TombIDE's studio registers `agent.toggle` and `agent.copySetup` as host
commands because its menus are built from the host's menu table; that fits the studio and is left as it is.

### Item 8: DarkUI token consumers

`DarkUI/DarkUI.WPF/Theming/darkui-tokens.json` lists
`TombLib/TombLib.Workbench.Wpf.Hosting/AgentBridge/AgentStatusIndicator.xaml` as a reader of `Color_Text_Warning`, and
`darkui-token-table.md` counts 14 readers. `DARKUI_REGENERATE=1` does not run on Linux (`TokenTable.Parse` loads
PresentationCore), so the two lines were written by hand. A Python copy of the scan of `TokenConsumers` and
`ResourceKeyReads` over the whole tree found this one difference and no other, before and after the edit.

### Item 9: TombIDE.Core.Tests

- `AgentRelayStartupTests.TheRelaySwitchRunsTheRelayWithoutLoadingTheUiLibraries`: the real cause is that the relay
  changed, not the wait. Since "Give every agent bridge its own pipe and let the relay pick a window" the relay is
  `AgentInstanceRelay` of TombLib.Workbench, which does not use `Nickelony.Toolkit.Commands.Mcp`, so that canary can
  never be loaded; and the relay no longer gives up with exit code 1 when nobody listens, it stays and answers until the
  agent closes its input. The test now sends a JSON-RPC `ping` (the one request the relay answers without a bridge) and
  waits up to 20 s for the answer instead of sleeping 1.5 s, checks `TombLib.Workbench` as the canary that the module
  list sees managed assemblies, then the UI libraries and the window as before, then closes standard input and expects
  exit code 0 and nothing more on standard output.
- `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens (trng,True)`: the install extracts the TRNG package
  and then the FLEP layer, which replaces `tomb4.exe` moments after it was written, while the virus scanner holds it.
  The Toolkit's `AtomicFileWriter` retries a sharing violation for 150 ms only. New
  `TombIDE/TombIDE.Core/Extraction/HeldFileReplaceRetry.cs` runs a replace again after 100, 200, 400 and 800 ms while it
  fails with a sharing or lock violation (the Toolkit's own `SharingViolationRetry.IsSharingViolation`, reused), and
  `Wrap` puts it into the replace of `AtomicFilePrimitives`. `ToolkitArchiveExtractor` builds its `ArchiveExtractor`
  over an `AtomicFileWriter` with the wrapped primitives, so every extraction of TombIDE (project creation, engine
  update, plugins) waits for a scanner. No TombIDE.Core helper did this before (checked `BlockedFileClassifier`,
  `FolderOperations` and the other file code). Worst case before the user sees the "blocked by another program" error:
  five Toolkit attempts of up to 1.5 s each.
- Tests: `Tests/TombIDE.Core.Tests/Extraction/HeldFileReplaceRetryTests.cs` (the delays in order until the program
  lets go, the last failure after one attempt more than there are delays, no retry of other failures, the wrapped
  primitives retry the replace and keep the other operations). They run on Linux.

### Item 10: WadTool.Tests

- `EveryTextOfTheCommandFileIsUsed_AndEveryUsedTextIsThere`: the texts `AgentStartFailedCaption`, `AgentNameInUse`,
  `AgentNotReady`, `AgentStartFailed`, `AgentToggle*` and `AgentApproval*` were already removed from
  `WadTool/Localization/WadToolCommands.json` (the only language file of WadTool) when the agent settings moved to the
  suite file; the test still listed them. The list now holds the two agent texts the file has and the code uses,
  `AgentBusy` and `AgentClosed`.
- `WadToolUndoTests.RunWith` knows `ImportAnimationArguments` (the `animation.import` case).
- `WadToolAgentSwitchTests`: the cause is not the approval box of one process (that is the WPF prompt, which these tests
  replace with `FakeAgentPrompt`), and the order of the checks is unchanged. Two things changed after the tests were
  written: a switch that was just turned on is in Auto mode, which runs `lighting.toNormals` without a question, so the
  approval was allow-once and the next call, with the file off, went to the question, which the guard refuses with the
  library's "could not ask for approval"; and the refusal text became `AgentClosed` ("Agent access is off, the settings
  cannot be read, or the command runs only in Full control ..."). Both tests now choose Ask before every edit first
  (their premise is a question), and check the current text. Tomb Editor, SoundTool and TombIDE use the same
  `AgentRunGuard` and passed their agent tests on Windows, so nothing else was changed.

### Item 11: TombIDE.Tests

`NewProjectViewTests.StepOneHasTheEngineListOf272PixelsBesideTheFieldsAndTheRenderedAboutText` compares the rows of the
list with the engines of the view model instead of pinning 6 (TRNG Community Edition made 7). The name does not say 6.

### Item 12: TombIDE.ScriptingStudio.Tests

- `StudioMenuTable.Unplaced` (production) lists `files.*`, `script.check` and `api.*`: agent commands have no menu.
- `StepOrderTests`: `AgentFileCommands`, `AgentCheckCommand` and `AgentApiCommands` follow `AgentCommands` in the
  Commands stage (registration order in `AddStudioAgentBridge`); `AgentBridgeController` was already in the expected
  list, last of the modules. The order is right: the controller reads the permissions from the catalog when it starts,
  after every agent command has registered.
- `FlushGuardTests`: `AgentCheckCommand.cs` (flushes the open documents through the session, then compares the version
  of each with the version of its diagnostics) and `AgentDocumentWriter.cs` (flushes through the session before it
  reads a version, and hands its writes to the session's `ApplyEditAsync`) are listed with their reasons, like
  `AgentCommands.cs`. No accessor of the session gives the version after a flush; `DocumentAccess` gives the text only.
- `CoreCommandsTests` (both menu tests): File > Preferences shows "Let AI Agents Work in TombIDE" and "Copy Agent
  Setup" after "Text Editor Settings...", in one group (the table puts them in group 3 of `File/Preferences`).
- `StatusBarTests.TheStudioFillsTheThreeZones`: the right zone starts with `agent.status` (order 0, before
  `build.state`); the segment is there while hidden.

## Tests run on Linux

- `TombIDE.Core.Tests`: `HeldFileReplaceRetryTests` (all pass) and the extraction tests.
- No new failure against `Tools/CloudSession/linux-test-baseline.txt` in TombIDE.Core.Tests, WadTool.Tests,
  TombLib.Workbench.Tests, TombLib.Tests, SoundTool.Tests, TombIDE.Tests and DarkUI.WPF.Tests (the coordinator's
  `newfail.sh`).
- Full solution build: 0 errors. The one warning in a touched file (`WadToolUndoTests.cs` line 316, CS8625) was there
  before.

## Check on Windows

Run at a display scale of 125 percent (and once at 100 percent):

1. DarkUI.WPF.Tests: `TemplatePixelTests.TheHost_RendersAt96Dpi` first; then the whole project, especially
   `EveryPrimitiveAndState_DrawsTheCommittedPixels`, `EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList`,
   `FamilyFocusVisualStyle_DrawsTheSamePixelsAsTheSystemFocusVisual`, the `ControlChrome*` tests,
   `PlaceholderAlignmentTests`, `DialogFooterTests`, `WindowCaptionButtonTests`, `FlatButtonStateTests`,
   `TextRenderingTests`, `DialogCenteringTests`, and `TokenConsumersTests` (the hand edit of item 8; if it fails, run
   it with `DARKUI_REGENERATE=1` and commit the two files).
2. TombEditor.Tests `EditorViewsThemeTests.TheViewsOfTheEditorLoadTheirXamlOnEveryTheme`; TombIDE.Tests
   `ShellViewsTests` (sidebar, title bar), `StartPageViewTests.ARowIs52PixelsTall...`, `ButtonOutlineTests`,
   `NewProjectViewTests`; WadTool.Tests `ToolBarSeparatorTests`; TombIDE.ScriptingStudio.Tests
   `ArgumentHintSlideTests`, `FindInFilesViewLayoutTests`, `TextRenderingPageTests`, `ExplorerEditBoxTests`; the
   placement tests on two monitors if a second monitor is there (`WorkbenchDialogCenteringTests`, `DialogCenteringTests`).
   If `TheHost_RendersAt96Dpi` still fails, the process chose its awareness before the module initializer ran: the next
   step is a skip with a clear message in the pixel tests.
3. SoundTool.Tests `MainWindowStyleTests`; WadTool.Tests `WadToolWindowBindingTests`, `WadToolCommandTests`,
   `WadToolUndoTests` (the `animation.import` case), `WadToolAgentSwitchTests` (all, especially the two changed tests).
4. TombIDE.Core.Tests `AgentRelayStartupTests` (if `TombLib.Workbench` is not in the module list while the relay
   answers, `Process.Modules` does not show managed assemblies on that machine and the canary needs another route) and
   `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens` (all rows, with the virus scanner on), twice.
5. TombIDE.ScriptingStudio.Tests `MenuAccessKeyTests`, `StepOrderTests`, `FlushGuardTests`, `CoreCommandsTests`,
   `StatusBarTests`; and `ScriptCatalogViewTests.CtrlPageDownInTheCatalog_...` and
   `ExplorerOperationsTests.ANewFileOfTheExplorer_...`, which failed once at 125 percent and passed in the rerun (not
   DPI related as far as the report could tell; possibly timing).
6. By hand: create a TRNG project with FLEP in TombIDE with the virus scanner on; it is created (a slow scan delays it
   by up to a few seconds instead of failing).

## Left out

- The other report items (1 to 6, 13 to 15) are other lanes.
- `TombEditor/MainWindow.xaml` still binds the agent switch item's `IsEnabled` to `IsAvailable`, which
  `AgentSwitchViewModel` no longer has (a binding error, harmless: the item stays enabled). One line for the Tomb
  Editor lane.
- Duplicates seen, not merged (no Windows run here to check four test projects): `FakeAgentPrompt` is the same class in
  `Tests/WadTool.Tests/TestDoubles.cs` and `Tests/SoundTool.Tests/TestDoubles.cs`, and `Tests/Shared/RecordingAgentPrompt.cs`
  does the same with a fixed Deny; one shared prompt with a settable decision would serve all of them.

## Library candidates (IDEKit)

- **A retry budget for sharing violations in Nickelony.Toolkit.AtomicFiles.** Today `SharingViolationRetry` has fixed
  delays (10, 20, 40, 80 ms), which an indexer outlasts rarely but a security program that scans a new executable
  outlasts often. Proposal: a `SharingViolationRetryPolicy` (the delays, or a total time with a growth factor) that
  `AtomicFileWriter` takes in its constructor (default: today's delays) and `SharingViolationRetry.RunAsync` takes as an
  argument, so the wait is asynchronous and not a `Thread.Sleep` inside a primitive. General purpose: any program that
  writes executables or files that scanners and sync clients open. It may reshape the constructor of `AtomicFileWriter`
  (IDEKit has not shipped). The suite switches in `ToolkitArchiveExtractor`: build the writer with the policy, and
  delete `HeldFileReplaceRetry` and its tests.
