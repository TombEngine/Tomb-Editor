# Detail geometry for Tomb Editor rooms: subdivision, sculpting, texture painting (design sketch)

Status: roadmap sketch, not an implementation plan; it comes after the agent work of [agents.md](agents.md).
TombEngine (TEN) first. Written from the code of Tomb Editor and TombEngine, with the classic logic checked against
TRX (LostArtefacts). The published fork was not read, so nothing here comes from it or depends on it.
Anything marked **(guess)** has not been checked in code.
Brushes, splits, animated textures on cut faces and painting are continued in
[freeform-geometry.md](freeform-geometry.md); its section 8 lists what is outdated here.

## 1. Short answer

- **This is not a backend overhaul if detail is visual only.** TEN draws room meshes as arbitrary lists of polygons
  that are separate from collision. Collision, floor data, pathfinding and triggers stay one plane pair per sector.
  Tomb Editor already puts free meshes into the room mesh: every `ImportedGeometryInstance` is merged into the room's
  polygons at compile time. A detail layer that sits on the sector grid, changes the rendered surface and leaves
  collision alone needs **no TEN engine change**. The work is in the editor (data model, geometry generation, tools,
  undo, PRJ2) and in a new path in the TEN room compiler.
- **Making detail change collision would be the overhaul.** TEN collision is strictly two planes per sector surface.
  The engine has no triangle-mesh floor collision for rooms, and pathfinding, triggers and Lara's movement logic all
  assume sectors. This sketch recommends against it. Instead, the sector corners stay the collision. Grabbing a corner edits the
  sector height, which moves collision and visuals together. Grabbing an inner vertex moves the visuals only, within a
  bounded and checked offset.
- **Recommended scope:** a per-sector *surface detail patch* for floors and ceilings (2×2, 4×4 or 8×8 cells), stored on
  the `Sector` as offsets from the sector's own surface. Edges are stitched so the build never makes a T-junction: an
  edge that borders a wall, a step, a portal or a coarser neighbour stays at the coarse resolution. Texturing keeps
  the sector's existing face texture, stretched over the patch. Painted layers are overlay triangles on exactly the
  same vertices.
- **Decals and z-fighting:** a layer drawn on exactly the same vertices does not z-fight in TEN, as long as it uses the
  same triangulation and is drawn after the base. TEN already relies on identical vertices giving identical depth (§8).
  An 8-unit offset decal only z-fights very far away, beyond roughly 60 sectors. Its real costs are parallax gaps at
  grazing angles and broken vertex wobble in "movement" rooms.
- **Rough effort:** 12–18 agent sessions over phases 0–5 (§11). One small compiler bug should be fixed first, because
  more vertices make it more likely to show (§7.1).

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
- Picking: `RoomGeometry.RayIntersectsGeometry` (`RoomGeometry.cs:1353`) tests every triangle by brute force.
  `Panel3DPicking.cs:246` calls it.
- Editor rendering: `Dx11RenderingDrawingRoom.cs` builds its vertex buffer straight from `RoomGeometry`, with selection
  tint per triangle from `TriangleSectorInfo`. Depth uses `LessEqual` (`Dx11RenderingDevice.cs:156`).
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
  all at `int.MaxValue`. TR1–TR5 have `RoomFaceCount` 2800 per room, `TexInfos` 1800 (TR1) or 32767 (TR4/5), and
  `RoomVertexCount` 65536.

### TombEngine runtime

- Rooms (`Specific/level.cpp:960-1182`) load as indexed vertices (`positions`, `colors` as Vector3, `effects`) plus
  buckets of polygons. A bucket is a texture, blend mode, material and animated flag; a polygon is a quad or triangle
  with its own UVs, normals and tangents. Any triangle soup is accepted.
- Collision (`Game/collision/floordata.h`, glossary at the top): "Surface: Floor or ceiling consisting of two
  triangles … Only 2 per surface can exist." Each sector carries two planes per surface plus portal room numbers.
  `RoomData::GenerateCollisionMesh` (`Game/room.cpp:81`) builds the line-of-sight mesh *from the sector planes*, not
  from the render polygons. **Render polygons and collision are fully independent.** Render geometry without collision
  is normal: merged imported geometry is exactly that.
- Lighting: baked vertex colour from the editor (`room.colors`), plus per-pixel dynamic room lights, shadows, SSAO and
  normal maps in `Shaders/Rooms.hlsl`. The renderer forces vertex alpha to 1.0
  (`Renderer/RendererCompatibility.cpp:480`), and the level file has no vertex alpha. Normals for room vertices are
  smoothed by shared position in the compiler (`NormalHelpers`).
- Vertex effects: `Move` and `Glow` wobble (`Shaders/VertexEffects.hlsli`). The phase hash comes from the *vertex
  position* (`RendererCompatibility.cpp:484-490`), and the effect strength comes from the room vertex index.
- Depth and ordering: covered in §8.

### Classic engines (brief)

- TR1–TR5 and TRNG also render arbitrary room face lists (TRX `src/trx/game/rooms/types.h:191-201`: `ROOM_MESH` with
  int16 vertex and face counts) and also take collision from per-sector floor data. Visual-only detail is therefore
  possible in principle. In practice three things block it: Tomb Editor's own budget of about 2800 faces per room (an
  8×8 patch alone is 128 triangles), the object-texture limits (1800 in TR1), and the lack of true alpha blending for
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
| Seams with walls and neighbours | stitching in the editor generator (§6) | same |
| Lighting | more vertices: finer light, slower relight | same |

The visual-only cost is the gap between what is drawn and what is solid. It is controlled in three ways:

1. Corners are collision. Dragging a patch corner edits the sector corner height, as the existing height tools do.
   Only inner vertices are "visual offsets".
2. Offsets have a soft limit per surface, e.g. ±64 units on walkable floors **(guess: needs a play test; a click is
   256 units)**. A level check (AG-17) and a viewport tint show where the visible surface strays from collision.
3. A "fit sector to detail" command sets the four corner heights to the best plane through the patch. This keeps
   collision close to big sculpted shapes without any engine change.

## 4. Recommended scope and alternatives

**Recommended: A. Per-sector surface detail patch (TEN, floors and ceilings).**

- Each floor or ceiling of a normal floor sector can have a patch of 2×2, 4×4 or 8×8 cells (128 units per cell at
  8×8). Each vertex stores a vertical offset in world units, relative to the sector's own two-triangle surface. The
  cell diagonals follow the sector's split direction, so a patch with all offsets at zero is exactly the base surface.
  When the user raises the sector or flips its split with the existing tools, the detail follows.
- Edges are stitched (§6). The neighbours' geometry and all walls stay untouched, so the existing generator is
  unchanged for every sector without detail.
- Texture: the sector's existing `Floor`/`Floor_Triangle2` (or ceiling) `TextureArea` is spread over the patch by
  barycentric interpolation inside each base triangle. All existing texturing tools keep working on the sector as a
  whole.
- Painted layers on the same vertices come later (phase 3).
- Not included: wall detail, diagonal-split sectors, floor and ceiling portal sectors, and water surfaces. Wall and rock
  detail stays an imported-geometry job (Blender).

**Alternatives**

- **B. Room-level detail lattice** (one vertex grid for the whole room surface). Shared edges come for free, but every
  room-structure operation (resize, split, merge, crop, rotate, mirror, copy and paste of sectors, the undo snapshots)
  would have to learn to transform it. Option A puts the data on `Sector`, so it travels through `Sector.Clone`,
  `Sector.Transform`, `ReplaceGeometry`, the clipboard and `GeometryUndoInstance` with local changes. **Rejected for
  cost.**
- **C. Editor-native free mesh** ("detail mesh object", an imported geometry stored in the PRJ2 instead of a file,
  with sculpt and paint tools). Any topology, walls included, and the compiler merge path already exists. It has no
  link to the sector grid, though: no stitching, no corner-is-collision rule, no automatic follow when sectors change.
  It would be a smaller first step **only** if the owner wants "sculpt anything". It makes a good later companion to
  A for walls.
- **D. Full mesh rooms with mesh collision.** Engine overhaul (§3). Not now.
- **E. Do nothing new:** document the existing route (export the room, sculpt in Blender, import as geometry, make the
  base faces invisible). It costs nothing and works today, but the result is not editable inside Tomb Editor and does
  not follow sector edits.

## 5. Data model, face identity and PRJ2

### 5.1 Model

```csharp
// TombLib/TombLib.Data/LevelData/SectorStructs/SurfaceDetail.cs (new)
public sealed class SurfaceDetail            // null on the Sector = no detail (today's geometry)
{
    public byte Level;                        // 1, 2, 3 -> 2, 4, 8 cells per side
    public short[] Offsets;                   // (n+1)^2 vertical offsets in world units, row-major, relative to the base surface
    public List<PaintLayerWeights> Paint;     // phase 3: (layer index, byte[(n+1)^2] weights)
    public SurfaceDetail Clone();
    public void Transform(RectTransformation t); // index permutation for rotation and mirror
}
// Sector: public SurfaceDetail FloorDetail; public SurfaceDetail CeilingDetail;
// Room or LevelSettings: List<PaintLayer> (TextureArea tile, world-projected tiling scale, blend mode)
```

- Edge values are stored on both sectors that share the edge. At build time the shared value is resolved once, as
  the average of the two owners, so the two sides cannot crack even after a paste or a rotation. The tools write both
  copies.
- `Sector.Clone`, `Sector.Transform` and `Sector.ReplaceGeometry` copy and transform the detail. Paste, undo, room
  split and resize, and rotate and mirror then work without new code paths. Memory is at most 81 shorts per surface.

### 5.2 Face identity: keep `SectorFace` as it is

The owner asked whether subdivision means widening the `byte` enum and bit-packing more into it. **No.** Keep
`SectorFace` and `SectorFaceIdentity` unchanged for the base sector faces. Address the detail sub-faces with their own
small composite identity, which is computed and never stored as a key. This confirms the coordinator's working
assumption, with one refinement: the detail data is stored per sector (below), not as a separate per-face table.

Why not widen it to `ushort`:

- `SectorFace` names a finite set of semantic slots: which wall part, which direction, floor or ceiling triangle.
  Extension methods and switches in many files rely on that meaning (`IsWall`, the vertical part mappings, loops up to
  `SectorFace.Count`). Grid cells are data, not names. Packed values would need a filter at every switch, and every
  `Count` loop would either skip them or break.
- Size: 8×8 cells × 2 triangles × 2 surfaces is 256 sub-faces per sector. Making each one a texture-dictionary entry
  on `Sector` and a `SortedList` entry in `VertexRangeLookup` would inflate memory, PRJ2 size and the insertion cost
  of the sorted list.
- Compatibility: PRJ2 writes the face number as LEB128 and the loader casts it with no check
  (`Prj2Loader.cs:988`). An older editor would load the packed numbers *silently* as wrong faces. A new sub-chunk is
  skipped and flagged through `HasUnknownData`, so the user is warned before saving.

What to do instead:

- The base faces `Floor` and `Floor_Triangle2` (and the ceiling pair) stay the owners of a patch. Each keeps its
  `TextureArea` and its `VertexRangeLookup` entry. The range now covers all sub-triangles of that base triangle, a
  multiple of 3 that is neither 3 nor 6. Selection, texturing by sector and `TriangleSectorInfo` keep working.
- Add `FaceShape.Detail`, returned by `Room.GetFaceShape` when the sector surface has detail. Its consumers need an
  explicit branch: about 27 call sites in 7 files (the edits of the editor, `Room.cs`, `Sector.cs`, `Level.cs`,
  `RoomGeometryExporter.cs`, `Compilers/Rooms.cs`, `Compilers/TombEngine/Rooms.cs`), plus
  `RoomGeometry.UpdateFaceTexture`.
- `readonly record struct DetailFaceIdentity(SectorFaceIdentity Base, byte Column, byte Row, byte Triangle)` names one
  sub-triangle. It is computed from the triangle's offset inside the base range (its cell and its triangle), for
  picking, brush hits and agent answers. `RayIntersectsGeometry` returns it, plus the nearest patch vertex, through
  an optional field of `IntersectionInfo`.

### 5.3 PRJ2

New sub-chunks inside the sector chunk `TeS`, next to 7–10. The ids are free byte values to pick from the gaps in
`Prj2Chunks.cs`, and they must also be added to `Prj2Chunks.ChunkList`.

- `SectorFloorDetail` / `SectorCeilingDetail`: level as LEB128, then (n+1)² offsets as zig-zag LEB128. Written only
  when the patch exists.
- `SectorFloorPaint` / `SectorCeilingPaint` (phase 3): a layer index, then (n+1)² weight bytes, repeated per layer
  used.
- At room or level-settings level: a `TePaintLayers` chunk (texture index, tile rectangle, tiling scale, blend mode).

Older editors skip these chunks and warn about unknown data before saving, so the format needs no version bump.
Round-trip tests go into the existing PRJ2 characterization (`Tests/Shared/Characterization/LevelTextDump.cs`).

## 6. Geometry generation, stitching and T-junctions

**Rule: the resolution of an edge is the lower of its two sides.** The coarse side counts as level 0 (corners only)
when the edge borders a sector without detail, a wall, a step (the base surfaces do not meet), a diagonal-split
sector, a wall portal into another room, or the room border.

- Interior cells use the patch's own resolution. Cells along a coarser edge are fan-triangulated to that edge's
  vertices (classic geomipmap stitching). The patch vertices dropped on that edge are treated as having zero offset.
  The tools show them locked.
- Result: **no vertex ever lies inside another face's edge.** The neighbouring sector, the walls (whose bottom edge
  runs corner to corner) and the adjoining room are all built exactly as today. So no T-junction in the AG-27 sense
  appears, within a room or across portals, and the portal shading of the compilers (`PortalShadeMatcher`) sees only corner vertices on portal
  edges, as today.
- Two detail sectors with the same level and a meeting surface share their full edge, with the averaged offsets of
  §5.1.
- The patch triangulation follows `SectorSurface.SplitDirectionIsXEqualsZ`, so a patch with zero offsets matches the
  base exactly and the collision triangles keep the same fold.
- Vertex positions are integers (1024 / 8 = 128) plus integer offsets. This matters for the duplicate removal in the
  compilers and for exact matching in `GroupSharedVertices`.
- **Lighting:** with no T-junctions, the light has no jumps or cracks. One visible difference remains and is not a
  bug: a detailed sector samples the light 64 times finer than its flat neighbour, so a light pool can look sharper on
  one side. Relighting cost grows with vertex count. Brush strokes must defer the relight until the stroke ends,
  possibly in the background, instead of relighting on each mouse move (`Editor.ShouldRelight` path).
- AG-27 (the seam check) should run on the new generator in its tests, to prove the rule holds.

## 7. Compiler and engine changes

### 7.1 Prerequisite fix (pre-existing bug, low cost)

The TEN compiler's `GetOrAddVertex` keys a `Dictionary<int,int>` by `TombEngineVertex.GetHashCode()`, which is
`HashCode.Combine` of the truncated position (`Compilers/TombEngine/Rooms.cs:928`, `Structs.cs:181`). It never checks
equality, so two different positions with the same 32-bit hash are merged into one vertex. `HashCode` is also seeded
per process, so this changes from one compile to the next. The chance per room is about n²/2³³: about 0.3% at 5,000
vertices and about 25% at 50,000. Subdivision makes it likely. Fix: key by the integer position (or by the vertex
itself, with equality). This is worth doing on its own merits.

### 7.2 TEN compiler (phase 1)

- In the room loop, add a branch for `FaceShape.Detail`: emit the base face's sub-triangles as `CreateTombEnginePolygon3`
  (or quads where a cell is planar). Use the interpolated UVs, the same `TextureDestination.RoomOrAggressive` and the
  same blend and material handling. Many small UV triangles inside one tile should be handled by
  `TombEngineTexInfoManager`, since TEN polygons carry their own UVs **(guess: check atlas packing time and dedupe
  with a large test room)**.
- Vertex effects (water movement and glow) are assigned per vertex as today, so detail vertices wobble consistently.
- Classic compilers: on a detail surface, fall back to the base two triangles and warn once per room.

### 7.3 TEN engine

- **Phases 1–3: none.**
- Optional, phase 4: **vertex alpha for room vertices**, for soft painted blends without baking textures. That means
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
z²·2⁻²⁴/32 world units: about 0.2 at 10 sectors, 3 at 40 sectors, and 8 at about 64 sectors. An 8-unit offset is
therefore safe from z-fighting at normal distances. It shows problems elsewhere:

- visible gaps and "floating" at grazing angles and where the decal crosses an edge;
- its vertices get a different position hash, so in rooms with water movement or glow they wobble out of phase with
  the floor;
- it is lit at different positions.

Offset decals remain the right tool over geometry whose vertices you do not control, such as imported geometry or
statics. For layers painted on detail patches, use the same vertices. The editor's preview also uses `LessEqual`, so
it behaves the same way if the overlays are drawn after the base.

## 9. Texturing and painting

- **Changed since:** single cells can have their own texture, see [face-overlays.md](face-overlays.md), "Finer faces".
- **Base texture:** one `TextureArea` per base triangle, interpolated over the patch, as today. No per-cell UV editing:
  that is where "awkward UVs" come from, and the sector stays the unit of texturing. Strong offsets stretch the
  texture. This is acceptable for moderate offsets, and the deviation tint (§10) makes it visible.
- **Paint layers (phase 3):** a palette of layer textures for the level or room. Each layer has a tile and a
  world-projected tiling: UVs from the X/Z position, one repeat per 1, 2 or 4 sectors, aligned to cell boundaries so no
  triangle crosses a wrap in the atlas. A brush writes per-vertex weights. For each cell that has a non-zero weight,
  the compiler emits overlay triangles on the same vertices (§8).
  - Without the engine change, weights are thresholded per cell, so edges are hard. Soft edges must come from the
    layer texture's own alpha, for example "transition" tiles.
  - With TEN vertex alpha (phase 4), the weights become vertex alpha and give soft blends.
  - Baking each painted sector into a unique generated texture is a further option. It looks good but costs atlas
    memory (about 256 KB per painted sector at 256², uncompressed) and loses tiling and material maps. Not
    recommended.
- **Classic engines:** no paint layers (no alpha blend, low texture limits).

## 10. Editor tools and undo

- **Subdivide or clear** on the selected sectors and surface (floor or ceiling), with a level. Button and command.
- **Sculpt brush** with modes raise, lower, smooth, flatten and noise; radius in world units and strength. Its UX
  reuses the existing height tools (`EditorToolType` Shovel, Smooth, Flatten, Terrain in `EditorState.cs:13`): on a
  sector with detail they work at patch resolution, otherwise as today.
- **Grab vertex:** the pick finds the nearest patch vertex (§5.2) and a vertical drag moves it. A corner vertex edits
  the sector corner (collision); an inner vertex edits the offset. Locked vertices (stitched edges) are shown and
  refused.
- **Paint brush:** choose a layer, then paint or erase weights.
- **Viewport overlays:**
  - a patch wireframe;
  - a "detail deviation" tint (how far the visible surface is from collision), drawn the same per-face way as "Draw
    illegal slopes";
  - the AG-27 seam tint.
- **Undo:** `GeometryUndoInstance` already clones the room's sectors, so it covers detail once `Sector.Clone` copies
  it. One brush stroke is one undo step: capture on mouse down, push on mouse up. Snapshots of large rooms are bigger
  but still small (at most about 2 × 81 shorts per sector).
- **Performance:**
  - Picking is brute force over all triangles. Add per-sector bounds or a simple grid before brushes call it on every
    mouse move.
  - Rebuild only the touched room and neighbours during a stroke, and relight at the end of the stroke.
  - Cap the levels or warn on very large detailed areas. Rough figure **(guess)**: a 20×20 floor at 8×8 is 51,200
    triangles.

## 11. Fit with the agent / MCP work (`docs/agents.md`)

The design is built to be addressable by id and to answer in text, as the agent rules require:

- `detail.setLevel(room, area, surface, level)`, `detail.clear(...)`.
- `detail.get(room, sector, surface)` answers the offset grid in world units, which vertices are locked, and the
  deviation from collision. It is paged over areas.
- `detail.setOffsets(room, sector, surface, grid)` sets exact values.
  `detail.sculpt(room, center (world), radius, amount, mode)` and `detail.paint(room, layer, center, radius, weight)`
  are brush strokes with the same maths as the UI. Each command is one undo step and answers what changed.
- `detail.layers.*` covers the paint palette. All commands refuse on non-TEN levels, with an answer that says so.
- AG-13 text views mark the detail sectors. AG-17 validation adds "deviation above limit" and "too many triangles". The
  AG-27 seam check proves the stitching. AG-20 and AG-21 can use the finer light samples.

Write the agent commands with phase 2, on the same TombLib operations as the UI, not as a separate path.

## 12. Phases and rough effort (agent sessions, rough)

| Phase | Content | Sessions |
|---|---|---|
| 0 | Compiler vertex-dedupe fix (§7.1); picking acceleration; a test room fixture; AG-27 available as a test helper | 1 |
| 1 | `SurfaceDetail` on `Sector` (Clone, Transform, ReplaceGeometry); generator with stitching; `FaceShape.Detail` across its consumers; PRJ2 chunks and round-trip tests; TEN compiler branch; classic fallback with warning; deferred relight | 3–4 |
| 2 | Editor tools: subdivide and clear, sculpt modes, grab vertex (corner = sector height), overlays, stroke undo; agent commands for set, get and sculpt | 3–4 |
| 3 | Paint layers: palette, world-projected UVs, weight brush, overlay emission (hard cell edges), editor preview; agent paint commands | 3–5 |
| 4 | Optional, needs the TEN repo: vertex alpha in the level format and renderer for soft blends; compiler writes weights as alpha | 2–3 |
| 5 | Docs, level checks (deviation, budget), end-to-end agent test, a sample level | 1 |

Total: about 12–18 sessions. Phases 1 and 2 alone give subdivision and sculpting with no engine change, and are useful
on their own.

## 13. Risks and open questions for the owner

1. **The collision gap is the design's central compromise.** Is "corners are collision, inner offsets are visual only,
   with a limit (±64?) and a fit command" acceptable? Lara's feet will sink into or float over bumps by up to the
   limit.
2. **Floors and ceilings only?** Walls stay with imported geometry. Is that enough for what the fork's users do?
   Answer: no, walls are needed. See [freeform-geometry.md](freeform-geometry.md), section 14.
3. **Maximum level:** is 8×8 (128 units) enough? The budget and relight time grow with the square of the level.
4. **Soft paint blends need a TEN change** (vertex alpha). Is the TEN team willing? Until then, cell-hard edges plus
   transition tiles.
5. **Classic engines:** TEN only, or allow low levels on TRX and TR4 with a face budget?
6. **Fork compatibility:** the fork was not read. If its levels must open in the official editor, its PRJ2 additions
   need a review and possibly an importer. The face-identity recommendation (§5.2) deliberately avoids reusing
   face numbers that a fork may already use.
7. **Atlas and texinfo behaviour** with many small UV triangles in TEN is untested **(guess)**.
8. **Relight time** on big detailed rooms. A background relight may be needed sooner than expected.
9. **Draw-order assumption** for opaque overlays (bucket order within a room) should be confirmed in a test level
   before relying on it. Alpha-blend overlays do not depend on it.

## Owner notes (2026-12-20)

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
