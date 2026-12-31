# AvalonEdit for WPF

The upstream editor uses Windows Forms to place completion and insight windows
and to hide the pointer during typing. This build calls MonitorFromPoint,
GetMonitorInfoW and ShowCursor directly. The monitor work area stays in device
pixels so AvalonEdit can apply its own DPI transform.

Run `./Libs/AvalonEdit/Build.ps1` from PowerShell to rebuild the local package.
The script verifies the upstream source archive against its SHA-256 digest.
The assembly identity matches the one referenced by CodeKit. The package
includes the upstream MIT license.

NuGet.config maps AvalonEdit to this directory. Keep the package version in
Directory.Build.props and the pack command in sync. Change the package version
when the contents change so existing NuGet caches cannot mask an update.
