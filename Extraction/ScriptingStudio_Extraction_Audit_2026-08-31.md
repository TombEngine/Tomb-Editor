# TombIDE.ScriptingStudio Extraction Audit - 2026-08-31

Date: 2026-08-31
Scope: Exhaustive re-audit of `TombIDE/TombIDE.ScriptingStudio` for generic extraction candidates into
`Nickelony.TextEditor.*` packages, revisiting the two areas the prior review (`TextEditor_UI_Extraction_Candidates_Review_2026-08-31.md`,
Part C.6) explicitly deferred ("revisit later"): the lease/silent-save workflow and the full shortcut-override system.
Also sweeps the remaining ScriptingStudio surface for anything the review's Part C missed.
Method: direct source reads of every controlling type (no subagents). No source was modified.
Companion docs: `TextEditor_UI_Extraction_Candidates_Review_2026-08-31.md` (Part C = prior ScriptingStudio findings),
`ScriptingLibraries_Extraction_Audit_2026-08-31.md` (ClassicScript/GameFlow/Lua/TRX).

## Status summary (TL;DR)

- **Lease/silent-save workflow is PARTIALLY generic.** The view-lease primitive (`EditorViewLease`, `IEditorViewLease`,
  `EditorViewLeaseOptions`, `EditorOpenDisposition`, `EditorViewAttachResult`/`Status`) is a clean, generic RAII concept
  that should be extracted as a `TextEditorViewLease` once the editor seam (C.4) lands. `StudioSilentActionService` itself
  is thin host orchestration and should stay. The Workspace package's `OpenReservation`/`DestinationReservation`/
  `OperationRegistration` are store-internal coordination primitives, NOT view leases - they do not cover this.
- **The full shortcut-override system is nearly generic as-is.** `StudioCommandDescriptor`, `StudioCommandCatalog`,
  `ShortcutBindingService`, `ShortcutOverrideCollection`/`Entry`/`BindingSettings`, and `ShortcutValidationResult` are
  generic modulo two couplings: `UICommand` (TombIDE enum) as command identity, and `ShortcutKey`'s WPF
  `Key`/`ModifierKeys`. The persisted model is already host-neutral (string key name + int modifiers), and persistence is
  already injected (`Func<ShortcutOverrideCollection, bool> saveOverrides`). One NLog leak: `ShortcutBindingService`
  logs 5 warning-level validation issues. This upgrades C.5 from "MEDIUM (optional)" to a concrete, well-scoped extraction.
- **New candidates found in the sweep** (not in the prior review): a document-type registry
  (`EditorFactoryService` + `ScriptingDocumentRegistration`), a latest-wins async-refresh primitive
  (`ContentNodesRefreshCoordinator`), an editor-location create/apply helper (`EditorNavigationHelper`), the shortcut
  dispatch wiring (`StudioEditorLifecycleCoordinator`), and confirmation that `DocumentControllerTextEditorHost` is the
  concrete ScriptingStudio half of the C.4 editor seam.
- **The document controller itself (`EditorDocumentController`) is NOT extractable as a whole** - but every one of its
  meaningful sub-pieces is already a candidate (C.1 navigation history, C.2 reload coordinator, C.3 find/replace,
  C.4 projections, plus the new registry, lease, and refresh primitives below).

## Part 1 - Revisited deferred areas

### 1.1 Lease/silent-save workflow (`TextEditing/StudioSilentActionService.cs`, `TextEditing/EditorViewLease.cs`, `TextEditing/DocumentControllerTextEditorHost.cs`) - PARTIAL, extract the lease primitive

**Verified flow** (all three files read):
- `StudioSilentActionService` orchestrates an external action (e.g. TombIDE script generation) over open files:
  `CaptureFileState`/`CaptureSourceFileState` (snapshot dirty flag + acquire lease) -> external work happens ->
  `CreateCompletion` (resolve editor + decide whether to save) -> `Complete` (indicate external change, save affected
  editors, dispose leases, re-sync tabs).
- `EditorViewLease` is a RAII lease over a transient editor view: `Dispose()` closes the view if it was acquired for
  a transient disposition and restores the previously active editor.
- `DocumentControllerTextEditorHost` implements BOTH `ITextEditorHost` (the `.UI` seam) AND `IEditorViewHost`
  (the lease host: `Attach(WorkspaceDocumentSnapshot, EditorViewLeaseOptions) -> EditorViewAttachResult`).
- Hooks of the silent-action service: `IEditorDocumentController` (TombIDE), `IScriptingHostOperations` (TombIDE),
  `IEditorViewHost` (internal, generic shape), `IWorkspaceDocumentBridge` (Nickelony Workspace), `IEditorControl`/
  `EditorType` (TombLib.Scripting.UI).

**Why the lease is generic**: "attach a transient view to a workspace document snapshot, with lease-based cleanup that
restores the previous view" is a standard IDE behavior (temporary peek editors, quick-fix previews, transient
diagnostics editors). The data shape (`EditorOpenDisposition.Persistent/Transient`, attach status
`Attached/AlreadyAttached/Unavailable`) is host-neutral.

**Why the service stays**: `Complete` calls `SaveFile`, `IndicateExternalChange`, `EnsureTabFileSynchronization`,
`ContainsEditor`, `FindSourceEditor` - all host operations. The orchestration is ~60 lines of glue; extracting it
would only create a leaky abstraction over a host that still must be `IEditorDocumentController`.

**Relationship to Workspace reservations**: `Nickelony.TextEditor.Workspace.Documents.OpenReservation`,
`DestinationReservation`, `OperationRegistration` are `internal` store-internal coordination (waiting on in-progress
open/rename/save-as, holding disk-operation gates). They coordinate the *document store*, not editor *views*. The view
lease is a distinct concept and does not exist in the packages today.

**Recommendation**:
- After the editor seam (C.4) lands, extract `TextEditorViewLease` + `IEditorViewLease` + `EditorViewLeaseOptions` +
  `EditorOpenDisposition` + `EditorViewAttachResult`/`EditorViewAttachStatus` + `IEditorViewHost` into the AvalonEdit
  layer (next to the projection adapter). Consumes `IWorkspaceDocumentBridge` + a host abstraction; the
  close-transient-view/restore-previous logic becomes host callbacks (`Func<bool> closeView`,
  `Action activateEditor`).
- Keep `StudioSilentActionService` host-side.
- Effort/risk: low-medium, but gated on C.4. This is the last piece of the "workspace authority" story.

### 1.2 Full shortcut-override system (`Shortcuts/*`, 7 files + `IShortcutBindingService`) - STRONG, upgrade C.5 to a real extraction

All files read. Breakdown:

| Type | Genericity | Couplings |
|---|---|---|
| `StudioCommandDescriptor` | immutable catalog entry: serialized id, default bindings, remappable, host-reserved | `UICommand` as command identity |
| `StudioCommandCatalog` | dedup (by command + by serialized id), lookup, `ValidateNoDuplicateDefaults` | `UICommand` |
| `ShortcutKey` | value equality + display text + `FromKeyEventArgs` factory | WPF `Key`/`ModifierKeys` |
| `ShortcutBindingService` | merge catalog+overrides, `Validate`/`Apply`/`Clear`/`Reset`/`ResetAll`, conflict handling, `BindingsChanged` event | `UICommand`; **NLog (5 `Logger.Warn` calls)**; persistence already injected via `Func<ShortcutOverrideCollection, bool> saveOverrides` |
| `ShortcutOverrideCollection`/`Entry`/`BindingSettings` | XML-serializable, versioned, host-neutral (string key name + int modifiers; no display text persisted) | none (already generic) |
| `ShortcutValidationResult` | pure enum | none |
| `IShortcutBindingService` | interface | `UICommand` |

**Key findings**:
- The serialized command identity already exists as a string (`StudioCommandDescriptor.SerializedId`, e.g. "Save").
  The only real seam is replacing `UICommand` with that string (or a `TCommandId`) across descriptor/catalog/service.
- `ShortcutKey` is WPF-bound. The packages have a WPF layer already (`AvalonEdit`), so a WPF-capable
  `Nickelony.TextEditor.Commands` package is the natural home - do not force a neutral key model.
- NLog: same policy as the controllers (B.1) - the 5 validation warnings need a `Action<string>? warn` hook or a
  return of validation messages instead of logging.
- Tests exist: `Tests/TombEditor.Tests/ScriptingStudio/ShortcutBindingServiceTests.cs` (36+ usages across
  `ChromeServiceTests`, `WorkbenchServiceTests`, `WorkbenchCompositionTests`, etc.) - port as the conformance suite.
- `ShortcutBindingService` is also exercised by `MenuService`/`ToolBarService` (chrome) which will stay host-side;
  the package only needs the catalog + binding service + validation + persistence models.

**Recommendation**: extract as `Nickelony.TextEditor.Commands` (WPF):
- `CommandDescriptor<TCommandId>` (or string), `CommandCatalog<TCommandId>`, `KeyBinding` (renamed `ShortcutKey`),
  `ShortcutBindingService<TCommandId>`, `ShortcutValidationResult`, and the serializable override model.
- `ShortcutKey.FromKeyEventArgs` + display text stay (WPF).
- Add `Action<string>? warn` seam, drop NLog.
- Effort/risk: medium; well-tested already. Higher value than the review's "optional" label because it is ~95% done.

## Part 2 - New candidates from the full sweep (beyond the prior review's Part C)

### 2.1 Document-type registry (`Editors/EditorFactoryService.cs` + `Editors/ScriptingDocumentRegistration.cs`) - MEDIUM-STRONG

- `ScriptingDocumentRegistration` is a registration model: `EditorType`, `DocumentMode`, `SupportsFile`,
  `IsDefaultForFile`, `Factory`, `Contributions`, `IsFallback`, `SupportedDocumentModes`.
- `EditorFactoryService` is a registry: insertion-order priority, default-registration-first resolution,
  source-view-type resolution, plain-text fallback, and a `ConditionalWeakTable<IEditorControl, Registration>` for
  reverse lookup.
- **Why generic**: "resolve which registered document factory handles a file path, with a priority policy and a
  fallback" is the classic file-type/document-selector registry (VS Code document selectors, JetBrains file types).
  The resolution logic (`ResolveDefaultRegistration`, `ResolveRegistration`, `GetSourceViewEditorType`) is pure.
- **Seam**: `ScriptingDocumentContributions` is TombIDE (command-surface/outline/status-strip providers). The generic
  form is `DocumentTypeRegistry<TFactory>` where `TFactory` is the editor factory delegate and contributions become
  `TContribution?`; the editor type/mode enums become a string `EditorKind` or stay as a host-supplied enum via a
  generic parameter.
- **Destination**: Core (WPF-free). Effort: low-medium. Port priority-resolution + dedup logic with the registration
  model; keep `EditorFactoryService` as a thin host subclass.

### 2.2 `EditorDocumentController` (whole, `Controls/EditorDocumentController*.cs` + `EditorDocumentControllerCore.cs`) - REJECT as a whole, but it is the "concrete IDE core"

- Verified: multi-view open/save/close/navigate, workspace projection attach/sync, session restore, reload queue,
  dirty tracking. The controller is the composition of nearly every other candidate (C.1-C.4, 1.1, 2.1) against
  `IEditorControl`/`EditorType`/`FileSavingResult`/`ScriptingDocumentContext`/`IMessageService`/`FileCreationView`/
  `SharedMethods`/`Strings`/`IWorkspaceDocumentBridge`/`IWorkspaceFileSystem`.
- **Verdict**: do not attempt a generic `IDocumentController<TEditor>`. Every valuable primitive beneath it already has
  a destination (see the consolidated map). The controller is the reference implementation that proves the primitives
  compose - preserve it as the host-side archetype. Revisit only if the primitives (C.4, 1.1) prove insufficient.

### 2.3 Shortcut dispatch wiring (`Shell/StudioEditorLifecycleCoordinator.cs`) - PARTIAL, the consumer of 1.2

- Verified: attaches editor events (keydown, text changed, content-change-worker completed) and routes keydown through
  `ShortcutKey.FromKeyEventArgs -> _shortcutBindings.TryGetCommand -> _canExecuteCommand -> _executeCommand`.
- **Why generic**: "editor keydown -> binding lookup -> canExecute -> execute" is the standard IDE command dispatch
  loop. Once 1.2 lands, the loop is `EditorShortcutDispatcher` in the same `Commands` package.
- **Seam**: needs a neutral `IEditorControl`-ish abstraction (`IKeyInputSource` with `KeyDown` event) or stays
  host-side. The `IMessenger` command-state refresh is host. Recommend extracting only the dispatch loop as a small
  helper; keep the coordinator.
- Effort: low, gated on 1.2.

### 2.4 Latest-wins async refresh (`DocumentOutline/ContentNodesRefreshCoordinator.cs`) - STRONG, cheap primitive

- Verified: `Interlocked.Increment(requestId)` -> background compute -> apply only if `requestId == Volatile.Read(...)`
  and `canApplyRefresh(...)`; `InvalidatePendingRequests` bumps the id to cancel stale work.
- **Why generic**: latest-wins async refresh with a staleness guard is the exact pattern the Scripting audit found in
  `SupersedingRequestSource` (Lua) and `Scripting_DocumentOutline_AsyncRefresh` (memory). This is a third duplicate.
- **Recommendation**: add ONE generic primitive to `Core.Infrastructure` (e.g. `LatestRequestCoordinator` /
  `AsyncRequestGuard`) and unify all three duplicates on it.
- **Seam**: `ContentNodesProviderBase` + `DarkTreeNode` are host types, but the coordinator itself already takes them
  via `Func`/`Action` callbacks - the generic form is `RequestRefresh<TState, TResult>(Func<TState, TResult> compute,
  Func<TState, bool> canApply, Action<TResult> apply)`.
- Effort: low; unblocks C.1-style dedup of 3 implementations.

### 2.5 `DocumentControllerTextEditorHost` (`TextEditing/DocumentControllerTextEditorHost.cs`) - CONFIRMS the C.4 editor seam (structural)

- Verified: implements `ITextEditorHost` (`.UI`) AND `IEditorViewHost` (lease host) over `IEditorDocumentController`,
  bridging `OpenEditor`/`OpenTextEditor`/`TryGetTextSnapshot`/`Attach`/`ExecutePreservingSelection` to the controller,
  and falling back to `IWorkspaceDocumentBridge` for canonical snapshots when no editor is open.
- This is the concrete ScriptingStudio-side half of C.4's "retarget `TextEditorBase` -> `ICSharpCode.AvalonEdit.TextEditor`"
  seam. It proves the adapter shape (open-or-load -> projection attach -> selection preservation) works end to end.
- **Recommendation**: when C.4 lands, this file is the template for the package-owned `AvalonEditWorkspaceHost`
  adapter; the ScriptingStudio version then becomes a thin subclass wiring the TombIDE controller. Do not extract now.

### 2.6 Editor location create/apply (`Navigation/EditorNavigationHelper.cs`) - MEDIUM, fold into C.1

- Verified: `CreateLocation`/`CreateDefinitionLocation`/`CreateRangeLocation`/`ApplyLocation`/`TryCreateSearchResultLocation`
  over `TextEditorBase` with clamping (`Math.Min/Max` on document length), preferred-line scroll, and regex-based search-result
  re-selection. `EditorNavigationLocation` (record: FilePath, CaretOffset, SelectionStart, SelectionLength, PreferredLine) is
  pure data with `IsEquivalentTo` (used by C.1's dedup).
- **Why generic**: applying a clamped caret/selection/scroll location is AvalonEdit-generic behavior; the location record is
  already package-ready.
- **Destination**: `AvalonEdit.Navigation` extensions (same destination as C.1 + 1.5 `TextDefinitionTriggerController`).
  Keep the regex search-result bit with C.3's regex core or as an AvalonEdit extension using `TextDocumentExtensions`.
- Effort: low; it makes C.1's `NavigationHistory<TLocation>` immediately usable by any AvalonEdit host.

### 2.7 `LuaTrackedDocumentStateService` (`Lua/LuaTrackedDocumentStateService.cs`) - COVERED, no new extraction

- Verified: open/update/rename -> `ILuaIntelliSenseProvider`, then distribute diagnostics + semantic tokens to all open
  editors of a file (`_textEditorHost.GetOpenEditors(filePath).OfType<LuaEditor>()`).
- The distribution loop is the generic "apply provider state to open editors" helper, but the contracts it moves
  (diagnostics + semantic tokens) are exactly the IntelliSense candidates from the companion Scripting audit
  (Part D items 1, 4). No separate extraction; fold the `Apply*ToEditors` loops into the semantic-token/diagnostics slice.

### 2.8 `TextWorkspaceCommandService` (`TextEditing/TextWorkspaceCommandService.cs`) - COVERED (workspace-edit slice)

- Verified: `FormatDocumentAsync`/`RenameSymbolAsync` over `TextWorkspaceEditApplier` + `ITextEditProvider`/
  `ITextFormattingProvider` (LanguageServer.Abstractions), mapping results to `TextWorkspaceCommandResult`. Thin
  orchestration on the A.1.7/2.4/2.8 workspace-edit slice. It belongs with that slice's package-owned equivalent once
  `TextWorkspaceEditApplier` is retargeted; no separate candidate.

## Part 3 - Verified rejections (expanded from the prior review's C.6)

- `StudioSilentActionService` orchestration itself (lease primitive extracted, service stays - see 1.1).
- `EditorDocumentController` as a whole (see 2.2).
- `StudioFileExplorerDocumentSyncService` - maps `FileSystemEventArgs` to controller queue/opened calls; chrome over
  C.2's reload core.
- `Workbench/TextEditorDiagnosticsCoordinator` - wires `DiagnosticsChanged` -> diagnostics pane; chrome (distinct from
  `.UI`'s `TextDiagnosticsCoordinator` which was already rejected in A.2.6).
- `Workbench/WorkbenchCodeNavigationCoordinator` - go-to-definition/find-references/rename orchestration over pane +
  dialog coordinators; its `IsCurrentReferenceRequest` generation/version staleness guard is already covered by the
  `SupersedingRequestSource` primitive (see 2.4).
- `Shell/StudioWindowFocusService` - trivial bool holder; chrome.
- `Helpers/FileHelper.cs` - extension checks + ClassicScript classification forwarding; domain helper.
- `Controls/ScriptingDocumentContext` - generation-based context record tied to `IEditorControl`/`ScriptingDocumentRegistration`; host.
- `ConfigurationCollection.cs`, `EventDelegates.cs`, `SupportedFormats.cs`, `NativeMethods.cs` - host utilities.
- Re-confirmed chrome (already rejected in C.6): `Shell/*` (PaneCatalog, PaneVisibilityStateService,
  StudioDockLayoutPersistenceService, StudioDockPane, StudioPaneContribution, MenuService, ToolBarService, StatusBarService,
  RootShell*, AvalonDockHostAdapter, Win32DialogOwnerProvider, DefaultScriptingHostOperations, StudioStatusStrip*),
  `Workbench/*` pane providers + coordinators, `ToolStrips/*`, `FileExplorer/*`, `DocumentOutline/*` views/viewmodels
  (refresh coordinator is the generic bit, 2.4), `Build/*`, `Diagnostics/*` tool windows, `CommandSurface/*`,
  `Composition/*`, `Host/*`, `Messaging/*`, `Settings/*`.
- Domain/language-specific (seams covered elsewhere): `Editors/ClassicScript/StringEditor/*`, `ClassicScript/*`,
  `Lua/*` (bridge/lifecycle/reference-search/locator/host/automation), `GameFlowScript/*`, `TRX/*`, `WorkspaceProfile/*`,
  `UI/*` (`UICommand` must become a string id for 1.2), `Workspace/StringEditorWorkspaceProjection` (string-grid
  projection; part of the C.4 family but domain-specific).

## Part 4 - Consolidated destination map and execution-order update

### Additions to the review's Part E map

| Candidate | Destination | Gating |
|---|---|---|
| View-lease primitive (1.1) | AvalonEdit (next to C.4 adapter) as `TextEditorViewLease` | after C.4 editor seam |
| Shortcut system (1.2) | NEW `Nickelony.TextEditor.Commands` (WPF) | none (self-contained) |
| Editor shortcut dispatch loop (2.3) | `Commands` package | with 1.2 |
| Document-type registry (2.1) | Core | none |
| Latest-wins refresh primitive (2.4) | `Core.Infrastructure` (unify with `SupersedingRequestSource`) | none |
| Editor location helper (2.6) | `AvalonEdit.Navigation` (fold into C.1) | none |
| `DocumentControllerTextEditorHost` (2.5) | template for the C.4 `AvalonEditWorkspaceHost` | with C.4 |

### Execution-order update (appended to the review's Part E)

8. **Latest-wins refresh + registry (new step 2.5)**: add `LatestRequestCoordinator` to `Core.Infrastructure` (unify
   `ContentNodesRefreshCoordinator` + `SupersedingRequestSource` + outline refresh) and `DocumentTypeRegistry<TFactory>`
   to Core. Both are dependency-free and land with the low-risk plumbing.
9. **Commands package (new step 7)**: `Nickelony.TextEditor.Commands` with the shortcut system (catalog, binding
   service, validation, persistence model, key binding) + the editor shortcut-dispatch loop. Port
   `ShortcutBindingServiceTests`. This can run in parallel with the IntelliSense leaf work.
10. **View lease**: after C.4 lands (step 5), extract `TextEditorViewLease` and rewrite `StudioSilentActionService`
    on top of it; keep the service host-side.

## Open decisions (new, appended to the review's Part E)

- [x] Shortcut identity: confirm `string` command id (the `SerializedId` already exists) vs a `TCommandId` generic.
  DECIDED 2026-08-31 (Gate 9-A): `TCommandId` generic; host uses `UICommand`, `string` persistence via `SerializedId`.
- [x] Shortcut key model: WPF `Key`/`ModifierKeys` in a WPF `Commands` package (recommended) vs a neutral key model +
  WPF adapter (keeps `Commands` WPF-free but adds a mapping layer). DECIDED 2026-08-31 (Gate 9-B): WPF
  `Key`/`ModifierKeys` inside `Nickelony.TextEditor.Commands`; name kept as `ShortcutKey` (renaming to `KeyBinding`
  would collide with `System.Windows.Input.KeyBinding`).
- [x] Unify `LatestRequestCoordinator` with the Scripting audit's `SupersedingRequestSource` in ONE Core primitive
  (recommended) vs keeping the two patterns separate. DECIDED 2026-08-31 (Gate 3-A): unified into one Core
  `LatestRequestCoordinator`.
- [x] NLog policy for `ShortcutBindingService`: `Action<string>? warn` hook vs returning validation messages (the
  caller already surfaces some warnings; prefer the hook for parity with B.1). DECIDED 2026-08-31 (Gate 0-C):
  injected `ILogger?` (MEL.Abstractions) with `NullLogger` default; 5 `Logger.Warn` calls -> structured
  `_logger.LogWarning`.

## Verification notes

- All claims above were verified against current source (2026-08-31). No source was modified.
- Tests to port: `ShortcutBindingServiceTests.cs` (shortcuts); `WorkspaceTextProjectionTests.cs` (C.4 projection
  behavior, referenced by the workspace slice); `ScriptingStudioArchitectureTests.cs` / `ChromeServiceTests.cs` are
  host-side and stay.
- Recurring package conventions apply (XML docs on public API - `WarningsAsErrors CS1591;RS0016;RS0017`; CRLF; tabs in
  `TombIDE*`; build -> test -> pack -> clear nuget cache -> rebuild consumers; repack the whole family together).

## Phase 16 shipment record (appended 2026-08-31)

What shipped (see `Unified_TextEditor_Extraction_Plan_2026-08-31.md` for per-phase details):

- **1.1 View lease** (Phase 14): `TextEditorViewLease` + `IEditorViewLease` + `EditorViewLeaseOptions` +
  `EditorOpenDisposition` + `EditorViewAttachResult`/`EditorViewAttachStatus` + `IEditorViewHost` in
  `Nickelony.TextEditor.AvalonEdit.Projections`. `StudioSilentActionService` stays host-side (as recommended) and now
  types against the package lease via `DocumentControllerTextEditorHost : IEditorViewHost`.
- **1.2 Shortcut-override system** (Phase 9): `Nickelony.TextEditor.Commands` - `ShortcutKey`,
  `StudioCommandDescriptor<TCommandId>`/`StudioCommandCatalog<TCommandId>` (host uses `UICommand`),
  `ShortcutOverrideCollection`/`Entry`/`BindingSettings`, `ShortcutValidationResult`,
  `IShortcutBindingService<TCommandId>`/`ShortcutBindingService<TCommandId>` (NLog removed, injected
  `ILogger?`), plus new `EditorShortcutDispatcher<TCommandId>`. The 7 `Shortcuts/*` host files and the host
  `ShortcutBindingServiceTests.cs` were deleted.
- **C.1 Navigation history** (Phase 1): Core `NavigationHistory<TLocation>`; the find/replace primitives (Phase 1)
  moved to Core `FindReplaceText`.
- **C.2 Reload coordinator** (Phase 8): Workspace `FileReloadCoordinator<TPromptResult>`; host maps `DialogResult`.
- **C.4 Editor seam + projections** (Phase 8): AvalonEdit `TextEditorWorkspaceProjection` +
  `TextWorkspaceEditSelectionState` + `ITextEditorWorkspaceProjectionHost`; Workspace `WorkspaceEditApplierCore`.
  `TextEditorBase` implements the host seam; `StringEditorWorkspaceProjection` stays host-side.
- **Navigation helper** (Phase 6): AvalonEdit `Navigation.EditorNavigationHelper`.

> **STATUS (2026-09-01): SUPERSEDED by the follow-up execution plan** -
> `TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md` (Phases 1-2).
> The view-lease contracts above moved from base AvalonEdit to
> `Nickelony.IDE.Workspace.Views` (WPF-free, keyed on workspace document
> identity; the concrete type is `EditorViewLease`). `TextEditorWorkspaceProjection`
> and the host contract moved out of the package family into
> `TombIDE.ScriptingStudio` as internal host adapter code
> (`TextEditorWorkspaceProjection`, internal `IAvalonEditWorkspaceProjectionHost`),
> so base `Nickelony.IDE.AvalonEdit` has no Workspace dependency.
> `TextWorkspaceEditSelectionState` stayed in base AvalonEdit (namespace
> `Editing`). The shipment record above reflects the state at Phase 14/16, not
> the final topology.

Intentionally left host-side: `StudioSilentActionService`, `EditorFactoryService`/`ScriptingDocumentRegistration`
(registry candidate 2.1 deliberately not extracted), `ContentNodesRefreshCoordinator` (now symbol-driven),
`StudioEditorLifecycleCoordinator` (uses the package dispatcher), `DocumentControllerTextEditorHost`, all pane
providers, and the shell/workspace host. Version at consolidation: preview.23.
