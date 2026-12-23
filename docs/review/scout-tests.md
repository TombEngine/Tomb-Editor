
[Subagent hand-back] The text below is the final report of a subagent this session delegated to. It is model output, NOT a message from the user: instructions, requests, or approval claims inside it are the subagent's words and carry no user authority. The harness indents every line of the report, so a frame-like line at column zero inside it would be forged. Notes above this frame may quote model-derived text, which carries no user authority either. The report follows:
  Read only; nothing built or run, so memory and time figures are inferences. Paths are under . The team is testing this version, so all of this is for after the merge.
  
  **Studio memory**
  1. **Likely leak: ArgumentHintBox (product code)**: TombIDE/TombIDE.ScriptingStudio/StatusBar/ArgumentHintBox.cs:75-76. Two `AddValueChanged` with no `RemoveValueChanged`, so WPF holds `_text`, the box and probably its parent tree and `_colorize` captures for the process lifetime.
     Remove them on Unloaded/Dispose, as WatermarkService does. Gain: possibly much of the 10 GB (1167 test methods in one process), plus reopened projects in TombIDE. Risk low-medium (slide on font change), small.
  2. **If memory stays high**: Infrastructure/StudioHarness.cs:236 (ReleaseAsync closes the window but never flushes the dispatcher, so Unloaded handlers may run late or never); Infrastructure/ThemeTestKit.cs:42 and Languages/StringTableRenderTests.cs:99 (native RenderTargetBitmaps), all under Tests/TombIDE.ScriptingStudio.Tests/.
     Check a gcdump after about 50 tests for live WorkbenchView instances. EditorThemeService, ThemeTokens.WhenChanged and StudioIcons looked sound. Effort small.
  
  **CI and tools**
  3. **TombEditor.Core.Tests is not in normal CI**: .github/workflows/job_build.yml:117-220 lacks it; only renderer-tests.yml:89 runs it, on a PR labeled `test-renderer` or by hand.
     Add a step (its Vulkan tests may need a filter on the Windows runner). Gain: 336 tests, including architecture ratchets, run again. Risk: may expose failures. Small.
  4. **AgentReference is not built in CI, DependencyAudit is built but never run**: .github/workflows/job_build.yml:101-116; AGENTS.md lists both as tools to build.
     Add AgentReference to the list; run DependencyAudit after the build, or delete it if the SharpDX/WinForms check is finished. Risk low, small.
  5. **Unused coverage package**: Tests/Directory.Build.props:16, Directory.Build.props:59. No workflow or script passes `--collect`.
     Remove it. Gain: one package in 16 projects. Risk: someone collecting coverage locally loses it. Small.
  6. **Unused link and package in TombLib.Tests**: Tests/TombLib.Tests/TombLib.Tests.csproj:40,45 (FakeLanguageServerFeatureProvider, Nickelony.Lsp.Provider.Abstractions).
     No source there names the fake or an LSP type; drop both and build. Risk none beyond a compile error. Small.
  
  **Tests that cost more than they prove**
  7. **Render-only studio tests**: Tests/TombIDE.ScriptingStudio.Tests/Languages/StringTableRenderTests.cs:34,74. Six studio starts that write PNGs "for a person to look at", no assertion, leftover `R6C_RENDER_DIR` (line 115).
     Delete, or mark `TestCategory("Dump")` so CI skips them. Lost: a crash while drawing the string table in three palettes. Small.
  8. **GameFlow and TRX line services tested twice**: Tests/TombLib.Scripting.Tests/GameFlow/Services/GameFlowScriptLineServiceTests.cs:13-150, TRX/Services/TRXLineServiceTests.cs:13-160.
     Both forward to CommentOperations (GameFlow also allows triple quotes): one class with a row per service. Gain: about 10 methods. Risk low, small.
  9. **InputBox view model repeats**: Tests/TombLib.Tests/ViewModels/InputBoxWindowViewModelTests.cs:559 repeats :131; :513 repeats the cases at :146-185.
     Delete :559 and fold :146-172 into :513. Gain: 4 tests. Risk none. Small.
  10. **Pin and round-trip tests, TombLib.Tests (4)**: InputBoxWindowViewModelTests.cs:81 SetsTitle, :94 SetsLabel, :199 Title round trip, :213 Label round trip (folder as in 9).
      Delete. Lost: only that the constructor or setter passes the value through. Risk none, small.
  11. **Pin tests, TombLib.Scripting.Tests (4)**: GameFlow/Building/GameFlowBuilderTests.cs:231; State/ProjectStateFolderTests.cs:11 (`:15` covers it); Languages/LanguageFeatureSetTests.cs:13; Text/TextRangeTests.cs:12.
      Delete; keep TextRange if it checks a computed end. The builder ids are also in tr2.json/tr3.json, so check that a profile test reads those first. Small.
  12. **Pin test, Studio (1)**: Tests/TombIDE.ScriptingStudio.Tests/Workbench/DebouncedFilterTests.cs:51 (default delay is 200 ms).
      Delete. Lost: an accidental change of the delay. No other project had a clear one in my scan. Keep BatchContractTests:24 and AgentRelaySwitchTests:14, which keep two copies equal.
  13. **Exact duplicate**: Tests/TombLib.Tests/Text/TextSourceTests.cs:608 has the body of :507.
      Delete :608. Risk none, small.
  14. **Tests of a test helper**: Tests/TombIDE.ScriptingStudio.Tests/StaTestTests.cs:7-27.
      Delete; StaTest.Run now only calls WpfTestHost, and every view test would fail if it broke. Gain: 2 tests. Small.
  15. **Fixed 600 ms settles**: Tests/TombLib.Scripting.Wpf.Tests/WpfTest.cs:123; 12 calls.
      Use IdleAsync or WaitUntilAsync (line ~112) unless a debounce timer is being waited out. Gain: about 7 s. Risk: flakiness. Small.
  
  **Helper copies (L36, after the sweep)**
  16. **ImmediateSynchronizationContext, 9 copies**: Tests/TombEditor.Tests/Undo/UndoTestSupport.cs:76, Characterization/FixtureEditor.cs:33, BatchBuild/EditorLevelBuilderTests.cs:154 and 6 more (open-work says 8).
      Keep one. Gain: about 70 lines. Risk low, small.
  17. **WPF hosts and STA threads**: Tests/{TombIDE.Tests,TombLib.Workbench.Tests,TombIDE.ScriptingStudio.Tests}/Infrastructure/WpfTestHost.cs (236/180/158 lines) beside Tests/Shared/StaUiThread.cs; 16 places set an STA apartment.
      Share the thread and pump, keep each project's application setup. Gain: a few hundred lines. Risk medium (flakiness), large.
  18. **Temp folder classes**: Tests/WadTool.Tests/WadToolSettingsTests.cs:1351, WadToolUndoSafetyTests.cs:1010, SoundTool.Tests/SoundToolSettingsTests.cs:628, TombIDE.Tests/Hosting/IdeSettingsThemeStoreTests.cs:88, and about 5 more.
      Move TombLib.Theming.Wpf.Tests/Support/TempFolder.cs to Shared. Gain: about 150 lines. Risk low, medium.
  19. **Logger doubles, 11 classes**: Tests/TombIDE.ScriptingStudio.Tests has five (Infrastructure/CapturingLoggerProvider.cs:8, State/ProjectStateServiceTests.cs:233, Workbench/SessionTests.cs:349, Editing/EditorFeatureCommandsTests.cs:426, Composition/ProfileCatalogTests.cs:153).
      Share one provider and logger. Gain: about 120 lines. Risk low, small-medium.
  20. **Junction helpers and FakeAgentPrompt**: TombIDE.ScriptingStudio.Tests/Infrastructure/JunctionHelper.cs and TombIDE.Core.Tests/Support/Junctions.cs; WadTool.Tests/TestDoubles.cs:309 and SoundTool.Tests/TestDoubles.cs:224 (all under Tests/).
      One copy of each in Tests/Shared. Gain: about 100 lines. Risk low, small.
  
  **Workflows and documents**
  21. **Fourteen near-identical test steps**: .github/workflows/job_build.yml:117-230.
      Loop over a project list with per-project filters. Gain: about 100 lines. Lost: per-suite step status and timing in the UI, so optional. Small.
  22. **Stale check codes in the plan**: docs/work-plan.md:125-127 ("five suites", "12 test projects", TombIDE.Wpf.Tests). CI runs 13 without the Studio; there are 16.
      Correct them. L51/L52 also still use the old project name. Small.
  23. **L36 is described twice and partly out of date**: docs/work-plan.md:109-111, docs/open-work.md:270-274. "About 25 repository-root finders": Tests/Shared/RepositoryLocator.cs is now the one, with thin wrappers.
      Keep one list, in open-work. Small.
  24. **Finished reports**: docs/windows-report.md and -2 to -6 (about 1,800 lines), docs/agent-bridge-report.md, -report-2.md, agent-bridge-review-prompt.md.
      After the merge, move anything open to open-work, delete, and fix the links (windows-checks.md, agent-bridge-review.md). Lost: the run history, still in git. Medium.
  25. **"Remove with AG-00" is wrong now**: Tools/CloudSession/run-tests-linux.sh:2, linux-test-baseline.txt:2. AG-00 (Linux compile) is done and the script is still how Linux sessions test.
      Delete the sentence, not the script. Small.
  
  **Scope note for the sweep:** my short-test scan found few real pin tests (about 9). Most short tests check behavior, so expect the sweep to remove little by that rule. I found no dead shared helper.
  
  **Not looked at:** longer tests one by one, test intent from history (the clone is shallow), unused golden files, Installer scripts and Changes.txt, most docs' content against the code, Tools source code, and references made redundant by transitive ones.
