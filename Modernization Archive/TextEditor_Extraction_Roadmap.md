# Text Editor Extraction Roadmap

Date: 2026-08-29

Status: Complete through Phase 6 (Phase 6 mixed-project retirement completed
in consolidation interlude A5, 2026-08-30); Phase 5 (AvalonEdit adapter)
remains optional and deferred; later UI extractions remain proof-gated

Authority: [TextEditorBase Architecture Modernization Plan](TextEditorBase_Architecture_Modernization_Plan.md) and [Text Editor Utilities Architecture Decision](TextEditorUtilities_Architecture_Decision.md)

This document turns the extraction recommendation into a trackable sequence.
It is a companion to the modernization plan, not a replacement for it. The
modernization plan remains authoritative for document authority, lifecycle
contracts, gate decisions, and phase dependencies.

The goal is to reduce the size and coupling of the mixed scripting projects
without creating a collection of tiny assemblies. Every extraction must have a
real consumer, a focused test, a removed dependency or duplicate authority,
and a measured compatibility plan.

## Current Position

- [x] The WPF-free document-authority migration through `1H2` is recorded as
  complete in the modernization plan.
- [x] Architecture Gate A has a human-approved qualified `Continue` decision
  for modernization Phase 2B. Later modernization and extraction slices still
  require their own evidence and review gates.
- [x] `Nickelony.TextEditor.Core` exists in the sibling LanguageServer
  repository.
- [x] Core characterization tests exist and pass.
- [x] Core production and test projects are registered in the LanguageServer
  solution.
- [x] The current Tomb-Editor solution contains Core project entries for
  cross-repository validation.
- [x] The TRX scripting slice consumes Core snapshots and line contracts in
  production and focused tests.
- [x] The TRX slice has passed 126 focused tests and the TRX/TombIDE builds.
- [x] Tomb-Editor production and test consumers use the versioned external
  Core package instead of the duplicate types under `TombLib.Scripting.Text`.
- [x] `Nickelony.TextEditor.Core` contains the former Utilities algorithms and
  retains the `Nickelony.TextEditor.Utilities` namespace for source
  compatibility.
- [x] The logical workspace authority has been extracted from Tomb-Editor into
  the `Nickelony.TextEditor.Workspace` package under the
  `Nickelony.TextEditor.Documents` namespace.
- [x] Projection coordination has been extracted from TombIDE into
  the `Nickelony.TextEditor.Workspace` package under the
  `Nickelony.TextEditor.Projections` namespace.
- [x] The neutral package family is consolidated to Core and Workspace, with
  matching `1.0.0-preview.2` packages generated in the sibling local feed.
- [ ] An AvalonEdit adapter package has been justified by a concrete consumer
  (deferred; no second consumer - interlude A6).
- [x] The mixed `TombLib.Scripting` project has been retired or reduced to a
  coherent remaining responsibility (retired in consolidation interlude A5,
  2026-08-30; its residue moved to `TombLib.Scripting.ClassicScript` and
  `TombLib.Scripting.UI`).
- [x] Obsolete forwarding facades were removed from the LanguageServer client,
  and the `WorkspaceFileSystem` forwarding shell was flattened into
  `WorkspaceFileCodec`.

The current verified test baseline for the recent extraction work is:

- LanguageServer solution: 366 passed, 4 skipped, including the consolidated
  Core and Workspace test projects.
- TombLib scripting workspace tests: 62 passed.
- Neutral workspace bridge test: 1 passed; TombEditor bridge integration:
  15 passed.
- TombEditor test project baseline: 355 passed, 1 failed. The failure is the
  pre-existing synchronous disposal of the async-disposable
  `WorkspaceDocumentStore` in `ScriptingPhase0CompositionTests`; it is not
  caused by the extraction.

## Target Shape

The preferred package family is:

```mermaid
flowchart TD
  Core[Nickelony.TextEditor.Core<br/>primitives + utilities]
  Workspace[Nickelony.TextEditor.Workspace<br/>documents + projections]
    Avalon[Nickelony.TextEditor.AvalonEdit]
    Lsp[LanguageServer packages]
    Tomb[Tomb-Editor consumers]

  Workspace --> Core
    Avalon --> Core
  Avalon --> Workspace
    Lsp --> Core
    Tomb --> Core
  Tomb --> Workspace
    Tomb --> Avalon
```

`Documents` and `Projections` remain separate namespaces because logical
document authority and projection coordination have different responsibilities.
They are intentionally shipped together in `Nickelony.TextEditor.Workspace`:
the package boundary is smaller and more honest for the current consumer and
release graph, while the source-level responsibilities remain explicit.

The neutral package family must remain free of:

- WPF and Windows Forms;
- AvalonEdit, unless the package is explicitly the AvalonEdit adapter;
- TombLib and TombIDE;
- LanguageServer protocol or transport types;
- language-specific parsing and serialization policy.

## Ownership Rules

| Area | Destination | Keep out of the extraction |
| --- | --- | --- |
| Snapshots, lines, ranges, neutral edits, edit-target contracts | `Nickelony.TextEditor.Core` | Document ownership, UI, protocol lifecycle |
| Line maps, coordinate conversion, edit preparation, diff calculation | `Nickelony.TextEditor.Core` (`Nickelony.TextEditor.Utilities` namespace) | WPF, provider policy, document stores |
| Logical content, versions, dirty baseline, file metadata, filesystem mechanics | `Nickelony.TextEditor.Workspace` (`Nickelony.TextEditor.Documents` namespace) | Projection callbacks, editor controls, LSP mirrors |
| Attach, refresh, publish, acknowledgement, conflict, and projection contracts | `Nickelony.TextEditor.Workspace` (`Nickelony.TextEditor.Projections` namespace) | WPF dispatcher implementation, language grammar |
| AvalonEdit target and snapshot adapters | `Nickelony.TextEditor.AvalonEdit` | `TextEditorBase` policy, TombIDE controller behavior |
| WPF editor control, popups, rendering, TextMate, dispatcher code | Tomb-Editor UI projects | Do not create a generic UI package prematurely |
| ClassicScript, GameFlowScript, TRX, and Lua rules | Existing language projects or LanguageServer.Lua where appropriate | Do not move domain policy into Utilities |
| LanguageServer tracked documents, restart, transport, and protocol lifecycle | LanguageServer packages | Do not alias them to workspace documents |
| Tomb-local IntelliSense contracts and session policy | Tomb-Editor until a separate decision | Do not create a catch-all IntelliSense package |

## Non-Negotiable Principles

- [ ] Share semantics, not names. Similar `DocumentSnapshot` or `Store` types
  remain separate when they represent different authorities.
- [ ] Keep one canonical workspace document authority. A projection, view,
  controller, or language-server mirror must not become a second authority.
- [ ] Keep package dependencies directed toward smaller, more neutral layers.
- [ ] Keep compatibility shims temporary, named, and covered by a removal
  condition.
- [ ] Do not extract a type only because its name contains `Text`, `Document`,
  `Workspace`, or `IntelliSense`.
- [ ] Do not add an interface or package whose only evidence is a test fake.
- [ ] Do not combine behavior-changing lifecycle work with a package move
  unless the package boundary cannot be validated otherwise.
- [ ] Do not use a full solution build as the only phase exit criterion.
- [ ] Preserve unrelated user changes in both repositories and do not rewrite
  the current solution files as part of an extraction unless required.

## Phase 0 - Reconcile And Decide Gate A

**Status:** Complete: qualified `Continue` for modernization Phase 2B
**Dependency:** Completed `1H1` and `1H2` evidence in the modernization plan
**Purpose:** Decide whether continued layering has a measured net benefit.

This phase is a review checkpoint, not a production extraction. The existing
modernization plan already contains the evidence record and the required
measurements.

### Checklist

- [x] Reconcile the visible task list with the modernization plan, which
  records `1H1` and `1H2` as complete.
- [x] Confirm the current ownership matrix: store owns logical content and
  persistence, projections own parsed state, views own WPF state, and
  controllers own tabs and prompts.
- [x] Confirm duplicate active content/version authorities are absent.
- [x] Confirm the ad-hoc headless `TextDocument` path is absent.
- [x] Review the remaining compatibility baselines and direct I/O paths as
  explicit residuals rather than treating them as hidden successes.
- [x] Review the number of new interfaces, result records, statuses, adapters,
  and composition registrations introduced by the authority migration.
- [x] Record the human decision in the modernization plan:
  `Continue`, `Repair`, or `Stop and defer`.
- [ ] If the decision is `Repair`, create a narrowly scoped repair phase with
  its own test before starting Phase 1.
- [ ] If the decision is `Stop and defer`, retain the smallest useful current
  architecture and do not add the later packages merely for symmetry.

### Exit Criteria

- [x] A human decision is recorded in the modernization plan.
- [x] The next permitted modernization phase is unambiguous: Phase 2B.
- [x] The decision names the concrete cross-project processing-scope defect
  that justifies the next modernization slice.

### Validation

```powershell
dotnet test Tests/TombLib.Scripting.Tests/TombLib.Scripting.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
```

## Phase 1 - Integrate Core

**Status:** Complete: all active consumers migrated and package consumption verified
**Dependency:** Phase 0 `Continue`, or the documented narrow exception for a
specific neutral type
**Target:** `Nickelony.TextEditor.Core`
**Purpose:** Remove duplicate neutral text types before extracting algorithms.

Core is already created and tested in the LanguageServer repository. This phase
is already executing: the TRX migration was its first completed production/test
vertical slice. The remaining language, UI, workspace, Studio, and test
consumers now use the same versioned package.

### Scope

Move or consume the following through the stabilized Core API:

- `ITextSnapshot`;
- `ITextLine`;
- `StringTextSnapshot`;
- `TextRange`;
- `ITextEditTarget`;
- `ITextEditTargetVersion`;
- neutral `TextEditOperation` and related values where semantics match.

The repository consumes Core as `Nickelony.TextEditor.Core` version
`1.0.0-preview.2`. The checked-in `NuGet.config` adds the sibling
LanguageServer local feed at `../LanguageServer/artifacts/packages`; generate
the package there with `dotnet pack` before restore when the feed is empty.
This keeps the cross-repository dependency explicit and versioned without
coupling Tomb-Editor projects to sibling source paths.

### Checklist

- [x] Core has explicit UTF-16 offset and line-indexing semantics.
- [x] Core supports LF, CRLF, and CR line endings.
- [x] Core tests cover line boundaries, offsets, ranges, and neutral edits.
- [x] Core remains dependency-free.
- [x] Use the sibling source-project reference only during initial migration,
  then replace it with the pinned `1.0.0-preview.2` local-feed package.
- [x] Add the Core dependency to the first Tomb-Editor production consumer:
  the TRX scripting project and its focused test project.
- [x] Migrate one narrow consumer at a time from the old text types: TRX
  document services, completion, diagnostics, content nodes, definition
  provider, and the TRX-focused document tests.
- [x] Evaluate a compatibility alias at the old namespace. No alias was added;
  the shared `DocumentControllerTextEditorHost` remains unchanged and the
  TRX automation callback performs one explicit immutable conversion at the
  boundary.
- [x] Add an explicit compatibility removal condition and owner: replace the
  sibling project reference with a versioned Core artifact before the full
  Tomb-Editor Core migration is declared complete; remaining old contracts
  are removed only after their final consumers migrate.
- [x] Migrate the focused TRX tests to the shared Core types.
- [x] Search for remaining production definitions and references to the moved
  neutral types in the migrated TRX slice; the remaining old namespace imports
  are only `LineCommentHelper` consumers in `TRXLineService` and
  `ScriptReplacer`.
- [x] Migrate the GameFlowScript, Lua, ClassicScript, shared UI, workspace,
  TombIDE, and test consumers to Core.
- [x] Update `TextEditKernel` to consume Core edit operations while retaining
  protocol preparation and diagnostics locally for Phase 2A.
- [x] Remove the duplicate neutral definitions after the final consumer audit.
- [x] Replace every sibling Core project reference with the pinned package and
  verify restore from the checked-in local-feed configuration.
- [x] Confirm remaining `TombLib.Scripting.Text` imports are limited to
  Tomb-specific helpers, the local edit kernel, and local preparation results.

### Exit Criteria

- [x] The repository has one production definition for each migrated neutral
  type, owned by `Nickelony.TextEditor.Core`.
- [x] All active production and test consumers compile against the same
  versioned Core API.
- [x] Core has no dependency on Tomb-Editor, TombLib, WPF, AvalonEdit, or
  LanguageServer.
- [x] The temporary sibling-project compatibility path has been removed; the
  checked-in local package feed and pinned package version are the consumption
  mechanism.
- [x] No behavior-changing document-authority work is mixed into this slice.
- [x] Focused provider, workspace, and Studio tests pass except for the named
  pre-existing async-disposal failure; package-based builds and the full Tomb
  Editor solution build pass.

### Focused Validation

```powershell
# From LanguageServer
dotnet test .\Tests\Nickelony.TextEditor.Core.Tests\Nickelony.TextEditor.Core.Tests.csproj
dotnet test .\Nickelony.LanguageServer.slnx --no-restore

# From Tomb-Editor
dotnet pack ..\LanguageServer\Nickelony.TextEditor.Core\Nickelony.TextEditor.Core.csproj --configuration Release --output ..\LanguageServer\artifacts\packages
dotnet restore "Tomb Editor.sln"
dotnet test Tests/TombLib.Scripting.Tests/TombLib.Scripting.Tests.csproj --no-restore --nologo
dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --no-restore --nologo
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --no-restore --nologo
dotnet build "Tomb Editor.sln" --no-restore --nologo
git diff --check
```

The TombEditor test project currently reports 355 passed and one pre-existing
failure in `ScriptingPhase0CompositionTests`: its service provider is disposed
synchronously even though `WorkspaceDocumentStore` only implements
`IAsyncDisposable`. The package migration does not change that test or
failure.

### Stop Conditions

- [ ] Stop if the package artifact cannot be consumed without making
  Tomb-Editor depend on unstable sibling source output.
- [ ] Stop if Core requires a Tomb-specific field or lifecycle callback. Add a
  separate adapter instead.
- [ ] Stop if the migration creates two live versions of the same neutral type
  with no short-lived compatibility plan.

## Phase 2 - Extract Pure Utilities

**Status:** Complete: edit kernel, line map, coordinate fallback, and diff
algorithms extracted and validated
**Dependency:** Phase 1 and stable Core edit/range semantics
**Target:** `Nickelony.TextEditor.Core` utility surface
**Purpose:** Share deterministic algorithms between Tomb-Editor and
LanguageServer without sharing either repository's document lifecycle.

This phase is intentionally split into small vertical slices. The edit kernel
and line/diff algorithms should not be moved as one large rewrite.

### Phase 2A - Neutralize And Extract The Edit Kernel

**Status:** Complete

The current `TextEditKernel` depends on the LanguageServer `TextEdit` model.
The kernel must accept a neutral edit representation before it moves.

- [x] Define the canonical neutral edit input in Core's utility namespace as
  `TextEditInput(TextRange, NewText)`, where `TextRange` is a zero-based
  UTF-16 source range.
- [x] Add a one-way protocol adapter at the Tomb-Editor application boundary
  from one-based `TextEdit` ranges to the neutral input. The LanguageServer
  client has no edit-kernel consumer, so no unused adapter was introduced
  there.
- [x] Preserve one-based versus zero-based coordinate semantics explicitly.
- [x] Preserve UTF-16 offset behavior and invalid-range diagnostics.
- [x] Preserve overlap, duplicate-insertion, and insertion/replacement
  intersection rules.
- [x] Preserve descending-offset operation preparation.
- [x] Preserve `MapOffset` behavior and add boundary tests.
- [x] Move the pure kernel and its result/diagnostic values to Utilities.
- [x] Update Tomb-Editor callers to use Utilities.
- [x] Update the LanguageServer client to use the same neutral utility seam
  where it removes duplicate coordinate and diff logic; the client did not
  contain a second edit-validation implementation.
- [x] Delete the old kernel after all callers migrate.

### Phase 2B - Share Line Maps And Incremental Diff Algorithms

**Status:** Complete

Candidate sources are `DocumentLineOffsets`,
`DocumentIncrementalEditCalculator`, and the line-boundary logic in
`StringTextSnapshot`. Their semantics must be compared before deduplication.

- [x] Record the behavior for empty text, trailing newlines, CRLF, LF, and CR
  in the Utilities tests and line-map implementation.
- [x] Record clamping and invalid-input behavior for each current API.
- [x] Choose one neutral `TextLineMap` type with client-facing protocol
  adapters for one-based editor lines and zero-based LSP lines.
- [x] Extract the common line-index implementation only after the behavior
  matrix is tested.
- [x] Move common prefix/suffix diff calculation to Utilities as
  `TextIncrementalEditCalculator`.
- [x] Keep LSP position payload conversion in the LanguageServer client
  adapter.
- [x] Keep workspace/editor position policy in a Tomb-Editor adapter where it
  differs from LSP behavior.
- [x] Remove duplicate scans only after both consumers pass parity tests.

### Phase 2C - Utilities Consumer And Surface Review

**Status:** Complete

- [x] Confirm Utilities has no WPF, AvalonEdit, TombLib, or LanguageServer
  references.
- [x] Confirm every public type has a concrete production consumer; the edit
  kernel is consumed by Tomb-Editor and line/diff utilities by LanguageServer,
  with focused headless coverage for each.
- [x] Remove the old kernel and duplicate line/diff algorithm bodies; useful
  protocol DTOs remain only at the protocol boundary.
- [x] Remove obsolete compatibility facades after all consumers migrated;
  retain protocol payload values only when they represent a real wire contract.
- [x] Keep generic debounce or request-token helpers out of Utilities unless a
  second production consumer proves they are generic.

### Exit Criteria

- [x] Edit preparation and line/diff utilities run without STA or WPF.
- [x] Equal valid inputs produce equal output in headless and live consumers.
- [x] Protocol-specific conversion remains at the application/protocol
  boundary.
- [x] No duplicate edit-validation authority remains.
- [x] The package surface and maintenance cost are lower than the duplicated
  implementations it replaced.

### Focused Validation

```powershell
# From LanguageServer
 dotnet test .\Tests\Nickelony.LanguageServer.Client.Tests\Nickelony.LanguageServer.Client.Tests.csproj --no-restore
 dotnet test .\Nickelony.LanguageServer.slnx --no-restore

# From Tomb-Editor
 dotnet test Tests/TombLib.Scripting.Tests/TombLib.Scripting.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
 dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
 dotnet build TombLib/TombLib.Scripting/TombLib.Scripting.csproj --no-restore
```

## Utilities Checkpoint - Measure Before Documents

**Status:** Complete for the pure-algorithm scope
**Purpose:** Confirm that the pure algorithm extraction reduced coupling before
moving the larger workspace authority.

- [x] Count duplicate line-map, coordinate, edit-validation, and diff logic:
  one canonical implementation remains in Utilities for each extracted
  algorithm; protocol DTOs are not algorithm wrappers.
- [x] Count direct `TextEditorBase` and AvalonEdit member-use edges in the
  migrated consumers: zero from Utilities.
- [x] Count project references from neutral algorithms to UI or protocol
  assemblies: zero from Utilities; its only project dependency is Core.
- [x] Count the Utilities public surface: `TextLineMap`,
  `TextRangeOffsetResolver`, `TextIncrementalChange`,
  `TextIncrementalEditCalculator`, `TextEditInput`, `TextEditKernel`, and
  the preparation result/diagnostic values, with one Tomb adapter and
  protocol-boundary DTOs.
- [x] Confirm meaningful consumers can run without WPF or STA through the
  15-test Utilities project and the 374-test LanguageServer solution run.
- [x] Record the remaining protocol-shaped DTOs in the Phase 2C notes above;
  the obsolete LanguageServer.Client forwarding facades were removed after
  all consumers migrated to Utilities.
- [x] Decide `Continue` for Phase 3: the pure-algorithm checkpoint passed;
  document-authority extraction remains a separate gated phase.

Stop if Utilities only adds an interface and a test fake without removing a
real dependency, duplicate algorithm, or lifecycle coupling.

## Phase 3 - Extract Logical Document Authority

**Status:** Complete: authority and projection coordination are consolidated
in the `Nickelony.TextEditor.Workspace` package
**Target:** `Nickelony.TextEditor.Workspace`
**Purpose:** Move the WPF-free workspace document authority out of the mixed
Tomb-Editor scripting project.

The logical authority now lives in `Nickelony.TextEditor.Workspace` under the
`Nickelony.TextEditor.Documents` namespace. The
LanguageServer `DocumentSnapshot` and `TrackedDocumentStore` must remain
separate because they mirror server state rather than owning workspace content.

### Scope

- workspace document contracts and immutable snapshots;
- document keys, logical versions, and persisted versions;
- dirty-state derivation;
- file encoding, BOM, newline, and on-disk stamp metadata;
- filesystem abstraction and asynchronous file operations;
- `WorkspaceDocumentStore`;
- `WorkspaceFileCodec` mechanics;
- path identity, rename, delete, Save As, conflict, and replacement results.

ClassicScript string-table parsing and serialization remain language/domain
code. The document package preserves file metadata but does not learn the
string-table grammar.

### Checklist

- [x] Confirm all authority and lifecycle tests pass before moving types.
- [x] Separate public neutral contracts from Tomb-specific implementation
  details.
- [x] Decide whether `Documents` and `Projections` have different consumers,
  lifetimes, or release cadence.
- [x] Move or recreate the WPF-free document contracts in the target package.
- [x] Keep document keys and version semantics unchanged during the move.
- [x] Keep asynchronous filesystem behavior behind the package boundary.
- [x] Preserve source-stamp checks and replacement-state-unknown handling.
- [x] Preserve workspace-lifetime retention without adding speculative
  eviction, pin, or session abstractions.
- [x] Keep the store unaware of `EditorDocumentController`, AvalonEdit, WPF,
  and TombIDE.
- [x] Adapt TombIDE composition to the extracted authority package.
- [x] Keep LanguageServer tracked documents independent.
- [x] Migrate WPF-free store tests to the new package.
- [x] Remove the old store implementation only after all active callers use
  the extracted authority.

### Exit Criteria

- [x] There is exactly one logical workspace document authority.
- [x] Store snapshots carry document identity, version, content, and file
  metadata from one capture.
- [x] No UI or language provider can bypass the store for active workspace
  content.
- [x] The package is usable without WPF, AvalonEdit, TombLib, or TombIDE.
- [x] Store tests remain WPF-free and filesystem conflict tests remain
  deterministic.

### Focused Validation

```powershell
dotnet test Tests/TombLib.Scripting.Tests/TombLib.Scripting.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj --no-restore
```

### Stop Conditions

- [x] Stop if the extracted package needs controller, view, or dispatcher
  callbacks to implement document authority.
- [x] Stop if the package would alias LanguageServer's tracked-document store.
- [x] Stop if moving the store would require a second mutable content or dirty
  baseline.

## Phase 4 - Extract Projection Coordination

**Status:** Complete: neutral contracts and dispatcher-free coordination are
consumed through the versioned `Nickelony.TextEditor.Workspace` package
**Target:** `Nickelony.TextEditor.Workspace`
**Purpose:** Separate neutral projection protocol and coordination from
TombIDE's WPF composition.

The current bridge implementation is in TombIDE and directly uses the UI
 dispatcher. It cannot move unchanged. The neutral package may own contracts
and coordination, while TombIDE supplies the dispatcher and concrete views.

### Checklist

- [x] Define the smallest neutral projection host/publication abstraction
  required by the bridge.
- [x] Keep dispatcher publication as an adapter step at the UI boundary.
- [x] Move attach, detach, refresh, publish, acknowledgement, conflict, and
  stale-version contracts only when they have a non-UI representation.
- [x] Keep `WorkspaceDocumentBridge` store access and projection registration
  ownership explicit.
- [x] Preserve ordered source acknowledgement before peer fan-out.
- [x] Preserve pending-edit and conflicted-projection commit barriers.
- [x] Preserve shutdown detachment before store disposal.
- [x] Keep `TextEditorWorkspaceProjection` Tomb-Editor-owned until its
  editor-control dependency is removed or isolated.
- [x] Keep `StringEditorWorkspaceProjection` Tomb-Editor-owned because its
  parse and serialization policy is domain-specific.
- [x] Add fake projections and a fake publication host in the neutral tests.
- [x] Migrate TombIDE bridge composition after the contract is proven.

### Exit Criteria

- [x] Projection coordination has no WPF or AvalonEdit dependency.
- [x] The bridge cannot mutate or persist content outside the document
  authority.
- [x] Attach, refresh, publish, acknowledgement, conflict, and shutdown
  ordering remain covered by focused tests.
- [x] Concrete text and string-table projections remain in their consumer
  projects.
- [x] No generic bridge package contains Tomb-specific format registration.

### Focused Validation

```powershell
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj --no-restore
dotnet test ../LanguageServer/Tests/Nickelony.TextEditor.Workspace.Tests/Nickelony.TextEditor.Workspace.Tests.csproj --no-restore
```

### Boundary Fallback

If the bridge cannot become neutral without a broad UI abstraction, keep the
bridge implementation in TombIDE and extract only the WPF-free contracts. A
smaller contract extraction is preferable to a generic package that still
knows about TombIDE lifetime and dispatcher behavior.

## Phase 5 - Add AvalonEdit Adapters Only If Justified

**Status:** [ ] Optional and not justified yet
**Target:** `Nickelony.TextEditor.AvalonEdit`
**Purpose:** Isolate reusable AvalonEdit mechanics from Tomb-specific editor
policy.

This phase is conditional. AvalonEdit is a UI dependency, so it does not
belong in Core, Utilities, Documents, or neutral Projection coordination.

### Checklist

- [ ] Name a second production consumer or a concrete dependency reduction
  before creating the package.
- [ ] Replace direct `TextEditorBase` dependency in
  `AvalonEditTextEditTarget` with a narrower AvalonEdit-facing abstraction or
  direct `TextDocument` adapter.
- [ ] Keep undo grouping and document update behavior equivalent.
- [ ] Keep editor processing, persistence, and projection publication outside
  the generic adapter.
- [ ] Add focused AvalonEdit adapter tests for replacement order, version
  changes, and empty edits.
- [ ] Keep selection, caret, scrolling, popups, render invalidation, and
  dispatcher behavior in Tomb-Editor UI code.
- [ ] Add the package only if it reduces a measured direct dependency or
  enables a real second consumer.

### Exit Criteria

- [ ] The adapter does not depend on `TextEditorBase` or TombIDE types.
- [ ] The adapter package has a named production consumer.
- [ ] UI behavior remains covered by Tomb-Editor WPF tests.
- [ ] A local adapter remains in Tomb-Editor if no meaningful reuse exists.

### Stop Conditions

- [ ] Stop if the package exists only to make the target diagram symmetrical.
- [ ] Stop if the adapter must know language-specific indentation, persistence,
  or projection policy.

## Phase 6 - Retire Mixed Scripting Projects

**Status:** [x] Complete 2026-08-30 (consolidation interlude A5; record in
[TextEditorBase_ConsolidationInterlude_Execution.md](TextEditorBase_ConsolidationInterlude_Execution.md)
section 4f)
**Purpose:** Remove obsolete project boundaries and compatibility code after
real consumers have migrated.

This phase is cleanup, not a license to move all similarly named files.

### Checklist

- [x] Inventory every remaining type in `TombLib.Scripting` by responsibility
  (A5: 21 files across ClassicScript codecs, editor-service contracts, shared
  scripting infra, and assembly metadata).
- [x] Move neutral text types to Core (A2/A3: Utilities and the
  `Nickelony.TextEditor.IntelliSense` contract layer).
- [x] Move pure algorithms to Utilities (A2).
- [x] Move logical document authority to Documents or Projections (1A series:
  Workspace store/file system).
- [x] Keep language/domain models in their existing language projects (A5:
  ClassicScript string-table codecs moved to `TombLib.Scripting.ClassicScript`).
- [x] Keep ClassicScript codecs with ClassicScript code (A5).
- [x] Keep WPF editor services in `TombLib.Scripting.UI` or TombIDE (A5:
  Presentation and Completion groups moved to `TombLib.Scripting.UI`).
- [x] Remove obsolete project references and checked-in DLL references only
  after the replacement package is stable (A5 removed the `TombLib.Scripting`
  references; packages were pinned stable in A2/A3).
- [x] Remove compatibility aliases and forwarding members with no callers
  (none existed; A4/A5 removed the last legacy representations).
- [x] Reassess whether `TombLib.Scripting` still has a coherent responsibility
  (A5: none left after A2/A3/A4, so it was deleted rather than renamed).
- [x] Delete the project only when all production and test references are
  migrated and package consumption is verified (A5 deleted the project and its
  `TombLib.Scripting.Tests` project; no project or package reference remains).

### Exit Criteria

- [x] No project is retained solely as a mixed historical container (the mixed
  `TombLib.Scripting` project is gone).
- [x] Every moved type has one owner and one focused test location (string
  tables + serializer tests in ClassicScript/`TombLib.Tests`; Core/Workspace
  package tests in the LanguageServer test projects; the duplicate
  `TextEditKernelTests` deleted).
- [x] No old and new implementation can independently mutate the same logical
  document (no duplicate authority was introduced).
- [x] The solution and package graph are simpler than the pre-extraction
  graph, even if the project count increased temporarily (the mixed project
  and its test project were removed without adding new projects).

## Phase 7 - Slim UI Services Without Creating A UI Mega-Split

**Status:** [ ] Optional and proof-gated
**Purpose:** Reduce `TextEditorBase` coupling after neutral packages are stable.

This phase belongs to the existing modernization plan's later port and control
slimming work. It should not be used to justify extra packages by itself.

### Checklist

- [ ] Complete only lifecycle repairs that address a demonstrated defect:
  processing state, generation/cancellation, disposal, or initialization.
- [ ] Measure direct `TextEditorBase` and AvalonEdit member-use edges before
  introducing a port.
- [ ] Extract pure text and line transformations only when they run without
  WPF or editor state.
- [ ] Define narrow ports from concrete consumers rather than a general editor
  interface.
- [ ] Keep persistence, diagnostics, completion, hover, and popup scheduling
  in coordinators until a port removes a real dependency.
- [ ] Keep WPF rendering, TextMate, selection, scrolling, and popup behavior in
  Tomb-Editor UI projects.
- [ ] Use Architecture Gate B before capability or session extraction.
- [ ] Do not split `TombLib.Scripting.UI` into one assembly per feature unless
  a concrete consumer and measurable dependency reduction justify it.

### Exit Criteria

- [ ] `TextEditorBase` is a thinner UI adapter rather than a second document
  authority.
- [ ] Every new port has a production implementation and focused test.
- [ ] The measured direct UI dependency surface decreases.
- [ ] No new package exists solely to house a coordinator that still requires
  the whole editor.

## Deferred Work Policy

The following areas are deliberately not extraction targets in the first
roadmap pass:

- [ ] Do not unify Tomb workspace documents with LanguageServer tracked
  documents.
- [ ] Do not move LSP transport, restart, watcher, or protocol range helpers
  into neutral packages.
- [x] Do not create a catch-all `Nickelony.TextEditor.IntelliSense` package
  before request coordinates, cancellation, lifecycle, and event semantics
  are proven equivalent. (Resolved 2026-08-30: the consolidated neutral
  contract layer was promoted to `Nickelony.TextEditor.IntelliSense` after
  the gate was met; the package holds only the neutral synchronous contracts
  and shared payloads, not the async lifecycle or protocol DTOs.)
- [ ] Do not create a session package before the document, projection, and
  generation owners are stable.
- [ ] Do not move language-specific formatting, commenting, indentation,
  parsing, or serialization rules into Utilities.
- [ ] Do not extract Markdown rendering or WPF tooltip presentation. Protocol
  markup decoding belongs in LanguageServer.Client; display normalization and
  rendering belong at the Tomb-Editor consumer boundary.
- [ ] Do not extract `TextEditorBase`, TextMate, popup presenters, or WPF
  controls into the neutral package family.
- [ ] Do not continue optional modernization phases merely to complete the
  plan. Each must name a defect, duplicate dependency, or concrete consumer.

## Phase Gates And Decision Records

Each gate is a separate review point. A passing gate permits only the next
named phase; it does not approve the whole roadmap.

| Gate | Runs after | Must prove | Possible decision |
| --- | --- | --- | --- |
| Architecture Gate A | Document authority migration | One workspace authority and net benefit of the migration | `Continue`, `Repair`, `Stop and defer` |
| Utilities checkpoint | Utilities extraction | Pure algorithm reuse reduces duplication or coupling | `Continue`, `Repair`, `Stop and defer` |
| Workspace boundary checkpoint | Logical authority and projection extraction | Documents and Projections remain meaningfully separable namespaces, while one package is the honest current boundary | `Split`, `Keep together`, `Repair` |
| Architecture Gate B | UI ports and coordinator work | Each port removes a measured dependency or fixes ownership | `Pass`, `Repair`, `Stop and defer` |
| Final audit | Cleanup | Package graph, ownership, compatibility, and tests agree | `Complete`, `Defer named residuals` |

## Tracking Log

Update this table only after the corresponding phase has a focused validation
result and its exit criteria are satisfied.

| Phase | Status | Date | Evidence or decision |
| --- | --- | --- | --- |
| 0. Reconcile and Gate A | Complete: qualified `Continue` for modernization Phase 2B | 2026-08-29 | Decision recorded in modernization plan |
| 1. Core integration | Complete | 2026-08-29 | Core package `1.0.0-preview.2` consumed through the checked-in local feed; 63 scripting tests, 981 TombLib tests, 355 LanguageServer tests, and 355 of 356 TombEditor tests passed; full Tomb Editor solution build passed |
| 2. Core utility surface | Complete | 2026-08-29 | Edit kernel, line map, coordinate fallback, and incremental diff now live in Core under the retained Utilities namespace. |
| Utilities checkpoint | Complete | 2026-08-29 | 15 utility tests, 201 client tests, and Tomb workspace-edit integration tests pass. |
| 3. Logical Documents | Complete | 2026-08-29 | Workspace package under the Documents namespace; 62 focused workspace/store tests passed; TombIDE package build passed |
| 4. Projection coordination | Complete | 2026-08-29 | Workspace package under the Projections namespace; 15 TombEditor bridge tests and 1 neutral callback test passed; TombIDE package build passed |
| 5. AvalonEdit adapter | Optional | | Requires concrete second consumer or measured dependency reduction |
| 6. Retire mixed projects | Blocked | | Requires completed migrations |
| 7. UI slimming | Proof-gated | | Requires concrete port or lifecycle defect |
| Final audit | Complete with named residuals | 2026-08-29 | Package graph, ownership, wrapper search, focused tests, and package builds agree |

## Recommended Next Slice

- [x] Have the human reviewer record the Architecture Gate A decision.
- [x] Keep the two workstreams explicit: modernization Phase 2B is the next
  lifecycle slice, while Core integration is the current extraction slice.
- [x] Integrate Core into one small Tomb-Editor production/test slice: TRX.
- [x] Validate that slice before touching Utilities.
- [x] Choose the final versioned Core package consumption method for the full
  extraction track.
- [x] Migrate every active neutral consumer group after the TRX slice and
  focused review.
- [x] Start Phase 2A by neutralizing the `TextEditKernel` input dependency.
- [x] Complete the Documents and Projections extraction after their focused
  boundary checks.
- [x] Flatten obsolete forwarding wrappers and record intentional protocol DTOs
  separately from wrappers.

The current stopping point is the consolidated Core and Workspace packages. The
AvalonEdit adapter, mixed-project retirement, and later UI/capability/session
work remain deferred because no additional concrete consumer or measured
dependency reduction currently justifies them.
