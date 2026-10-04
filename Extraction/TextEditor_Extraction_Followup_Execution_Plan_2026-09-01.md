# TextEditor Extraction Follow-up Execution Plan

Date: 2026-09-01  
Status: Complete 2026-09-01  
Scope: Post-extraction package-boundary cleanup across the `LanguageServer` package repository and the
`Tomb-Editor` host repository.

This plan turns the findings in `TextEditor_Extraction_Review_2026-08-31.md` into an executable sequence for
another agent. The extraction remains the correct architectural direction. The goal is not to move generic
editor behavior back into TombLib; it is to remove one accidental dependency, narrow one over-broad promise,
and harden the public APIs before `1.0.0`.

---

## 1. Decisions already made

- Keep the extracted Core, IntelliSense, Workspace, Commands, AvalonEdit editing, comments, bookmarks,
  diagnostics, TextMate, and Markdown slices in the `Nickelony.IDE.*` family.
- Do not use TombLib as a fallback home for code merely because it is small, niche, or currently has one host.
- Split AvalonEdit-to-Workspace integration out of the base `Nickelony.IDE.AvalonEdit` package so ordinary
  AvalonEdit consumers do not receive `Nickelony.IDE.Workspace` transitively.
- Own the AvalonEdit-to-Workspace bridge (projection and host contract) in `TombIDE.ScriptingStudio` as an
  internal host adapter instead of a new `Nickelony.IDE.AvalonEdit.Workspace` package. The bridge has exactly one
  consumer today and is the family's most opinionated piece; packaging it would add a fifth AvalonEdit-specific
  package that the planned AvaloniaEdit migration would have to port for no current benefit. Do not widen the
  toolkit-specific package surface speculatively; extract a package only when a second consumer appears.
- Keep `TextWorkspaceEditSelectionState` in base `Nickelony.IDE.AvalonEdit`; it is AvalonEdit-specific and is
  public API consumed by host editing services that must not gain a Workspace-bound dependency.
- Move the editor-view lease contracts and implementation to `Nickelony.IDE.Workspace`; they depend on workspace
  document identities but not on AvalonEdit or WPF.
- Keep `TextEditorStatusCoordinator` in `Nickelony.IDE.AvalonEdit`; harden its lifecycle instead of folding it into
  an unrelated helper or moving it back to the host.
- Keep `Nickelony.IDE.JsonSchema` as an optional experimental leaf for now, but describe and name it as a
  schema-wide vocabulary index rather than a context-aware JSON Schema completion engine.
- Keep Markdown and TextMate as opt-in leaf packages. Do not replace their focused dependencies or add another
  abstraction layer without a demonstrated consumer need.
- Do not pursue additional speculative genericization during this plan.
- Keep the family migration-shaped for a future AvaloniaEdit switch: Core, IntelliSense, Workspace, Commands,
  JsonSchema, and Tooling stay toolkit-agnostic; all AvalonEdit coupling stays inside the `Nickelony.IDE.AvalonEdit.*`
  packages and host adapters; the cross-toolkit seam contracts (`ITextEditTarget`, `ITextSnapshot`,
  `IWorkspaceDocumentProjection`, view leases) must never leak AvalonEdit types.

## 2. Target topology

```text
Nickelony.IDE.Core                         (dependency-free)
Nickelony.IDE.IntelliSense                 (-> Core)
Nickelony.IDE.Workspace                    (-> Core)
  Documents
  Editing
  Projections
  Views                                   (view-host and lease contracts)

Nickelony.IDE.AvalonEdit                   (-> Core + AvalonEdit)
  Bookmarks / ChangeMarkers / Comments / Diagnostics / Documents
  Editing / Editors / Navigation
  MUST NOT reference Workspace

Nickelony.IDE.AvalonEdit.IntelliSense      (optional leaf)
Nickelony.IDE.AvalonEdit.Markdown          (optional leaf)
Nickelony.IDE.AvalonEdit.TextMate          (optional leaf)
Nickelony.IDE.JsonSchema                   (experimental optional leaf)
Nickelony.IDE.Tooling                      (optional leaf)

TombIDE.ScriptingStudio owns the AvalonEdit-to-Workspace bridge as internal host code (no package):
  TextEditorWorkspaceProjection          (moved from the package, internal)
  IAvalonEditWorkspaceProjectionHost     (narrowed host contract, internal)
  TextWorkspaceEditSelectionState        (stays in base AvalonEdit: AvalonEdit-specific public API
                                          consumed by TombLib.Scripting.UI and ScriptingStudio)
```

The Tomb-Editor ownership boundary after this work should be:

- `TombLib.Scripting.UI`: reusable Tomb-Editor editor control and persistence behavior; no Workspace package
  dependency and no implementation of a workspace projection interface.
- `TombIDE.ScriptingStudio`: sole owner of the AvalonEdit-to-Workspace bridge; its internal adapter maps
  `TextEditorBase` operations to the workspace projection, plus window activation and document-controller
  orchestration.
- `TombLib.Scripting.TRX`: TRX-specific interpretation of the generic schema vocabulary index.

---

## 3. Execution rules

- Execute phases in order. Do not start a later phase until the current phase exit criteria pass.
- Treat the two repositories as one coordinated change, but keep their diffs and validation results distinct.
- Follow each repository's `AGENTS.md`, `.github/instructions`, and `.editorconfig` before editing.
- Use the Codebase Memory MCP workflow before repository exploration or edits.
- Preserve unrelated user changes in both worktrees.
- Keep source ASCII, CRLF, and the indentation style required by the owning repository.
- Do not add NLog to any `Nickelony.IDE.*` package.
- Keep Core, IntelliSense, and Workspace WPF-free.
- Add XML documentation for every new or renamed public API.
- Because the family is still preview, prefer a clean coordinated rename over permanent forwarding shims.
- Add a one-preview `[Obsolete]` compatibility shim only if an external consumer is known and cannot migrate in the
  same release. Record its removal version in this plan if a shim is introduced.
- After each substantive edit, run the narrowest affected test project before continuing.
- Do not commit, tag, or publish packages unless the user explicitly requests it.

---

## Phase 0 - Baseline and decision record

Purpose: establish a reproducible baseline and prevent the agent from solving a stale or partially renamed state.

### Tasks

- [x] Run `mcp_codebase-memo_list_projects` and refresh the architecture for both repositories.
- [x] Check `git status --short` in both repositories and record unrelated pre-existing changes without reverting
      them.
- [x] Confirm the live package family uses `Nickelony.IDE.*` names and identify the current preview version rather
      than relying on the stale pre-rename graph labels.
- [x] Read the applicable `AGENTS.md`, `.editorconfig`, and package instructions in both repositories.
- [x] Verify the current baseline builds before changing topology:
      `Nickelony.LanguageServer.slnx`, `TombIDE.ScriptingStudio`, `TombEditor.Tests`, and `TombLib.Tests`.
- [x] Run the current package tests that own projections, view leases, status coordination, and JsonSchema indexing.
- [x] Record any baseline failures. Do not fix unrelated failures as part of this plan.
- [x] Add an ADR or update the existing architecture decision record with the decisions in sections 1 and 2.
- [x] Confirm that `Nickelony.IDE.AvalonEdit` references Workspace only from `Projections/*` and its `.csproj`.
- [x] Confirm that production Tomb-Editor consumers of `TextEditorWorkspaceProjection` and view leases are confined
      to ScriptingStudio integration paths.

### Exit criteria

- [x] Both repository baselines and dirty-worktree constraints are recorded.
- [x] Existing focused tests are green, or pre-existing failures are explicitly documented.
- [x] The package split and JsonSchema vocabulary decision are recorded and require no further design gate.

### Phase 0 verification record (2026-09-01)

- Baseline builds all pass, 0 errors (pre-existing warnings only):
  - `Nickelony.LanguageServer.slnx`: succeeded, 173 warnings.
  - `TombIDE.ScriptingStudio`: succeeded, 62 warnings.
  - `TombEditor.Tests`: succeeded, 12 warnings.
  - `TombLib.Tests`: succeeded, 0 errors.
- Focused package tests green: `Nickelony.IDE.AvalonEdit.Tests` 140/140 (projection, view lease, status
  coordination), `Nickelony.IDE.Workspace.Tests` 55/55, `Nickelony.IDE.JsonSchema.Tests` 18/18. Host-side
  lease/projection classes (EditorViewLeaseTests, StudioSilentActionServiceLeaseTests, WorkspaceTextProjectionTests,
  DocumentControllerTextEditorHostTests, WorkspaceDocumentBridgeTests, TextWorkspaceEditApplierTests) 34/34.
  No baseline failures to record.
- Live family confirmed: all 10 packages `Nickelony.IDE.*` (Core, IntelliSense, Workspace, Commands, AvalonEdit,
  AvalonEdit.IntelliSense, AvalonEdit.Markdown, AvalonEdit.TextMate, JsonSchema, Tooling) + 10 test projects.
  Current preview version `preview.26` (LanguageServer `VersionSuffix`; all 10 Tomb-Editor `NickelonyIDE*Version`
  props at `1.0.0-preview.26`).
- Dirty worktrees recorded (do not revert; these are the Phase 0-19 changes): LanguageServer 392 entries,
  Tomb-Editor 432 entries, all uncommitted with mixed staged/unstaged state.
- `Nickelony.IDE.AvalonEdit` references Workspace only from `Projections/EditorViewLease.cs`,
  `Projections/TextEditorWorkspaceProjection.cs`, and its `.csproj` ProjectReference (line 26).
- Production Tomb-Editor consumers confined to ScriptingStudio: `EditorDocumentController.Workspace.cs` (projection
  construction), `DocumentControllerTextEditorHost.cs` (`IEditorViewHost`), `StudioSilentActionService.cs`
  (lease usage). `TextEditorBase` (.UI) implements `ITextEditorWorkspaceProjectionHost` only (removed in Phase 2);
  `.UI` has no `Nickelony.IDE.Workspace` package reference.
- ADR created: `LanguageServer/docs/adr/0001-ide-package-boundary-cleanup.md` and registered in the Codebase
  Memory ADR store for both `C-Users-Nicke-source-repos-LanguageServer` and
  `C-Users-Nicke-source-repos-Tomb-Editor`. Covers decisions in sections 1 and 2, including the no-new-package
  bridge decision and the JsonSchema vocabulary-index reframing.

---

## Phase 1 - Move view lease semantics into Workspace

Purpose: place UI-agnostic workspace view ownership in the WPF-free package that owns document identity.

### Source movement

- [x] Create a `Views` slice in `Nickelony.IDE.Workspace`.
- [x] Move `EditorOpenDisposition` to `Nickelony.IDE.Workspace.Views`.
- [x] Move `EditorViewLeaseOptions` to `Nickelony.IDE.Workspace.Views`.
- [x] Move `IEditorViewLease` to `Nickelony.IDE.Workspace.Views`.
- [x] Move `EditorViewAttachResult` and `EditorViewAttachStatus` to `Nickelony.IDE.Workspace.Views`.
- [x] Move `IEditorViewHost` to `Nickelony.IDE.Workspace.Views`.
- [x] Move the callback-based lease implementation out of AvalonEdit and rename `TextEditorViewLease` to
      `EditorViewLease` unless a more specific existing Workspace naming convention applies.
- [x] Keep the lease implementation free of WPF, AvalonEdit, TombIDE, logging, and service-locator dependencies.
- [x] Preserve these behavioral invariants: disposal is idempotent; only a newly acquired transient view closes;
      an existing view never closes; and the previously active view is restored once.
- [x] Remove the old AvalonEdit definitions after all consumers compile against Workspace.Views.

### Tests

- [x] Move package-level lease tests from `Nickelony.IDE.AvalonEdit.Tests` to
      `Nickelony.IDE.Workspace.Tests`.
- [x] Add a test for a persistent newly acquired view: disposal restores the previous view but does not close the
      leased view. (Covered by moved `PersistentAcquiredLease_DisposeDoesNotCloseViewButRestoresPrevious`.)
- [x] Add a test for an existing transient view: disposal does not close an unowned view. (Covered by moved
      `NonAcquiredLease_DisposeDoesNotCloseViewButRestoresPrevious`.)
- [x] Add a test that repeated disposal invokes neither callback more than once. (Covered by moved
      `TransientAcquiredLease_DisposeClosesViewAndRestoresPrevious`, which disposes twice.)
- [x] Update Tomb-Editor `EditorViewLeaseTests` and `StudioSilentActionServiceLeaseTests` to the Workspace.Views
      namespace and renamed implementation.
- [x] Run `Nickelony.IDE.Workspace.Tests` immediately after the move.
- [x] Build `TombIDE.ScriptingStudio` and run the two affected TombEditor test classes.

### Exit criteria

- [x] No view lease or view host contract remains under an AvalonEdit namespace.
- [x] `Nickelony.IDE.Workspace` remains WPF-free and references only Core.
- [x] Workspace lease tests and affected host tests pass.

### Phase 1 verification record (2026-09-01)

- New `Nickelony.IDE.Workspace.Views` slice: `Views/EditorViewLease.cs` holds `EditorOpenDisposition`,
  `EditorViewLeaseOptions`, `IEditorViewLease`, `EditorViewAttachResult`, `EditorViewAttachStatus`,
  `IEditorViewHost`, and the renamed `EditorViewLease` implementation (was `TextEditorViewLease`). Renamed to
  `EditorViewLease` for consistency with the surrounding `EditorView*` names; behavior unchanged and free of WPF,
  AvalonEdit, TombIDE, logging, and service-locator dependencies (only `Nickelony.IDE.Workspace.Documents`).
- Old `Nickelony.IDE.AvalonEdit/Projections/EditorViewLease.cs` deleted; `Projections/` now holds only Phase 2
  targets (`TextEditorWorkspaceProjection`, `ITextEditorWorkspaceProjectionHost`, `TextWorkspaceEditSelectionState`).
- Package lease tests moved to `Workspace.Tests/Views/EditorViewLeaseTests.cs` (5 tests, flat namespace
  `Nickelony.IDE.Workspace.Tests`); old `AvalonEdit.Tests/Projections/TextEditorViewLeaseTests.cs` deleted.
- Host retargeted: `DocumentControllerTextEditorHost` (using + `new EditorViewLease`), `StudioSilentActionService`,
  and host tests `EditorViewLeaseTests` + `StudioSilentActionServiceLeaseTests` now import
  `Nickelony.IDE.Workspace.Views`. Remaining `AvalonEdit.Projections` imports are only the Phase 2 projection/
  selection-state consumers (verified by grep; `TextEditorViewLease` has zero remaining matches).
- Version cycle: shared `VersionSuffix` preview.26 -> preview.27; packed all 13 packages, staged 26 files to
  `artifacts/packages`, cleared all `nickelony.*` NuGet cache dirs, bumped all 11 Tomb-Editor
  `NickelonyIDE*Version`/`NickelonyLanguageServerVersion` props to preview.27 (a partial bump caused NU1605 until
  the full family was packed and all props moved together).
- Verification: Workspace.Tests 60/60, AvalonEdit.Tests 135/135, full LanguageServer suite green (Client 196/196,
  Lua 151 passed + 4 pre-existing skips, others per baseline), TombIDE.ScriptingStudio build 0 errors,
  TombLib.Scripting.UI build 0 errors, host lease test classes 4/4.

---

## Phase 2 - Move the AvalonEdit-Workspace bridge to ScriptingStudio as a host-owned adapter

Purpose: remove the opinionated workspace dependency from the base AvalonEdit package by moving the
AvalonEdit-to-Workspace bridge (projection and host contract) into the host as internal adapter code, instead of
creating a fifth AvalonEdit-specific package. The bridge is single-consumer, most-opinionated host integration, so
it is owned by `TombIDE.ScriptingStudio`, not packaged; this also keeps the toolkit-specific package surface small
for the planned AvaloniaEdit migration.

### Keep in the base package

- [x] Keep `TextWorkspaceEditSelectionState` in base `Nickelony.IDE.AvalonEdit`. It is AvalonEdit-specific
      (`Capture` takes `ICSharpCode.AvalonEdit.TextEditor`) and is public API consumed by host editing services
      (`TombLib.Scripting.UI` `TextWorkspaceEditApplier` and `TombIDE.ScriptingStudio` `TextWorkspaceCommandService`).
      The type does not import Workspace, so keeping it does not block the base package's Workspace removal.

### LanguageServer: remove the bridge from the base package

- [x] Move `TextEditorWorkspaceProjection` and `ITextEditorWorkspaceProjectionHost` out of base
      `Nickelony.IDE.AvalonEdit` into `TombIDE.ScriptingStudio` as internal types. Delete the package copies; do
      not create a new package or a new test project.
- [x] Remove the `Nickelony.IDE.Workspace` project reference from `Nickelony.IDE.AvalonEdit.csproj`.
- [x] Remove the `Projections` source folder from the base package.
- [x] Verify no source outside ScriptingStudio imports Workspace from the base AvalonEdit project.
- [x] Verify the packed base AvalonEdit `.nuspec` has no direct or transitive Workspace dependency.

### TombLib.Scripting.UI cleanup

- [x] Remove `ITextEditorWorkspaceProjectionHost` from the `TextEditorBase` inheritance list.
- [x] Remove the old projection namespace import from `TextEditorBase`.
- [x] Keep `WorkspaceEditTarget` or rename it to a neutral `ActiveEditTarget` only if the full host call-site audit
      confirms the rename improves the general editor API; do not rename it solely for symmetry.
- [x] Keep content application, persisted-baseline, backup synchronization, and change-marker behavior in
      `TextEditorBase`; these are editor capabilities used by the host adapter.
- [x] Do not add a direct `Nickelony.IDE.Workspace` package reference to `TombLib.Scripting.UI`.
- [x] Build `TombLib.Scripting.UI` immediately and inspect resolved dependencies to confirm Workspace is gone.

### ScriptingStudio host adapter

- [x] Move `TextEditorWorkspaceProjection` into `TombIDE.ScriptingStudio` and make it internal; preserve
      conflict, version, identity, delete-barrier, publish, selection, caret, and suppression behavior exactly.
- [x] Move and rename the host contract to an internal `IAvalonEditWorkspaceProjectionHost`.
- [x] Narrow the host contract to operations the projection actually calls. Remove the unused parameterless
      `RunContentChangedWorker()` member.
- [x] Replace implementation-shaped names with semantic names. Preferred mappings:
      `WorkspaceEditTarget` -> `ActiveEditTarget`,
      `ApplyWorkspaceContent` -> `ApplyAuthoritativeContent`,
      `ApplyWorkspaceBaseline` -> `ApplyAuthoritativeBaseline`,
      `SetWorkspacePersistedContent` -> `RecordPersistedContent`, and
      `RunContentChangedWorker(string)` -> `ProcessContentChange(string)`.
- [x] Add a small internal adapter in `TombIDE.ScriptingStudio/TextEditing` that implements
      `IAvalonEditWorkspaceProjectionHost` and wraps a `TextEditorBase`; map the semantic operations to the
      existing TombLib methods without duplicating persistence logic.
- [x] Keep tab activation, editor creation, editor closing, and previous-editor restoration in
      `DocumentControllerTextEditorHost`.
- [x] Update `EditorDocumentController.Workspace` to construct
      `TextEditorWorkspaceProjection(textEditor, adapter)`.
- [x] No new package reference is required: ScriptingStudio already references base `Nickelony.IDE.AvalonEdit`
      and `Nickelony.IDE.Workspace`. Do not add any adapter package.
- [x] Ensure no TombLib project references the bridge types.

### Version cycle

- [x] Bump the shared `VersionSuffix` in the LanguageServer `Directory.Build.props` to the next preview
      (e.g. `preview.27`).
- [x] Pack the changed packages only: base `Nickelony.IDE.AvalonEdit` (loses the Workspace reference) and
      `Nickelony.IDE.Workspace` (gains the `Views` slice). No new package is created, so no new
      `NickelonyIDE*Version` property is needed.
- [x] Stage each `.nupkg`/`.snupkg` pair to `artifacts/packages` and clear the affected
      `~\.nuget\packages\nickelony.*` cache directories.
- [x] Build and test the LanguageServer solution, then build the affected Tomb-Editor consumers
      (`TombLib.Scripting.UI`, the scripting language projects, `TombIDE.ScriptingStudio`, and the test projects).

### Tests

- [x] Move `TextEditorWorkspaceProjectionTests` from `Nickelony.IDE.AvalonEdit.Tests` into the Tomb-Editor test
      suite (`WorkspaceTextProjectionTests` or a sibling host test class).
- [x] Preserve tests for attach, refresh, publish acknowledgement, conflicts, delete barriers, selection restoration,
      document changes, and disposal/detach behavior.
- [x] Add a test proving `Detach()` clears the active edit target only when it still owns that target.
- [x] Add a test proving a failed attach does not leave the host bound to a stale projection target.
- [x] Update `WorkspaceTextProjectionTests` to construct the ScriptingStudio adapter where appropriate.
- [x] Preserve the backup creation/removal test; it proves the adapter still reaches TombLib persistence behavior.
- [x] Preserve controller-open attach ordering, attach-failure cleanup, find/replace publication, and one-MiB
      publication benchmark coverage.
- [x] Add a test proving an ordinary `TextEditorBase` can be constructed and used without loading Workspace
      integration types.
- [x] Run affected `WorkspaceTextProjectionTests`, `EditorViewLeaseTests`, and
      `StudioSilentActionServiceLeaseTests`.
- [x] Run the existing base AvalonEdit tests to prove the package remains functional after losing Workspace.
- [x] Build `TombLib.Scripting.UI`, all four scripting language projects, and `TombIDE.ScriptingStudio`.

### Exit criteria

- [x] Base `Nickelony.IDE.AvalonEdit` builds and tests without any Workspace reference (source, resolved assets,
      and package metadata).
- [x] `TombLib.Scripting.UI` has no Workspace dependency in source or resolved assets.
- [x] ScriptingStudio is the sole Tomb-Editor owner of the AvalonEdit-to-Workspace bridge, implemented as internal
      host code (no adapter package exists).
- [x] Projection behavior has no intentional semantic changes.
- [x] Backup, dirty-state, projection, lease, and editor-restoration tests pass.


### Phase 2 verification record (2026-09-01)

- `TextWorkspaceEditSelectionState` stayed in base `Nickelony.IDE.AvalonEdit` but moved from `Projections/` to
  `Editing/` (namespace `Nickelony.IDE.AvalonEdit.Editing`) so the `Projections` folder could be removed; it is
  AvalonEdit-specific public API consumed by `TombLib.Scripting.UI` `TextWorkspaceEditApplier` and
  `TombIDE.ScriptingStudio` `TextWorkspaceCommandService` (both retargeted to the Editing namespace).
- Bridge moved to `TombIDE.ScriptingStudio/TextEditing` as internal host code: `TextEditorWorkspaceProjection`
  (internal sealed; conflict/version/identity/delete-barrier/publish/selection/caret/suppression behavior
  preserved verbatim), `IAvalonEditWorkspaceProjectionHost` (internal; parameterless `RunContentChangedWorker()`
  removed; semantic names `ActiveEditTarget`, `ApplyAuthoritativeContent`, `ApplyAuthoritativeBaseline`,
  `RecordPersistedContent`, `ProcessContentChange`), and `AvalonEditWorkspaceProjectionHostAdapter` (internal;
  wraps `TextEditorBase`, maps the semantic operations onto `WorkspaceEditTarget`/`ApplyWorkspaceContent`/
  `ApplyWorkspaceBaseline`/`SetWorkspacePersistedContent`/`RunContentChangedWorker(content)` without duplicating
  persistence logic).
- Package copies deleted; `Nickelony.IDE.AvalonEdit.csproj` and `Nickelony.IDE.AvalonEdit.Tests.csproj` lost their
  `Nickelony.IDE.Workspace` ProjectReference; the base package `Projections/` folder is gone.
- Host wiring: `EditorDocumentController.Workspace` constructs `new TextEditorWorkspaceProjection(textEditor,
  new AvalonEditWorkspaceProjectionHostAdapter(textEditor))`; `TextEditorBase` no longer implements
  `ITextEditorWorkspaceProjectionHost` and dropped the Projections import (it keeps `WorkspaceEditTarget`,
  `ApplyWorkspaceContent`, `ApplyWorkspaceBaseline`, `SetWorkspacePersistedContent`, and `RunContentChangedWorker*`
  as editor capabilities; no rename to `ActiveEditTarget`).
- Tests: the 4 package projection tests moved to `TombEditor.Tests/ScriptingStudio/TextEditorWorkspaceProjectionTests.cs`
  (fake host implements `IAvalonEditWorkspaceProjectionHost`) plus new
  `Detach_ClearsActiveEditTargetOnlyWhenItStillOwnsTheTarget` and
  `FailedAttach_DoesNotLeaveHostBoundToStaleProjectionTarget` (attach failure now clears the host active target)
  and `PlainTextEditor_ConstructsAndEditsWithoutWorkspaceIntegrationTypes`. `WorkspaceTextProjectionTests`
  constructs the ScriptingStudio adapter; `TextWorkspaceEditApplierTests` retargeted to the Editing namespace.
- Version cycle: shared `VersionSuffix` preview.27 -> preview.28; per the recorded NU1605 lesson the FULL 13-package
  family was packed (not only the two changed packages), staged 26 files to `artifacts/packages`, cleared all
  `nickelony.*` caches, and all 11 Tomb-Editor props bumped to preview.28 together.
- Verification: LanguageServer solution builds 0 errors (171 warnings); full LS suite green (Core 350, Commands 19,
  IntelliSense 65, Workspace 60, AvalonEdit 131 [-4 moved], AvalonEdit.IntelliSense 35, TextMate 6, Markdown 18,
  JsonSchema 18, Tooling 14, Lua 151 + 4 pre-existing skips, Client 196). Tomb-Editor consumers build 0 errors:
  `TombLib.Scripting.UI` (resolved assets contain zero `Nickelony.IDE.Workspace` references), all four language
  projects, `TombIDE.ScriptingStudio`, and `TombEditor.Tests`. The packed base AvalonEdit `.nuspec` depends only on
  Core and AvalonEdit. Host tests: affected classes 24/24; full TombEditor.Tests 344/344 (337 baseline + 7 new).
  Bridge types are referenced only by ScriptingStudio production code and TombEditor.Tests; no TombLib project
  references them.
---

## Phase 3 - Harden TextEditorStatusCoordinator

Purpose: retain the correctly placed AvalonEdit behavior while making its public lifecycle safe before `1.0.0`.

### Contract

- [x] Keep `TextEditorStatusCoordinator` in `Nickelony.IDE.AvalonEdit.Editors`.
- [x] Make `Attach()` idempotent so repeated calls cannot subscribe duplicate event handlers.
- [x] Keep `Dispose()` idempotent.
- [x] Make `Attach()` after disposal throw `ObjectDisposedException`.
- [x] Validate `TryHandleZoom` arguments: `minZoom <= maxZoom`, positive `zoomStepSize`, finite positive
      `defaultFontSize`, and non-null callback.
- [x] Preserve current host behavior: one font-size application and one zoom callback only when the effective zoom
      changes; zero delta or an already reached bound returns `false` without callbacks.
- [x] Do not fold status behavior into navigation or editing helpers; it owns event subscription and zoom state.

### Tests

- [x] Add `Attach_Twice_RaisesOneStatusCallback`.
- [x] Add `Dispose_Twice_UnsubscribesOnceAndDoesNotThrow`.
- [x] Add `Attach_AfterDispose_ThrowsObjectDisposedException`.
- [x] Add invalid zoom-range, step-size, and font-size tests.
- [x] Retain positive delta, negative delta, minimum, maximum, zero delta, caret, and selection tests.
- [x] Run `Nickelony.IDE.AvalonEdit.Tests` immediately after the edit.
- [x] Run the affected `TextEditorBase` zoom and disposal tests in Tomb-Editor.

### Exit criteria

- [x] Status coordinator lifecycle behavior is explicit and completely covered.
- [x] `TextEditorBase` zoom and disposal behavior is unchanged.


### Phase 3 verification record (2026-09-01)

- `TextEditorStatusCoordinator` stayed in `Nickelony.IDE.AvalonEdit.Editors` (base package); no API surface change.
- `Attach()` is now idempotent: an `_attached` flag prevents duplicate event subscriptions on repeated calls, and
  `ObjectDisposedException.ThrowIf(_disposed, this)` makes `Attach()` after disposal throw
  `ObjectDisposedException`. `Dispose()` is idempotent: a `_disposed` flag makes repeated disposal a no-op and
  unsubscribes only when attached.
- `TryHandleZoom` now validates all arguments before touching zoom state: `minZoom <= maxZoom`
  (`ArgumentOutOfRangeException.ThrowIfGreaterThan`), positive `zoomStepSize`
  (`ArgumentOutOfRangeException.ThrowIfNegativeOrZero`), finite positive `defaultFontSize` (manual compound
  check, message "Default font size must be a finite positive number."), and non-null `applyFontSize` (already
  present). Zoom semantics are unchanged: one font-size application and one zoom callback only when the effective
  zoom changes; zero delta or an already reached bound still returns `false` without callbacks.
- XML docs gained `<remarks>` on `Attach()` and `<exception>` elements on `Attach()` and `TryHandleZoom()`
  (CS1591 is an error in this library project). No new public members, so no `PublicAPI` file change was needed.
- Tests: 9 new tests in `Tests/Nickelony.IDE.AvalonEdit.Tests/TextEditorStatusCoordinatorTests.cs`
  (`Attach_Twice_RaisesOneStatusCallback`, `Attach_RaisesStatusOnSelectionChange` added for selection coverage,
  `Dispose_Twice_UnsubscribesOnceAndDoesNotThrow`, `Attach_AfterDispose_ThrowsObjectDisposedException`,
  `TryHandleZoom_MinZoomGreaterThanMaxZoom_ThrowsArgumentOutOfRangeException`,
  `TryHandleZoom_NonPositiveZoomStepSize_ThrowsArgumentOutOfRangeException`,
  `TryHandleZoom_NonFiniteDefaultFontSize_ThrowsArgumentOutOfRangeException`,
  `TryHandleZoom_NonPositiveDefaultFontSize_ThrowsArgumentOutOfRangeException`,
  `TryHandleZoom_NullApplyFontSize_ThrowsArgumentNullException`). The selection test pre-positions the caret at
  the selection end so only the selection change raises the status callback.
- Verification: `Nickelony.IDE.AvalonEdit.Tests` 140/140 (131 baseline + 9 new; the single CA1822 warning is
  pre-existing in `TextEditorFormattingService`). Tomb-Editor affected tests in `TombLib.Tests` 31/31
  (`TextEditorBaseDisposalTests` + `TextEditorSettingsValidationTests`); `TextEditorBase` zoom and disposal
  behavior unchanged.
- No version cycle: Phase 3 changes behavior but not the public API surface, and the plan reserves the coordinated
  version cycle for Phase 7. Development consumers use ProjectReference and pick up the hardening immediately.

---

## Phase 4 - Reframe JsonSchema as a vocabulary index

Purpose: make the package's API promise match its actual global flatten-and-deduplicate semantics. Do not build a
context-aware JSON Schema engine in this phase.

### Public API and behavior

- [x] Keep `Nickelony.IDE.JsonSchema` isolated from Core, IntelliSense, Workspace, and AvalonEdit.
- [x] Rename `JsonSchemaIndex` to `JsonSchemaVocabularyIndex`.
- [x] Rename `JsonSchemaIndexBuilder` to `JsonSchemaVocabularyIndexBuilder`.
- [x] Rename `JsonSchemaIndexResult` consistently to `JsonSchemaVocabularyIndexResult`.
- [x] Review `JsonSchemaPropertyDescriptor` and retain its name only if the docs clearly state that it is a
      schema-wide, context-free descriptor; otherwise rename it consistently with the vocabulary API.
- [x] Keep `SchemaTraversal` internal.
- [x] Preserve cycle-safe traversal, `$defs`, legacy `definitions`, references, arrays, combinators, enums, constants,
      parse diagnostics, and deterministic first-occurrence behavior.
- [x] Do not add path-sensitive property lookup, validation, document-position resolution, schema-node identity, or
      completion filtering without a separately approved design and consumer.

### Documentation

- [x] Mark the package as an experimental optional integration in its README and package-family README.
- [x] State explicitly that the index flattens reachable schemas into a global vocabulary.
- [x] State explicitly that duplicate property names are deduplicated and the first deterministic occurrence wins.
- [x] State explicitly that the package is not a validator and not a context-aware completion engine.
- [x] Keep file loading, logging, language categorization, and UI presentation outside the package.

### Tomb-Editor adaptation

- [x] Update `TRXGameFlowSchemaService` to the renamed vocabulary APIs.
- [x] Keep conversion to `TRXGameFlowSchemaModel`, keyword categories, logging, and resource-path handling inside
      `TombLib.Scripting.TRX`.
- [x] Verify completion still intentionally offers the global TRX property vocabulary.
- [x] Verify hover still intentionally resolves descriptors by global property name.
- [x] Add a TRX regression test for duplicate property names if the product relies on first-occurrence behavior.

### Tests

- [x] Rename and update all JsonSchema package tests.
- [x] Add a test where two reachable objects declare the same property name with different types/descriptions and
      assert the documented deterministic winner.
- [x] Add a test confirming nested path information is not implied by the public result.
- [x] Run `Nickelony.IDE.JsonSchema.Tests` immediately after the rename.
- [x] Build `TombLib.Scripting.TRX` and run its schema, completion, hover, and highlighting tests.


### Phase 4 verification record (2026-09-01)

- Package reframed as a vocabulary index: `Nickelony.IDE.JsonSchema` source files renamed to
  `JsonSchemaVocabularyIndex.cs`, `JsonSchemaVocabularyIndexBuilder.cs`, `JsonSchemaVocabularyIndexResult.cs`, and
  `JsonSchemaVocabularyPropertyDescriptor.cs` (the descriptor is documented as a schema-wide, context-free descriptor:
  name, JSON types, description only, no path/location). `JsonSchemaPropertyType` and internal `SchemaTraversal`
  unchanged. No new features: no path-sensitive lookup, validation, document-position resolution, schema-node
  identity, or completion filtering. Behavior preserved verbatim (cycle-safe traversal, `$defs`, legacy
  `definitions`, references, arrays, combinators, enums, constants, parse diagnostics, first-occurrence dedup).
- Docs: package README marked **experimental optional integration** with explicit flatten-to-global-vocabulary,
  first-occurrence-wins dedup, and not-a-validator/not-a-completion-engine statements; family README gained an
  "Experimental optional IDE packages" section pointing at the JsonSchema vocabulary index. Builder still never
  touches file paths or logging; hosts keep file loading, logging, keyword categorization, and UI presentation.
- Tests: `JsonSchemaVocabularyIndexBuilderTests` renamed; +2 new tests -
  `Build_DuplicatePropertyDifferentTypes_FirstOccurrenceWins` (root string vs reachable $defs array for the same
  name; root wins) and `Build_DoesNotImplyNestedPathInformation` (deep-declared properties appear flat in the
  global vocabulary with no path info; the container property is itself a vocabulary entry). Suite 20/20.
- Tomb-Editor: `TRXGameFlowSchemaService` retargeted to `JsonSchemaVocabularyIndexBuilder`/
  `JsonSchemaVocabularyIndexResult`/`JsonSchemaVocabularyIndex`/`JsonSchemaVocabularyPropertyDescriptor`;
  conversion to `TRXGameFlowSchemaModel`, keyword categories, logging, and resource-path handling stay inside
  `TombLib.Scripting.TRX`. New TRX regression test `DuplicatePropertyNames_DeduplicateKeepingFirstOccurrence`
  (real schema load path, temp fixture) asserts the root string descriptor wins over a reachable $defs array and
  the keyword classification does not become a collection.
- Version cycle: shared `VersionSuffix` preview.28 -> preview.29; FULL 13-package family packed (NU1605 lesson), 26
  files staged to `artifacts/packages` (old preview.28 pairs removed first), all `nickelony.*` caches cleared, and
  all 11 Tomb-Editor props bumped to preview.29 together. This cycle was required (unlike Phase 3) because the
  JsonSchema rename is a breaking public-API change and `TombLib.Scripting.TRX` consumes it via PackageReference.
- Verification: `Nickelony.IDE.JsonSchema.Tests` 20/20; pack-time full LanguageServer solution build 0 errors;
  `TombLib.Scripting.TRX` builds 0 errors against preview.29; TRX schema/completion/hover/highlighting tests 22/22
  and the broader TRX-related surface 132/132 (schema service, completion manager, hover, highlighting, editor
  settings, script replacer, tooltips, incomplete JSON5 resilience, model, programmatic edit, Tomb1Main tooltip);
  `TombIDE.ScriptingStudio` builds 0 errors against preview.29 (version cycle clean for all consumers). No other
  LanguageServer package references JsonSchema, so the rename is confined to the package, its tests, and TRX.

### Exit criteria

- [ ] The package's names and README no longer imply context-aware schema completion.
- [ ] TRX behavior is unchanged and package tests document the global vocabulary contract.
- [ ] No additional dependency has entered the JsonSchema package.

### Host-local fallback, only if the package is rejected

Do not execute this fallback alongside the vocabulary-package path. Use it only if maintainers explicitly decide
that a single-consumer experimental package is unacceptable.

- [ ] Move the builder, result, descriptors, traversal, and tests specifically into `TombLib.Scripting.TRX`.
- [ ] Keep the code internal unless another Tomb-Editor project has a demonstrated consumer.
- [ ] Remove the `Nickelony.IDE.JsonSchema` package/project and all centralized version properties.
- [ ] Do not move this code into general `TombLib` or `TombLib.Scripting.UI`.
- [ ] Re-run all TRX schema, completion, hover, and highlighting tests.

---

## Phase 5 - Document package tiers and non-goals

Purpose: make optional architectural choices visible so consumers do not mistake every package for a required IDE
pattern.

### Package-family documentation

- [x] Add a package-tier matrix to the LanguageServer root README:
      foundations, editor adapters, optional integrations, experimental extras, and language-server packages.
- [x] Classify Core, IntelliSense, and Workspace as WPF-free foundations.
- [x] Classify base AvalonEdit and AvalonEdit.IntelliSense as editor adapters.
- [x] Classify Markdown, TextMate, and Tooling as optional integrations; document that the AvalonEdit-to-Workspace
      bridge is ScriptingStudio-owned host code, not a package.
- [x] Classify JsonSchema vocabulary indexing as experimental until a second real consumer or a stable contract
      justifies promotion.
- [x] Document that projections and leases are optional workspace architecture, not a requirement for using the
      editor packages.
- [x] Document that Markdown intentionally brings Markdig and TextMate intentionally brings TextMateSharp.
- [x] Add a dependency diagram showing that base AvalonEdit does not depend on Workspace.
- [x] Update package READMEs and samples for moved namespaces and package references.

### Tomb-Editor documentation

- [x] Update `TextEditor_Extraction_Review_2026-08-31.md` so its open items point to this execution plan.
- [x] Record the final package-boundary outcome in `Unified_TextEditor_Extraction_Plan_2026-08-31.md` as a
      post-extraction follow-up, without rewriting historical phase records.
- [x] Update any extraction audit that still says projections live in base AvalonEdit.
- [x] Record whether JsonSchema stayed experimental or followed the host-local fallback.

### Exit criteria

- [x] A new consumer can identify the minimum package set without reading source.
- [x] Optional dependencies and opinionated integrations are explicit.
- [x] Historical extraction documents remain accurate and link to the final decision.

> **Phase 5 verification record (met 2026-09-01):**
> - LanguageServer root README gained a `## Package tiers` section with a tier matrix (Foundations / Editor
>   adapters / Optional integrations / Experimental extras / Language-server packages), tier notes and non-goals,
>   and an ASCII dependency diagram showing base `Nickelony.IDE.AvalonEdit` depends only on Core + AvalonEdit
>   (no Workspace). The notes document that the AvalonEdit-to-Workspace bridge is ScriptingStudio-owned host code
>   (not a package), that projections and view leases are optional workspace architecture, that Markdown
>   intentionally brings Markdig and TextMate intentionally brings TextMateSharp, and that JsonSchema is
>   experimental until a second real consumer or stable contract appears. `Repository layout` now lists all 13
>   packages.
> - Package READMEs updated for moved namespaces and dependencies: `Nickelony.IDE.Workspace` README now documents
>   all four slices (Documents, Editing, Projections, Views - the Phase 2 lease move) plus an "Optional
>   architecture" note; base `Nickelony.IDE.AvalonEdit` README gained a "No Workspace dependency" section and now
>   lists `TextWorkspaceEditSelectionState` under `Editing`; `Nickelony.IDE.AvalonEdit.Markdown` and
>   `Nickelony.IDE.AvalonEdit.TextMate` READMEs gained explicit "Dependencies" notes documenting the intentional
>   Markdig / TextMateSharp leaves. No source sample in `Samples/` references moved IDE namespaces (the only
>   sample host is LSP-only and unchanged).
> - Tomb-Editor docs: `TextEditor_Extraction_Review_2026-08-31.md` open items (JsonSchema, StatusCoordinator,
>   CONSIDER items) now carry STATUS notes pointing at this plan's Phases 3-5. `Unified_TextEditor_Extraction_Plan_2026-08-31.md`
>   gained a `Post-extraction follow-up (2026-09-01)` section recording the final topology (lease -> Workspace.Views,
>   bridge -> ScriptingStudio host code, selection state -> AvalonEdit.Editing), the JsonSchema outcome
>   (stayed experimental vocabulary package, not the host-local fallback), and the tier list, without rewriting
>   historical phase records. The two audits that still claimed projections/leases live in base AvalonEdit
>   (`TextEditor_UI_Extraction_Candidates_Review_2026-08-31.md` C.4 + destination map + execution order, and
>   `ScriptingStudio_Extraction_Audit_2026-08-31.md` Phase 16 shipment record) gained SUPERSEDED status notes
>   pointing at this plan.
> - Doc-only phase: no version bump, no repack, no code or test changes (nothing to build or test).

> **Phase 5 follow-up correction (2026-09-01):** the shipped package READMEs were subsequently de-Tombed per
> maintainer feedback. The generic `Nickelony.IDE.*` READMEs and the family root README no longer name any Tomb
> project and now act purely as feature/usage carriers with plain dependency statements; the tier matrix and
> dependency diagram are unchanged. The host-specific narrative (bridge ownership in ScriptingStudio) lives only
> in the Tomb-Editor `Extraction/` docs and this plan.

---

## Phase 6 - Add a build-time package-boundary guard

Purpose: prevent future feature work from silently restoring the dependency that this plan removes, using the
cheapest mechanism that moves detection to build time rather than a bespoke test harness.

### Tasks

- [x] Add a family-wide MSBuild guard in the LanguageServer repository (`Directory.Build.targets`) that fails the
      build if any `Nickelony.IDE.*` package project references `Nickelony.IDE.Workspace` by `ProjectReference` or
      `PackageReference`. One target covers both the base AvalonEdit rule and the broader no-package-references-
      Workspace rule; test projects are exempt because they legitimately reference the packages they test.
- [x] No matrix test harness, no `.nuspec` parsing, and no host-side test: packed metadata stays covered by the
      Phase 7 release verification, and the only transitive path into `TombLib.Scripting.UI` is the base AvalonEdit
      package, which the build-time guard protects.
- [x] Run the guard once in a deliberately failing local probe (temporarily re-add the Workspace reference), confirm
      the build fails, revert only that probe, and rerun the build green to prove the guard discriminates correctly.

### Exit criteria

- [x] The Workspace-boundary invariant is executable at build time rather than documentation-only.
- [x] A regression is caught the moment the reference is added, not at release time.

> **Phase 6 verification record (2026-09-01):**
> - `LanguageServer/Directory.Build.targets` gained a `GuardNoWorkspacePackageReferences` target that errors on
>   build when any `Nickelony.IDE.*` package project (test projects excluded) declares `Nickelony.IDE.Workspace`
>   as a `ProjectReference` or `PackageReference`. It runs on every build of `Nickelony.LanguageServer.slnx`; no
>   test project, CI wiring, or nuspec parsing was added.
> - Deliberately-failing probe: temporarily re-added a `Nickelony.IDE.Workspace` `ProjectReference` to
>   `Nickelony.IDE.AvalonEdit.csproj`; the build failed with the guard's error message at
>   `Directory.Build.targets(18,5)`; the probe was fully reverted (zero `Workspace`/`PROBE` matches remain in the
>   csproj) and the project rebuilt green (0 errors), proving the guard discriminates correctly.
> - Package READMEs de-Tombed (maintainer feedback): the shipped `Nickelony.IDE.*` READMEs and the family root
>   README no longer name any Tomb project (`Tomb Editor`, `TombIDE.ScriptingStudio`, `TombIDE`, `TombLib`, or the
>   Tomb-Editor repository). Tier notes now speak generically about host-owned bridge code and plain dependency
>   statements; a sweep confirms zero `Tomb`/`TombIDE`/`TombLib`/`ScriptingStudio` matches across all shipped
>   README files.

---

## Phase 7 - Coordinated package and host release

Purpose: ship the topology change as one coherent preview family and verify all affected host behavior.

### Package preparation

- [x] Choose the next preview version from the live repository state; do not hard-code a stale version from this
      document.
- [x] Update the shared LanguageServer family version once.
- [x] Pack the complete package family when shared versions or dependency IDs require it.
- [x] Inspect base AvalonEdit package metadata and confirm Workspace is absent.
- [x] Clear the local NuGet caches for every changed package before validating Tomb-Editor.

### Tomb-Editor consumption

- [x] Update all changed `Nickelony.IDE.*` package versions together. No new version property is required because
      no new package is introduced.
- [x] Remove obsolete namespace imports and stale package references (including the stale `Nickelony.IDE.Workspace`
      reference in `Tests/TombLib.Scripting.Tests` if it remains unused).
- [x] Search both repositories for old projection, lease, status, and JsonSchema vocabulary type names.
- [x] Verify all remaining old-name matches are intentional historical documentation or compatibility shims.

### Focused validation

- [x] Build and test `Nickelony.IDE.Workspace`.
- [x] Build and test `Nickelony.IDE.AvalonEdit`.
- [x] Build and test `Nickelony.IDE.JsonSchema`.
- [x] Build `TombLib.Scripting.UI`.
- [x] Build `TombLib.Scripting.ClassicScript`, `TombLib.Scripting.GameFlowScript`,
      `TombLib.Scripting.Lua`, and `TombLib.Scripting.TRX`.
- [x] Build `TombIDE.ScriptingStudio`.
- [x] Run focused TombEditor tests for workspace projections, view leases, silent actions, zoom, disposal, TRX schema,
      completion, hover, and highlighting.

### Full validation

- [x] Build `Nickelony.LanguageServer.slnx` with zero errors.
- [x] Run the full LanguageServer test suite and record passed, failed, and skipped counts.
- [x] Build `Tomb Editor.sln` with zero errors.
- [x] Run `TombEditor.Tests` and record passed, failed, and skipped counts.
- [x] Run `TombLib.Tests` and record passed, failed, and skipped counts.
- [x] If the two known collectible-editor GC tests fail only in the full suite, rerun them in isolation and record
      both outcomes; do not silently classify new failures as existing flakes.
- [x] Run the build-time package-topology guard (MSBuild check from Phase 6).
- [x] Check `git diff --check` and review both repository diffs for accidental generated output or metadata churn.
- [x] Check final `git status --short` in both repositories.

### Exit criteria

- [x] Both solutions build with zero errors.
- [x] All new and affected tests pass; any unrelated baseline failure is explicitly accounted for.
- [x] Base AvalonEdit has no Workspace dependency in source, resolved assets, or package metadata.
- [x] TombLib.Scripting.UI has no Workspace dependency in source or resolved assets.
- [x] ScriptingStudio owns the only Tomb-Editor AvalonEdit workspace adapter.
- [x] JsonSchema is either an honestly named experimental vocabulary package or was moved specifically to TRX by
      the mutually exclusive fallback.
- [x] No package was published and no commit was created unless separately requested.

> **Phase 7 verification record (2026-09-01):**
> - Version cycle: shared `VersionSuffix` preview.29 -> preview.30 (LanguageServer `Directory.Build.props`); packed
>   the FULL 13-package family via `artifacts/phase7-pack.ps1`, staged 26 nupkg/snupkg pairs to `artifacts/packages`
>   (old preview.29 pairs removed first), cleared all `nickelony.*` NuGet cache dirs, and bumped all 11 Tomb-Editor
>   `Nickelony*Version` props to preview.30 together (NU1605 lesson: full family + all props in one cycle).
> - Packed base `Nickelony.IDE.AvalonEdit` `.nuspec` inspected: depends only on `Nickelony.IDE.Core` preview.30 +
>   `AvalonEdit` 6.3.1.120 - no direct or transitive Workspace dependency.
> - Tomb-Editor consumption: all 11 `Nickelony*Version` props bumped together; removed the unused
>   `Nickelony.IDE.Workspace` PackageReference from `Tests/TombLib.Scripting.Tests.csproj` (the project has no
>   source files and imported nothing from Workspace). Old-name sweep across both repos: zero stale source/csproj
>   matches; all remaining `TextEditorViewLease`/`JsonSchemaIndex*`/`ITextEditorWorkspaceProjectionHost`/
>   `AvalonEdit.Projections` matches are intentional historical `Extraction/*.md` documentation.
> - Focused validation: `Nickelony.IDE.Workspace.Tests` 60/60, `Nickelony.IDE.AvalonEdit.Tests` 140/140,
>   `Nickelony.IDE.JsonSchema.Tests` 20/20; `TombLib.Scripting.UI` builds 0 errors with ZERO Workspace in
>   `project.assets.json`; all four language projects build 0 errors; `TombIDE.ScriptingStudio` builds 0 errors;
>   focused TombEditor tests 41/41 (projections, leases, silent actions, edit applier) + focused TombLib tests
>   156/156 (zoom/disposal + TRX schema/completion/hover/highlighting surface).
> - Full validation: `Nickelony.LanguageServer.slnx` builds 0 errors (the Phase 6 guard passes on every project
>   build); full LS suite 1074 passed + 4 pre-existing skips + 0 failed (Core 350, Commands 19, IntelliSense 65,
>   Workspace 60, AvalonEdit 140, AvalonEdit.IntelliSense 35, Markdown 18, TextMate 6, JsonSchema 20, Tooling 14,
>   Lua 151 + 4 skip, Client 196). `Tomb Editor.sln` builds 0 errors (100 warnings), EXIT 0. `TombEditor.Tests`
>   344/344. `TombLib.Tests` 869/871 in the full suite - the 2 failures are the known collectible-editor GC tests
>   (`ExercisedEditor_IsCollectibleAfterHostAndProviderDisposal`,
>   `ExercisedEditor_IsCollectibleAfterHostAndDisposal`), rerun in isolation 2/2 passed (pre-existing flakes, not
>   new failures).
> - Hygiene: `git diff --check` clean in both repos (one pre-existing trailing blank line in
>   `Nickelony.IDE.JsonSchema/README.md` fixed; the same README also carried a TRX host reference missed by the
>   Phase 6 de-Tomb sweep and was reworded generically). Final `git status --short`: LanguageServer 403 entries,
>   Tomb-Editor 438 entries (dirty worktrees carry the Phases 0-19 + 0-7 changes; nothing new generated).
> - Exit criteria met: both solutions build with zero errors; all new/affected tests pass (only the 2 documented
>   GC flakes fail in full-suite runs and pass in isolation); base AvalonEdit has no Workspace in source, resolved
>   assets, or package metadata; `TombLib.Scripting.UI` has no Workspace; ScriptingStudio is the sole bridge owner;
>   JsonSchema is the honest experimental vocabulary package; nothing was published and no commit was created.

---

## 4. Final acceptance checklist

- [x] The extraction still has zero duplicate implementations across package and host repositories.
- [x] No generic editor kernel moved back into TombLib.
- [x] Base AvalonEdit consumers can use editing, bookmarks, diagnostics, navigation, and status without Workspace.
- [x] Workspace view lease semantics are WPF-free and live with workspace document identity.
- [x] The AvalonEdit workspace projection is internal ScriptingStudio host code, not a package; the base AvalonEdit
      package has no Workspace dependency.
- [x] TombLib.Scripting.UI remains usable without workspace integration.
- [x] ScriptingStudio retains all existing projection, backup, dirty-state, selection, and view-restoration behavior.
- [x] `TextEditorStatusCoordinator` has a safe and tested lifecycle.
- [x] JsonSchema API names and documentation match its global vocabulary semantics.
- [x] Markdown, TextMate, and other optional leaves remain isolated.
- [x] The package dependency topology is guarded by an executable build-time check.
- [x] Both repositories have complete validation records for the coordinated preview.

## 5. Deferred work and explicit non-goals

- A path-sensitive or document-position-aware JSON Schema completion engine.
- A generalized editor shell, tab manager, service locator, or document controller.
- Moving ScriptingStudio orchestration into package code.
- Replacing Markdig, TextMateSharp, AvalonEdit, or Newtonsoft.Json.Schema solely to reduce dependency count.
- Combining small but cohesive services merely to improve value-per-line metrics.
- Moving package code back to general TombLib without a Tomb Raider-specific domain dependency.
- Stabilizing every experimental package at `1.0.0` as part of this topology correction.

## 6. Source references

- `Extraction/TextEditor_Extraction_Review_2026-08-31.md`
- `Extraction/Unified_TextEditor_Extraction_Plan_2026-08-31.md`
- LanguageServer: `Nickelony.IDE.AvalonEdit/Projections/*`
- LanguageServer: `Nickelony.IDE.AvalonEdit/Editors/TextEditorStatusCoordinator.cs`
- LanguageServer: `Nickelony.IDE.JsonSchema/*`
- LanguageServer: `Nickelony.IDE.Workspace/*`
- Tomb-Editor: `TombLib/TombLib.Scripting.UI/Bases/TextEditorBase*.cs`
- Tomb-Editor: `TombIDE/TombIDE.ScriptingStudio/Controls/EditorDocumentController.Workspace.cs`
- Tomb-Editor: `TombIDE/TombIDE.ScriptingStudio/TextEditing/DocumentControllerTextEditorHost.cs`
- Tomb-Editor: `TombIDE/TombIDE.ScriptingStudio/TextEditing/StudioSilentActionService.cs`
- Tomb-Editor: `TombLib/TombLib.Scripting.TRX/Services/TRXGameFlowSchemaService.cs`
- Tomb-Editor: `Tests/TombEditor.Tests/ScriptingStudio/WorkspaceTextProjectionTests.cs`
- Tomb-Editor: `Tests/TombEditor.Tests/ScriptingStudio/EditorViewLeaseTests.cs`
