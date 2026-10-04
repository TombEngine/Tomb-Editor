# Text Editor IntelliSense Contracts Architecture Decision

Date: 2026-08-30
Status: Accepted for the consolidation interlude item A3 (synchronous
contract consolidation and payload unification). The completion feature group
was consolidated into the neutral IntelliSense contract layer on 2026-08-30
with the completion-edit payload neutralized to offset-based ranges (resolution
in section 5). On 2026-08-30 the consolidated layer was promoted from
`Nickelony.TextEditor.Core` into the dedicated `Nickelony.TextEditor.IntelliSense`
package (roadmap gate resolved). The async provider lifecycle remains in
`Nickelony.LanguageServer.Abstractions`.

Related documents:

- [TextEditorBase Architecture Modernization Plan](TextEditorBase_Architecture_Modernization_Plan.md)
- [TextEditorBase_Phase2B_Execution.md](TextEditorBase_Phase2B_Execution.md)
  (Appendix A item 2 defines this decision)
- [TextEditor_Extraction_Roadmap.md](TextEditor_Extraction_Roadmap.md)
  (deferred-work policy, ownership rules, non-move list)
- [TextEditorUtilities_Architecture_Decision.md](TextEditorUtilities_Architecture_Decision.md)
  (package-boundary context: "IntelliSense contracts are a separate decision")
- [TextEditorBase_ConsolidationInterlude_Execution.md](TextEditorBase_ConsolidationInterlude_Execution.md)
  (the workstream this item belongs to)

## Decision Summary

The neutral IntelliSense contract layer lives in the dedicated
`Nickelony.TextEditor.IntelliSense` package under the
**`Nickelony.TextEditor.IntelliSense`** feature namespaces. It was created
after the roadmap's gate was met: request coordinates are neutralized, the
lifecycle and event semantics are proven non-equivalent (and intentionally kept
separate), and multiple production consumers share the payloads. It does not
merge the two provider lifecycles.

The layer contains:

1. The synchronous, snapshot-in/snapshot-out provider contracts and
   request/context records that previously lived in `TombLib.Scripting`
   (Diagnostics, Hover, Navigation, and Signatures feature groups).
2. The protocol-free payload value types that both the synchronous
   `TombLib.Scripting` providers and the asynchronous
   `Nickelony.LanguageServer.Abstractions` provider already share
   (`TextEditorDiagnostic`, `TextHoverInfo`, `TextDefinitionLocation`,
   `TextSignatureHelpInfo`, and their enums).

The provider **lifecycle** (document open/update/close/rename, capability and
startup events, request cancellation, session state) stays in
`Nickelony.LanguageServer.Abstractions`. The **completion** feature group was
the only group not consolidated by A3 because its payload was
protocol-coupled (recorded deferral, see section 5); it is now consolidated
with a neutralized edit payload.

## 1. Inventory of the two contract families

### 1a. Synchronous `TombLib.Scripting` provider contracts (Tomb-Editor repo)

| Group | Types |
| --- | --- |
| Completion | `ITextCompletionProvider`, `TextCompletionContext`, `TextCompletionSessionDecision`, `TextCompletionTrigger`, `TextCompletionFilter` |
| Diagnostics | `ITextDiagnosticsProvider`, `TextDiagnosticsRequest`, `TextEditorDiagnosticInfo` (duplicate, removed) |
| Hover | `ITextHoverProvider`, `TextHoverRequest`, `TextHoverRequestState` |
| Navigation | `ITextDefinitionProvider`, `TextDefinitionDiscriminator`, `TextDefinitionRequest` |
| Signatures | `ITextSignatureHelpProvider`, `TextSignatureHelpRequest` |

These are all synchronous, thread-safe, stateless snapshot contracts: each
request record is immutable and carries the document text plus a zero-based
document offset (or an engine version for diagnostics). No provider holds
document state; no cancellation token is involved; no event is raised.

### 1b. `Nickelony.LanguageServer.Abstractions` types (LanguageServer repo)

| Kind | Types |
| --- | --- |
| Provider lifecycle | `ILanguageServerIntellisenseProvider` (async requests, document lifecycle, events, session state), `ITextEditProvider`, `ITextFormattingProvider`, `ITextReferencesProvider` |
| Payload values (shared) | `TextEditorDiagnostic`, `TextEditorDiagnosticSeverity`, `TextHoverInfo`, `TextHoverContentKind`, `TextDefinitionLocation`, `TextReferenceLocation`, `TextSignatureHelpInfo`, `TextSignatureParameterInfo` (plus `TextCompletionItem`, `TextCompletionItemKind` in `Nickelony.TextEditor.IntelliSense.Completion`) |
| Protocol DTOs | `TextEdit`, `TextDocumentEdit`, `TextDocumentRange`, `TextWorkspaceEdit`, `TextFormatRequest`, `TextFormattingOptions`, `TextRenameRequest`, `TextReferenceRequest`, `TextDocumentRangeNormalizer` |
| Infrastructure | `LanguageServerProviderState`, `LanguageServerStartupFailure`, `WorkspaceWatcherFailure` |

### 1c. Equivalence inventory (required by the Utilities decision)

| Concern | Synchronous TombLib contracts | Async Abstractions provider | Equivalent? |
| --- | --- | --- | --- |
| Result values | `TextCompletionItem`, `TextEditorDiagnostic`, `TextHoverInfo`, `TextDefinitionLocation`, `TextSignatureHelpInfo` (imported from Abstractions) | Same types | **Yes - shared payloads** |
| Request coordinates | Zero-based document offset (`TextCompletionContext.CaretOffset`, `TextHoverRequest.HoveredOffset`, `TextSignatureHelpRequest.CaretOffset`) | Zero-based line/column passed as method arguments | **No - different** |
| Execution | Synchronous, thread-safe, stateless | `Task`-based, cancellable | **No - different** |
| Document lifecycle | None (snapshot in, snapshot out) | `OpenDocument`/`UpdateDocument`/`CloseDocument`/`RenameDocument` | **No - different** |
| Cancellation ownership | None | Caller `CancellationToken` | **No - different** |
| Events / thread affinity | None | `DiagnosticsUpdated`, `CapabilitiesChanged`, `StartupFailed`, `WorkspaceWatcherFailed` from background threads | **No - different** |

Conclusion: the **lifecycles are provably different** and must stay separate.
The only truly shared surface is the **payload value types** (result values)
and the **synchronous request/context records**. The reduced contract layer is
therefore the correct size; nothing is merged that the roadmap's deferred-work
policy conditioned on.

## 2. What moves to `Nickelony.TextEditor.Core` (namespace `Nickelony.TextEditor.IntelliSense`)

From `TombLib.Scripting` (synchronous contracts and request records, 10
files):

- `ITextDiagnosticsProvider`, `TextDiagnosticsRequest`
- `ITextHoverProvider`, `TextHoverRequest`, `TextHoverRequestState`
- `ITextDefinitionProvider`, `TextDefinitionDiscriminator`, `TextDefinitionRequest`
- `ITextSignatureHelpProvider`, `TextSignatureHelpRequest`

From `Nickelony.LanguageServer.Abstractions` (protocol-free payload values, 7
files):

- `TextEditorDiagnostic`, `TextEditorDiagnosticSeverity`
  (`TextEditorDiagnosticSeverityExtensions` moves with it)
- `TextHoverInfo`, `TextHoverContentKind`
- `TextDefinitionLocation`
- `TextSignatureHelpInfo`, `TextSignatureParameterInfo`

The moved types keep their documented behavior byte-for-byte. Only the
namespace changes (to `Nickelony.TextEditor.IntelliSense`), and the moved
`TextHoverRequestState` field type changes from the removed
`TextEditorDiagnosticInfo` to the shared `TextEditorDiagnostic` (see section
4). All moved public members retain their XML documentation so the Core
package's `CS1591`/`RS0016`/`RS0017` warnings-as-errors stay satisfied.

## 3. What stays and why

| Type group | Home | Reason |
| --- | --- | --- |
| `ILanguageServerIntellisenseProvider`, `ITextEditProvider`, `ITextFormattingProvider`, `ITextReferencesProvider` | `Nickelony.LanguageServer.Abstractions` | Provider lifecycle: async requests, document lifecycle, cancellation, events, session state. The A3 item explicitly keeps provider lifecycle in Abstractions. |
| `TextEdit`, `TextDocumentEdit`, `TextDocumentRange`, `TextWorkspaceEdit`, `TextFormatRequest`, `TextFormattingOptions`, `TextRenameRequest`, `TextReferenceRequest`, `TextDocumentRangeNormalizer` | `Nickelony.LanguageServer.Abstractions` | Protocol DTOs and protocol range helpers. The roadmap's explicit non-move list keeps protocol DTOs and protocol range helpers out of neutral packages. |
| `TextCompletionItem`, `TextCompletionItemKind`, `TextCompletionTextEdit`, `TextCompletionItemKindJsonConverter` | `Nickelony.TextEditor.IntelliSense.Completion` | Completion payload with a neutralized offset-based edit DTO. The protocol line/column DTOs (`TextCompletionPosition`, `TextCompletionRange`) were removed; providers translate protocol positions to offsets against the request-time snapshot. |
| `LanguageServerProviderState`, `LanguageServerStartupFailure`, `WorkspaceWatcherFailure` | `Nickelony.LanguageServer.Abstractions` | Infrastructure of the lifecycle/startup seam. |
| `TextReferenceLocation` | `Nickelony.LanguageServer.Abstractions` | Consumed only by the async references lifecycle and normalized through `TextDocumentRangeNormalizer` (protocol range helper). Not part of any synchronous contract, so it stays with the lifecycle. |

Dependency direction after the change matches the target diagram in the
Utilities decision: `Nickelony.TextEditor.Core` is dependency-free;
`Nickelony.LanguageServer.Abstractions` depends on `Nickelony.TextEditor.Core`
for the shared payload types.

## 4. `TextEditorDiagnosticInfo` duplicate removal

`TombLib.Scripting.Diagnostics.TextEditorDiagnosticInfo` was a second
diagnostic record (`Message`, `Severity`) that duplicated the shared
`Nickelony.LanguageServer.Abstractions.Diagnostics.TextEditorDiagnostic`
(`Severity`, `Message`, `StartOffset`, `EndOffset`) for the hover/diagnostic
tooltip presentation. It is removed. The presentation path now uses the shared
`TextEditorDiagnostic`:

- `TextDiagnosticToolTipService.TryGetDiagnosticInfo` constructs a
  `TextEditorDiagnostic` with the aggregated tooltip message, the minimum
  severity, and a span covering the hovered diagnostics.
- `TextHoverRequestState.DiagnosticInfo` and
  `TextHoverPresentationState.DiagnosticInfo` become `TextEditorDiagnostic?`.
- The `TextEditorBase` tooltip helpers, `TextHoverController`, and the hover
  tooltip content factory consume `Message`/`Severity` only, which the shared
  type provides, so their call sites change type without behavior change.

## 5. Completion feature group - recorded deferral and resolution

### Resolution (2026-08-30)

The completion feature group is consolidated. The completion payload
(`TextCompletionItem`, `TextCompletionItemKind`,
`TextCompletionItemKindJsonConverter`) moved from
`Nickelony.LanguageServer.Abstractions` to
`Nickelony.TextEditor.Core` under `Nickelony.TextEditor.IntelliSense.Completion`,
and the protocol-coordinate edit DTO was neutralized:

- `TextCompletionTextEdit` now carries `TextRange` (zero-based UTF-16 offset)
  insert and replace ranges instead of `TextCompletionPosition` /
  `TextCompletionRange` line and column coordinates.
- The protocol line/column DTOs (`TextCompletionPosition`,
  `TextCompletionRange`) were removed. The Lua provider translates LSP line and
  column positions to offsets against the request-time document snapshot via
  `TextLineMap` before constructing an item.
- `TextCompletionItemKind`'s `[JsonConverter]` stays on the type; the converter
  uses only BCL `System.Text.Json`, so it introduces no dependency.

The synchronous completion contracts (`ITextCompletionProvider`,
`TextCompletionContext`, `TextCompletionSessionDecision`,
`TextCompletionTrigger`, `TextCompletionFilter`) and the popup-precedence
helper `TextPopupInteractionRules` move from
`TombLib.Scripting.UI` into the same IntelliSense slice as the Tomb-Editor
consumer follow-up (after the packages are republished), completing the A3
feature group consolidation.

The consolidated contract layer (all five feature groups) was promoted on
2026-08-30 from `Nickelony.TextEditor.Core` into the dedicated
`Nickelony.TextEditor.IntelliSense` package, resolving the roadmap's
"Do not create a catch-all `Nickelony.TextEditor.IntelliSense` package" gate:
request coordinates are neutral, the lifecycle semantics are proven
non-equivalent, and multiple production consumers share the payloads. The
namespace layout is unchanged; only the assembly and package change.

### Original deferral (context)

The completion contracts (`ITextCompletionProvider`, `TextCompletionContext`,
`TextCompletionSessionDecision`, `TextCompletionTrigger`,
`TextCompletionFilter`) and the completion payload (`TextCompletionItem`,
`TextCompletionItemKind`) stayed where they were because the completion payload
was **protocol-coupled**:

- `TextCompletionItem.TextEdit` is typed `TextCompletionTextEdit`, whose
  `TextCompletionRange`/`TextCompletionPosition` are documented protocol
  coordinates ("This DTO mirrors external protocol coordinates such as LSP
  completion text edits").
- `TextCompletionItemKind` carries `[JsonConverter(typeof(TextCompletionItemKindJsonConverter))]`,
  a wire serializer.

Moving `TextCompletionItem` into the neutral Core package would force the
protocol completion-edit DTOs and the JSON converter into the neutral package,
which the roadmap's explicit non-move list forbids (protocol DTOs stay in
LanguageServer). Per the interlude stop conditions, this is recorded as a
deferred sub-item rather than forcing the protocol types across the boundary.

The deferral is unblocked when one of the following happens:

- the completion-edit payload is neutralized (for example a neutral
  `TextEditInput`-style representation replaces the protocol-coordinate DTO on
  `TextCompletionItem`), or
- a second production consumer needs the completion contracts before
  modernization Phase 6A, which justifies a dedicated follow-up slice.

The completion group is the only feature group not consolidated by A3;
Diagnostics, Hover, Navigation, and Signatures are fully consolidated.

## 6. Sequencing and validation

- This item MUST land before modernization Phase 6A (capability contracts),
  which itself is gated behind Architecture Gate B. Nothing in this item
  starts a Stage 3 modernization phase.
- The Core package is packed as `1.0.0-preview.4`; Abstractions as
  `1.0.0-preview.3` (it now references Core); the Lua package as
  `1.0.0-preview.3` (its source now references the Core payload types). The
  Client package content is unchanged (`1.0.0-preview.2`).
- Tomb-Editor pins `NickelonyTextEditorCoreVersion` to `1.0.0-preview.4` and
  `NickelonyLanguageServerVersion` to `1.0.0-preview.3`.
- The completion consolidation is packaged as `Nickelony.TextEditor.Core`
  `1.0.0-preview.5` and `Nickelony.LanguageServer.Abstractions`
  `1.0.0-preview.4` (completion payload removed from Abstractions; the wire
  payload types stay in the Client package).
- The Tomb-Editor layering tests `DependencyLayeringTests.NeutralCore_DeclaresProviderContracts`
  and `DependencyLayeringTests.CompletionContract_RemainsWithProtocolCoupledPayload`
  are updated in the consumer follow-up: the former asserts the new
  `Nickelony.TextEditor.IntelliSense.Completion` namespace, and the latter is
  retired.
- Focused validation: Core build + tests, Abstractions build, Lua build +
  tests, full `Nickelony.LanguageServer.slnx`, `TombLib.Tests`,
  `TombEditor.Tests`, `git diff --check` in both repositories.
- The pre-existing layering test `DependencyLayeringTests.NeutralCore_DeclaresProviderContracts`
  is updated to assert the new `Nickelony.TextEditor.IntelliSense` namespaces
  in the Core assembly.
