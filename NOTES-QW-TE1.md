# QW-TE1: Tomb Editor quick-win bug fixes (#821, #858, #484, #1214)

Four small fixes from GitHub issues of TombEngine/Tomb-Editor, one commit each (plus
one move commit for #484). No agent commands were added or changed; the fixes are in
the shared code paths that the menus, the keys and the agent commands already use.

Commits on `agents/QW-TE1`:

1. Delete the selected object, not the room, in the 2D map (#821)
2. Reset a sphere volume to its default scale, not to scale 1 (#858)
3. Move the portal candidate search out of EditorActions into TombLib (move only)
4. Offer wall portals only to rooms whose wall is right behind the wall (#484)
5. Default a trigger on any engine's key or puzzle hole to a key trigger (#1214)

## #821 Delete in the 2D map deletes the room instead of the selected object

- Cause: the legacy `Delete` command (`TombEditor/Command.cs`, also run by the WPF menu,
  the Delete key and the host) deleted the selected object in the 2D map only when it was
  a portal or a trigger; any other selected object (for example a light picked in the
  Objects in room list) fell through to `DeleteRooms`.
- Why not simply "always delete the selected object": `Editor.SelectedObject` is not
  cleared when the room selection changes, so an object selected earlier in the 3D view
  stays selected after the user clicks other rooms in the 2D map. Deleting it there would
  delete an object the user cannot see instead of the rooms they selected.
- Fix: the rule is in `TombEditor/Commands/Objects/DeleteCommandTarget.cs`
  (`IsSelectedObject(mode, selectedObject, selectedRoom)`). Outside the 2D map nothing
  changes. In the 2D map the object is deleted when it is a portal or a trigger (as before)
  or when it belongs to the selected room, which is exactly when the Objects in room list
  shows it as selected. An object left selected in another room still leaves the rooms to
  delete (with the existing confirmation).
- Test (Linux): `Tests/TombEditor.Tests/Commands/Objects/DeleteCommandTargetTests.cs`
  (4 tests). The first fails with the old rule.
- Not added: a characterization case (`CommandCases`, `Delete.map-object`). The
  characterization tests need WPF, so their goldens cannot be generated on Linux, and
  goldens are never written by hand. Worth adding on Windows with `TE_UPDATE_GOLDENS=1`:
  `Add("Delete", "map-object", new Selection("map-object-Light", EditorMode.Map2D, [FixtureLevel.HallSlot], null, "Light"));`
- Manual check on Windows: open a level, switch to the 2D map, select a room with a light,
  click the light in Objects in room, press Delete: the light is deleted (no room
  confirmation) and Ctrl+Z brings it back. Then click another room in the map and press
  Delete: the room delete confirmation appears.

## #858 Reset scale on a TEN sphere volume gives a tiny sphere

- Cause: `EditorActions.ResetObjectScale` set every `IScaleable` to scale 1. A sphere
  volume is created with scale 8 (`Size` = scale * 128 = 1024), so the reset gave a
  128-unit sphere. `SphereVolumeInstance.DefaultScale` returned `Level.SectorSizeUnit`
  (1024, outside the valid range 1..128 of its scale); nothing read `DefaultScale`
  anywhere, which is why the wrong value went unnoticed. Statics and imported geometry
  (the other `IScaleable` types) have `DefaultScale` 1, so they are unchanged.
- Fix: `SphereVolumeInstance.DefaultScale` returns its real default (8);
  `ResetObjectScale` sets `Scale = DefaultScale` (and `Size = DefaultSize` for
  `ISizeable`, as before). The 3D context menu
  (`Features/ContextMenus/MaterialObjectWpfContextMenu.cs`) offers Reset scale when the
  scale or size differs from that default. It compared the scale with 1 and a box size
  with the length of the unit diagonal, so a sphere at its default and every box volume
  offered a reset that changed nothing; now they do not.
- `VolumeInstance.cs` got `#nullable enable`; `VolumeInstance.EventSet` is now
  `EventSet?` (it is null for a volume with no event set). No new warnings anywhere.
- Test (Linux): `Tests/TombLib.Tests/LevelData/Instances/ScaleDefaultsTests.cs`: every
  `IScaleable` / `ISizeable` object type of TombLib has, when new, its default scale or
  size (the sphere failed before).
- Manual check on Windows (TEN level): place a sphere volume, scale it with the gizmo,
  right-click it, Reset scale: it is back to the size it had when placed (1024 units), and
  Ctrl+Z restores the scaled size. Right-click a sphere at its default size: no Reset scale
  item. A box volume at its default size (1024 cubed) shows no Reset scale; a resized box
  does, and the reset brings it back to 1024 cubed.

## #484 Impossible portals are offered

- Cause: `FindPortalCandidates` offered a wall portal to any room that covered the
  selected wall sectors. The portal code (`Room.AddObject`) puts the other side one row
  in (`PortalInstance.GetOppositePortalArea`), which is a wall of the other room only when
  the two rooms overlap by exactly their two wall rows. Verified on Linux:
  - overlap of one row (both walls on the same row): the other side lands outside the
    other room and `AddObject` throws `IndexOutOfRangeException` ("Unable to create
    portal. Exception: Index was outside the bounds of the array.", the obscure message of
    the issue);
  - overlap of three rows or more (a row of sectors between the walls): `AddObject`
    accepts it and puts a wall portal in the middle of the other room.
- Fix: the search moved unchanged to
  `TombLib/TombLib/LevelData/Analysis/Portals/PortalCandidates.cs`
  (`PortalCandidates.Find(level, room, area)`, separate move commit), and now offers a wall
  portal only when its other side lands on the facing wall of the other room. Floor and
  ceiling candidates are unchanged. Callers: the Add portal core
  (`SectorServices.AddPortal`, agent command `geometry.add-portal`) and its legacy
  wrapper (`SectorCommandWrappers.AddPortal`). An agent passing an impossible
  `destination` now gets the existing "no candidates" refusal instead of an exception or a
  broken portal.
- Test (Linux): `Tests/TombLib.Tests/LevelData/Analysis/Portals/PortalCandidatesTests.cs`
  (13 cases): for all four walls, a room overlapping by two rows is offered and the
  portal code accepts it; overlaps of one and three rows are not offered (all 8 fail
  without the fix); a room above gets a ceiling portal and the hall a floor portal from it.
- Manual check on Windows: the project attached to the issue (Mountain-TE_portal_issue,
  room 5, north wall middle sector at local (5, 10)): Add portal no longer offers room 37;
  with no other candidate it shows "There are no possible room candidates for a
  portal." Also check that an
  ordinary wall portal between two adjacent rooms and a floor/ceiling portal still work.

## #1214 Key trigger is not the default on TR1/TR2 key holes and puzzle holes

- Cause: `EditorActions.AddTrigger` (with the "auto-fill trigger types" option on) chose
  `TriggerType.Key` only when the catalog name of the slot contained "hole" and "key" or
  "puzzle". TR4 and TEN slots are named `KEY_HOLE1`, but TR1, TR2, TR3 and TR5 name them
  "Lock 1" and "Slot 1 empty", so their triggers started as Normal (TR1X/TR2X/TR3X use
  those catalogs too).
- Engine fact checked in TRX: `TT_KEY` triggers go through `Keyhole_Trigger`, which the
  puzzle hole shares (`src/trx/game/objects/general/keyhole.c`), so Key is right for both.
- Fix: `TombLib/TombLib/LevelData/Triggers/TriggerTypeDefaults.cs`
  (`OfMoveable(version, typeId)`) tells a key hole or an empty puzzle hole by the Tomb
  Engine slot that the catalog of its engine maps it to (`KEY_HOLE*`, `PUZZLE_HOLE*`; the
  TEN catalog names its own slots so). Filled puzzle holes (`PUZZLE_DONE*`) stay plain, as
  before. Switches, pulleys and bridges keep the old name rule, moved unchanged into the
  same method. PR #1286 was used only as a reference (it calls a method that does not
  exist).
- Test (Linux): `Tests/TombLib.Tests/LevelData/Triggers/TriggerTypeDefaultsTests.cs`
  (24 cases): key holes and empty puzzle holes of TR1, TR1X, TR2, TR2X, TR3, TR4, TRNG,
  TR5 and TEN start as Key; filled holes, a key item and Lara as plain; switches and
  bridges as before.
- Known gap, catalog data: the TR1 catalog maps its empty puzzle holes (ids 118-121,
  "Slot N empty") to `PUZZLE_HOLE_1`..`PUZZLE_HOLE_4`, which name no TEN slot (TEN has
  `PUZZLE_HOLE1`), so the mapping is dropped at load and a TR1 puzzle hole still starts as
  a plain trigger. The catalogs are curated by an external team and were not edited. For
  them: in `Catalogs/Engines/TR1/Moveables.xml` the `ten` values of ids 118-125 use an
  underscore before the digit (`PUZZLE_HOLE_1`, `PUZZLE_DONE_1`); and in
  `Catalogs/Engines/TR2/Moveables.xml` id 186 ("Slot 1 full") maps to `PUZZLE_DONE3`,
  which looks like it should be `PUZZLE_DONE1`. With the TR1 alias corrected, TR1 puzzle
  holes are classified with no code change.
- Manual check on Windows: in a TR1 (or TR1X) and a TR2 (or TR2X) level with the auto-fill
  option on, select a "Lock 1" moveable, select sectors and Add trigger: the trigger window
  opens with Key. Same for a TR2 "Slot 1 empty", and for TR4 `KEY_HOLE1` / TEN
  `PUZZLE_HOLE1` (unchanged). A switch still opens with Switch.

## Tests run on Linux

After a full solution build (0 errors, no new warnings in touched files):

- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests`: the new `ScaleDefaultsTests`,
  `PortalCandidatesTests` and `TriggerTypeDefaultsTests` pass; every other failure is in
  `Tools/CloudSession/linux-test-baseline.txt`.
- `Tools/CloudSession/run-tests-linux.sh TombEditor.Tests`: the new
  `DeleteCommandTargetTests` pass; every other failure is in the baseline.

## Needs Windows

- The TombEditor.Tests characterization suites (`CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`) and `SectorGroupTests`, which
  need WPF: run them to confirm the `Delete`, `AddPortal` and `AddTrigger` goldens are
  unchanged. They should not move: the existing Delete cases select an object in geometry
  mode or rooms with no object selected, the AddPortal cases use the free ceiling of the
  hall (a ceiling candidate) or an area with no candidate, and the fixture's wall portal
  (hall and annex overlapping by two columns) is a valid candidate under the new rule.
- The manual checks above.

## Library candidates (IDEKit)

None. Nothing here needed the command framework.
