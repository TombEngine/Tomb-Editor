# Windows report, run 6

Blockers: none.

Sixth run on the same Windows laptop, on 2026-12-22: only the section "Run 6: the fixes of run 5" of
`docs/windows-checks.md`, plus a short try of DirectX 11. Run 5 is in `docs/windows-report-5.md`.

## Summary

All five fixes of run 5 work. After every file dialog all windows took mouse and keyboard again, and the program stayed in
front.

Found, none of it new with these fixes:

- **On the 125 percent monitor the buttons in the title bar of an undocked panel do nothing**, and the lowest part of the
  bar of a maximized panel does not drag it (item 2.3). The same on `ac992de25`.
- `ScriptCatalogViewTests.CtrlPageDownInTheCatalog_SwitchesTheCategory_AndLeavesTheTab` failed in one of five runs (item
  6.1). It also failed once in run 1 and once in run 2.
- A panel that was maximized when the program closed has lost its normal size after the restart (item 2.5). The same on
  `ac992de25`.
- With the pointer on the 125 percent monitor at the start, the main window opens smaller than it was saved (item 2.6). The
  same on `ac992de25`.

Not run, for the owner: section 8.

## Machine and commit

- The machine of run 5. Primary monitor at 100 percent, second at 125 percent, to the left of it.
- Commit tested: `f97f79760` ("Fix the faults of the fifth Windows run"), from `claude/optimistic-cray-u36w42`.
  `Tomb Editor.slnx` Debug x64: 0 errors, 884 warnings.
- `e5e1682a7` ("Run the dispatcher in the test of the renamed texture") came during the run. It changes one test and no
  program code. It is merged too; only TombEditor.Tests was built again, and its two classes ran from that build.
- "The build before the fixes" is the Debug build of `ac992de25`, merged as `35fd12a4a`.
- Vulkan, but for section 7. Mouse and keys were sent by a script.

## 1. File dialogs (item 4)

Passed. The Items panel was floating for all of this. While a dialog is open, Windows reports every other window of the
program as disabled, and clicks into them did nothing and opened no second dialog. After it closed, each time: all windows
enabled, the program in front, a click and a key work in the main window, and a drag of the title bar and a key in the
panel.

| Dialog opened from | Dialog | OK | Cancel | Escape |
| --- | --- | --- | --- | --- |
| the main window | wad, texture | passed (texture) | passed (wad) | passed (wad) |
| the floating Items panel | wad | passed | passed | passed |
| the level settings | folder of the game | passed | passed | passed |
| the level settings | file of the executable | passed | passed | passed |

1.1. In the level settings the main window and the panel stay blocked after the file dialog, as they should, because the
settings are still open. The settings take mouse and keys at once. After closing them every window takes input.

1.2. Also tried, because the fix touches them, all passed: "Browse" in the material editor (OK, Escape), "Export rooms",
"Import rooms" and "Save level as" (Escape), and the replacement of a missing texture (OK, Cancel).
For the material editor, the import and the replacement only the enabled windows and the front window were looked at.

1.3. TombIDE, with the Script Catalog floating, passed: "Open File" from the editor (OK, Escape) and with the catalog in
front (Cancel), and "Save As" (Escape).

## 2. A maximized undocked panel (item 1)

2.1. Passed at 100 percent: all 22 rows of the bar, the three buttons and all edges are on the screen. A drag restores the
window from the first to the last row of the bar (screen rows 1, 11, 20 and 21), and not from below it (row 24). The restore
button and a double click work. After restore the title bar looks as before.

2.2. Passed after a restart with the panel maximized (100 percent): it comes back maximized, with the whole bar, and a drag
at its lower edge restores it.

2.3. At 125 percent the whole bar and all edges are on the screen, but two things do not work:

- **The buttons in the title bar do nothing.** Steps: move the undocked Items panel to the 125 percent monitor (also with
  Win+Shift+Left), click the maximize, the restore or the menu button. Expected: they work as at 100 percent. Happened:
  nothing, with the panel maximized or not. A double click on the bar does maximize it. Back on the 100 percent monitor the
  buttons work. The close button was not clicked.
- **The lowest rows of the maximized bar do not drag.** The bar is 28 rows high there. A drag from screen row 2, 14 or 20
  restores the window, from row 24 or 27 nothing happens.

Both happen on `ac992de25` too: maximize and restore do nothing, and a drag works to row 13 and not from row 16. Cause, a
guess: the `WindowChrome` of AvalonDock (`Microsoft.Windows.Shell`) turns the pointer position into units with the scale of
the system (100 percent here) and not with that of the monitor. It fits the numbers: 26 + 5 = 31 pixels, less the 9 outside
of the screen, is row 22. If so, a laptop with one monitor at 125 percent does not have this fault. Not tried.

2.4. At 125 percent a line of the panel background, 1 pixel wide, is left above and beside the maximized bar. The margin of
8 is 10 pixels there, and the frame outside of the screen is 9. Cosmetic.

2.5. After a restart with the panel maximized, restoring it gives the size of the maximized window (1936x1048, before
330x230). On `ac992de25` the same (1550x830 at 100 percent, from 1938x1038 at 125 percent).

2.6. Seen by the way: the main window was saved as 1600x940 and opened as 1536x826 when the pointer was on the 125 percent
monitor at the start. That is the work area of the primary monitor divided by 1.25. The smaller size is then saved. Seen on
both builds. On `ac992de25`, with the size put back and the pointer on the 100 percent monitor, it opened as 1600x940.

## 3. TombIDE, Ctrl+PageDown in the Script Catalog (item 2)

Passed, floating and docked, with three files open. A click on a row, then three presses: the category changed each time
(Mnemonic Constants, Enemy Damage Values, Keyboard Scancodes, OCB List), the tab stayed, and the catalog kept the focus.

3.1. An arrow key then moves in the grid. Docked, Ctrl+PageUp goes back the same way, and in the editor Ctrl+PageDown still
switches the tab.

3.2. Ctrl+C: after the change by key and after the change with the box, the footer names the same column ("Decimal Value"
for Enemy Damage Values). After the key and one arrow press, Ctrl+C copied that column ("35").

3.3. Right after a change by key a cell has the focus but no row is selected, and Ctrl+C copies nothing until an arrow key
or a click selects one. Not compared with the build before the fixes.

## 4. Tomb Editor, "+" in the Items panel (item 3)

Passed: wad loaded, "+" pressed without choosing an item, click in the view: LARA is placed. No message.

## 5. Tomb Editor, the name of a replaced texture (item 5)

Passed: `brick.png` loaded, the file moved away, "Reload", Cancel, then the message on the map clicked and `other-name.png`
chosen. The box and the open list both show "other-name (at $(LevelDirectory)\other-name.png)", and the map shows the
texture.

## 6. Tests (item 6)

Debug, `TOMBEDITOR_VK_VALIDATION=1`.

| Class | Result |
| --- | --- |
| `ScriptCatalogViewTests` (TombIDE.ScriptingStudio.Tests) | first run 42 of 43, second run 43 of 43 |
| `DockCaptionTests` (DarkUI.WPF.Tests) | 1 of 1 |
| `ThreadWindowsBlockTests` (TombLib.Tests) | 1 of 1 |
| `ItemBrowserViewTests` (TombEditor.Tests) | 1 of 1 |
| `WpfTextureMapViewTests` (TombEditor.Tests, from `e5e1682a7`) | 3 of 3 |

6.1. The failure of the first run: `CtrlPageDownInTheCatalog_SwitchesTheCategory_AndLeavesTheTab`, "Assert.IsTrue failed.
The catalog takes the key.", line 1170. It passed in the second run of the class and in three runs of the four CtrlPageDown
tests. It is older than these fixes: it failed in run 1 and in run 2, and passed when repeated there too. By hand the key
works (section 3). The cause is not known.

6.2. The new test `CtrlPageDownInACellOfTheGrid_KeepsTheFocusInTheGrid_SoThatTheNextKeySwitchesTheCategoryToo` passed in all
five runs.

## 7. DirectX 11

Passed: Tomb Editor starts on DirectX 11 and opens a level, the camera turns with the right mouse button and with the keys,
and Q and Ctrl+Z run once each, with the 3D view focused and with the sector grid focused. No error in the log.

## 8. For the owner

8.1. The buttons of an undocked panel on a single monitor at 125 percent (2.3).

8.2. Not tried: OpenGL, the file dialogs of WadTool and SoundTool, and a real keyboard.
