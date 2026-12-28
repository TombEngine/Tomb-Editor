# How true is the light of the 3D view?

Read in the code of the editor and in the sources of the engines on 2026-12-25; no game was run and nothing was compared with a picture of one. "Proven" means read in code on both sides.
The numbers come from the formulas of the code, worked out beside it. What is planned from this is in [feature-proposals.md](../feature-proposals.md); the faults of the compilers are in
[compiler-fixes.md](../compiler-fixes.md) and [open-work.md](../open-work.md).

**Short answer**
- For room faces with light up to 1.0 the preview is right to within one screen step for TRX, TR4, TRNG, TR5 and TombEngine.
- It is wrong above 1.0 (repaired for rooms since), in the cut of quads (new find), at portals (repaired since), in water rooms (TR1-3), and for objects, which show no room lights at all.
- The engines really differ, mostly above 1.0. One rule per engine covers that.
- The compilers have two small faults of their own: the portal blend and the order of TR4 fog bulbs.

## (a) Engines

Paths: RG = `TombLib/TombLib.Data/LevelData/RoomGeometry.cs`, hlsl = `TombLib/TombLib.Rendering.Graphics/Shaders/RoomGeometry.hlsl`.

| Engine | Right in the preview | Differs | How visible (0..255, texture 128) |
| --- | --- | --- | --- |
| TR1/TR2 in TRX | gray light, up to 1.0 | capped at 1.5 by default (player option 1.0 / 1.5 / 2.0); water tint; caustics | light 1.5: -16; 2.0: +31 (texture 64: +62) |
| TR2 old PC renderer | up to 1.0 | light above 1.0 does nothing | 1.5: +47; 2.0: +94 |
| TR3 / TR4 in TRX (default curve) | 5-bit color, up to 1.0 | above 1.0 multiplies the texture; water tint (TR3) | 1.5: -16; 2.0: -25 |
| TR3 old PC | hue | does not double: about half brightness everywhere | 1.0: +56; 2.0: +97 |
| TR4, TRNG, TRNG-CE | up to 1.0 | above 1.0 adds gray, but less than the preview | 1.5: +15; 2.0: +34 |
| TR5 | up to 1.0 | as TR4, in 8 bits | 1.5: +15; 2.0: +32 |
| TombEngine | up to 1.0 | above 1.0 multiplies, up to 2.0; ambient occlusion on by default | 1.5: -16; 2.0: -33 |

Signs are preview minus engine: plus means that the preview is too bright.

Screen value of the engine, with preview minus engine in brackets (gray texture 128):

| Engine | 0.25 | 0.5 | 1.0 | 1.5 | 2.0 | red 1.5/.3/.3, engine / preview | dark 0.08 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| TR1/TR2 TRX | 33 (-1) | 65 (-1) | 128 (0) | 191 (-16) | 191 (+31) | gray 72 / 71 | 12 (-2) |
| TR2 old PC | 33 (-1) | 65 (-1) | 128 (0) | 128 (+47) | 128 (+94) | gray 72 / 71 | 12 (-2) |
| TR3 old PC | 23 (+9) | 40 (+24) | 72 (+56) | 101 (+74) | 125 (+97) | 101,27,27 / 175,36,36 | 7 (+1) |
| TR3/TR4 TRX | 32 (0) | 64 (0) | 128 (0) | 191 (-16) | 247 (-25) | 191,40,40 / 175,36,36 | 8 (0) |
| TR4/TRNG | 32 (0) | 64 (0) | 128 (0) | 160 (+15) | 188 (+34) | 160,40,40 / 175,36,36 | 8 (0) |
| TR5 | 32 (0) | 64 (0) | 128 (0) | 160 (+15) | 190 (+32) | 160,38,38 / 175,38,38 | 10 (0) |
| TombEngine | 31 (+1) | 63 (+1) | 127 (+1) | 191 (-16) | 255 (-33) | 191,38,38 / 175,38,38 | 10 (0) |

On a dark texture (64) the preview is too bright above 1.0 for **every** engine (+15 at 1.5; +30 to +34 at 2.0 for TR3 TRX to TombEngine), because it adds gray. A builder sees washed-out, milky dark textures near a strong light.
TR3 in TRX expands 5 bits as `(c<<3)|(c>>2)`, so it is up to about 3% brighter than the row says.

## (b) Differences, most noticeable first

**1. Objects show no lights of the room. Proven. Repaired after this check, with "Show room lights on objects" on (`LightRules.ObjectLighting`; [feature-proposals.md](../feature-proposals.md), 11).**
- Preview: `TombEditor.Core/Rendering/ObjectRenderer.cs:219-284`. Moveables get the room ambient only; statics and imported geometry get a tint. A static that the compiler merges into the room is drawn as an ordinary static.
- Engines: TR4 `tomb4-legacy/TOMB4/specific/lighting.cpp:432` (all lights of the room); TombEngine `RendererFrame.cpp:668` (best 8 lights, neighbor rooms too); TRX TR1/2 brightest light only (`lights/tr12.c`); TR3 sun plus brightest bulb.
- Tried to refute: ordinary statics in TR4 really get no room lights (`output.cpp:388-420`), so the preview is right for them.
- First step (M): draw merged statics and lit imported geometry with the colors the compiler calculates (`Lighting/MergedGeometryLight.cs`). Moveables after that; they need a rule for how each engine picks and sums its lights.

**2. Light above 1.0. Proven. Repaired for the rooms after this check (`LightRules.BrightRoomLight`, `MaxRoomLight`), not for objects.**
- Preview: hlsl:314 and `Object.hlsl:134` add `0.37 * (light - 1)` as gray for every engine.
- Engines: TR4/TR5 add `(c-128)>>1` (`tomb4 polyinsert.cpp:1904-1962`; TRNG-CE `polyinsert.cpp:62-114` is the same), which is a factor of about 0.25; TombEngine multiplies (`Rooms.hlsl:119`, capped at 2.0 by `Math/Utils.cpp:198`); TRX TR3/4 multiply by default (`meshes.glsl:452-470`, `map_tr3.def:30`, `map_tr4.def:31`); TRX TR1/2 cap at 1.5 (`uniforms.c:111`).
- Repair: a `LightRules` answer such as `BrightLight` = add gray 0.25 / multiply, with a maximum (1.5 for TR1/2, 2.0 otherwise). Both shaders read it. No comparison of game versions elsewhere.
- `docs/open-work.md:323-324` already notes the TombEngine half.
- Tried to refute: TRX lets the player choose the curve, so only its default can be shown.

**3. Quads are cut along the other diagonal. Proven by reading, NOT seen in a game. Size S for unturned faces, risk low to medium. Needs a new engine rule.**
- Preview: RG:850-886 cuts floors, ceilings and walls along p0-p2.
- Compiler corner order (`Geometry/RoomGeometryFace.cs`): floors and walls p3,p0,p1,p2; ceilings p2,p1,p0,p3.
- TR4/TR5 (`polyinsert.cpp:1454-1523`), TR3 PC (`hwinsert.cpp:958`) and TRX (`mesh_builder.c`, `pc_fan`) cut 0-2. For **floors and walls that is the opposite diagonal of the preview**; ceilings match.
- TombEngine cuts 1-3 (`RendererCompatibility.cpp:500-505`): floors and walls match, **ceilings are opposite**.
- Size: the middle of a face differs by 0.15 to 0.2 light in my examples (light 0.5 sector above the floor, range 1-3 or 0.5-1.5), so 19 to 26 of 255 on a mid texture. Soft wide lights: 6. It shows as a pool of light that leans the other way.
- Repair: choose the cut when the vertices for the view are filled (`LevelRenderer.cs:853-990`), not in RG, whose vertex order the compiler reads.
- Tried to refute: a texture packed turned by 1 or 3 corners swaps the cut again (`FaceCorners.Turn`), so no preview without packing is right for every face. The back of a double-sided face and TRX's affine option also use the other cut. **Check one lit floor in a game before changing anything.**

**4. Portals: repaired after this check.** The view kept a hard seam that the compiled level does not have. It now shows the colors of the compiler's matcher (`Lighting/PortalLight.cs`).

**5. Water rooms are not tinted (TR1-3). Proven. Size S to M, risk low. Needs a new engine rule.**
- TR3: red x0.5, green x0.875 (`hwinsert.cpp:407-447`, `output.cpp:104-112`). TR2 has the same factors. TRX: TR1 `72FFFF`, TR2/3 `80E0FF` (`map_tr*.def:41`).
- TR4 does **not** tint its water rooms; it tints dry rooms while the camera is under water (`drawroom.cpp:495`). I found no tint in TR5.
- Offer it as a switch: a tint also hides the colors a builder is choosing.

**6. Fog and movement are not shown. Proven. Size M, low value.** Distance fog: TR4 12 to 20 sectors, TR3 from 12, TR5 from 12 (default), TRX 22 to 30. Also shimmer, caustics, and TombEngine's ambient occlusion and shadows. Fine to leave out; a fog switch would help most.

**7. Shadow quality after an edit. Proven. Size S, risk low (cost: slower relighting).** Edits relight with 1 ray (`LevelLightingService.cs:99-121`, setting off by default); loading and compiling use the quality of the light. Tried to refute, and it mostly fell: the default quality is Low = 1 ray (`LevelSettings.cs:248`), so it only shows on lights or levels set to Medium or High. Then a shadow edge can jump after an edit and come back on reload.

**8. Rounding. Proven. Size S, trivial.** The preview floors to 1/32 (hlsl:182); the compiler rounds to 1/16 (`Rooms.cs:1066`). Largest gap 1/32 of the light, 4 of 255.

**TR3 old PC** is about half as bright as the preview. I would not follow it: TRX is the target there and doubles.

**Order I would take:** 2, then the game check for 3, then 5, 4, 1. Items 2 and 3 are the small ones with the best return.

## (c) Faults in what the compilers write

1. **The portal blend is not the mean.** Proven; confirmed by calculation. `PortalShadeMatcher.MatchVertices` blends room A with B, then blends that result with A again when it reaches B. Both rooms get **0.75 of the first room + 0.25 of the second**. Light 1 against 0 gives 0.75 or 0.25, depending only on room order. Where four rooms all join each other at a corner, the shares are 0.14 / 0.28 / 0.50 / 0.07. In 5 bits, 20 and 8 give 17 or 11 instead of 14.
   - No seam appears, so `PortalShadeMatchTests` passes; it only checks that the colors are equal.
   - Not new: the code before the refactor (commit 2d3181775) had the same signature and order of loops. I found no note that it is deliberate.
   - Repair: collect the distinct original colors per vertex and average once. Size S to M. It **changes the light at portals in every recompiled level**, in both compilers, so it stays as it is for now (decided 2026-12-25).
2. **TR4/TRNG: a fog bulb shifts the brightness of later lights.** Proven in the engine source, and TRX names it as original behavior and keeps it (`src/trx/game/output/lights/tr4.c:224-228`). The game skips bulbs but reads the intensity from the unshifted place (`tomb4 drawroom.cpp:441,451,471`). The compiler writes lights in placement order with intensity 8191 for bulbs (`Rooms.cs:837-940`), so a bulb before other lights gives moveables wrong light strengths.
   - Repair: write the fog bulbs of a room last. Size S, low risk. It changes levels that were tuned with the fault. Not checked: whether TRNG patches this.
3. **TR4 light intensity above 4.0 wraps.** Proven. The compiler clamps at 65535 (`Rooms.cs`, `ConvertLights`), but the engine reads a signed short and takes its absolute value (`types.h:950`). Intensity 5 acts as 3, and 8 as 0. The panel allows up to 128. Repair: clamp at 32767. Size S. Rare.
4. **Merged statics and imported geometry always use 1 shadow ray** (`MergedGeometryLight.cs:34`), room faces the quality of the light. Only visible with Medium or High. Size S.
5. **The warning for too many lights counts effect lights**, which are never written (`Rooms.cs:837-940`). False warnings only. Size S.
6. **Merged statics: classic and TombEngine differ.** Classic multiplies the room lights by shade and tint too; TombEngine multiplies only the ambient (`Rooms.cs:335-425`, `TombEngine/Rooms.cs:347-358`). I cannot tell which is meant.
7. Negligible: neutral gray is written as 4064, not 4096 (0.8% brighter).

## (d) Needs packed textures

Only the cut of quads whose texture is turned by 1 or 3 corners (item b3). Everything else above can be shown without packing.

## (e) Not checked

- Nothing was compared with a running game or a screenshot, and no test was run.
- TR4 vertices with the movement flag: tomb4's source skips the doubling (`drawroom.cpp:500-524`), so they would be half as bright. TRX doubles them. I do not know which matches the real game.
- TRNG itself is closed: 32-bit room light and its patches are taken from the editor's side only.
- The original TR1 renderer; TR2's caustic strength; how far TombEngine's ambient occlusion darkens a scene.
- #1108 and #728 are not covered here. Diagonal steps cast no shadow.
