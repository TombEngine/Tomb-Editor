# Windows report, run 5

Fifth run on the same Windows laptop, on 2026-12-21 and 2026-12-22: only the section "Run 5: the fixes of run 4" of
`docs/windows-checks.md`, plus one check of TombIDE that the owner asked for. Run 4 is in `docs/windows-report-4.md`.

## Summary

Blockers: none. The run 4 blocker is fixed: each shortcut runs once.

Worth a look first:

- **TombIDE, floating Script Catalog: only the first Ctrl+PageDown in the grid changes the category. Every later press
  switches the editor tab** (item 7.1). Before the fix the first press did that too.
- Tomb Editor, Items panel: "+" right after loading a wad says "Select an item first." though the panel shows LARA as
  selected. The same fault as the one fixed for Imported Geometry (item 3.3).
- Tomb Editor: a file dialog opened from a floating panel does not block the main window, so a second one can be opened
  over it (item 4.4).
- Tomb Editor: the texture list keeps the old file name after a missing texture was replaced (item 4.5).
- A maximized undocked panel has its title bar cut by 8 pixels at the top and on the right (item 8.2).

Passed: every shortcut once in all four places, single and held (1); no key lost (1.6); WadTool's animation editor (2);
"+" of Imported Geometry (3); the messages about missing files (4); the three angles (5); the 26 named tests (6); the
title bar of an undocked panel, but for 8.2 (8).

Not run, for the owner: section 9.

## Machine and commit

- The machine of run 4. Primary monitor at 100 percent, second at 125 percent.
- Commit tested: `40571b48d` ("Route each key press once; fix the panel faults of the fourth Windows run"), from
  `claude/optimistic-cray-u36w42`, for sections 1 to 5 and 7.
- `ac992de25` ("Give an undocked panel the title bar of a docked one") came during the run and added a check. It is merged
  too, and sections 6 and 8 are from that build. It changes styles, tests and documents, so the rest was not repeated.
- `Tomb Editor.slnx` Debug x64: 0 errors, 884 warnings, for both commits. All results are from Debug. "The run 4 build" is the
  Release build of `6c6f5b8e5`, used only to compare.
- Keys were sent by a script as scan codes, not typed on a real keyboard. A held key repeats like a keyboard: 500 ms, then
  every 33 ms. "Once" means: the log of the app has the command once, and the picture or the status bar shows one step.

## 1. Tomb Editor, shortcuts

| Focus | Vulkan | OpenGL |
| --- | --- | --- |
| 3D view | Q, Ctrl+Z, Ctrl+Y, F2, F3, Escape: once each | the same keys: once each |
| 3D view, held | Q and Ctrl+Z: 17 key-downs, 17 runs each | Q and Ctrl+Z: 11 key-downs, 11 runs each |
| after a click in the floating tool palette | Q, Ctrl+R, Ctrl+Z, Ctrl+Y, F2, F3, Escape once; held Q and Ctrl+Z 17 of 17 | Q, Ctrl+Z: once each |
| box of the in-place search | Ctrl+R once, 5 degrees a press | Ctrl+R once |
| preview of the floating Items panel | Ctrl+R, Ctrl+Z, Ctrl+Y, F2, F3 once; held Ctrl+R and Ctrl+Z 17 of 17 | Ctrl+R, Ctrl+Z once |
| list of the floating Items panel | Ctrl+R once, with the list open and closed | not run |

1.1. One Q raises the floor by one click, and one Ctrl+Z takes back exactly one step. After a held Q the same number of
undo steps brought the floor back to where it was.

1.2. The run 4 build, tried again for comparison, still ran F2 and F3 twice in the 3D view.

1.3. In the in-place search box, typing, Backspace and Enter work, also held, and run no command. Ctrl+Z there is the
text undo of the box.

1.4. While a list has the focus, the plain keys (Q, F2, F3) and Ctrl+Z mostly run no command. This is the text rule of
`TombEditorKeyGate`, which counts a list as a text input, and the run 4 build does the same in the Room list. So in the
list of the Items panel only Ctrl+R can be checked, not Q and not the undo step by key.

1.5. A command that opens a dialog (O, the properties of a flyby camera) opens it once, and Escape and Enter close it
without running anything again. Vulkan only.

1.6. No key was lost, on Vulkan: the arrow keys, PageUp and PageDown move the camera and stop on release. Fly mode starts
with Shift+Z, W flies, Q does nothing in it, and it ends with Shift+Z or Escape (Shift+Z and W also on OpenGL). F10 opens
the menu bar, and arrows and Enter run the item once. The Tags box and the search box of the Content Browser take letters,
spaces, Backspace, Delete, arrows, Ctrl+Z and held keys, and run no command for them. Alt+E does not open the Edit menu
from the 3D view; the comments of the gate say that this is intended.

## 2. WadTool, animation editor

Passed, on Vulkan, with the 3D view focused. Left and Right move by one frame (held: 8 key-downs, 8 frames), Up goes to the
start, Space starts and stops. Ctrl+V adds one frame, one Ctrl+Z takes one away and one Ctrl+Y brings it back. After
turning a bone twice (357, 52 and 107 degrees), one Ctrl+Z went back to 52 and the next to 357.

## 3. Tomb Editor, "+" of the panels

3.1. Passed: geometry loaded, "+" pressed without touching the geometry, click in the view: the object has its model
(12 triangles). On Vulkan and OpenGL.

3.2. Passed: the same after choosing LARA_EXTRA_ANIMS in the Items panel. On Vulkan.

3.3. **The Items panel has the fault that Imported Geometry had.** Load a wad: the panel shows (0) LARA as selected. Press
"+": the popup "Error: Select an item first.". Seen twice. After choosing an item by hand it works. Cause (from reading):
`ItemBrowserViewModel` selects the item while `_suppressEditorSync` is set, so the editor is not told, and its
`AddCommand` is the plain `AddItem`, without the `PlaceSelected` step that the geometry panel now has.

## 4. Tomb Editor, missing files

4.1. Passed: with the wad gone, the Content Browser names the file and its path. A click opens "Select a new file for
Wad", Cancel keeps the message and does not mark the level as changed, and choosing a file loads it.

4.2. Passed: the texture panel shows the whole message right after the level opens, in four lines, with the path wrapped.

4.3. Passed: a texture was loaded, its file deleted, "Reload" pressed and the dialog cancelled. The message names the file
and stays.

4.4. **A file dialog opened from a floating panel does not block the main window.** No wad loaded, Items panel floating:
click its preview, then click "Click here to load a WAD file." in the Content Browser. Two file dialogs are open, and the
first cannot be used until the second is closed. Seen twice. With the dialog opened from a docked panel first, a click in
another panel opened nothing. Not compared with an older build.

4.5. After the missing `cube.png` was replaced with another file through the message, the list above the map still shows
"cube (at $(LevelDirectory)\a rather...", while the map shows the new texture. Seen once.

## 5. WadTool, static editor

Passed: "Rotation: <0, 0, 0>", and after turning two rings "Rotation: <0, -11.750739, 53.224854>".

## 6. Tests

Debug, `TOMBEDITOR_VK_VALIDATION=1`: 26 passed, 0 failed, 0 skipped, no validation error in the results. The first five
classes are in TombEditor.Tests, and passed on `40571b48d` too.

| Class | Passed |
| --- | --- |
| `TombEditorPostedKeyTests` | 7 |
| `WpfTextureMapViewTests` | 2 |
| `ContentBrowserViewTests` | 4 |
| `ImportedGeometryBrowserViewTests` | 1 |
| `PortalWindowViewModelTests` | 3 |
| `DockCaptionTests` (DarkUI.WPF.Tests) | 1 |
| `WadToolKeyBindingTests` (WadTool.Tests) | 8 |

`PortalWindowViewModelTests` (run 4 item 4.2) and `WpfTextureMapViewTests` (run 4 item 5.1) failed in run 4 and pass now.

## 7. TombIDE, Ctrl+PageDown in the Script Catalog

A TRNG project from the template, with `Script.txt`, `English.txt` and `Extra.txt` open. A row of the grid was clicked
once, then the key was pressed three times.

| Script Catalog | Press 1 | Presses 2 and 3 |
| --- | --- | --- |
| floating, this build | the category changes, the tab stays | **the tab changes, the category stays** |
| floating, run 4 build | the tab changes, the category stays | the same |
| docked in the bottom group, both builds | the category changes, the tab stays | nothing happens |

7.1. **Floating, the fix works for the first press only.** Seen in five tries, also with the catalog maximized. After the
second press the title bar of the catalog is no longer the active one. Cause, a guess: the grid loses the keyboard focus
when the new category rebuilds it (`BuildColumns` clears the columns, and the focused cell goes with them). The next key
then comes from above the catalog, where `KeepsPageKeys` is not set. The row of the new category is highlighted in grey,
like a row without the focus.

7.2. The focus is lost when docked too, where the later presses do nothing. That is older than the fix.

7.3. With the focus in the search box of the floating catalog, three presses left the tab alone. A picture after one press
shows the category changing. In the editor the key switches the tab, as it should.

7.4. `CtrlPageDownInTheSearchBoxAndInTheGrid_SwitchesTheCategory_AndLeavesTheTab` cannot see this (from reading): it
raises one key on the grid itself, whether or not the grid has the focus.

## 8. Tomb Editor, title bar of an undocked panel

On `ac992de25`, Vulkan, 100 percent, the Items panel compared with the docked Texturing panel.

8.1. Passed: both title bars are 22 pixels high, with the same icons, colors and button background, for the active and
the inactive panel and with the pointer over each of the three buttons. The whole bar moves the window (tried at both
ends, in the middle, and near its upper and lower edge), the top edge resizes it, and maximize, restore, the menu and
close work.

8.2. **Maximized, the title bar is cut.** The window goes to -8,-8 with a size of 1936x1048, and nothing makes up for the
8 pixels: only 14 of the 22 rows of the bar are on the screen, the icons lose their upper part, and the close button is
cut on the right as well. The buttons still work. Not new: the maximized Script Catalog of section 7, on `40571b48d`, had
the same place and size.

## 9. For the owner

9.1. The shortcuts on a real keyboard, a held key included.

9.2. DirectX 11 was not tried in this run. On OpenGL, not tried: the list of the Items panel, a command that opens a dialog,
and the arrow keys, PageUp and PageDown.

9.3. Still open from run 4: its items 7.1, 7.2, 7.4 and 7.5.
