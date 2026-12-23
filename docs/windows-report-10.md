# Windows report, run 10

Blockers: none. One step fails as it is written: a number that is typed without Enter is lost when the animation
editor closes (item 2.2). It is a known open item and the same in `Nickelony/NEW-WPF`. Three tests fail every time and
are new (items 14.1 and 14.2).

Tenth run on the same Windows laptop, on 2026-12-23: the section "Run 10" of `docs/windows-checks.md`, in the order
asked for: step 14 first, then steps 1 to 13, step 15 last. The numbers of the sections below are the numbers of the
steps. Run 9 is in `docs/windows-report-9.md`. Nothing under "Different on purpose" in `docs/change-list.md` is
counted as a fault.

## Summary

| Step | Result |
| --- | --- |
| 1, imported geometry | pass; the blocker of run 9 is gone |
| 2, animation editor, numbers | **fail** for the number without Enter; the rest passes |
| 3, blend curve | pass at 100 percent |
| 4, lists with a search | Tomb Editor, WadTool and SoundTool pass; TombIDE filters well, but the chosen row does not come back |
| 5, Enter goes to the next match | pass |
| 6, Delete | pass |
| 7, long lists | TRNG list passes; **fail** for the room list: it changes its place near the edge of the screen |
| 8, colors of the 2D map | pass |
| 9, 2D map, sharpness and speed | pass at 100 and 125 percent |
| 10, node editor, sizes | pass at 100 percent; one word is cut at 125 percent |
| 11, node editor, wheel | wheel and frames pass; a touchpad was only imitated, with findings |
| 12, names in the 3D view | pass |
| 13, icons | pass at 100 and 125 percent |
| 14, all tests | **fail**: 16 of the 13,001 tests that ran; 6 of them fail every time |
| 15, measurement | done: 28 to 65 seconds; up to about half of it is waiting for the text services of Windows |

"Pass" is about what the step asks for. Several steps have findings beside it. 150 percent was not tried in any step.

Found, new:

- **`TokenConsumersTests` fails every time, two tests**: the generated files `darkui-tokens.json` and
  `darkui-token-table.md` do not know `Map2DThemeColors.cs` (item 14.1).
- **`FindInFilesViewLayoutTests.TheBoxesOfTheThreeRowsEndAtTheSameX_AndTheGlyphsHaveRoundCaps` fails every time**
  (item 14.2).
- **An open drop-down list with a search changes its place near the lower edge of the screen** while one types (item
  7.2).
- `PanelToolTipTests.TheButtonsOfThePanelsNameTheKeyOfTheirCommand` fails every time on this machine. The program is
  right; the test depends on the keyboard layout (item 14.3). The test does not exist in `Nickelony/NEW-WPF`.
- `EngineAnswersTests` of Tomb Editor failed once, in the full run, and passed three times alone (item 14.5).
- **The slow test waits for the text services of Windows** in its last part, up to 35 of 65 seconds (item 15.4). The
  test does not exist in `Nickelony/NEW-WPF`.
- The grid of the 2D map is uneven when it is zoomed out very far (item 9.3). Small.

Found, the same in `Nickelony/NEW-WPF`:

- **Animation editor: a number that is typed without Enter is lost when the window closes, without a question** (item
  2.2). This loses work.
- Animation editor: numbers that are typed one after the other are one step of undo (item 2.3).
- The chosen row does not come back after a search was cleared: content browser, project switcher, script catalog,
  problems, options of TombIDE, start page (items 4.2 and 4.6).
- Options of TombIDE: the arrow keys do not go from page to page, and a search without a match shows an empty window
  (item 4.7).
- Project switcher: Escape in the empty search box does not close it, and its hint names a wrong key (item 4.8).
- Node editor at 125 percent: the last letter of "Enable" is cut (item 10.2).
- A touchpad, as far as it can be imitated, changes numbers, lists and the zoom of the node editor much too fast (item
  11.2).
- `HorizontalEdgesOfHintedGlyphsLandOnPixelRows` fails for two cases, as in runs 7 and 9 (item 14.4).

Not run, for the owner: section 16.

## Machine and commit

- The machine of run 9: Intel Core i5-11400H, 6 cores. Primary monitor 1920x1080 at 100 percent, second monitor
  1920x1080 at 125 percent, to the left of it.
- Commit tested: `b4b1fd7b2` from `claude/engine-rules`, built into clean output folders. `Tomb Editor.slnx` x64:
  Debug 0 errors, 418 warnings; Release 0 errors, 414 warnings. The run stayed on this commit.
- Compared with a Release build of `c4d38c0c1`. `Nickelony/NEW-WPF` was at `158b82921`, and `git diff` between the two
  is empty, so it is the same code. It is called "the build before" below.
- Vulkan. Mouse and keys were sent by a script. The hand checks ran in the Debug build, the tests in the Release
  build. All levels, wads, catalogs and projects were copies or new.

## 1. Imported geometry: Delete asks

Passed, in the list of the level settings and in the window of a placed object, with the button and with the Delete
key. "No", Escape and the X of the question keep the model. "Yes" deletes it, and it is still gone after OK and
opening the settings again. The question of run 9 (item 7.2 there) gives the right answers now.

## 2. Animation editor: numbers

Copy of a Tomb Engine wad, Lara, "Position X" in the panel Transform.

2.1. Passed, with Enter. A number, save, another number, X: "You have unsaved changes. Do you want to save changes to
animations?" comes. After "No" the saved number is there, after "Yes" the last one.

2.2. **Failed, as in the build before: the number that is typed without Enter is lost.** Save with Ctrl+S, type
another number, click the X without Enter: the window closes without a question, and the old number is there
afterwards. The same happens without a save before. Ctrl+S itself does take a number that was typed without Enter.
`docs/open-work.md` has this item ("a number that is still typed when a window closes with X is lost").

2.3. Found, the same code in the build before: undo does not always go back one number at a time. 370, 371 and 372,
typed one after the other with Enter or Tab, are one step: undo goes from 372 to the number before 370. It goes back
one at a time only if the mouse was over the 3D view between two numbers (397, 396, 395) or if the wad was saved
between them (352, 350, 330).

## 3. Blend curve

Passed, at 100 percent in the dark theme, in the panel Animation Blending. Both handles went into all four corners.
They stay whole circles and can be caught again there, also when both lie in the same corner.

## 4. Lists and drop-down lists with a search

Each time: choose a row, type, wait, clear with the cross, type, Escape, type, Enter, then Down, Down, Up. In all
lists below the list follows the typing after a short wait, the cross and Escape empty the box, Enter only filters,
Down goes into the list with a visible mark, and the arrow keys go on from there, unless the text says something else.

| Tool | List | Chosen row after clearing |
| --- | --- | --- |
| Tomb Editor | keyboard layout | back, may be out of view |
| Tomb Editor | sounds in the level settings | back |
| Tomb Editor | sound source | back |
| Tomb Editor | function list of a node | no row is chosen before |
| Tomb Editor | content browser | **lost** |
| WadTool | animation list | back; the current animation stays while it is hidden |
| WadTool | slot window | back |
| SoundTool | list of sounds | back |
| TombIDE | start page | **the first match stays chosen** |
| TombIDE | project switcher | **lost** |
| TombIDE | script catalog | **lost** |
| TombIDE | problems | **lost** if the search hid it |
| TombIDE | pages of the options | **lost**, the first page is shown |

4.1. Tomb Editor: passed. The options of Tomb Editor have no search box; the ones of TombIDE do.

4.2. Found, the same in the build before: in the content browser nothing is chosen after the search was cleared.

4.3. WadTool: passed.

4.4. SoundTool: passed.

4.5. Drop-down lists: passed in the list of rooms (Tomb Editor) and in the list of textures of the mesh editor
(WadTool). SoundTool and TombIDE have no drop-down list with a search.

4.6. Found, the same in the build before: in TombIDE the chosen row does not come back, as in the table. In the script
catalog this is so even for a row that the search still showed. On the start page the search moves the choice to the
first match. After clearing it stays there, so "Open Selected Project" opens another project than the one that was
chosen before.

4.7. Options of TombIDE. Escape clears, and in the empty box it closes the window; Enter does not press OK. Found:

- Down goes from the box to the first page of the list and then no further. Down, Up, Home and End stay on it; Tab and
  Ctrl+Tab go to the next page. In the build before Down does nothing in the box, and the arrow keys do not move
  between the pages either.
- A search without a match ("folding") shows an empty window. The message for this case is in the window, but it lies
  behind the empty page area. The same in the build before.

4.8. Project switcher of TombIDE. Its search box is there only when more than five projects are open. Found, the same
in the build before:

- Escape in the empty search box does not close the list. Escape in the list and a click elsewhere do.
- The line at its bottom says "# in the Command Center searches projects". With a project open, `#` searches the
  symbols of the script ("No matching workspace symbols"); projects have the prefix `project `.
- Seen: the heading says "Open projects (7)" also while the search shows three of them.

## 5. Enter goes to the next match

Passed. The box keeps the keyboard, and after the last match it starts again.

| List | Typed | Enter goes to |
| --- | --- | --- |
| Mesh editor | uzi | 3, 19, 952, 953 |
| Event sets | ta | Beta, Delta, Beta, Delta |
| Object tree of WadTool | pistol | 2, 18, 950, 951, 2 |

## 6. Delete

Passed.

- Keyboard layout: in the search box Delete edits the text, and the keys of the commands stay. On a row of the list it
  takes the keys of that command away.
- SoundTool: in the box Delete edits the text. The button "Delete sound infos" with a hidden sound says "The search
  hides the selected sound. Clear the search to delete it." With two shown sounds it asks, and exactly these two are
  gone (197, then 195).
- Animation list: in the box Delete edits the text. The bin button does nothing while the chosen animation is hidden.
  With a shown one it asks, and only that one is gone (577, then 576).
- Seen: the Delete key in these two lists does not delete a row. In SoundTool it does nothing, and in the animation
  editor it belongs to the frames ("No frames selected"). The code of the build before does the same.

## 7. Long lists

7.1. Passed: the flipeffects of a TRNG level. The list opens in 0.6 seconds, the window is never busy for more than 10
ms while one types, and place and width stay on both monitors.

7.2. **Found, new: the open list of rooms changes its place near the lower edge of the screen.** Level with 801 rooms.
The window is never busy for more than 11 ms, and the width stays. But the height follows the number of matches now.
If the list does not fit below its field, it opens above it. When a letter leaves only a few rooms, it fits below and
jumps there, together with the box that one types in; Backspace brings it back up. At 100 percent the list went from
582 to 906 pixels. At 125 percent it stayed above the field, but its search box moved down from 578 to 854 pixels. In
the middle of the screen nothing moves. The build before keeps size and place.

Before the last letters:

![The list opens above the field](windows-report-10/list-above.png)

After them:

![The list has jumped below the field](windows-report-10/list-below.png)

## 8. Colors of the 2D map

Passed, with a level of 12 rooms, in the dark and the light theme, each with "Match the theme" and "Classic (light)".
Rooms, holes, numbers and the depth bar can be read everywhere. "Classic (light)" looks the same in both themes.
Changed in the options while the map is open, the theme reaches the map at once with Apply. The preset Dark and own
backgrounds (16, 64, 24 and 240, 230, 120) can be read too, in both themes.

Dark theme, "Match the theme":

![2D map in the dark theme](windows-report-10/map-dark.png)

Light theme, "Match the theme":

![2D map in the light theme](windows-report-10/map-light.png)

"Classic (light)", the same in both themes:

![2D map with the classic colors](windows-report-10/map-classic.png)

## 9. 2D map: sharpness and speed

9.1. Passed at 100 and 125 percent: outlines are sharp, and their corners are closed, far out and far in. 150 percent
was not tried.

9.2. Passed: moving and zooming are smooth. 801 rooms, all in view, time per step in milliseconds:

| | Median | 95 percent | Longest |
| --- | --- | --- | --- |
| Move | 1.7 | 6.9 | 14 |
| Zoom | 5.8 | 11.4 | 13 |
| Move, build before | 5.8 | 11.1 | 18 |
| Zoom, build before | 15.1 | 19.3 | 22 |

The map of the build before was about half as high in this comparison.

9.3. Found, small: zoomed out so far that a sector is less than about two pixels, the thicker lines for every ten
sectors are missing in one direction and uneven in the other. The build before shows an even gray there, also without
these lines.

## 10. Node editor: sizes

10.1. Passed at 100 percent. The smallest window is 930x460, and the list of event sets can then be 316 pixels wide.
Nothing is cut off. At 125 percent the sizes are 1163x575 and 396.

10.2. Found, the same in the build before: at 125 percent the last letter of "Enable" beside "Call count" loses one or
two pixels, with any width of the list.

## 11. Node editor: wheel, touchpad and the blue frame

11.1. Passed, with the steps of a mouse wheel. A number goes up by one, a list goes to the next entry, the empty
canvas moves, and Ctrl zooms.

11.2. There is no script for a real touchpad. It was imitated with many small steps (15 instead of 120). The canvas
moves by the right distance. **Found, the same code in the build before:** the other three count every small step as a
whole one.

| Place | Small steps | Should be | Is |
| --- | --- | --- | --- |
| Number | 16 | +2 | +16 |
| List | 8 | next entry | last entry |
| Ctrl over the canvas | 8 | one step | eight steps |

Please try it with a real touchpad.

11.3. Passed: no blue frame after a key in the node editor, the texture map, the flyby timeline and the bar of the
animation editor.

## 12. Names in the 3D view

Passed. A name with Japanese, Chinese, Korean, Cyrillic and Latin letters can be read at 8, 10, 16, 24 and 32 points,
at 100 and 125 percent.

## 13. Icons

Passed at 100 and 125 percent, in the dark and the light theme: search and close in the boxes, the icons of the
commands in the command palette of Tomb Editor, and warnings and errors in the notice bars. The bars were the ones for
a broken theme file and for a broken splash picture in TombIDE. No bar of TombIDE has a close button. 150 percent was
not tried.

## 14. All test projects

Release, Vulkan with its validation, the filters of the CI, four processes at a time: 12,985 passed, 16 failed, 10
skipped, in 14.8 minutes.

| Project | Passed | Failed | Skipped |
| --- | --- | --- | --- |
| TombIDE.ScriptingStudio.Tests | 1,223 | 1 | 2 |
| TombEditor.Tests | 2,374 | 9 | 0 |
| TombIDE.Core.Tests | 2,737 | 0 | 1 |
| TombLib.Tests | 1,463 | 0 | 0 |
| DarkUI.WPF.Tests | 728 | 3 | 0 |
| TombLib.Workbench.Tests | 487 | 1 | 0 |
| TombIDE.Tests | 352 | 0 | 0 |
| TombEditor.Core.Tests | 458 | 0 | 0 |
| WadTool.Tests | 548 | 0 | 0 |
| TombLib.Scripting.Tests | 1,440 | 0 | 1 |
| SoundTool.Tests | 162 | 0 | 0 |
| TombLib.Rendering.Graphics.Tests | 93 | 2 | 4 |
| TombLib.Scripting.Wpf.Tests | 443 | 0 | 2 |
| WadTool.Core.Tests | 32 | 0 | 0 |
| TombLib.Data.Tests | 245 | 0 | 0 |
| TombLib.Theming.Wpf.Tests | 200 | 0 | 0 |

The ones to look at:

| Test | Full run | Alone |
| --- | --- | --- |
| `PrimitiveSizeTests` | pass | 3 of 3 pass |
| `EngineAnswersTests`, SoundTool | pass | 3 of 3 pass |
| `EngineAnswersTests`, Tomb Editor | **fail** | 3 of 3 pass |
| `SoundSourceWindowTests.DownInTheSearchGoesToTheFirstMatch` | pass | 3 of 3 pass |

Every other test that failed was run three times alone, and those that fail there twice in the build before.

14.1. **New: two tests of `TokenConsumersTests` fail every time**, `TheConsumersColumn_ListsTheFilesThatReadEachToken`
and `TheTokenTableDocument_HoldsTheTablesOfTheTokenFile`. `TombEditor/Features/Map2D/Map2DThemeColors.cs` reads
tokens, but the generated files `darkui-tokens.json` and `darkui-token-table.md` do not list it. They were probably
not written again after that file came in. Both tests pass in the build before.

14.2. **New: `FindInFilesViewLayoutTests.TheBoxesOfTheThreeRowsEndAtTheSameX_AndTheGlyphsHaveRoundCaps` fails every
time.** It expects lines of 1.2 in the icons, and they are 1 now. This is probably since the new icons (`36e91729c`).
It passes in the build before.

14.3. `PanelToolTipTests.TheButtonsOfThePanelsNameTheKeyOfTheirCommand` fails every time here. In run 9 it passed
alone. The tool tip has another sign for a key than the text of the command, so the two texts are probably made with
two keyboard layouts. Two are installed here, English (United Kingdom), which was active, and Polish. By hand the
program is right: the tool tip of "Rotate texture" names the same keys as the window of the keyboard layout. The test
does not exist in the build before.

14.4. `TextRendererTests.HorizontalEdgesOfHintedGlyphsLandOnPixelRows` (16, False) and (16, True) fail every time,
here and in the build before, as in runs 7 and 9.

14.5. `EngineAnswersTests.TheEditorAnswersEveryEngineQuestionAsTheTableSays` failed in the full run for TR5 and TR2X:
the small stand-in game had written no answer after 60 seconds. Three runs alone passed, in 2.9 minutes each. All
programs that they started were there within six seconds. The cause was not found.

14.6. Failed in the full run, passed 3 of 3 alone. They need the keyboard focus or a quiet computer, and a key may
have been pressed during the run:

- `TextListPanelTests.ALongList_MakesOnlyTheEntriesInView`
- `NodeEditorViewTests`, three tests of the wheel
- `ImportedGeometryListTests` (Name, Path, Status)
- `TriggerSearchTests.AMatch_LeavesWhatTheSameEntryPickedByHandLeaves` (Trigger, ActionNg)
- `KeyboardNavigationTests.ASearchableComboBox_OpensByTheKeyboard_AndItsSearchBoxTakesTheFocus`

14.7. Skipped, as in run 9: the shipped TRNG package, because the virus scanner refused one of its files, and a test
that needs the right to make symbolic links. The other eight need another system or a setting.

## 15. The slow test, measured

Alone on the machine, Release, Vulkan with its validation. Nothing was changed.

15.1. **Time: 28 to 65 seconds, not the same twice.** Seven runs: 65, 28, 57, 35, 58, 49 and 55 seconds. The second,
the third and the last one were recorded, and the others were not, or only for four seconds at the end. All of them
passed.

15.2. **Every run has a busy part of about 30 seconds and then a waiting part of 0 to 35 seconds.** In the waiting
part the test uses less than 0.1 of one processor core, and the whole computer is mostly at 2 to 5 percent. The
differences between the runs come from this part. The first run:

| After | Private memory | Working set | Processor time in total | Cores in use |
| --- | --- | --- | --- | --- |
| 11 s | 171 MB | 254 MB | 13 s | 1.2 on average so far |
| 21 s | 242 MB | 323 MB | 20 s | 0.6 |
| 30 s | 320 MB | 403 MB | 26 s | 0.6 |
| 44 s | 313 MB | 396 MB | 26 s | 0.0 |
| 1 min | 313 MB | 396 MB | 26 s | 0.0 |

After 3 and 6 minutes there is nothing to note, because no run took that long. The memory grows to about 320 MB in the
busy part and stays there.

15.3. **The virus scanner is not busy.** Microsoft Defender used 0.2 of a core for a moment at the start, and less
than 0.1 on average.

15.4. **What it waits for: the text services of Windows.** This is the last part of the test, "as numbers", where
every field is a number box. Each new value goes into the text box of `NumericUpDown`. WPF then tells the text
services about the change (`TextStore.RequestLock`, `ITfTextEditSink.OnEndEdit`), and the thread waits in a COM call
for the answer. In the recorded run 55 percent of the whole time is below `TextStore.GrantLockWorker`: 97 percent in
the waiting part and 20 percent in the busy part.

This may also be the reason for the 19 minutes on GitHub, where the text services may answer more slowly. That is a
guess: it can only be seen in a recording from there.

15.5. In the busy part the time is spread. Making the windows takes 10 percent, and
`TriggerParameterView.UpdateVisibleControls` 60 percent together with what it calls. Events for screen readers
(`AutomationInteropProvider.RaiseAutomationEvent`) take 20 percent. WPF sends them only while a program asks for them,
so this part can be different on another computer.

15.6. How it was recorded: `dotnet-trace` is not installed here, and nothing was downloaded. A small script asked the
test process for the same events over the same connection (`Microsoft-DotNETCore-SampleProfiler` and
`Microsoft-Windows-DotNETRuntime`, with the settings that `dotnet-trace` uses). The recording covers the whole test,
which ended before the two minutes were over: the run of 55 seconds. The tables are for the one thread that does the
work, 7,549 samples, in percent of its time. A sample counts for the time until the next one. The other threads only
wait. Long names are cut at the front, and "Test" stands for `EngineTriggerWindowTests` and its test.

The 40 most expensive functions by their own time:

| Own | With callees | Function |
| --- | --- | --- |
| 27.7 | 27.7 | `SynchronizationContext.InvokeWaitMethodHelper` |
| 19.9 | 39.1 | `TextServicesDisplayAttributePropertyRanges.OnEndEdit` |
| 7.8 | 54.8 | `TextStore.GrantLockWorker` |
| 6.6 | 6.6 | `Monitor.Enter_Slowpath` |
| 3.2 | 3.2 | `DispatcherSynchronizationContext.Wait` |
| 2.7 | 10.9 | `AutomationInteropProvider.RaiseAutomationEvent` |
| 2.1 | 2.2 | `CastHelpers.Box` |
| 1.8 | 3.2 | `AutomationPeer.RaisePropertyChangedEvent` |
| 1.8 | 1.8 | `Array.Copy` |
| 1.5 | 1.5 | `CompareInfo.Compare` |
| 1.5 | 1.5 | `SynchronizationContext.WaitHelper` |
| 1.4 | 8.9 | `ElementProxy.get_HostRawElementProvider` |
| 1.0 | 1.5 | `Directory.Exists` |
| 1.0 | 1.3 | `FileSystemEnumerator.MoveNext` |
| 1.0 | 1.5 | `File.Exists` |
| 1.0 | 1.0 | `Buffer.BulkMoveWithWriteBarrier` |
| 0.9 | 1.0 | `DependencyObject.UnsetEffectiveValue` |
| 0.9 | 0.9 | `DUCE+Channel.SyncFlush` |
| 0.8 | 1.1 | `OSFileStreamStrategy..ctor` |
| 0.8 | 1.1 | `Marshal.ReleaseComObject` |
| 0.7 | 0.9 | `AutomationInteropProvider.RaiseAutomationPropertyChangedEvent` |
| 0.6 | 0.6 | `TextStore.OnTextContainerChange` |
| 0.6 | 0.7 | `FileSystemEnumerator.Init` |
| 0.6 | 56.4 | `TextSelection.ITextRange.NotifyChanged` |
| 0.6 | 2.5 | `AutomationInteropProvider.HostProviderFromHandle` |
| 0.6 | 1.0 | `FileSystem.FillAttributeInfo` |
| 0.5 | 0.7 | `BufferedFileStreamStrategy.ReadSpan` |
| 0.5 | 0.8 | `DependencyObject.InsertEntry` |
| 0.4 | 0.4 | `GetFileAttributesExPrivate` |
| 0.4 | 0.4 | `Dispatcher.GetMessage` |
| 0.4 | 1.4 | `Enumerable.<ToArray>g__EnumerableToArray!324_0` |
| 0.4 | 0.4 | `RuntimeTypeHandle.<InternalAllocNoChecks>g__InternalAllocNoChecksWorker!37_0` |
| 0.3 | 0.4 | `SZArrayHelper.CopyTo` |
| 0.3 | 2.7 | `TextStore.GrantLock` |
| 0.3 | 0.3 | `CloseHandle` |
| 0.2 | 0.2 | `MngdNativeArrayMarshaler.ClearNative` |
| 0.2 | 0.3 | `PathHelper.Normalize` |
| 0.2 | 0.2 | `RuntimeHelpers.<GetHashCode>g__GetHashCodeWorker!15_0` |
| 0.2 | 0.2 | `CastHelpers.IsInstanceOfAny_NoCacheLookup` |
| 0.2 | 0.3 | `Microsoft.Win32.SafeHandles.SafeFileHandle.CreateFile` |

The 40 most expensive functions with the ones that they call:

| With callees | Own | Function |
| --- | --- | --- |
| 99.9 | 0.0 | `ExecutionContext.RunInternal` |
| 99.8 | 0.0 | `StaUiThread+lambda3_0.<Start>b__0` |
| 99.8 | 0.0 | `Thread+StartHelper.Callback` |
| 99.6 | 0.0 | `HwndSubclass.DispatcherCallbackOperation` |
| 99.6 | 0.0 | `ExceptionWrapper.InternalRealCall` |
| 99.6 | 0.0 | `ExceptionWrapper.TryCatchWhen` |
| 99.6 | 0.0 | `HwndSubclass.SubclassWndProc` |
| 99.6 | 0.0 | `DispatcherOperation.InvokeImpl` |
| 99.5 | 0.0 | `CulturePreservingExecutionContext.CallbackWrapper` |
| 99.5 | 0.0 | `CulturePreservingExecutionContext.Run` |
| 99.5 | 0.0 | `DispatcherOperation.Invoke` |
| 99.5 | 0.0 | `Dispatcher.ProcessQueue` |
| 99.5 | 0.0 | `Dispatcher.WndProcHook` |
| 99.5 | 0.0 | `Dispatcher.PushFrameImpl` |
| 99.4 | 0.0 | `HwndWrapper.WndProc` |
| 99.4 | 0.0 | `Dispatcher.LegacyInvokeImpl` |
| 99.4 | 0.0 | `Dispatcher.Invoke` |
| 99.4 | 0.0 | `Test+<>c.<Test>b__1_0` |
| 99.4 | 0.0 | `StaUiThread+lambda1_0.<Run>b__0` |
| 99.4 | 0.0 | `DispatcherOperation.InvokeDelegateCore` |
| 99.2 | 0.0 | `EngineTable.Answer` |
| 99.1 | 0.0 | `List.AddRange` |
| 99.1 | 0.0 | `EngineTable.Ask` |
| 99.1 | 0.0 | `Enumerable+IListSelectIterator.MoveNext` |
| 93.3 | 0.1 | `Test+ShownTriggerWindow.Describe` |
| 92.7 | 0.0 | `TextChecksum.OfLines` |
| 91.4 | 0.0 | `DependencyObject.UpdateEffectiveValue` |
| 91.1 | 0.0 | `DependencyObject.NotifyPropertyChange` |
| 91.1 | 0.0 | `FrameworkElement.OnPropertyChanged` |
| 80.7 | 0.0 | `EngineTableExtensions.AskEach` |
| 79.7 | 0.0 | `Enumerable+SelectManySingleSelectorIterator.MoveNext` |
| 76.4 | 0.0 | `TriggerParameterView.OnParameterChanged` |
| 74.7 | 0.0 | `TriggerParameterView.UpdateVisibleControls` |
| 59.1 | 0.0 | `DependencyObject.SetValueCommon` |
| 59.1 | 0.0 | `TextBox.OnPropertyChanged` |
| 58.4 | 0.0 | `TextBox.OnTextPropertyChanged` |
| 57.3 | 0.0 | `TextRange+ChangeBlock.Dispose` |
| 56.4 | 0.6 | `TextSelection.ITextRange.NotifyChanged` |
| 55.6 | 0.0 | `TextRangeBase.EndChange` |
| 54.8 | 7.8 | `TextStore.GrantLockWorker` |

## 16. Not run, for the owner

- 150 percent, in steps 9, 10 and 13. The two monitors have 100 and 125 percent.
- Step 3 at 125 percent.
- Step 11: a real touchpad.
- Step 15: `dotnet-trace` itself is not installed here; section 15 says what was used in its place.
