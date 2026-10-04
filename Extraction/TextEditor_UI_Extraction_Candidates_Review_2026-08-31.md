# TextEditor UI Extraction Candidates - Review and Extensions

Date: 2026-08-31
Scope: Independent verification of `TextEditor_UI_Extraction_Candidates.md` against current source in Tomb-Editor and the freshly indexed `Nickelony.TextEditor.*` packages in `C:\Users\Nicke\source\repos\LanguageServer` (4,976 graph nodes), plus new extraction candidates found in the remaining `TombLib.Scripting.*` libraries and `TombIDE.ScriptingStudio`.
Companion: `ScriptingLibraries_Extraction_Audit_2026-08-31.md` (salvaged subagent report covering ClassicScript/GameFlow/Lua/TRX).
Method: MCP graph discovery (search_graph / get_code_snippet / query_graph) + targeted raw reads of every controlling type and all four LanguageServer package `.csproj` files. No source was modified.

## Status summary (TL;DR)

- The original document's **Tier 1 core is verified** and mostly correct: TextMate infra, `TextDocumentSnapshot`, `SynchronousRequestAdapter`, `TextDefinitionTriggerController` (with one correction), completion generic subset, `MarkupTextNormalizer`, and the hover/signature controllers are all confirmed portable.
- **One cross-cutting omission**: nearly every controller embeds NLog (`LogManager.GetCurrentClassLogger()`). The document's four-layer table calls controllers "already hook-driven" and clean to move, but moving them as-is drags NLog into packages that are currently dependency-free. Every controller extraction needs a failure-callback (or no-log) seam. This applies to `TextHoverController`, `TextSignatureHelpController`, `TextCompletionController`, `TextDefinitionTriggerController`, `ErrorDetectionWorker`, `TextDiagnosticsCoordinator`, and `MarkdownToolTipRenderer`.
- **One package-topology correction**: `Nickelony.TextEditor.AvalonEdit` references only `Core` + AvalonEdit — it does **not** reference `IntelliSense`. The controllers depend on IntelliSense types (`TextHoverInfo`, `TextSignatureHelpInfo`, `TextEditorDiagnostic`, ...), so they cannot land directly in `AvalonEdit`. They need a new leaf package `Nickelony.TextEditor.AvalonEdit.IntelliSense` (AvalonEdit + IntelliSense), or AvalonEdit must gain an IntelliSense reference.
- **New findings outside `.UI`** (not in the original document): `EditorNavigationHistoryService` (pure `System`, fully generic), `FileReloadCoordinator` (already built on Workspace contracts), `FindReplaceService` regex core, `TextEditorWorkspaceProjection` (the missing AvalonEdit<->Workspace adapter — the strongest structural find), and a command/shortcut catalog (medium priority).
- **MdXaml analysis verified**: `MdXaml 1.27.0` is pinned, no Markdig anywhere; the workaround claims (fence placeholder round-trip, `Tag == "CodeSpan"` post-scan, scheme-gated hyperlinks, try/catch fallback) are all present in `MarkdownToolTipRenderer.cs`. The Markdig-based renderer recommendation is sound and belongs in a new WPF/Markdown package, not in AvalonEdit proper.

## Part A - Verification of the original document's claims

Verdicts: CONFIRMED / CORRECTED / REJECTED / PARTIAL.

### A.1 Tier 1

#### 1.1 TextMate highlighting infrastructure - CONFIRMED, move

All five files verified generic: `TextMateColorizingTransformer` (AvalonEdit `Rendering`/`Document` + TextMateSharp), `TextMateDocumentLineList`, `TextMateHighlightingStyle` (WPF only), `TextMateTokenTheme` (System only), `TextMateThemeStyleResolver` (only host dep is `TombLib.WPF.BrushHelpers`; the package already owns `Infrastructure/BrushHelpers.cs`). The theme is an input (`TextMateTokenTheme`), no TombIDE concepts. Lua-specific files (`LuaTextMateSyntaxHighlighting`, `LuaFallbackHighlightingLoader`, `LuaBuiltInTextMateThemeDefaults`, `HighlightingObject`) correctly stay.

**Refinement**: destination should be a dedicated `Nickelony.TextEditor.AvalonEdit.TextMate` package (AvalonEdit + TextMateSharp + TextMateSharp.Grammars). Do not fold into `AvalonEdit` proper, which today carries only the AvalonEdit dependency and should stay lean. This matches the document's "or a separate TextMate package".

#### 1.2 `TextDocumentSnapshot` - CONFIRMED, move

Verified: implements `Core.Text.ITextSnapshot` over AvalonEdit `TextDocument`, deps are AvalonEdit + Core only (`StringTextSnapshot`). Zero opinion. Destination `Nickelony.TextEditor.AvalonEdit.Documents` (next to `TextSegmentFactory`) is correct. Note: inside the package the namespace `TextEditor` shadows the AvalonEdit `TextEditor` type — fully qualify `ICSharpCode.AvalonEdit.TextEditor` (document already notes this).

#### 1.3 `SynchronousRequestAdapter` - CONFIRMED, move

Verified pure `System` static helper. Destination `Core.Infrastructure` (next to `RequestTokenSource`) is correct.

#### 1.4 `TextDiagnosticToolTipService` - CONFIRMED (do NOT move)

Verified: message-formatting policy (`"Error:\n"` prefix, severity-label detection), `liveErrorUnderlining`, `allowLineFallback`, min-severity selection. Personalized. Agree with the document's "skip".

#### 1.5 `TextDefinitionTriggerController` - CORRECTED (move, but NLog)

The document says "Already fully generic ... Clean move." **Corrected**: the class is behaviorally generic (`FrameworkElement` owner + two `Func` hooks) but hard-codes NLog (`LogManager.GetCurrentClassLogger()` + `Log.Warn` in `TryNavigateAsync`). It is `public` and has tests. To move:
- Add an `Action<Exception>? handleFailure = null` hook (matching the hover/signature controllers' existing pattern) and drop NLog, or
- Remove the try/catch and let a boundary adapter own it.

Destination `AvalonEdit.Navigation` is correct once the NLog seam is added.

#### 1.6 Completion plumbing - CONFIRMED (split), one refinement

Verified generic subset: `CompletionWindowHost` (AvalonEdit only), `CompletionWindowCoordinator` (brushes injected via ctor — confirmed generic), `CompletionWindowToolTipAccess` (reflection accessor), `EditorCompletionTriggerHelper` (pure heuristics — note it takes WPF `ModifierKeys`, so it belongs in a WPF-capable package or needs a `bool` instead of `ModifierKeys`), `ITextCompletionProvider`/`TextCompletionContext`/`TextCompletionFilter`/`TextCompletionSessionDecision` (IntelliSense + Core only). Skin (`TextCompletionWindowStyle`, `CompletionData` hard-coded palette) correctly stays.

**Refinement**: `ITextCompletionProvider`/`TextCompletionContext`/`TextCompletionTrigger`/`TextCompletionFilter`/`TextCompletionSessionDecision` belong in **`IntelliSense.Completion`** (dependency-free), and the window lifecycle trio belongs in the **`AvalonEdit.IntelliSense`** leaf (they need both AvalonEdit and IntelliSense types). The original document lumps them all under "AvalonEdit.Completion" — the split is fine but the destinations differ.

#### 1.7 Workspace edit application - CONFIRMED "sensible but not quite"

Verified: `TextWorkspaceEditApplier` ctor takes `ITextEditorHost` (`.UI` seam returning `TextEditorBase`), and calls host `ExecutePreservingSelection`, `SynchronizeOpenEditors` (multi-editor sync), `RunContentChangedWorker()`. The cheap portable parts are confirmed: `TextWorkspaceEditApplicationResult` (pure data + statuses), `TextWorkspaceEditTransaction`/`TextWorkspaceDocumentChange` (pure data, with a spurious `[SupportedOSPlatform("windows")]` that should be dropped on extraction), `TextEditInputAdapter` (`internal`, maps LSP `TextEdit` -> Core `TextEditInput`/`TextRange` — pure, move to Core).

**Addition**: the `Nickelony.TextEditor.Workspace` package already owns the exact "content changed" machinery this needs — `WorkspaceDocumentReplaceRequest`, `WorkspaceDocumentMutationResult`, `WorkspaceDocumentBridge`, `WorkspaceDocumentLifecycleContracts`. The applier core (preflight -> apply -> verify -> partial results) can be rebuilt on those contracts instead of `.UI`'s `ITextEditorHost`, with an AvalonEdit adapter in the `AvalonEdit.IntelliSense`/`AvalonEdit` leaf. That gives the "workspace-edit slice" a concrete destination: transaction/applier core in **Workspace**, editor adapter in **AvalonEdit**.

#### 1.8 Misc helpers - CONFIRMED (split)

`MarkupTextNormalizer` verified pure `System` (only `System`, `System.Collections.Generic`, `System.Linq`). Move to Core. `ContentChangedWorker` correctly stays (TombIDE `.backup` sidecar feature).

### A.2 Tier 2

#### 2.1 `TextCompletionController` - CONFIRMED, needs editor seam (plus NLog)

Verified: ctor takes `TextEditorBase` directly; embeds NLog; uses `DispatcherTimer` (WPF); `TextCompletionControllerOptions` is a pure record; hooks (`applyPresentationState`, `configureWindow`, `handleRequestFailure`) already exist. Retarget to `ICSharpCode.AvalonEdit.TextEditor` or an `ITextEditorFeatureHost`, drop NLog (the `handleRequestFailure` hook already exists), land in the `AvalonEdit.IntelliSense` leaf.

#### 2.2 `TextHoverController` - CONFIRMED (strongest win), plus NLog + placement nuance

Verified: deps are `FrameworkElement` + `Func` hooks + Core `RequestTokenSource` + IntelliSense `TextHoverRequestState`/`TextHoverInfo`/`TextEditorDiagnostic` + `TextHoverPresentationState` (verified pure IntelliSense data). **But** it embeds NLog. Add a failure hook or drop logging. `HoverControllerFactory` correctly stays (skin).

**Placement nuance the document misses**: `TextHoverController` has **no AvalonEdit dependency at all** — only WPF `FrameworkElement`/`DispatcherTimer`. It would serve any WPF host, not just AvalonEdit. Options: (a) `AvalonEdit.IntelliSense` leaf (simplest, matches document), or (b) a WPF-neutral package with the timer abstracted. Recommend (a) for now; note (b) as future.

#### 2.3 `TextSignatureHelpController` - CONFIRMED, same shape

Verified: `Func` hooks + `DispatcherTimer` + Core `RequestTokenSource` + IntelliSense types + `TextSignatureHelpPresentationState` (verified pure IntelliSense data). No AvalonEdit dependency. Embeds NLog. Same placement and NLog treatment as hover. `TextSignatureHelpPopupPresenter` correctly stays (chrome). `ISyntaxPreviewSource` confirmed clean (IntelliSense only) — it can move with the slice.

#### 2.4 `TextWorkspaceEditApplier` - CONFIRMED "sensible but not quite" (see A.1.7)

#### 2.5 `TextDefinitionNavigationService` - CONFIRMED (fold into 1.5 or skip)

Verified `internal`, rides `TextEditorBase` conveniences. Agree.

#### 2.6 `TextDiagnosticsCoordinator` + `ErrorDetectionWorker` - CONFIRMED (do NOT extract)

Verified: `ErrorDetectionWorker` ctor takes `Version engineVersion` and a `Func<bool>? suppressedProvider`; `TextDiagnosticsCoordinator` ctor takes `TextEditorBase`, `Version`, and wires `EditorProcessingMode.Suppressed`, `SessionGeneration`, `FilePath`, `SetDiagnostics`. The doc's "extract a generic `CoalescingWorker` primitive" suggestion is right and remains a separate effort. Both also embed NLog (which reinforces keeping them host-side).

#### 2.7 `TextEditorFormattingService` - CONFIRMED "sensible but not quite"

Verified: `FormatDocument(TextEditorBase, ITextDocumentFormatter, bool trimOnly)` uses `.UI` `StringExtensions.TrimTrailingWhitespaceOnLines()`, `editor.SelectAll()/SelectedText`, `ResetSelectionAt`/`ResetSelection`, scroll preservation. Retargeting to plain `ICSharpCode.AvalonEdit.TextEditor` is straightforward. **Refinement**: the `trimOnly` path should reuse Core's existing `TrimTrailingWhitespaceFormatter` instead of `.UI`'s `StringExtensions` (that's exactly the kind of host opinion the document says to avoid). Optional/low priority: agree.

#### 2.8 `TextWorkspaceEditSelectionState` - CONFIRMED

Verified ctor: `(string filePath, TextEditorBase editor, int selectionStart, int selectionEnd, int caretOffset)` — stores `TextEditorBase`. Generic form is the pure record + `Capture(TextEditor)` factory. Note it is **load-bearing for `TextEditorWorkspaceProjection`** (which calls `Capture`/`RestoreSelectionState`) — see C.4. Part of the workspace-edit slice.

### A.3 MdXaml findings - CONFIRMED, one destination refinement

Verified: `MdXaml 1.27.0` pinned in `TombLib.Scripting.UI.csproj`; no Markdig reference anywhere in the solution's scripting chain. `MarkdownToolTipRenderer` contains all four workarounds the document lists (fence placeholder regex round-trip, `Tag == "CodeSpan"` post-scan, scheme-gated hyperlinks, try/catch plain-text fallback), plus hard-coded palette/font constants and NLog. `MarkupTextNormalizer` is confirmed NOT an MdXaml workaround (serves plain-text paths; stays regardless).

**Refinement**: the Markdig-based replacement renderer should live in a new **WPF/Markdown package** (e.g. `Nickelony.TextEditor.AvalonEdit.Markdown` or a generic `Nickelony.WPF.Markdown`), not in `AvalonEdit` proper — AvalonEdit currently has a single dependency and a Markdig+MdXaml-replacement would pull WPF-markdown concerns into the editor bridge. The doc's "one new renderer file ~600-1000 lines + tests + csproj swap + deleting placeholder/tag-scan machinery" is a fair estimate. The `MarkdownToolTipRendererTests` should be preserved as the conformance suite.

## Part B - Cross-cutting findings the original document missed

### B.1 NLog is in nearly every controller

Confirmed present in: `TextHoverController`, `TextSignatureHelpController`, `TextCompletionController`, `TextDefinitionTriggerController`, `ErrorDetectionWorker`, `TextDiagnosticsCoordinator`, `MarkdownToolTipRenderer`. None of the `Nickelony.TextEditor.*` packages reference NLog (Core/IntelliSense/Workspace are dependency-free; AvalonEdit has only AvalonEdit). Extraction policy: controllers that already expose a `handleRequestFailure` hook should drop the logger and route through it; `TextDefinitionTriggerController` needs a new hook. Do not add NLog to the packages.

### B.2 `AvalonEdit` does not reference `IntelliSense` -> new leaf package

Verified from `Nickelony.TextEditor.AvalonEdit.csproj`: only `Core` + AvalonEdit. IntelliSense types (`TextHoverInfo`, `TextHoverRequestState`, `TextSignatureHelpInfo`, `TextEditorDiagnostic`, `TextCompletionItem`, ...) are consumed by the controllers. Therefore:

```
Nickelony.TextEditor.Core          (dependency-free)
Nickelony.TextEditor.IntelliSense  (-> Core)
Nickelony.TextEditor.Workspace     (-> Core, WPF-free)
Nickelony.TextEditor.AvalonEdit    (-> Core + AvalonEdit)
Nickelony.TextEditor.AvalonEdit.IntelliSense   (NEW: -> AvalonEdit + IntelliSense)   <- controllers, presentation states, completion window plumbing, semantic-token renderer
Nickelony.TextEditor.AvalonEdit.TextMate       (NEW: -> AvalonEdit + TextMateSharp)  <- TextMate infra
Nickelony.TextEditor.AvalonEdit.Markdown (NEW: -> AvalonEdit + Markdig + WPF)        <- MarkdownToolTipRenderer replacement
```

This also matches the salvaged Scripting-libraries audit, which independently reached the same "AvalonEdit.IntelliSense leaf" conclusion.

### B.3 A public-API/test prerequisite

The packages build with `WarningsAsErrors CS1591;RS0016;RS0017` (XML docs required on public API). There is no `Nickelony.TextEditor.IntelliSense.Tests` project today — it should be created before new public IntelliSense contracts (the salvaged report flags this too). Extraction checklist per package remains: build -> test -> `dotnet pack` -> clear `~\.nuget\packages\...` -> rebuild consumers; bump shared `VersionSuffix` and repack the whole family together (NU1605).

## Part C - New candidates from TombIDE.ScriptingStudio (not in the original document)

Each entry: file, evidence, why generic, destination, seam, effort.

### C.1 `EditorNavigationHistoryService` + `EditorNavigationLocation` - STRONG, cheapest win

- Files: `TombIDE/TombIDE.ScriptingStudio/Navigation/EditorNavigationHistoryService.cs`, `EditorNavigationLocation.cs`.
- Evidence: `internal`; pure `System` (stacks, `IDisposable` suppression scope). Back/forward stacks, `CanNavigateBack/Forward`, meaningful-change heuristics (min caret/selection distance), distinct-push dedup, programmatic-jump recording, `SuppressRecording()`.
- Why generic: back/forward navigation history with suppression is a standard IDE feature (VS Code, Rider, IntelliJ).
- Destination: **Core** (it is editor-agnostic: `FilePath` + offsets) — a `NavigationHistory<TLocation>` primitive.
- Seam: make public; generalize `EditorNavigationLocation` record into the package (or accept a location type + equivalence predicate). No other deps.
- Effort/risk: low; port the existing tests (`EditorNavigationHistoryServiceTests` if present in `Tests/TombEditor.Tests`).

### C.2 `FileReloadCoordinator` - STRONG, already on Workspace contracts

- File: `TombIDE/TombIDE.ScriptingStudio/Editors/FileReloadCoordinator.cs`.
- Evidence: `internal`; consumes `Nickelony.TextEditor.Workspace.Documents` types directly (`WorkspaceDocumentReloadResult`, `WorkspaceDocumentReloadStatus`, `WorkspaceDocumentConflictResolutionResult`, `WorkspaceDocumentConflictResolutionStatus`). Queue + reentrancy guard + prompt/resolve/report hooks.
- Why generic: external file-change reload with conflict resolution is core IDE behavior, and the data contracts already live in the Workspace package — this is orchestration code sitting in the wrong project.
- Destination: **Workspace** package (WPF-free).
- Seam: the only non-generic bit is `Func<string, DialogResult>` (WinForms). Replace with a host-neutral result type (bool/enum) or keep a `Func<string, TPromptResult>` and let the host map it.
- Effort/risk: low-medium; the Workspace package has `WorkspaceDocumentLifecycleContracts` (reload/conflict) so the destination is natural.

### C.3 `FindReplaceService` regex core - MEDIUM, split

- File: `TombIDE/TombIDE.ScriptingStudio/FindAndReplace/FindReplaceService.cs`.
- Evidence: `public`; doc comment says "Pure text-level find and replace operations with no UI dependencies." Regex core (`BuildPattern`, `BuildRegexOptions`, `CountMatches`, `FindAllMatches`, `GetMatchesFromSection`, `GetLastMatch`/`GetFirstMatch`, `GetAbsoluteMatchOffset`, `ReplaceAll`) is pure `System.Text.RegularExpressions`. One method, `BuildFindReplaceSource`, takes `TextEditorBase` (AvalonEdit) and maps matches to lines.
- Why generic: find/replace with next/previous/whole-word/regex semantics is universal.
- Destination: **Core** (regex core); keep `BuildFindReplaceSource` host-side or as an AvalonEdit extension using `TextDocumentExtensions`.
- Seam: none for the core; move the `FindingOrder`/`FindReplaceSource`/`FindReplaceItem` data with it.
- Effort/risk: low-medium; moderate value (small API).

### C.4 `TextEditorWorkspaceProjection` - STRONG structural find (the editor seam, concretized)

- File: `TombIDE/TombIDE.ScriptingStudio/Workspace/TextEditorWorkspaceProjection.cs`.
- Evidence: `internal`; implements `Nickelony.TextEditor.Workspace.Projections.IWorkspaceDocumentProjection` + `Core.ITextEditTargetVersion` over a `TextEditorBase`. Full lifecycle: attach/refresh/discard/identity/publish/delete-barrier/detach, publish-requested events, selection preservation via `TextWorkspaceEditSelectionState`.
- Why generic: this IS the missing AvalonEdit<->Workspace projection adapter. The Workspace package owns the projection contracts; this class proves the pattern works but is trapped behind `TextEditorBase` (`.UI`).
- Destination: **AvalonEdit** package (or `AvalonEdit.IntelliSense` if it needs IntelliSense types).
- Seam: the crux from the original document's Tier 2 — retarget `TextEditorBase` to `ICSharpCode.AvalonEdit.TextEditor`, and move the `TextEditorBase` helpers it calls (`ApplyWorkspaceContent`, `ApplyWorkspaceBaseline`, `SetWorkspacePersistedContent`, `RunContentChangedWorker`, `WorkspaceEditTarget`) into package-owned AvalonEdit extensions. `TextWorkspaceEditSelectionState` (A.2.8) moves with it.
- Effort/risk: medium-high (this is the biggest single refactor), but it delivers "workspace document authority + projections" to any AvalonEdit host. Do this as part of the workspace-edit slice (1.7 + 2.4 + 2.8).

> **STATUS (2026-09-01): SUPERSEDED by the follow-up execution plan** -
> `TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md` (Phases 1-2).
> The projection adapter and its host contract did NOT ship in a package. They
> were moved into `TombIDE.ScriptingStudio` as internal host adapter code
> (`TextEditorWorkspaceProjection`, internal `IAvalonEditWorkspaceProjectionHost`),
> so base `Nickelony.IDE.AvalonEdit` has no Workspace dependency. The neutral
> `TextWorkspaceEditSelectionState` stayed in base AvalonEdit (namespace
> `Editing`).

### C.5 Command/shortcut catalog - MEDIUM (optional)

- Files: `TombIDE/TombIDE.ScriptingStudio/Shortcuts/StudioCommandDescriptor.cs`, `StudioCommandCatalog.cs`, `ShortcutKey.cs`, `ShortcutOverrideSettings.cs`, `ShortcutValidationResult.cs`, `ShortcutBindingService.cs`.
- Evidence: `StudioCommandDescriptor` (verified: immutable, serialized id, default bindings, remappable, host-reserved) and `StudioCommandCatalog` (dedup + lookup) are pure data/logic; `ShortcutBindingService` wires catalog + overrides + persistence via `Func<ShortcutOverrideCollection, bool> saveOverrides`.
- Why generic: command catalog + remappable shortcuts + override persistence is a standard IDE feature.
- Destination: new `Nickelony.TextEditor.Commands` package (or fold into Core if kept dependency-free).
- Seam: `UICommand` enum (TombIDE) must become a string command id; the DarkUI/WPF binding layer stays host-side.
- Effort/risk: medium; lower priority than C.1-C.4.

### C.6 Rejected from ScriptingStudio

- `PaneCatalog`, `PaneVisibilityStateService`, `StudioDockLayoutPersistenceService`, `StudioDockPane`, `StudioPaneContribution` — AvalonDock/DarkUI host chrome.
- `StudioSilentActionService`/`EditorViewLease` — the lease + silent-save workflow is generic in spirit, but its hooks (`IEditorDocumentController`, `IScriptingHostOperations`, `IEditorViewHost`) are TombIDE interfaces. Revisit only after C.4 lands (it would then compose Workspace `OpenReservation`/`OperationRegistration`/`DestinationReservation` + the AvalonEdit projection). Low priority.
- `DocumentOutlineNodesProviderFactory` — pure instantiation of language providers; the generic layer is the document-symbol contracts (see companion report, candidate 7).
- `Workbench*`, `ToolStrips/*`, `FileExplorer*`, `StatusBar*`, `MenuService`, `ToolBarService`, `RootShell*` — workbench/shell chrome.

## Part D - New candidates from Scripting libraries

See `ScriptingLibraries_Extraction_Audit_2026-08-31.md` for the full salvaged audit. Summary of its recommendations:

1. Completion contracts + `CompletionSessionKernel` -> `IntelliSense.Completion` (removes 3 parallel coordinators).
2. Caret token-span (`TryGetContainingSpan`) -> extend Core `IdentifierHelper` (4 duplicate implementations).
3. `SupersedingRequestSource` -> extend Core `RequestTokenSource` (Lua definition navigation + stale-result pattern).
4. Semantic-token contracts -> `IntelliSense`; `SemanticTokensColorizer` -> `AvalonEdit.IntelliSense` leaf.
5. `IncrementalLineStateCache<TState>` + indentation result contracts -> Core; `PolicyIndentationStrategy` -> AvalonEdit.
6. `Nickelony.TextEditor.JsonSchema` (isolated package; keeps Newtonsoft out of Core/IntelliSense).
7. Document-symbol contracts (`TextDocumentSymbol`, `ITextDocumentSymbolProvider`) -> `IntelliSense`.
8. `IProcessRunner` -> `Nickelony.TextEditor.Tooling` (or `Nickelony.Tooling.Processes`).
9. `RegexHighlightingDefinition` + `ThemeCatalog<TTheme>` -> AvalonEdit/Core.

These are consistent with everything verified in this review (the completion/IntelliSense and semantic-token findings line up exactly with the `AvalonEdit.IntelliSense` leaf conclusion in B.2).

## Part E - Recommended destination map and execution order

### Destination map (verified against csproj dependency direction)

| Candidate | Destination |
|---|---|
| TextMate infra (1.1) | NEW `AvalonEdit.TextMate` |
| `TextDocumentSnapshot` (1.2) | `AvalonEdit.Documents` |
| `SynchronousRequestAdapter` (1.3) | `Core.Infrastructure` |
| `TextDefinitionTriggerController` (1.5, +NLog seam) | `AvalonEdit.Navigation` |
| Completion data contracts (1.6) | `IntelliSense.Completion` |
| Completion window plumbing (1.6) | NEW `AvalonEdit.IntelliSense` |
| `MarkupTextNormalizer` (1.8) | `Core` |
| `TextEditInputAdapter` / transaction data (1.7) | `Core` (or Workspace for the applier core) |
| `TextHoverController` + state (2.2, +NLog seam) | NEW `AvalonEdit.IntelliSense` |
| `TextSignatureHelpController` + state (2.3, +NLog seam) | NEW `AvalonEdit.IntelliSense` |
| `TextCompletionController` (2.1, editor seam + NLog) | NEW `AvalonEdit.IntelliSense` |
| Workspace-edit slice (1.7/2.4/2.8) | Workspace (core) + AvalonEdit (adapter) |
| `TextEditorFormattingService` (2.7, retarget + trim via Core formatter) | `AvalonEdit.Editing` |
| `TextEditorWorkspaceProjection` (C.4) | AvalonEdit (after editor seam) - SUPERSEDED 2026-09-01: host bridge in ScriptingStudio, see C.4 STATUS |
| `EditorNavigationHistoryService` (C.1) | Core |
| `FileReloadCoordinator` (C.2, +neutral prompt seam) | Workspace |
| `FindReplaceService` regex core (C.3) | Core |
| Command/shortcut catalog (C.5) | NEW `Commands` (optional) |
| `MarkdownToolTipRenderer` replacement (A.3) | NEW `AvalonEdit.Markdown` |
| Scripting-libraries candidates (Part D) | per companion report |

### Execution order

1. **Low-risk plumbing** (no seams): `SynchronousRequestAdapter` (Core), `MarkupTextNormalizer` (Core), `TextDocumentSnapshot` (AvalonEdit.Documents), `EditorNavigationHistoryService` (Core), `FindReplaceService` regex core (Core).
2. **TextMate package**: 1.1 as `AvalonEdit.TextMate` (self-contained, no IntelliSense dep).
3. **IntelliSense contracts first**: create `Nickelony.TextEditor.IntelliSense.Tests`; add completion contracts/kernel, document-symbol contracts, semantic-token contracts.
4. **`AvalonEdit.IntelliSense` leaf**: hover + signature controllers (with NLog removal), completion controller (after editor seam), completion window plumbing, `SemanticTokensColorizer`, presentation-state records.
5. **Workspace slice**: `FileReloadCoordinator` (Workspace), then the workspace-edit applier core rebuilt on Workspace mutation contracts, then `TextEditorWorkspaceProjection` + `TextWorkspaceEditSelectionState` (editor seam: `TextEditorBase` -> `ICSharpCode.AvalonEdit.TextEditor`). [STATUS 2026-09-01: the projection moved to a ScriptingStudio host bridge instead of a package - see C.4 STATUS; `TextWorkspaceEditSelectionState` stayed in base AvalonEdit `Editing`.].
6. **Markdown**: optional Markdig spike as `AvalonEdit.Markdown`, gated on whether tooltip theming actually hurts.
7. **Optional**: command/shortcut catalog, `IncrementalLineStateCache`, `ThemeCatalog`, JSON Schema + process tooling packages.

## Open decisions

- [ ] Confirm the editor seam shape in `AvalonEdit`: retarget controllers to `ICSharpCode.AvalonEdit.TextEditor` vs a small `ITextEditorFeatureHost` (unblocks 2.1, 2.2, 2.3, C.4).
- [x] Decide whether `TextHoverController`/`TextSignatureHelpController` deserve a WPF-neutral home (they have no AvalonEdit dep) or stay in the `AvalonEdit.IntelliSense` leaf. DECIDED 2026-08-31: stay in the leaf for cohesion.
- [x] NLog policy: confirm failure-callback-or-drop for every moved controller (no NLog into packages). DECIDED 2026-08-31: injected `ILogger?` (MEL.Abstractions), `handleRequestFailure` shims deleted, behavioral hooks kept.
- [x] Whether to create `AvalonEdit.IntelliSense` as a real package vs adding an IntelliSense reference to AvalonEdit (the leaf keeps AvalonEdit consumers from pulling IntelliSense unless needed). DECIDED 2026-08-31: real leaf package.
- [x] Markdig spike decision (defer unless tooltip theming/`CodeSpan` fragility hurts). TAKEN 2026-08-31 (Gate 15-A): `AvalonEdit.Markdown` package; MdXaml dropped.
- [x] Deferred from the original doc: the stale `RawStringProbe` entry in `Tomb Editor.sln` (MSB3202 on full-solution build - build consumer projects individually). RESOLVED 2026-08-31 (Phase 16): entry removed, full solution now builds 0 errors.

## Verification notes (recurring conventions)

- Public API additions need XML docs (`WarningsAsErrors CS1591;RS0016;RS0017`).
- Every package change: build -> test -> `dotnet pack` -> clear `~\.nuget\packages\...` -> rebuild consumers. Bumping shared `VersionSuffix` requires repacking the whole family together (NU1605).
- Stale WPF `obj` folders cause BG1002/CS2001 - run `dotnet build-server shutdown` and build the WPF project itself first.
- New files: tabs indentation, CRLF line endings, ASCII characters, file-scoped namespaces.
- The `Nickelony.TextEditor.AvalonEdit.*` namespace segment `TextEditor` shadows the AvalonEdit `TextEditor` type inside the package - fully qualify `ICSharpCode.AvalonEdit.TextEditor` in package/test files.

## Phase 16 shipment record (appended 2026-08-31)

Every open decision above was resolved and executed across the 16-phase plan
(`Unified_TextEditor_Extraction_Plan_2026-08-31.md`): editor seam = plain `ICSharpCode.AvalonEdit.TextEditor`;
controllers retargeted into the `AvalonEdit.IntelliSense` leaf (WPF-neutral hover/signature controllers live there
for cohesion); NLog policy = injected `ILogger?` (MEL.Abstractions); `AvalonEdit.IntelliSense` is a real leaf
package; Markdig spike = taken as `AvalonEdit.Markdown` (MdXaml dropped); the stale `RawStringProbe` entry was
removed from `Tomb Editor.sln` (Phase 16) - full solution now builds with 0 errors. See the plan's Phase 16
verification note for the consolidated test/build results at preview.23.

Intentionally left host-side: host orchestration and WPF views, `TextEditorStatusPresentation` (kept - zero `.UI`
deps), `TextDocumentFormatterProvider`/`TextEditInputAdapter` (LanguageServer.Abstractions-dependent),
`StockLevelNameWriter`, Lua TextMate/fallback highlighting, and the `MarkdownToolTipRenderer` shim.
