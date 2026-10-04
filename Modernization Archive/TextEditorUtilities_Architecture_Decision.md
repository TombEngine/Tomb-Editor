# Text Editor Utilities Architecture Decision

Date: 2026-08-29  
Status: Accepted through the consolidated Core and Workspace package baseline;
AvalonEdit and mixed-project retirement remain proof-gated.

Related documents:

- [TextEditorBase Architecture Modernization Plan](TextEditorBase_Architecture_Modernization_Plan.md)
- [TextEditorBase Architecture Review](TextEditorBase_Architecture_Review.md)

## Decision Summary

The current `TombLib.Scripting` project contains several different kinds of
code. Some of it is genuinely reusable text infrastructure, some of it is a
logical document authority, and some of it is Tomb-Editor-specific language or
presentation code. The projects should be separated by responsibility rather
than by the fact that they happen to support scripting.

The target package family is:

```text
Nickelony.TextEditor.Core
        ^
Nickelony.TextEditor.Workspace
        ^
Nickelony.TextEditor.AvalonEdit

Nickelony.TextEditor.Core
        ^
Nickelony.LanguageServer.Abstractions
        ^
Nickelony.LanguageServer.Client
        ^
Nickelony.LanguageServer.Lua
```

The arrows describe dependency direction. The `Nickelony.TextEditor.*`
packages must not depend on `Nickelony.LanguageServer.*`, WPF, AvalonEdit, or
TombLib. The LanguageServer repository may consume the neutral text packages,
but the neutral packages must remain usable without an LSP implementation.

The first extraction should be deliberately small:

- `Nickelony.TextEditor.Core` owns immutable text snapshots, lines, ranges,
  neutral text edits, host-independent edit-target contracts, and pure text
  algorithms. The utility algorithms retain the
  `Nickelony.TextEditor.Utilities` namespace for source compatibility.
- `Nickelony.TextEditor.Workspace` owns the logical document authority,
  persisted baselines, file metadata, filesystem boundaries, projection
  contracts, and bridge coordination. The document and projection APIs retain
  their original namespaces for source compatibility.
- `Nickelony.TextEditor.AvalonEdit` is an optional concrete adapter package for
  AvalonEdit targets and projections.

Phase 2 implemented the utility slice inside the `net8.0`
`Nickelony.TextEditor.Core` package consumed by LanguageServer and Tomb-Editor
through the versioned local feed. The canonical edit input is
`TextEditInput(TextRange, NewText)`, where `TextRange` is a zero-based UTF-16
offset range. Protocol conversion remains in the Tomb-Editor workspace-edit
boundary. The obsolete LanguageServer client forwarding facades were removed;
useful protocol-shaped values such as `DocumentChangeRange` remain at the
protocol boundary as DTOs, not wrappers.

IntelliSense contracts are a separate decision. They should not be placed in a
catch-all `Utilities` package or duplicated between the two repositories while
their synchronous local-provider and asynchronous language-server lifecycles
are still different.

## Sequencing Decision

The completed sequence was neither a complete extraction first nor completion
of the entire modernization plan first.

1. Continue the existing modernization plan through the document-authority
   milestone and Architecture Gate A.
2. Keep package boundaries as design constraints and move only types whose
  semantics have been proven by tests and which have concrete consumers.
3. After `1C` through `1H2` and Gate A, perform bounded extraction checkpoints
  for the neutral text substrate, pure algorithms, document authority, and
  projection coordination.
4. Keep Documents and Projections separate as source-level responsibilities
  because the store owns authority while the bridge owns projection
  coordination and host publication. Ship them together in Workspace until
  independent consumers or release cadence justify two packages.
5. Do not wait for the entire plan through `8B`. Phases `2B` through `8B` are
   already marked optional or proof-gated after Gate A. They should proceed only
   when a concrete consumer or defect justifies them.

The extracted packages now provide the stable neutral foundation while the
modernization plan continues to own later UI and lifecycle work. The package
move preserved the settled authority and projection behavior instead of
combining it with unrelated editor-control changes.

There is one narrow exception: if a second production consumer needs one
specific neutral type before Gate A, that type may be extracted as a small
vertical slice with its characterization tests, package consumer, and
compatibility plan. The exception does not authorize moving an entire project
or family of similarly named types.

## Why the Document Stores Must Stay Separate

The two repositories contain document models that look similar but represent
different authorities.

The Tomb-Editor workspace document owns:

- canonical logical content;
- the document incarnation key and logical version;
- persisted content and file-format baseline;
- dirty state;
- encoding, newline, and on-disk stamp metadata;
- projection attachment, pending edits, and conflict state.

The LanguageServer client document owns:

- normalized local path and file URI;
- the text currently mirrored to the external server;
- an LSP synchronization version;
- open-editor and request-owned server references;
- restart and re-open behavior.

Consequently, `WorkspaceDocumentSnapshot` and LanguageServer's
`DocumentSnapshot` must not become aliases, and `WorkspaceDocumentStore` and
`TrackedDocumentStore` must not share a base class merely to remove similar
code. Their versions, retention rules, close semantics, and failure recovery
mean different things.

The correct DRY boundary is shared values and algorithms. It is not a shared
state machine that hides whether a document is authoritative in the editor or
only mirrored to a server.

## Proposed Package Responsibilities

### `Nickelony.TextEditor.Core`

This is the smallest dependency-free text foundation. Initial candidates from
`TombLib.Scripting.Text` are:

- `ITextSnapshot`;
- `ITextLine`;
- `StringTextSnapshot`;
- `TextRange`;
- `ITextEditTarget` and the target-version contract;
- neutral text position, range, and edit values, but only where their indexing
  semantics are identical for editor and protocol consumers.

The package must document its indexing rules explicitly. In particular, it
must not silently mix one-based editor lines, zero-based LSP lines, UTF-16
offsets, and display columns.

Do not immediately create separate `Primitives`, `TextDocument`, and
`Contracts` packages. One small core is easier to version and review. Split it
only when release cadence or dependency requirements prove that the split is
real.

### Core utility surface

This part of `Nickelony.TextEditor.Core` contains no document ownership and no
UI side effects. It retains the `Nickelony.TextEditor.Utilities` namespace for
source compatibility. Initial candidates are:

- the reusable line-index or line-map implementation;
- `TextEditKernel` and its deterministic overlap diagnostics;
- common offset and coordinate conversion algorithms;
- the minimal single-range text-diff algorithm currently used by the
  LanguageServer client;
- generic request-token or debounce helpers only after a second consumer
  demonstrates that they are genuinely generic.

The current `DocumentLineOffsets` and `StringTextSnapshot` both scan text for
line boundaries. Their common implementation should be extracted only after
their clamping and indexing behavior is specified and tested. The LSP client
may retain a protocol adapter around the shared line map.

`TextEditKernel` currently consumes LanguageServer `TextEdit` values. Before
moving it, choose one canonical neutral edit representation or add a small
one-way adapter at the LanguageServer boundary. Do not move the kernel while
leaving its supposedly generic package dependent on LSP abstractions.

### `Nickelony.TextEditor.Workspace`

This package owns the WPF-free logical workspace authority and projection
coordination extracted from `TombLib.Scripting.Workspace`. The document APIs
retain the `Nickelony.TextEditor.Documents` namespace and the projection APIs
retain the `Nickelony.TextEditor.Projections` namespace:

- workspace document contracts and immutable snapshots;
- `WorkspaceDocumentStore`;
- file-format metadata and filesystem abstractions;
- `WorkspaceFileCodec` mechanics;
- path identity, persistence, conflict, rename, Save As, and delete behavior.

- projection registration, attach, refresh, publish, acknowledgement, stale
  version, and conflict contracts;
- `WorkspaceDocumentBridge` lifecycle and coordination;
- the neutral host callback boundary used to publish projection changes.

It does not know about editor controls, WPF, AvalonEdit, TombIDE, or
LanguageServer tracked documents.

The bridge receives an `Action<Action>` host callback. TombIDE supplies its UI
dispatcher at composition time, so the package itself has no WPF dependency.
ClassicScript-specific parsing and serialization policy remains with the
ClassicScript projection. The package must not become a format registry or a
home for Tomb-specific string-table models.

### `Nickelony.TextEditor.AvalonEdit`

This package may contain:

- `AvalonEditTextEditTarget`;
- AvalonEdit-backed snapshot and projection adapters;
- generic AvalonEdit selection or document-host glue that has no TombIDE
  editor-type knowledge.

The current `ITextEditorHost`, `TextEditorBase`, selection preservation, editor
factory, and TombIDE-specific `TextWorkspaceEditApplier` remain in the
Windows/UI boundary. They cannot move unchanged merely because they use the
same text-edit kernel.

### IntelliSense contracts

The existing `Nickelony.LanguageServer.Abstractions` package is a useful
provider contract seam, but it currently combines generic editor-facing result
types with a language-server-oriented lifecycle. The local Tomb contracts also
include synchronous request contexts and language-specific policy.

Do not unify these contracts by creating a larger interface. First inventory
the exact equivalences:

- result values that are semantically identical;
- request coordinates and snapshot requirements;
- synchronous versus asynchronous execution;
- document lifecycle and cancellation ownership;
- event and thread-affinity guarantees.

If a stable common contract emerges, it should live in a separately named
`Nickelony.TextEditor.IntelliSense` package, or in a consciously reduced
contract layer, rather than in `Utilities`. Until then:

- keep LSP lifecycle and protocol-specific contracts in
  `Nickelony.LanguageServer.Abstractions`;
- keep Tomb-specific local-provider adapters where their consumers are;
- share result values only after their semantics and compatibility surface are
  identical.

Resolved 2026-08-30: the stable common contract emerged and now lives in the
dedicated `Nickelony.TextEditor.IntelliSense` package (the "separately named"
option above). It holds the neutral synchronous contracts and shared payloads
only; the LSP lifecycle stays in `Nickelony.LanguageServer.Abstractions`.

## Classification of Existing Code

| Current area | Target | Decision |
| --- | --- | --- |
| `TombLib.Scripting.Text.ITextSnapshot`, `ITextLine`, `StringTextSnapshot`, `TextRange` | `Nickelony.TextEditor.Core` | Strong first extraction candidates. |
| `TombLib.Scripting.Text.ITextEditTarget` and version contract | `Nickelony.TextEditor.Core` | Strong candidate; keep mutation policy out of the contract. |
| `TombLib.Scripting.Text.TextEditKernel` | `Nickelony.TextEditor.Core` (`Nickelony.TextEditor.Utilities` namespace) | Extract after neutralizing its current LSP edit-type dependency. |
| LanguageServer `DocumentLineOffsets` and `DocumentIncrementalEditCalculator` | `Nickelony.TextEditor.Core` (`Nickelony.TextEditor.Utilities` namespace) plus an LSP adapter | Candidate for deduplication after indexing semantics are specified. |
| `TombLib.Scripting.Workspace.*` | `Nickelony.TextEditor.Workspace` under the Documents and Projections namespaces | Completed after the authority and lifecycle behavior were proven. The source responsibilities remain separate inside one package. |
| `TombLib.Scripting.UI.Editing.AvalonEditTextEditTarget` | `Nickelony.TextEditor.AvalonEdit` or remain local temporarily | Move only when the adapter has no Tomb-specific dependency. |
| `ITextEditorHost`, `TextEditorBase`, presentation, rendering, TextMate, WPF, and WinForms | Tomb-Editor UI projects | Keep in the application/editor-host boundary. |
| ClassicScript, GameFlowScript, TRX, and Lua models and language services | Tomb-Editor language projects or LanguageServer.Lua where appropriate | Domain ownership is not generic text infrastructure. |
| Tomb-local provider request and interface contracts | Deferred IntelliSense decision | Do not move wholesale or duplicate them in a new package yet. |
| `TextDiagnosticsPresentation`, completion session state, hover UI state, and similar presentation values | Tomb-Editor UI/application boundary | These model presentation, not generic document infrastructure. |
| `LineCommentHelper`, `ContinuationHelper`, and language formatting policy | Language-specific projects unless a second consumer proves otherwise | Similar algorithms do not imply identical language semantics. |
| LanguageServer `DocumentSnapshot`, `TrackedDocumentStore`, operation scheduler, protocol range helpers, and workspace watcher | `Nickelony.LanguageServer.Client` | Keep; these own LSP synchronization and protocol behavior. |

## What Happens to `TombLib.Scripting`

`TombLib.Scripting` should eventually be eliminated as a mixed responsibility
project, but `TombLib.Scripting.UI` should not become the new generic baseline.
It is a Windows-targeted editor/UI project and should remain so.

The intended end state is:

- neutral text contracts and pure text algorithms in
  `Nickelony.TextEditor.Core` (with the Utilities namespace retained);
- logical document authority and projection coordination in
  `Nickelony.TextEditor.Workspace` (with the Documents and Projections
  namespaces retained);
- AvalonEdit adapters in `Nickelony.TextEditor.AvalonEdit` when justified;
- editor host, views, presentation, highlighting, and rendering in
  `TombLib.Scripting.UI` or `TombIDE.ScriptingStudio`;
- language-specific services in their existing language projects;
- compiler staging, resource paths, and Tomb-specific file policies in
  Tomb-Editor-owned projects.

The old project should be removed only after every moved type has a consumer,
its tests have moved, and its project references and checked-in package/DLL
consumption have been updated. Namespace compatibility shims are acceptable
only as a short-lived migration aid with an owner and removal condition.

## Repository and Packaging Placement

The neutral packages should initially be developed as sibling projects in the
LanguageServer repository, using its cross-platform build and packaging setup,
but under the independent `Nickelony.TextEditor.*` package names. This avoids
making Tomb-Editor the upstream dependency of the LanguageServer repository.

The packages must remain a separate family even if they share a repository. A
future move to a third repository is reasonable when the text-editor packages
have independent release cadence, consumers, or ownership. It is not necessary
for the first extraction.

The package migration must account for Tomb-Editor's current checked-in
Nickelony preview DLLs. Do not replace those references with unstable project
references during the behavior migration. Stabilize the package API and test
surface first, then update package consumption in one deliberate integration
slice.

## Migration Order

1. Continue the modernization plan through `1C`, `1D`, `1E`, `1F`, `1G`, `1H1`,
   and `1H2`, keeping the current WPF-free types internal where possible.
2. Record Architecture Gate A with the required before/after authority,
   coupling, I/O, surface, and disposal measurements.
3. If Gate A says `Stop and defer`, retain only the smallest useful in-repo
   document architecture and do not add package layers for their own sake.
4. If Gate A says `Continue`, extract `Core` first with characterization tests
   and consumers in both repositories.
5. Extract `Utilities` next, sharing line maps and pure edit/diff algorithms.
6. Extract `Documents` for the authority, then `Projections` for the bridge
  contracts and coordination, preserving the store/bridge distinction and
  moving public visibility deliberately.
7. Add `AvalonEdit` only for adapters that can be consumed without TombIDE
   editor types.
8. Retire `TombLib.Scripting` and update the language/UI project references.
9. Revisit IntelliSense contract consolidation only when a concrete second
   consumer proves that the common contract removes more duplication than it
   adds.

Every extraction step needs a focused test, a concrete consumer, a removed
dependency or duplicate authority, and a measured compatibility plan. A type
does not belong in a shared package merely because its name contains `Text`,
`Document`, `Workspace`, or `IntelliSense`.

## Guardrails

- Share semantics, not names. Similar classes with different version or
  lifecycle meanings remain separate.
- Keep the neutral dependency direction one-way. Core and utilities must never
  reference LanguageServer or Tomb-Editor.
- Keep current internal contracts internal until a cross-project consumer
  requires public visibility; promotion is an API decision, not a refactoring
  detail.
- Do not introduce a generic base store for the editor authority and the LSP
  mirror.
- Do not create a mega-package containing text primitives, projections, LSP
  transport, UI dispatch, and IntelliSense presentation.
- Do not execute optional modernization phases solely to make the architecture
  document look complete. Use Gate A and later proof obligations.
- Preserve the current modernization plan's ownership rules: the workspace
  store owns canonical document state, the bridge owns projection coordination,
  views own UI state, and controllers own tabs and prompts.
- Keep `WorkspaceFileCodec` as the filesystem implementation of
  `IWorkspaceFileSystem`; do not retain a forwarding `WorkspaceFileSystem`
  shell when the codec already owns both format and filesystem behavior.

## Final Recommendation

Return to the existing modernization plan now. Finish the document-authority
milestone and use Gate A as the extraction decision point. Do not perform a
broad extraction before `1C` through `1H2`, and do not wait for all optional
phases through `8B`.

The completed worthwhile extraction is `Core` plus `Utilities`, followed by
the separate `Documents` and `Projections` packages after their lifecycle was
proven. AvalonEdit remains deferred until a second production consumer or a
measured dependency reduction justifies it. LanguageServer's server mirror and
protocol machinery remain in the LanguageServer family, while Tomb-Editor
retains its UI and language-specific implementations.