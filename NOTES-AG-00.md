# NOTES: AG-00, compile check off Windows

## What was built

- `Directory.Build.props`: off Windows (`$(OS)` is not `Windows_NT`), `EnableWindowsTargeting` defaults to `true`, so
  the WPF projects restore the Windows Desktop reference packs on Linux.
- AG-00 also let `TombLib/TombLib.Rendering/HlslShaderCompile.targets` write empty placeholder shaders off Windows,
  because `fxc.exe` is Windows-only. The new renderer (`wpf_new_renderer`, merged into the agent work after wave 1)
  ships its shaders precompiled as SPIR-V and deleted that file, so the switch is gone and nothing else is needed.

## How a cloud session builds

1. Install the SDK from the Ubuntu archive: `apt-get install -y dotnet-sdk-10.0` (10.0.1xx satisfies `global.json`).
2. `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64` from the repository root.

Checked on Ubuntu 24.04 with SDK 10.0.116: the whole solution, test projects included, builds with 0 errors.

## What is not verified

- The test projects need the `Microsoft.WindowsDesktop.App` runtime, which exists only on Windows; the runner below
  runs the tests that do not touch WPF. Tests that need WPF or Windows are checked on Windows only.
- A Linux build is a compile check. It is never a build to ship.

## Check on Windows

- The `EnableWindowsTargeting` default is temporary scaffolding for the cloud work and can be reverted once the agent
  work is merged.

## Running tests on Linux

`Tools/CloudSession/run-tests-linux.sh <TestProject> [...] [-- dotnet test arguments]` runs a built test project
without the Windows Desktop runtime: it removes that runtime from the built `runtimeconfig.json` and adds
System.Drawing.Common 6.0 with Unix support (install `libgdiplus`). Tests that need WPF or Windows still fail;
`Tools/CloudSession/linux-test-baseline.txt` lists those that fail on the integration branch, so a failure outside the
list is new. It was regenerated after wave 3 and the quick wins were merged, and lists TombLib.Scripting.Tests too
(Windows paths): about 3,410 tests of the listed projects pass on Linux there (for example 691 of 798 in TombLib.Tests,
211 of 1485 in TombEditor.Tests, 1165 of 2669 in TombIDE.Core.Tests, 756 of 927 in TombLib.Scripting.Tests).
TombIDE.ScriptingStudio.Tests is left out (memory). Generate it without the Vulkan variables below: with them, the
renderer tests of TombLib.Tests run instead of skipping, and one of them needs an STA thread. Ten renderer tests of
WadTool.Tests and TombEditor.Tests stay in the list although they skip without the variables: with them they start WPF.
Besides WPF, some tests need Windows itself: the TombIDE project fixtures stamp version resources through
`kernel32.dll`, and the renderer's input tests need an STA thread.

The new renderer's own tests (TombLib.Rendering.Graphics.Tests, plain net10.0) run on Linux on software Vulkan, as
in its CI workflow `renderer-tests.yml`: install `mesa-vulkan-drivers` and `vulkan-validationlayers`, set
`TOMBEDITOR_VK_VALIDATION=1` and `VK_DRIVER_FILES` to the Lavapipe ICD (the script's header shows how), and all 33
pass except the window surface tests (X11, Wayland, Metal), which need a display or macOS. Offscreen rendering and
readback work, so renderer code such as the look tool (AG-05) can be tested in a cloud session.

Both files are temporary scaffolding and go with the rest of AG-00.
