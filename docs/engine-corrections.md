# Where the suite and the engines disagree

Found by comparing the rules of the editor with the sources of the engines: TRX, tomb3-legacy, tomb4-legacy, tomb5, TR2Main, TRNG
Community Edition and TombEngine. Nothing on this page is corrected yet, and nothing was tried in a game. Every correction changes what
the suite does, so each one is a commit of its own. The reports with file and line are in [engine-checks](engine-checks/).

The corrections get a pull request of their own, after the one that only moves the rules. An entry goes in when all of this is done:

1. It was read again in the source of the engine by someone who did not write the entry, and that person tried to prove it wrong.
2. Where more than one source exists, they agree, or the entry says which one counts and why.
3. A small level shows the fault before the correction and not after it, in the real game. If that is not possible, the entry says so and the
   owner decides.
4. The change of the golden table holds the lines of this entry and no others.
5. It is known what happens to levels that exist: which of them compile differently, and whether a builder could count on the old behavior.

An entry that fails one of these stays on this page.

How sure: **read** = both sides were read in the source; **file** = seen in a compiled level; **doubt** = the source at hand may differ from the
original game.

## 1. The game can crash or read wrong memory

| | Engine | What happens | Correction | How sure |
| --- | --- | --- | --- | --- |
| 1 | TR3X | More than 255 rooms: a sector with a portal to one of the last rooms gets a wrong box number, and an enemy there can crash the game | Write the plain box number for TR3X | read |
| 2 | TR1, TR2, TR3 | A room with more than 1500 vertices overruns a buffer. The editor allows 65536 | Limit 1500 | read (TR1: changelog of TRX) |
| 3 | TR5 | A room with more than 1024 vertices overruns a buffer | Warn above 1024, later split the room | read, doubt about the size |
| 4 | TR4 | More than 256 moveables overrun a table. The editor names 1024 | Limit 256 for TR4 without TRNG | read |
| 5 | TR2, TR3, TRX | A flip map trigger above 9 is outside a table | Offer 0 to 9 | read |
| 6 | TR4 | Flip groups 10 to 14 are outside a table | Offer 0 to 9 | read |
| 7 | TR4, TR5 | Flyby sequences above 7 (TR4) or 15 (TR5), or more than 128 or 256 cameras | Limits and a warning | read |
| 8 | TRNG | More than 2048 texture infos of animated textures overrun a table when the level loads. A group texturing tool gets there fast: each part of a frame is a sequence of its own, so 128 parts of 16 frames are enough. Nothing warns | Warn above 2048, and leave further parts still | read |
| 8b | TRNG, TRNG CE | More than 40 animated sequences pass a table, so a set without an entry among the first 40 plays at a wrong speed. "Second p-range" (flip effect 59) finds nothing when the first set only has parts or variants | One entry in the header for each set, as NGLE writes it | read |
| 9 | TRNG, TRNG CE | Rooms above 512 overwrite data of the engine when the level loads. The editor allows 1023 | Limit 512, for the room slots too | read |
| 9b | TR4, TRNG | A long sound overruns a buffer. The warning measures the source file and not the converted sound: 20 seconds at 11 kHz and 8 bit pass without one | Measure the converted sound: 256 KB for TR4, 768 KB for TRNG | read |

## 2. The level does something else than the editor shows

| | Engine | What happens | Correction | How sure |
| --- | --- | --- | --- | --- |
| 10 | TRNG, TRNG CE | A negative timer in the first trigger of a sector sets one shot and all code bits. The timer byte also has a sign, so 200 means -56 | Keep the low byte, warn outside -128 to 127 | file |
| 11 | TRNG, TRNG CE | An action with an odd extra that is first in its sector runs once for ever, and objects in that sector become one shot | The same line | file |
| 11b | TRNG, TRNG CE | About 45 conditions without an extra value, such as "Present inventory item", never start an object in the same sector: the code bits are missing. Flip effects and actions there work | Write the code bits when the condition has no extra | read twice, needs the game |
| 11c | TRNG, TRNG CE | Condition 34 (Lara touches a static) writes its static like a moveable | The type of a parameter, as NGLE. Together with 11b | read |
| 11d | TRNG, TRNG CE | Action 45 starts a wrong flyby: it holds the number of the camera, the engine expects the sequence | Write the sequence | read |
| 11e | TRNG, TRNG CE | Flip effects 77 and 80 with a slot above 127 end the trigger list of the sector | Offer 0 to 127 | read |
| 11f | TRNG, TRNG CE | Action 70 has no speed to choose, so nothing moves | Offer the extra 1 to 127 | read |
| 12 | TRNG, TRNG CE | A scrolling texture that is only used additive or mirrored probably stands still | Also write the plain sequence | file, needs the game |
| 13 | TR1, TR2, TR3, TRX without its option | Flip groups are offered, and all rooms flip together | Offer one group | read |
| 14 | TR4, TR5 | Quicksand left from another engine is hidden in the editor and still written. It does nothing there | Do not write it | read |
| 15 | all | Camera modes and timers left from another engine are hidden and still written | Write what the engine has | read |
| 16 | TR3, TR3X | The engine draws room sprites, the editor leaves them out | Write them | read, the tint needs the game |
| 17 | TEN | Room effect Reflection switches the caustics off | Do not write that bit | read |
| 18 | TR5 | A finish trigger ignores its level number, a secret trigger does nothing | Say so or do not offer it | read |
| 19 | TR5 | Bump maps left from a TR4 level are written, the engine shows them, and the editor hides the tools | Offer them | read |
| 20 | TR4, TR5 | Texture infos above 16384 show wrong textures on rooms | Limit 16384 | read |
| 21 | TR4, TR5 | Footstep sounds Custom 1 and 2 play a random sound | Do not offer them without TRNG | read |
| 22 | TEN | "Can shatter" follows the slot, the engine follows the flag of the wad | Ask the flag | read |
| 23 | TR3, TR3X | Enemy zones are joined across monkey swings, which no enemy uses before TR4 | From TR4 on. It changes existing levels | read |

## 3. The editor shows or offers something wrong

| | Engine | What happens | Correction | How sure |
| --- | --- | --- | --- | --- |
| 24 | TR5 | The horizon is not found in the 3D view: slot 459 instead of 454 | 454 | read |
| 25 | TR1 to TR5 wads | WadTool shows the Lua properties of three TRX games mixed | Ask for the game, or show none | read |
| 26 | all | "Detect sounds" in the level settings reads the open level and not the settings that are edited | Read the edited settings | read |
| 27 | all | The last value is missing in 98 lists of the trigger window for TRNG | Repair the generator of the list | file |
| 28 | TR1X, TR2X | Lara crawls by default, the check of where she can go says no | Crawling on | read |
| 29 | TR2X | The light effects of a room carry the names of TR4 | The names of TR2 | read |
| 30 | TRX | Warnings at the limits of the old games, and "can't be added" for rooms past 255 although they are | Limits of TRX | read |
| 31 | TEN | Three rules say where Lara slides. The rule of 36 degrees is right | One rule | read |
| 32 | TR1, TR2, TR1X, TR2X, TEN | The face count of a room leaves out faces that are written twice | Count as the compiler | file |
| 33 | TR1 | Antitriggers are offered | From TR2 on, and TR1X | doubt, only the changelog of TRX |
| 34 | TRNG, TRNG CE | "Animation range" means a number inside the finished level | One entry for each set solves it with 8 | read |
| 35 | TEN | A font texture is offered and never used. More than 8192 samples are refused | Do not offer it; limit 8192 | read |
| 36 | all but TEN | Room size 32 is allowed, "too big" or not offered, by place | One limit | read |
| 37 | TR4, TRNG, TRNG CE, TEN | Four places disagree about script IDs. A placed object gets one in TR4, TRNG and TRNG CE. The name and the context menu show it, and pasted rooms get new ones, only in TRNG and TRNG CE. `objects.assign-script-id` also gives one in TEN, and refuses TR4 | One rule, after reading what each engine does with the IDs | read in the suite only |

## 4. Only a name or a hint

- TR5: flyby flag 8 shakes the camera, flag 1 is slow motion unless the timer is negative; "no lens flare" makes a gas room; light effects of
  rooms do nothing; nothing reads beetle sectors.
- TEN: the flyby flag "Vignette" only hides Lara. TRX: flyby flag 15 stops the sequence from playing.
- TR3, TR4 and TR5 play no reverb. TRX plays "Pipe" as "Large".
- TR2: the timer of a sound track trigger delays the track. TR3 to TR5: one shot on such a trigger does not mean once.
- TR4: extra blend modes need FLEP, else the faces are invisible. All fog bulbs after the 20th are dropped.
- TRNG: cold hurts only in water.
- TRNG: reverb, extra blend modes, 32-bit room light, glide out of a camera and the footstep sounds Custom 1 and 2 need FLEP. The move timer of a camera only
  knows 0 and not 0. Script export of condition 23 and 24 is wrong. Values above 255 are cut in flip effects 175, 176, 178, 179, 204, 360, 361 and 391.

## 5. Not known

- TR1 has no source here, so about half of its rules rest on TRX.
- TRNG: what NGLE writes for a negative timer, and how most of the overruns look in the game.
- TR2: trigger types, slopes and enemy zones.
