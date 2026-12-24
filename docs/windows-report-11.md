# Windows report, run 11

Blockers: none. One point fails: a room sprite in a TR3X level is not in the compiled file, and the build does not say
so (item 6.2). This is row 16 of `docs/engine-corrections.md`, which is still open. The move timer of a camera does
matter in TR4 (item 5.4), which answers the open question of row 15.

Eleventh run on the same Windows laptop, on 2026-12-24: the section "Run 11" of `docs/windows-checks.md`, parts A to
D. The numbers of the sections below are the numbers of the points. Run 10 is in `docs/windows-report-10.md`. Nothing
was fixed.

"New" is `claude/fixes`, "old" is `Nickelony/NEW-WPF`. "Seen in the game" means that the level was played with real
key presses and that the pictures of the game were looked at. The pictures are in `docs/windows-report-11/`; where a
picture has two rows, the upper one is the new build and the lower one the old build, unless the text says something
else.

## Summary

| Point | Result | How it was checked |
| --- | --- | --- |
| 1, all tests | 17 of 13,653 failed; 2 of them fail every time, as before | tests |
| 2, ten saves in OneDrive and on a share | works | saved for real, folders looked at |
| 3a, TRNG, "Present inventory item" | works | seen in the game |
| 3b, TRNG, timer -5 and code bits | works | seen in the game |
| 3c, TRNG, action 45 on the last sequence | works | seen in the game |
| 3d, TRNG, flip effect 56 on range 2 | works | seen in the game |
| 3e, TRNG, scrolling range on additive faces | works | seen in the game |
| 3f, TRNG, condition 34 on a static mesh | works | seen in the game |
| 3g, TRNG, 130 parts of a group tool | works; found beside it: black parts at the edge of the picture | seen in the game |
| 4, ghost blocks, points 5 to 9, TombEngine | works, all five | seen in the game |
| 4, ghost blocks, points 5 to 9, TRNG | works, all five | seen in the game |
| 5a, TR1, antitrigger and antipad | TR1X works; TR1 not tested, only files | TR1X seen in the game |
| 5b, TR3, two flip maps | works | seen in the game (tomb3 2.0.2.0) |
| 5c, TR4, flyby in sequence 7 and 8 | 7 works; "8 does not play" is **not confirmed** | seen in the game |
| 5d, TR4, move timer of two cameras | answered: 0 jumps, 10 slides, so TR4 uses the timer | seen in the game |
| 5e, TR5, finish trigger 3 and secret | not tested in a game; the files are the same | files only |
| 5f, room of 32 by 32 | works | seen in the game, TR4 and TombEngine |
| 6a, TR3X, 257 rooms | works | seen in the game |
| 6b, TR3X, room sprite | **fails** | seen in the game, and files |
| 7a, TombEngine, arches | works | seen in the game |
| 7b, TombEngine, custom bump map | works | seen in the game |
| 8, play the levels of B | done, see 3 to 7 | seen in the game |
| 9, ghost blocks, points 1 to 4 | works, all four; one text is wrong | mouse and keyboard |
| 10, undo with a real mouse | works | mouse and keyboard |
| 11, ramp and pyramid | works, bowl and terrain too | mouse, pictures compared |
| 12, locked room | works | mouse and keyboard |
| 13, SoundTool on the second monitor | works, with 100 and 125 percent | mouse and keyboard |
| 14, `claude/texture-packing` | works: both files are the same, byte by byte | files only |
| 15, `claude/animation-editor` | works | mouse and keyboard |

Found, new or in a text of the new build:

- **TR3X: a room sprite is lost without a warning** (item 6.2, known as row 16).
- **TR4 uses the move timer of a camera, but the editor and the agent commands say that it does not** (item 5.4).
- "Add ghost blocks to selected area" over a full wall says that there already is one (item 9.3).
- `TextListPanelTests.TheDropDown_HasTheSizeOfAListThatMakesEveryEntry_AndKeepsIt` fails now and then, also alone
  (item 1.3).
- A flyby in sequence 8 plays in TR4 without a visible fault, so the new warning may say too much (item 5.3).
- A TR3 level with a wad does not have the same file in both builds; only the texture pages differ, and the game looks
  the same (item 5.2).

Found, the same in the old build:

- **TRNG: parts of an animated picture are black when a frame ends at the lower edge of the picture** (item 3.8).
- **The room box of Room Options stays empty** after a TombEngine level was opened while a TRNG level was open (item
  9.5).
- **A room that is copied in the 2D map with Ctrl+drag lands short of the pointer** (item 10.4).

For the owner: section 16.

## Machine, commits and games

- The laptop of runs 9 and 10. Primary monitor 1920x1080 at 100 percent, second monitor 1920x1080 at 125 percent, to
  the left of it.
- `claude/fixes` at `7069d3b1b`: 0 errors, 421 warnings. `Nickelony/NEW-WPF` at `d730a326d`: 0 errors, 305 warnings.
  `claude/texture-packing` at `cf6457bf3`: 0 errors, 307 warnings. `claude/animation-editor` at `225e177a1`, only
  WadTool: 0 errors, 170 warnings. All are Release, x64, each in a clean folder of its own. Both upper branches
  contain `7069d3b1b`.
- While the run was going on, `2afccae48` came to `claude/fixes` (undo in the string table). It is not tested here.
- Games: TRNG 1.3.0.7 with the tomb4.exe of its package; the tomb4.exe of the old level editor for TR4; TRX 1.12 for
  TR1X and TR3X; tomb3 2.0.2.0 for TR3, which is a changed engine; TombEngine. **Not on this laptop: the original TR1,
  and any engine for TR5.** Nothing was downloaded.
- All levels are new and lie in folders of their own. They were made with the agent commands of the new build and
  compiled by both builds from the same project file. The expected results were written down before the first of them
  was compiled. The games ran in copies.
- In the copy of the TRNG package `Plugin_FlexiblePatcher.dll` was renamed: tomb4.exe stopped at the start with
  "failed the attaching!". The untouched package of run 9 does the same today, so this is not from the branch.

## 1. All tests

1.1. One run of all test projects with `TOMBEDITOR_VK_VALIDATION=1`, 14.7 minutes: 13,663 tests, 13,636 passed, 17
failed, 10 skipped.

| Tests to look at | Result |
| --- | --- |
| `LevelRendererTests`, with validation | 65 passed |
| `LevelViewportTests`, with validation | 43 passed |
| `WadSampleSizeTests` | 8 passed |
| `ClassicCompiledOutputGoldenTests` | 32 passed |
| `TheFileWithTexturesCompressedByDirectXTexIsWhatTheWindowsGoldenSays` | passed |
| Safe saving: `SafeFileWriterTests`, `LevelFileReplacementTests`, `HeldFileReplaceRetryTests` | 8, 9 and 6 passed, none skipped |
| `EngineAnswersTests` of Tomb Editor, WadTool, SoundTool and TombIDE | all passed |

1.2. Fail every time, also three times alone, as in runs 7, 9 and 10:
`TextRendererTests.HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, False) and (16, True).

1.3. `TextListPanelTests.TheDropDown_HasTheSizeOfAListThatMakesEveryEntry_AndKeepsIt` failed with two entries in the
full run, with one other entry in the first and in the third run alone, and not in the second. The message is an
`ArgumentNullException` in the helper `ShownList.Press`: `PresentationSource.FromVisual` gives nothing, so the list
was closed already when the key was sent. This looks like the test and not like the list.

1.4. Thirteen tests of Tomb Editor failed in the full run. Alone, 4 of these 31 cases failed in the first run and none
in the second and third. They send the mouse or the keyboard to a real window:

- `NodeEditorViewTests`, four tests of the wheel
- `PickedTexturePartTests`, "A new rectangle" and "A corner that is dragged", twice each
- `ImportedGeometryListTests`, Name, Path and Status
- `Panel2DGridTests.EveryRightClickGoesToTheNextTriggerHoweverFastItComes`
- `TombLibWpfViewTests.AClickOnAScrollBarOfATextureMap_DoesNotReachTheMap`

1.5. Skipped, as in run 10: the shipped TRNG package, because the virus scanner refuses one of its files; a test that
needs the right to make symbolic links; the others need another system or a setting.

## 2. Ten saves each

Works. OneDrive and the real-time protection of Microsoft Defender were on. The share was `\\127.0.0.1\C$`, the
network path of this laptop to itself. Every save came after a change.

| File | OneDrive | Share |
| --- | --- | --- |
| Level | 0.23 to 0.43 s | 0.25 to 0.27 s |
| Wad, 62 MB | 0.23 to 0.41 s | 0.24 to 0.27 s |
| Sound catalog, by hand in SoundTool | 0.23 to 0.27 s | 0.24 to 0.26 s |

No save gave an error, the last change was in the file, and nothing was left beside the files.

## 3. TRNG

All seen in the game, new and old build.

3.1. **"Present inventory item": works.** Lara starts on door A's condition with an item that she has; the next sector
has the same condition for door B with an item that she does not have. New: A is open at the start, B stays shut. Old:
both stay shut. Two bytes of the files differ. `3-1-door-condition.jpg`

3.2. **Timer -5 with code bits: works.** Lara starts on the trigger with the bits 1 to 3; the trigger with the bits 4
and 5 is two sectors further. New: the door stays shut on the first one, and it opens about 5 seconds after she left
the second one. While she stands on the second one the count starts again and again, as in TR4. Old: the first trigger
alone opens it. Two bytes differ. `3-2-code-bits.jpg`; `3-2-code-bits-second-trigger.jpg`, new build

The timer -5 was typed in the trigger window. The agent commands take only 0 to 255 for it in TRNG, so they cannot
build this level alone.

3.3. **Action 45 on the last sequence: works.** New: the view of sequence 1 comes at once. Old: another view comes,
because it counts the camera over the whole level. One byte differs. `3-3-flyby.jpg`

3.4. **Flip effect 56 on range 2: works.** Range 1 are letters, on a wall and on an additive face, range 2 are digits.
New: the digits stand still and all letters go on. Old: both go on. Seven bytes differ. `3-4-flip-effect-56.jpg`

3.5. **Scrolling range only on additive faces: works.** New: it scrolls. Old: it stands still. `3-5-scrolling.jpg`

3.6. **Condition 34 on a static mesh: works.** The static has the script ID 0 and the timed door A is item 0; the
condition opens door B. New: B opens when Lara runs into the static, and A shuts 10 seconds after she left its
trigger. Old: B stays shut, and A stays open because its timer is set again. Four bytes differ. `3-6-condition-34.jpg`

3.7. **16 frames in 130 parts: works.** All parts change together, four times a second. In this level the old build
looks the same in the game, but its build warns: "130 animated texture sequences, but TRNG has settings for 40 only".
`3-7-frames.jpg`

3.8. **Found, in both builds and in `claude/texture-packing`: two of the 130 parts are black in the frames 12 to 15.**
These are the frames in the last row of the picture. In the compiled file their object textures (1961 to 1964 and 1977
to 1980) lie on a tile that has the right color only in its first row of pixels; the rest is empty. It can be seen in
the last two pictures of `3-7-frames.jpg`, left of Lara. To repeat:

1. Make a picture of 640x832 with 4x4 frames of 160x208, so that the last row ends exactly at the lower edge.
2. Make an animation set of the 16 frames at 4 frames per second.
3. Stretch the first frame over a floor of 10 by 13 sectors with a group tool.
4. Compile for TRNG and play.

With a picture of 704x896, which has free space to the right and below, no part is black.

## 4. Ghost blocks on diagonal walls, points 5 to 9

All seen in the game, in TombEngine and in TRNG, with both builds. In TombEngine a small script also wrote down the
places of Lara and of the dogs. The old build fails in every one of these points.

4.5. **Offsets in front of a diagonal wall: works.**

- Floor up one click: Lara stands one click higher and does not go into the wall. Old: on the drawn floor.
  `4-5-raised-tombengine.jpg`, `4-5-raised-trng.jpg`
- Floor tilted: she slides down. Old: she stands level. third row of `4-6-tilted-trng.jpg`
- Ceiling down: she bumps her head and comes down after about 0.4 seconds. Old: she goes on up through it.

4.6. **Diagonal step over a floor portal: works.** Lara stands on the raised half and falls through the open half into
the room below. Old: she stands on air over the open half. `4-6-hole-tombengine.jpg`; TRNG in the first two rows of
`4-6-tilted-trng.jpg`, where new is at the left and old at the right

4.7. **Strip of ghost blocks across a room: works.** The dog walks over the strip and bites Lara. Old: it stays on the
far side. `4-7-strip-tombengine.jpg`, `4-7-strip-trng.jpg`

4.8. **The bridge over a pit with a floor portal: works**, with ghost blocks one click up and also with ghost blocks
of the lower room that lower its ceiling. The dog on the far side crosses the bridge and bites Lara after 4 to 8
seconds; it does not fall. The dog in the pit stays there while Lara is on the bridge, and bites her when she drops
in. Old: the dog on the far side does not come. `4-8-bridge-tombengine.jpg`, `4-8-bridge-trng.jpg`;
`4-8-pit-trng.jpg`, new build

4.9. **One corner of a raised half moved: works.** Lara stands on the slope of the raised half and falls through the
other half. Old: she stands on air there. `4-9-corner-tombengine.jpg`, `4-9-corner-trng.jpg` (new at the left, old at
the right)

## 5. TR1 to TR5

5.1. **TR1 and TR1X.** Both builds write the same file. For TR1 the new build warns: "The trigger 'Antitrigger
[Object] for Door ...' is of the type Antitrigger, but TR1 does not have it and takes it as Trigger: it turns its
target on, not off." Played in TR1X, where the build does not warn: the antitrigger shuts the left door and the
antipad the right one, which is right for TR1X. The original TR1 was **not tested**, only files. `5-1-tr1x.jpg`, new
build, in the order of time

5.2. **TR3, played with tomb3 2.0.2.0: works.** The trigger of flip map 0 flips both rooms, with both builds. The two
files are not the same: 424,434 of 2,846,679 bytes differ. All of them are in the texture pages and in the object
textures. Parts of one color with 64x16 and 32x32 pixels are not taken for the same picture any more
(`TexInfoManager.CleanUp`), so the last pages are filled in another order. Each build repeats its own file exactly.
`5-2-tr3.jpg`

5.3. **TR4, flyby.** Sequence 7 plays and gives the view back. **Sequence 8 plays as well.** In 14 pictures over 6
seconds it looks like a control level with sequence 6, and it gives the view back too. Nothing else went wrong in this
small level with one room and eight flyby cameras. The files are the same, and the new build warns: "The flyby
sequence 8 is above 7, the highest that TR4 has room for...". Whether a larger level breaks is not known.
`5-3-tr4-flyby.jpg`: the first two rows are sequence 6, the last two sequence 8.

5.4. **TR4, move timer: the view jumps with 0 and slides with 10.** Two cameras on neighbouring sectors look at a
target of their own. With 0 the second view is there at once, with 10 it moves for about 0.4 seconds. Repeated once,
the same. The files of both builds are the same. So TR4 uses the timer, as C3 of `docs/engine-checks/trng-source.md`
says, but `CameraServices.cs:59` and `:90` say "TR4 does not use the move timer of a camera", and the agent refuses to
set it. To make the level, the timer was set while the level was TR2X. `5-4-tr4-cameras.jpg`: timer 0 above, 10 below.

5.5. **TR5: only files, not tested in a game.** Both builds write the same file. The new build warns for the secret
("TR5 does nothing with it, so no secret is counted") and for the finish trigger with the number 3 ("TR5 always goes
to the next level of the script").

5.6. **A room of 32 by 32: works.** In TR4 (same file in both builds) the north and the east wall were looked at. In
TombEngine the north, the east and the south wall were looked at, and the north wall stopped Lara. The old build still
warns that the room "is very big!". `5-6-large-room.jpg`, TombEngine, new build

## 6. TR3X

6.1. **257 rooms: works.** The tiger under the portal to room 256 runs to Lara and bites. Old: it stays at the far
end, and the build warns 28 times "Passable floor and ceiling portals are only possible in the first 255 rooms".
`6-1-tr3x.jpg`

6.2. **A room with a sprite: fails.** The sprite is not in the file, with either build, and the game does not show it.
The build gives no warning. To repeat:

1. Make a level for TR2X with one room, and place a room sprite.
2. Change the game version to TR3X and compile. The agent commands do not place it in TR3X: "Room sprite is not
   supported in current game version."
3. The room has no sprites in the file.

The reason is `HasRoomSprites = false` in `Tr3.cs:145`. The game can do it: six sprites were written by hand into a
copy of the compiled file, and TRX 1.12 draws them in the right places. `6-2-tr3x-patched.jpg` shows this copy, the
small white marks on both sides of Lara.

## 7. TombEngine

7.1. **Imported arches: works.** One arch with sharp and one with round edges, lit by the lights of the room. New: the
front is evenly gray up to the edge of the opening, and the round one is smooth. Old: the shading runs over the front.
`7-1-arches.jpg`, the sharp one at the left

7.2. **Custom bump map: works.** The file was chosen in the window "Bumpmaps". New: the bumps are on all walls and on
the floor. Old: the build says "Error while loading custom external bump map:
$(LevelDirectory)\..\..\wads\bumpmap.png", and everything is flat. `7-2-bumps.jpg`: new, old, and the level without
the file

7.3. By the way: two batch builds of TombEngine levels at the same time in the same game folder disturb each other.
One of them ended with "Could not find file ...\NodeCatalogs\Creatures.lua". Seen with the old build.

## 9. Ghost blocks, points 1 to 4

With mouse and keyboard, in Tomb Editor and TombIDE of the new build.

9.1. **Handles: works.** On a diagonal wall there are three handles for the floor and three for the ceiling, none in
the solid half. The keys and the arrow move the corner that was picked, and all three when only the marker is picked.
Every step is one undo. No stripes from six camera angles.

9.2. **Turning the wall: works.** A second click on "Diagonal wall" takes the offsets along: 2, 2, 3 become 3, 2, 2.
One Undo gives back the wall and the offsets. In a full wall only the marker is left, with "no effect in a full wall",
and without a wall all four handles are there.

9.3. **A ghost block on a full wall: works.** "Add ghost block" and a click on the wall says "A full wall has no floor
or ceiling for a ghost block. Make it a diagonal wall first." and places nothing.

Found: "Add ghost blocks to selected area" over a full wall also places nothing, but says "No ghost blocks were added.
You already have it in specified area." There is none in it (`ObjectServices.cs:330`, one text for both reasons).

9.4. **Old levels: works.** A level with 25 rooms and 100 moved ghost blocks was saved by the old build. Tomb Editor
shows one window with the whole list, readable to the end. After saving and opening again nothing comes. TombIDE shows
the same text once, with the name of the file in front, for each of its three ways: import a level, put a folder into
the levels folder and refresh, and import a project by its .exe. A second refresh shows nothing, and Tomb Editor is
quiet for these levels afterwards. `9-4-message.png`

9.5. **Found, the same in the old build: the room box of Room Options stays empty.** Open a TRNG level, then open a
TombEngine level with Ctrl+O. The box is empty although the room is chosen and in the list, and it stays empty for
every level that is opened after that.

9.6. Good to know: with ghost blocks shown, a click on their sector in the grid of Sector Options picks the ghost
block and not the sector.

## 10. Undo with a real mouse

Works. The number is the number of undo steps; "none" also means that the list for Redo stays.

| What | Steps |
| --- | --- |
| Drag or turn an object with the gizmo | 1 |
| Click on the gizmo without moving | none |
| Ctrl+drag at the gizmo | 1 |
| 2D map: Ctrl+drag a room, drag a room | 1 each |
| 2D map: Ctrl+drag that is too short | none |
| Place an object by a click, paste an object by a click | 1 each |
| Color picker of a light, Cancel | none; the color was shown while trying |
| Color picker of a light, OK | 1 |
| Color of the room, Cancel | none |
| Animated textures: change something, go to the main window | 1 for each visit |
| The same without a change | none |

10.1. An object moves in the 3D view only with the gizmo, so "Ctrl+drag an object" was done there.

10.2. Undo and redo of the animated textures give back each visit as a whole.

10.3. Ctrl+Z in the main window closes the window of the animated textures if it is open.

10.4. **Found, the same code in the old build: the copy of a room lands short.** In the 2D map, hold Ctrl and drag a
room. With the pointer 20 and 10 sectors further, the copy was 8 and 4 sectors away with a quick drag of 5 mouse
steps, 14 and 7 with 14 steps, and 18 and 9 with 60 steps. A drag without Ctrl is exact. `Panel2DMap.Input.cs`,
`MoveRooms`: the copy starts from the place of the pointer at the moment the copy is made, not from the place where
the button was pressed.

## 11. Shape tools

Works. An area of 5 by 8 sectors with ground of different heights was chosen. With the button held, the mouse went up,
to the side, down and back, with ramp, pyramid, bowl and terrain. The ground follows, and back at the start it is as
before: none of the compared pixels differs between the pictures before and after.

## 12. Locked room in the 2D map

Works as described. The question "Can't move rooms because some rooms are locked. Unlock and continue?" comes as soon
as the room would move by one sector. After "Yes" the room has moved by this one sector, and the drag is over. The
first Undo takes back the move, the second one locks the room again. So in practice it is always about one sector.

## 13. SoundTool and its place on the screen

Works. The window was dragged with the mouse, closed with its X and started again. The numbers are pixels: left, top,
width and height.

| Where | Before closing | After starting |
| --- | --- | --- |
| First monitor, 100 percent, moved and made larger | 627, 288, 962x612 | the same, twice |
| First monitor, maximized | maximized | maximized; the smaller size and place are kept |
| Second monitor, 125 percent, to the left | -1500, 80, 1203x765 | the same |
| Second monitor, made larger there | -1500, 80, 1303x825 | the same |
| Second monitor, maximized there | maximized | maximized there; the smaller size and place are kept |
| Back on the first monitor | 460, 106, 1042x660 | the same |
| On the second monitor once more | -1375, 181, 1303x825 | the same |

A window that was not whole on one screen is moved onto it, with the same size. The code does this on purpose
(`FitToScreens`):

- The lower edge was behind the task bar of the second monitor: it opens 56 pixels higher, just above the task bar.
- It lay across both monitors: it opens whole on the monitor that had the larger part.
- The saved place was outside of the screens (left at -1500 and at 2500 with only one monitor on): it opens whole on
  the screen.

Other scales than 100 and 125 percent were not tried.

## 14. `claude/texture-packing`

Works. A copy of the owner's large TRNG level (project file of 3.3 MB, folder with 2,802 files) was built twice with
`cf6457bf3` and twice with `7069d3b1b`, 18 to 20 seconds each. All four files have 46,868,844 bytes and the same
SHA-256, which starts with `67319C31`. The project file did not change. The level was not played.

## 15. `claude/animation-editor`

Works, with `225e177a1` and a copy of a wad, Lara.

- **Chain with a blend.** RUN with STAND_IDLE as the next animation and a blend of 40 frames: the chain goes on into
  STAND_IDLE and stays there, the list follows, and the legs move over slowly. With a blend of 0 they jump.
  `15-blend.jpg`: 40 above, 0 below
- **Gizmo in a key frame.** Dragging an arrow and a ring moves and turns the pose at once, and the numbers follow. One
  Undo each gives back the old pose.
- **Menus.** Edit, Animations with Batch and Fix, Frames, Rendering, View, and the menu of the timeline open whole. No
  error in the log.

## 16. For the owner

What could not be done here:

1. **The original TR1 (point 5a).** Only if you have the game: a level for TR1 with an open door, a sector with an
   antitrigger and one with an antipad for it. The antitrigger should leave the door open, the antipad should shut it.
2. **TR5 (point 5e).** Only if you have an engine for it: three levels, a finish trigger with the number 3 and a
   secret trigger in the first one. You should come to the second level, and the secret should not count.
