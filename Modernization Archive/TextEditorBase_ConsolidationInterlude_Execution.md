# Consolidation Interlude Execution Handover - Appendix A Findings Workstream

Date: 2026-08-30

Status: COMPLETE - A1a (Workspace god-file decomposition), A1b (ScriptingStudio
hygiene), A2 (utility move to `Nickelony.TextEditor.Core`), A3 (IntelliSense
contract consolidation), A4 (WinForms string-editor removal), and A5 (retire
the mixed `TombLib.Scripting` project) are complete and validated, so all
interlude items (a), (b), (c), (d), and (e) are done; see the A1a-A5 records
below. The interlude is a dedicated workstream (Stage 2) that ran after Phase
2D and before the optional Stage 3 tail (Phases 3A+). A6 (AvalonEdit adapter)
is deferred. The next recorded step is Architecture Gate B (expected `Stop and
defer`).

Authority (read in this order before editing):

- `TextEditorBase_Architecture_Modernization_Plan.md` - authoritative for the
  phase map, ownership matrix, vocabulary, gates, and phase checklists.
- `TextEditorBase_Phase2B_Execution.md` - Appendix A defines the interlude
  item list, ordering, and triggers.
- `TextEditor_Extraction_Roadmap.md` - the companion extraction track.
- `TextEditorUtilities_Architecture_Decision.md` - package-boundary context.

## 1. Sequencing decision (read this first)

**Decision: The Appendix A consolidation interlude (Stage 2) is the next
workstream after Phase 2D, before the optional Stage 3 tail (3A+).**

Rationale:

- Both the revised Phase 2B execution file and the Phase 2D execution file
  define the same downstream order: Stage 1 (2B-2C-2D) is complete, then
  Stage 2 (this interlude), then Stage 3 (optional phases 3A+ ending at
  Architecture Gate B with expected `Stop and defer`).
- The Phase 2D Handover Record's "next planned slice is Phase 3A" wording was
  imprecise; the execution files' explicit Stage 2/3 ordering places the
  interlude first. This file is the correction record for that wording.
- The interlude items are a dedicated workstream with fixed triggers (each
  item lists its "When" in Appendix A of the 2B file). None of them are
  modernization phases.

Interlude item order (from the 2B file's Appendix A):

a. Workspace god-file decomposition and ScriptingStudio hygiene
   (independent; safe any time after 2B).
b. Utility move to `Nickelony.TextEditor.Core` - MUST land before
   modernization Phases 4A/4B so those slices do not re-extract the same
   algorithms.
c. IntelliSense contract consolidation - MUST land before modernization
   Phase 6A (capability contracts); needs its own decision record.
d. WinForms string-editor removal - owned by Phase 3C, or explicitly
   re-scoped out of the plan if 3A-3C are deferred.
e. Retire the mixed `TombLib.Scripting` project - only after items b/c and
   after modernization slices that still build it (4B, 7A), or update the
   plan's validation matrix in the same change.

## 2. Current position

- Modernization: 0A, 0C, 2A, 0B, 1A-Store, 1A-Filesystem, 1A-Bridge,
  Checkpoint A0, 1B, 1B2a, 1B2b, 1C, 1D, 1E, 1F, 1G, 1H1, 1H2, 2B, 2C, 2D:
  all complete.
- Architecture Gate A: recorded `Continue` for Phase 2B only.
- Consolidation interlude (this workstream): A1a-A5 complete (2026-08-30).
  A6 deferred.
- Stage 3 (Phases 3A+): not started; remains gated and optional.

## 3. Interlude items and status

| Item | Scope | Status |
| --- | --- | --- |
| A1a | Workspace god-file decomposition (`Nickelony.TextEditor.Workspace`) | Complete 2026-08-30 |
| A1b | ScriptingStudio hygiene (`TombIDE.ScriptingStudio`) | Complete 2026-08-30 |
| A2 | Utility move to `Nickelony.TextEditor.Core` | Complete 2026-08-30 |
| A3 | IntelliSense contract consolidation | Complete 2026-08-30 (decision record: [TextEditorIntelliSense_Architecture_Decision.md](TextEditorIntelliSense_Architecture_Decision.md); record in section 4d) |
| A4 | WinForms string-editor removal | Complete 2026-08-30 (re-scoped into the interlude; record in section 4e) |
| A5 | Retire `TombLib.Scripting` | Complete 2026-08-30 (record in section 4f) |
| A6 | Extraction roadmap Phase 5 (AvalonEdit adapter) | Deferred |

## 4. A1a record - Workspace god-file decomposition

#### Scope and changed files

All changes are internal to the `LanguageServer` repo
(`Nickelony.TextEditor.Workspace` project). The public API is unchanged, so no
package version bump or local-feed repack is required for Tomb-Editor.

- `Workspace/WorkspaceDocumentStore.cs` (1898 -> 1572 lines): extracted the
  static result-factory and status-mapping methods, the static path/identity
  helpers, and the four nested state types into new internal files; added
  `using static` directives for the two new helper classes.
- `Workspace/WorkspaceDocumentBridge.cs` (1437 -> 1334 lines): extracted the
  static result-factory and status-mapping methods and the two nested types;
  added a `using static` directive.
- New files (all `internal`):
  - `Workspace/WorkspaceDocumentResultFactory.cs` - snapshot and result
    construction, dirty predicate, status mapping.
  - `Workspace/WorkspaceDocumentPath.cs` - path normalization, comparison,
    and rebasing.
  - `Workspace/LogicalDocument.cs`, `Workspace/OpenReservation.cs`,
    `Workspace/DestinationReservation.cs`, `Workspace/OperationRegistration.cs`
    - document and reservation state.
  - `Workspace/WorkspaceBridgeResultFactory.cs` - bridge result construction
    and open-status mapping.
  - `Workspace/ProjectionBinding.cs`, `Workspace/ProjectionValidation.cs` -
    bridge projection state.

#### Behavior changes

None. Every extraction is a pure move: private members became internal
members of new internal types in the same namespaces, and existing call sites
resolve through `using static`. Concurrency semantics (locks, reservations,
gates, cancellation) are byte-for-byte unchanged.

#### Focused validation

Passed:

- `dotnet build Nickelony.TextEditor.Workspace.csproj` - succeeded; the 16
  warnings are pre-existing (CA2016/CA1513/CA1822/CA1859 in untouched code).
- `dotnet test Nickelony.TextEditor.Workspace.Tests.csproj` - 1 passed,
  0 failed.
- `dotnet test Nickelony.LanguageServer.slnx` - total 370, failed 0,
  skipped 4; build succeeded with 129 pre-existing warnings in untouched
  Client/Lua files only.

#### Dependency reduction

- `WorkspaceDocumentStore` lost ~326 lines; `WorkspaceDocumentBridge` lost
  ~103 lines; the moved code now lives in cohesive file-per-type internal
  units.
- The deeper instance-state extraction (open coordination, projection
  coordination) is deferred to a follow-up pass; the god classes remain large
  (1572 / 1334 lines) and are candidates for a second decomposition slice.

#### Deferred work and next dependency

- A2 (utility move to Core) must land before modernization Phases 4A/4B.
- No Stage 3 modernization slice is started by this workstream.

## 4b. A1b record - ScriptingStudio hygiene

#### Scope and changed files

All changes are internal to `TombIDE/TombIDE.ScriptingStudio`; the public API
is unchanged (the composition entry point and the internal shell helpers keep
their names and accessibility).

- `Composition/ScriptingStudioServiceCollectionExtensions.cs` (626 -> 161
  lines): split into a `public static partial class` over three files:
  - `.LanguageServices.cs` (new) - per-language registration methods.
  - `.ShellServices.cs` (new) - shell-scoped registration and Lua host
    composition.
- `Editors/ClassicScript/StringEditor/StringEditorView.xaml.cs` (975 -> 422):
  split into three partial files:
  - `.WorkspaceProjection.cs` (new) - workspace projection state and content
    publication.
  - `.ContentEditing.cs` (new) - content parsing, row population, edit
    commands, settings, and zoom.
  - `.GridInteraction.cs` (new) - DataGrid event handlers, grid helpers, and
    row change tracking.
- `FileExplorer/FileExplorerViewModel.cs` (935 -> 190): split into:
  - `.FileOperations.cs` (new) - create/delete/rename/open operations,
    command methods, dialogs, and workspace document operations.
  - `.FileSystem.cs` (new) - node building, filter/path helpers, and
    FileSystemWatcher handlers.
- `Controls/EditorDocumentController.cs` (875 -> 178): split into:
  - `.Workspace.cs` (new) - session restore, file reload, and workspace
    projection attachment.
  - `.Persistence.cs` (new) - save/save-as/close and dirty-state operations.
  - `.Navigation.cs` (new) - activation, tab navigation, and event raising.

#### Behavior changes

None. Every extraction is a pure move across `partial` declarations of the
same class; concurrency, command generation (CommunityToolkit
`[RelayCommand]`), event wiring, and accessibility are unchanged. The only
declaration changes are `public static partial class` (composition root) and
`internal sealed partial class` (controller); the code-behind and view model
were already `partial`.

#### Focused validation

Passed:

- `dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj`
  - succeeded; only pre-existing unrelated warnings.
- `dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "TestCategory=TextEditorBaseModernization"`
  - 80 passed, 0 failed.
- `dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj` (full suite)
  - 356 passed, 0 failed; build succeeded with 34 pre-existing warnings in
    untouched files only.
- `git diff --check` - clean.
- `get_errors` for all touched files - no errors.

#### Dependency reduction

- The four main files were reduced from 3411 to 951 lines total; 11 new
  partial files group the code by responsibility.
- The composition root is split by service area; the string-table editor,
  file-explorer view model, and document controller are each split by
  responsibility. The `EditorDocumentControllerCore` split from earlier
  phases remains intact.

#### Deferred work and next dependency

- A2 (utility move to `Nickelony.TextEditor.Core`) was the next interlude item;
  it is now complete (see the A2 record below). A3 (IntelliSense contract
  consolidation) is the next interlude item.
- No Stage 3 modernization slice is started by this workstream.

## 4c. A2 record - Utility move to `Nickelony.TextEditor.Core`

#### Scope and changed files

The seven pure text utilities listed in Appendix A item 1 of the 2B execution
file moved from `TombLib.Scripting` to `Nickelony.TextEditor.Core` under the
`Nickelony.TextEditor.Utilities` namespace: `LineCommentHelper`,
`WhiteSpaceConverter`, `ContinuationHelper`, `TrimTrailingWhitespaceFormatter`,
`ITextDocumentFormatter`, `StringExtensions`, and `RequestTokenSource`. No
behavior change; every move is a verbatim copy with the namespace and usings
adjusted to the Core project conventions (implicit usings).

LanguageServer repo (`Nickelony.TextEditor.Core`):

- 7 new files under `Utilities/`: `LineCommentHelper.cs`,
  `WhiteSpaceConverter.cs`, `ContinuationHelper.cs`,
  `TrimTrailingWhitespaceFormatter.cs`, `ITextDocumentFormatter.cs`,
  `StringExtensions.cs`, `RequestTokenSource.cs` (namespace
  `Nickelony.TextEditor.Utilities`; Core types such as `TextRange` resolve via
  `using Nickelony.TextEditor.Core;`).
- `README.md` - documented the `Nickelony.TextEditor.Utilities` surface.
- The Core package was packed as `1.0.0-preview.3` into the local feed
  (`LanguageServer/artifacts/packages`).
- 3 test files moved from `TombLib.Tests/Text` to
  `Tests/Nickelony.TextEditor.Core.Tests` (`LineCommentHelperTests.cs`,
  `ContinuationHelperTests.cs`, `WhiteSpaceConverterTests.cs`); namespace and
  usings updated, indentation converted to tabs, and the MSTest 2.x
  `Assert.ThrowsException` calls updated to MSTest 4.x `Assert.ThrowsExactly`.

Tomb-Editor repo:

- `Directory.Build.props` - `NickelonyTextEditorCoreVersion` pinned to
  `1.0.0-preview.3`.
- Deleted the 7 source files from `TombLib.Scripting` (and the now-empty
  `Cleaning`, `Extensions`, `Text`, and `Threading` folders).
- Updated using directives in 24 consumer files across
  `TombLib.Scripting.ClassicScript`, `TombLib.Scripting.GameFlowScript`,
  `TombLib.Scripting.TRX`, `TombLib.Scripting.UI`, `TombLib.Scripting`, and
  `TombLib.Tests`: `TombLib.Scripting.Text`/`.Cleaning`/`.Extensions`/
  `.Threading` to `Nickelony.TextEditor.Utilities`; the four
  `using TombText = TombLib.Scripting.Text;` aliases now target
  `Nickelony.TextEditor.Utilities`.
- The 3 moved test files were removed from `TombLib.Tests`.

#### Behavior changes

None. All seven types moved with byte-for-byte identical behavior; the only
differences are the namespace (`Nickelony.TextEditor.Utilities`) and the
usings in consuming files. Consumer projects already referenced the Core
package directly, so only the pinned version changed. The public API of the
Core package grew by the seven types (all with XML documentation), which is
the purpose of the item.

#### Focused validation

Passed:

- `dotnet build Nickelony.TextEditor.Core.csproj` - succeeded, no warnings.
- `dotnet test Tests/Nickelony.TextEditor.Core.Tests` - 98 passed, 0 failed.
- `dotnet test Nickelony.LanguageServer.slnx` - total 450, failed 0, skipped 4
  (pre-existing); build succeeded with 145 pre-existing warnings in untouched
  Client/Lua/Workspace files only.
- `dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj` (full) - 930 passed,
  0 failed (previously 1010; the 80 utility tests now live in Core.Tests).
- `dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj` (full) -
  356 passed, 0 failed.
- Focused modernization filters: TombEditor 80/80, TombLib 23/23.
- `git diff --check` - clean in both repositories.
- `get_errors` for all touched files - no errors.

#### Dependency reduction

- `TombLib.Scripting` lost its `Cleaning`, `Extensions`, `Text`, and `Threading`
  helper folders (7 types, roughly 600 lines); the moved code now lives in
  `Nickelony.TextEditor.Core/Utilities` where Phases 4A/4B will consume it
  instead of re-extracting the algorithms.
- The neutral utilities are now available to both repositories through the
  versioned local feed without any TombLib dependency.

#### Deferred work and next dependency

- A3 (IntelliSense contract consolidation) is the next interlude item and must
  land before modernization Phase 6A; it needs its own decision record.
- A4 (WinForms string-editor removal) is complete (see the A4 record below).
  A5 (retire `TombLib.Scripting`, after A2/A3 and 4B/7A) and A6 (AvalonEdit
  adapter, deferred) remain.
- No Stage 3 modernization slice is started by this workstream.

## 4d. A3 record - IntelliSense contract consolidation

#### Scope and changed files

The neutral IntelliSense contract layer moved into `Nickelony.TextEditor.Core`
under the new `Nickelony.TextEditor.IntelliSense` namespace - a consciously
reduced contract layer, not a new package and not in `Utilities`. The required
decision record is `TextEditorIntelliSense_Architecture_Decision.md` (Appendix
A item 2 of the 2B execution file).

LanguageServer repo:

- `Nickelony.TextEditor.Core`: 17 new files under `IntelliSense/` (namespace
  `Nickelony.TextEditor.IntelliSense`) - the synchronous provider contracts and
  request/context records moved from `TombLib.Scripting` (Diagnostics, Hover,
  Navigation, and Signatures groups: `ITextDiagnosticsProvider`,
  `TextDiagnosticsRequest`, `ITextHoverProvider`, `TextHoverRequest`,
  `TextHoverRequestState`, `ITextDefinitionProvider`,
  `TextDefinitionDiscriminator`, `TextDefinitionRequest`,
  `ITextSignatureHelpProvider`, `TextSignatureHelpRequest`) plus the
  protocol-free payload values moved from `Nickelony.LanguageServer.Abstractions`
  (`TextEditorDiagnostic`, `TextEditorDiagnosticSeverity`, `TextHoverInfo`,
  `TextHoverContentKind`, `TextDefinitionLocation`, `TextSignatureHelpInfo`,
  `TextSignatureParameterInfo`). `TextHoverRequestState.DiagnosticInfo` now
  uses the shared `TextEditorDiagnostic`. README updated. Packed as
  `1.0.0-preview.4`.
- `Nickelony.LanguageServer.Abstractions`: removed the 7 moved payload files,
  added a project reference to Core, updated `ILanguageServerIntellisenseProvider`
  usings, and updated the README; the provider lifecycle and protocol DTOs
  remain. Packed as `1.0.0-preview.4`.
- `Nickelony.LanguageServer.Client`: version-only repack at `1.0.0-preview.4`
  (content unchanged) so the shared LanguageServer pin resolves.
- `Nickelony.LanguageServer.Lua`: 9 provider files and 13 test files updated to
  `using Nickelony.TextEditor.IntelliSense;` for the moved payload types;
  `Abstractions.Navigation` usings are retained where `TextReference*` types
  are used. Packed as `1.0.0-preview.4`.

Tomb-Editor repo:

- `Directory.Build.props`: `NickelonyTextEditorCoreVersion` ->
  `1.0.0-preview.4`; `NickelonyLanguageServerVersion` -> `1.0.0-preview.4`.
- Deleted 11 files from `TombLib.Scripting` (the 10 moved contract files plus
  `Diagnostics/TextEditorDiagnosticInfo.cs`).
- Updated using directives in roughly 70 consumer files across the scripting
  projects, ScriptingStudio, and the test projects:
  `TombLib.Scripting.{Diagnostics,Hover,Navigation,Signatures}` and
  `Nickelony.LanguageServer.Abstractions.{Diagnostics,Hover,Navigation,Signatures}`
  to `Nickelony.TextEditor.IntelliSense`, keeping `Abstractions.Navigation`
  where `TextReference*` types are used.
- Removed the `TextEditorDiagnosticInfo` duplicate: the hover/diagnostic
  presentation path now uses the shared `TextEditorDiagnostic`
  (`TextDiagnosticToolTipService` constructs it with the aggregated message,
  the minimum severity, and the hovered span; `TextHoverRequestState`,
  `TextHoverPresentationState`, `TextHoverController`, the tooltip factories,
  and the editor helpers changed type).
- `DependencyLayeringTests.NeutralCore_DeclaresProviderContracts` now asserts
  the `Nickelony.TextEditor.IntelliSense` namespaces in the Core assembly, and
  a new test documents that the completion contract stays with its
  protocol-coupled payload.

#### Behavior changes

None in feature behavior. The moved payload types and synchronous contracts are
verbatim moves with only the namespace changed. `TextHoverRequestState.DiagnosticInfo`
and the presentation path changed type from the removed `TextEditorDiagnosticInfo`
to the shared `TextEditorDiagnostic` (same `Message`/`Severity` surface, plus
spans that the tooltip path does not display). The completion feature group is
intentionally not moved: its payload (`TextCompletionItem`) is coupled to
protocol completion-edit coordinates (`TextCompletionTextEdit`) and a JSON wire
converter, which the roadmap's explicit non-move list keeps in LanguageServer.
This is a recorded deferral, not a behavior change.

#### Focused validation

Passed:

- `dotnet build Nickelony.TextEditor.Core.csproj` - 0 warnings, 0 errors.
- `dotnet test Nickelony.LanguageServer.slnx` - total 450, failed 0, skipped 4
  (pre-existing); Core.Tests 98, Lua.Tests 151, Client.Tests 196,
  Workspace.Tests 1.
- `dotnet build Tomb Editor.sln` - succeeded, 0 errors (103 pre-existing
  warnings in untouched files).
- `dotnet test Tests/TombLib.Tests` - 931 passed, 0 failed (modernization
  filter 23/23).
- `dotnet test Tests/TombEditor.Tests` - 356 passed, 0 failed (modernization
  filter 80/80).
- `dotnet test Tests/TombLib.Scripting.Tests` - 62 passed, 0 failed.
- Packages `Nickelony.TextEditor.Core`, `Nickelony.LanguageServer.Abstractions`,
  `Nickelony.LanguageServer.Client`, and `Nickelony.LanguageServer.Lua` all at
  `1.0.0-preview.4` in the local feed; the Abstractions nuspec depends on Core
  `1.0.0-preview.4`.
- `git diff --check` - clean in both repositories.

#### Dependency reduction

- The four synchronous contract groups (10 contract files) and the 7 shared
  payload files now live in the dependency-free Core package;
  `Nickelony.LanguageServer.Abstractions` depends on Core for the payload
  values, matching the target diagram in the Utilities decision.
- `TombLib.Scripting` lost its Diagnostics, Hover, Navigation, and Signatures
  folders (10 files) and the `TextEditorDiagnosticInfo` duplicate; only the
  Completion group remains there (recorded deferral).
- One diagnostic type is now shared across both lifecycles; the second record
  is gone.

#### Deferred work and next dependency

- The completion feature group (contracts + payload) stays in
  `TombLib.Scripting`/`Nickelony.LanguageServer.Abstractions` until the
  completion-edit payload is neutralized; see the decision record section 5.
- A4 (WinForms string-editor removal) is complete (see the A4 record below).
  A5 (retire `TombLib.Scripting`, after A2/A3 and 4B/7A) remains. A6
  (AvalonEdit adapter) is deferred.
- No Stage 3 modernization slice is started by this workstream.

## 4e. A4 record - WinForms string-editor removal

#### Re-scope decision

Appendix A item 5 of the 2B execution file owns the removal of the dead
WinForms string editor
(`TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`) to modernization
Phase 3C, with the explicit trigger that if 3A-3C are deferred, the removal is
re-scoped out of the plan with a recorded decision and done in the
consolidation interlude. Stage 3 (Phases 3A+) is gated and optional and has
not started, so 3A-3C are deferred; this record is that re-scope decision, and
the removal is executed here in the interlude.

#### Scope and changed files

- Deleted the dead WinForms string editor folder
  `TombIDE/TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/` (8 files:
  `StringEditor.cs`, `StringDataGridView.cs`, `ExtendedDarkDataGridView.cs`,
  `ContentBuilder.cs`, `ContentReader.cs`, `StringEditorDefaults.cs`,
  `DataGridUndoItem.cs`, `CellContentChangedEventArgs.cs`). A no-caller sweep
  confirmed these types were referenced only within the folder itself; the
  only external consumer was the test-covered serializer overload.
- Relocated the canonical string-table serializer
  `ContentBuilder.BuildContent(IReadOnlyList<StringTableSection>)` (and its
  private helpers) into the WPF editor folder as
  `Editors/ClassicScript/StringEditor/ContentBuilder.cs` (namespace
  `TombIDE.ScriptingStudio.Editors.ClassicScript.StringEditor`), next to the
  model types it serializes (`StringTableSection`, `StringTableRow`,
  `StringTableMode`). The WinForms-only `BuildContent(StringDataGridView[])`
  overload and its `DataGridViewRow` helper were removed with the dead editor
  (their only caller was the deleted `StringEditor.cs`). Behavior of the
  preserved serializer is byte-for-byte identical; only the namespace and the
  file location changed.
- `Tests/TombEditor.Tests/ScriptingStudio/StringEditorContentTests.cs`:
  removed the `using TombIDE.ScriptingStudio.Editors.ClassicScript.Strings;`
  directive and qualified `ContentBuilder` through the existing `StringEditor`
  namespace alias (`StringEditor.ContentBuilder.BuildContent(...)`).
- `TombIDE.ScriptingStudio.csproj.user` (user-local, untracked): removed the
  three stale `Compile Update` entries for the deleted WinForms files so the
  local build does not reference removed paths.

#### Behavior changes

None in feature behavior. The WPF string-table editor
(`Editors/ClassicScript/StringEditor/`) is unchanged. The dead WinForms
representation is removed, and the serializer contract exercised by
`StringEditorContentTests` is preserved byte-for-byte at its new location.
The serializer still reads `System.Windows.Forms.Application.ProductVersion`
for the generated header; consolidating it into the WPF-free
`TombLib.Scripting.ClassicScript` serializer (`ClassicScriptStringTableWriter`)
remains Phase 3C/Stage 3 work, deferred with the rest of 3A-3C.

#### Focused validation

Passed:

- `dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj`
  - 0 errors (53 pre-existing warnings in untouched files).
- `dotnet test Tests/TombEditor.Tests --filter FullyQualifiedName~StringEditorContentTests`
  - 16 passed, 0 failed.
- `dotnet test Tests/TombEditor.Tests` (full suite) - 356 passed, 0 failed.
- No remaining `ClassicScript.Strings` namespace or
  `Editors/ClassicScript/Strings` path references anywhere in the repository
  (verified by grep).
- `git diff --check` - clean.

#### Dependency reduction

- `TombIDE.ScriptingStudio` lost the unregistered legacy WinForms
  representation (8 files); the string-table serializer now lives with the
  WPF editor's model types instead of in the dead folder.
- The modernization plan's legacy-representation row is updated (see the plan
  Progress Log and the alternate-representations table): the "retain until
  Phase 3C" accounting note is replaced by the completed-removal record.

#### Deferred work and next dependency

- A5 (retire `TombLib.Scripting`) is complete; see section 4f. The A3
  deferral is preserved there: the Completion group moved to the
  `TombLib.Scripting.UI` assembly (still protocol-coupled, still outside the
  neutral core) until the completion payload is neutralized.
- A6 (AvalonEdit adapter) is deferred.
- No Stage 3 modernization slice is started by this workstream.

## 4f. A5 record - Retire the mixed `TombLib.Scripting` project

#### Decision

The mixed `TombLib.Scripting` project no longer has a coherent responsibility
after A2/A3 removed its generic utilities and neutral IntelliSense contracts,
so it is retired rather than renamed. Its remaining types are distributed to
the projects their consumers already reference directly, and the project
(with its `TombLib.Scripting.Tests` project) is deleted.

Because modernization slices 4B and 7A (the only other slices that still
built `TombLib.Scripting`) are deferred with Stage 3, this item exercises the
second trigger branch from the 2B file's Appendix A item 3: the plan's
validation matrix is updated in the same change (see the plan Progress Log and
validation-matrix rows).

The A3 deferral is preserved and recorded here: the Completion group
(`ITextCompletionProvider`, `TextCompletionContext`, `TextCompletionFilter`,
`TextCompletionSessionDecision`, `TextCompletionTrigger`) remains coupled to
the protocol `TextCompletionItem` payload in
`Nickelony.LanguageServer.Abstractions`. It does NOT move to the neutral
core; it moves with the editor services into the `TombLib.Scripting.UI`
assembly (namespace `TombLib.Scripting.UI.Completion`) so that the language
providers (ClassicScript, GameFlowScript, TRX, Lua) and ScriptingStudio keep
implementing/consuming it through references they already have. Payload
neutralization stays a future decision; A5 does not do it.

#### Destination map (roadmap Phase 6 checklist)

| Residue | Destination | Namespace | Rationale |
| --- | --- | --- | --- |
| `ClassicScriptStringTable{Model,Parser,Writer}` (3) | `TombLib.Scripting.ClassicScript` | unchanged (`TombLib.Scripting.ClassicScript.StringTables`) | ClassicScript codecs stay with ClassicScript code |
| Presentation records/state (10 files) | `TombLib.Scripting.UI` | `TombLib.Scripting.UI.Presentation` | WPF editor services stay in UI |
| Completion group (5 files) | `TombLib.Scripting.UI` | `TombLib.Scripting.UI.Completion` | A3 deferral: protocol-coupled, stays out of the neutral core |
| `ScriptingResourcePaths` | `TombLib.Scripting.UI` | `TombLib.Scripting.UI.Resources` | shared scripting infra; every consumer already references UI |
| `ScriptDirectoryCopier` | `TombLib.Scripting.UI` | `TombLib.Scripting.UI.IO` | shared compiler-staging helper; every consumer already references UI |
| `InternalsVisibleTo.cs` | dropped | - | all moved types are public |

#### Scope and changed files

Tomb-Editor repo:

- Moved 3 string-table files into `TombLib.Scripting.ClassicScript/StringTables/`.
- Moved 10 Presentation, 5 Completion, `ScriptingResourcePaths`, and
  `ScriptDirectoryCopier` files into `TombLib.Scripting.UI` (namespaces renamed
to the UI project's `TombLib.Scripting.UI.*` convention).
- Deleted `TombLib/TombLib.Scripting/` and `Tests/TombLib.Scripting.Tests/`.
- Removed the `TombLib.Scripting` project references from
  `TombLib.Scripting.UI.csproj`, `TombLib.Scripting.Lua.csproj`, and
  `TombIDE.ScriptingStudio.csproj`, and removed both retired projects from
  `Tomb Editor.sln`.
- Updated ~50 consumer `using` directives plus the fully qualified
  `TombLib.Scripting.Presentation.TextReferenceGroup` references in
  `LuaReferenceAndRenameTests.cs`; updated
  `DependencyLayeringTests.CompletionContract_RemainsWithProtocolCoupledPayload`
  to assert the completion contract lives in the UI assembly (not the neutral
  core); updated the `TextReferencesResultsView.xaml` `presentation` xmlns to
a same-assembly `clr-namespace` (an `assembly=` self-reference cannot be
resolved in markup pass 1).
- Moved `ClassicScriptStringTableSerializerTests.cs` to
  `TombLib.Tests/ClassicScript/` (namespace `TombLib.Tests`).

LanguageServer repo:

- Moved `StringTextSnapshotCharacterizationTests.cs` to
  `Nickelony.TextEditor.Core.Tests` (namespace `Nickelony.TextEditor.Core.Tests`;
  MSTest 4.x `ThrowsExactly`).
- Moved `WorkspaceDocumentStoreTests.cs` and
  `WorkspaceDocumentFileSystemTests.cs` to
  `Nickelony.TextEditor.Workspace.Tests` (namespace
  `Nickelony.TextEditor.Workspace.Tests`; MSTest 4.x
  `ThrowsExactly`/`ThrowsExactlyAsync`).
- Deleted `TextEditKernelTests.cs` from `TombLib.Scripting.Tests`: it was a
  byte-for-byte duplicate of
  `Nickelony.TextEditor.Core.Tests/TextEditKernelTests.cs`.

#### Behavior changes

None for production code: every moved type keeps its documented behavior and
accessibility byte-for-byte; only the namespace and assembly change. The
`TextReferencesResultsView.xaml` xmlns changed from an external-assembly
reference to a same-assembly `clr-namespace` (same types). No package version
bump or repack is involved (nothing in the LanguageServer packages changed).

#### Validation

- `dotnet build "Tomb Editor.sln"` - 0 errors (105 pre-existing warnings).
- `TombLib.Tests` - 938 passed, 0 failed (931 + 7 relocated
  `ClassicScriptStringTableSerializerTests`).
- `TombEditor.Tests` - 356 passed, 0 failed.
- `Nickelony.LanguageServer.slnx` test run - Core.Tests 177/0,
  Workspace.Tests 44/0 (43 relocated), Client.Tests 196/0, Lua.Tests 151/0
  (4 pre-existing skips). The two `BlockCommentHelperTests.IsValidContinuation`
  failures observed when running `Core.Tests` as a single project are a
  pre-existing full-suite parallelism artifact: they fail with or without the
  relocated tests, pass in isolation, and pass in the slnx run.
- No remaining `TombLib.Scripting.(Completion|Presentation|IO|Resources)`
  namespace or `TombLib.Scripting.Tests` references in code (verified by
  grep); no `.csproj`/`.props`/`.targets`/`.slnx` reference to the retired
  projects.
- `git diff --check` - clean in both repositories.
- Moved Tomb-Editor files verified CRLF with trailing newline; moved
  LanguageServer test files converted to CRLF with trailing newline.

#### Dependency reduction

- The mixed `TombLib.Scripting` assembly and its `TombLib.Scripting.Tests`
  project are gone. The solution and package graph are simpler: the language
  projects and ScriptingStudio depend on `TombLib.Scripting.UI` (which now
owns the editor services and the remaining shared scripting infra) and on
the language projects directly, with no historical mixed container.

#### Deferred work and next dependency

- A6 (AvalonEdit adapter) is deferred; revisit only after modernization 8A.
- Stage 3 (Phases 3A+) is not started by this workstream; the next recorded
  step after the interlude is Architecture Gate B (a `Stop and defer` is
expected).

## 5. Non-goals (explicitly out of scope for the interlude)

- Do NOT start any Stage 3 modernization phase (3A+) from this workstream;
  each remains gated and optional.
- Do NOT change the public API of the Workspace package; no repack or pin
  bump.
- Do NOT renumber or edit other slices' checkboxes or handover records.
- Do NOT remove unrelated user changes in either worktree.

## 6. Allowed projects and tests

Production:

- `LanguageServer/Nickelony.TextEditor.Workspace` (A1a territory)
- `LanguageServer/Nickelony.TextEditor.Core` (A2/A3 territory: Utilities and
  the `Nickelony.TextEditor.IntelliSense` contract layer)
- `LanguageServer/Nickelony.LanguageServer.Abstractions`, `.Client`, `.Lua`
  (A3 territory: lifecycle and protocol seam; version-aligned repacks)
- `Tomb-Editor/TombIDE/TombIDE.ScriptingStudio` (A1b/A4 territory)
- `Tomb-Editor/TombLib/TombLib.Scripting.UI` (A5 territory: the retired mixed
  project's editor services and shared scripting infra moved here) and the
  language projects `TombLib.Scripting.ClassicScript`, `.GameFlowScript`,
  `.Lua`, `.TRX` (A2/A3/A5 territory)

Tests:

- `LanguageServer/Tests/Nickelony.TextEditor.Workspace.Tests`
- `LanguageServer/Tests/Nickelony.TextEditor.Core.Tests`
- `LanguageServer/Tests/Nickelony.LanguageServer.Client.Tests`,
  `Nickelony.LanguageServer.Lua.Tests` (A3 territory)
- `Tomb-Editor/Tests/TombLib.Tests`, `Tomb-Editor/Tests/TombEditor.Tests`
  (`TombLib.Scripting.Tests` retired in A5; its string-table tests moved to
  `TombLib.Tests/ClassicScript` and its Core/Workspace package tests moved to
  the LanguageServer test projects)

## 7. Focused validation

```powershell
# Workspace god-file decomposition
dotnet build c:\Users\Nicke\source\repos\LanguageServer\Nickelony.TextEditor.Workspace\Nickelony.TextEditor.Workspace.csproj
dotnet test c:\Users\Nicke\source\repos\LanguageServer\Tests\Nickelony.TextEditor.Workspace.Tests\Nickelony.TextEditor.Workspace.Tests.csproj
dotnet test c:\Users\Nicke\source\repos\LanguageServer\Nickelony.LanguageServer.slnx
```

A1a exit criteria (all met):

- [x] Both Workspace god files are decomposed into cohesive internal units
  with no behavior change.
- [x] The Workspace project builds and its tests pass; the full LanguageServer
  solution passes.
- [x] No public API change and no new warnings attributed to the slice.

A4 focused validation:

```powershell
dotnet build TombIDE/TombIDE.ScriptingStudio/TombIDE.ScriptingStudio.csproj
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj --filter "FullyQualifiedName~StringEditorContentTests"
dotnet test Tests/TombEditor.Tests/TombEditor.Tests.csproj
```

A4 exit criteria (all met):

- [x] The dead WinForms string editor
  (`TombIDE.ScriptingStudio/Editors/ClassicScript/Strings/`) is removed.
- [x] The test-covered string-table serializer contract
  (`ContentBuilder.BuildContent(IReadOnlyList<StringTableSection>)`) is
  preserved byte-for-byte at its new location with the WPF editor's model.
- [x] The ScriptingStudio project builds, the focused serializer tests pass,
  and the full TombEditor suite passes.
- [x] No remaining references to the removed `ClassicScript.Strings` namespace.

A5 exit criteria (all met):

- [x] The mixed `TombLib.Scripting` project and its `TombLib.Scripting.Tests`
  project are deleted; no project is retained as a mixed historical container.
- [x] Every moved type has one owner and one focused test location (string
  tables + serializer tests in ClassicScript/`TombLib.Tests`; Core/Workspace
  package tests in the LanguageServer test projects; the duplicate
  `TextEditKernelTests` deleted).
- [x] The full Tomb-Editor solution builds and the full test suites pass
  (TombLib.Tests 938/0, TombEditor.Tests 356/0, LanguageServer slnx run 0
  failed with 4 pre-existing skips).
- [x] The plan's validation matrix is updated in the same change (trigger
  branch 2) and the A3 completion deferral is recorded in section 4f.

## 8. Handover readiness checklist

1. Read this file, the plan, the 2B execution file's Appendix A, and the repo
   instruction files before editing.
2. Preserve the LanguageServer repo's untracked WIP (the Workspace project and
   the user's other in-progress files) and the Tomb-Editor worktree.
3. Make the smallest item-scoped edit, then run the item's focused validation.
4. Update only this file's status table and the plan Progress Log row for the
   completed item.

## 9. Stop conditions (add a repair slice, do not invent policy)

Stop and record a repair slice when:

- a required contract is missing (e.g., a moved helper cannot be made internal
  without changing unrelated ownership);
- the focused validation fails and the failure is not pre-existing;
- an item's trigger ("When") is not yet satisfied (e.g., A2 before 4A/4B).

## 10. Report format

Report: changed files, behavior changes, tests/commands and results,
pre-existing failures classified separately, deferred decisions, and measured
line-count reduction.
