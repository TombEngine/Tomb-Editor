# Detail geometry for Tomb Editor rooms: facts for dividing, sculpting and painting faces

**The plan is [geometry-plan.md](geometry-plan.md).** This was the first design sketch. The plan replaces its design; what is kept here
are the facts about the editor and TombEngine that the plan rests on, and the reasons for some choices.
Written from the code of Tomb Editor and TombEngine, with the classic logic checked against TRX (LostArtefacts).
Anything marked **(guess)** has not been checked in code. Line numbers are those of the time of writing.

## 1. Short answer

- **This is not a backend overhaul if detail is visual only.** TEN draws room meshes as arbitrary lists of polygons
  that are separate from collision. Collision, floor data, pathfinding and triggers stay one plane pair per sector.
  A detail layer that changes the rendered surface and leaves collision alone needs **no TEN engine change**. Another
  editor has shown this in the game ([freeform-geometry.md](freeform-geometry.md), section 14).
- **Making detail change collision would be the overhaul.** TEN collision is strictly two planes per sector surface.
  Pathfinding, triggers and Lara's movement logic all assume sectors.
- **Decals and z-fighting:** a layer drawn on exactly the same vertices does not z-fight in TEN, as long as it uses the
  same triangulation and is drawn after the base (section 8). An 8-unit offset decal only z-fights very far away, beyond
  roughly 60 sectors. Its real costs are parallax gaps at grazing angles and broken vertex wobble in "movement" rooms.

What the plan changed against the sketch:

| The sketch said | The plan says |
|---|---|
| Floors and ceilings only | walls too |
| Offsets up and down | in all three directions |
| Corners cannot be moved for looks | they can. The height tools still move the real corner |
| An edge takes the lower resolution of its two sides | edges are free, and the neighbor is cut to fit |
| No texture for a single cell | each cell can have its own |
| One texture info for each piece, to be checked | none in TombEngine |
| Paint as weights in the corners | masks of 128 points for each face, mixed into one picture |

## 2. What the code does today

### Tomb Editor / TombLib model

- `Sector` (`TombLib/TombLib.Data/LevelData/Sector.cs`) holds `Floor` and `Ceiling` as `SectorSurface` structs (four
  corner heights `XnZp/XpZp/XpZn/XnZn`, `DiagonalSplit`, `SplitDirectionToggled`;
  `SectorStructs/SectorSurface.cs`). It also holds `ExtraFloorSplits` and `ExtraCeilingSplits` (wall subdivisions, at
  most 8) and a `Dictionary<SectorFace, TextureArea>` of face textures (`Sector.cs:29-31`). Each surface is two
  triangles split along a diagonal.
- `SectorFace` (`SectorEnums/SectorFace.cs`) is an `enum : byte` with 99 named slots: wall parts by direction and
  vertical part, plus `Floor`, `Floor_Triangle2`, `Ceiling` and `Ceiling_Triangle2`. `SectorFaceIdentity`
  (`SectorStructs/SectorFaceIdentity.cs`) is a sector position plus a `SectorFace`.
- `RoomGeometry.Build` (`RoomGeometry.cs:48-92`) walks the sectors and emits flat, non-indexed triangle lists:
  `VertexPositions`, `VertexEditorUVs`, `VertexColors`, `TriangleTextureAreas` and `TriangleSectorInfo` (one
  `SectorFaceIdentity` per triangle). `VertexRangeLookup` (a `SortedList<SectorFaceIdentity, VertexRange>`) maps each
  face to its range, which is always 3 vertices (triangle) or 6 (quad). `Room.GetFaceShape` (`Room.cs:962`) infers the
  shape from that count. `GroupSharedVertices` groups vertices by exact position.
- Lighting is editor-side and per vertex: `RoomGeometry.Relight` (`RoomGeometry.cs:1300`) ray-traces every vertex
  against every static light, then averages the colours of vertices that share a position. Its cost grows with the
  vertex count.
- Picking: `RoomGeometry.RayIntersectsGeometry` tests boxes around blocks of 16 faces first, then the triangles in them.
- Editor rendering: `LevelRenderer` in `TombEditor.Core/Rendering` builds its vertex buffer straight from `RoomGeometry`,
  with selection tint per triangle from `TriangleSectorInfo`.
- Undo: `GeometryUndoInstance` (`TombEditor/Undo.cs:464`) clones every `Sector` of the room and restores them with
  `ReplaceGeometry`, then rebuilds the room and its portal neighbours. `RoomStructureUndoInstance` covers
  split/merge/crop/rotate. Rotating and mirroring sectors goes through `Sector.Transform` (`Sector.cs:333`).
- PRJ2 (`IO/Prj2Writer.cs:450-522`): each sector is a `TeS` chunk with small byte-id sub-chunks: properties (0),
  floor (7), ceiling (8), extra splits (9, 10) and per-face textures (16, 17, 18, keyed by the face number as LEB128).
  The loader skips unknown chunks and sets `Level.Settings.HasUnknownData`, and the editor warns before saving such a
  file (`LevelFileServices`). The loader casts face numbers with no check
  (`(SectorFace)LEB128.ReadLong`, `Prj2Loader.cs:988`).
- Free meshes in rooms: the classic and TEN compilers always merge `ImportedGeometryInstance` into the room polygons
  (TEN: `Compilers/TombEngine/Rooms.cs:558-700`). They offer lighting models (vertex colours, room lights, tint), sharp
  edges and alpha test. Statics can be auto-merged through `LevelSettings.AutoStaticMeshMerges`
  (`Rooms.cs:415`). There is no per-object "merge" switch, because merging always happens. None of it adds collision.
  Today a builder can already sculpt by exporting the room (`GeometryIO/RoomGeometryExporter.cs`), sculpting it in
  Blender, importing it as geometry and making the base faces invisible.

### TEN level compiler (`TombLib/TombLib.Compilers/LevelData/Compilers/TombEngine`)

- Room polygons (`Rooms.cs:291-413`): for each sector face with a texture, the compiler takes the face's
  `VertexRangeLookup` range, branches on `FaceShape.Quad` or `FaceShape.Triangle`, and emits `TombEnginePolygon`
  quads and triangles. `GetOrAddVertex` (`Rooms.cs:917`) removes duplicate vertices.
- Collision: per sector, `FloorCollision`/`CeilingCollision` with two planes and portals (`Rooms.cs:1026`,
  `FloorData.cs`), built from the `Sector` corner heights. Pathfinding (`Pathfinding*.cs`) and triggers are sector
  based.
- Limits (`TombLib/TombLib/Catalogs/Engines/*/Limits.xml`): TEN has `RoomVertexCount`, `RoomFaceCount` and `TexInfos`
  all at `int.MaxValue`. TR1-TR5 have `RoomFaceCount` 2800 per room, `TexInfos` 1800 (TR1) or 32767 (TR4/5), and
  `RoomVertexCount` 65536.

### TombEngine runtime

- Rooms (`Specific/level.cpp:960-1182`) load as indexed vertices (`positions`, `colors` as Vector3, `effects`) plus
  buckets of polygons. A bucket is a texture, blend mode, material and animated flag; a polygon is a quad or triangle
  with its own UVs, normals and tangents. Any triangle soup is accepted.
- Collision (`Game/collision/floordata.h`, glossary at the top): "Surface: Floor or ceiling consisting of two
  triangles ... Only 2 per surface can exist." Each sector carries two planes per surface plus portal room numbers.
  `RoomData::GenerateCollisionMesh` (`Game/room.cpp:81`) builds the line-of-sight mesh *from the sector planes*, not
  from the render polygons. **Render polygons and collision are fully independent.** Render geometry without collision
  is normal: merged imported geometry is exactly that.
- Lighting: baked vertex colour from the editor (`room.colors`), plus per-pixel dynamic room lights, shadows, SSAO and
  normal maps in `Shaders/Rooms.hlsl`. The renderer forces vertex alpha to 1.0
  (`Renderer/RendererCompatibility.cpp:480`), and the level file has no vertex alpha. Normals for room vertices are
  smoothed by shared position in the compiler (`NormalHelpers`).
- Vertex effects: `Move` and `Glow` wobble (`Shaders/VertexEffects.hlsli`). The phase hash comes from the *vertex
  position* (`RendererCompatibility.cpp:484-490`), and the effect strength comes from the room vertex index.
- Depth and ordering: covered in section 8.

### Classic engines (brief)

- TR1-TR5 and TRNG also render arbitrary room face lists (TRX `src/trx/game/rooms/types.h:191-201`: `ROOM_MESH` with
  int16 vertex and face counts) and also take collision from per-sector floor data. Visual-only detail is therefore
  possible in principle. In practice three things block it: Tomb Editor's own budget of about 2800 faces per room (an
  8x8 patch alone is 128 triangles), the object-texture limits (1800 in TR1), and the lack of true alpha blending for
  painted layers (only additive or semi-transparent). The classic engines' depth handling was not checked
  **(guess: older D3D and software paths have less depth precision, so only same-vertex layers would be safe)**.
- Recommendation: TEN only at first. For classic engines the commands refuse with a clear message (the agent rule
  "Engine support stated"), and the compiler falls back to the flat base faces with a warning. TRX and TR4 could come
  later with a strict face budget.

## 3. Where the real difficulty is

| Concern | Visual-only detail (recommended) | Detail that changes collision |
|---|---|---|
| Rendering | TEN: no change | no change |
| Collision / floor data | unchanged: sector planes | TEN engine rewrite of point collision, slopes, ledges, climb tests |
| Pathfinding (boxes, overlaps, zones) | unchanged | must change with it |
| Triggers, sector flags, portals | unchanged | unchanged, but no longer match what the player sees |
| Lara's feet vs. visible floor | mismatch, bounded by an offset limit and checked | exact |
| Seams with walls and neighbours | stitching in the editor generator (section 6) | same |
| Lighting | more vertices: finer light, slower relight | same |

The visual-only cost is the gap between what is drawn and what is solid. How it is kept small (a tint, "Fit sector to
shape", advice): [geometry-plan.md](geometry-plan.md), section 8.

## 4. Alternatives that were weighed

- **A. Detail in the sector.** Chosen. It travels with the sector through copying, turning, resizing and undo.
- **B. One lattice of points for the whole room.** Shared edges come for free, but every operation on rooms (resize,
  split, merge, crop, rotate, mirror, copy and paste, undo) would have to learn to transform it. Rejected for cost.
- **C. A free mesh in the editor**, an imported model stored in the `.prj2` with tools to sculpt and paint it. Any shape,
  and the way into the compiler exists. But it has no link to the sectors: nothing is stitched, and nothing follows when
  a sector changes.
- **D. Full mesh rooms with mesh collision.** Engine overhaul (section 3).
- **E. Nothing new:** export the room, sculpt in Blender, import it as geometry and make the faces below invisible. It
  works today, but the result cannot be edited inside Tomb Editor and does not follow the sectors.

## 5. Why `SectorFace` does not grow

What is stored, and under which name: [geometry-plan.md](geometry-plan.md), sections 3 and 4. `SectorFace` and
`SectorFaceIdentity` stay unchanged, and cells never become values of the enum:

- `SectorFace` names a finite set of slots with a meaning: which wall part, which direction, floor or ceiling triangle.
  Extension methods and switches in many files rely on it (`IsWall`, the vertical parts, loops up to `SectorFace.Count`).
  Cells are data, not names.
- Size: 8 x 8 cells x 2 triangles x 2 surfaces are 256 pieces per sector. An entry for each in the texture dictionary and
  in the sorted face list would cost memory, file size and time.
- Compatibility: the `.prj2` holds the face number, and the loader casts it without a check. An older editor would load
  new numbers **silently** as wrong faces. A new chunk is skipped and flagged (`HasUnknownData`), so the user is warned
  before saving.

## 6. T-junctions

How edges are kept closed: [geometry-plan.md](geometry-plan.md), section 5. The seam check finds T-junctions on vertical lines at the corners of
sectors only, inside a room and across portals. It has to learn points on any edge, and points that were moved.

## 7. Compiler and engine changes

### 7.1 Merging of vertices

The merge of vertices by hash alone, which could join two different corners, is fixed
(`Compilers/Geometry/TombEngineRoomVertexComparer.cs`).

### 7.2 TEN compiler

- Pieces of a face keep its texture info, see [freeform-geometry.md](freeform-geometry.md), section 5.2.
- Vertex effects (water movement and glow) are given per vertex by its position. A moved point has to use the place where it was
  before, or it no longer counts as "on the portal".
- Engines without divided faces compile the plain faces, with a message for each room.

### 7.3 TEN engine

- **Dividing, sculpting and painting: none.**
- Optional: **vertex alpha for room vertices**, for soft painted blends without baking textures. That means
  `colors` becomes Vector4 in the level format (or a separate alpha stream), the renderer stops forcing alpha to 1.0
  (`RendererCompatibility.cpp:480`), and `Rooms.hlsl` multiplies the output alpha by `input.Color.w` for the
  alpha-blend buckets. This is a level-format change, coordinated with the compiler, and is small to moderate in the
  TEN repository **(guess at size)**. A real splat shader (several textures blended per pixel in one draw) would look
  better but is a larger renderer feature. Leave it to the TEN team.

## 8. Decals and z-fighting: what TEN actually does

Facts from the TEN source:

- Main depth buffer: `DXGI_FORMAT_D32_FLOAT` (`RendererInit.cpp:314`), standard Z (cleared to 1.0), near plane 32,
  far plane by default 102400 (`RendererHelper.cpp:459`, `RendererEnums.h:54`).
- Depth states come from DirectXTK `CommonStates` (`DX11GraphicsDevice.cpp:188-201`, `:594`). Both `DepthDefault`
  (write) and `DepthRead` compare with `LESS_EQUAL`. No rasterizer state sets a depth bias
  (`DX11GraphicsDevice.cpp:699-723`).
- Frame order (`RendererDraw.cpp:2345-2372`): a G-buffer pass fills depth first. The opaque pass then *draws the same
  geometry again* against that depth with `LESS_EQUAL`, with identical vertex maths in `GBuffer.hlsl` and
  `Rooms.hlsl` (`Move`/`Wibble`). After that come additive, distortion, and finally sorted transparent faces.
  Opaque and alpha-test write depth; every other blend mode only reads it (`Renderer.cpp:324-334`). Alpha-blend room
  buckets are drawn in the sorted transparent pass (`Renderer.h:626`, `RendererHelper.cpp:70-85`).
- Room vertices are removed as duplicates by position in the compiler, and the wobble phase hash comes from the
  position, so an overlay on the same positions moves exactly with its base.

**Painted layer on exactly the same vertices: no z-fighting, by construction.** The engine already depends on
identical inputs giving identical depth: the opaque pass passes its `LESS_EQUAL` test against the G-buffer's depth.
Conditions:

1. Same vertices and the same triangulation. A TEN quad is drawn as (0,1,3) and (2,3,1)
   (`RendererCompatibility.cpp:500-505`), so an overlay quad must use the same four vertices in the same order, or the
   overlay should be emitted as the same triangles. A rotated vertex order inside a triangle is very likely fine on
   real hardware but is not strictly guaranteed by the D3D rules **(guess)**. Emitting the same order is cheap, so do
   that.
2. Drawn after the base. At equal depth, `LESS_EQUAL` lets the last drawn win. Alpha-blend overlays are drawn in the
   transparent pass, so always after the opaque base. That is the recommended mode. Opaque or alpha-test overlays
   share a pass with the base, so the compiler must write their buckets after the base buckets; the renderer keeps
   bucket order within a room **(read from the draw loop; check in a test level)**.
3. In the same room's mesh, so the effects and colour come from the same room vertex.

**Decal offset by about 8 units:** with D32F, standard Z and near 32, the depth step at view distance z is about
z^2 / (32 * 2^24) world units: about 0.2 at 10 sectors, 3 at 40 sectors, and 8 at about 64 sectors. An 8-unit offset is
therefore safe from z-fighting at normal distances. It shows problems elsewhere:

- visible gaps and "floating" at grazing angles and where the decal crosses an edge;
- its vertices get a different position hash, so in rooms with water movement or glow they wobble out of phase with
  the floor;
- it is lit at different positions.

Offset decals remain the right tool over geometry whose vertices you do not control, such as imported geometry or
statics. For layers painted on detail patches, use the same vertices. The editor's preview also uses `LessEqual`, so
it behaves the same way if the overlays are drawn after the base.

## 9. Texturing, painting, tools and commands

Moved to the plan: painting is in [geometry-plan.md](geometry-plan.md), section 7, the tools and the commands in section 8, the steps in section 10. Textures for
single cells are in [face-overlays.md](face-overlays.md), "Finer faces".

## 10. Owner notes (2026-12-20)

- **Approach:** no big-bang refactor. Clean up the geometry foundations (the geometry builder and its neighbour
  detection) as the first phase of this work, then build the detail layer on them.
- **Memory:** a big level can use about 2.5 GB today. Builders report that loaded sounds and the copies of textures may
  be the main cost; this is not profiled yet. Profile a large level on Windows (sounds, textures, geometry, undo,
  render buffers) before any streaming design; face identities are not the cost (an identity is computed from where a
  face lives, not stored per face).
- **Collision:** the owner has seen a level with subdivided floors whose collision the engine handled fully, with no
  baking in the editor. Find out which TombEngine version or branch that was before relying on "corners are the
  collision": the source checked here (v2.0.2) builds collision from sector planes, with a per-room collision mesh
  (`RoomData::GenerateCollisionMesh`, `Physics/Objects/CollisionMesh`) used for line of sight. Collision with the
  detail mesh itself is wanted in the future if the engine supports it.
- **Attractors:** TombEngine has attractors in progress (commented out in `Objects/Generic/Object/BridgeObject.h`,
  "Uncomment when attractors are complete"). Baking attractors (grabbable ledges) for detailed geometry in the editor
  is a separate later item.
- **Bug fixed first:** the TombEngine compiler's vertex merge by hash alone (item BUG-01).
