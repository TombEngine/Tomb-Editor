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
