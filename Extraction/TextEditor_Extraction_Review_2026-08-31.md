# Nickelony.IDE Extraction Review (2026-08-31)

Review of the 16-phase TextEditor extraction from Tomb-Editor into the
`Nickelony.IDE.*` package family, based on the local git changes of both
repositories:

- `C:\Users\Nicke\source\repos\LanguageServer` (package family, 13 packages)
- `C:\Users\Nicke\source\repos\Tomb-Editor` (host consumer)

**Overall rating: 8.5 / 10**

The extraction is genuinely generic and un-opinionated (zero product coupling
found in the package source), the code is well designed and well tested, and
the dependency footprint is lean. The weakest dimension is code-footprint
discipline: the move grew the combined source by roughly 2x, of which roughly
half is new test coverage and the rest is the legitimate cost of generality
plus new host glue. No duplication was introduced.

---

## 1. Line and scope accounting

| Metric | Value |
|---|---|
| Package source files | 192 files, 20,110 lines |
| Package test files | 81 files, 12,663 lines |
| LanguageServer net staged | +33,205 / -726 |
| Tomb-Editor net working diff | +12,163 / -20,278 (net -8,115) |
| Tomb-Editor deletion by area | TombLib -4,759; TombIDE -831; 2 obsolete plan docs -4,321 |
| Combined net across both repos | approx. +24k lines (approx. 13.8k source + 12.7k tests) |
| External dependencies | Core / IntelliSense / Workspace / Tooling: zero. AvalonEdit packages: AvalonEdit only. TextMate adds TextMateSharp; Markdown adds Markdig; JsonSchema adds Newtonsoft.Json.Schema |

Key facts that resolve the "did we multiply code" concern:

- **No duplication.** All extracted types were removed from the host; the host
  only consumes the package types (verified by search: every match is a usage,
  zero duplicate definitions).
- The moved code went from ~12.7k host lines to ~20.1k package lines (~1.6x).
  The gap is (a) genuinely new types added during extraction (IBookmarkStore /
  BookmarkSidecarStore, DiagnosticHitTester, TextLineSyntaxService, long-bracket
  comment support, navigation helpers), (b) the real cost of genericization
  (seams, interfaces, optional parameters, null guards, XML docs), and (c)
  ~7k lines of new host glue (compositions, adapters, extension delegation).
- ~12.7k lines are new test coverage.
- The host itself shrank by ~8k lines net; all growth is in the package family
  and tests.

---

## 2. Genericness audit

Scan of all 192 package source files for TombIDE-family references
(`TombIDE|ScriptingStudio|ClassicScript|GameFlow|TombLib|DarkUI|TombRaider|
TombEditor|WadTool|NgXml|TRX`):

- **1 hit in 1 file**, and it is an illustrative XML doc comment ("for example a
  DarkUI or WPF tree") in `DocumentSymbolTreeBuilder.cs`. Zero code coupling.
- Secondary scan (`Lua|Studio|favourite|Tomb|...`) found only doc-comment
  examples (Python/JavaScript/Lua string styles, class names such as
  `SemanticTokensColorizer`).
- Hardcoded keybindings: only conventional defaults (F12, Ctrl+Click,
  Ctrl+Space) inside trigger controllers, and those are parameterized and
  dependency-injected.
- The suspicious-looking pieces are all properly generic when read:
  - `ThemeCatalog<TTheme>`: delegate-driven, fully generic.
  - `EditorCommandCatalog<TCommandId>` / `EditorCommandDescriptor<TCommandId>`:
    generic over command identity.
  - `EditorShortcutDispatcher<TCommandId>`: ctor-injected canExecute/execute.
  - `UnsavedChangesTracker`: pluggable `IChangeMarkerSource`.
  - `TextDefinitionTriggerController`: ctor-injected offset resolver and
    navigation delegate.

---

## 3. Per-feature usefulness for third-party IDE builders

Score = how likely a third-party IDE builder is to adopt the feature (not how
well it is written; everything is well written).

### High value - pull in immediately

| Feature | Score | Why |
|---|---|---|
| Core.Text (snapshots, TextRange, edit ops, MarkupTextNormalizer) | 9 | Every editor needs this; immutable snapshot model is reusable |
| Core.Comments (CommentHelper, CommentSyntax, StringLiteralStyle, ContinuationHelper) | 9 | The hard part - string-literal-aware masking, block/line/long-bracket, continuation markers - done generically |
| Core.Editing (TextEditKernel, TextIncrementalEditCalculator, TextLineMap, TextRangeOffsetResolver) | 8.5 | Incremental sync and edit application is genuinely hard; real value-add |
| IntelliSense contracts (completion, diagnostics, hover, nav, symbols, semantic tokens, signatures) | 9 | The "editor IntelliSense SDK": neutral, protocol-free, zero deps |
| Core.FindReplace (FindReplaceText, FindingOrder) | 8 | Every editor ships find/replace |
| Core.Indentation (policy contracts, IndentationTextHelper) | 7.5 | Good contracts; host still writes its language policy |
| Core.Identifiers (IdentifierHelper) | 7.5 | Completion word-boundary logic every editor needs |
| Core.Infrastructure (LatestRequestCoordinator, SynchronousRequestAdapter) | 7.5 | Cancellation/staleness handling is a real pain point |
| Commands (catalog, binding service, override persistence, dispatcher) | 7.5 | Well-designed and generic; only the "Studio" prefix was a TombIDE echo (renamed - see section 5) |
| Workspace (document authority, WorkspaceDocumentStore, FileReloadCoordinator, WorkspaceEditApplierCore) | 7.5 | Document lifecycle is valuable; some semantics host-flavored but well-seamed |

### Medium value - AvalonEdit-bound but generic within that ecosystem

| Feature | Score | Why |
|---|---|---|
| AvalonEdit editing (EditHelper, LineOperations, TextAutoClosingService, FormattingService) | 8 | Directly reusable by any AvalonEdit-based editor |
| AvalonEdit.IntelliSense UI (completion/hover/signature controllers, popup window machinery, SemanticTokensColorizer) | 8 | The hard WPF popup/controller plumbing; the reason to adopt the family |
| AvalonEdit.Comments (TextLineCommentService) | 7.5 | Clean; driven by explicit CommentSyntax |
| AvalonEdit.Bookmarks (BookmarkCoordinator, BookmarkMargin, IBookmarkStore seam) | 7.5 | The IBookmarkStore seam answers the sidecar-avoidance concern properly |
| AvalonEdit.ChangeMarkers (margin + UnsavedChangesTracker) | 7 | Generic gutter; "unsaved lines" default is one policy among many |
| AvalonEdit.Diagnostics (DiagnosticsRenderer, DiagnosticHitTester) | 7.5 | Squiggles renderer + hit-testing, generic payloads |
| AvalonEdit.TextMate (theming + grammars) | 7.5 | Real value; pulls TextMateSharp dependency |
| AvalonEdit.Navigation (EditorNavigationHelper) | 7 | Small but handy |

### Lower value / niche - review before 1.0

| Feature | Score | Honest critique |
|---|---|---|
| JsonSchema (index builder) | 6 | Niche - only useful for JSON-schema-driven config completion (TombIDE's TRX). Adds Newtonsoft dependency. The most "only suits this product's vision" item. See section 5. |
| AvalonEdit.Markdown (MarkdownToolTipRenderer) | 6.5 | Nice-to-have; only relevant if hovers are Markdown; adds Markdig |
| TextEditorStatusCoordinator | 5.5 | ~80 lines of caret/zoom event wiring any AvalonEdit user writes in 5 minutes. Low value as a package unit. See section 5. |
| AvalonEdit.Projections (EditorViewLease, ITextEditorWorkspaceProjectionHost, TextEditorWorkspaceProjection) | 6.5 | The most architecturally opinionated piece - a host must adopt the "projection/lease" concept wholesale. Reusable, but it is TombIDE's architectural choice, not an industry pattern |
| TextPopupInteractionRules | 6.5 | WPF popup plumbing; generic but niche |
| ThemeCatalog<TTheme> | 6 | Fine, but small and trivial to reimplement |
| SidecarLineFile | 7 | Generic; but "sidecar file" is itself a design choice - correctly made optional via IBookmarkStore |

---

## 4. Additional metrics

- API quality / design: 9/10 - seams are conventions not mandates (optional
  parameters, pluggable interfaces), generic type parameters, null-safety,
  consistent vertical-slice layout.
- Test coverage: 9/10 - 12.6k lines, per-feature test projects, WPF/STA handled
  properly (StaTestHelper / WpfTestHost).
- Dependency discipline: 9/10 - Core/IntelliSense/Workspace/Tooling are
  zero-dependency; UI packages add only what their feature requires.
- Documentation: 9/10 - every package has a README with purpose, seams, and
  worked examples.
- Code-footprint discipline: 6.5/10 - the weakest dimension. The
  contract-file-heavy style in Workspace and the exhaustive XML docs inflate
  line counts; a maintainability bet, not waste, but it is the multiplication
  the review flagged.

---

## 5. Action items and open review items

### RESOLVED (2026-08-31): Studio naming cleanup

The `StudioCommandCatalog<TCommandId>` and `StudioCommandDescriptor<TCommandId>`
types in `Nickelony.IDE.Commands` were a TombIDE echo and have been
renamed to `EditorCommandCatalog<TCommandId>` and
`EditorCommandDescriptor<TCommandId>`.

- Files renamed via `git mv`; 53 references updated across 14 files (package,
  package tests, Commands README, and the Tomb-Editor host + host tests).
- Packaged as `Nickelony.IDE.Commands` **1.0.0-preview.25**; host
  `NickelonyIDECommandsVersion` bumped to preview.25.
- Verified: package build 0 errors; Commands tests 19/19; ScriptingStudio build
  0 errors; TombEditor.Tests build 0 errors; 68 affected host tests pass.
- No other "Studio" identifiers remain in the package family (remaining matches
  in `Extraction/*.md` are historical audit docs and are left as-is).

### RESOLVED (2026-08-31): Family rename to Nickelony.IDE.*

The whole package family was renamed from `Nickelony.TextEditor.*` to
`Nickelony.IDE.*` because the family is an IDE-building toolkit (editor, language
services, workspace, commands, tooling), not just a text editor, and the old
root namespace shadowed the `ICSharpCode.AvalonEdit.TextEditor` type.

- All 10 packages + 10 test projects renamed on disk and in the solution:
  `Nickelony.IDE.{Core, IntelliSense, Workspace, Commands, AvalonEdit,
  AvalonEdit.IntelliSense, AvalonEdit.Markdown, AvalonEdit.TextMate, JsonSchema,
  Tooling}` (+ `.Tests`). Namespaces, usings, csproj `PackageId`/`AssemblyName`/
  `RootNamespace`, ProjectReferences, and READMEs all updated.
- Host props renamed `NickelonyTextEditor*Version` -> `NickelonyIDE*Version`.
- Packaged as **1.0.0-preview.26** (all 13 packages, incl. the repacked
  `Nickelony.LanguageServer.*` packages whose dependency IDs changed).
- Verified: full LanguageServer solution builds 0 errors (26 projects); all
  LanguageServer tests pass (1071 total, 0 failed, 4 pre-existing skips).
- GOTCHA: `git mv` fails with "Permission denied" on the package folders while
  VS Code/C# Dev Kit hold directory handles; native `Move-Item` succeeds where
  `git mv` fails (git's MSYS2 rename implementation is the blocker, not a real
  OS lock). csproj filenames also needed renaming (the token replace only fixes
  content, not file names).

### OPEN (review later): JsonSchema package - score 6/10

- What it is: `Nickelony.IDE.JsonSchema` - a JSON-schema index/builder
  (`JsonSchemaIndex`, `JsonSchemaIndexBuilder`, `SchemaTraversal`, property
  descriptors) used by TombIDE's TRX schema-driven config.
- Why flagged: niche. Only TombIDE's TRX feature uses it; it adds a
  Newtonsoft.Json.Schema dependency; the only package whose value is hard to
  argue outside this product.
- Options to consider: (a) keep as a documented "extras" tier, (b) fold back
  into the host, (c) remove. Not load-bearing for the rest of the family.

> **STATUS (2026-09-01): RESOLVED by the follow-up execution plan** -
> `TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md`, Phase 4. The
> package was kept (option a) and reframed as an experimental JSON Schema
> **vocabulary index**: it flattens reachable schemas into one global
> vocabulary, deduplicates with the first deterministic occurrence winning, and
> returns context-free property descriptors. It is not a validator and not a
> context-aware completion engine. Phase 5 of the same plan classifies it in
> the "experimental extras" tier until a second real consumer or a stable
> contract justifies promotion.

### OPEN (review later): TextEditorStatusCoordinator - score 5.5/10

- What it is: ~80 lines of caret-position and zoom tracking for an AvalonEdit
  `TextArea`, raising status/zoom changed callbacks.
- Why flagged: trivial; any AvalonEdit user can write this in minutes. Low value
  as a package unit; it mostly exists because TombIDE needed a status-bar
  coordinator.
- Options to consider: (a) keep (harmless, small), (b) drop from the package,
  (c) fold into `EditorNavigationHelper` or the editing helpers. If kept, it
  costs nothing; if trimmed, the family's value-per-line improves.

> **STATUS (2026-09-01): RESOLVED by the follow-up execution plan** -
> `TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md`, Phase 3. The
> coordinator was kept (option a) in `Nickelony.IDE.AvalonEdit.Editors` and its
> lifecycle was hardened for safe public use: idempotent `Attach`/`Dispose`,
> `ObjectDisposedException` after disposal, and validated zoom/font arguments.
> It stays in the package as a documented editor-adapter feature.

### CONSIDER (no action yet)

- `AvalonEdit.Markdown` (Markdig dependency) - keep unless a lighter hover
  renderer is preferred.
- `AvalonEdit.Projections` / `EditorViewLease` - document as "opinionated
  extra" before 1.0 so adopters know it is an architectural choice, not a
  required pattern.

> **STATUS (2026-09-01): RESOLVED by the follow-up execution plan** -
> `TextEditor_Extraction_Followup_Execution_Plan_2026-09-01.md`, Phase 5. The
> `Nickelony.IDE.*` family README now documents package tiers and non-goals:
> Markdown and TextMate stay opt-in leaf integrations whose focused
> dependencies (Markdig, TextMateSharp) are intentional and confined; the
> view-lease contracts moved to `Nickelony.IDE.Workspace.Views` and are
> documented as optional workspace architecture, not a requirement for using
> the editor packages. The AvalonEdit-to-Workspace bridge is host code owned by
> `TombIDE.ScriptingStudio`, not a package.

---

## 6. References

- Extraction plan: `Extraction/Unified_TextEditor_Extraction_Plan_2026-08-31.md`
- Package family: `C:\Users\Nicke\source\repos\LanguageServer`
  (`Nickelony.IDE.*`, currently preview.25)
- Repo memory: `/memories/repo/TextEditor_Phase17_Kernels_And_Folds_2026-08-31.md`
