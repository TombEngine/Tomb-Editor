# AG-GAPS-3: the last agent command gaps of SoundTool, WadTool and TombIDE

Branch `agents/AG-GAPS-3`, built and tested on Linux only. It closes the "Left out" list of NOTES-AG-GAPS-SUITE.md.

## What was built

### SoundTool (commit "Give agents the sample files of a SoundTool sound by full path")

- `sound.create` takes `sampleFiles`: full paths of .wav files that the new sound gets, in the same undo step as
  the sound.
- `sample.addFiles` (Action, Auto, one undo step): adds .wav files to a sound by full path, as Browse does. The
  rules are the menu's: the sound keeps the file name only, a name that the sound has already (in any case) is
  skipped, and a run that adds nothing makes no undo step. The answer names the added and skipped files, and the
  added files that the reference project does not find in its sample folders (null without a reference project), as
  the warning after Browse does.
- Browse and the commands share `MainViewModel.AddSamples` and `FindSamplesOutsideReference`; the files are checked
  with `AgentFilePaths.RequireExistingFile`.
- "Add sounds from files" is read as `sound.create` with `sampleFiles`: the menu's Add Sound only asks for an id,
  which `sound.create` already takes. The Interactive menu commands (`sound.add`, `sample.browse`) stay as they were.
- `SoundToolUndoTests` listed only part of the commands without undo; it now names the file commands of the previous
  lane too (`catalog.new`, `catalog.open`, `catalog.save`, `catalog.saveAs`, `reference.open`, `sfx.build`,
  `sfx.extract`), which it would otherwise fail on Windows.

### WadTool (commit "Give agents the alignment of WadTool sprites")

- `sprite.add` and `sprite.replace` take `horizontal` (Left, Center, Right), `vertical` (Top, Center, Bottom) and
  `scale` (0.1 to 100, the range of the editor's Scale box); left out, they are the editor's defaults (Center,
  Bottom, 5). A name the editor does not offer, a number for a name, and a scale outside the range are refused.
- `sprite.align` (Action, Auto, one undo step "Align sprites"): Recalculate alignment of the sprite editor for the
  listed sprites; a run that changes nothing makes no step.
- `sprites.list` answers the left, top, right and bottom of each sprite in world units.
- `SpriteAlignment` (WadTool/Operations) holds the alignment and its rules; the editor's Recalculate alignment and
  its image loading use it, and the commands go through `WadContentService`.
- The `AgentCommands` golden of WadTool.Tests was regenerated (LF); `AgentAnswers` did not change.

### TombIDE (commit "Give agents the splash settings, in-game pictures and icon sizes of TombIDE")

- `game.getSplash` (Query): the splash picture and the settings of `splash.xml` (bars, text color, accent, display
  time), the file status, and the accents that can be set. A change that the Game page has not saved yet is answered
  as the page has it.
- `game.setSplashSettings` (Action, asks in Auto): `topBar` and `bottomBar` (flow, start and end color, start and
  end opacity), `textColor`, `accent`, `displaySeconds`, `restoreDefaults`. The values given change and the others
  stay. The page's rules: opacity 0 to 255, 1.0 to 5.0 seconds kept to one decimal, an accent of the page (None,
  AcrylicBlur) or the one the file has; a value out of range is refused, not clamped. The bars need a picture (the
  page disables them without one). A `splash.xml` that cannot be read or is not a settings file is never written
  over. The page's pending save is flushed first, and the page is refreshed after the write. The rules live in
  `SplashSettingsChange` (TombIDE.Core/Game).
- `game.listImages` (Query): the slots of the engine (loading screen, logo, legal screen, menu image, intro image),
  each with its status, file, script name, size, allowed sizes, accepted types, whether blank or reset is offered,
  the screen-shape versions and the problems with their fixes.
- `game.setImage` (Action, asks in Auto): one of `file` (with `fixes`), `blank` or `reset` for a slot, through the
  page's `IImageSlotStore` (`UseAsync` with the session's script requests, `UseBlankAsync`, `ResetAsync`). A
  picture that needs a fix is refused until the agent names fixes that the page offers for it (resize, fit, fill,
  roundAlpha, saveBothAsPng), and the refusal lists the problems and their fixes. Blank or reset on a slot that
  holds it already answers `changed: false`, as the page offers neither then. The engine slots have no Remove on the
  page; blank is their way to show nothing.
- `game.changeIcon` with `addMissingSizes` alone completes the icon that the launcher has (the page's Add missing
  sizes, `ILauncherIconService.AddMissingSizesAsync`). It is refused when the launcher has no icon, the icon lacks
  nothing, or it lacks a size that is not smaller than its largest image (the 256 pixel image).
- `SplashPictureFix` became `PictureFix`, which also names roundAlpha and saveBothAsPng; `game.changeSplash` still
  takes one fix. The Game page helpers that the branding commands had (find the idle page, refresh it, check a
  picture with the named fixes, describe problems) moved to `GamePageAccess`, which `GameImageCommands` shares.
- The new ids are in `AgentCommandIds`, `ProjectAgentDefinition.CommandIds` and, for the two actions,
  `OffByDefault`; `GameImageCommands` is registered in `AgentServiceCollectionExtensions` and the reference.
- Unlike the page, an agent's change offers no Undo in the status bar, as for the other TombIDE agent commands.

## Checks run

- `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`: 0 errors, no warnings in the touched files.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: all four references current
  (soundtool, wadtool and tombide-projects were rewritten).
- Linux, `Tools/CloudSession/run-tests-linux.sh --new`: no new failures in SoundTool.Tests, WadTool.Tests,
  TombIDE.Core.Tests and TombIDE.Tests once the baseline lines below were added. `SplashSettingsChangeTests` (4)
  and the repository hygiene tests pass on Linux.
- The bodies of the Windows-only tests were run on Linux by hand, outside the repository:
  - SoundTool: the new file-command test and the undo cases of `sound.create` with files and `sample.addFiles`,
    through a scratch console host with an inline UI thread. They passed.
  - WadTool: the new sprite alignment test, the existing sprite test and the golden, through a scratch host. They
    passed.
  - TombIDE: `BrandingCommandsTests` and `GameImageCommandsTests` (and `ProjectAgentBridgeTests`), all 12 passed.
    This needed the Linux SkiaSharp native library and a fixture build that skips the version resource, which uses
    kernel32. Neither change was kept.

## Linux baseline additions

These fail on Linux for WPF, SkiaSharp or kernel32, not for this change:

- New tests:
  - `SoundTool.Tests SampleFilesAreAddedByPathAsBrowseAddsThem_AndTheAnswerNamesWhatTheReferenceProjectDoesNotFind`
  - `WadTool.Tests TheAlignmentOfASpriteIsGivenOnAddAndReplace_AndRecalculatedAsOneStep_AndAnAlignmentThatTheEditorDoesNotOfferIsRefused`
  - `TombIDE.Tests` `TheIconOfTheLauncherGetsTheSizesThatItLacks_AndAnIconThatLacksNothingIsRefused`
  - `TombIDE.Tests` `TheSplashSettingsAreChangedByTheRulesOfTheGamePage_AndThePageShowsThem`
  - `TombIDE.Tests` `AProjectWithoutALauncherHasNoSplashScreen`
  - `TombIDE.Tests` `TheSlotsOfTheEngineAreListedWithWhatTheyHoldAndTake`
  - `TombIDE.Tests` `APictureThatNeedsFixesIsRefusedUntilTheAgentNamesThem_AndIsWrittenAsThePageWritesIt`
  - `TombIDE.Tests` `UseBlankAndResetActAsOnThePage_AndAskNothingOfASlotThatHoldsThemAlready`
  - `TombIDE.Tests` `AnEngineWithoutSlotsHasNothingToSet`
- Tests from the previous lane that also fail on Linux and were missing from the baseline:
  - `SoundTool.Tests` `ACatalogIsSavedAndOpenedByPath_AndUnsavedChangesAreNeverDroppedUnlessSaid`
  - `SoundTool.Tests` `AReferenceProjectIsLoadedByPath_AndAnswersWhereTheSamplesAreFound`
  - `SoundTool.Tests` `MainSfxIsBuiltAndUnpackedByPath_AndAFileIsReplacedOnlyWhenSaid`
  - `TombIDE.Tests` `ALauncherIsRenamedToANameThatTheDialogTakes_AndTheGamePageShowsIt`
  - `TombIDE.Tests` `AnIconThatLacksASizeIsRefusedUnlessTheAgentAsksForTheSizes_AndResetBringsTheDefaultBack`
  - `TombIDE.Tests` `ASplashPictureOfTheWrongShapeNeedsAFixThatTheAgentNames_AndRemoveTakesThePictureAway`
  - `TombIDE.Tests` `ADeleteSendsTheFolderOfAnInternalLevelToTheRecycleBin_AndLeavesTheFilesOfAnExternalOne`
  - `TombIDE.Tests` `AMoveWritesTheNewOrder_AndAPositionOutsideOfTheListIsRefused`
  - `TombIDE.Tests` `ARenameTakesTheFolderAndTheScriptEntries_AsTheDialogSwitchesThemOn`

## Not verified

- Nothing ran on Windows: none of the WPF, the real launcher icon writing, the recycle bin or the scripts that the
  studio changes.
- On Linux, the store rewrote `splash.xml` once with only its line endings changed after the first edit of a
  fixture file. The test does not depend on it. On Windows, look at whether the first agent edit of a fixture
  `splash.xml` keeps its line endings.

## Left

- Screen-shape versions of a picture (the page's Add version and Remove version, `AddVersionAsync` and
  `RemoveVersionAsync`, with the CropToShape fix): small. That is one more mode of `game.setImage` with a `shape`
  argument, and a test with a TEN project.
- Fixing a picture that is already in the project (the page's fix buttons on an existing picture, such as
  RoundAlpha on the logo): small. The agent can give the file of the slot again to `game.setImage` with the fix.
- Undo for the TombIDE agent commands: medium, and the same for every TombIDE agent command. The command hosts
  have no undo source.

## Check on Windows

- Run the new and changed tests:
  - SoundTool: `SoundToolFileCommandTests`, `SoundToolUndoTests`, `SoundToolCommandTests`,
    `SoundToolAgentBridgeTests`.
  - WadTool: `WadToolSpriteCommandTests`, `WadToolCommandTests`, `WadToolAgentBridgeTests` and the `AgentCommands`
    golden. The golden was written on Linux; report a difference before you regenerate it.
  - TombIDE: `BrandingCommandsTests`, `GameImageCommandsTests`, `ProjectAgentBridgeTests`,
    `ProjectAgentReferenceTests`, and `SplashSettingsChangeTests` in TombIDE.Core.Tests.
- By hand:
  - SoundTool: Browse still adds samples, skips names the sound has, and warns about samples outside the
    reference project.
  - WadTool: the sprite editor's Recalculate alignment and its image loading still align as before.
  - TombIDE, with the Game page open: an agent changes the splash bars and text color, and the controls follow; a
    change made in the page just before an agent's change is kept. An agent sets the loading screen and the logo
    (with fit and roundAlpha), uses the blank and resets. With a TEN project whose Gameflow.lua is open with unsaved
    changes, a PNG to JPG change is refused until the script is saved. `game.changeIcon` with `addMissingSizes`
    alone completes an icon that lacks the 32 and 16 pixel images.

## Library candidates (IDEKit)

None. The new code uses the existing command and agent bridge APIs.
