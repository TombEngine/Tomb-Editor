# TombLib.Scripting

Purpose: the core of the scripting libraries (UI-free). It holds the contracts that the language libraries implement and that the
studio consumes, and no language or engine of its own.

- `Languages/`: `IScriptLanguage`, `ILanguageFeatureSet` and the feature slots, `ScriptLanguageId`, the language assets and the options results.
- `Profiles/`: `ScriptEngineProfile` and its bindings (language, root, options, builder, catalog source).
- `Building/`: `IScriptBuilder`, the build request, result and output lines, and `ScriptProblem`.
- `Integration/`: `IEngineScriptIntegration` and the level registration and status types.
- `Catalogs/`: the Script Catalog sources and rows.
- `Resources/`: the resource locator that finds the content folders (`Configs`, `Resources`) of the application.
- `IO/`: reading and writing of text files with their encodings, and the directory copier.
- `Editing/`: the editor command contract and the helpers that the languages share.
- `Reference/`: the API reference of a workspace, read from its library folders (the API stubs a language server reads): modules, pages and searches.
- `State/`: the per-project state folder (`.tide`).

Depends on the Nickelony CodeKit, `Lsp.Provider.Abstractions` and Toolkit packages. The language libraries (`TombLib.Scripting.IrisScript`,
`.GameFlowScript`, `.TRX` and `.Lua`) depend on this one, `TombLib.Scripting.Engines` depends on all of them, and the editor host
`TombLib.Scripting.Wpf` depends on this one.
