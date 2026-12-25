# Windows report, run 12

Twelfth run on the same Windows laptop, on 2026-12-25: "Run 12" of `docs/windows-checks.md` on `claude/new-features`
(job 1), "Corrected catalogs" on `claude/catalogs` (job 2), and two questions about a level that an agent built on
2026-12-24 (job 3). Run 11 is in `docs/windows-report-11.md`. Nothing was fixed.

"New" is `claude/new-features`, "catalogs" is `claude/catalogs`, "old" is `Nickelony/NEW-WPF`. "Seen in the game"
means that the level was played with real key presses and that the pictures of the game were looked at. The pictures,
measured files and sounds are in `docs/windows-report-12/`.

## What still needs the owner

1. **Look at the context menu with two monitors of different scale.** The cause is narrowed down (item 14.3), but the
   second monitor was off after part D, so only one of the cases could be measured.
2. **Listen to the notes boxes with Narrator once.** It was the middle of the night, so speech was not switched on.
   What a screen reader is given was read instead, and it lacks the name of the box (item 4.5).
3. **A `.prj` file for a real import.** There is none on the laptop; only the dialog could be opened (item 3).
4. Part D is decided (section 14). Only the advice in 14.7 has no answer yet.
5. Job 3 needs nothing: the raised corners are gone from the last version of the level (section "Job 3").
6. **One name of TR5 is left to decide**: 344, "Grappling hook" is suggested (item 2.5). An agent has to check
   TombEngine first. The owner keeps the names of 135 and 413. TR3 322 can stay as it is; BLINKING_LIGHT was not tried
   in a game (item 2.3).
7. The three sounds in doubt are decided: the owner listened to them (item 2.6).
8. TR5 can only be looked at in TombEngine, because no engine for it is on the laptop. TR4 486 and TR5 276 and 324
   are in no original level here.

## Summary of job 1

| Point | Result | How it was checked |
| --- | --- | --- |
| 1, all tests | 17 of 14,130 failed; 4 of them fail every time, 2 of these are new | tests |
| 2, the four goldens | measured, files are in the report folder | tests |
| 3, commands in parts | works, the same as in the old build in every step | mouse and keyboard, both builds |
| 4, notes for agents | works; **three faults** with the keyboard, the screen reader and Escape | mouse, keyboard, files |
| 5, only square floors and ceilings | works | agent commands and by hand |
| 6.1 to 6.5, crossing halves and ghost blocks by hand | works | mouse and keyboard, pictures compared |
| 6.6, copy, turn and mirror | copy works; **turn and mirror fail: the diagonal does not go with the room** | mouse, values read |
| 6.7, opened in version 2.0 | works, read-only, four corners | 2.0.2 built from its tag |
| 7, TR4 to TRNG | works; one undo; the TR4 file is the same, byte by byte | mouse, files compared |
| 8, glide timer and trigger timers | works | mouse and agent commands |
| 9, ghost blocks in the game | **as drawn in all six engines** | 109 to 1536 heights measured per engine, played |
| 9, crossing steps in the game | TombEngine right; the others flat on the tilted half, as announced | measured, played |
| 10, TR3 and TR3X, static mesh and sprites | works | seen in the game |
| 11, TR3, large mesh | works, and the build warns | seen in the game (tomb3 2.0.2.0) |
| 12, TRNG, 8500 vertices | the build warns, and the game crashes while it loads: the limit is real | played, 2 of 2 |
| 13, TRNG, moveable in a TRNG trigger | works | seen in the game |
| 14, part D | done with the owner, see section 14 | with the owner |

Found, new:

- **Turning or mirroring a room does not turn the diagonals of its ghost blocks** (item 6.6).
- **Escape in TombIDE's question about the notes throws the typed text away**, without a way back (item 4.3).
- **Shift+Tab does not leave the notes box**, in both programs (item 4.4).
- The notes box has no name for a screen reader (item 4.5).
- `darkui-tokens.json` and `darkui-token-table.md` lack the notes box, so two tests fail every time (item 1.3).
- The test program does not end after `EngineTriggerWindowTests` (item 1.4).
- `geometry.raise` on a wall sector inside a portal opening raises the floor of the **other** room, and its answer
  does not say so (section "Job 3").
- `objects.edit` refuses a color for a room sprite of a TR3 level, and with it the whole call (item 10.3).
- The level check says "The door DOOR_TYPE1 stays shut: no trigger names it", although a TRNG trigger names it (item
  13).
- Status bar and level check say for TombEngine that it "has no collision for halves that cross". It has: all heights
  are right (item 9.3).

Found, the same in the old build:

- **A dialog that the command search opens is closed at once by the same Enter, as OK**, when the 3D view had the
  focus before (item 3.3).
- **Context menus open away from the pointer** when the scale of the monitor differs from the one of the system (item
  14.3).
- Tab after the last field of a page of the level settings goes to the page "Game" instead of the buttons (item 4.4).
- A room that is turned loses its name (item 6.6; read in the code of the old build, not tried there).

## Summary of job 2

**No correction points to a wrong object, but two sounds of TR2 should get another number** (item 2.6). Of 150 changed
entries, 46 were confirmed in the game, 18 by the engine's own list and 40 sounds by their recording. One name is in
doubt, and 13 entries could not be tested. The full count is at the top of "Job 2".

To change in the catalogs, after the decisions of the owner:

- TR2 sound 352 EXPLOSION2: 454 instead of 106.
- TR2 sound 317 CRUNCH1: 513 instead of 642.
- TR5 344: the name "Grappling hook" instead of "Crossbow bolt" (suggested). The slot stays.
- Nothing for TR2 210, TR5 135 and TR5 413.

**For the agent, asked by the owner:** before TR5 344 is renamed, check the source code of TombEngine too, whether the
new name can affect existing levels. What is known so far, and what to look at, is in item 2.5.

To change in the sound pack of TombEngine: the recordings of 679 and 682 are swapped.

Found:

- **An old event stays broken when the level is only built again**; it must be opened in the event window (item 2.10).
- **The box "Enable" of the event window does not work, in both builds** (item 2.11).
- With the old catalogs, the embers of TR2 crash TombEngine (item 2.7). The new ones cure this.
- Two objects of TR3 now share one slot, so WadTool warns about it (item 2.3).

## Machine, commits and games

- The laptop of runs 9 to 11. Until part D there were two monitors: the primary one at 100 percent, the second at 125
  percent, and the system at 125 percent. Afterwards only the screen of the laptop, 1920x1080 at 125 percent.
- `claude/new-features` at `5789482fc`: 0 errors, 468 warnings. `claude/catalogs` at `2bc9d01de`: 0 errors, 420
  warnings. `Nickelony/NEW-WPF` at `74bd1809d`: 0 errors, 420 warnings. All are Release, x64, each in a clean folder.
  All twelve programs start and close with code 0.
- Tomb Editor 2.0.2 was not on the laptop. It was built from the tag `v2.0.2` (`d32a93e33`); only the name of the
  .NET version in the project files was changed, not the code. Nothing was downloaded.
- Games: TRNG 1.3.0.7; the tomb4.exe of the old level editor for TR4; TRX 1.12 for TR1X, TR2X and TR3X; tomb3 2.0.2.0
  for TR3, which is a changed engine; TombEngine 2.0.2. **Not tested in a game: the original TR1 and TR2, and any
  engine for TR5.** The Tomb2.exe is there, but not a script that starts a new level.
- The levels are new, each in a folder of its own. The games ran in copies.

## Job 1. Run 12

### 1. All tests

1.1. One run of all test projects with `TOMBEDITOR_VK_VALIDATION=1`, four at a time, 18.1 minutes: 14,130 tests,
14,099 passed, 17 failed, 14 skipped.

| Tests to look at | Result |
| --- | --- |
| `AgentNotes*`, with the notes of a level | 42 passed |
| `TrianglesByAgentsTests` | 6 passed |
| `ScriptIdTests` | 10 passed |
| `RoomSpriteTests` | 11 passed |
| `ClassicLimitTests` | 31 passed |
| `LevelRendererTests`, `LevelViewportTests`, with validation | 68 and 45 passed |
| `DetachedHalvesRenderingTests`, `DiagonalGhostBlockRenderingTests` | 1 and 7 passed |
| `GhostBlockDiagonalCommandsTests`, `GhostBlockContextMenuTests`, `SectorOptionsViewTests` | 9, 1 and 1 passed |
| `ObjectsCommandTests`, `DiagonalShapesLevelTests` | 28 and 5 passed |

1.2. 13 of the 17 passed when they ran alone, twice: 10 in TombEditor.Tests, 2 in TombLib.Workbench.Tests and
`AListThatFollowsTheCurrentItem` in DarkUI.WPF.Tests. They need the mouse or the focus for themselves. Two fail every
time and are known since run 7: `HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, False) and (16, True).

1.3. **New, fail every time, not only on Windows:** two of `TokenConsumersTests`. `darkui-tokens.json` and
`darkui-token-table.md` do not list the new readers `TombLib.Workbench.Wpf/Controls/AgentNotesBox.xaml`, its `.cs`
file and `TombIDE/TombIDE/Views/GameNotesSectionView.xaml`; 11 entries differ. Both files were last written in
`9ac8698fc`.

1.4. **New: the test program does not end** after
`EngineTriggerWindowTests.TheTriggerWindowOfTheEngines_StaysAsItIs`. The tests pass, but testhost stays with 11 empty
tooltip windows and does not answer. It happened in 2 of 2 runs of the group and also with the class alone (stopped
after 200 s); the other six classes of the group end by themselves. In runs 10 and 11 the group ended.

### 2. The goldens

Without a file the tests of `CrossingHalves` and `DiagonalGhostBlocks` were skipped ("not written yet"), not failed.
The four files were written with `TE_UPDATE_GOLDENS=1`; the other 32 goldens came out unchanged. In a second run all 36
pass. The files, with LF line endings, are in `docs/windows-report-12/goldens/`.

### 3. The commands in parts

3.1. The same steps were done in both builds with a real mouse, and every line of the two lists is the same:

- Double click on a door and a switch opens "Object", on a static mesh "Select color".
- Ctrl+click makes a group of three and takes one out again; Ctrl+drag selects a door, a switch and a block.
- An object dropped from the Items picture is placed. Files dropped on the 3D view: `.wad2`, `.png` and `.obj` are
  taken, `.csv` is refused, `.prj2` asks because of unsaved changes.
- A group with a switch and T opens the trigger window with the type "Switch" and the switch as its parameter
  (`3-trigger-and-delete.jpg`). Delete asks before one object and before several.
- Open, Save as (asks before it replaces a file), a conversion to TombEngine, and build and play work. The converted
  `.prj2` and `.xml` are the same, byte by byte; the `.wad2` differs only in a time stamp at its end.

3.2. Not tested: a real `.prj` import, because no such file is on the laptop. The dialog opens.

3.3. **Found, also in the old build:** click into the 3D view, press Ctrl+Shift+P, type "level settings", press Enter.
The window opens and closes at once, because the same Enter also presses its OK. The settings are applied and the level
is marked as changed. The same with "editor options". It happens every time (new 12 of 12, old 3 of 3) when the 3D view
had the focus; it does not happen when a panel had it, with the mouse in the list, or from the menu. See
`CommandPaletteLauncher.cs`.

### 4. Notes for agents

4.1. Tomb Editor, Level settings, page "AI agents". The text is written with OK or Apply, not before. `AGENTS.md` lies
beside the level, UTF-8 without a mark, umlauts are right.

4.2. TombIDE, Game page. The text is written one second after the last key, and the status bar says "Saved AGENTS.md".
The file lies beside the project file.

4.3. Changed by another program while the window is open:

- Without own changes the box shows the new text by itself within two seconds, in both programs.
- With own changes a bar offers "Keep my text" and "Load the file" (`4-notes-tomb-editor.jpg`, `4-notes-tombide.jpg`).
  Nothing is written until the choice. OK in Tomb Editor asks "Replace the file with your text?"; Escape there keeps
  the window and both texts.
- **Fault:** who leaves the Game page of TombIDE without a choice is asked "Replace the File" or "Drop My Text"
  (`4-notes-question.jpg`). **Escape and the X mean "Drop My Text"**: the typed text is gone, and Ctrl+Z does not bring
  it back. See `AskAsync` in `AgentNotesSectionViewModel.cs`. Escape should go back to the page.

4.4. With the keyboard alone:

- Tab goes through both pages in a sensible order: details, "Keep my text", "Load the file", box.
- **Fault: Shift+Tab does not leave the box**, in both programs. `OnSurfaceKeyDown` in `AgentNotesBox.xaml.cs` moves
  the focus from the text area to the previous stop, which is the text editor around it, and that gives the focus back.
  So a user who is writing cannot go back to the two buttons of the bar.
- In the level settings, Tab from the box goes to the page "Game" and into its fields, instead of to Apply, OK and
  Cancel (`4-tab-leaves-page.jpg`). The other pages do this too, and so does the old build.

4.5. For a screen reader: Narrator itself was not switched on (see the top). What it is given was read through UI
Automation. **The box is only a "document" without a name and without a help text**: both are set on the text editor,
but the focus is on the text area inside it. The text itself can be read. The buttons "Show the details" of the Game
page have no name either.

4.6. Renaming the project folder: Windows refuses it from outside while TombIDE has the project open, and the notes go
on working. With "Rename Project" on the Game page, text that was typed a moment before is written first, the file goes
along, and later changes from both sides arrive in the new folder.

### 5. Only square floors and ceilings

The box is in the level settings, page "Gameplay", under "What AI agents may build" (`5-only-squares.jpg`). With it, an
agent is refused one raised corner, a diagonal wall and a ghost block with one raised corner. The answer names the box
and says what to do. Whole sectors, slopes over an edge and a ghost block with four equal corners are made. With
`allowTriangles` all are made, and the answer lists them as `newTriangles`. By hand everything can still be made
(`5-by-hand.jpg`).

### 6. Crossing halves and diagonal ghost blocks

6.1. All crossing steps are closed on both sides from four directions (`6-1-crossing-steps.jpg`). No flicker: 24
pictures of the same view, and the view after turning there and back, do not differ in a single pixel. The green wall
can be painted alone, and undo gives the same picture as before (`6-1-green-wall.jpg`).

6.2. The status bar names the collision for all 16 sectors, and the level check lists the same ones.

6.3. A half that is raised past the other stops there, on the floor and on the ceiling. One press is one undo, and a
press that is stopped leaves none.

6.4. The tooltips name the ghost block. The floor step appears, then turns twice; the wall button makes half of the
sector a wall. Four undos go back, and the drawn sector stays as it was.

6.5. The arrow, the keys, "Turn diagonal" and "Remove diagonal" work, each as one undo. Small: when a handle of the
other half is selected, Q still raises the main half. Y and H are its keys, but nothing on the screen says so.

6.6. A copy on another sector has the same shape. **Turning and mirroring the room fails.** The ghost blocks move to the
right sectors and their four corner values turn, but the direction of the diagonal, the side of the wall half and the
tilt of the other half stay (`6-6-room-turned.jpg`, left before, right after). For example, a ghost block with its main
half at XnZp keeps XnZp after a turn, although its raised corner is now XnZn. It is the same for both directions of
turning and both ways of mirroring. Undo is exact. The cause seems to be this: `Level.TransformRooms` moves the old
ghost block with `ObjectInstance.Transform`, which turns only the four corner values.
`GhostBlockInstance.TransformOffsets`, which also turns the diagonal, runs on the cloned sector, whose ghost block is
thrown away. The tests cover only `Sector.Transform`. Also, the turned room is called "Unnamed" afterwards.

6.7. In version 2.0.2 the level opens with "This project was created in newer version of Tomb Editor. Some data was
lost. Project is in read-only mode." The ghost blocks show their four corners (`6-7-version-2-0.jpg`,
`6-7-shapes.jpg`).

### 7. TR4 to TRNG

The names become `LARA <0>`, `DOOR_TYPE1 <1>`, `Camera <2>` and `ROCK0 <3>` (`7-numbers.jpg`). One undo brings TR4 back
without numbers, redo gives the same numbers. It is the same with TombEngine. The compiled TR4 file has 7,812,570 bytes
in both builds, and none differs.

### 8. Timers

"Glide timer" can be set in TR2, TR3, TR4 and TR5 (`8-glide.jpg`), and the agent commands set it in all ten versions. A
trigger timer of 128 or 200 warns in TR3, TR4, TR5, TR1X, TR2X, TR3X, TRNG and TombEngine, for example "... is 200, but
TR3 reads it as -56: it has room for a number from -128 to 127". 100, 127 and -5 do not warn. TR1 and TR2 do not warn.

### 9. Ghost blocks and crossing steps in the game

9.1. Heights. Lara was set down on many points of each shape, and the height where she came to rest was compared with
the drawn one (the walls and heights of TombEngine with a script, 64 points per shape).

| Engine | Ghost blocks | Crossing steps |
| --- | --- | --- |
| TombEngine | 24 shapes, all as drawn | 16 shapes, all as drawn |
| TRNG | 112 of 112 points | 48 of 72 |
| TR4 (tomb4 of the old level editor) | 109 of 109 | 48 of 72 |
| TR2X | 109 of 109 | 48 of 72 |
| TR3X | 109 of 109 | 48 of 72 |
| TR3 (tomb3 2.0.2.0) | 109 of 109 | 48 of 72 |

Steps over a plain floor, a slope and a fold, both wall halves and the pit are in these numbers. Over the pit Lara
stands on the main half and falls through the other (`9-pit-trng.jpg`).

9.2. **The ghost blocks are right.** Beside each shape stood the same one as a drawn step or wall. With real keys, in
six engines and twelve tries each (against the wall half from both sides and at the diagonal, a running jump, along the
step, climbing up from the straight side and from the diagonal), Lara ended at the same place at both
(`9-walk-trng.jpg`, `9-climb-trng.jpg`). Climbing up at the diagonal itself works only in TombEngine, for drawn steps
and for ghost blocks. A dog was watched at 193 places in TombEngine, 187 in TRNG and 186 in TR3X: it never entered a
wall half and took the open side (`9-enemy-tombengine.jpg`, `9-enemy-trng.jpg`, `9-enemy-tr3x.jpg`).

9.3. **Crossing steps.** TombEngine holds all heights, so its warning says too much (`9-heights.jpg`). In the five other
engines the main half is always right, and the other half is flat at its middle height. At the ends of the diagonal
Lara stands up to one click too high or too low there: with ends at 256 and 768 she stands at 512 everywhere. Walking
over both ends and the middle, both ways, she was never stopped and never fell through (TombEngine and TRNG).

9.4. Not measured: the original TR2, see "Machine". The level check warns there about the steps on one slope.

### 10. TR3 and TR3X, static mesh and room sprites

10.1. TR3: the static mesh and both sprites stand on the floor, the second one is red (`10-tr3.jpg`).

10.2. TR3X: both sprites are there, without the red tint, as expected (`10-tr3x.jpg`).

10.3. **Found:** `objects.edit` refuses a color for a room sprite ("The object is a room sprite, which has no color"),
and does not do the rest of the call either. By hand the color can be set, and the compiler writes it for TR3.

### 11. TR3, a large mesh

A room with 1744 vertices plays in tomb3 2.0.2.0 (`11-tr3.jpg`). The build warns that TR3 has room for 1500 and that the
program that comes with Tomb Editor has room for 12000.

### 12. TRNG, a large mesh

A room with 8644 vertices: the build warns ("... has 8644 vertices, but TRNG has room for 8192"), and the game crashes
with an access violation while it loads the level, 2 of 2 times. A room with 8144 vertices loads and is drawn right
(`12-trng.jpg`). So the limit is real.

### 13. TRNG, a moveable in a TRNG trigger

The door of the level of point 7 opens through an ActionNg trigger, action 43 (`13-trng.jpg`). The level check still
says that no trigger names the door.

### 14. Part D, with the owner

| Subject | What the owner said | What was found |
| --- | --- | --- |
| 14.1 Handles of a diagonal ghost block | Easy to hit. "How do you turn a diagonal ghost block back to a normal ghost block?" | It is "Remove diagonal" in the context menu; the owner did not find it. |
| 14.2 Which half moves | Alright, but clicking the floor, ceiling and wall buttons of the sector options would be more intuitive | Decided: with a ghost block selected these buttons should also take its diagonal away. Today only the context menu does. |
| 14.3 Context menu | "Extremely offset, not under the cursor at all" | Measured: it opened at 1.25 times the position of the pointer (593,662 became 741,827; `14-context-menu.jpg`). The old build does the same. Decided: it has to open at the pointer. |
| 14.4 Font of the notes boxes | Too small | Both boxes use the font of the window, 12. Decided: a larger font. |
| 14.5 Examples in the notes boxes | Should differ: one per level, one per game | One text for both, `AgentNotes` in `TombLib.json`. Decided: two different texts. |
| 14.6 Place in TombIDE | At the bottom of the Game page, and taller | Now the second section, 120 to 420 high. Decided: at the bottom, and taller. |
| 14.7 Popup, or AvalonEdit with the font settings of TombIDE? | Asked for an opinion | Both boxes are AvalonEdit already. Advice: no popup; keep it on the page, at the bottom and taller, with the font of the script editor (Consolas 16 by default), and in Tomb Editor a larger font. |

To 14.3: during part D the window was on a monitor of 100 percent, while the system stood at 125 percent. Later, with
only one screen of 125 percent, the menu opened exactly at the pointer. So the position is wrong by the scale of the
system divided by the scale of the monitor. `Open()` in `WpfContextMenuHelper.cs` uses `AbsolutePoint` and the
`TransformFromDevice` of the main window. Other context menus and a monitor on the left could not be tested any more.

## Job 2. Corrected catalogs

Old is `Nickelony/NEW-WPF` at `74bd1809d`, new is `claude/catalogs` at `2bc9d01de`. TEN is TombEngine 2.0.2.

**No correction points to a wrong object, but two sounds should get another number.** All 150 changed entries have a
result:

| Result | Entries |
| --- | --- |
| **The correction points to a wrong object** | **0** |
| Another number is better, decided by the owner after listening | 2 (TR2 317 and 352, see 2.6) |
| The number is right, but the sound pack has two recordings swapped | 1 (TR2 210, see 2.6) |
| Name confirmed by the owner | 2 (TR5 135 and 413, see 2.5) |
| In doubt | 1 (the name of TR5 344, see 2.5) |
| Confirmed in the game | 46 |
| Confirmed by the engine's own list (and by the conversion) | 18 |
| Confirmed by the conversion only | 4 |
| Confirmed by looking at the original object | 1 |
| Confirmed by the build only ("Remove unused objects") | 10 |
| Sounds: confirmed by the recording | 40 |
| Sounds: the recording fits the old and the new number | 5 |
| Sounds: only the name fits, the recordings differ | 7 |
| Not tested, with the reason in the table | 13 |

Several old entries were worse than "wrong": with the old build a level with the embers of TR2 (251) **crashes
TombEngine** as soon as they are triggered (2 of 2), and flames, darts, smoke, most pickups and the UPV did not arrive
at all.

### 2.1. The names, asked of the engine

A script in a TombEngine level printed the value of every name. **All 55 new names have the number of the table:**

ANIMATING100 1299, TRAPDOOR1 375, TRAPDOOR2 376, FLAME_EMITTER 359, HAIR_PRIMARY 37, SNOWMOBILE_TRACKS 49, FAN 470,
PISTOLS_AMMO_ITEM 951, GRENADE_AMMO1_ITEM 967, GUN_FLASH 1029, GUN_FLASH2 1030, SCUBA_HARPOON 150,
EMBER_EMITTER 1057, EARTHQUAKE 1024, HK_ANIM 7, UPV 59, SPIKED_FRAME 461, SLAMMING_DOORS 449,
OVERHEAD_PULLEY_HOOK 464, FALLING_SPIKES 472, STOPWATCH_ITEM 987, PISTOLS_ITEM 950, HK_ITEM 964, HK_AMMO_ITEM 965,
FLARE_INV_ITEM 984, FLARE_ITEM 983, STROBE_LIGHT 1034, ELECTRICAL_LIGHT 1035, PULSE_LIGHT 1033, FLAME_EMITTER2 360,
SMOKE_EMITTER_WHITE 1020, SMOKE_EMITTER_BLACK 1021, SMOKE_EMITTER 1022, BATS_EMITTER_TR3 140, GUNSHELL 1027,
SHOTGUNSHELL 1028, HAMMERHEAD 137, DART_EMITTER 369, ATTACK_SUB 282, SPIDERS_EMITTER 134, EXPLOSION 446,
CEILING_SWITCH1 823, UNDERWATER_DOOR1 890, DOUBLE_DOORS1 894, CROSSBOW_BOLT 963, PC_LOAD_INV_ITEM 990,
PC_SAVE_INV_ITEM 991, CLASSIC_ROLLING_BALL 433, BIG_ROLLING_BALL 434, INVENTORY_PHOTO 1004, HIGH_OBJECT1 1056,
DOPPELGANGER_ORIGIN 1085, SKY_GRAPHICS 1353, CUSTOM_SPRITES 1356, DOPPELGANGER 222.

These 24 old names do not exist (nil):

ANIMATING_100, FLAME_EMITTER1, HAIR, PISTOL_AMMO_ITEM, GRENADE_GUN_AMMO1_ITEM, SLAMMING_DOOR, PISTOL_ITEM, FLARE,
FLAME_EMIITER1, FLAME_EMIITER2, BAT_EMMITER, DARTS_EMITTER, STEAM_EMITTER, AMBER_LIGHT, ID_ATTACK_SUB, SPIDER,
HEADSET_TALKING_POINT, UNDERWATER_DOOR, DOUBLE_DOORS, CLASSIC_ROLLINGBALL, BIG_ROLLINGBALL, INVENTORY_POLAROID,
HIGH_OBJECT, DOPPLEGANGER_ORIGIN.

These 13 old names belong to another object:

FLOOR_TRAPDOOR1 378, FLOOR_TRAPDOOR2 379, SNOWMOBILE_LARA_ANIMS 50, ANIMATING1 1200, HARPOON 976,
KNIFETHROWER_KNIFE 163, MOVING_BLADE 345, FALLING_BLOCK 372, COLOR_LIGHT 1031, SHARK 129, WALL_SWITCH2 822,
DOOR_TYPE10 859, CROSSBOW_AMMO3_ITEM 962.

UPV (59), FLARE_ITEM (983) and SPIDERS_EMITTER (134) stay in use, but for another object of the old game. SPIKED_FRAME
(461) was right before.

### 2.2. The conversion

A wad per game with a cube in every changed slot, and a wad of its own for each slot that is shared, went through the
converter of both builds. In every line the old build does what the column "Before" says, and the new build what
"After" says. With TR3, the game with most changes, the same was done by hand in both WadTools with "Convert wad to
TombEngine..."; the saved wads hold the same. The question of WadTool shows the difference well
(`j2-convert-warnings.jpg`, old above, new below): 23 objects without a slot before, 5 now.

2.3. **New: "Another object takes the same slot: (321) Light #2".** 322 went to 1033 PULSE_LIGHT before as well, and it
was not changed. 321 had no slot and was lost; now it goes to 1033 too. So the sharing comes from the correction of 321,
and that one is right: 321 pulses in the game. Three original levels hold both: Lud's Gate, RX-Tech Mines and Meteorite
Cavern. Nothing visible is lost, because both are only lights, but WadTool now warns about each of these levels.
BLINKING_LIGHT for 322, the open point of the pull request, would end the warning. It was not tried in a game.

2.4. **The colors of the TR3 lights are lost.** In TR3X 318 is red, 319 white and 321 amber. In TombEngine all are
white, because the light takes the color of the object, and that is white after a conversion. They turn, flicker and
pulse as they should (`j2-lights-smoke-tr3x.jpg`, `j2-effects-tombengine.jpg`). The embers of TR2 are orange in TR2X
and white in TombEngine. A hint in the documentation would be enough.

2.5. **Names of TR5** (`j2-doubtful-names.jpg`):

- 344 "Crossbow bolt" is a **grappling hook** with three claws. Only TR5 is concerned: in TR4 the slot 360 is a real
  bolt, next to the crossbow and its three kinds of ammunition. TR5 took over the slots of the crossbow for its new
  grappling gun, and the code of the game kept the old name. 341 "Grappling gun", 342 "Grappling type 1" and 344 are
  only in "Red Alert", and 343 is in no original level. The slot CROSSBOW_BOLT is right. Suggested name, for TR5 only:
  "Grappling hook".
  - **Does the new name affect existing levels? Not in Tomb Editor and WadTool.** Levels and wads store the number 344
    and not the name (`Prj2Writer.cs`, `Wad2Writer.cs`). A TR5 level with this object was saved, read again and built
    with both names: the `.trc` files are the same, byte by byte, and the wad converts to 963 with both. In the code the
    name of a TR5 object is used for texts and for the first trigger type (`TriggerTypeDefaults.cs` looks for "switch",
    "pulley" and "bridge"). `TombEngineSlotTests.cs` line 162 expects "Crossbow bolt" and has to change with it.
  - The new **slot** is another matter: it counts only when something is converted. A level converted before keeps the
    hook in 962 CROSSBOW_AMMO3_ITEM until it is converted again or the object is moved to 963 by hand.
  - **To check in the source code of TombEngine, by the agent:** that nothing there depends on the name that Tomb Editor
    shows for TR5 344, and what the engine does with a hook in this slot. A quick look at the branch `develop` on
    2026-12-25, in a few files only: the engine knows the slot as ID_CROSSBOW_BOLT (`game_object_ids.h`, and the Lua name
    CROSSBOW_BOLT). `lara_one_gun.cpp` creates it when the crossbow shoots, and `tr5_objects.cpp` gives it
    `CrossbowBoltControl`. The word "grappling" is in none of them. So a hook from TR5 probably flies like a bolt and
    does not grapple; this was not tried in a game.
- 135 "Raising block 2" **stays, decided by the owner**. It looks like four crossed beams of light in "Escape with the
  Iris", but it is a raising block.
- 413 "Fish tank" **stays, decided by the owner**. It belongs to the fish tank and is seen when the tank is shot and the
  glass breaks. The form of falling water fits that.

No engine for TR5 is here, so the objects were only looked at.

2.6. **Three sounds of TR2, judged by the owner.** The numbers fitted the names, but not the recordings. The owner
listened to the original, the old number, the new number and the alternatives, all about equally loud. The originals
were matched with the levels of TR2 and its `MAIN.SFX`.

| Sound | Before | Correction | Decision of the owner | Reason |
| --- | --- | --- | --- | --- |
| 352 EXPLOSION2 | 352 | 106 TR4_EXPLOSION2 | **454 TR1_EXPLOSION** | "exactly the same sound" (1.00; 106 has 0.14) |
| 317 CRUNCH1 | 641 | 642 TR2_CRUNCH1 | **513 TR2_SPIDER_EXPLODE** | "indistinguishable really" (0.95; 642 has 0.18) |
| 210 SWINGING | 210 | 682 TR2_SWINGING | 682 stays | the fault is in the pack |

- **The pack of TombEngine has the recordings of 679 TR2_Swing and 682 TR2_Swinging swapped.** The owner hears it too.
  So TR2 65 and 210 each play the sound of the other. The numbers must not be swapped instead, because the settings
  are right: 682 repeats, like 210, and 679 plays once, like 65. `TR2_Swing_01.wav` and `TR2_Swinging_01.wav` have to
  change places in the pack.
- 642 and 643 both hold recordings of 318 CRUNCH2. So the pack has no exact recording of CRUNCH1.
- The settings of the chosen sounds differ a little from the originals. 454 does not start again while it still plays
  (1.2 seconds), has no random pitch and is heard over 8 sectors; EXPLOSION2 may overlap, has a random pitch and is
  heard over 10. 513 is heard over 20 sectors instead of 10, with volume 70 instead of 80. 349 SPIDER_EXPLODE uses 513
  too.
- No animation of an original TR2 level plays 65, 210, 317, 318 or 352, and the conversion changes only the sounds of
  animations. So this matters only for wads whose own animations play them. It was not tried in a game.

### 2.7. Objects and names

"Before" and "After" show the number that the engine gives; a name without a number does not exist there. "In the game"
means: the number in the old game (TR1X, TR2X, TR3X or tomb3, the TR4 game) does the same as the new object in
TombEngine. Each object had a trigger under Lara, and OCB 0 if nothing else is said.

| Game | Object | Before | After | Result |
| --- | --- | --- | --- | --- |
| TR1 | 52 Movable tall block | ANIMATING_100 | 1299 ANIMATING100 | confirmed by the engine's own list |
| TR1 | 54 | name: Sword of Damocles | name: Falling ceiling 2 | confirmed in the game: TR1X: 54 falls when triggered, 43 hangs and turns |
| TR1 | 65 Trapdoor (opens downward) | 378 FLOOR_TRAPDOOR1 | 375 TRAPDOOR1 | confirmed in the game: the old one can be pulled open by hand, the new one only by a trigger, as in TR1X |
| TR1 | 66 Trapdoor (opens downward) | 379 FLOOR_TRAPDOOR2 | 376 TRAPDOOR2 | confirmed in the game: as 65 |
| TR1 | 179 Flame emitter | FLAME_EMITTER1 | 359 FLAME_EMITTER | confirmed in the game: a flame in both games; before, nothing arrived |
| TR1 | 189 Lara's ponytail | HAIR | 37 HAIR_PRIMARY | confirmed by the engine's own list |
| TR2 | 91 | name: Lara and a snowmobile | name: Snowmobile tracks | confirmed by looking at the original object: a track and its small parts |
| TR2 | 91 Lara and a snowmobile | 50 SNOWMOBILE_LARA_ANIMS | 49 SNOWMOBILE_TRACKS | confirmed by the engine's own list |
| TR2 | 95 Air fan | 1200 ANIMATING1 | 470 FAN | confirmed in the game: the fan runs down when its time is over, as in TR2X; before, it stopped at once |
| TR2 | 100 | name: Cutscene Object 4 | name: Text box frame | not tested: no original level has it |
| TR2 | 164 Pistol ammo | PISTOL_AMMO_ITEM | 951 PISTOLS_AMMO_ITEM | confirmed in the game |
| TR2 | 170 Grenades | GRENADE_GUN_AMMO1_ITEM | 967 GRENADE_AMMO1_ITEM | confirmed in the game |
| TR2 | 240 Gunflare | (none) | 1029 GUN_FLASH | confirmed by the engine's own list |
| TR2 | 241 Gunflare (spiky) | (none) | 1030 GUN_FLASH2 | confirmed by the engine's own list |
| TR2 | 245 Harpoon (single) | 976 HARPOON | 150 SCUBA_HARPOON | confirmed by the engine's own list |
| TR2 | 251 Spark emitter | 163 KNIFETHROWER_KNIFE | 1057 EMBER_EMITTER | confirmed in the game: embers; **with the old entry TombEngine crashes** (2 of 2). White instead of orange |
| TR2 | 253 Flame emitter | (none) | 359 FLAME_EMITTER | confirmed in the game |
| TR2 | 264 | name: Dragon explosion emitter | name: Earthquake | confirmed in the game |
| TR2 | 264 Dragon explosion emitter | (none) | 1024 EARTHQUAKE | confirmed in the game: the camera shakes in both games |
| TR3 | 6 Lara MP5 animation | (none) | 7 HK_ANIM | confirmed by the engine's own list |
| TR3 | 12 | name: UPV | name: Vehicle extra | not tested: no original level has it |
| TR3 | 12 UPV | 59 UPV | (none) | confirmed by the conversion only |
| TR3 | 19 | name: Hydro propeller | name: UPV | confirmed in the game: Lara gets on and drives it |
| TR3 | 19 Hydro propeller | (none) | 59 UPV | confirmed in the game: as in TR3X |
| TR3 | 82 | name: Unknown Id #82 | name: AI marker X3 | not tested: no original level has it |
| TR3 | 94 Spiked frame / Slamming door | 461 SPIKED_FRAME, SLAMMING_DOOR | 461 SPIKED_FRAME, 449 SLAMMING_DOORS | confirmed in the game: 461 with both builds; only the second name was wrong |
| TR3 | 106 Overhead pulley hook | 345 MOVING_BLADE | 464 OVERHEAD_PULLEY_HOOK | confirmed in the game: hurts and kills Lara, as in TR3X |
| TR3 | 113 Detachable stalacites | 372 FALLING_BLOCK | 472 FALLING_SPIKES | confirmed in the game: falls and hurts; before, it shook and fell without harm |
| TR3 | 146 Stopwatch | (none) | 987 STOPWATCH_ITEM | confirmed in the game |
| TR3 | 160 Pistols (pickup) | PISTOL_ITEM | 950 PISTOLS_ITEM | confirmed in the game |
| TR3 | 165 MP5 (pickup) | (none) | 964 HK_ITEM | confirmed in the game |
| TR3 | 168 Pistol ammo (pickup) | PISTOL_AMMO_ITEM | 951 PISTOLS_AMMO_ITEM | confirmed in the game |
| TR3 | 173 MP5 ammo (pickup) | (none) | 965 HK_AMMO_ITEM | confirmed in the game |
| TR3 | 175 Grenades (pickup) | GRENADE_GUN_AMMO1_ITEM | 967 GRENADE_AMMO1_ITEM | confirmed in the game |
| TR3 | 178 Flares (pickup) | 983 FLARE_ITEM | 984 FLARE_INV_ITEM | confirmed in the game: the box gives 12 flares; before, 1 |
| TR3 | 179 Flare (pickup) | FLARE | 983 FLARE_ITEM | confirmed in the game: one flare |
| TR3 | 285 | name: Unknown visible #285 | name: Alarm sound | not tested: only makes a sound |
| TR3 | 318 Alarm light | 1031 COLOR_LIGHT | 1034 STROBE_LIGHT | confirmed in the game: turns; the red is lost (2.4) |
| TR3 | 319 Light | (none) | 1035 ELECTRICAL_LIGHT | confirmed in the game: flickers |
| TR3 | 321 Light #2 | (none) | 1033 PULSE_LIGHT | confirmed in the game: pulses; the amber is lost. New: shares its slot with 322 (2.3) |
| TR3 | 330 Flame emitter | FLAME_EMIITER1 | 359 FLAME_EMITTER | confirmed in the game |
| TR3 | 331 Flame emitter 2 | FLAME_EMIITER2 | 360 FLAME_EMITTER2 | confirmed in the game |
| TR3 | 334 Smoke #2 | (none) | 1020 SMOKE_EMITTER_WHITE | confirmed in the game |
| TR3 | 335 Smoke #3 | (none) | 1021 SMOKE_EMITTER_BLACK | confirmed in the game |
| TR3 | 336 Smoke #4 | (none) | 1022 SMOKE_EMITTER | confirmed in the game |
| TR3 | 347 Bat swarm | BAT_EMMITER | 140 BATS_EMITTER_TR3 | confirmed in the game: the swarm of tomb3; TR3X shows nothing |
| TR3 | 357 | name: Unknown id #357 | name: Door bell | not tested: only makes a sound |
| TR3 | 358 | name: Unknown id #358 | name: Lara alarm | not tested: only makes a sound |
| TR3 | 366 Yellow shell casing | (none) | 1027 GUNSHELL | confirmed by the engine's own list |
| TR3 | 367 Red shell casing | (none) | 1028 SHOTGUNSHELL | confirmed by the engine's own list |
| TR4 | 93 HAMMERHEAD | 129 SHARK | 137 HAMMERHEAD | confirmed in the game: swims with its own animations; before, a shark with wrong ones |
| TR4 | 115 DART_EMITTER | DARTS_EMITTER | 369 DART_EMITTER | confirmed in the game: darts that hit; before, nothing arrived |
| TR4 | 382 STEAM_EMITTER | STEAM_EMITTER | 1022 SMOKE_EMITTER | confirmed in the game |
| TR4 | 394 AMBER_LIGHT | AMBER_LIGHT | 1033 PULSE_LIGHT | confirmed in the game |
| TR4 | 395 WHITE_LIGHT | (none) | 1035 ELECTRICAL_LIGHT | confirmed in the game: OCB 40; with OCB 0 nothing is seen in the TR4 game either |
| TR4 | 486 ENEMY_SUB_MARINE | ID_ATTACK_SUB | 282 ATTACK_SUB | not tested: no original level has it; number and conversion are right |
| TR5 | 95 Spider | SPIDER | 134 SPIDERS_EMITTER | confirmed in the game: TombEngine only; the OCB is the number of spiders, 0 gives none |
| TR5 | 96 Spider generator | 134 SPIDERS_EMITTER | (none) | confirmed by the conversion only: no original level has it |
| TR5 | 135 | name: Teleport (?) | name: Raising block 2 | confirmed by the owner: it is a raising block, although it looks like beams of light (2.5) |
| TR5 | 136 Headset talk point (?) | HEADSET_TALKING_POINT | (none) | confirmed by the conversion only |
| TR5 | 149 | name: Bomb | name: Explosion | not tested: no engine for TR5; TombEngine shows an explosion |
| TR5 | 149 Bomb | (none) | 446 EXPLOSION | confirmed in the game: TombEngine only |
| TR5 | 276 Underwater switch 2 | 822 WALL_SWITCH2 | 823 CEILING_SWITCH1 | not tested: no original level has it; number and conversion are right |
| TR5 | 301 Door 9_mip | 859 DOOR_TYPE10 | (none) | confirmed by the conversion only: 302 is not replaced by it any more |
| TR5 | 324 Underwater door | UNDERWATER_DOOR | 890 UNDERWATER_DOOR1 | not tested: no original level has it; number and conversion are right |
| TR5 | 326 Double doors | DOUBLE_DOORS | 894 DOUBLE_DOORS1 | confirmed in the game: TombEngine only: opens; before, nothing arrived |
| TR5 | 344 | name: Grappling type 3 | name: Crossbow bolt | **in doubt**: the object is a grappling hook, "Grappling hook" is suggested (2.5) |
| TR5 | 344 Grappling type 3 | 962 CROSSBOW_AMMO3_ITEM | 963 CROSSBOW_BOLT | confirmed by the engine's own list |
| TR5 | 356 Timer | (none) | 987 STOPWATCH_ITEM | confirmed in the game: TombEngine only |
| TR5 | 359 Disk load | (none) | 990 PC_LOAD_INV_ITEM | confirmed by the engine's own list |
| TR5 | 360 Disk save | (none) | 991 PC_SAVE_INV_ITEM | confirmed by the engine's own list |
| TR5 | 365 Steam emitter | STEAM_EMITTER | 1022 SMOKE_EMITTER | confirmed in the game: TombEngine only |
| TR5 | 413 | name: Waterfall 4 | name: Fish tank | confirmed by the owner: seen when the fish tank breaks (2.5) |
| TEN | 433 | CLASSIC_ROLLINGBALL | 433 CLASSIC_ROLLING_BALL | confirmed in the game: an event node colors the balls |
| TEN | 434 | BIG_ROLLINGBALL | 434 BIG_ROLLING_BALL | confirmed by the engine's own list |
| TEN | 1004 | INVENTORY_POLAROID | 1004 INVENTORY_PHOTO | confirmed by the engine's own list |
| TEN | 1056 | HIGH_OBJECT | 1056 HIGH_OBJECT1 | confirmed by the engine's own list |
| TEN | 1085 | DOPPLEGANGER_ORIGIN | 1085 DOPPELGANGER_ORIGIN | confirmed by the engine's own list |
| TEN | 222 DOPPELGANGER | 225 (the giant mutant) | its own | not tested: names of its animations; it is not in the engine's wad here |
| TR4 | 460 Sky graphics | (none) | 1353 SKY_GRAPHICS | confirmed by the engine's own list: 1353; the old build leaves it out |
| TR4 | 494 NG custom sprites | (none) | 1356 CUSTOM_SPRITES | confirmed by the engine's own list: 1356; the old build leaves it out |

Pictures: `j2-flames-embers-tr1x-tr2x.jpg`, `j2-lights-smoke-tr3x.jpg`, `j2-bats-tomb3.jpg`, `j2-effects-tr4.jpg` and
`j2-pickups-tr3x-tr2x.jpg` show the old games, `j2-effects-tombengine.jpg` the new objects in TombEngine.
`j2-trapdoors.jpg` (old above, new below), `j2-upv.jpg` (TR3X above, TombEngine below) and
`j2-falling-ceiling-tr1x.jpg` (43 above, 54 below) show objects of original levels.

- The bats (347) are not visible in TR3X 1.12, in six tries with several heights and delays. tomb3 shows the same black
  swarm as TombEngine.
- TR2 91 and 245 were converted from original levels, but not seen in a game.
- The earthquake was measured: the picture never comes to rest there, but does at the places before it.
- In no original level: TR2 100, TR3 12 and 82, TR4 486, TR5 96, 276 and 324.

### 2.8. Sounds

Compared were the recordings of the old game with those of the TombEngine pack that TombIDE brings. The two numbers say
how alike the waveforms are, 1.00 is the same. The files for TR5 were taken from original levels. The folder `sounds/`
has three examples of each kind to listen to. The owner has judged the sounds of 2.6; nobody has listened to the others.

| Game | Sound | Before | After | Like before | Like after | Result |
| --- | --- | --- | --- | --- | --- | --- |
| TR1 | 81 WATERFALL_BIG | 81 TR4_CROCODILE_DEATH | 79 TR4_WATERFALL_LOOP | 0.08 | 0.06 | only the name fits: another recording |
| TR1 | 98 THUNDER | 454 TR1_EXPLOSION | 453 TR1_THOR_ROOM_THUNDER | 0.02 | 1.00 | confirmed by the recording |
| TR1 | 120 ATLANTEAN_FEET | 120 TR4_LOCUSTS_LOOP | 424 TR1_ATLANTEAN_SNEAK | 0.09 | 1.00 | confirmed by the recording |
| TR1 | 134 SKATEBOARD_DEATH | 452 TR1_SKATEBOARDKID_HIT_GROUND | 451 TR1_SKATEBOARDKID_DEATH | 0.02 | 1.00 | confirmed by the recording |
| TR1 | 151 DARTS | 151 TR4_CHAINS_LIBRARY | 325 TR4_DART_SPIT | 0.05 | 0.05 | only the name fits: another recording |
| TR1 | 155 LOW_HUM | 155 TR4_VEHICLE_JEEP_MOVING | 462 TR1_SCION_POWERUP_FX | 0.19 | 1.00 | confirmed by the recording |
| TR1 | 199 MRT_SPEECH | 199 TR4_EMPTY6 | 1197 TR1_KOLD_SPEECH | - | 1.00 | confirmed by the recording |
| TR1 | 200 COWBOY_SPEECH | 200 TR4_LIBRARY_COG_LOOP | 1198 TR1_COWBOY_SPEECH | 0.08 | 1.00 | confirmed by the recording |
| TR1 | 201 LARSON_SPEECH | 201 TR4_VEHICLE_JEEP_SIDE_IMPACT | 1196 TR1_LARSON_SPEECH | 0.04 | 1.00 | confirmed by the recording |
| TR1 | 202 NATLA_SPEECH | 202 TR4_VEHICLE_JEEP_FRONT_IMPACT | 1149 TR1_NATLA_SPEECH | 0.04 | 1.00 | confirmed by the recording |
| TR1 | 204 SKATE_SPEECH | 204 TR4_SPINNING_GEM_SLOTS | 1199 TR1_SKATEBOARDKID_SPEECH | 0.04 | 1.00 | confirmed by the recording |
| TR2 | 12 LARA_FLARE_BURN | 373 TR4_HARPOON_LOAD_DRY | 378 TR4_FLARE_BURN_DRY | 0.03 | 0.03 | only the name fits: another recording |
| TR2 | 196 BOAT_ACCELERATE | 619 TR2_VEHICLE_SNOWMOBILE_ACCELERATE | 609 TR2_VEHICLE_SPEEDBOAT_ACCELERATE | 0.10 | 1.00 | confirmed by the recording |
| TR2 | 210 SWINGING | 210 TR4_WARTHOG_FEET | 682 TR2_SWINGING | 0.07 | 0.11 | the number is right; the pack has the recordings of 679 and 682 swapped (2.6) |
| TR2 | 227 ROLLING2 | 227 TR4_KNIGHTS_SWORD_CLANG | 1200 TR2_ROLLING_BARREL_ROLL | 0.01 | 1.00 | confirmed by the recording |
| TR2 | 228 ROLLING2_HIT | 228 TR4_KNIGHTS_SWORD_SWOOSH | 1201 TR2_ROLLING_BARREL_STOP | 0.03 | 1.00 | confirmed by the recording |
| TR2 | 317 CRUNCH1 | 641 TR2_VEHICLE_IMPACT3 | 642 TR2_CRUNCH1 | 0.11 | 0.18 | **better: 513 TR2_SPIDER_EXPLODE** (0.95), decided by the owner (2.6) |
| TR2 | 318 CRUNCH2 | 642 TR2_CRUNCH1 | 643 TR2_CRUNCH2 | 1.00 | 1.00 | the recording fits both numbers |
| TR2 | 329 DRIPS_REVERB | 662 TR2_VEHICLE_SPEEDBOAT_BODY_SLUMP | 664 TR2_DRIPS_REVERB | 0.10 | 1.00 | confirmed by the recording |
| TR2 | 337 BOAT_INTO_WATER | 337 TR4_LARA_LEVER_PART1 | 612 TR2_VEHICLE_SPEEDBOAT_INTO_WATER | 0.06 | 1.00 | confirmed by the recording |
| TR2 | 352 EXPLOSION2 | 352 TR4_BOWL_ANIM | 106 TR4_EXPLOSION2 | 0.02 | 0.14 | **better: 454 TR1_EXPLOSION** (1.00), decided by the owner (2.6) |
| TR3 | 176 DOG_ATTACK_1 | 176 TR4_DOG_HIT_GROUND | 180 TR4_DOG_BITE | 0.07 | 0.99 | confirmed by the recording |
| TR3 | 177 DOG_AWARE | 175 TR4_DOG_HOWL | 179 TR4_DOG_JUMP | 0.11 | 1.00 | confirmed by the recording |
| TR3 | 201 QUAD_SIDE_IMPACT | 710 TR3_WILLARD_LEGS_SHUFFLE | 720 TR3_VEHICLE_QUADBIKE_SIDE_IMPACT | - | - | not tested: no file |
| TR3 | 208 ALARM_1 | 833 TR3_BURGLAR_ALARM | 802 TR3_ALARM_1 | 1.00 | 1.00 | the recording fits both numbers |
| TR3 | 209 MINE_CART_TRACK_LOOP | 735 TR3_VEHICLE_MINECART_BRAKE | 736 TR3_VEHICLE_MINECART_TRACK_LOOP | 0.01 | 1.00 | confirmed by the recording |
| TR3 | 212 SAVE_CRYSTAL | 836 TR3_CLEANER_LOOP | 863 TR3_SAVE_CRYSTAL | 0.01 | 1.00 | confirmed by the recording |
| TR3 | 271 CLAW_MUTE_ATTACK | 746 TR3_THEDAMNED_ATTACK | 751 TR3_CLAW_MUTANT_ATTACK | 0.19 | 1.00 | confirmed by the recording |
| TR3 | 279 DEATH_SLIDE_GRAB | 624 TR2_ZIPLINE_GO | 625 TR2_ZIPLINE_GRAB | 0.04 | 0.11 | only the name fits: another recording |
| TR3 | 280 DEATH_SLIDE_GO | 625 TR2_ZIPLINE_GRAB | 624 TR2_ZIPLINE_GO | 0.01 | 0.04 | only the name fits: another recording |
| TR3 | 299 ENGLISH_HOY! | 737 TR3_AMERCAN_HOY | 788 TR3_ENGLISH_HOY | 0.37 | 1.00 | confirmed by the recording |
| TR3 | 300 AMERCAN_HOY! | 788 TR3_ENGLISH_HOY | 737 TR3_AMERCAN_HOY | 0.37 | 1.00 | confirmed by the recording |
| TR5 | 13 LARA_CLIMB_WALL_GRUNT | 26 TR4_LARA_CLIMB3 | 1137 TR5_LARA_WALL_CLIMB_GRUNT | 0.20 | 1.00 | confirmed by the recording |
| TR5 | 73 NEWBOX_SHUT | 1020 TR5_METAL_CAGE_OPEN | 1015 TR5_CABINET_SHUT | 0.06 | 0.97 | confirmed by the recording |
| TR5 | 147 ROLLING_BALL | 47 TR4_LARA_BLOCK_PUSH2 | 147 TR4_ROLLING_BALL | - | - | not tested: no file |
| TR5 | 158 H_GOD_HAMMER_QT | 927 TR5_HAMMER_GOD_HAMMER_HIT | 929 TR5_HAMMER_GOD_HAMMER_QT | 0.97 | 0.97 | the recording fits both numbers |
| TR5 | 171 SWITCH_ELEC_SWAP | 1110 TR5_UNDERWATER_TORPEDO | 1100 TR5_SWITCH_ELECTRIC_SWAP | 0.11 | 0.96 | confirmed by the recording |
| TR5 | 173 LAVA_LOOP | 173 TR4_SPHINX_WALK | 459 TR1_LAVA_LOOP | 0.03 | 0.04 | only the name fits: another recording |
| TR5 | 177 DOG_AWARE | 177 TR4_FOUNTAIN_LOOP | 179 TR4_DOG_JUMP | 0.07 | 1.00 | confirmed by the recording |
| TR5 | 189 GEN_SWORD_SWOOSH_NORM | 1036 TR5_GENERIC_SWORD_SWOOSH_LOW | 189 TR4_GENERIC_SWORD_SWOOSH | 0.82 | 0.99 | confirmed by the recording |
| TR5 | 246 LARA_SUB_BREATHE | 946 TR5_VEHICLE_DIVESUIT_HIT | 947 TR5_VEHICLE_DIVESUIT_BREATHE | 0.07 | 0.76 | confirmed by the recording |
| TR5 | 255 J_GRAB_IMPACT | 1047 TR5_BASE_CLAW_TOP_IMPACT | 1043 TR5_BASE_CLAW_CRASH | 0.95 | 0.95 | the recording fits both numbers |
| TR5 | 273 GENERIC_SQKS_LOW | 273 TR4_SIREN_ATTACK | 1040 TR5_GENERIC_SQKS_LOW | 0.08 | 0.86 | confirmed by the recording |
| TR5 | 284 GENERIC_SQKS_NONRND | 1040 TR5_GENERIC_SQKS_LOW | 1041 TR5_GENERIC_SQKS_NONRND | 0.86 | 0.86 | the recording fits both numbers |
| TR5 | 289 FOOTSTEPS_ICE | 289 TR4_HORSE_NEIGH | 370 TR4_LARA_FOOTSTEPS_ICE | 0.04 | 0.98 | confirmed by the recording |
| TR5 | 293 FOOTSTEPS_SNOW | 293 TR4_LARA_FOOTSTEPS_MARBLE | 371 TR4_LARA_FOOTSTEPS_SNOW | 0.16 | 0.99 | confirmed by the recording |
| TR5 | 303 JOBY2_CRANE_END | 1018 TR5_CRANE | 1054 TR5_CRANE_END | 0.06 | 0.91 | confirmed by the recording |
| TR5 | 324 JOBY2_GRILL_2 | 1063 TR5_LIFT_MOVE_BROKEN | 998 TR5_GRILL_2 | 0.06 | 0.88 | confirmed by the recording |
| TR5 | 335 TEETH_SPIKES | 355 TR4_MAPPER_PYRAMID_OPEN | 343 TR4_TEETH_SPIKES | 0.04 | 0.99 | confirmed by the recording |
| TR5 | 340 LARA_ROPEDOWN_LOOP | 940 TR5_IMP_FALL | 340 TR4_LARA_POLE_SLIDE_LOOP | 0.02 | 0.97 | confirmed by the recording |
| TR5 | 341 D_METAL_OPEN | 1069 TR5_METAL_DOOR_OPEN_1 | 1024 TR5_METAL_OPEN | 0.05 | 0.91 | confirmed by the recording |
| TR5 | 342 LARA_PULLEY | 912 TR5_CHEF_ATTACK | 342 TR4_LARA_PULLEY | 0.04 | 0.05 | only the name fits: another recording |
| TR5 | 344 D_METAL_KICKOPEN | 344 TR4_SAND_LOOP | 1021 TR5_METAL_KICKOPEN | 0.01 | 0.97 | confirmed by the recording |
| TR5 | 363 D_DOUBLE_BANG | 85 TR4_DOUBLE_DOORS_CREAK | 84 TR4_DOUBLE_DOORS_BANG | 0.12 | 1.00 | confirmed by the recording |
| TR5 | 364 D_DOUBLE_CREAK | 86 TR4_PYRAMID_STONE | 85 TR4_DOUBLE_DOORS_CREAK | 0.08 | 0.70 | confirmed by the recording |
| TR5 | 367 D_METAL_LOCKUP_OPEN | 1064 TR5_LOCKER_CLOSE | 1023 TR5_METAL_CROWBAR_DOOR_OPEN | 0.05 | 0.98 | confirmed by the recording |
| TR5 | 381 RATCHET_3SHOT | 381 TR4_FLARE_BURN_UNDERWATER | 57 TR4_RATCHET1 | 0.07 | 1.00 | confirmed by the recording |

### 2.9. "Remove unused objects"

One level per game with the option on, built by both. The new build keeps every object of this table, the old build
drops every one. Three of them were played (`j2-unused-objects.jpg`): in TR2 the driver of the snowmobile appears and
shoots Lara, in TR3 the darts fly and poison her; with the old build nothing appears at all. In TR1 the boy looks the
same with both in the first seconds, although the old build drops his skateboard.

| Game | Numbers | Objects | Result |
| --- | --- | --- | --- |
| TR1 | 10, 11, 16, 17 | Crocodile and rat, on land and in water | confirmed by the build only |
| TR1 | 20 to 23, 34 | Mutants, centaur, giant mutant | confirmed by the build only |
| TR1 | 29 | Skateboard | confirmed by the build only |
| TR1 | 45 | Head of Thor's hammer | confirmed by the build only |
| TR1 | 133 to 136, 148, 149 | Keys and pickups in the inventory | confirmed by the build only |
| TR2 | 13, 51 | Snowmobiles | confirmed in the game: the driver appears and shoots; before, neither he nor the snowmobile |
| TR2 | 22, 23 | Dragon | confirmed by the build only |
| TR2 | 42, 44 | Statues of the two guards | confirmed by the build only |
| TR2 | 178 to 181, 197 to 200 | Puzzle items and keys in the inventory | confirmed by the build only |
| TR2 | 221 | Pieces of the boat (new in the catalog) | confirmed by the build only |
| TR3 | 90 | Darts | confirmed in the game: the darts fly; before, none |
| TR3 | 122 | Statue of Shiva | confirmed by the build only |

### 2.10. An old event

A level with a node "Set color for specified moveables" and `CLASSIC_ROLLINGBALL`. It was written with the library of
the old build, not by hand in its window; the old window shows the node as expected.

- Opened in the event window of the new build, the node shows `CLASSIC_ROLLING_BALL` (`j2-old-event-node.jpg`). After OK
  and saving, the level is cured, and the balls are red in the game (`j2-old-event-game.jpg`, new above, old below).
- With the old build the balls keep their color. The log says `ObjID has no member "CLASSIC_ROLLINGBALL"` and "Could
  not execute function LevelFuncs.Engine.Node.SetColorForSpecifiedMoveables".
- **Found: building the level with the new build is not enough.** Without a look into the event window the old name goes
  into the level as it is, and the event fails as before, without a warning. The name is only replaced in
  `ArgumentViewModel.FindRenamedObject`. Loading or building the level should do it, too.

2.11. **Found, in both builds: the box "Enable" of the event window does not work.** An event that is switched on shows
an empty box (`j2-enable-box.jpg`). Ticking and unticking it changes only the picture: after OK and saving, the file
still says "on", while a new name typed in the same window is saved. So nobody can switch an event off there, and
everybody sees "off" for events that are on. **Cause:** the box looks for its value with
`RelativeSource AncestorType=Window` (`NodeEditorView.xaml`, line 244, and `LevelScriptView.xaml`, line 43), but
`EventSetEditorWindow` is a `DialogView`, not a `Window`. The bindings in `EventSetEditorWindow.xaml` itself name the
dialog class and work. `claude/new-features` has the same lines.

### 2.12. Names of animations and states

They are not in the count above.

- Lara in TombEngine: 32 names that the editor shows are different now. They were compared with the wad that the editor
  brings. 16 are the names stored in that wad. The other 16 fit the state that the wad gives the animation, for example
  45 HANG_IDLE with the state HANG, where the wad itself still says JUMP_FORWARD_TO_FREEFALL.
- The diver of TR3 (26, from Lud's Gate) and the husky of TR5 (85, from "The Base") use exactly the states of the new
  lists. TR5 130 is a fan with two states.
- Not tested: the civilian (247), the husky (130) and the doppelganger (222) of TombEngine, and Lara's states 192 to
  197. The wad has none of them.

## Job 3. The level that an agent built

The level is not in this report, and neither is its log. Only copies were looked at.

### Raised floor corners

They were at 27 sectors, along six openings between rooms: a ridge of four clicks along the edge of the opening, in both
rooms. The backups of 15:35, 15:44 and 15:52 have them, the one of 16:00 and the last file do not, because the agent
repaired them at 15:55.

**Cause:** at 14:35 the agent called `geometry.raise` with `cornerSE`/`cornerSW` (or `cornerNE`/`cornerNW`) for the wall
sectors inside the openings. These rooms were already joined. A wall sector inside a portal opening passes its height on
to the floor on the other side.

**Repeated in a small level** (`job3-raised-corners.jpg`): two joined rooms, `geometry.raise` with 1024 for the wall
sectors (2..3, 5) of the south room. The floor sectors (2..3, 1) of the **north** room get two corners that are 1024
higher; the south room looks unchanged. **The answer names only the south room.** It should refuse such sectors, or name
the changed rooms.

### The crash of Tomb Editor

It was not while the level was built. The log of 2026-12-24 has one start and one normal end, without an unhandled
exception. The Windows event log has one crash of an own build of the owner, on 2026-12-22 at 10:32:03: a
`NullReferenceException` in `LevelTexture.Equals` (line 72), called from
`LevelSettingsWatcher.WatchedTexture.IsRepresentingSameObject` and `FileSystemWatcherManager.ThreadRun`. The check for
null came later on the same day with `d4edff78a`, and all builds of this run have it.

Also in the log of 2026-12-24: 70 caught warnings of `LevelStatisticsService` (42 `ArgumentOutOfRangeException`, 28
`InvalidOperationException`, "Collection was modified") in `ObjectCounts.Of`. It counts while the level is changed.
