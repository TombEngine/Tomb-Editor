# Windows report, run 3

Third run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, in the order of its
section "Run 3: what to check first". Run 2 is in `docs/windows-report-2.md`. Items are numbered for reference.
This report is pushed in parts while the run goes on; a section marked "in progress" is not finished.

## Summary

(in progress)

## Machine and commit

- Windows 11 Pro 10.0.26300 x64; keyboard layouts English (United Kingdom) (default, QWERTY) and Polish.
- GPU: NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91 (32.0.16.1091); also an Intel UHD Graphics. .NET SDK
  10.0.405; Vulkan SDK 1.4.370.0 (dxc 1.10.0.5607).
- Commit tested: `365e393555136dc8f272bc1a22eebf2bb4598f52` ("Order the checks of Windows run 3"), the tip of
  `claude/optimistic-cray-u36w42`. It already held the run 2 commits of `claude/windows-checks`, so the merge was a
  fast-forward; the results are on `claude/windows-checks`.
- Two monitors, both 1920x1080 at 125 percent: the primary, and a second one to its left (virtual desktop from X
  -1920). Run 2's two-monitor checks had the primary at 100 percent; this run could not change the scale (nobody at
  the machine), so the checks that need two different scales are not run (item 3).
- Every test run with `TOMBEDITOR_VK_VALIDATION=1`.

## Builds

| Build | Result |
| --- | --- |
| `Tomb Editor.slnx` Debug x64 | 0 errors, 814 warnings |
| `Tomb Editor.slnx` Release x64 | 0 errors, 809 warnings |

## 1. Start and close of the apps

Each app started for 30 seconds, its windows listed, then closed with `CloseMainWindow`.

| App | Debug | Release |
| --- | --- | --- |
| TombIDE | passed: window "TombIDE", responding, closed (exit 0) | passed, same |
| Tomb Editor | passed: window, responding, closed (exit 0) | passed, same |
| WadTool | passed: window, responding, closed (exit 0) | passed, same |
| SoundTool | passed: window "SoundTool - Untitled", responding, closed (exit 0) | passed, same |

No WARN, ERROR or FATAL line in the logs of these starts. The run 2 blocker (TombIDE's duplicate command id
`levels.rename`) is fixed.

## 2. Closing Tomb Editor, and the second monitor

Tomb Editor Debug on a separate user data folder (`TOMBEDITOR_USERDATA_DIR`). The palette was opened with the "Search
commands" button (log line `ShowCommandPalette`); it shows inside the main window.

| # | Check | Result |
| --- | --- | --- |
| 2.1 | Posted `WM_SYSCOMMAND SC_CLOSE`, palette never opened | passed: closed |
| 2.2 | SC_CLOSE after the palette was opened and closed by opening a menu | passed: closed (run 2 item 2 fixed) |
| 2.3 | SC_CLOSE with the palette left open | passed: closed |
| 2.4 | UI Automation `WindowPattern.Close`, palette closed by a menu, and palette left open | passed: closed both times |
| 2.5 | A real Alt+F4 (key events to the foreground editor) with the palette open | passed: closed; the log ends "Tomb Editor has exited cleanly." |
| 2.6 | Alt+F4 with the modal Options dialog in front | passed: only the dialog closed, the editor kept running |
| 2.7 | The unsaved changes prompt on these closes (Cancel keeps the editor) | not run: needs an edited level; for the owner |
| 2.8 | "Close window" on the taskbar | not run (it sends the same SC_CLOSE as 2.2 and 2.3) |
| 2.9 | Options keeps its place (run 2 item 5): moved and sized, closed by the Close button, OK and Cancel | passed: reopens at the same place and size each time; after a restart too; `state.windowPlacements` has `Options` |
| 2.10 | Main window moved to the second monitor (-1800,60, 1500x900), restart | passed: opens there; closed maximized there, opens maximized there and restores to that place |
| 2.11 | Level settings kept on the primary monitor while the main window is on the second, reopened after a restart and after the main window moved down 100 pixels | passed: opens on the primary at X 300; Y fitted to the work area (145 + 875 = 1020, the bottom of the work area) |
| 2.12 | WIN3-B: the same with the two monitors at different scales (the 33-pixel jump of run 2 item 22) | not run: both monitors were at 125 percent and nobody could change the scale; for the owner |

## 5. Agent references

`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: passed, exit 0, all four current
(`tombeditor-commands.md`, `wadtool-commands.md`, `soundtool-commands.md`, `tombide-projects-commands.md`).