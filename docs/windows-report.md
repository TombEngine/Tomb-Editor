# Windows report

Results of the checks of `docs/windows-checks.md` on a Windows laptop. Work in progress: this file is updated as the
checks run.

## Machine and commit

- Commit tested: `e566aae4ac4c68d2fd5f6b0fe7e6a29b160072d1` (tip of `claude/optimistic-cray-u36w42`,
  "List the Windows checks of the detached halves geometry and the smart raise"). The results are on the branch
  `claude/windows-checks`.
- Windows 11 Pro 10.0.26300, x64. Keyboard layouts: English (United Kingdom) (default, QWERTY), Polish.
- GPU: NVIDIA GeForce RTX 3050 Laptop GPU, driver 610.91 (Windows driver version 32.0.16.1091, 2026-07-29), Vulkan
  1.4.341. Also an Intel UHD Graphics (integrated) with driver 31.0.101.5333; the tests ran on the NVIDIA GPU (the
  discrete one, as the Vulkan loader lists it first).
- .NET SDK 10.0.405.
- dxc 1.10.0.5607 (b6a4228f9), from the Vulkan SDK 1.4.370.0.

## How the checks were run

- Builds: `dotnet build "Tomb Editor.slnx" -c Release -p:Platform=x64` and `-c Debug`, then the four tools of the
  "Build the tools" step of `.github/workflows/job_build.yml` in Release.
- Tests: every project under `Tests/` with `dotnet test -c Release -p:Platform=x64 --no-build`, a trx logger and the
  filters of `job_build.yml` (`TestCategory!=Performance` for TombLib.Scripting.Wpf.Tests, `TestCategory!=Manual` for
  TombLib.Workbench.Tests, `TestCategory!=Performance&TestCategory!=Dump` for TombIDE.ScriptingStudio.Tests). The
  projects that CI does not run (TombEditor.Core.Tests, TombLib.Rendering.Graphics.Tests) ran without a filter.
- `TOMBEDITOR_VK_VALIDATION=1` was set for every test run. Without it, every Vulkan test ends inconclusive ("Requires
  Vulkan validation layers" / "Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host"), so a plain `dotnet test` on
  Windows does not exercise the GPU at all. The validation layer comes with the Vulkan SDK.

## Builds

| Build | Result |
| --- | --- |
| Release, solution | passed, 0 errors, 980 warnings |
| Debug, solution | passed, 0 errors, 985 warnings |
| Tools (ViewRender, DarkUiAbRender, DependencyAudit, IconPipeline), Release | passed |

The builds also warn NU1902/NU1903: SixLabors.ImageSharp 3.1.8 has known moderate and high severity
vulnerabilities (GHSA-rxmq-m78w-7wmc, GHSA-v76p-62qx-wwq2, GHSA-wmxv-xphr-5c9g, GHSA-jjfr-hcj7-qf5w), referenced by
TombLib.Data and the projects above it.

## Shaders

`dotnet build -t:CompileShaders -p:Platform=x64` in `TombLib/TombLib.Rendering.Graphics` changed exactly two files,
the glslang-built ones:

| File | glslang (bytes) | dxc (bytes) |
| --- | --- | --- |
| `Shaders/RoomGeometry.vs.spv` | 9240 | 9300 |
| `Shaders/RoomGeometry.ps.spv` | 15220 | 14032 |

`spirv-val` (run by the target) accepted both. The render tests pass with the glslang files and with the dxc files
alike (same results before and after): TombLib.Rendering.Graphics.Tests 30 passed, 3 inconclusive (the Wayland, X11
and Metal surface tests, which run only on Linux or macOS); the `Vulkan` category of TombLib.Tests (8), TombEditor.Tests
(17) and WadTool.Tests (16) all passed. Committed in "Rebuild the RoomGeometry shaders with dxc on Windows".

## Tests

Running.
