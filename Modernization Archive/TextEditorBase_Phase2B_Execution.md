# Phase 2B Execution Handover - Rename Processing State Across All Control Types

Date: 2026-08-30 (revised: added the downstream schedule and explicit
stopping point for the Appendix A findings)

Status: COMPLETED 2026-08-30. This slice was executed and validated; see the
Phase 2B Handover Record in `TextEditorBase_Architecture_Modernization_Plan.md`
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

**Decision: Phase 2B is the next execution slice. Do not do extraction-track
cleanups first, and do not start extraction Phase 5 (AvalonEdit).**

Rationale:

- Phase 2B is the only slice already authorized by a human-qualified gate.
  Architecture Gate A recorded `Continue` for Phase 2B only (2026-08-29). It
  is small, fixes a real cross-project processing-scope defect, and is
  independent of every pending extraction item.
- The extraction findings from the architectural review are a separate
  workstream. None of them block 2B. They are tracked in Appendix A so
  nothing is lost. The larger items (IntelliSense contract consolidation,
  `TombLib.Scripting` retirement) deserve their own decisions and are not
  prerequisites of the lifecycle work.
- Extraction Phase 5 (AvalonEdit adapter) is **deferred**, not next. There is
  no second production consumer, so the roadmap's own stop conditions apply
  ("Stop if the package exists only to make the target diagram symmetrical").
  Revisit only after a real second host appears or modernization Phase 8A
  produces a thin adapter that another host needs.

Recommended downstream order and stopping point (do not execute here):

Stage 1 - Modernization lifecycle core (complete these three slices):

1. Phase 2B (this slice) - authorized now.
2. Phase 2C (generation and cancellation boundaries).
3. Phase 2D (deterministic disposal and initialization).
   2C and 2D each require their own evidence before starting. 2B-2D are the
   lifecycle work worth completing: they fix real defects (unbalanced
   processing scope, stale results mutating disposed editors, non-deterministic
   disposal) and are independent of every extraction item.

Stage 2 - Consolidation interlude (the Appendix A findings, after 2D):

4. Run the Appendix A items as a dedicated workstream, in this order:
   a. Workspace god-file decomposition and ScriptingStudio hygiene
      (independent; safe any time after 2B).
   b. Utility move to `Nickelony.TextEditor.Core` - MUST land before
      modernization Phases 4A/4B so those slices do not re-extract the same
      algorithms.
   c. IntelliSense contract consolidation - MUST land before modernization
      Phase 6A (capability contracts). Needs its own decision record.
   d. WinForms string-editor removal - owned by Phase 3C, or explicitly
      re-scoped out of the plan if 3A-3C are deferred.
   e. Retire the mixed `TombLib.Scripting` project - only after items b/c and
      after modernization slices that still build it (4B, 7A), or update the
      plan's validation matrix in the same change.

Stage 3 - Optional tail and stopping point:

5. The modernization phases after 2D (3A-3C settings, 4A-4C view/edit
   boundary, 5A-5D ports, 6A-6F capabilities, 7A-7C sessions, 8A-8B cleanup)
   are optional. Do them only with a concrete consumer/defect and focused
   evidence, never to complete the phase map.
6. **Stopping point: Architecture Gate B (after Phase 5D).** Gate B is the
   designed off-ramp. Do not start Phases 6A-8B unless Gate B records a human
   pass with measured dependency reduction. The expected, supported end state
   is `Stop and defer` at Gate B: keep 2B-2D plus the Appendix A interlude as
   the completed modernization, and stop adding ports, capabilities, or
   sessions.

## 2. Current position

Completed through: Phase 2D and the Appendix A consolidation interlude
(A1a-A5).

- 0A, 0C, 2A, 0B, 1A-Store, 1A-Filesystem, 1A-Bridge, Checkpoint A0, 1B,
  1B2a, 1B2b, 1C, 1D, 1E, 1F, 1G, 1H1, 1H2, 2B, 2C, 2D: all complete.
- Architecture Gate A: recorded `Continue` for Phase 2B only (human-qualified).
- Consolidation interlude (Stage 2): A1a-A5 complete (2026-08-30). See
  `TextEditorBase_ConsolidationInterlude_Execution.md`.
- Stage 3 (3A-8B): not started; optional and gated. The designed stopping
  point is Architecture Gate B with `Stop and defer`.
- Extraction track: Core and Workspace packages are integrated and consumed
  via the pinned local feed. The mixed `TombLib.Scripting` project retirement
  (roadmap Phase 6) is complete (interlude A5); the AvalonEdit adapter
  (roadmap Phase 5 / interlude A6) is deferred (no second consumer).

Known pre-existing test failure to classify, not fix: `TombEditor.Tests`
`ScriptingPhase0CompositionTests` disposes the async-disposable
`WorkspaceDocumentStore` synchronously. It is pre-existing and unrelated to
this slice; report it as pre-existing if it appears in your runs.

## 3. Phase identity and scope

- Phase ID: **2B - Rename Processing State Across All Control Types**
- Dependency: Phase 2A and a recorded Architecture Gate A `Continue` decision.
  Gate A authorizes this slice only; Phase 2C and later retain their own
  dependencies and proof gates.
- This is a cross-project processing-scope API cutover. Do not add
  request-generation tokens or speculative feature ports in the same prompt.

Primary references (read before editing):

- `TombLib/TombLib.Scripting.UI/Editors/IEditorControl.cs`
- `TombLib/TombLib.Scripting.UI/Bases/TextEditorBase.cs`
- `TombIDE/TombIDE.ScriptingStudio/Editors/ClassicScript/StringEditor/StringEditorView.xaml.cs`
- `TombIDE/TombIDE.ScriptingStudio/Controls/IEditorDocumentController.cs`
- `TombIDE/TombIDE.ScriptingStudio/Controls/EditorDocumentController.cs`
- `TombIDE/TombIDE.ScriptingStudio/Controls/EditorDocumentControllerCore.cs`

## 4. Fixed processing/open-state vocabulary

The names and meanings below are fixed for the handover (from the
modernization plan's "Processing and Open-State Vocabulary"). Use an
equivalent naming style only when the public API would otherwise conflict with
an existing type.

```csharp
public enum EditorProcessingMode
{
    Normal,
    Suppressed
}

public readonly record struct DocumentLoadOptions(
  EditorProcessingMode ProcessingMode = EditorProcessingMode.Normal);

public enum EditorOpenDisposition
{
    Persistent,
    Transient
}

public readonly record struct EditorViewLeaseOptions(
  EditorOpenDisposition Disposition = EditorOpenDisposition.Persistent);
```

Semantics that are binding:

- `EditorProcessingMode` is owned by an operation/session scope. A control or
  projection receives the scope and exposes only its current read-only mode;
  it does not become the long-lived authority for processing state. The scope
  is nest-safe, restores the previous mode in `Dispose`, and invalidates
  pending work when it ends.
- `DocumentLoadOptions` carries the requested initial mode into an
  editor/view load. It belongs to the UI lifecycle boundary and is NOT passed
  to the WPF-free document store or bridge.
- `EditorOpenDisposition` is owned only by the view host and lease. It is
  never passed to a headless document operation; a query or edit that does not
  need a view has no tab lifetime to manage.
- `Suppressed` is more accurate than `Silent` for editor processing;
  `Transient`/`OperationScoped` is more accurate for a view that should close
  after the operation. Neither is represented by `IsSilentSession`.
- Do not implement suppression as an unbalanced mutable flag on a view
  control.

Type placement guidance:

- These are UI lifecycle types, so they belong in `TombLib.Scripting.UI`
  (the layer that owns `IEditorControl`/`TextEditorBase`), not in the neutral
  packages and not in the WPF-free store.
- `TombLib.Scripting.UI` generates XML documentation and treats `CS1591` as an
  error. Every new public type and member needs XML documentation in the same
  change, or remain `internal` until the first cross-project consumer requires
  them public (test access uses `InternalsVisibleTo`).

## 5. Phase 2B checklist

- [x] Introduce one processing scope owner for `EditorProcessingMode` per
  editor lifecycle; controls expose the current mode but do not own an
  unbalanced public flag. The scope is the migration seam that Phase 7A may
  move into the session core without changing event semantics.
- [x] Replace `IsSilentSession` with the finalized processing-mode contract on
  `TextEditorBase`, `IEditorControl`, and the active WPF string-table editor.
  Do NOT migrate the unregistered WinForms implementation; Phase 3C is the
  sole owner of its no-caller audit and removal.
- [x] Replace `silentSession` parameters on `IEditorDocumentController`, the
  controller implementation, `EditorDocumentControllerCore`,
  `IEditorControl.Load`, and every editor load path with `DocumentLoadOptions`
  or an equivalent explicit scope.
- [x] Ensure backup creation, persistence scheduling, diagnostics scheduling,
  delayed notifications, and result publication all consult the same
  processing-state owner.
- [x] Keep `EditorOpenDisposition` out of document processing APIs; view
  disposition remains a host/lease concern.
- [x] Migrate existing silent-session tests rather than duplicating them.

## 6. Non-goals (explicitly out of scope)

- Do NOT touch the unregistered WinForms string editor
  (`TombIDE/TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`). Phase 2B
  must leave it unchanged; Phase 3C owns its no-caller audit and removal.
- Do NOT add request-generation tokens, cancellation vocabulary, or
  speculative feature ports. Phase 2C owns generation/cancellation.
- Do NOT put `EditorOpenDisposition` on a headless document operation.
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
- `TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj`
- (TombLib.Scripting only if a shared contract type must move; avoid if
  possible.)

Tests:

- `Tests/TombLib.Tests/TombLib.Tests.csproj`
- `Tests/TombEditor.Tests/TombEditor.Tests.csproj`

Existing silent-session tests are migrated, not duplicated, and new or
intentionally migrated tests use the `TextEditorBaseModernization` category.

## 8. Focused validation

Run in order; a phase is complete only when the exit criteria and focused
tests pass. A solution build alone is not an exit criterion.

```powershell
# TombLib editor/controller processing-mode tests
dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# TombIDE host/controller processing-mode tests
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"

# Focused builds
dotnet build TombLib/TombLib.Scripting.UI/TombLib.Scripting.UI.csproj
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj
```

Inspect the processing-mode migration tests specifically (the plan names no
new test file for 2B; migrate the existing silent-session coverage).

### Phase 2B exit criteria

- [ ] No active production editor, controller, or workspace path uses
  `IsSilentSession` or `silentSession`; the explicitly unregistered WinForms
  implementation remains only until the Phase 3C no-caller audit and removal.
- [ ] Normal and suppressed processing behavior is unchanged except for the
  intentional vocabulary and ownership correction.
- [ ] TombLib and TombIDE focused builds/tests pass.

## 9. Required plan update

After validation, update ONLY:

- the Phase 2B checklist checkboxes;
- the Phase 2B handover record (add one under the Phase 2B section if none
  exists, following the format of earlier handover records);
- the Phase 2B Progress Log row (Status, Date, notes).

Do not mark 2C or any later slice started.

## 10. Handover readiness checklist (before the first edit)

1. Read this file, the modernization plan, the applicable repository
   instructions (AGENTS.md, `.github/instructions/codebase-workflow.instructions.md`),
   the named primary references, and the current focused tests.
2. Confirm the phase entry dependencies (Phase 2A complete, Gate A `Continue`
   recorded) and current worktree state. Preserve existing user changes; do
   not fold them into the phase.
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

- a required contract is missing (e.g., the processing scope cannot be made
  nest-safe without changing unrelated ownership);
- an active production editor path cannot be migrated to the new vocabulary
  without bypassing the documented processing-state owner;
- the focused validation fails and the failure is not pre-existing.

Do not resolve these by inventing a new policy inside this implementation
phase. Do not start the slice merely to complete the phase map: it starts
because Gate A recorded a concrete consumer and removed dependency edge.

## 12. Report format

Report: changed files, behavior changes, tests/commands and results,
pre-existing failures classified separately (including the known
`ScriptingPhase0CompositionTests` disposal failure), deferred decisions, and
any measured dependency reduction (e.g., remaining `IsSilentSession` /
`silentSession` references after the cutover).

## Appendix A - Deferred extraction findings backlog (do NOT do in this slice)

Tracked separately from the modernization plan. Each item lists its trigger
("When"), which is the phase or condition after which it may run. None of
these are part of Phase 2B (this slice).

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
5. Remove the dead WinForms string editor
   (`TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`).
   When: owned by modernization Phase 3C; if 3A-3C are deferred, re-scope this
   removal out of the plan with a recorded decision and do it in the
   consolidation interlude.
6. ScriptingStudio internal hygiene: split the composition root
   (`ScriptingStudioServiceCollectionExtensions`, 556 lines) and decompose
   `StringEditorView.xaml.cs` (777), `FileExplorerViewModel.cs` (772), and
   `EditorDocumentController.cs` (705).
   When: consolidation interlude (after 2D); coordinate with 2C/2D since those
   phases touch the same controller files.
7. Extraction roadmap Phase 5 (AvalonEdit adapter): DEFERRED.
   When: revisit only after modernization 8A produces a thin adapter or a real
   second host appears. No second consumer today.

Explicit non-moves (keep out of neutral packages): LSP transport, restart,
watcher, and protocol range helpers; `TrackedDocumentStore`/`DocumentSnapshot`
(LSP mirror state); protocol DTOs; `ProcessJobObject`.

## Appendix B - References

- `TextEditorBase_Architecture_Modernization_Plan.md` (authoritative)
- `TextEditor_Extraction_Roadmap.md`
- `TextEditorUtilities_Architecture_Decision.md`
- `TextEditorBase_Architecture_Review.md`
- Repository guidance: `AGENTS.md`,
  `.github/instructions/codebase-workflow.instructions.md`,
  `.github/copilot-instructions.md`
