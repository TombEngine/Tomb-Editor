# The editor's engine rules against the engine sources: TR4, TR5, TRNG, TRNG-CE, TombEngine

Only read, nothing was run. Editor: te-rules at fb8b9b412. Question ids are those of tomblib.md and programs.md; shared ones are one row.

Sources and what they prove:
- t4: = trxyebeep/tomb4-legacy/TOMB4/ (a0620f4). Says that it behaves as the retail TR4; read as the original.
- t5: = trxyebeep/tomb5/TOMB5/ (0aeec3e). Decompilation with additions (vertex shimmer, footprints, distance fog, subtractive blend mode). None of these is used as a proof.
- ce: = tombnextgeneration/trngcommunityedition/TRNGCE/ (03bd620, 1.0.1). Placeholders ("throw __func__") and injections with "false" prove nothing.
- ten: = tombengine/tombengine/TombEngine/ (ca19e7d, 2.0.2).

TRNG has no source. A TRNG verdict comes from one of two places:
- "by TR4": basic TR4 code that TRNG is not known to change. This is a judgement, not a line of TRNG.
- "by TRNG-CE": only where the code is clearly the old TRNG code (Italian names and comments, not in the changelog), or where a table lies inside
  the original Tomb_NextGeneration.dll. TRNG-CE maps the structure GlobTomb4 onto the fixed address 0x101C9578 of that DLL
  (ce:trng/Tomb_NextGeneration.cpp:48), so the sizes of its tables are those of TRNG itself.
What only exists in TRNG-CE proves nothing about TRNG and is CANNOT CHECK there. FLEP patches are optional and belong to neither.

"MATCHES" with "no" on both sides means: the engine source has nothing that uses it.

## 1. The table


### Rooms

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
R1: quicksand room | TR4 | no | flag 0x4 is not defined and never tested | MATCHES | t4:global/types.h:140 | the compiler still writes 0x4 (dead bit)
R1: quicksand room | TR5 | no | flag 0x4 is never tested | MATCHES | t5:global/types.h:215 | compiler writes a dead bit
R1: quicksand room | TRNG | yes | feet in a room with 0x4 = swamp | MATCHES | by TRNG-CE ce:trng/zPatchesTomb4.cpp:2126 | old Italian code (IsLaraPiediInPalude)
R1: quicksand room | TRNGCE | yes | same | MATCHES | ce:trng/zPatchesTomb4.cpp:2126 | 
R1: quicksand room | TombEngine | yes | ENV_FLAG_SWAMP read in many places | MATCHES | ten:Game/Animation/Commands.cpp:90 | 
R2: rain and snow as room type, strength 1-3 | TR4 | no | no such flags | MATCHES | t4:global/types.h:140 | 
R2: rain and snow as room type, strength 1-3 | TR5 | no | weather is per level | MATCHES | t5:specific/file.cpp:1242 | 
R2: rain and snow as room type, strength 1-3 | TRNG | yes | strength is kept per room ("usato per pioggia e neve"), drawing not visible | CANNOT CHECK | ce:trng/structures.h:4994 | only stored and saved in the code at hand (Tomb_NextGeneration.cpp:15647)
R2: rain and snow as room type, strength 1-3 | TRNGCE | yes | same; the drawing still runs from the old DLL | CANNOT CHECK | ce:trng/structures.h:4994 | 
R2: rain and snow as room type, strength 1-3 | TombEngine | no | no such room flags | MATCHES | ten:Game/room.h:26 | 
R3 R12: light effect of a room and its strength (glow, movement, mist, reflection) | TR4 | yes | vertex flags 0x2000/0x4000 used with MeshEffect as strength | MATCHES | t4:specific/drawroom.cpp:98 | 
R3 R12: light effect of a room and its strength (glow, movement, mist, reflection) | TR5 | yes | movement only for the first nWaterVerts vertices, and the compiler writes 0 there; vertex flags 0x2000/0x4000, 0x100 and 0x200 are never tested | DIFFERS | t5:specific/drawroom.cpp:327 | Structs.cs WriteTr5 writes nWVtx = nSVtx = 0
R3 R12: light effect of a room and its strength (glow, movement, mist, reflection) | TRNG | yes | not visible | CANNOT CHECK | - | room drawing not rewritten in TRNG-CE; TR4 does it
R3 R12: light effect of a room and its strength (glow, movement, mist, reflection) | TRNGCE | yes | not visible | CANNOT CHECK | - | InsertRoom is a placeholder
R3 R12: light effect of a room and its strength (glow, movement, mist, reflection) | TombEngine | yes | strength per vertex (Glow, Move) read by the shader | MATCHES | ten:Renderer/RendererCompatibility.cpp:491 | the room value meshEffect (WaterScheme) is read (Specific/level.cpp:899) and never used: dead in the file
R13 ROOM6: no caustics / reflection flag | TR4 | no | 0x200 is not tested | MATCHES | t4:global/types.h:140 | 
R13 ROOM6: no caustics / reflection flag | TR5 | no | not tested | MATCHES | t5:global/types.h:215 | 
R13 ROOM6: no caustics / reflection flag | TombEngine | effect Reflection = 0x200 | 0x200 = NO CAUSTICS (needs water) | DIFFERS | ten:Renderer/RendererDraw.cpp:3372 | two editor settings share one bit; compiler TombEngine/Rooms.cs:206. No caustics itself MATCHES
R4 R5: reverb of a room, number of presets | TR4 | yes, 5 (with the option: long list) | the only call is commented out: no reverb at all | DIFFERS | t4:game/laramisc.cpp:550 | retail TR4 behaves the same
R4 R5: reverb of a room, number of presets | TR5 | yes, 5 | the call is commented out | DIFFERS | t5:game/laramisc.cpp:663 | 
R4 R5: reverb of a room, number of presets | TRNG | yes, 5 or long list | not visible | CANNOT CHECK | - | no TRNG source
R4 R5: reverb of a room, number of presets | TRNGCE | yes, 5 or long list | reverb is an optional FLEP patch in three kinds | CANNOT CHECK | ce:dllmain.cpp:306 | not in TRNG-CE itself
R4 R5: reverb of a room, number of presets | TombEngine | yes, 5 | 5 types, used | MATCHES | ten:Sound/sound.cpp:932 | 
R6: damage and cold rooms | TR4 | no | no flags | MATCHES | t4:global/types.h:140 | 
R6: damage and cold rooms | TR5 | no | no flags | MATCHES | t5:global/types.h:215 | 
R6: damage and cold rooms | TRNG | yes | damage 0x10; cold hurts only with water: (flags & 0x1001) == 0x1001 | MATCHES | by TRNG-CE ce:trng/Tomb_NextGeneration.cpp:13458 | old Italian code; text could say "cold hurts in water, on land only breath"
R6: damage and cold rooms | TRNGCE | yes | same | MATCHES | ce:trng/Tomb_NextGeneration.cpp:13471 | 
R6: damage and cold rooms | TombEngine | yes | damage 0x800; cold 0x1000 in water, breath on land | MATCHES | ten:Game/Lara/lara_helpers.cpp:106 | cold: lara_helpers.cpp:165, item_fx.cpp:94
R7: switch the lens flare off | TR4 | yes | tested | MATCHES | t4:specific/specificfx.cpp:1792 | 
R7: switch the lens flare off | TR5 | yes | the bit marks a GAS room for enemies; the lens flare never asks it | DIFFERS | t5:game/hitman.cpp:199 | also sas.cpp:139, tower.cpp:586
R7: switch the lens flare off | TRNG | yes | 0x80 tested | MATCHES | by TR4 t4:specific/specificfx.cpp:1792 | basic TR4 code; TRNG is not known to change it
R7: switch the lens flare off | TRNGCE | yes | 0x80 tested | MATCHES | by TR4 t4:specific/specificfx.cpp:1792 | basic TR4 code; TRNG is not known to change it
R7: switch the lens flare off | TombEngine | yes | tested | MATCHES | ten:Objects/Effects/LensFlare.cpp:64 | also gas for two TR5 enemies (tr5_guard.cpp:391, tr5_cyborg.cpp:274)
R8: highest flip group | TR4 | 14 | flipmap[10], flip_stats[10]: groups 0-9; 10-14 write past the arrays | DIFFERS | t4:game/control.cpp:60 | 
R8: highest flip group | TR5 | 14 | 255 groups | MATCHES | t5:game/control.cpp:88 | more than offered
R8: highest flip group | TRNG | 14 | 32 groups for NG levels, 10 for old ones | MATCHES | by TRNG-CE ce:trng/Tomb_NextGeneration.cpp:13058 | old Italian code ("vecchio formato"); 0-31 possible
R8: highest flip group | TRNGCE | 14 | VetEnabledFlipMaps[32] | MATCHES | ce:trng/zPatchesTomb4.cpp:76 | 
R8: highest flip group | TombEngine | 254 | MAX_FLIPMAP 256 | MATCHES | ten:Game/room.h:17 | 
ROOM3: sky and outside flags | TR4 | yes | used | MATCHES | t4:game/effect2.cpp:198 | wind: hair.cpp:286
ROOM3: sky and outside flags | TR5 | yes | used | MATCHES | t5:game/effect2.cpp:404 | hair.cpp:446
ROOM3: sky and outside flags | TRNG | yes | used | MATCHES | by TR4 t4:game/effect2.cpp:198 | basic TR4 code; TRNG is not known to change it
ROOM3: sky and outside flags | TRNGCE | yes | used | MATCHES | by TR4 t4:game/effect2.cpp:198 | basic TR4 code; TRNG is not known to change it
ROOM3: sky and outside flags | TombEngine | yes | used | MATCHES | ten:Renderer/RendererDraw.cpp:3471 | wind: Game/effects/effects.cpp:1502

### Sectors

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
S1: climbing walls | TR4 | yes | used | MATCHES | t4:game/control.cpp:517 | 
S1: climbing walls | TR5 | yes | used | MATCHES | t5:game/control.cpp:2143 | 
S1: climbing walls | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:517 | basic TR4 code; TRNG is not known to change it
S1: climbing walls | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:517 | basic TR4 code; TRNG is not known to change it
S1: climbing walls | TombEngine | yes | used | MATCHES | ten:Game/Lara/lara_climb.cpp:428 | 
S2: monkey swing | TR4 | yes | used | MATCHES | t4:game/control.cpp:533 | 
S2: monkey swing | TR5 | yes | used | MATCHES | t5:game/control.cpp:1481 | 
S2: monkey swing | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:533 | basic TR4 code; TRNG is not known to change it
S2: monkey swing | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:533 | basic TR4 code; TRNG is not known to change it
S2: monkey swing | TombEngine | yes | used | MATCHES | ten:Game/collision/collide_room.cpp:180 | 
S3a: trigger triggerer | TR4 | yes | used | MATCHES | t4:game/control.cpp:544 | 
S3a: trigger triggerer | TR5 | yes | used | MATCHES | t5:game/control.cpp:2170 | 
S3a: trigger triggerer | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:544 | basic TR4 code; TRNG is not known to change it
S3a: trigger triggerer | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:544 | basic TR4 code; TRNG is not known to change it
S3a: trigger triggerer | TombEngine | yes | used | MATCHES | ten:Game/control/trigger.cpp:443 | 
S3b SEC4: beetle sector | TR4 | yes | used by the clockwork beetle | MATCHES | t4:game/control.cpp:552 | 
S3b SEC4: beetle sector | TR5 | yes | the type is only in the enum; GetHeight and GetCeiling log "Unknown type", nothing uses it | DIFFERS | t5:global/types.h:309 | logged at t5:game/control.cpp:1123, 1486; no beetle in the game
S3b SEC4: beetle sector | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:552 | basic TR4 code; TRNG is not known to change it
S3b SEC4: beetle sector | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:552 | basic TR4 code; TRNG is not known to change it
S3b SEC4: beetle sector | TombEngine | yes | used | MATCHES | ten:Objects/TR4/Object/tr4_clockwork_beetle.cpp:213 | 
S4: diagonal splits | TR4 | yes | used | MATCHES | t4:game/control.cpp:1393 | 
S4: diagonal splits | TR5 | yes | used | MATCHES | t5:game/control.cpp:1051 | 
S4: diagonal splits | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:1393 | basic TR4 code; TRNG is not known to change it
S4: diagonal splits | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:1393 | basic TR4 code; TRNG is not known to change it
S4: diagonal splits | TombEngine | yes | split angle and two planes | MATCHES | ten:Specific/level.cpp:1120 | 
S5 GEO1: height grain | TR4 | 256 | heights are bytes of 256 units | MATCHES | t4:global/types.h:935 | FLOOR_INFO
S5 GEO1: height grain | TR5 | 256 | floor->ceiling << 8 | MATCHES | t5:game/control.cpp:1309 | GetCeiling
S5 GEO1: height grain | TRNG | 256 | bytes of 256 | MATCHES | by TR4 t4:global/types.h:935 | basic TR4 code; TRNG is not known to change it
S5 GEO1: height grain | TRNGCE | 256 | bytes of 256 | MATCHES | by TR4 t4:global/types.h:935 | basic TR4 code; TRNG is not known to change it
S5 GEO1: height grain | TombEngine | 1 | float planes | MATCHES | ten:Specific/level.cpp:1125 | 
S6: from which slope Lara slides | TR4 | classic rule | more than 2 clicks of tilt on one axis | MATCHES | t4:game/control.cpp:1332 | 
S6: from which slope Lara slides | TR5 | classic rule | same | MATCHES | t5:game/control.cpp:978 | 
S6: from which slope Lara slides | TRNG | classic rule | same | MATCHES | by TR4 t4:game/control.cpp:1332 | basic TR4 code; TRNG is not known to change it
S6: from which slope Lara slides | TRNGCE | classic rule | same | MATCHES | by TR4 t4:game/control.cpp:1332 | basic TR4 code; TRNG is not known to change it
S6: from which slope Lara slides | TombEngine | more than 36 degrees | DEFAULT_STEEP_FLOOR_SLOPE_ANGLE = 36 for every triangle | MATCHES | ten:Game/collision/collide_room.h:19 | the other two answers of the editor are wrong for TEN, see 2b-12
S6: which way Lara slides | TR4 | steeper axis, X on a tie | the same, in whole clicks | MATCHES | tomb4 4559318: TOMB4/game/lara.cpp:765; TOMB4/game/collide.cpp:374 | GetTiltType gives 0 more than 512 above the height of the sector
S6: which way Lara slides | TR5 | steeper axis, X on a tie | same | MATCHES | t5:game/lara.cpp:499; t5:game/collide.cpp:414 | 
S6: which way Lara slides | TRNG | steeper axis, X on a tie | same | MATCHES | tomb4.exe that comes with TRNG-CE: 0x420CD0, 0x4467A0 | read as assembler; that the DLL does not patch it is not proven
S6: which way Lara slides | TRNGCE | steeper axis, X on a tie | same | MATCHES | ce:tomb4/game/lara.cpp:329 (not replaced), :71 before :76 | she is tested for a slide before the quicksand
S6: which way Lara slides | TombEngine | tilts rounded to whole sectors, X on a tie, none in quicksand | same | MATCHES | ten:Game/Lara/lara_helpers.cpp:1202, 1538; ten:Game/collision/floordata.cpp:388 | the setting SlideExtended for free directions is off
S7 TEX3: footstep sounds, the last one offered | TR4 | up to Custom2 (15) | footsounds[14] indexed without a test: 14 and 15 read past the table | DIFFERS | t4:game/footprnt.cpp:33 | table at :8
S7 TEX3: footstep sounds, the last one offered | TR5 | up to Custom2 (15) | same | DIFFERS | t5:game/footprnt.cpp:39 | table at :18
S7 TEX3: footstep sounds, the last one offered | TRNG | up to Custom2 | not visible | CANNOT CHECK | - | the editor itself says "with FLEP" (Enumerations.cs:146)
S7 TEX3: footstep sounds, the last one offered | TRNGCE | up to Custom2 | optional FLEP patch "Footstep Sound Customizer" | CANNOT CHECK | ce:dllmain.cpp:298 | 
S7 TEX3: footstep sounds, the last one offered | TombEngine | up to Custom8 (21) | 22 materials with a sound each | MATCHES | ten:Game/effects/footprint.cpp:50 | 
S8: mirror in a portal | TR4 | no | none | MATCHES | t4:specific/drawroom.cpp:612 | 
S8: mirror in a portal | TR5 | no | none per portal | MATCHES | t5:specific/drawroom.cpp:75 | 
S8: mirror in a portal | TRNG | no | not visible | CANNOT CHECK | - | TRNG has mirrors by script (MAX_MIRRORS); a portal kind is not in the level
S8: mirror in a portal | TRNGCE | no | not visible | CANNOT CHECK | - | TRNG has mirrors by script (MAX_MIRRORS); a portal kind is not in the level
S8: mirror in a portal | TombEngine | yes | used | MATCHES | ten:Renderer/RendererFrame.cpp:403 | 
S9: crawling | TR4 | yes | used | MATCHES | t4:game/box.cpp:183 | 
S9: crawling | TR5 | yes | used | MATCHES | t5:game/control.cpp:2307 | 
S9: crawling | TRNG | yes | used | MATCHES | by TR4 t4:game/box.cpp:183 | basic TR4 code; TRNG is not known to change it
S9: crawling | TRNGCE | yes | used | MATCHES | by TR4 t4:game/box.cpp:183 | basic TR4 code; TRNG is not known to change it
S9: crawling | TombEngine | yes | used | MATCHES | ten:Game/control/trigger.cpp:517 | 
S10: vertical portals only to rooms 0-254 | TR4 | yes | pit_room and sky_room are bytes, 255 = none | MATCHES | t4:global/types.h:935 | 
S10: vertical portals only to rooms 0-254 | TR5 | yes | same | MATCHES | t5:global/types.h:573 | 
S10: vertical portals only to rooms 0-254 | TRNG | yes | bytes | MATCHES | by TR4 t4:global/types.h:935 | basic TR4 code; TRNG is not known to change it
S10: vertical portals only to rooms 0-254 | TRNGCE | yes | bytes | MATCHES | by TR4 t4:global/types.h:935 | basic TR4 code; TRNG is not known to change it
S10: vertical portals only to rooms 0-254 | TombEngine | no | 32-bit room numbers | MATCHES | ten:Specific/level.cpp:1123 | 
GEO3: alpha test of imported geometry | TombEngine | yes (TEN only) | blend mode AlphaTest is drawn | MATCHES | ten:Renderer/Native/DirectX11/DX11GraphicsDevice.cpp:154 | 

### Triggers

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
T1: heavy switch and heavy antitrigger | TR4 | yes | handled | MATCHES | t4:game/control.cpp:575 | 
T1: heavy switch and heavy antitrigger | TR5 | yes | handled | MATCHES | t5:game/control.cpp:2192 | 
T1: heavy switch and heavy antitrigger | TombEngine | yes | handled | MATCHES | ten:Game/control/trigger.cpp:460 | 
T3: monkey trigger | TR4 | yes | handled | MATCHES | t4:game/control.cpp:653 | 
T3: monkey trigger | TR5 | yes | handled | MATCHES | t5:game/control.cpp:2284 | 
T3: monkey trigger | TombEngine | yes | handled | MATCHES | ten:Game/control/trigger.cpp:502 | 
T4: skeleton trigger | TR4 | no | not in the enum | MATCHES | t4:game/control.cpp:653 | last type is MONKEY
T4: skeleton trigger | TR5 | yes | handled | MATCHES | t5:game/control.cpp:2292 | 
T4: skeleton trigger | TombEngine | no | not handled | MATCHES | ten:Game/control/trigger.cpp:510 | 
T5: tightrope trigger | TR4 | no | none | MATCHES | t4:game/control.cpp:653 | 
T5: tightrope trigger | TR5 | yes | handled | MATCHES | t5:game/control.cpp:2296 | 
T5: tightrope trigger | TombEngine | yes | handled | MATCHES | ten:Game/control/trigger.cpp:510 | 
T6: crawl and climb triggers | TR4 | no | none | MATCHES | t4:game/control.cpp:653 | 
T6: crawl and climb triggers | TR5 | yes | handled | MATCHES | t5:game/control.cpp:2304 | 
T6: crawl and climb triggers | TombEngine | yes | handled | MATCHES | ten:Game/control/trigger.cpp:517 | 
T7 OBJ2: volume and global events | TombEngine | yes | handled | MATCHES | ten:Game/control/trigger.cpp:807 | 
T8 T9 T10a: timer of a flip effect | TR4 | used | TriggerTimer is read by effects | MATCHES | t4:game/effects.cpp:121 | 
T8 T9 T10a: timer of a flip effect | TR5 | used | same | MATCHES | t5:game/effects.cpp:204 | 
T8 T9 T10a: timer of a flip effect | TombEngine | used | TriggerTimer read by effects | MATCHES | ten:Game/control/flipeffect.cpp:232 | also 302, 332
T10b TRG6: finish level: number and timer | TR4 | number = next level, timer = start position | both used | MATCHES | t4:game/control.cpp:840 | 
T10b TRG6: finish level: number and timer | TR5 | same as TR4 | always the next level, start position 0 | DIFFERS | t5:game/control.cpp:2517 | 
T10b TRG6: finish level: number and timer | TRNG | same as TR4 | both used | MATCHES | by TR4 t4:game/control.cpp:840 | basic TR4 code; TRNG is not known to change it
T10b TRG6: finish level: number and timer | TRNGCE | same as TR4 | both used | MATCHES | by TR4 t4:game/control.cpp:840 | basic TR4 code; TRNG is not known to change it
T10b TRG6: finish level: number and timer | TombEngine | same | both used | MATCHES | ten:Game/control/trigger.cpp:775 | 
T10c: one shot of a CD trigger | TR4 | used | a track plays once per set of code bits with or without one shot; the flag is only a sixth bit in that mask | DIFFERS | t4:game/control.cpp:1914 | TriggerNormalCDTrack; looped tracks ignore it
T10c: one shot of a CD trigger | TR5 | used | same | DIFFERS | t5:game/control.cpp:3071 | same function
T10c: one shot of a CD trigger | TRNG | used | not visible | CANNOT CHECK | - | the handling of CD triggers is in unrewritten code
T10c: one shot of a CD trigger | TRNGCE | used | not visible | CANNOT CHECK | - | the handling of CD triggers is in unrewritten code
T10c: one shot of a CD trigger | TombEngine | not used | only the code bits are passed | MATCHES | ten:Game/control/trigger.cpp:783 | 
T10d: one shot of a flip effect or action (NG) | TRNG | used | comments name the flag, no code that is visible tests it | CANNOT CHECK | ce:trng/structures.h:4875 | 
T10d: one shot of a flip effect or action (NG) | TRNGCE | used | same | CANNOT CHECK | ce:trng/structures.h:1631 | 
T10e: target Secret | TR4 | offered | used | MATCHES | t4:game/control.cpp:854 | 
T10e: target Secret | TR5 | offered | TestTriggers has no case for it; secrets come from pickups | DIFFERS | t5:game/control.cpp:2531 | list of cases 2333-2571; NgParameterInfo.cs:76 offers it; pickup: newinv2.cpp:2582
T10e: target Secret | TRNG | offered | used | MATCHES | by TR4 t4:game/control.cpp:854 | basic TR4 code; TRNG is not known to change it
T10e: target Secret | TRNGCE | offered | used | MATCHES | by TR4 t4:game/control.cpp:854 | basic TR4 code; TRNG is not known to change it
T10e: target Secret | TombEngine | offered | used | MATCHES | ten:Game/control/trigger.cpp:794 | 

### Objects

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
O1 OBJ9: OCB of a moveable | TR4 | yes | trigger_flags | MATCHES | t4:specific/file.cpp:1147 | 
O1 OBJ9: OCB of a moveable | TR5 | yes | trigger_flags | MATCHES | t5:specific/file.cpp:1083 | 
O1 OBJ9: OCB of a moveable | TRNG | yes | trigger_flags | MATCHES | by TR4 t4:specific/file.cpp:1147 | basic TR4 code; TRNG is not known to change it
O1 OBJ9: OCB of a moveable | TRNGCE | yes | trigger_flags | MATCHES | by TR4 t4:specific/file.cpp:1147 | basic TR4 code; TRNG is not known to change it
O1 OBJ9: OCB of a moveable | TombEngine | yes | TriggerFlags | MATCHES | ten:Specific/level.cpp:247 | LoadItems
O2 OBJ7: OCB of a static | TR4 | no | the loader overwrites the flags with 1 | MATCHES | t4:specific/file.cpp:707 | 
O2 OBJ7: OCB of a static | TR5 | no | not used | MATCHES | t5:game/draw.cpp:1266 | the field is the shade
O2 OBJ7: OCB of a static | TRNG | yes | damage, burn, explode, poison, heavy trigger, scalable | MATCHES | by TRNG-CE ce:trng/Tomb_NextGeneration.cpp:13154 | old Italian code (GestioneCollisioneStatic)
O2 OBJ7: OCB of a static | TRNGCE | yes | same | MATCHES | ce:trng/Tomb_NextGeneration.cpp:13154 | 
O2 OBJ7: OCB of a static | TombEngine | no | flags, hit points and name are read, no OCB | MATCHES | ten:Specific/level.cpp:922 | 
O3 OBJ6: free scale of a static | TR4 | no | none | MATCHES | t4:game/draw.cpp:1212 | 
O3 OBJ6: free scale of a static | TR5 | no | none | MATCHES | t5:game/draw.cpp:1266 | 
O3 OBJ6: free scale of a static | TRNG | no | an OCB (0x1000) scales, by its low bits | MATCHES | by TRNG-CE ce:trng/Tomb_NextGeneration.cpp:13154 | no free scale in the file
O3 OBJ6: free scale of a static | TRNGCE | no | same | MATCHES | ce:trng/Tomb_NextGeneration.cpp:13154 | 
O3 OBJ6: free scale of a static | TombEngine | yes | float scale | MATCHES | ten:Specific/level.cpp:918 | 
O4 O5 OBJ3: Lua names and properties | TRNG | no | not visible | CANNOT CHECK | - | not in the level file the editor writes; TRNG-CE has Lua of its own, which says nothing about TRNG
O4 O5 OBJ3: Lua names and properties | TRNGCE | no | not visible | CANNOT CHECK | - | not in the level file the editor writes; TRNG-CE has Lua of its own, which says nothing about TRNG
O4 O5 OBJ3: Lua names and properties | TombEngine | yes | names registered | MATCHES | ten:Specific/level.cpp:251 | LoadItems, AddName
O6 OBJ5: moveable turned about X and Z | TR4 | no | x_rot and z_rot start at 0 | MATCHES | t4:game/items.cpp:123 | 
O6 OBJ5: moveable turned about X and Z | TR5 | no | same | MATCHES | t5:game/items.cpp:165 | 
O6 OBJ5: moveable turned about X and Z | TRNG | no | start at 0 | MATCHES | by TR4 t4:game/items.cpp:123 | basic TR4 code; TRNG is not known to change it
O6 OBJ5: moveable turned about X and Z | TRNGCE | no | start at 0 | MATCHES | by TR4 t4:game/items.cpp:123 | basic TR4 code; TRNG is not known to change it
O6 OBJ5: moveable turned about X and Z | TombEngine | yes | read into the pose | MATCHES | ten:Specific/level.cpp:244 | LoadItems
O7 OBJ4: script ids | TR4 | no | none | MATCHES | t4:specific/file.cpp:1147 | 
O7 OBJ4: script ids | TR5 | no | none | MATCHES | t5:specific/file.cpp:1083 | 
O7 OBJ4: script ids | TRNG | yes | trigger numbers go through VetRemapObjects | MATCHES | by TRNG-CE ce:trng/Tomb_NextGeneration.cpp:7551 | old Italian code; statics 12741
O7 OBJ4: script ids | TRNGCE | yes | same | MATCHES | ce:trng/Tomb_NextGeneration.cpp:7551 | 
O7 OBJ4: script ids | TombEngine | no | none | MATCHES | ten:Specific/level.cpp:247 | 
O8 OBJ14: color of an object | TR4 | yes, unless lit by vertices | shade >= 0 is a fixed light | MATCHES | t4:game/draw.cpp:317 | statics :1212
O8 OBJ14: color of an object | TR5 | same | same | MATCHES | t5:game/draw.cpp:525 | 
O8 OBJ14: color of an object | TRNG | same | same | MATCHES | by TR4 t4:game/draw.cpp:317 | basic TR4 code; TRNG is not known to change it
O8 OBJ14: color of an object | TRNGCE | same | same | MATCHES | by TR4 t4:game/draw.cpp:317 | basic TR4 code; TRNG is not known to change it
O8 OBJ14: color of an object | TombEngine | always | 4 floats per item | MATCHES | ten:Specific/level.cpp:246 | LoadItems
O10: AI objects in a table of their own | TR4 | yes | LoadAIInfo | MATCHES | t4:specific/file.cpp:1196 | 
O10: AI objects in a table of their own | TR5 | yes | LoadAIInfo | MATCHES | t5:specific/file.cpp:1123 | 
O10: AI objects in a table of their own | TRNG | yes | not visible | CANNOT CHECK | - | LoadAIInfo of TRNG-CE has no Italian comments
O10: AI objects in a table of their own | TRNGCE | yes | LoadAIInfo | MATCHES | ce:tomb4/specific/file.cpp:372 | 
O10: AI objects in a table of their own | TombEngine | yes | read | MATCHES | ten:Specific/level.cpp:1329 | 
OBJ11: Clear body of an item hides it in mirrors | TombEngine | yes | items with the flag are left out of a mirror | MATCHES | ten:Renderer/RendererDraw.cpp:2864 | it still is Clear body too: trigger.cpp:260
OBJ12: skin mesh | TombEngine | yes | skinIndex | MATCHES | ten:Specific/level.cpp:395 | 
OBJ13: which statics shatter | TR4 | 50-59 | shots break 50-57; 58 and 59 only vehicles and enemies | MATCHES | t4:game/control.cpp:2473 | bike.cpp:857, lara1gun.cpp:910; worth a word in the text
OBJ13: which statics shatter | TR5 | none: the catalog has no Statics.xml | 50-59 (shots 50-57) | DIFFERS | t5:game/control.cpp:1886 | gladiatr.cpp:231; editor TrCatalog.cs:312
OBJ13: which statics shatter | TRNG | 50-59 | as TR4 | MATCHES | by TR4 t4:game/control.cpp:2473 | basic TR4 code; TRNG is not known to change it
OBJ13: which statics shatter | TRNGCE | 50-59 | as TR4 | MATCHES | by TR4 t4:game/control.cpp:2473 | basic TR4 code; TRNG is not known to change it
OBJ13: which statics shatter | TombEngine | catalog or the flag of the wad | only shatterType of the wad, the slot number means nothing | DIFFERS | ten:Specific/level.cpp:580 | tested at Game/control/los.cpp:208; D11

### Lights

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
L1 L2 LIT1: light types | TR4 | all | sun, point, spot, shadow, fog bulb | MATCHES | t4:specific/lighting.cpp:200 | 
L1 L2 LIT1: light types | TR5 | all | same | MATCHES | t5:specific/lighting.cpp:90 | 
L1 L2 LIT1: light types | TRNG | all | same | MATCHES | by TR4 t4:specific/lighting.cpp:200 | basic TR4 code; TRNG is not known to change it
L1 L2 LIT1: light types | TRNGCE | all | same | MATCHES | by TR4 t4:specific/lighting.cpp:200 | basic TR4 code; TRNG is not known to change it
L1 L2 LIT1: light types | TombEngine | all | types 0-4 | MATCHES | ten:Renderer/RendererCompatibility.cpp:543 | 
L4 LIT6: color of a fog bulb | TR4 | no | only the red byte, as density | MATCHES | t4:specific/drawroom.cpp:422 | at most 20 fog bulbs in a level, the rest are dropped (drawroom.cpp:414): the editor does not say so
L4 LIT6: color of a fog bulb | TR5 | yes | r, g, b used | MATCHES | t5:specific/drawroom.cpp:542 | 
L4 LIT6: color of a fog bulb | TRNG | no | not visible | CANNOT CHECK | - | fog drawing of the old DLL not visible
L4 LIT6: color of a fog bulb | TRNGCE | no | not visible | CANNOT CHECK | - | fog drawing of the old DLL not visible
L4 LIT6: color of a fog bulb | TombEngine | yes | used | MATCHES | ten:Renderer/RendererCompatibility.cpp:584 | 
L5 LIT5: dynamic shadows of point and spot lights | TombEngine | yes | CastShadows chooses the shadow light | MATCHES | ten:Renderer/RendererFrame.cpp:752 | a sun writes the flag too and never casts (RendererDraw.cpp:145)
L6 LIT2: 32-bit room light | TR4 | no | 16 bit | MATCHES | t4:specific/drawroom.cpp:98 | 
L6 LIT2: 32-bit room light | TR5 | 24 bit | 32-bit color | MATCHES | t5:specific/drawroom.cpp:410 | 
L6 LIT2: 32-bit room light | TRNG | option | not visible | CANNOT CHECK | - | InsertRoom is a placeholder
L6 LIT2: 32-bit room light | TRNGCE | option | not visible | CANNOT CHECK | - | InsertRoom is a placeholder
L6 LIT2: 32-bit room light | TombEngine | 24 bit | float color | MATCHES | ten:Renderer/RendererCompatibility.cpp:491 | 
K1: 20 lights per room | TR4 | 20 | at most 21 in use | MATCHES | t4:specific/lighting.cpp:333 | 
K1: 20 lights per room | TR5 | 20 | CurrentLights[21], 64 per roomlet | MATCHES | t5:global/types.h:644 | 
K1: 20 lights per room | TRNG | 20 | not visible | CANNOT CHECK | - | no TRNG source
K1: 20 lights per room | TRNGCE | 20 | not visible | CANNOT CHECK | - | no TRNG source
K1: 20 lights per room | TombEngine | no limit | 48 drawn, sorted; fog bulbs 32 | MATCHES | ten:Renderer/RendererEnums.h:22 | a soft limit the editor does not name

### Textures

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
X1a: blend modes without the option | TR4 | 2 | rooms and objects draw drawtype 0-2 | MATCHES | t4:specific/output.cpp:148 | 
X1a: blend modes without the option | TR5 | 2 | 0-2 | MATCHES | t5:specific/output.cpp:1593 | 
X1a: blend modes without the option | TRNG | 2 | 0-2 | MATCHES | by TR4 t4:specific/output.cpp:148 | basic TR4 code; TRNG is not known to change it
X1a: blend modes without the option | TRNGCE | 2 | 0-2 | MATCHES | by TR4 t4:specific/output.cpp:148 | basic TR4 code; TRNG is not known to change it
X1a: blend modes without the option | TombEngine | 8 | opaque/additive/subtract/exclude/screen/lighten/alpha test/distortion all have a state | MATCHES | ten:Renderer/Native/DirectX11/DX11GraphicsDevice.cpp:146 | 
X1b X2: 6 modes with GameEnableExtraBlendingModes | TR4 | 6 | a face above 2 is skipped: it is invisible | DIFFERS | t4:specific/output.cpp:148 | needs a FLEP exe
X1b X2: 6 modes with GameEnableExtraBlendingModes | TRNG | 6 | not visible | CANNOT CHECK | - | no TRNG source
X1b X2: 6 modes with GameEnableExtraBlendingModes | TRNGCE | 6 | optional FLEP patch "New blending modes" | CANNOT CHECK | ce:dllmain.cpp:144 | 
X3 TEX4: bump maps | TR4 | yes | used | MATCHES | t4:specific/drawroom.cpp:823 | 
X3 TEX4: bump maps | TR5 | no (the compiler writes them) | the engine draws them | DIFFERS | t5:specific/drawroom.cpp:1109 | loaded at file.cpp:532
X3 TEX4: bump maps | TRNG | yes | used | MATCHES | by TR4 t4:specific/drawroom.cpp:823 | basic TR4 code; TRNG is not known to change it
X3 TEX4: bump maps | TRNGCE | yes | used | MATCHES | by TR4 t4:specific/drawroom.cpp:823 | basic TR4 code; TRNG is not known to change it
X3 TEX4: bump maps | TombEngine | yes | normal maps; the compiler makes them from the bump level when there is no file | MATCHES | ten:Renderer/RendererCompatibility.cpp:66 | 
X4: double sided flag | TR4 | yes | bit 15 of the texture number | MATCHES | t4:specific/drawroom.cpp:626 | 
X4: double sided flag | TR5 | yes | bit 15 | MATCHES | t5:specific/drawroom.cpp:91 | 
X4: double sided flag | TRNG | yes | bit 15 | MATCHES | by TR4 t4:specific/drawroom.cpp:626 | basic TR4 code; TRNG is not known to change it
X4: double sided flag | TRNGCE | yes | bit 15 | MATCHES | by TR4 t4:specific/drawroom.cpp:626 | basic TR4 code; TRNG is not known to change it
X5: page size 256 | TR4 | 256 | 0x10000 texels per page | MATCHES | t4:specific/file.cpp:410 | 
X5: page size 256 | TR5 | 256 | same | MATCHES | t5:specific/file.cpp:513 | 
X5: page size 256 | TRNG | 256 | same | MATCHES | by TR4 t4:specific/file.cpp:410 | basic TR4 code; TRNG is not known to change it
X5: page size 256 | TRNGCE | 256 | same | MATCHES | by TR4 t4:specific/file.cpp:410 | basic TR4 code; TRNG is not known to change it
X8: font and sky texture | TR4 | yes | both loaded | MATCHES | t4:specific/file.cpp:573 | 
X8: font and sky texture | TR5 | yes | both | MATCHES | t5:specific/file.cpp:619 | sky at 630
X8: font and sky texture | TRNG | yes | both | MATCHES | by TR4 t4:specific/file.cpp:573 | basic TR4 code; TRNG is not known to change it
X8: font and sky texture | TRNGCE | yes | both | MATCHES | by TR4 t4:specific/file.cpp:573 | basic TR4 code; TRNG is not known to change it
X8: font and sky texture | TombEngine | both | only the sky is read; the font of the level does not exist in the file | DIFFERS | ten:Specific/level.cpp:848 | 
X9: half pixel correction | TR4 | yes | AdjustUV | MATCHES | t4:specific/file.cpp:1291 | 
X9: half pixel correction | TR5 | yes | same scheme | MATCHES | t5:specific/file.cpp:185 | 
X9: half pixel correction | TRNG | yes | AdjustUV | MATCHES | by TR4 t4:specific/file.cpp:1291 | basic TR4 code; TRNG is not known to change it
X9: half pixel correction | TRNGCE | yes | AdjustUV | MATCHES | by TR4 t4:specific/file.cpp:1291 | basic TR4 code; TRNG is not known to change it
A1: scrolling textures | TR4 | yes | only when the script sets UVRotate | MATCHES | t4:specific/output.cpp:1083 | without UVRotate the frames play as an animation
A1: scrolling textures | TR5 | yes | same | MATCHES | t5:specific/output.cpp:896 | 
A1: scrolling textures | TRNG | yes, per range | type and speed from the range word, 0 = script value | MATCHES | by TRNG-CE ce:trng/zPatchesTomb4.cpp:5846 | old Italian code
A1: scrolling textures | TRNGCE | yes | same | MATCHES | ce:trng/zPatchesTomb4.cpp:5846 | 
A1: scrolling textures | TombEngine | yes | direction and speed | MATCHES | ten:Renderer/RendererDraw.cpp:4034 | 
A2: video textures | TombEngine | yes | used | MATCHES | ten:Renderer/RendererDraw.cpp:4022 | 
A3: P frames, river, half, speed | TRNG | yes | 0x4000, 0x8000, 0xA000, 0xC000, fps in 0x1F00 | MATCHES | by TRNG-CE ce:trng/zPatchesTomb4.cpp:5834 | P frames stand still: :6094
A3: P frames, river, half, speed | TRNGCE | yes | same | MATCHES | ce:trng/structures.h:2249 | 
A3 limit: 40 animated ranges | TRNG | 40 | VetInfoRangeAnim[40] | MATCHES | by TRNG-CE ce:trng/structures.h:4942 | array inside the original DLL (GlobTomb4 at 0x101C9578)
A3 limit: 40 animated ranges | TRNGCE | 40 | same | MATCHES | ce:trng/structures.h:4942 | 

### Sounds

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
G2: size of the sound map | TR4 | 370 | MAX_SAMPLES 370 | MATCHES | t4:global/types.h:59 | 
G2: size of the sound map | TR5 | 450 | 450 | MATCHES | t5:global/types.h:26 | 
G2: size of the sound map | TRNG | 2048 | ids up to 0x591 are used, the size itself is not visible | CANNOT CHECK | ce:trng/zPatchesTomb4.cpp:3780 | more than 370 for sure
G2: size of the sound map | TRNGCE | 2048 | same | CANNOT CHECK | ce:trng/zPatchesTomb4.cpp:3780 | 
G2: size of the sound map | TombEngine | 4096 | size is read from the file | MATCHES | ten:Sound/sound.h:15 | the constant itself is not used
SND4: flood flip effect needs its sound | TR4 | yes | SFX_WATER_FLUSHES | MATCHES | t4:game/effects.cpp:190 | 
SND4: flood flip effect needs its sound | TRNG | yes | same | MATCHES | by TR4 t4:game/effects.cpp:190 | basic TR4 code; TRNG is not known to change it
SND4: flood flip effect needs its sound | TRNGCE | yes | same | MATCHES | by TR4 t4:game/effects.cpp:190 | basic TR4 code; TRNG is not known to change it
K1: number of samples | TR4 | 256 | DS_Buffers[256] | MATCHES | t4:specific/dxsound.cpp:24 | 
K1: number of samples | TR5 | 256 | DS_Buffers[256] | MATCHES | t5:specific/dxsound.cpp:15 | 
K1: number of samples | TRNG | 256 | not visible | CANNOT CHECK | - | no TRNG source
K1: number of samples | TRNGCE | 256 | not visible | CANNOT CHECK | - | no TRNG source
K1: number of samples | TombEngine | 32768 | 8192; a higher index is refused with a log line | DIFFERS | ten:Sound/sound.cpp:85 | SOUND_MAX_SAMPLES sound.h:12

### Cameras

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
C1: locked camera | TR4 | yes | used | MATCHES | t4:game/control.cpp:771 | 
C1: locked camera | TR5 | yes | flags & 3 | MATCHES | t5:game/control.cpp:2444 | 
C1: locked camera | TRNG | yes | used | MATCHES | by TR4 t4:game/control.cpp:771 | basic TR4 code; TRNG is not known to change it
C1: locked camera | TRNGCE | yes | used | MATCHES | by TR4 t4:game/control.cpp:771 | basic TR4 code; TRNG is not known to change it
C1: locked camera | TombEngine | yes | used | MATCHES | ten:Game/control/trigger.cpp:654 | TO_CAMERA
C2: sniper camera | TR4 | no | bit 0x2 not tested | MATCHES | t4:game/control.cpp:771 | 
C2: sniper camera | TR5 | yes | SniperCamActive = flags & 3 | MATCHES | t5:game/camera.cpp:212 | 
C2: sniper camera | TRNG | no | not tested | MATCHES | by TR4 t4:game/control.cpp:771 | basic TR4 code; TRNG is not known to change it
C2: sniper camera | TRNGCE | no | not tested | MATCHES | by TR4 t4:game/control.cpp:771 | basic TR4 code; TRNG is not known to change it
C2: sniper camera | TombEngine | no | none | MATCHES | ten:Game/LevelCamera.h:9 | 
C3: move timer | TR4 | yes | goes into camera.speed: the camera itself jumps, but its look target slides from one camera with a target to the next unless the timer is 0 | MATCHES | t4:game/control.cpp:782; t4:game/camera.cpp:1289-1303 | seen in the original game: 0 jumps, 10 slides
C3: move timer | TR5 | yes | same | MATCHES | t5:game/control.cpp:2455; t5:game/camera.cpp:237-256 | read only
C3: move timer | TRNG | yes | not visible | CANNOT CHECK | - | camera code is a placeholder
C3: move timer | TRNGCE | yes | not visible | CANNOT CHECK | - | camera code is a placeholder
C3: move timer | TombEngine | yes | speed of the camera | MATCHES | ten:Game/control/trigger.cpp:677 | 
C4: glide out | TR4 | no | flag 4 is never read | MATCHES | t4:game/control.cpp:782 | 
C4: glide out | TR5 | no | never read | MATCHES | t5:game/camera.cpp:212 | 
C4: glide out | TRNG | yes | not visible | CANNOT CHECK | - | no TRNG source
C4: glide out | TRNGCE | yes | optional FLEP patch "Enable gliding camera" | CANNOT CHECK | ce:dllmain.cpp:348 | then not a feature of TRNG or TRNG-CE itself
C4: glide out | TombEngine | no | "Unused for now but exists in the editor" | MATCHES | ten:Game/LevelCamera.h:12 | compiler writes a dead bit
C5: flyby cameras | TR4 | yes | used | MATCHES | t4:specific/file.cpp:982 | 
C5: flyby cameras | TR5 | yes | used | MATCHES | t5:specific/file.cpp:896 | 
C5: flyby cameras | TRNG | yes | used | MATCHES | by TR4 t4:specific/file.cpp:982 | basic TR4 code; TRNG is not known to change it
C5: flyby cameras | TRNGCE | yes | used | MATCHES | by TR4 t4:specific/file.cpp:982 | basic TR4 code; TRNG is not known to change it
C5: flyby cameras | TombEngine | yes | used | MATCHES | ten:Game/spotcam.cpp:196 | 
C5 limit: flyby sequence number, number of cameras | TR4 | 0-255, no count limit | SpotRemap[8], CameraCnt[8]: numbers 0-7; SpotCam[128]; nothing is checked | DIFFERS | t4:game/spotcam.cpp:240 | arrays at :12, :49; what the numbers from 8 on change: section 4, entry 4
C5 limit: flyby sequence number, number of cameras | TR5 | 0-255, no count limit | numbers 0-15; SpotCam[256] | DIFFERS | t5:game/spotcam.cpp:96 | arrays at :15, :25
C5 limit: flyby sequence number, number of cameras | TRNG | 0-255 | not visible | CANNOT CHECK | - | the sequence table is not in TRNG-CE
C5 limit: flyby sequence number, number of cameras | TRNGCE | 0-255 | not visible | CANNOT CHECK | - | the sequence table is not rewritten; SpotCam[320] is TRNG-CE only
C5 limit: flyby sequence number, number of cameras | TombEngine | 0-255 | a map, any number | MATCHES | ten:Game/spotcam.cpp:203 | 
C6: depth of field | TombEngine | yes | mode, distance, range, strength used | MATCHES | ten:Renderer/RendererPostProcess.cpp:10 | 
CAM7a: flyby flag bit 1 | TR4 | Track entity position | used, the item is in the timer field | MATCHES | t4:game/spotcam.cpp:79 | 
CAM7a: flyby flag bit 1 | TR5 | Vignette | with timer < 0 the vignette, with timer >= 0 SLOW MOTION for that time | DIFFERS | t5:game/spotcam.cpp:518 | drawn at output.cpp:1420
CAM7a: flyby flag bit 1 | TRNG | Track entity position | not visible | CANNOT CHECK | - | no TRNG source
CAM7a: flyby flag bit 1 | TRNGCE | Track entity position | not visible | CANNOT CHECK | - | no TRNG source
CAM7a: flyby flag bit 1 | TombEngine | Vignette | no vignette is drawn (TODO in the renderer); the flag only hides Lara | DIFFERS | ten:Renderer/RendererDraw2D.cpp:346 | RendererFrame.cpp:451
CAM7b: flyby flag bit 8 | TR4 | Freeze camera (Timer field) | holds for the timer | MATCHES | t4:game/spotcam.cpp:435 | 
CAM7b: flyby flag bit 8 | TR5 | Freeze camera (Timer field) | SP_QUAKE: shakes the camera, timer = strength | DIFFERS | t5:game/spotcam.cpp:529 | 
CAM7b: flyby flag bit 8 | TRNG | Freeze camera (Timer field) | flag 0x100 holds; TRNG-CE file has no Italian comments | CANNOT CHECK | ce:tomb4/game/spotcam.cpp:240 | as TR4 in TRNG-CE
CAM7b: flyby flag bit 8 | TRNGCE | Freeze camera (Timer field) | flag 0x100 holds; TRNG-CE file has no Italian comments | CANNOT CHECK | ce:tomb4/game/spotcam.cpp:240 | as TR4 in TRNG-CE
CAM7b: flyby flag bit 8 | TombEngine | Freeze camera (Timer field) | holds, with ease out and in | MATCHES | ten:Game/spotcam.cpp:409 | 
CAM7c: flyby flag bits 12, 13 | TR4 | Unused | only set a variable that nothing else reads | MATCHES | t4:game/spotcam.cpp:306 | 
CAM7c: flyby flag bits 12, 13 | TR5 | fades | used | MATCHES | t5:game/spotcam.cpp:351 | 
CAM7c: flyby flag bits 12, 13 | TRNG | Unused | not visible | CANNOT CHECK | - | TRNG-CE: only the same variable (tomb4/game/spotcam.cpp:104)
CAM7c: flyby flag bits 12, 13 | TRNGCE | Unused | not visible | CANNOT CHECK | - | TRNG-CE: only the same variable (tomb4/game/spotcam.cpp:104)
CAM7c: flyby flag bits 12, 13 | TombEngine | fades | used | MATCHES | ten:Game/spotcam.cpp:620 | 
CAM7d: bit 4 hides Lara | TR4 | Focus on last head position | used so | MATCHES | t4:game/spotcam.cpp:66 | 
CAM7d: bit 4 hides Lara | TR5 | Hide Lara | SCNoDrawLara | MATCHES | t5:game/draw.cpp:812 | 
CAM7d: bit 4 hides Lara | TombEngine | Hide Lara | used | MATCHES | ten:Game/spotcam.cpp:748 | 
CAM8: smooth pause of a flyby | TombEngine | yes | ease out, hold, ease in | MATCHES | ten:Game/spotcam.cpp:402 | 

### Wads and animations

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
W2 CAT1: slot of the horizon | TR4 | 459 | 459 | MATCHES | t4:game/draw.cpp:669 | 
W2 CAT1: slot of the horizon | TR5 | 459 | 454 (459 is no slot of the horizon; 460 slots in all) | DIFFERS | t5:game/draw.cpp:464 | WadMoveable.cs:68 wrong, catalog right
W2 CAT1: slot of the horizon | TRNG | 459 | SLOT_HORIZON = 459 | MATCHES | by TRNG-CE ce:trng/structures.h:586 | old slot list
W2 CAT1: slot of the horizon | TRNGCE | 459 | 459 | MATCHES | ce:trng/structures.h:586 | 
W2 CAT1: slot of the horizon | TombEngine | 1350 | 1350 | MATCHES | ten:Objects/game_object_ids.h:1020 | 
W3: slots of waterfalls and optics | TR4 | 385, 423-425, 461, 462 | same | MATCHES | t4:game/objects.h:244 | enum values counted
W3: slots of waterfalls and optics | TR5 | fixed ids | 368, 410-412, 414-415, 456, 457 | MATCHES | t5:game/objects.cpp:501 | 
W3: slots of waterfalls and optics | TRNG | none | 385, 423-425, 461, 462, as TR4 | MATCHES | ce:trng/structures.h:512 | the editor means native TR4, so NG gets the same ids
W3: slots of waterfalls and optics | TRNGCE | none | 385, 423-425, 461, 462, as TR4 | MATCHES | ce:trng/structures.h:512 | the editor means native TR4, so NG gets the same ids
W4 CAT2: skin of Lara | TR4 | 8 | LARA_SKIN 8 | MATCHES | t4:game/objects.h:29 | enum counted
W4 CAT2: skin of Lara | TR5 | 8 | 8 | MATCHES | t5:game/objects.h:29 | enum counted
W4 CAT2: skin of Lara | TRNG | 8 | SLOT_LARA_SKIN = 8 | MATCHES | ce:trng/structures.h:135 | 
W4 CAT2: skin of Lara | TRNGCE | 8 | SLOT_LARA_SKIN = 8 | MATCHES | ce:trng/structures.h:135 | 
W4 CAT2: skin of Lara | TombEngine | catalog | ID_LARA_SKIN | MATCHES | ten:Renderer/RendererHelper.cpp:501 | 
ANM1: DisableInterpolation command | TombEngine | yes | read and used | MATCHES | ten:Game/Animation/Commands.cpp:142 | 
ANM2: sound conditions | TR4 | land, water | 0xC000 mask | MATCHES | t4:game/control.cpp:2679 | 
ANM2: sound conditions | TR5 | land, water | same | MATCHES | t5:game/control.cpp:3250 | 
ANM2: sound conditions | TRNG | land, water | same | MATCHES | by TR4 t4:game/control.cpp:2679 | basic TR4 code; TRNG is not known to change it
ANM2: sound conditions | TRNGCE | land, water | same | MATCHES | by TR4 t4:game/control.cpp:2679 | basic TR4 code; TRNG is not known to change it
ANM2: sound conditions | TombEngine | + quicksand, underwater | both | MATCHES | ten:Game/Animation/Commands.cpp:116 | 
ANM3: foot conditions of flip effects | TR4 | yes | 0xC000 mask | MATCHES | t4:game/control.cpp:2711 | 
ANM3: foot conditions of flip effects | TR5 | yes | same | MATCHES | t5:game/control.cpp:3283 | 
ANM3: foot conditions of flip effects | TRNG | yes | same | MATCHES | by TR4 t4:game/control.cpp:2711 | basic TR4 code; TRNG is not known to change it
ANM3: foot conditions of flip effects | TRNGCE | yes | same | MATCHES | by TR4 t4:game/control.cpp:2711 | basic TR4 code; TRNG is not known to change it
ANM3: foot conditions of flip effects | TombEngine | no | none | MATCHES | ten:Game/Animation/Commands.cpp:133 | 
ANM4: animation blending | TombEngine | yes | frames and curve used | MATCHES | ten:Game/Animation/Animation.cpp:236 | 
H3: Lara type and weather in the level | TR5 | yes | both used | MATCHES | t5:specific/file.cpp:1242 | rain and snow: specificfx.cpp:1100

### Limits and zones

question | engine | the editor says | the engine does | verdict | proof | remark
--- | --- | --- | --- | --- | --- | ---
K1: rooms | TR4 | 1023 | more than 1024 are refused; rooms above 255 break the outside table (bytes) | MATCHES | t4:specific/file.cpp:621 | safe 255 is right: setup.cpp:1742
K1: rooms | TR5 | 1023 | no check | MATCHES | t5:specific/file.cpp:666 | 
K1: rooms | TRNG | 1023 | table of 512, written for every room without a test | DIFFERS | by TRNG-CE ce:trng/zPatchesTomb4.cpp:3815 | the array lies inside the original DLL (GlobTomb4 at 0x101C9578), so 512 is TRNG own; old Italian code
K1: rooms | TRNGCE | 1023 | VetRoomMain[512]: room 512 and up overwrite the structure behind it | DIFFERS | ce:trng/structures.h:3702 | 
K1: rooms | TombEngine | no limit | int16 in several fields; 256 drawn at once | MATCHES | ten:Renderer/RendererEnums.h:65 | 
K1: moveables | TR4 | 1024 (safe 256) | items[256], loader writes past it | DIFFERS | t4:specific/file.cpp:1118 | the compiler warns twice; 1024 needs TRNG
K1: moveables | TR5 | 256 | items[256], no check | MATCHES | t5:specific/file.cpp:1068 | 
K1: moveables | TRNG | 1024 | a table by item number has 1024 places | MATCHES | by TRNG-CE ce:trng/structures.h:3580 | inside the original DLL (GlobTomb4.BasePushables)
K1: moveables | TRNGCE | 1024 | 1024 with created items | MATCHES | ce:trng/zPatchesTomb4.cpp:514 | 
K1: moveables | TombEngine | no limit | vector + 1024 spawned; a trigger reaches 0-1023, the compiler warns | MATCHES | ten:Game/control/trigger.h:11 | "Trigger parameter is too big" names no limit
K1: boxes 2047 / overlaps 16384 | TR4 | 2047 / 16384 | box & 2047, 2047 = none; index & 0x3FFF | MATCHES | t4:game/box.cpp:225 | 
K1: boxes 2047 / overlaps 16384 | TR5 | 2047 / 16384 | same | MATCHES | t5:game/box.cpp:160 | 
K1: boxes 2047 / overlaps 16384 | TRNG | same | not visible | CANNOT CHECK | - | box code is a placeholder
K1: boxes 2047 / overlaps 16384 | TRNGCE | same | not visible | CANNOT CHECK | - | box code is a placeholder
K1: boxes 2047 / overlaps 16384 | TombEngine | no limit | vectors, int | MATCHES | ten:Game/control/box.cpp:1783 | 
K1: vertices of a room | TR4 | 65536 | clip flags and vertex buffer hold 8192 | DIFFERS | t4:specific/gamemain.cpp:182 | buffer at :179
K1: vertices of a room | TR5 | 65536 | 1024 per roomlet, and the compiler writes the whole room as ONE roomlet | DIFFERS | t5:specific/output.cpp:34 | filled at drawroom.cpp:86; the size could be of the decompilation
K1: vertices of a room | TRNG | 65536 | not visible | CANNOT CHECK | - | no TRNG source
K1: vertices of a room | TRNGCE | 65536 | not visible | CANNOT CHECK | - | no TRNG source
K1: vertices of a room | TombEngine | no limit | vector | MATCHES | ten:Renderer/RendererCompatibility.cpp:491 | 
K1: texture infos | TR4 | 32767 | room faces mask 0x3FFF: 16384; objects 0x7FFF | DIFFERS | t4:specific/drawroom.cpp:626 | 
K1: texture infos | TR5 | 32767 | roomlets mask 0x3FFF: 16384 | DIFFERS | t5:specific/drawroom.cpp:92 | 
K1: texture infos | TRNG | 32767 | not visible | CANNOT CHECK | - | room drawing not visible
K1: texture infos | TRNGCE | 32767 | not visible | CANNOT CHECK | - | room drawing not visible
K1: texture infos | TombEngine | no limit | none | MATCHES | ten:Specific/level.cpp:1295 | 
K2 K3: zones cross monkey swings and jumps | TR4 | yes | 0x2000 needs can_monkey, 0x800 can_jump | MATCHES | t4:game/box.cpp:232 | 
K2 K3: zones cross monkey swings and jumps | TR5 | yes | same | MATCHES | t5:game/box.cpp:160 | 
K2 K3: zones cross monkey swings and jumps | TRNG | yes | not visible | CANNOT CHECK | - | box code is a placeholder
K2 K3: zones cross monkey swings and jumps | TRNGCE | yes | not visible | CANNOT CHECK | - | box code is a placeholder
K2 K3: zones cross monkey swings and jumps | TombEngine | yes | same flags | MATCHES | ten:Game/control/box.cpp:1805 | 
K5 PATH1: which zones enemies search | TR4 | skeleton, basic, crocodile, human; flyers every box | same; the crocodile searches its zone only on land, in water every box | MATCHES | t4:game/lot.cpp:181 | croc.cpp:275
K5 PATH1: which zones enemies search | TR5 | skeleton, basic, crocodile, human; flyers every box | only basic, human and flyer: no enemy uses the skeleton or the crocodile zone | DIFFERS | t5:game/lot.cpp:149 | all assignments: 149, 160, 171, 179
K5 PATH1: which zones enemies search | TRNG | as TR4 | not visible | CANNOT CHECK | - | InitialiseSlot not rewritten
K5 PATH1: which zones enemies search | TRNGCE | as TR4 | not visible | CANNOT CHECK | - | InitialiseSlot not rewritten
K5 PATH1: which zones enemies search | TombEngine | all but crocodile; flyers every box | same six zones, "amphibious" in place of crocodile | MATCHES | ten:Game/control/lot.cpp:219 | search: box.cpp:1796

## 2. Counts

engine | MATCHES | DIFFERS | CANNOT CHECK
--- | --- | --- | ---
TR4 | 66 | 9 | 0
TR5 | 57 | 17 | 0
TRNG | 44 | 1 | 26
TRNGCE | 45 | 1 | 25
TombEngine | 75 | 5 | 0

Left out:
- NG header chunks, floor data of NG triggers and the trigger catalogs (T2, T8 names, TRG1-TRG5, script id chunks): another agent checks them.
- Answers that are "no" or "same" for all five engines and rest on the format or on the editor: R9, R10, R11, L3, O9, G1, W1, H2, X6, X7, FMT, FLOW, IDE.
- Questions about the editor alone: G3, G4, W5 (mesh and frame size), W7, H1, H4, LIT3, LIT4, SND1-3, SND5, WAD1, WAD2, SET1-7, CAT3, MSH1, MSH2, ANI2, LIM1, LIM3, LIM4, TEX6.
- Not checked: ANM5, X6 (which formats the engines choose at run time), WorldDimensions and FloorHeight, room face count 2800.

## 3. The disagreements of the inventory: which side is right

id | right in the engine
--- | ---
2a-1, D8 bump maps TR5 | The compiler. TR5 loads and draws them (t5:specific/file.cpp:532, drawroom.cpp:1109). The window's "no" is wrong.
2a-2b extra blend modes | Neither by itself. Native TR4 draws no level face above mode 2 (t4:specific/output.cpp:148), so the modes need a FLEP exe. The compiler should lower a stored mode when the option is off.
2a-3, D18 quicksand in TR4, TR5 | The window's "no". The bit 0x4 is dead there.
2a-4, D17 cameras | Locked: used in TR4, TR5, TEN. Sniper: TR5 only. Glide out: read by none of TR4, TR5, TEN (optional FLEP patch for NG). Move timer: used in TEN; in TR4, TR5 and TRNG 0 makes the view jump to the new target and any other number makes it slide.
2a-5, D1 flip groups | Room for 10 in TR4, 255 in TR5, 32 in TRNG and TRNG-CE, 256 in TEN. The editor's 14 is wrong for TR4 only.
2a-7 reverb | Neither. Native TR4 and TR5 play no reverb at all (the call is commented out). Extra presets are a FLEP patch.
2a-11 horizon TR5 | The catalog: 454. WadMoveable.GetHorizon (459) is wrong.
2b-12 slope in TEN | SectorTextures (36 degrees). IllegalSlopes and IsSteep were wrong for TEN; all three have the 36 degrees now.
2b-14, D10 limits | TR4 and TR5 have 256 places, so exactly 256 items load but leave no place for created items (bullets, flares). ">=" of the compiler is the better answer.
2b-16 font in TEN | The compiler. TEN reads a sky and no font.
D4 script ids | NG only. TEN and native TR4 read none.
D5 color of a fog bulb | TR4: only red counts, as density. TR5 and TEN: the color counts.
D11 shatter in TEN | The flag of the wad. The slot number is never asked.
D12 quick start in TRNG-CE | A question of the launcher, not of the engine: not checked.
D14 alpha test | TEN only, as in the window.
D21, D16 colors | Not a question that these engine sources settle.
Others (TR1-TR3, TRX) | Not my engines.

## 4. DIFFERS, sorted by what a level builder would notice

Each was read a second time with the aim to disprove it.

1. TR5, vertices of a room. The compiler writes a room as one roomlet, the engine has a buffer for 1024 vertices and no check (t5:specific/output.cpp:34, drawroom.cpp:86).
   Input: a TR5 room of 20 x 20 with walls and an imported object, 1100 vertices. Result: memory behind the buffer is overwritten, wrong picture or crash.
   Correction: warn above 1024 for TR5 (RoomVertexCount 1024), later split into roomlets. Doubt: the size 1024 could be a choice of the decompilation.
2. TR4 native, moveables. items[256], the loader writes past it (t4:specific/file.cpp:1118). Input: 300 moveables. The compiler only warns and names 1024.
   Correction: ItemMaxCount 256 for native TR4, 1024 for NG only (TRNG needs its own limits, it has no Limits.xml).
3. TR4 native, flip groups 10-14. flipmap[10] (t4:game/control.cpp:60). Input: flip group 12 with a flip trigger. Correction: MaxGroup 9 for native TR4.
4. TR4 and TR5, flyby sequences. TR4 has 8 (numbers 0-7) and 128 cameras, TR5 16 (0-15) and 256 cameras, nothing is checked (t4:game/spotcam.cpp:240, t5:game/spotcam.cpp:96).
   Input: sequence 9 in TR4. Correction: a limit per engine and a warning.
   What a number above 7 changes, read as assembler in the original tomb4.exe (0x45F490 fills the table at the start of the level, 0x45F6EF reads it when a sequence starts).
   The table starts at 0x7F57C8. Behind it lie: 8 and 9 the number of the camera where the last sequence was (0x7F57D0), 10 and 11 the number of the last sequence (0x7F57D2),
   12 to 15 the field of view of the camera and its old value (0x7F57D4, 0x7F57D6), 16 to 23 nothing that the code names, from 24 on the look targets of the running sequence (0x7F57E0).
   So sequence 8 plays right when it is the first one after the level was loaded, as in a small level that was played. After any other sequence, or a second time, the game
   reads the place of that camera as the table entry and plays another sequence or none. 10 and above are wrong from the first time on, 12 to 15 because the game sets the field of view at every
   moment. 8 and 9 were not played after another sequence. For TR5 only the size of the table is known (t5:game/spotcam.cpp:25).
5. TR5, finish trigger. The number and the start position are ignored: always the next level (t5:game/control.cpp:2517). Input: finish level 5 in level 2 goes to 3.
   Correction: TriggerCheck and PlayabilityText: unused in TR5.
6. TR5, secret trigger. No case in TestTriggers. Input: target Secret 1: nothing happens. Correction: do not offer it for TR5 (NgParameterInfo.cs:76), or warn.
7. TR5, flyby flag 8. Shakes the camera, the timer is the strength (t5:game/spotcam.cpp:529); the editor says "Freeze camera (Timer field)".
   Input: flag 8, timer 60. Correction: another name for TR5: "Quake (Timer field)".
8. TR5, flyby flag 1. "Vignette" only with a timer below 0, else slow motion for that time. Input: flag 1, timer 30. Correction: "Vignette (timer -1) / slow motion".
9. TEN, flyby flag 1. No vignette exists, the flag only hides Lara (ten:Renderer/RendererDraw2D.cpp:346). Correction: "Vignette (not drawn yet, hides Lara)".
10. TEN, room effect Reflection in a water room. The compiler writes 0x200, which is "no caustics" in TEN (ten:Renderer/RendererDraw.cpp:3372).
    Input: water room, effect Reflection: the caustics are gone. Correction: leave out the case Reflection in TombEngine/Rooms.cs:206.
11. TR5, light effects of a room (movement, glow, mist, reflection). Nothing moves or glows (t5:specific/drawroom.cpp:327). Input: any effect, strength 3.
    Correction: HasLightEffect no for TR5, or write water vertices.
12. TR4 and TR5 native, reverb. Nothing plays (t4:game/laramisc.cpp:550, t5:game/laramisc.cpp:663). Correction: say that native TR4 and TR5 ignore it.
13. TR4 native, extra blend modes. Input: Screen with the option on, on the retail exe: the face is invisible. Correction: name FLEP in the text of the option, warn for native TR4.
14. TR5, "no lens flare". The bit makes a gas room for soldiers, the lens flare stays (t5:game/hitman.cpp:199). Correction: SupportsLensflare no for TR5, or the name "Gas room".
15. TR4 and TR5, footstep sounds Custom1 and Custom2. The table has 14 entries (t4:game/footprnt.cpp:33). Input: Custom1: a random sound. Correction: last sound OldMetal for native TR4 and TR5.
16. TR5, bump maps. The engine has them, the window hides them. Input: TR4 level with bumps switched to TR5. Correction: HasBumpMaps yes for TR5.
17. TR5, horizon in the 3D view. 459 asked, 454 is right. Correction: WadMoveable.cs:68.
18. TEN, shatter. A static in the slot of SHATTER0 with the flag off is called breakable. Correction: ask the flag of the wad only for TEN.
19. TR5, shatter. 50-59 break in the engine, the editor has no static catalog for TR5 and says none, so "all but shatter" merges them. Correction: a Statics.xml with 50-59.
20. TEN, font texture. Offered and never used. Correction: split SupportsFontAndSkySettings.
21. TR5, beetle sector. Nothing reads it. Correction: SEC4 no for TR5.
22. TR4 and TR5, one shot of a CD trigger. The track plays once per set of code bits anyway (t4:game/control.cpp:1914). Correction: UsesOneShot no for PlayAudio in TR4, TR5.
23. TR4, room vertices above 8192 (t4:specific/gamemain.cpp:182). Input: imported geometry with 9000 vertices. Correction: RoomVertexCount 8192 for native TR4.
24. TR4 and TR5, texture infos above 16384 for room faces (mask 0x3FFF, t4:specific/drawroom.cpp:626, t5:specific/drawroom.cpp:92).
    Input: 20000 infos: rooms show wrong textures. Correction: TexInfos 16384 for native TR4 and TR5, or a warning for room faces.
25. TRNG and TRNG-CE, more than 512 rooms (ce:trng/structures.h:3702, zPatchesTomb4.cpp:3815). The table of flip rooms is written for every room.
    Input: 600 rooms. Correction: a warning above 512 for NG.
26. TEN, samples above 8192 are refused (ten:Sound/sound.cpp:85). Correction: SoundSampleCount 8192.
27. TR5, zone notes. No enemy uses the skeleton or the crocodile zone (t5:game/lot.cpp:149-179). Correction: NoEnemy for both in TR5.

Not a difference, but worth a word in the editor: TR4 drops all fog bulbs after the 20th of a level (t4:specific/drawroom.cpp:414); statics 58 and 59 of
TR4 do not break by shots; cold in NG hurts only in water; UVRotate in TR4 and TR5 scrolls only when the script asks for it; a trigger in TEN
reaches only targets 0-1023 (the compiler warns without naming the limit).
