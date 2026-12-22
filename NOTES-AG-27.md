# NOTES: AG-27, seam and crack check

## What was built

### The check (pure geometry, `TombLib/TombLib/LevelData/Analysis/Seams`)

- `SeamCheck.Check(Room)` and `SeamCheck.Check(Level)` find the T-junctions of the room geometry that the editor builds and
  the compilers write (`RoomGeometry`): a corner of a face that lies inside a vertical edge of another face instead of on one
  of its corners. Every corner of the sector geometry stands on a corner of the sector grid, so only a vertical edge (the
  side of a wall face) can hold the corner of another face; the check indexes the corners and vertical edges of each
  vertical grid line in world units and reports every edge that a corner of another face splits.
- Within a room and across its portals: the corners of a room beyond a portal count where they lie on the area of the portal
  (its border lines included), so rooms that only overlap in space do not report each other. A flip room is checked against
  the flip rooms of its neighbours, as `RoomGeometry` builds it.
- Left out, as the compilers leave them out: hidden rooms and faces textured invisible (`TextureInvisible`). Faces with no
  texture yet are checked, so an agent sees the junctions while it is still building.
- `SeamFinding` (one per split edge: the face that owns the edge and the corner of its sector) carries the room, sector, face,
  corner, the ends of the edge and the heights inside it (world units relative to the room), the faces that meet the edge
  (the walls that end there, or floors and ceilings when no wall does), `IsAcrossPortal`, a `Message` and a `SuggestedFix`
  (a floor or ceiling subdivision for a floor or ceiling part, a moved floor (qa) or ceiling (ws) of the wall for a middle
  face, or matched heights of the neighbouring sectors, with the heights in clicks). The message and the fix write the corner
  as the answer does (`xnZp`), and the fix names the arrow of `geometry.raise` that changes it (`cornerNW` for `xnZp`,
  `cornerNE` for `xpZp`, `cornerSE` for `xpZn`, `cornerSW` for `xnZn`; north is +z), so an agent can apply it as written.
- `SeamCache` keeps the findings per room until its geometry changes, and gives the faces of a room next to a junction
  (`FacesOf`) for the tint. A room is checked again when the geometry of the room or of a room beyond its portals was
  rebuilt or retextured, moved, or hidden or shown. For that, `RoomGeometry` gained `Version`, a counter that `Build` and
  `UpdateFaceTexture` bump (relighting keeps it); nothing else of `RoomGeometry` changed.

### For AG-17 (level checks)

The check is a plain function returning findings with room, sector, face, message and suggested fix. At the merge,
`SeamLevelCheck` (`TombLib/TombLib/LevelData/Analysis/Checks`, id `seams`) joined `LevelChecks.All`: each `SeamFinding` is a
warning on its room and sector, with its message and suggested fix, so `level.check` and the check counts of
`level.compile` list the seams too.

### Agent query

- `seams.list` (Query, `TombEditor/Commands/Seams`, group `seams`, Sectors category of the palette): the findings of one room
  (and an area of it) or of the whole level, paged (`offset`, `limit` 1 to 200, 50 by default), with the count per room
  (at most 100 rooms, and `roomsLeft`, the number of rooms with findings that are not listed), slots for every room, and a
  fingerprint. The `corner` field describes the matching `geometry.raise` arrows. On the allow-list as recommended (it only reads).
  Refuses a room that does not exist, an area outside the room or without a room, a limit out of range and a negative offset.

### Editor toggle

- Legacy command `DrawSeamCracks` ("Draw seam cracks", View), configuration `Rendering3D_ShowSeamCracks` (off by default),
  toolbar button `DrawSeamCracks` right after `DrawIllegalSlopes` in the registry and in the default toolbar.
- `SectorTextureDefault.DrawSeamCracks` tints the faces next to a T-junction (the faces whose edge is split and the faces of
  the room that meet such an edge, also when the edge is in a room beyond a portal) with `ColorScheme.ColorSeamCrack`, a new
  color in the four color schemes and in the View colors tab of the options ("Seam crack:"). It sets the face color only,
  with no icon on the face (illegal slopes draw the warning texture; seam cracks do not). The cache lives in the
  `SectorTextureDefault` of each `LevelRenderer`.
- Wiring on the new renderer: `RenderScene.ShowSeamCracks` (an optional constructor argument at the end, so the existing
  calls are unchanged), `LevelRenderer` sets it on the sector textures, `Panel3D.ShowSeamCracks` invalidates the sector colors
  like `ShowIllegalSlopes`, and `MainWindow` reads it from the configuration.
- While the toggle is on, `Panel3D` also rebuilds the rooms beyond the portals of a room, and their flip rooms, when the
  room's geometry, position, properties (hidden or shown) or textures change, so their tint follows; with the toggle off
  the invalidation is as before.
- The toolbar button uses the existing icon `Misc/wireframe` (WadTool's mesh editor uses it too): a toolbar button needs an
  icon, and the warning icon belongs to illegal slopes. The owner may want a dedicated icon.

## Tests

Ran on Linux (after a full build):

- `TombLib.Tests`: the new `LevelData/Analysis/Seams/SeamCheckTests` (7 tests: flat room, raised floor beside walls
  with the corner named in the message, a fix by giving the wall a corner, a floor subdivision suggestion that names the
  corner and its `geometry.raise` arrow, across a portal versus overlapping rooms, invisible
  faces and hidden rooms, the cache following the geometry of the room and its neighbour) and
  `Rendering/SectorTexturesTests` (the tint only while drawn, no icon) pass. The whole project has no failure outside
  `Tools/CloudSession/linux-test-baseline.txt`.
- `TombEditor.Tests`: no failure outside the baseline except the new tests below, which need WPF (they fail on Linux with
  `WindowsBase` or `PresentationFramework` missing, like their neighbours in the baseline).

Need Windows (run them there):

- `Composition/SeamQueryTests` (new): the group row with its English text, findings and pages against `SeamCheck` on the
  fixture hall, a whole level with 101 extra rooms with findings (100 counts listed, `roomsLeft` the rest), the area filter,
  the refusals, no undo step. The corridors that test adds were checked on Linux with a throwaway `TombLib.Tests` test (each
  has findings), since the query test itself needs WPF.
- `Composition/TombEditorAgentRulesTests`: `seams.list` is on the list and among the queries; the `AgentCommands` golden
  got its entry from the schema that `CommandDescriptor.Create` writes for the argument and answer records (compared on
  Linux with a throwaway test against the real schema, after `roomsLeft` and the new descriptions; it matches).
- `Characterization/CommandEffectsTests` (`DrawSeamCracks` golden), `CommandCatalogTests` (`CommandCatalog.txt`),
  `HotkeyMigrationTests` and `KeyBindings/TombEditorKeyContributorTests` (hotkey fixtures and key binding goldens): the
  entries for `DrawSeamCracks` were added by hand, copied from `DrawIllegalSlopes`. If any of them disagrees, regenerate
  with `TE_UPDATE_GOLDENS=1` (the hotkey fixtures on a QWERTY machine) and check that the diff only adds `DrawSeamCracks`.
- `Theming/OptionsThemePickerTests`: the View colors list now has `ColorSeamCrack` after `ColorIllegalSlope`.
- The new failures on Linux are not added to `linux-test-baseline.txt`, to keep the merge small:
  `SeamQueryTests` (6 tests) and the `DrawSeamCracks` command case.

## Check by hand on Windows

- Toolbar: "Draw seam cracks" sits right after "Draw illegal slopes" and toggles; the state survives a restart.
- Geometry mode: raise one floor sector beside a wall; with the toggle on, the walls whose edges run past the step and the
  step faces that meet them take the seam crack color; editing the heights updates the tint, also in the room beyond a portal.
  Texture and lighting modes are not tinted (like illegal slopes, the sector colors only show in geometry mode).
- Options, View colors: the "Seam crack:" row, and each preset gives it a color that reads against the walls.
- `seams.list` through an agent: a whole level answers the per-room counts and a page; the suggested fix works when applied
  with `geometry.raise` (part `floor2` with a corner arrow, or `qa`/`ws` at the corner).

## Not verified

- The look of the tint in the four color schemes (colors chosen without seeing them: cyan in Default, light gray in Gray,
  light blue in Pastel, dark teal in Dark).
- Real levels: a raised floor or a lowered ceiling beside a wall makes a junction wherever the wall runs past the step in
  one piece, so real levels have many findings; the query is paged and its description says most are harmless in shadow.
- No numbers come from engine sources: the check is geometry only.

## Left out

- AG-17's registry entry (one line, for the integrator) and `docs/agents.md` (the "Where it stands" table).
- Tinting in other views (2D map); the tint follows `SectorTextures` as asked.

## Library candidates (IDEKit)

None.
