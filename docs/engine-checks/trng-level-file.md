# Does Tomb Editor compile the level file that TRNG expects?

Written before the source of TRNG itself was at hand. [trng-source.md](trng-source.md) decides the open points: finding 3 (statics table) is WRONG, the table is right as it is.

Editor: te-rules (claude/engine-rules, 5fc5ca9d4). TRNG-CE: tombnextgeneration/trngcommunityedition/TRNGCE.
Base game: trxyebeep/tomb4-legacy/TOMB4. Scripts and compiled levels: trng-compiler/ beside this file.

## How to read it

Evidence kinds:
- RUN  TRNG-CE source that runs in place of the binary (ProcessInject, replace)
- USE  source that uses the data (TRNG-CE or tomb4-legacy)
- STR  a struct or a comment only
- LIST TRNG's own constant list that the editor ships (NG_Constants.txt)
- BIN  the code is only in the binary (placeholder in the source): NOT SETTLED

TRNG-CE counts as evidence for the FILE FORMAT. For triggers and limits it proves TRNG-CE only.
No original TRNG or NGLE binary was on the machine. So "NGLE" is unknown for every difference below, and no level was run in a game.
"Shown" = seen in the bytes of a level compiled with the editor's own code. "Read" = from the source only.

Method: 12 TRNG test levels and one TR4 level for comparison were compiled (dump/), and ExtractNGHeader, ParseNgField, CorreggiRemapTail and the range part of
InitTextureAnimateTomb4 were ported to Python (parse.py) and run over the files. There was no level made by a real builder: all are built in code.

## Differences, by weight

### 1. Negative timer (or timer above 255) in the first trigger of a sector spoils the setup word   [shown]
- Input: TRNG level, object trigger, timer -5, one-shot off, only code bit 1 on.
- Written: 0xFFFB. The same trigger compiled for TR4 gives 0x02FB, which is right.
- Effect: the one-shot bit (0x100) and all five code bits (0x3E00) are set. The object starts without its other triggers, and after
  it started once no trigger can start it again. The timer itself (-5) is read correctly.
- Editor: FloorData.cs:552 passes 0xff, but GetTriggerRealTimer (FloorData.cs:740-747) ignores its argument and passes ushort.MaxValue.
  The trigger window offers -32768 to 65535 (TriggerParameterView.xaml:37-38).
- Engine: tomb4 game/control.cpp:564-565 (timer = low byte), 667-725 (IFL_CODEBITS, IFL_INVISIBLE). USE. TRNG's own reader: BIN.
- Fix: at FloorData.cs:552 keep the low byte only: (ushort)(GetTriggerRealTimer(setupTrigger, 0xffff) & 0xff), and drop the unused
  argument. Conditions (549) and the second words (662, 684) need all 16 bits and stay. Not applied or tested here.
- Second look: TR4 takes another path in the same function (TriggerParameters.Encode with 0xff) and masks, so the intent is clear.

### 2. An action that is first in its sector puts its extra value into the same bits   [shown]
- Input: action 1, extra 1, one-shot off, all code bits: 0x3F01 (one-shot set). With code bit 1 only: 0x0301.
- Effect: an object trigger in the same sector becomes one-shot, or gets code bits the builder did not choose (extra 2 and up).
  Whether TRNG also reads the action's own one-shot from this word is BIN.
- Same cause and same fix as 1. The action's own data is in its second word (0x2C01 0x0101 here) and does not change.
- Left over after the fix: the low byte still holds the action number, so an object in that sector gets it as a timer.

### 3. Statics table 0x8021 holds the editor's room slot, not the room number of the file   [shown]
- Input: rooms in slots 0, 2, 5 (that is: some room was deleted earlier). The file has rooms 0, 1, 2.
  Static script ids 21 and 22 are written as rooms 2 and 5; right would be 1 and 2.
- Effect: "distance from static" reads a static of another room, or memory behind the last room. Any other feature that finds
  a static by its script id is likely hit too (BIN).
- Editor: Ng.cs:322 (_sortedRooms.ReferenceIndexOf). Rooms.cs:37-41 numbers the rooms without the gaps.
- Engine: Tomb_NextGeneration.cpp:12741-12745 uses IndiceRoom straight as an index in the room array. USE.
- Fix: _roomRemapping[staticMesh.Room].
- Second look: the code that loads the chunk is BIN and could convert through 0x8037. The source has only two users of
  VetRemapRooms/VetRemapStatics (8265, 12741) and neither converts. So: very likely, not certain.

### 4. More than 40 animation sequences: the counts pass the tables   [shown]
- Input: 14 sets of 2 frames, each used plain, additive, mirrored and both: 52 sequences. The file says 52; the three tables hold 40.
- Effect: the engine loops up to the count and reads the next table and then other memory. In the port, sets 11-14 get speed 0 and
  match a "range 40" that is not there. With 12 UV sets (48 sequences) the sets above 40 scroll with setting 0.
  River adds more entries by writing behind the table (zPatchesTomb4.cpp:6109-6111).
- Editor: Ng.cs:71-83. There is a warning above 40, but the counts are not limited.
- Engine: structures.h:4938 (three arrays of 40), zPatchesTomb4.cpp:5632, 5691, 5721. RUN.
- Fix, small: limit both counts to 40. Better: one entry per SET (UV sets first). All variations of a set share the set number,
  and the engine takes the first match, so the other entries are never used (shown in frames_pframes and many).

### 5. A scrolling texture used ONLY additive or ONLY mirrored is not set up for scrolling   [shown with the port]
- Input: one UVRotate set, used on one face with additive blending (or only mirrored).
- Effect: the engine skips every range whose texture is additive (0x2000) or mirrored (0x4000), because it expects a plain range of
  the same set to carry it. No range is left, so the texture most likely stands still. It then also reads past the end of the
  range list when that range is the last one. Used both plain and additive it is right (uv_both). River additive is a special case.
- Editor: writes only sequences that faces use (TextureAnimations.Show, TexInfoManager.ListAnimations). Ng.cs:227-251.
- Engine: zPatchesTomb4.cpp:5604-5673 and 6183-6208. RUN. The code that moves the texture each frame is BIN.
- Fix: for each UV set without a plain sequence, also write one. Test it in the game first.

### 6. "Animation Range" in triggers is not the set number of the editor   [file shown, effect read]
- Input: sets [Frames, PFrames]. The file numbers sequences, not sets: range 0 = PFrames, 1-3 = Frames in its variations.
  Order depends on which face is compiled first; UV sets go first (TexInfoManager.ListAnimations).
- Effect: flip effects 56, 57, 60, 94 and condition 32 name a range that the builder cannot predict. How TRNG compares: BIN.
- Fix: the one entry per set of point 4; then the number is the set number, with UV sets first.

### 7. The last value of 98 repeated lists is missing in the trigger window   [shown by cat.py]
- Input: flip effect 411 opacity 255, 404 secret 255, 124-126 flip map 31, actions 50/51 mesh 31, condition 15 group 1023 ...
- Effect: the value is not offered. An imported trigger keeps it and compiles right, but opening it in the window replaces it with the
  first value of the list without a word (TriggerParameterView.xaml.cs, "match is null"; read, not run).
- Editor: NgXmlBuilder/Program.cs GetList: i < end. The editor's own reader for plugins has i <= end (TRGFile.cs:211). LIST.
- Fix: i <= end and rebuild NgCatalog.xml. First repair SLOT_MESH_MOVEABLES.txt: it now holds "Units = ..." lines, while the XML has the
  right slot names; a rebuild would break flip effect 341.

### 8. Conditions 23 and 24 (animation 32-63, 64-95): extra is too big for its five bits   [shown]
- Written: animation 40 gives 0x5017, animation 70 gives 0x8C18. The list says "#32#63#0" and "#64#95#0": the last number is the stored
  start value 0. With it: 0x1017 and 0x0C18.
- Effect: none if TRNG masks with 0x3E00 (the low five bits are the same); wrong if it does not. BIN.
- Editor: NgXmlBuilder ignores the fourth value; TRGFile.cs honors it. Fix together with 7.

### 9. Smaller points
- Long animations: TRNG-CE holds 16 frames per texture range (structures.h:61). The editor allows 256 and does not warn for TRNG.
  A 20-frame level compiles silently. Limit: STR, TRNG-CE; original unknown.
- Rooms above 512: the editor's table 0x8037 has 1024 entries, TRNG-CE's array 512 (structures.h:57, 5899). The loader is BIN.
  Editor limit is 1023 (Limits.xml). TRNG unknown.
- Room rearranging (option on, 255+ rooms, a vertical room above 254): 0x8037 and the script export use the new order, but the editor
  shows the old slot number. A room number typed by hand then names another room. Read.
- Aggressive floor data packing: equal trigger data of two sectors share one place. TRNG-CE keys its one-shot memory by that place
  (Tomb_NextGeneration.cpp:10940-11115), so a one-shot effect placed twice may run once. The key's writer is BIN.
- Scrolling textures with a height that is no power of two get a broken mask (48 px gives 23). Engine property. RUN.
- Flip effects without extra take a 16-bit timer: flip effect 45 with 0x8005 as the first trigger gives setup 0xBE05. Same fix as 1.
  In the second word a value of 0x8000 or more in the middle of a list also ends the list early. Only for numbers typed by hand.
- A trigger on an AI object: 0x8005 has -1, and the number in floor data comes from the order before sorting. Read; not run.

## 1. The chunks

Order in the file: 8009 8021 8002 8005 8017 [8047 8048] 800D 8037 8025 [8018] 8024, two zero words, "NGLE", size as DWORD.
Every word of all 12 TRNG files was used up by the port, and the total size is right. Framing: RUN (Tomb_NextGeneration.cpp:1121-1282).

| Tag | Content | Words | Verdict | Evidence |
|---|---|---|---|---|
| 8009 | WORD count; per room: BYTE rain/snow strength, 7 zero bytes | 3+4n | right, in file room order | STR StrExtraInfoRoom |
| 8021 | 6000 x {WORD room, short static}, -1 = none | 12002 | layout right, room number wrong (3) | USE |
| 8002 | BYTE 1, BYTE UV count, WORD count, 3 x 40 WORD, WORD 64 | 125 | right up to 40 (4) | RUN |
| 8005 | 6000 x short, -1 = none | 6002 | right: item, camera, sink (after cameras), flyby SEQUENCE | STR, USE |
| 8017 | WORD 0 | 3 | right for this editor | RUN (users) |
| 8047 | WORD count, records of 44 words (int id, 80 chars, DWORD) | 3 empty | layout equals the struct | STR; not run with a plugin |
| 8048 | WORD bytes, one plugin id byte per floor data word | 3 empty | plausible; zeros at the end are left out | BIN; not run with a plugin |
| 800D | DWORD flags = 3 | 4 | right | STR |
| 8037 | 1024 x short, slot to file room, -1 = none | 1026 | right; size against 512 is open | USE |
| 8025, 8024 | version, 5 words | 7 | right | STR |
| 8018 | WORD count, count x {set number, texture number} | 3+2n | right; engine table has 2048 entries | RUN |

Limits: script ids 0-5999 fit both sides. Floor data length is a WORD count of bytes in 8048, so 64 KB is the end there.

## 2. Chunks the editor never writes
Only 0x804E (REMAP_PLUGIN_IDS) is a level chunk that the editor does not know; the comment says it is there only if the "meta cabinet" was used
(MyConstants.h:101, STR). 0x8051 is a savegame chunk. As far as the source shows, a builder loses nothing.

## 3. Constant fields
- 7 bytes after the room strength: "future use" in the struct, no user found. Harmless (STR).
- 64 in 8002 and the empty 8017: used only for partial textures and for triangles cut from a tile. The editor writes neither. Harmless (RUN).
- 800D = 3: right for every level the editor writes. The sound map of 2048 sets its own flag at load.

## 4. Animated textures
Right: type bits (0x4000 PFrames, 0x8000 UV, 0xA000 river, 0xC000 half), fps in bits 8-12 (above 31 = 0 = fastest), speed as a signed byte,
UV sets first with their count, first and last number = set number. A 64 px tile gives height 32 and mask 31, as the engine expects.
The "fake" tails comment in Ng.cs: the table is not fake for the engine. It is how it finds the set of a texture, and set numbers in place of
NGLE's tile numbers work, because the engine only compares numbers. Wrong cases: 4, 5, 6 above.

## 5. Triggers in floor data
| Kind | Setup word | Then | Verdict |
|---|---|---|---|
| Flip effect above 46 or of a plugin, first | code bits, one-shot | 0x2400 + number, then timer + extra * 256 | right |
| Action | action + extra * 256 + code bits | 0x2C00 + script id/item, then action + extra * 256 | setup wrong (2) |
| Condition | condition + extra * 512, one-shot 0x100, no code bits | object or number | right, except 8 |
| Timer field | code bits | 0x3C00 + (value and 0x3ff) | right, -5 gives 0x3FB |
| Object, camera, ... | timer + code bits + one-shot | as TR4 | wrong for timers outside 0-255 (1) |
The end bit 0x8000 goes on the extra word. Extra has 7 bits, which matches (Timer >> 8) & 0x7F in EsecuzioneFlipeffect (7013, RUN).
The floor data reader of TRNG itself is BIN. The reading order was checked against tomb4 TestTriggers and the editor's sorting only.
A second condition in one sector is written like an object; not settled what TRNG does with it.

### Catalogs (cat.py)
| | Editor | TRNG list (LIST) | TRNG-CE source |
|---|---|---|---|
| Flip effects | 385, highest 411 | the same 385 | bodies BIN; numbers seen in use: 54 83 87 91 93 360 369; table size 1024 |
| Actions | 95 | the same 95 | bodies BIN; seen: 15 26 41 42 82; table size 256 |
| Conditions | 97 | the same 97 | bodies BIN; seen: 6-8 15 60-80; table size 256 |
| Values | last value of repeat lists missing (7); 23, 24 (8) | reference | not comparable |
No number is missing in either direction. The table sizes are TRNG-CE only and say nothing about TRNG. The list came with the editor, so this compares the
catalog with TRNG's list, not with the engine's code: a full comparison with the engine's cases is not possible (PerformTRNG* are placeholders).

## 6. Rooms, sounds, ids
Right: rain and snow strength 0-3 by file room; flags water 0x01, quicksand 0x04, horizon 0x08, damage 0x10, outside 0x20, no lens flare 0x80, snow 0x400,
rain 0x800, cold 0x1000 (tomb4/types.h:1827-1837); static OCB at offset 0x10 (structures.h:3432); sound map 2048; the four copied boat sounds
(zPatchesTomb4.cpp:3767-3790). Versions: TRNG 1.3.0.6 unless a dll is found.

## 7. TRNG and TRNG-CE in the editor
The compiler treats both alike. The files differ in two words only: version 1.3.0.7 in place of 1.3.0.6 (NgHeaderVersion.cs:37). The CE changelog names
nothing that changes the level file, so this is right as far as the source shows. Nothing here suggests to offer more for TRNG because TRNG-CE has it.

## Not settled
- TRNG's floor data reader, its chunk loader (3, 9), its per-frame scroll (5), its range compare (6), its mask for conditions (8).
- What NGLE wrote in each of these cases. One small NGLE level with a deleted room, a static with a script id, an additive UV texture and a timer of -5 would settle 1, 3 and 5.
- A level with a plugin was not compiled; 8047 and 8048 were seen empty only.
