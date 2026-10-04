# TextEditor UI Extraction Candidates

Date: 2026-08-31
Scope: `TombLib.Scripting.UI` (Tomb-Editor) -> `Nickelony.TextEditor.*` (LanguageServer) extraction candidates, re-evaluated against a generic-IDE API goal.
Origin: Follow-up to `TextEditor_Architecture_Improvement_Plan.md` (Phases 8-9 extracted editing, comments, bookmarks, diagnostics rendering, and change markers). This document records the full re-evaluation of what is left in `.UI`, what is genuinely generic, what is TombIDE-opinionated, and what the recommended execution order is.

## Status summary (TL;DR)

- Confirmed for extraction (cheap, high value): TextMate infrastructure (1.1), `TextDocumentSnapshot` (1.2), `SynchronousRequestAdapter` (1.3), `TextDefinitionTriggerController` (1.5), the generic completion plumbing subset (1.6), the workspace-edit data types + `MarkupTextNormalizer` (1.7/1.8 partial), and the hover + signature controllers (2.2, 2.3).
- Needs the editor-seam design decision first: `TextCompletionController` (2.1), then the workspace-edit slice (1.7 applier + 2.4 + 2.8).
- Rejected / stays in `.UI`: `TextDiagnosticToolTipService` (1.4), the completion chrome (1.6 partial), `ContentChangedWorker` (1.8), `TextDefinitionNavigationService` (2.5, fold into 1.5), diagnostics worker + coordinator (2.6), `TextEditorFormattingService` (2.7, optional).
- Separate finding: `MarkupTextNormalizer` is NOT an MdXaml workaround; the real MdXaml workarounds live in `MarkdownToolTipRenderer`. Writing our own MdXaml is feasible only by keeping a mature parser (Markdig) and owning a small AST->FlowDocument emitter (~500-1000 lines), not by writing a parser.

## The four-layer framework

Reading the actual `.UI` implementations, the code separates into four layers. Almost every "is this generic or TombIDE-personalized?" question resolves to "which layer does it live in?"

| Layer | What it is | Examples | Generic? |
|---|---|---|---|
| Feature controllers ("the brain") | Request coordination: debounce, cancellation, invalidation, coalescing, single-flight | `TextHoverController`, `TextSignatureHelpController`, `TextCompletionController`, `TextDefinitionTriggerController`, `ErrorDetectionWorker` | Yes - already hook-driven |
| State/request contracts ("the data") | Pure records describing requests and presentation state | `TextHoverRequestState` (already in IntelliSense), `TextHoverPresentationState`, `TextSignatureHelpPresentationState`, `TextCompletionPresentationState`, `TextEditorRequestIdentity`/`Outcome` | Yes - pure data over package types |
| Presentation chrome ("the skin") | Tooltip/popup/window visuals: colors, layout, MdXaml, item templates | `HoverControllerFactory`, `TextSignatureHelpPopupPresenter`, `TextCompletionWindowStyle`, `CompletionData` palette constants, `MarkdownToolTipRenderer`, `EditorToolTipPresenter`, `PopupShell` | No - TombIDE visual identity |
| Host container ("the container") | The editor and host seams | `TextEditorBase`, `ITextEditorHost`, `IEditorControl`, `TextEditorViewService` | No - TombIDE-specific |

Key finding: the controllers are already written generically (they take `Func<>` hooks for everything: `showXToolTip`, `applyPresentationState`, `configureWindow`, request callbacks). What makes them look TombIDE-specific is (a) they are typed against `TextEditorBase` instead of a package type, and (b) the factories/presenters wrapping them hard-code the palette. The chrome SHOULD stay host-side; the controllers and state records should move.

## Tier 1 re-evaluation

### 1.1 TextMate highlighting infrastructure - AGREE, move

Files in `TombLib.Scripting.UI/Highlighting/`:
- `TextMateColorizingTransformer.cs` - AvalonEdit `Rendering`/`Document` + TextMateSharp only. Fully generic.
- `TextMateDocumentLineList.cs` - AvalonEdit + `Nickelony.TextEditor.AvalonEdit.Documents` + TextMateSharp. Generic.
- `TextMateHighlightingStyle.cs` - WPF only. Generic.
- `TextMateTokenTheme.cs` - `System` only. Generic.
- `TextMateThemeStyleResolver.cs` - only host dep is `TombLib.WPF.BrushHelpers` (static: freeze + decorations); the package already owns `Infrastructure.BrushHelpers`, so this is a one-line swap. Generic.

The theme is INPUT (`TextMateTokenTheme`), not a hard-coded TombIDE palette. Zero TombIDE concepts (no engine version, no persistence).

Target: new `Nickelony.TextEditor.AvalonEdit.TextMate` slice (or a separate TextMate package).

Stays in `.UI` (Lua-specific): `LuaTextMateSyntaxHighlighting.cs`, `LuaFallbackHighlightingLoader.cs`, `LuaBuiltInTextMateThemeDefaults.cs`, `HighlightingObject.cs`.

### 1.2 `Text/TextDocumentSnapshot.cs` - AGREE, move

Implements `Core.Text.ITextSnapshot` over an AvalonEdit `TextDocument`. Deps: AvalonEdit + Core.Text only. Zero opinion.

Target: `Nickelony.TextEditor.AvalonEdit.Documents` (next to `TextSegmentFactory`/`ClampOffset`).

### 1.3 `Threading/SynchronousRequestAdapter.cs` - AGREE, move

Pure `System`, public static helper (`Adapt<TResult>(Func<TResult>, CancellationToken)`). Zero opinion.

Target: `Nickelony.TextEditor.Core.Infrastructure` (next to `RequestTokenSource`).

### 1.4 `Diagnostics/TextDiagnosticToolTipService.cs` - DO NOT move (personalized)

Not a neutral hit-test. It embeds:
- message-formatting policy (`"Error:\n"` prefix, severity-label prefix detection in `FormatDiagnosticMessage`/`IsSeverityPrefixed`),
- `liveErrorUnderlining` gating (a TombIDE feature flag),
- `allowLineFallback` (TombIDE UX decision: fall back to whole-line on hover),
- min-severity selection + blank-line joining.

The only generic core is "find diagnostics at offset / intersecting a line" (~30 lines). If ever moved, strip it to a raw hit-test primitive in `AvalonEdit.Diagnostics` and keep the formatting/fallback policy in `.UI`. Value is marginal; skip.

### 1.5 `Navigation/TextDefinitionTriggerController.cs` - AGREE, move

Already fully generic: `FrameworkElement` owner + `Func<Point,int>` + `Func<int,CancellationToken,Task<bool>>` hooks. No `.UI` types. Clean move.

Target: `Nickelony.TextEditor.AvalonEdit.Navigation`.

### 1.6 Completion plumbing - split (only some is generic)

Generic (movable), in `TombLib.Scripting.UI/Completion/`:
- `CompletionWindowHost.cs` - window lifecycle (AvalonEdit only).
- `CompletionWindowCoordinator.cs` - brushes are INJECTED via ctor (already generic).
- `CompletionWindowToolTipAccess.cs` - AvalonEdit reflection accessor (generic).
- `EditorCompletionTriggerHelper.cs` - pure heuristics (System + Input only).
- `ITextCompletionProvider.cs`, `TextCompletionContext.cs`, `TextCompletionFilter.cs`, `TextCompletionSessionDecision.cs` - IntelliSense + Core only (generic).

Skin (stays in `.UI`):
- `TextCompletionWindowStyle.cs` - hard-coded item template + palette (pure skin).
- `CompletionData.cs` - has hooks (`getImage`/`canApplyItem`/`normalizeInsertion`) but hard-codes `TextEditorColorPalette.ToolTip*` brushes and `ToolTipDefaults` sizes as statics. Almost generic; brushes/sizes need to become parameters.

Target for the generic subset: `Nickelony.TextEditor.AvalonEdit.Completion`.

### 1.7 Workspace edit application - AGREE but flag the seams

Core (preflight -> apply -> verify -> partial results, transaction snapshots) is generic behavior over the already package-owned `ITextEditTarget`. Couplings that are TombIDE-specific:
- `ITextEditorHost` seam returns `.UI` `TextEditorBase`.
- `SynchronizeOpenEditors` (multi-editor sync - TombIDE concept).
- `RunContentChangedWorker()` invocation (backup worker - TombIDE feature).

The cheap clean part: `TextWorkspaceEditApplicationResult.cs`, `TextWorkspaceEditTransaction.cs`, `TextEditInputAdapter.cs` (pure data / protocol->Core mapping), and `ApplyOperations`. This is really a Tier-2-sized effort (host-seam redesign), not a one-file move.

### 1.8 Misc helpers - split

- `Rendering/MarkupTextNormalizer.cs` - genuinely generic (markdown fence stripping, pure `System`). Tiny, cheap, move. See the dedicated MdXaml section below.
- `Documents/ContentChangedWorker.cs` - TombIDE's `.backup` sidecar-file feature (FilePath, CreateBackupFiles, DeleteBackupFile, SetPersistedContent). The coalescing plumbing is generic but the feature policy is personalized. DO NOT move.

## Tier 2 re-evaluation

Unifying answer for 2.1/2.2/2.3: yes, they can be made generic - and they mostly already are. Their only `.UI` dependencies are (a) the presentation-state records (pure data over IntelliSense types) and (b) the editor type (`TextEditorBase`).

### 2.1 `Completion/TextCompletionController.cs` - yes, needs the editor seam

Takes `TextEditorBase` directly (for `ActiveCompletionWindow`, popup anchoring) plus `.UI.Resources`/`TombLib.WPF` touches. `TextCompletionControllerOptions` is already a pure record (sizing/timing), and it already takes `applyPresentationState`/`configureWindow`/`handleRequestFailure` hooks. To make generic: retarget to plain `ICSharpCode.AvalonEdit.TextEditor` (Phase 8 pattern) or introduce a small `ITextEditorFeatureHost` exposing what controllers need. This is the crux of Tier 2.

### 2.2 `Hover/TextHoverController.cs` - strongest win, cheap

Deps: `FrameworkElement` + Func hooks + `RequestTokenSource` (Core) + `TextHoverRequestState` (ALREADY in IntelliSense) + `TextHoverPresentationState` (pure data record). Move controller + presentation-state record to `AvalonEdit.Hover`. `HoverControllerFactory.cs` STAYS (that is the skin: palette + standard tooltip wiring).

### 2.3 `Signatures/TextSignatureHelpController.cs` - same shape as hover

Same story: move controller + `TextSignatureHelpPresentationState` to `AvalonEdit.Signatures`. `TextSignatureHelpPopupPresenter.cs` STAYS (popup chrome + palette). `Signatures/ISyntaxPreviewSource.cs` is already clean (IntelliSense only).

### 2.4 `Editing/TextWorkspaceEditApplier.cs` - "sensible but not quite"

Generic behavior, but the `ITextEditorHost` seam returns `.UI` `TextEditorBase`, and multi-editor-sync + content-changed-worker couplings are TombIDE behaviors. Becomes generic by redefining the seam around `ITextEditTarget` resolution + a "content changed" hook. Worth it long-term (it is THE "apply LSP workspace edits" service). Pair with 1.7 and 2.8 as one workspace-edit slice.

### 2.5 `Navigation/TextDefinitionNavigationService.cs` - fold into 1.5 or skip

Tiny, `internal`, rides `TextEditorBase` conveniences (`SelectLine`, `ScrollToLine`). The trigger controller (1.5) is the valuable half.

### 2.6 `Diagnostics/TextDiagnosticsCoordinator.cs` + `ErrorDetectionWorker.cs` - the MOST TombIDE-opinionated

`ErrorDetectionWorker` bakes in `Version engineVersion` (TombIDE game-engine concept). `TextDiagnosticsCoordinator` bakes in `EditorProcessingMode.Suppressed` semantics, `SessionGeneration`, `FilePath`, `SetDiagnostics`. The shared generic concept (single-flight, debounced, coalescing background worker) is the SAME pattern as `ContentChangedWorker`; extracting that skeleton is a refactor for modest gain. DO NOT extract (unless a generic `CoalescingWorker` primitive is ever extracted into Core and both rebuild on it - separate effort).

### 2.7 `Cleaning/TextEditorFormattingService.cs` - "sensible but not quite"

Genuinely generic behavior (format as one undo step, preserve caret line + scroll) but coupled to `TextEditorBase` helpers and `.UI.Extensions`. Retargeting to plain `TextEditor` is straightforward; any IDE wants it. Cheap-ish `AvalonEdit.Editing` candidate. The `trimOnly` path uses `.UI` `StringExtensions` - either keep that path in `.UI` or pass trim as a hook. Optional/low priority.

### 2.8 `Editing/TextWorkspaceEditSelectionState.cs` - "sensible but not quite"

Pure capture, except it stores a `TextEditorBase` reference (the `Editor` property). Generic form is a pure `(FilePath, SelectionStart, SelectionEnd, CaretOffset)` record + `Capture(TextEditor)` factory. Only makes sense as part of the 2.4/1.7 workspace-edit slice.

## Priority ranking / execution order

1. Do now (cheap, high value): TextMate (1.1), `TextDocumentSnapshot` (1.2), `SynchronousRequestAdapter` (1.3), `TextDefinitionTriggerController` (1.5), completion generic subset (1.6), `MarkupTextNormalizer` (1.8), and the hover + signature controllers (2.2, 2.3).
2. Do next (needs the editor-seam design decision): `TextCompletionController` (2.1), then the workspace-edit slice (1.7 + 2.4 + 2.8).
3. Defer/skip: 1.4 (policy-laden), `ContentChangedWorker` (1.8, backup feature), 2.6 (engine/suppression policy), 2.5 (fold into 1.5), 2.7 (small, optional).

## MarkupTextNormalizer and MdXaml findings

### Correcting the premise

`Rendering/MarkupTextNormalizer.cs` (`NormalizeForPlainText`) is NOT a fix for an MdXaml flaw. Its consumers:
- `TombLib.Scripting.Lua/SignatureHelp/LuaSignatureHelpController.cs` - signature documentation rendered as a plain `TextBlock` (no MdXaml anywhere in that path).
- `TombLib.Scripting.UI/Completion/CompletionData.cs` (line ~271) - description pre-cleaned, then rendered via MdXaml (`MarkdownToolTipRenderer.CreateContent`) if `IsDescriptionMarkdown`, else plain text.
- `Tests/TombLib.Tests/ToolTips/MarkupTextNormalizerTests.cs`.

Its job: make LSP doc text read cleanly as plain text - strip standalone ``` fence lines, keep inline backticks and code content, trim, normalize line endings. It would exist even if MdXaml were perfect.

### The real MdXaml workarounds (in `Rendering/MarkdownToolTipRenderer.cs`)

1. Fenced code blocks: extracted with a regex (`FencedCodeBlockPattern`), replaced by `__TOMBIDE_MD_CODE_BLOCK_n__` placeholders, fed to `Markdown.Transform()`, then post-scanned and swapped for a custom AvalonEdit-based code element (`CreateCodeBlockElement` - Lua highlighting, scrolling, max-height). A genuine round-trip hack around MdXaml's code-block output.
2. Inline code: post-scans for `Tag == "CodeSpan"` (an undocumented internal tagging convention of MdXaml) and replaces each with a custom bordered `InlineUIContainer` (`CreateInlineCodeContainer`).
3. Hyperlinks: re-themed + scheme-gated (`IsSupportedHyperlink`).
4. Whole-document theming + a `try/catch` -> plain-text fallback (`CreatePlainTextContent`).

### Scope of "our own MdXaml implementation"

Fact: MdXaml 1.27.0 is NOT built on a parser library. Its assembly references are all `System.*`/WPF/AvalonEdit/`MdXaml.Plugins` - no Markdig. It ships its own bespoke markdown parser. So "reimplement MdXaml" literally means writing your own markdown parser.

- Writing a parser from scratch: do NOT. Markdown is a spec rabbit hole (CommonMark): emphasis edge cases, list nesting, escaping, entity references, HTML blocks. A compliant parser is multi-thousand lines; a "good enough" subset is ~1500-3000 lines with an unbounded bug tail.
- The tractable path: keep a mature parser, replace only the WPF renderer. Drop MdXaml, reference Markdig (pure .NET, MIT, de-facto standard), walk its AST, emit a themed `FlowDocument`.
  - Emitter scope: ~500-1000 lines for the tooltip subset (paragraphs, inline text/emphasis/code/links, headings, lists, blockquotes, fenced code, thematic breaks; tables/images/HTML only if doc content actually uses them - verify against real Lua doc output first).
  - The workarounds get DELETED, not reproduced: the custom code-block element is emitted directly from the fenced-code AST node (no placeholder round-trip); inline code emits its styled container directly (no `CodeSpan` tag scanning); hyperlinks theme directly. Existing theming constants, fonts, and the `try/catch` plain-text fallback stay.
  - Dependency swap: `MdXaml` + `MdXaml.Plugins` + AvalonEdit chain -> one small `Markdig` reference (AvalonEdit stays anyway as a direct dependency).
- MdXaml is currently pinned as `MdXaml` 1.27.0 in `TombLib.Scripting.UI/TombLib.Scripting.UI.csproj`.

Verdict: a real, bounded work item (one new renderer file ~600-1000 lines + tests + csproj swap + deleting placeholder/tag-scan machinery). Not a weekend hack, not a mega-project. The cost is almost entirely in the parser, and you do not pay that if you use Markdig.

Recommendation: do the MdXaml replacement only if the workarounds actually hurt (theme mismatches, the fragile `Tag == "CodeSpan"` convention that can break on upgrades, the placeholder round-trip). If tooltips look fine today, leave it. If going ahead: prototype as a drop-in replacement of `MarkdownToolTipRenderer.CreateContent` using Markdig + the existing code-block element, preserve behavior byte-for-byte, and run `MarkdownToolTipRendererTests` against it.

`MarkupTextNormalizer` stays regardless - it serves the plain-text paths independent of MdXaml.

## Open decisions / follow-ups

- [x] Define the editor seam in `Nickelony.TextEditor.AvalonEdit` (retarget controllers to plain `ICSharpCode.AvalonEdit.TextEditor`). DECIDED 2026-08-31: plain TextEditor, no `ITextEditorFeatureHost`. Unblocks 2.1, 2.2, 2.3.
- [x] Optional: Markdig-based renderer spike for `MarkdownToolTipRenderer`. TAKEN 2026-08-31 (Gate 15-A): new `Nickelony.TextEditor.AvalonEdit.Markdown` package; MdXaml dropped.
- [x] Deferred (from `TextEditor_Architecture_Improvement_Plan.md`): the "Definition of done" sweep; the pre-existing stale `RawStringProbe` entry in `Tomb Editor.sln` (MSB3202 on full-solution build - build consumer projects individually). RESOLVED 2026-08-31 (Phase 16): entry removed, full solution now builds 0 errors.

## Verification notes (recurring conventions)

- Public API additions need XML docs (`WarningsAsErrors CS1591;RS0016;RS0017`).
- Every package change requires: build -> test -> `dotnet pack` -> clear `~\.nuget\packages\...` -> rebuild consumers. Bumping the shared `VersionSuffix` requires repacking the WHOLE family together (AvalonEdit nuspec depends on Core >= version) or NU1605.
- Stale WPF `obj` folders cause BG1002/CS2001 - run `dotnet build-server shutdown` and build the WPF project itself first.
- New files: tabs indentation, CRLF line endings, ASCII characters, file-scoped namespaces.
- The `Nickelony.TextEditor.AvalonEdit.*` namespace segment `TextEditor` shadows the AvalonEdit `TextEditor` type inside the package - fully qualify `ICSharpCode.AvalonEdit.TextEditor` in package/test files.

## Phase 16 shipment record (appended 2026-08-31)

All extraction candidates from this document and its review shipped across the 16-phase plan
(`Unified_TextEditor_Extraction_Plan_2026-08-31.md`): editor seam (retarget to plain `ICSharpCode.AvalonEdit.TextEditor`),
`AvalonEdit.IntelliSense` leaf with the hover/signature/completion/definition controllers and semantic-token
colorizer, `AvalonEdit.TextMate`, `AvalonEdit.Markdown` (Markdig replacement for MdXaml - Gate 15-A taken),
Workspace slice, `Commands` (shortcut system), `JsonSchema`, `Tooling` (process runner), incremental line state,
regex highlighting + `ThemeCatalog`, document symbols, and the view lease. NLog policy applied to all moved
controllers (injected `ILogger?`). The `RawStringProbe` stale solution entry was removed from `Tomb Editor.sln`
(Phase 16) - the full solution now builds with 0 errors.

Intentionally left host-side: host orchestration (coordinators, persistence, error detection, content workers),
WPF views/view-models, tooltip/context-menu factories, `TextEditorStatusPresentation` (zero `.UI` deps - kept),
`TextDocumentFormatterProvider`, `TextEditInputAdapter`, `StockLevelNameWriter`, Lua TextMate/fallback highlighting,
and the `MarkdownToolTipRenderer` shim. Version at consolidation: preview.23.
