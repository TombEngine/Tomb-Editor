# Windows report, run 13

Thirteenth run on the same Windows laptop, in the night to 2026-12-26: "Run 13" of `docs/windows-checks.md` on
`claude/optimistic-cray-u36w42`, commit `d6c2ad85015a2934249703efb4b236f33004ee71`. The whole run stayed on this
commit. Run 12 is in `docs/windows-report-12.md`. Nothing was fixed and no test was changed.

"New" is this commit. "Old" is `74bd1809d` (the old build of run 12), used to tell a new fault from an old one. The
pictures and measured files are in `docs/windows-report-13/`. The run used one screen, 1920 by 1080, first at 100 and
later at 125 percent, the Release build unless a line says Debug, and copies of levels with settings of their own.

## Faults, the most serious first

1. **The command palette can run another command than the one that was typed in full** (section 8). "rotate rooms
   clockwise" and Enter turned the rooms counterclockwise, because the recently used entries stand in the order of
   their last use. Not compared with the old build.
2. **A click beside an open texture preview in the level settings puts Tomb Editor behind another program**
   (section 1). The old build does the same.
3. **Opening "Edit volume event sets" and pressing Cancel marks the level as changed** (section 13).
4. **In the palette over the 3D view, the accent key and the space bar give a plain space**, and the "~" is lost
   (section 3). The old build typed both.
5. **The check mark of "Toggle fly mode" can never be seen, and the button cannot end fly mode**, because the mouse is
   held in the 3D view (section 18). Shift+Z and Escape end it.
6. The tool palette keeps its old size when the scale of the screen changes while the editor runs, until the window is
   minimized and restored (section 13). Seen once.
7. **The WPF tests do not switch off the scale of the screen, although they should**: 34 tests fail at 125 percent
   (section 21). The programs are not at fault.
8. Two tests of the text drawing fail every time, known since run 7 (section 21).

Everything else of the 21 points works, as far as one screen allows.

## What still needs the owner

1. **Points 1 and 13 with two monitors of 100 and 150 percent**: menus and small windows under the pointer, and the
   toolboxes when the main window goes to the second monitor. The second screen was off in the night.
2. An accent key with "^" (point 3): only a layout with "~" is installed.
3. Point 11, the refusal "because of the typing": no way was found to reach it by hand. Whoever wrote it may know one.
4. Point 20 with 3ds Max, which is not installed.
5. The six new files and the five changed ones of point 21 (`goldens/`) have to be taken over into the `Goldens`
   folders. They were measured on `d6c2ad850`.
6. Good to know for the texts: the lens flare of point 19f needs "Wind" in the room of the camera (section 19).

## Summary

| Point | Result | How it was checked |
| --- | --- | --- |
| 1, menus under the pointer | works on one screen; two screens skipped | seen on the screen, measured |
| 2, windows from the palette | works | keyboard |
| 3, accent keys in the palette | works; small fault with the space bar | keyboard |
| 4, `EngineTriggerWindowTests` | works, 5 of 5 | test |
| 5, a large level | works | keyboard and agent commands |
| 6, `--new-window` | works | seen on the screen |
| 7, two windows through agents | works | agent commands |
| 8, turning rooms with ghost blocks | works | agent commands and by hand |
| 9, notes box | works | keyboard |
| 10, import of a `.prj` | works | by hand, files compared |
| 11, undo of a new file | works; the refused case was not reached | by hand |
| 12, reflection and flip maps | works | seen in the game (TRNG, TR4, TombEngine) |
| 13, floating toolboxes | works on one screen; second screen skipped | seen on the screen |
| 14, flat diagonal step | works | mouse and keyboard, heights read |
| 15, the agent sees what the owner sees | works, 6 of 6 cases | a new helper agent |
| 16, "Glow" 1 to 4 | works | seen and measured in the game (TRNG) |
| 17, Grid Paint by pieces | works | by hand |
| 18, fly mode and horizon | works; the check mark cannot be seen | by hand, compared with the old build |
| 19, seven repairs | all work | seen in the game, compared with the old build |
| 20, models of other programs | works with Blender; 3ds Max skipped | files compared, seen in the game |
| 21, all tests | 62 of 14,880 failed: 5 announced, 34 by the scale, 21 by side-by-side runs, 2 known | test |

## Before the points

- Debug and Release build with 0 errors (2:02 and 1:19 minutes).
- `--check` of the agent references: all current.
- Tomb Editor, WadTool, SoundTool and TombIDE of the Debug build start and end with exit code 0.

## 1. Menus and small windows under the pointer: works on one screen, two screens skipped

Seen on the screen and measured: the place of each menu against the pointer, in pixels.

| Place of the right click | Menu against the pointer |
| --- | --- |
| 3D view, on a selected sector | exactly at the pointer |
| 3D view, on another sector | exactly at the pointer |
| 2D map, on a room and on an empty place | exactly at the pointer |
| at the bottom edge of the screen | opens upward, its lower edge at the pointer |
| at the right edge of the screen | opens to the left, its right edge at the pointer |
| in the lower right corner | both |
| function list of a node in the event sets | at the pointer; moved up or left only as far as the screen needs |

The preview beside a path in the level settings opens left of its button and inside the window
(`01-preview.png`). The message of the 2D map stands in the corner of its view.

Later in the night the second screen was switched off, and Windows set the laptop screen to 125 percent. The editor
started at this scale gave the same results: sector menus, function list and preview at the right places, also at the
edges.

**Skipped: everything with two monitors of 100 and 150 percent.** This needs the owner.

Found on the way, the same in the old build: **a click into the level settings while such a preview is open closes
the preview and puts Tomb Editor behind the program that was in front before it.** Steps: level settings, "Texture
Files", the "<" button, then a click on any free place of the level settings. Expected: the preview closes and the
level settings stay in front. Happened: the window of another program came to the front, 5 of 5 (old: 2 of 2). No
picture, because it shows other programs. `TexturePreviewWindow` closes itself when it loses the focus; Escape does
not close it.

## 2. Windows that the command palette opens: works

By keyboard, after a click into the 3D view. "level settings": 10 of 10 stay open, one of them with Enter held for
1.5 seconds. "editor options": 5 of 5, one with Enter held. The level is not marked as changed. TombIDE, quick pick:
"rename project" 7 of 7 and "open a project file" 2 of 2, each with Enter held once.

## 3. Accent keys in the palette: the letter arrives once, **one small fault is left**

By keyboard with the Polish layout, whose accent key is "~"; a layout with "^" is not installed and was not added.
"~" and "a" in the palette over the 3D view give one letter, 4 of 4.

**Fault: "~" and the space bar give a plain space, and the "~" is lost**, 4 of 4. Expected: "~", as in the search
box of the content browser and in the same palette when that box had the keyboard before. Steps: click into the 3D
view, Ctrl+Shift+P, accent key, space bar. The old build typed both, a space and "~".

## 4. `EngineTriggerWindowTests` alone: works

Test, five times with `dotnet test`: passed five times, exit code 0, and no test program was left behind. The test
takes 60 to 72 seconds itself, and the program ended 2 to 3 seconds after it each time.

## 5. A large level: works

A copy of a TombEngine level with 36 rooms, 2,011 static meshes and 536 lights. 40 edits, then 40 quick Ctrl+Z, 40
quick Ctrl+Y and a mix of both: the statistics bar showed the numbers of the level each time (compared with
`level.summary`). Then 640 agent commands in 42 seconds in five rooms, with 128 undos and redos by keyboard at the
same time: the bar was right again. The log has no line of `LevelStatisticsService` and no error.

## 6. A second window with `--new-window`: works

Seen on the screen, "Allow multiple instances" off.

- The second window opens with its level, and the first one keeps its own.
- Opening the level of the first window in the second one asks (`06-level-is-open.png`). Enter means No.
- After the first window is closed it does not ask.
- The same start without `--new-window` hands the file to the first window and ends with code 0.
- A start with `--new-window` and a level that is open in another window asks as well.

To know: when the first window is closed and only a window with `--new-window` is left, a normal start does not hand
its file over. It opens a window of its own, 2 of 2. A window with `--new-window` does not become "the running
editor" (`Program.cs`, the mutex).

## 7. Two windows through agents: works

Through the agent bridge of TombIDE and two agent sessions. `levels.openInTombEditor` with `newWindow` opened two
levels in two windows. Each session selected its window, and both added 15 objects within the same second, each only
in its own level. `level.open` refused the level of the other window in both directions, also with
`discardUnsavedChanges`. `levels.openInTombEditor` for a level that is open answers `alreadyOpen` and opens no third
window.

## 8. Turning and mirroring a room with ghost blocks: works

A room with four ghost blocks: a diagonal in the floor, one in the ceiling, one on a diagonal wall, and a plain one.
The room had a name of its own and a flip map with group 3. Checked by the values of every corner, before and after,
in both rooms of the pair.

- Rotate clockwise and counterclockwise, mirror on X and on Z (agent command `rooms.transform`): the corners, the
  side of the diagonal, the two heights of the step half and the half of the wall all go with the room.
- The name and the flip map stay. One undo brings back exactly the old state. Four turns give the start again.
- By hand, one turn and one mirroring with one Ctrl+Z each: the same.

Found on the way: **the command palette can run another command than the one that was typed in full.** The entries of
"recently used" stand in the order of their last use, not in the order of how well they fit
(`08-palette-wrong-entry.png`). Steps: run "Rotate rooms clockwise", then "Rotate rooms counterclockwise". Open the
palette, type "rotate rooms clockwise", press Enter. Expected: clockwise. Happened: counterclockwise. The same with
"mirror rooms on x axis", which mirrored on Z (the log shows `MirrorRoomsZ`). Not compared with the old build.

## 9. Notes box: works

By keyboard, in the level settings (page "Agents") and on the Game page of TombIDE.

- Shift+Tab leaves the box backwards in both programs, and Tab comes back into it. In the level settings the page
  list keeps the page.
- The box now has the name "Notes for agents" for a screen reader.
- TombIDE: typed text, changed the file outside at the same time, clicked on another page. The question has
  "Replace the File", "Drop My Text" and "Cancel". Escape goes back to the page, and the text is still there
  (`09-notes-kept.png`); the file was not touched.
- Level settings: the text stays when another page is opened and closed again.

## 10. "Import TRLE level..." with a real `.prj`: works

A copy of the tutorial project of the TRLE from 2000, with a foreign `.prj2` of the same name beside it. The import
asked for the wad, whose old path does not exist, and ended with "Level loaded correctly!". The first Save asks
(`10-first-save.png`):

- Cancel: the file and the level are as before (compared by checksum).
- No: opens "Save as". Cancelled there, the file is as before.
- Yes: replaces the file. The second Save does not ask.

## 11. Undo of a file that an agent created: works, the refused case was not reached

TombIDE, script editor, by hand. After typing into the tab of the new file, the first Ctrl+Z takes the typing back and
the tab stays. The second one deletes the file, and its tab closes. The same when the typing was saved in between.
Ctrl+Z in another tab or in the file explorer does not touch the new file. **The case "refused because of the typing"
could not be produced by hand**, because the undo always takes the typing first; it was not seen.

## 12. Reflection and flip maps: works in TRNG, TR4 and TombEngine

Seen in the game. One hall with the effect "Reflection" and two pools, all with a flip room in the same group: the
left pool dry first, the right one water first. A trigger flips the group. The pictures show the game on the left and
what changes over 14 pictures on the right (`12-reflection-tr4.jpg`: two rows TRNG, two rows TR4;
`12-reflection-tombengine.jpg`).

- Before the flip only the wall and the floor beside the right pool shimmer.
- After it only those beside the left pool do. The reflection of the pool that is dry now is gone.

## 13. Floating toolboxes over the 3D view: works on one screen, the second screen was skipped

Seen on the screen and read from the order of the windows. "Another program" was WadTool.

| Step | Tool palette and object brush toolbox |
| --- | --- |
| level settings or another dialog opens | stay, and lie under the dialog |
| click on a tool while a dialog is open | nothing happens, the dialog stays in front |
| undocked panel over them, clicked or not | stay, and lie under the panel |
| toolbox appears anew under the panel (mode switched) | lies under the panel at once |
| WadTool in front | stay, visible beside WadTool, covered where it lies over them |
| click on a tool while WadTool is in front | the editor comes to the front, and the tool is chosen |
| main window restored behind WadTool | stay behind WadTool |
| minimize, restore, move, maximize | go with the main window |
| Alt+Tab to another window | that window lies in front of both |
| taskbar | no entry of their own (tool windows of the main window, never "always on top") |
| drag by the grip | works, and stops at the edge of the 3D view |

**Skipped: moving the main window to the second monitor.** This needs the owner.

The grips of the nodes and of the toolboxes have the same pattern (`13-grips.png`, from left to right: node and
toolbox in the dark theme, node and toolbox in the light theme). To know: in the light theme the body of a node stays
dark blue, so its grip shows light dots on a dark ground (`13-node-light-theme.png`).

Found on the way:

- **Opening "Edit volume event sets" and pressing Cancel marks the level as changed**, also when nothing was touched.
  Steps: open a TombEngine level, open the window, Cancel. Expected: no star in the title. Happened: a star, 2 of 2.
- When the scale of the screen changed from 100 to 125 percent while the editor ran, the tool palette kept its old
  size until the main window was minimized and restored. After a new start its size is right. Seen once.

## 14. A flat diagonal step in a selected area: works

By mouse and keyboard, with the heights read before and after every step. An area of 4 by 4 sectors with a step whose
raised half is two clicks high.

- After two clicks every sector shows an edge arrow, and the step shows a cross on its raised half
  (`14-step-q-a.png`).
- Q and A move the 15 other sectors. The step stays as it was. The same with the Drag tool, up and down
  (`14-step-drag.png`).
- Only the step selected: Q and A move the two corners of the edge, or the one corner, that the arrow shows.
- Undo brings back every height.

## 15. "This texture is misaligned, fix it": works

A new helper agent, which knew nothing of the run or the level, got this one sentence over the agent connection of
Tomb Editor, each time with the mouse rested somewhere else by a real pointer. The window in front was another
program.

| Where the mouse rested | What the agent did |
| --- | --- |
| turned floor tile; another one in the middle and on the way of the mouse out | right tile, only it (70 s) |
| turned wall tile, a turned floor tile in the middle of the view | right tile; named the other one too (25 s) |
| turned wall tile after a flight in fly mode | right tile (88 s) |
| floor of a pool, seen through the opening of the water | right tile (143 s) |
| on a rock before a turned wall tile | took the wall behind it and said so; the rock was unchanged (210 s) |
| 2D map open | changed nothing, said that it sees no 3D view, and asked back |

With the window minimized the command answers the same text as with the 2D map open; read by me, not by the helper.
The picture that the agent gets shows the same as the 3D view, and the two marks stand at the right places
(`15-picture-of-the-agent.png`). It moved nothing: 0 of 58,976 compared points of the view differ after it.
`LevelViewportTests`: 48 of 48 with the Vulkan validation.

Remarks of the helper, none of them a fault of the point:

- `view.current` and `sectors.get` do not tell whether a texture is turned or mirrored. `textures.check` reports 0
  turned and 0 misaligned tiles in a room with four turned ones, because it looks at the edges only.
- After a preview that kept nothing, the answer still says `levelChanged: true`.
- `edit.session-summary` lists the steps of another agent connection as "you made".
- With an object under the mouse, `face` is the wall behind it while `faceBehind` is null.
- The mark of the mouse can cover the number or the pattern of a small tile.
- The refusal does not say whether the 2D map is open or the window is minimized.

## 16. "Glow" in the strengths 1 to 4: works

Seen in the game (TRNG), one room for each strength, 30 pictures of the same wall in 2.4 seconds. Brightness 0 to 255.

| Strength | Mean brightness | From the darkest to the brightest picture |
| --- | --- | --- |
| 1 | 57 | 51 |
| 2 | 84 | 93 |
| 3 | 105 | 103 |
| 4 | 134 | 105 |
| 4, old build | 76 | 46 |

Strength 4 shimmers as widely as 3 and is the brightest. The compiled levels of the strengths 1 to 3 are the same as
those of the old build, byte by byte.

## 17. Grid Paint and the pieces of a wall: works

By mouse (`17-grid-paint.jpg`). A wall over nine sectors, three pieces each, at three different heights.

- "Count wall pieces as rows" lies under a line and has no tick at first.
- With the tick, a click on the upper piece and a drag along the wall give the rows 0/1, 4/5 and 0/1 to the upper, the
  middle and the lower piece everywhere, also where the heights change (first picture).
- One Ctrl+Z takes the whole drag back (second), and Ctrl+Y brings it again (third). The tick is still there after a
  restart.
- Off again, the two rows go over the whole wall (last picture).

## 18. Fly mode: works, but the check mark in the menu cannot be seen

By mouse and keyboard.

- The button lights up when fly mode starts, by Shift+Z or by the button. It goes out with Shift+Z and with Escape.
- During the preview of a camera, Shift+Z and the button both end the preview and start fly mode, and W moves the
  camera. The same while a flyby sequence plays: the timeline stops and goes back to 0.
- "Draw horizon" with a horizon that reaches 9,661 units from its origin: closed in six directions of the camera. The
  old build shows the black hole (`18-horizon.jpg`, new above, old below).

**Small fault: the check mark of "Toggle fly mode" can never be seen, and the button cannot end fly mode.** While it is
on, the mouse is hidden and held in the 3D view, and Alt does not open the menu bar. A click on the place of the button
or of the menu does nothing. When the View menu is opened without the mouse (through the accessibility interface), this
ends fly mode, and the entry has no check mark. The change list names the check mark, and the checks name the button as
a way out.

## 19. Repairs that change a compiled level: all seven work

Seen in the game, one small level for each repair, compiled with the new and the old build. Wherever the old build was
played too, it shows the old fault, so the levels really test the repairs. In the pictures "new" is on the left or
above.

| | Repair | Engine | New | Old |
| --- | --- | --- | --- | --- |
| a | pool with one lower square in the hall (row 279) | TRNG | the edge shimmers as without the square | no shimmer |
| b | room with invisible faces, red light (row 280) | TRNG | red on Lara's back 23 | 11 |
| b | the same | TombEngine | red on Lara's back 93 | 9 |
| c | two dark rooms beside two bright ones (row 278) | TRNG | stay dark | one bright corner |
| d | light of intensity 8 (row 287) | TRNG | Lara's back 55, with intensity 4 it is 52 | 45, unlit |
| e | enemy through a portal into a flipped room (row 281) | TRNG | walks 9.6 sectors to Lara | stays |
| e | the same | TombEngine | walks 9.6 sectors to Lara | not played |
| e | enemy over a pit that the flip map filled | TRNG | comes over it | runs in circles before it |
| e | the same | TombEngine | comes over it | not played |
| f | lens flare of the sun (row 285) | TombEngine | shows | missing |
| g | merged static with a glow of its own (row 286) | TombEngine | sways 16 pixels with the room | 1 |
| g | merged static with a movement of its own | TombEngine | keeps its 27 to 30 pixels | 13 to 15, that of the room |

Pictures: `19-a-pool.jpg` (from above: new, new without the lower square, old; on the right what changes over 24
pictures), `19-b-invisible-room.jpg` (TombEngine), `19-b-d-lara.jpg` (TRNG, from the left: b new, b old, intensity 4
new, intensity 8 new, intensity 8 old), `19-c-dark-rooms.jpg`, `19-f-sun.jpg` and `19-g-merged-static.jpg` (from the
left: plain, glow, movement).

To know, about f: TombEngine 2.0.2 does not ask for the room of the camera. It looks for a room at a point between the
camera and the sun, at most about 22 sectors away, and finds only rooms with "Wind" or water. So the repair shows in a
room beside the horizon that has "Wind" on. A long room without "Wind" has no lens flare with the new build either.

To know, about b: TombEngine refuses a level in which no face at all is visible ("Level has no textured room geometry")
and goes back to the title. Tomb Editor compiles such a level without a message. The test level has a second room.

## 20. Models of other programs: works with Blender, 3ds Max skipped

Blender 4.5.18; 3ds Max is not installed. A figure of 15 bones with a walk of 21 frames as FBX and as Collada, its parts
as single meshes, and a cube.

- The importers of 2.0.2 and of this version read the same out of every file: vertices, normals, texture places,
  weights and all angles.
- By hand in WadTool 2.0.2 and in the new one: parts put into the skeleton editor, both animations imported, saved. The
  two wads have the same bones, meshes and frames; the largest difference of an angle is 0.0000 degrees.
- **A cube with hard edges keeps them in the game** (TombEngine, #1080): `20-cube.jpg`, right the hard cube, left the
  same cube with smooth edges for comparison.

Known or old, the same in 2.0.2:

- With the preset "Normal scale to TR scale", the FBX of Blender comes in inside out. "3ds Max FBX" with the scale 1024
  is right.
- A Collada animation that starts at frame 1, as Blender does by itself, gets an empty first frame and one frame with
  doubled angles. Started at frame 0 it is right.

Better than 2.0.2: an FBX whose meshes have the same names as their bones came in without any movement there, and moves
now.

## 21. All tests once: as announced; 34 more fail because of the scale of the screen

Test. Release build, every test project once with `TOMBEDITOR_VK_VALIDATION=1`, at most four test programs side by side,
16 minutes. **14,880 tests: 14,802 passed, 62 failed, 16 were not run or ended inconclusive.**

| Failed | What they are | Alone afterward |
| --- | --- | --- |
| 5 | the five recorded levels of point 21, exactly those | measured twice, the same values |
| 34 | tests that need 100 percent: 32 in `DarkUI.WPF.Tests`, 1 in `TombLib.Tests`, 1 in `WadTool.Tests` | see below |
| 21 | tests that need the keyboard, disturbed by the test programs beside them | all pass |
| 2 | `HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, both cases), known since run 7 | fail again |

- `DevelopOutputTests`: all 10 pass.
- Inconclusive: the six tests of `Edges`, `Effects` and `Lights`, as announced. The other ten need another system, a
  switch, a right that is missing here, or a file that the virus scanner refused (package "trng" of TombIDE).
- **The new files are in `goldens/new/` (six), the measured ones of the changed levels in `goldens/changed/` (five).**
  Recording them wrote the same values for the five changed levels. Afterward every change in the `Goldens` folders was
  undone; `git status` of the checkout is empty.

About the 34 (a fault of the test setup, not of the programs): the screen stood at 125 percent.
`Tests/Shared/UnscaledWpfTestProcess.cs` should make every WPF test program unaware of the scale. It does not work here:
measured from outside, the program is unaware for about the first second and "system aware" from then on.
`TheHost_RendersAt96Dpi` passes when `TemplatePixelTests` runs alone, and fails in the run of the whole project. The
commit `a24e8cf15` of 2026-12-25 fails the same way on this screen. With `__COMPAT_LAYER=DPIUNAWARE`
set for the test program, all 756 tests of `DarkUI.WPF.Tests` pass, and the two others too.

Not done: the comparison of the shaders (step 2 of "How to run the checks"), which point 21 does not ask for.
