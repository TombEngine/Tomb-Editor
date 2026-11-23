# TombLib.Scripting.TRX

Purpose: the TRX language library for the JSON5 game flow files of the TR1X, TR2X and TR3X engines (`gameflow.json5` and its level files;
`net8.0`, UI-free).

`TrxLanguage` is the language; its feature set for a binding is driven by the immutable GameFlow JSON schema and offers:
- completion - `TRXGameFlowCompletionService`
- hover - `TRXGameFlowHoverService`
- definition - `TRXDefinitionProvider`
- diagnostics - `TrxDiagnosticsProvider` (removed keywords, when the binding options name the engine version)
- folding - `TrxFoldingRangeProvider`
- document symbols - `TrxDocumentSymbolProvider`

The library also holds the schema service (`TRXGameFlowSchemaService` and `ITRXGameFlowSchemaService`) with the vocabulary index built from
the schema (`JsonSchema/`), the document and line services, the tokenizer, the content nodes (`TRXNodesProvider`), the `TrxScriptWriter` that
the engine integration uses to register levels, and resource catalogs such as `Keywords`. The language knows no engine: the engine version is
data in the binding options, and the schema is read through the resource locator of the binding.

The language configuration and the TextMate grammar are in `Configs/Languages/TRX`; the editor host reads them through
`ScriptLanguageAssets`. The editor itself is `TombLib.Scripting.Wpf`.

Depends on `TombLib.Scripting` and on the Nickelony CodeKit and `Lsp.Provider.Abstractions` packages.
