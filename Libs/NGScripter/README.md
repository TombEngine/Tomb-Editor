# IrisScript packages

This folder is a NuGet feed. It holds the IrisScript libraries of the NG_Scripter.NET repository: IrisScript.Core, IrisScript.Compiler
and IrisScript.LanguageService, each with its symbols (`.snupkg`). TombLib.Scripting.IrisScript uses them, so a clone of this repository
and CI build without NG_Scripter.NET next to it. `NuGet.config` maps `IrisScript.*` to this folder only.

Source: NG_Scripter.NET commit d2e7e49ae3baa45b6fa31be222933e0bf75531db (develop), version 1.0.0-ng.25.gd2e7e49.

The version is `IrisScriptVersion` in `Directory.Build.props`. It names its source: `<version>-ng.<number of commits>.g<short commit>`.

Besides the assemblies, the packages carry two kinds of files under `data/`:

- `scripter_constants.txt`, from IrisScript.Core;
- the grammar files of the language service.

TombLib.Scripting.IrisScript copies them to the output, as the project references did. `Libs/IrisScript.Pack.targets` adds them while
packing, so NG_Scripter.NET itself needs no change.

## Moving to a new commit of NG_Scripter.NET

Commit the change in NG_Scripter.NET first, then run:

```powershell
./Libs/Update-NGScripterPackages.ps1 -Source C:\path\to\NG_Scripter.NET
```

Without `-Source`, the script uses NG_Scripter.NET next to the main checkout of this repository. It packs the three libraries and
replaces the packages here. It then sets `IrisScriptVersion` and the source line above. Build, test, and commit the folder and the
version together.

Refresh at real milestones, not for every commit. Each refresh adds about 1 MB to the history of the repository, and that never shrinks.

## Working on both repositories at once

Build with `-p:UseLocalNGScripter=true` to use the projects of a NG_Scripter.NET checkout in place of the packages. Changes there then
show up without a refresh.

- The checkout is `..\NG_Scripter.NET` next to this repository. From a worktree or another layout, name it with
  `-p:NGScripterRoot=C:\path\to\NG_Scripter.NET`.
- Visual Studio takes no `-p` switch. Set the environment variables `UseLocalNGScripter=true` (and `NGScripterRoot`) before you
  start it.

Packing refuses to reuse the version that `IrisScriptVersion` already names, because NuGet never extracts a cached version again.
Commit the change in NG_Scripter.NET first; `-Force` is only for a version nobody has restored yet. `-AllowDirty` packs uncommitted
changes for a trial, under a `.dirty.<time>` version that is never committed.
