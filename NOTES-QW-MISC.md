# QW-MISC: quick wins across tools (#968, #462, #755)

Three unrelated fixes, one commit each. The issue numbers are those of TombEngine/Tomb-Editor.

## #968: "Too many sound effects for sound info" names the sound, the count and the limit

- **Cause.** Both compilers (`TombLib/TombLib/LevelData/Compilers/Wad.cs` for the classic engines and
  `Compilers/TombEngine/Wad.cs`) threw `"Too many sound effects for sound info '<name>'."` when a sound info had more than
  `0x0F` samples. The message gave neither the count nor the limit, so the reporter could not tell that 16 is one too many.
- **Fix.** A new `TombLib.LevelData.Compilers.SoundInfoSampleLimit` (own file, no UI) holds the limit (`MaxSamples = 15`)
  and the check. Both compilers call `SoundInfoSampleLimit.Check(soundDetail)` at the same place as before. The message:
  `Sound info #42 'LARA_PICKUP' has 16 samples, but a sound info can have at most 15. Remove 1 of its samples in SoundTool or in its sound catalog.`
  The limit is unchanged. Engine fact checked in TombEngine source: `Sound/sound.cpp` reads `(sample.Flags >> 2) & 15`, the same
  four bits that the compilers write (`Samples.Count << 2`). The exception is now `InvalidOperationException` (it derives from
  `Exception`, and the build reports its message as before).
- TRX levels write their sound data elsewhere (`Trx.cs`) and return before this check, as before; that path is unchanged.
- **Test (runs on Linux).** `Tests/TombLib.Tests/LevelData/Compilers/SoundInfoSampleLimitTests.cs`: 15 samples pass, 16 are
  refused with a message that has the id, the name, the count and the limit.
- **Manual check on Windows.** Give a sound info 16 samples in SoundTool (or the catalog), select it in Level Settings and build
  a level for TR4 and for TombEngine: the build stops with the new message. With 15 samples the build succeeds.

## #462: SoundTool can change the ID of a sound info

- **Cause.** The ID box is read-only and nothing in the UI renumbered a sound. `MainViewModel.AssignId(from, to)` (undoable,
  with a duplicate check) was reachable only through the agent command `sound.assignId`.
- **Fix.** New Interactive command **`sound.changeId`** ("Change sound info ID", category Sound, needs a selection, key scope
  Editor, no default key) that runs `MainViewModel.ChangeId()`: it asks for the new number through the existing dialog service
  (`ISoundToolDialogs.Prompt`, prefilled with the current ID), then calls `AssignId`. An ID that is not a non-negative number is
  refused; an ID that another sound info has is refused with a message that names that sound info
  ("The ID 3 is already assigned to the sound info LARA_JUMP. Change the ID of that sound info or delete it first.").
  Nothing changes then and the selection stays. The renumbered sound keeps its properties, samples, list position and selection;
  the change is one undo step named after the command. UI: **Edit > Change ID...** and a new context menu on the list of sounds
  with **Change ID...**. The ID box stays read-only, as the coordinator preferred. All new strings are in
  `SoundTool/Localization/SoundTool.json` (`Main.ChangeId`, `Commands.SoundChangeId`, a new `ChangeId` section).
  Agents are unaffected: Interactive commands are outside the allow-list, and `sound.assignId` stays the agent route.
- **Tests.** `CatalogEditingTests` (run on Linux): renumbering keeps properties, samples and selection and is one undo step;
  a taken ID is refused with the name of the other sound; a bad ID and a cancel change nothing. The `CatalogEditingTests`
  context now loads the English texts itself, so messages read the same whatever test ran first. The command table of
  `SoundToolCommandTests` and the undo table of `SoundToolUndoTests` list `sound.changeId` (those two need WPF: Windows only).
- **Manual check on Windows.** Open a catalog in SoundTool, select a sound, use Edit > Change ID... and the right-click menu
  of the list: give it a free ID (the list shows the new ID, the sound stays selected, Ctrl+Z gives the old one back); give it
  the ID of another sound (a message names that sound, nothing changes); type text or a negative number (refused).
  Right-click a row that is not selected and check that the menu acts on that row (the DataGrid selects on right-click).

## #755: TombIDE opens the game log

- **Cause.** No UI opened the log; `IGameLogReader.ListAsync` (newest first) was used only by the agent command `game.readLog`.
  A maintainer suggested a keyboard shortcut rather than a sidebar button.
- **Fix.** New Game page command **`game.openLog`** ("Open Game Log", category Game, icon `Misc/file`), in
  `GameCommandIds.Fixed`, so it is in the Command Center and the Shortcuts dialog, where the user can bind a key. It has no
  default key (the owner may pick one in `ShellShortcuts.Defaults`). Like the other Game commands it runs from any page and
  brings the Project section into view. The Project section has a new **Game log** row (`GameLogViewModel`): the full path of
  the newest text log with **Open Log**, or, when the game has written no log, a muted line that says so
  ("The game has written no log yet. It writes one in the engine folder when it runs.").
  Open Log can always run while the project is open: it lists the logs again when it runs, so it opens the log of the last
  run even if the game wrote it after the page was read (also the very first log of a project, so a key pressed right after
  a crash in the Level Manager works), and when there is no log it opens nothing and says so in the status bar.
- **Which log.** The engine's `LogLayout` also lists crash dumps and lists (TRLE/TRNG: `Last_Crash_*.mem`,
  `db_patches_crash.bin`, `LastExtraction.lst`). A new pure rule, `TombIDE.Core.Launching.GameLogChoice.FindNewestText`,
  takes the first `.log` or `.txt` file of the reader's list (newest first), so a dump written with or after its
  `Last_Crash_N.txt` report is passed over. The agent command `game.readLog` is unchanged: it lists every file and reads the
  newest one by default, as before (it could use the same rule; not part of this item). The file opens through
  the shell starter the IDE uses: new `IProgramStarter.OpenFile(path)` (`ShellLauncher.Open`, the associated program). A failure
  shows an error that names the file; the reason goes to the log.
- `IGameLogReader` is now registered in `AddTombIdeCore` (`TombIdeServiceCollectionExtensions`) instead of `AddTombIdeAgent`,
  because `GameServices` (the Game page) needs it whether or not the agent is set up. That is the only change to an agent file.
- **Tests (Linux).** `Tests/TombIDE.Core.Tests/Launching/GameLogChoiceTests.cs`: a `.mem` dump and a `.bin` newer than
  their `.txt` report are passed over (extension case ignored); a folder with only dumps has no log to open.
- **Tests (Windows only).** `ProjectSectionTests.OpenLogOpensTheLogThatTheGameWroteLast_EvenWhenThePageHasNotReadItYet`
  (with no log the command can run, opens nothing and says so in the status bar; the first log written after the page read
  the logs is opened), `OpenLogOpensTheReportOfACrash_NotTheMemoryDumpWrittenWithIt` (TRNG: a newer `Last_Crash_1.mem`
  next to `Last_Crash_1.txt`) and `ALogThatCannotBeOpenedIsToldByItsPath_AndLogsDeletedSinceThePageReadThemAreNotOpened`.
  They use the Game page harness, which needs the native SkiaSharp library, so they fail on Linux like every other
  `ProjectSectionTests` test in `Tools/CloudSession/linux-test-baseline.txt`. They are not added to that list (it lists
  failures at the base commit).
- **Manual check on Windows.** Open a TombEngine project that has never run: the Game page's Project section shows the
  "no log yet" line; Open Log and the Command Center entry "Open Game Log" run and the status bar says there is no log. Bind
  a key to "Open Game Log" in the Shortcuts dialog, launch the game from the Level Manager, close it and press the key there:
  the Game page comes to front, the row shows the log path and the log opens in the default text editor. On a TRNG project
  after a crash, the `Last_Crash_N.txt` report opens, never the `.mem` dump. Also check a TRNG and a
  TR1X project (their logs are under the engine folder per their `LogLayout`).

## Tests run on Linux

- `TombLib.Tests` (whole project): no failure outside the baseline; the two new `SoundInfoSampleLimitTests` pass.
- `SoundTool.Tests` (whole project): no failure outside the baseline; all `CatalogEditingTests` pass except the baseline
  `UnpackRejectsSampleNamesThatEscapeTheDestinationFolder`.
- `TombIDE.Core.Tests`, `TombIDE.Tests`, `DarkUI.WPF.Tests` (whole projects): no failure outside the baseline except the two new
  Game page tests above (SkiaSharp native library missing). `SpacingRatchetTests` pass with the new XAML.

## To run on Windows

- `SoundTool.Tests` (especially `SoundToolCommandTests`, `SoundToolUndoTests.EveryCommandThatChangesTheCatalogUndoesAndRedoesThroughTheHost`,
  `LocalizationKeyTests`).
- `TombIDE.Core.Tests` (`ProjectSectionTests`, `GamePageTests`, the localization key tests) and `TombIDE.Tests` (`GamePageViewTests`).
- The manual checks above.

## Not done

- No default shortcut for `game.openLog`; the coordinator or owner picks one in `ShellShortcuts.Defaults`. Shift+F4, next
  to F4 Launch Game, is not free: Scripting Studio uses F4 and Shift+F4 for the next and previous search result.
- The SoundTool context menu holds only Change ID...; the other sound commands were not added to it.
