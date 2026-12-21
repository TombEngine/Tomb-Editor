# AG-GAPS-2: the agent command gaps of Tomb Editor that were left

Branch `agents/AG-GAPS-2`, built and tested on Linux only. It closes the Tomb Editor gaps of `NOTES-AG-GAPS.md`
("Gaps left") but one: node-by-node editing of event sets, which the item leaves out.

## What was built

### Ghost block corners (`objects.edit`, read by `objects.get`)

- `floorCorners` and `ceilingCorners` (`xnZn`, `xpZn`, `xpZp`, `xnZp`, offsets in world units, 256 per click): a
  corner that is left out stays. One undo step through `PushGhostBlockTransformed`, the step of the ghost block
  handles. `objects.get` already read the offsets (`ghostBlock`).

### `rooms.resize` (Resize room window)

- `west`, `east`, `south`, `north` grow (positive) or shrink (negative) each side; `useFloor` (default true) fills
  the new sectors with floor at the lowest floor and highest ceiling, or with walls; `allowOversized` and
  `removeOutside`. Answers the new size, how far the sector coordinates moved (west and south) and whether the room is
  over the engine size. One undo step, through the same `EditorActions.CropRoomToArea` as the window.
- The rules of the window moved out of its view model into `TombLib.Data/LevelData/RoomEditing/RoomResize.cs`
  (`NewArea`, `SideRange`, `MaxDimensions`, `IsOversized`, `RecommendedDimensions`); the view model and the command
  both call them.
- Refusals: no side moved and a room under 3 sectors or over 255 are bad input; over the engine size (32 for the
  classic engines) without `allowOversized` is refused, and so is deleting portals or triggers without
  `removeOutside`, as the window asks.
- Like `rooms.crop` it is a selection fix-up (the sector selection of the room follows the resize); the rules file
  and its test say so.
- Difference from the window: Tomb Engine has no room size limit in its catalog, so its window does not bound the
  boxes until "allow oversized" is on (then 255). The command caps every version at 255.

### Portal reflections of Tomb Engine (`objects.edit`, read by `objects.get`)

- `reflectLara`, `reflectMoveables`, `reflectStatics`, `reflectSprites`, `reflectLights`; refused outside Tomb
  Engine with the version. `objects.get` answers `portal.reflections` in TEN and null elsewhere. Because
  `PortalDetails` is shared, the answers of `portals.list`, `rooms.get`, `space.connection` and the `build.*`
  commands that list portals carry it too (5 booleans per portal, TEN only).
- Undo: `PortalPropertyUndoInstance` now captures and restores the five reflections too, so an agent edit of the
  mirror and the reflections is one step. The portal window is unchanged and still sets the effect and the reflections
  without an undo step: making it undoable is not free, it needs the step to be created before the dialog and pushed
  on OK in `EditorActions.EditPortal`, which this lane may not grow. Size S for a later item.

### TRNG static mesh flags by name (`objects.edit` `ngFlags`, read by `objects.get` `item.ngFlags`)

- `disableCollision`, `glassTransparency`, `iceTransparency`, `damageLara`, `burnLara`, `explodeKilling`,
  `poisonLara`, `hugeCollision`, `hardShatter`, `heavyTrigger`, `specificShatter`, `scalable` and `scale` (0-1023).
  A flag that is left out stays; the raw `ocb` still works, and `ocb` with `ngFlags` is refused. Standard flags while
  the mesh is scalable, `scalable: true` without a scale, and a scale out of range are bad input; outside TRNG the
  edit is refused with the version, as the raw `ocb` is.
- The bit layout moved out of the static mesh window into `TombLib.Data/LevelData/ObjectProperties/NgStaticMeshOcb.cs`
  (`Encode`, `Has`, `ScaleOf`); `StaticWindowViewModel` calls it.

### Lua properties of moveables and statics

- `objects.get-lua-properties` (Query): every property of the catalog of the object, as the item properties panel
  lists it: name, display name, type, the text form a value takes, the value and the default (of the wad, else of the
  catalog), whether it is set, the range, the entries of an enumeration, alpha, category, description, and whether a
  nonzero OCB overrides it. Tomb Engine and the TRX versions only (refused elsewhere with the version).
- `objects.set-lua-properties` (Action): `values: [{name, value}]`, a missing value resets the property. Each value is
  checked before anything changes (`TombLib.Data/LuaProperties/LuaPropertyText.cs`: type, range, enum names or
  indexes, color alpha, time limits, the Lua form `TEN.Vec3(...)` too). A property that a nonzero OCB overrides is
  refused, as the panel greys it out. A value equal to the default is stored as nothing, as the panel stores it. One
  undo step through `ObjectStateUndoInstance` with a new `ObjectStateCaptures.LuaProperties` capture.
- The catalog lookup of the panel (TRX substitute slots, wad defaults) moved into
  `TombLib.Data/LevelData/ObjectProperties/ItemLuaProperties.cs`; `ItemPropertiesView` calls it.

### Footstep sounds and bump maps of texture areas

- `textures.set-footstep` (sound) and `textures.set-bump` (level) on a `TextureRegion` (a tile or a pixel rectangle)
  that lies on the grid of 64 pixels; the answer gives the area, the number of squares, the number changed and the
  fingerprint of `textures.list`. Each is one undo step of the level settings (`UpdateLevelSettingsWithUndo` of an
  edited copy, with `LevelTexture.DetachTileMaps` so the snapshot keeps the old squares), and none when nothing
  changed.
- The rules of the windows: footstep sounds from TR3 on, Custom3 to Custom8 in Tomb Engine only; bump maps in TR4,
  TRNG and Tomb Engine, and not on a texture with a custom bump file. They moved into
  `TombLib.Data/LevelData/Texturing/TextureTileMaps.cs`, which the two windows, the texture panel and
  `TextureFootStep.GetNames` call. `TextureTileRange` moved from `TombEditor/Controls` to the same folder (first
  commit).

### Common

- English texts in `TombEditor.json` (the new commands, and the descriptions of `objects.edit` and `objects.get`),
  the allow-list in `TombEditorAgentRules` (all new commands recommended in Auto: they are undo steps or queries),
  the regenerated `docs/agents/tombeditor-commands.md` (`--check` passes) and `AgentCommands.txt`, written on Linux from
  the catalog of the reference tool.

## Tests

- Linux, run and passing: `NgStaticMeshOcbTests`, `RoomResizeTests`, `TextureTileMapsTests` and
  `LuaPropertyTextTests` (with `ItemLuaProperties.StoredValue`) in TombLib.Tests, 36 tests.
- Windows only (they need WPF; added to `Tools/CloudSession/linux-test-baseline.txt`):
  - `TheCornersOfAGhostBlockAndTheReflectionsOfAPortalAreEditedAndReadBack`
  - `TheTrngFlagsOfAStaticMeshAreSetByName_AndTheScaleTakesTheBitsOfTheStandardFlags`
  - `TheLuaPropertiesOfAMoveableAreSetAsTheirTypesTakeThem_ReadBack_AndUndoneInOneStep`
  - `TheFootstepSoundsAndBumpLevelsOfSquaresAreSetAsUndoStepsOfTheLevelSettings`
  - and new rows in tests that were Windows-only already: the cores, undo and strict cases of `ObjectsCommandTests`,
    `RoomGroupTests` (cores, undo cores, refusals) and `TexturingCommandTests`, and the fix-up and query lists of
    `TombEditorAgentRulesTests`.
- The fixture door has no Lua properties in the TEN catalog, so `DoorLuaCatalog` (test project) gives it some for a
  test class and puts the catalog back.

## Not verified

- Nothing ran on Windows. The Windows-only tests above, the windows whose logic moved and the undo of the new steps
  in the running editor are unchecked.
- The `AgentCommands.txt` golden was written on Linux from the reference catalog, as AG-GAPS did.

## Check on Windows

- Run the four new tests and `ObjectsCommandTests`, `RoomGroupTests`, `TexturingCommandTests`,
  `TombEditorAgentRulesTests`, `TombEditorAgentReferenceTests`.
- Static mesh window (TRNG): every check box and the scale box give the same OCB as before; a scalable mesh opens with
  the same boxes.
- Resize room window: the box limits, the oversized check box and warning, and Apply.
- Texture sounds and Bump maps windows: Assign, the sounds per version, the custom bump file case.
- Item properties panel: list, edit and reset the properties of a TEN enemy and of a TRX object.
- Through an agent: `objects.edit` of the reflections of a TEN mirror portal and one Ctrl+Z; `rooms.resize` west with
  a sector selection in the room; `textures.set-footstep` on a tile, the texture panel, and one Ctrl+Z.

## Left, with sizes

- Event set node graphs node by node (`eventSets.edit` replaces chains whole): size L, left out by the item.
- The portal window without an undo step (see above): size S, needs `EditorActions.EditPortal`.
- A query of the footstep sounds and bump levels of a texture (an agent sets them but reads them only through the
  answer of the set): size S, a page of `textures.list` or a `textures.tile-maps` query.
- The Texture sounds and Bump maps windows change the squares without an undo step, as before: size S-M (they would
  need the same edited copy of the settings on OK).
- Pre-existing, not changed: the description of `useFloor` of `rooms.crop` says that the vertical extent follows the
  floor; `Room.Resize` uses it to fill new sectors with floor or walls (as `rooms.resize` describes it). Size XS.

## Library candidates (IDEKit)

None.
