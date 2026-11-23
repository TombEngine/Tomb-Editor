# TombLib.Scripting.IrisScript

Purpose: IrisScript language library for the classic Tomb Raider script format. It is UI-free (`net8.0`, no
WPF, no AvalonEdit, no `TombLib` reference; plan section 2.1).

Implements the shared neutral provider contracts for IrisScript:
- completion - `IrisScriptCompletionProvider`
- signature help - `IrisScriptSignatureHelpProvider`
- hover - `IrisScriptHoverProvider`
- definition - `IrisScriptDefinitionProvider`
- diagnostics - `IrisScriptDiagnosticsProvider`
- formatting - `IrisScriptDocumentFormatter`

Provides command and syntax catalogs, mnemonic and description tables, index and reference services, string-table
parser and writer, compilers (`NGCompiler`, `TR4Compiler`), and content nodes. The reference data (commands, constants,
plugin constants, slots, OCBs, descriptions) is not kept here: `IrisScriptReferenceSource` reads it from the environment of
the IrisScript compiler (`IrisScript.LanguageService`), and the editor features (folding, outline, links, semantic tokens) are
adapters over its language service.

The AvalonEdit editor (`IrisScriptEditor`), its configuration and color schemes, the completion session
coordinator and the editor-driven writers lived in `TombLib.Scripting.UI`, which was deleted with the old WPF studio at the
end of phase 5 (plan decision T23). The editor host is `TombLib.Scripting.Wpf`.

Depends on `TombLib.Scripting`, `IrisScript.Compiler` and `IrisScript.LanguageService` (sibling checkout `../NG_Scripter.NET`).
