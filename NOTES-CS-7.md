# CS-7: compiler hygiene, the code both compilers still carried in copies

Branch `agents/CS-7`, from `bdef521a1`. Item: share the code that the classic and TombEngine compilers duplicate
(room conversion, texture info manager, wad conversion), with byte-identical output.

## Outcome in one paragraph

Eleven commits: two delete code no caller reached, nine move one piece each into a shared place under
`LevelData/Compilers/` (new folders `Lighting/` and `WadConversion/`, plus pieces in `Collision/`, `Objects/`,
`Geometry/`, `TexturePacking/` and one file at the root). Each difference between the compilers is a parameter or a
small rules object (`ShadeColorRules`, a skin-bone predicate, a texture factory, a `tr1LoopCodes` flag), not
inheritance. No byte of any compiled file changed: every compile golden passed at every commit, and a scratch dump of
whole compiled files (every compile test level for every game version, 32-bit NG lighting, fast mode, and 360 light
variants) was byte-identical to the base at every commit. The portal shading, which PR #1210 and CS-4 were about, now
lives in one place (`Lighting/PortalShadeMatcher`), so any fix to it is made once.

## Commits

1. `85cd32219` Delete the dead code the two compilers carry in copies: the recursive `BuildMeshTree` (both), the
   `Wad.txt` debug dumps (both, behind a constant that was always false), the classic `usedMeshes` set, and the
   TombEngine `TextureSimilar` and `TexturePage` that nothing called.
2. `2d3181775` Share how the room compilers match vertex colors across portals. `Lighting/PortalShadeMatcher` holds
   the old `MatchDoorShades` loop of both (bounding box grown by one, the position signature, the portal and alternate
   room rules, the interpolation modes). It reads each room through a `ShadeMatchRoom` view. `ShadeColorRules` names
   the one difference, the color word: `ClassicShadeColorRules` reads and writes the 16-bit light word, the NG 24-bit
   pair (`Room32BitLighting`) or the TR5 32-bit color, gray for games before TR3, and blends with the original integer
   expressions. `TombEngineShadeColorRules` averages float colors.
3. `255139795` Share how the room compilers work out light effects of rooms. `Lighting/RoomLighting` gives the effect,
   water scheme, interpolation and water portals of a room (TR2 rooms do not glow under water: a `waterGlows` flag).
   `Lighting/PortalCorner` reads the four sectors around a grid corner (traversable, opposite corner, open surface).
4. `8d2b58347` Delete the unused auxiliary sectors of both room compilers (`TrSectorAux`, `AuxSectors`). Nothing read
   them after the pathfinding moved to `Pathfinding/`; the characterization helper list drops the field name.
5. `928e33592` Share the smaller room pieces both compilers build alike: `Lighting/MergedGeometryLight` (the light
   sum of merged geometry; the classic compiler scales it, TombEngine normalizes then scales),
   `PortalBuilder.PortalsInSectorOrder` and `CompiledRoomHeader` (room info and alternate kind).
6. `e82c2e348` Share the mesh trees and the sound selection of both wad converters: `WadConversion/MeshTrees` (the
   classic compiler passes its skin-bone check, TombEngine takes every bone) and `WadConversion/SoundSelection`. The
   unused `tr_meshtree` and the TombEngine `_finalSelectedSoundsList` field go.
7. `7c5b3c0d5` Share how both compilers read the footstep sound of a sector: `Collision/SectorFootstep` replaces the
   two `GetTextureSound` copies.
8. `80b8e67c8` Share how both compilers collect the triggers of a sector: `Objects/SectorTriggers` (sorted, and the
   warning for a lone key, switch or pickup trigger).
9. `7927ecfcb` Share how both texture managers grow a parent texture area: `TexturePacking/ParentTextureAreaBounds`
   (the `Area` setter and `IsPotentialParent` of both parent classes).
10. `21329bd61` Share how both compilers build their sprite sequences: `TexturePacking/SpriteSequences` packs each
    picture once and walks the sequences; each compiler gives a factory for its own sprite texture record.
11. `891a609c4` Share the sound map and sound details of both wad converters: `WadConversion/SoundDetails` (map,
    characteristics word with the TR1 loop codes as an option, TR3 record). The classic compiler keeps its TR1/TR2
    record. `SoundDetailsTests` pin the encoding, since no compile golden holds a sound info.

Then one commit for the docs and these notes, and one review fix-up commit: it removes the `using` directives the
moves left unused (`System.Numerics` in both `Textures.cs`, `TombLib.NG` in `TombEngine/FloorData.cs`), and tidies the
formatting of `SoundDetails` and `SpriteSequences` (braces on the `else`, blank lines, an object initializer for
`tr_sprite_sequence`; the struct sets every field, so the output does not change).

Review note not taken: moving `ShadeMatchSignature` from `Structs.cs` to `Lighting/` as an internal type. It is
optional, `PortalShadeMatcher` is its only user, and it would also move `ShadeMatchSignatureTests`; it is left for a
move-only change.

## Line counts (the twelve compiler files the item names)

| File | Before | After |
| --- | ---: | ---: |
| `Rooms.cs` | 1564 | 1164 |
| `TombEngine/Rooms.cs` | 1635 | 1291 |
| `Util/TexInfoManager.cs` | 1238 | 1204 |
| `TombEngine/TombEngineTexInfoManager.cs` | 1787 | 1681 |
| `Wad.cs` | 1151 | 916 |
| `TombEngine/Wad.cs` | 755 | 623 |
| `FloorData.cs` | 1024 | 1015 |
| `TombEngine/FloorData.cs` | 430 | 421 |
| `Textures.cs` | 472 | 415 |
| `TombEngine/Textures.cs` | 388 | 331 |
| `Structs.cs` | 1332 | 1307 |
| `TombEngine/Structs.cs` | 876 | 875 |
| Total | 12652 | 11243 |

The 17 new shared files hold 978 lines (with their doc comments), plus 29 lines in `Geometry/PortalBuilder.cs`.
Over the whole branch: 1295 lines added, 1610 removed, tests and docs included.

Lines of the classic file that match a block of four or more lines in the TombEngine file (a rough measure of what is
still copied): `Rooms` 347 to 131, `TexInfoManager` 252 to 193, `Wad` 141 to 79, `FloorData` 51 to 44, `Textures` 45 to
6, `Structs` 27 to 26.

## What stays per engine, and why

- **Light conversion** (`ConvertLights`): spot cones as cosines (classic) or degrees (TombEngine), opposite direction
  signs, the TR4 fog bulb workaround, `CastDynamicShadows`. Different formats.
- **Vertex effects**: classic writes effect flags and remaps them for TR2; TombEngine sets `Locked` and its own
  effects, and tests portals with its fast position check. Only the effect choice (`RoomLighting`) is the same.
- **Static mesh merge**: classic ignores the scale and rounds positions, TombEngine keeps floats, writes double-sided
  faces and caches texture info keys.
- **Imported geometry**: each compiler normalizes the light at a different point, and the texture area code would
  need `Graphics/Material`, which the `Geometry/` layering rule forbids (or eight parameters).
- **Static bounding boxes**: the same six clamps, but into two different structs (`tr_bounding_box`,
  `TombEngineBoundingBox`); sharing would add a conversion for six lines.
- **Animations**: frames, commands and dispatches are written in two formats; the dispatch loop that looks alike fills
  different structures.
- **Trigger type codes** (`FloorData.cs`, the 22-line switch): TombEngine has no skeleton trigger, so its codes shift.
- **Parent texture areas and animated parents** (`TexInfoManager`): keying, merging and search differ (CS-5 kept them
  per engine); the fields and the debug dumps that look alike belong to them.
- **`Structs.cs`**: the binary structs of each format.

## Found (not fixed)

- **A sprite that is too big still counts in its sequence.** In both compilers (now in `SpriteSequences.Build`), a
  sprite that cannot be packed gets no texture and a warning, but `NegativeLength` and the next sequence's `Offset`
  still count it. Every later sequence then points one texture past its own sprites, and the last sequence past the
  end of the list. Reported only: proof of what the engines expect would be needed before changing the offsets.
- **The CS-4 and CS-5 disagreements still apply**, now in one place: TombEngine portal shading keys float positions by
  truncating them (same signature for both compilers, `(int)pos.X + room.X`).
- **The TombEngine parent `Area` setter** moves the children but does not re-index the TombEngine lookup grid
  (pre-existing; the shared `Grow` keeps exactly what each setter did).

## Not verified

- The `WindowsGolden` compile goldens (classic levels on Windows, texture pages through GDI+) were not run: the tests
  need Windows. The shared code holds no platform-dependent call, and the Linux dumps cover the same compile paths.
- Sound infos: no compile test level holds one. `SoundDetailsTests` pin the encoding, and a scratch test compared the
  shared code with the old expressions over 200000 random sound infos (both loop code sets) and a 400-entry map with
  duplicate and out-of-range ids: all equal. The scratch test is not committed.
- `#if DEBUG` code of the TombEngine sprite atlas dump: it now walks `_spriteTextures`; it writes PNGs to
  `OutputDebug\` only in Debug builds and was not run.

## Tests run on Linux

- Full solution build, Debug x64: 0 errors, 936 warnings (the base count); no warning in a new file, and the warnings
  of the touched compiler files are the same as at the base after every commit.
- `TombLib.Tests` filtered on `LevelData.Compilers`: 231 passed, 33 skipped (Windows only) at the base and after the
  footstep, trigger and sprite commits. `RoomVertexGolden`, `PortalShade` and `ShadeMatch` tests (21) and the texture
  packing tests (17) after their commits.
- `newfail.sh` over `TombLib.Tests`, `TombEditor.Core.Tests` and `TombEditor.Tests` on the final tree: no new failure
  (TombLib.Tests 956 of 1096 passed, TombEditor.Core.Tests 260 of 309, TombEditor.Tests 223 of 1588; every failure is
  in the Linux baseline, WPF or Windows only).
- `TombLib.Tests` filtered on the compilers, the architecture and the repository hygiene tests: 257 passed, 33 skipped.
- `dotnet test Tests/TombLib.Data.Tests`: 86 passed.
- Byte comparison: a scratch test (not committed) wrote every compiled file of every compile test level for every game
  version (256 files, with TRNG 32-bit lighting and fast mode) and 360 light variants (water, floor portals, shading,
  flip rooms; each light effect at two strengths, quicksand, interpolation modes). The dumps matched the base at every
  commit.

## To check on Windows

- Run the `WindowsGolden` compile tests (classic and TombEngine) and the `.windows.txt` goldens: they must be
  unchanged; do not regenerate them.
- Run `RoomVertexGoldenTests`, `PortalShadeMatchTests`, `TexturePackingGoldenTests`, `CompiledObjectTablesGoldenTests`
  and the new `SoundDetailsTests`.
- By hand: compile a TR2, a TR4, a TRNG (with 32-bit room lighting), a TR5 and a TombEngine level with water rooms,
  portals between rooms of different light, flip rooms, sprites and sounds; play them and look at the portal seams and
  the water glow.

## Library candidates (IDEKit)

None: all of it is level compiler code.

## Left out

- The remaining look-alike code listed under "What stays per engine": it differs on purpose.
- The fix of the sprite offsets (see Found).
