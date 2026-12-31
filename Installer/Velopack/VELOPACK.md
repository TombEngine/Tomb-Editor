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
   `Languages`), `Extensions` (those that come with the programs), `Licenses`, `Rendering`, `Resources`, `TIDE` and `runtimes\win-x64`. It fails on anything else at the top of the publish, and on a missing
   required file. Symbols (`.pdb`), logs, levels (`.prj2`), the File Association tool of older builds and folders of other target frameworks never ship. The list of
   what ships is written to `artifacts\velopack\work\stage-<version>.txt`.
3. Packs the staging folder with vpk into `artifacts\velopack\releases\<channel>`. When that folder already holds earlier releases of the channel,
   vpk also writes a delta package from the latest one.

vpk checks that the main executable calls `VelopackApp.Build()...Run()` in its own `Main`, so each tool keeps that call there:
`SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.TombEditor, args).Run();`. A helper that hides the call fails the pack.

Each release of a channel needs a higher version than the one before. Use the version that CI stamps (`2.1.<run number>`), or count up by hand.

The output folder then holds:

| File | What it is |
| --- | --- |
| `TombEngine.TombEditor-<channel>-Setup.exe` | The installer. It installs the .NET 10 Desktop Runtime and the Visual C++ runtime (x64 and x86, 14.40 or later) when they are missing, installs into `%LocalAppData%\TombEngine.TombEditor` and makes the Tomb Editor shortcuts. |
| `TombEngine.TombEditor-<version>-<channel>-full.nupkg` | The full package (about 360 MB, most of it the TombIDE templates and the assets). |
| `TombEngine.TombEditor-<version>-<channel>-delta.nupkg` | The delta from the previous release, when the folder held one. A release that changes only code is a few hundred KB. |
| `releases.<channel>.json`, `assets.<channel>.json`, `RELEASES-<channel>` | The feed files that the updater reads. |
| `TombEngine.TombEditor-<channel>-Portable.zip` | A portable copy, which updates itself in place. It installs no runtime: a PC without the ones that Setup installs needs them by hand. |

An install downloads the delta only when it holds the full package of its own version in its `packages` folder. Setup keeps it there. A
freshly extracted portable copy does not, so its first update downloads the full package and later updates download deltas.

## Checking Setup on a clean Windows

Use a virtual machine or Windows Sandbox with Windows 10 or 11 and an internet connection, but without the .NET 10 Desktop Runtime and without
any "Microsoft Visual C++ 2015-2022" or "Microsoft Visual C++ v14" Redistributable, x64 or x86 (Settings > Apps).

1. Start `Setup.exe`. It names three missing parts: .NET 10 Desktop, Visual C++ 2022 Redist (x64) and Visual C++ 2022 Redist (x86). Accept; Windows
   asks for administrator rights for them. If it asks for a restart, restart and start `Setup.exe` again.
2. Settings > Apps lists both Visual C++ runtimes with version 14.40 or later, and Tomb Editor starts.
3. Tomb Editor: export a room as `.dae` and import that file as geometry. WadTool: import an `.fbx` or `.dae` mesh.
4. Tomb Editor: compile a TombEngine level with "Compress textures" on.
5. TombIDE: build the script of a TR3 project whose `tomb3.exe` has product version 2.0 or later.
6. Start `Setup.exe` once more: it asks for no runtime.

## Publishing a release by hand

The release workflow (below) publishes every push to `master`. To publish by hand instead, for example a release from another branch:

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
pre-releases pile up after it, stable installs no longer see it and report that they are up to date. This is why the release workflow never
publishes nightlies to TombEditorReleases: publish the nightly channel to a repository of its own (then change `SuiteUpdater`), or delete old
nightlies. Every push to `master` adds a stable release, which keeps the newest one on the first page.

The feed starts fresh with the first Velopack release: no older version is back-filled, so the feed holds no versions from before Velopack.
Installs made by the old NSIS installer (releases before 2.1) are not updated in place. Their users install the Velopack package once; the first
start copies their settings over, and Tomb Editor then offers to remove the old install (see below).

## Releases from GitHub

`.github/workflows/release.yml` publishes every push to `master` as a stable release of TombEngine/TombEditorReleases:

1. **preflight**: the version is `<Version of Directory.Build.props>.<run number of the workflow>` (2.1.57), so every release is newer than
   the one before. The tag `v<version>` must be free, and the secret `RELEASES_TOKEN` must exist and be able to write to TombEditorReleases;
   otherwise the run stops here, before it builds.
2. **test**: the build and tests of every CI run (`job_build.yml`). Nothing is released when one fails.
3. **pack**: `Pack-Release.ps1` downloads the latest stable release (none for the first Velopack release: the NSIS releases have no feed),
   refuses a version that is not newer, and packs this one with the delta from it and the commit in every assembly (`2.1.57+abc1234`). The
   release notes are the newest section of `Installer/Changes.txt` when its heading names this version (`Version 2.1`); otherwise the
   commits since the previous release. The files to upload are kept as the artifact `velopack-stable-<version>`. The pack publishes the
   projects again on its own runner, from the same commit that the test job built and tested.
4. **publish**: in the GitHub environment `release`, `vpk upload github --publish` creates the release `Tomb Editor <version>`, tag
   `v<version>`. The token is a repository secret, read by this job and by the preflight only. vpk uploads to a draft and publishes it last,
   so a failed upload leaves a draft that nobody downloads; delete it before running the workflow again, since vpk refuses a tag that a draft
   holds.

The release numbers count the runs of the release workflow (2.1.1, 2.1.2, ...), while CI and nightly builds stamp the run numbers of their own
workflows on the same base. A version alone can therefore name both a release and a CI build; the commit after the `+` tells them apart. A
nightly install never moves to the stable channel by itself.

Pushes that change only Markdown, the other workflows or the notes folders do not release. One release runs at a time, and none is stopped
halfway: a newer push waits, and GitHub keeps only the newest waiting run, which holds the changes of the runs it replaced. A rerun of a
published run fails at preflight, because its tag exists.

Run the workflow by hand (Actions, Release, Run workflow) for a dry run: it builds, tests and packs, keeps the artifact, and publishes nothing
unless it runs on `master` and "dry_run" is cleared. A run on any other branch never publishes. On a developer machine, `Pack-Release.ps1 -Version 2.1.9001 -OutputDir <scratch> -UploadDir <scratch>` does the
same as the pack job; it reads the public releases and uploads nothing.

### One-time setup (the owner)

1. Create a token that can write releases of TombEngine/TombEditorReleases and nothing else: a fine-grained personal access token with the
   resource owner TombEngine, only the repository TombEditorReleases, and the permission Contents: Read and write (a GitHub App installed on
   that repository with the same permission works too). The organization may have to approve a fine-grained token first.
2. In TombEngine/TombEditor, Settings, Secrets and variables, Actions, add the repository secret `RELEASES_TOKEN` with that token.
3. In Settings, Environments, create `release` (or open it after the first run created it) and set its deployment branches to `master` only.
   The workflow publishes only from `master` already; this makes GitHub refuse it too.
4. Optional: add required reviewers to `release`. Each publish then waits for one of them to approve it.

Renew the token before it expires; a run without it stops at preflight with a message that names the secret.

### Nightly builds

The nightly workflow packs each push to `develop` as a nightly Velopack release, but only as a build artifact
(`TombEditor-velopack-nightly-<version>`, without a delta): nightlies are never published to TombEditorReleases. Where they go is still open.
A failed nightly pack does not fail the build job. CI packs nothing for pull requests.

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

## Hand-off from the NSIS installer

The NSIS installer of earlier releases installed into `C:\Tomb Editor` (or the folder of its uninstall key,
`HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\TombEditor`), as administrator. Once an installed copy of Tomb Editor has copied
the old settings, it offers once, never by itself, to run the uninstaller of that install (`OldInstallActions`). The offer comes only from an
installed copy: never from a portable copy, a build folder, or a run with `TOMBEDITOR_USERDATA_DIR`. No, or no to the administrator prompt, leaves
everything as it is, and the question is not asked again. The state belongs to the machine, not to a roaming profile:
`%LocalAppData%\TombEngine.TombEditor\OldInstall.json`, beside the install. Only one start of Tomb Editor asks (the state file is created, never
written over). With `TOMBEDITOR_LEGACY_INSTALL_DIR` set, only that folder is considered.

What the old uninstaller deletes depends on the release that installed it last; all of its builds are assumed to delete all of this:

- the files it installed, by its own list (`Uninstall.dat` in the newest builds);
- the logs of the tools, `TombIDE*.xml` beside the executables, and the folders `Assets`, `Catalogs`, `Configs`, `Game`, `Rendering`,
  `Resources`, `Runtimes` and `TIDE` whole;
- `%LocalAppData%\TombEditor`, `\WadTool`, `\SoundTool` and (some builds) `\ScriptEditor`: the .NET user settings (recent files) of builds that named no company, which
  named their folders after the tool. This version keeps its own in `%LocalAppData%\Tomb_Engine_Team` and its install in
  `%LocalAppData%\TombEngine.TombEditor`, so nothing it uses is there;
- the uninstall key, its Start menu folder, its desktop shortcuts (including `Tomb Editor.lnk`, the name Velopack gives its own), and the file
  types (`File Association.exe -d`, which also clears the per-user choice of the user);
- the install folder itself, only when nothing is left in it.

Only a folder that holds `uninstall.exe` and `TombEditor.exe` is offered, and never a folder that is, or holds, the new install, the user data,
the documents, the profile, Program Files, Windows or ProgramData. Before the offer, Tomb Editor reads the old folder (`OldInstallScanner`). A
file in one of the folders deleted whole that this version does not ship byte for byte, and that is not a setting it already copied with the
same content, is copied to `Documents\Tomb Editor - files of the old install` before the uninstaller runs; the offer lists these files. Files
elsewhere that the installer did not put there stay where they are, and the offer lists them too. A folder that cannot be read is not offered.
After Yes, the folder is read again, and a change is asked about once more.

The uninstaller runs from a temporary copy with `_?=<folder>`, as administrator, and Tomb Editor waits for it; then it puts back its own
desktop and Start menu shortcuts and registers its file types and shortcuts again. When the uninstaller started but cannot be followed (Windows
gave back no process), or Tomb Editor closed while it ran, the copies stay and the next start of Tomb Editor does that, once the uninstaller no
longer runs.

## Install hooks

On install and on every update, Tomb Editor registers `.prj2`, `.wad2` and `.trproj` for the current user, with no administrator rights. It also
makes Start menu shortcuts for WadTool, SoundTool and TombIDE, each with its own taskbar identity, so the tools keep separate taskbar buttons.
Velopack makes the Tomb Editor shortcuts itself. The uninstaller removes both. A file type that the user gave to another program in the Windows
settings stays with that program, and so does a shortcut of the same name that points somewhere else. A portable copy registers nothing, since it
has no uninstall. A failing hook never fails the install; it writes `ShellIntegration.log` in the install folder. The OCX
registration helper of TombIDE stays an on-demand elevated launch.

## How an update is found

TombIDE is the one tool that checks by itself. A few seconds after its window is shown, and then every 12 hours while it stays open, it reads the
feed without any dialog. When a newer version exists, the title bar shows an Update to button with the version, and a notice with Update Now and Later
appears over the pages; Later hides the notice until a newer version is found, and the button stays. A check that finds nothing shows nothing, and a check
that fails shows nothing and writes a line to the log. Options, Startup, Check for updates automatically (on by default) switches the automatic check off; the manual
check works either way. Tomb Editor, WadTool and SoundTool check only when the user chooses Check for Updates.

## How an update runs

1. Help, Check for Updates (or the Update to button, or Update Now of the notice) reads the feed of the channel the suite was installed from.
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
`TOMBEDITOR_SKIP_SHELL_INTEGRATION` reaches its hooks, the file types into your real profile. A portable copy never offers to remove an NSIS
install; try the hand-off only on a scratch Windows user or a virtual machine with an old release installed.
