# AG-11: level queries for Tomb Editor

Branch `agents/AG-11`, cut from `f6d21cad` (AG-00). Built and compiled on Linux only.

## What was built

Ten queries, all on the allow-list in `TombEditor/Agent/TombEditorAgentRules.cs`. Every one is a Query (no undo step, no dialog, no selection), takes its room or object by id, states its units in the descriptions of its fields, and answers a fingerprint of the values it read (`TombEditor/Commands/QueryFingerprint.cs`: SHA-256 of the JSON of the answer, 16 hex digits).

| Id | Group | Arguments | What it answers |
|---|---|---|---|
| `level.summary` | Level info (new) | none | engine, unsaved changes, room count and slots, flip groups, Lara's room, object counts by kind, absolute game/script paths, wads and sound catalogs with load state, counts of textures, animated sets, imported geometry and event sets, default ambient light and light quality |
| `portals.list` | Level info | `room?`, `offset?`, `limit?` | each portal with its address, sectors, direction, destination slot, opacity, traversable, mirror |
| `triggers.list` | Level info | `room?`, `offset?`, `limit?` | each trigger with its address, sectors, type, target type, target/timer/extra/plugin as number, text, room slot or object address, one-shot, code bits |
| `lights.list` | Level info | `room?`, `offset?`, `limit?` | each light with address, position (world units), direction (degrees), type, color, intensity, ranges (sectors), angles (degrees), flags |
| `volumes.list` | Level info | `room?`, `offset?`, `limit?` | each volume with address, position, Lua name, shape, size or diameter (world units), rotation, event set name and index |
| `eventSets.list` | Level info | none | volume and global event sets by index: name, folder, activators, the non-empty events (Lua function and argument, or node chain count, call counter), number of volumes using each |
| `textures.list` | Level info | none | level textures by index (name, path, loaded, size in pixels, load error) and animated sets with frames (texture index, rectangle in pixels, repeat) |
| `rooms.get` | Rooms | `room` | the `rooms.list` row plus type, ambient light, light effect, interpolation, reverb, lowest floor and highest ceiling, portals, object count and object-list fingerprint |
| `sectors.get` (extended) | Sectors | `room`, `area`, `faces?` | now also the triangle diagonal of each surface, the corner heights of every extra floor and ceiling split (was a count), and with `faces: true` the texture of each textured face (level texture index, pixel rectangle, blend mode, double-sided, invisible); plus a fingerprint |
| `objects.get` | Objects | `target` | one object in full: summary and list fingerprint, a state fingerprint, rotation, color, scale, size, and the parts of its kind (wad id, OCB, invisible, clear body, code bits and Lua properties of an item; light, volume, portal, trigger, camera, flyby, sink, sound source, sprite, memo, imported geometry, ghost block), plus the triggers that point at it, each with its address (`room`, `index`, object-list `fingerprint`) and its type, target and parameters as `triggers.list` gives them |

`portals.list`, `triggers.list`, `lights.list` and `volumes.list` are paged: `offset?` and `limit?` (50 by default, at most 200) choose the page, and the answer gives `total`, `offset` and `remaining`.

Object lists answer each object with the address the objects commands take (`room`, `index`, object-list `fingerprint`), so an agent can pass it on without listing the room again.

Supporting changes:
- `TombEditor/Commands/LevelInfo/`: the new group (ids, arguments, answers, `ILevelInfoServices`, `LevelInfoServices`, `LevelInfoCommandContributor`), registered in `TombEditorServiceCollectionExtensions`. It claims no legacy command (`CommandGroupClaim.None`).
- `TombEditor/Commands/Objects/`: `ObjectAddressBook` (addresses with one list and fingerprint per room), `ObjectDetailsReader`, `ObjectDetails.cs` and `ObjectEntries.cs` (answer records). `Summarize` and `IsMissing` moved from `ObjectServices` to `ObjectList` so the lists share them.
- `CommandGroupContributor.Query` now maps `CommandRefusedException` to Unavailable as the cores do, so `objects.get` with a stale fingerprint is refused the way the edits refuse it.
- Descriptions added to `ObjectSummary`, `ObjectPosition`, `SectorArea` and `ColorValue`, which the new answers embed.
- English texts in `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json` (new `LevelInfo` block, `Rooms.Get`, `Objects.Get`, updated `Sectors.GetDescription`).

## Tests

Run on Linux at the wave 1 integration (`Tools/CloudSession/run-tests-linux.sh TombEditor.Tests`, after the merge of wave 1
and the new renderer): none of the tests below can run there. `LevelInfoQueryTests`, `AgentQueryTests`,
`TombEditorAgentRulesTests`, `ObjectsCommandTests` and `RoomGroupTests` build the editor on a WPF thread and fail before
their checks for want of `WindowsBase`, and so does the golden test of `AgentCommands.txt`; they are listed in
`Tools/CloudSession/linux-test-baseline.txt`. Only four unrelated tests of the filtered classes pass on Linux. Every test
of this item needs Windows:


- `Tests/TombEditor.Tests/Composition/LevelInfoQueryTests.cs` (new): the group table, the summary counts, trigger targets resolving through `objects.get`, a stale address refused, the state fingerprint following an OCB change, portals from both sides, lights and volumes in their units, event sets, textures and animated frames.
- `AgentQueryTests.cs`: extra splits, diagonals and face textures from `sectors.get`, the sector fingerprint, `rooms.get` values and refusal.
- `TombEditorAgentRulesTests.cs`: the query set, a strict run for every new id, and the query/action split now checked against the descriptor kind.
- `RoomGroupTable.cs` and `ObjectsCommandTests.cs`: rows for `rooms.get` and `objects.get`.
- `Composition/Goldens/AgentCommands.txt` was regenerated on Linux with a scratch tool that calls `CommandDescriptor.Create` for each id (the same call the contributors make). 30 of the 41 old blocks come out byte for byte as before. `sectors.get` changed with its answer, `objects.color-static-meshes` with the descriptions of `ColorValue`, and the other `objects.*` answers with the descriptions of `ObjectSummary`; the 9 new ids were added. `TE_UPDATE_GOLDENS=1` could not run here.

## Review fixes

- `objects.get` answers `triggeredBy` as `TriggerEntry` items (the shape of `triggers.list`), so each trigger that points at the object carries the object-list fingerprint of its own room. A trigger in another room can be edited or deleted without listing that room first. `LevelInfoQueryTests` checks both fingerprints (hall and annex) and the golden block of `objects.get` was regenerated.
- The portal entries of `rooms.get` and `portals.list` come from one helper, `ObjectDetailsReader.Portals`; the triggers of `triggers.list` and `triggeredBy` from `ObjectDetailsReader.TriggerEntryOf`; the direction of a light from `ObjectDetailsReader.RotationYX`.
- Units and ranges added to the descriptions of `TenUvRotateDirection` and `TenUvRotateSpeed` (as the animated texture editor shows them), the flyby `speed` (0 to about 100, stored times 655), the room `effectStrength` (0 to 4) and `reverberation` (the presets by number, both the classic list and the FLEP list).
- `sectors.get` with `faces: true` still lists the stored face textures. Filtering them by the room geometry would depend on the geometry having been built (the fixture rooms of the tests may not be), so the description of `faces` now says that a face keeps its texture after the geometry stops drawing it. The level compiler filters the same dictionary with `RoomGeometry.VertexRangeLookup`; a query could do the same later.
- The golden was regenerated with the same scratch tool: only the answers of `objects.get`, `rooms.get`, `sectors.get` and `textures.list` changed.

## Check on Windows

1. Run `Tests/TombEditor.Tests`, especially `TombEditorAgentRulesTests`, `AgentQueryTests`, `LevelInfoQueryTests`, `ObjectsCommandTests`, `RoomGroupTests`, `CommandGroupSeamTests` and `LegacyCommandContributorTests`. If `TheListOfTheCommandsOfAnAgentIsPinned...` fails, regenerate the golden with `TE_UPDATE_GOLDENS=1` and review the diff.
2. The tests read their expectations from the fixture level where they can, but some facts were taken from reading the fixture code, not from a run: the hall's triggers and the annex trigger on the door, the copies of the lights and the box volume in the flipped room, the "Trap events" set, the fixture texture and the "Water" animated set, and that flipping the split of a flat floor turns its diagonal (`geometry.flip-split` in `AgentQueryTests`).
3. Open Tomb Editor and the command palette. The new queries have no menu items. Check that nothing changed for the user.

## Left out

- No bridge is started. That is AG-10.
- `rooms.list` has no fingerprint yet. The item did not ask for one, and adding it would change an answer other items rely on.
- `sectors.get` gives face textures as the level texture index and the pixel rectangle around the texture coordinates, not the four UVs. Exact UVs would belong with the texturing commands (AG-14).
- `level.summary` leaves out the rarely used settings (font and sky textures, TR5 weather and Lara type, packing options). Their edit commands are AG-16.
- The status table in `docs/agents.md` was not updated. That file belongs to the coordinator.
