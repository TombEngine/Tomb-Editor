# What the early engines do: TR1, TR2, TR3, TR1X, TR2X, TR3X

Read only; nothing was built or run. Every verdict comes from reading source.
Sources and the short names used in the proof column:
- `t1:` = [LostArtefacts/tr01](https://github.com/LostArtefacts/tr01)/src/ (the original TR1, git [0838a3e](https://github.com/LostArtefacts/tr01/tree/0838a3e4c1061ef90c8408c2c8fc5feb03863e4e)); `tr01/` = its root folder
- `x:` = lostartefacts/trx/src/trx/game/ (TRX, git 674c77e27; the rows about flip maps, 2283ab1b8); `trx/` = lostartefacts/trx/src/trx/; `docs/`, `data/` = lostartefacts/trx/docs, data
- `t2:` = arsunt/tr2main/ (patch of the original TR2, git f38bc90, partly decompiled)
- `t3:` = trxyebeep/tomb3-legacy/tomb3/ (TR3 with fixes, git 837015a); its CHANGELOG.md is one folder up
- editor = te-rules (git fb8b9b412)

How far a verdict reaches:
- TR1: read in the source of the original game. The three rows that stay CANNOT CHECK (O9, G4, K4) are no questions to an engine.
- TR2: TestTriggers, GetFloor, GetHeight, RefreshCamera, SearchLOT, CreateZone, PlaySoundEffect, HairControl have no body in tr2main. A size in `ARRAY_(address, type, [n])` is that of the original exe.
- TR3: tomb3-legacy raised some limits (CHANGELOG.md:14, 15, 108); those original values are unknown.
- TRX: "added by TRX" marks what the original game did not have. Rules that the editor supplies by injection count as right.

## 1. Counts

engine | MATCHES | DIFFERS | CANNOT CHECK | rows
--- | --- | --- | --- | ---
TR1 | 90 | 5 | 3 | 98
TR2 | 59 | 6 | 34 | 99
TR3 | 78 | 12 | 10 | 100
TR1X | 84 | 11 | 7 | 102
TR2X | 83 | 12 | 7 | 102
TR3X | 82 | 13 | 7 | 102

One cause can give several rows (R4 and R5).

## 2. Questions

question | engine | the editor says | the engine does | verdict | proof file:line | remark
--- | --- | --- | --- | --- | --- | ---
R1 quicksand | TR1 | no | only room flag 1 (water) is ever read | MATCHES | t1:types.h:252; t1:draw.c:72,83,256; t1:control.c:399,415; editor Tr1.cs | -
R1 quicksand | TR2 | no | flag 0x80 has no name and no reader | MATCHES | t2:global/types.h:214-216; t2:game/draw.cpp:60,83,402 | not all of Lara code is decompiled; compiler still writes 0x80 (case 3)
R1 quicksand | TR3 | yes | flag 0x80 = swamp, Lara wades and sinks | MATCHES | t3:global/types.h:318; t3:game/laramisc.cpp:387,411,644 | -
R1 quicksand | TR1X | yes | swamp from the room property of the injection | MATCHES | x:inject/editors/floor_data.c:253-285; x:rooms/geometry.c:550-572 | added by TRX for TR1X TR2X
R1 quicksand | TR2X | yes | swamp from the room property of the injection | MATCHES | x:inject/editors/floor_data.c:253-285; x:rooms/geometry.c:550-572 | added by TRX for TR1X TR2X
R1 quicksand | TR3X | yes | swamp from the room property of the injection | MATCHES | x:inject/editors/floor_data.c:253-285; x:rooms/geometry.c:550-572 | added by TRX for TR1X TR2X
R2 rain, snow as room type | TR1 | no | no such flag is read | MATCHES | t1:types.h:252; t1:file.c:225; editor Tr1.cs | -
R2 rain, snow as room type | TR2 | no | no weather in the room record | MATCHES | t2:specific/file.cpp:505-560 | -
R2 rain, snow as room type | TR3 | no | weather is of the level; the room only gates it by flag 0x20 | MATCHES | t3:game/effect2.cpp:996-1008; t3:game/control.cpp:2311 | "Outside" is what lets rain fall in a TR3 room
R2 rain, snow as room type | TR1X | no | no such room property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R2 rain, snow as room type | TR2X | no | no such room property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R2 rain, snow as room type | TR3X | no | no such room property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R3 light effect | TR1 | no | the room has an ambient number and no light mode | MATCHES | t1:file.c:202-203; editor Tr1.cs | -
R3 light effect | TR2 | yes | light mode drives the shade of vertices | MATCHES | t2:specific/output.cpp:515-538,634-681 | -
R3 light effect | TR3 | yes | by vertex flags 0x2000, 0x4000 and the water scheme | MATCHES | t3:specific/transform.cpp:316-360 | room flags 0x100, 0x200 and the light mode are not read for it
R3 light effect | TR1X | no | light mode normal | MATCHES | x:level/sections/rooms.c:399-400 | -
R3 light effect | TR2X | yes | light mode read and used | MATCHES | x:level/sections/rooms.c:401-403; data/trx/ship/cfg/shaders/lights_common.glsl:60-107 | names: see D2
R3 light effect | TR3X | yes | vertex flags move and glow | MATCHES | x:level/sections/rooms.c:140-151 | -
R4 reverb | TR1 | no | no reverb field, no such flag | MATCHES | t1:file.c:223-225; t1:mnsound.c:87-107; editor Tr1.cs | -
R4 reverb | TR2 | no | no field in the file | MATCHES | t2:specific/file.cpp:505-560 | -
R4 reverb | TR3 | yes | read into the room, then read by nothing | DIFFERS | t3:specific/file.cpp:235; t3:game/laramisc.cpp:613 | only a comment "S_SetReverbType call here" is left, so the PC game was a stub; a reverb is heard on the PlayStation or in TRX
R4 reverb | TR1X | yes | applied at the microphone room | MATCHES | x:camera/environment.c:148-153 | added by TRX (CHANGELOG 1929, 2395)
R4 reverb | TR2X | yes | applied at the microphone room | MATCHES | x:camera/environment.c:148-153 | added by TRX (CHANGELOG 1929, 2395)
R4 reverb | TR3X | yes | applied at the microphone room | MATCHES | x:camera/environment.c:148-153 | added by TRX (CHANGELOG 1929, 2395)
R5 reverb presets | TR3 | 5 (none, small, medium, large, pipe) | no preset does anything | DIFFERS | t3:game/laramisc.cpp:613 | same cause as R4
R5 reverb presets | TR1X | 5 (none, small, medium, large, pipe) | 3 presets; number 4 is clamped to 3 | DIFFERS | trx/av/audio_reverb.c:15,166-172,775 | Pipe sounds as Large
R5 reverb presets | TR2X | 5 (none, small, medium, large, pipe) | 3 presets; number 4 is clamped to 3 | DIFFERS | trx/av/audio_reverb.c:15,166-172,775 | Pipe sounds as Large
R5 reverb presets | TR3X | 5 (none, small, medium, large, pipe) | 3 presets; number 4 is clamped to 3 | DIFFERS | trx/av/audio_reverb.c:15,166-172,775 | Pipe sounds as Large
R6 damage and cold rooms | TR1 | no | no such flag is read | MATCHES | t1:types.h:252; t1:laramisc.c:10; editor Tr1.cs | lava is a sector type
R6 damage and cold rooms | TR2 | no | no room flag for it | MATCHES | t2:global/types.h:214-216; t3:global/types.h:311-319 | -
R6 damage and cold rooms | TR3 | no | no room flag for it | MATCHES | t2:global/types.h:214-216; t3:global/types.h:311-319 | -
R6 damage and cold rooms | TR1X | yes | damage hurts Lara; cold only makes her breath visible | MATCHES | x:lara/control.c:953; x:lara/breath.c:17 | added by TRX; "cold" has no exposure bar, so the word promises more than TRX does
R6 damage and cold rooms | TR2X | yes | damage hurts Lara; cold only makes her breath visible | MATCHES | x:lara/control.c:953; x:lara/breath.c:17 | added by TRX; "cold" has no exposure bar, so the word promises more than TRX does
R6 damage and cold rooms | TR3X | yes | damage hurts Lara; cold only makes her breath visible | MATCHES | x:lara/control.c:953; x:lara/breath.c:17 | added by TRX; "cold" has no exposure bar, so the word promises more than TRX does
R7 lens flare off | TR1 | no | no lens flares | MATCHES | t1:file.c:203-207; editor Tr1.cs | -
R7 lens flare off | TR2 | no | - | CANNOT CHECK | - | -
R7 lens flare off | TR3 | no | bit 0x80 is the swamp | MATCHES | t3:global/types.h:318 | -
R7 lens flare off | TR1X | no | bit read for TR4 levels only | MATCHES | x:level/sections/rooms.c:494 | -
R7 lens flare off | TR2X | no | bit read for TR4 levels only | MATCHES | x:level/sections/rooms.c:494 | -
R7 lens flare off | TR3X | no | bit read for TR4 levels only | MATCHES | x:level/sections/rooms.c:494 | -
R8 highest flip group | TR1 | 0, all rooms flip together | no group in the file; one flip state for all rooms | MATCHES | t1:file.c:223; t1:control.c:1159-1188; editor Tr1.cs | was DIFFERS; the editor was corrected
R8 highest flip group | TR2 | 14 | one state for all rooms, 10 trigger slots | DIFFERS | t2:global/vars.h:662 | -
R8 highest flip group | TR3 | 14 | FlipMap() swaps every room at once; 10 trigger slots | DIFFERS | t3:game/control.cpp:62,2105-2131 | -
R8 highest flip group | TR1X | 0 to 9 | groups 0-9 with the option, one group without | DIFFERS | x:rooms/common.c:35,531; editor Trx.cs:137-146 | right with the option; without it the number is dropped, and the build does not say so
R8 highest flip group | TR2X | 0 to 9 | groups 0-9 with the option, one group without | DIFFERS | x:rooms/common.c:35,531; editor Trx.cs:137-146 | right with the option; without it the number is dropped, and the build does not say so
R8 highest flip group | TR3X | 0 to 9 | groups 0-9 with the option, one group without | DIFFERS | x:rooms/common.c:35,531; editor Trx.cs:137-146 | right with the option; without it the number is dropped, and the build does not say so
R8b flip map number in a trigger | TR2 | any number to 1023 | index in a table of 10, not checked | DIFFERS | t3:game/control.cpp:62,1288; t2:global/vars.h:662 | TR2 trigger code not decompiled, table size is
R8b flip map number in a trigger | TR3 | any number to 1023 | index in a table of 10, not checked | DIFFERS | t3:game/control.cpp:62,1288; t2:global/vars.h:662 | TR2 trigger code not decompiled, table size is
R8b flip map number in a trigger | TR1X | 0 to 9, a warning above | index in a table of 10, not checked | MATCHES | x:rooms/const.h:4; x:rooms/common.c:643; x:rooms/triggers/flip.c:8-11 | was DIFFERS; the editor was corrected. The TRX team confirmed 0 to 9
R8b flip map number in a trigger | TR2X | 0 to 9, a warning above | index in a table of 10, not checked | MATCHES | x:rooms/const.h:4; x:rooms/common.c:643; x:rooms/triggers/flip.c:8-11 | was DIFFERS; the editor was corrected. The TRX team confirmed 0 to 9
R8b flip map number in a trigger | TR3X | 0 to 9, a warning above | index in a table of 10, not checked | MATCHES | x:rooms/const.h:4; x:rooms/common.c:643; x:rooms/triggers/flip.c:8-11 | was DIFFERS; the editor was corrected. The TRX team confirmed 0 to 9
R8b flip map number in a trigger | TR1 | 0 to 9, a warning above | table of 10, the number is not checked | MATCHES | t1:types.h:238; t1:control.c:749-777; editor Tr1.cs; editor TriggerMisreads.cs | 11 overwrites the pointer to the items (tr01/config/symbols.csv:2479, 0xcb3d0); the warning is right
R9 room ambient gray | TR1 | yes | one number, 0 bright to 8191 dark | MATCHES | t1:file.c:202; t1:output.c:266,271; editor Tr1.cs | -
R9 room ambient gray | TR2 | yes | two 13 bit numbers | MATCHES | t2:specific/file.cpp:513-514 | -
R9 room ambient gray | TR3 | no | vertices have color; the ambient that lights objects is one gray number | MATCHES | t3:specific/file.cpp:210; t3:specific/litesrc.cpp:269 | objects see the ambient gray; right for the walls
R9 room ambient gray | TR1X | yes | gray | MATCHES | x:level/sections/rooms.c:396-398 | -
R9 room ambient gray | TR2X | yes | gray | MATCHES | x:level/sections/rooms.c:396-398 | -
R9 room ambient gray | TR3X | no | as TR3 | MATCHES | x:level/sections/rooms.c:149,396-398 | objects see it gray
R10 automatic water glow | TR1 | no | every vertex of a water room gets a light that wobbles by up to 768 of 8192, by itself | DIFFERS | t1:3d_gen.c:570,631-635; t1:output.c:420; editor Tr1.cs | only the answer and the 3D view differ, the file is right; TRX does the same (x:output/water/tr123.c:70-85)
R10 automatic water glow | TR3 | no | TR3: only vertices with a flag glow | MATCHES | t3:specific/transform.cpp:316,349 | TR1 by the TRX branch only
R10 automatic water glow | TR2 | yes | every vertex of a water room wobbles in shade | MATCHES | t2:3dsystem/3d_gen.cpp:805-807 | -
R10 automatic water glow | TR1X | no | no | MATCHES | x:level/sections/rooms.c:140-151,399 | -
R10 automatic water glow | TR3X | no | no | MATCHES | x:level/sections/rooms.c:140-151,399 | -
R10 automatic water glow | TR2X | yes | yes | MATCHES | data/trx/ship/cfg/shaders/lights_tr12.glsl:73 | -
R11 room sprites | TR1 | yes | list in the room mesh, light of its vertex | MATCHES | t1:scalespr.c:142; editor Tr1.cs | -
R11 room sprites | TR2 | yes | drawn | MATCHES | t2:3dsystem/3d_gen.cpp:587 | -
R11 room sprites | TR3 | no | drawn after the faces, as in TR2 | DIFFERS | t3:3dsystem/3d_gen.cpp:436; t3:3dsystem/scalespr.cpp:40-68 | the comment in Rooms.cs:739 "unsupported since TR3" is wrong
R11 room sprites | TR1X | yes | drawn | MATCHES | x:output/sources/rooms.c:213-226 | -
R11 room sprites | TR2X | yes | drawn | MATCHES | x:output/sources/rooms.c:213-226 | -
R11 room sprites | TR3X | no | drawn for every version | DIFFERS | x:output/sources/rooms.c:213-226 | seen in TRX 1.12 with sprites written by hand into the file
R12 vertex effects | TR1 | no | a vertex is a position and a light | MATCHES | t1:3d_gen.c:572-589; editor Tr1.cs | -
R12 vertex effects | TR2 | no | attribute only stops the wibble (bit 0x8000) | MATCHES | t2:3dsystem/3d_gen.cpp:843 | -
R12 vertex effects | TR3 | yes | 0x2000 moves, 0x4000 glows | MATCHES | t3:specific/transform.cpp:316,349 | -
R12 vertex effects | TR1X | no | no | MATCHES | x:level/sections/rooms.c:120-151 | -
R12 vertex effects | TR2X | no | no | MATCHES | x:level/sections/rooms.c:120-151 | -
R12 vertex effects | TR3X | yes | flags read and used | MATCHES | x:level/sections/rooms.c:140-151 | -
R13 reflection, no caustics | TR1 | no | no such flag is read | MATCHES | t1:types.h:252; editor Tr1.cs | -
R13 reflection, no caustics | TR2 | no | no reader | MATCHES | t3:global/types.h:311-319; t2:game/draw.cpp:60-402 | -
R13 reflection, no caustics | TR3 | no | no reader | MATCHES | t3:global/types.h:311-319; t2:game/draw.cpp:60-402 | -
R13 reflection, no caustics | TR1X | no | no such property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R13 reflection, no caustics | TR2X | no | no such property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R13 reflection, no caustics | TR3X | no | no such property | MATCHES | x:inject/editors/floor_data.c:253-285 | -
R14 sky and outside flags | TR1 | no | no sky, no outside flag | MATCHES | t1:types.h:252; t1:objects.h:6-200; editor Tr1.cs | -
R14 sky and outside flags | TR2 | yes | 0x08 sky used; wind 0x20 not decompiled | MATCHES | t2:game/draw.cpp:60,83,175,181 | wind part CANNOT CHECK (HairControl)
R14 sky and outside flags | TR3 | yes | 0x08 sky, 0x20 wind and rain | MATCHES | t3:game/draw.cpp:536-552,1842-1892; t3:game/hair.cpp:285 | -
R14 sky and outside flags | TR1X | yes | sky drawn where the flag is set | MATCHES | docs/CHANGELOG.md:2229; data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
R14 sky and outside flags | TR2X | yes | sky drawn where the flag is set | MATCHES | docs/CHANGELOG.md:2229; data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
R14 sky and outside flags | TR3X | yes | sky drawn where the flag is set | MATCHES | docs/CHANGELOG.md:2229; data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
S1 wall climbing | TR1 | no | sector types 0 to 5 only, any other ends the game | MATCHES | t1:objects.h:257-265; t1:control.c:506-507; editor Tr1.cs | -
S1 wall climbing | TR2 | yes | Lara has climb states | MATCHES | t2:TR2_progress.txt:607-608,648-649; t2:game/laraclimb.cpp:31-32 | the functions are in the exe, their code is not decompiled
S1 wall climbing | TR3 | yes | floor type 6 with 4 directions | MATCHES | t3:game/control.cpp:1006-1020 | -
S1 wall climbing | TR1X | yes | TR1X from the injection, others from the file | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X
S1 wall climbing | TR2X | yes | TR1X from the injection, others from the file | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X
S1 wall climbing | TR3X | yes | TR1X from the injection, others from the file | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X
S2 monkey swing | TR1 | no | no such sector type | MATCHES | t1:objects.h:257-265; t1:control.c:506-507; editor Tr1.cs | -
S2 monkey swing | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
S2 monkey swing | TR3 | yes | floor type 19 | MATCHES | t3:game/control.cpp:1022-1031; t3:game/lara.cpp:1569 | -
S2 monkey swing | TR1X | yes | injection for TR1X TR2X, file for TR3X | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X TR2X
S2 monkey swing | TR2X | yes | injection for TR1X TR2X, file for TR3X | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X TR2X
S2 monkey swing | TR3X | yes | injection for TR1X TR2X, file for TR3X | MATCHES | x:inject/editors/floor_data.c:346-354,474 | added by TRX for TR1X TR2X
S3 mine cart sectors | TR1 | no | no such sector type | MATCHES | t1:objects.h:257-265; t1:control.c:506-507; editor Tr1.cs | -
S3 mine cart sectors | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
S3 mine cart sectors | TR3 | yes | types 20 and 21 turn the cart | MATCHES | t3:game/control.cpp:1033-1053 | -
S3 mine cart sectors | TR1X | yes | injection command 14 | MATCHES | x:inject/editors/floor_data.c:379-389,480 | added by TRX for TR1X TR2X (CHANGELOG 1930)
S3 mine cart sectors | TR2X | yes | injection command 14 | MATCHES | x:inject/editors/floor_data.c:379-389,480 | added by TRX for TR1X TR2X (CHANGELOG 1930)
S3 mine cart sectors | TR3X | yes | injection command 14 | MATCHES | x:inject/editors/floor_data.c:379-389,480 | added by TRX for TR1X TR2X (CHANGELOG 1930)
S4 diagonal splits | TR1 | no | no such sector type | MATCHES | t1:objects.h:257-265; t1:control.c:506-507; editor Tr1.cs | -
S4 diagonal splits | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
S4 diagonal splits | TR3 | yes | types 7-18, portals in one half too | MATCHES | t3:game/control.cpp:803-916,2206-2274 | -
S4 diagonal splits | TR1X | yes | injection command 13 | MATCHES | x:inject/editors/floor_data.c:355-378,477 | added by TRX (CHANGELOG 2899)
S4 diagonal splits | TR2X | yes | injection command 13 | MATCHES | x:inject/editors/floor_data.c:355-378,477 | added by TRX (CHANGELOG 2899)
S4 diagonal splits | TR3X | yes | injection command 13 | MATCHES | x:inject/editors/floor_data.c:355-378,477 | added by TRX (CHANGELOG 2899)
S5 height step 256 | TR1 | 256 | signed byte times 256 | MATCHES | t1:control.c:438,854; editor Tr1.cs | -
S5 height step 256 | TR1X | 256 | signed byte times 256 | MATCHES | x:level/sections/rooms.c:367-370 | injected sector heights are in world units, but the editor writes them from the same bytes
S5 height step 256 | TR2X | 256 | signed byte times 256 | MATCHES | x:level/sections/rooms.c:367-370 | injected sector heights are in world units, but the editor writes them from the same bytes
S5 height step 256 | TR3X | 256 | signed byte times 256 | MATCHES | x:level/sections/rooms.c:367-370 | injected sector heights are in world units, but the editor writes them from the same bytes
S5 height step 256 | TR2 | 256 | signed char times 256 | MATCHES | t3:global/types.h:809; t3:game/control.cpp:699 | -
S5 height step 256 | TR3 | 256 | signed char times 256 | MATCHES | t3:global/types.h:809; t3:game/control.cpp:699 | -
S6 slide rule | TR1 | more than 2 clicks per sector | more than 2 on either axis | MATCHES | t1:lara.c:1983; editor Tr1.cs | the slope counts as flat when Lara is over 512 above the floor (t1:collide.c:511)
S6 slide rule | TR2 | more than 2 clicks per sector | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
S6 slide rule | TR3 | more than 2 clicks per sector | abs(tilt) > 2 | MATCHES | t3:game/lara.cpp:182; t3:game/control.cpp:742 | -
S6 slide rule | TR1X | more than 2 clicks per sector | MAX_SLOPE 2 | MATCHES | x:rooms/geometry.c:64-68; x:lara/col/land.c:702 | -
S6 slide rule | TR2X | more than 2 clicks per sector | MAX_SLOPE 2 | MATCHES | x:rooms/geometry.c:64-68; x:lara/col/land.c:702 | -
S6 slide rule | TR3X | more than 2 clicks per sector | MAX_SLOPE 2 | MATCHES | x:rooms/geometry.c:64-68; x:lara/col/land.c:702 | -
S6 slide direction | TR1 | steeper axis, X on a tie, one slope for the sector | the same | MATCHES | t1:lara.c:1986-1994; editor Tr1.cs | Z wins only when it is strictly steeper
S6 slide direction | TR2 | steeper axis, X on a tie, one slope for the sector | - | CANNOT CHECK | - | tr2main names the address of TestLaraSlide only
S6 slide direction | TR3 | steeper axis, X on a tie | the same, in whole clicks | MATCHES | t3:game/lara.cpp:282; t3:game/collide.cpp:79 | tomb3 bfeef1d; GetTiltType gives 0 more than 512 above the height of the sector
S6 slide direction | TR1X | steeper axis, X on a tie, none in quicksand | the same | MATCHES | x:lara/col/land.c:953-1010; x:rooms/geometry.c:399 | TRX be1aa52
S6 slide direction | TR2X | steeper axis, X on a tie, none in quicksand | the same | MATCHES | x:lara/col/land.c:953-1010; x:rooms/geometry.c:399 | TRX be1aa52
S6 slide direction | TR3X | steeper axis, X on a tie, none in quicksand | the same | MATCHES | x:lara/col/land.c:953-1010; x:rooms/geometry.c:399 | TRX be1aa52; original TR3 slides at the bottom of quicksand
S7 footstep sounds | TR1 | no | no material; the box number is a word of its own | MATCHES | t1:types.h:225-233; editor Tr1.cs | -
S7 footstep sounds | TR2 | no | no material bits in the sector | MATCHES | x:level/sections/rooms.c:363-366 | by the file format
S7 footstep sounds | TR3 | yes | 4 bits pick the sound; 0-4 leave prints | MATCHES | t3:game/footprnt.cpp:7,31-43 | table of 14 sounds
S7 footstep sounds | TR1X | no | footstep action is in the TR3 and TR4 catalogs only | MATCHES | data/trx/ship/games/tr3, tr4 catalog_item_actions.csv | the engine has an injection for the material (command 15); the editor does not write it
S7 footstep sounds | TR2X | no | footstep action is in the TR3 and TR4 catalogs only | MATCHES | data/trx/ship/games/tr3, tr4 catalog_item_actions.csv | the engine has an injection for the material (command 15); the editor does not write it
S7 footstep sounds | TR3X | yes | used | MATCHES | x:fx/footprint.c:212-251 | -
S8 mirrors | TR1 | no | no mirror | MATCHES | t1:3dglobal.c:57-67; editor Tr1.cs | -
S8 mirrors | TR2 | no | - | CANNOT CHECK | - | -
S8 mirrors | TR3 | no | no floor type for it | MATCHES | t3:global/types.h:373-397 | -
S8 mirrors | TR1X | no | not in the injection | MATCHES | x:inject/editors/floor_data.c:438-491 | -
S8 mirrors | TR2X | no | not in the injection | MATCHES | x:inject/editors/floor_data.c:438-491 | -
S8 mirrors | TR3X | no | not in the injection | MATCHES | x:inject/editors/floor_data.c:438-491 | -
S9 crawling | TR1 | no | no crawl state | MATCHES | t1:lara.h:190-249; editor Tr1.cs | -
S9 crawling | TR2 | no | no crouch state in the original | MATCHES | docs/CHANGELOG.md:2375 | listed as an addition by TRX
S9 crawling | TR3 | yes | duck and crawl states | MATCHES | t3:game/lara.cpp:663,701-786 | -
S9 crawling | TR1X | no | yes, by default, with lara_animations.bin of the TE games | DIFFERS | trx/config/map.def:50; x:lara/control.c:1141; data/te/tr1 tr2 gameflow.json5:15 | TRX addition and a player option; MovementProfile.cs:101 asks the native game
S9 crawling | TR2X | no | yes, by default, with lara_animations.bin of the TE games | DIFFERS | trx/config/map.def:50; x:lara/control.c:1141; data/te/tr1 tr2 gameflow.json5:15 | TRX addition and a player option; MovementProfile.cs:101 asks the native game
S9 crawling | TR3X | yes | yes | MATCHES | trx/config/map.def:50 | -
S10 vertical portal to the first 255 rooms | TR1 | yes | byte, 255 = none | MATCHES | t1:types.h:235; t1:control.c:848; editor Tr1.cs | -
S10 vertical portal to the first 255 rooms | TR2 | yes | bytes | MATCHES | t2:global/types.h:1838-1842 | -
S10 vertical portal to the first 255 rooms | TR3 | yes | bytes, NO_ROOM 255 | MATCHES | t3:global/types.h:58,802-812 | -
S10 vertical portal to the first 255 rooms | TR1X | no | 16 bit room numbers by the injection | MATCHES | x:inject/editors/floor_data.c:287-307 | FloorData.cs:313,330 still warns (case 6)
S10 vertical portal to the first 255 rooms | TR2X | no | 16 bit room numbers by the injection | MATCHES | x:inject/editors/floor_data.c:287-307 | FloorData.cs:313,330 still warns (case 6)
S10 vertical portal to the first 255 rooms | TR3X | no | room arrives, but the box number is wrong | DIFFERS | x:inject/editors/floor_data.c:291,302; editor TrxInjector.cs:239, Pathfinding.cs:93 | the editor writes (box<<4)/footstep, the engine takes a plain box number; x:pathing/box.c:157-162 gives null for it and :622-623 uses it
T0 antitrigger type | TR1 | not offered, a warning for an old one | unknown type, acts as a plain trigger | MATCHES | t1:objects.h:267-278; t1:control.c:596-633; editor Tr1.cs | was DIFFERS; the editor was corrected
T0 antitrigger type | TR2 | yes | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints; TRX says TR2+ has it
T0 antitrigger type | TR3 | yes | yes | MATCHES | t3:game/control.cpp:1190-1205 | -
T0 antitrigger type | TR1X | yes | yes | MATCHES | x:rooms/enum.h:84-100; x:rooms/floor_data.c:223-324 | -
T0 antitrigger type | TR2X | yes | yes | MATCHES | x:rooms/enum.h:84-100; x:rooms/floor_data.c:223-324 | -
T0 antitrigger type | TR3X | yes | yes | MATCHES | x:rooms/enum.h:84-100; x:rooms/floor_data.c:223-324 | -
T1 heavy switch, heavy antitrigger | TR1 | no | no; heavy objects set off type HEAVY only | MATCHES | t1:objects.h:267-278; t1:control.c:589-593; editor Tr1.cs | -
T1 heavy switch, heavy antitrigger | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T1 heavy switch, heavy antitrigger | TR3 | no | heavy accepts type 5 only | MATCHES | t3:game/control.cpp:1062-1066 | -
T1 heavy switch, heavy antitrigger | TR1X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T1 heavy switch, heavy antitrigger | TR2X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T1 heavy switch, heavy antitrigger | TR3X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T2 TRNG triggers | TR1 | no | no | MATCHES | t1:objects.h:267-278; editor Tr1.cs | -
T2 TRNG triggers | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T2 TRNG triggers | TR3 | no | no | MATCHES | t3:global/types.h:399-427 | -
T2 TRNG triggers | TR1X | no | no | MATCHES | x:rooms/enum.h:84-100 | -
T2 TRNG triggers | TR2X | no | no | MATCHES | x:rooms/enum.h:84-100 | -
T2 TRNG triggers | TR3X | no | no | MATCHES | x:rooms/enum.h:84-100 | -
T3 monkey trigger | TR1 | no | no | MATCHES | t1:objects.h:267-278; editor Tr1.cs | -
T3 monkey trigger | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T3 monkey trigger | TR3 | no | types 0-9 only | MATCHES | t3:global/types.h:399-411 | -
T3 monkey trigger | TR1X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T3 monkey trigger | TR2X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T3 monkey trigger | TR3X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T6 crawl and climb triggers | TR1 | no | no | MATCHES | t1:objects.h:267-278; editor Tr1.cs | -
T6 crawl and climb triggers | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T6 crawl and climb triggers | TR3 | no | types 0-9 only | MATCHES | t3:global/types.h:399-411 | -
T6 crawl and climb triggers | TR1X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T6 crawl and climb triggers | TR2X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T6 crawl and climb triggers | TR3X | yes | yes | MATCHES | x:rooms/enum.h:84-100 | added by TRX (CHANGELOG 1896)
T4 skeleton trigger | TR1 | no | no | MATCHES | t1:objects.h:267-278; editor Tr1.cs | -
T4 skeleton trigger | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T4 skeleton trigger | TR3 | no | types 0-9 only | MATCHES | t3:global/types.h:399-411 | -
T4 skeleton trigger | TR1X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T4 skeleton trigger | TR2X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T4 skeleton trigger | TR3X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T5 tightrope trigger | TR1 | no | no | MATCHES | t1:objects.h:267-278; editor Tr1.cs | -
T5 tightrope trigger | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T5 tightrope trigger | TR3 | no | types 0-9 only | MATCHES | t3:global/types.h:399-411 | -
T5 tightrope trigger | TR1X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T5 tightrope trigger | TR2X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T5 tightrope trigger | TR3X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T7 event triggers | TR1 | no | no | MATCHES | t1:objects.h:280-293; editor Tr1.cs | -
T7 event triggers | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T7 event triggers | TR3 | no | types 0-9 only | MATCHES | t3:global/types.h:399-411 | -
T7 event triggers | TR1X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T7 event triggers | TR2X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T7 event triggers | TR3X | no | not usable in TR1-3 levels | MATCHES | x:rooms/enum.h:84-100 | -
T8 flip effects any number | TR1 | any number, a warning for one that the game cannot run | table of 17 (0 to 16), the number is not checked; only 4 to 13, 15 and 16 can do without an object, and of those 12 and 13 never end | MATCHES | t1:effects.c:48-49,385-503,523-541; editor Tr1.cs | was DIFFERS; the editor was corrected. 0 to 3 and 14 use the object that a trigger does not give; 12 empties the hands of Lara in every frame, so she cannot draw a weapon; 13 flips the rooms in every frame; 16 ends after 126 frames and has flipped the rooms five times by then, so they are as before the trigger; 17 and more jump to other data
T8 flip effects any number | TR2 | any number | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T8 flip effects any number | TR3 | any number | 10 bits kept, run by number | MATCHES | t3:game/control.cpp:1337-1339,1364-1368 | -
T8 flip effects any number | TR1X | any number | by catalog | MATCHES | x:items/actions/common.c:56 | the TR1X changelog (340) says that in TR1 a flip effect without a flip map did nothing
T8 flip effects any number | TR2X | any number | by catalog | MATCHES | x:items/actions/common.c:56 | the TR1X changelog (340) says that in TR1 a flip effect without a flip map did nothing
T8 flip effects any number | TR3X | any number | by catalog | MATCHES | x:items/actions/common.c:56 | the TR1X changelog (340) says that in TR1 a flip effect without a flip map did nothing
T9 flip effect timer from a list | TR1 | no | the timer is not read | MATCHES | t1:control.c:779-781,804-812; editor Tr1.cs | -
T9 flip effect timer from a list | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T9 flip effect timer from a list | TR3 | no | no list | MATCHES | t3:game/control.cpp:1364-1368; x:items/actions/common.c:56 | -
T9 flip effect timer from a list | TR1X | no | no list | MATCHES | t3:game/control.cpp:1364-1368; x:items/actions/common.c:56 | -
T9 flip effect timer from a list | TR2X | no | no list | MATCHES | t3:game/control.cpp:1364-1368; x:items/actions/common.c:56 | -
T9 flip effect timer from a list | TR3X | no | no list | MATCHES | t3:game/control.cpp:1364-1368; x:items/actions/common.c:56 | -
T10a timer of play audio | TR1 | unread | unread | MATCHES | t1:control.c:788,1240-1317; editor TriggerCheck.cs | -
T10a timer of play audio | TR2 | unread | the track starts after the timer | DIFFERS | t2:game/control.cpp:203-206 | original code (marked + in TR2_progress.txt:235); (timer*30) & 0xFF, so from 9 seconds on it wraps
T10a timer of play audio | TR3 | unread | unread | MATCHES | t3:game/control.cpp:2173-2203; x:music/common.c:938-960,993-1017 | -
T10a timer of play audio | TR1X | unread | unread | MATCHES | t3:game/control.cpp:2173-2203; x:music/common.c:938-960,993-1017 | -
T10a timer of play audio | TR3X | unread | unread | MATCHES | t3:game/control.cpp:2173-2203; x:music/common.c:938-960,993-1017 | -
T10a timer of play audio | TR2X | unread | delay of LOGIC_FPS * timer | DIFFERS | x:music/common.c:962-991 | -
T10b one shot of play audio | TR1 | read | read, with the five bits | MATCHES | t1:control.c:1299-1316; editor Tr1.cs | incomplete bits stop the music
T10b one shot of play audio | TR1X | read | plays once | MATCHES | x:music/common.c:938-960 | -
T10b one shot of play audio | TR2 | read | plays once per code bit | MATCHES | t2:game/control.cpp:185-190; x:music/common.c:962-969 | -
T10b one shot of play audio | TR2X | read | plays once per code bit | MATCHES | t2:game/control.cpp:185-190; x:music/common.c:962-969 | -
T10b one shot of play audio | TR3 | read | counts as a sixth code bit; a track plays once per set of bits even without it | DIFFERS | t3:game/control.cpp:2194-2199; x:music/common.c:993-1016 | "read" is right, the meaning is not: one shot off does not repeat a track, and no code bits with one shot off never plays; ambient tracks ignore it
T10b one shot of play audio | TR3X | read | counts as a sixth code bit; a track plays once per set of bits even without it | DIFFERS | t3:game/control.cpp:2194-2199; x:music/common.c:993-1016 | "read" is right, the meaning is not: one shot off does not repeat a track, and no code bits with one shot off never plays; ambient tracks ignore it
T10c timer of a flip effect | TR1 | unread, and a warning for an effect in a sector that does not flip the rooms | not read; the effect starts only when the same trigger really flips the rooms | MATCHES | t1:control.c:779-781,804-812; editor TriggerCheck.cs; editor LoneFlipEffect.cs | was DIFFERS; the editor was corrected. TRX also starts an effect that is alone (x:rooms/floor_data.c:344-353)
T10c timer of a flip effect | TR2 | read | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T10c timer of a flip effect | TR3 | read | fliptimer is set to 0, the timer is not used | DIFFERS | t3:game/control.cpp:1364-1368 | TriggerCheck.cs:135 gives a warning about a value that does nothing
T10c timer of a flip effect | TR1X | read | given to a Lua handler, nothing else | MATCHES | x:items/actions/common.c:56; x:lua/events/manager.c:250-262 | -
T10c timer of a flip effect | TR2X | read | given to a Lua handler, nothing else | MATCHES | x:items/actions/common.c:56; x:lua/events/manager.c:250-262 | -
T10c timer of a flip effect | TR3X | read | given to a Lua handler, nothing else | MATCHES | x:items/actions/common.c:56; x:lua/events/manager.c:250-262 | -
T10d timer of finish level | TR1 | unread | unread, and so is the number of the level | MATCHES | t1:control.c:783-785; editor Tr1.cs | the editor offers the next level only. TRX goes to the level of the number (x:rooms/triggers/general.c; x:hub.c:140-150)
T10d timer of finish level | TR2 | unread | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T10d timer of finish level | TR3 | unread | unread | MATCHES | t3:game/control.cpp:1329-1331 | -
T10d timer of finish level | TR1X | unread | stored, but no start position object in TR1-3 catalogs | MATCHES | x:rooms/triggers/general.c:47-58; x:level/finalize/gameplay_objects.c:105-133 | -
T10d timer of finish level | TR2X | unread | stored, but no start position object in TR1-3 catalogs | MATCHES | x:rooms/triggers/general.c:47-58; x:level/finalize/gameplay_objects.c:105-133 | -
T10d timer of finish level | TR3X | unread | stored, but no start position object in TR1-3 catalogs | MATCHES | x:rooms/triggers/general.c:47-58; x:level/finalize/gameplay_objects.c:105-133 | -
T10e timer, one shot, bits of object and flip map | TR1 | object: all; flip map: one shot and bits | the same | MATCHES | t1:control.c:644-666,749-767; editor TriggerCheck.cs | timer 1 is one frame, not a second; an antipad adds the bits of a flip map, it does not take them (t1:control.c:753-756, also TRX)
T10e timer, one shot, bits of object and flip map | TR2 | object: all; flip map: one shot and bits | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
T10e timer, one shot, bits of object and flip map | TR3 | object: all; flip map: one shot and bits | so | MATCHES | t3:game/control.cpp:1138-1307 | fish, lasers, spikes, pendulum, fire heads read the timer as a number
T10e timer, one shot, bits of object and flip map | TR1X | object: all; flip map: one shot and bits | so | MATCHES | x:rooms/triggers/item.c:10,43-44; x:rooms/triggers/flip.c:8-30 | -
T10e timer, one shot, bits of object and flip map | TR2X | object: all; flip map: one shot and bits | so | MATCHES | x:rooms/triggers/item.c:10,43-44; x:rooms/triggers/flip.c:8-30 | -
T10e timer, one shot, bits of object and flip map | TR3X | object: all; flip map: one shot and bits | so | MATCHES | x:rooms/triggers/item.c:10,43-44; x:rooms/triggers/flip.c:8-30 | -
O1 OCB of moveables | TR1 | no | no field | MATCHES | t1:file.c:382-392; editor Tr1.cs | -
O1 OCB of moveables | TR2 | no | no field | MATCHES | t2:game/items.cpp:76 | -
O1 OCB of moveables | TR3 | no | no field; second short is a second shade | MATCHES | t3:specific/file.cpp:547-548 | -
O1 OCB of moveables | TR1X | no | no | MATCHES | x:items/manager.c:628-640 | -
O1 OCB of moveables | TR2X | no | no | MATCHES | x:items/manager.c:628-640 | -
O1 OCB of moveables | TR3X | no | no | MATCHES | x:items/manager.c:628-640 | -
O2 OCB of statics | TR1 | no | no field; flags by slot | MATCHES | t1:file.c:304-311; t1:draw.c:281-291; editor Tr1.cs | -
O2 OCB of statics | TR2 | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O2 OCB of statics | TR3 | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O2 OCB of statics | TR1X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O2 OCB of statics | TR2X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O2 OCB of statics | TR3X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O3 scale of statics | TR1 | no | no field | MATCHES | t1:draw.c:281-291; editor Tr1.cs | -
O3 scale of statics | TR2 | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O3 scale of statics | TR3 | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O3 scale of statics | TR1X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O3 scale of statics | TR2X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O3 scale of statics | TR3X | no | no field | MATCHES | t3:global/types.h:882-891; x:level/sections/rooms.c:468-481 | TR1 by the TRX loader
O4 Lua names | TR1 | no | no field | MATCHES | t1:file.c:382-392; editor Tr1.cs | -
O4 Lua names | TR2 | no | no Lua | MATCHES | docs/CHANGELOG.md:1500 | TR1: TRX addition
O4 Lua names | TR3 | no | no Lua | MATCHES | docs/CHANGELOG.md:1500 | TR1: TRX addition
O4 Lua names | TR1X | yes (moveables) | item names of the injection | MATCHES | editor Trx.cs GenerateTrxItemNameEdits; docs/CHANGELOG.md:1500 | -
O4 Lua names | TR2X | yes (moveables) | item names of the injection | MATCHES | editor Trx.cs GenerateTrxItemNameEdits; docs/CHANGELOG.md:1500 | -
O4 Lua names | TR3X | yes (moveables) | item names of the injection | MATCHES | editor Trx.cs GenerateTrxItemNameEdits; docs/CHANGELOG.md:1500 | -
O5 object properties | TR1 | no | no field | MATCHES | t1:file.c:382-392; editor Tr1.cs | -
O5 object properties | TR2 | no | no | MATCHES | t3:specific/file.cpp:535-549 | TR1: TRX addition
O5 object properties | TR3 | no | no | MATCHES | t3:specific/file.cpp:535-549 | TR1: TRX addition
O5 object properties | TR1X | yes (moveables) | by object slot or by item; statics refused | MATCHES | x:inject/editors/properties.c:8-19,55-63 | -
O5 object properties | TR2X | yes (moveables) | by object slot or by item; statics refused | MATCHES | x:inject/editors/properties.c:8-19,55-63 | -
O5 object properties | TR3X | yes (moveables) | by object slot or by item; statics refused | MATCHES | x:inject/editors/properties.c:8-19,55-63 | -
O6 tilt of moveables | TR1 | no | only y_rot in the file, the others are set to 0 | MATCHES | t1:file.c:390; t1:items.c:93; editor Tr1.cs | -
O6 tilt of moveables | TR2 | no | only y_rot in the file | MATCHES | t3:specific/file.cpp:535-549; x:items/manager.c:628-640 | -
O6 tilt of moveables | TR3 | no | only y_rot in the file | MATCHES | t3:specific/file.cpp:535-549; x:items/manager.c:628-640 | -
O6 tilt of moveables | TR1X | no | only y_rot in the file | MATCHES | t3:specific/file.cpp:535-549; x:items/manager.c:628-640 | -
O6 tilt of moveables | TR2X | no | only y_rot in the file | MATCHES | t3:specific/file.cpp:535-549; x:items/manager.c:628-640 | -
O6 tilt of moveables | TR3X | no | only y_rot in the file | MATCHES | t3:specific/file.cpp:535-549; x:items/manager.c:628-640 | -
O7 script ids | TR1 | no | no table | MATCHES | t1:file.c:382-392; editor Tr1.cs | -
O7 script ids | TR2 | no | no table | MATCHES | t3:specific/file.cpp:535-549 | TR1 by the TRX loader
O7 script ids | TR3 | no | no table | MATCHES | t3:specific/file.cpp:535-549 | TR1 by the TRX loader
O7 script ids | TR1X | no | no table | MATCHES | t3:specific/file.cpp:535-549 | TR1 by the TRX loader
O7 script ids | TR2X | no | no table | MATCHES | t3:specific/file.cpp:535-549 | TR1 by the TRX loader
O7 script ids | TR3X | no | no table | MATCHES | t3:specific/file.cpp:535-549 | TR1 by the TRX loader
O8 tint of sprites, pickups | TR1 | yes; a pickup without a tint has the light 1.0 | a pickup is a sprite and takes its shade as it is; 0xFFFF is -1 and reads the row before the light table | MATCHES | t1:draw.c:344-347; t1:scalespr.c:29-34,166,216; editor LevelCompilerClassicTR.cs | was DIFFERS: 0xFFFF was written, and the colors were wrong closer than 12 sectors. The editor was corrected. TRX mends it (x:items/draw.c:299-301). For meshes 0xFFFF is right (t1:draw.c:764-781)
O8 tint of sprites, pickups | TR2 | see row 904 | item shade is read; which mesh takes it was not traced | CANNOT CHECK | t3:specific/file.cpp:547-548 | needs a run
O8 tint of sprites, pickups | TR3 | see row 904 | item shade is read; which mesh takes it was not traced | CANNOT CHECK | t3:specific/file.cpp:547-548 | needs a run
O8 tint of sprites, pickups | TR1X | see row 904 | item shade is read; which mesh takes it was not traced | CANNOT CHECK | t3:specific/file.cpp:547-548 | needs a run
O8 tint of sprites, pickups | TR2X | see row 904 | item shade is read; which mesh takes it was not traced | CANNOT CHECK | t3:specific/file.cpp:547-548 | needs a run
O8 tint of sprites, pickups | TR3X | see row 904 | item shade is read; which mesh takes it was not traced | CANNOT CHECK | t3:specific/file.cpp:547-548 | needs a run
O9 3D form of a pickup | TR1 | editor catalog | not an engine question; the game draws all pickups as sprites | CANNOT CHECK | t1:setup.c:841-845; editor Tr1.cs | editor data
O9 3D form of a pickup | TR2 | editor catalog | not an engine question | CANNOT CHECK | - | editor data; case 10 below
O9 3D form of a pickup | TR3 | editor catalog | not an engine question | CANNOT CHECK | - | editor data; case 10 below
O9 3D form of a pickup | TR1X | editor catalog | not an engine question | CANNOT CHECK | - | editor data; case 10 below
O9 3D form of a pickup | TR2X | editor catalog | not an engine question | CANNOT CHECK | - | editor data; case 10 below
O9 3D form of a pickup | TR3X | editor catalog | not an engine question | CANNOT CHECK | - | editor data; case 10 below
O10 AI objects in a table | TR1 | no | no table, no AI objects | MATCHES | t1:file.c:354-403; t1:objects.h:6-200; editor Tr1.cs | -
O10 AI objects in a table | TR2 | no | AI objects are items in TR3 | MATCHES | t3:game/setup.cpp:1267-1345 | -
O10 AI objects in a table | TR3 | no | AI objects are items in TR3 | MATCHES | t3:game/setup.cpp:1267-1345 | -
O10 AI objects in a table | TR1X | no | AI objects are items in TR3 | MATCHES | t3:game/setup.cpp:1267-1345 | -
O10 AI objects in a table | TR2X | no | AI objects are items in TR3 | MATCHES | t3:game/setup.cpp:1267-1345 | -
O10 AI objects in a table | TR3X | no | AI objects are items in TR3 | MATCHES | t3:game/setup.cpp:1267-1345 | -
C1 locked camera | TR1 | no | no | MATCHES | t1:camera.c:452-476,624-633; editor Tr1.cs | -
C1 locked camera | TR2 | no | FixedCamera reads no flag | MATCHES | t2:game/camera.cpp:170-185 | -
C1 locked camera | TR3 | no | only bit 0x100 (one shot) of the flags is tested; look always breaks out | MATCHES | t3:game/control.cpp:1256-1269; t3:game/camera.cpp:981-1012 | -
C1 locked camera | TR1X | yes | bit 1 locks | MATCHES | x:camera/fixed.c:8,68-76 | added by TRX
C1 locked camera | TR2X | yes | bit 1 locks | MATCHES | x:camera/fixed.c:8,68-76 | added by TRX
C1 locked camera | TR3X | yes | bit 1 locks | MATCHES | x:camera/fixed.c:8,68-76 | added by TRX
C2 sniper camera | TR1 | no | no | MATCHES | t1:camera.c:452-476; editor Tr1.cs | -
C2 sniper camera | TR2 | no | no | MATCHES | t3:game/camera.cpp:981-1012; t2:game/camera.cpp:170-185; x:camera/fixed.c:68-76 | a sniper camera kept from TR5 is locked in TRX (bits 0x3)
C2 sniper camera | TR3 | no | no | MATCHES | t3:game/camera.cpp:981-1012; t2:game/camera.cpp:170-185; x:camera/fixed.c:68-76 | a sniper camera kept from TR5 is locked in TRX (bits 0x3)
C2 sniper camera | TR1X | no | no | MATCHES | t3:game/camera.cpp:981-1012; t2:game/camera.cpp:170-185; x:camera/fixed.c:68-76 | a sniper camera kept from TR5 is locked in TRX (bits 0x3)
C2 sniper camera | TR2X | no | no | MATCHES | t3:game/camera.cpp:981-1012; t2:game/camera.cpp:170-185; x:camera/fixed.c:68-76 | a sniper camera kept from TR5 is locked in TRX (bits 0x3)
C2 sniper camera | TR3X | no | no | MATCHES | t3:game/camera.cpp:981-1012; t2:game/camera.cpp:170-185; x:camera/fixed.c:68-76 | a sniper camera kept from TR5 is locked in TRX (bits 0x3)
C3 camera move timer | TR1 | yes | five bits give the speed of the move | MATCHES | t1:control.c:726; t1:camera.c:468; editor TriggerRules.cs | by the source
C3 camera move timer | TR2 | yes | the camera moves by 1/speed | MATCHES | t2:game/camera.cpp:67-70,181 | -
C3 camera move timer | TR3 | yes | the camera jumps (speed 1); any timer but 0 only softens the look target | MATCHES | t3:game/control.cpp:1271; t3:game/camera.cpp:1003,1166-1171 | read only; seen in TR4, which has the same code
C3 camera move timer | TR1X | yes | yes, player option on by default | MATCHES | x:rooms/triggers/camera.c:46-49; x:rooms/floor_data.c:26,129 | in TR3X a TRX addition (CHANGELOG 2338)
C3 camera move timer | TR2X | yes | yes, player option on by default | MATCHES | x:rooms/triggers/camera.c:46-49; x:rooms/floor_data.c:26,129 | in TR3X a TRX addition (CHANGELOG 2338)
C3 camera move timer | TR3X | yes | yes, player option on by default | MATCHES | x:rooms/triggers/camera.c:46-49; x:rooms/floor_data.c:26,129 | in TR3X a TRX addition (CHANGELOG 2338)
C4 glide out | TR1 | no | no | MATCHES | t1:camera.c:452-476; editor Tr1.cs | -
C4 glide out | TR2 | no | no | MATCHES | t2:game/camera.cpp:170-185; t3:game/camera.cpp:981-1012; x:camera/fixed.c:68-76 | -
C4 glide out | TR3 | no | no | MATCHES | t2:game/camera.cpp:170-185; t3:game/camera.cpp:981-1012; x:camera/fixed.c:68-76 | -
C4 glide out | TR1X | no | no | MATCHES | t2:game/camera.cpp:170-185; t3:game/camera.cpp:981-1012; x:camera/fixed.c:68-76 | -
C4 glide out | TR2X | no | no | MATCHES | t2:game/camera.cpp:170-185; t3:game/camera.cpp:981-1012; x:camera/fixed.c:68-76 | -
C4 glide out | TR3X | no | no | MATCHES | t2:game/camera.cpp:170-185; t3:game/camera.cpp:981-1012; x:camera/fixed.c:68-76 | -
C5 flyby cameras | TR1 | no | only cinematic frames | MATCHES | t1:camera.c:504-508; editor Tr1.cs | -
C5 flyby cameras | TR2 | no | only cinematic frames | MATCHES | t3:specific/file.cpp:596-611; t2:specific/file.cpp:962-969 | TR1 by the TRX loader; see D7
C5 flyby cameras | TR3 | no | only cinematic frames | MATCHES | t3:specific/file.cpp:596-611; t2:specific/file.cpp:962-969 | TR1 by the TRX loader; see D7
C5 flyby cameras | TR1X | yes unless converted | from the injection | MATCHES | x:level/sections/cinematics.c:67-126; x:rooms/triggers/camera.c:80-96 | added by TRX
C5 flyby cameras | TR2X | yes unless converted | from the injection | MATCHES | x:level/sections/cinematics.c:67-126; x:rooms/triggers/camera.c:80-96 | added by TRX
C5 flyby cameras | TR3X | yes unless converted | from the injection | MATCHES | x:level/sections/cinematics.c:67-126; x:rooms/triggers/camera.c:80-96 | added by TRX
C6 depth of field | TR1 | no | no field | MATCHES | t1:camera.c:504-508; editor Tr1.cs | -
C6 depth of field | TR2 | no | no field | MATCHES | x:level/sections/cinematics.c:91-105 | TR1-TR3 have no flybys
C6 depth of field | TR3 | no | no field | MATCHES | x:level/sections/cinematics.c:91-105 | TR1-TR3 have no flybys
C6 depth of field | TR1X | no | no field | MATCHES | x:level/sections/cinematics.c:91-105 | TR1-TR3 have no flybys
C6 depth of field | TR2X | no | no field | MATCHES | x:level/sections/cinematics.c:91-105 | TR1-TR3 have no flybys
C6 depth of field | TR3X | no | no field | MATCHES | x:level/sections/cinematics.c:91-105 | TR1-TR3 have no flybys
C7 names of flyby bits 0-14 | TR1X | set A, bits 12 and 13 "Unused" | bits as in set A; the fades are read and not done | MATCHES | x:level/sections/cinematics.c:108-122; x:camera/flyby_mode.c:372 (TODO) | will become wrong when TRX does the fades
C7 names of flyby bits 0-14 | TR2X | set A, bits 12 and 13 "Unused" | bits as in set A; the fades are read and not done | MATCHES | x:level/sections/cinematics.c:108-122; x:camera/flyby_mode.c:372 (TODO) | will become wrong when TRX does the fades
C7 names of flyby bits 0-14 | TR3X | set A, bits 12 and 13 "Unused" | bits as in set A; the fades are read and not done | MATCHES | x:level/sections/cinematics.c:108-122; x:camera/flyby_mode.c:372 (TODO) | will become wrong when TRX does the fades
C8 flyby bit 15 | TR1X | "Unused" | one shot of the sequence (that of its last camera); the sequence never plays | DIFFERS | x:level/sections/cinematics.c:123; x:camera/fixed.c:126; x:camera/flyby_mode.c:238-240 | as the flag is set at load, FlybyMode_Activate returns before the first play
C8 flyby bit 15 | TR2X | "Unused" | one shot of the sequence (that of its last camera); the sequence never plays | DIFFERS | x:level/sections/cinematics.c:123; x:camera/fixed.c:126; x:camera/flyby_mode.c:238-240 | as the flag is set at load, FlybyMode_Activate returns before the first play
C8 flyby bit 15 | TR3X | "Unused" | one shot of the sequence (that of its last camera); the sequence never plays | DIFFERS | x:level/sections/cinematics.c:123; x:camera/fixed.c:126; x:camera/flyby_mode.c:238-240 | as the flag is set at load, FlybyMode_Activate returns before the first play
L1 shadow, spot, fog bulb | TR1 | no | a light has a place, an intensity and a fall-off | MATCHES | t1:output.c:274-290; editor Tr1.cs | -
L1 shadow, spot, fog bulb | TR2 | no | light has no type | MATCHES | t2:global/types.h:1844 | -
L1 shadow, spot, fog bulb | TR3 | no | type 0 point, anything else sun | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L1 shadow, spot, fog bulb | TR1X | no | no | MATCHES | x:level/sections/rooms.c:408-440 | -
L1 shadow, spot, fog bulb | TR2X | no | no | MATCHES | x:level/sections/rooms.c:408-440 | -
L1 shadow, spot, fog bulb | TR3X | no | no | MATCHES | x:level/sections/rooms.c:408-440 | -
L2 sun | TR1 | no | no | MATCHES | t1:output.c:274-290; editor Tr1.cs | -
L2 sun | TR2 | no | no | MATCHES | t2:global/types.h:1844 | -
L2 sun | TR3 | yes | last sun of the room lights objects | MATCHES | t3:specific/litesrc.cpp:275-280,315-343 | -
L2 sun | TR3X | yes | last sun of the room lights objects | MATCHES | t3:specific/litesrc.cpp:275-280,315-343 | -
L2 sun | TR1X | no | no | MATCHES | x:level/sections/rooms.c:408-440 | -
L2 sun | TR2X | no | no | MATCHES | x:level/sections/rooms.c:408-440 | -
L3 light gray | TR1 | yes | intensity only | MATCHES | t1:output.c:283; editor Tr1.cs | -
L3 light gray | TR2 | yes | intensity only | MATCHES | t2:global/types.h:1844; x:level/sections/rooms.c:408-440 | -
L3 light gray | TR1X | yes | intensity only | MATCHES | t2:global/types.h:1844; x:level/sections/rooms.c:408-440 | -
L3 light gray | TR2X | yes | intensity only | MATCHES | t2:global/types.h:1844; x:level/sections/rooms.c:408-440 | -
L3 light gray | TR3 | no | r g b per light | MATCHES | t3:global/types.h:865-880 | -
L3 light gray | TR3X | no | r g b per light | MATCHES | t3:global/types.h:865-880 | -
L4 fog bulb without color | TR1 | not asked | no fog bulbs | MATCHES | t1:output.c:274-290; editor Tr1.cs | -
L4 fog bulb without color | TR2 | not asked | no fog bulbs | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L4 fog bulb without color | TR3 | not asked | no fog bulbs | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L4 fog bulb without color | TR1X | not asked | no fog bulbs | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L4 fog bulb without color | TR2X | not asked | no fog bulbs | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L4 fog bulb without color | TR3X | not asked | no fog bulbs | MATCHES | t3:specific/litesrc.cpp:271-300 | -
L5 dynamic shadows | TR1 | no | only a flat shadow under an object | MATCHES | t1:output.c:210-252; editor Tr1.cs | -
L5 dynamic shadows | TR2 | no | no | MATCHES | t3:global/types.h:865-880 | -
L5 dynamic shadows | TR3 | no | no | MATCHES | t3:global/types.h:865-880 | -
L5 dynamic shadows | TR1X | no | no | MATCHES | t3:global/types.h:865-880 | -
L5 dynamic shadows | TR2X | no | no | MATCHES | t3:global/types.h:865-880 | -
L5 dynamic shadows | TR3X | no | no | MATCHES | t3:global/types.h:865-880 | -
L6 32 bit light | TR1 | no | 0 to 8191 in 32 steps | MATCHES | t1:3d_gen.c:545-553; t1:3dglobal.c:55; editor Tr1.cs | -
L6 32 bit light | TR2 | no | 13 or 15 bit | MATCHES | x:level/sections/rooms.c:120-151,396 | -
L6 32 bit light | TR3 | no | 13 or 15 bit | MATCHES | x:level/sections/rooms.c:120-151,396 | -
L6 32 bit light | TR1X | no | 13 or 15 bit | MATCHES | x:level/sections/rooms.c:120-151,396 | -
L6 32 bit light | TR2X | no | 13 or 15 bit | MATCHES | x:level/sections/rooms.c:120-151,396 | -
L6 32 bit light | TR3X | no | 13 or 15 bit | MATCHES | x:level/sections/rooms.c:120-151,396 | -
X1 blend modes | TR1 | only normal, or alpha test | 0 opaque, 1 color 0 is a hole, nothing else | MATCHES | t1:3dglobal.c:57-67; t1:3dinsert.c:320,337; editor Tr1.cs | a higher number would take the wrong drawing routine
X1 blend modes | TR2 | 1 | opaque and color key | MATCHES | t2:global/types.h:793 | "semitrans is not presented in the original code"
X1 blend modes | TR3 | 2 | draw type above 1 is additive | MATCHES | t3:3dsystem/hwinsert.cpp:829-833 | -
X1 blend modes | TR1X | 2 | 2 = additive | MATCHES | x:output/textures.c:1208-1234 | the engine also takes 3 (subtract); addition of TRX
X1 blend modes | TR2X | 2 | 2 = additive | MATCHES | x:output/textures.c:1208-1234 | the engine also takes 3 (subtract); addition of TRX
X1 blend modes | TR3X | 2 | 2 = additive | MATCHES | x:output/textures.c:1208-1234 | the engine also takes 3 (subtract); addition of TRX
X2 highest mode written | TR1 | 1 | as X1 | MATCHES | t1:3dglobal.c:57-67; editor Tr1.cs | -
X2 highest mode written | TR2 | 1 | as X1 | MATCHES | t2:global/types.h:793 | -
X2 highest mode written | TR3 | 2 | as X1 | MATCHES | t3:3dsystem/hwinsert.cpp:829-833; x:output/textures.c:1208-1234 | -
X2 highest mode written | TR1X | 2 | as X1 | MATCHES | t3:3dsystem/hwinsert.cpp:829-833; x:output/textures.c:1208-1234 | -
X2 highest mode written | TR2X | 2 | as X1 | MATCHES | t3:3dsystem/hwinsert.cpp:829-833; x:output/textures.c:1208-1234 | -
X2 highest mode written | TR3X | 2 | as X1 | MATCHES | t3:3dsystem/hwinsert.cpp:829-833; x:output/textures.c:1208-1234 | -
X3 bump maps | TR1 | no | no | MATCHES | t1:3dglobal.c:57-67; editor Tr1.cs | -
X3 bump maps | TR2 | no | no | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X3 bump maps | TR3 | no | no | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X3 bump maps | TR1X | no | no | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X3 bump maps | TR2X | no | no | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X3 bump maps | TR3X | no | no | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X4 double sided faces | TR1 | no, the face is written twice | a face from behind is left out, no bit for it | MATCHES | t1:3dinsert.c:226,271; editor Tr1.cs | -
X4 double sided faces | TR2 | no | texture index taken without a mask | MATCHES | t2:3dsystem/3dinsert.cpp:376 | -
X4 double sided faces | TR3 | yes | bit 15 | MATCHES | t3:3dsystem/hwinsert.cpp:1869-1870,2016-2017 | -
X4 double sided faces | TR1X | no | bit 15 known for every version | DIFFERS | x:level/sections/rooms.c:72-73; x:output/sources/rooms.c:183 | harmless: the editor writes the face twice, which costs faces
X4 double sided faces | TR2X | no | bit 15 known for every version | DIFFERS | x:level/sections/rooms.c:72-73; x:output/sources/rooms.c:183 | harmless: the editor writes the face twice, which costs faces
X4 double sided faces | TR3X | yes | yes | MATCHES | x:level/sections/rooms.c:72-73 | -
X5 page 256 | TR1 | 256 | 64 KB a page, 8 bit | MATCHES | t1:file.c:142-146; editor Tr1.cs | -
X5 page 256 | TR1X | 256 | 256 | MATCHES | x:output/const.h:5-7 | -
X5 page 256 | TR2X | 256 | 256 | MATCHES | x:output/const.h:5-7 | -
X5 page 256 | TR3X | 256 | 256 | MATCHES | x:output/const.h:5-7 | -
X5 page 256 | TR2 | 256 | 256 | MATCHES | t2:specific/file.cpp:402-447; t3:specific/file.cpp | -
X5 page 256 | TR3 | 256 | 256 | MATCHES | t2:specific/file.cpp:402-447; t3:specific/file.cpp | -
X6 16 bit pages | TR1 | no | 8 bit with a palette | MATCHES | t1:file.c:142-146,423-430; editor Tr1.cs | -
X6 16 bit pages | TR2 | yes | both read | MATCHES | t2:specific/file.cpp:402-447 | -
X6 16 bit pages | TR3 | yes | yes | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-196 | TRX then uses the 32 bit pages of the injection
X6 16 bit pages | TR2X | yes | yes | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-196 | TRX then uses the 32 bit pages of the injection
X6 16 bit pages | TR3X | yes | yes | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-196 | TRX then uses the 32 bit pages of the injection
X6 16 bit pages | TR1X | yes (dither option) | the level page has 8 bits, the injection 32 | MATCHES | x:level/sections/textures.c:183-196; editor Trx.cs GenerateTrxTexPages | see case 18
X7 half transparency | TR1 | no | no | MATCHES | t1:3dglobal.c:57-67; editor Tr1.cs | only the shadow under objects is
X7 half transparency | TR2 | no | alpha test only | MATCHES | t2:global/types.h:793; t3:specific/hwrender.cpp:205-365 | -
X7 half transparency | TR3 | no | alpha test only | MATCHES | t2:global/types.h:793; t3:specific/hwrender.cpp:205-365 | -
X7 half transparency | TR1X | no | alpha test only | MATCHES | t2:global/types.h:793; t3:specific/hwrender.cpp:205-365 | -
X7 half transparency | TR2X | no | alpha test only | MATCHES | t2:global/types.h:793; t3:specific/hwrender.cpp:205-365 | -
X7 half transparency | TR3X | no | alpha test only | MATCHES | t2:global/types.h:793; t3:specific/hwrender.cpp:205-365 | -
X8 font and sky pages | TR1 | no | no | MATCHES | t1:file.c:142-146; editor Tr1.cs | the font is object ALPHABET
X8 font and sky pages | TR2 | no | not in the level | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X8 font and sky pages | TR3 | no | not in the level | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X8 font and sky pages | TR1X | no | not in the level | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X8 font and sky pages | TR2X | no | not in the level | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X8 font and sky pages | TR3X | no | not in the level | MATCHES | t3:specific/file.cpp:468-503; x:level/sections/textures.c:183-218 | -
X9 UV rounding | TR1 | none | none; the numbers of the file are used as they are | MATCHES | t1:file.c:319; t1:3dinsert.c:236-237,279-280; doc row of today | the remark of the old row is true for TR2 only
X9 UV rounding | TR2 | none | low byte moved by a flag per corner | MATCHES | t2:specific/file.cpp:709-720 | the engine does the rounding
X9 UV rounding | TR3 | own offset | own handling of the low byte | MATCHES | t3:specific/file.cpp:484-503; x:level/sections/textures.c:23-45,218 | -
X9 UV rounding | TR3X | own offset | own handling of the low byte | MATCHES | t3:specific/file.cpp:484-503; x:level/sections/textures.c:23-45,218 | -
X9 UV rounding | TR1X | none | as native | MATCHES | x:level/sections/textures.c:23-45 | -
X9 UV rounding | TR2X | none | as native | MATCHES | x:level/sections/textures.c:23-45 | -
A1 UV rotate | TR1 | no | animated textures swap whole pictures every 10 frames | MATCHES | t1:output.c:383-404; editor Tr1.cs | -
A1 UV rotate | TR2 | no | ranges of frames only; UV rotate from the TR4 loader | MATCHES | x:level/format/format_tr4.c:155 | -
A1 UV rotate | TR3 | no | ranges of frames only; UV rotate from the TR4 loader | MATCHES | x:level/format/format_tr4.c:155 | -
A1 UV rotate | TR1X | no | ranges of frames only; UV rotate from the TR4 loader | MATCHES | x:level/format/format_tr4.c:155 | -
A1 UV rotate | TR2X | no | ranges of frames only; UV rotate from the TR4 loader | MATCHES | x:level/format/format_tr4.c:155 | -
A1 UV rotate | TR3X | no | ranges of frames only; UV rotate from the TR4 loader | MATCHES | x:level/format/format_tr4.c:155 | -
G1 MAIN.SFX | TR1 | no | samples in the level | MATCHES | t1:sndpc.c:158-191; editor Tr1.cs | -
G1 MAIN.SFX | TR1X | no | samples in the level or in the injection | MATCHES | x:inject/data/sound.c:34-75 | docs/CHANGELOG.md:2385 for TR2X TR3X
G1 MAIN.SFX | TR2X | no | samples in the level or in the injection | MATCHES | x:inject/data/sound.c:34-75 | docs/CHANGELOG.md:2385 for TR2X TR3X
G1 MAIN.SFX | TR3X | no | samples in the level or in the injection | MATCHES | x:inject/data/sound.c:34-75 | docs/CHANGELOG.md:2385 for TR2X TR3X
G1 MAIN.SFX | TR2 | yes | yes | MATCHES | t2:specific/file.cpp:1043; t3:specific/file.cpp:640-664 | -
G1 MAIN.SFX | TR3 | yes | yes | MATCHES | t2:specific/file.cpp:1043; t3:specific/file.cpp:640-664 | -
G2 sound ids | TR1 | 256 | 256 | MATCHES | t1:mn_sinfo.h:13; t1:sndpc.c:158; editor Limits.xml | -
G2 sound ids | TR2 | 370 | 370 | MATCHES | t2:global/vars.h:640; t3:game/sound.cpp:10 | -
G2 sound ids | TR3 | 370 | 370 | MATCHES | t2:global/vars.h:640; t3:game/sound.cpp:10 | -
G2 sound ids | TR1X | highest id + 1 | no fixed size | MATCHES | x:sound/common.c:481 | TRX addition (CHANGELOG 2328)
G2 sound ids | TR2X | highest id + 1 | no fixed size | MATCHES | x:sound/common.c:481 | TRX addition (CHANGELOG 2328)
G2 sound ids | TR3X | highest id + 1 | no fixed size | MATCHES | x:sound/common.c:481 | TRX addition (CHANGELOG 2328)
G3 missing sample is worth a warning | TR1 | yes | one missing sound is silent; a level without any sample ends the game | MATCHES | t1:mnsound.c:104-107; t1:sndpc.c:159-176; editor Tr1.cs | -
G3 missing sample is worth a warning | TR2 | yes | - | CANNOT CHECK | - | PlaySoundEffect not decompiled
G3 missing sample is worth a warning | TR3 | yes | silent, no crash | MATCHES | t3:game/sound.cpp:94-103,165 | a sound without samples is simply not heard
G3 missing sample is worth a warning | TR1X | yes | silent, no crash | MATCHES | t3:game/sound.cpp:94-103,165 | a sound without samples is simply not heard
G3 missing sample is worth a warning | TR2X | yes | silent, no crash | MATCHES | t3:game/sound.cpp:94-103,165 | a sound without samples is simply not heard
G3 missing sample is worth a warning | TR3X | yes | silent, no crash | MATCHES | t3:game/sound.cpp:94-103,165 | a sound without samples is simply not heard
G4 default catalogs | TR1 | one per native game | not an engine question | CANNOT CHECK | - | editor data
G4 default catalogs | TR2 | one per native game | not an engine question | CANNOT CHECK | - | editor data
G4 default catalogs | TR3 | one per native game | not an engine question | CANNOT CHECK | - | editor data
G4 default catalogs | TR1X | one per native game | not an engine question | CANNOT CHECK | - | editor data
G4 default catalogs | TR2X | one per native game | not an engine question | CANNOT CHECK | - | editor data
G4 default catalogs | TR3X | one per native game | not an engine question | CANNOT CHECK | - | editor data
W2 horizon slot | TR1 | none | none | MATCHES | t1:objects.h:6-200; editor Tr1.cs | -
W2 horizon slot | TR2 | 254 / 355 | object HORIZON | MATCHES | t2:game/draw.cpp:175-181; t3:game/draw.cpp:1874 | -
W2 horizon slot | TR3 | 254 / 355 | object HORIZON | MATCHES | t2:game/draw.cpp:175-181; t3:game/draw.cpp:1874 | -
W2 horizon slot | TR1X | 184 / 254 / 355 | same | MATCHES | data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
W2 horizon slot | TR2X | 184 / 254 / 355 | same | MATCHES | data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
W2 horizon slot | TR3X | 184 / 254 / 355 | same | MATCHES | data/trx/ship/games/tr1/catalog_objects.csv:181, tr2 :255, tr3 :305 | -
W3 waterfall, optics slots | TR1 | none | WATERFALL only makes splashes, no slot scrolls its texture | MATCHES | t1:effects.c:302-332; editor Tr1.cs | -
W3 waterfall, optics slots | TR2 | none | no slot scrolls its texture | MATCHES | x:level/format/format_tr4.c:155 | -
W3 waterfall, optics slots | TR3 | none | no slot scrolls its texture | MATCHES | x:level/format/format_tr4.c:155 | -
W3 waterfall, optics slots | TR1X | none | no slot scrolls its texture | MATCHES | x:level/format/format_tr4.c:155 | -
W3 waterfall, optics slots | TR2X | none | no slot scrolls its texture | MATCHES | x:level/format/format_tr4.c:155 | -
W3 waterfall, optics slots | TR3X | none | no slot scrolls its texture | MATCHES | x:level/format/format_tr4.c:155 | -
W5 frame of 255 words | TR1 | 255 | no limit; the size of a frame comes from the number of meshes | MATCHES | t1:draw.c:1183; editor Tr1.cs | lower, safe; each frame needs exactly one rotation for each mesh
W5 frame of 255 words | TR2 | 255 | frame size is the high byte | MATCHES | t3:game/draw.cpp:304-306 | -
W5 frame of 255 words | TR3 | 255 | frame size is the high byte | MATCHES | t3:game/draw.cpp:304-306 | -
W5 frame of 255 words | TR1X | 255 | frame size read as U8 | MATCHES | x:level/sections/anims.c:61-62 | -
W5 frame of 255 words | TR2X | 255 | frame size read as U8 | MATCHES | x:level/sections/anims.c:61-62 | -
W5 frame of 255 words | TR3X | 255 | frame size read as U8 | MATCHES | x:level/sections/anims.c:61-62 | -
H2 file ending | TR1 | .phd | names in the program, data\*.phd | MATCHES | t1:file.c:31-54; editor Tr1.cs | -
H2 file ending | TR2 | .phd .tr2 .tr2 | the name comes from the script | CANNOT CHECK | - | not asked by the loaders read
H2 file ending | TR3 | .phd .tr2 .tr2 | the name comes from the script | CANNOT CHECK | - | not asked by the loaders read
H2 file ending | TR1X | .phd .tr2 .tr2 | any name of the gameflow; the TE games use these | MATCHES | data/te/tr1, tr3 gameflow.json5:30,28 | -
H2 file ending | TR2X | .phd .tr2 .tr2 | any name of the gameflow; the TE games use these | MATCHES | data/te/tr1, tr3 gameflow.json5:30,28 | -
H2 file ending | TR3X | .phd .tr2 .tr2 | any name of the gameflow; the TE games use these | MATCHES | data/te/tr1, tr3 gameflow.json5:30,28 | -
H3 Lara type, weather in the level | TR1 | no | no | MATCHES | t1:file.c:406-430; t1:types.h:252; editor Tr1.cs | -
H3 Lara type, weather in the level | TR2 | no | no | MATCHES | t3:specific/file.cpp:535-549; x:level/sections/rooms.c:386-405 | -
H3 Lara type, weather in the level | TR3 | no | no | MATCHES | t3:specific/file.cpp:535-549; x:level/sections/rooms.c:386-405 | -
H3 Lara type, weather in the level | TR1X | no | no | MATCHES | t3:specific/file.cpp:535-549; x:level/sections/rooms.c:386-405 | -
H3 Lara type, weather in the level | TR2X | no | no | MATCHES | t3:specific/file.cpp:535-549; x:level/sections/rooms.c:386-405 | -
H3 Lara type, weather in the level | TR3X | no | no | MATCHES | t3:specific/file.cpp:535-549; x:level/sections/rooms.c:386-405 | -
K2 zones cross monkey swings | TR1 | no | no enemy swings; an overlap has only an end bit | MATCHES | t1:box.c:110-122; editor Tr1.cs | -
K2 zones cross monkey swings | TR2 | no | no enemy swings; TR1 TR2 by TRX | MATCHES | x:pathing/box.c:39-48 | -
K2 zones cross monkey swings | TR1X | no | no enemy swings; TR1 TR2 by TRX | MATCHES | x:pathing/box.c:39-48 | -
K2 zones cross monkey swings | TR2X | no | no enemy swings; TR1 TR2 by TRX | MATCHES | x:pathing/box.c:39-48 | -
K2 zones cross monkey swings | TR3 | yes | the search never takes a swing: the overlap flags are worked out and not used | DIFFERS | t3:game/box.cpp:217-232 | zones are joined across a swing that no enemy can cross; t3:game/box.cpp:123-132 then takes Lara as reachable
K2 zones cross monkey swings | TR3X | yes | swing bit read from TR4 on only | DIFFERS | x:pathing/box.c:39-48 | -
K3 zones cross jumps | TR1 | no | no | MATCHES | t1:box.c:110-122; editor Tr1.cs | -
K3 zones cross jumps | TR2 | no | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
K3 zones cross jumps | TR3 | no | no | MATCHES | t3:game/box.cpp:217-232; x:pathing/box.c:39-48 | -
K3 zones cross jumps | TR1X | no | no | MATCHES | t3:game/box.cpp:217-232; x:pathing/box.c:39-48 | -
K3 zones cross jumps | TR2X | no | no | MATCHES | t3:game/box.cpp:217-232; x:pathing/box.c:39-48 | -
K3 zones cross jumps | TR3X | no | no | MATCHES | t3:game/box.cpp:217-232; x:pathing/box.c:39-48 | -
K4 steep floor has a slope box | TR1 | yes | made by the level tools, the engine only sees a height and a zone | CANNOT CHECK | t1:box.c:117-122; editor Tr1.cs | -
K4 steep floor has a slope box | TR2 | TR1 TR2 yes, TR3 no | made by the level tools, not by the engine | CANNOT CHECK | - | the engine only sees a box height
K4 steep floor has a slope box | TR3 | TR1 TR2 yes, TR3 no | made by the level tools, not by the engine | CANNOT CHECK | - | the engine only sees a box height
K4 steep floor has a slope box | TR1X | TR1 TR2 yes, TR3 no | made by the level tools, not by the engine | CANNOT CHECK | - | the engine only sees a box height
K4 steep floor has a slope box | TR2X | TR1 TR2 yes, TR3 no | made by the level tools, not by the engine | CANNOT CHECK | - | the engine only sees a box height
K4 steep floor has a slope box | TR3X | TR1 TR2 yes, TR3 no | made by the level tools, not by the engine | CANNOT CHECK | - | the engine only sees a box height
K5 five zones | TR1 | 2 ground zones and 1 fly zone are written | the same, for both flip states | MATCHES | t1:file.c:493-515; t1:box.c:49-52; editor Tr1.cs | -
K5 five zones | TR2 | 5 | CreateZone not decompiled | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
K5 five zones | TR3 | 5 | 4 ground by step 256, 512, 768, 1024; fly zone not read | MATCHES | t3:game/box.cpp:19-20,190-199,341-345; t3:game/lot.cpp:69-98 | EnemyZoneNotes agrees
K5 five zones | TR1X | 5 | 2 ground zones and 1 fly | MATCHES | x:pathing/box.c:641-644 | -
K5 five zones | TR2X | 5 | 4 ground zones | MATCHES | x:pathing/box.c:641-644; x:pathing/lot.c:20-29 | -
K5 five zones | TR3X | 5 | 4 ground zones | MATCHES | x:pathing/box.c:641-644; x:pathing/lot.c:20-29 | -
K6 box without overlaps = overlap 16383 | TR1 | marker | no such marker: overlap[16383] is read | DIFFERS | t1:box.h:13; t1:box.c:106-122,158; editor Pathfinding.cs | same as TR3; TRX ends the list (x:pathing/box.c:50-56)
K6 box without overlaps = overlap 16383 | TR2 | marker | - | CANNOT CHECK | - | tr2main has no body for this function (TR2_progress.txt:220-224), only TRX hints
K6 box without overlaps = overlap 16383 | TR3 | marker | no such marker: overlap[16383] is read | DIFFERS | t3:game/box.cpp:212-223 | reads past the table until a word with bit 15; mostly harmless as the zone test drops the garbage; not run
K6 box without overlaps = overlap 16383 | TR1X | marker | out of range ends the list | MATCHES | x:pathing/box.c:50-56 | -
K6 box without overlaps = overlap 16383 | TR2X | marker | out of range ends the list | MATCHES | x:pathing/box.c:50-56 | -
K6 box without overlaps = overlap 16383 | TR3X | marker | out of range ends the list | MATCHES | x:pathing/box.c:50-56 | -

## 3. Limits (Catalogs/Engines/<version>/Limits.xml)

TR1X, TR2X, TR3X have only their own OverlapLimit; every other limit falls back to the native game.

question | engine | the editor says | the engine does | verdict | proof file:line | remark
--- | --- | --- | --- | --- | --- | ---
LIM rooms | TR1 | 1024 | 1024 | MATCHES | t1:types.h:237; t1:file.c:160; editor Limits.xml | but only 100 rooms in one picture (t1:draw.c:5,241)
LIM rooms | TR2 | 1023 | 1024 fit | MATCHES | t2:specific/file.cpp:466; t3:specific/file.cpp:165 | one less, safe
LIM rooms | TR3 | 1023 | 1024 fit | MATCHES | t2:specific/file.cpp:466; t3:specific/file.cpp:165 | one less, safe
LIM rooms | TR1X | native 1024/1023/1023 | 1024 | MATCHES | x:rooms/const.h:3; x:level/sections/rooms.c:291-298 | -
LIM rooms | TR2X | native 1024/1023/1023 | 1024 | MATCHES | x:rooms/const.h:3; x:level/sections/rooms.c:291-298 | -
LIM rooms | TR3X | native 1024/1023/1023 | 1024 | MATCHES | x:rooms/const.h:3; x:level/sections/rooms.c:291-298 | -
LIM items | TR1 | 256 | 256, more do not load | MATCHES | t1:lara.h:11; t1:file.c:365; editor Limits.xml | objects made in play share the 256 (t1:items.c:71-80)
LIM items | TR2 | 256, warned at 256 | 256 fit, 257 stops the load | MATCHES | t2:specific/file.cpp:763; t3:specific/file.cpp:518 | the compiler warns one too early (>=)
LIM items | TR3 | 256, warned at 256 | 256 fit, 257 stops the load | MATCHES | t2:specific/file.cpp:763; t3:specific/file.cpp:518 | the compiler warns one too early (>=)
LIM items | TR1X | 256 | 10240; a trigger reaches the first 1024 | DIFFERS | x:level/sections/objects.c:201; docs/tr2/CHANGELOG.md:497 | -
LIM items | TR2X | 256 | 10240; a trigger reaches the first 1024 | DIFFERS | x:level/sections/objects.c:201; docs/tr2/CHANGELOG.md:497 | -
LIM items | TR3X | 256 | 10240; a trigger reaches the first 1024 | DIFFERS | x:level/sections/objects.c:201; docs/tr2/CHANGELOG.md:497 | -
LIM texture infos | TR1 | 1800 | 2048 | MATCHES | t1:3dglodef.h:16; t1:file.c:314; editor Limits.xml | lower, safe
LIM texture infos | TR2 | 2000 | 2048 | MATCHES | t2:global/vars.h:576; t2:specific/file.cpp:704 | lower, safe
LIM texture infos | TR3 | 4000 | 4096 in the patched source; original value unknown | CANNOT CHECK | t3:global/types.h:67; t3 CHANGELOG.md:108 "Raise TPage/TInfos limits" | the original may be lower than 4000
LIM texture infos | TR1X | 1800/2000/4000 | no limit | DIFFERS | docs/tr1/CHANGELOG.md:113,521; docs/tr2/CHANGELOG.md:145,614 | -
LIM texture infos | TR2X | 1800/2000/4000 | no limit | DIFFERS | docs/tr1/CHANGELOG.md:113,521; docs/tr2/CHANGELOG.md:145,614 | -
LIM texture infos | TR3X | 1800/2000/4000 | no limit | DIFFERS | docs/tr1/CHANGELOG.md:113,521; docs/tr2/CHANGELOG.md:145,614 | -
LIM texture pages | TR1 | 16 | table of 32, not checked; all data together 3.5 MB | MATCHES | t1:3dglodef.h:18; t1:file.c:142-146; t1:specific.h:6; editor Limits.xml | lower, safe
LIM texture pages | TR2 | 32 | 32 | MATCHES | t2:global/vars.h:586,622 | -
LIM texture pages | TR3 | 32 | 32 in the patched source; original value unknown | CANNOT CHECK | t3:global/types.h:66; t3 CHANGELOG.md:108 | -
LIM texture pages | TR1X | 16/32/32 | no limit | DIFFERS | x:level/sections/textures.c:183-196; docs/tr2/CHANGELOG.md:145 | -
LIM texture pages | TR2X | 16/32/32 | no limit | DIFFERS | x:level/sections/textures.c:183-196; docs/tr2/CHANGELOG.md:145 | -
LIM texture pages | TR3X | 16/32/32 | no limit | DIFFERS | x:level/sections/textures.c:183-196; docs/tr2/CHANGELOG.md:145 | -
LIM room vertices | TR1 | 1500 | 1500, not checked | MATCHES | t1:3dglodef.h:12; t1:3dglobal.c:50; t1:3d_gen.c:558-572; editor Tr1.cs | was DIFFERS; the editor was corrected
LIM room vertices | TR2 | 65536 | buffer of 1500, filled without a check | DIFFERS | t2:global/vars.h:582; t2:3dsystem/3d_gen.cpp:772-802 | -
LIM room vertices | TR3 | 65536 | buffer of 1500, filled without a check | DIFFERS | t3:3dsystem/hwinsert.cpp:15; t3:specific/transform.cpp:234-248 | -
LIM room vertices | TR1X | 65536 | signed 16 bit count: 32767 | DIFFERS | x:level/sections/rooms.c:122 | -
LIM room vertices | TR2X | 65536 | signed 16 bit count: 32767 | DIFFERS | x:level/sections/rooms.c:122 | -
LIM room vertices | TR3X | 65536 | signed 16 bit count: 32767 | DIFFERS | x:level/sections/rooms.c:122 | -
LIM room faces | TR1 | 2800 for each room | 3000 for the whole picture, not checked | DIFFERS | t1:3dglodef.h:13; t1:3dglobal.c:51; t1:3dinsert.c:315-317; editor Rooms.cs | sprites and objects count too
LIM room faces | TR2 | 2800 | no fixed table per room; 16 bit count | CANNOT CHECK | t2:global/vars.h:569-570; x:level/sections/rooms.c:161-166 | where 2800 comes from is not in these sources; for TRX no limit but 32767 was seen
LIM room faces | TR3 | 2800 | no fixed table per room; 16 bit count | CANNOT CHECK | t2:global/vars.h:569-570; x:level/sections/rooms.c:161-166 | where 2800 comes from is not in these sources; for TRX no limit but 32767 was seen
LIM room faces | TR1X | 2800 | no fixed table per room; 16 bit count | CANNOT CHECK | t2:global/vars.h:569-570; x:level/sections/rooms.c:161-166 | where 2800 comes from is not in these sources; for TRX no limit but 32767 was seen
LIM room faces | TR2X | 2800 | no fixed table per room; 16 bit count | CANNOT CHECK | t2:global/vars.h:569-570; x:level/sections/rooms.c:161-166 | where 2800 comes from is not in these sources; for TRX no limit but 32767 was seen
LIM room faces | TR3X | 2800 | no fixed table per room; 16 bit count | CANNOT CHECK | t2:global/vars.h:569-570; x:level/sections/rooms.c:161-166 | where 2800 comes from is not in these sources; for TRX no limit but 32767 was seen
LIM lights of a room | TR1 | 20, "may cause crashes" | no limit, the loop takes them all | DIFFERS | t1:file.c:203-207; t1:output.c:274; editor Rooms.cs | harmless: the warning is only too strict
LIM lights of a room | TR2 | 20 | no such limit seen; list is allocated by its count | CANNOT CHECK | t3:specific/litesrc.cpp:271; x:level/sections/rooms.c:408-440 | the original tool may have had it; the engines read here loop over all
LIM lights of a room | TR3 | 20 | no such limit seen; list is allocated by its count | CANNOT CHECK | t3:specific/litesrc.cpp:271; x:level/sections/rooms.c:408-440 | the original tool may have had it; the engines read here loop over all
LIM lights of a room | TR1X | 20 | no such limit seen; list is allocated by its count | CANNOT CHECK | t3:specific/litesrc.cpp:271; x:level/sections/rooms.c:408-440 | the original tool may have had it; the engines read here loop over all
LIM lights of a room | TR2X | 20 | no such limit seen; list is allocated by its count | CANNOT CHECK | t3:specific/litesrc.cpp:271; x:level/sections/rooms.c:408-440 | the original tool may have had it; the engines read here loop over all
LIM lights of a room | TR3X | 20 | no such limit seen; list is allocated by its count | CANNOT CHECK | t3:specific/litesrc.cpp:271; x:level/sections/rooms.c:408-440 | the original tool may have had it; the engines read here loop over all
LIM boxes | TR1 | 32768 | 15 bit, and -1 is none | MATCHES | t1:box.h:8-9; editor Limits.xml | -
LIM boxes | TR2 | 32768 | 16 bit numbers; more bits not seen | CANNOT CHECK | t2:global/types.h:1997-2003 | box code not decompiled
LIM boxes | TR3 | 2048, warned at 2048 | 11 bits, 2047 = none, so 2047 fit | MATCHES | t3:game/box.cpp:204-223; t3:global/types.h:806; x:level/sections/rooms.c:358-361 | -
LIM boxes | TR3X | 2048, warned at 2048 | 11 bits, 2047 = none, so 2047 fit | MATCHES | t3:game/box.cpp:204-223; t3:global/types.h:806; x:level/sections/rooms.c:358-361 | -
LIM boxes | TR1X | 32768 | signed 16 bit: 32767 | MATCHES | x:level/sections/rooms.c:365 | -
LIM boxes | TR2X | 32768 | signed 16 bit: 32767 | MATCHES | x:level/sections/rooms.c:365 | -
LIM overlaps | TR1 | 16384 | 14 bit | MATCHES | t1:box.h:13; t1:box.c:106; editor Limits.xml | -
LIM overlaps | TR2 | 16384 | index is 16 bit, mask not decompiled | CANNOT CHECK | t2:global/types.h:1997-2003 | -
LIM overlaps | TR3 | 16384 | 14 bits | MATCHES | t3:game/box.cpp:212 | -
LIM overlaps | TR1X | 1073741824 | 30 bits by the injection | MATCHES | x:pathing/const.h:11; x:inject/data/pathing.c:17-21 | -
LIM overlaps | TR2X | 1073741824 | 30 bits by the injection | MATCHES | x:pathing/const.h:11; x:inject/data/pathing.c:17-21 | -
LIM overlaps | TR3X | 1073741824 | 30 bits by the injection | MATCHES | x:pathing/const.h:11; x:inject/data/pathing.c:17-21 | -
LIM samples | TR1 | 256 | allocated by the count, no limit but the memory | MATCHES | t1:sndpc.c:159-191; editor Limits.xml | lower, safe
LIM samples | TR2 | 256 | 256 buffers | MATCHES | t2:global/vars.h:605; t3:specific/ds.cpp:7 | -
LIM samples | TR3 | 256 | 256 buffers | MATCHES | t2:global/vars.h:605; t3:specific/ds.cpp:7 | -
LIM samples | TR1X | catalog 256, compiler 1000 | 1000 | DIFFERS | trx/av/audio.h:10; trx/av/audio_sample.c:354 | catalog wrong, Trx.cs:21 right
LIM samples | TR2X | catalog 256, compiler 1000 | 1000 | DIFFERS | trx/av/audio.h:10; trx/av/audio_sample.c:354 | catalog wrong, Trx.cs:21 right
LIM samples | TR3X | catalog 256, compiler 1000 | 1000 | DIFFERS | trx/av/audio.h:10; trx/av/audio_sample.c:354 | catalog wrong, Trx.cs:21 right
LIM flip map slots | TR2 | not checked | 10 | DIFFERS | t2:global/vars.h:662; t3:game/control.cpp:62,1288 | -
LIM flip map slots | TR3 | not checked | 10 | DIFFERS | t2:global/vars.h:662; t3:game/control.cpp:62,1288 | -
LIM flip map slots | TR1X | not checked | 10 | DIFFERS | x:rooms/common.c:38,626-634 | -
LIM flip map slots | TR2X | not checked | 10 | DIFFERS | x:rooms/common.c:38,626-634 | -
LIM flip map slots | TR3X | not checked | 10 | DIFFERS | x:rooms/common.c:38,626-634 | -
LIM room size 32 | TR1 | 32, a warning | the place of a vertex is a signed 16 bit number, so 32 sectors | MATCHES | t1:3d_gen.c:572-576; editor Rooms.cs | -
LIM room size 32 | TR2 | 32, a warning | no table by room size found | CANNOT CHECK | t3:specific/file.cpp; x:level/sections/rooms.c:345-352 | so "may cause trouble" is all that can be said
LIM room size 32 | TR3 | 32, a warning | no table by room size found | CANNOT CHECK | t3:specific/file.cpp; x:level/sections/rooms.c:345-352 | so "may cause trouble" is all that can be said
LIM room size 32 | TR1X | 32, a warning | no table by room size found | CANNOT CHECK | t3:specific/file.cpp; x:level/sections/rooms.c:345-352 | so "may cause trouble" is all that can be said
LIM room size 32 | TR2X | 32, a warning | no table by room size found | CANNOT CHECK | t3:specific/file.cpp; x:level/sections/rooms.c:345-352 | so "may cause trouble" is all that can be said
LIM room size 32 | TR3X | 32, a warning | no table by room size found | CANNOT CHECK | t3:specific/file.cpp; x:level/sections/rooms.c:345-352 | so "may cause trouble" is all that can be said
LIM music tracks | TR1 | not checked | only 2 to 63 play, any other number does nothing | DIFFERS | t1:types.h:239; t1:control.c:1242-1243; editor TriggerRules.cs | the DOS program also changes the numbers: 3 to 12 and 14 to 21 are silent, 13 and 26 to 56 are sound effects (t1:sndpc.c:81-107)
LIM music tracks | TR2 | 0-1023 | 2 to 63, others silent | DIFFERS | t2:game/control.cpp:176-180 | no hint in the editor
LIM music tracks | TR3 | 0-1023 | 2 to 127, others silent | DIFFERS | t3:game/control.cpp:2167-2171 | no hint in the editor
LIM music tracks | TR1X | 0-1023 | below 1024 | MATCHES | x:music/common.c:920 | -
LIM music tracks | TR2X | 0-1023 | below 1024 | MATCHES | x:music/common.c:920 | -
LIM music tracks | TR3X | 0-1023 | below 1024 | MATCHES | x:music/common.c:920 | -

Whether the limit itself fits (D10, case 14): TR2 and TR3 load exactly 256 items and exactly the full texture info table, so ">" is right there (status bar right, compiler one too early). Boxes in TR3 and TR3X are the other way: 2047 is the "none" number, so ">=" is right.

## 4. The disagreements of the inventory

case | which side is right in the engine
--- | ---
2a additive in TR1, TR2 | the compiler (1). TR1 and TR2 have no additive faces (t1:3dglobal.c:57-67; t2:global/types.h:793). The tool must not offer it.
3, D18 quicksand | the panel. TR2 has no reader for 0x80; the compiler should write it for TR3 only (TRX gets it by injection). In TR1 and TR2 the stray bit does no harm that was seen.
4, D17 camera bits | the user side. TR2 and TR3 ignore locked, sniper and glide out, so stray bits do nothing there. In TRX a kept sniper camera (0x3) becomes a locked one. The move timer of TR3 only softens the look target; that of TR3X moves the camera (same file, other engine).
5, D1 flip groups | the compiler. TR1, TR2, TR3 have one flip state for all rooms; TRX has 0-9 with the option and one without. 0-14 is right in none of my engines. The editor was corrected: 0 in TR1, TR2 and TR3, 0-9 in TRX.
6 rooms past 255 | Trx.cs. The portal is there; the warnings of FloorData.cs:313, 330 and GetRearrangedRooms are false for TRX. But in TR3X the box number written with it is wrong (section 5, 1).
7 reverb | neither for old numbers: TR3 plays none, TRX clamps every number above 3 to Large.
8 page size | 256 for all my engines.
9, D22 properties by game | one catalog per TRX game: the engine looks the slot up in the object table of the running game.
10 slot of the properties | object properties go to the slot that is written, item properties to the item. The compiler half that writes the raw slot sets it for that raw object only; which slot the placed pickup has in the level decides, and that needs a run to settle.
13 double sided counts | the compiler for TR1, TR2 (the face is there twice). TR1X, TR2X would take the bit, so one face would do.
14, D10 at the limit | items and texture infos ">", boxes ">=" (above).
15, D13 monkey swings and enemies | ClassicPathfindingRules for TR1X, TR2X (no). The text in EnemyZoneNotes.cs:37 is wrong for them. And for TR3, TR3X the rule itself is wrong: no enemy before TR4 swings.
17 samples | Trx.cs (1000). The catalog value 256 is wrong for TRX.
18, D19 dithering in TR1X | LevelOptionSupport for the question "does it matter"; the 8 bit page of the level file is replaced by the pages of the injection. Not run.
19, D2 names of light effects | the compiler: TR2X uses the TR2 light modes (flicker, glow, sunset), so the panel must show the TR2 names for TR2X.
D3 sky and outside in TR1 | the panel: off in TR1, on in TR1X.
D5, D6 fog bulbs | no fog bulb in TR1-TR3 and TR1X-TR3X; whoever places one gets nothing. The command that refuses is right.
D7 flybys in TR1-TR3 | both: no flyby sequence exists, but the cinematic frames made from them are loaded and used in TR2 and TR3 (t2:specific/file.cpp:962-969; t3:specific/file.cpp:596-611). The menu is useful only with that meaning.
D9 room size 32 | none of the engines has a table of that size in what was read; a warning is enough, no hard stop.
D21 depth of object light | TR3 and TR3X: lights have 8 bit color, the room ambient for objects is gray (t3:specific/litesrc.cpp:269).
1, 2b, 11, 12, 16, D4, D8, D11, D12, D14-D16, D20 | not about my engines.

## 5. DIFFERS, by what a builder would notice

Each was read a second time with the aim to disprove it. A point that says "Corrected" is done in the editor, and its text tells how it was before; the rows of TR2, TR3 and TRX above may still tell that too.
The other points were not looked at again.

1. TR3X: enemies on a sector with a portal to a room past 254 get a wrong box.
   Input: TR3X level with more than 255 rooms, a floor or ceiling portal to one of the last, an enemy walking over that sector.
   The editor writes (box << 4) | footstep, the engine takes the number as it is; so it is another box or none; for a number past the list Box_GetBox returns null and Box_BadFloor reads through it, so a crash is likely. Only TR3X; TR1X and TR2X write a plain number.
   Second look: M_SectorOverwrite has no version branch, and the overwrite is made after WriteSectorBoxes. Stands.
   Correction: in TrxSectorOverwrite (TrxInjector.cs:239) write (BoxIndex >> 4) & 0x7FF for TR3X, and -1 for 0x7FF.
2. TR1, TR2, TR3: a room with more than 1500 vertices overruns a buffer of the game (crash or broken picture).
   Input: imported geometry with 2000 vertices in one room. The editor allows 65536 and says nothing.
   Second look: neither calc_roomvert has a check; TRX lists the crash as fixed. Stands (TR1: t1:3d_gen.c:558-572).
   Correction: RoomVertexCount 1500 in the Limits.xml of TR1, TR2, TR3; 32767 in new entries of TR1X, TR2X, TR3X. Corrected (in the engine specs).
3. TR3, TR3X: room sprites are drawn by the engine, the editor leaves them out.
   Input: a sprite placed in a TR3 room: it is not in the level. Rooms.cs:739 says "unsupported since TR3".
   Second look: S_InsertRoom calls ins_room_sprite with the count of the file, and the loader keeps the whole mesh data. Stands; whether the tint format fits TR3 needs a run.
   Correction: write the sprites and their vertices for native TR3 too, and widen R11.
4. TR1X, TR2X, TR3X: false warnings for limits that TRX does not have.
   Input: 300 moveables or 2100 texture infos in a TR1X level. Correction: ItemMaxCount 10240, ItemSafeCount 1024 (trigger numbers), high texture limits, SoundSampleCount 1000 in the three Limits.xml.
5. TR1X, TR2X: Lara crawls, the editor thinks that she does not.
   Input: a TR1X level with a passage 512 units high: the reach analysis calls it closed. It is a player option, on by default.
   Second look: the TE games of TRX for TR1 and TR2 load lara_animations.bin. Stands for them; a gameflow without that file has no crawling.
   Correction: MovementProfile.ForGame: compare the game itself, not Native(), with TR1 and TR2.
6. TR1X, TR2X, TR3X: flyby bit 15 is "Unused" in the editor and stops the sequence in TRX.
   Input: set flag 15 on the last camera of a sequence: it never plays. Correction: name it "One shot (TRX: never plays)" for TRX, or do not write it.
7. All: a flip map trigger with a number above 9 writes outside a table.
   Input: flip map trigger with target 10. Correction: target range 0-9 for FlipMap, FlipOn, FlipOff in these versions. Corrected, for TR4 too.
8. TR1, TR2, TR3, TRX without the option: flip groups 1-14 are offered and all rooms flip together.
   Input: groups 1 and 2 in TR3, flip group 1: both change. Correction: MaxGroup 0 there. Corrected; TRX without the option offers 0 to 9.
9. TR1: the Antitrigger type is offered, the original game does not know it (t1:objects.h:267-278).
   Input: antitrigger on a door in TR1. Correction: offer it from TR2 on and in TR1X. Corrected; one that a level has already is written as before, with a warning.
10. TR3: reverb is read and never used on the PC. TRX: "Pipe" sounds as "Large".
   Input: any reverb in TR3; preset 4 in TR3X. Correction: say so for TR3; 4 presets for TRX.
11. TR2, TR2X: the timer of a play audio trigger delays the track; the editor counts it as unread.
   Input: timer 5 on the second trigger of a sector: no warning, though the game uses the timer of the first. Correction: TriggerCheck.UsesTimer: PlayAudio true for native TR2.
12. TR3, TR3X: one shot of play audio does not mean "once"; it is a sixth code bit.
   Input: a track without one shot, triggered twice with the same code bits: plays once. Correction: text only.
13. TR2X: the panel shows the TR4 names of the light effects (case 19). Correction: compare Native() in RoomOptionsViewModel.cs:564.
14. TR3, TR3X: enemy zones are joined across monkey swings that no enemy can take.
   Input: two floors joined by a swing only: the enemy takes Lara for reachable and cannot come. Correction: SupportsMonkeySwings from TR4 on; it changes levels that exist, so ask first. The original tools may have done the same.
15. TR3: a timer on a flip effect does nothing, yet TriggerCheck warns when it is overridden. Correction: UsesTimer: FlipEffect false for native TR3 (done for TR1; TR2 likely).
16. TR2: tracks above 63 and TR3: tracks above 127 are silent, no hint. Correction: a check in the trigger window.
17. TR3: a box without overlaps points to overlap 16383, which the engine reads as a real one past the end of the table. Usually harmless, not run. Correction: give such a box one overlap to itself with the end bit.
18. TR1X, TR2X: the engine knows double sided faces; the editor writes them twice. Costs faces only.

19. TR1: room vertices of a water room get lighter and darker by themselves (R10), which the 3D view does not show. The level file is right.
20. TR1: only the music tracks 2 to 63 play, and the DOS program turns many of them into sound effects. Not checked by the editor.

Not a fault: TR3X lights objects with half of the light of the room, the sun and the brightest bulb. The TRX team confirmed that this is intended and follows the PlayStation game, so the editor shows it.

## 6. What could not be checked

- TR1: how it looks and plays was not run; the source was read only.
- TR2: trigger types, code bits, sector types, slopes, zones, wind, because the functions are not decompiled.
- TR3: the original limits of texture infos and pages (the source at hand raised them).
- Where the editor's 2800 faces, 20 lights and size 32 come from: no engine here has them.
- O8, O9, G4, K4: questions of the editor or of the original level tools, or ones that need a run.
