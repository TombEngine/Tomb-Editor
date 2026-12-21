# P35-BC: room and object selection and the other picks out of Editor (slices B and C)

Item: docs/editor-state.md section 5 step 3 (slices B and C), following the section 5 checklist and the shape of P3-S1
(sector selection) and P35-G (notifications). Branch `agents/P35-BC`, cut from `e566aae4a`. No agent command was added
or changed, no command id or schema changed and no agent-facing text changed, so the agent references were not
regenerated.

## What was built

Commits, in order:

1. `Rename the sector selection service to the selection service` - `ISectorSelectionService` -> `ISelectionService`,
   `SectorSelectionService` -> `SelectionService`, `SectorSelectionServiceTests` -> `SelectionServiceTests` (git mv and
   the type names only).
2. `Move the room and object selection and the other picks into the level session`
   - `TombEditor.Core/Selection/` (namespace `TombEditor.Selection`): `ISelectionService` now holds the rooms, the
     object, the sectors, the highlight and the last kind in one immutable state record (`Rooms`, `Room`, `Object`,
     `Sectors`, `HighlightedSectors`, `LastKind`; `SelectRooms`, `SelectStartRoom`, `SelectObject`, `Forget`,
     `NoteObjectSelected`, `SelectSectors`, `ClearSectors`, `HighlightSectors`). New messages
     `RoomSelectionChangedMessage(Previous, Current)` and `ObjectSelectionChangedMessage(Previous, Current)`.
     - "Room change clears sectors" is inside the service and atomic (bus rule 4): another room list commits the
       rooms and `SectorSelection.None` together, then sends the room message, then the sector message.
     - "Removed object deselected" is inside the service: `Forget(removed)` deselects the object, or takes an item out
       of a selected group and deselects the group when it is empty (the old behaviour, including that a non-item
       member stays in the group). Its trigger is still the legacy removal event: Editor's internal handler calls
       `Forget` on both services (object change notices are slice J).
     - A spatial object makes `LastKind` `SpatialObject` also when it is selected again (parity with the old setter).
     - Validation without the level stays in the service: a room list is not empty, has no null and no room twice
       (all `ArgumentException` now; the old setter threw `ArgumentNullException` for the last two), an object is
       inside a room.
     - The service starts with the room that the level opens with (`Level.Settings.LastSelectedRoom` when that room
       exists, else the first room; an out-of-range index now falls back instead of throwing). It takes its
       `LevelSession` by constructor for that. Why: views read `SelectedRoom` while `LevelChangedEvent` is raised
       (`RoomOptionsViewModel.RefreshSelectedRoomLockState` dereferences it), so a new session must have a room from
       its first moment; seeding it in a handler would raise the room event before the level event (combo boxes of
       the room options panel still hold the old level's list then).
   - `TombEditor.Core/Picks/` (namespace `TombEditor.Picks`, slice C): `IPickService` / `PickService` (texture to apply,
     chosen items, bookmark, palette color last used; `SelectTexture`, `ChooseItems`, `SetBookmark`,
     `UsePaletteColor`, `Forget`), messages `SelectedTextureChangedMessage`, `ChosenItemsChangedMessage`,
     `BookmarkChangedMessage`, `PaletteColorChangedMessage`. One immutable state, one message per change, none for an
     equal value, nothing after its session ended.
   - `TombEditor.Core/Sessions/`: the scope of a session resolves its `LevelSession` (an internal `LevelSessionSlot`
     that the host fills right after it creates the scope); the root resolves none.
   - Registration: `AddLevelSessionServices` adds (TryAdd, scoped) the slot, `LevelSession`, `ISelectionService` and
     `IPickService`; nothing app-wide was added, so no constructor of `Editor` changed.
   - `TombEditor/Editor.Forwarding.cs`: forwarders `SelectedRooms`, `SelectedRoom`, `PreviousRoom`, `SelectedObject`,
     `SelectedTexture`, `ChosenItems`, `BookmarkedObject`, `LastUsedPaletteColor`, `LastUsedPaletteColorChange`,
     `SelectedRoomsContains` (they keep the unannotated nullability of the old members, so callers get no new
     warnings). Bridge (new -> legacy only): room message -> `SelectedRoomChangedEvent` or `SelectedRoomsChangedEvent`
     (as before), object message -> `SelectedObjectChangedEvent`, texture, chosen items and bookmark messages -> their
     legacy events. Level-dependent parts stay here: "the object is part of the level" check, the bookmark's "still in
     the level" check, the previous-room index and the write of `Level.Settings.LastSelectedRoom`.
   - `TombEditor/Editor.cs`: the fields `_selectedRooms`, `_selectedObject`, `_selectedTexture`, `_chosenItems`,
     `_bookmarkedObject` and the palette color are gone (`_previousRoom` moved to the bridge). The `Level` setter has no
     manual resets of these any more; when the editor takes the new session it raises the legacy events of the object,
     the chosen items, the texture and the bookmark that differ from the previous session's (before
     `LevelChangedEvent`, as the resets did), and the setter raises the room event right after `LevelChangedEvent`
     (where the room list repair used to raise it). `Action = null` and the undo clear still run before the session
     changes, so the subscribers of `ActionChangedEvent` still see the old level; the action event now comes before
     the object and chosen items events instead of between them (no subscriber of the action event reads the object
     or the chosen items: Panel3D, Panel2DGrid and the content browser only look at the action). The event order of the `NewLevel` characterization golden is unchanged by design. Internal reactions call
     the services: mode switch -> `ClearSectors`, room list repair -> `SelectStartRoom`, removal -> `Forget`;
     `SelectRoom` still clears the sectors before it changes the room, so its sector event still comes first.
   - Deleted: `Editor.LastUsedPaletteColorChangedEvent` (no subscriber anywhere, including Tests and Tools).
   - Tests (Linux): `Tests/TombEditor.Core.Tests/Selection/SelectionServiceTests.cs` (rewritten over the container with
     scope validation, 16 test methods), `Tests/TombEditor.Core.Tests/Picks/PickServiceTests.cs` (4),
     `Sessions/LevelSessionHostTests.cs` (+1: a session service takes its session).
   - Tests (Windows parity, `Tests/TombEditor.Tests/EditorForwardingTests.cs`, 7 new; added to
     `Tools/CloudSession/linux-test-baseline.txt` because `new Configuration()` needs user32
     (`KeyboardLayoutDetector` TypeInitializationException), like the existing methods of that class).
   - `docs/editor-state.md`: status, inventory rows B, C, D (`HighlightedSplit` listed with D), section 3 (the
     combined service, the start room, the picks, the order of the legacy events of a new level, the Panel3D and
     status bar findings), section 4 (Editor takes `INotificationService` too, the recipe for a test that pairs an
     editor with a container, sessions resolve `LevelSession`), section 5 step 3 and the risk.
3. `Let the key bindings start report without the notifications service` - `TombEditorKeys.Notify` uses
   `GetService<INotificationService>()?` so the catch of `StartAsync` cannot fault (review nit of P35-G).
4. `Write the notes and the Windows checks of the selection and picks move`.
5. `Resync the palette color with the palette panel on a new level` (review fixes): `PaletteView` sets the session's
   palette color from the grid's selected cell on `LevelChangedEvent`; the `Level` setter resets the action and the
   undo stack before the session changes again, as it did before this item. Both are WPF code and are checked by hand
   on Windows (see below); no Linux test can reach them.

## The risk "legacy room handlers see the sectors already cleared"

Checked every subscriber of `SelectedRoomChangedEvent`/`SelectedRoomsChangedEvent` that reads the sectors:
- `Controls/Panel3D/Panel3D.cs` (`EditorEventRaised`): on a room change it stores the room position, calls
  `_toolHandler?.Disengage()` (which resets the drag state and the highlight, and reads no sectors) and
  `Invalidate(false)`, which only schedules a frame that is drawn after both events. No change.
- `Features/StatusBar/StatusBarViewModel.cs`: `UpdateSelection` on the room event now shows "Area: None" at once
  instead of the old room's area until the sector event a moment later; the final text is the same.
- `Features/DockableViews/TriggerList/TriggerListViewModel.cs`: `RefreshList` on the room event now lists the triggers
  of no area at once; the sector event refreshes it again as before; same final state.
- `LegacyCommandStates` room rules do not read the sectors. No other room-event subscriber reads them.

## Behavior changes (intended)

- The palette color last used belongs to the level session: a new session starts with the default gray, and the
  palette panel then sets it to the color of the cell that its grid keeps selected
  (`PaletteView` on `LevelChangedEvent`, as `UpdatePalette` does), so a new light takes the color the panel shows.
  Before, the old level's color was kept even when the new level's palette has another color in that cell. With no
  cell selected (startup) the color stays gray, so the light is white. Review fix: without the resync the panel
  showed the old cell selected while new lights came out white.
- During `LevelChangedEvent` the selected room is the new level's start room (it used to be the old level's room).
- Room list validation throws `ArgumentException` for null and duplicate rooms (was `ArgumentNullException`).
- `SelectedRooms` reads as an empty list before the first level (was `null`); the room list repair checks `Count`.
- A start room index that is out of range falls back to the first room instead of throwing.
- An editor that was disposed has unregistered its bridge, so changes made on the services no longer reach its legacy
  subscribers (as for the sectors and the notifications already).

## Tests run on Linux

- Full solution build: 0 errors. A `--no-incremental` build has the same set of warnings as the base commit (diffed
  file by file); no new warning in any touched file.
- `TombEditor.Core.Tests`: 160 passed with Lavapipe (`VK_DRIVER_FILES=.../lvp_icd.json TOMBEDITOR_VK_VALIDATION=1`),
  0 failed; without Vulkan 111 passed, the rest skipped. All new Selection, Picks and Sessions tests pass.
- `TombEditor.Tests`: no failure outside the baseline except the 7 new `EditorForwardingTests` methods (user32), now in
  the baseline.
- `TombLib.Tests` (incl. `RepositoryHygieneTests`): no new failure.
- `TombLib.Data.Tests`: 78 passed.
- After the review fixes (commit 5): full solution build, 0 errors. The two changes are in WPF code (`PaletteView`,
  the `Level` setter), which no Linux test reaches; they are in the Windows checks below.

## Check on Windows

Tools on a bare Windows machine: Git for Windows; the .NET 10 SDK, x64 (`global.json`: 10.0.100 or a later 10.0
feature band); for the Vulkan tests a GPU driver with Vulkan 1.1 and the Vulkan SDK (LunarG) for the validation
layers (`TOMBEDITOR_VK_VALIDATION=1`). No Visual Studio is needed.

- Run `Tests/TombEditor.Tests` `EditorForwardingTests` (all, 7 new methods): they were written and compiled on Linux
  only, never run.
- Run the characterization goldens (`Characterization/*`, `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`,
  `UndoRoundTripTests`): the event order of every command must be unchanged, in particular `NewLevel` (texture event,
  undo, level, room [0], ...), `NewRoom*` (room event then sector event), `DeleteRooms.*`, `Delete.object-*` (object
  deselected before the removal event), `SelectPreviousRoom`, `BookmarkObject`, `LocateItem`. A difference is a bug of
  this change: report it, do not regenerate.
- Run `Surfaces/*`, `RoomStructureUndo/*`, `Undo/*` (undo restores the rooms, object and sectors through the
  forwarders), `KeyBindings/TombEditorKeysStartTests`, `Composition/*`, `Controls/Panel3D/LevelViewportTests`
  (Vulkan).
- By hand in the editor: select rooms on the 2D map and in the rooms panel with sectors selected (status bar, trigger
  list and sector panel show no stale area); delete the selected object, and an item of a Ctrl-click group; bookmark
  an object, delete it, and use "Select bookmarked object"; New level and Open level with an object, a texture, a
  chosen item and a bookmark set (the item properties, texture panel, item browser and room options panel show the new
  level's state, nothing stale, no exception); Undo/Redo of room deletion; Alt-click an item (it becomes the chosen
  item and the raise keys act on objects); place a light after picking a palette color (the light takes the color); pick
  a palette cell, New level and Open level, then place a light (it takes the color of the cell the palette panel
  shows selected); with an action active (a light placement armed), New level (the cursor resets, no exception).

## Left out, and why

- Call sites: the readers and writers of the moved state (SelectedRoom 201 uses in 40 files, SelectedRooms 50/16,
  SelectedObject 237/36, SelectedTexture 53/10, ChosenItems 21/8, BookmarkedObject 7/3, LastUsedPaletteColor 4/3)
  still go through the Editor forwarders, as section 3 allows until each file is touched. Moving them is not a safe
  mechanical change here: most are in `EditorActions`, `Command.cs`, `Gizmo.cs` and the Panel3D mouse handlers (static
  `Editor.Instance` code, and files the parallel sector editing lanes edit), view models built with `Editor.Instance`
  (need a session view-model factory) and command groups over `EditorAccessor` (the test rigs `GroupHostRig`,
  `HostRuns`, `FixtureEditor` build editors with their own container, see NOTES-P3-S1). The only call site the change
  touched, `Panel3DMouseDown` (`NoteObjectSelected` on the session's service), keeps working unchanged.
- `HighlightedSplit` stays in Editor: section 5 step 5 puts it with D (mode, tool), and it is not level state (it
  outlives a level change today). The inventory now lists it under D.
- `SelectRoom`, `SelectRooms`, `SelectRoomsAndResetCamera` and `ShowObject` stay on Editor: they mix the selection with
  the camera (E) and the configuration (H).
- The legacy `SelectedSectorsChangedEvent` is still not raised for a new level (P3-S1 decided so; the room event that
  follows refreshes its subscribers).
- No UI-thread debug check in the services (as in P3-S1 and P35-G).

## Library candidates (IDEKit)

None: the messenger is CommunityToolkit.Mvvm and the scopes are Microsoft.Extensions.DependencyInjection.
