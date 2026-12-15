# TombLib.Scripting.Lua

Purpose: the UI-free part of the Lua language support for Tomb Engine scripts (`net8.0`, no WPF, AvalonEdit or TombLib reference).

Lua is driven by an external language server (`Nickelony.Lsp.Lua`) rather than local catalogs. This library holds what needs
no editor: the line parser (`LuaLineParser`), the newline indentation policy, the outline provider
(`LuaDocumentSymbolsProvider`) and the Tomb Engine document services (`TombEngineLevelScriptService`,
`TombEngineLanguageScriptService`), which read a document snapshot and return the edit the host applies.

`LuaLanguage` is the language of the scripting studio: its feature set creates one language server provider per binding
(`LuaServerSetup`), gives it to every provider slot and owns it. The project configures the server through its `.luarc.json`
(library folders such as the generated `.API` of Tomb Engine, the runtime version and the diagnostic settings); the studio itself reads only
the library folders from it (`LuaProjectConfiguration`), because the files in them are API stubs that the user reads and never edits.

The editor host is `TombLib.Scripting.Wpf`.

Depends on `TombLib.Scripting` and on the Nickelony CodeKit, `Lsp.Provider.Abstractions` and `Lsp.Lua` packages.
