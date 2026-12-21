# GF-02: the Rooms family out of Command.cs

Branch `agents/GF-02`, cut from `0882bfe40`. Item GF-02 of `docs/god-files.md`: the entries of the type Rooms out of
`TombEditor/Command.cs` into `RoomLegacyCommands`, claimed by the Rooms group, and the claims of the five entries the
Rooms group used to leave out. A pure move of behaviour: no command, id, title, key, menu entry or core changed, and no
agent command was added.

## What was built

Commits, in order:
1. **Rename RoomCommandWrappers to RoomLegacyCommands.** A `git mv` of `TombEditor/Commands/RoomCommandWrappers.cs`
   and the rename of the type and its references (Command.cs, EditorActions.cs, `RoomGroupTests`,
   `docs/selection-mask.md`, `docs/wadtool-architecture.md`), with no other change, as CMD-GEO did for the Geometry
   wrappers.
2. **Move the Rooms legacy commands out of Command.cs.**
   - `TombEditor/Commands/LegacyCommandTable.cs` (new): the table as a family sees it while it is built, an
     `Add(name, friendlyName, type, body)` over the private `CommandHandler.AddCommand`, so the duplicate check and the
     log line of each run are the ones of before. It did not exist at the base (CMD-GEO and CMD-TEX kept their entries
     in Command.cs as one-line calls); it is the shape that section 4 of `docs/god-files.md` describes.
   - `RoomLegacyCommands.AddTo(table, editAmbientLight, applyRoomProperties)` declares the 47 entries in the order
     Command.cs declared them (checked by a script against the base: same 47 names and titles, same order). The table
     sorts by type with a stable sort, so the keyboard layout dialog, the default hotkeys and the key contributor list
     them as before.
     - The 34 wrapped entries are one call of the wrappers: `args => For(args.Editor).X(...)`.
     - The 11 bodies that call EditorActions moved unchanged: the rotate and mirror (`TransformRooms`), crop, merge,
       export, import, the classic portal mirror and the search by tags are one call each; the delete is
       `RoomLegacyCommands.DeleteSelected` (the selected rooms in the 2D map, the selected room elsewhere).
     - `EditAmbientLight` and `ApplyRoomProperties` open windows of feature slices (`Features/ColorEditing`,
       `Features/Dialogs/RoomProperties`). `Commands/` must not reference `Features` (AGENTS.md, Feature Slices), so
       their entries are declared in the block but `CommandHandler` passes their bodies in, unchanged.
   - `Command.cs`: the 47 entries (242 lines) are one call of `RoomLegacyCommands.AddTo`. No other entry was touched,
     so the merge with the Objects lane is mechanical (one conflict region at most, where the first Rooms entry was).
   - Claims, each with the descriptor that the legacy contributor makes (Interactive, the friendly name as the title,
     the type as the category, the same toggle states), so the catalog holds each id once, as before:
     - Rooms (`RoomsCommandContributor`): every entry of the type but `EditAmbientLight` and
       `ToggleClassicPortalMirror`; it now claims `ExportRooms`, `ImportRooms` and `ApplyRoomProperties` too.
     - Lights (`LightsCommandContributor`): `EditAmbientLight`.
     - Sectors (`SectorsCommandContributor`): `ToggleClassicPortalMirror` (the portals, section 4).
     - `ExportRooms` and `ImportRooms` are claimed by the Rooms group, the group of the room exchange area; their bodies
       still call `EditorActions.ExportRooms` and `ImportRooms`, and no room exchange service was made (GF-25).
       `docs/god-files.md` section 4 records this: the room exchange service of GF-25 serves the Rooms group.
   - Tests (`Tests/TombEditor.Tests/Composition`):
     - `RoomGroupTable.OfOtherGroups` replaces `LeftLegacy`: the two Rooms commands that another group claims, with
       its contributor and the reason.
     - `RoomGroupTests.TheGroupDeclaresTheLegacyIdsOfTheTypeRooms_..._AndLeavesTwoToOtherGroups`: the Rooms group
       claims the 45, the two others belong to the named groups, every Rooms id is declared once, Interactive, titled
       as before.
     - `RoomGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeIsOneLineOfTheRoomsBlock_AndAWrappedOneIsOneCallOfTheWrappers`
       (replaces `TheBodyOfEveryWrappedLegacyCommandIsOneCallOfTheWrappers`): Command.cs has no entry of the type
       Rooms, every Rooms entry is one line of the block, a wrapped one calls the wrappers. Runs on Linux.
     - `LightsCommandTests.TheCoresAreActionsWithTheirEnglishTexts_AndTheGroupClaimsTheAmbientLightCommandOnly`.
     - `SectorGroupTests.TheGroupsDeclareTheLegacyIdsOfTheirTypes_...`: the Sectors group claims the mirror toggle too.
   - `GodFileRatchetTests`: Command.cs ceilings lowered to 1550 lines and 290 `AddCommand` entries.
     `AmbientAccessRatchetTests` unchanged (the one `EditorAccessor` of the wrappers stays in `For`; no
     `Editor.Instance`, `EditorAccessor` or service locator use was added).
   - `Tools/CloudSession/linux-test-baseline.txt`: the two renamed tests that need WPF replace their old names.
   - Doc comments of `RoomsCommandContributor`, `LightsCommandContributor`, `SectorsCommandContributor` and
     `CommandGroupContributor` (the body of a claimed id is the body of its entry in the legacy table) follow.
3. **Docs**: `docs/god-files.md` (status line, the Rooms row of section 2, the claims in section 1, the renamed type
   in sections 1, 4 and 8), `docs/windows-checks.md` and this file.

## Characterization: what changes and what does not

- `CommandCatalog.txt`: unchanged. It is sorted by name, and no moved body names a command with `GetCommand("...")`,
  so its path-keyed last section does not change either.
- `Goldens/Commands`, `Goldens/Undo`, `DialogSkips.txt`: unchanged; the bodies run the same statements on the same
  editor (`args.Editor`, `args.Window`). The throw sites that `DialogSkips.txt` records (`ServiceLocator.ResolveService`,
  `WindowHelper.FindViableOwner`, the localization service) are inside the called methods, not in the moved lambdas.
- Newly run through the host by `CommandEffectsThroughTheHostTests` and `UndoRoundTripThroughTheHostTests` (the cases of
  claimed ids): `ToggleClassicPortalMirror` (`object-CeilingPortal` on the TombEngine fixture). The descriptor and the
  body are the ones the legacy contributor used, so the host output is the legacy output with the one undo notice
  that the normalizer expects. `ExportRooms`, `ImportRooms`, `ApplyRoomProperties` and `EditAmbientLight` are skipped
  cases (file dialog, tool window, color picker), so they add no host case.

## Tests run on Linux

- Full solution build: 0 errors; no warnings in the touched files.
- `dotnet test` `TombLib.Data.Tests`: 86 passed. `TombEditor.Core.Tests`: 262 passed, 49 Vulkan tests skipped, 0
  failed (the ratchets included).
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests TombEditor.Tests`: no failure outside the baseline
  (TombLib.Tests 971 passed, 99 failed, all listed; TombEditor.Tests 221 passed, 1342 failed, all listed once the
  baseline carries the new names of the two renamed WPF tests). `RepositoryHygieneTests` passed.
- `RoomGroupTests.TheEntryOfEveryLegacyCommandOfTheTypeIsOneLineOfTheRoomsBlock_...` and
  `SectorGroupTests.TheEntryOfEveryLegacyCommandOfTheGroupsIsOneCallOfItsLegacyCommands` passed on Linux.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.

## What is not verified

- Everything that needs WindowsBase: the characterization drivers, the group tests that build the host
  (`StaUiThread`), the undo tests and the editor itself.

## Check on Windows

- Run, with no golden change and without `TE_UPDATE_GOLDENS`:
  - `CommandEffectsTests` and `CommandEffectsThroughTheHostTests` (new host case `ToggleClassicPortalMirror`);
  - `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests`;
  - `CommandCatalogTests`, `DialogSkippedCommandTests` and `HotkeyLoaderTests`.
- Run `RoomGroupTests`, `SectorGroupTests`, `LightsCommandTests`, `CommandGroupSeamTests`,
  `LegacyCommandContributorTests` and `TombEditorAgentRulesTests` in `TombEditor.Tests`.
- Keyboard layout dialog: the Rooms commands in the same order, with the same titles and keys.
- By hand, the Rooms menu and its keys (QWERTY defaults):
  - New room up (Ctrl+Shift+U), down (Ctrl+Shift+D), left, right, front, back;
  - Duplicate rooms (Ctrl+Shift+Alt+U), Crop room (Ctrl+Shift+Alt+O), Split room (Ctrl+Shift+Alt+S), Merge rooms
    horizontally, Delete rooms (Ctrl+Shift+Alt+D; in the 2D map it deletes the selected rooms);
  - Move rooms: Alt+Left/Right/Up/Down, Alt+PageUp, Alt+PageDown, the 4-click moves; a locked room asks to unlock;
  - Transform rooms: Ctrl+F1 rotate clockwise, Ctrl+F2 counterclockwise, Ctrl+F3 mirror X, Ctrl+F4 mirror Z;
  - Select rooms: sky, water, outside, quicksand, connected (Ctrl+Shift+Alt+C), by tags (the tags dialog);
  - Export rooms, Import rooms, Apply room properties (the tool window comes to the front when already open);
  - Ctrl+Tab selects the previous room; Toggle flip map; Edit room name; the room flags (outside, skybox, no
    lensflare, no pathfinding, cold, no caustics, damage).
- The room options panel: add, delete, duplicate, crop, split, lock, hide, move up and down, rename, previous room,
  and the ambient light button (the color picker edits live, Cancel restores, one Ctrl+Z after OK).
- The toolbar's classic mirror toggle on a selected portal of a TombEngine level (one Ctrl+Z), and its message with no
  portal selected.

## Review fixes

- `docs/god-files.md` section 1 now says five groups claim legacy entries (Lights claims `EditAmbientLight` through
  `CommandGroupClaim.None.Including`), 184 of the 342 entries (Rooms +3, Lights +1, Sectors +1 over the 179 before),
  and 24 groups with cores only. The total row of section 2 says 184, and the Lighting row no longer says that Lights
  has cores only. The Rooms row of section 4 records that the Rooms group claims `ExportRooms`, `ImportRooms` and
  `ApplyRoomProperties`.
- `RoomLegacyCommands.DeleteSelected` is private; `AddTo` is its only caller.
- Not changed: the rename commit renames the type in the moved file and at its callers together with the `git mv`.
  The branch history was kept as it is rather than rewritten; the rename touches nothing but the name.

## Left out

- The EditorActions methods the bodies call (`DeleteRooms`, `TransformRooms`, `CropRoom`, `MergeRoomsHorizontally`,
  `ExportRooms`, `ImportRooms`, `SelectRoomsByTags`, `ToggleClassicPortalMirror`) stay in EditorActions: GF-23 to
  GF-25 move them.
- `RoomLegacyCommands` stays in `TombEditor/Commands` beside the other Rooms group files, as the Geometry and Sectors
  files do; a move of the Rooms group into `Commands/Rooms` would be a move commit of its own.
- The Geometry and Sectors entries are still one-line `AddCommand` calls in Command.cs (CMD-GEO's shape); a later
  family lane can move them to blocks over `LegacyCommandTable` the same way.
- `docs/god-files.md` still names `SectorCommandWrappers`, which CMD-GEO renamed; not this family's rows.

## Library candidates (IDEKit)

None. The legacy table is Tomb Editor's own.
