# Windows report, run 13

Thirteenth run on the same Windows laptop, in the night to 2026-12-26: "Run 13" of `docs/windows-checks.md` on
`claude/optimistic-cray-u36w42`, commit `d6c2ad85015a2934249703efb4b236f33004ee71`. The whole run stayed on this
commit. Run 12 is in `docs/windows-report-12.md`. Nothing was fixed and no test was changed.

"New" is this commit. "Old" is `74bd1809d` (the state of run 12), used to tell a new fault from an old one. The
pictures and measured files are in `docs/windows-report-13/`. The run used one screen, 1920 by 1080 at 100 percent,
the Release build unless a line says Debug, and copies of levels with settings of their own.

**This report is being written while the run goes on. Points without a section were not reached yet.**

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

**Skipped: everything with two monitors of 100 and 150 percent.** The second screen was off. This needs the owner.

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
