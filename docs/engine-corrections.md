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
| 2 | TR3 | A room with more than 1500 vertices overruns a buffer of the original game. The TR3 exe that the suite ships has room for 12000. The editor allows 65536. TR1 and TR2 are corrected | The owner decides between 1500 and 12000 | read, the shipped exe too |
| 2b | TRNG, TRNG CE | A room with more than 8192 vertices overruns a buffer. It is the one of TR4, which TRNG leaves as it is. TR4 is corrected, the editor still allows 65536 for TRNG | Limit 8192 | read in the exe |
| 3 | TR5 | A room with more than 1024 vertices overruns a buffer | Warn above 1024, later split the room | read, doubt about the size |
| 5 | TR2, TR3, TRX | A flip map trigger above 9 is outside a table | Offer 0 to 9 | read |
| 6 | TR4 | Flip groups 10 to 14 are outside a table | Offer 0 to 9 | read |
| 7 | TR4, TR5 | Flyby sequences above 7 (TR4) or 15 (TR5), or more than 128 or 256 cameras | Limits and a warning | read |

## 2. The level does something else than the editor shows

| | Engine | What happens | Correction | How sure |
| --- | --- | --- | --- | --- |
| 11f | TRNG, TRNG CE | Action 70 has no speed to choose, so nothing moves | Offer the extra 1 to 127 | read |
| 13 | TR1, TR2, TR3, TRX without its option | Flip groups are offered, and all rooms flip together | Offer one group | read |
| 14 | TR4, TR5 | Quicksand left from another engine is hidden in the editor and still written. It does nothing there | Do not write it | read |
| 15 | all | Camera modes and timers left from another engine are hidden and still written | Write what the engine has | read |
| 16 | TR3, TR3X | The engine draws room sprites, the editor leaves them out | Write them | read, the tint needs the game |
| 18 | TR5 | A finish trigger ignores its level number, a secret trigger does nothing | Say so or do not offer it | read |
| 19 | TR5 | Bump maps left from a TR4 level are written, the engine shows them, and the editor hides the tools | Offer them | read |
| 20 | TRNG, TRNG CE | Texture infos above 16384 show wrong textures on rooms, unless the script turns on the extra tail infos. The editor says 32767. TR4 and TR5 are corrected | Limit 16384, and name the setting of the script | read in the exe |
| 21 | TR4, TR5 | Footstep sounds Custom 1 and 2 play a random sound | Do not offer them without TRNG | read |
| 23 | TR3, TR3X | Enemy zones are joined across monkey swings, which no enemy uses before TR4 | From TR4 on. It changes existing levels | read |

## 3. The editor shows or offers something wrong

| | Engine | What happens | Correction | How sure |
| --- | --- | --- | --- | --- |
| 24 | TR5 | The horizon is not found in the 3D view: slot 459 instead of 454 | 454 | read |
| 27 | all | The last value is missing in 98 lists of the trigger window for TRNG | Repair the generator of the list | file |
| 32 | TR1, TR2, TR1X, TR2X, TEN | The face count of a room leaves out faces that are written twice | Count as the compiler | file |
| 33 | TR1 | Antitriggers are offered | From TR2 on, and TR1X | doubt, only the changelog of TRX |
| 36 | all but TEN | Room size 32 is allowed, "too big" or not offered, by place | One limit | read |
| 37 | TR4, TRNG, TRNG CE, TEN | Four places disagree about script IDs. A placed object gets one in TR4, TRNG and TRNG CE. The name and the context menu show it, and pasted rooms get new ones, only in TRNG and TRNG CE. `objects.assign-script-id` also gives one in TEN, and refuses TR4 | One rule, after reading what each engine does with the IDs | read in the suite only |

## 4. Only a name or a hint

- TR5: flyby flag 8 shakes the camera, flag 1 is slow motion unless the timer is negative; "no lens flare" makes a gas room; light effects of
  rooms do nothing; nothing reads beetle sectors.
- TR3, TR4 and TR5 play no reverb.
- TR2: the timer of a sound track trigger delays the track. TR3 to TR5: one shot on such a trigger does not mean once.
- TR4: extra blend modes need FLEP, else the faces are invisible. All fog bulbs after the 20th are dropped.
- TRNG: cold hurts only in water.
- TRNG: reverb, extra blend modes, 32-bit room light, glide out of a camera and the footstep sounds Custom 1 and 2 need FLEP. The move timer of a camera only
  knows 0 and not 0. Script export of condition 23 and 24 is wrong. Values above 255 are cut in flip effects 175, 176, 178, 179, 204, 360, 361 and 391.

## 5. Not known

- TR1 has no source here, so about half of its rules rest on TRX.
- TRNG: what NGLE writes for a negative timer, and how most of the overruns look in the game.
- TR2: trigger types, slopes and enemy zones.
