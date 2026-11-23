# TombLib.Scripting.GameFlowScript

Purpose: the GameFlow language library for the `Script.txt` of the TR2 and TR3 engines (`net8.0`, UI-free: no WPF, no WinForms, no `TombLib`
reference).

`GameFlowLanguage` is the language; its feature set for a binding offers:
- completion - `GameFlowCompletionProvider`
- hover - `GameFlowHoverProvider`
- definition - `GameFlowDefinitionProvider`
- diagnostics - `GameFlowDiagnosticsProvider` (unknown keywords, unclosed or doubly closed sections, level names)
- folding - `GameFlowFoldingRangeProvider`
- document symbols - `GameFlowDocumentSymbolProvider` (the blocks that feed the breadcrumbs and the Outline)

The library also holds the immutable `GameFlowDefinitionCatalog`, the document and line services, the content nodes, the
`GameFlowScriptWriter` that the engine integrations use to register levels, and the builders: `GameFlowBuilder` runs the compiler of the
engine (`Compilers/ScriptCompiler`, `GameFlowCompilerPaths`). GameFlow has no options and knows no engine; whether a TR3 engine needs the
version 2 compiler is a builder concern.

The reference data is in `Resources/GameFlow`. The language configuration and the TextMate grammar are in `Configs/Languages/GameFlow`;
the editor host reads them through `ScriptLanguageAssets`. The editor itself is `TombLib.Scripting.Wpf`.

Depends on `TombLib.Scripting` (the language contracts, the build contracts and the file helpers) and on the Nickelony CodeKit and
`Lsp.Provider.Abstractions` packages.
