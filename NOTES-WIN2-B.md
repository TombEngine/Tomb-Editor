# NOTES: WIN2-B, Tomb Editor, TombIDE and TombLib items of the Windows report

Items 1 to 6, 8, 9 and 11 to 15 of `docs/windows-report.md`, and the baseline name cut. Base: `9df8079d9`.

## What the base already held

The report in the base is the report of the run at `e566aae4a`. Every item of this lane was fixed after that commit
and before the base, by the branches whose notes are `NOTES-WIN-TE.md` (items 1 to 6 and 13 to 15, and the baseline)
and `NOTES-WIN-SUITE.md` (items 8, 9, 11 and 12). Run 2 on Windows committed goldens only (`5c19ab37e`,
`1bfaaa61d`); its report (`docs/windows-report-2.md`) is not in the base. Each cause and fix was checked again in the
code of the base:

1. **`textures.apply` without `area`** (`667691a82`). The framework binds with required constructor parameters, so a
   nullable parameter without a default is required. `Area` of `ApplyTextureArguments` and `ClearTexturesArguments`,
   `SourceArea` of `textures.copy-room` and the name of `animatedSets.add` default to null now. New in this branch:
   the check of every tool (below).
2. **Group categories** (`667691a82`). `Seams`, `Pathfinding`, `TextViews`, `Blueprints`, `LightingAssistant`,
   `Playability` and `LevelGuide` have a `Category` key in `EN/TombEditor.json`, and each contributor reads its own.
   English is the only language file.
3. **Agent end-to-end test** (`9effda448`). The product is right: `Program.cs` composes on the services of
   `WPFInitializer.InitializeWPF`, which registers `ILocalizationService`, and the agent factories resolve it lazily,
   so the order of the registrations does not matter. The test composed without it; it now registers it.
4. **Walkthrough** (`83202bd41`). `docs/first-level-walkthrough.md` line 170 asks for `["seams"]` and line 174 answers
   the seams check only; the full `level.check` at line 350 lists all five checks.
5. **Redo of `triggers.add`** (`e98674ff7`, product bug). The undo instance of an added trigger had no redo, so its
   undo cleared the redo list; it now records the trigger for the redo.
6. **Crate counted twice** (`f52877933`, test bug). The flip room of the fixture's hall is a clone of the hall, and
   imported geometry is copied to flip rooms, so the level holds the crate twice; the test expects 2 and checks the
   copy.
8. **Token consumers**. `darkui-tokens.json` lists `AgentStatusIndicator.xaml` as a reader of `Color_Text_Warning`
   and the table counts 14. `DARKUI_REGENERATE=1` cannot run on Linux (`TokenTable.Parse` loads PresentationCore).
   Checked again at the base with a Python copy of the scan of `TokenConsumers`/`ResourceKeyReads`/`SourceScanner`:
   every token's `consumers` array equals the scan, and every "Reader files" count of the 101 rows of
   `darkui-token-table.md` equals the length of its array. No change.
9. **TombIDE.Core.Tests**. The relay no longer uses `Nickelony.Toolkit.Commands.Mcp` (it is `AgentInstanceRelay` of
   TombLib.Workbench), so the test waits for an answer to `ping` and checks `TombLib.Workbench` instead. The TRNG
   install: `AtomicFileWriter` retries a sharing violation for 150 ms only, which users' scanners outlast too;
   `HeldFileReplaceRetry` retries the replace of every extraction of TombIDE for up to 1.5 s.
11. **Engines of the new project view**: the test compares the rows with the engines of the view model.
12. **Scripting Studio pinned lists**: the menu table's `Unplaced` list holds `files.*`, `script.check` and `api.*`;
    the step order, the menu and divider lists and the status bar zones list the agent steps, items and the
    `agent.status` segment that the reviewed agent work added. Flush guard, checked again at the base: of the agent
    files that read the store, `AgentCommands.cs`, `AgentCheckCommand.cs` and `AgentDocumentWriter.cs` call
    `documents.PublishPendingEditsAsync` (the session's flush) before they read a version, and
    `AgentChangeReview.cs` and `AgentDocumentWriter.cs` write through the session's `ApplyEditAsync`. None reads the
    text on its own, so the list of readers is right with their reasons; `FlushGuardTests` passes on Linux.
13. **Lua property script** (`50eb4b667`). `LuaPropertyScriptBuilder` ends every line with LF, so the compiled file is
    the same on every platform; run 2 wrote the `*.tombengine.windows.txt` goldens again with it. New in this branch:
    the dump (below).
14. **TombLib.Data.Tests** (`0f54c3f52` and the reference test fix). The compressed bytes of PngWriter are in a
    golden per platform (`PngWriter.Windows.txt` written by run 2); the portable golden holds the chunks, scanlines
    and decoded pixels. The reference test judges what TombLib.Data references, not the shared framework or the
    `runtimes/<rid>` builds that the runtime loads on Windows.
15. **UserPipes** (`36d2cfcdb`). `Nickelony.Toolkit.UserPipes` is a net10.0 package (named pipe on Windows, Unix
    socket elsewhere) used by the agent bridge on every platform, so `WorkbenchArchitectureTests` allows it.

**Baseline name cut** (`20e3fe950`). `run-tests-linux.sh --failures` prints the whole method name from the results
file, and the lines that were first words of display names are replaced by their methods. Checked at the base: no
line of `linux-test-baseline.txt` is one of the names of the report (`A`, `An`, `French`, ...); the five one-word
DarkUI lines left (`Darken`, `Lighten`, `Mix`, `OneOf`, `Opaque`) are real method names.

## What was built

1. **Every tool's nullable arguments can be left out** (commit "Check that every tool's nullable arguments can be left
   out"). The check that Tomb Editor's reference tests had moves into the shared
   `Tests/Shared/AgentReferenceFiles.cs` (`AssertEveryArgumentThatMayBeNullCanBeLeftOut`, over
   `JsonSchemaCheck.FindRequiredNullableMembers`), and the reference tests of WadTool, SoundTool and the projects
   bridge of TombIDE call it too (`JsonSchemaCheck.cs` is linked into WadTool.Tests and SoundTool.Tests). The one
   member it finds outside Tomb Editor is the value of a Lua property of WadTool's `object.setLuaProperties`, which
   an agent sends as null to remove the value: required on purpose, so that a value left out by mistake never removes
   one, and named in the WadTool test (the check also fails when a listed member stops being required). The Scripting
   Studio bridge has no reference that composes without WPF; its argument records (`AgentApiModels.cs`,
   `AgentCheckModels.cs`, `AgentFileCommandModels.cs`, `FindInFilesArguments`) were read: every nullable member has a
   default. No schema changed, so the references stay current (`Tools/AgentReference -- --check`: all four
   current). A test of `textures.apply` without `area` through the command host cannot run on Linux (the texturing
   group tests need the editor, which needs user32); the schema check runs on Linux and the group test
   `TexturingCommandTests.ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack` calls without `area` on
   Windows.
2. **The dump of the Lua property script** (commit "Sum up the Lua property script by its text and its line ending
   apart"). `Tests/Shared/Characterization/CompiledOutput.cs` sums the script up by the text of its lines (a CR at
   the end of a line is not counted) and adds `ends=CRLF` when the script has a CR. A CR LF script still fails the
   portable golden, with a line that says why, instead of changing the checksum of every line. The builder writes LF,
   so no golden changed: the 16 portable rows pass on Linux as they are.
3. `docs/windows-checks.md`: new section "Windows run 2 fixes".

## Tests run on Linux

- TombEditor.Tests: `TombEditorAgentReferenceTests` (`TheCommittedReferenceIsCurrent`,
  `EveryArgumentThatMayBeNullCanBeLeftOut`, `EveryCommandHasItsEnglishTitleDescriptionAndCategory` pass); the tests of
  items 1 to 6 (`TombEditorAgentRulesTests`, `TexturingCommandTests`, `SeamQueryTests`, `PlayabilityQueryTests`,
  `LevelDataCommandTests`, `FirstLevelWalkthroughTests`, `TombEditorAgentEndToEndTests`, `TriggerAddUndoTests`): the
  four that need no WPF pass, the rest need WPF and are in the baseline (`--new`: nothing new).
- WadTool.Tests, SoundTool.Tests, TombIDE.Tests: the whole projects with `--new`: no failure outside the baseline;
  the new `EveryArgumentThatMayBeNullCanBeLeftOut` tests pass in all three.
- TombLib.Tests: `TombEngineCompiledOutputGoldenTests` (16 portable rows pass; the 17 Windows rows are skipped on
  Linux).
- TombLib.Data.Tests: the whole project, 86 of 86 pass.
- TombLib.Scripting.Tests: `WorkbenchArchitectureTests`, 12 pass.
- TombIDE.Core.Tests: `HeldFileReplaceRetryTests` pass; `AgentRelayStartupTests` and `ProjectCreationTests` need
  Windows and are in the baseline (`--new`: nothing new).
- TombIDE.ScriptingStudio.Tests: `FlushGuardTests`, 4 pass. `MenuAccessKeyTests`, `StepOrderTests`,
  `CoreCommandsTests` and `StatusBarTests` need WPF.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: all four references current.
- Full solution build, Debug x64: 0 errors.

## Check on Windows

All in `docs/windows-checks.md`, "Windows run 2 fixes":

- The new `EveryArgumentThatMayBeNullCanBeLeftOut` of `WadToolAgentReferenceTests`, `SoundToolAgentReferenceTests`,
  `ProjectAgentReferenceTests` and `TombEditorAgentReferenceTests`.
- `TombEngineCompiledOutputGoldenTests` (portable rows and the Windows rows) without the variable; no row shows
  `ends=CRLF`.
- The failing tests of the report for these items, which must pass now: TombEditor.Tests `TombEditorAgentRulesTests`
  (the strict dialogs and the two selection tests), `TexturingCommandTests.ApplyTexturesTheFloorsThatTheRuleTakes_...`,
  the six `TheCore...EnglishText(s)_AndTheGroupClaimsNoLegacyCommand` tests, `TombEditorAgentEndToEndTests`,
  `FirstLevelWalkthroughTests`, the two `LevelDataCommandTests` and `Undo/TriggerAddUndoTests`; DarkUI.WPF.Tests
  `TokenConsumersTests`; TombIDE.Core.Tests `AgentRelayStartupTests` and
  `ProjectCreationTests.TheShippedPackagesInstallAProjectThatOpens` (virus scanner on); TombIDE.Tests
  `NewProjectViewTests`; TombIDE.ScriptingStudio.Tests `MenuAccessKeyTests`, `StepOrderTests`, `FlushGuardTests`,
  `CoreCommandsTests`, `StatusBarTests`; TombLib.Data.Tests `PngWriterGoldenTests`, `TombLibDataReferenceTests`;
  TombLib.Scripting.Tests `WorkbenchArchitectureTests`.
- By hand: the checks of the two sections "Fixes of the first Windows run" and "The tool failures of the first Windows
  run" of `docs/windows-checks.md`, if run 2 did not do them (trigger add, Ctrl+Z, Ctrl+Y; palette categories; a
  TombEngine level with Lua properties; a TRNG project with FLEP with the virus scanner on).

## Library candidates (IDEKit)

None new. `NOTES-WIN-SUITE.md` proposes a retry policy for sharing violations in `Nickelony.Toolkit.AtomicFiles`
(item 9); it still stands.

## Left out

- No item needed a product change in this branch: every product bug of these items (5, 13, and 1 and 2 in the
  argument records and the language file) was fixed in the base.
- The run-2 report (`docs/windows-report-2.md`) is not in the base, so failures that only run 2 found are not covered
  here. Commit `5c19ab37e` says its update run rewrote `Commands/NewLevel.txt` (two events swap places), reverted and
  reported there; that is not one of these items.
- Duplicates seen, not merged (as in `NOTES-WIN-SUITE.md`): `FakeAgentPrompt` in `Tests/WadTool.Tests/TestDoubles.cs`
  and `Tests/SoundTool.Tests/TestDoubles.cs`, and `Tests/Shared/RecordingAgentPrompt.cs`.
