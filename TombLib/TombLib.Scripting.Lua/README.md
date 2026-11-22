# TombLib.Scripting.Lua

Purpose: the UI-free part of the Lua language support for Tomb Engine scripts (`net8.0`, no WPF, AvalonEdit or TombLib reference).

Lua is driven by an external language server (`Nickelony.Lsp.Lua`) rather than local catalogs. This library holds what needs
no editor: the line parser (`LuaLineParser`), the newline indentation policy, the outline provider
(`LuaDocumentSymbolsProvider`) and the Tomb Engine document services (`TombEngineLevelScriptService`,
`TombEngineLanguageScriptService`), which read a document snapshot and return the edit the host applies.

`LuaLanguage` is the language of the new scripting studio: its feature set creates one language server provider per binding
(`LuaServerSetup`), gives it to every provider slot and owns it. The project configures the server through its `.luarc.json`.

The editor (`LuaEditor`), its configuration, themes, semantic highlighting and the hover, signature help and definition
navigation controllers live in `TombLib.Scripting.UI` (namespace `TombLib.Scripting.UI.Lua`) and go away with it at the end of
phase 5 of the scripting studio plan.

Depends on `TombLib.Scripting`. See the
[provider-library stabilization plan](../../TombLib.Scripting_Provider_Libraries_Stabilization_Plan.md)
for the current provider standards and extension-point guidance.
