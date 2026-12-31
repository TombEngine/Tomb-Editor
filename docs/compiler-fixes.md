# Level compiler fixes

Fixes to the level compilers that change what a recompiled level contains. Each entry names the cause, the fix, the
engines it affects and what changes in an existing level when it is compiled again. The classic compiler is
`TombLib/TombLib.Compilers/LevelData/Compilers` (TR1 to TR5, TRNG and the TRX targets); the TombEngine compiler is
`TombLib/TombLib.Compilers/LevelData/Compilers/TombEngine`.

## Corner values of triangulated floors and ceilings are clamped to 0..15

- Issue: none (found by reading the code).
- Engines: TR3, TR4, TR5, TRNG and the TRX targets (every game with triangulated floor data).
- Cause: a triangulated floor or ceiling stores four corner values in one word, four bits each, unsigned (0 to 15
  clicks); TRX reads them as `(tilt_data >> (i * 4)) & 0xF` in `Room_ReadTriangulation`. Each triangle also has its
  own 5-bit signed offset. When a corner value was out of range, `TriangleCollisionGetUnsigned` warned and clamped it
  with `Math.Max(Math.Min(value, 0), 15)`, which is always 15, so a value below zero became 15 instead of 0.
- Fix: `Math.Clamp(value, 0, 15)`.
- What changes in existing levels: nothing in practice. The compiler measures every corner value from the lowest
  corner of a floor (the highest corner of a ceiling), so a value is never below zero, and a value above 15 was and
  still is written as 15 (with the "Triangle is too steep" warning). The fix keeps the clamp right if that ever
  changes.

## The flat half of a diagonal step has flat collision

- Issue: [TombEngine/Tomb-Editor#805](https://github.com/TombEngine/Tomb-Editor/issues/805), "Diagonal walls can
  sometimes make Lara slide into the void".
- Engines: TombEngine; TR3, TR4, TR5, TRNG and the TRX targets; on TR1 and TR2 (and the base floor data of TR1X and
  TR2X) only a diagonal wall over a tilted subdivision.
- Cause: on a sector with a diagonal split, the editor draws the main half (the triangle with the split corner) with
  its own corner heights and the step half flat at the height of its apex, the corner opposite the split corner
  (`RoomGeometry.BuildDiagonalSplitFace`). Both compilers wrote the collision of the step half as a copy of the main
  half moved by one constant step, the difference at one end of the diagonal. When the main half slopes along the
  diagonal (its two corners on the diagonal differ), the step half's collision got that slope while its render stayed
  flat. On a diagonal wall the main half is the hidden wall triangle, so tilting the wall's floor subdivision tilted
  the collision of the visible floor in front of the wall, and Lara slid on a floor that looks flat.
- Fix, TombEngine: each triangle has its own plane, so the step half's plane is now built from its own three drawn
  corners (`RoomSectorShape` with the TombEngine rules keeps a step per diagonal corner). The main half is unchanged. The engine tells a step
  from a slope by the heights of the two planes at the middle of the sector (`IsSurfaceDiagonalStep`). They still
  differ for every step whose step half does not cross the main half, and on every diagonal wall.
- Fix, classic engines: the two triangles share the four corner values and each has its own height offset, so at the
  two diagonal corners both triangles get the same slope.
  - On a diagonal wall only the step half is walkable, and the wall triangle is raised out of reach whatever its
    plane. The corner values now describe the step half (the wall corner on its plane), so its collision is flat as
    drawn.
  - A diagonal step that is not a wall, on a sector whose main half slopes along the diagonal, cannot be written: the
    main half stays exact, as before, and the compiler warns ("Diagonal floor step in room ... at ... is on a sector
    that slopes along the diagonal").
- Fix, TR1 and TR2: these write one quad slope for the whole surface, built from the same corner values. On a diagonal
  wall those values now describe the walkable half, so the quad is flat at the height of the apex, as drawn, instead
  of following the tilt of the wall's subdivision. A diagonal step that is not a wall is unchanged and gets no warning.
- What changes in existing levels: only sectors with a diagonal split whose main half slopes along the diagonal.
  Every other sector compiles to the same bytes as before. On TombEngine both kinds of affected sector get a flat step
  half. A plain step whose apex lies between the heights of the main half's two diagonal corners has a step half that
  crosses the main half: its two planes now have the same height at the middle of the sector, so the engine no longer
  treats the sector as a diagonal step. On the classic engines a diagonal wall over a tilted subdivision gets a flat
  floor in front of it (the base height of the sector, to which the triangle offsets are added, is now the height of
  that floor), and a sloped diagonal step compiles as before with the new warning. On TR1 and TR2 (and in the base
  floor data of TR1X and TR2X) a diagonal wall over a tilted subdivision now gets a flat quad at the height of the
  apex instead of the tilt of the wall's subdivision, and the floor or ceiling height of the sector can change with
  it; every other sector is unchanged.

## TR1 and TR2: the floor beside a diagonal wall is that of the open half

- Issue: none (found by comparing compiled random sectors with the drawn ones).
- Engines: TR1 and TR2. The base floor data of TR1X and TR2X stays as it was, because those engines read the
  triangles beside it.
- Cause: the section "The flat half of a diagonal step has flat collision" made the one slope of these games
  describe the open half only where the two halves are a different height apart at the two ends of the diagonal. With
  the same height at both ends, the corner values stayed those of the solid half with a step, for which these games
  have no place. By the direction of the diagonal, the floor was then at the height of the solid half or tilted. This
  is the usual shape: "Set diagonal wall" on a sector with one raised corner makes it.
- Fix: `SectorShapeRules.OneSlope`, the rules of the classic compiler for an engine without triangles, always writes
  the open half beside a diagonal wall.
- What changes in existing levels: only sectors with a diagonal wall whose solid half has other heights, and sectors where
  a ghost block has such a wall.
- What stays: these games have one floor and one ceiling for a whole sector, so the solid half is not solid. The status
  bar, the level check for diagonal steps and walls and the report of the build say so.

## Floor and ceiling portals keep the height of each plane

- Issue: none (found by reading the code).
- Engines: all (TR1 to TR5, TRNG, the TRX targets and TombEngine).
- Cause: a floor or ceiling portal is compiled as one quad per plane of its sectors. Sectors in one plane share a quad
  over the rectangle that holds them, and the corners of the quad are heights of that plane. Two planes were compared
  by their first eight bytes. That once was the whole plane (two 16-bit slopes and a 32-bit height); since the slopes
  are 32-bit numbers it is only the two slopes, so sectors with the same tilt at different heights, such as flat
  sectors at two heights, shared one quad at the height of the first of them (row by row from negative Z, each row
  from negative X). The engines skip a portal that faces away from the camera and clip the room beyond to the screen
  area of the portal, so a quad above or below its sectors can hide or cut off the room beyond.
- Fix: two planes are equal when both slopes and the height are equal. Both compilers use one `PortalPlane` in
  `Compilers/Geometry`.
- What changes in existing levels: only floor and ceiling portals whose sectors have the same tilt at more than one
  height, most often a flat opening with a step in it. Every other portal compiles to the same bytes as before.
  - Classic engines: such a portal gets one quad per height instead of one shared quad, so the room has more portals,
    each lying in the surface of its sectors.
  - TombEngine joins the quads of one opening into one flat quad, at the lowest point of a floor opening and the
    highest point of a ceiling opening. That quad now lies at the true lowest or highest point; before, it was taken
    from the wrong heights.
  - TombEngine classic mirrors do not change. TombEngine draws every reflected object once for each mirror of the
    camera's or Lara's room and does not clip a mirror to its area, so a mirror plane per height would show each
    reflection once per height. A floor or ceiling mirror therefore still gets one mirror plane per tilt of its
    sectors: the plane of the first sector with that tilt, as before.
  - No level of the golden corpus has such a portal: every compile, room vertex, collision and pathfinding golden is
    byte-identical.

## The Lua property script ends its lines with a line feed on every platform

- Issue: none (found by the TombEngine compile goldens, which differed on Windows only).
- Engines: TombEngine.
- Cause: `LuaPropertyScriptBuilder.BuildFullPropertyScript` wrote each line of the property script with
  `StringBuilder.AppendLine`, which ends a line with the line ending of the platform: CR LF on Windows, LF elsewhere.
  The same level compiled on Windows and on Linux gave two different files.
- Fix: the builder ends every line with LF.
- What changes in existing levels: a level compiled on Windows has the script with LF line endings, one byte shorter
  per line. The engine runs the script as Lua, for which both line endings are the same. A level compiled on Linux does
  not change, and neither do the portable compile goldens; the Windows compile goldens of TombEngine levels change with
  the script.

## The normal of a sloped TombEngine floor or ceiling portal stands on the portal

- Issue: none (found by reading the code).
- Engines: TombEngine.
- Cause: the normal of a floor or ceiling portal is built from the slopes of its plane, `(-SlopeX, 4, -SlopeZ)` (a floor
  `-4`). In the classic compiler the slopes are clicks per sector and a sector is four clicks long, so this stands on
  the plane. The TombEngine compiler copied it, but its slopes are world units per sector, so the Y part has to be one
  sector, 1024. A floor rising one click per sector got the normal `(-64, -1, 0)`, nearly level, instead of
  `(-1, -4, 0)`. TombEngine draws the room beyond a portal only when the dot product of the normal and the vector from
  the first corner to the camera is not negative (`Renderer::GetVisibleRooms`, `RendererFrame.cpp`), so the room
  below a sloped floor portal vanished when the camera stood beyond the high side of the portal, even looking down
  into it. A classic mirror on a sloped floor or ceiling took the same normal for its plane, and a distance that left
  out the X and Z parts, so it reflected in a plane far from the mirror.
- Fix: the TombEngine portal rules give one sector in world units as the Y part. The plane of every mirror, on a wall,
  floor or ceiling, now passes through the corners of its quad (`AddMirror`).
- What changes in existing levels: TombEngine levels with a sloped floor or ceiling portal (the normal) or a mirror on
  a sloped floor or ceiling (the plane). Level portals, wall portals and mirrors on walls and level floors compile to
  the same bytes. TombEngine still reads such a portal as a floor or ceiling portal: `LoadRooms` (`level.cpp`) orders
  the corners of a portal's collision mesh by whether the Y part of its normal is zero, which it still is not, and the
  line of sight (`Los.cpp`) uses only the corners. In the golden corpus the sloped portals of `DetachedHalves` and
  `Portals` and the two sloped mirrors of `Portals` change. The normal of a sloped ceiling portal still leans the
  wrong way on X and Z; the next entry fixes that.

## The normal of a sloped ceiling portal leans with the ceiling

- Issue: none (found by reading the code; TRX names it, below).
- Engines: all. TR1 to TR5, TRNG and TombEngine use the normal as it is; TRX already corrects it when it loads a level.
- Cause: the normal of a ceiling portal was built as the normal of a floor portal with the Y part turned over,
  `(-SlopeX, 4, -SlopeZ)`. Turning a normal around turns all three parts: a ceiling that rises toward positive X has
  a downward normal that leans toward positive X, `(SlopeX, 4, SlopeZ)`. The X and Z parts had the wrong sign, so the
  normal of a sloped ceiling portal was the mirror image of the right one. The engines skip a portal that does not
  face the camera: TRX and the original TR3 and TR4 code when the dot product of the normal and the vector from the
  camera to the first corner is not negative (`M_PortalFacesCamera`, `rooms/draw.c`; `GetRoomBounds`, `draw.cpp`),
  TombEngine when the dot product of the normal and the vector from the first corner to the camera is negative. With
  the mirrored normal the room above a sloped ceiling portal vanished when the camera stood below it, off to the side
  toward which the ceiling rises. TRX documents the bug in `M_ComputePortalNormal` (`level/sections/rooms.c`): it
  computes the normal of every floor and ceiling portal from its first three corners, keeps the sign of the stored Y
  part, and replaces the stored normal with a "Fixed room, portal normal" warning, "for sloped ceiling portals, their
  X and Z components have the wrong sign".
- Fix: the normal of a ceiling portal is the normal of its plane pointing down, the floor normal turned around whole.
- What changes in existing levels: levels with a sloped ceiling portal, every engine: the X and Z parts of its normal
  change sign. TombEngine mirrors on a sloped ceiling get the plane of the mirror. Level ceiling portals and every
  floor portal compile to the same bytes. In TRX the level plays the same and loads without the warning. In the golden
  corpus the sloped ceiling portals of `DetachedHalves` and `Portals` and the ceiling mirror of `Portals` change.

## A joined TombEngine floor or ceiling portal faces straight up or down

- Issue: none (found by reading the code).
- Engines: TombEngine.
- Cause: the TombEngine compiler joins the portals of a room to one adjoining room through the floor (or the ceiling)
  into one level quad over the box that holds them all, at the lowest point of a floor and the highest point of a
  ceiling (`TombEngineRoomPortals`). The joined quad kept the normal of the first portal. When that portal was sloped, a level
  quad stood with a tilted normal; TombEngine tests a portal with its normal and its first corner, so the tilt let it
  skip the joined portal for a camera above the level quad, off to the side toward which the first plane rises.
- Fix: a joined floor portal gets the normal `(0, -1, 0)` and a joined ceiling portal `(0, 1, 0)`.
- What changes in existing levels: TombEngine levels with a floor or ceiling opening in more than one plane (or several
  openings to the same room through the floor or ceiling) whose first sector, row by row from negative Z, is sloped.
  Every other portal compiles to the same bytes. In the golden corpus the opening of `Portals` between the hall and
  the pit changes.

## Both triangles of a twisted sector of a floor or ceiling portal get a portal

- Issue: none (found by the portal oracle test, `PortalOracleTests`).
- Engines: all (TR1 to TR5, TRNG, the TRX targets and TombEngine).
- Cause: a sector of a floor or ceiling portal whose surface is one plane gets one portal plane; a twisted sector (its
  four corners not in one plane) gets the plane of each triangle the room connection opens. The test for "one plane"
  passed the corners to `SectorSurface.IsQuad2` in the wrong order, so it asked whether the two corners on positive X
  add up to the two on negative X. A twisted sector whose corners do (for example 2, 0, 2 and 0 clicks around it) was
  taken for one plane and got only one plane, through three of its corners (see below); at least one triangle lay
  on no portal. Where that plane rises above a triangle, the engines skip the portal for a camera between
  the two and clip the room beyond to the wrong rectangle. A sector that is one plane but slopes along X was taken
  for twisted; its two triangle planes are the same plane, so it compiled right.
- Fix: the portal code asks `SectorSurface.IsQuad`.
- What changes in existing levels: only floor and ceiling portals with a twisted sector whose corners on positive X add
  up to those on negative X. Such a sector used to get one portal, in the plane through its corners at negative X and
  Z, positive X and negative Z, and negative X and positive Z (the plane of its triangle at negative X and Z when the
  sector is split from positive X, negative Z to negative X, positive Z; of neither triangle when it is split the other
  way). With a full connection it now gets one portal per triangle; in TombEngine the joined quad can sit lower (floor)
  or higher (ceiling) if a triangle reaches further. With a connection that opens one triangle, the portal is moved,
  not added: it leaves the old plane, which may be the closed triangle's, for the open triangle's plane. Every other
  portal compiles to the same bytes. In the golden corpus one sector of `Portals` changes, in the classic versions.

## The parts of an animated frame that a group texturing tool spread over several faces are animated

- Issue: none; pull request [TombEngine/Tomb-Editor#1124](https://github.com/TombEngine/Tomb-Editor/pull/1124), "Fixed
  animated group textures not animating".
- Engines: all (TR1 to TR5, TRNG, the TRX targets and TombEngine).
- Cause: the group texturing tools spread one texture over several faces, so each face shows a part of it and names the
  whole texture as its parent area. The texture managers compared the corners of a face with the corners of whole
  frames only, so a face that shows a part of a frame was no animation and showed that frame for ever.
- Fix: when a face of a room matches no whole frame, its parent area is compared with the frames
  (`AnimatedTexturePart`). When it is one, the same part is cut out of every frame, and the parts make a sequence with
  the speed of the original set. The faces that show the same part share its sequence. All sequences of a set have the
  same number of frames and start together, so the faces play in step. Sets that scroll (UVRotate, river, half) and
  TombEngine videos have no parts, and an ordinary texture that shows the same pixels stays still.
- What changes in existing levels: only levels with a frame of an animation spread by a group tool. Each different part
  is one more animated sequence with its own texture infos, and in TombEngine one more small animated atlas, which holds
  the parts and not the whole frames. TRNG finds the settings of a part by its set and has room for 1024 sequences; the
  parts come after all other sequences, and the compiler warns when there are more. Every other level compiles to the same bytes; no golden
  changes.

## A turned part of an animated frame keeps its turn

- Issue: none (found by reading the code).
- Engines: all (TR1 to TR5, TRNG, the TRX targets and TombEngine).
- Cause: a face shares a texture info with faces that show the same area turned, and its vertices are turned to make up
  for it (`FaceCorners`). For a part of an animated frame, `TextureAnimations.FindPart` looked for the texture info with
  the corners already in their canonical order, from the top left one on, and not with those of the face. The match then
  said that nothing is turned, so the first vertex of the face always got the first corner of the texture info. A face
  whose texture starts at another corner showed the part turned. That is the usual case, because the texture map starts
  a selection at the lower left corner. The 3D view asks the same code, so "Animate textures and effects" showed the same fault.
- Fix: the part is still cut in the canonical order, but the lookup takes the corners of the face, as for whole frames.
- What changes in existing levels: only the order of the vertices of such faces (in TombEngine also what is computed
  from it, such as the tangents). The texture infos, the sequences and the pages are the same, because turned faces
  shared them before too. Two goldens change, `Animations.packing` and `ManyFaces.packing`, and only in the turn of the
  faces that show a part of a frame turned or mirrored.

## A picture at the edge of its image that is spread over several faces is not black

- Issue: none (seen in a TRNG level with animated textures).
- Engines: all (TR1 to TR5, TRNG, the TRX targets and TombEngine).
- Cause: the group texturing tools divide a texture by the number of faces and add the parts up again, and the parts of
  animated frames are weighed between the corners of their frame. A corner at the edge of an image can miss it by a
  rounding error, for example 832.00006 of 832 pixels. The classic packer then ignored the face with a warning, so it
  showed the first texture of the level. The TombEngine packer, and both packers for the parts of animated frames, took
  one more row or column of pixels, which the image does not have, and copied nothing.
- Fix: a corner that is less than 1/256 pixel away from a whole pixel is put onto it (`PixelSnap`), before the texture is
  checked and packed. That is one step of the texture coordinates in the classic formats.
- What changes in existing levels: faces that were black or showed a wrong texture show their part. Where such a corner
  lies inside of the image, its area takes one row or column less on the page. No golden changes.

## Triangles with a scrolling texture scroll everywhere, however their texture is turned

- Issue: none (found by reading the code).
- Engines: TR4, TR5 and TRNG.
- Cause: these engines scroll the texture of whole quads only, so a triangle becomes a quad with two equal corners. Only
  the front of the triangles of a room did. The back of a double-sided triangle, the triangles of merged statics and
  imported geometry, and those of objects with "Remap animated textures" got the texture info of a quad and stayed
  triangles, so the turn of four corners was read as one of three. And the fourth corner was always added behind the
  third one, which makes a quad only when the right angle of the texture is at the second corner. A triangle with a
  texture turned to another corner matched no frame and stood still.
- Fix: every triangle with such a texture info becomes a quad (`ClassicFaces.AddTriangle`), and the quad starts at the
  corner before the right angle (`FaceTexture.FirstQuadCorner`).
- What changes in existing levels: only triangles with a scrolling texture that were turned or stood still. One golden changes,
  `ScrollingAnimations.packing`: its turned triangles share the texture info of the quad. Not tried in a game yet.

## The water effects of a flip room follow the flip rooms around it

- Issue: [TombEngine/Tomb-Editor#964](https://github.com/TombEngine/Tomb-Editor/issues/964).
- Engines: all. The engines swap the whole room and show what the compiler stored in its vertices.
- Cause: `PortalInstance.AdjoiningRoom` always names the base room behind a portal. The compilers asked its type and its
  light effect also for a flip room, which is seen together with the flip rooms around it. A pool that a flip map fills
  had no reflection and no moving surface in the flip room above it, and one that a flip map empties kept both.
- Fix: `PortalNeighbors.RoomBehind` gives the flip room behind the portal when the room of the portal is a flip room of the
  same group. Where the engine flips all groups at once (TR1, TR2, TR3), the group does not matter.
- What stays: a room without a flip room has one set of vertices, so it shows the effect of the base state always. The
  room above the water needs a flip room too.
- What changes in existing levels: only flip rooms with a portal to a room whose flip room has another type, light effect
  or strength.

## Rooms that only touch keep their own light at a portal

- Issue: [TombEngine/Tomb-Editor#728](https://github.com/TombEngine/Tomb-Editor/issues/728).
- Engines: all. The colors of the vertices are in the level file.
- Cause: the compilers give the vertices that rooms share at a portal one color. They kept these colors by the place of
  the vertex in the level, so all rooms with a portal corner at one place shared a color, also rooms that no portal
  joins. A dark pair of rooms beside a bright pair got the light of the bright one at the common corner (in TR4 the
  brightness 4 became 23).
- Fix: `PortalShadeMatcher` first collects which vertices meet through a portal and joins them into groups
  (`JoinedVertices`); each group has a color of its own. Rooms that meet by way of another room are one group. Every
  flip map has groups of its own on top of those of the base state.
- What stays: how two colors are blended. The meetings are blended one after the other, so the shared color
  depends on the order of the rooms and is not the exact mean.
- What changes in existing levels: the color of vertices at portal corners where rooms meet that no portal joins there,
  also those of flip rooms. No golden changes.

## A lower square elsewhere in the room does not switch the water effects off

- Issue: [TombEngine/Tomb-Editor#975](https://github.com/TombEngine/Tomb-Editor/issues/975).
- Engines: all. The effects are flags or strengths of the vertices in the level file.
- Cause: to find the vertices on the surface of a floor or ceiling portal, the compilers compared the height of a vertex
  with the lowest or highest corner of the whole room. One lowered square anywhere in a hall moved that height away from
  the surface of the pool, and the hall lost its reflection, its mist and its moving vertices there.
- Fix: `PortalSurface` holds the planes of the open sectors of the portal, which `PortalBuilder` already works out for
  the portals of the level file. It is made once for each portal of a room.
- What changes in existing levels: vertices at a portal that is not at the lowest (floor) or highest (ceiling) height of
  its room get their reflection, mist and movement, and those of a surface on several levels or on a slope get them
  everywhere. The vertices that must stand still at a portal do so there too: the flag for no movement in TR2 and TR3,
  the locked vertices of Tomb Engine, and the edge of a glow or movement of the room. Vertices at the same height as the
  lowest square but not at the opening, for example around a portal whose two rooms do not touch, are no longer taken
  for the surface.
- The goldens of the levels Ceilings, DetachedHalves, Portals and Shading change for this reason: in the first three,
  vertices at the opening are locked now, and floor corners beside it are not; in Shading, the portal between hall and
  pool has no opening, so 9 vertices of each room lose the flag for no movement in TR2 and TR3.

## A room without faces keeps its lights

- Issue: [TombEngine/Tomb-Editor#799](https://github.com/TombEngine/Tomb-Editor/issues/799).
- Engines: TR4, TRNG and TombEngine. TR5, TR3 and TRX read the lights of a room whatever its vertices are.
- Cause: a room whose faces are all invisible was written with no vertex. TR4 sets the number of its lights to 0 then
  (`ProcessRoomData`), and TombEngine goes on to the next room before it reads them (`RendererCompatibility.cpp`).
- Fix: a room that has lights but no vertex gets one vertex that no face uses, in every engine. A vertex without a face
  is nothing new for the engines: every room sprite of the first games has one. TR4 gives it an empty normal, TombEngine
  has no bucket that names it.
- What changes in existing levels: only rooms without any drawn face, with at least one light that reaches moveables.

## Enemies follow the floors of the flip rooms after a flip map

- Issue: none (found by reading the code).
- Engines: all. The level file has the zones of the enemies twice, and the engines take the second set after a flip map
  (`ground_zone[zone][flip_status]` in TR4, `Zones[zone][FlipStatus]` in TombEngine). The flip itself swaps the
  contents of the two rooms and keeps their numbers (`FlipMap`, `FlipRooms`), so all portals lead to the flipped rooms.
- Cause: portals name the base room, and the generator read the floors of the base room behind a portal also for the
  second set. Only the room above water was read right. A box that is the same in both states also names the base room,
  so an overlap from it to a floor that the flip map moves was tested against the old floor.
- Fix: `PathfindingGenerator.InState` gives the version of a room for the state that is built, at every portal and at
  the start of the tests for an edge and a jump.
- What changes in existing levels: boxes, overlaps and zones of levels with flip rooms, where a flip room has another
  floor than its base room. No golden changes. The flip maps of all groups count as one state, as in the engines.

## Walls of a flip room lead to the flip room above

- Issue: none (found by reading the code).
- Engines: TR1 to TR5, TRNG and TRX for a wall under a ceiling portal, TombEngine for the corner of a room.
- Cause: a wall under a ceiling portal gets a door to the room above when the square above it is open, so that Lara can
  climb on (`GetDoor` in `GetFloor` and `GetHeight`, `control.cpp` of TR4). The sector in the corner of a TombEngine room
  gets the room behind the wall beside it (`SidePortalRoomNumber`). Both read the square in the base room of the
  portal, also for a flip room. After the flip map the engines have the flip rooms there (`FlipMap`, `FlipRooms`).
- Fix: `PortalNeighbors.RoomBehind` gives the room whose square is read. The number that is written stays the one of the
  base room, which the engines keep when they flip.
- What changes in existing levels: single wall sectors of flip rooms, where the flip room above or behind is open and its
  base room is not, or the other way round. No golden changes.

## The strongest glow is the strongest

- Issue: [TombEngine/Tomb-Editor#777](https://github.com/TombEngine/Tomb-Editor/issues/777).
- Engines: TR3, TR4, TR5 and TRNG. TombEngine reads the scheme of a room but does not use it.
- Cause: the water scheme of a room is a row of a table (`init_water_table`, `gamemain.cpp` of TR4, `init.cpp` of TR3).
  Rows 2, 3 and 4 shimmer by 64, 96 and 127, and the strengths 1 to 3 of glow and mist use them. Strength 4 took the
  next row, 5, which is the first one of the movement and shimmers by 31. Row 1 has the brightness -3 in an unsigned
  byte, so the engines add 253 and draw white. Glow left it out, but a room of strength 1 above water of strength 0
  got it (0 * 4 + 1).
- Fix: strength 4 writes row 8. It shimmers by 127 like row 4, and its brightness is 16 in place of 8. No row shimmers
  wider. Its sign is the other way round, which is half a turn later in the same wave; each row has its own random start
  for every vertex, so two rows never ran together. The movement of the row only acts on vertices with the flag for
  movement. The scheme 1 becomes 2.
- What changes in existing levels: rooms with glow or mist of strength 4 that do not lie above water, and rooms of
  strength 1 above water of strength 0. No golden changes.

## Rooms beside the horizon show the lens flare

- Issue: none (found by reading the code).
- Engines: TombEngine. Its only use of the flag 0x40 of a room (`ENV_FLAG_NOT_NEAR_SKYBOX`) is in `LensFlare.cpp`, which
  draws no lens flare of the sun while the camera is in such a room. The horizon itself does not depend on it.
- Cause: the flag is for rooms that neither have the horizon nor lie beside a room with it. The compiler asked the room of
  the portal, which is the room itself, instead of the room behind the portal.
- Fix: it asks `PortalNeighbors.RoomBehind`, so a flip room looks at the flip room beside it.
- What changes in existing levels: the flag 0x40 is gone from every room without the horizon that has a portal to a room
  with it. A level with a lens flare shows it there when nothing hides the sun.

## Merged statics keep their movement in TombEngine

- Issue: none (found by reading the code).
- Engines: TombEngine. The shader scales glow and movement separately (`DecodeGlow`, `DecodeMove` in
  `VertexEffects.hlsli`).
- Cause: the movement of the room was given to a vertex without a glow, where a vertex without a movement was meant
  (`SetEffects`). The vertices of a room itself were right, because the compiler sets the movement before the glow.
- Fix: the test asks for the movement.
- What changes in existing levels: merged statics whose vertices have a glow or a movement of their own, in rooms with the
  effects "Movement" or "Glow and movement", in quicksand and at water surfaces. No golden changes.

## Strong lights stay strong

- Issue: none (found by reading the code).
- Engines: TR1, TR2, TR4 and TRNG, also with TRX. TR3 has 32 bits for the intensity, TR5 keeps it apart.
- Cause: the intensity of a light is written as intensity * 8191 in an unsigned word, and the engines read a signed one
  (`Intensity` in `types.h` of TR4, `M_ReadShade` in `rooms.c` of TRX). Above 4 it turns negative. TR4 takes the absolute
  value (`ProcessRoomData`, `drawroom.cpp`), so 5 became 3 and 8 became 0.
- Fix: `ClassicFileFormat.MaxLightIntensity` ends the value at 32767, which is 4, where the engine reads a signed word.
- What changes in existing levels: lights with an intensity above 4, and only the light on moveables. The light on the
  faces of the rooms is computed by the compiler and stays.
- Beside it: the warning about too many dynamic lights no longer counts effect lights, which no level file has.

## An imported geometry with vertex colors keeps its hard color edges in the classic engines

- Issue: none; pull request [TombEngine/Tomb-Editor#1197](https://github.com/TombEngine/Tomb-Editor/pull/1197),
  "Preserve imported geometry normals when using Vertex Color lighting".
- Engines: TR1 to TR5, TRNG and the TRX targets. The TombEngine compiler compares the colors already.
- Cause: the importer gives the corners of the faces a vertex each, and the compiler joins those at one place again. It
  compared the place and the color field of the vertex, but an imported vertex has its light in the two light words and
  leaves the color field empty. All corners at one place took the light of the first one, so an edge between two vertex
  colors became a gradient.
- Fix: corners of a geometry that is lit by its vertex colors are joined only when their light is the same
  (`ImportedGeometryVertices`). The vertex count of a room in the editor follows the same rule. The other lighting models
  join the corners as before: calculated light differs wherever the normals do, and to keep those edges is what the
  "Force sharp edges" option is for.
- What changes in existing levels: only imported geometry with the lighting "Vertex colors" and more than one color at
  a place, or one that touches a vertex of the room with another light. Such a room has more vertices. Every other level
  compiles to the same bytes; no golden changes.

## An imported geometry keeps its hard and smooth edges in Tomb Engine

- Issue: [TombEngine/Tomb-Editor#1080](https://github.com/TombEngine/Tomb-Editor/issues/1080), "Normals on Imported Geometry
  break when the Lighting Mode is set to Vertex Color"; pull request
  [TombEngine/Tomb-Editor#1197](https://github.com/TombEngine/Tomb-Editor/pull/1197).
- Engines: TombEngine. The classic formats store no normals for rooms.
- Cause: the compiler makes the normal of a vertex from the faces that share it. It joined the corners of an imported
  geometry by their place and color, so an edge that is hard in the file became smooth where the color is the same, and
  a smooth surface became hard where two colors meet. "Force sharp edges" only makes every edge hard.
- Fix: corners are joined only when their normals in the file are the same too, and corners that differ only in their
  color take their normal from the faces of all of them (`TombEngineImportedGeometryVertices`).
  A file without normals says nothing about its edges, so its corners are joined by place and color as before. Assimp
  makes up flat normals for such a file; `AssimpFileNormals` tells them from normals that are in the file.
- What changes in existing levels: only imported geometry without "Force sharp edges" whose file has normals, with hard
  edges or with smooth surfaces of more than one vertex color. Its shading follows the file, and hard edges add vertices. Every other level
  compiles to the same bytes; no golden changes.
