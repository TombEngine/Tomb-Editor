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

- `sprite.add` and `sprite.replace` take `horizontal` (left, center, right), `vertical` (top, center, bottom) and
  `scale` (0.1 to 100, the range of the editor's Scale box); left out, they are the editor's defaults (center,
  bottom, 5). The two alignments are typed with the enums of `WadSprite`, so the schema lists their values and the
  binder refuses another name or a number; a scale outside the range is refused.
- `sprite.align` (Action, Auto, one undo step "Align sprites"): Recalculate alignment of the sprite editor for the
  listed sprites; a run that changes nothing makes no step.
- `sprites.list` answers the left, top, right and bottom of each sprite in world units. The fingerprint of the
  sprites stays a fingerprint of the images and their order, which is what the indices name: an alignment does not
  make the indices stale. Its description and the doc comment say so.
- `SpriteAlignment` (WadTool/Operations) holds the alignment and its rules; the editor's Recalculate alignment and
  its image loading use it, and the commands go through `WadContentService`.
- The `AgentCommands` golden of WadTool.Tests was regenerated (LF); `AgentAnswers` did not change. After the
  review, the lines of the five sprite commands were written again by a scratch program that builds their
  descriptors with `CommandDescriptor.Create` and prints `ParameterSchema` and `ResultSchema`, as the golden test
  does; it reproduced the unchanged `sprite.remove` arguments byte for byte.

### TombIDE (commit "Give agents the splash settings, in-game pictures and icon sizes of TombIDE")

- `game.getSplash` (Query): the splash picture and the settings of `splash.xml` (bars, text color, accent, display
  time), the file status, and the accents that can be set. The flow of a bar and the accent are typed with the
  enums `SplashGradientFlow` and `SplashAccent`, in the arguments and the answers. A change that the Game page has not saved yet is answered
  as the page has it.
- `game.setSplashSettings` (Action, asks in Auto): `topBar` and `bottomBar` (flow, start and end color, start and
  end opacity), `textColor`, `accent`, `displaySeconds`, `restoreDefaults`. The values given change and the others
  stay. The page's rules: opacity 0 to 255, 1.0 to 5.0 seconds kept to one decimal, an accent of the page (none,
  acrylicBlur) or the one the file has (`SplashSettings.AllowedAccents`, which the Splash section of the page uses
  too); a value out of range is refused, not clamped. The bars need a picture (the
  page disables them without one). A `splash.xml` that cannot be read or is not a settings file is never written
  over. The page's pending save is flushed first, and the page is refreshed after the write. The rules live in
  `SplashSettingsChange` (TombIDE.Core/Game).
- `game.listImages` (Query): the slots of the engine (loading screen, logo, legal screen, menu image, intro image),
  each with its status, file, script name, size, allowed sizes, accepted types, whether blank or reset is offered,
  the screen-shape versions and the problems with their fixes.
- `game.setImage` (Action, asks in Auto): one of `file` (with `fixes`), `blank`, `reset` or `removeVersion` for a
  slot, through the page's `IImageSlotStore` (`UseAsync` with the session's script requests, `UseBlankAsync`,
  `ResetAsync`). With `shape` (such as `4:3`), `file` becomes the version of the picture for that shape of screen
  (`CheckVersionAsync`, `AddVersionAsync`), and `removeVersion` removes it (`RemoveVersionAsync`), as the menu of
  the shape chip does: a version is set only for a shape that the page offers (`versionShapes` of the slot) and
  removed for any shape that the picture has a version for. A picture that needs a fix is refused until the agent
  names fixes that the page offers for it (resize, fit, fill, roundAlpha, cropToShape, saveBothAsPng), and the
  refusal lists the problems and their fixes. A cropped version of a WEBP picture needs saveBothAsPng too, as on
  the page, since a changed picture is written as PNG and a version has the file name of the picture. Blank, reset
  or removeVersion on a slot that holds it already answers `changed: false`, as the page offers none of them then;
  that check uses the `CanUseBlank` and `CanReset` of the slot state, as the page's commands do. A slot whose script
  cannot name a picture (`canChoose` false) is refused for every change, as on the page, with one wording for a
  missing script and another for a script that has no place for the name. The `fixes` description tells the
  model how to fix the picture that a slot has already: give its `pictureFile` again with the fixes. The engine
  slots have no Remove on the page; blank is their way to show nothing.
- `game.changeIcon` with `addMissingSizes` alone completes the icon that the launcher has (the page's Add missing
  sizes, `ILauncherIconService.AddMissingSizesAsync`). It is refused when the launcher has no icon, the icon lacks
  nothing, or it lacks a size that is not smaller than its largest image (the 256 pixel image).
- `SplashPictureFix` became `PictureFix`, which also names roundAlpha, cropToShape and saveBothAsPng; `game.changeSplash` still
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
- After the review fixes: the full solution build has 0 errors, the agent references were regenerated and
  `--new` on TombIDE.Core.Tests, WadTool.Tests and TombIDE.Tests lists only the two new version tests (they need
  SkiaSharp and kernel32 like the other `GameImageCommandsTests`). With the Linux SkiaSharp library copied into the
  test output and the version resource of the fixtures skipped (neither kept), `GameImageCommandsTests`,
  `BrandingCommandsTests`, `ProjectAgentBridgeTests` and `ProjectAgentReferenceTests` (15) pass, and the
  `Splash` tests of TombIDE.Core.Tests pass except six that are in the baseline (launcher version, failed writes
  as root, line endings). The binding of the sprite alignments was checked with a scratch `CommandHost`: an
  unknown name, `"2"` and a vertical name for the horizontal are refused; `"center,right"` is refused by
  `SpriteAlignment.From`; `"left,right"` binds as right (see the library candidate below).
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
  - `TombIDE.Tests` `AVersionForAShapeOfScreenIsSetWithTheCropThatItNeeds_AndRemoved`
  - `TombIDE.Tests` `AVersionIsRefusedForAPictureThatTheGameShowsOnEveryScreen`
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

- Fixing a picture that is already in the project has no mode of its own: the agent gives the `pictureFile` of the
  slot again to `game.setImage` with the fixes, which is what the page's fix buttons on an existing picture do
  (`FixExistingAsync`), and the `fixes` description says so.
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
    (with fit and roundAlpha), uses the blank and resets. On a TR1X project an agent adds a 4:3 version of the
    legal screen from a 16:9 picture (cropToShape, saveBothAsPng), the shape menu of the page lists it, and the
    agent removes it again. With a TEN project whose Gameflow.lua is open with unsaved
    changes, a PNG to JPG change is refused until the script is saved. `game.changeIcon` with `addMissingSizes`
    alone completes an icon that lacks the 32 and 16 pixel images.

## Review fixes

- The sprite alignments and the splash flow and accent were free strings with a hand parser per tool. They are
  typed with their enums now (`WadSprite.HorizontalAlignment?`, `WadSprite.VerticalAlignment?`,
  `SplashGradientFlow?`, `SplashAccent?`), as `PictureFix` and the SoundTool loop mode are, so the schema lists the
  values and both hand parsers are gone. `SpriteAlignment.From` still refuses a value that has no name, and
  `SplashBarChange` and `SplashSettingsChange` already did, so a combination that a comma list makes is refused
  unless it happens to equal a defined value (see the library candidate). The refusal tests send the raw JSON;
  `RunJson` moved from `WadToolActionTests` to `WadToolCommandTests` so the sprite tests share it.
- Screen-shape versions of the in-game pictures are covered (see `game.setImage` above), with a TR1X test: the
  reviewer asked for a TEN fixture, but the Tomb Engine has no versions; only the TRX slots have them.
- `SplashSettings.AllowedAccents` holds the rule of the accents (the offered ones and the file's own), and both the
  Splash section of the page and `SplashSettingsChange` use it; the static `SplashSettingsChange.AllowedAccents`
  is gone.
- The sprite fingerprint keeps hashing the images only: it guards the indices, and an alignment does not move
  them. Its description says what it covers instead.
- `game.setImage` uses `CanUseBlank` and `CanReset`, refuses every change of a slot that the page does not let the
  user change, words the missing-script refusal on its own, and its `fixes` description tells how to fix the
  picture that a slot has.
- Not changed: `WadAnimationDetails.ParseName` (WadTool animation commands, an earlier lane) still parses names
  from free strings with `Enum.TryParse`, with the same comma hole. Typing those arguments with their enums is
  the same change as the one above, in another lane's code.

## Library candidates (IDEKit)

- Refuse a comma list for an enum without `[Flags]` when binding arguments. `CommandJson` binds enums with
  `JsonStringEnumConverter`, which, like `Enum.Parse`, reads `"left,right"` as the bitwise or of the two values
  for any enum. For `WadSprite.HorizontalAlignment` (left 0, center 1, right 2) that is right, so an agent that
  sends two names gets one of them silently; for other values it makes a value with no name. The schema lists
  single names only, so the binder accepts more than the schema says, which `CommandJson` promises not to do. The
  fix is general: an enum converter (or a check after binding) that takes one name, in any case, for an enum
  without `[Flags]`, and keeps the comma form for flags enums. The suite needs no code to switch:
  `SpriteAlignment.From`, `SplashBarChange` and `SplashSettingsChange` keep their checks for values without a name,
  and every enum argument of the suite (`PictureFix`, the SoundTool loop mode and the others) gets the fix at
  once.
