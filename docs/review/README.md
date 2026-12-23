# Review of the whole suite, December 2026

Eleven reviewers read the suite in December 2026: nine an area each, two across all of it. Four quick scouts looked for duplicates and
dead code before them. This page sorts what they found. The reports beside it hold the details; a reference such as *wadtool 8* is
finding 8 of `wadtool.md`. Their line numbers belong to commit `393577b4e`.

[all-findings.md](all-findings.md) lists every finding with its state.

Almost everything was found by reading, not by running. "Proven" in a report means that the path was followed in the code. Check an
entry again before starting, and remove it here when it is done.

## The short answer

- **It can ship.** The errors that lose work or that a tester would meet are fixed first; they are in part 1.
- **It is not in heavy debt any more.** TombIDE, SoundTool, the scripting libraries and the new parts of the compilers are light.
  WadTool, DarkUI and TombLib.WPF are light to medium. Tomb Editor, the renderers, the old half of TombLib.Data and the old files of
  the compilers are medium. No project depends on one above it, no WinForms is left, and the rules can be tested without a window.
- **What is left is mostly two generations side by side**: two message boxes, two command tables in Tomb Editor, two copies of the
  settings store. Each works; together they make the code harder to learn.
- **Some of it is over-engineered**: part 4. The new code tends to add a layer instead of replacing one. The rule for the time after
  this review: no new service, interface or store unless it takes an old one away.

## 1. Fixed before the merge

The errors that lose work, crash, or that a tester would meet at once. [change-list.md](../change-list.md) says for each what was
different before, [all-findings.md](all-findings.md) has the state of every finding, and new reviewers read the fixes again.

- Whole suite: a question closed with X counted as yes (across-structure 1 and 2); number boxes rounded (soundtool 1); starting beside a
  running copy, and a damaged `user.config` (across-shipping 4 to 6, soundtool 2); the log of a crash (across-shipping 14).
- Setup and updates: the Visual C++ runtime and the previous release (across-shipping 2 and 3).
- Files: long names, damaged parts, catalogs in use, paths, paste, the size of a room (tomblib-data 1 to 5, 8, 16); a late cancel (compilers 1, 2).
- Tomb Editor: autosaves, export and import of rooms, Cut (across-shipping 1 and 11, tombeditor-commands 1, 2, 4); drawing failures
  (core-and-rendering 1 to 3, 6); static objects, the depth bar and the event set editor (tombeditor-views 1 to 4 and 8).
- WadTool: wadtool 1 to 7 and 10. TombIDE and the Studio: tombide 1, studio 1.

## 2. Errors for after the merge

Most of them are as old as the WinForms programs. In each group the first is the most important.

### Work can be lost

| What happens | Where | Effort |
|---|---|---|
| A wad that another program or a second WadTool changed on disk is overwritten without a question. Tomb Editor already asks | wadtool 9 | M |
| The skeleton editor keeps two meshes for each bone; for Lara with a skin a change to one of them is lost | wadtool 8 | M |
| Files are saved by deleting or emptying the old one first: level, wad, compiled level, sound catalogs, settings, geometry presets. A full disk or a crash at that moment loses the file. One safe way to write exists in the Toolkit | across-shipping 8 and 9, tomblib-data 6 and 7, compilers 10, soundtool 3 and 4 | M together |
| A default texture, a palette or a favorite is stored in the level, but closing does not ask to save it | tombeditor-views 6 | S |
| Two open projects in TombIDE share the active layout, so choosing a layout in one can overwrite a named layout of the other | studio 2 | S |
| The backup is written while the user goes on editing, so it can fail or hold half of an edit | across-shipping 12 and 13 | M |
| A volume that is pasted while the event set window is open loses its event set after OK, when the set was changed in the window before. After the next open it has the first set of the level | found in the second review: `EventSetEditorWindowViewModel.SyncFoldersFromTree` drops sets that the tree does not show | S |

### Undo is missing or wrong

| What happens | Where | Effort |
|---|---|---|
| The windows of camera, sink, sound source, memo, sprite and trigger, and the item properties panel, make no undo step. Ctrl+Z then undoes the step before | tombeditor-commands 3, tombeditor-views 7 | M |
| Pasting or dropping rooms, "delete all" and Delete in the Search window make no undo step | tombeditor-commands 5 and 6 | M |
| Some actions leave an undo step although nothing happened, which also empties the redo list | tombeditor-commands 8, 13, 14, tombeditor-views 5, wadtool 15 | S |

### A wrong result

| What happens | Where | Effort |
|---|---|---|
| Two one-colored texture areas with the same number of pixels but another shape count as one, so a face shows its neighbours on the page. Both compilers | compilers 3 | S |
| A wad with a broken state change makes the classic engines read the entries of the next one | compilers 4 | S |
| Large TombEngine levels stop at 65,535 trigger words, although the format allows more | compilers 6 | S |
| A custom bump map never loads for TombEngine | compilers 13 | S |
| A limit of the classic engines ends in "Arithmetic operation resulted in an overflow" instead of a sentence | compilers 7, 8, 9, 19 | M |
| The converter to TombEngine leaves out the stopwatch and replaces files without a question | tomblib-data 11 | S |
| Smoothing beside a portal ignores that the other room stands at another height | core-and-rendering 4 | S |
| A property text that ends in a backslash can break the property script of the level | tomblib-data 13 | S |
| Room export mixes up two textures with the same file name, and full light turns black in Metasequoia files | tomblib-data 9 and 10 | S |
| "Delete all lights in level?" deletes only those of the selected rooms | tombeditor-commands 7 | S |

### Smaller

A setting changed in one open project of TombIDE does not reach the others (studio 3); a closed project stays in memory (studio 4,
confirmed); English texts beside translated ones in all four programs (across-structure 20); graphics cards that DirectX accepts and the
shaders do not (core-and-rendering 8). The rest is in the reports, each with the input that shows it.

## 3. Cleanups, best value first

| # | What | Gain | Risk | Effort |
|---|---|---|---|---|
| 1 | One message box. Three ways to ask a question exist on two libraries; keep the one of the Toolkit and drop `CustomMessageBox.WPF` (across-structure 7, soundtool 13) | One look, and tests can answer every question. Two errors of part 1 came from the old one | medium | M to L |
| 2 | Delete the 29 `I...Services` interfaces in `TombEditor/Commands` that have one class, one user and no test (across-structure 8) | 1,581 lines | low | M |
| 3 | One way to write a file safely (part 2, first group) | Removes errors as well | low | M |
| 4 | One settings store for WadTool and SoundTool; the two are copies (soundtool 14, scout-tools 4) | about 200 lines | low | M |
| 5 | Let the command groups of Tomb Editor declare their commands themselves and take the old command table away (across-structure 9) | One table to learn instead of two | medium | L |
| 6 | Delete dead code and texts: about 290 unused texts, dead converters, dead members (the four scouts, tombeditor-views 32, soundtool 28, compilers 33) | Safe and quick | none | S |
| 7 | .NET's own folder dialog instead of 254 lines of COM code (soundtool 16) | 254 lines | low | S |
| 8 | The single start of a program: use what the Toolkit has (compilers 23) | One mechanism | low | S |
| 9 | Drop the second form (`Func<Project>`) of every operation in TombIDE.Core, and the download source and restart that nobody uses (tombide 3 to 5) | Easier to read | low | M |
| 10 | Move the logic of the content browser (about 1,100 lines), palette and item properties out of the views (tombeditor-views 16 and 18) | Can be tested | medium | L |
| 11 | Split the view model of the animation editor, about 2,400 lines in seven files (wadtool 25) | The hardest part of WadTool | medium | L |
| 12 | Run `TombEditor.Core.Tests` in the normal checks (scout-tests) | About 800 tests that are not run there today | none | S |

Leave alone: `Panel3D` and the 2D map (old, but good enough), folder moves and renames across the suite (many conflicts, no gain), and the
two texture managers of the compilers until somebody has to change them.

## 4. Over-engineered

- The 29 interfaces above, and about 17 of the 45 interfaces in TombIDE.Core (across-structure 8, tombide 18).
- Seven or eight files for a command group with one command (tombeditor-commands 30).
- The graphics abstraction of the renderers promises about ten things that nothing uses (core-and-rendering 10 and 11).
- `RenderScene` has about 50 fields and a constructor with about 48 parameters; a record would do (core-and-rendering 12).
- Hand-written SIMD in `ImageC` and 57 optimization attributes in the renderers, which .NET does by itself now
  (tomblib-data 22, core-and-rendering 16).
- A new setting in WadTool needs four edits (across-structure 12).
- In the shared controls: fading that nothing uses, two owners of every size, a theme manager for several dictionaries
  (soundtool 23, 25, 26).
- Comments that tell what the WinForms version did, in every program. They were right during the move and can go now.

## 5. Stanza

**On hold (22 December 2026):** CSharpier comes first and needs a decision of the team. What follows is the result of the trial. The tuned set
was chosen for a code base without CSharpier, so try it again if the team takes CSharpier.

Tried on a throwaway copy with SoundTool and TombEditor.Core. Yes, but as the last step after the cleanups and in one commit of its own
that `.git-blame-ignore-revs` names.

- **All rules at the level `stanza`**: 191 files, 1,878 lines added and 1,458 removed. Awkward: comments are broken again at other
  places, and long expression bodies become hard to read.
- **Tuned**: 89 files, 861 added and 252 removed, nearly all blank lines, braces, trailing commas and `is null`. It fits AGENTS.md, and a
  second pass changes nothing.
- **CSharpier as well**: not recommended. It would rewrite about 4,000 files and nearly half of all lines.

The tuned set: `ZA0306`, `ZA0501` to `ZA0503`, `ZA1002` to `ZA1006`, `ZA0301`, `ZA0303` and all comment rules `ZA09xx` except `ZA095x` off;
`ZA0307` (the arrow on the next line) on; line length 150. Every rule needs its own line in `.editorconfig`, because `dotnet format` does
not read the level from the global file.

Still awkward with it: blank lines between `ref var` pairs in dense vertex code (`EditorGeometryRenderer`), groups of fields split around
a comment, a blank line inside argument lists of several lines, and a removed blank line before a lone `return` (`ZA0054`). Fix these in
Stanza or turn the rule off for those files. Stanza is not on NuGet yet; the trial used a package built from its source, which would go
into `Libs/Nickelony`.

## 6. For the owner to decide

1. `Changes.txt` still has the heading 2.0.3, so its text would not reach the notes of version 2.1 (across-shipping 20).
2. Every TombEngine compile warns that the engine is too old: the suite says 2.1, the newest engine source says 2.0.2. The warning stays
   until engine 2.1 is released with the suite, or the check changes (compilers 5).
3. A merge into `master` starts the release workflow.
4. `docs/work-plan.md` describes a plan that is mostly done or dropped. This page and [open-work.md](../open-work.md) can replace it.

## The reports

[across-structure](across-structure.md), [across-shipping](across-shipping.md), [core-and-rendering](core-and-rendering.md),
[tombeditor-views](tombeditor-views.md), [tombeditor-commands](tombeditor-commands.md), [wadtool](wadtool.md),
[soundtool-and-shared-ui](soundtool-and-shared-ui.md) (above: *soundtool*), [tomblib-data](tomblib-data.md), [compilers](compilers.md),
[tombide](tombide.md), [studio-and-workbench](studio-and-workbench.md) (above: *studio*), and the scouts
[tombeditor](scout-tombeditor.md), [tomblib](scout-tomblib.md), [tests](scout-tests.md), [tools](scout-tools.md).
