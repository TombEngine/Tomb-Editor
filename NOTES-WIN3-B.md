# NOTES: WIN3-B, run 2 report fixes: NewLevel event order, Tomb Editor command and parity tests

Items 6, 8, 12 to 17 and 22 of the second Windows run's report (`docs/windows-report-2.md` on
`claude/windows-checks`, at `81ad7de4e`; it is not in the base). Base: `56a3d0312`. No agent command was added or
changed, so the agent references were not regenerated, and no golden changed.

The run was made on `e696be283`; the base holds about a hundred commits after it (slices I and J1 of the editor
among them), so each cause was checked again in the code of the base.

## Per item

6. **`CommandEffectsTests.NewLevel`: `SelectedTexturesChangedEvent` after `UndoStackChangedEvent`.** Cause: at
   `e696be283` the level setter of `Editor` cleared the old undo history (`UndoManager?.ClearAll()`, which raised the
   undo event) before it opened the new level session, whose picks raised the texture event. Slice I (`19f9aee3e`,
   "Move the undo history into the level session", after the run) moved the history into the session: the old
   history ends silently with its session, and `Editor.TakeSession` raises the events of the picks that changed and
   then the one of the empty history of the new session. So the base already raises the golden order (texture, undo,
   level, selected room, ...); the product needs no change and the golden was not touched. Pinned now:
   `EditorForwardingTests.ANewLevelSetOnTheEditorIsOpenedThroughTheOpener_...` selected a texture first (as the
   fixture of the golden does) and compares every event of a new level, the undo event included, with the golden's
   order; it filtered the undo event out before.
8. **DarkUI `DialogCenteringTests.ASavedPositionSetWhenTheViewLoads_IsLeftWhereItIs` at 125 percent.** Cause: the
   test process is DPI-unaware (WIN-SUITE), so WPF gives the window 96 dpi and places it at 40,60 in pixels at 96
   dpi, which the system scales to 50,75 on the desktop; the test read the rectangle in desktop pixels
   (`WindowPlacementKit.GetRect`) and compared it with 40 times the scale of WPF (1). Fix: the new
   `WindowPlacementKit.GetRectInOwnPixels` reads the rectangle in the awareness of the window itself (the pixels it is
   placed in), and the test compares that with `Left`/`Top` times the scale of WPF. Exact at any display scale, in an
   unaware and in an aware process. The thread awareness scope of the kit became `ThreadAwareness` (with
   `Physical()`), so the same scope serves both.
12. **`TombEditorAgentRulesTests`: `geometry.join-halves` has no run.** `geometry.detach-halves` has its run from the
   cores table of `SectorGroupTests`, but a join cannot be a row there: the fixture has no detached halves, so a join
   of it is refused, and that table pins that every row changes the level. `Runs()` now has a run for the join whose
   arguments detach the floor halves of the area `(2,2)-(5,4)` of the hall first, in the level data alone
   (`DiagonalHalves.Detach`), which leaves the selection of the user as it was. The three tests use it.
13. **`SurfaceParityTests`: the four Detach/Join halves items.** The commands act on the selected area: their legacy
   bodies go through `SectorSelectionArguments`, which asks for a room and a sector selection, and the product puts
   them in `s_sectorCommands` of `LegacyCommandStates`, enabled while sectors are selected, as every other command of
   that kind. The rule is right; the oracle of the old menu (`LegacyMenuStateOracle`) predates the commands and gave
   them no rule, so they stayed enabled there. The oracle now names them apart from its frozen lists
   (`NewSectorCommands`), with the rule of the sector commands, and its remarks say how an item that the old program
   did not have is compared. The frozen rules are unchanged and `s_acceptedDifferences` stays empty.
14. **`SectorGroupTests`, a step height of zero.** Cause: settings part 2 (P35-H2, `ec4d54d95`) gave
   `editor.stepHeight` the range 1 to 1024 and removed the two tests on purpose, as a step height of zero can no
   longer be set (`NOTES-P35-H2.md`). The merge of P35-H2 with the geometry commands move (`e1f76f564`) brought them
   back with `Settings.SetAsync(StepHeight, 0)`, whose result nobody read: the write is refused (`Invalid`), the step
   height stays 256 and the commands change the level. The two tests
   (`ARaiseCommandWithAStepHeightOfZeroDoesNothing_NoStepAndNoToast` and
   `TheCommandsThatTakeTheStepHeightOfTheEditorDoNothingForAStepHeightOfZero_NoStepNoToastAndNoException`) are
   removed again, as P35-H2 intended, and their names leave the Linux baseline. A first version of this fix rewrote
   them to check that the write is refused and the commands run as without it; review found that this only pinned the
   minimum of the setting's range and restated the code, in twelve Windows-only editor runs, so it was dropped. The
   product's zero guards in `GeometryLegacyCommands` stay as they are.
15. **Tests that read private fields that moved.**
   `LegacyCommandContributorTests.DisposingTheContainerDoesNotDisposeTheEditor` read the autosave timer of `Editor`
   (it moved to `LevelAutoSave`). `Editor.Dispose` now ends the watcher of the level files and unregisters the editor
   from the messenger, so the trace of a dispose is public: a change of a pick (`SelectedTexture`) raises its event on
   a live editor and nothing on a disposed one. The test checks both. `SurfaceTriggerTests.AClickOnAnItemWhoseRule...`
   cleared the private `_bookmarkedObject`; the bookmark is in the pick service of the level session now, so the test
   unregisters the editor from `BookmarkChangedMessage` on the messenger of the container and drops the bookmark
   through `IPickService.SetBookmark(null)`: the rule changes and no notice comes, as before. No reflection.
16. **`TexturingCommandTests.Replace...`: a step for a replace that changes nothing.** Cause: the replace was not a
   no-op. The water set of the fixture has a frame of tile 0, `animatedSets` is true by default, and the frames of the
   animated sets belong to the level, not to a room (as Remap texture does), so the replace in the island moved that
   frame in one undo step while it changed no face. The product makes no step when nothing changes (no face and no
   frame). The test's first replace now leaves the animated sets out (`"animatedSets": false`) and checks that no
   frame changed; the replace of the hall checks that the frame of tile 0 moves with the faces (`FramesChanged` 1) in
   the one undo step.
17. **`ObjectsCommandTests`: the answer of the edit is not equal to the read-back.** Cause: `ObjectDetailsResult`
   (`TriggeredBy`) and `ItemDetails` (`LuaProperties`) are records with list members, which the generated equality
   compares by reference; each read makes new lists. Both records now compare every member and their lists item by
   item (`Equals` and `GetHashCode` of their own). The test keeps its check. `ObjectDetailsResultTests` (Linux) pins
   it: an object read twice is equal, and a different Lua property or trigger makes it differ.
22. **A dialog kept on a monitor of a lower scale than its owner's opens too high.** Cause, in
   `WindowConfiguration.RestorePlacement` (TombLib.WPF): the window is made beside its owner, with its size at the
   owner's scale, and fitted from the remembered position with that size (`FitToScreens`); on the monitor of the
   lower scale the system resizes it for that scale only after the move, so the fit pushed it up by the height it no
   longer has (1032 - 875 = 157 instead of 190). Fix: when the move changed the scale of the window, it is fitted
   again from the remembered position with its size on the monitor it opens on. The other way round (a higher scale)
   the second fit keeps a window that grew in the work area. The step "fit, and fit again when the scale changed" is
   `RememberedWindowPosition.Place` (TombLib.WPF, no WPF types), which takes the bounds reader, the scale reader and
   the fit as functions; `WindowConfiguration.RestorePlacement` calls it with the window's. The toolkit's fit has no
   scale per monitor (`ScreenDescriptor`), and the second fit needs nothing more than its existing API. Linux test:
   `RememberedWindowPositionTests.ADialogKeptOnAMonitorOfALowerScaleThanItsOwner_...` runs `Place` against a modelled
   window system that resizes the window for the scale of the monitor a fit lands it on, and reproduces the numbers
   of the report (offset 2100,90, owner moved down 40 and 100: 190 and 250; the single fit gives 157). With the
   second fit taken out of `Place` it fails with 157. What the test models (that Windows changes the window's scale
   during the move and keeps its top-left corner) is checked by the two-monitor hand check below.

## Tests run on Linux

- `TombLib.Tests`: `RememberedWindowPositionTests` (all pass, the new rows included) and `RepositoryHygieneTests`.
- `TombEditor.Tests`: `ObjectDetailsResultTests` (both tests) passes.
- Mutation checks after review: with `Sink` left out of `ObjectDetailsResult.Equals`, the guard test fails and names
  it; with the second fit taken out of `RememberedWindowPosition.Place`, the item 22 test fails with 157.
- `Tools/CloudSession/run-tests-linux.sh --new` on TombEditor.Tests, TombLib.Tests, DarkUI.WPF.Tests and
  TombLib.Workbench.Tests: no failure outside the baseline. The two removed step height tests leave
  `Tools/CloudSession/linux-test-baseline.txt`.

## Check on Windows

Every other test of this lane starts WPF and runs on Windows only:

- TombEditor.Tests: `CommandEffectsTests.TheCommandDoesWhatTheGoldenSays` (`NewLevel` row, golden unchanged, do not
  regenerate), `EditorForwardingTests` (the NewLevel order test), `TombEditorAgentRulesTests` (all, the three of
  item 12 especially), `SurfaceParityTests` (the menu and toolbar walks),
  `LegacyCommandContributorTests.DisposingTheContainerDoesNotDisposeTheEditor`,
  `SurfaceTriggerTests.AClickOnAnItemWhoseRuleChangedWithoutANoticeDoesNotRunTheCommand`,
  `TexturingCommandTests.ReplaceMovesTheFacesOfATileToAnother_...`,
  `ObjectsCommandTests.TheEditOfAnObjectIsReadBackByGet_...`.
- DarkUI.WPF.Tests: `DialogCenteringTests` at 125 percent and at 100 percent (the whole class);
  TombLib.Workbench.Tests `WorkbenchDialogCenteringTests` (it shares the changed `WindowPlacementKit`).
- By hand, item 22, with two monitors (primary at 100 percent, a second at 125 percent): Tomb Editor's main window
  on the 125 percent monitor; move Level settings to the 100 percent monitor and close it; move the main window down
  by 40 pixels and open Level settings: it opens 40 pixels lower than before, at the same offset from the main
  window, with its size of 100 percent; again after 100 pixels. The other way round (main window at 100 percent,
  Level settings kept at 125 percent near the bottom): it opens inside the work area. The window must not jump
  visibly when it opens; if it does, note it.

## Left out

- Items 1 to 5, 7, 9, 10 and 20 are lane WIN3-A; 11, 18 and 19 are covered elsewhere.
- The report itself (`docs/windows-report-2.md`) is not merged into this branch.

## Library candidates (IDEKit)

- `WindowFitPlanner` and `ScreenDescriptor` of `Nickelony.Toolkit.Windowing` know no display scale per monitor, so
  `FitToScreens` fits a window that changes monitor with the size it has before the move. The fix here uses the
  existing API twice and needs nothing new. A cleaner shape: an optional scale on `ScreenDescriptor` (the pixels per
  DIP of the monitor, filled by `WindowsInterop.GetScreens`) and the scale of the window in `WindowFitRequest`, so the
  planner sizes and places the window for the monitor it lands on in one pass (and `FitToScreens` fills both).
  `RememberedWindowPosition.Place` would then drop its second fit. General purpose: any app that restores
  windows on monitors of mixed scales meets it.
