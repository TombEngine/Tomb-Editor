# Phase 2C Execution Handover - Add Generation and Cancellation Boundaries

Date: 2026-08-30

Status: COMPLETED 2026-08-30. This slice was executed and validated; see the
Phase 2C Handover Record in `TextEditorBase_Architecture_Modernization_Plan.md`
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

**Decision: Phase 2C was the next execution slice after Phase 2B and is now
complete. Do not start Phase 2D without its own evidence, and do not start
extraction-track cleanups first.**

Rationale:

- Phase 2B completed the processing-state cutover and its handover record,
  which unblocked Phase 2C. Phase 2C fixes real ownership and cancellation
  defects: stale asynchronous results could reach an editor after a rename or
  replacement, and request ownership was split across multiple counters.
- The extraction findings from the architectural review are a separate
  workstream tracked in Appendix A; none of them block 2C or 2D.
- Phase 2D (deterministic disposal and initialization) requires its own
  evidence before starting and is not part of this slice.

Recommended downstream order and stopping point (do not execute here):

Stage 1 - Modernization lifecycle core (continue with the remaining slice):

1. Phase 2B (complete).
2. Phase 2C (this slice) - complete.
3. Phase 2D (deterministic disposal and initialization) - requires its own
   evidence before starting.

Stage 2 - Consolidation interlude (the Appendix A findings, after 2D).

Stage 3 - Optional tail and stopping point: Architecture Gate B (after
Phase 5D). The expected, supported end state is `Stop and defer` at Gate B:
keep 2B-2D plus the Appendix A interlude as the completed modernization.

## 2. Current position

Completed through: Phase 2B and Phase 2C.

- 0A, 0C, 2A, 0B, 1A-Store, 1A-Filesystem, 1A-Bridge, Checkpoint A0, 1B,
  1B2a, 1B2b, 1C, 1D, 1E, 1F, 1G, 1H1, 1H2: all complete.
- Architecture Gate A: recorded `Continue` for Phase 2B only (human-qualified).
- 2B: Complete (2026-08-30). See the plan's Phase 2B Handover Record.
- 2C: Complete (2026-08-30). See the plan's Phase 2C Handover Record.
- 2D: Complete (2026-08-30). Consolidation interlude (Stage 2): A1a-A5 complete
  (2026-08-30). Stage 3 (3A-8B): not started; optional and gated.
- Extraction track: Core and Workspace packages are integrated and consumed
  via the pinned local feed. The mixed `TombLib.Scripting` project retirement
  (roadmap Phase 6) is complete (interlude A5); the AvalonEdit adapter
  (roadmap Phase 5 / interlude A6) is deferred (no second consumer).

Known pre-existing test failure to classify, not fix: `TombEditor.Tests`
`ScriptingPhase0CompositionTests` disposes the async-disposable
`WorkspaceDocumentStore` synchronously. It is pre-existing and unrelated to
this slice; report it as pre-existing if it appears in your runs.

## 3. Phase identity and scope

- Phase ID: **2C - Add Generation and Cancellation Boundaries**
- Dependency: Phase 2B (complete) and its handover record. Phase 2C does not
  require a new gate; it is the second slice of the lifecycle core.
- This is an ownership and cancellation-boundary slice. Do not add speculative
  feature ports, settings extraction, or capability contracts in the same
  prompt.

Primary references (read before editing):

- `TombLib/TombLib.Scripting.UI/Diagnostics/ErrorDetectionWorker.cs`
- `TombLib/TombLib.Scripting.UI/Diagnostics/TextDiagnosticsCoordinator.cs`
- `TombLib/TombLib.Scripting.UI/Completion/TextCompletionController.cs`
- `TombLib/TombLib.Scripting.Lua/LuaEditor.cs` (and its partial files)

## 4. Fixed ownership and outcome vocabulary

The ownership relationship is fixed for the handover. Use an equivalent naming
style only when the public API would otherwise conflict with an existing type.

```csharp
public readonly record struct TextEditorRequestIdentity(
  string? LogicalDocumentId,
  int DocumentVersion,
  int SessionGeneration);

public enum TextEditorRequestOutcome
{
    Completed,
    Cancelled,
    Superseded,
    Stale,
    Failed
}
```

Semantics that are binding:

- The **document version** identifies a logical content snapshot. It advances
  on text changes and is the `LuaEditor.DocumentVersion` counter.
- The **projection version** identifies the document-store source version used
  to parse a view. It is the `TextEditorWorkspaceProjection.Version` counter.
- The **session generation** identifies operation ownership and invalidates
  asynchronous work. It is the single `TextEditorBase.SessionGeneration`
  counter, advanced on load, replace, rename, and disposal boundaries.
- These counters must not be used interchangeably. The document store remains
  the only document-version source; the session generation is not a document
  version.
- `Completed` and `Failed` runs publish through the existing completion event.
  `Cancelled`, `Superseded`, and `Stale` runs never publish and are never
  surfaced as a provider or diagnostic error.
- New work admitted after the worker is disposed throws
  `ObjectDisposedException`; work already admitted before disposal completes
  with its normal cancellation outcome.

Type placement guidance:

- These are UI request-contract types, so they belong in `TombLib.Scripting.UI`
  (the layer that owns `IEditorControl`/`TextEditorBase`), not in the neutral
  packages and not in the WPF-free store.
- `TombLib.Scripting.UI` generates XML documentation and treats `CS1591` as an
  error. Every new public type and member needs XML documentation in the same
  change, or remain `internal` until the first cross-project consumer requires
  them public (test access uses `InternalsVisibleTo`).

## 5. Phase 2C checklist

- [x] Make the ownership relationship explicit: document version identifies a
  logical content snapshot; projection version identifies the source version
  used to parse a view; session generation identifies operation ownership and
  invalidates asynchronous work. These counters must not be interchangeable.
- [x] Add one session-generation source for load, replace, rename, and
  disposal boundaries. The document store remains the only document-version
  source.
- [x] Capture generation and logical-document identity in persistence,
  diagnostics, hover, completion, definition, and signature-help requests.
- [x] Cancel or invalidate pending work when content is replaced, the document
  changes, or the owner is disposed.
- [x] Map Lua's existing `DocumentVersion` to the logical document version and
  its request-generation field to the session generation; remove or wrap
  duplicate counters rather than adding a third authority.
- [x] Keep dispatcher publication at the UI boundary and reject results for a
  newer generation or different logical document.
- [x] Use explicit completion outcomes at the coordinator boundary:
  `Completed`, `Cancelled`, `Superseded`, `Stale`, and `Failed`. Calls made
  after disposal throw `ObjectDisposedException`; already-admitted work uses
  its normal cancellation outcome. Do not publish cancellation or staleness as
  a diagnostic/provider error.
- [x] Define the request identity tuple and outcome vocabulary here, but do
  not change worker event argument types or migrate completion-event
  subscribers. Phase 7B owns that event-shape migration.

### Phase 2C exit criteria

- [x] Deterministic tests prove that stale results cannot mutate a newer
  document or a disposed view.
- [x] Cancellation, provider failure, and normal completion have documented
  outcomes.
- [x] Coalescing tests prove superseded requests complete without publication,
  and disposal tests prove that pending and in-flight work cannot publish
  after the owner has finished disposal.
- [x] No dispatcher-free core object captures a WPF control.

## 6. Non-goals (explicitly out of scope)

- Do NOT change worker event argument types or migrate completion-event
  subscribers; Phase 7B owns the event-shape migration.
- Do NOT apply the broad post-disposal policy to diagnostics, tooltips, and
  other surfaces; Phase 2D owns that.
- Do NOT rewrite the task/timer implementation or perform a blanket
  `BackgroundWorker` rewrite.
- Do NOT touch the unregistered WinForms string editor
  (`TombIDE/TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`). Phase 3C
  owns its no-caller audit and removal.
- Do NOT start the Appendix A extraction findings (no utility moves to Core,
  no contract consolidation, no Workspace god-file decomposition, no
  `TombLib.Scripting` retirement, no ScriptingStudio hygiene, no dead-code
  removal) in this slice.
- Do NOT renumber, merge, or split phase IDs, and do not update any other
  slice's checkboxes or handover records.
- Do NOT remove unrelated user changes in the worktree.

## 7. Allowed production projects and tests

Production:

- `TombLib/TombLib.Scripting.UI/TombLib.Scripting.UI.csproj`
- `TombLib/TombLib.Scripting.Lua/TombLib.Scripting.Lua.csproj`
- `TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj`

Tests:

- `Tests/TombLib.Tests/TombLib.Tests.csproj`
- `Tests/TombEditor.Tests/TombEditor.Tests.csproj`

New and intentionally migrated tests use the `TextEditorBaseModernization`
category. Existing tests are migrated, not duplicated.

## 8. Focused validation

Run in order; a phase is complete only when the exit criteria and focused
tests pass. A solution build alone is not an exit criterion.

```powershell
# TombLib editor/controller generation-and-cancellation tests
dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# TombIDE host/controller tests
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# Focused builds
dotnet build TombLib/TombLib.Scripting.UI/TombLib.Scripting.UI.csproj
dotnet build TombLib/TombLib.Scripting.Lua/TombLib.Scripting.Lua.csproj
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj
```

Inspect the generation-and-cancellation tests specifically:
`TextDiagnosticsCoordinatorTests` outcome classification and staleness tests,
and the new `TextEditorSessionGenerationTests` boundary tests.

## 9. Required plan update

After validation, update ONLY:

- the Phase 2C checklist checkboxes;
- the Phase 2C exit criteria checkboxes;
- the Phase 2C handover record (add one under the Phase 2C section, following
  the format of earlier handover records);
- the Phase 2C Progress Log row (Status, Date, notes).

Do not mark 2D or any later slice started.

## 10. Handover readiness checklist (before the first edit)

1. Read this file, the modernization plan, the applicable repository
   instructions (AGENTS.md, `.github/instructions/codebase-workflow.instructions.md`),
   the named primary references, and the current focused tests.
2. Confirm the phase entry dependencies (Phase 2B complete with its handover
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

- a required contract is missing (e.g., the request identity cannot be
  captured without changing unrelated ownership);
- an active production editor path cannot reject stale results without
  bypassing the documented session-generation owner;
- the focused validation fails and the failure is not pre-existing.

Do not resolve these by inventing a new policy inside this implementation
phase. Do not start the slice merely to complete the phase map: it starts
because Phase 2B's handover recorded a concrete consumer and removed a
dependency edge.

## 12. Report format

Report: changed files, behavior changes, tests/commands and results,
pre-existing failures classified separately (including the known
`ScriptingPhase0CompositionTests` disposal failure), deferred decisions, and
any measured dependency reduction (e.g., the removal of Lua's duplicate
request-generation counter and the remaining `IsSilentSession` /
`silentSession` references after the cutover).

## Appendix A - Deferred extraction findings backlog (do NOT do in this slice)

Tracked separately from the modernization plan. Each item lists its trigger
("When"), which is the phase or condition after which it may run. None of
these are part of Phase 2C (this slice).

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
