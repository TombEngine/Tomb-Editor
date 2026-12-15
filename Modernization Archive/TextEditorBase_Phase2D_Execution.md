# Phase 2D Execution Handover - Make Disposal and Initialization Deterministic

Date: 2026-08-30

Status: COMPLETED 2026-08-30. This slice was executed and validated; see the
Phase 2D Handover Record in `TextEditorBase_Architecture_Modernization_Plan.md`
for the changed files, behavior changes, validation results, and dependency
reduction. Do not re-execute this slice.

Authority (read in this order before editing):

- `TextEditorBase_Architecture_Modernization_Plan.md` - authoritative for the
  phase map, ownership matrix, vocabulary, gates, and this phase's checklist.
- `TextEditor_Extraction_Roadmap.md` - the companion extraction track; its
  cleanup items are tracked separately in Appendix A and are NOT part of this
  slice.
- `TextEditorUtilities_Architecture_Decision.md` - package-boundary context.

## 1. Sequencing decision (read this first)

**Decision: Phase 2D was the next execution slice after Phase 2C and is now
complete. Do not start Phase 3A or the extraction-track cleanups without their
own evidence, and do not start Phase 3A before Architecture Gate A's recorded
scope for it (it is optional after Gate A).**

Rationale:

- Phase 2C completed the generation and cancellation boundaries and its
  handover record, which left the post-disposal policy deliberately narrow.
  Phase 2D applies the chosen post-disposal policy to every remaining
  synchronous entry point (navigation, tooltips, completion, and the
  persistence-callback detach) and makes repeated initialization and disposal
  deterministic.
- The extraction findings from the architectural review are a separate
  workstream tracked in Appendix A; none of them block 2D.
- Phase 3A (settings model and first consumer) is optional after Architecture
  Gate A and requires its own evidence before starting; it is not part of this
  slice.

Recommended downstream order and stopping point (do not execute here):

Stage 1 - Modernization lifecycle core (continue with the remaining slice):

1. Phase 2B (complete).
2. Phase 2C (complete).
3. Phase 2D (this slice) - complete.

Stage 2 - Consolidation interlude (the Appendix A findings, after 2D).

Stage 3 - Optional tail and stopping point: Architecture Gate B (after
Phase 5D). The expected, supported end state is `Stop and defer` at Gate B:
keep 2B-2D plus the Appendix A interlude as the completed modernization.

## 2. Current position

Completed through: Phase 2B, Phase 2C, and Phase 2D.

- 0A, 0C, 2A, 0B, 1A-Store, 1A-Filesystem, 1A-Bridge, Checkpoint A0, 1B,
  1B2a, 1B2b, 1C, 1D, 1E, 1F, 1G, 1H1, 1H2: all complete.
- Architecture Gate A: recorded `Continue` for Phase 2B only (human-qualified).
- 2B: Complete (2026-08-30). See the plan's Phase 2B Handover Record.
- 2C: Complete (2026-08-30). See the plan's Phase 2C Handover Record.
- 2D: Complete (2026-08-30). See the plan's Phase 2D Handover Record.
- Consolidation interlude (Stage 2): A1a-A5 complete (2026-08-30). Stage 3
  (3A-8B): not started; optional and gated (3A is optional after Gate A).
- Extraction track: Core and Workspace packages are integrated and consumed
  via the pinned local feed. The mixed `TombLib.Scripting` project retirement
  (roadmap Phase 6) is complete (interlude A5); the AvalonEdit adapter
  (roadmap Phase 5 / interlude A6) is deferred (no second consumer).

Known pre-existing test failure to classify, not fix: `TombEditor.Tests`
`ScriptingPhase0CompositionTests` disposes the async-disposable
`WorkspaceDocumentStore` synchronously. It is pre-existing and unrelated to
this slice; report it as pre-existing if it appears in your runs.

## 3. Phase identity and scope

- Phase ID: **2D - Make Disposal and Initialization Deterministic**
- Dependency: Phase 2C (complete) and its handover record. Phase 2D does not
  require a new gate; it is the third slice of the lifecycle core.
- This is a disposal and initialization-determinism slice. Do not add
  speculative feature ports, settings extraction, capability contracts, or the
  `DisposeAsync` interface migration in the same prompt.

Primary references (read before editing):

- `TombLib/TombLib.Scripting.UI/Bases/TextEditorBase.cs`
- `TombLib/TombLib.Scripting.UI/Bases/TextEditorBase.Navigation.cs`
- `TombLib/TombLib.Scripting.UI/Bases/TextEditorBase.Diagnostics.cs`
- `Tests/TombLib.Tests/Editors/TextEditorBaseDisposalTests.cs`

## 4. Chosen post-disposal policy (fixed for the handover)

- Action and mutation entry points throw `ObjectDisposedException` once the
  editor is disposed, through the single `EnsureNotDisposed` authority
  (which exempts the derived `DisposeEditorResources` window).
- Retained scalar state stays readable after disposal (`FilePath` getter,
  `IsContentChanged`, `LastModified`, `EngineVersion`, zoom settings getters,
  and similar query-only members).
- Async work is completed through cancellation and invalidation, not through
  a synchronous barrier. `DisposeAsync` is NOT introduced: every owned async
  path (diagnostics worker, hover, completion, signature help, persistence
  worker, definition navigation) cancels or invalidates on disposal and cannot
  publish to a disposed editor, so a blocking completion barrier would only
  stall the UI dispatcher without adding safety.
- Repeated initialization (hover, diagnostics, definition navigation) disposes
  the previous controller before replacement; replaced controllers are
  collectible.
- Disposal detaches every owned callback: UI events are unbound, the status
  coordinator is unsubscribed, the definition trigger controller is disposed,
  and the persistence-coordinator event subscriptions are removed before the
  coordinator itself is disposed.

## 5. Phase 2D checklist

- [x] Apply the chosen post-disposal policy to diagnostics, tooltips,
  completion, bookmarks, `FilePath`, content, settings, and navigation entry
  points.
- [x] Ensure disposal unsubscribes callbacks and stops all timers and workers.
- [x] Await or otherwise complete cancellation of owned async work before
  disposal returns. Use `DisposeAsync` when a completion barrier cannot be
  provided synchronously without blocking the UI dispatcher.
- [x] Make repeated hover and diagnostics initialization either reject the
  second initialization or dispose the previous controller before replacement.
- [x] Add tests for every public/protected entry point whose behavior is part
  of the chosen policy, including replaced-worker collectibility.

### Phase 2D exit criteria

- [x] No asynchronous callback can mutate a disposed editor.
- [x] Repeated initialization has deterministic ownership and disposal.
- [x] The focused editor, diagnostics, and disposal tests pass.

## 6. Non-goals (explicitly out of scope)

- Do NOT introduce `DisposeAsync` or migrate hosts to an async-disposal
  interface; the invalidation-based completion already guarantees no
  post-disposal mutation, and a synchronous barrier would block the UI
  dispatcher.
- Do NOT change worker event argument types or migrate completion-event
  subscribers; Phase 7B owns the event-shape migration.
- Do NOT rewrite the task/timer implementation or perform a blanket
  `BackgroundWorker` rewrite.
- Do NOT touch the unregistered WinForms string editor
  (`TombIDE/TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`). Phase 3C
  owns its no-caller audit and removal.
- Do NOT start Phase 3A (settings) or the Appendix A extraction findings
  (no utility moves to Core, no contract consolidation, no Workspace god-file
  decomposition, no `TombLib.Scripting` retirement, no ScriptingStudio
  hygiene, no dead-code removal) in this slice.
- Do NOT renumber, merge, or split phase IDs, and do not update any other
  slice's checkboxes or handover records.
- Do NOT remove unrelated user changes in the worktree.

## 7. Allowed production projects and tests

Production:

- `TombLib/TombLib.Scripting.UI/TombLib.Scripting.UI.csproj`

Tests:

- `Tests/TombLib.Tests/TombLib.Tests.csproj`
- `Tests/TombEditor.Tests/TombEditor.Tests.csproj`

New and intentionally migrated tests use the `TextEditorBaseModernization`
category. Existing tests are migrated, not duplicated.

## 8. Focused validation

Run in order; a phase is complete only when the exit criteria and focused
tests pass. A solution build alone is not an exit criterion.

```powershell
# TombLib editor/controller disposal-and-initialization tests
dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# TombIDE host/controller tests
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# Focused builds
dotnet build TombLib/TombLib.Scripting.UI/TombLib.Scripting.UI.csproj
dotnet build TombLib/TombLib.Scripting.Lua/TombLib.Scripting.Lua.csproj
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj
```

Inspect the disposal tests specifically: the new Phase 2D tests in
`TextEditorBaseDisposalTests.cs` (navigation/tooltip/completion guards,
definition-navigation reinitialization and disposal, persistence-callback
unsubscription, replaced-worker collectibility).

## 9. Required plan update

After validation, update ONLY:

- the Phase 2D checklist checkboxes;
- the Phase 2D exit criteria checkboxes;
- the Phase 2D handover record (add one under the Phase 2D section, following
  the format of earlier handover records);
- the Phase 2D Progress Log row (Status, Date, notes).

Do not mark 3A or any later slice started.

## 10. Handover readiness checklist (before the first edit)

1. Read this file, the modernization plan, the applicable repository
   instructions (AGENTS.md, `.github/instructions/codebase-workflow.instructions.md`),
   the named primary references, and the current focused tests.
2. Confirm the phase entry dependencies (Phase 2C complete with its handover
   record) and current worktree state. Preserve existing user changes; do not
   fold them into the phase.
3. State the local ownership hypothesis, the cheapest falsifying check, and
   the allowed production/test files before editing.
4. Make the smallest phase-scoped edit, then run the phase's focused
   executable validation before broadening the investigation or starting a
   second edit slice.
5. Update only the phase checklist, its handover record, and its Progress Log
   row after validation.
6. This is not a gate phase; do not record any continuation decision.

## 11. Stop conditions (add a repair slice, do not invent policy)

Stop and record a repair slice when:

- a required contract is missing (e.g., a guarded entry point cannot be
  reached without changing unrelated ownership);
- an active production editor path can still mutate a disposed editor despite
  the chosen policy;
- the focused validation fails and the failure is not pre-existing.

Do not resolve these by inventing a new policy inside this implementation
phase. Do not start the slice merely to complete the phase map: it starts
because Phase 2C's handover recorded the deliberately narrow post-disposal
policy and named Phase 2D as the owner of the remaining surfaces.

## 12. Report format

Report: changed files, behavior changes, tests/commands and results,
pre-existing failures classified separately (including the known
`ScriptingPhase0CompositionTests` disposal failure), deferred decisions
(including why `DisposeAsync` was not introduced), and any measured
dependency reduction (e.g., the persistence-coordinator callback detach and
the deterministic definition-navigation ownership).

## Appendix A - Deferred extraction findings backlog (do NOT do in this slice)

Tracked separately from the modernization plan. Each item lists its trigger
("When"), which is the phase or condition after which it may run. None of
these are part of Phase 2D (this slice).

1. Move pure text utilities to `Nickelony.TextEditor.Core` (Utilities):
   `LineCommentHelper`, `WhiteSpaceConverter`, `ContinuationHelper`,
   `TrimTrailingWhitespaceFormatter`, `ITextDocumentFormatter`,
   `StringExtensions`, `RequestTokenSource`.
   When: consolidation interlude (after 2D) and BEFORE modernization Phases
   4A/4B so those slices do not re-extract the same algorithms.
2. Consolidate the neutral IntelliSense contracts (synchronous
   `TombLib.Scripting` provider contracts + request/context records and the
   `Nickelony.LanguageServer.Abstractions` payload types) into
   `Nickelony.TextEditor`; keep provider lifecycle in `LanguageServer.Abstractions`.
   Remove the `TextEditorDiagnosticInfo` duplicate.
   When: consolidation interlude (after 2D) and BEFORE modernization Phase 6A
   (capability contracts). This is the roadmap's deferred "IntelliSense
   contracts" decision and needs its own decision record.
3. Retire the mixed `TombLib.Scripting` project (roadmap Phase 6): move the
   generic contracts and utilities per items 1-2, move the ClassicScript
   string-table residue into `TombLib.Scripting.ClassicScript`, then delete or
   rename the residue.
   When: AFTER items 1-2 and after modernization slices that still build
   `TombLib.Scripting` (4B, 7A), or update the plan's validation matrix in the
   same change.
4. Decompose `Nickelony.TextEditor.Workspace` god files:
   `WorkspaceDocumentStore.cs` (1,696 lines) and `WorkspaceDocumentBridge.cs`
   (1,275 lines).
   When: consolidation interlude (after 2D); independent of the modernization
   plan, so it can run any time after Phase 2B.
5. Remove the dead WinForms string editor (owned by modernization Phase 3C,
   or explicitly re-scoped out of the plan if 3A-3C are deferred).
   When: with 3C, or as an explicit re-scope decision.
