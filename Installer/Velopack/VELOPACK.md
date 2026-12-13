# Velopack releases of the Tomb Editor suite

The suite (Tomb Editor, WadTool, SoundTool and TombIDE) ships as one Velopack package with the id `TombEngine.TombEditor`, with `TombEditor.exe` as
its main executable, in two channels: `stable` and `nightly`. The tools check the GitHub releases of
[TombEngine/TombEditorReleases](https://github.com/TombEngine/TombEditorReleases) for a newer version of the channel they were installed from: Help,
Check for Updates in Tomb Editor, and Help, Check for TombIDE Updates in TombIDE.

## Packing a release

You need only the .NET 10 SDK and a clone of this repository. The Toolkit and IrisScript packages are in the repository (`Libs/Nickelony`,
`Libs/NGScripter`), and everything else comes from nuget.org. The vpk tool comes from the tool manifest of the repository
(`dotnet-tools.json`), and the script restores it.

```powershell
./Installer/Velopack/Pack-Suite.ps1 -Version 2.1.7 -Channel stable
```

The script:

1. Publishes the shipped executables (framework-dependent, x64) into a fresh folder, `artifacts\velopack\work\publish`. It never packs from
   `BuildRelease`, which keeps whatever earlier builds left there.
2. Copies only what its allowlist names into a fresh staging folder, `artifacts\velopack\work\stage`. It ships the executables by name, the
   assemblies and their runtime files, the satellite resource folders, and the data folders `Assets`, `Catalogs`, `Configs` (only the shipped
   `Languages`), `Rendering`, `Resources`, `TIDE` and `runtimes\win-x64`. It fails on anything else at the top of the publish, and on a missing
   required file. Symbols (`.pdb`), logs, levels (`.prj2`), the WinForms `TombIDE.exe` and folders of other target frameworks never ship. The list of
   what ships is written to `artifacts\velopack\work\stage-<version>.txt`.
3. Packs the staging folder with vpk into `artifacts\velopack\releases\<channel>`. When that folder already holds earlier releases of the channel,
   vpk also writes a delta package from the latest one.

vpk checks that the main executable calls `VelopackApp.Build()...Run()` in its own `Main`, so each tool keeps that call there:
`SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.TombEditor, args).Run();`. A helper that hides the call fails the pack.

Each release of a channel needs a higher version than the one before. Use the version that CI stamps (`2.1.<run number>`), or count up by hand.

The output folder then holds:

| File | What it is |
| --- | --- |
| `TombEngine.TombEditor-<channel>-Setup.exe` | The installer. It installs the .NET 10 Desktop Runtime when it is missing, installs into `%LocalAppData%\TombEngine.TombEditor` and makes the Tomb Editor shortcuts. |
| `TombEngine.TombEditor-<version>-<channel>-full.nupkg` | The full package (about 360 MB, most of it the TombIDE templates and the assets). |
| `TombEngine.TombEditor-<version>-<channel>-delta.nupkg` | The delta from the previous release, when the folder held one. A release that changes only code is a few hundred KB. |
| `releases.<channel>.json`, `assets.<channel>.json`, `RELEASES-<channel>` | The feed files that the updater reads. |
| `TombEngine.TombEditor-<channel>-Portable.zip` | A portable copy, which updates itself in place. |

An install downloads the delta only when it holds the full package of its own version in its `packages` folder. Setup keeps it there. A
freshly extracted portable copy does not, so its first update downloads the full package and later updates download deltas.

## Publishing a release (the owner's step)

Nothing in the repository uploads. To publish:

1. Bring the earlier releases of the channel into the output folder first, so vpk can make the delta. vpk can download them:

   ```powershell
   dotnet vpk download github --repoUrl https://github.com/TombEngine/TombEditorReleases --channel stable --outputDir artifacts\velopack\releases\stable
   ```

   For the nightly channel, add `--pre`.
2. Pack the release (see above).
3. Upload it as a GitHub release of TombEngine/TombEditorReleases. vpk can do it with a token that can write releases:

   ```powershell
   $env:VPK_TOKEN = "<a token with write access to the releases>"
   dotnet vpk upload github --repoUrl https://github.com/TombEngine/TombEditorReleases --channel stable --outputDir artifacts\velopack\releases\stable --publish --releaseName "Tomb Editor 2.1.7" --tag v2.1.7
   ```

   Mark nightly releases as pre-releases (`--pre`). Each channel reads only its own feed file (`releases.<channel>.json`), so a nightly install
   never sees a stable release and the other way round.
   Keep the token out of the command line; vpk reads `VPK_TOKEN`.

The GitHub source of Velopack reads only the newest page of releases (about ten). Keep the latest stable release among them: when more nightly
pre-releases pile up after it, stable installs no longer see it and report that they are up to date. Delete old nightlies, or publish the
nightly channel to a repository of its own (then change `SuiteUpdater`).

The feed starts fresh with the first Velopack release: no older version is back-filled, so the feed holds no versions from before Velopack.
Installs made by the NSIS installer are not updated in place. Their users install the Velopack package once, and the first start copies their
settings over.

## Where the tools keep user data

An update replaces the install folder (`current`), so nothing the user changes lives there:

| What | Where |
| --- | --- |
| Settings of each tool, its log, Tomb Editor's untitled autosaves | `%AppData%\TombEditor\<Tool>\` (`TombEditor`, `WadTool`, `SoundTool`, `TombIDE`) |
| Suite theme, user themes, geometry import and export presets | `%AppData%\TombEditor\Shared\` |
| Recent files of Tomb Editor, WadTool and SoundTool (.NET user settings) | `%LocalAppData%\Tomb_Engine_Team\<exe>_Url_<hash>\<version>\user.config`; each new version copies the newest earlier file |

On the first start of each tool, the settings of an old install are copied, never moved. The script looks in this order: the folder of the
executable, the folder of the NSIS installer (its uninstall key), then `C:\Tomb Editor`. A marker file `Migrated.txt` in each folder makes this
happen once. Delete the marker to copy the old settings again.

## Install hooks

On install and on every update, Tomb Editor registers `.prj2`, `.wad2` and `.trproj` for the current user, with no administrator rights. It also
makes Start menu shortcuts for WadTool, SoundTool and TombIDE, each with its own taskbar identity, so the tools keep separate taskbar buttons.
Velopack makes the Tomb Editor shortcuts itself. The uninstaller removes both. A file type that the user gave to another program in the Windows
settings stays with that program, and so does a shortcut of the same name that points somewhere else. A portable copy registers nothing, since it
has no uninstall. A failing hook never fails the install; it writes `ShellIntegration.log` in the install folder. The OCX
registration helper of TombIDE stays an on-demand elevated launch.

## How an update runs

1. Help, Check for Updates reads the feed of the channel the suite was installed from.
2. The tool downloads the update, then asks about its own unsaved work.
3. It asks every other running tool to close, all at once. Each tool asks its user about unsaved work, and refuses when the user cancels. A Tomb
   Editor batch build always refuses. A tool that agrees exits right away, so when another tool refuses, the ones that agreed are already closed;
   the update is then not applied.
4. The tool asks about its own work once more (the user may have changed something while the others answered), and closes normally, saving its
   layout and settings. Last thing before the process ends, it starts the update, which Velopack applies once the process has exited. Tomb Editor
   starts again on the new version; TombIDE does not, because Velopack can start only the main executable.

A downloaded update is never applied at the next start of a tool: only this handshake applies it.

## Trying a release locally

These environment variables keep a trial run away from your real data:

| Variable | Effect |
| --- | --- |
| `TOMBEDITOR_USERDATA_DIR` | The tools keep their user data in this folder, not `%AppData%\TombEditor`. They copy old settings only from their own folder or from `TOMBEDITOR_LEGACY_INSTALL_DIR`, never from an install of the machine. |
| `TOMBEDITOR_LEGACY_INSTALL_DIR` | The old install folder that the first start copies settings from. |
| `TOMBEDITOR_UPDATE_FEED` | A local folder (such as `artifacts\velopack\releases\stable`) or web address that the update check reads in place of GitHub. |
| `TOMBEDITOR_SKIP_SHELL_INTEGRATION` | The install and update hooks register no file types and make no shortcuts. |

Extract the `Portable.zip` of one release into a scratch folder to try an update without the installer, and set the variables above before you
start a tool from its `current` folder. Then pack a newer version into the same output folder, set `TOMBEDITOR_UPDATE_FEED` to that folder, and
check for updates. Do not run `Setup.exe` for a trial: it writes the uninstall entry, the shortcuts and, unless
`TOMBEDITOR_SKIP_SHELL_INTEGRATION` reaches its hooks, the file types into your real profile.
