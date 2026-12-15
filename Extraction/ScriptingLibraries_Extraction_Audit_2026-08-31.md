# Scripting Libraries Extraction Audit

Date: 2026-08-31
Scope: `TombLib.Scripting.ClassicScript`, `TombLib.Scripting.GameFlowScript`, `TombLib.Scripting.Lua`, `TombLib.Scripting.TRX` -> `Nickelony.TextEditor.*` (LanguageServer) extraction candidates.
Origin: Salvaged subagent report (the only one of four parallel audit passes that completed before the model usage limit was hit). The UI-plan verification, ScriptingStudio audit, and package-layer-fit passes failed with HTTP 429 and produced no output; those gaps must be re-run.

## Existing boundaries (verified against both indexes)

- `Nickelony.TextEditor.Core` already owns snapshots, ranges, edits, identifier helpers, formatting primitives, and `RequestTokenSource`.
- `Nickelony.TextEditor.IntelliSense` already owns `TextCompletionItem` and hover, definition, diagnostics, and signature-help contracts. It lacks completion-provider/session, semantic-token, and document-symbol contracts.
- `Nickelony.TextEditor.AvalonEdit` is the correct home for AvalonEdit-only rendering and adapters, but currently does not reference IntelliSense. Rendering IntelliSense models should therefore use an optional `Nickelony.TextEditor.AvalonEdit.IntelliSense` leaf package.
- `Nickelony.TextEditor.Workspace` is WPF-free and is not a suitable home for language-editor rendering, process execution, or schema dependencies.
- There is no `Nickelony.TextEditor.IntelliSense.Tests` project. It should precede any new public IntelliSense contracts.

## Credible candidates

### 1. Completion contracts and session kernel (first extraction)

**Evidence:** The three coordinators at
`TombLib/TombLib.Scripting.ClassicScript/Completion/ClassicScriptCompletionSessionCoordinator.cs` (L22),
`TombLib/TombLib.Scripting.GameFlowScript/Completion/GameFlowCompletionSessionCoordinator.cs` (L13), and
`TombLib/TombLib.Scripting.TRX/Completion/TRXCompletionSessionCoordinator.cs` (L12)
repeat provider invocation, current-word filtering, replacement-range calculation, and open/close/no-op decisions. They are created by
`ClassicScriptLanguageServices.cs` (L86), `GameFlowLanguageServices.cs` (L75), and `TRXLanguageServices.cs` (L90).

**Extraction:** Move `ITextCompletionProvider`, `TextCompletionContext`, `TextCompletionTrigger`, `TextCompletionFilter`, and `TextCompletionSessionDecision` from `TombLib.Scripting.UI` into `Nickelony.TextEditor.IntelliSense.Completion`. Add a small `CompletionSessionKernel` operating on snapshots, `TextCompletionItem`, filter text, and a `TextRange`. Keep trigger eligibility, ClassicScript include discovery, JSON5 context, and language catalogs in TombLib.

**Value/risk/tests:** Supplies the missing completion-provider layer to any IDE and removes three parallel session implementations. Effort is medium; the main risks are synchronous vs asynchronous providers, explicit completion text edits, cancellation, and boundary offsets. Migrate the tests in `ClassicScriptCompletionSessionCoordinatorTests.cs`, `GameFlowCompletionSessionCoordinatorTests.cs`, and `TRXCompletionSessionCoordinatorTests.cs`.

### 2. Caret-centered token-span resolution

**Evidence:** Four implementations scan around a caret with slightly different host types:
`ClassicScriptLineService.GetWordAtOffset` (L25), `GameFlowHoverProvider.GetWordFromOffset` (L53), `LuaEditorInteractionRules.TryGetDefinitionWordBounds` (L142), and `TextAnalysisService.GetCurrentWordBeingTyped` (L101).

**Extraction:** Extend the existing `IdentifierHelper` in `Nickelony.TextEditor.Core`, rather than adding a competing utility. A `TryGetContainingSpan(ITextSnapshot, offset, IdentifierCharacterPolicy, affinity)` API should return `TextRange`; language policy supplies start/part predicates and whether quotes or punctuation belong to the token.

**Value/risk/tests:** Hover, definition, completion, rename, and selection all need this. Effort is low-medium. Test empty text, document end, both token edges, invalid offsets, CRLF, quoted JSON keys, underscores, and Unicode behavior.

### 3. Superseding asynchronous request coordination

**Evidence:** `LuaDefinitionNavigationController.TryNavigateAsync` (L29) combines cancellation, a monotonically increasing request token, document version, and session generation before publishing a result. ClassicScript completion independently uses `_latestRequestId` and cancellation; Lua hover and signature flows follow the same stale-result pattern. The resolved definition is consumed through `LuaDocumentLifecycleCoordinator.cs` (L123).

**Extraction:** Extend or compose the existing Core `RequestTokenSource` with a `SupersedingRequestSource` returning a disposable request lease containing its token and linked cancellation token. The host supplies an opaque request stamp or current-state predicate; Core must not know about `LuaEditor`, document versions, or session generations.

**Value/risk/tests:** Third-party editors need this for every latency-sensitive IntelliSense request. Effort is medium; cancellation/disposal races are the main risk. Cover overlapping requests, external cancellation, explicit invalidation, document/session changes, late faults, and disposal. Preserve the navigation behavior covered by `LuaEditorIntelliSenseStateTests.cs` (L275).

### 4. Semantic-token model and AvalonEdit renderer

**Evidence:** `LuaSemanticTokensColorizer.cs` (L14) already has a good generic rendering kernel: styles are resolved once, tokens are grouped by line, visible spans are clamped, and redraws avoid repeated lookup. `LuaEditor.SemanticHighlighting.cs` (L15) exposes the lifecycle; production tokens arrive through `LuaTrackedDocumentStateService.cs` (L76).

**Extraction:** Add style-neutral `TextSemanticToken` and modifier contracts to IntelliSense. Put `SemanticTokensColorizer` and `ISemanticTokenStyleResolver` in `Nickelony.TextEditor.AvalonEdit.IntelliSense`. TombLib retains the Lua token-type-to-theme mapping.

**Value/risk/tests:** Makes LSP semantic highlighting available to any AvalonEdit host and removes the Lua-only renderer. Effort is medium. Preserve `LuaSemanticTokensColorizerTests.cs`, adding malformed/clamped ranges, overlap ordering, modifiers, theme replacement, document-version mismatch, and large-token-set tests.

### 5. Incremental line-state cache and indentation adapter

**Evidence:** `LuaDocumentLineParserStateCache.cs` (L10) preserves states before an edited line, invalidates the remainder, and lazily recomputes parser transitions. It supports interaction checks in `LuaEditorInteractionRules.cs` (L136). `LuaIndentationStrategy.cs` (L12) produces pure insertion/normalization results, while `LuaAutoIndentationStrategy.cs` (L8) is the AvalonEdit adapter.

**Extraction:** Put a generic `IncrementalLineStateCache<TState>` and indentation result/context contracts in Core. Put a `PolicyIndentationStrategy` and document-change adapter in AvalonEdit. Lua supplies the transition parser and indentation policy; Lua keywords and long-string rules do not move.

**Value/risk/tests:** Useful for multiline comments, lexical state, indentation, folding, and highlighting in small language editors. Effort is medium. Existing `LuaIndentationStrategyTests.cs` cover policy behavior; add direct cache tests for edits at the first/middle/last line, multiline replacements, unchanged prefixes, disposal, and concurrent reads.

### 6. JSON Schema traversal and editor index

**Evidence:** `SchemaTraversal.cs` (L11) performs cycle-safe traversal. `TRXGameFlowSchemaService.cs` (L18) builds property/type/description/constant indexes used by `TRXGameFlowCompletionService.cs` (L25), `TRXGameFlowHoverService.cs` (L26), and `SyntaxHighlighting.cs` (L27).

**Extraction:** Create an isolated `Nickelony.TextEditor.JsonSchema` package because `Newtonsoft.Json.Schema` must not enter Core or IntelliSense. Expose `JsonSchemaIndexBuilder`, property descriptors, constants, descriptions, and an explicit load result with diagnostics. Accept schema objects/readers; remove static file paths and NLog. TRX collection/property keyword categories remain a Tomb adapter.

**Value/risk/tests:** JSON and JSON5 editors can derive completion, hover, and highlighting from schemas. Effort and risk are medium-high because `$ref`, recursive schemas, `oneOf`/`anyOf`/`allOf`, `items`, dialect differences, duplicate precedence, and external references need explicit contracts. Port `TRXGameFlowSchemaServiceTests.cs` and add cycle/external-reference fixtures.

### 7. Document-symbol and outline contracts

**Evidence:** `ClassicScriptNodesProvider.cs` (L12), `GameFlowNodesProvider.cs` (L13), and `TRXNodesProvider.cs` (L15) repeat scanning, filtering, grouping, and projection into `DarkTreeNode`. They are instantiated by `DocumentOutlineNodesProviderFactory.cs` (L30).

**Extraction:** Add `TextDocumentSymbol`, `TextDocumentSymbolKind`, and `ITextDocumentSymbolProvider` to IntelliSense, aligned conceptually with LSP `DocumentSymbol` but independent of protocol DTOs. Return ranges, selection ranges, details, and children. A neutral filtering/tree projection helper may also move; DarkUI conversion remains host-side.

**Value/risk/tests:** Enables outlines, breadcrumbs, and go-to-symbol in any host while removing DarkUI from language libraries. Effort is medium. Rebase `ClassicScriptNodesProviderTests.cs`, `GameFlowNodesProviderTests.cs`, and `TRXNodesProviderTests.cs` onto neutral symbols.

### 8. External tool process runner

**Evidence:** ClassicScript and GameFlow contain parallel `CompilerProcess.cs` abstractions, consumed by `NGCompiler.CompileCore` (L81), `TR4Compiler.CompileCore` (L40), and `ScriptCompiler.RunCompileWorkflow` (L109). GameFlow has the stronger timeout and process-tree termination behavior.

**Extraction:** Use a dependency-isolated `Nickelony.TextEditor.Tooling` package, or a broader `Nickelony.Tooling.Processes` package if naming outside the TextEditor family is acceptable. Expose an asynchronous `IProcessRunner`, immutable request/result records, working directory, environment, encodings, timeout, cancellation, and process-tree termination. Do not expose a thin public mirror of `System.Diagnostics.Process`.

**Value/risk/tests:** Compiler, formatter, linter, and generator integration is common IDE functionality. Effort is medium; redirected-output deadlocks, timeout races, Windows tree termination, and encoding are the risks. Reuse `ClassicScriptCompilerProcessTests.cs` and `ScriptCompilerProcessTests.cs`. Batch generation, staging directories, output copying, and log-file interpretation remain Tomb-specific.

### 9. Declarative regex highlighting and theme catalog

**Evidence:** The three `SyntaxHighlighting.cs` definitions duplicate lazy caching, style conversion, and `IHighlightingDefinition` boilerplate. `LuaThemeRepository.cs` (L13) contains reusable alias lookup, deterministic ordering, default resolution, and malformed-file isolation.

**Extraction:** Add `RegexHighlightingDefinition` and declarative rule/style records to AvalonEdit. A small generic `ThemeCatalog<TTheme>` may live in Core, taking preloaded themes, name/alias selectors, and a default selector. Keep JSON file discovery, NLog, Tomb paths, category names, bundled themes, and mutable language-specific `ColorScheme` classes in TombLib.

**Value/risk/tests:** Useful for embedded DSLs that do not justify TextMate or a language server. Effort is low-medium. Preserve malformed-color and contract tests in the three syntax-highlighting suites and alias/default tests in `LuaThemeConfigurationTests.cs` (L49).

## Near misses and rejections

- **Hover, definition, and signature providers:** Keep `ClassicScriptHoverProvider`, `GameFlowHoverProvider`, TRX hover/definition services, and Lua provider adapters local. Their useful contracts already exist as `ITextHoverProvider`, `ITextDefinitionProvider`, and `ITextSignatureHelpProvider`; their implementations are language semantics. Only token spans and request supersession should move.
- **Line/document services:** Keep `ClassicScriptLineService`, `GameFlowScriptLineService`, `TRXLineService`, and their document services. Section recognition, comments, continuation syntax, command arguments, JSON5 recovery, and NCalc evaluation are Tomb formats.
- **File classification:** `ClassicScriptFileClassificationService.cs` classifies Tomb script/string/include conventions. It is not a generic IDE classifier.
- **Formatter implementation:** `ClassicScriptDocumentFormatter.cs` encodes ClassicScript continuation and spacing policy. Generic trailing-whitespace behavior is already covered by LanguageServer's `TrimTrailingWhitespaceFormatter`.
- **String-table parsing and writing:** `ClassicScriptStringTableParser.cs`, `ClassicScriptStringTableWriter.cs`, and the `LanguageStringWriter` classes preserve engine-specific ordering, sections, escaping, and output formats. Keep them local.
- **Resource loaders:** `ClassicScriptCommandsLoader`, `MnemonicDefinitionsLoader`, `ClassicScriptReferenceTableLoader`, resource-path classes, and configuration defaults merely deserialize Tomb-owned schemas and paths. Standard JSON APIs are the reusable layer.
- **Compiler workflows:** `NGCompiler`, `TR4Compiler`, `ScriptCompiler`, `ScriptDirectoryCopier`, batch builders, staging cleanup, and output-copy rules stay local. Extract only process execution.
- **Lua parser and indentation semantics:** `LuaLineParser`, block-opening/dedent recognition, completion normalization rules, and Lua long-string handling stay in Lua. Extract only the generic cache, result contracts, and AvalonEdit adapter.
- **Schema-derived TRX categories:** Mapping schema nodes into TRX collections/properties/constants remains in TRX. The reusable layer ends at a neutral schema index.
- **Color presets and equality code:** The three language `ColorScheme` models and bundled Lua themes are language configuration. Their repeated manual equality is a local record/dictionary refactor, not a public package feature.

## Suggested extraction order

1. Create `Nickelony.TextEditor.IntelliSense.Tests`, then add completion contracts/kernel.
2. Extend `IdentifierHelper` and `RequestTokenSource`; migrate the four languages to prove the low-level APIs.
3. Add document-symbol and semantic-token contracts, followed by the optional `AvalonEdit.IntelliSense` renderer.
4. Extract incremental line state and declarative highlighting.
5. Introduce JSON Schema and process tooling only as isolated optional packages.

This order captures the broadest reusable behavior first without pulling WPF, AvalonEdit, NLog, `Newtonsoft.Json.Schema`, or compiler-process concerns into the dependency-free packages.

## Phase 16 shipment record (appended 2026-08-31)

All nine candidates above shipped across the 16-phase plan (see
`Unified_TextEditor_Extraction_Plan_2026-08-31.md` for the per-phase details):

| Candidate | Shipped as | Phase |
|---|---|---|
| 1. Completion contracts + session kernel | `IntelliSense.Completion.*` contracts + `CompletionSessionKernel` | 2 |
| 2. Caret-centered token-span resolution | Core `IdentifierHelper.TryGetContainingSpan` + `IdentifierCharacterPolicy`/`IdentifierAffinity` | 3 |
| 3. Superseding request coordination | Core `LatestRequestCoordinator` (unified) | 3 |
| 4. Semantic-token model + renderer | `IntelliSense.SemanticTokens` + `AvalonEdit.IntelliSense.SemanticTokensColorizer`; Lua type->theme mapping stays host-side | 2, 4 |
| 5. Incremental line-state + indentation | Core `IncrementalLineStateCache<TState>`/indentation contracts; AvalonEdit `PolicyIndentationStrategy` + `DocumentLineStateCache<TState>` | 10 |
| 6. JSON Schema traversal + index | isolated `Nickelony.TextEditor.JsonSchema` (`JsonSchemaIndexBuilder`) | 12 |
| 7. Document-symbol + outline contracts | `IntelliSense.DocumentSymbols.*`; the four providers stay host-side but return neutral symbols | 2, 7 |
| 8. External process runner | `Nickelony.TextEditor.Tooling` (`IProcessRunner`); both `CompilerProcess.cs` seams deleted | 13 |
| 9. Regex highlighting + theme catalog | AvalonEdit `RegexHighlightingDefinition`; Core `ThemeCatalog<TTheme>` | 11 |

Intentionally left host-side (all recorded in the plan): hover/definition/signature provider implementations,
line/document services, file classification, formatter implementation, string-table parsing/writing, resource
loaders, compiler workflows, Lua parser/indentation semantics, schema-derived TRX category mapping, and color
presets/equality. Version at consolidation: preview.23 (all 13 packages).
