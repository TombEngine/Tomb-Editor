# GF-04 to GF-06: the Objects entries, and the Lighting, File and Edit families out of Command.cs

Branch `agents/GF-04-06`, cut from `e696be283`. Items of `docs/god-files.md` section 5: the follow-up of GF-03 (the
Objects entries through `LegacyCommandTable`), GF-04 (Lighting), GF-05 (File) and GF-06 (Edit, with a new Clipboard
group). A pure move of behaviour: no command id, title, type, key, menu entry, table order or core changed, and no agent
command was added. All four parts are done.

## What was built

Commits, in order:

1. **Share the check of a group's legacy claims among the group tests.** `Tests/TombEditor.Tests/Composition/LegacyClaim.cs`
   (`LegacyClaim.Verify<TGroup>(rig, ids)`): the group claims exactly the ids, each is declared once, Interactive, with
   the friendly name as the title and the type as the category, no availability, and the legacy contributor leaves it
   out. The Objects, LevelSetup and Texturing tests had three copies of that loop; they use it now, and so does every
   claim test below.
2. **Objects entries (GF-03 follow-up).** `ObjectLegacyCommands.AddTo(table, editObjectTransform)` declares the 56
   entries of the type Objects in the order of Command.cs (checked by a script against the base: same names, titles and
   order). A body that called `ObjectLegacyCommands` is that method (a method group where it took only `args`); a body
   that is one call of `EditorActions` stays that call; the four wad entries are in the block and stay claimed by
   LevelSetup. `EditObjectTransform` opens `Features/Dialogs/Transform`, which `Commands/` must not reference, so its body
   is a private method of `CommandHandler` passed to `AddTo` (as `RoomLegacyCommands.AddTo` takes the ambient light and
   room properties bodies). The static constructor makes one `LegacyCommandTable` for all the families.
3. **Lighting (GF-04).** `Commands/Lights/LightLegacyCommands.AddTo`: `AddPointLight`, `AddShadow`, `AddSunLight`,
   `AddSpotLight`, `AddEffectLight`, `AddFogBulb`, each its one call of `EditorActions.PlaceLight`. The Lights group
   claims `CommandGroupClaim.OfTypes(CommandType.Lighting).Including("EditAmbientLight")`.
4. **File (GF-05).** `Commands/LevelFiles/LevelFileLegacyCommands.AddTo`: `NewLevel` (a method of the block: the
   question about unsaved changes, then `LevelFileServices.CreateLevel`), `OpenLevel`, `SaveLevel`, `SaveLevelAs`,
   `ImportPrj`, `ConvertLevelToTombEngine`, `BuildLevel`, `BuildAndPlay`, `BuildAndPlayPreview` (their one call of
   `EditorActions`). LevelFiles claims the type File but the three builds; LevelBuild claims the builds, written once in
   `LevelBuildCommandContributor.LegacyCommandIds` (the LevelSetup pattern), so the include and the exclude cannot drift.
5. **Edit (GF-06).** `Commands/Objects/EditLegacyCommands.AddTo(table, search)` declares the 14 entries in the order of
   Command.cs; the block sits with the Objects group, which claims most of the family (section 4: "the folder of the
   group that owns most of it"), and each body of more than one call lives with the group that claims it:
   - `Cut`, `Copy`, `Paste`: `Commands/CopyPaste/ClipboardLegacyCommands`, claimed by the new Clipboard group
     (`ClipboardCommandContributor`, contributor id `clipboard`, no cores, registered in `AddTombEditorCommandGroups`).
     Cut still runs Copy through `CommandHandler.GetCommand("Copy")`, so the log line of Copy is written as before.
   - `Delete`, `SelectAll`, `DeleteMissingObjects`, `DeleteAllObjects`, `DeleteAllTriggers`, `DeleteAllLights`:
     methods of `ObjectLegacyCommands`; `SearchAndReplaceObjects`: its one call of `EditorActions`. The Objects group
     claims all seven.
   - `EditVolumeEventSets`, `EditGlobalEventSets`: their one call of `EditorActions`, claimed by Volumes.
   - `WidenHalfSelection`: `Commands/Navigation/NavigationLegacyCommands`; `Search` opens `Features/Dialogs/Search`, so
     its body is passed in from Command.cs. Navigation claims both.
6. **Share the reverse delete loop of the delete-all commands.** The four delete-all bodies copied one loop; they call
   `ObjectLegacyCommands.DeleteWithoutUpdate` over a snapshot now (same order of deletes; the removal from the local
   list did nothing else).
7. **Remove the usings that Command.cs no longer needs**, and name `objects.replace` in the remarks of the Objects group.
8. Docs: `docs/god-files.md` (status line, section 1 on the claims and the legacy bodies, the Objects, Edit, Lighting,
   File and total rows of section 2, the rows of section 4), `docs/windows-checks.md` and this file.

Command.cs: 1286 to 930 lines, 290 to 205 `AddCommand` entries (`GodFileRatchetTests` lowered in each commit). The
legacy table now has 244 of its 346 entries claimed by twelve groups; Command.cs keeps the General, View, Windows,
Settings, Geometry, Sectors and Textures entries.

## Decisions to review

- **The Clipboard group's folder is `Commands/CopyPaste`, not `Commands/Clipboard`.** A namespace
  `TombEditor.Commands.Clipboard` is a member of `TombEditor.Commands`, so it hides the `Clipboard = System.Windows.Clipboard`
  alias in every namespace below `TombEditor.Commands` (`ObjectLegacyCommands` uses it twice), the CS0118 trap of
  AGENTS.md. The classes keep the group's name (`ClipboardCommandContributor`, `ClipboardLegacyCommands`); the
  contributor's remarks say why the folder differs.
- **`AmbientAccessRatchetTests`: the EditorAccessor ceiling of TombEditor rises from 83 to 84.** The new group's
  constructor names `EditorAccessor` once to hand it to `CommandGroupContributor`, as every one of the other groups
  does; there is no other way to make a group. No `Editor.Instance`, service locator or other accessor use was added.
  If the coordinator wants the ceiling kept, the alternative is to fold Cut, Copy and Paste into an existing group,
  which section 4 rejects.
- **Paste and nullable.** The moved files have `#nullable enable` (Command.cs had it off for its body). To keep them free
  of warnings, Paste reads `Clipboard.GetDataObject()?.GetData(...)` and `Holds(Type)` passes `type.FullName!` (a type that
  is not generic always has a full name). The only run that differs is a clipboard that gives no data object at all:
  Paste shows its "Clipboard contains no ... data" message where the old body threw a `NullReferenceException`.
- The body of `EditObjectTransform` lost a pair of braces that held no declaration; nothing else in a moved body changed
  but the `CommandHandler.` qualifier of `GetCommand("Copy")` in Cut and the shared delete loop (commit 6).

## Characterization

- Goldens not regenerated. The one expected change is the path-keyed last section of `CommandCatalog.txt`: the scan of
  `GetCommand("Name")` now finds `Commands/CopyPaste/ClipboardLegacyCommands.cs: Copy`. `CommandCatalogTests` needs WPF,
  so the line was **added by hand** on Linux; a Python copy of `CommandCatalog.ScanSources` (same regex, ordinal path
  order, `Command.cs` left out) over the tree gives exactly the committed section. Regenerating on Windows must give no
  diff.
- `Goldens/Commands`, `Goldens/Undo`, `DialogSkips.txt`: no change expected; the bodies run the same statements on the
  same `args.Editor` and `args.Window`.
- New cases of `CommandEffectsThroughTheHostTests`, which runs the cases of claimed ids that are not skipped: `AddPointLight`, `AddShadow`, `AddSunLight`, `AddSpotLight`, `AddEffectLight`, `AddFogBulb`, `NewLevel`
  and `WidenHalfSelection`. Their descriptors and bodies are the ones the legacy contributor used, so the host output
  should be the legacy output with the undo notice the normalizer expects. Every other newly claimed id is a skipped
  case (dialog, file dialog, clipboard, message box).

## Tests run on Linux

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors; no warning in a touched
  file.
- `dotnet test` `TombLib.Data.Tests`: 86 passed. `TombEditor.Core.Tests`: 287 passed, 49 skipped (Vulkan), 0 failed,
  `GodFileRatchetTests` and `AmbientAccessRatchetTests` included.
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests TombEditor.Tests`: no failure outside the baseline
  (TombLib.Tests 971 passed, 99 failed; TombEditor.Tests 225 passed, 1349 failed, all listed). `RepositoryHygieneTests`
  passed.
- `LegacyCommandFamilyTests` (new, four rows: Objects, Lighting, File, Edit) passes on Linux: Command.cs holds no entry of
  the four types, each entry is one line of its block, and a body is a method or the one call of `EditorActions`. It
  replaces `ObjectsCommandTests.TheEntryOfEveryObjectsCommandIsOneCall...`, which read Command.cs.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current;
  `docs/agents/tombeditor-commands.md` unchanged.
- `Tools/CloudSession/linux-test-baseline.txt`: the renamed and new claim tests, which build the host on the WPF UI
  thread, replace their old names (`LightsCommandTests`, `LevelFileCommandTests`, `LevelBuildCommandTests`,
  `ObjectsCommandTests`, `LevelDataCommandTests`) or are added (`ClipboardCommandTests`, `NavigationCommandTests`).

## What is not verified

- Everything that needs WindowsBase: the characterization drivers, the group claim tests, the undo tests and the editor.

## Check on Windows

- Run with no golden change and without `TE_UPDATE_GOLDENS`: `CommandCatalogTests` (the hand-added line above must
  match), `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` (the eight new host cases above),
  `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`.
- Run `Composition/ClipboardCommandTests`, `ObjectsCommandTests`, `LightsCommandTests`, `LevelFileCommandTests`,
  `LevelBuildCommandTests`, `NavigationCommandTests`, `LevelDataCommandTests`, `TexturingCommandTests`,
  `CommandGroupSeamTests`, `LegacyCommandContributorTests` and `TombEditorAgentRulesTests`.
- Keyboard layout dialog: the Objects, Lighting, File and Edit commands in the same order, with the same titles and keys.
- File menu (QWERTY defaults): New level (Ctrl+Shift+N, asks about unsaved changes), Open (Ctrl+O), Save (Ctrl+S), Save as
  (Ctrl+Shift+S), Import TRLE level, Convert level to TombEngine, Build level (Shift+F5), Build and play (F5); the
  toolbar's Compile, Compile and play and Compile and play in preview buttons.
- Edit menu: Cut (Ctrl+X), Copy (Ctrl+C), Paste (Ctrl+V) of an object, of sectors (a cut of sectors flattens them, one
  Ctrl+Z) and, in the 2D map, of rooms; Delete (Delete), Select all (Ctrl+A), Search (Ctrl+F; an open search window comes
  to the front), Search and replace objects (Ctrl+Shift+F), Widen half selection, Edit volume event sets, Edit global
  event sets, Delete missing objects, Delete objects / triggers / lights in selected rooms (each asks first); the
  toolbar's Copy and Paste buttons.
- The six Add light commands from the command palette (no default keys, no menu entry): each starts the placement of
  its light.
- Edit object transform: Ctrl+T and the object context menu's Transform (the window opens; Cancel changes nothing).

## Left out

- The `EditorActions` methods the bodies call stay where they are (GF-26 to GF-36 move them).
- `IClipboardQuery` and `ClipboardQuery` stay in `Commands/`; the clipboard service of GF-32 can bring them into
  `Commands/CopyPaste` with a move commit.
- The claim loops of `RoomGroupTests` and `SectorGroupTests` are near copies of `LegacyClaim.Verify` (they iterate
  `CommandObj` and add the `IsSupported` check); they were left as they are to stay off the files of concurrent lanes,
  and can switch to `LegacyClaim` in a later change.

## Library candidates (IDEKit)

None. The legacy table is Tomb Editor's own.
