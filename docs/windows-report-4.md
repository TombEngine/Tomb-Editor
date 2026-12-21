# Windows report, run 4

Fourth run of the checks of `docs/windows-checks.md` on the same Windows laptop, on 2026-12-21, for the merge with the
renderer branch. Run 3 is in `docs/windows-report-3.md`. Items are numbered for reference. This report is pushed in
parts while the run goes on; a section marked "in progress" is not finished.

## Summary

(in progress)

## Machine and commit

- Windows 11 Pro 10.0.26300 x64, the machine of run 3: NVIDIA GeForce RTX 3050 Laptop GPU (driver 32.0.16.1091) and an
  Intel UHD Graphics, .NET SDK 10.0.405, Vulkan SDK 1.4.370.0, Windows SDK 10.0.26100.0.
- Commit tested: `c73c5327f` ("Answer a missing graphics API as the refusal that callers expect; document the Graphics
  API option"), the tip of `claude/optimistic-cray-u36w42`, plus `6c6f5b8e5` (the room shaders of section 1). The merge
  into `claude/windows-checks` was a fast-forward.
- Two monitors, 1920x1080: the primary at 100 percent, the second at 125 percent.
- Tests with `TOMBEDITOR_VK_VALIDATION=1`. Up to three test processes ran side by side.

## 1. Room shaders

1.1. `dotnet build -t:CompileDesktopShaders` in `TombLib/TombLib.Rendering.Graphics`: passed, exit 0. The six
`RoomGeometry.*` files changed and are committed in `6c6f5b8e5`, pushed before the rest.

1.2. **`Skybox.*` is stale too, on all three APIs. Not committed, since only `RoomGeometry.*` was asked for.**
`Skybox.hlsl` is `#define LEVEL_OBJECT` and `#include "Object.hlsl"`. `Object.hlsl` got the bit 0x40000000 of the layer
(alpha cutoff at 0.5 for a layer with that bit), and the committed `Skybox` binaries do not have it: they mask the layer
with 0x7FFFFFFF where the source masks it with 0x3FFFFFFF. All six files (`.vs` and `.ps`, each `.spv`, `.glsl` and
`.dxbc`) come out different. Low impact (from reading the code): this shader draws only the horizon of the level, a
moveable of a wad, and only faces of imported geometry carry the bit. To fix: run the target and commit `Skybox.*`.

1.3. The other `.glsl` files (Gizmo, LevelObject, Object, ServiceSprite, Skinned, Sprite, Text) come out with one more
empty line at the end and no other change: the spirv-cross of this SDK. Put back, not committed.

1.4. For the document: the Windows SDK folder with `fxc` also has a `dxc` without SPIR-V support. When that folder comes
before the Vulkan SDK on the path, the target fails with MSB3073 on the first `dxc -spirv`. The Vulkan SDK must come
first.

## 2. Builds, start and close

| Build | Result |
| --- | --- |
| `Tomb Editor.slnx` Debug x64 | 0 errors, 884 warnings |
| `Tomb Editor.slnx` Release x64 | 0 errors, 879 warnings |

The four apps were started together on fresh user data folders, their windows read after 25 seconds, then closed with
`CloseMainWindow`. No warning or error in the logs besides those of the catalogs.

| App | Debug | Release |
| --- | --- | --- |
| TombIDE | passed: responding, closed (exit 0) | passed, same |
| Tomb Editor | passed: title "... [Vulkan] - Untitled", responding, closed (exit 0) | passed, same |
| WadTool | passed: title "WadTool [Vulkan]", responding, closed (exit 0) | passed, same |
| SoundTool | passed: responding, closed (exit 0) | passed, same |

## 3. Pixel tests per graphics API

`-p:WindowsRendererTests=true`, `TOMBEDITOR_RHI` set per run. Built once, then run with `--no-build`.

| Tests | DX11 | OpenGL | Vulkan (reference) |
| --- | --- | --- | --- |
| TombEditor.Core.Tests, `LevelRendering` | 81 passed | 81 passed | 81 passed |
| TombLib.Rendering.Graphics.Tests, `PreviewRendering` | 43 passed | 43 passed | 43 passed |

`SelectionMaskTests`, `SelectionHalvesRenderingTests` and `SplitArrowRenderingTests` are among them. Checked that each
run used its own API: the runs loaded the `net10.0-windows` build; with `TOMBEDITOR_VK_VALIDATION` unset,
`SelectionMaskTests` passes on DX11 and OpenGL and is skipped on Vulkan; an unknown name in `TOMBEDITOR_RHI` fails.

