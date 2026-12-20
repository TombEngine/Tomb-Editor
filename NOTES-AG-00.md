# NOTES: AG-00, compile check off Windows

## What was built

- `Directory.Build.props`: off Windows (`$(OS)` is not `Windows_NT`), `EnableWindowsTargeting` defaults to `true`, so
  the WPF projects restore the Windows Desktop reference packs on Linux.
- `TombLib/TombLib.Rendering/HlslShaderCompile.targets`: off Windows and with no `FxcPath` given, `HlslStubShaders`
  defaults to `true`. The new `StubHlslShaders` target writes each `.cso` as an empty placeholder (with a build
  warning) instead of calling `fxc.exe`; `ResolveFxcPath` and the `fxc` call are skipped. Passing `FxcPath` or
  `HlslStubShaders=false` restores the normal path.

## How a cloud session builds

1. Install the SDK from the Ubuntu archive: `apt-get install -y dotnet-sdk-10.0` (10.0.1xx satisfies `global.json`).
2. `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64` from the repository root.

Checked on Ubuntu 24.04 with SDK 10.0.116: the whole solution, test projects included, builds with 0 errors.

## What is not verified

- Tests do not run on Linux: every test project needs the `Microsoft.WindowsDesktop.App` runtime, which exists only on
  Windows. Linux sessions are compile checks only.
- A Linux build has empty shaders and cannot render. It is never a build to ship.

## Check on Windows

- `dotnet build "Tomb Editor.slnx" -c Release -p:Platform=x64` still finds `fxc.exe` and embeds real shaders (the
  "Using fxc.exe" message appears and no placeholder warning).
- Both changes are temporary scaffolding for the cloud work and can be reverted once the agent work is merged.
