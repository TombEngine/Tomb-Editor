# TombLib.Scripting.ClassicScript

Purpose: ClassicScript language library for the classic Tomb Raider script format. It is UI-free (`net8.0`, no
WPF, no AvalonEdit, no `TombLib` reference; plan section 2.1).

Implements the shared neutral provider contracts for ClassicScript:
- completion - `ClassicScriptCompletionProvider`
- signature help - `ClassicScriptSignatureHelpProvider`
- hover - `ClassicScriptHoverProvider`
- definition - `ClassicScriptDefinitionProvider`
- diagnostics - `ClassicScriptDiagnosticsProvider`
- formatting - `ClassicScriptDocumentFormatter`

Provides command and syntax catalogs, mnemonic and description tables, index and reference services, string-table
parser and writer, compilers (`NGCompiler`, `TR4Compiler`), and content nodes.

The AvalonEdit editor (`ClassicScriptEditor`), its configuration and color schemes, the completion session
coordinator and the editor-driven writers live in `TombLib.Scripting.UI` (namespace
`TombLib.Scripting.UI.ClassicScript`), which references this project. They serve only the current WPF studio and are
deleted with it at the end of phase 5 (plan decision T23).

Depends on `TombLib.Scripting`.
