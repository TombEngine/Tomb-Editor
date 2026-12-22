# AG-GAPS-5: the agent gaps of WadTool and TombIDE

Branch `agents/AG-GAPS-5` from `f60d8aab8`, built and tested on Linux only. Four parts: `wad.validate` and the strict
names of the WadTool arguments, `files.read` of the Scripting Studio bridge and `levels.setStartupFile` of the
projects bridge.

## What was built

### WadTool 1: `wad.validate` (Query)

- `WadValidator.Validate(Wad2, ids)` in `TombLib/TombLib.Data/LevelData/Analysis/WadValidation` (namespace
  `TombLib.LevelData.Analysis.WadValidation`, `#nullable enable`) answers a list of `WadProblem` records: severity
  (error or warning), kind, object, message, and where (animation, state change row, command, bone, sprite, and the
  key frames or faces concerned). It sits in LevelData/Analysis and not under Wad/ because it reads the game version
  (`TRVersion` is LevelData); the layering test refused the first placement under Wad/.
- Each check repeats a rule that the code already has; none is invented:
  - Slots: a moveable or sprite sequence slot that `TrCatalog.GetAllMoveables` / `GetAllSpriteSequences` of the game
    version does not list (what the Select Slot window offers). Error. Statics are not checked: the catalogs list
    every static only for TR4 (and the shatter statics of TombEngine), so the check would flag good statics.
  - Animations, by `WadAnimationRules` (new, the conditions of the Animation Fixer, which now calls them; behaviour of
    the Fixer unchanged): end frame at or past the game frames of the key frames, next animation missing, next frame
    past the end frame of the next animation, and per state change row the high frame past the frames, the low
    frame after the high frame, the next animation missing and the next frame past its end. All errors; the messages
    say what the compilers do (`Compilers/Wad.cs` and `TombEngine/Wad.cs`: missing next animation goes to animation 0,
    a dispatch to a missing animation is dropped, the end frame is cut at the real frames). An animation without key
    frames is its own error and skips the frame range check.
  - Key frames that rotate another number of bones than the moveable has (one problem per animation with the key
    frame list); the rule of `WadAnimationEdits` and `WadAnimationImport`.
  - Classic games only: the frame size of a key frame in 16-bit words, measured with
    `WadKeyFrameRotation.ToTrAngle` as the classic writer does, against `byte.MaxValue` (`checked((byte)KeyFrameSize)`
    in `Compilers/Wad.cs`). Error.
  - Classic games only: animation commands past `FlipEffect` (the TombEngine command), which the classic compiler
    skips. Warning.
  - Meshes (each bone mesh and each static mesh), the conditions of `ConvertWadMesh` of both compilers: normals that
    the compiler recalculates (classic: lit by normals with none; TombEngine: `!HasNormals`), vertex colors that do
    not match the vertices so the classic compiler lights the mesh flat, shiny faces on a vertex-colored mesh that the
    classic games ignore (warnings), and faces whose texture spans more than a 256 pixel page after
    `ClampToBounds`, which the classic `TexInfoManager.AddTexture` leaves out (error, with the faces).
  - Sprites larger than the compiler packs: 256 for the classic games (`ClassicSpritePackingRules`), the
    `TexPageSize` limit of the catalog for TombEngine. Error.
- The command (`WadContentCommandContributor.ValidateWad`, arguments and answer in `WadValidationArguments.cs`):
  `area` (destination by default, or source), `ids` (only these objects; an id the wad lacks is refused),
  `offset`/`limit` (1 to 500, 100 by default). The answer has the area, the game version, the counts of objects,
  errors, warnings and problems of the whole check, the offset, what remains, the fingerprint of the whole problem
  list (`WadValidationAnswers.Fingerprint`, through `WadObjectEdits.Fingerprint`; every page of one list answers the
  same one, so a changed wad between two pages shows), and the page. Every argument and
  answer field has a description; the long description in `WadToolCommands.json` lists the checks and points to the
  commands that fix them. It is in `WadToolAgentRules` (Query, runs in Auto) and the instructions of the bridge
  mention it before saving.

### WadTool 2: strict names of enum-like string arguments

- `CommandNames` (WadTool/Commands) reads a name of a closed set: exactly one listed name, any case, trimmed.
  `WadAnimationDetails` (command type, sound and effect conditions), `WadAnswers` and the contributor use it and its
  `CamelName`; the private copies are gone.
- Finding: `WadAnimationDetails.ParseName` was already strict (a loop over the camel names), not `Enum.TryParse` as
  NOTES-AG-GAPS-3 said. The one real hole was `wad.new`: `Enum.TryParse` plus `IsDefined` took `"4"`, `"TR1,TR2"`
  (= TR3) and the engine variants (`TRNG`, `TR1X`, ...) while its refusal listed only the six native versions. It now
  takes only TR1, TR2, TR3, TR4, TR5 or TombEngine, as its description says. That is the behaviour change of this
  part. Area and object kind parsing were already strict.
- The typed enum arguments (sprite alignments and the others) bind through the toolkit and keep the comma hole; see
  the library candidate.

### TombIDE 3: `files.read` (Scripting Studio bridge, Query)

- Arguments: `path` (relative to the script folder or full inside it), `startLine` (from 0), `maxLines` (1 to 2000,
  400 by default); a page also ends before 100000 characters. Answer: path, the text of the page exactly as the file
  holds it (line terminators included, so old text for `editor.applyChange` can be copied), start line, line count,
  total lines, next line, `isCut` (one line longer than a page, cut), `isOpen`, `isUnsaved` (the text is unsaved
  typing of the open tab), the editor version, and the fingerprint of the whole text (`TextFingerprint`, the same as
  the writes answer).
- `AgentDocumentWriter.ReadAsync` reads an open document after its editors hand their typing over
  (`PublishPendingEditsAsync`, as the writes do) and otherwise the file on the disk, decoded as the studio opens it
  (`DocumentAccess.GetSnapshotAsync`: UTF-8, else Windows-1252 or 1250, as `AgentCommands.ReadTextAsync` reads a
  closed file), so the accented letters of a Windows-1252 script and its fingerprint match the document that a
  write opens; it opens no tab and moves no caret. Dot entries are refused (with a pointer to `api.read`), a missing file is refused, and a file longer than
  the 2 MB document limit of the writes is refused (checked from its size first).
- The pager is `TextPages.Read` in TombLib.Scripting/Editing (pure, Linux tests); it keeps the terminators and does
  not cut a surrogate pair.
- In `StudioAgentDefinition.CommandIds` (a query, so recommended) and its instructions.

### TombIDE 4: `levels.setStartupFile` (projects bridge, Action, off by default in Auto)

- Arguments: `level`, `file` (a name as `levels.list` lists it, any case, backups too, or a full path in the folder of
  the level; empty for the file written last), `project`. Answer: the level as `levels.list` describes it, the
  previous startup file, `changed`, and the fingerprint of the project file.
- The path of the Level details: `ILevelList.SetMainFileAsync` with the project of the session, then the Level
  Manager list reloads (`page.List.ReloadFromAsync`), as `LevelDetailsViewModel.ChooseFileAsync` does. The file is
  resolved by `LevelFiles.Find` (new, TombIDE.Core, Linux test), so a file outside the folder or not a .prj2 file is
  refused before any write; the service checks again. A change while the levels are built is refused
  (`RequireIdle`), and naming the file the level has already writes nothing.
- In `AgentCommandIds`, `ProjectAgentDefinition.CommandIds` and `OffByDefault` (like `levels.rename`), and in the
  instructions of the bridge.

## Verified how (Linux)

- Full solution build `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`: 0 errors, no warnings in the
  touched files (compared with the base build).
- `dotnet run --project Tools/AgentReference -p:Platform=x64` rewrote `wadtool-commands.md` and
  `tombide-projects-commands.md`; `-- --check` reports all four current.
- The `AgentCommands` golden of WadTool.Tests got the `wad.validate` block from a scratch program that composes the
  catalog with `WadToolAgentReference.Create()` and prints the schemas in the order of `WadToolAgentRules`; it
  reproduced every other line of the golden byte for byte.
- New Linux tests, passing: `WadValidatorTests` (12, TombLib.Tests, small wads built in code with `WadFixture`
  helpers: a clean wad, every check, classic against TombEngine, the id filter), `TextPagesTests` (5,
  TombLib.Scripting.Tests), `CommandNamesTests` (2, WadTool.Tests), `LevelListTests`
  `AFileOfALevelIsFoundByItsNameInAnyCaseOrItsFullPath_ButNotOutsideItsFolder` (TombIDE.Core.Tests, a temp folder).
- `Tools/CloudSession/run-tests-linux.sh --new` on TombLib.Tests, TombLib.Scripting.Tests, TombIDE.Core.Tests,
  WadTool.Tests and TombIDE.Tests: no new failures once the three lines below are in the baseline. The architecture
  tests of TombLib.Tests pass with the validator in LevelData/Analysis.

## Linux baseline additions

New tests that need WPF (`WindowsBase`) or kernel32, as the tests around them:

- `WadTool.Tests TheProblemsOfTheWadAreListedInPagesWithTheirPlace_AndTheWadIsNotChanged`
- `WadTool.Tests ANewWadTakesOneListedGameVersion_NotANumberAListOrAnEngineOfAGame`
- `TombIDE.Tests TheStartupFileOfALevelIsAPrj2FileOfItsFolder_OrNoneForTheFileWrittenLast`

TombIDE.ScriptingStudio.Tests is not run on Linux (every test needs WPF) and has no baseline lines; the three new
`files.read` tests in `AgentFileCommandsTests` are Windows checks (four with the Windows-1252 one of the review fixes).

## Not verified

- Nothing ran on Windows: the WadTool command tests, the `files.read` tests with a real editor and the
  `levels.setStartupFile` test with the shell fixtures.
- The counts in `WadToolValidateCommandTests` (4 warnings on `WadFixture.Create()`) were measured with the validator
  on Linux, not through the WadTool host.

## Review fixes

- `files.read` read a closed file with `File.ReadAllTextAsync` (UTF-8), a second reader next to the studio's: a
  Windows-1252 script came back with U+FFFD, its old text did not match in `editor.applyChange` and its fingerprint
  differed from the writes'. It now reads through `DocumentAccess.GetSnapshotAsync`. New Windows test
  `AClosedWindows1252FileIsReadAsTheStudioOpensIt_WithTheFingerprintOfAWrite` (the text, the fingerprint against a
  `files.write` of the same text, and old text copied from the page found by `editor.applyChange`).
- `wad.validate` answers `fingerprint`, as the other paged WadTool lists do (`animations.list`, `sprites.list`,
  `textures.list`). `WadToolValidateCommandTests` checks that the pages of one list share it and that a changed wad
  changes it. The golden and `wadtool-commands.md` were regenerated: the golden from a scratch program over
  `WadToolAgentReference.Create()` (identical to the committed file apart from the added field), the reference with
  `Tools/AgentReference` (`--check` clean).
- Nits: `TextPages.Read` no longer guards its non-nullable text; the `version` description of `files.read` says it
  is nothing whenever the text came from the disk (also for an open tab that had no text to hand over).
- Linux after the fixes: full solution build 0 errors; `run-tests-linux.sh --new` on WadTool.Tests and
  TombLib.Scripting.Tests shows no new failures, `TextPagesTests` (5) and `CommandNamesTests` pass.

## Check on Windows

Appended to docs/windows-checks.md ("Agent gaps of WadTool and TombIDE (AG-GAPS-5)"):

- Run WadTool.Tests `WadToolValidateCommandTests`, `CommandNamesTests`, `WadToolCommandTests`,
  `WadToolAgentBridgeTests` (golden written on Linux; report a difference before regenerating),
  `WadToolAnimationDetailTests`, `WadToolAgentEndToEndTests`.
- Run TombIDE.ScriptingStudio.Tests `AgentFileCommandsTests`, `AgentBridgeTests`, `StudioAgentEndToEndTests`.
- Run TombIDE.Tests `LevelCommandsTests` and `ProjectAgentBridgeTests`.
- By hand: the Animation Fixer still fixes what each check box names; `wad.validate` on a wad with a known broken
  animation; `files.read` on a script with unsaved typing (no tab opens, `isUnsaved` true); `levels.setStartupFile`
  on a level with two .prj2 files, and the Level details and `levels.build` follow.

## Left out

- Statics are not checked against slots (the catalogs cannot tell, see above). The skin mesh of a moveable is not
  checked, only the bone meshes.
- Mesh vertex and face counts are not checked: no per-mesh limit of the compilers was found to cite, and the limits
  of `Limits.xml` count a whole level, which `level.check` of Tomb Editor reports.
- The Scripting Studio bridge has no generated command reference, so `files.read` is described only in its
  descriptor and the studio instructions.

## Duplicates noticed

- `CommandNames.CamelName` (WadTool) and `EnumNames.Of` (TombEditor) do the same; they live in two programs with no
  shared command library below them.
- `ApiReference.Read` pages lines joined with LF; `TextPages.Read` keeps the terminators. The API reference could use
  `TextPages`, but its answer would change (CRLF stubs), so it was left.
- The 256 pixel page size is spelled in several compiler files; `WadValidator.ClassicTexturePageSize` cites them.

## Library candidates (IDEKit)

- (Restated from NOTES-AG-GAPS-3.) Refuse a comma list for an enum without `[Flags]` when `CommandJson` binds
  arguments: `JsonStringEnumConverter` reads `"left,right"` as the bitwise or of the two values, so a typed enum
  argument takes more than its schema lists. `CommandNames` fixes the string arguments of WadTool only; the typed ones
  need the binder fix.
- A line pager over `TextLineMap` in Nickelony.CodeKit.Text (start line, line and character limits, terminators
  kept) would let `TextPages` go; it is small and pure, so it stays in TombLib.Scripting until then.
