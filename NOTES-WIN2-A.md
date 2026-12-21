# NOTES: WIN2-A, Windows run 2 fixes part A

Items 16 (WadTool and SoundTool hang at start), 7 (SoundTool `MainWindowStyleTests`) and 10 (the WadTool tests) of
`docs/windows-report.md`. No commands were added or changed.

## What the base already had

`docs/windows-report.md` in the base is the report of the first Windows run: it tested `e566aae4a`. The second run
(on `e696be283`) committed goldens and hotkey fixtures but not its report (`docs/windows-report-2.md` is named in its
commits and is not in the repository). Two commits after `e566aae4a` had already answered items 7, 10 and 16:

- `bc8e27739` "Fix the start of WadTool and SoundTool, which hung on a factory cycle": `WadToolDialogs` and
  `SoundToolDialogs` take a `Func<AgentToolController>` (registered in both composition roots) and read the controller
  when Options opens; a startup graph test per tool builds the real dialogs.
- `cfd648f1c` "Bring the tool tests up to date with the agent work": the shared agent commands as named exceptions of
  the binding tests, the stale agent texts, the `animation.import` case of the undo test, and the mode of the two switch
  tests.

This item checked each of them against the code of the base, fixed what was still wrong or had gone stale since, and
made the regression test of item 16 fail fast instead of hanging.

## Item 16: WadTool and SoundTool never open their window

Cause (verified in the code and reproduced on Linux with Microsoft.Extensions.DependencyInjection alone): the
`CommandHost` factory resolves every `ICommandContributor`; the WadTool contributor needs `WadToolShell`, which needs
`IWadToolDialogs`; the dialogs took `AgentToolController`, whose factory resolves `AgentBridgeHost`, whose factory
resolves `CommandHost` again. The container detects cycles of constructors only; through factories it recursed until
its stack guard moved the resolution to another thread, which waited for the singleton lock that the first thread
held. A scratch program with the same shape (factory, constructor, constructor, factory, factory) hangs the same way
on Linux.

Fix (in the base, `bc8e27739`): the dialogs take `Func<AgentToolController>` and call it when Options opens. That is
the edge Tomb Editor breaks too: its Options window reads the controller when it opens
(`OptionsWindowViewModel`), and no contributor of its command host depends on an agent piece
(`TombEditorAgentServiceCollectionExtensions` says the session cannot be a dependency of a contributor). Moving the
edge into `AgentBridgeHost` (a late `CommandHost`) would change the shared library for a wiring mistake of two tools.

What this item added:

- `Tests/Shared/FactoryCycleGuard.cs` (`services.GuardFactoryCycles()`): replaces every factory registration with one
  that runs the same factory and throws, naming the cycle (for example
  `Host -> IContrib -> DialogsDep -> Controller -> Bridge -> Host`), when a registration is built again by the same
  provider while it is still being built. Checked with a scratch program on Linux: the cycle of item 16's shape
  throws at once with its path; without the guard it hangs (still running after 10 s); a graph without a cycle
  resolves as before.
- `WadToolTestHost` and `SoundToolTestHost` apply it to every container they build, and so does the program container
  of `TombEditorCompositionTests` (the one `TheExit_StopsTheAgentBridge_AndClosesTheLevelSession` starts). A cycle
  through factories in any test of those projects now fails that test with its path instead of deadlocking the shared
  UI thread of the tests, which blocked every later test of the run.
- The startup graph tests (`WadToolStartupGraphTests`, `SoundToolStartupGraphTests`, renamed
  `TheMainWindowTheCommandHostAndTheAgentBridgeResolveWithTheRealDialogs_WithoutACycle`) now resolve what the start
  resolves: the command host, the main window (built, not shown) and the agent controller, with the real dialogs, and
  check that the `Func<AgentToolController>` of the dialogs gives the controller of the program. `[Timeout(60000)]`
  stays as the limit for any other hang.

The tests need WPF (the hosts take the WPF dispatcher), so they cannot run on Linux; the renamed tests replace the old
names in `Tools/CloudSession/linux-test-baseline.txt`.

### The same cycle elsewhere

Checked by reading the compositions:

- Tomb Editor: no contributor of the command host takes an agent piece (`AgentToolController`, `AgentBridgeHost`,
  `TombEditorAgentSession` and its backup, the switch and status models); `TombEditorAgentSteps` takes the journal and
  the editor accessor and follows the session only when the bridge starts; Options reads the controller when it opens.
  The program container of `TombEditorCompositionTests` is now guarded, so a later edge of that kind fails there.
- TombIDE (shell): the contributors (`ShellCommandContributor` over `ShellViewModel`, and the project, level, plugin,
  play, branding and game image commands) take no agent piece; `ProjectAgentController` is resolved by `Program` after
  the window. `HostAgentTools` resolves the controller, but only a studio container asks for it, from its own provider,
  when a project opens.
- TombIDE (Scripting Studio): its command host has no contributors; the commands register as startup steps that take
  the host, so `OptionsService` taking `AgentToolController` makes no cycle.
- WadTool and SoundTool: besides the dialogs, the agent pieces are taken only by the main window, the startup and the
  composition, none of which a contributor needs.

No other factory cycle was found. TombIDE's tests were not given the guard (no test there builds the whole root with
its agent slice); see "Left out".

## Item 7: SoundTool `MainWindowStyleTests.EveryMenuItemAndButtonWithACommandRunsItThroughTheCommandHost`

Cause: the Tools menu binds `AgentSwitch.CopySetupCommand` and the status bar holds the agent status indicator, whose
Stop button binds `StopCommand`; both are commands of the agent models that every tool shares, not host commands.

Fix (in the base, `cfd648f1c`, checked here): the test names the two as exceptions and checks that the Tools menu copies
the setup. That matches Tomb Editor, whose main window binds the same `CopySetupCommand` of the shared switch model
(`TombEditor/MainWindow.xaml`); making them host commands would mean a host command per tool for a model that the
workbench owns. No XAML command binding of the SoundTool or WadTool window changed since the Windows run.

## Item 10: WadTool.Tests

- `WadToolWindowBindingTests.EveryMenuItemAndButtonThatHasACommandIsACommandOfTheHost_...`: the same cause and fix as
  item 7 (in the base).
- `WadToolCommandTests.EveryTextOfTheCommandFileIsUsed_AndEveryUsedTextIsThere`: the agent texts of the old
  per-tool switch (`AgentStartFailedCaption` and the others) left the command file with the suite settings; the test
  lists only `AgentBusy` and `AgentClosed` now (in the base). Checked here against `WadTool/Localization/WadToolCommands.json`
  with a script that applies the rule of the test: every key is used and every used key is there, including the
  texts the sprite and animation detail commands added since.
- `WadToolUndoTests.EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_...`: at the Windows run the
  `animation.import` case had arguments that `RunWith` did not know (fixed in the base). Since then six Actions that
  change the wad were added by reviewed lanes (`animation.setStateChanges`, `animation.setCommands`, `sprite.add`,
  `sprite.replace`, `sprite.remove`, `sprite.align`), with no case and no reason, so the test would now fail at its
  first assertion. Fixed here: a case for each (one step, undone and redone exactly, twice) and the argument types in
  `RunWith`. Each command commits a copy of the object through the history (`WadContentService.Commit`), so the product
  was right and the list was stale.
- `WadToolUndoSafetyTests.EveryCommandThatIsNotAQueryIsClassifiedByWhatItDoesToTheHistory` (not in the report, the same
  staleness): the six commands were missing from its table; each is "Recorded" with its reason now.
- `WadToolAgentSwitchTests.ARunThatWasApprovedWhileOnIsRefusedAfterAnotherWindowWritesOff_...` and
  `AnAgentIsRefusedAtItsNextCallWhenAnotherWindowTurnedTheBridgeOff_WithoutACooldown`: the order in the library is: the
  catalog and `IsOpenFor` (which lets an action through to the gate, `AgentToolSwitch.IsOpenBeforeGate`), then the
  approval (no question when the mode runs the command without asking or the session allowed it), then the gate of the
  run (`AgentRunGuard.Begin`). When a question is due and the switch is off, the guarded prompt throws and the library
  answers "could not ask for approval ... A later call asks again" with no cooldown; that is the documented behaviour
  of `AgentRunGuard` and what the first test checks. The plain message of the gate comes when no question is due. At
  the Windows run the default mode of a switch that was just turned on had become Auto, which allows once: the second
  call of the second test asked again, and the guarded prompt refused it. The product is as designed; the tests choose
  "Ask before every edit" now, so the first call is allowed for the session (in the base, `cfd648f1c`, checked here
  against `AgentBridgeHost.DecideWithoutAsking` and the approval gate of Nickelony.Toolkit.Commands.Mcp).

## How it was verified

- Full solution build, Debug x64: 0 errors.
- Linux: `run-tests-linux.sh --new WadTool.Tests SoundTool.Tests` reports no failure outside the baseline (WadTool.Tests
  177 failed, 152 passed, 16 skipped; every failure is a WPF test of the baseline). The tests changed here need WPF and
  fail on Linux with `WindowsBase` missing, as listed.
- The guard: a scratch program (not committed) over the same shared file, as described under item 16.

## Check on Windows

- WadTool.Tests: `WadToolStartupGraphTests`, `WadToolUndoTests`, `WadToolUndoSafetyTests`, `WadToolWindowBindingTests`,
  `WadToolCommandTests`, `WadToolAgentSwitchTests`, then the whole project (every test now builds its container through
  the guard).
- SoundTool.Tests: `SoundToolStartupGraphTests`, `MainWindowStyleTests`, then the whole project.
- TombEditor.Tests: `TombEditorCompositionTests`.
- By hand: start WadTool and SoundTool in Debug and Release; the window opens; Options > AI agents opens in each and the
  switch works; close and start again.

## Left out

- The run 2 report itself is not in the repository; if it lists other WadTool or SoundTool failures, they are not
  covered here.
- TombIDE's tests do not use the guard: no TombIDE test builds the shell root with its agent slice and resolves the
  command host, and adding one is beyond this item. The reading above found no cycle there.
- The baseline format and `run-tests-linux.sh` (names cut at the first space) are lane B's; the script in the base
  already prints whole method names.
