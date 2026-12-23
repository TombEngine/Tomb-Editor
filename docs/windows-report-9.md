# Windows report, run 9

Blockers: one. The question before deleting an imported geometry does the opposite of its answers: Yes keeps the
model, No and the X of the question delete it (item 7.2).

Ninth run on the same Windows laptop, on 2026-12-23: the section "Run 9: the engine rules, the search in lists and
what the rewrite had lost" of `docs/windows-checks.md`, in the order asked for: step 21 first, then steps 5 to 20,
then steps 1 to 4. The numbers of the sections below are the numbers of the steps. Run 7 is in
`docs/windows-report-7.md`. Nothing under "Different on purpose" in `docs/change-list.md` is counted as a fault.

## Summary

| Step | Result |
| --- | --- |
| 1 to 4, trigger window | pass; an input method was not tried |
| 5, compile and play | pass for 7 engines; TR5 compiled only |
| 6, script build | pass |
| 7, level settings | **fail**: imported geometry; the other lists pass, 150 percent not tried |
| 8 to 14, Tomb Editor | pass |
| 15 to 19, WadTool | pass |
| 20, TombIDE | pass |
| 21, all tests | **fail**: 14 of the 12,893 tests that ran; 4 of them fail every time |

"Pass" is about what the step asks for. Several steps have findings beside it.

Found; new, or not compared with `wpf_new_renderer`:

- **Imported geometry: the answers of the question before Delete are reversed** (item 7.2). In `wpf_new_renderer`
  Delete does nothing there, and no question comes.
- **`PrimitiveSizeTests.EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList` fails every time**; it passes in
  `wpf_new_renderer` (item 21.1).
- **`EngineAnswersTests.SoundToolAnswersEveryEngineQuestionAsTheTableSays` fails every time**; the expected file looks
  wrong, not the program (item 21.2). The test does not exist in `wpf_new_renderer`.
- **`EngineAnswersTests.TheEditorAnswersEveryEngineQuestionAsTheTableSays` fails now and then**, also alone (item
  21.4). It does not exist in `wpf_new_renderer` either.
- The names that a screen reader gets for some lists are names of classes (item 22.2). Not compared.

Found, the same in `wpf_new_renderer`:

- **Animation editor: numbers typed after a save are lost without a question** (item 15.3). This loses work.
- Escape in a cell of a list keeps the typed text, in Tomb Editor and WadTool (item 7.3).
- A new TR1X, TR2X or TR3X project starts with a level that does not exist, and the game does not start (item 5.3).
- The color picker marks the level as changed after Cancel (item 14.2).
- The trigger window can open in the corner of the screen (item 2.2).
- TombIDE: F7 and Ctrl+Shift+B do nothing while the side bar has the keyboard (item 22.1).
- `HorizontalEdgesOfHintedGlyphsLandOnPixelRows` fails for two cases, as in run 7 (item 21.3).

Not run, for the owner: section 23.

## Machine and commit

- The machine of run 7. Primary monitor 1920x1080 at 100 percent, second monitor at 125 percent, to the left of it.
- Commit tested: `52ed8e8bf` ("Assign a model by a double click again and keep an open function list safe from level
  changes"), from `claude/engine-rules`, built into clean output folders. `Tomb Editor.slnx` x64: Debug 0 errors, 414
  warnings; Release 0 errors, 410 warnings. The branch moved on during the run; the run stayed on this commit.
- Compared with a Release build of `wpf_new_renderer` at `c4d38c0c1` (0 errors, 413 warnings). It is called "the build
  before" below.
- **No released WinForms version is installed.** Where a step says "as in the classic editor", the old code in the
  history of the repository was read instead, and the text says so.
- Vulkan. Mouse and keys were sent by a script. The hand checks ran in the Debug build, the tests in the Release
  build. All levels, wads and projects were copies or new.

## 1. The type of a new trigger

Passed. TRNG level, one object selected in "Objects in Room", then key T:

| Object | Type at the start |
| --- | --- |
| SWITCH_TYPE1 | Switch |
| KEY_HOLE1 | Key |
| PUZZLE_HOLE1 | Key |
| BRIDGE_FLAT | Dummy |

## 2. Flipeffects 371, 54 and 78

2.1. Passed. The list of flipeffects and the Timer list of 371 (9,998 entries) are on the screen about 0.1 seconds
after the click. The wheel and the bar reach the middle and the end, and the width stays (708 and 614 pixels). 54 with
"4 seconds" and 78 with "StateId =4" have the same values after OK and opening again.

2.2. Found, the same in the build before: **the trigger window can open at 0,0 of the screen.** Its place is stored
relative to the window that it was opened from. Opened once from the floating panel "Objects in Room" and later from
the main window, it lands in the corner, on every opening. In the build before it jumps in the same way, to other
places.

## 3. Search in a closed list

3.1. Passed, in the list of flipeffects. The first letter opens the list and is in the search box. "sprite" and seven
times Enter step through the four matches and start again at the first; the window stays open. Escape leaves the
search, a second Escape closes the window. After Cancel nothing has changed.

3.2. Passed: a dead key. With the Polish layout, the dead key and then "a" give one letter in the search, neither lost
nor doubled. Not tried: an input method, because none is installed.

3.3. Passed, in the list of rooms. With four rooms, "room" and Enter go through 0, 1, 2, 3 and back to 0. Escape makes
no room in an empty slot, whether the slot was marked with the arrow keys or lay under the mouse. This was item 10.2
of run 7.

## 4. Own `.trg` plugins

Passed. A TRNG project with `Plugin_FlexiblePatcher` in the script and its `.trg` file in the folder `Plugins`:

- The plugin is in the list "Plugin / Engine" beside `Tomb_NextGeneration`. All of its 16 flipeffects, 6 actions and 5
  conditions are there, with their own lists for the timer and the object.
- After OK and opening again the plugin and all values are the same.
- The copy button gives the text of the box.

| Trigger | Script text |
| --- | --- |
| Flipeffect 9 | `$022000,9,$0000` |
| Flipeffect 16, "Show hair" | `$022000,16,$0001` |
| Flipeffect 7, parameter 2 | `$022000,7,$0002` |
| Action 2, object 0 | `$025000,0,$0002` |
| Condition 1 | `$028000,0,$0001` |

The comparison with the classic editor was made in the code only: the method that makes this text
(`ExportToScriptTrigger` in `NgParameterInfo.cs`) is the same as in the last WinForms version of the repository.

## 5. Compile and play

5.1. Passed: built with "Build level and play" and started; Lara stands and walks.

| Engine | Game |
| --- | --- |
| TR1X, TR2X, TR3X | TRX 1.12 |
| TR4 | the original `tomb4.exe` |
| TRNG | 1.3.0.7 |
| Tomb Engine | the project of run 7 |
| Classic TR3 | tomb3 2.0.2.0, level chosen in the passport |

5.2. TR5: compiled, not played, because there is no TR5 engine here. There is also no old TR5 level with packed
samples, so a new level was used. Its 188 samples are all MS-ADPCM, mono, 22,050 Hz, 4 bit, with right size fields;
4,313,144 bytes became 1,107,992.

5.3. Found, the same in the build before: **a new TR1X, TR2X or TR3X project does not start its game.** The shipped
`gameflow.json5` names a first level, `level1.phd` or `level1.tr2`, that does not exist. A level made in TombIDE
becomes the second one. TRX then says "could not start" and "There is no game to play". The game plays after the first
entry is taken out of `gameflow.json5` and `strings.json5`. The shipped files are the same in both builds.

5.4. Seen: the Debug build reports "Compiled TexInfo 905 is broken, coordinates are invalid" and the same for 906 with
the Tomb Engine wad. This is no difference between the builds: only Debug builds make this check. The Release build is
silent, and the level file differs from the one of the build before in 4 bytes of the header only.

5.5. Not tried: classic TR1 and TR2 (no game files here), and a TRNG CE project (TombIDE does not offer it for new
projects).

## 6. The script while the compiler window waits

6.1. Passed, with a classic TR3 project. 1.4 seconds after "Build Script" the new `tombpc.dat` was in the game folder,
while the compiler window still showed "Press any key". The game showed the new level in its list. After the key
TombIDE wrote "Build succeeded". A change made to `Script.txt` outside TombIDE is in the next build too.

6.2. Seen: with the environment variable `NoDefaultCurrentDirectoryInExePath` set, `compile.bat` does not find
`TRGameFlow`, and TombIDE says that the build failed. That is a setting of the shell used here, not of Windows.
`.\TRGameFlow` in the file would work in both cases.

## 7. Level settings

7.1. Passed at 100 and at 125 percent: textures, object files, sound catalogs and sample folders. Delete by button and
key, Up, Down, typing over a cell, F2, Tab and Enter do what they should. Delete in an open cell removes a character,
not the row. The previews open beside their button and close when they lose the focus. The tooltips show the full
path. 150 percent is not available here. The list of static meshes was empty, because the wad has none, and was not
tried.

7.2. Found: **imported geometry, the answers of the question are reversed.** Select a model, press the Delete key or
the button; the question "Imported geometry removal" comes:

| Answer | What happens |
| --- | --- |
| Yes | nothing is removed |
| No | the model is removed |
| X of the question | the model is removed |

It is the same in the level settings and in the window "Imported geometry settings" of a placed object, with the mouse
and with the keyboard, every time. The cause is in `ImportedGeometryListEditor.cs:85`, which serves both windows:
`ShowConfirmation(message, title, false, true)`. Without names for the arguments, C# takes the generic overload, where
the third and fourth argument are the values for Yes and No. So Yes means `false` and No means `true`. The tests do
not see it, because they use a stand-in for the question.

In the build before the line is the same (line 82), but it is never reached: in both windows Delete does nothing and
no question comes, so a model cannot be deleted at all.

7.3. Found, the same in the build before: **Escape in a cell keeps the typed text.** The cell closes, the new text
stays, and it is applied when the row is left. The path of a texture became "cube.pngz not found!" that way. WadTool
does the same in the list of state changes: 10, F2, 7, Escape gives 107, and then the limit, 14. The string table of
TombIDE does it right: Escape brings the old text back.

7.4. Passed: the same typing in the list "State changes" of WadTool and in the string table of TombIDE. SoundTool has
no list with cells to type in, as in the classic one (read in the code).

7.5. Seen:

- After F2 or Tab the old number in the list of WadTool is not selected, so a typed 1 makes 51 out of 5.
- The text of an error in the column "Message" is cut off and has no tooltip.
- With the window 960 pixels wide some headers and the columns of the imported geometry are cut off.

## 8. Event sets

Passed. A set goes between two others, into a folder and out of it; a folder goes before and into another one, and not
into its own child. A line shows the place. Right click on a node opens the list of functions with the search ready;
Enter goes to the next match, a double click or Tab, arrows and Enter choose. The order is kept after OK.

Seen: a folder gets no mark while a set is held over it.

## 9. Fast right clicks

Passed. Three triggers on one area, series of 2, 3, 4, 5 and 7 clicks, 110 to 130 milliseconds apart: each click
selects the next one. The name stays for at least 8 seconds and goes away over an empty sector.

## 10. Scroll bars of the texture views

Passed in the dark and in the light theme, with a texture of 256x4096: texture panel, footstep sounds, bump maps,
texture remap and animated textures. The thumb drags, a double click in the bar scrolls two pages and changes no
selection, and a selection that is dragged past the edge ends when the button is released.

Seen: the view does not scroll along while the selection is dragged past the edge. The classic code did not either.

## 11. The question about saving

Passed. Bump maps: after a change the title gets its star and closing asks. Animated textures: after OK the same,
after Cancel neither.

## 12. Load a wad behind another panel

Passed. With "Imported Geometry" and "Palette" in front, both stay in front after a wad is added. The object brush
paints with the first stroke, and "Add item" places the object with the next click. "Add item" has no key by default,
so it was run from the command palette.

## 13. A sprite without its sequence

Passed in a TR1 and in a TR2 level: the marker is visible, and a click selects it as "Missing sequence".

## 14. Places of the windows and old settings

14.1. Passed. Color picker, material editor and animated textures open where they were closed, also after a restart.
With settings of the old version (one key used twice, Caps Lock as a key, several own keys) the first start shows one
message, "Changed keys", with five lines. The second start shows none.

14.2. Found, the same in the build before: **the color picker of the ambient light of a room marks the level as
changed** when it is closed with Cancel or Escape. The title gets its star and closing asks.

14.3. Seen: Enter and Escape do nothing in the message "Changed keys" until Tab was pressed. Item 34.2 of run 7 is the
same with message boxes of TombIDE.

## 15. Numbers without Enter

15.1. Passed, skeleton editor. X typed, then a right click on another bone; Y typed, then Ctrl+Up; Y typed, then
Ctrl+O: the number goes to the first bone, and the other one does not change.

15.2. Passed, animation editor. A position typed, then the wheel over the timeline, a click on the timeline, another
animation, another bone, Ctrl+S, another window: the number stays with the first frame and bone.

15.3. Found, the same in the build before: **after a save, numbers typed in "Transform" are lost without a question.**

1. Open the animation editor, type a position, press Ctrl+S (300 is saved).
2. Type another number (302). "Save" stays grey and the title gets no star.
3. Close with X. No question comes. Opened again, the value is 300.

Going to another frame and back in between does not help. The cause, read in the code: only a new undo step marks the
animation as changed, `AnimationEditor.UpdateTransform` (`AnimationEditor.cs:211`) makes one only while `MadeChanges`
is false, and `Save` does not reset `MadeChanges`. So Undo also joins the changes before and after the save. The
classic code reads the same.

## 16. Animation commands and the state list

16.1. Passed. A frame changed from 6 to 9 without Enter, then OK in the window of the commands: 9 is saved. With an
open change, X of the animation editor asks about the commands and then about the animations; Yes, No and Cancel do
what they say.

16.2. Seen: the animation editor has no OK button, and the classic one had none. So "press OK in the editor", and "OK
saves them" in the change list, cannot be tried there.

16.3. Passed: the state list opens with the search ready, "swim" and Enter pick the state, Escape closes only the
list.

## 17. Sprite editor and mesh editor

Passed. Two sprites were dragged to another place; a line shows where they go. Mesh editor, vertex remap: a click
shows the number of the vertex, 3 typed without Enter and "Remap" change five faces, 20 and Enter remap at once, 99 of
24 is refused, and Undo works.

## 18. Shift+click over a closed group

Passed. From the closed group "Moveables" to the third sprite: the question names 3 objects. After Yes all 130
moveables and the static are still there, and 3 of the 32 sprites are gone.

## 19. Separators

Passed: thin lines with even gaps in both toolbars. The three `ToolBarSeparatorTests` pass.

## 20. Open a resource with a program of the side bar

Passed. A program added to the side bar is in the menu of a wad and of a texture as "Open with ...", with its icon,
from the first opening on. It started and got the full path of the file.

Seen, on purpose in the code: `.bat` files and the programs of Tomb Editor themselves are not offered.

## 21. All test projects

Release, Vulkan with its validation, the filters of the CI, four processes at a time: 12,879 passed, 14 failed, 10
skipped, in 20.0 minutes.

| Project | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| TombIDE.ScriptingStudio.Tests | 1,225 | 1 | 2 |
| TombEditor.Tests | 2,333 | 8 | 0 |
| TombIDE.Core.Tests | 2,737 | 0 | 1 |
| TombLib.Tests | 1,462 | 0 | 0 |
| DarkUI.WPF.Tests | 699 | 2 | 0 |
| TombLib.Workbench.Tests | 483 | 0 | 0 |
| TombIDE.Tests | 350 | 0 | 0 |
| TombEditor.Core.Tests | 458 | 0 | 0 |
| WadTool.Tests | 533 | 0 | 0 |
| TombLib.Scripting.Tests | 1,440 | 0 | 1 |
| SoundTool.Tests | 156 | 1 | 0 |
| TombLib.Rendering.Graphics.Tests | 83 | 2 | 4 |
| TombLib.Scripting.Wpf.Tests | 443 | 0 | 2 |
| WadTool.Core.Tests | 32 | 0 | 0 |
| TombLib.Data.Tests | 245 | 0 | 0 |
| TombLib.Theming.Wpf.Tests | 200 | 0 | 0 |

`SkeletonEditorWindowTests.ControlAndAnArrowKeyMoveTheBone_FromTheTreeAndFromANumberBox` passed.

21.1. **`PrimitiveSizeTests.EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList` (DarkUI.WPF.Tests) fails every time**
(3 of 3 alone). `AutoCompleteBox`, "Text.desired": 20x24 here, 6x24 in the expected file. It passes in the build
before (2 of 2), so it is new.

21.2. **`EngineAnswersTests.SoundToolAnswersEveryEngineQuestionAsTheTableSays` fails every time** (3 of 3 alone). For
TR2 the expected file says 22,050 Hz, and Windows gives 11,025 Hz. 11,025 is the limit of TR2 in `Limits.xml`, so the
program seems right. 22,050 is the rate of the silent sample that stands in when a file cannot be converted. The
expected file was probably recorded under Wine without a resampler. It was not changed here.

21.3. **`TextRendererTests.HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, False) and (16, True) fail every time**,
here (3 of 3) and in the build before (2 of 2). It is item 33.1 of run 7.

21.4. **`EngineAnswersTests.TheEditorAnswersEveryEngineQuestionAsTheTableSays` (TombEditor.Tests) is not reliable.**
It failed in the full run (TRNGCE) and in 2 of 3 runs alone (TR2, TR1X), each time because the answer file of the
small stand-in program was not there after 20 seconds. The same stand-in started outside the test worked 60 of 60
times. The cause was not found.

21.5. Failed in the full run, passed 3 of 3 alone. They need the keyboard focus or a quiet computer:

- `SearchableComboBoxTests.ASearch_WritesNothing_UntilAMatchIsTaken` (Index)
- `OptionsTests.TheKeyboardPage_ShowsTheOneTableWithBandsAndStripes_InDarkAndLight` (also in run 7)
- `ImportedGeometryListTests.ADoubleClickAssignsTheModel_AndEditsNothing` (Name, Path, Status)
- `PanelToolTipTests.TheButtonsOfThePanelsNameTheKeyOfTheirCommand`
- `TombLibWpfViewTests.AClickOnAScrollBarOfATextureMap_DoesNotReachTheMap`
- `Panel2DGridTests.EveryRightClickGoesToTheNextTriggerHoweverFastItComes`
- `NodeListKeyTests.EnterInTheFunctionList_GoesOnToTheNextMatch_AndTheNodeHasTheFunctionAtOnce`

The larger part of `TombEditor.Tests` was run alone once more at the end: all 2,201 tests passed, also the one of item
21.4.

21.6. Skipped because of this machine: the shipped TRNG package, because the virus scanner refused one of its files,
and a test that needs the right to make symbolic links. The other eight need another system or a setting.

## 22. Also found

22.1. Found, the same in the build before: TombIDE, right after a click on "Script" in the side bar F7 and
Ctrl+Shift+B do nothing. After a click into the text both build the script.

22.2. Seen, not compared with the build before: some entries have the name of their class as accessible name, which a
screen reader would read. The list of projects before closing, the list of projects in the title bar and "Mode" in
SoundTool do this, and so does the tree of event sets.

## 23. Not run, for the owner

- Step 3: an input method.
- Step 4 and every "as in the classic editor": a comparison by hand with a released WinForms version.
- Step 5: play a TR5 level; compile an old TR5 level with packed samples; classic TR1 and TR2; TRNG CE.
- Step 7: 150 percent; the list of static meshes, which needs a wad with statics.
