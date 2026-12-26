# Work plan

What comes next, in order, and everything that was put off, with the reason. This page is the only list of what is deferred: add a line here when something is put off, and take it
out when it is done. The details are in the documents that the lines name.

| Document | Holds |
|---|---|
| this page | the order of the work, the deferred list, how to work |
| [feature-proposals.md](feature-proposals.md) | ideas for features that are not built, with their design |
| [open-work.md](open-work.md) | known faults, gaps and open questions |
| [code-cleanup.md](code-cleanup.md), [cleanup-lanes.md](cleanup-lanes.md) | code that is hard to read; moves of files and folders |
| [windows-checks.md](windows-checks.md) | what has to be tried on Windows and in a game |
| [change-list.md](change-list.md) | what is done and changed, for testers |

Repository rules are in `AGENTS.md`.

## What does not change

People know how the tools behave. A change of that is a mistake unless it repairs a real fault or somebody asked for it, and then it goes into [change-list.md](change-list.md). Before code is
cleaned up, its output is recorded and has to stay the same: compiled levels byte by byte, saved files, defaults and keys. A fault that a cleanup finds is repaired in a commit of its own.

## Next, in order

As of 26 December 2026. Work from the same row can run side by side.

| # | Work | Described in |
|---|---|---|
| 1 | **In work:** the undo of several authors in the Toolkit | [agents.md](agents.md) |
| 2 | One Windows run for all of it, then the pull requests | [windows-checks.md](windows-checks.md) |
| 3 | Light above 1.0 on objects in the 3D view as in the game (rooms and the light at portals are built; objects need a shader change) | [feature-proposals.md](feature-proposals.md), 11 |
| 4 | The lights of a room on moveables and on statics that are not merged, in the 3D view (merged statics and imported geometry are built, off by default) | [feature-proposals.md](feature-proposals.md), 11 |
| 5 | The rework of `Room`, `Sector` and `RoomGeometry`, steps R0 to R6 | [geometry-plan.md](geometry-plan.md), [room-geometry-rework.md](room-geometry-rework.md) |
| 6 | The mouse tools of the 3D view (package 7) | [code-cleanup.md](code-cleanup.md) |
| 7 | Speed and memory | [speed-and-memory.md](speed-and-memory.md) |

In between, when there is room: the rest of the findings of the review ([review](review/README.md)), the known faults of the texture packers ([texture-packing.md](texture-packing.md)), and other
entries of [open-work.md](open-work.md).

## Deferred

Nothing here is dropped. "Waits for" says what has to happen first; "a decision" is one of the owner of the suite.

### Level geometry and looks

| What | Why it waits | Waits for |
|---|---|---|
| Decals; divided faces; sculpting; painting; brushes; recesses ([geometry-plan.md](geometry-plan.md), [face-overlays.md](face-overlays.md), [freeform-geometry.md](freeform-geometry.md)) | Off the plan on 2026-12-25: they need the reworked room geometry | row 5, then a decision |
| Side views beside the 3D view, as in Hammer ([freeform-geometry.md](freeform-geometry.md)) | Only useful with brushes | brushes |
| Close cracks when compiling, as one setting of the level ([seam-repair.md](seam-repair.md)) | Designed, not queued (2026-12-25) | a decision |
| Shape tools on split sectors: ramps, stairs and noise that keep the diagonal ([diagonal-halves.md](diagonal-halves.md), 13) | Designed, not queued | a decision |
| Fog in the 3D view ([feature-proposals.md](feature-proposals.md), 6) | Not queued | a decision |
| Water tint, shadow quality after an edit, the diagonal of a face in the 3D view ([light-of-the-3d-view.md](engine-checks/light-of-the-3d-view.md)) | Small differences. The diagonal needs a look at one lit floor in a game first | rows 3 and 4 |
| Slide directions and illegal slopes exactly as each engine has them ([feature-proposals.md](feature-proposals.md), 13) | No date | - |
| The highlight of split sectors drawn in the shader, not with extra faces | An idea; the present way works | - |

### Tomb Editor

| What | Why it waits | Waits for |
|---|---|---|
| Hide and show objects, visibility groups (#891), groups that are left out of the level (#787) ([feature-proposals.md](feature-proposals.md), 10) | Two questions are open there | a decision |
| Several levels in one window | A second window works since December 2026. The state of the editor has to belong to the level first | the pull request without `Editor.cs`, then a decision |
| A window frame of its own with the command search in the title bar, as in TombIDE | Needs a larger pass over the interface. The search box stays as it is until then; WadTool is not planned for it | - |
| A panel with the problems of the level; pathfinding boxes in the 3D view (#884); an arrow for the direction of an object (#1290); moving objects to another room (#46); linked rooms (#1105) ([feature-proposals.md](feature-proposals.md)) | No date. Linked rooms need the engine too | - |
| "Play from here", starting the game at a chosen place ([feature-proposals.md](feature-proposals.md)) | No date | - |
| A start of the game out of sight and without sound, for agents ([feature-proposals.md](feature-proposals.md), 14) | A guide for agents comes first | the Tomb Engine team |
| A gizmo with the same size from any distance, and moving along two axes ([feature-proposals.md](feature-proposals.md), 12) | Changes how it feels for everybody, so it is only noted | - |
| The import of old `.prj` files: open reports about it, and its cleanup | To be looked at in the new year | the owner |

### WadTool

| What | Why it waits | Waits for |
|---|---|---|
| Export of the skin of TombEngine models, with the strength of each bone ([feature-proposals.md](feature-proposals.md), 2) | The second step of the export | - |
| Another object as a reference in the animation editor (#1295) ([feature-proposals.md](feature-proposals.md)) | No date | - |
| More than two wads open at once ([wadtool-architecture.md](wadtool-architecture.md), 4.7) | Useful, but large | a decision |

### Agents and several people

| What | Why it waits | Waits for |
|---|---|---|
| Several agents on one level; later several people on one level over the network ([agents.md](agents.md#several-agents-later)) | One agent comes first | the undo of several authors in the tools |
| The new undo of the Toolkit in Tomb Editor, WadTool and TombIDE | In review; tried on Windows before a tool uses it | IDEKit |
| Undo and a summary of the session for agents in WadTool and SoundTool ([open-work.md](open-work.md), "Agent commands") | Their undo names no author | the line above |
| A general design guide from good custom levels ([agents.md](agents.md)) | Only the style of Tomb Raider 4 exists | levels to learn from |
| Pictures of the running game for an agent ([feature-proposals.md](feature-proposals.md)) | Needs a way to take a picture in the engine | "Play from here", the engine |

### Code and tools

| What | Why it waits | Waits for |
|---|---|---|
| File and folder moves, classes without an interface into `TombEditor.Core`, one copy of each test helper ([cleanup-lanes.md](cleanup-lanes.md)) | No gain for users; many conflicts while other work runs | the pull request without `Editor.cs` |
| The rest of the split of TombLib ([tomblib-architecture.md](tomblib-architecture.md), TL-30 to TL-33) | Optional | - |
| Test sweep: delete tests that only repeat one value of the code, and find out why the tests of the Scripting Studio need up to 10 GB of memory | No date. Until then, add a test only when it guards behavior that could break unnoticed | - |
| Pictures of the old WinForms windows beside the new ones ([ui-comparison.md](ui-comparison.md)) | Needs a longer run on Windows | - |
| New descriptions for the script commands and constants of TRNG in NG_Scripter.NET, in plain English | Large: about 950 texts with 85,000 words, and each one has to be proven from the sources of TRNG and of the TR4 engine. TRNG changes the running game in memory, so some can only be tried in a game. The original texts stay as they are, the new ones stand beside them, and what is not proven is marked so. A sample exists: `CUST_ROLLINGBALL_PUSHING` | a decision |
| A summary of one or two sentences when the mouse rests on a script command or a constant of TRNG in TombIDE | The hover exists, but it says no more than the kind of the word, and for a flag its value (`IrisScriptHoverProvider`). It needs a field for the summary in the reference data and the summaries themselves. Each one is checked like the long texts above, and without a proven one the hover stays as it is | a decision; can come before the line above |
| Formatters: CSharpier, Stanza, XAML Styler, dotnet format ([below](#planned-tooling-formatters)) | On hold | the team |
| Avalonia instead of WPF | The WPF version comes first. Not scoped | - |

### Waits for others

| What | Waits for |
|---|---|
| A setting for how rooms share their color at a portal: 3/4 and 1/4 as today, or the mean | the team |
| A position for each mesh in a key frame ([feature-proposals.md](feature-proposals.md), 8) | TombEngine |
| Attractors: edges anywhere that Lara can grab (#729) ([attractors.md](attractors.md)) | TombEngine |
| Collision for brushes ([freeform-geometry.md](freeform-geometry.md)) | TombEngine |
| TRNG Community Edition: stubs, file layout, icons ([open-work.md](open-work.md), "Data from others") | its makers |
| Undecided entries of the object and sound catalogs | the people who keep the catalogs |
| Suggestions for the interface that were left open ([interface-suggestions.md](interface-suggestions.md)) | the design team |
| The version number of the next release | the owner |

## Rules for the fix of an issue

- Read the issue and its comments in full first, and confirm the cause in the code; the suggested change is a lead. A
  fix that rests on an engine fact that the engine sources (TombEngine, TRX) cannot confirm is left out and explained.
- One commit per issue, with the issue number in the subject and no closing keyword; a regression test that runs on
  Linux wherever the logic allows, with the fix in testable code rather than in code-behind.

## Working from a cloud session

- A cloud session clones this repository and works on Linux. The WPF tools and the tests that start WPF cannot run
  there; [linux-builds.md](linux-builds.md) says how to build, which tests run and how.
- Cloud work is best effort: write the code, make it compile on Linux, and leave the Windows checks (tests, the apps,
  the GUI) for a later session on Windows.
- Push branches only, no pull requests: `ci.yml` builds every pull request, while pushes to working branches run no
  workflow. Never push to `master`, `develop`, `Nickelony/Cleanup` or an integration branch you do not own, and never
  merge your own work. Sessions write to GitHub issues only when the owner asks.
- Report what was built, what was checked, what is not verified and what to check by hand on Windows with the branch,
  not in a file of the repository. At the merge, what stays open goes into [open-work.md](open-work.md), what explains how
  something works into the document of its area, and the Windows checks into [windows-checks.md](windows-checks.md).
- Somebody other than the author reviews each branch against its item and `AGENTS.md` before it is merged.

## Planned tooling: formatters

**On hold (22 December 2026).** The team decides about CSharpier first, because it owns the layout of C#. Stanza waits for that decision
and is not part of the current work.

The repository will format code with XAML Styler, dotnet format, Stanza and CSharpier. Once their configurations are in
place:

- Decide which tool owns which rule so they never fight: CSharpier owns C# layout, dotnet format runs analyzers and
  style fixes only (whitespace off), XAML Styler owns XAML; Stanza's scope is to be settled. Tabs stay in `TombIDE*`
  and `TombLib.Scripting*` through `.editorconfig`, which CSharpier reads.
- Land one formatting commit per tool, list each in `.git-blame-ignore-revs`, and add a CI check that fails on
  unformatted code.
- Rewrite `AGENTS.md`: drop the layout rules the tools enforce (indentation, spacing, blank lines, wrapping, brace
  placement, using order) and keep the rules no formatter checks (naming, nullability, guards, architecture, comments,
  UI, the design guideline on reshaping).

Do not hand-format code meanwhile.
