# GF-03: the Objects commands out of Command.cs

Branch `agents/GF-03`, cut from `0882bfe40`. Item: GF-03 of `docs/god-files.md` (section 5), the Objects family of
`TombEditor/Command.cs`; the four wad entries claimed by the LevelSetup group (section 4). A pure move of behaviour: no
agent core was added or changed, no command id, title, type, key or menu entry changed, and no `EditorActions` method
moved (that is GF-26 and GF-27).

## The rule for where a body goes

One rule for the whole family, the one of section 4 ("every body that is more than one call") and of AGENTS.md (Code
Organization: no method that only forwards): a body that is more than one call, or that is not a call of
`EditorActions`, is a method of `ObjectLegacyCommands`; a body that is one call of `EditorActions`, with no call in its
arguments, is that call in its entry (`args => EditorActions.RenameObject(args.Editor.SelectedObject, args.Window)`).
A method that only forwards to `EditorActions` would be a second name for the same call and would go again when
GF-26, GF-27 and GF-33 move those methods into the services. The rule puts the four wad entries and eight Objects
entries in the table as their `EditorActions` call, and nothing else.

## What was built

- **The bodies of the Objects family** (`CommandType.Objects`, 56 entries) moved out of Command.cs into
  `TombEditor/Commands/Objects/ObjectLegacyCommands.cs`, in the order of the table, verbatim (`args.Editor` and
  `args.Window` as before; the new methods take the `CommandArgs`, as `GeometryLegacyCommands` does):
  - the 11 bodies that call `EditorActions` in more than one call (dialogs, selection, clipboard): `AddTrigger`,
    `AddTriggerWithBookmark`, `Edit` (`EditObject`), `EditColor` (`EditObjectColor`), `SelectFloorBelow`
    (`SelectFloorBelowObject`), `MoveToCurrentRoom` (`MoveObjectToCurrentRoom`), `AddBoxVolumeInSelectedArea`,
    `MoveLara`, `AddGhostBlocksToSelection`, `MakeQuickItemGroup`, `CopyStatistics` (`GetObjectStatistics`);
  - two of the three inline bodies: `SelectBookmarked` (`SelectBookmarkedObject`) and
    `BeginImportedGeometryPlacement` (`AddImportedGeometry`);
  - the 30 entries that already called `ObjectLegacyCommands` (rotate, move, the placements, the script id, the Lua
    names) are unchanged in what they call.
- **Eight Objects bodies are one call of `EditorActions`** and stay that call in their entry, written on one line
  (the rule above): `RenameObject`, `StampObject`, `BookmarkObject`, `LocateItem` (`FindItem()`),
  `SplitSectorObjectOnSelection`, `SetStaticMeshesColorToRoomLight` (`SetStaticMeshesColorToRoomAmbientLight()`),
  `SetStaticMeshesColor` and `SelectAllObjectsInArea`.
- **Each entry is one line** in the table, `AddCommand(name, title, CommandType.Objects, args => ObjectLegacyCommands.X(...))`
  (the shape of the Geometry and Sectors entries, CMD-GEO) or `args => EditorActions.X(...)` for a body of one call.
  `ObjectsCommandTests.TheEntryOfEveryObjectsCommandIsOneCallOfItsLegacyCommands_OrTheOneCallOfEditorActionsThatIsItsWholeBody`
  checks it for every Objects entry, the four wad entries included: an `EditorActions` body must be a single call with
  no call in its arguments, every other body a call of `ObjectLegacyCommands`. It reads Command.cs and runs on Linux.
- **`EditObjectTransform` stays inline in Command.cs.** Its body opens `TransformWindowViewModel` of
  `Features/Dialogs/Transform`; AGENTS.md (Feature Slices) does not let the command folders take new references to a
  feature slice, and `TombEditor/Commands` does not reference it. CMD-TEX left `RemapTexture` and `SearchTextures` in
  Command.cs for the same reason, and CMD-GEO kept the room chooser of Add portal in `EditorActions`. It moves when
  the object prompts get an interface (section 4, layer 3: GF-27). The one-call test leaves it out by name.
- **The LevelSetup group claims `AddWad`, `RemoveWads`, `ReloadWads` and `ReloadSounds`**
  (`LevelSetupCommandContributor`: `CommandGroupClaim.None.Including(...)`), so the legacy contributor no longer
  declares them; the Objects group excludes them. The four ids are written once,
  `LevelSetupCommandContributor.LegacyCommandIds`: the LevelSetup claim includes that list, the Objects claim excludes
  it, and the tests read it, so the two claims cannot drift apart. They are declared as the legacy contributor
  declares a command (Interactive, the friendly name as the title, the type as the category, no availability). Their
  entries are their one call of `EditorActions` (`args => EditorActions.AddWad(args.Window)`), by the rule above. The
  wad and sound catalog logic stays in `EditorActions` until GF-33.
- **Usings.** Command.cs lost `System.Text`, `TombLib.Wad`, `TombLib.Wad.Catalog` and `TombLib.WPF.Input`, which only
  the moved bodies used.
- **Ratchet.** `GodFileRatchetTests`: Command.cs lines 1785 to 1521. The `AddCommand` count (337) is unchanged: the
  entries stay in Command.cs until `LegacyCommandTable` exists (GF-01, see "Left out"). `AmbientAccessRatchetTests` passes unchanged: no `Editor.Instance`,
  `EditorAccessor` or service locator use was added (the moved bodies reach `EditorActions` as before) and `Editor` was
  not touched.
- **Tests.**
  - `ObjectsCommandTests`: the claim test is now `..._AndLeavesTheAssetCommandsToTheLevelSetupGroup` (the four are
    not declared by the legacy contributor any more); the one-line test above is new.
  - `LevelDataCommandTests`: `TheCoresHaveTheirKindsAndEnglishTexts_AndOnlyTheLevelSetupGroupClaimsLegacyCommands`
    (the five other data groups claim nothing) and the new
    `TheLevelSetupGroupClaimsTheWadAndSoundCatalogCommands_AsInteractiveWrappersWithTheTitlesOfBefore`.
  - `Tools/CloudSession/linux-test-baseline.txt`: the two renamed tests and the new LevelSetup claim test replace the
    old names; like the tests they replace, they run on the WPF UI thread and need WindowsBase.
- **Docs.** `docs/god-files.md`: the status line, the paragraph of section 1 on the groups that claim legacy entries,
  and the Objects row of section 2. `docs/windows-checks.md`: "Objects commands out of Command.cs".

## Characterization

The goldens were not regenerated and must stay byte-identical. The bodies run the same statements on the same editor
(`args.Editor`, `args.Window`); only the place that holds them changed. No moved body calls `GetCommand("Name")`, so
the path-keyed last section of `CommandCatalog.txt` does not change either. The host driver
(`CommandEffectsThroughTheHostTests`) runs the cases of claimed ids: the four ids that LevelSetup now claims are all
skipped (`SkippedCommands`: file dialog, message box, files on disk), so it gains no case.

## What was checked (Linux)

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors; no warning in a touched
  file.
- `TombEditor.Core.Tests`: 262 passed, 49 skipped (Vulkan, no device), 0 failed, including `GodFileRatchetTests` and
  `AmbientAccessRatchetTests`.
- `TombLib.Data.Tests`: 86 passed.
- `TombLib.Tests` and `TombEditor.Tests` through `Tools/CloudSession/run-tests-linux.sh --new`: no failure outside the
  baseline. `ObjectsCommandTests.TheEntryOfEveryObjectsCommandIsOneCallOfItsLegacyCommands_OrTheOneCallOfEditorActionsThatIsItsWholeBody`,
  `SectorGroupTests.TheEntryOfEveryLegacyCommandOfTheGroupsIsOneCallOfItsLegacyCommands` and
  `RoomGroupTests.TheBodyOfEveryWrappedLegacyCommandIsOneCallOfTheWrappers` pass.
- After the review fixes (one rule for the bodies, the wad ids written once): the full solution build again, 0 errors;
  `TombEditor.Tests` and `TombEditor.Core.Tests` through `run-tests-linux.sh --new`: no failure outside the baseline;
  the three one-line tests above and `GodFileRatchetTests` pass.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current;
  `docs/agents/tombeditor-commands.md` unchanged.

## What is not verified

- Nothing that needs WPF or Windows ran: the characterization drivers, the group claim tests, the undo tests and the
  editor itself.

## Check on Windows

- Run with no golden change, and without `TE_UPDATE_GOLDENS`: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`,
  `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`. A golden difference is a bug to report, not a
  golden to regenerate.
- Run `Composition/ObjectsCommandTests`, `Composition/LevelDataCommandTests`, `Composition/CommandGroupSeamTests`,
  `Composition/LegacyCommandContributorTests` and `Composition/TombEditorAgentRulesTests`.
- Keyboard layout dialog: the Objects commands are listed in the same order, with the same titles and keys.
- By hand, the keys of the family (QWERTY defaults): T and Shift+T (add trigger; with the bookmarked object), N
  (rename), O (properties), Ctrl+T (transform), Shift+Left/Right/Up/Down (rotate), Ctrl+R and Ctrl+Shift+R (rotate 5
  and 45 degrees), Ctrl+Left/Right/Up/Down, Ctrl+PageUp and Ctrl+PageDown (move), Ctrl+B (stamp), Ctrl+M (move Lara),
  Alt+O (split a sector object), V (box volume in the selected area, TombEngine only; the version message otherwise),
  and the placements Alt+C, Alt+M, Alt+K, Alt+X, Alt+I, Alt+V and Shift+V.
- By hand, the menus:
  - Edit: Stamp object, Bookmark object, Select bookmarked object, Edit object properties.
  - Items: Add wad, Remove all wads (confirmation), Reload all wads, Reload all sound catalogs; Add item > each kind;
    Add trigger; Locate item; Move Lara here (also with a shaped selection); Select all objects in selected area;
    Select floor below current object (and its message with nothing selected); Split sector based object on selection;
    Set room static meshes color to room color; Set room static meshes color; Make quick itemgroup (TRNG; the version
    message otherwise); Copy object statistics into clipboard (paste it: the same text); Generate Lua names for
    unnamed objects.
  - The palette panel's object color, the sector options panel's ghost blocks, the item browser's Add and Locate, the
    imported geometry browser's Add, and the object context menu's Assign script id and Transform.

## Left out

- `EditObjectTransform`'s body, for the reason above.
- **The entries of the family stay in Command.cs.** Section 4 puts them in `ObjectLegacyCommands`, added through the
  `LegacyCommandTable` that GF-01 writes ("the first family lane writes the shape"). GF-01 has not landed, there is no
  `LegacyCommandTable` at the base, and CMD-GEO and CMD-TEX, which came before it, did not write one either; writing
  the shape here would take GF-01's scope. So the Objects entries are still owed: once `LegacyCommandTable` exists,
  they move into `ObjectLegacyCommands` (with GF-01, or as a follow-up of this item), and the one-line test then reads
  that file. GF-10's scope is unchanged (the types and the lookup only).
- The `EditorActions` methods that the bodies call stay where they are (GF-26, GF-27, GF-33).

## DRY notes

- No body was duplicated: every caller of a legacy id (the menu, the keys, the host, the view models through
  `GetCommand`) runs the one body in `ObjectLegacyCommands`.

## Library candidates (IDEKit)

None.
