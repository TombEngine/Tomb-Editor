# Building and testing on Linux

The suite is a Windows program, but all of it compiles on Linux, and a good part of its tests runs there. A Linux build
is a compile check, never a build to ship. What needs WPF, a real GPU or Windows itself is checked on Windows:
[windows-checks.md](windows-checks.md).

## Build

1. The SDK: `apt-get install -y dotnet-sdk-10.0` on Ubuntu; any 10.0 feature band satisfies `global.json`.
2. `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64` from the repository root.

`Directory.Build.props` sets `EnableWindowsTargeting` off Windows, so the WPF projects restore the reference packs of
the Windows Desktop. A Windows build does not see it. WPF writes temporary `*_wpftmp.csproj` files while a project
builds, so do not stage everything (`git add -A`) during a build.

## Tests

- **Projects that target plain .NET** (`TombLib.Data.Tests`, `TombLib.Scripting.Tests`,
  `TombLib.Rendering.Graphics.Tests`, `TombEditor.Core.Tests`, `WadTool.Core.Tests`): `dotnet test`, or the script
  below.
- **The others** ask for the `Microsoft.WindowsDesktop.App` runtime, which exists on Windows only. After a Debug build,
  run `Tools/CloudSession/run-tests-linux.sh <TestProject> [...] [-- dotnet test arguments]`. It takes that runtime out
  of the built `runtimeconfig.json` and puts the Unix build of System.Drawing.Common 6.0 beside the tests, which needs
  `libgdiplus`.

A test that needs WPF, `kernel32.dll` or an STA thread still fails. `Tools/CloudSession/linux-test-baseline.txt` lists
them by project and method, without the rows of data tests: a failure outside of the list is new. `--new` prints only
those, and `--failures` prints the failures as lines of the list. A new test that needs a window goes into the list.

- Write the list without the Vulkan variables below: with them the renderer tests of the WPF projects run instead of
  skipping, and start WPF.
- `TombIDE.ScriptingStudio.Tests` is not in the list: it needs about 10 GB of memory.
- The script and the list are scaffolding for the time that work happens on Linux, with `EnableWindowsTargeting`.

## Renderer

The renderer runs on software Vulkan (Lavapipe), as in `.github/workflows/renderer-tests.yml`:

```
apt-get install -y mesa-vulkan-drivers vulkan-validationlayers
export TOMBEDITOR_VK_VALIDATION=1
export VK_DRIVER_FILES=$(find /usr/share/vulkan/icd.d -name 'lvp_icd*.json' -print -quit)
```

Drawing into a surface in memory and reading it back works, so `TombLib.Rendering.Graphics.Tests` and the render tests
of `TombEditor.Core.Tests` run. The tests of a window surface need a display. With `TOMBEDITOR_RENDER_DIR` set to a
folder, the tests of the arrows and the halves write their pictures there.

### Shaders

The compiled shaders are in the repository, so no build needs a shader compiler. A changed `.hlsl` file needs all its
binaries again, which only Windows can write: `dotnet build -t:CompileDesktopShaders` in
`TombLib/TombLib.Rendering.Graphics`, with `dxc`, `spirv-val` and `spirv-cross` of the Vulkan SDK and `fxc` of the
Windows SDK on the path, the Vulkan SDK first, because the `dxc` of the Windows SDK writes no SPIR-V.

To test a change on Linux, compile the SPIR-V of that shader with glslang and rebuild it with `dxc` later:

- vertex: `glslangValidator -D -V -S vert -e vs_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets --invert-y`;
- pixel: `glslangValidator -D -V -S frag -e ps_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets
  --hlsl-dx-position-w`.

The constant buffer of the views has to have one layout under the Direct3D and the std140 rules, since both read the
same bytes. A storage buffer starts at register t8 on Direct3D 11, after the textures, and at binding 3 on Vulkan and
OpenGL.

## Goldens

`TE_UPDATE_GOLDENS=1` writes the goldens of a test run again and fails it on purpose. Where Windows gives other bytes
(images read by GDI+, compiled levels with quantized pages) there is a golden per platform; the `*.windows.txt` files
and the `WindowsGolden` tests can only be written and run on Windows. Never write a golden again just because its test
fails.
