# Windows report, run 7

Blockers: none.

Seventh run on the same Windows laptop, on 2026-12-22: the section "Run 7: the fixes of run 6" of
`docs/windows-checks.md`, in the order asked for: step 33 first, then steps 1 to 4 and 15 to 18, then the rest. The
numbers of the sections below are the numbers of the steps. Run 6 is in `docs/windows-report-6.md`.

## Summary

Most of run 7 passes: steps 1, 6, 8, 9, 11, 12, 14 to 23, 25, 28 and 32 in full. The buttons and drags of undocked
panels at 125 percent, the maximized panel after a restart, the ported pull requests, the clipboard and the publish
and import commands do what the steps say. Of the 12,526 tests that ran, 4 failed.

Found; new, meant to be fixed by these changes, or not compared with the build before the fixes:

- **Thin small text in the 3D view is hard to read**, much more than "a little lighter" (item 13.2). New.
- **Animation editor: sounds and state changes do not follow** when key frames are inserted, deleted, pasted or
  interpolated. The change list says they do, and the agent commands do it (item 24.2).
- **`HorizontalEdgesOfHintedGlyphsLandOnPixelRows` fails every time** for two of its cases (item 33.1).
- **Search for `1` in the list of rooms with Enter ten times** stops at the second hit, and Escape then makes a room
  (item 10.2). The stepping is new and incomplete; the room made by Escape is as before.
- **The main windows of Tomb Editor and WadTool still lose height** above 880 pixels when the pointer is on the 125
  percent monitor at the start (items 4.1 and 5.1).
- **"Launch Game" starts while the engine is being replaced** (item 29.3).
- **`levels.removeScript` on TRNG changes "EMPTY STRING SLOT 01" to "EMPTY STRING SLOT 1"** (item 30.2).
- **Faces can be white after the first save of a new level** (item 34.1).
- The top rows of a maximized document window do not drag it (item 2.2).
- Skeleton editor: Ctrl+Up and Ctrl+Down do nothing in the mesh tree (item 26.3).
- Four tests of `TombIDE.ScriptingStudio.Tests` still fail now and then when several test processes run (item 7.2).

Found, the same in the build before the fixes:

- A panel on the 125 percent monitor comes back at the wrong place (item 3.2).
- The room box is empty although a room is selected (item 10.3).
- Static editor: a light picked in the list cannot be edited at once (item 26.5).
- The main preview of WadTool shows no shades and no lights of a static (item 27.2).
- A message box with only OK does not close with Enter (item 34.2).

Not run, for the owner: section 35.

## Machine and commit

- The machine of run 6. Primary monitor at 100 percent, second at 125 percent, to the left of it.
- Commit tested: `fb8b9b412` ("Hold the stored count of logs with a test, and correct the texts about the event set
  editor"), from `claude/optimistic-cray-u36w42`, built into clean output folders. `Tomb Editor.slnx` x64: Debug 0
  errors, 421 warnings; Release 0 errors, 417 warnings.
- "The build before the fixes" is the Debug build of `3e728c2fc`.
- Vulkan. Mouse and keys were sent by a script. The hand checks ran in the Debug build, the tests in the Release
  build.

## 1. Undocked panels

Passed. Tomb Editor, Triggers panel, at 100 and at 125 percent, normal and maximized, and once more after moving it
from 100 to 125 and back twice:

- Menu, maximize, restore and close work with one click each.
- The title bar drags from its first to its last row below the resize border (window rows 5 to 22 at 100 percent, 7 to
  28 at 125), and the row below it does not. Maximized, screen rows 0 to 22 and 0 to 29 drag.
- All edges and corners resize.

## 2. The other undocked windows

2.1. Passed: the Transform panel of the animation editor (WadTool), the File Explorer panel and an undocked script tab
(TombIDE), all at 125 percent, and the 2D map popped out of Tomb Editor.

2.2. Found: **a maximized document window (2D map, script tab) does not drag by its top 4 screen rows at 125
percent.** Rows 0 to 3 of the screen are still resize border there; from row 4 on it drags. A pointer pushed against
the top of the screen lands on row 0. At 100 percent it is the top 2 rows (2D map). Undocked panels do not have this.

2.3. Seen, the same in the build before the fixes: the 2D map popped out has only a maximize button, and its top right
corner cannot be used to resize, because the button covers it.

2.4. Seen: an undocked panel can open taller than the second monitor, with its lower edge below the screen (File
Explorer 413x1036 pixels at y 296, on a monitor of 1080). The first start of TombIDE on that monitor puts the main
window 30 pixels below the screen too (1600x1000 at y 110).

## 3. A panel that was maximized at the end

3.1. Passed: a panel that was maximized by the button or by a drag to the top edge is maximized again after the
restart, on its monitor, and restore gives it the size it had. This was the fault of run 6, item 2.5.

3.2. Found: **a panel on the 125 percent monitor comes back at the wrong place when the program starts with the
pointer on the 100 percent monitor.** The size is right; left and top are divided by 1.25.

| Panel on the 125 percent monitor | Saved place | Pointer at the start | Place after the restart |
| --- | --- | --- | --- |
| Tomb Editor, moved there with Win+Shift+Left | -1210,210 | on 100 | -968,168 (3 of 3) |
| Tomb Editor | -1390,160 | on 125 | -1390,160 |
| TombIDE, maximized, then restored | -1396,209 | on 100 | -1117,167 |
| TombIDE, never maximized | -1375,385 | on 100 | -1100,308 |

It goes on at every start, so the panel wanders toward the primary monitor. Only a stored left edge of -1300 units was
right in both cases. The build before the fixes does the same.

3.3. Win+Shift+Right from 125 to 100 and the restart after it: passed. Not tried: the case with both monitors at 100
percent, see section 35.

## 4. The size of the main window of Tomb Editor

4.1. Found: **a window higher than 880 pixels on the 100 percent monitor still loses height when the pointer is on the
125 percent monitor at the start.** 1600x940 at 100,40 opens as 1600x880 (3 of 3), and 880 is saved from then on. 880
is the height of the second monitor in its units (1080 / 1.25) plus 16. The width stays, and 1600x860 stays. With the
pointer on the 100 percent monitor 1600x940 is kept.

| Saved | Pointer | Opened |
| --- | --- | --- |
| 1600x940 at 100,40 | on 100 | 1600x940 at 100,40 |
| 1600x940 at 100,40 | on 125 | 1600x880 at 100,40 |
| 1600x860 at 100,40 | on 125 | 1600x860 at 100,40 |
| 1300x1000 at 100,40 | on 100 | 1300x1000 at 100,32, moved up to fit |
| 1875x1075 pixels on the 125 percent monitor | on 100 | 1875x1020 on the 125 percent monitor, fitted to it |
| maximized on 100, normal 1600x940 | on 125 | maximized on 100; restore gives 1600x880 |
| 1800x1010 at 40,10 | on 125 | 1800x880 at 40,10 |
| half on each monitor | on 100 | whole on the 100 percent monitor |
| half on each monitor | on 125 | whole on the 125 percent monitor |

4.2. Passed: the window has one place from the first moment it is visible, without a jump.

4.3. Passed: a window of 1200x720 pixels at -1800,60 on the 125 percent monitor opens at that place with that size,
with the pointer on 100 (2 of 2) and on 125.

## 5. The size of the main window of the other tools

5.1. Found: WadTool has the same fault: 1600x940 on the 100 percent monitor opens as 1600x880 with the pointer on the
125 percent monitor.

5.2. Passed: SoundTool and TombIDE keep 1600x940 with the pointer on either monitor.

## 6. A dialog over the main window

Passed with the options of Tomb Editor. 663x523 at 100 percent became 829x654 pixels at 125 percent and 663x523 again
on the way back. It stood the same number of pixels from the corner of the main window each time. A dialog that would
reach below the screen is moved up.

## 7. The tests of the Scripting Studio

7.1. `TreeSearchBoxTests` passed 10 of 10. `ScriptCatalogViewTests` passed 9 of 10; in run 9
`CtrlPageDownInACellOfTheGrid_KeepsTheFocusInTheGrid_SoThatTheNextKeySwitchesTheCategoryToo` failed with "Press 2: the
focus is in the grid when it has its new rows". Two of the ten ran at a time.

7.2. The whole project three times, with up to four test processes side by side to save time: run 2 had no failure,
runs 1 and 3 had these:

| Run | Test | Message |
| --- | --- | --- |
| 1 | `ExplorerOperationsTests.ANewFileOfTheExplorer_StartsWithTheHeaderComment_AndAFileOfNoLanguageStaysEmpty` | The undo of a create removes a file that holds only its header. |
| 1 | `AccessibilityTests.ThePaneCommands_MoveTheFocusIntoThePaneTheyShow_AndAHiddenPaneIsTheOneThatTakesIt` | The keyboard focus is inside the pane explorer. |
| 3 | `FinishingRulesTests.WithTheFilesClosed_TheyAreSavedAndClosed_AndTheActiveTabStays` (Tomb Engine) | Levels\MyLevel.lua is closed: a document that nobody shows is not kept. |

These three and the one of 7.1 passed 5 of 5 when they ran alone. So the load or the focus of the other processes may
be the reason; one process at a time for the whole project was not tried.

7.3. Passed: the four `CtrlPageDown` tests with Shift held down, 5 of 5.

7.4. Passed by hand: Ctrl+PageDown and Ctrl+PageUp switch the category of the Script Catalog from the grid and from
the search box, and the focus stays. Ctrl+F in the Outline goes to its filter box.

## 8. The tests of the fixes

Passed: 11 tests in DarkUI.WPF.Tests, 8 in TombLib.Tests, 28 in TombLib.Workbench.Tests.

## 9. The options of TombIDE in a small window

Passed at 560x420: the AI agents page scrolls to its last row ("Use recommended choices") with the wheel, folded and
unfolded. The pages for the shortcuts and the theme fill the window with one scroll bar; the preview of the theme has
its own small one.

## 10. The list of rooms

10.1. Passed: after room 0 is deleted, its slot is listed as "0: --- Empty room ---", and room 1 is selected. Picking
the empty slot makes a room there. Searching for "tow" with Enter selects "Tower". A search without a hit, closed with
Escape or by a click elsewhere, makes no room.

10.2. **Failed: searching for `1` with Enter pressed ten times.** The level had slot 0 empty and the rooms "Cave 1",
"Tower 1", "Lake 1" and "Hall".

| Key | List | Selected room | Focus |
| --- | --- | --- | --- |
| Enter 1 | open | Cave 1 | the search box |
| Enter 2 | open | Tower 1 | the entry of the list |
| Enter 3 | open | Tower 1 | the entry of the list |
| Enter 4 | closed | Tower 1 | the room box |
| Enter 5 to 10 | closed | Tower 1 | the room box |
| Escape | closed | **"Room 0", made in the empty slot** | |

- "Lake 1" is never reached, because the second Enter moves the focus from the search box to the list. The button
  beside the search box steps correctly (1, 2, 3, 1, 2).
- The Escape after the closed list made a room in slot 0 in 4 of 4 tries. Without that Escape, or with a click
  elsewhere, no room is made.
- While the focus is on the room box after that, the shortcuts of the editor do nothing (F1, F2, F3, Shift+F5) until
  another place is clicked. After a list that was closed with Escape they work.
- The build before the fixes does not step at all here, and has the other two faults as well.

10.3. Found, the same in the build before the fixes: **the room box is empty although a room is selected**, whenever
the text of the selected entry changes:

- after renaming the selected room with the pencil,
- after opening a level while a room other than room 0 is selected,
- after starting with a level whose room 0 is not called "Room 0".

The status bar and the rest of the panel are right, and picking any room fills the box again. `RoomListItem` is a
record, so an entry with a new text is not equal to the selected one; that would explain it, but was not proved.

## 11. Sounds without a sample folder, untextured faces

Passed. The build window of a new Tomb Engine level says: "316 of the 316 selected sounds are left out of the level,
because none of their samples were found: #0 TR4_Lara_Footsteps, [...] and 306 more. Check the sound sample folders in
the level settings." The level was built. `level.check` found nothing in the textured room, and after a floor corner
of sector (8, 8) was raised by 256 it named its two new faces, `wall_PositiveZ_QA` and `wall_NegativeX_QA`.

## 12. The output without ImageSharp

Passed: the four tools start, `runtimes\win-x64\native\libSkiaSharp.dll` is there, and no `SixLabors*.dll`.

## 13. Text in the 3D view

13.1. Passed with the default font at 100 and 125 percent: room name, object label and status text are sharp. A room
name with Chinese, Japanese, Korean and Cyrillic characters has no boxes, also with the small font below.

13.2. Found: **thin small text is hard to read, much more than "a little lighter".** With `Segoe UI Light` without
bold the letters nearly vanish in the dark bar at 100 percent; in the build before the fixes the same setting is easy
to read. Measured in the status text, the mean of the 60 brightest pixels and the bar behind them:

| Font, not bold | Now | Before the fixes |
| --- | --- | --- |
| Segoe UI Light, 11 | 87 on 59 | 149 on 36 |
| Segoe UI Light, 13 | 98 on 60 | not measured |
| Segoe UI Light, 16 | 105 on 58 | 174 on 36 |
| Segoe UI, 11 | 124 on 59 | not measured |
| Segoe UI bold, 16 (default) | 255 on 58 | not measured |

The letters now have colored edges, the bar behind them is lighter, and the Chinese and Korean characters are brighter
than the Latin ones beside them.

## 14. Export of textures and sprites

Passed in the mesh editor and in the sprite sequence editor: the types offered are PNG, BMP and JPG. All six files
open in another program with the right size, and the BMP has the same pixels as the PNG. Names that end in `.gif` or
`.dds` give the error "Images cannot be saved as .gif files. Save the image as a PNG, BMP or JPEG file instead." and
no file; files of those names that were there before stay as they are, also after "Replace". A GIF loads as a level
texture and is drawn.

Seen: the sprite editor shows the error with its stack trace, the mesh editor without.

## 15. Copy and paste of objects

Passed: a flyby camera gets the same sequence and the next number; two flyby cameras and a static mesh are pasted
together, and one undo removes them; the same into another level in the same window, into a second editor window, and
after the first window was closed. A raised sector area can be copied and undone.

Seen: rooms that were pasted in the 2D map cannot be undone (the undo button is grey).

## 16. Several objects in the list "Objects in Room"

Passed: Ctrl and Shift select rows, all of them are red in the 3D view, Ctrl and the arrow keys move all three, Delete
asks once, and one undo brings all back (only the last one is selected then). Ctrl+click in the 3D view selects both
rows.

## 17. Deleting

Passed: the right click on a light deletes that light and not the selected one, whose values stay in the lighting
panel. Delete two objects, undo, select both, redo: nothing is selected, no error.

## 18. Several ghost blocks

Passed: Ctrl+C and Ctrl+X on two ghost blocks say "Several ghost blocks cannot be copied or cut at once. Select one of
them.", and both stay. One ghost block can be copied and cut.

## 19. Sectors beside a portal (#1195)

Passed with a wall portal and a floor portal: the wall of the other room is there at once after the paste, and undo
and redo restore both rooms. A block was pasted beside the floor portal and on it. Pictures of both rooms from four
sides are the same right after the paste and after saving and opening the level again.

## 20. Animated textures with the group tools (#1124)

Passed. An animated texture of four frames on three walls: the group tool over four faces, the 2x2 tool over two, the
brush on one.

- TR4: compiled. The level holds seven sequences of four frames, and each part keeps its own part of the picture in
  all four frames.
- Tomb Engine: compiled and looked at in the game (engine 2.0.2.0). In nine pictures over 1.6 seconds all parts of the
  three walls show the same frame each time.

## 21. Hard vertex color edges (#1197)

Passed. A red and a blue square that share an edge, lit by their vertex colors: the compiled TR4 level holds a red and
a blue vertex at both ends of the edge, so nothing blends.

## 22. "Copy internal name" (#1332)

Passed: "Render wake" gives `VehicleWakeEnable` in Tomb Editor and in WadTool. A grey row of Tomb Editor ("Render
mist" of a speedboat with OCB 1) gives `VehicleMist`. WadTool has no grey rows, because they come from the OCB.

## 23. Stepping through flyby cameras (#1308)

Passed. The two buttons fit for Tomb Engine and TR3, "Previous" is grey at the first camera and "Next" at the last.
Two changed cameras are one undo step. After another sequence, another field of view, Next, Previous and Cancel, the
level, the timeline and the title are as before.

## 24. The edits of the animation editor

Animation 217 of Lara: frame rate 2, 11 key frames, end frame 20, two sounds at frame 8, state changes for the frames
0-2, 4-5 and 8-20. The animation was exported after each edit, after its undo and after its redo.

24.1. Passed: undo and redo restore every edit exactly, and the end frame is right each time. Both resamples, mirror
and split are right, except for the state changes of "resample x2".

24.2. Found: **sounds and state changes stay at their old frames although the key frames move.**

| Edit | Key frames, end frame | Sounds, before 8 | State changes |
| --- | --- | --- | --- |
| Insert after key frame 2 | 12, 22 | 8 | not moved |
| Delete key frame 2 | 10, 18 | 8 | not moved |
| Delete key frames 3 and 4 | 9, 16 | 8 | not moved |
| Paste 2 over 4 | 9, 16 | 8 | not moved |
| Interpolate 2 between 3 and 4 | 13, 24 | 8 | not moved |
| Delete every 2nd | 5, 8 | 8 | not moved |
| Resample x2 | 21, 40 | 16, right | not moved |
| Resample to the frame rate | 21, 20 | 8, right | right |
| Reverse | 11, 20 | 12, right | not moved |

A state change can then name frames behind the end frame. The agent commands move both (`WadKeyFrameEdits.With`), and
`docs/change-list.md` says for the editor "End frame, state changes and sounds follow the frames". Not tried in the
build before the fixes.

24.3. Seen: "Delete every nth" with 2 removes the first and the last key frame too.

24.4. Seen: after a split Undo is grey, but Redo of an earlier step stays active. It does nothing and turns grey.

## 25. Key frames at the end of an animation

Passed. Animation 42: 57 key frames became 60, the end frame went from 55 to 58, and frames 0 to 58 were played.
Animation 73: 11 became 14, and the end frame stays 8.

## 26. Animation Fixer, skeleton editor, static editor

26.1. Passed: the Animation Fixer set an end frame of 30 to 20 for an animation of 21 frames, in one undo step.

26.2. Passed: a bone added under bone 8, bone 4 moved up by the menu, bone 13 deleted, saved. In all key frames of 575
animations the 14 other bones keep their place, mesh and pose.

26.3. Found: **Ctrl+Up and Ctrl+Down, which the menu of the mesh tree shows for moving a bone, do nothing** while the
focus is in the tree (3 of 3). Ctrl+P works. Not tried in the build before the fixes.

26.4. Passed: a ball with one light that was moved and changed looks the same as in the build before the fixes. The
biggest difference inside the ball is 1 of 255.

26.5. Found, the same in the build before the fixes: **after a light is picked in the list, Intensity and Radius stay
grey at 0.00** until something else redraws the lights, such as a change of Ambient (3 of 3). Then they show the
values of the light. `OnSelectedLightChanged` in `StaticEditorWindowViewModel.cs` does not call `UpdateLightUI`.

## 27. The mesh commands of WadTool

Ran with full control, on a ball as a static. The part about the questions in Auto is in section 35.

27.1. Passed: `mesh.setFaces` with a texture shows in the preview of the main window at once, and so do its undo and
redo.

27.2. Found: **`mesh.setVertices` with a shade and `static.setLights` change nothing in that preview**, also after the
object is picked again. The data are right: `mesh.getVertices` answers the new shades, and the static editor shows the
lights and the shading. The preview of the main window draws every static without its shades; the build before the
fixes shows the same wad the same way.

## 28. Publish

Passed, with nothing asked in Auto. The plan named 397 files with 582,831,963 bytes; the zip holds those, each equal
to the file on the disk, and the `README.txt` made from `readmeText`. Logs, saves and levels are left out. The second
run is refused: "The archive [...] exists already. Set overwrite to true to replace it, or name another file."

## 29. The update of the engine

Two copies of a game were updated from Tomb Engine 1.11.1.1 to 2.0.2.0. 48,000 small files were added to make the
update last 40 seconds.

29.1. Passed: the version is the new one, and the old engine is in `_UPDATE_BACKUP\<time> from 1.11.1.1`.

29.2. Passed: while it runs, Create on an open New Level page, "Re-build Level", "Re-build All Levels" and closing the
project are refused with "Imp2 is still working on the page Update Engine. Wait until it is done, or cancel it, and
try again." F9 does nothing, because the engines that can be updated have no script build.

29.3. Found: **"Launch Game" in the title bar is not refused while the engine is being replaced.** The launcher
started, and the status bar said "Started Imp2". `ProjectActions.CanRun` and `LaunchGameAsync` do not ask whether the
project is busy. The update still finished well.

29.4. Passed with a stand-in: while a harmless program ran from the engine folder, the update was refused: "The update
cannot start. The game or another program of the project runs (GameStandIn.exe); stop it first with game.stop." The
real game was not used for this, because it takes the whole screen.

## 30. Level scripts

30.1. Passed: after `levels.addScript` and `levels.removeScript` the scripts of a TR3, a TRX and a Tomb Engine project
are the same byte for byte. `Scripts\Levels\Old_Mine.lua` of Tomb Engine stays, as the command says.

30.2. Found: **on TRNG the free string comes back with another text.** `Script.txt` is as before, but in `English.txt`
"EMPTY STRING SLOT 01" became "EMPTY STRING SLOT 1".

30.3. A TRNG level named "Compass": `levels.addScript` is refused, because the string exists ("entry: False, string:
True"). So an agent cannot register such a level. With the entry written by hand `levels.removeScript` removes only
the entry, and the inventory string stays: passed.

## 31. Opening a level in Tomb Editor

| Before the command | Answer |
| --- | --- |
| Tomb Editor closed | started, ready after 6 seconds, with the instance |
| The level is open | `alreadyOpen: true`, nothing started |
| Another level is open, nothing unsaved | the running editor takes the level, ready |
| Another level is open with unsaved work | Tomb Editor asks "Your unsaved changes will be lost. Do you want to save?"; after a minute the answer is `notReady` and says why |

All four passed. After "No" in the last case the level was open, and a second call answered ready. Switched off
agents: section 35.

## 32. Import, folders and deleted files

Passed:

- `projects.import` opened a copy of a game without its `.trproj`. `Levels_BACKUP` is the same byte for byte as the
  levels before.
- `project.setFolder` names the levels that would leave and refuses. With `allowLevelsToLeave` it does it. A script
  folder without `Script.txt` is refused for TRNG, any other script folder for Tomb Engine.
- After `game.deleteLogs` and `files.delete` the logs folder and both files are in the recycle bin. `files.delete`
  refuses `Gameflow.lua`, because the engine needs it. It belongs to the agents of the Scripting Studio, which stood on
  full control; the other commands of steps 28 to 32 ran in Auto and asked nothing.

## 33. All test projects

Release, Vulkan with its validation, the filters of the CI: 12,522 passed, 4 failed, 10 skipped, in 11.9 minutes.

| Project | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| TombIDE.ScriptingStudio.Tests | 1,223 | 1 | 2 |
| TombEditor.Tests | 2,193 | 0 | 0 |
| TombIDE.Core.Tests | 2,735 | 0 | 1 |
| TombLib.Tests | 1,387 | 0 | 0 |
| DarkUI.WPF.Tests | 642 | 0 | 0 |
| TombLib.Workbench.Tests | 482 | 1 | 0 |
| TombIDE.Tests | 349 | 0 | 0 |
| TombEditor.Core.Tests | 454 | 0 | 0 |
| WadTool.Tests | 477 | 0 | 0 |
| TombLib.Scripting.Tests | 1,433 | 0 | 1 |
| SoundTool.Tests | 147 | 0 | 0 |
| TombLib.Rendering.Graphics.Tests | 83 | 2 | 4 |
| TombLib.Scripting.Wpf.Tests | 443 | 0 | 2 |
| WadTool.Core.Tests | 32 | 0 | 0 |
| TombLib.Data.Tests | 242 | 0 | 0 |
| TombLib.Theming.Wpf.Tests | 200 | 0 | 0 |

33.1. **`TextRendererTests.HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, False) and (16, True) fail every time**
(3 of 3 alone); (23, False) passes. The first assert wants more than 8 rows for an "H" in a cell of 16 pixels. With
`Segoe UI` such a cell has an em of 12 pixels, and the "H" is 8 rows high, so the limit is off by one here. This is
calculated from the metrics of the font, not measured. The test came with `60f4d482b`; the text on the screen has no
fault from it.

33.2. Failed once in the full run, passed 3 of 3 alone:

- `OptionsTests.TheKeyboardPage_ShowsTheOneTableWithBandsAndStripes_InDarkAndLight` (TombIDE.ScriptingStudio.Tests)
- `KeyboardNavigationTests.ASearchableComboBox_OpensByTheKeyboard_AndItsSearchBoxTakesTheFocus`
  (TombLib.Workbench.Tests): expected `bet`, found nothing.

33.3. Skipped because of this machine: `TheShippedPackagesInstallAProjectThatOpens` for TRNG. The virus scanner
refused a file of the shipped TRNG package. The other nine need another system or a setting (Wayland, X11, Metal, a
symbolic link, the recycle bin and the like).

## 34. Also found

34.1. **White faces after the first save.** A new level, a texture put on all faces **while the geometry mode is
shown**, the first save, then F3: every textured face is white in the 3D view (5 of 5). `view.look` draws them right
at the same time. Texturing any face, or opening the level again, brings the textures back. It does not happen without
the save, when the level was saved before it was textured, or when the face edit mode had drawn the texture before. An
agent works in just this order. Not tried in the build before the fixes.

34.2. **A message box of TombIDE with only OK does not close with Enter or Space**; Escape closes it. Seen with two
boxes, one of them "Before launching the game, you must compile your first script using the Scripting Studio." The
same in the build before the fixes.

34.3. The shipped `TIDE\TEN\API.xml` uses the type `RotationAxis`, which nothing defines. A `Gameflow.lua` with
inventory items gets one warning "Undefined global RotationAxis" for each; the imported game had 58.

34.4. The entries of the list of animations have the name of their class as accessible name,
`WadTool.Features.Dialogs.AnimEditor.AnimListItem`. A screen reader would read that.

## 35. Not run, for the owner

- Step 3: the move of a maximized panel with Win+Shift with both monitors at 100 percent. It needs a change of the
  scale.
- Step 27: set the agents of WadTool to Auto. `wad.convertToTombEngine`, `reference.open` and `animation.export`
  should ask, `mesh.setFaces` should not. The setting belongs to the owner and stood on full control.
- Step 29: the refused update with the real game running instead of the stand-in.
- Step 31: `levels.openInTombEditor` with the agents of Tomb Editor switched off. Only the owner changes that switch.
