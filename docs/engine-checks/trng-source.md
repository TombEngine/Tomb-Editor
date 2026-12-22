# Tomb Editor against the ORIGINAL source of TRNG (engine version 1.3.1.0)

Only read. Nothing was run or built, no repository was changed. "Proven" means: proven by reading. What needs the game is said.
Sources (line numbers of the original files, folder Tomb_NextGeneration):
- NG = Tomb_NextGeneration.cpp, ZP = zPatchesTomb4.cpp, LP = ListTr4Patch.cpp, FE = trng_flipeffects.cpp, WE = trng_weather.cpp, ST = structures.h, H = Tomb_NextGeneration.h
- ZR = zRoomEditor.cpp: the patches of NGLE and tom2pc, so what the original editor writes
- t4 = trxyebeep/tomb4-legacy/TOMB4 (the code under TRNG where TRNG has no patch)
- exe 0x... = address in the old tomb4.exe that comes with TRNG-CE (binaries/old/tomb4.exe), read as assembler
"No patch" means: no address of that function is in ListTr4Patch.cpp, so TRNG runs the TR4 code.

## 1. New faults of the editor, most noticeable first

N1. CONDITIONS WITHOUT AN EXTRA NEVER START OBJECTS.  [proven on both sides]
  Input: condition 2 (item is in the inventory) with a door in the same sector. Word 1 is 0x0002. The condition is true, the door never opens.
  Engine: the word is used as the activation word (ZP:14655-14660). TRNG switches the five buttons on only when the condition has an extra
  (TestRestore, NG:41302-41308). With no button on, the object gets nothing and is left out (exe 0x44A5D3-0x44A66F).
  Conditions concerned: 1, 2, 15, 17-19, 26-28, 30, 31, 33-35, 46-51, 56-59, 81, 85-92, and conditions of plugins that do not say "has an extra".
  Flip effects and actions in the same sector still work, which hides the fault.
  NGLE keeps all five buttons on (ZR:27449, 27533, 27576, 27597).
  Editor: FloorData.cs, "Omit writing bitmask for ConditionNg".
  Fix: when the condition has no extra list, write the code bits of the trigger (all on by default) into 0x3E00. Do it together with N2.
N2. CONDITION 34 (Lara touches a static) writes its static like a moveable.  [proven]
  Input: condition 34, static with script id 5. The word is 0x0005 = "object 5"; NGLE writes 0x3405 (ZR:25079-25092).
  The engine does not skip this word (NG:40110-40127), so item 5 is handled as an object of the trigger. Today it only gets its timer changed;
  after the fix of N1 it would be activated.
  Fix: FloorData.cs, ParameterNg: type 0 only for a MoveableInstance; every other target gets 13 << 10.
N3. OBJECT TRIGGERS AND ACTIONS WITH BIG OR NEGATIVE TIMERS: findings 1 and 2 below.  [proven]
N4. ACTION 45 (start a flyby) names the wrong sequence.  [proven]
  Input: sequence 0 has 6 cameras, action 45 on the first camera of sequence 1. The editor writes 6 (number of the camera in the file).
  The engine starts SEQUENCE 6 (NG:4723-4754, 6878-6881). NGLE writes the sequence (ZR:25938-25967, 35127-35160).
  Fix: TriggerParameterEncoder: Sequence for a flyby camera.
N5. ACTION 70 (attract to the south with speed) does nothing.  [proven]
  The engine takes the speed from the extra (NG:7261); the catalog has no extra for 70, so the speed is 0.
  Fix: extra 1-127 for action 70, as its neighbours have it.
N6. RANGE OF AN ANIMATED TEXTURE is another one than the builder thinks: finding 6. Flip effects 56, 57, 59, 60, 94 and condition 32.  [proven]
N7. FLIP EFFECTS 77 AND 80 with an animation slot above 127.  [proven]
  Input: slot 200. The value has bit 0x8000 = "end of the list": the engine takes slot 72 and all later triggers of the sector are lost.
  NGLE offers 0-127 only (ZR:24831-24843). Fix: end the list at 127.
N8. MORE THAN 512 ROOMS (the editor allows 1023).  [proven; the kind of crash needs the game]
  Table of flip rooms: 512 entries (ST:3326-3330), written for every room (ZP:2093-2107): rooms 512 and above overwrite the settings behind it.
  Room slots 512 and above have no conversion for scripts, flip effects and statics (ZP:14997, 14799). NGLE stops at 512 (RoomEditor.h:277).
  Fix: limit 512 for NG (TR4 keeps its own); warn also when a room slot, not only the count, is above 511.
N9. LONG SOUNDS: the warning looks at the wrong size.  [proven; the crash needs the game]
  TRNG reads a sample into a buffer of 786,522 bytes (LP:9102-9109, exe 0x471A17); TR4 262,234. Nothing is checked (exe 0x474612).
  WadSample.CompileSamples compares the size of the SOURCE file with 256 KB. The file gets the converted sound.
  Input: 20 s, 11 kHz, 8 bit = 220 KB: no warning, but 882,000 bytes in the level = past the buffer. And 300 KB in 22 kHz, 16 bit: warning, but fine in TRNG.
  Fix: compare currentSample.Data.Length; limit 768 KB for NG, 256 KB for TR4. 768 KB are 17.8 s.
N10. FLYBY SEQUENCES 128-255 write outside the tables.  [proven]
  TRNG has room for sequences 0-127, 128 sequences and 512 cameras (LP:3507-3555, 3560-3592). No test.
  Fix: limit 127 for NG, 7 for TR4 (8 sequences, 128 cameras), and a warning for the number of cameras.
N11. ROOM NUMBERS ABOVE 255 in flip effects 175, 176, 178, 179, 361 are cut to 8 bits by the engine; the editor writes them without a word.  [proven]
N12. NG STRINGS ABOVE 255 in flip effects 204 and 360: string 300 shows string 44 (FE:3223-3245, 5455). Fix: end the list at 255.  [proven]
N13. FLIP EFFECT 391 offers 0-3000 frames, the engine keeps the low 8 bits (FE:7704): 300 gives 44. The list of TRNG has the same fault.
  Fix: 0-255, or a warning.  [proven]
N14. TWO CONDITIONS in one sector: the second one is not asked. With an object as target it becomes an object trigger. TriggerCheck is silent.
  Fix: a warning.  [proven]
N15. Small: flip effect 63 has a value 3 (explode Lara, FE:3215) that the list lacks. Transparency 31 is called 124, NGLE says 126.

## 2. Findings 1-9 of trng-compiler.md

1. CONFIRMED. Setup word gets the high byte of the timer.
   Input: door, timer -5, one shot off, only code bit 1: 0xFFFB in place of 0x02FB: one shot on and all code bits on.
   Fix: keep the low byte only (FloorData.cs, triggerSetup, "all other triggers").
   ALSO: the timer byte has a SIGN (ZP:14446-14452; exe 0x44A594 in TR4 too): 200 is -56, a delay of 56 s and not a run of 200 s.
   Real range of a plain timer: -128..127. With a TIMER_FIELD trigger: -512..511 (ZP:14476-14490). The editor should warn outside.
   The setup word itself is written by the NGLE exe, not by the source, so what NGLE writes for -5 is not known.
2. CHANGED, and worse. An action as first trigger puts its extra into the setup word.
   Input: action with extra 1, one shot off: bit 0x100 is set, so the action runs once for ever (ZP:3829) and objects of the sector are one shot too.
   Every odd extra does it. Same with flip effects up to 46 and a big timer. Fix: the same low byte.
3. REFUTED. The loader turns slots into file rooms itself (ZP:14790-14808), and NGLE writes slots too (ZR:15206-15227, 31136-31144). Do not change it.
   Left over: slots 512 and above are not converted (N8).
4. CONFIRMED. Tables of 40 sets, loops run to the count of the file (ST:4390-4403). One entry per set, UV sets first, counts not above 40, with a warning.
5. CONFIRMED by reading, last proof needs the game. A UV set that is only additive or only mirrored is not set up for scrolling.
   Fix: write also a plain sequence for a UV set that has none.
6. CONFIRMED. The number is the first entry in the table of the FILE (0-based, UV sets first), as in NGLE. With one entry per set (4) it is the set number.
   Flip effect 59 ("second P range") hits a second entry of the first set today (FE:2563-2576); one entry per set cures that too.
7. CONFIRMED by the reader of NGLE (ZR:3525-3620): "for (j = first; j <= last; j += step)". 98 lists lack their last value. Fix NgXmlBuilder: i <= end.
   SLOT_MESH_MOVEABLES.txt must be repaired first. TRGFile.cs also refuses a plugin list with a step (sixth part); such a list is empty in the editor.
8. CHANGED. In the level file it is harmless (the engine takes 5 bits, NG:41291-41293). In the SCRIPT EXPORT it is wrong:
   condition 23 with extra 40 is exported as $2817, TriggerGroup takes 40 + 32 = 72 (NG:38564-38567) and the condition is never true. Right: $0817.
   Triggers taken over from NGLE (extra 0-31) find no list entry. Fix: keys 0-31, texts 32-63 and 64-95.
9. - 16 frames per range: TRUE for the original (H:1110, ST:2905-2945). A UV set overflows above 16 tiles with all its variants (8 frames x 3 = 24).
   - 512 rooms: TRUE (N8).
   - Shared floor data: conditions with one shot share their memory when two sectors share the data (NG:41240-41256): the second place stays dead.
     Flip effects and actions add the low byte of the sector to the key (NG:44392, ZP:3811-3815), so they are nearly always apart.
     Fix: do not share floor data that holds a one-shot condition.
   - Not looked at again: rearranged vertical rooms, height that is no power of two, AI objects.

## 3. Rows CANNOT CHECK of sources-late.md, column TRNG (26): 16 MATCHES, 10 DIFFERS

R2 rain and snow, strength: MATCHES. Flags 0x800 / 0x400, strength 0-3 per room from chunk 0x8009 (WE:192-292). The four editor values are right.
R3 R12 light effects: MATCHES. No patch on the room vertices, TR4 code t4:specific/drawroom.cpp:98.
R4 R5 reverb: DIFFERS. No reverb code in TRNG, and TR4 never calls it. The value of a room does nothing without FLEP. Correction: say "needs FLEP".
S7 TEX3 footsteps: DIFFERS. No patch; Custom1 and Custom2 read past the 14 entries (t4:game/footprnt.cpp:33). The editor knows "with FLEP"; it should warn.
S8 mirror portal: MATCHES (no; mirrors come from the script only).
T10c one shot of a CD trigger: DIFFERS. No patch on exe 0x44AA8F and 0x44BDF0: a track plays once per set of code bits, with or without one shot;
  one shot is only a sixth bit of that set. Loop tracks (97, 102, 105-111) always start. Tracks 128 and above are ignored.
T10d one shot of flip effects and actions: MATCHES (NG:44421-44425, ZP:3829).
O4 O5 Lua: MATCHES (no Lua in the source).
O10 AI objects: MATCHES. Own table, only its memory is made bigger (LP:8365).
L4 color of a fog bulb: MATCHES (no; red byte only). New: 80 bulbs per level in TRNG, 32 seen at a time (LP:666-676, 5764-5790); TR4 20 and 5.
L6 32-bit room light: DIFFERS without FLEP: no patch, TRNG reads 16 bit. The text of the editor says so already; no change needed.
K1 lights per room 20: MATCHES (TR4 takes 21; TRNG makes the memory for lights four times bigger, LP:1041-1057).
X1b X2 blend modes 3 and up: DIFFERS without FLEP: no patch, such a face is not drawn (t4:specific/output.cpp:148). The editor should say "needs FLEP".
G2 sound map: MATCHES, 2048 (LP:3470-3481, ZP:30180-30192), used when the demo size is not 0, as the editor writes it.
K1 number of samples 256: MATCHES (table of TR4, no patch). But see N9 for the size of ONE sample.
C3 move timer: DIFFERS. The fixed camera always moves with speed 1 (exe 0x444009); the patch there only catches crashes (NG:38060-38090).
  Only 0 or not 0 counts: from one fixed camera to the next the LOOK turns slowly when it is not 0 (t4:game/camera.cpp:1291-1303).
  HasMoveTimer says yes for NG; it should say no, or explain this.
C4 glide out: DIFFERS. Flag 4 of a camera is never read by TR4 or TRNG. FLEP patch only. Correction: HasGlideOut "with FLEP".
C5 limit: DIFFERS: sequences 0-127, 512 cameras, 255 in one sequence (N10).
CAM7a, CAM7b, CAM7c: MATCHES. The flyby code has only moved tables and one patch for leaving it (LP:5656).
K1 boxes / overlaps: MATCHES (no patch on the box code).
K1 vertices of a room: DIFFERS. Room for 8192 vertices, no patch (exe 0x4751F7, 0x475216). Limits.xml says 65536. Correction: 8192.
K1 texture infos: DIFFERS. Room faces take 14 bits = 16384 (exe 0x470BBD, 0x470C45). TRNG lifts it to 32767 only when the SCRIPT sets
  the option for extra tail infos (setting 0x20, LP:9462, 6684-6705). Correction: warn above 16384 and name the option. Objects: 32767.
K2 K3 zones, K5 PATH1: MATCHES (no patch, TR4 code).

Section 4 of sources-late.md:
- item 2, items: MATCHES, 1024 in TRNG (LP:1412-1435), 256 in TR4. The proposed correction (1024 for NG only) is right.
- item 25, rooms above 512: DIFFERS, now proven for the original too (N8).

## 4. Catalogs against the switch cases

The source is 1.3.1.0. The editor writes 1.3.0.6 when it finds no dll.
Flip effects: 385 in the editor. Only in the engine: 412-437, new in 1.3.1.0. Only in the editor: up to 46 (they run through the old table)
  and 310-329 (collision triggers that NGLE turns into collision when it writes the level). No fault.
Actions: 95. Only in the engine: 96-102, new in 1.3.1.0. Conditions: 97. Only in the engine: 98, new in 1.3.1.0.
Arguments: only N5, N7, N11, N12, N13, N15 and findings 7, 8 differ. Compared and equal: slot tables of meshes and inventory, percent, bits,
  negative numbers, micro clicks, collision, statics by script id, sinks, cameras, list of rooms.
Flip effects 412-437, actions 96-102 and condition 98 could be offered when the dll is 1.3.1.0 or newer. That is a feature, not a fault.

## 5. Limits that a level can overrun

What | TRNG | past it | editor
--- | --- | --- | ---
rooms | 512 (H:1106) | writes over settings, no test (ZP:2093) | 1023: too high (N8)
texture sets in the table | 40 | reads and writes past it, no test | no test (finding 4)
tiles of a UV set, all variants | 16 (H:1110) | writes past it | no warning
frames of a frame animation | 16 | later frames never shown | no warning
records in 0x8018 | 2048 (ST:2958) | copied without a test (ZP:14960) | no test; hard to reach
script ids | 0-5999 | - | 6000: right
moveables | 1024 | list of item numbers has 4096, fixed arrays 1024 | 1024: right
object slots | 520 | - | right
flyby | 0-127, 512 cameras | writes past it, no test | 0-255 (N10)
flip maps | 32 (LP:4432-4495) | - | 14: right
fog bulbs | 80 | left out, a line in the log | not said
bytes of one sample | 786,522 | writes past it, no test | 256 KB of the source file (N9)
samples / sound map | 256 / 2048 | - | right
vertices of a room | 8192 | writes past it, no test | 65536: too high
texture infos on room faces | 16384, 32767 by script | another texture | 32767: too high
used one-shot conditions, flip effects, actions | 512 each (H:1056, 1059, 1075) | the 513th writes over the counter (NG:41334-41344, 44243-44250) | not said
flip effects / actions at the same moment | 64 each (ST:4792, 4934) | writes past it, no test (NG:44404-44446) | not said
floor data with plugin triggers | 65,535 words | the count is a 16-bit number (ZP:14898-14912) | no test
memory of a level | 60,000,000 bytes (H:2117) | a null pointer and a line in the log (exe 0x48EC46), a crash is likely | not said

The three tables of 512 count only triggers that already ran once with one shot on, in one level. Long levels with many one-shot effects can reach it.
Plugin bytes (0x8048) stand at the right words for flip effects, actions and conditions (ZP:14743-14775, 26206-26230; NG:2220-2228).

## 6. Still not known
- What the NGLE exe puts into the setup word for a negative timer (that code is not in the source).
- Finding 5: the look of an additive or mirrored scrolling texture in the game.
- How the crashes of N8, N9, N10 and of 8192 vertices look. That memory is overwritten is proven; what breaks is not.
- Finding 9: rearranged vertical rooms, heights that are no power of two, AI objects.
- Texture pages: no patch found, no number looked up.
- FLEP itself is not part of this source.
