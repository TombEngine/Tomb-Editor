# Room portals: what the compilers write and what the engines expect

A portal of the editor (`PortalInstance`: a wall, floor or ceiling opening between two rooms) becomes one or more
compiled portals of the room that owns it. A compiled portal is the room it leads to, a normal and four corners. Both
compilers build them with one builder, `TombLib/TombLib.Compilers/LevelData/Compilers/Geometry/PortalBuilder.cs`, with a small
rules object for what differs (`ClassicPortalRules`, `TombEnginePortalRules`). This page says what the engines do with a
compiled portal, read from their sources, and why the builder writes what it writes.

Sources: TRX (LostArtefacts) decides for the classic engines; it replicates TR1 to TR5 closely, with fixes. The
decompiled original TR3 and TR4 code (tomb3-legacy, tomb4-legacy of Trxyebeep) is background: where it differs from
TRX, the difference is listed below. TombEngine is read only against its own code; its units and scale differ from
the classic engines by design. TRX paths are relative to `src/trx/game/`, TombEngine paths to `TombEngine/`, tomb3 paths
to `tomb3/`, tomb4 paths to `TOMB4/`. Line numbers refer to TRX commit 674c77e, TombEngine commit ca19e7d, tomb3-legacy
commit 837015a and tomb4-legacy commit a0620f4; the function names are stable.

## The compiled portal

- **Classic** (`tr_room_portal`): the adjoining room as a 16-bit number, the normal and four corners as 16-bit
  vectors. TRX reads them in `level/sections/rooms.c:317-342` (a portal to a room number out of range is dropped with
  a warning); tomb3 and tomb4 read them as sixteen shorts per portal (`specific/file.cpp:196-201` in tomb3,
  `specific/file.cpp:661-663` in tomb4).
- **TombEngine** (`TombEnginePortal`): the adjoining room as a 16-bit number, the normal and the four corners as 32-bit
  vectors (`Specific/level.cpp:1048-1081`); the room position has no Y (`Specific/level.cpp:974`), so the corners hold
  the world height.
- In both, X and Z of a corner are world units from the corner of the room, Y is the world height with Y pointing down
  (engine Y is minus the editor's height), and the normal points into the room that owns the portal.

## How the engines use a portal

- **Facing test.** The engines draw the room beyond a portal only when the portal faces the camera, with the normal and
  the first corner only:
  - TRX: `M_PortalFacesCamera` (`rooms/draw.c:120-131`) draws through the portal when
    `normal . (first corner - camera) < 0`, for every portal of every room it reaches (`M_GetBounds`,
    `rooms/draw.c:133-176`).
  - tomb3 and tomb4: the same test inline in `GetRoomBounds` (`game/draw.cpp:565-568` in tomb3,
    `game/draw.cpp:973-976` in tomb4).
  - TombEngine: `Renderer::GetVisibleRooms` (`Renderer/RendererFrame.cpp:357-393`) computes
    `normal . normalize(camera - first corner)` once per frame and skips the portal when it is negative. A camera in the
    plane of the portal sees it (dot product zero), unlike in the classic engines. The normal is read as a float vector;
    its length does not matter (`Renderer/RendererCompatibility.cpp:390`).
  - So only the direction of the normal matters, and it has to stand on the plane of the four corners: a normal that
    leans away from the plane skips the portal for some cameras in front of it, or keeps it for some behind it.
- **Clip rectangle.** The engines project the four corners and clip the room beyond to their screen rectangle (TRX
  `M_SetBounds`, `rooms/draw.c:178-309`; tomb3 `SetRoomBounds`, `game/draw.cpp:355`; tomb4 `game/draw.cpp:986`;
  TombEngine `Renderer::CheckPortal`, `Renderer/RendererFrame.cpp:194`). A portal larger than its opening only draws
  more; one smaller than its opening cuts off the room beyond.
- **Which room a point is in.** A point at or below the floor of a portal sector belongs to the room below, a point
  above the ceiling of a portal sector to the room above (TRX `Room_GetSector`, `rooms/geometry.c:261-283`; tomb3
  `GetFloor`, `game/control.cpp:555-588`; tomb4 `GetFloor`, `game/control.cpp:1100`). Along X and Z a point belongs to
  the sector it is in.
- **Other uses.** TRX takes a portal whose normal has a Y part of zero for a wall portal and otherwise for a floor
  portal (positive Y: a ceiling portal), in `Room_BoundsReachPortal` (`rooms/geometry.c:188-204`, for items and
  statics that reach into a neighbour room) and in the shadow code (`output/sources/shadows.c:717`); it keeps a box of
  the four corners (`level/finalize/rooms.c:88`). TombEngine builds a collision mesh of every portal for its line of
  sight (`Game/collision/Los.cpp:351-362`), ordering the triangles by whether the Y part of the normal is zero
  (`Specific/level.cpp:1066-1078`).

## What the builder writes

- **Wall portals** (`PortalBuilder.WallQuad`): one rectangle in the plane where the two rooms meet, across the sectors
  of the opening and from the lowest floor to the highest ceiling of the first sector inside each room along the wall,
  so that neither room clips the other. The normal is the axis into the room. Both compilers write the same.
- **Floor and ceiling portals** (`PortalBuilder.FloorCeilingPlanes` and `FloorCeilingQuad`): the open sectors of the
  opening are read row by row from negative Z, each row from negative X. A sector whose surface is one plane, or the
  step half of a diagonal step, gives its plane; a twisted sector gives the plane of each triangle that the room
  connection opens. Sectors in one plane share one quad over the rectangle that holds them, with its corners at the
  heights of the plane (so a triangle's quad covers the whole sector, the other half extended). The normal stands on
  the plane: `(-SlopeX, -L, -SlopeZ)` with Y down for a floor, the opposite for a ceiling, where the slopes are the rise
  of the plane over one sector and `L` is one sector in the unit of the heights; then shortened by halving.
- **Units.** The classic engines keep floor heights in clicks of 256 units, so the classic rules build the planes in
  clicks (the surface and the room height rounded to clicks) and `L` is 4. TombEngine keeps world units, so its rules
  build them in world units and `L` is 1024. Both give the same direction for the same slope.
- **One unit beyond.** Because a point on the shared surface belongs to the room below and the classic facing test is
  strict, a portal lies one unit beyond the first point of the room that owns it where the rooms meet at a whole unit:
  a floor portal in the floor (a camera one unit above it is in the room above), a ceiling portal one unit above the
  ceiling (a camera on the ceiling is in the room below and sees it), a wall portal on the positive side of a room in
  the face of the wall sector (the first unit of the other room), and on the negative side one unit inside the wall
  sector (the first unit of the room, 1024, is in front of it). A camera one unit on the other side of the boundary,
  in the other room, does not see the portal. `PortalOracleTests.APortalFacesACameraOneUnitInsideTheRoomThatOwnsIt`
  holds this.
- **TombEngine extras.** The TombEngine compiler then joins the portals of a room to one adjoining room through one
  wall, the floor or the ceiling into one portal over their box (`TombEngineRoomPortals`); a joined floor or ceiling portal is
  level, at the lowest point of a floor and the highest point of a ceiling, and faces straight up or down. A portal with
  the classic mirror effect also gets a mirror: a plane in world coordinates, one per tilt of a floor or ceiling mirror,
  through the corners of its quad. TombEngine reflects in that plane (`Matrix::CreateReflection`, `LoadMirrors`,
  `Specific/level.cpp:1788-1811`) and draws every reflected object once per mirror of the camera's or Lara's room
  (`Renderer::CollectMirrors`, `Renderer/RendererFrame.cpp:400`).

## Where TRX and the original code differ

- **The normal of a floor or ceiling portal.** tomb3 and tomb4 use the stored normal as it is. TRX does not trust it:
  `M_ComputePortalNormal` (`level/sections/rooms.c:224-283`, applied at `:516-528`) takes the cross product of the
  first two edges from the first corner, divides it by the greatest common divisor of its parts, turns it to the sign
  of the stored Y part and replaces the stored normal when they differ, with the warning "Fixed room %d, portal normal
  %d". Its comment gives the reason: Tomb Editor wrote sloped ceiling portals with the X and Z parts of the normal
  turned over. The compilers now write the normal TRX computes (`PortalOracleTests` checks every classic portal of the
  Portals level against it), so a level compiled now plays the same in TRX and in the original engines.
- **The far plane.** tomb3 and tomb4 skip a portal whose four corners are all beyond the far plane, unless the room is
  outside (`game/draw.cpp:428` in tomb3, `:1058` in tomb4). TRX has no such test in `M_SetBounds`; its source gives no
  reason. It does not depend on what the compiler writes.
- **Wall or floor from the normal.** TRX reads the Y part of the normal to tell wall portals from floor and ceiling
  portals (above); the original code has no such use. The compilers write a Y part of zero for every wall portal and
  never for a floor or ceiling portal.

## Fixed, and kept as it is

The fixes, each with what changes in existing levels, are in [compiler-fixes.md](compiler-fixes.md): the height of each
plane of a floor or ceiling portal, the normal of a sloped TombEngine portal (world units), the normal of a sloped
ceiling portal (all engines), the normal of a joined TombEngine portal, and both triangles of a twisted sector. Kept,
since no engine shows them wrong:

- A triangle's quad covers the whole sector, its plane extended over the other half. It is larger than the opening,
  which only draws more.
- A TombEngine joined portal sits at the lowest point of all its quads, an extended triangle included, so it can sit
  below the lowest drawn point of a floor (above the highest of a ceiling); for a camera above that level it only
  draws more. A level quad stands for sloped sectors too, though: a camera of the owning room lower than the whole
  opening (a sloped opening on a raised part of the floor, seen from the floor beside it) is behind the joined portal
  while it can see the upper side of a slope. Joining is how the TombEngine compiler writes an opening; changing it is
  a design decision for TombEngine, not a fix the engine code proves.
- A sector with a diagonal step uses the plane of its step half (see [diagonal-halves.md](diagonal-halves.md)); the
  oracle tests do not cover diagonal steps, which `DiagonalStepCollisionTests` and the `DetachedHalves` goldens do.
- A wall portal spans the taller of the two openings along the wall, so it can be taller than either room's own
  opening.

## Tests

- `Tests/TombLib.Tests/LevelData/Compilers/PortalOracleTests.cs`: the facing test of each engine against the plane of
  the corners, for cameras all around each portal of the Portals level; the TRX normal of every classic portal; that
  every open part of a floor or ceiling opening lies on a portal (or, in TombEngine, under or over the joined one);
  the one-unit boundary; and that a TombEngine mirror lies in the plane of its portal.
- The compile goldens of the `Portals` level (`Compilers/Goldens/Portals.*.txt`, `Compilers/TombEngine/Goldens/
  Portals.*.txt`) hold every compiled portal and mirror; `FloorCeilingPortalPlaneTests` holds the planes per height.
