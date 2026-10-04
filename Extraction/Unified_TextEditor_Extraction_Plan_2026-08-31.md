# Unified TextEditor Extraction Plan

Date: 2026-08-31
Scope: One unified, phase-based plan for extracting generic IDE / AvalonEdit / text-editor behavior out of
`TombLib.Scripting.*` and `TombIDE.ScriptingStudio` into the `Nickelony.IDE.*` package family
(`C:\Users\Nicke\source\repos\LanguageServer`), so third-party developers can build their own IDEs on the packages.

Sources merged here (all verified against current source on 2026-08-31):
- `TextEditor_UI_Extraction_Candidates.md` + `TextEditor_UI_Extraction_Candidates_Review_2026-08-31.md`
- `ScriptingLibraries_Extraction_Audit_2026-08-31.md`
- `ScriptingStudio_Extraction_Audit_2026-08-31.md`
- A fresh sweep of `TombLib.Scripting.UI`, `TombLib.Scripting.{ClassicScript,GameFlowScript,Lua,TRX}`, and
  `TombIDE.ScriptingStudio` (findings marked `[NEW]` below).

Method: MCP graph discovery + targeted raw reads of every controlling type and the current `Nickelony.IDE.*`
package `.csproj` files. No source was modified.

---

## Verification summary

Every major claim in the three audits was re-checked and holds. Corrections and additions:

| # | Finding | Verdict |
|---|---|---|
| 1 | `Nickelony.IDE.AvalonEdit.csproj` references only Core + AvalonEdit (no IntelliSense) | CONFIRMED |
| 2 | No `Nickelony.IDE.IntelliSense.Tests` project exists | CONFIRMED (must precede new public IntelliSense contracts) |
| 3 | `TextHoverController`, `TextSignatureHelpController`, `TextDefinitionTriggerController`, `MarkdownToolTipRenderer` embed NLog | CONFIRMED (hover/signature already have `handleRequestFailure`; definition trigger does not) |
| 4 | `TextDocumentSnapshot` (AvalonEdit + Core only), `SynchronousRequestAdapter` (pure System), `MarkupTextNormalizer` (pure System), `TextMateTokenTheme` (System only) | CONFIRMED |
| 5 | `TextCompletionController` types against `TextEditorBase` + `.UI.Resources` + NLog | CONFIRMED |
| 6 | `TextWorkspaceEditApplier` types against `.UI` `ITextEditorHost`, has `[SupportedOSPlatform("windows")]` | CONFIRMED |
| 7 | `TextEditorFormattingService` types against `TextEditorBase` + `.UI` `StringExtensions` | CONFIRMED |
| 8 | Completion contracts (`ITextCompletionProvider`, `TextCompletionContext`, `TextCompletionFilter`, `TextCompletionTrigger`, `TextCompletionSessionDecision`) live in `.UI/Completion` | CONFIRMED |
| 9 | `CompletionWindowCoordinator` brushes injected via ctor; `EditorCompletionTriggerHelper` takes WPF `ModifierKeys` | CONFIRMED |
| 10 | Three parallel completion session coordinators (ClassicScript/GameFlow/TRX); tests exist for all three | CONFIRMED |
| 11 | Four caret token-span implementations (`ClassicScriptLineService`, `GameFlowHoverProvider`, `LuaEditorInteractionRules`, `TextAnalysisService`) | CONFIRMED |
| 12 | `LuaDefinitionNavigationController.TryNavigateAsync` combines request token + document version + session generation | CONFIRMED |
| 13 | `LuaSemanticTokensColorizer` is a generic rendering kernel (styles pre-resolved, tokens grouped by line) | CONFIRMED |
| 14 | `LuaDocumentLineParserStateCache` is incremental (preserve-before-edit, invalidate-remainder) but AvalonEdit-coupled | CONFIRMED |
| 15 | `SchemaTraversal` + `TRXGameFlowSchemaService`; two `CompilerProcess` abstractions (GameFlow has timeout + tree kill) | CONFIRMED |
| 16 | Three `SyntaxHighlighting.cs` + `LuaThemeRepository` | CONFIRMED |
| 17 | Shortcut system: `ShortcutBindingService` has exactly 5 `Logger.Warn` calls; `UICommand` identity; persistence injected; persisted model host-neutral | CONFIRMED |
| 18 | `EditorFactoryService` registry (insertion-order priority + `ConditionalWeakTable` reverse lookup), `ContentNodesRefreshCoordinator` latest-wins | CONFIRMED |
| 19 | `EditorViewLease` RAII lease is generic in spirit; `StudioSilentActionService` is thin host orchestration | CONFIRMED |
| 20 | `EditorNavigationHistoryService` pure System; `FindReplaceService` regex core pure | CONFIRMED |
| 21 | **`TextMateThemeStyleResolver` also embeds NLog** (audit B.1 said only host dep is `TombLib.WPF.BrushHelpers`) | CORRECTION - needs the NLog removal too (see Gate 0-C MEL policy) |
| 22 | **`TextEditorRequestIdentity` / `TextEditorRequestOutcome`** (`.UI/Requests/TextEditorRequestContract.cs`) are pure data but were never mapped to a destination | CORRECTION - belongs in `Core.Infrastructure` (moved in Phase 1) |
| 23 | **`TextPopupInteractionRules`** is pure generic popup-precedence heuristics, not mapped in any audit | CORRECTION - folds into `AvalonEdit.IntelliSense` (see Phase 5) |
| 24 | **`TextDocumentFormatterProvider`** (`.UI/Editing`) is a small pure adapter `Core.Formatting.ITextDocumentFormatter` -> `LanguageServer.Abstractions.ITextFormattingProvider` | NEW candidate, low priority (see Phase 8) |
| 25 | **`ContentNodeTreeBuilder`** is a generic projection helper bound to `DarkTreeNode` | NEW - neutral version folds into the document-symbol slice (see Phase 7) |
| 26 | **`TextEditorStatusPresentation`** (`.UI/Presentation`) is pure data over IntelliSense types; the companion `TextEditorStatusCoordinator` is already in `AvalonEdit.Editors` | NEW candidate, low priority (see Phase 7) |
| 27 | The `AvalonEdit` package already demonstrates the editor seam: `TextEditorLineOperations` retargets to `ICSharpCode.AvalonEdit.TextEditor` + optional `ITextEditTarget` + `Action? contentChanged` | CONFIRMED - use as the seam precedent for Phase 5 controllers |

---

## Current package topology (verified)

```
Nickelony.IDE.Core              (dependency-free)  Comments, Editing, Formatting, Identifiers(IdentifierHelper),
                                                            Infrastructure(RequestTokenSource), Text(ITextSnapshot/ITextEditTarget/TextRange/...)
Nickelony.IDE.IntelliSense      (-> Core)          Completion(TextCompletionItem), Diagnostics, Hover, Navigation, Signatures
Nickelony.IDE.Workspace         (-> Core, WPF-free) Documents, Projections(WorkspaceDocumentBridge/WorkspaceProjectionContracts)
Nickelony.IDE.AvalonEdit        (-> Core + AvalonEdit) Bookmarks, ChangeMarkers, Comments, Diagnostics, Documents,
                                                            Editing, Editors(TextEditorStatusCoordinator), Infrastructure(BrushHelpers)
Nickelony.LanguageServer.Abstractions / .Client / .Lua    (language-server client family)
Tests: Core.Tests, Workspace.Tests, AvalonEdit.Tests, Client.Tests, Lua.Tests, TestSupport
```

Target topology to build toward (leaf packages, added as the plan proceeds):

```
Nickelony.IDE.Core                          (dependency-free)
Nickelony.IDE.IntelliSense                  (-> Core)          + completion contracts, document symbols, semantic tokens, kernel
Nickelony.IDE.Workspace                     (-> Core, WPF-free) + reload coordinator, workspace-edit applier core
Nickelony.IDE.AvalonEdit                    (-> Core + AvalonEdit) + TextDocumentSnapshot, formatting service, projection adapter, line-state cache, regex highlighting
Nickelony.IDE.AvalonEdit.IntelliSense   NEW (-> AvalonEdit + IntelliSense)  hover/signature/completion/definition controllers, completion window plumbing, SemanticTokensColorizer
Nickelony.IDE.AvalonEdit.TextMate       NEW (-> AvalonEdit + TextMateSharp + Grammars)  TextMate infra
Nickelony.IDE.AvalonEdit.Markdown       NEW (optional, -> AvalonEdit + Markdig + WPF)    markdown tooltip renderer replacement
Nickelony.IDE.Commands                  NEW (WPF)             shortcut catalog/binding service/dispatch loop
Nickelony.IDE.JsonSchema                NEW (isolated)        schema index builder (Newtonsoft.Json.Schema stays out of Core/IntelliSense)
Nickelony.IDE.Tooling (or Nickelony.Tooling.Processes)  NEW   IProcessRunner
Tests: Nickelony.IDE.IntelliSense.Tests NEW (must precede new public IntelliSense contracts)
```

---

## Recurring conventions (apply to every phase)

- Public API additions need XML docs: `WarningsAsErrors CS1591;RS0016;RS0017` in the package `.csproj`.
- Every package change: build -> test -> `dotnet pack` -> clear `~\.nuget\packages\<package>` -> rebuild consumers.
- Bumping the shared `VersionSuffix` (currently `preview.10` in `Directory.Build.props`) requires repacking the WHOLE family
  together or NU1605.
- Stale WPF `obj` folders cause BG1002/CS2001: run `dotnet build-server shutdown`, then build the WPF project itself first.
- New files: tabs indentation, CRLF line endings, ASCII characters, file-scoped namespaces.
- Inside `Nickelony.IDE.AvalonEdit.*`, the namespace segment `TextEditor` shadows the AvalonEdit `TextEditor` type:
  fully qualify `ICSharpCode.AvalonEdit.TextEditor` in package and test files.
- No NLog into the packages. Logging uses `Microsoft.Extensions.Logging.Abstractions` (the family convention already in
  Client/Lua): constructor-injected `ILogger? logger = null` defaulting to `NullLogger.Instance` in the leaf packages
  (`AvalonEdit.IntelliSense`, `Commands`, `AvalonEdit`); Core / IntelliSense / Workspace stay dependency-free and
  return outcomes (`TextEditorRequestOutcome`) instead of logging (see Gate 0-C).
- Tests: port the Tomb-Editor conformance suites listed per phase into the matching `Nickelony.IDE.*.Tests` project;
  WPF/STA tests use the existing `StaTestHelper` pattern; logging assertions use `TestLoggerScope` (TestSupport).

---

## Phase 0 - Pre-flight: topology and seam decisions

Sets up the decisions that everything else depends on. Most of these are one-time gates; the answers are recorded
here and reused by later phases.

### Gates (decide before starting Phase 1) - ALL DECIDED 2026-08-31

- [x] **Gate 0-A - Editor seam shape.** DECIDED: retarget to plain `ICSharpCode.AvalonEdit.TextEditor`; do NOT introduce
      `ITextEditorFeatureHost`. The hover/signature/definition controllers are already fully hook-driven
      (`Func`/`FrameworkElement` callbacks) and need no editor seam at all; only `TextCompletionController` takes the
      editor, and plain `TextEditor` covers it. Keep the optional `ITextEditTarget` + `Action? contentChanged` hooks for
      workspace-edit paths (precedent: `TextEditorLineOperations`).
- [x] **Gate 0-B - `AvalonEdit.IntelliSense` as a real package.** DECIDED: a real leaf package
      (`-> AvalonEdit + IntelliSense`), so AvalonEdit consumers do not pull IntelliSense unless they need it
      (matches both audits).
- [x] **Gate 0-C - Logging policy.** DECIDED: use `Microsoft.Extensions.Logging.Abstractions` in the leaf packages
      (`AvalonEdit.IntelliSense`, `Commands`, `AvalonEdit`): constructor-injected `ILogger?` defaulting to
      `NullLogger.Instance`, matching the family convention (Client/Lua already do this; `TestLoggerScope` in TestSupport
      is the test seam). Keep Core / IntelliSense / Workspace dependency-free by having pure kernels return outcomes
      (`TextEditorRequestOutcome`). Delete the `handleRequestFailure` logging shims (they only log today); keep
      genuinely behavioral hooks (presentation, `sessionGenerationProvider`, `canApply`). No NLog into packages.
- [x] **Gate 0-D - Create `Nickelony.IDE.IntelliSense.Tests`** first, before any new public IntelliSense contract.
      DECIDED: created in Phase 0 (see task below). IntelliSense is WPF-free, so the test project is `net8.0` without
      `UseWPF` (mirrors `Workspace.Tests`); `StaTestHelper` is not needed.

### Tasks

- [x] Create the `Nickelony.IDE.IntelliSense.Tests` test project (references IntelliSense; WPF-free like
      `Workspace.Tests`; `TestLoggerScope` included via `Compile Include` for the logging-assertion convention).
- [x] Record the Gate 0 answers in this document (Gates 0-A..0-D above). Optional follow-up: add an ADR in the
      LanguageServer `docs/` when the family is next repacked.
- [x] Verify the build/test pipeline for the new project end-to-end (see Phase 0 verification note below).

**Exit criteria (met 2026-08-31):** Gates answered; `Nickelony.IDE.IntelliSense.Tests` builds and runs its
conformance tests; pipeline verified.

**Phase 0 verification note:** `dotnet test` on `Nickelony.IDE.IntelliSense.Tests` builds Core + IntelliSense and
runs the initial `TextCompletionItem` conformance tests green. The full pack cycle (clear `~\.nuget\packages`, rebuild
Tomb-Editor consumers) is deferred to the first phase that bumps the shared `VersionSuffix`, per the recurring
conventions.

---

## Phase 1 - Core plumbing (dependency-free moves)

Cheap, high-value, zero-seam moves into `Nickelony.IDE.Core`. No decision gates.

### Tasks

- [x] `SynchronousRequestAdapter` -> `Core.Infrastructure` (next to `RequestTokenSource`).
      Port `Tests/TombLib.Tests/Threading/SynchronousRequestAdapterTests.cs`.
- [x] `MarkupTextNormalizer` -> `Core` (markup/plain-text normalization). Keep the MdXaml decision separate (Phase 15).
      Port `Tests/TombLib.Tests/ToolTips/MarkupTextNormalizerTests.cs`.
- [x] **[NEW]** `TextEditorRequestIdentity` + `TextEditorRequestOutcome` -> `Core.Infrastructure`.
      Pure data (`.UI/Requests/TextEditorRequestContract.cs`), zero deps; these are the request-stamp types that the
      `SupersedingRequestSource` (Phase 4) will consume. No test port needed (no dedicated suite today, but add coverage).
- [x] `EditorNavigationHistoryService` + `EditorNavigationLocation` -> `Core` as `NavigationHistory<TLocation>`.
      Generalize: accept a location type + equivalence predicate (or keep a `NavigationLocation` record in Core).
      Port `EditorNavigationHistoryServiceTests` (if present in `Tests/TombEditor.Tests`).
- [x] `FindReplaceService` regex core -> `Core` (find/replace primitives: `BuildPattern`, `BuildRegexOptions`,
      `CountMatches`, `FindAllMatches`, `GetMatchesFromSection`, `GetLastMatch`/`GetFirstMatch`,
      `GetAbsoluteMatchOffset`, `ReplaceAll`). Keep `BuildFindReplaceSource` (AvalonEdit mapping) host-side.
      Move `FindingOrder` / `FindReplaceSource` / `FindReplaceItem` data with it.
- [x] Update `.UI` / `ScriptingStudio` call sites to the moved types; delete the old files.

**Exit criteria (met 2026-08-31):** Core builds with XML docs; moved tests pass in the LanguageServer test projects;
Tomb-Editor still builds.

**Phase 1 verification note:** `Nickelony.IDE.Core` gained `Infrastructure.SynchronousRequestAdapter`,
`Infrastructure.TextEditorRequestIdentity`/`TextEditorRequestOutcome`, `Text.MarkupTextNormalizer`,
`Navigation.NavigationLocation`/`NavigationHistory<TLocation>`, and the `FindReplace` slice
(`FindReplaceText`, `FindingOrder`, `FindReplaceSource`, `FindReplaceItem`). The generic `NavigationHistory<TLocation>`
uses the idiomatic `[MaybeNullWhen(false)] out` pattern (an unconstrained `out TLocation?` does not materialize
`Nullable<T>` for value types). New conformance suites: `SynchronousRequestAdapterTests`,
`MarkupTextNormalizerTests`, `TextEditorRequestContractTests`, `NavigationHistoryTests`, `FindReplaceTextTests`
(242 Core.Tests green; full LanguageServer suite green: IntelliSense 11, AvalonEdit 96, Workspace 44, Client 196,
Lua 151). Shared `VersionSuffix` bumped `preview.8` -> `preview.9`; the whole family was repacked, staged in
`artifacts/packages`, the `~\.nuget\packages\Nickelony.*` cache cleared, and Tomb-Editor's
`Directory.Build.props` version properties moved to `preview.9`. Tomb-Editor consumers (`.UI`, four language
projects, `ScriptingStudio`, and the affected test projects) build and the affected conformance tests pass
(`TextDiagnosticsCoordinatorTests` 20/20; ScriptingStudio find/replace suites 74/74). The full solution build still
fails only on the pre-existing stale `RawStringProbe` solution entry (already tracked for Phase 16).

---

## Phase 2 - IntelliSense contracts and session kernel

Adds the missing generic contracts to `Nickelony.IDE.IntelliSense` and the shared completion kernel that
removes the three parallel coordinators. Depends on Phase 0-D (tests project).

### Tasks

- [x] Completion contracts: `ITextCompletionProvider`, `TextCompletionContext`, `TextCompletionTrigger`,
      `TextCompletionFilter`, `TextCompletionSessionDecision` -> `IntelliSense.Completion`.
      Migrated from the five `.UI/Completion` files (the plan said four; the session-decision type makes five);
      `TextCompletionItem` stays where it is. `TextCompletionFilter` gained `FilterByWord(items, word)` next to the
      context-based `FilterByCurrentWord`, and the kernel defaults to it.
      Ported `TextCompletionFilterTests.cs` + `TextCompletionContextTests.cs` to IntelliSense.Tests; the three
      ClassicScript-provider sentinel tests moved to a new host-side
      `ClassicScriptCompletionProviderTests.cs` (they test the TombLib provider, not the contract).
- [x] `CompletionSessionKernel` -> `IntelliSense.Completion`: a stateless, thread-safe kernel over
      `ITextSnapshot` / `TextCompletionItem` / filter text / `TextRange`. It owns provider invocation
      (`GetDecision` sync + `GetDecisionAsync` off-thread with `CancellationToken`), current-word filtering,
      word/replacement-range handling (a default identifier-word locator plus an injectable
      `CompletionWordLocator` and per-call `CompletionWordInfo`), and the open/close/no-op decision.
      New supporting types: `CompletionWordInfo` (word + `TextRange`) and `CompletionWordLocator`.
- [x] Migrated `ClassicScriptCompletionSessionCoordinator`, `GameFlowCompletionSessionCoordinator`,
      `TRXCompletionSessionCoordinator` onto the kernel. Kept host-side per the plan: trigger eligibility,
      ClassicScript include discovery (async cache), JSON5 context (`TextAnalysisService`),
      `CompletionManager.FilterCompletions` (injected as the TRX kernel filter), and language catalogs.
      Word/range quirks (AvalonEdit `WordStart`/`WordStartOrSymbol`, the GameFlow `:` prefix, TRX quote-aware
      offsets, ClassicScript `insertAtCaret` + punctuation-prefix rule) stay in each coordinator as its
      `CompletionWordInfo`, so the kernel owns the shared pipeline while the languages keep their rules.
      Ported `ClassicScriptCompletionSessionCoordinatorTests.cs`, `GameFlowCompletionSessionCoordinatorTests.cs`,
      `TRXCompletionSessionCoordinatorTests.cs` (they remain host-side, now exercising the kernel-backed
      coordinators) plus the `TRXCompletionManagerTests` and `TRXIncompleteJson5ResilienceTests` behavior.
      Added `CompletionSessionKernelTests` (11 tests) in IntelliSense.Tests.
- [x] Document-symbol contracts -> `IntelliSense.DocumentSymbols`: `TextDocumentSymbol` (name, kind,
      selection/full `TextRange?`, detail, owned `Children`, optional `Data` payload), `TextDocumentSymbolKind`
      (LSP `SymbolKind`-aligned), `ITextDocumentSymbolProvider` + `TextDocumentSymbolRequest` (protocol-independent).
- [x] Semantic-token contracts -> `IntelliSense.SemanticTokens`: style-neutral `TextSemanticToken` (offset-based
      `TextRange` + string type + owned modifiers with `HasModifier`), plus the LSP-aligned
      `TextSemanticTokenTypes` and `TextSemanticTokenModifiers` constant catalogs.
- [x] **[NEW]** Neutral tree projection helper -> `IntelliSense.DocumentSymbols` as `DocumentSymbolTreeBuilder`
      (from `ContentNodeTreeBuilder`): `BuildFlatNodes`/`BuildGroupedNodes` over generic node/group data with
      text + optional data selectors, producing a nested `TextDocumentSymbol` tree. **Carrier decision
      (2026-08-31): pre-defined nested carrier** - `TextDocumentSymbol` already carries `Children`, so the
      "user-definable" dimension lives in the selectors (generic `TNode`/`TGroup` + selectors) and hosts convert
      the fixed neutral carrier to their own tree UI (e.g. `DarkTreeNode`) with one host-side adapter. A generic
      `TreeProjection<TNode>` carrier was rejected: it would push the node type and children accessor onto every
      consumer, defeating the shared outline abstraction and losing LSP `DocumentSymbol` interop. Expansion /
      UI state stays host-side (the carrier carries none).

**Gate before Phase 3** (record here):

- [x] **Gate 2-A - Completion kernel semantics.** Answers recorded 2026-08-31 and CONFIRMED by user before
      Phase 3: (a) both synchronous (`GetDecision`) and asynchronous (`GetDecisionAsync`, provider runs off
      thread with a `CancellationToken`) providers are supported; (b) explicit completion text edits flow through
      `TextCompletionItem.TextEdit` / `TextCompletionTextEdit` unchanged - the kernel never mutates items and the
      decision carries them as-is, so insert/replace range payloads reach the controller untouched;
      (c) replacement-range boundaries are defined once in the kernel - `TextCompletionSessionDecision.Open`
      carries a single `TextRange`-derived start/end and the kernel's default word locator computes the generic
      range; languages with custom rules (ClassicScript include lines, TRX JSON5 quotes, GameFlow `:` prefix)
      supply a `CompletionWordInfo` per call, so no per-language decision construction remains.

**Exit criteria (met 2026-08-31):** IntelliSense.Tests green (53 tests: 11 Phase 0 + 42 new); the three
coordinators are thin language adapters delegating to the kernel; no completion decision construction is
duplicated across ClassicScript/GameFlow/TRX.

**Phase 2 verification note:** `Nickelony.IDE.IntelliSense` gained `Completion.{ITextCompletionProvider,
TextCompletionContext, TextCompletionTrigger, TextCompletionFilter, TextCompletionSessionDecision,
CompletionSessionKernel, CompletionWordInfo, CompletionWordLocator}`, `DocumentSymbols.{TextDocumentSymbol,
TextDocumentSymbolKind, ITextDocumentSymbolProvider, TextDocumentSymbolRequest, DocumentSymbolTreeBuilder}`, and
`SemanticTokens.{TextSemanticToken, TextSemanticTokenTypes, TextSemanticTokenModifiers}`. New IntelliSense.Tests:
`TextCompletionContextTests` (7), `TextCompletionFilterTests` (9), `CompletionSessionKernelTests` (11),
`TextDocumentSymbolTests` (6), `DocumentSymbolTreeBuilderTests` (4), `TextSemanticTokenTests` (5). Full
LanguageServer suite green (Core 242, IntelliSense 53, AvalonEdit 96, Workspace 44, Client 196, Lua 151+4 skip).
Shared `VersionSuffix` bumped `preview.9` -> `preview.10`; whole family repacked, staged in `artifacts/packages`,
`~\.nuget\packages\nickelony.*` cache cleared, Tomb-Editor `Directory.Build.props` version properties moved to
`preview.10`. Tomb-Editor consumers build (`.UI`, ClassicScript, GameFlowScript, TRX, Lua, TombIDE.ScriptingStudio,
TombLib.Tests, TombLib.Scripting.Tests, TombEditor.Tests) and the affected conformance suites pass: completion +
TRX JSON5 suites 92/92 in TombLib.Tests, ScriptingStudio 326/326 in TombEditor.Tests, and the language suites
pass apart from one pre-existing GC-collectibility flake (`ExercisedEditor_IsCollectibleAfterHostAndProviderDisposal`,
passes in isolation; Lua untouched by Phase 2). The five `.UI/Completion` contract files and the two ported
TombLib.Tests suites were deleted.

---

## Phase 3 - Core identifier and supersession extensions

Extends existing Core APIs (the audits' lowest-level extensions); proving them by migrating the four languages.
Depends on Phase 1 (plumbing in place) and Phase 2 (completion kernel consumers exist).

### Tasks

- [x] `IdentifierHelper.TryGetContainingSpan(ITextSnapshot, offset, IdentifierCharacterPolicy, affinity) -> TextRange?`
      -> `Core.Identifiers`, plus `IdentifierCharacterPolicy` and `IdentifierAffinity`. The policy supplies
      start/part predicates (start defaults to part) and quote/punctuation ownership via `IncludeQuotes` /
      `IncludePunctuation` flags with `WithQuotes()` / `WithPunctuation()` combinators and `Create(...)`;
      `Default` is letter/digit/underscore. `IdentifierAffinity` is `Containing` (default; full token around
      the offset, preferring the token before a boundary via the step-back probe) or `BeforeCaret` (the word
      being typed: the span ends exactly at the offset and never extends past it). The probe validates
      `IsStartCharacter` and membership uses `IsPartCharacter`; offsets clamp to the snapshot and the
      `offset == TextLength` case probes the last character.
- [x] Migrate the four caret token-span implementations onto it:
      `ClassicScriptLineService.GetWordAtOffset` (custom delimiter policy: any run that is not a command
      delimiter `,=;+-*/(` nor a line break; `$`, quotes, and spaces stay inside the token and are trimmed by
      the caller, preserving the hex/mnemonic/quoted-argument cases), `GameFlowHoverProvider.GetWordFromOffset`
      (default identifier policy; the former same-character-class run and whitespace-probe quirks are
      intentionally simplified - catalog symbols are identifier-like, so behavior is preserved for all real
      inputs), `LuaEditorInteractionRules.TryGetDefinitionWordBounds` (default policy via
      `TextDocumentSnapshot`; step-back and end-of-document clamping preserved), `TextAnalysisService.
      GetCurrentWordBeingTyped` (quote-inclusive JSON policy with `BeforeCaret` affinity; the fresh-quote and
      leading-quote cases fall out of the policy - `"` belongs to the token - so `FindWordStart` was deleted).
      Ported the four host suites as Core conformance tests: new Core.Tests `Identifiers/
      IdentifierCharacterPolicyTests.cs` (9) and `Identifiers/IdentifierHelperContainingSpanTests.cs` (24,
      ClassicScript/Lua/GameFlow/TRX-derived), rebased onto the Core API; the host suites remain and pass
      unchanged.
- [x] ~~`SupersedingRequestSource`~~ -> folded into `LatestRequestCoordinator` per Gate 3-A (one unified
      primitive; no separate lease type was created). `LatestRequestCoordinator` -> `Core.Infrastructure`
      (extends `RequestTokenSource` conceptually): latest-wins with cancellation. `Invalidate()` bumps the
      request id (pending results are discarded); `CancelPendingRequest()` cancels the current run's token;
      `RunAsync<TState, TResult>(state, computeAsync, canApply, apply, cancellationToken)` runs compute as
      the latest request, cancels the previous run, and applies the result only when the request is still
      current, not cancelled, and `canApply(state, result)` (host current-state predicate: document version,
      session generation, loaded, provider availability) accepts it. Returns `Task<bool>` (apply invoked).
      The continuation runs on the caller's captured synchronization context (UI thread), matching the
      editor-UI expectation.
- [x] **[NEW]** Fold the latest-wins refresh primitive into the same Core primitive: unify
      `ContentNodesRefreshCoordinator` (ScriptingStudio) and `LuaDefinitionNavigationController.TryNavigateAsync`
      (token + document version + session generation) on `LatestRequestCoordinator` with the
      `RequestRefresh<TState, TResult>(computeAsync, canApply, apply)` shape. `ContentNodesRefreshCoordinator`
      now delegates `InvalidatePendingRequests` -> `Invalidate` and `RequestRefresh` -> `RunAsync` with
      `Task.Run(GetNodes)` compute, the host `CanApplyRefreshResult` predicate, and the same fire-and-forget
      exception-swallowing wrapper. `LuaDefinitionNavigationController` now delegates `CancelPendingRequest`,
      `InvalidateRequests`, and runs `TryNavigateAsync` through `RunAsync` with the provider/file/text/version/
      generation/position captured in state; `canApply` re-checks document version, session generation,
      `IsLoaded`, and `IsIntelliSenseAvailable()` plus a non-null location; the request-token and cancellation
      checks are owned by the primitive. The `ResetCancellationTokenSource`/`CancelAndDispose` helpers became
      dead and were removed; `IsAsyncEditorResultCurrent` remains (still used by completion + tested).
- [x] Migrate `LuaDefinitionNavigationController` and `ContentNodesRefreshCoordinator` onto it.
      Preserve the navigation behavior covered by `LuaEditorIntelliSenseStateTests.cs`.

**Gate before Phase 4** (record here):

- [x] **Gate 3-A - Unification.** CONFIRMED 2026-08-31 (user): unify `SupersedingRequestSource` and the
      latest-wins refresh coordinator into ONE Core primitive (`LatestRequestCoordinator`), not two patterns.
- [x] **Gate 3-B - Identifier policy shape.** CONFIRMED 2026-08-31 (user): `IdentifierCharacterPolicy`
      (start/part predicates + quote/punctuation ownership) is the right abstraction, with the `affinity`
      (`Containing` / `BeforeCaret`) parameter for before/after-caret boundary semantics.

**Exit criteria (met 2026-08-31):** the four languages use `TryGetContainingSpan` (ClassicScript, GameFlow,
Lua, TRX all build with 0 errors and their conformance + host suites pass); Lua navigation + ScriptingStudio
outline use the unified `LatestRequestCoordinator`; stale-result tests pass
(`LatestRequestCoordinatorTests` 11 tests covering supersession, invalidation, cancellation, caller token,
canApply, and exception behavior; `LuaEditorIntelliSenseStateTests` navigation tests green).

**Phase 3 verification note:** Core gained `Identifiers.{IdentifierCharacterPolicy, IdentifierAffinity}`
plus `IdentifierHelper.TryGetContainingSpan`, and `Infrastructure.LatestRequestCoordinator`. Core.Tests gained
`Identifiers/IdentifierCharacterPolicyTests.cs` (9), `Identifiers/IdentifierHelperContainingSpanTests.cs` (24),
and `Infrastructure/LatestRequestCoordinatorTests.cs` (11) - 44 new tests, Core suite now 286. Full
LanguageServer suite green (Core 286, IntelliSense 53, Workspace 44, AvalonEdit 96, Client 196, Lua 151+4 skip).
Shared `VersionSuffix` bumped `preview.10` -> `preview.11`; whole family repacked, staged in
`artifacts/packages`, `~\.nuget\packages\nickelony.*` cache cleared, Tomb-Editor `Directory.Build.props` version
properties moved to `preview.11`. Tomb-Editor consumers build (`.UI`, ClassicScript, GameFlowScript, TRX, Lua,
TombIDE.ScriptingStudio, TombLib.Tests, TombEditor.Tests) and the affected conformance suites pass:
the four caret token-span suites + Lua navigation (`ClassicScriptLineServiceTests`,
`GameFlowHoverProviderTests`, `LuaEditorInteractionRulesTests`, `TextAnalysisServiceTests`,
`LuaEditorIntelliSenseStateTests`) 96/96, completion + TRX coordination suites 29/29, DocumentOutline
`ViewModelTests` 12/12, and ScriptingStudio 326/326. The ClassicScript `;`/`(`/`)` forward/backward delimiter
asymmetry was unified into one delimiter set (no observable difference in any test or real input) and the
GameFlow punctuation-run/whitespace-probe behaviors were simplified; both are documented in the host comments.

---

## Phase 4 - AvalonEdit.IntelliSense leaf package (controllers and renderer)

The controllers (the "brain" layer) move here with their presentation-state records. This is the biggest single
deliverable for third-party IDEs. Depends on Gate 0-A (editor seam) and Phase 2 (contracts).

### Tasks

- [x] Create `Nickelony.IDE.AvalonEdit.IntelliSense` (`-> AvalonEdit + IntelliSense`).
      `net8.0-windows` + `UseWPF`; references `Nickelony.IDE.AvalonEdit`, `Nickelony.IDE.IntelliSense`,
      AvalonEdit 6.3.1.120, and `Microsoft.Extensions.Logging.Abstractions` 8.0.3. Registered in the slnx under
      `/src/`; a matching `Tests/Nickelony.IDE.AvalonEdit.IntelliSense.Tests` project (WPF, `StaTestHelper` +
      `WpfTestHost` helpers) was created under `/tests/`.
- [x] `TextHoverController` + `TextHoverPresentationState` (swap NLog for injected `ILogger?`).
      The `handleRequestFailure` logging shim was deleted per Gate 0-C; failures log via the injected `ILogger?`
      (defaults to `NullLogger`) and the diagnostic-fallback + presentation behavior is preserved.
      Ported `TextHoverControllerTests.cs` (5 tests).
- [x] `TextSignatureHelpController` + `TextSignatureHelpPresentationState` + `ISyntaxPreviewSource`
      (swap NLog for injected `ILogger?`; `handleRequestFailure` deleted; `cancelInFlightRequest` +
      `refreshDebounceDelay` hooks kept). The Lua host's `handleRequestFailure: LogEditorFailure(...)` shim was
      dropped. Ported `TextSignatureHelpControllerTests.cs` (10 tests).
- [x] `TextDefinitionTriggerController` (swap NLog for injected `ILogger?`; no new failure hook needed).
      Ported `TextDefinitionTriggerControllerTests.cs` (3 tests).
- [x] Completion window plumbing: `CompletionWindowHost`, `CompletionWindowCoordinator` (brushes already injected),
      `CompletionWindowToolTipAccess`, `EditorCompletionTriggerHelper` (swapped `ModifierKeys` for `bool isCtrlDown`
      per Gate 4-A), and **[NEW]** `TextPopupInteractionRules` (pure popup-precedence heuristics).
      Ported `EditorCompletionTriggerHelperTests.cs` (2 tests, rebased on `bool`) and
      `CompletionWindowToolTipAccessTests.cs` (1 test, now drives a raw `CompletionWindow` on a plain `TextEditor`).
      All five types are public in the package (the host's `TextEditorServiceComposition` constructs
      `CompletionWindowCoordinator`/`CompletionWindowHost`).
- [x] `SemanticTokensColorizer` + `ISemanticTokenStyleResolver` + `SemanticTokenStyle` (generic, style-neutral; from
      `LuaSemanticTokensColorizer`). Offset-based `TextSemanticToken` ranges are converted to line/character at
      `SetTokens` time from the text view's document; `Rebuild()` re-styles the cached tokens after a resolver theme
      change. TombLib keeps the Lua token-type-to-theme mapping in a new host
      `LuaSemanticTokenStyleResolver` (`LuaThemeBrushSet`), and `LuaEditor` converts line/char `LuaSemanticToken`s to
      offset `TextSemanticToken`s (clamped per line). Rewrote the host `LuaSemanticTokensColorizerTests` as package
      `SemanticTokensColorizerTests` (8 tests: lifecycle, theme replacement via `Rebuild`, malformed/clamped ranges,
      overlap ordering, modifiers, document-change mismatch, large-token-set allocation/time bounds).
- [x] `TextCompletionController` (retargeted to the Phase 0-A seam `ICSharpCode.AvalonEdit.TextEditor`;
      `TextCompletionControllerOptions` stays as a pure record; NLog swapped for injected `ILogger?`). The window
      lifecycle now goes through an injected `CompletionWindowCoordinator` (create/show/close/active). Host-specific
      couplings were injected as constructor hooks: `completionItemFactory` (default mapper for `ApplyDecision`),
      `resolveDescriptionAsync` (host `CompletionData.CanResolve` + `GetDescriptionAsync`), `getDisplayInfo`
      (host `DisplayText`/`DisplayDetail` for width measurement), `toolTipBackground`/`toolTipBorder` brushes, and
      `configureWindow` (host `TextCompletionWindowStyle`). `OpenOrRefresh`/`ApplyDecision` now operate on
      AvalonEdit `ICompletionData`; `RebaseOpenCompletionItems` moved to the host `TextEditorBase` (it rebases host
      `CompletionData`). Ported `TextCompletionControllerDisposalTests.cs` (6 tests, rebased on a plain `TextEditor`
      + `CompletionWindowCoordinator`; the rebase call was dropped from the post-disposal test).
- [x] Rewired `.UI` + the three languages to the package controllers; deleted the old controller files. Kept the skin
      (`HoverControllerFactory`, `TextSignatureHelpPopupPresenter`, `TextCompletionWindowStyle`, `CompletionData`
      palette) host-side. `TextEditorBase` now constructs the package `TextCompletionController` with the host hooks;
      `TryHandleCtrlSpaceCompletion` passes `Keyboard.Modifiers.HasFlag(ModifierKeys.Control)` to the new `bool`
      helper; the three completion coordinators (ClassicScript/GameFlow/TRX) and the affected host tests gained the
      package `...AvalonEdit.IntelliSense.Completion` using. Deleted 14 moved source files and 7 ported host suites
      from Tomb-Editor.

**Gate before Phase 5** (record here):

- [x] **Gate 4-A - `EditorCompletionTriggerHelper` input shape.** CONFIRMED 2026-08-31 (autopilot while user
      unavailable; recorded for review): the helper takes `bool isCtrlDown` instead of WPF `ModifierKeys`, keeping it
      usable from non-WPF triggers even though the package is WPF-capable. `IsCtrlSpaceInput(string?, bool)`.

**Exit criteria (met 2026-08-31):** `.UI` and the language editors build against the package controllers;
hover/signature/completion/definition/semantic-token conformance suites pass in
`Nickelony.IDE.AvalonEdit.IntelliSense.Tests` (created alongside the package; 35 tests: 5 hover + 10
signature + 3 definition + 2 trigger helper + 1 tooltip access + 6 completion disposal + 8 semantic colorizer).

**Phase 4 verification note:** `Nickelony.IDE.AvalonEdit.IntelliSense` gained `Hover.TextHoverController`,
`Signatures.{TextSignatureHelpController, ISyntaxPreviewSource}`, `Navigation.TextDefinitionTriggerController`,
`Completion.{CompletionWindowHost, CompletionWindowCoordinator, CompletionWindowToolTipAccess,
EditorCompletionTriggerHelper, TextPopupInteractionRules, TextCompletionController, TextCompletionControllerOptions}`,
`Presentation.{TextHoverPresentationState, TextSignatureHelpPresentationState, TextCompletionPresentationState}`, and
`Highlighting.{SemanticTokensColorizer, ISemanticTokenStyleResolver, SemanticTokenStyle}`. All controllers log
through injected `ILogger?` (MEL, `NullLogger` default) and no NLog enters the package. New conformance suite
`Nickelony.IDE.AvalonEdit.IntelliSense.Tests` has 35 tests green; full LanguageServer suite green (Core 286,
IntelliSense 53, AvalonEdit 96, AvalonEdit.IntelliSense 35, Workspace 44, Client 196, Lua 151+4 skip). Shared
`VersionSuffix` bumped `preview.11` -> `preview.12`; whole family repacked (8 packages now, including the new leaf),
staged in `artifacts/packages`, `~\.nuget\packages\nickelony.*` cache cleared, and Tomb-Editor
`Directory.Build.props` gained `NickelonyIDEAvalonEditIntelliSenseVersion` while all four existing version
properties moved to `preview.12`. Tomb-Editor consumers build (`.UI`, ClassicScript, GameFlowScript, Lua, TRX,
TombIDE.ScriptingStudio, TombLib.Tests, TombEditor.Tests, main TombEditor app) with 0 errors, and the affected
conformance suites pass: full TombLib.Tests 885/887 (the two `ExercisedEditor_IsCollectibleAfter...` GC-timing flakes
pass in isolation - pre-existing), TombEditor.Tests (ScriptingStudio) 356/356, plus the targeted completion
coordinator + window + hover + formatting suites. The `handleRequestFailure` host shims in the Lua hover/signature
wrappers were removed per Gate 0-C (their failures now flow through the controllers' injected `ILogger?`, which
defaults to `NullLogger` - noted for review if Lua wants those failures routed to NLog).

---

## Phase 5 - AvalonEdit.TextMate package

Self-contained TextMate highlighting infra. Depends on nothing else.

### Tasks

- [x] Created `Nickelony.IDE.AvalonEdit.TextMate` (`-> AvalonEdit + TextMateSharp + TextMateSharp.Grammars`,
      net8.0-windows, WPF, + `Microsoft.Extensions.Logging.Abstractions` 8.0.3; registered in
      `Nickelony.LanguageServer.slnx` under /src/). All five moved types became public so the host
      `LuaTextMateSyntaxHighlighting` can keep composing them; XML docs added to the new public surface.
- [x] Moved `TextMateColorizingTransformer`, `TextMateDocumentLineList`, `TextMateHighlightingStyle`,
      `TextMateTokenTheme`, `TextMateThemeStyleResolver`. In the resolver, swapped `TombLib.WPF.BrushHelpers` for
      the package's own `Infrastructure.BrushHelpers` (`CreateFrozenBrush(string)` only, the sole usage) AND swapped
      the NLog `Log.Warn` for injected `ILogger?` (MEL, `NullLogger` default) per correction #21 / Gate 0-C;
      `CreateRules` became an instance method to reach the logger. `TextMateDocumentLineList.GetChangeInfo` was
      promoted to public (with XML docs) so the conformance suite can call it directly. Ported
      `TextMateHighlightingTests.cs` into the new `Tests/Nickelony.IDE.AvalonEdit.TextMate.Tests` project
      (StaTestHelper + WpfTestHost copied from the IntelliSense.Tests project; the two Lua-theme-driven resolver
      tests were rewritten with inline `TextMateTokenTheme` fixtures that mirror the bundled "Tomorrow" /
      "SharpLua Classic" rules, keeping the comma-separated-selector and specificity conformance coverage
      self-contained; 6 tests, all green).
- [x] Kept Lua-specific files in TombLib: `LuaTextMateSyntaxHighlighting`, `LuaFallbackHighlightingLoader`,
      `LuaBuiltInTextMateThemeDefaults`, `HighlightingObject`. The keeping files plus `LuaTheme`
      (`TombLib.Scripting.Lua`) and the `ImmutableCatalogTests` / `LuaThemeConfigurationTests` suites now import
      `Nickelony.IDE.AvalonEdit.TextMate.Highlighting`; `.UI.csproj` gained the package reference and
      `Directory.Build.props` gained `NickelonyIDEAvalonEditTextMateVersion` while the five existing
      Nickelony version properties moved to `preview.13`. Deleted the five moved source files and the ported
      host test suite from Tomb-Editor.

**Exit criteria (met 2026-08-31):** TextMate package builds and the 6 highlighting conformance tests pass in
`Nickelony.IDE.AvalonEdit.TextMate.Tests`; Lua highlighting in Tomb-Editor is unchanged (all four
Lua-specific files stay host-side and compile against the package types; the highlighting/theme conformance
suites remain green).

**Phase 5 verification note:** `Nickelony.IDE.AvalonEdit.TextMate` gained `Highlighting.{TextMateTokenTheme,
TextMateTokenThemeRule, TextMateHighlightingStyle, TextMateColorizingTransformer, TextMateDocumentLineList,
TextMateThemeStyleResolver}` and `Infrastructure.BrushHelpers`. No NLog enters the package; the resolver logs
malformed theme colors through the injected `ILogger?` (MEL, `NullLogger` default). Shared `VersionSuffix` bumped
`preview.12` -> `preview.13`; the whole family was repacked (9 packages now, including the new leaf), staged in
`artifacts/packages` (18 files), `~\.nuget\packages\nickelony.*` cache cleared, and Tomb-Editor
`Directory.Build.props` gained `NickelonyIDEAvalonEditTextMateVersion` while all five existing version
properties moved to `preview.13`. Tomb-Editor consumers build (`.UI`, ClassicScript, GameFlowScript, Lua, TRX,
TombIDE.ScriptingStudio, TombLib.Tests, TombEditor.Tests, main TombEditor app) with 0 errors, and the affected
conformance suites pass: full LanguageServer suite 871 total (867 passed + 4 pre-existing skips; includes the 6 new
TextMate tests), full TombLib.Tests 881 total / 879 passed (the two `ExercisedEditor_IsCollectibleAfter...`
GC-timing flakes pass in isolation - pre-existing), TombEditor.Tests (ScriptingStudio) 356/356, plus the affected
highlighting + Lua theme + contracts suites (ImmutableCatalogTests, LuaThemeConfigurationTests,
LuaTextMateSyntaxHighlightingTests, ColorSchemeEqualityTests, LuaEditorIntelliSenseStateTests) green. The WPF
`_wpftmp` CS2001 flake recurred on `.UI` while building TombLib.Tests and was fixed with the usual build-server
shutdown + clean + standalone WPF build first.

---

## Phase 6 - AvalonEdit Documents / Editing / Navigation extras

Small, well-scoped moves that complete the "retarget to plain TextEditor" story.

### Tasks

- [x] `TextDocumentSnapshot` -> `AvalonEdit.Documents` (next to `TextSegmentFactory`/`TextDocumentExtensions`).
      Keep `StringTextSnapshot` where it is (Core).
- [x] `TextEditorFormattingService` -> `AvalonEdit.Editing`: retarget to `ICSharpCode.AvalonEdit.TextEditor`; the
      `trimOnly` path uses Core's `TrimTrailingWhitespaceFormatter` instead of `.UI` `StringExtensions`.
      Port `TextEditorFormattingServiceTests.cs`.
- [x] `EditorNavigationHelper` -> `AvalonEdit.Navigation` (create/apply clamped caret/selection/scroll location;
      `EditorNavigationLocation` record comes from Phase 1's Core `NavigationHistory<TLocation>`). Keep the
      regex-based search-result re-selection as an AvalonEdit extension using `TextDocumentExtensions`.

**Exit criteria:** `.UI` no longer owns these; Tomb-Editor builds and formats/navigates identically.

**Phase 6 COMPLETE (2026-08-31) - verification:** `AvalonEdit` package gained `Documents.TextDocumentSnapshot`,
`Editing.TextEditorFormattingService`, and `Navigation.EditorNavigationHelper` (all public with XML docs).
`TextEditorFormattingService` retargeted to `ICSharpCode.AvalonEdit.TextEditor`; trimOnly uses Core's
`TrimTrailingWhitespaceFormatter.Instance` (identical implementation to the host `StringExtensions` it replaced);
`ResetSelectionAt`/`ResetSelection` inlined as plain `TextEditor.Select`. `EditorNavigationHelper` retargeted to plain
`TextEditor` (`Document.FileName`, `TextArea.Caret.Position.Line`); `CreateRangeLocation` now takes raw
line/column ints (no LanguageServer.Abstractions dep); `TryCreateSearchResultLocation` became a `TextDocument`
extension using `TextDocumentExtensions.ClampOffset`. Ported `TextDocumentSnapshotTests` (4) +
`TextEditorFormattingServiceTests` (3, rewritten to plain TextEditor + local formatters) into AvalonEdit.Tests
(+ `WpfTestHost` helper with ShowInHostWindow/PumpDispatcher/GetPrivateField). Host side: `.UI` no longer owns the
moved types (folders `Text/` + `Cleaning/` removed); `TombIDE.ScriptingStudio/Navigation/EditorNavigationHelper.cs`
deleted (tool windows stay); 8 consumers re-wired to package usings, 4 unused `.UI.Text` usings removed,
`LuaReferencesPaneProvider` unpacks `TextDocumentRange`, `SearchResultsPaneProvider` uses the new extension;
host test suites `TextDocumentSnapshotTests`/`TextEditorFormattingServiceTests` deleted, `TextSourceTests` re-wired
(43 tests still green). Version cycle preview.13 -> preview.14 (packed all 9, staged 18 files, cleared 9 cache
dirs, bumped 6 Tomb-Editor props). LS full suite 878 total / 874 passed + 4 pre-existing skips (AvalonEdit 103,
+7 new). Tomb-Editor consumers build 0 errors (.UI, 4 languages, ScriptingStudio, TombLib.Tests,
TombEditor.Tests, main app). TombLib.Tests 874 total / 872 passed (2 pre-existing GC flakes pass in isolation);
TombEditor.Tests 356/356. Recurring WPF `_wpftmp` CS2001 flake hit ClassicScript/GameFlow builds once (fixed with
build-server shutdown + clean + standalone .UI rebuild); terminal PATH corruption recurred (recovered by simple
commands; used full dotnet path).

---

## Phase 7 - Document symbols and neutral outline projection

Migrates the three outline providers onto the Phase 2 document-symbol contracts and the neutral tree projection.

### Tasks

- [x] Migrate `ClassicScriptNodesProvider`, `GameFlowNodesProvider`, `TRXNodesProvider` from `DarkTreeNode`
      projection to `ITextDocumentSymbolProvider` + the neutral tree projection helper (Phase 2).
      Port `ClassicScriptNodesProviderTests.cs`, `GameFlowNodesProviderTests.cs`, `TRXNodesProviderTests.cs`.
      `StringFileNodesProvider` (ClassicScript strings files) was also migrated so that no language library
      references `DarkTreeNode` (exit-criteria requirement). All four providers now implement
      `ITextDocumentSymbolProvider` and return `TextDocumentSymbol` trees built with
      `DocumentSymbolTreeBuilder`; the three test suites were rebased onto neutral `TextDocumentSymbol`
      assertions (13 tests). The `.UI` `ContentNodesProviderBase` + `ContentNodeTreeBuilder` were deleted and
      the three language libraries gained a direct `Nickelony.IDE.IntelliSense` package reference
      (new `NickelonyIDEIntelliSenseVersion` prop, preview.14 - already packed, no repack needed).
- [x] **[NEW]** `TextEditorStatusPresentation` -> `AvalonEdit` (pure data over IntelliSense types; accompanies the
      already-extracted `TextEditorStatusCoordinator`). Low priority - do only if it drops a `.UI` dependency.
      SKIPPED and recorded 2026-08-31: the struct already has zero `.UI` dependencies (it references only
      `Nickelony.IDE.IntelliSense.Signatures.TextSignatureHelpInfo`), so moving it cannot drop a `.UI`
      dependency - `.UI` consumes IntelliSense types in 15 files regardless. The companion
      `TextEditorStatusPresentationService` stays host-side (it builds on `IEditorControl`/`TextEditorBase`).
- [x] Keep `DocumentOutlineNodesProviderFactory` and DarkUI conversion host-side.
      `DocumentOutlineNodesProviderFactory` now returns `ITextDocumentSymbolProvider`; the new host-side
      `DocumentSymbolTreeNodeConverter` (TombIDE.ScriptingStudio) projects neutral symbols onto `DarkTreeNode`
      (`Expanded = HasChildren`, `Tag = Data`), preserving the previous group-root expansion and discriminator
      tag behavior. `ContentNodesRefreshCoordinator` (now converts symbols -> DarkTreeNode in the background
      task), `DocumentOutlineViewModel`, `DocumentOutlineToolWindow`, `ScriptingDocumentRegistration`, and
      `ScriptingWorkspaceProfileSelector` were retyped onto the contract.

**Exit criteria (met 2026-08-31):** outlines/breadcrumbs render identical output (the host DarkUI conversion is
equivalent to the old builder: group roots expanded, leaf nodes collapsed, discriminator carried as the tag);
no language library references `DarkTreeNode` (verified by grep).

**Phase 7 verification note:** no package change was required - the Phase 2 IntelliSense `DocumentSymbols`
contracts (`ITextDocumentSymbolProvider`, `TextDocumentSymbol`, `TextDocumentSymbolRequest`,
`DocumentSymbolTreeBuilder`) already existed and were fully covered by `DocumentSymbolTreeBuilderTests`
(BuildFlatNodes/BuildGroupedNodes with data selectors). No version bump or repack. Tomb-Editor builds 0 errors:
`.UI`, the three language libraries, ScriptingStudio, TombLib.Tests, TombEditor.Tests, and the main TombEditor
app. Tests: rebased provider suites 13/13; `ProviderHostContractTests` 3/3; TombLib.Tests 874 total / 872
passed (2 pre-existing GC flakes, pass in isolation); TombEditor.Tests 356/356; LS suite 878 total / 874
passed / 4 skipped.

---

## Phase 8 - Workspace slice (reload, applier core, projection adapter)

The "workspace document authority" story: file reload, workspace-edit application, and the AvalonEdit projection
adapter (the strongest structural find, C.4). Depends on Gate 0-A (editor seam).

### Tasks

- [x] `FileReloadCoordinator` -> `Nickelony.IDE.Workspace` (WPF-free). It already consumes Workspace
      `WorkspaceDocumentReloadResult` / `ConflictResolution*` contracts. Replace `Func<string, DialogResult>` with a
      host-neutral result type (bool/enum) or `Func<string, TPromptResult>`.
- [x] Workspace-edit applier core: rebuild `TextWorkspaceEditApplier`'s preflight -> apply -> verify -> partial-results
      logic on Workspace mutation contracts (`WorkspaceDocumentReplaceRequest`/`WorkspaceDocumentMutationResult`),
      with `TextWorkspaceEditApplicationResult` / `TextWorkspaceEditTransaction` / `TextEditInputAdapter` moved to Core
      (drop the spurious `[SupportedOSPlatform("windows")]` on the data types). The editor adapter lands in
      `AvalonEdit.IntelliSense` or `AvalonEdit`.
- [x] `TextEditorWorkspaceProjection` + `TextWorkspaceEditSelectionState` -> `AvalonEdit`: the AvalonEdit<->Workspace
      projection adapter. Retarget `TextEditorBase` helpers it calls (`ApplyWorkspaceContent`, `ApplyWorkspaceBaseline`,
      `SetWorkspacePersistedContent`, `RunContentChangedWorker`, `WorkspaceEditTarget`) into package-owned AvalonEdit
      extensions; the `RunContentChangedWorker` backup feature stays host-side.
      Port `WorkspaceTextProjectionTests.cs` (projection behavior).
- [x] **[NEW]** `TextDocumentFormatterProvider` -> a bridging location (it adapts `Core.Formatting.ITextDocumentFormatter`
      to `LanguageServer.Abstractions.ITextFormattingProvider`). If `AvalonEdit.IntelliSense` or a small
      `Nickelony.IDE` bridge package references `LanguageServer.Abstractions`, move it there; otherwise leave
      host-side (low priority).
- [x] Rewrite `StudioSilentActionService`'s callers onto the package applier; keep the service itself host-side.

**Gate before Phase 9** (record here):

- [x] **Gate 8-A - FileReloadCoordinator prompt seam.** CONFIRMED 2026-08-31: generic
      `FileReloadCoordinator<TPromptResult>` with `Func<string, TPromptResult> promptReload` and
      `Func<WorkspaceDocumentReloadResult, TPromptResult, WorkspaceDocumentConflictResolutionResult?>? resolveConflict`;
      the host maps WinForms `DialogResult` as the `TPromptResult` (no `DialogResult` in the package).

**Exit criteria:** Workspace package owns reload + applier core; `AvalonEdit` owns the projection adapter; Tomb-Editor
open/save/reload/projection workflows unchanged.

**Phase 8 verification note (met 2026-08-31):**
- Workspace package gained `Documents.FileReloadCoordinator<TPromptResult>` and `Editing.WorkspaceEditApplierCore`
  (+ `WorkspaceEditTargetPreparation`) - a WPF-free preflight/apply/verify/partial-results applier over
  `WorkspaceDocumentReplaceRequest`/`WorkspaceDocumentMutationResult` via an injected replace function.
- Core gained `Editing.TextWorkspaceEditApplicationResult`(+status/target/failure) and `Editing.TextWorkspaceEditTransaction`
  (+`TextWorkspaceDocumentChange`), all without `[SupportedOSPlatform("windows")]`. DEVIATION: `TextEditInputAdapter`
  stayed host-side because it converts `LanguageServer.Abstractions.TextEdit` (Core is dependency-free).
- AvalonEdit gained `Projections.{ITextEditorWorkspaceProjectionHost, TextWorkspaceEditSelectionState,
  TextEditorWorkspaceProjection}` retargeted to `ICSharpCode.AvalonEdit.TextEditor`; `TextEditorBase` now implements
  `ITextEditorWorkspaceProjectionHost` (three members became public: `WorkspaceEditTarget`, `SetWorkspacePersistedContent`,
  `RunContentChangedWorker(string)`). AvalonEdit now references Workspace (topology change).
- Host rewiring: `TextWorkspaceEditApplier`/`TextWorkspaceCommandService`/`TextWorkspaceCommandResult` use the Core
  result types + AvalonEdit selection state (`selectionState.Editor` dropped; restore targets `target.Editor`);
  `EditorDocumentController` uses `FileReloadCoordinator<DialogResult>` + `new TextEditorWorkspaceProjection(editor, editor)`;
  `StudioSilentActionService` routes non-projected completions through `WorkspaceEditApplierCore` (providers unchanged).
  Deleted: `.UI/Editing/{TextWorkspaceEditApplicationResult,TextWorkspaceEditTransaction,TextWorkspaceEditSelectionState}.cs`,
  `ScriptingStudio/{Workspace/TextEditorWorkspaceProjection,Editors/FileReloadCoordinator}.cs`, host `FileReloadCoordinatorTests`.
- Tests: new `Workspace.Tests/{FileReloadCoordinatorTests,WorkspaceEditApplierCoreTests}` (11); AvalonEdit.Tests gained
  `Projections/TextEditorWorkspaceProjectionTests` (4 functional tests ported; benchmark + backup-sidecar + controller +
  find-replace tests stayed host-side - the plain-TextEditor benchmark measures AvalonEdit undo/TextView cost, not the
  projection, so the host benchmark remains the performance gate). TombEditor.Tests lost 5 (4 ported + redundant reload tests).
- Version cycle: preview.14 -> preview.15 (shared `VersionSuffix`); packed all 9 packages, staged to `artifacts/packages`,
  cleared the NuGet cache, bumped all Tomb-Editor Nickelony*Version props.

---

## Phase 9 - Commands package (shortcut system + dispatch)

The nearly-complete shortcut-override system becomes a real package. Depends on Gate 0 decisions for identity/key model.

### Tasks

- [x] Create `Nickelony.IDE.Commands` (WPF-capable).
- [x] Move `StudioCommandDescriptor`, `StudioCommandCatalog`, `ShortcutKey` (renamed `KeyBinding`), `ShortcutBindingService`,
      `ShortcutOverrideCollection`/`Entry`/`BindingSettings`, `ShortcutValidationResult` -> the package, parameterized by
      command identity (see Gates). Swap NLog for injected `ILogger?` (the 5 `Logger.Warn` calls).
- [x] `IShortcutBindingService` moves with it.
- [x] Extract the editor shortcut dispatch loop from `StudioEditorLifecycleCoordinator`
      (keydown -> binding lookup -> canExecute -> execute) as `EditorShortcutDispatcher` in the same package; keep the
      coordinator and the `IMessenger` command-state refresh host-side.
- [x] Port `ShortcutBindingServiceTests.cs` as the conformance suite.

**Gates before Phase 10** (record here):

- [x] **Gate 9-A - Shortcut identity.** DECIDED 2026-08-31: `TCommandId` generic (consistent with the
      `FileReloadCoordinator<TPromptResult>` / `NavigationHistory<TLocation>` precedent). The host instantiates with the
      `UICommand` enum; persistence stays string-based via `SerializedId`. The conformance suite exercises the enum path
      with a test-local `TestCommand`, and the package is also `string`-compatible.
- [x] **Gate 9-B - Shortcut key model.** DECIDED 2026-08-31: WPF `Key`/`ModifierKeys` inside the WPF `Commands` package
      (`net8.0-windows`, `UseWPF=true`). The system is inherently WPF (`KeyEventArgs`, `Key`, `ModifierKeys`, display
      text); there is no non-WPF consumer, so a neutral model would only add a mapping layer.
      DEVIATION from the plan text: the key type kept the name `ShortcutKey` instead of the proposed rename to `KeyBinding`,
      because `System.Windows.Input.KeyBinding` is an existing WPF class and the rename would collide inside a WPF package
      and for WPF consumers.

**Exit criteria:** `Commands` package builds; `ShortcutBindingServiceTests` pass against the package; TombIDE chrome
(`MenuService`/`ToolBarService`) works against the moved service.

**Phase 9 verification note (met 2026-08-31):**
- New `Nickelony.IDE.Commands` package (`net8.0-windows`, `UseWPF=true`, -> `Microsoft.Extensions.Logging.Abstractions`)
  with namespace `Nickelony.IDE.Commands.Bindings`: `ShortcutKey`, `StudioCommandDescriptor<TCommandId>`,
  `StudioCommandCatalog<TCommandId>`, `ShortcutOverrideCollection`/`ShortcutOverrideEntry`/`ShortcutBindingSettings`
  (XML-serialized, unchanged schema), `ShortcutValidationResult`, `IShortcutBindingService<TCommandId>`,
  `ShortcutBindingService<TCommandId>` (NLog `Logger.Warn` -> injected `ILogger?` -> `NullLogger.Instance`; the 5 warnings
  became structured `LogWarning` templates; `ParseBindingSettings`/`RemoveConflictingOverrides` became instance methods;
  the unused `targetCommand` parameter of `RemoveConflictingOverrides` was dropped; CA1854 double-lookup fixed in `Rebuild`),
  and new `EditorShortcutDispatcher<TCommandId>` (keydown -> `FromKeyEventArgs` -> binding lookup -> canExecute -> execute,
  returns handled).
- New `Tests/Nickelony.IDE.Commands.Tests` (WPF MSTest): ported `ShortcutBindingServiceTests` conformance suite
  (14 tests, identity = test-local `TestCommand` enum mirroring `UICommand`) + `EditorShortcutDispatcherTests` (5 tests,
  deterministic via `FakeKeyboardDevice : KeyboardDevice` overriding `GetKeyStatesFromSystem` + `FakePresentationSource`
  because the WPF `KeyEventArgs` ctor requires a non-null `PresentationSource`). 19/19 green.
- Version cycle preview.15 -> preview.16: packed all 10 packages, staged to `artifacts/packages`, cleared the NuGet cache,
  bumped all Tomb-Editor Nickelony*Version props (new `NickelonyIDECommandsVersion`).
- Host rewiring: DI (`AddScoped<IShortcutBindingService<UICommand>>`, `StudioCommandCatalog<UICommand>`,
  `ShortcutBindingService<UICommand>`); `StudioEditorLifecycleCoordinator` now holds an `EditorShortcutDispatcher<UICommand>`
  (the `IMessenger` command-state refresh stays host-side); `MenuService`/`ToolBarService`/`StudioCommandSurfaceBuilder`/
  `StudioMenuStrip`/`StudioToolStrip`/`WorkbenchComposition` use `IShortcutBindingService<UICommand>`; settings store and
  `StudioToolStripItem` doc updated. Deleted the 7 `Shortcuts/` folder files + host `ShortcutBindingServiceTests.cs` (14
  ported); `TombIDE.ScriptingStudio.csproj` + `TombEditor.Tests.csproj` gained the `Nickelony.IDE.Commands` reference.
- Verification: LS full suite green (Core 286, Commands 19, IntelliSense 53, Workspace 55, TextMate 6, AvalonEdit 107,
  AvalonEdit.IntelliSense 35, Lua 151+4 skip, Client 196). Tomb-Editor: ScriptingStudio, .UI, 4 language libs,
  TombLib.Tests, TombEditor.Tests, main TombEditor + TombIDE all 0 errors. TombEditor.Tests 337/337 (was 351; -14 ported).
  TombLib.Tests 874/872 (same 2 pre-existing GC flakes). Affected host suites (chrome, workbench, phase0/4 lifecycle) 100/100.

---

## Phase 10 - Incremental line state and indentation

Generic parser-state cache + indentation contracts. Depends on nothing else.

### Tasks

- [x] `IncrementalLineStateCache<TState>` -> `Core`: generic over a document-change contract (the current
      `LuaDocumentLineParserStateCache` is AvalonEdit-coupled via `TextDocument`/`DocumentChangeEventArgs`; the generic
      form takes an edit delta). Lua supplies the transition parser.
      Add direct cache tests for edits at first/middle/last line, multiline replacements, unchanged prefixes, disposal,
      and concurrent reads.
- [x] Indentation result/context contracts -> `Core`; `PolicyIndentationStrategy` + document-change adapter -> `AvalonEdit`.
      `LuaIndentationStrategy` (policy) and `LuaAutoIndentationStrategy` (adapter) split accordingly.
      Port `LuaIndentationStrategyTests.cs`.

**Exit criteria:** Core/AvalonEdit own the generic cache + strategy adapter; Lua keeps its transition parser and policy.

**Phase 10 verification note (met 2026-08-31):**
- New `Nickelony.IDE.Core.Editing.IncrementalLineStateCache<TState>` (dependency-free; constructed from an
  `ITextSnapshot` + `Func<string, TState, TState>` transition; `GetLineStartState(int)` lazy line-start state lookup with
  line clamping; `ApplyChange(ITextSnapshot, TextIncrementalChange)` preserves states before the first affected line and
  invalidates the remainder; `default!` is the documented no-state sentinel). The document contract is the existing Core
  `ITextSnapshot` + `TextIncrementalChange` (the neutral edit delta), so the cache is AvalonEdit-free and directly testable
  with `StringTextSnapshot`.
- New `Nickelony.IDE.Core.Indentation` contracts: `IndentationContext`, `EnterInsertionContext`,
  `CompletionInsertionContext`, `EnterInsertionResult`, `CompletionInsertionResult`, `IIndentationPolicy`
  (`GetDesiredIndentation`), and static `IndentationTextHelper` (`CreateIndentationUnit`, `GetLeadingWhitespace[Length]`,
  `RemoveSingleIndentLevel`, `BuildIndentation`, `ContainsLineBreak`, `SplitLines` -> `IndentationTextLine`).
- New `Nickelony.IDE.AvalonEdit` types: `Indentation.PolicyIndentationStrategy` (generic `IIndentationStrategy`
  driven by `IIndentationPolicy` + optional `Func<TextDocument, DocumentLine, bool>` smart-indent predicate) and
  `Documents.DocumentLineStateCache<TState>` (wires the Core cache to an AvalonEdit `TextDocument`, translating
  `DocumentChangeEventArgs` into `TextIncrementalChange`; `IDisposable` unsubscribes).
- New tests: Core.Tests `IncrementalLineStateCacheTests` (lazy compute, clamping, empty doc, edits at first/middle/last
  line, multiline replacement, unchanged-prefix preservation via a counting transition, concurrent reads, null guards) +
  `IndentationTextHelperTests` (10). AvalonEdit.Tests `PolicyIndentationStrategyTests` (the two ported `IndentLine_*`
  scenarios with a Lua-like test policy + smart-indent predicate, `IndentLines`, no-op, null guards) +
  `DocumentLineStateCacheTests` (tracking, multiline replacement, preserved prefix, disposal, null guards).
- Host rewiring: `LuaEditorInteractionRules` now uses `ConditionalWeakTable<TextDocument, DocumentLineStateCache<LuaLineParserState>>`
  with a Lua transition lambda; `LuaDocumentLineParserStateCache.cs` deleted. `LuaIndentationStrategy` became
  `IIndentationPolicy` (singleton `Instance`, `GetDesiredIndentation`/`BuildEnterInsertion`/`NormalizeCompletionInsertion`
  take the Core context/result contracts, generic helpers moved to `IndentationTextHelper`); `LuaAutoIndentationStrategy`
  is now a thin adapter over `PolicyIndentationStrategy` (smart-indent predicate stays Lua-side); `LuaEnterInsertionResult.cs`
  and `LuaCompletionNormalizationResult.cs` deleted; `LuaEditor.Completion.cs` uses the Core contracts. Added an explicit
  `Nickelony.IDE.AvalonEdit` PackageReference to `TombLib.Scripting.Lua.csproj`. Host `LuaIndentationStrategyTests`
  updated to the new API (the two adapter `IndentLine_*` tests stay host-side against the real Lua policy).
- Version cycle preview.16 -> preview.17: packed all 10 packages, staged to `artifacts/packages`, cleared the NuGet cache,
  bumped all 8 Tomb-Editor Nickelony*Version props.
- Verification: LS full suite green (Core 309, AvalonEdit 121, Commands 19, IntelliSense 53, Workspace 55, TextMate 6,
  AvalonEdit.IntelliSense 35, Lua 151+4 skip, Client 196). Tomb-Editor: Lua, ClassicScript, GameFlowScript, TRX, .UI,
  TombLib.Tests, TombEditor.Tests, main TombEditor + TombIDE all 0 errors. TombLib.Tests 872/874 (same 2 pre-existing
  GC flakes). TombEditor.Tests 337/337. Host LuaIndentationStrategyTests 5/5.

---

## Phase 11 - Declarative regex highlighting and theme catalog

For embedded DSLs that don't justify TextMate or a language server.

### Tasks

- [x] `RegexHighlightingDefinition` + declarative rule/style records -> `AvalonEdit`.
- [x] `ThemeCatalog<TTheme>` -> `Core` (preloaded themes, name/alias selectors, default selector, deterministic ordering,
      malformed-entry isolation). Keep JSON file discovery, NLog, Tomb paths, category names, bundled themes, and the
      mutable language-specific `ColorScheme` classes in TombLib.
- [x] Rebase the three `SyntaxHighlighting.cs` definitions onto `RegexHighlightingDefinition`; preserve the
      malformed-color and contract tests in the three syntax-highlighting suites and the alias/default tests in
      `LuaThemeConfigurationTests.cs`.

**Exit criteria:** three languages render identically through the shared definition; no duplicated lazy-cache/style
conversion boilerplate.

> **Phase 11 verification note (met 2026-08-31):**
> - `Nickelony.IDE.AvalonEdit.Highlighting` gained `RegexHighlightingDefinition` (abstract `IHighlightingDefinition`;
>   ctor `(name, cacheVersion: Func<int>? = null, fallbackColor: Color? = null)`; lazy `MainRuleSet` with optional
>   cache-version invalidation; owns the empty named colors/properties + `GetNamedColor`/`GetNamedRuleSet` boilerplate;
>   `protected abstract BuildRules()`) plus declarative records `RegexHighlightingRule(Regex, Style)` and
>   `RegexHighlightingStyle(HtmlColor?, IsBold, IsItalic)` with `ToHighlightingColor(Color)` that safely parses colors
>   (malformed/empty -> fallback, default white). Base-ctor cannot reference `this`, so rule building is an overridable
>   method, not a ctor delegate.
> - `Nickelony.IDE.Core.Themes.ThemeCatalog<TTheme>` (dependency-free): ctor `(themes, getName, getAliases,
>   defaultThemeName)`; `Themes` (default-name-first then OrdinalIgnoreCase), `ThemesByLookupName`, `DefaultTheme`
>   (lookup of configured name else first ordered), `TryGetTheme`/`GetTheme` (name or alias, case-insensitive);
>   malformed entries (whitespace/null names, duplicate lookup names) isolated; empty catalog -> `ArgumentException`.
> - Host: ClassicScript/GameFlow/TRX `SyntaxHighlighting` now subclass `RegexHighlightingDefinition` (each keeps only
>   `BuildRules()` + a 1-line `Style(HighlightingObject)`; ClassicScript keeps its `cacheVersion` =
>   `CurrentSnapshotVersion`). `CreateColor`, `_cachedRuleSet`, `Name`, and the empty named-color/properties boilerplate
>   deleted from all three. `LuaThemeRepository` now builds `ThemeCatalog<LuaTheme>` (JSON discovery, NLog, paths,
>   `ConfigurationDefaults.SelectedThemeName`, and the bundled-fallback theme stay host-side; private `LuaThemeCatalog`
>   nested type deleted). Explicit `Nickelony.IDE.AvalonEdit` PackageReference added to the 3 language csprojs.
> - Version preview.17 -> preview.18 (packed 10, staged, cleared cache, bumped 8 Tomb-Editor props).
> - Tests: Core.Tests 324 (was 309; +15 `ThemeCatalogTests`); AvalonEdit.Tests 130 (was 121; +9
>   `RegexHighlightingDefinitionTests`); LS full suite 969 passed + 4 pre-existing skips, 0 failed. Host 19/19 affected
>   (ClassicScript 4 + GameFlow 2 + TRX 4 syntax-highlighting incl. malformed-color + contract; LuaThemeConfiguration 9
>   incl. alias/default). TombLib.Tests 874/872 (same 2 pre-existing GC flakes). TombEditor.Tests 337/337. Builds 0 errors:
>   Lua, ClassicScript, GameFlow, TRX, .UI, ScriptingStudio, TombLib.Tests, TombEditor.Tests, TombEditor, TombIDE
>   (one transient TombLib.Forms `_wpftmp` flake cleared with the standard build-server shutdown + clean + standalone
>   rebuild).

---

## Phase 12 - JSON Schema package (isolated)

Schema-derived completion/hover/highlighting for JSON and JSON5 editors. `Newtonsoft.Json.Schema` must not enter
Core or IntelliSense.

### Tasks

- [x] Create `Nickelony.IDE.JsonSchema` (isolated; references `Newtonsoft.Json.Schema`).
- [x] Move `SchemaTraversal` (cycle-safe traversal) + `TRXGameFlowSchemaService` index-building into
      `JsonSchemaIndexBuilder`, property descriptors, constants, descriptions, and an explicit load result with
      diagnostics. Accept schema objects/readers; remove static file paths and NLog.
- [x] TRX collection/property/keyword category mapping remains a Tomb adapter.
- [x] Port `TRXGameFlowSchemaServiceTests.cs`; add cycle and external-reference fixtures. Define `$ref`, recursive
      schemas, `oneOf`/`anyOf`/`allOf`, `items`, dialect differences, duplicate precedence, and external references.

**Exit criteria:** JsonSchema package owns schema traversal + indexing; TRX completion/hover/highlighting unchanged.

> **Phase 12 verification note (met 2026-08-31):**
> - New isolated package `Nickelony.IDE.JsonSchema` (net8.0; references only `Newtonsoft.Json.Schema`
>   4.0.1; no Core/IntelliSense coupling). Registered in slnx `/src/` + `Tests/Nickelony.IDE.JsonSchema.Tests`
>   (net8.0 MSTest, 18 tests).
> - API: `JsonSchemaIndexBuilder` (instance; `Build(JSchema)`, `Build(JToken)`, `Build(TextReader,
>   JSchemaReaderSettings? = null)` - parse and read failures surface as result diagnostics, never thrown),
>   `JsonSchemaIndex` (Properties + Constants in read-only owned storage), `JsonSchemaPropertyDescriptor`
>   (Name/Types/Description/IsArray), `JsonSchemaPropertyType` (the seven JSON types), `JsonSchemaIndexResult`
>   (Succeeded/Index/Diagnostics, internal ctor). Internal `SchemaTraversal` moved verbatim (cycle-safe:
>   Properties -> Items -> OneOf/AnyOf/AllOf -> Ref). Both `definitions` and `$defs` sections walked in that order;
>   first-occurrence deterministic order (root then definitions); malformed definition entries isolated with a
>   diagnostic. No file paths, no NLog.
> - Host: `TRXGameFlowSchemaService` keeps file loading, load states, and NLog; it builds via
>   `new JsonSchemaIndexBuilder().Build(StreamReader)` and maps the index through the Tomb adapter
>   (`TRXGameFlowProperty` conversion + collections/properties/constants keyword categorization derived from
>   `IsArray`). `SchemaTraversal.cs` deleted from TombLib; the direct `Newtonsoft.Json.Schema` PackageReference was
>   removed from the TRX csproj (now transitive); `Nickelony.IDE.JsonSchema` PackageReference added.
> - Version preview.18 -> preview.19 (packed 11 packages, staged, cleared cache, bumped 9 Tomb-Editor props incl.
>   new `NickelonyIDEJsonSchemaVersion`).
> - Tests: package 18/18 (ported DefsRefs/OnlyDefs/Duplicate/Descriptions + new recursive-cycle, `items`,
>   `oneOf`/`anyOf`/`allOf`, draft-04 vs 2020-12 dialect, external-reference via in-memory `JSchemaResolver`,
>   unresolvable-external-ref failure, invalid-JSON failure, malformed-definition isolation, JToken overload,
>   null guards). LS full suite 987 passed + 4 pre-existing skips, 0 failed (Core 324, Commands 19, IntelliSense 53,
>   Workspace 55, AvalonEdit 130, TextMate 6, IntelliSense 35, JsonSchema 18, Lua 151+4skip, Client 196). Host TRX
>   suites 60/60 (schema service/model/syntax-highlighting/settings/replacer/tooltips/completion/hover/json5), plus
>   10/10 re-run after the csproj cleanup. TombLib.Tests 870/872 (same 2 pre-existing GC flakes; total 874 -> 872
>   because the two pure index tests moved to the package). TombEditor.Tests 337/337. Builds 0 errors: TRX, .UI,
>   ClassicScript, GameFlow, Lua, ScriptingStudio, TombLib.Tests, TombEditor.Tests, TombEditor, TombIDE.

---

## Phase 13 - Tooling / process runner

Generic external-process execution for compiler/formatter/linter/generator integration.

### Tasks

- [x] Create `Nickelony.IDE.Tooling` (or `Nickelony.Tooling.Processes` - see Gate).
- [x] `IProcessRunner` + immutable request/result records: working directory, environment, encodings, timeout,
      cancellation, process-tree termination. Not a thin `System.Diagnostics.Process` mirror.
- [x] Rebuild the two `CompilerProcess` abstractions on it; keep `NGCompiler`/`TR4Compiler`/`ScriptCompiler` batch
      generation, staging directories, output copying, and log-file interpretation in TombLib.
- [x] Port `ClassicScriptCompilerProcessTests` / `ScriptCompilerProcessTests` as the conformance suite.

**Gate before Phase 14** (record here):

- [x] **Gate 13-A - Package naming/scope.** DECIDED 2026-08-31: `Nickelony.IDE.Tooling`, kept inside the
      TextEditor family (parallel to the other leaf packages). The process runner is generic in spirit, but
      keeping it in the family matches the plan's leaf-package layout and avoids a separate `Nickelony.Tooling`
      root before a real external consumer exists.

**Exit criteria:** process execution testable without launching real processes; compilers use the shared runner.

> **Phase 13 verification note (met 2026-08-31):**
> - New leaf package `Nickelony.IDE.Tooling` (net8.0, dependency-free; no Core/IntelliSense coupling).
>   Registered in slnx `/src/` + `Tests/Nickelony.IDE.Tooling.Tests` (net8.0 MSTest, 14 tests). The package
>   exposes `InternalsVisibleTo` for its test project so the runner orchestration is testable without launching
>   real processes.
> - API: `IProcessRunner` (`Run` -> `ProcessRunResult` with cancellation, `Start` -> `IProcessHandle`),
>   `ProcessRunner` (sealed; internal `IProcessLauncher` seam + `ProcessHandle` wrapping
>   `System.Diagnostics.Process`), `ProcessRunRequest` (immutable record: required `FileName`, `Arguments`,
>   `WorkingDirectory`, `EnvironmentVariables`, `UseShellExecute`, output redirects + encodings, `Timeout`),
>   `ProcessRunResult` (immutable record: `Started`/`ExitCode`/`StandardOutput`/`StandardError`/`TimedOut`/
>   `Cancelled`), `IProcessHandle` (`WaitForExit`, timed `WaitForExit`, `Kill`, `KillEntireProcessTree`, `ExitCode`,
>   captured output). The runner owns the timeout -> tree-kill -> single-kill fallback -> wait orchestration
>   (moved verbatim from `ScriptCompiler.TerminateProcessTree`), cancellation, and output capture. `Run` returns
>   `Started=false` when the shell produces no process and propagates start exceptions; `Start` throws when no
>   process is produced.
> - Host: both `CompilerProcess.cs` seam files deleted from TombLib. `NGCompiler`/`TR4Compiler`/`ScriptCompiler`
>   now type against `IProcessRunner` (private static `ProcessRunner` instance per class); they keep batch
>   generation, staging directories, output copying, and log-file interpretation. The GameFlow paused/non-paused
>   branch became `Timeout = pause ? null : 300s` on the request; the whole-tree kill fallback is runner-owned.
> - Version preview.19 -> preview.20 (packed 12 packages incl. the new Tooling package, staged, cleared cache,
>   bumped 9 Tomb-Editor props incl. new `NickelonyIDEToolingVersion`).
> - Tests: package 14/14 (ported timeout / tree-kill-fallback / null-process / start-exception / wait-exception
>   tests, plus request handoff, output capture, cancellation, exit code, and null guards). LS full suite 1001
>   passed + 4 pre-existing skips, 0 failed (Core 324, Commands 19, IntelliSense 53, Workspace 55, AvalonEdit 130,
>   AvalonEdit.IntelliSense 35, TextMate 6, JsonSchema 18, Tooling 14, Lua 151+4skip, Client 196; one transient
>   Client flake `PumpDiagnosticsAsync_CoalescesRepeatedUpdatesWhileCallbackPumpIsBusy` passed on re-run 196/196).
>   Host compiler suites 17/17 (ClassicScript 11 + GameFlow 6; the 2 GameFlow timeout tests moved to the
>   package). TombLib.Tests 868/870 (same 2 pre-existing GC collectibility flakes; total 872 -> 870 because the
>   two timeout tests moved to the package). TombEditor.Tests 337/337. Builds 0 errors: ClassicScript,
>   GameFlowScript, UI, Lua, TRX, ScriptingStudio, TombLib.Tests, TombEditor.Tests, TombEditor, TombIDE.

---

## Phase 14 - View lease (transient editor views)

Extracts the RAII view-lease primitive after the editor seam (Phase 4/8) lands.

### Tasks

- [x] `TextEditorViewLease` + `IEditorViewLease` + `EditorViewLeaseOptions` + `EditorOpenDisposition` +
      `EditorViewAttachResult`/`EditorViewAttachStatus` + `IEditorViewHost` -> `AvalonEdit` (next to the projection
      adapter). Consumes `IWorkspaceDocumentBridge` + a host abstraction; close-transient-view/restore-previous become
      host callbacks (`Func<bool> closeView`, `Action activateEditor`).
- [x] Rewrite `StudioSilentActionService` on top of it; keep the service host-side.
- [x] Confirm relationship to Workspace `OpenReservation`/`DestinationReservation`/`OperationRegistration` (those are
      store-internal coordination, NOT view leases - do not conflate).

**Exit criteria:** lease is package-owned and host-agnostic; silent-save workflow behavior unchanged.

> **Phase 14 verification note (met 2026-08-31):**
> - The view-lease contract moved to `Nickelony.IDE.AvalonEdit.Projections` (next to the projection adapter):
>   public `EditorOpenDisposition` (Persistent/Transient), `EditorViewLeaseOptions` (record struct, Disposition
>   defaults to Persistent), `IEditorViewLease : IDisposable` (DocumentKey/DocumentId/Disposition/IsActive),
>   `EditorViewAttachResult`/`EditorViewAttachStatus` (Attached/AlreadyAttached/Unavailable), `IEditorViewHost`
>   (Attach(snapshot, options)), and the concrete `TextEditorViewLease`. The lease is host-agnostic RAII: it takes a
>   `WorkspaceDocumentSnapshot` (for identity), the disposition, `acquiredView`, and two host callbacks -
>   `Func<bool> closeView` (closes the leased transient view; the host encodes its ContainsEditor + TryCloseEditor
>   guard) and `Action activateEditor` (restores the previously active editor; host encodes ContainsEditor +
>   ActivateEditor). Dispose closes an acquired transient view then restores the previous editor; idempotent via
>   IsActive. The feature consumes `IWorkspaceDocumentBridge` (already in Workspace) through the host view-host
>   implementation; the lease itself does not reference the bridge.
> - Host: `EditorViewLease.cs` deleted from TombIDE.ScriptingStudio. `DocumentControllerTextEditorHost` implements the
>   package `IEditorViewHost` and builds the lease with the two callbacks; `StudioSilentActionService` stays host-side
>   and keeps its API (CaptureFileState/CaptureSourceFileState/CreateCompletion/Complete), typing against the package
>   lease types with identical behavior. `DocumentControllerTextEditorHost` + `StudioSilentActionService` +
>   `TombEditor.Tests` gained direct `Nickelony.IDE.AvalonEdit` package references.
> - Confirmed (Task 3): Workspace `OpenReservation` (waits for an in-progress document open), `DestinationReservation`
>   (waits for a rename/save-as destination), and `OperationRegistration` (tracks an active operation + its semaphore
>   gates) are all internal store coordination primitives - NOT view leases. The view lease is a UI-level RAII
>   primitive over editor views; no conflation.
> - Version preview.20 -> preview.21 (packed 12 packages, staged, cleared cache, bumped 10 Tomb-Editor props).
> - Tests: package AvalonEdit.Tests 135 (130 + 5 new `TextEditorViewLeaseTests` covering transient-close+restore,
>   persistent no-close+restore, non-acquired no-close+restore, snapshot identity/disposition, and restore-after
>   close-failure). LS full suite green (Core 324, Commands 19, IntelliSense 53, Workspace 55, AvalonEdit 135,
>   AvalonEdit.IntelliSense 35, TextMate 6, JsonSchema 18, Tooling 14, Lua 151+4skip, Client 196; the same transient
>   Client flake `PumpDiagnosticsAsync_CoalescesRepeatedUpdatesWhileCallbackPumpIsBusy` passed 196/196 on standalone
>   re-run). Host lease suites 4/4 (EditorViewLeaseTests + StudioSilentActionServiceLeaseTests). TombEditor.Tests
>   337/337. TombLib.Tests 868/870 (same 2 pre-existing GC collectibility flakes). Builds 0 errors: ScriptingStudio,
>   UI, TombEditor.Tests, TombEditor, TombIDE.

---

## Phase 15 - Markdown tooltip rendering (optional, gated)

Replaces MdXaml only if the workarounds hurt. Depends on Gate.

### Tasks

- [x] Prototype a Markdig-based drop-in replacement of `MarkdownToolTipRenderer.CreateContent` (fenced code, inline
      code, links, headings, lists, blockquotes, thematic breaks; plain-text fallback preserved) in a new
      `Nickelony.IDE.AvalonEdit.Markdown` (or `Nickelony.WPF.Markdown`) package.
- [x] Delete the placeholder round-trip, `Tag == "CodeSpan"` post-scan, and scheme-gated-hyperlink machinery.
- [x] Run `MarkdownToolTipRendererTests` against the new renderer byte-for-byte.

**Gate before Phase 16** (record here):

- [x] **Gate 15-A - Proceed with Markdig?** Only if tooltip theming/`CodeSpan` fragility actually hurts. If tooltips
      look fine today, leave MdXaml and skip this phase.

**Exit criteria (if taken):** MdXaml + MdXaml.Plugins references dropped; conformance tests pass; theming unchanged.

> **Phase 15 verification note (met 2026-08-31):**
> - New leaf package `Nickelony.IDE.AvalonEdit.Markdown` (net8.0-windows, UseWPF) owns the markdown-to-FlowDocument
>   renderer, parsing with Markdig 1.3.2 (AdvancedExtensions: CommonMark plus tables, strikethrough, autolinks).
>   The renderer handles fenced/indented code (read-only AvalonEdit `TextEditor` in a `BlockUIContainer`), inline
>   code (`InlineUIContainer`), links (`Hyperlink` with scheme gating), headings, bullet/ordered lists, blockquotes,
>   thematic breaks, and tables natively - the placeholder round-trip, `Tag == "CodeSpan"` post-scan, and
>   scheme-gated-hyperlink machinery are gone. Theming is a `MarkdownToolTipTheme` record (fonts, sizes, brushes,
>   code blend ratios, heading scales, block spacing); behavior is a `MarkdownToolTipOptions` record (scrolling,
>   supported hyperlink schemes, and an `InstallCustomHighlighting` hook so a host can install TextMate/Lua-fallback
>   highlighting on code editors). Plain-text fallback is preserved. Public API: `CreateContent`,
>   `CreatePlainTextContent`, `CreateCodeBlockEditor`. Package references only AvalonEdit + Markdig (no Nickelony
>   package dependency).
> - Host: `TombLib.Scripting.UI/Rendering/MarkdownToolTipRenderer.cs` became a thin shim that maps the host palette
>   (`TextEditorColorPalette`/`ToolTipDefaults`/`BrushHelpers`) and the Lua TextMate + `LuaFallbackHighlightingLoader`
>   hook onto the package theme/options; API unchanged (`CreateContent`/`CreatePlainTextContent`/internal
>   `CreateCodeBlockEditor`/`NormalizeLineEndings`). The `MdXaml` package reference was dropped from
>   `TombLib.Scripting.UI.csproj` (no `MdXaml.Plugins` was ever referenced); `Nickelony.IDE.AvalonEdit.Markdown`
>   added. The host `MarkdownToolTipRendererTests` (code-block focusability) passes against the package renderer.
> - Package tests: new `Nickelony.IDE.AvalonEdit.Markdown.Tests` - 18 conformance tests (fenced code, inline
>   code, http/autolink/unsupported-scheme links, heading scaling, bullet + ordered lists, blockquote, thematic
>   break, bold/italic/strikethrough, table, plain-text fallback, code-block focusability, highlighting hook) - all
>   pass.
> - LS full suite green across all 13 test projects (AvalonEdit.Markdown 18, AvalonEdit 135, AvalonEdit.IntelliSense
>   35, TextMate 6, Commands 19, Core 324, IntelliSense 53, JsonSchema 18, Tooling 14, Workspace 55, Lua 151+4skip,
>   Client 196; no transient Client flake this run).
> - Version preview.21 -> preview.22 (packed all 13 packages incl. the new Markdown package, staged nupkg+snupkg,
>   cleared the local Nickelony cache, bumped all 11 Tomb-Editor props incl. the new
>   `NickelonyIDEAvalonEditMarkdownVersion`).
> - Host verification: builds 0 errors (UI, TombEditor.Tests, ScriptingStudio, TombEditor, TombIDE; the WPF temp-
>   project `.g.cs` stale-obj issue needed an obj clean, unrelated to this phase). TombEditor.Tests 337/337.
>   TombLib.Tests 868/870 (same 2 pre-existing GC collectibility flakes, pass in isolation).
> - Exit criteria met: MdXaml reference dropped; conformance tests pass; theming unchanged (same fonts, sizes,
>   blend ratios, palette mapping, link color, code-block sizing).

---

## Phase 16 - Consolidation and cleanup

- [x] Delete all moved `.UI` / `ScriptingStudio` source files and their now-dead tests from Tomb-Editor.
- [x] Re-audit remaining `.UI`/language surfaces for anything the plan missed (the `RawStringProbe` stale solution
      entry noted in the review is still outstanding; build consumer projects individually).
- [x] Re-run the full `Nickelony.*` test suite in the LanguageServer repo; repack the whole family with a bumped
      `VersionSuffix`; clear `~\.nuget\packages\...`; rebuild Tomb-Editor consumers.
- [x] Update the `Extraction/` audit documents to record what shipped and what was intentionally left host-side.

> **Phase 16 verification note (met 2026-08-31):**
> - Cleanup: confirmed via git status that every moved `.UI`/`ScriptingStudio` source file and its now-dead test
>   suite was deleted during its phase; no leftovers remain. The remaining `.UI`/ScriptingStudio sources are the
>   intentionally host-side surface (host orchestration, WPF views, language-specific services, and the recorded
>   stay-host-side items: `TextEditorStatusPresentation`, `TextDocumentFormatterProvider`, `TextEditInputAdapter`,
>   `StockLevelNameWriter`, Lua TextMate/fallback highlighting, `MarkdownToolTipRenderer` shim). Removed the stale
>   `TombEditor.Tests/` build-output folder and the stray `phase13-te-tests.log`.
> - Re-audit: no `MdXaml`, no `DarkTreeNode` in language libraries, no stale `.UI.{ContentNodes,Requests,Threading,
>   Cleaning}` namespace references anywhere; NLog remains only in legitimate host-side files. The stale
>   `RawStringProbe` entry was removed from `Tomb Editor.sln`, and the **full solution now builds with 0 errors**
>   (previously it failed only on that entry). Consumer projects built individually all 0 errors.
> - Version cycle: `VersionSuffix` preview.22 -> preview.23; packed all 13 packages (13 nupkg + 13 snupkg staged to
>   `artifacts/packages`); cleared `~\.nuget\packages\nickelony.*`; bumped all 11 Tomb-Editor props.
> - Full `Nickelony.*` suite green (13 test projects): AvalonEdit.Markdown 18, AvalonEdit 135, AvalonEdit.IntelliSense
>   35, TextMate 6, Commands 19, Core 324, IntelliSense 53, JsonSchema 18, Tooling 14, Workspace 55, Lua 151+4skip,
>   Client 196. Tomb-Editor consumers (UI, ClassicScript, GameFlowScript, Lua, TRX, ScriptingStudio, TombLib.Tests,
>   TombEditor.Tests, TombEditor, TombIDE) all 0 errors. TombEditor.Tests 337/337; TombLib.Tests 868/870 (same 2
>   pre-existing GC collectibility flakes, pass in isolation); host MarkdownToolTipRendererTests 1/1.
> - Audit docs updated to record shipment status (see the appended "Phase 16 shipment record" sections).

---

## Phase 17 - Post-consolidation follow-up: un-opinionated kernels and service folds

Post-Phase-16 re-audit filtered the "new findings" shortlist against a strict bar: only
un-opinionated, non-personalized, library-fitting candidates were accepted. Two real-value
kernels, two de-opinionated persistence/presentation kernels, and two service folds shipped.
Version bumped `preview.23` -> `preview.24`.

### Shipped

- [x] **#3 Bookmark persistence seam** (`AvalonEdit.Bookmarks`): `IBookmarkStore` (host-chosen storage
      contract), `BookmarkSidecarStore` (default sidecar implementation over Core's new
      `SidecarLineFile` kernel), `BookmarkStoreExtensions.SaveBookmarks/RestoreBookmarks`
      (coordinator <-> store bridge). `SidecarLineFile` -> `Core.Persistence` (extension-parameterized,
      delete-on-empty, tolerant restore). Host `BookmarkFilePersistence.cs` deleted; `TextEditorBase`
      now holds `IBookmarkStore` (default `BookmarkSidecarStore`). Anyone who does not want sidecars
      implements `IBookmarkStore` against their own storage.
- [x] **#4 `TextEditorViewService` folded** (not extracted as a service): the point->offset family
      (`GetOffsetFromPoint`, `GetWordFromOffset`, `TryMoveCaretToMousePosition`) -> `AvalonEdit.Navigation`
      `EditorNavigationHelper` extensions; the line/selection ops (`SelectLine`, `ReplaceLine`,
      `ReplaceContent`, `ResetSelection`, `ResetSelectionAt`) -> `AvalonEdit.Editing`
      `TextEditorLineOperations` extensions. `TextEditorBase` public API now delegates statically;
      host `TextEditorViewService.cs` + its composition entry deleted.
- [x] **#5 `TextDefinitionNavigationService` folded**: `TryGoToDefinition`/`TryGoToObject` ->
      `AvalonEdit.IntelliSense.Navigation` `TextDefinitionNavigation` extensions; host
      `TextDefinitionNavigationService.cs` + composition entry deleted.
- [x] **#6 Line-service base** (`Core.Comments`): `TextLineSyntaxService` base providing
      `IsEmptyOrComments`/`RemoveComments`/`EscapeComments` driven by a `CommentSyntax`. The three
      host line services (`ClassicScriptLineService`, `GameFlowScriptLineService`, `TRXLineService`)
      now derive from it; per-language delimiters stay host-side.
- [x] **#2 Diagnostics hit-test kernel** (`IntelliSense.Diagnostics`): WPF-free `DiagnosticHitTester`
      (offset/range selection, line fallback, injectable severity labels, combined-message builder).
      Host `TextDiagnosticToolTipService` delegates to it; the `Error:`/`Warning:` prefixes are now
      injectable (localization-ready).
- [x] **#8 Long-bracket strings** (`Core.Comments`): `StringLiteralStyle.LongBracketQuoted` +
      `CommentScanner` support for `[[ ]]`/`[=[ ]=]` openers/closers (matching equals count). Lua's
      `LuaLineParser` stays host-side (language parser), but the generic capability now exists for
      any consumer.

### Tests

- Core.Tests: `CommentHelperLongBracketTests` (10), `SidecarLineFileTests` (9), `TextLineSyntaxServiceTests`
  (7). IntelliSense.Tests: `DiagnosticHitTesterTests` (12). AvalonEdit.Tests:
  `BookmarkSidecarStoreTests` (5).

### Verification (preview.24)

- LS suites green: Core 350 (26 new), AvalonEdit 140 (5 new), IntelliSense 65 (12 new); full 13-project
  suite green.
- Version cycle: `VersionSuffix` preview.23 -> preview.24; packed all 13 packages (nupkg+snupkg staged
  to `artifacts/packages`); cleared `~\.nuget\packages\nickelony.*`; bumped all 11 Tomb-Editor props.
- Tomb-Editor consumers 0 errors: .UI, ClassicScript, GameFlowScript, TRX, Lua, ScriptingStudio,
  TombLib.Tests, TombEditor.Tests, TombEditor, TombIDE. Full `Tomb Editor.sln` build: 0 errors.
- TombEditor.Tests 337/337; TombLib.Tests 868/870 (same 2 pre-existing GC flakes, pass in isolation).

---

## Open decisions (all surfaced as gates above)

| Gate | Decision | Recommended |
|---|---|---|
| 0-A | Editor seam: `ICSharpCode.AvalonEdit.TextEditor` vs `ITextEditorFeatureHost` | DECIDED: plain TextEditor; hook-driven controllers need no seam; keep `ITextEditTarget` + `contentChanged` hooks |
| 0-B | `AvalonEdit.IntelliSense` real package vs reference on AvalonEdit | DECIDED: real leaf package |
| 0-C | Logging policy for moved code | DECIDED: MEL (`Microsoft.Extensions.Logging.Abstractions`, injected `ILogger?` -> `NullLogger.Instance`) in leaf packages; Core/IntelliSense/Workspace stay dependency-free via `TextEditorRequestOutcome` |
| 0-D | Create `IntelliSense.Tests` first | DECIDED: created in Phase 0 |
| 2-A | Completion kernel semantics (sync/async, text edits, offsets) | kernel owns all three |
| 3-A | Unify supersession + latest-wins into one Core primitive | yes, unify |
| 3-B | Identifier policy shape (`IdentifierCharacterPolicy` + affinity) | yes |
| 4-A | `EditorCompletionTriggerHelper` input: `bool` vs `ModifierKeys` | DECIDED 2026-08-31: `bool isCtrlDown` |
| 8-A | FileReloadCoordinator prompt seam | DECIDED 2026-08-31: `FileReloadCoordinator<TPromptResult>` + host `DialogResult` mapping |
| 9-A | Shortcut identity: `string` vs `TCommandId` | DECIDED 2026-08-31: `TCommandId` generic; host uses `UICommand` enum, `string` persistence via `SerializedId` |
| 9-B | Shortcut key model: WPF vs neutral | DECIDED 2026-08-31: WPF `Key`/`ModifierKeys` inside `Commands` (package is WPF-capable); `ShortcutKey` name kept (renaming to `KeyBinding` would collide with `System.Windows.Input.KeyBinding`) |
| 13-A | Process runner package name/scope | DECIDED 2026-08-31: `Nickelony.IDE.Tooling` |
| 15-A | Proceed with Markdig replacement | DECIDED 2026-08-31: yes - new `Nickelony.IDE.AvalonEdit.Markdown` package; MdXaml dropped |

## Suggested phase sequencing

```
Phase 0 (gates decided, IntelliSense.Tests created) -> Phase 1 (Core plumbing COMPLETE; version bumped to preview.9)
   -> Phase 2 (IntelliSense contracts + kernel)  [needs 0-D]
   -> Phase 3 (identifier + supersession)        [needs 1, 2; gates 3-A, 3-B]
   -> Phase 4 (AvalonEdit.IntelliSense leaf)     [needs 0-A, 2; gate 4-A]
   -> Phase 5 (TextMate)                         [parallel-safe with 4]
   -> Phase 6 (AvalonEdit Documents/Editing/Nav) [needs 0-A]
   -> Phase 7 (document symbols + outline)       [needs 2]
   -> Phase 8 (Workspace slice)                  [needs 0-A; gate 8-A]
   -> Phase 9 (Commands package)                 [gates 9-A, 9-B; parallel-safe]
   -> Phase 10 (line state + indentation)
   -> Phase 11 (regex highlighting + themes)
   -> Phase 12 (JsonSchema)                      [parallel-safe]
   -> Phase 13 (process runner)                  [gate 13-A; parallel-safe]
   -> Phase 14 (view lease)                      [needs 4/8 editor seam]
   -> Phase 15 (markdown)                        [gate 15-A; optional]
   -> Phase 16 (consolidation)
```

Phases marked parallel-safe can proceed in any order after their dependency gates; phases 10-13 are independent of
the controller work and can be slotted in whenever capacity allows.

---

## Post-extraction follow-up (2026-09-01)

This section records the final package-boundary outcome after the extraction
above completed. It does not rewrite the historical phase records; it is the
authoritative status for the package family as of this date. The executing spec
is `Extraction/TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md`.

### Final package topology

```text
Nickelony.IDE.Core                         (WPF-free, dependency-free)
Nickelony.IDE.IntelliSense                 (WPF-free, -> Core)
Nickelony.IDE.Workspace                    (WPF-free, -> Core)
  Documents / Editing / Projections / Views  (view-host and lease contracts)

Nickelony.IDE.AvalonEdit                   (net8.0-windows, -> Core + AvalonEdit)
  MUST NOT reference Workspace
Nickelony.IDE.AvalonEdit.IntelliSense      (optional leaf)
Nickelony.IDE.AvalonEdit.Markdown          (optional leaf, Markdig)
Nickelony.IDE.AvalonEdit.TextMate          (optional leaf, TextMateSharp)
Nickelony.IDE.Tooling                      (optional leaf, dependency-free)
Nickelony.IDE.Commands                     (optional leaf, WPF)
Nickelony.IDE.JsonSchema                   (experimental optional leaf)

TombIDE.ScriptingStudio owns the AvalonEdit-to-Workspace bridge as internal
host code (no package): TextEditorWorkspaceProjection and the narrowed internal
IAvalonEditWorkspaceProjectionHost. TextWorkspaceEditSelectionState stays in
base Nickelony.IDE.AvalonEdit (AvalonEdit-specific public API).
```

Corrections to earlier phase records (the extraction initially placed these in
base `Nickelony.IDE.AvalonEdit`):

- The view-lease contracts (`EditorViewLease`, `IEditorViewHost`, options,
  disposition, attach result) moved from base AvalonEdit to
  `Nickelony.IDE.Workspace.Views`; the lease is WPF-free and keyed on workspace
  document identity.
- `TextEditorWorkspaceProjection` and `ITextEditorWorkspaceProjectionHost` were
  moved out of the package family entirely into `TombIDE.ScriptingStudio` as
  internal host adapter code (the bridge), so base AvalonEdit no longer
  references Workspace.
- `TextWorkspaceEditSelectionState` moved within base AvalonEdit from a
  `Projections` namespace to `Editing`.

### JsonSchema outcome

`Nickelony.IDE.JsonSchema` stayed experimental as a vocabulary package (the
primary path, not the host-local fallback). It is named and documented as a
schema-wide **vocabulary index**, not a context-aware completion engine, and
remains an experimental extras tier until a second real consumer or a stable
contract justifies promotion.

### Package tiers (as documented in the family README)

- Foundations (WPF-free): Core, IntelliSense, Workspace.
- Editor adapters: base AvalonEdit, AvalonEdit.IntelliSense.
- Optional integrations: AvalonEdit.Markdown, AvalonEdit.TextMate, Tooling,
  Commands.
- Experimental extras: JsonSchema.
- Language-server packages: Abstractions, Client, Lua.

Projections and view leases are optional workspace architecture, not a
requirement for using the editor packages; Markdown intentionally brings
Markdig and TextMate intentionally brings TextMateSharp; base AvalonEdit does
not depend on Workspace.
