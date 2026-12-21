# NOTES-GF-PLAN: plan and guard for Command.cs and EditorActions.cs

Branch `agents/GF-PLAN`, cut from `768a00290`. The plan and the guard only: no command, body or method moved.

## What was built

- `docs/god-files.md`: the design for retiring `TombEditor/Command.cs` and `TombEditor/EditorActions.cs`.
  - Section 1: how a command runs now (`CommandHandler` and its table, `LegacyCommandContributor`,
    `CommandGroupContributor` with `CommandGroupClaim`, the cores with `area.action` ids and typed arguments, the
    `I<Area>Services`, the legacy bodies with `ObjectLegacyCommands` as the pattern, and how `EditorActions` reaches
    the editor).
  - Section 2: every `CommandType` family of Command.cs with its entries, its lines, whether a group claims it, where
    its bodies live and the EditorActions methods it calls directly and through the service of its group.
  - Section 3 and section 8: EditorActions.cs by area (14 areas, all 202 methods), with line, lines, callers
    (outside / inside / tests), the slices of editor-state.md section 1 each method reads in its own body, whether it
    opens UI, and which file under `TombEditor/Commands` already wraps it.
  - Section 4: the target layout (entries by family, claims by group; per-area services in three layers: pure rules
    in TombLib, the service in TombEditor until the undo and change-notice slices are Core services, then in
    TombEditor.Core; prompts behind an interface per area; no forwarding).
  - Section 5: 30 lanes (GF-01 to GF-10 for the families, GF-20 to GF-37 for the areas, GF-40 later, and CMD-TEX),
    with sizes and dependencies on P3P-5, P35-H1, the mode and tool slice D, the undo slice I, the change notices J
    and CMD-TEX.
  - Sections 6 and 7: the safety net of a lane (the characterization goldens unchanged, the group tests, the agent
    references, the ratchets, what needs Windows) and the checklist.
- `Tests/TombEditor.Core.Tests/Architecture/GodFileRatchetTests.cs`: ceilings for the lines of Command.cs (2190) and
  EditorActions.cs (6378), the `AddCommand` calls of Command.cs (333) and the methods of the class `EditorActions`
  (202). A measure that grows fails with what to do instead; one that drops fails with the value to lower its ceiling
  to; a file that is gone fails with what to do. Style of `AmbientAccessRatchetTests`.
- `Tests/TombEditor.Core.Tests/Infrastructure/GodFileScan.cs`: the four measures. The declaration counts read the
  source as syntax (Roslyn, Debug preprocessor symbols), so comments, strings and the declaration of `AddCommand` do
  not count; the line count treats CRLF and LF alike.
- `Tests/TombEditor.Core.Tests/Infrastructure/GodFileScanTests.cs`: the measures on sample sources.

No command or agent command was added; no command id changed.

## Tests run on Linux

- `TombEditor.Core.Tests` filtered on `GodFile`: 25 passed (5 ratchet, 20 scan).
- Checked by hand that the ratchet fails as intended: one line added to Command.cs fails with "more than its
  ceiling"; one line removed from EditorActions.cs fails with "lower the ceiling ... to 6377". Both reverted.
- The full solution build: 0 errors, no warnings in the new files.
- Against the Linux baseline (`Tools/CloudSession/linux-test-baseline.txt`), no new failure:
  TombEditor.Core.Tests 178 passed of 227, 0 failed; TombLib.Tests 853 passed of 989, 99 failed, all in the baseline;
  TombEditor.Tests 220 passed of 1564, 1343 failed, all in the baseline (WPF or Windows).

## Not verified / check on Windows

- Nothing in this branch needs Windows: the new tests read the working tree and run on Linux. On Windows, run
  `TombEditor.Core.Tests` once to see the line count of a CRLF checkout matches the ceilings (the count treats a
  carriage return before a line break as part of the break, and `GodFileScanTests` covers it).
- The counts in docs/god-files.md were taken with scripts over the source text (not compiled), as editor-state.md's
  were; the ratchet confirms the four headline numbers (333 entries, 202 methods, 2190 and 6378 lines).

## Notes for the coordinator

- The ratchet makes every later change to Command.cs or EditorActions.cs edit `GodFileRatchetTests.cs`. Parallel
  branches that touch either file (P3P-5, CMD-TEX, P35-H1 if it edits them) will fail it after the merge, or conflict
  on the ceilings: set each ceiling to the measure the failing test names.
- The task described the table as 334 commands; the file has 333 `AddCommand` calls and the table 342 entries at run
  time (the `SwitchLayout` loop adds 10). The ceiling counts calls, the doc gives both.
- AGENTS.md says plans and inventories do not belong in the repository; docs/god-files.md is one on purpose, as
  editor-state.md is. Its inventory (section 8) goes stale as the lanes land; each lane can drop its rows, and the
  file can be cut back to the layout once Command.cs and EditorActions.cs are gone.
- Nothing links docs/god-files.md yet except the ratchet messages (to avoid touching docs the parallel lanes edit); a
  line in AGENTS.md "Architecture and Composition" or in editor-state.md section 0 would make it easy to find.

## Left out

- No lane of the plan was started (by design of this item).
- No guard on new callers of `EditorActions` outside the file (the method ceiling stops new methods, not new calls);
  the `Editor.Instance` ratchet covers the editor access of new code.

## Review fixes

- The plan put the tests of the pure rules in `Tests/TombLib.Tests`, but the rules go in TombLib.Data, which
  `Tests/TombLib.Data.Tests` covers (`ConnectedHalvesPlanTests` is in `Tests/TombLib.Data.Tests/LevelData/SectorEditing/`).
  Fixed in section 4 (layer 1: TombLib.Data.Tests, in the folder that mirrors the code's), in the GF-34 row, in the
  section 6 bullet "New Linux tests" (which test project covers which code, and run each), and in checklist steps 2
  and 5 (TombLib.Data.Tests added to the projects to run and compare with the Linux baseline).
- Skipped, because the finding is wrong: section 4 says deleting EditorActions.cs drops `AmbientAccessRatchetTests` by
  three uses of `Editor.Instance`. The review counted one (the `_editor` property at line 76), but the file has three:
  line 76, and `Editor.Instance?.Configuration` at lines 4704 and 5638. `AmbientAccessScan.FindEditorInstanceUses`
  matches each `Editor.Instance` member access, including those under a conditional access, so "three" stays.
- Not changed here: the ceilings of `GodFileRatchetTests` fit this branch's base `768a00290`. On the integration head
  with P3P-5 merged, the review measured Command.cs at 2210 lines and 337 `AddCommand` calls, EditorActions.cs at
  6399 lines and 202 methods; set the ceilings to those (or to what the failing test names) when merging. The rows of
  section 2 and the line numbers of section 8 drift the same way; the checklist already has each lane recheck them
  against the tree.
- Tests: the change is to docs/god-files.md and these notes only, so no test changed; the full solution build was run
  again (0 errors).
